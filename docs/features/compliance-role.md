---
title: "A compliance role"
status: accepted
language: en
owner: ""
created: 2026-12-17
last_updated: 2027-01-01
related:
  - ../roadmaps/kyc-roadmap.md
  - fact-finds.md
  - risk-profiles.md
  - advice-records.md
  - advice-assignments.md
  - ../roadmaps/custodial-roadmap.md
  - ../function-plan.md
  - identity-auth.md
  - tenant-admins.md
  - advisers.md
  - customers.md
  - tenants.md
  - due-diligence-records.md
  - due-diligence-evidence.md
  - due-diligence-decision.md
  - due-diligence-enhanced.md
  - due-diligence-screening.md
  - due-diligence-review.md
  - due-diligence-entities.md
  - due-diligence-identity-checks.md
  - account-monitoring.md
  - due-diligence-file-and-register.md
  - reports.md
  - accounts.md
  - withdrawals.md
  - in-kind-transfers.md
  - rich-seed-outside-development.md
  - rich-demo-seed.md
  - bff-adviser-portal.md
  - bff-customer-portal.md
  - ../adviser-portal/adviser-portal-due-diligence.md
  - ../adviser-portal/adviser-portal-nav-groups.md
  - ../adviser-portal/adviser-portal-reports.md
  - ../backoffice/back-office.md
  - ../adr/0012-user-activation-invite-deferred.md
  - ../adr/0013-roles-authorization-single-user-table.md
  - ../architecture.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../glossary.md
  - ../known-issues/four-eyes-rule-separates-accounts.md
  - ../known-issues/request-log-prints-record-requests.md
  - due-diligence-reliance.md
  - managed-funds.md
  - fund-valuation.md
  - fund-units.md
  - fund-dealing.md
  - fund-charges.md
  - fund-pricing-errors.md
  - fund-tax.md
  - fund-tax-statements.md
  - fund-update.md
  - fund-limits.md
---

# A compliance role

Candidate **KY15** of [kyc-roadmap.md](../roadmaps/kyc-roadmap.md), the first of the order its §9.1 suggests: "a compliance role". It writes the roadmap's **Q23** and **Q24** as rules, both confirmed with it, and answers the six points of the candidate's "Also decide".

The eleven items of the roadmap gave seven permissions to the TenantAdmin and to no other role: the decision on a due diligence record, at the standard and at the enhanced level, a restriction, the screening hits, the alerts, the suspicion records and the due diligence file. Each spec said that its permission goes to the TenantAdmin "first" and named this item for what follows. So today every firm administrator reads every risk rating, every hit and every suspicion record, the person who approves a Customer is a person who also runs the firm's money, and a TenantAdmin can create the Adviser who stands on the other side of a decision ([known issue](../known-issues/four-eyes-rule-separates-accounts.md)). A firm must have a person who administers its programme (the Act, section 56(2)), and the supervisor asks for "controls relating to access of sensitive or confidential information for each customer" (programme guidance, check list T).

This slice adds three things:

- **A role.** `ComplianceOfficer`, a person of one Tenant who decides on due diligence records, decides hits, closes alerts, keeps suspicion records, restricts Customers and makes files, and who reads every Customer of the firm without managing one. A SystemAdmin creates such a person, as a TenantAdmin is created.
- **The compliance permissions.** The seven permissions of the roadmap and one new one for the Due Diligence Register are one set, held all together or not at all.
- **Reserved compliance.** A setting of the Tenant. While it is off, a TenantAdmin holds the set as today, and a compliance officer holds it too. While it is on, only a compliance officer does.

New: the role `ComplianceOfficer`; the resource `/users/compliance-officers` (six routes); three permissions, `compliance-officers.manage`, `due-diligence.manage` and `due-diligence.register`; `compliance` on the Tenant; `compliancePermissions` on `GET /users/me`; a third name on the routes that read a Customer and prepare a due diligence record; the role on the client `adviser-portal`, with two nav items and the gates of the tab Due diligence in the Adviser Portal; the pages of compliance officers and a group Compliance on the tenant page in the Back Office; one script; a dated amendment of [ADR 0013](../adr/0013-roles-authorization-single-user-table.md); three glossary terms. No table, no domain event, outbox event, port, job or queue, and no problem code. No rule of a due diligence record, of a screening, of a review reason, of an alert or of a file changes but who may act on it.

**Status is `accepted` (2026-12-17), landed 2026-12-17.** It is a build contract. Where the code and its tests are: §14. Nineteen of the twenty points of §11 were confirmed as recommended on 2026-12-17, and point 17 was decided otherwise on that day: the Back Office gets its pages in this slice. The docs listed in §13 were changed with the acceptance, and the rows marked "with the code" when it landed. What building it found is in §11, "Found while building".

Nothing in this spec claims that a person with this role is the compliance officer the law asks a firm to designate, that a firm which reserves compliance has the access controls the supervisor expects, or that an approval by such a person is an approval of senior management (roadmap P9). §11 names what was read for it.

---

## 1. Summary

| | Today | After this slice |
| --- | --- | --- |
| Who decides on a due diligence record, decides a hit, closes an alert, keeps a suspicion record, restricts and makes a file | Every TenantAdmin | A holder of the **compliance permissions**: a ComplianceOfficer, and a TenantAdmin while the Tenant does not reserve compliance (R8, R15) |
| A person of the firm who does that work and nothing else | — | The role **`ComplianceOfficer`** (R2, R9) |
| Who creates that person | — | A SystemAdmin, as a TenantAdmin is created. A TenantAdmin creates none (R5, R6) |
| Who reads a risk rating, a hit, an alert, a suspicion record, the reason of a restriction, a file | Every TenantAdmin of the firm | With **reserved compliance**: the compliance officers of the firm, and no TenantAdmin (R15) |
| Who reads the Customers of the whole firm | A TenantAdmin (`customers.manage`) | Also a ComplianceOfficer, with `due-diligence.manage`, who creates, changes and disables no Customer (R10, R11) |
| Who prepares a due diligence record | The Adviser of the Customer or a TenantAdmin | Also a ComplianceOfficer. The person who submitted still does not decide (R10, R19) |
| The Due Diligence Register | Asked for and read with `reports.tenant.*`, by every TenantAdmin | With `due-diligence.register`, one of the compliance permissions (R13) |
| What a role holds | A function of the role | A function of the role and, for the TenantAdmin, of one setting of the Tenant. Still code, with no permission table (R18) |
| The four-eyes rule | Two person ids, both of people a TenantAdmin may have created | The same rule. With reserved compliance the second person is one no TenantAdmin created (R19) |
| The settings of a Tenant for due diligence | Written by a SystemAdmin | The same (§2 "Out") |

The rule that distinguishes this slice: it moves who may act, and changes nothing that is acted on. Every rule of the eleven specs that names a permission stays as it is written; the rules that say "a TenantAdmin" for an action behind a compliance permission now mean "a holder of that permission" (R20).

### 1.1 Worked example

The firm of [account-monitoring.md](account-monitoring.md) §1.1: two TenantAdmins, Taylor and Riley, and Adviser A. Every person and address is invented.

**A compliance officer.** The firm hires Morgan Reid to run its programme. A SystemAdmin creates the person on the page Compliance officers of the Back Office, which sends `POST /users/compliance-officers`:

```json
{ "tenantId": "<the firm's id>", "name": "Morgan Reid", "email": "morgan@north.example", "password": "…" }
```

→ 201 `{ "id": "…" }`. Morgan signs in to the Adviser Portal with the firm's code. The nav shows Customers and Reports. `GET /users/me` carries `"role": "complianceOfficer"` and `"compliancePermissions": true`. The firm's `compliance` is still `{ "reserved": false }`, so Taylor and Riley hold the compliance permissions as before, and their `GET /users/me` says `true` too.

**A decision.** Adviser A submits the record of Casey Ngata. Morgan opens the tab Due diligence of Casey, reads the record, the evidence and the copy of the passport, and approves with the rating `Low`. Morgan did not submit, so the four-eyes rule is met (due-diligence-decision R17). The decision keeps "Morgan Reid". Morgan cannot open an account for Casey, place an order or change Casey's email address: each answers 403.

**Reserved.** A month later the firm asks that only its compliance people read ratings and suspicion records. The SystemAdmin ticks the box of the group Compliance on the firm's tenant page, which sends `PUT /tenants/<the firm's id>` with `"compliance": { "reserved": true }`, and it is taken. From the next request:

| Call | Taylor (TenantAdmin) | Morgan (ComplianceOfficer) | Adviser A |
| --- | --- | --- | --- |
| `GET /users/me` → `compliancePermissions` | `false` | `true` | `false` |
| `GET /users/customers/<Casey>/due-diligence` → the decision | Without `riskRating`, `riskRatingReason` and the note of the approval | With them | Without them |
| `POST …/due-diligence/approve` | 403 | taken | 403 |
| `GET /screening-hits`, `GET /monitoring-alerts`, `GET /suspicion-records` | 403 | 200 | 403 |
| `GET /users/customers/<Casey>/restrictions` | 403 | 200 | 403 |
| A request for the Due Diligence Register | 403 | taken | 403 |
| `PUT /users/customers/<Casey>/due-diligence`, a document, a verification, submit | taken | taken | taken, for an assigned Customer |
| `POST /accounts`, `POST /withdrawals/{id}/approve` | as today | 403 | as today |

Taylor still creates Customers and Advisers, prepares records, approves withdrawals and reads the bank reconciliation. The suspicion record that Riley opened in March is now read by Morgan and by no TenantAdmin.

**One officer is not two.** A screening returns a hit for a new Customer. Morgan proposes "not a match". The confirmation takes a second holder of `due-diligence.screen` (due-diligence-screening R28), and the firm now has one. The hit waits, and with it the approval, until the SystemAdmin has created a second compliance officer, Sam Okafor, who confirms. A firm with one officer marks a hit as a match or gets a second.

What the example shows:

- **A role is a set of permissions and a scope.** The officer reads every Customer and writes nothing about the firm's money.
- **Reserving is one switch for the whole set.** No TenantAdmin keeps one permission of it.
- **Nothing that was written changes.** The names on decisions, the records and the reasons are as they were; who may read them is what moved.
- **The platform counts accounts, not people.** Two officers are two accounts, and the firm makes sure they are two people.

---

## 2. Scope

**In**

- Domain: `UserRole.ComplianceOfficer`; the shape of such a `User`; `Tenant.ComplianceReserved` with its two guards.
- Application: the people commands and queries of §7 (`src/Application/Users/`); `RolePermissions` with the Tenant's setting, and `ICurrentUser.Holds`; the third name on the routes of R10 and the scope of R11; the permission of the register and who sees its executions and schedules (`src/Application/Reports/`); the tenant write and read; `compliancePermissions` on the current user.
- Infrastructure: the mapping; the seed base and the fixtures of §9.1.
- IdentityHost: the client × role allow-list.
- Database: one script.
- HTTP: the routes of §8.
- Adviser Portal: the routes and the nav for the role, and the gates of the tab Due diligence and of `/reports` (R23, R24).
- Back Office: the pages of compliance officers, and the group Compliance on the tenant detail (R25, R26).
- Tests: §10, with the cross-tenant 404 on every route the role can call that takes an id.

**Out**

- Permissions that a TenantAdmin grants to a person, a role a Tenant defines, and a permission table (ADR 0013; point 1).
- A part of the set for a role or for a person: an officer who reads alerts and no suspicion record, an approver who is not at the enhanced level, a reader of files only (point 5).
- A mark of a senior manager on a person, and a field of the Tenant that names the firm's designated compliance officer (points 2, 14).
- Settings written by a person of the firm: the risk ratings, `screening`, `review`, `identityChecks`, `monitoring` and `recordKeeping` stay with the SystemAdmin (point 15).
- The other settings of a Tenant for due diligence in the Back Office: the risk ratings, `screening`, `review`, `identityChecks`, `monitoring` and `recordKeeping`. The tenant form still sends none of them (roadmap §9.1).
- The pages of KY5 to KY11 for the role: hits, review reasons, alerts, suspicion records, the file. They are the portal spec that draws those pages, which this spec does not write (§9).
- A page of an account, a Transaction, a withdrawal, a bank account or a transfer for the role. The role reads them over the API (R12), and the pages come with the pages of the alerts.
- A recorded read of a hit, of an alert or of a suspicion record (due-diligence-screening point 16; account-monitoring point 19). Still open (point 13).
- A permission of its own for the evidence, for asking for an identity check and for the no-update decision (point 12).
- The tax profile of a Customer for the role. It is not a due diligence record, as the glossary says; the staff read of the record carries the indicator of an overseas tax residency.
- Stating or withdrawing the end of a business relationship by the role (point 9).
- Invitation, a password that the person sets, and a change of password at the first sign-in (ADR 0012). The creator of an officer knows the first password, as of every person.
- The fix of the known issue of the four-eyes rule. This slice narrows it for a Tenant that reserves compliance and does not close it (R19).
- A notice to the supervisor that a firm's compliance officer changed. That is the firm's.
- A history of the setting `compliance` (point 7).
- A change to the Customer Portal, to the simulator and to the `worker`.

---

## 3. Stories

1. As a firm I have a person who decides on due diligence records, hits and alerts, and who cannot open an account, place an order or pay a withdrawal.
2. As a ComplianceOfficer I sign in to the Adviser Portal with the firm's code and read every Customer of the firm with the state of its record.
3. As a ComplianceOfficer I approve or decline a record that another person submitted, with a rating, at the standard and at the enhanced level, and I decide that no update is needed.
4. As a ComplianceOfficer I read screenings and hits, mark a match, propose "not a match" and confirm what another person proposed.
5. As a ComplianceOfficer I read and close alerts, open and decide suspicion records, restrict a Customer and lift a restriction.
6. As a ComplianceOfficer I make the due diligence file of a Customer and ask for the Due Diligence Register.
7. As a ComplianceOfficer I prepare a record myself when the firm works that way: I write particulars, record a document and a verification and submit, and another person decides.
8. As a ComplianceOfficer I read the accounts of a Customer and what moved on them, so that I can judge an alert.
9. As a firm I ask that only my compliance officers read ratings, hits, alerts and suspicion records, and from then on no firm administrator does.
10. As a TenantAdmin of such a firm I still run the firm: Customers, Advisers, accounts, money, reports. I still prepare a record, and I read that it is approved and not how it was rated.
11. As a SystemAdmin I create, rename, disable and enable the compliance officers of a firm in the Back Office, and I reserve compliance for a firm that has one on its tenant page.
12. As a SystemAdmin I am refused when I reserve compliance for a firm with no active officer, and when I disable the last one of a firm that reserves it.
13. As a firm that changes nothing I see nothing change: a TenantAdmin decides as before.
14. As a Customer and as an Adviser I read nothing new.
15. As the author of a later role I find one function that says what a role holds, and one test that holds the sets together.

---

## 4. Rules

### 4.1 The role and its people

| ID | Rule |
| --- | --- |
| R1 | **Access.** Three new permissions. `compliance-officers.manage`, held by the SystemAdmin only: the six routes of `/users/compliance-officers`. `due-diligence.manage`, held by the ComplianceOfficer only: a third name on the routes of R10. `due-diligence.register`, one of the compliance permissions (R8): the Due Diligence Register (R13). `compliance` is written with the Tenant (`tenants.manage`). Missing or dead Bearer → 401, never 302. A caller who does not hold the permission of a route → 403. A disabled current Tenant → 403 (identity-auth §4.5). Every id in a path or a body is a PublicId. On the people routes an unknown id and an id of a person who is not a ComplianceOfficer → 404. For a ComplianceOfficer on a route that takes the id of a Customer, of an Account or of a row of one: a row of another Tenant and an unknown id → 404, not 403. |
| R2 | **The role.** `ComplianceOfficer`, the sixth value of `UserRole` (`= 5`). A person of one Tenant: `TenantId` required, `AdviserId` null, `IdentityUserId` required, as a TenantAdmin and an Adviser are (ADR 0013). The person is a row of `Users` and of `AspNetUsers` like every other, and the role cannot change after create. A Tenant still invents no role, there is still no permission table, and no permission is granted to a person: the role holds a fixed set (R9), in code. This is the roadmap's Q23. |
| R3 | **What the role says, and what it does not.** `ComplianceOfficer` is the platform's name for an account that holds the compliance permissions and reads the whole firm. A firm may give it to one person or to several. It is not the designation of section 56(2) of the Act: which of its people the firm designated as its AML/CFT compliance officer, and to whom that person reports, is in the firm's programme, and the platform holds neither. It is no mark of a senior manager (R21). No page, document or read says that a person "is the compliance officer of the firm": a read names a person and the role of the account (roadmap P9). A human who is both a firm administrator and a compliance officer has two accounts with two email addresses, as every person with two roles has (ADR 0013; tenant-admins R4). |
| R4 | **Sign-in.** The client × role allow-list of `adviser-portal` gains the role: TenantAdmin, Adviser and ComplianceOfficer (changes identity-auth R20). No other client takes it: on `customer-portal`, `back-office` and `simulator` the person gets no code and the uniform failure. The person signs in with the firm's code, an email address and a password, reads and renames themself on `/users/me` and changes their password, as every tenant person does (identity-auth R1 to R7). A disabled officer, and an officer of a disabled Tenant, completes no authorization. |
| R5 | **The people routes.** `/users/compliance-officers`: list, get by id, create, update, disable and enable, each with `compliance-officers.manage`. The rules R2 to R10 and R12 to R17 of [tenant-admins.md](tenant-admins.md) hold with `ComplianceOfficer` in the place of `TenantAdmin`: create takes `tenantId`, `name`, `email` and `password` and returns 201 `{ "id" }`; the person lands `Active`; the email is unique inside the Tenant, across every role; create for a disabled Tenant → 400 `disabled` with `target=tenant`; `PUT` changes the name only; `PUT`, disable and enable take `rowVersion`; disable and enable are idempotent at the HTTP layer; nobody is deleted; the list takes `tenantId`, `enabledOnly`, `search`, `page` and `pageSize`, and holds people of this role only. The item is that of a TenantAdmin: `{ id, tenantId, name, email, status, isActive, rowVersion, created }`. Disable raises `UserDisabled`, which revokes the person's tokens (identity-auth R18). |
| R6 | **Who creates one.** A SystemAdmin, and nobody of the firm. A TenantAdmin, an Adviser and a ComplianceOfficer → 403 on all six routes: no person of the firm creates an officer, reads the list or disables one. The reason is the password. The platform has no invitation (ADR 0012), so the person who creates an account chooses its first password and can sign in with it. A TenantAdmin who could create an officer would hold every compliance permission by a second sign-in, and reserving compliance would keep nothing from them. A TenantAdmin is created the same way for the same reason (known issue, "Not affected"). The SystemAdmin knows the first password too; the officer changes it at the first sign-in, which nothing enforces (§11, "Found while writing"). |
| R7 | **The last officer of a Tenant that reserves compliance.** Disable of a ComplianceOfficer who is the only `Active` one of a Tenant whose `compliance.reserved` is `true` → 400, ordinary `errors`, `Turn off reserved compliance for the tenant, or add another compliance officer, before disabling this one.` Nothing is written. With `reserved` `false`, and while another officer of the Tenant is `Active`, disable is as R5. The Application counts and passes the fact; the rule is `User.DisableComplianceOfficer(lastActiveWhileReserved)`, as an Adviser with Customers is refused (advisers R11). |

### 4.2 The compliance permissions, and what the role holds

| ID | Rule |
| --- | --- |
| R8 | **Compliance permissions.** Eight permissions are one set: `due-diligence.approve`, `due-diligence.approve-enhanced`, `due-diligence.screen`, `customers.restrict`, `monitoring-alerts.manage`, `suspicion-records.manage`, `due-diligence.file` and `due-diligence.register`. A role holds all eight or none, in every Tenant and under either value of `compliance.reserved`: a test of the role table asserts it for every role and both values. So every rule of the earlier specs that needs two of them together is met by every holder: a file reads through four others (due-diligence-file-and-register R18); a match on a sanctions list takes `customers.restrict` (due-diligence-screening R36); a no-update decision names a reason only when its reader may read it (due-diligence-review R38; account-monitoring R23); an approval at the enhanced level takes two (due-diligence-enhanced R1). Those rules stay as they are written, and the second check of each stays in the code: the set is what a role holds, not a reason to stop asking. The set has a ninth name since: `reliance-arrangements.manage`, which writes the reliance arrangements of the Tenant. A role holds all nine or none, and the test of the role table asserts it ([due-diligence-reliance.md](due-diligence-reliance.md) R1, R2; accepted and landed 2026-12-17). |
| R9 | **What a ComplianceOfficer holds.** Sixteen permissions: the eight of R8; `due-diligence.manage` (R10); `tenants.read` and `users.me`; and five reads, `accounts.read`, `transactions.read`, `withdrawals.read`, `nominated-bank-accounts.read` and `in-kind-transfers.read` (R12). Nothing else. It does not hold `customers.manage` or `customers.manage-own`: it creates, changes, disables and enables no Customer, assigns no Adviser, turns no automatic report on, and writes no tax profile. It holds no permission that writes to an Account, a Transaction, an order, a rebalance, a withdrawal, a nominated bank account, a transfer, a statement line, a corporate action, a fee or a period; none that approves or verifies one; none of `advisers.manage`, `portfolios.*`, `fees.*`, `orders.*`, `instruments.*` and `interest-rates.*`; and none of `reports.customer.*`, `reports.book.*` and `reports.tenant.*`. A route behind any of those → 403. With the ninth compliance permission the role holds seventeen ([due-diligence-reliance.md](due-diligence-reliance.md) R2; accepted and landed 2026-12-17). With `advice.read` it holds eighteen: the read of the fact find, of the risk profile and of the advice records of a Customer, and of the firm's risk questionnaire. It does not hold `advice.manage`, so it writes none of them ([advice-records.md](advice-records.md) R2; accepted and landed 2026-12-23). With `managed-funds.read` it holds nineteen: the read of the managed funds of the Tenant and of their fund accounts. It does not hold `managed-funds.manage`, so it opens and changes no fund and writes nothing on a fund account ([managed-funds.md](managed-funds.md) R1, R2; accepted and landed 2026-12-25). With `dealing-instructions.read` it holds twenty: the read of the applications and redemptions of the Tenant. It does not hold `dealing-instructions.place` ([fund-dealing.md](fund-dealing.md) R1; accepted 2026-12-26, landed 2026-12-26). |
| R10 | **`due-diligence.manage`.** Read the Customers of the whole Tenant, and read and prepare the due diligence record of any of them. It is a third name beside `customers.manage` and `customers.manage-own` on these routes, and on no other: `GET /users/customers` and `GET /users/customers/{id}`; every route under `/users/customers/{customerId}/due-diligence` that takes the two names today, which are the record with its save, submit, return, start and discard and the reads of submissions (due-diligence-records R1; due-diligence-decision R1), the evidence with its documents, copies, verifications, identity checks and links (due-diligence-evidence R1; due-diligence-identity-checks R1), and the reads of a review, a reason raised by hand and the check on demand (due-diligence-review R1); `GET /review-reasons`; `POST /monitoring-alerts` and `GET /users/customers/{customerId}/account-activity` (account-monitoring R1). It is a second name beside `customers.manage` on two reads: `GET …/due-diligence/documents/{documentId}/reads` (due-diligence-evidence R33) and `GET /users/customers/{customerId}/relationship-ends` (due-diligence-file-and-register R10). It was also a name on five reads that are not due diligence: the read of a fact find (`GET /users/customers/{customerId}/fact-find`), the two reads of the risk profile of a Customer and the two reads of a risk questionnaire, and on none of their writes ([fact-finds.md](fact-finds.md) R1, R2; [risk-profiles.md](risk-profiles.md) R1, R2; both accepted and landed 2026-12-22). [advice-records.md](advice-records.md) R2 (accepted and landed 2026-12-23) took it off them: the five take `advice.read`, which the role holds (R9), so the role reads them as before, and `due-diligence.manage` is on no route of advice. It is not on `POST`, `PUT`, disable and enable of a Customer, on the routes of a tax profile, on `PUT …/automatic-reports/{reportId}`, or on the two writes of an end of a business relationship. |
| R11 | **The scope of the role.** A caller reads the Customers of the whole Tenant when it holds `customers.manage` or `due-diligence.manage`; a caller who holds neither reads the Customers assigned to them (changes customers R17, which said "TenantAdmin" for the first). So a ComplianceOfficer reads and lists every Customer of the Tenant, an Active and a Disabled one, with the filters a TenantAdmin has. A Customer of another Tenant, an unknown id and an id that is not a Customer → 404. The items are those every staff reader gets, with `restricted`, `dueDiligence`, `reviewDue` and `relationship`. The routes behind a compliance permission that take the id of a Customer load it by the same rule: a restriction, a file and the Customer a suspicion record names. So without this rule an officer would hold those permissions and find no Customer. |
| R12 | **The accounts, read only.** With the five reads of R9 a ComplianceOfficer reads the Accounts of the Tenant, their balances, holdings and Transactions, the withdrawals, the nominated bank accounts and the in-kind transfers, as a TenantAdmin reads them and with the items a TenantAdmin gets: the facts the five monitoring rules read (account-monitoring R6 to R16), so that the subject of an alert can be opened. Each of those reads already gives the whole Tenant to a caller who is neither an Adviser nor a Customer; no scope function changes. `accounts.read` also opens the net worth, the performance and the tax year of a Customer and the net worth of the firm, which take that permission (§11, "Found while writing"). The role writes none of it. With `advice.read` (R9) it also reads the history of the assignments of an account, `GET /accounts/{id}/portfolio/assignments`, and the advice link on `GET /accounts/{id}/portfolio`; it assigns nothing and names no advice ([advice-assignments.md](advice-assignments.md) R1, R18, R19; accepted and landed 2026-12-23). With the same permission it reads the disclosure statement of the Tenant, and the disclosure lines of a Customer with what the Customer has and has not been given; it writes none of them ([advice-disclosure.md](advice-disclosure.md) R1, R35 to R37; accepted and landed 2026-12-23). With it the role also reads and downloads the advice document of a record, on the report routes, where that report takes `advice.read` ([advice-document.md](advice-document.md) R2; accepted and landed 2026-12-23); `GET /reports` then lists that report to the role beside the Due Diligence Register (R13). The role also reads the projection assumptions of the Tenant and the goal projections of an advice record, with `advice.read`, and calls no preview of one ([goal-projections.md](goal-projections.md) R1, R2; accepted and landed 2026-12-23). The role reads the advice review reasons and the no-new-advice decisions of a Customer and the list of the firm's reasons, with `advice.read`; raising a reason, the check on demand and a decision answer 403 ([advice-review.md](advice-review.md) R1, R2; accepted and landed 2026-12-24). With `managed-funds.read` (R9) the role reads the managed funds of the Tenant, `GET /managed-funds` and `GET /managed-funds/{id}`, and has their fund accounts in scope: it reads a fund account with its balance, its holdings, its Transactions and its valuations through the reads it holds, and finds the accounts of a fund with `GET /accounts?managedFundId=`. Every write on a fund or on a fund account → 403. It holds no `orders.read`, no `corporate-actions.read` and no reconciliation permission, so it reads no order, entitlement or reconciliation of a fund ([managed-funds.md](managed-funds.md) R1, R2, R13, R14; accepted and landed 2026-12-25). With the same permission the role reads the fund valuations of a managed fund, `GET /managed-funds/{id}/valuations` and `GET /managed-funds/{id}/valuations/{date}`. No permission is added and nothing is written ([fund-valuation.md](fund-valuation.md) R1; accepted 2026-12-25, landed 2026-12-26). With the same permission the role reads the unit of a managed fund: its pricing settings, its unit prices with their checks and the decisions on a held price, and its unit register with the name and the address of each holder. It decides no held price and writes no setting: every write of the unit takes `managed-funds.manage` → 403. No permission is added ([fund-units.md](fund-units.md) R1, R2; accepted 2026-12-25, landed 2026-12-26). The reads of the dealing settlements are among what `managed-funds.read` opens ([fund-dealing.md](fund-dealing.md) R44; accepted 2026-12-26, landed 2026-12-26). The management fee rates, the expenses, the accruals and the payments of a fund are among what `managed-funds.read` opens; the role writes none of them ([fund-charges.md](fund-charges.md) R1; accepted 2026-12-26, landed 2026-12-26). So are the price checks and the pricing errors of a fund with their deals and lines; the role writes none of them ([fund-pricing-errors.md](fund-pricing-errors.md) R1; accepted 2026-12-27, landed 2026-12-27). So are the tax settings of a fund and its income of each day; the role writes none of them ([fund-income.md](fund-income.md) R1; accepted 2026-12-27, landed 2026-12-28). So are the attributions, the fund tax quarters with their lines and the list of the unit holders for tax; the role writes none of them ([fund-tax.md](fund-tax.md) R1; accepted 2026-12-28, landed 2026-12-28). So are the return figures of a quarter, the tax years of a fund with their unit holders, whose IRD numbers are masked, and the list of the Inland Revenue files that were made; the role makes no file and writes none of it ([fund-tax-statements.md](fund-tax-statements.md) R1, R2; accepted 2026-12-28, landed 2026-12-28). So are the returns of a fund, the fund update figures of a quarter, the fund update settings, the target investment mixes and the releases; the role writes none of them. With `dealing-instructions.read` it also reads the released fund updates ([fund-update.md](fund-update.md) R1, R2; accepted 2026-12-29, landed 2026-12-29). With `managed-funds.read` the role also reads the fund limit checks of a fund, its limit breaches with their assessments and the quarter ends of a PIE; it writes none of them ([fund-limits.md](fund-limits.md) R1, R2; accepted 2026-12-29, landed 2026-12-29). |
| R13 | **The Due Diligence Register takes a permission of its own.** A request, a schedule, a list, a read and a download of the report `due-diligence-register` take `due-diligence.register`, in the place of `reports.tenant.create` and `reports.tenant.read` (changes due-diligence-file-and-register R33 and reports R6). The report names its permission in code, beside its scope; every other report keeps the two policies of its scope. `GET /reports` lists the register to a holder and to nobody else. An execution and a schedule of the register are seen, changed and downloaded by every holder of the permission in the Tenant, and by no other caller: a TenantAdmin of a Tenant that reserves compliance gets 404 for one, as for a row that is not theirs. A schedule keeps running whoever made it: a run has no caller (due-diligence-file-and-register R42). A ComplianceOfficer holds no other report permission, so the role sees this one report on `/reports`. The reason: the register prints the rating of every Customer and whether a match stands, which KY11 could leave behind `reports.tenant.*` only because one role held everything (R33 there). |

### 4.3 Reserved compliance

| ID | Rule |
| --- | --- |
| R14 | **The setting.** Every Tenant has `compliance`: `{ "reserved" }`, `true` or `false`. A SystemAdmin writes it with the Tenant (`tenants.manage`), as the record keeping settings are written (tenants R30): `compliance` is optional on `POST /tenants` and on `PUT /tenants/{id}`; omitted or `null` gives `false` on create and leaves the setting unchanged on update; when it is sent it must hold `reserved` as a boolean and nothing else, else 400 `errors.Compliance`, `Compliance must give reserved as true or false.` The starting value is `false`, and the script gives it to every Tenant that exists. The item of a Tenant carries `compliance` on every read of it, for every caller who reads the item: it says how the firm is set up, and nothing about a Customer. This is the roadmap's Q24. |
| R15 | **What it does.** While `reserved` is `false`, a TenantAdmin of the Tenant holds the eight compliance permissions, as the seven were held before this slice, and a ComplianceOfficer holds them too. While it is `true`, a TenantAdmin of that Tenant holds none of the eight, and holds every other permission as before; a ComplianceOfficer holds what R9 says under either value. Nothing else reads the setting. So in a Tenant that reserves compliance a TenantAdmin gets 403 where an Adviser gets it today: on approve, decline and the no-update decision; on every route of a screening and of a hit, of an alert but the one raised by hand, of a suspicion record, of a restriction, of a file and of the register. And each read leaves out for a TenantAdmin what it leaves out for an Adviser: the rating, its reason and the note of an approval (due-diligence-decision R40), `screened`, `hitsToDecide` and `matches` (due-diligence-screening R41), the day of the next review and the reasons of the three kinds (due-diligence-review R34, R38), and `monitoring` on the tenant item (tenants R29). |
| R16 | **Two guards.** `"reserved": true` on a Tenant with no `Active` ComplianceOfficer → 400 `errors.Compliance`, `Compliance can be reserved once the tenant has an active compliance officer.` It holds on `POST /tenants` too, where a Tenant has none yet, so a Tenant is created with `false` and reserved afterwards. The other guard is R7. Together they keep one thing true: a Tenant that reserves compliance has a person who can decide. They do not ask for two, although "not a match" takes two (due-diligence-screening R28): a firm with one officer marks a hit as a match or gets a second, as a firm with one TenantAdmin does today. `"reserved": false` is always taken. |
| R17 | **When it takes effect, and what is in flight.** A permission is read at each request, from the role of the caller and the Tenant as it is then (identity-auth §4.1): a write of the setting holds from the next request of every person, with no new sign-in, and no token is revoked. No row is changed by it. What was started before goes on with the holders of then: a submission that a TenantAdmin submitted is decided by an officer; a hit that a TenantAdmin proposed as not a match is confirmed by an officer; a suspicion record that a TenantAdmin opened is read and decided by the officers, and by no TenantAdmin; a restriction is lifted by an officer; a schedule of the register runs on, and its PDFs are downloaded by the officers. The names kept on decisions, actions and closings stay. Setting `reserved` back to `false` gives every TenantAdmin of the firm every read again, the suspicion records among them. No domain event is raised, and nobody is told. |
| R18 | **One function.** What a role holds is `RolePermissions.Has(role, policy, complianceReserved)`: code, as ADR 0013 decided, with one more input. The form without the third argument is removed, so that no place asks with a role alone. A request asks through the caller: `ICurrentUser.Holds(policy)`, which gives the role of the caller and the `ComplianceReserved` of the caller's Tenant, both loaded for the status gate of each request; a SystemAdmin has no Tenant and `false`. The endpoint policies, the either-or requirements and every handler that asks what its caller may read or do (the readers of a record, a review, a screening, an alert and a file, the checks of due-diligence-enhanced R1 and due-diligence-screening R36, the report routes) ask it. Permissions are still no claim of the JWT and no table. |

### 4.4 Who decides, and what does not change

| ID | Rule |
| --- | --- |
| R19 | **The four-eyes rules stand as written.** A record is decided by a holder of `due-diligence.approve` other than the person who submitted it (due-diligence-decision R17), and "not a match" is confirmed by a holder of `due-diligence.screen` other than the person who proposed it (due-diligence-screening R28). Each still compares two person ids. A ComplianceOfficer who submitted a record does not decide it; an officer and a TenantAdmin are two persons to the rule, whoever they are. In a Tenant that reserves compliance the person who decides is an account that no TenantAdmin created (R6), so a TenantAdmin who signs in as an Adviser they created can submit and cannot decide: for the decision on a record and for a hit, the gap of the [known issue](../known-issues/four-eyes-rule-separates-accounts.md) is then between the officers and the SystemAdmin who created them, and no longer inside one TenantAdmin's hands. It stays as it is in a Tenant that does not reserve compliance, and for withdrawals, nominated bank accounts and in-kind transfers in every Tenant. |
| R20 | **"A TenantAdmin" means the holder.** Where a rule of the earlier specs gives an action behind a compliance permission to "a TenantAdmin", "a TenantAdmin only" or "every TenantAdmin", it means a holder of that permission (§13 lists the rules). No such rule changes in what it asks, checks, stores or returns. One sentence that a caller reads changes, because it names the wrong person in a Tenant that reserves compliance: the detail of `customer_restricted` ends `The firm can lift the restriction.` in the place of `A firm administrator can lift the restriction.` (changes due-diligence-decision R37). The restriction that a match on a sanctions list sets is set in the name of the person who marked the match, as today. |
| R21 | **The senior person.** An approval at the enhanced level still takes `due-diligence.approve-enhanced` with `due-diligence.approve`, and both are in the set, so every holder approves at both levels. The platform still cannot tell a senior manager of the firm from another holder (due-diligence-enhanced R3), and this slice adds no mark for one. The law asks for "senior management approval" in two places this roadmap read (section 26(2)(a); regulation 12AB(3)(d)); whether the person who approved on the platform is one, or whether the firm records that approval elsewhere, is the firm's. In a Tenant that reserves compliance a director who is a TenantAdmin approves nothing; a firm that wants its director to approve gives the director an account of the role (R3). |
| R22 | **`compliancePermissions` on the current user.** `GET /users/me` gains `compliancePermissions`, `true` or `false`: whether the caller holds the set of R8 at this request. It is returned to a TenantAdmin, an Adviser and a ComplianceOfficer, the roles of the client `adviser-portal`, and left out for a SystemAdmin and a Customer, whose reads stay as they are. It is one fact worked out by the function of R18, not a list of permissions: there is still no `GET /users/me/permissions` (identity-auth §4.1). The Adviser Portal paints from it (R24). `role` gains the value `complianceOfficer`, written as the other roles are. |

### 4.5 Entry points and seeds

| ID | Rule |
| --- | --- |
| R23 | **Adviser Portal, the role.** A ComplianceOfficer opens `/customers`, the tab Due diligence of a Customer with the five routes under it, `/reports` and `/profile`, and no other route: every other route gate shows `/forbidden`, as for a role it does not name. After sign-in the role lands on `/customers`. The nav shows two items, Reports in the group Overview and Customers in the group Customers and accounts. The Customers list is the one a TenantAdmin sees, over the whole firm, without the filter by Adviser, which lists the Advisers with a permission the role lacks, and without "New customer". The customer page shows the header and the one tab Due diligence, and `/customers/:id` opens it. On `/reports` the tabs Reports, Schedules and History show what the server lists, which is the register (R13); there is no tab Batches. Since the screening pages ([adviser-portal-due-diligence-screening.md](../adviser-portal/adviser-portal-due-diligence-screening.md); accepted 2026-12-17) the role also opens `/screening-hits`, `/customers/:id/due-diligence/screening` and `/customers/:id/due-diligence/parties/:partyId/screenings/new`, and the nav shows a third item, Screening hits, in the group Compliance. Since the review pages ([adviser-portal-due-diligence-review.md](../adviser-portal/adviser-portal-due-diligence-review.md); accepted 2026-12-17) the role also opens `/review-reasons` and `/customers/:id/due-diligence/review`, and the nav shows a fourth item, Review reasons, in the group Compliance. Since the company and trust pages ([adviser-portal-due-diligence-entities.md](../adviser-portal/adviser-portal-due-diligence-entities.md); accepted 2026-12-18) the role also opens `/customers/:id/due-diligence/parties/new`, `/customers/:id/due-diligence/parties/:partyId` and `/customers/:id/due-diligence/parties/:partyId/edit`. Since the identity check pages ([adviser-portal-due-diligence-identity-checks.md](../adviser-portal/adviser-portal-due-diligence-identity-checks.md); accepted 2026-12-18) the role also opens `/customers/:id/due-diligence/identity-checks/new` and `/customers/:id/due-diligence/verifications/:verificationId/link`. Since the pages of account monitoring ([adviser-portal-account-monitoring.md](../adviser-portal/adviser-portal-account-monitoring.md); accepted 2026-12-18) the role also opens `/monitoring-alerts`, `/monitoring-alerts/:id`, `/suspicion-records`, `/suspicion-records/new` and `/suspicion-records/:id`, the nav shows the items Alerts and Suspicion records in the group Compliance, and the header of the customer page has "Tell the firm". Since the reliance pages ([adviser-portal-due-diligence-reliance.md](../adviser-portal/adviser-portal-due-diligence-reliance.md); accepted 2026-12-18) the role also opens `/reliance-arrangements`, `/reliance-arrangements/new`, `/reliance-arrangements/:id`, `/reliance-arrangements/:id/edit` and `/customers/:id/due-diligence/verifications/:verificationId/records`, and the nav shows the item Reliance arrangements in the group Compliance. Since the account pages for the role ([adviser-portal-compliance-officer-accounts.md](../adviser-portal/adviser-portal-compliance-officer-accounts.md); accepted 2026-12-18) the customer page shows three tabs, Due diligence, Accounts and Bank accounts, read only, the role also opens `/customers/:id/accounts`, `/customers/:id/bank-accounts`, `/accounts/:id` with the tabs Holdings, Activity and Valuation, `/transactions/:id`, `/withdrawals/:id` and `/transfers/:id`, each read only, and the nav item Customers is current on them. With the advice pages ([adviser-portal-advice.md](../adviser-portal/adviser-portal-advice.md); [adviser-portal-advice-records.md](../adviser-portal/adviser-portal-advice-records.md); both accepted and landed 2026-12-23) the role also opens, read only: the tab Advice of a Customer, second of its four tabs, with the page of an assessment, the page of an advice record and the page of a version of the fact find; `/advice-records`, with the nav item Advice records in the group Customers and accounts; and on the tab Holdings of an account the block Portfolio and advice. The forms of those cuts show the role a sentence and send nothing. The role also opens `/advice-reviews` and the Review page of a Customer's advice, read only, and sees the nav item Advice reviews with its count ([advice-review.md](advice-review.md) R43 to R45; accepted and landed 2026-12-24). With the pages of disclosure ([adviser-portal-disclosure.md](../adviser-portal/adviser-portal-disclosure.md); accepted and landed 2026-12-24) the role also opens, read only, `/disclosure-statement` and the page of one version, with the nav item Disclosure statement in the group Firm setup, and the page of a Customer's disclosure and of a disclosure line. The form of a line shows the role a sentence and sends nothing. With the pages of a managed fund (accepted and landed 2026-12-27) the role also opens every route under `/managed-funds` but the forms ([adviser-portal-managed-funds.md](../adviser-portal/adviser-portal-managed-funds.md) FU30; [adviser-portal-fund-dealing.md](../adviser-portal/adviser-portal-fund-dealing.md) UD26; [adviser-portal-fund-charges.md](../adviser-portal/adviser-portal-fund-charges.md) FC16), `/dealing-instructions` and `/dealing-instructions/:id`, all read only, and the nav shows the group Managed funds with Funds and Unit dealing. With the pages of the pricing errors of a fund ([adviser-portal-fund-pricing-errors.md](../adviser-portal/adviser-portal-fund-pricing-errors.md) PE38; accepted and landed 2026-12-29) the role also opens, read only, the price check of a fund, the check of a day, the pricing errors and the page of one. With the pages of the income of a fund ([adviser-portal-fund-income.md](../adviser-portal/adviser-portal-fund-income.md) FI31; accepted and landed 2027-01-01) the role also opens, read only, `/fund-tax` and `/managed-funds/:id/tax` with its tabs and the page of a day, but not the form of the tax settings, and the nav shows Fund tax in the group Managed funds. With the pages of the tax of the unit holders ([adviser-portal-fund-tax.md](../adviser-portal/adviser-portal-fund-tax.md) FT32; accepted and landed 2027-01-01) the role also opens, read only, the tabs Attribution, Quarters and Unit holders of `/managed-funds/:id/tax`, the page of a day and of a quarter, and `/accounts/:id/fund-tax`, but not the form that records a payment. With the pages of the tax year of a fund ([adviser-portal-fund-tax-statements.md](../adviser-portal/adviser-portal-fund-tax-statements.md) TS39; accepted and landed 2027-01-01) the role also opens, read only, the tab Tax years of `/managed-funds/:id/tax` and the page of a tax year, and reads the files that were made, the return figures of a quarter and the IRD number of the fund. It makes no file, and it sees the state of an exit notice with no link, since it does not hold `reports.customer.read`. With the pages of the fund update ([adviser-portal-fund-update.md](../adviser-portal/adviser-portal-fund-update.md) UP37; accepted and landed 2027-01-01) the role also opens, read only, `/fund-updates`, `/fund-updates/:managedFundId` and `/managed-funds/:id/fund-updates` with its four tabs and the page of a quarter end, and it has the nav item Fund updates in the group Managed funds. It downloads a released fund update, and it makes, releases and withdraws none and opens none of the three forms. With the pages of the limits of a fund ([adviser-portal-fund-limits.md](../adviser-portal/adviser-portal-fund-limits.md); accepted and landed 2027-01-01) the role also opens, read only, `/fund-limits`, with the nav item Fund limits and no count, and `/managed-funds/:id/limits` with its three tabs, the page of a breach and the check of a day; the forms under it show `/forbidden`. |
| R24 | **Adviser Portal, the gates.** Every gate of the due diligence pages that asks "is this a TenantAdmin" for a thing behind a compliance permission asks `compliancePermissions` of the current user: the decision card and its two sentences (adviser-portal-due-diligence DD6, DD7), the columns and rows of a rating (DD8, DD21), the restrictions call and section (DD2, DD22), and the count on the nav item Customers with the line of "Waiting for someone" (DD24). A caller without the set, a TenantAdmin of a Tenant that reserves compliance among them, sees what an Adviser sees there today, and the page sends no call that would answer 403. Two gates ask "may this caller read the whole firm" and are shown to a TenantAdmin and to a ComplianceOfficer: "Who read this" (DD19) and the Customers list of R23. The two sentences read `You submitted this record. Another person decides.` for a holder who submitted, and `This record waits for a decision.` for a caller without the set. The register is offered on `/reports` by what `GET /reports` lists, with no gate of its own (adviser-portal-reports D132). |
| R25 | **Back Office, the people.** Three routes for a SystemAdmin, `/compliance-officers`, `/compliance-officers/new` and `/compliance-officers/{id}`, and a nav item "Compliance officers" under "Tenant admins". The pages are those of the TenantAdmins ([back-office.md](../backoffice/back-office.md), "TenantAdmins") with the calls of R5: the list takes a tenant picker over every Tenant with "All tenants", a search and the choice of enabled people only, and opens with the Tenant of `?tenantId=` chosen; the create form takes a Tenant from a picker over enabled Tenants, a name, an email address and a password; the detail page renames, disables and enables. A Tenant is shown by its name, with a link to its page; the email address and the Tenant cannot be changed. Under the create form stands "You choose the first password. Ask the person to change it at the first sign-in." The 400 of R7 is shown on the detail page with the server's sentence, and each other 400 at its field. The tenant detail gets a button "Compliance officers" beside "Tenant admins", which opens the list for that Tenant. The page contract is back-office.md, new rows BO37 and BO38 (§13). |
| R26 | **Back Office, reserving.** `/tenants/{id}` shows a group "Compliance" under the firm details: "Reserved for compliance officers", Yes or No. The edit form has one checkbox in that group, "Only compliance officers decide on due diligence", set from the item's `compliance.reserved`, and every `PUT /tenants/{id}` of the form carries `compliance` with the name, the reporting currency, `allowedCustodyModes`, `firmDetails` and `rowVersion`. Under the group stands "While this is on, firm administrators cannot approve due diligence records, and cannot read risk ratings, screening hits, alerts, suspicion records and due diligence files. Turning it off gives all of that to every firm administrator again." A 400 on `errors.Compliance` is shown at the group with the server's sentence. `/tenants/new` has no such group and sends no `compliance`: a new Tenant has no officer (R16). The group is on the detail page for the reason the custody modes are: `PUT /tenants/{id}` writes it with the name and the `rowVersion` the page holds. The page contract is back-office.md, new rows BO39 and BO40 (§13). |
| R27 | **No other entry point.** The Back Office tenant form still sends none of the other settings of a Tenant for due diligence, so a write from it leaves them as they are. Its TenantAdmins pages list TenantAdmins only. The Customer Portal does not change. The simulator does not change. No BFF allow-list changes: the Adviser Portal BFF proxies `/users`, `/tenants`, `/reports`, `/countries` and the other prefixes the role calls today, and filters by no role (bff-adviser-portal). The Back Office calls `webapi` itself, with the SystemAdmin's token. |
| R28 | **Seeds.** The seed base gains a fifth person of tenant `demo`: ComplianceOfficer `compliance-officer@localhost` (`Compliance Officer`), Active, with the password of the other people (changes rich-seed-outside-development R6). The `compliance` of every seeded Tenant stays `{ "reserved": false }`, so each TenantAdmin of a seed decides as before and no seed step changes. The rich seed gives the officer nothing to have done. |

### 4.6 Not in a log, and what stays

| ID | Rule |
| --- | --- |
| R29 | **Not in a log.** No log line, validation message or problem detail carries a password, a name or an email address of a compliance officer. The create and update commands and the list query are classes whose `ToString()` prints their type and nothing else, the search text of the list among it ([known issue](../known-issues/request-log-prints-record-requests.md)). A test proves it for a create, an update and a list with a search. |
| R30 | **What stays.** A ComplianceOfficer is never deleted; a disabled one keeps the name that decisions, actions on hits, closings, restrictions and files kept, and those rows do not change. No row of a due diligence record, of a screening, of an alert or of a suspicion record is written, changed or removed by this slice. A person who loses the set, by a change of the setting or by being disabled, keeps no read of what they wrote. |

Policies added: `compliance-officers.manage`, `due-diligence.manage`, `due-diligence.register`.

---

## 5. Domain

| Type | Kind | Notes |
| --- | --- | --- |
| `UserRole` | enum (changed) | Gains `ComplianceOfficer = 5` |
| `User` | aggregate (changed) | The role shape of R2: `TenantId` required, `AdviserId` null. `DisableComplianceOfficer(lastActiveWhileReserved)` holds R7. Nothing else is new: create, rename, enable and the events are those of every person |
| `Tenant` | aggregate (changed) | Gains `ComplianceReserved`. `Tenant.Create` gives `false`; `ReserveCompliance(hasActiveOfficer)` holds the first guard of R16; `ReleaseCompliance()` |
| `DueDiligenceRecord`, `ScreeningHit`, `DueDiligenceReviewReason`, `NoUpdateDecision`, `CustomerRestriction`, `MonitoringAlert`, `SuspicionRecord`, `DueDiligenceFileExport`, `BusinessRelationshipEnd`, `Report`, `ReportSchedule`, `ReportExecution` | — | Unchanged. Each keeps the person who acted by id and by name, whatever the role |

Invariants:

- A ComplianceOfficer has a Tenant and no Adviser.
- A Tenant that reserves compliance has at least one `Active` ComplianceOfficer. The two guards keep it (R7, R16); it is an Application rule, since a Tenant does not hold its people.
- A role holds all eight compliance permissions or none, under either value of the setting (R8).
- A ComplianceOfficer holds no permission that writes to an Account, a Transaction or a Customer (R9).

Domain events:

- None new. `UserActivated`, `UserCreated` and `UserDisabled` are raised as for every person.

Update [domain-model.md](../domain-model.md) in the same change.

---

## 6. Database

| Table | Change | Index / FK |
| --- | --- | --- |
| `Users` | alter. `CK_Users_RoleShape` is dropped and added again: `Role IN (0, 4)` with no Tenant and no Adviser; `Role IN (1, 2, 5)` with a Tenant and no Adviser; `Role = 3` with both | None new. The unique index of an email inside a Tenant covers the role |
| `Tenants` | alter. Add `ComplianceReserved bit NOT NULL`, with a default of `0`, so that every Tenant that exists gets `false` | None |
| The tables of due diligence, of account monitoring and of reports | none | — |

No table is added: the role is a value of a column, and its permissions are code.

Script: `database/schema/0092_compliance_role.sql`, or the next free number when it is built.

Update [database-design.md](../database-design.md) in the same change. Do not add EF migrations.

---

## 7. Application use cases

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Command | `CreateComplianceOfficer` (new) | id | R1, R5, R6 |
| Command | `UpdateComplianceOfficer`, `EnableComplianceOfficer` (new) | none | R1, R5 |
| Command | `DisableComplianceOfficer` (new) | none | R1, R5, R7 |
| Query | `GetComplianceOfficers`, `GetComplianceOfficerById` (new) | envelope; item | R1, R5 |
| Static | `RolePermissions` (changed) | `Has(role, policy, complianceReserved)`; `CompliancePermissions`, the eight names | R8, R9, R15, R18 |
| Service | `ICurrentUser.Holds(policy)` (new) | Whether the caller holds a permission at this request | R18 |
| Static | `ClientRoleAllowList` (changed) | `adviser-portal` takes the role | R4 |
| Static | `CustomerScope` (changed) | The whole Tenant for a holder of `customers.manage` or of `due-diligence.manage` | R11 |
| Query, Command | The requests behind the routes of R10 (changed) | as today | The third name; no other change |
| Static | `ReportPermissions` (new) | The permission of a report to request and to read: its own, or the two of its scope | R13 |
| Query, Command | `GetReports`, `RequestReport`, the schedule commands and reads, `GetReportExecutions`, `GetReportExecution`, `DownloadReportResult` (changed) | as today | R13: the permission of the report, and who sees a row of the register |
| Command | `CreateTenant`, `UpdateTenant`; the tenant reads (changed) | as today | R14, R16 |
| Query | `GetCurrentUser` (changed) | its item with `compliancePermissions` | R22 |
| Seed | The people of the seed base | — | R28 |

The people use cases are in `src/Application/Users/`, beside those of a TenantAdmin; the tenant ones in `src/Application/Tenants/`; the permission of a report in `src/Application/Reports/`. The feature partitions are `Users`, `Tenants`, `DueDiligence`, `AccountMonitoring` and `Reports`, and, for the reads of R12, `Accounts`, `Transactions`, `Withdrawals`, `NominatedBankAccounts` and `InKindTransfers`; the allow-list is proved in the folder `Identity/` of the functional tests. `RolePermissions` is shared code that every feature calls: the last commit of the slice runs every test project in full.

Where each rule lives:

| Rule | Where |
| --- | --- |
| The shape of the role and the guard of the last officer (R2, R7) | `User` in Domain; `DisableComplianceOfficer` counts the Active officers of the Tenant and reads its setting |
| What each role holds, and the set (R8, R9, R15) | `RolePermissions`. The one place a grant is written |
| The Tenant in the question (R18) | `ICurrentUser.Holds`, implemented where the current user is resolved, with the Tenant that resolution already loads. `PermissionHandler` and `AnyPermissionHandler` ask it. A handler that asked `RolePermissions.Has(role, policy)` asks it too; the compiler names each one, since the two-argument form is gone |
| The whole Tenant or the assigned Customers (R11) | `CustomerScope`, the one function every `/users/customers/{customerId}` route loads its Customer through |
| The permission of the register and the visibility of its rows (R13) | `ReportPermissions`, asked by the report requests and reads in the place of `ReportScopes.ReadPolicy` and `CreatePolicy`; `ReportExecutionVisibility` and the schedule reads give a row of a Tenant-scoped report to a holder of its permission, where they said "a TenantAdmin" |
| The two guards of the setting (R7, R16) | `Tenant.ReserveCompliance` with the count that `UpdateTenant` passes; `User.DisableComplianceOfficer` |
| `compliancePermissions` (R22) | `GetCurrentUser`, by `ICurrentUser.Holds` for one name of the set; the test of R8 makes one name enough |
| No value in a log (R29) | The commands and the list query are classes |

No port and no job. IdentityHost changes by the allow-list only.

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| GET | `/users/compliance-officers` | `compliance-officers.manage` | 200 envelope (R5) | 400 / 401 / 403 |
| GET | `/users/compliance-officers/{id}` | the same | 200 item | 401 / 403 / 404 |
| POST | `/users/compliance-officers` | the same | 201 `{ id }` | 400 / 401 / 403 / 404 |
| PUT | `/users/compliance-officers/{id}` | the same | 204 | 400 / 401 / 403 / 404 / 409 |
| POST | `/users/compliance-officers/{id}/disable` | the same | 204 (R7) | 400 / 401 / 403 / 404 / 409 |
| POST | `/users/compliance-officers/{id}/enable` | the same | 204 | 400 / 401 / 403 / 404 / 409 |

Changed:

| Method | Route | Change |
| --- | --- | --- |
| GET | `/users/me` | `compliancePermissions`; the role `complianceOfficer` (R22) |
| GET | `/users/customers`, `/users/customers/{id}` | Also `due-diligence.manage`, with the whole Tenant (R10, R11) |
| every | The routes under `/users/customers/{customerId}/due-diligence` that take `customers.manage` or `customers.manage-own` | Also `due-diligence.manage` (R10) |
| GET | `…/due-diligence/documents/{documentId}/reads`, `/users/customers/{customerId}/relationship-ends` | `customers.manage` or `due-diligence.manage` (R10) |
| GET, POST | `/review-reasons`, `/monitoring-alerts` (the alert by hand), `/users/customers/{customerId}/account-activity` | Also `due-diligence.manage` (R10) |
| every | The routes behind one of the seven permissions of the roadmap | No change of policy. A TenantAdmin of a Tenant that reserves compliance → 403; a ComplianceOfficer is taken (R15) |
| POST, GET | `/reports`, `/reports/request`, `/reports/schedules`, `/reports/executions`, `…/download` | For the report `due-diligence-register`: `due-diligence.register` (R13) |
| GET | The reads behind `accounts.read`, `transactions.read`, `withdrawals.read`, `nominated-bank-accounts.read` and `in-kind-transfers.read` | A ComplianceOfficer is taken, with the whole Tenant (R12) |
| POST, PUT, GET | `/tenants`, `/tenants/{id}`, `/tenants/by-code/{code}` | `compliance` (R14, R16) |
| GET | `/users/me/due-diligence` and every read a Customer can call | None |

List envelope: `{ items, page, pageSize, totalCount }`; page default 1, pageSize default 20, max 100.

### 8.1 Bodies

A compliance officer, `POST /users/compliance-officers`, and an item of the list:

```json
{ "tenantId": "<tenant publicId>", "name": "Morgan Reid", "email": "morgan@north.example", "password": "<at least 8 characters>" }
```

```json
{
  "id": "<publicId>",
  "tenantId": "<tenant publicId>",
  "name": "Morgan Reid",
  "email": "morgan@north.example",
  "status": "active",
  "isActive": true,
  "rowVersion": "<opaque>",
  "created": "2027-02-01T21:14:00Z"
}
```

The new fields of `GET /users/me`, for a ComplianceOfficer:

```json
{ "role": "complianceOfficer", "compliancePermissions": true }
```

The tenant item gains, and a tenant write may send:

```json
{ "compliance": { "reserved": false } }
```

### 8.2 Errors

| Case | Answer |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| A TenantAdmin, an Adviser, a ComplianceOfficer or a Customer on a route of `/users/compliance-officers` | 403 |
| A ComplianceOfficer on a route behind a permission R9 does not name | 403 |
| A TenantAdmin of a Tenant that reserves compliance on a route behind a compliance permission | 403 |
| A caller of a disabled Tenant | 403 |
| An unknown id on a people route, or the id of a person of another role | 404 |
| For a ComplianceOfficer: a Customer, an Account or a row of one of another Tenant; an unknown id | 404, not 403 |
| An execution or a schedule of the register, for a caller of the Tenant without `due-diligence.register` | 404 |
| A create with a `tenantId` that is unknown | 404 |
| A create for a disabled Tenant | 400 `disabled`, `target=tenant` |
| A create or an update with a field of a wrong shape, or an email address in use in the Tenant | 400, at its field, as tenant-admins |
| Disable of the last Active officer of a Tenant that reserves compliance | 400 `errors` (R7) |
| `compliance` of a wrong shape on a tenant write; `"reserved": true` for a Tenant with no Active officer | 400 `errors.Compliance` |
| A `rowVersion` that is stale | 409 |
| Any field a rule does not name | 400 |

No problem code is new. No message repeats a value that was sent (R29).

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these rules.

---

## 9. UI

| Portal | Page | Change |
| --- | --- | --- |
| Adviser Portal | The route gates and the nav | The role, with two items (R23). Contract: adviser-portal-nav-groups, "Groups" and NG2 |
| Adviser Portal | `/customers`, the customer page, the tab Due diligence and its five pages | The role, and the gates by `compliancePermissions` (R23, R24). Contract: adviser-portal-due-diligence DD1, DD2, DD6 to DD8, DD19, DD21, DD22, DD24 |
| Adviser Portal | `/reports` | The role; the register by what the server lists (R23, R24). Contract: adviser-portal-reports D132 |
| Back Office | `/compliance-officers`, `/compliance-officers/new`, `/compliance-officers/{id}`; the nav; a button on `/tenants/{id}` | The people pages (R25). Contract: back-office.md BO37, BO38 |
| Back Office | `/tenants/{id}` | The group Compliance (R26). Contract: back-office.md BO39, BO40 |

Nothing else in this slice. What the pages of today give the role: the Customers list with the state of each record and its filters, the record with its evidence and copies, submit, return, approve and decline, the restriction, and the register. What they do not give is what no role has a page for yet, and what an officer does over the API until the portal spec of KY5 to KY11 lands: the enhanced part, screenings and hits, review reasons and the no-update decision, companies and trusts, identity checks, alerts and suspicion records, the file and the end of a relationship. That spec draws its pages for a holder of the compliance permissions and not for a role, and adds for the officer the pages of an account and of what moved on it (R12). Those pages are [adviser-portal-compliance-officer-accounts.md](../adviser-portal/adviser-portal-compliance-officer-accounts.md) (accepted 2026-12-18), the ninth of the portal specs.

The Back Office pages are all a SystemAdmin needs for this slice. The other settings of a Tenant for due diligence still have no Back Office page (R27).

### 9.1 Seeds, fixtures and hosting

- **The script** runs with the schema applicator on the next start of `webapi` or `worker`. No person is created by it, and every Tenant gets `false`.
- **The seed base.** One person more in tenant `demo` (R28). On a database the seed base has already run on, the next run adds the missing person, as it adds every missing person today (rich-seed-outside-development R6).
- **`TestSeed`, the demo seed and the rich seed.** No change but the person: no Tenant of a seed reserves compliance, so each decision of the rich seed is the demo TenantAdmin's as before.
- **Functional fixtures.** No helper of another slice changes: a Tenant of a test does not reserve compliance unless the test says so. Two new helpers: `ComplianceFixture.OfficerAsync(tenant)` creates an officer over `POST /users/compliance-officers` as the SystemAdmin, signs the person in through OpenID Connect on `adviser-portal` and returns the id and the access token, and `ComplianceFixture.ReserveAsync(tenant)` writes the setting over `PUT /tenants/{id}`.
- **The showcase.** It gets the person when the operator runs the rich seed again, and keeps `false`. Only the owner signs in there.
- **Hosting.** No setting, no AppHost resource, no secret, no queue. `identity`, `webapi` and `worker` share the allow-list and the role table through Application, so the three are deployed together, as every release is.

---

## 10. Tests

Suggested layout; the tests are the executable form of §4.

| Project | Where | Assert |
| --- | --- | --- |
| Domain.UnitTests | `Entities/UserComplianceOfficerTests`, `Entities/TenantComplianceTests` | R2: the role with a Tenant and no Adviser; without a Tenant and with an Adviser refused. R7: the last Active officer of a reserving Tenant is not disabled; another one is. R16: reserve with and without an officer; release always |
| Application.UnitTests | `Common/Security/RolePermissionsTests` (extended) | R8: for every role and both values of the setting, the eight are held together or not at all. R9: the sixteen permissions of the role, name by name, and no other. R15: a TenantAdmin holds the eight with `false` and none with `true`, and every other permission under both; no other role changes with the setting. With R8, the test of due-diligence-file-and-register R18 still holds: `due-diligence.file` only with the four it reads through, under both values |
| Application.UnitTests | `Common/Security/ClientRoleAllowListTests` (extended); the validators of the people commands; `Reports/ReportPermissionsTests` | R4: the role on `adviser-portal` and on no other client, in the list. Each 400 of §8.2 at its field. R13: the register names its permission; every other report the two of its scope |
| Application.FunctionalTests | `Users/ComplianceOfficerTests` | R1, R5 to R7: create, get, list with each filter, rename, disable, enable; a second person with the same email in the Tenant → 400; a create for a disabled Tenant → 400 `disabled`; a TenantAdmin, an Adviser, a ComplianceOfficer and a Customer → 403 on the six routes; no Bearer → 401 not 302; the id of a TenantAdmin → 404; `rowVersion` 409; the last officer of a reserving Tenant → 400 and still Active; the tokens of a disabled officer are revoked |
| Application.FunctionalTests | `Users/ComplianceOfficerScopeTests` | R9 to R12: the officer lists and reads every Customer of the Tenant, a Disabled one and one of each Adviser; create, update, disable and enable of a Customer → 403; the tax profile routes → 403; the reads of an end → 200 and the two writes → 403; the reads of an Account, its Transactions, a withdrawal, a bank account and a transfer → 200, and a write of each → 403; the two-tenant fixture → 404 on each read that takes an id |
| Application.FunctionalTests | `DueDiligence/ComplianceOfficerDueDiligenceTests` | R8, R10, R19: the officer saves a record, records a document and a verification, submits, and is refused the decision on what they submitted; decides what an Adviser submitted, at both levels; makes a no-update decision; reads the rating and the reads of a document; marks a match, and a match on a sanctions list sets a restriction in the officer's name; proposes "not a match" and a second officer confirms; restricts and lifts; makes a file; the two-tenant fixture → 404 |
| Application.FunctionalTests | `AccountMonitoring/ComplianceOfficerMonitoringTests` | R8, R10: the officer raises an alert by hand, reads and closes alerts, opens and decides a suspicion record, and reads `monitoring` on the tenant item |
| Application.FunctionalTests | `Tenants/TenantComplianceTests`, `DueDiligence/ReservedComplianceTests` | R14 to R17: create without the field and with `false`; `true` on create and on a Tenant with no officer → 400; `true` with an officer; update without the field. Then, in a reserving Tenant: a TenantAdmin → 403 on one route of each compliance permission, and their reads leave out the rating, the three fields of a screening, the next review day and `monitoring`; the same TenantAdmin still saves a record, submits, creates a Customer and approves a withdrawal; a submission a TenantAdmin submitted before is decided by an officer; a hit a TenantAdmin proposed before is confirmed by an officer; a suspicion record a TenantAdmin opened is read by the officer and → 403 for its author; back to `false`, the TenantAdmin reads all of it again; no outbox row was written by the tenant write |
| Application.FunctionalTests | `Reports/DueDiligenceRegister/RegisterPermissionTests` | R13: the officer requests, schedules, lists and downloads the register, and sees no other report; a TenantAdmin does while `reserved` is `false`; in a reserving Tenant a TenantAdmin → 403 on a request and a schedule and 404 on an execution and a schedule made before, and still reads the bank reconciliation report; a schedule a TenantAdmin made runs after the change |
| Application.FunctionalTests | `Users/CurrentUserComplianceTests`; the log test of the people commands | R22: `compliancePermissions` for each of the three roles under both values, and no such field for a SystemAdmin and a Customer. R29: no captured line holds the name, the email address, the password or the search text |
| Application.FunctionalTests | `RichSeed/` (extended), `ShowcaseSeed/` (the full run only) | R28: the fifth person; a second run adds none |
| Infrastructure.IntegrationTests | All of it (the change touches `database/schema/`); `AppliedSchema/ComplianceRoleSchemaTests` | The check constraint takes role 5 with a Tenant and no Adviser and refuses it without a Tenant or with an Adviser; `ComplianceReserved` is `0` on the Tenants the script met; the seed base's fifth person |
| Application.FunctionalTests | `Identity/ClientAllowListTests` (extended) | R4: an officer completes authorization on `adviser-portal` with the firm's code, and gets the uniform failure on `customer-portal` and `back-office`; a disabled officer gets none |
| Application.FunctionalTests | `BackOffice/BackOfficeComplianceTests` | R25, R26 (BO37 to BO40): the list sends the tenant, the search and `enabledOnly`, and opens with the Tenant of the query; create sends the four fields and shows a 400 at its field; rename, disable and enable send the `rowVersion`; the sentence of R7 is shown; a Tenant is shown by its name; the nav item and the button of the tenant detail; the checkbox follows the item, save sends `compliance` with the other fields of the form, and a 400 on `errors.Compliance` is shown at the group; the new tenant form sends no `compliance`; another role is shown `/forbidden` |
| Adviser Portal tests | `app/router`, `layouts/ShellLayout`, `features/customers`, `features/dueDiligence`, `features/reports` | R23, R24: the role's two nav items and its landing page; `/forbidden` on a route it does not open; the customer page with the one tab; the decision card, the rating rows, the restriction section and the nav count follow `compliancePermissions` for a TenantAdmin with `true` and with `false` and for the officer, and a caller without the set sends no call that would answer 403; "Who read this" for a TenantAdmin and for the officer; the two sentences |

No Simulator.Tests: the simulator does not change. The new functional fixtures are `[Parallelizable]`: each makes its own Tenants and people.

---

## 11. Locked in this spec

A dated amendment of [ADR 0013](../adr/0013-roles-authorization-single-user-table.md), "Amendment 2026-12-17", written with the acceptance: the sixth role, who creates it, and the third input of `RolePermissions`. Its decision stands: product-defined roles, named policies, role → permission in code, scope checks in the handler, one `Users` table. [custodial-roadmap.md](../roadmaps/custodial-roadmap.md) D5 stands too: this is a compliance role, and operations work inside a Tenant stays with the TenantAdmin.

| Item | Lock |
| --- | --- |
| The role | `ComplianceOfficer` (`UserRole = 5`); a person of one Tenant; created by a SystemAdmin; signs in on `adviser-portal` |
| The compliance permissions | Eight, held all together or not at all: the seven of the roadmap and `due-diligence.register`. A ninth, `reliance-arrangements.manage`, joins the set with [due-diligence-reliance.md](due-diligence-reliance.md) (accepted and landed 2026-12-17) |
| What the role holds | The eight; `due-diligence.manage`; `tenants.read`, `users.me`; five reads of accounts and what moves on them |
| `due-diligence.manage` | Read every Customer of the Tenant and prepare any record; no write of a Customer |
| The register | `due-diligence.register` in the place of `reports.tenant.*`, for this report only |
| Reserved compliance | `compliance.reserved` on the Tenant, `false` to start, written by a SystemAdmin; while `true` a TenantAdmin holds none of the eight |
| Guards | Reserving needs an Active officer; the last Active officer of a reserving Tenant is not disabled |
| The permission function | `RolePermissions.Has(role, policy, complianceReserved)`; a request asks `ICurrentUser.Holds` |
| The current user | `compliancePermissions` on `GET /users/me`, for the roles of `adviser-portal` |
| Back Office | Pages for the compliance officers of a Tenant; `compliance.reserved` as a checkbox on the tenant detail, and not on the new tenant form |
| Script | `0092_compliance_role.sql` |
| Tables, events, ports, jobs, queues, problem codes | None |

### What was read for this spec

Read on 2026-12-17 from local copies (roadmap §11, S1, S18, S22): of the Anti-Money Laundering and Countering Financing of Terrorism Act 2009 as at 1 July 2026, section 56 in full, the definition of a senior manager in section 5(1), section 46 in full, section 26(2) and the first two paragraphs of section 57(1); of the AML/CFT (Requirements and Compliance) Regulations 2011 as at 19 May 2026, regulation 12AB(3) and question 2.4 of Schedule 2; of the Department of Internal Affairs' "AML/CFT Programme Guidance", paragraphs 196 to 205 with its check list W, and its check list T again; of its "User Guide: Annual AML/CFT Report", version 4, June 2021, the guidance on question 2.4. The platform records; the firm decides what its own programme needs (roadmap P1).

| What this spec does | What was read |
| --- | --- |
| A role for the person who does the firm's compliance work (R2, R9) | Section 56(2): a reporting entity "must designate an employee as an AML/CFT compliance officer to administer and maintain its AML/CFT programme". The programme guidance, paragraph 201: for a larger firm "a dedicated compliance officer and in some circumstances, a wider compliance team, will be required" |
| The role may be held by several people, and is not the designation (R3) | Paragraph 197: "Your compliance officer, and your wider AML/CFT compliance team". Check list W: a firm should "clearly outline the responsibilities of the compliance officer (including delegated functions to other persons or teams with AML/CFT compliance responsibilities) and their reporting line in your programme" |
| A TenantAdmin may keep the set, and a small firm needs no second role (R15, the starting value of R14) | Paragraph 201: "Depending on the size of your reporting entity, the compliance officer can carry out other duties not related to AML/CFT compliance. It does not have to be a stand-alone position" |
| No mark of a senior manager, and no claim that one approved (R21) | Section 56(4): the officer "must be a senior manager or report to a senior manager". Section 5(1): a senior manager is a director, a person in a comparable position, or "any other person who occupies a position within a reporting entity that allows that person to exercise an influence over the management or administration of the reporting entity". Paragraph 200: "Your programme should set out which positions in your organisation are 'senior managers'". Section 26(2)(a): for a politically exposed person the firm "must have senior management approval for continuing the business relationship". Regulation 12AB(3)(d): "obtaining senior management approval for transactions or to continue the business relationship". Who holds such a position is in the firm's programme, not on the platform |
| A firm can keep the readers of a suspicion record to the people whose work it is (R15) | Section 46(2)(c): a firm discloses a suspicious activity report, and what would show that one exists, to "an officer or employee of the reporting entity, for any purpose connected with the performance of that person's duties". Section 46(6): such a person passes it on only to another of that kind, for the performance of their duties or for legal advice. Check list T: "there should be controls relating to access of sensitive or confidential information for each customer, such as for copies of previous SARs or written findings of examinations" |
| The officer reads every record and the account activity of every Customer (R10 to R12) | Check list T: "all records related to a particular customer are readily accessible/centrally stored for ease of review as part of ongoing CDD and account monitoring requirements". Section 31, as due-diligence-review and account-monitoring read it: a firm reviews "account activity and transaction behaviour" |
| No field of the Tenant for the designated officer (point 2) | Schedule 2, question 2.4: "AML/CFT compliance officer (full name)", with a telephone number and an email address. The user guide: "the person designated as an AML/CFT compliance officer under section 56 of the Act". One name, which the firm types into its report |
| No notice when an officer changes (§2) | Paragraph 202, the Department's view: a firm should "notify the Department of any changes to your compliance officer and provide their updated contact details" |

Not read for this spec: sections 57(1)(a) and (b) past their first lines, on the vetting and the training of the officer; section 56(3) and (5) for a firm with no employees and for a partnership, beyond their words; the supervisor's audit guidance, for what an auditor asks about access to records; any rule made under section 156B; principles 5 and 11 of the Privacy Act again, for who inside an agency may read what it holds. Not checked: whether a later version of the Act, of the regulations or of the guidance exists, and where the bill of the roadmap's S21 stands; as introduced, the parts of it this roadmap read do not touch section 56. The legislation site refuses a fetch, so these need a person.

### Points confirmed

Each point states the recommendation and the alternative. Nineteen were confirmed as recommended on 2026-12-17. Point 17 was decided on that day by its alternative: the Back Office gets its pages in this slice.

1. **One role with a fixed set, in code** (R2; roadmap Q23). Recommended. A grant per person is a second authorization model, with a table, a page to write it and a history of who gave what to whom; and the specs before this one found that the seven are not seven switches. Alternative: permissions that a SystemAdmin or a TenantAdmin grants to a named person.
2. **The name `ComplianceOfficer`, with no claim, and no field for the designated officer** (R3). Recommended: the word a firm uses for the work, said plainly to be the role of an account and not the designation of section 56. The firm knows whom it designated and types that name into its annual report; nothing on the platform would read the field. Alternatives: a neutral name such as `Compliance`; or `compliance.designatedOfficer` on the Tenant, printed in the header of the register.
3. **A SystemAdmin creates the officer, as a TenantAdmin is created** (R5, R6). Recommended: without invitation the creator knows the first password, so an officer that a TenantAdmin creates is a second sign-in of that TenantAdmin, and reserving compliance would keep nothing from them. Its cost: a firm asks the platform operator for each officer. Alternative: a TenantAdmin creates officers with `advisers.manage` or a permission like it, and the gap is named in the known issue.
4. **The role signs in to the Adviser Portal** (R4, R23). Recommended: the tab Due diligence and the register are there, and a third portal for two nav items is a host, a client and a BFF. Alternative: a portal of its own, when the pages of KY5 to KY11 are drawn.
5. **The compliance permissions are one set** (R8). Recommended: every rule that needed two of them together is then met by every holder, and one test holds it. Its cost: every officer reads suspicion records and approves at the enhanced level; a firm that wants fewer readers of one of them gives the role to fewer people. Alternative: two sets, for example the decisions and the monitoring, with the pairs the earlier specs found written as rules.
6. **A setting of the Tenant reserves the set; it starts as `false`** (R14, R15; roadmap Q24). Recommended: a firm with one administrator works as today, no seed and no fixture changes, and a firm with a compliance person gets fewer readers by one write. Its cost: what a TenantAdmin holds depends on the Tenant, which is the amendment of ADR 0013. Alternatives: a TenantAdmin always keeps the set, so the role only adds a person and "fewer readers" is not true; a TenantAdmin never holds it, so every firm needs an officer before its first approval; or reserved by itself as soon as a Tenant has an Active officer, with no setting.
7. **Two guards, and no history of the setting** (R7, R16). Recommended: a firm that reserves compliance always has a person who can decide; the Tenant row keeps when it was last written, and no more. Alternatives: no guard, as the last TenantAdmin of a Tenant is disabled without a count (tenant-admins R11); or the time and the person of each change of `reserved` on the tenant item.
8. **The officer reads every Customer and prepares records, with `due-diligence.manage`** (R10, R11). Recommended: an officer who decides must read the record and its copies for every Customer, and in many firms the compliance person verifies the identity; the four-eyes rule keeps the person who submitted from deciding. Alternatives: `customers.manage` for the role, which also creates and disables Customers and assigns Advisers; or a permission that reads and does not write, so that only the Adviser and a TenantAdmin prepare.
9. **The officer reads the ends of a business relationship and states none** (R10). Recommended: the end follows the closing of the accounts, which the firm's administration does, and the officer reads the day and the note that the file prints. Alternative: `due-diligence.manage` on the two writes too.
10. **Five reads of accounts and of what moves on them** (R9, R12). Recommended: they are the facts the monitoring rules read, and an officer who cannot open the withdrawal behind an alert judges it from its detail alone. Its cost: `accounts.read` is wide, and gives the role the net worth of the firm. Alternative: none of the five; the role reads the detail of an alert and the account activity of 365 days.
11. **The register takes `due-diligence.register`** (R13). Recommended: it prints every rating, and behind `reports.tenant.*` a TenantAdmin of a reserving Tenant would read them all, while an officer with `reports.tenant.*` would read the fee income of the firm. Alternative: the register stays a Tenant-scoped report like the others, and the role gets `reports.tenant.read` and `reports.tenant.create`.
12. **No permission of its own for the evidence, for an identity check or for the no-update decision** (R8, R10; due-diligence-evidence point 17; due-diligence-identity-checks §2; due-diligence-review point 20). Recommended: the copies are read by the people who read the Customer, as roadmap Q9 has it, and the no-update decision belongs to the people who approve. Alternative: `due-diligence.evidence.read` and `due-diligence.review`, each given to the roles that hold its work today.
13. **No recorded read of a hit, an alert or a suspicion record** (§2; due-diligence-screening point 16; account-monitoring point 19). Recommended for this slice: the readers get fewer by the setting, and a record of reads is a table and a rule per read. Alternative: each read of a suspicion record written as a row, as a read of a copy is.
14. **No mark of a senior manager** (R21; due-diligence-enhanced R3). Recommended: who is one is in the firm's programme, and a flag that a SystemAdmin sets would read as the platform's word for it. Alternative: `seniorManager` on a ComplianceOfficer, and `due-diligence.approve-enhanced` only with it.
15. **The settings stay with the SystemAdmin** (§2). Recommended for this slice: a setting that a person of the firm writes needs a record of who changed a threshold and when, a page, and a decision on the two connections, which name hosts the platform configures. It is a slice of its own, with the Back Office and portal pages of the settings. Alternative: `PUT` of the five settings and the risk ratings by a holder of the compliance permissions, in this slice.
16. **`compliancePermissions` on the current user** (R22). Recommended: the portal asks the server one fact, and the rule of who holds the set is in one place. Alternative: the portal works it out from the role and from `compliance.reserved` of the tenant item.
17. **The Adviser Portal gets the role and the gates, and nothing new to look at; the Back Office gets the pages of the people and the switch** (R23 to R27). Decided on 2026-12-17, and not as first recommended. Without the gates a TenantAdmin of a reserving Tenant sees a decision card that answers 403, so they belong to this slice. The first recommendation left the Back Office out, with an officer created and compliance reserved over the API only; the decision is that a SystemAdmin has a page for both: the pages of compliance officers, as a copy of the TenantAdmins pages, and `compliance.reserved` as a checkbox on the tenant detail. The pages of KY5 to KY11 in the Adviser Portal, and the other settings of a Tenant in the Back Office, stay specs of their own.
18. **The permission function takes the Tenant's setting, by an amendment of ADR 0013** (R18). Recommended: still two fixed maps in code, chosen by one boolean, and asked through the caller. Alternative: a second role, `FirmAdmin`, without the set, so that a function of the role alone stays; reserving then means changing the role of each TenantAdmin, which ADR 0013 forbids.
19. **One seeded officer, and no seeded Tenant reserves compliance** (R28, §9.1). Recommended: the showcase shows the role, and every seed and fixture decides as before. Alternative: the demo tenant reserves compliance and the rich seed decides as the officer.
20. **The names** (§5, §8). Recommended: `ComplianceOfficer` and `/users/compliance-officers`; "compliance permissions"; "reserved compliance", `compliance.reserved`; `due-diligence.manage`, `due-diligence.register`, `compliance-officers.manage`; `compliancePermissions`; the file `compliance-role.md`.

Three glossary terms are new, accepted with this spec, in [glossary.md](../glossary.md): **ComplianceOfficer**, **Compliance permissions** and **Reserved compliance**.

### Found while writing

- **The register would have leaked.** KY11 put the Due Diligence Register behind `reports.tenant.*` and said why that was safe: one role held everything (R33 there). A split that moved the seven permissions and left the report alone would have left every rating and every mark of a match with every TenantAdmin, in a PDF. R13 is the eighth permission for that reason.
- **`customers.manage` is also the switch of the scope.** The function that loads a Customer gives the whole Tenant to a holder of `customers.manage` and the assigned Customers to everyone else. A role without that permission would have been an Adviser with no Customer, and every read would have answered 404. R11 says what the switch is.
- **The portal asks for the role, not for a permission.** The decision card, the rating rows and the restriction section are shown to a TenantAdmin by role. With a setting that changes what a TenantAdmin holds, the role alone no longer says it, which is why R22 gives the portal one fact.
- **A sentence of an error names "a firm administrator".** The detail of `customer_restricted` says who can lift the restriction. In a Tenant that reserves compliance that is wrong, so R20 changes four words of an accepted rule.
- **`accounts.read` is wide.** It opens the accounts, and with them the net worth and the performance of a Customer and the net worth and the funds under management of the firm. There is no narrower read. An officer is an employee of the firm, and the figures are no secret of a Customer from the firm; a firm that minds takes point 10's alternative.
- **Reserving narrows the known issue without closing it.** For a decision and for a hit the second person is then an account that no TenantAdmin made. The SystemAdmin made it and knew its first password, nothing asks the officer to change it, and two officers may be one human. The rule still compares ids.
- **One officer cannot say "not a match".** The confirmation takes a second holder. A firm that reserves compliance with one officer has hits that wait and, with them, approvals. The guard of R16 asks for one officer, because one is enough to decide; the spec says the rest in words.
- **A director who is the senior manager approves nothing in a reserving Tenant.** The firm's directors are its TenantAdmins in most small firms, and the law's "senior management approval" is theirs to give. The firm gives a director a second account of the role, with a second email address, or records that approval outside the platform.
- **A TenantAdmin of a reserving Tenant still reads a good deal.** The particulars, the documents with their full numbers and their copies, who read them, the notes of the ends they stated, that a Customer is restricted, that a record is due for review, the level of an approval and who decided. Roadmap Q9 put the first two levels with the people who read the Customer, and this slice moves the third only.
- **A person who loses the set loses what they wrote.** A TenantAdmin who set a restriction or opened a suspicion record before the firm reserved compliance cannot read its reason or its grounds afterwards. That is the point of the setting, and the first thing such a person will ask about.
- **Turning the setting off is the larger disclosure.** One write gives every TenantAdmin of the firm every suspicion record. Only a SystemAdmin writes it, nothing records why, and the Tenant row keeps only the time of its last write.
- **The no-update decision is safe by the set.** due-diligence-review found that a person who approved without `due-diligence.screen` would close a reason they cannot read. With one set every holder reads every kind, and the case cannot arise; a later split of the set would bring it back.
- **Two accounts need two email addresses.** An email address is unique inside a Tenant across every role, so a director with an account of each role uses two.
- **A search text of a people list is logged today.** The lists of TenantAdmins, Advisers and Customers are records with a search field (known issue). The list of this slice is a class; the three others stay as they are.
- **The pages that follow should gate by the set.** The portal spec of KY5 to KY11 is not written. If it draws its pages for "a TenantAdmin", they are wrong on the day a firm reserves compliance; R24 gives it the fact to ask.
- **The role table of api-design has a column per role and no place for "it depends".** With this slice the TenantAdmin's cell of eight rows carries a mark that points to the setting.

### Found while building

- **The officer's `/reports` reads the Tenant scope.** The Adviser Portal asks `GET /reports?scope=Tenant`, and the schedules and the history of that scope, for a ComplianceOfficer, and not the Book scope that it asks for an Adviser: the role holds no `reports.book.*` (R9), and the Book call would answer 403. The description under the heading reads "These run for the firm." for the role.
- **The Customers list and the customer page of the role.** On the Customers list the officer has no filter by Adviser and the column Adviser is left empty, as the role reads no Adviser: `GET /users/advisers` takes `advisers.manage`. The customer page hides Edit and Disable for the role. `/customers/new`, `/customers/:id/edit` and the forms of a new account and of a new bank account are gated to the TenantAdmin and the Adviser, and so are the tabs other than Due diligence (R23).
- **The portal's notice still names a firm administrator.** Under a restricted Customer the Adviser Portal still reads "A firm administrator can lift the restriction." for every caller without the compliance permissions, as adviser-portal-due-diligence DD22 says for what an Adviser sees. The server's detail of `customer_restricted` ends `The firm can lift the restriction.` (R20). The portal's sentence was not changed, because no rule names it; it is in "Still open".
- **The word test of the due diligence pages.** The portal's test of the words of those pages (adviser-portal-due-diligence DD28) refuses the word "compliance" in their sources, so the code comments there name "the role ComplianceOfficer" and `KY15 R24`. `holdsCompliancePermissions(me)` in `features/session/roles.ts` reads `compliancePermissions` of the current user, and every gate of R24 asks it.
- **A row of the register answers 404.** A caller of the Tenant without `due-diligence.register` gets 404 for an execution and a schedule of the register on a read, a download, a change and a disable of the schedule (R13); a caller without the permission of any other report still gets 403 for its rows, as before. `ReportExecutionVisibility` gives a row of a Tenant-scoped report to whoever passed the permission of its report. The Customer check of a download runs for Customer-scoped reports only; before, it ran for every report but a Book one for a caller who is not a TenantAdmin, which was the same while only the TenantAdmin read the Tenant scope.
- **One question, with the Tenant.** `ReviewReasonAccess.Readable(UserRole)` was removed with the two-argument `RolePermissions.Has`, and every reader asks `ICurrentUser.Holds` (R18). `RolePermissions` keeps the eight in one set, `Compliance`, and takes it away from the TenantAdmin when `complianceReserved` is `true`.
- **`compliancePermissions`** on `GET /users/me` is worked out from `due-diligence.approve`, one name of the set, which the test of R8 makes enough, and is left out (a JSON null is not written) for a role outside the allow-list of `adviser-portal` (R22).
- **The fixtures go through the routes.** `ComplianceFixture.OfficerAsync` creates the officer over `POST /users/compliance-officers` as the SystemAdmin and signs the person in through OpenID Connect on `adviser-portal`; `ComplianceFixture.ReserveAsync` writes the setting over `PUT /tenants/{id}`. §9.1 says so now.
- **The revocation of a disabled officer's tokens is not asserted** in the functional tests (§10), as it is not for a TenantAdmin: it is the outbox handler of `UserDisabled`, which identity-auth R18 covers. The functional tests prove that a disabled officer gets no code at sign-in (R4).
- **The Back Office page tests read the prerendered pages only.** The refusal of the last officer (R7, BO37) is proved through `ComplianceOfficerText.Refusal`, a unit-style test, and the calls with their routes and `rowVersion` through `BackOfficeApiTests`.
- **Tests that passed from the start**, with no production change beyond the grants of R9 and the scope of R11: the officer's work of the set (decide, decline, the enhanced level, a no-update decision, a match on a sanctions list, "not a match" with two officers, restrict and lift, a file, alerts, suspicion records); the officer's reads of accounts, Transactions, withdrawals, bank accounts and transfers; the permission side of reserved compliance, where only the guard of the last officer (R7) was red; the log test of R29; and the forbidden routes of the portal.
- **Where the tests are, against §10.** The test of the set is `RolePermissionsComplianceTests`, beside `RolePermissionsTests`. Sign-in is `Identity/ComplianceOfficerSignInTests`, a class of its own and not an extension of `ClientAllowListTests`. The people tests and the reads of R12 are under `Users/ComplianceOfficers/` (`ComplianceOfficerTests`, `ComplianceOfficerScopeTests`, `ComplianceOfficerAccountReadsTests`, `ComplianceOfficerLogTests`). The register of a reserving Tenant is `Reports/DueDiligenceRegister/ReservedRegisterTests`, beside `RegisterPermissionTests`. `BackOffice/BackOfficeComplianceTests` is a part of the partial class `BackOfficePageTests`.
- **The commits differ from §12 in four places:** lines 7 and 8 are commits of tests only, as they passed; `User.DisableComplianceOfficer` landed with line 4, and the guard of the last officer counts the officers with line 11; `ComplianceFixture.ReserveAsync` landed with line 10; and line 12 is a red commit that changed the expected sentence, then a green one.
- **Earlier tests that changed:** the tests of the role table pass `complianceReserved: false`; `ReviewReasonAccessTests` asks through a function; `RestrictionHttp` expects the new detail of `customer_restricted`; the portal's `DecisionCard.test.tsx` expects the two new sentences of R24; the portal's test helper `feeUser` gives `compliancePermissions` `true` to a TenantAdmin and a ComplianceOfficer; the Back Office test API takes `ComplianceItem`; and `SeedBaseTests` expects five people.

Still open, not this slice:

- The sentence of the Adviser Portal under a restricted Customer, which still names a firm administrator (adviser-portal-due-diligence DD22; "Found while building")
- The other settings of a Tenant for due diligence in the Back Office (roadmap §9.1)
- The pages of KY5 to KY11, drawn for a holder of the compliance permissions, and the pages of an account for the role
- Settings written by a person of the firm, with a record of each change (point 15)
- A part of the set for some officers: fewer readers of a suspicion record than every officer, and an approver at the enhanced level (point 5)
- A mark of a senior manager, and the firm's designated compliance officer as a field (points 2, 14)
- A recorded read of a hit, an alert and a suspicion record (point 13)
- A history of the setting `compliance`, with who changed it and why
- Invitation or a forced change of the first password, for every person (ADR 0012; the known issue of the four-eyes rule)
- An operations role for the money side (custodial-roadmap D5)
- A notice to the people who have work to do

---

## 12. Suggested commits

The repository should build after each commit. Agents split each line into red then green.

1. The script `0092_compliance_role.sql`, the role in `UserRole` and its shape on `User`.
2. `RolePermissions` with the third argument and `ICurrentUser.Holds`, with every call site moved and no grant changed: a refactor that the tests of today cover.
3. The role's sixteen permissions, the three new names, and the test of the set.
4. The people routes of a compliance officer.
5. Sign-in on `adviser-portal`, and `compliancePermissions` on the current user.
6. The scope of the role: the Customers of the whole Tenant, and the third name on the routes of R10.
7. The officer decides, screens, restricts, closes alerts, keeps suspicion records and makes a file: the functional tests of the set, which need no production change beyond lines 3 and 6 if those are right.
8. The reads of accounts and of what moves on them for the role.
9. The register under `due-diligence.register`, and who sees its executions and schedules.
10. `compliance` on the Tenant: the write, the reads, the guard of reserving.
11. Reserved compliance: what a TenantAdmin of such a Tenant holds and reads; the guard of the last officer.
12. The detail of `customer_restricted`.
13. Nothing of a person in a log.
14. The Adviser Portal: the route gates, the nav, the customer page and `/reports` for the role.
15. The Adviser Portal: the gates by `compliancePermissions`, and the two sentences.
16. The Back Office: the pages of compliance officers, the nav item and the button of the tenant detail (BO37, BO38).
17. The Back Office: the group Compliance on the tenant detail (BO39, BO40).
18. The seed base's fifth person. Then the landing: the docs of §13 and the amendment of ADR 0013.

---

## 13. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-12-17), and the rows marked "with the code" when it landed (2026-12-17). Each changed rule says that it is accepted and landed.

| Doc | Change |
| --- | --- |
| [adr/0013-roles-authorization-single-user-table.md](../adr/0013-roles-authorization-single-user-table.md) | A dated amendment at its end: the sixth value `ComplianceOfficer`, a tenant-level role created by a SystemAdmin and allowed on `adviser-portal`; `RolePermissions` takes the Tenant's `ComplianceReserved`; the conceptual check of the role shape. What stays true. The body is not rewritten |
| [kyc-roadmap.md](../roadmaps/kyc-roadmap.md) | KY15 and §9.1 row 1: its spec and what it decided. §8.1: Q23 and Q24 confirmed, with the rule ids. §8: Q6 and Q9 gain the rule ids. §1.2: the rows on the four roles and on the four-eyes rule. §10: the documents the item touches. §11: what was read of S1, S18 and S22. With the code: §1.1 and §3 |
| [custodial-roadmap.md](../roadmaps/custodial-roadmap.md) | D5: a compliance role exists since this spec; an operations role is still not opened |
| [identity-auth.md](identity-auth.md) | R4, R6, R20 and §4.2: the role on `adviser-portal`; `compliancePermissions` on `GET /users/me`. §4.1: the permission is asked with the role and the Tenant's setting. §8: the item. History row |
| [tenant-admins.md](tenant-admins.md), [advisers.md](advisers.md) | R1 and R17: a person of the role `ComplianceOfficer` is in neither list, and its id → 404 there. A new section, History, in each |
| [customers.md](customers.md) | R1: a third name on the two reads. R17: the whole Tenant for a holder of `customers.manage` or `due-diligence.manage`. History row |
| [tenants.md](tenants.md) | A new rule, R31, for `compliance`, and the item of §8.1. R29 is unchanged: who reads `monitoring` follows `monitoring-alerts.manage`, which names fewer people in a reserving Tenant. History row |
| [due-diligence-records.md](due-diligence-records.md), [due-diligence-evidence.md](due-diligence-evidence.md), [due-diligence-identity-checks.md](due-diligence-identity-checks.md), [due-diligence-review.md](due-diligence-review.md) | R1 and R2 of each: `due-diligence.manage` as a third name, and a ComplianceOfficer among the people who prepare. due-diligence-evidence R33: the reads of a document also with `due-diligence.manage`. due-diligence-review R38: "every TenantAdmin holds the three permissions today" becomes the set; its "Found while writing". §2 "Out" and "Still open" of each: the lines that name KY15. History row each |
| [due-diligence-decision.md](due-diligence-decision.md) | R1, R2, R17, R38, R40: a holder of the permission where the rule says a TenantAdmin. R37: the detail of `customer_restricted`. §2 "Out" and "Still open". History row |
| [due-diligence-enhanced.md](due-diligence-enhanced.md) | R1 to R3: the permission is in the set; the platform still tells no senior manager from another holder. "Still open". History row |
| [due-diligence-screening.md](due-diligence-screening.md) | R1, R2, R28: a holder of the permission; two holders for "not a match". "Still open". History row |
| [due-diligence-entities.md](due-diligence-entities.md) | None: it names no permission of its own |
| [account-monitoring.md](account-monitoring.md) | R1, R2, R28: a holder of each permission; "a firm that wants fewer readers" has the setting. "Found while writing": the reader of alerts without `due-diligence.approve` cannot arise while the set is one. "Still open". History row |
| [due-diligence-file-and-register.md](due-diligence-file-and-register.md) | R1, R2, R18: a holder of `due-diligence.file`; the test of the role table is that of the set. R33: the register takes `due-diligence.register`. R10: the read of the ends also with `due-diligence.manage`. §2 "Out", "Found while writing" and "Still open": the lines that name KY15. A new section, History |
| [reports.md](reports.md) | R6: a report may name a permission of its own in the place of the two of its scope, and one does. §9.2j. History row |
| [accounts.md](accounts.md), [posting.md](posting.md), [withdrawals.md](withdrawals.md), [in-kind-transfers.md](in-kind-transfers.md) | R1 of each, a sentence on who reads: a ComplianceOfficer, with the whole Tenant and no write. posting owns `transactions.read`, and withdrawals `nominated-bank-accounts.read` and `withdrawals.read`. History row each |
| [rich-seed-outside-development.md](rich-seed-outside-development.md), [rich-demo-seed.md](rich-demo-seed.md) | With the code. R6: the fifth person. The other: one line |
| [bff-adviser-portal.md](bff-adviser-portal.md), [bff-customer-portal.md](bff-customer-portal.md) | The first: the role is a caller, and no allow-list changes. The second: none |
| [adviser-portal-nav-groups.md](../adviser-portal/adviser-portal-nav-groups.md) | "Groups": the column of who sees an item gains the role for Reports and Customers. NG2: a ComplianceOfficer sees two groups and two items. NG7: the count of Customers for a holder of the compliance permissions. History row |
| [adviser-portal-due-diligence.md](../adviser-portal/adviser-portal-due-diligence.md) | DD1, DD2, DD6 to DD8, DD19, DD21, DD22, DD24: the role, and `compliancePermissions` where a rule said TenantAdmin; the two sentences. "Still open". A new section, History |
| [adviser-portal-reports.md](../adviser-portal/adviser-portal-reports.md) | D132: the register is offered to whom the server lists it; the role sees one report and no tab Batches. History row |
| [adviser-portal.md](../adviser-portal/adviser-portal.md), [adviser-portal-page-structure.md](../adviser-portal/adviser-portal-page-structure.md) | The first: the roles of `/customers` and `/profile`, and the allow-list. The second, PS16: the customer page of the role has one tab. History row |
| [backoffice/back-office.md](../backoffice/back-office.md) | "Current slice" and "Routes": the three routes of compliance officers. Two new sections: "Compliance officers" (BO37, BO38) and "Reserved compliance" (BO39, BO40). "Later slices": the other settings of a Tenant for due diligence. History row |
| [architecture.md](../architecture.md) | The roles and where a permission is asked. Change log |
| [api-design.md](../api-design.md) | §1: the allow-list. §3: a row for the role. §3.1: a column for the role, the three permissions, and a mark on the TenantAdmin's cell of the eight rows that points to `compliance.reserved`. §6: the people row. §7.1: the current user. §7.3: `compliance`. §7.4: the routes and the third name. §7.8: the permission of the register. Change log |
| [domain-model.md](../domain-model.md) | §4.1: the setting and its two methods. §4.2: the shape of the role and the guard of the last officer. §5: the value of `UserRole`. Change log |
| [database-design.md](../database-design.md) | §9: the script, not written yet. A new section §11.36 for the check constraint and the column. Change log |
| [glossary.md](../glossary.md) | The three terms: accepted. "TenantAdmin", "Four-eyes rule", "Permission / Policy", "Restriction (of a Customer)", "Suspicion record", "Due diligence file", "Due Diligence Register", "Tenant-scoped report": one clause each |
| [known-issues/four-eyes-rule-separates-accounts.md](../known-issues/four-eyes-rule-separates-accounts.md) | "Problem" and "What still holds": in a Tenant that reserves compliance the decision on a record and on a hit is by an account no TenantAdmin created; the gap that is left. Still open |
| [known-issues/request-log-prints-record-requests.md](../known-issues/request-log-prints-record-requests.md) | "Why it matters now": the people commands of this slice, and the list as a class |
| [function-plan.md](../function-plan.md) | §0: the roles are six values, five of them people of the product. §2: a row for the role. §4: the people row. §7, the row "KYC / AML": the spec is accepted and not built. With the code: §3 and §7, what is built |
| [features/README.md](README.md), [README.md](../README.md), [index.md](../index.md) | Status: KY15 accepted. "Current work" of the README names this spec as open |

---

## 14. Where the code and its tests are

| Part | Code | Tests |
| --- | --- | --- |
| The script and the mapping (§6) | `database/schema/0092_compliance_role.sql`; `src/Infrastructure/Data/Configurations/TenantConfiguration.cs` | integration `AppliedSchema/ComplianceRoleSchemaTests.cs` |
| The role and the guard of the last officer (R2, R7) | `src/Domain/Enums/UserRole.cs`; `src/Domain/Entities/User.cs` (`DisableComplianceOfficer`, `LastOfficerMessage`) | unit `Entities/UserComplianceOfficerTests.cs` |
| The setting on the Tenant (R14, R16) | `src/Domain/Entities/Tenant.cs` (`ComplianceReserved`, `ReserveCompliance`, `ReleaseCompliance`); `src/Application/Tenants/ComplianceRule.cs`, `TenantDto.cs`, `Commands/CreateTenant/CreateTenant.cs`, `Commands/UpdateTenant/UpdateTenant.cs` | unit `Entities/TenantComplianceTests.cs`; functional `Tenants/TenantComplianceTests.cs` |
| What a role holds, and the question with the Tenant (R8, R9, R15, R18) | `src/Application/Common/Security/RolePermissions.cs`, `Policies.cs`; `src/Application/Common/Interfaces/ICurrentUser.cs` (`Holds`); `src/Web/Services/CurrentUser.cs`; `src/Web/Infrastructure/PermissionHandler.cs`, `AnyPermissionHandler.cs`; `src/Web/DependencyInjection.cs` (the three policies); the handlers that asked with a role, among them `src/Application/DueDiligence/ReviewReasonAccess.cs` | unit `Common/Security/RolePermissionsComplianceTests.cs`, `RolePermissionsTests.cs`, `DueDiligence/ReviewReasonAccessTests.cs`; functional `DueDiligence/ReservedComplianceTests.cs` |
| The people routes (R1, R5 to R7, R29) | `src/Application/Users/ComplianceOfficers/` (`ComplianceOfficerCommands.cs`, `ComplianceOfficerQueries.cs`); `src/Application/Users/ComplianceOfficerDto.cs`; `src/Web/Endpoints/ComplianceOfficers.cs` | functional `Users/ComplianceOfficers/ComplianceOfficerTests.cs`, `ComplianceOfficerLogTests.cs` (with `ComplianceFixture.cs`) |
| Sign-in and the current user (R4, R22) | `src/Application/Common/Security/ClientRoleAllowList.cs`; `src/Application/Users/CurrentUserDto.cs`, `Queries/GetCurrentUser/GetCurrentUser.cs` | unit `Common/Security/ClientRoleAllowListTests.cs`; functional `Identity/ComplianceOfficerSignInTests.cs`, `Users/CurrentUserComplianceTests.cs` |
| The scope and the third name (R10 to R12) | `src/Application/Users/CustomerScope.cs`; `src/Web/Endpoints/Customers.cs`, `DueDiligenceRecords.cs`, `DueDiligenceEvidence.cs`, `DueDiligenceReviews.cs`, `ReviewReasons.cs`, `MonitoringAlerts.cs`, `RelationshipEnds.cs` | functional `Users/ComplianceOfficers/ComplianceOfficerScopeTests.cs`, `ComplianceOfficerAccountReadsTests.cs` |
| The work of the set (R8, R19) | No change beyond the grants and the scope | functional `DueDiligence/ComplianceOfficerDueDiligenceTests.cs`, `AccountMonitoring/ComplianceOfficerMonitoringTests.cs` |
| The register under its own permission (R13) | `src/Application/Reports/ReportPermissions.cs`, `ReportScheduleRules.cs`, `ReportExecutionVisibility.cs`; `Queries/GetReports`, `GetReportExecutions`, `GetReportExecution`, `GetReportSchedules`, `DownloadReportResult`; `Commands/RequestReport`, `CreateReportSchedule`, `UpdateReportSchedule`, `DisableReportSchedule`; `src/Web/Endpoints/Reports.cs` | unit `Reports/ReportPermissionsTests.cs`; functional `Reports/DueDiligenceRegister/RegisterPermissionTests.cs`, `ReservedRegisterTests.cs` |
| The detail of `customer_restricted` (R20) | `src/Application/Common/Exceptions/CustomerRestrictedException.cs` | functional `DueDiligence/RestrictionHttp.cs` and the tests that use it |
| Adviser Portal, the role (R23) | `src/AdviserPortal/src/features/session/roles.ts`, `sessionSlice.ts`, `HomePage.tsx`; `app/router.tsx`; `features/customers/customerPageRoutes.tsx`, `CustomerDetailPage.tsx`, `CustomersListPage.tsx`; `features/reports/ReportsPage.tsx`; `layouts/ShellLayout.tsx` | `app/complianceOfficer.test.tsx`, `layouts/ShellLayout.test.tsx` |
| Adviser Portal, the gates (R24) | `features/dueDiligence/DecisionCard.tsx`, `RestrictionSection.tsx`, `DueDiligenceTab.tsx`, `IdentityDocumentPage.tsx`; `layouts/navCounts.ts`; `features/dashboard/WaitingPanel.tsx`, `DashboardPage.tsx` | `features/dueDiligence/ComplianceGates.test.tsx`, `DecisionCard.test.tsx` |
| Back Office (R25, R26) | `src/BackOffice/Components/Pages/ComplianceOfficers.razor`, `ComplianceOfficerNew.razor`, `ComplianceOfficerDetail.razor`, `ComplianceOfficerText.cs`, `TenantDetail.razor`; `Components/Layout/MainLayout.razor`; `src/BackOffice/IPlatformApi.cs`, `PlatformApi.cs`, `PlatformModels.cs` (`ComplianceOfficerItem`, `ComplianceOfficerPage`, `ComplianceItem`) | functional `BackOffice/BackOfficeComplianceTests.cs`, `BackOfficeApiTests.cs`, `BackOfficeForbiddenTests.cs` |
| Seeds (R28) | `src/Infrastructure/Data/SeedBase.cs`; `src/Infrastructure/Identity/DevelopmentIdentitySeeder.cs` (`DemoComplianceOfficerEmail`) | functional `RichSeed/SeedBaseTests.cs` |

---

## 15. History

What changed in this file after it was accepted. The text of each change is in git (`git log -p -- docs/features/compliance-role.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-12-17 | [due-diligence-reliance.md](due-diligence-reliance.md) | R8: a ninth compliance permission, `reliance-arrangements.manage`. R9: a ComplianceOfficer holds seventeen permissions. §11 "Locked": the set. No rule of the role or of reserved compliance changed. Accepted, not landed |
| 2026-12-17 | [due-diligence-reliance.md](due-diligence-reliance.md) | Landed as written. No rule changed |
| 2026-12-17 | [adviser-portal-due-diligence-screening.md](../adviser-portal/adviser-portal-due-diligence-screening.md) | R23: the three routes of the screening pages and the group Compliance with the item Screening hits. Accepted, not landed |
| 2026-12-17 | [adviser-portal-due-diligence-screening.md](../adviser-portal/adviser-portal-due-diligence-screening.md) | Landed as written. No rule changed |
| 2026-12-17 | [adviser-portal-due-diligence-review.md](../adviser-portal/adviser-portal-due-diligence-review.md) | R23: the two routes of the review pages and the item Review reasons in the group Compliance. Accepted, not landed |
| 2026-12-18 | [adviser-portal-due-diligence-review.md](../adviser-portal/adviser-portal-due-diligence-review.md) | R23: the two routes and the item Review reasons landed as written. No rule changed |
| 2026-12-18 | [adviser-portal-due-diligence-entities.md](../adviser-portal/adviser-portal-due-diligence-entities.md) | R23: the three routes of a related party. Accepted, not landed |
| 2026-12-18 | [adviser-portal-due-diligence-entities.md](../adviser-portal/adviser-portal-due-diligence-entities.md) | R23: the three routes landed as written. No rule changed |
| 2026-12-18 | [adviser-portal-due-diligence-identity-checks.md](../adviser-portal/adviser-portal-due-diligence-identity-checks.md) | R23: the two routes of an identity check and of a link. Accepted, not landed |
| 2026-12-18 | [adviser-portal-due-diligence-identity-checks.md](../adviser-portal/adviser-portal-due-diligence-identity-checks.md) | R23: the two routes landed as written. No rule changed |
| 2026-12-18 | [adviser-portal-account-monitoring.md](../adviser-portal/adviser-portal-account-monitoring.md) | R23: the five routes, the two items of the nav and "Tell the firm". Accepted, not landed |
| 2026-12-18 | [adviser-portal-account-monitoring.md](../adviser-portal/adviser-portal-account-monitoring.md) | R23: the five routes, the two items and "Tell the firm" landed as written. No rule changed |
| 2026-12-18 | [adviser-portal-due-diligence-reliance.md](../adviser-portal/adviser-portal-due-diligence-reliance.md) | R23: the five routes of the reliance pages and the item Reliance arrangements in the group Compliance. Accepted, not landed |
| 2026-12-18 | [adviser-portal-due-diligence-reliance.md](../adviser-portal/adviser-portal-due-diligence-reliance.md) | R23: the five routes and the item Reliance arrangements landed as written. No rule changed |
| 2026-12-18 | [adviser-portal-compliance-officer-accounts.md](../adviser-portal/adviser-portal-compliance-officer-accounts.md) | R23 and §9: the routes the role opens, and that the pages of R12 are that file. Accepted, not landed |
| 2026-12-18 | [adviser-portal-compliance-officer-accounts.md](../adviser-portal/adviser-portal-compliance-officer-accounts.md) | R23: the routes of the account pages for the role landed as written. No rule changed |
| 2026-12-22 | [fact-finds.md](fact-finds.md) | R10: `due-diligence.manage` is a third name on the read of a fact find, and not on its write. Accepted, not landed |
| 2026-12-22 | [fact-finds.md](fact-finds.md) | Landed as written. No rule changed |
| 2026-12-22 | [risk-profiles.md](risk-profiles.md) | R10: `due-diligence.manage` is also a name on the two reads of the risk profile of a Customer and on the two reads of a risk questionnaire, and on none of the writes or the preview. Accepted, not landed |
| 2026-12-22 | [risk-profiles.md](risk-profiles.md) | Landed as written. No rule changed |
| 2026-12-23 | [advice-records.md](advice-records.md) | R9: the role holds `advice.read` too, which makes eighteen permissions. R10: `due-diligence.manage` leaves the read of a fact find, the two reads of a risk profile and the two reads of a risk questionnaire, which take `advice.read`. R11 unchanged. Accepted, not landed |
| 2026-12-23 | [advice-assignments.md](advice-assignments.md) | R12: the role reads the history of an account's assignments and the advice link, with `advice.read`. No permission changed. Accepted, not landed |
| 2026-12-23 | [adviser-portal-advice.md](../adviser-portal/adviser-portal-advice.md), [adviser-portal-advice-records.md](../adviser-portal/adviser-portal-advice-records.md) | R23: the tab Advice and its pages, `/advice-records` and the block Portfolio and advice for the role, read only. Accepted, not landed |
| 2026-12-23 | [advice-records.md](advice-records.md) | Landed as written. No rule changed |
| 2026-12-23 | [advice-assignments.md](advice-assignments.md) | The rows above landed as written. No rule changed. |
| 2026-12-23 | [adviser-portal-advice.md](../adviser-portal/adviser-portal-advice.md), [adviser-portal-advice-records.md](../adviser-portal/adviser-portal-advice-records.md) | The pages of advice for the role, named in R23, landed. No rule changed |
| 2026-12-23 | [advice-disclosure.md](advice-disclosure.md) | R12: the role reads the disclosure statement of the Tenant and the disclosure of a Customer, with `advice.read`. No permission changes. Accepted, not landed |
| 2026-12-23 | [advice-document.md](advice-document.md) | R12: the role reads the advice document of a record with `advice.read`. No permission changes. Accepted, not landed |
| 2026-12-23 | [advice-disclosure.md](advice-disclosure.md) | Landed as written. No rule changed |
| 2026-12-23 | [advice-document.md](advice-document.md) | Landed as written. No rule changed |
| 2026-12-23 | [goal-projections.md](goal-projections.md) | R12: the role reads the projection assumptions and the projections of an advice record with `advice.read`, and calls no preview. No permission changes. Accepted, not landed |
| 2026-12-23 | [goal-projections.md](goal-projections.md) | R12 landed. No permission changed |
| 2026-12-24 | [advice-review.md](advice-review.md) | R12: the role reads the advice review reasons and the decisions, with `advice.read`, and writes none. R23: the two pages for the role. No permission changed. Accepted, not landed |
| 2026-12-24 | [advice-review.md](advice-review.md) | R12 and R23 landed. No permission changed |
| 2026-12-24 | [adviser-portal-disclosure.md](../adviser-portal/adviser-portal-disclosure.md) | R23: `/disclosure-statement`, the page of a Customer's disclosure and the page of a line for the role. No permission changed. Accepted, not landed |
| 2026-12-24 | [adviser-portal-disclosure.md](../adviser-portal/adviser-portal-disclosure.md) | R23 landed. No permission changed |
| 2026-12-25 | [managed-funds.md](managed-funds.md) | R9: the role holds `managed-funds.read` too, which makes nineteen permissions. R12: it reads the managed funds of the Tenant and their fund accounts, and writes none. Accepted and landed |
| 2026-12-25 | [fund-valuation.md](fund-valuation.md) | R12: the two reads of the fund valuations are among what `managed-funds.read` opens. No permission added. Accepted, landed 2026-12-26 |
| 2026-12-25 | [fund-units.md](fund-units.md) | R12: the reads of the unit, its prices and its register are among what `managed-funds.read` opens. No permission added. Accepted, landed 2026-12-26 |
| 2026-12-26 | [fund-dealing.md](fund-dealing.md) | R9: the role holds `dealing-instructions.read` too, which makes twenty permissions. R12: the reads of the dealing settlements. Accepted, landed 2026-12-26 |
| 2026-12-26 | [fund-charges.md](fund-charges.md) | R12: the reads of the fund charges are among what `managed-funds.read` opens. No permission added. Accepted, landed 2026-12-26 |
| 2026-12-27 | [adviser-portal-managed-funds.md](../adviser-portal/adviser-portal-managed-funds.md), [adviser-portal-fund-dealing.md](../adviser-portal/adviser-portal-fund-dealing.md), [adviser-portal-fund-charges.md](../adviser-portal/adviser-portal-fund-charges.md) | R23: the routes under `/managed-funds` and `/dealing-instructions` and the nav group Managed funds for the role. No permission added. Accepted, landed 2026-12-27 |
| 2026-12-27 | [fund-pricing-errors.md](fund-pricing-errors.md) | R12: the reads of a pricing error are among what `managed-funds.read` opens. No permission is added. Accepted, landed 2026-12-27 |
| 2026-12-27 | [fund-income.md](fund-income.md) | R12: the tax settings and the income of a fund are among what `managed-funds.read` opens. No permission is added. Accepted 2026-12-27, landed 2026-12-28 |
| 2026-12-28 | [fund-tax.md](fund-tax.md) | R12: the reads of the tax of a fund are among what `managed-funds.read` opens. No permission is added. Accepted 2026-12-28, landed 2026-12-28 |
| 2026-12-28 | [fund-tax-statements.md](fund-tax-statements.md) | R12: the figures for Inland Revenue are among what `managed-funds.read` opens; the making of a file is not. No permission is added. Accepted 2026-12-28, landed 2026-12-28 |
| 2026-12-29 | [fund-update.md](fund-update.md) | R12: the returns and the fund update of a fund are among what `managed-funds.read` opens, and the released fund updates among what `dealing-instructions.read` does. No permission is added. Accepted 2026-12-29, landed 2026-12-29 |
| 2026-12-29 | [fund-limits.md](fund-limits.md) | R12: the checks, the breaches and the quarter ends of a fund are among what `managed-funds.read` opens. No permission is added. Accepted 2026-12-29, landed 2026-12-29 |
| 2026-12-29 | [adviser-portal-fund-pricing-errors.md](../adviser-portal/adviser-portal-fund-pricing-errors.md) | R23: the routes of the price check and of the pricing errors of a fund for the role, read only. No permission is added. Accepted, landed 2026-12-29 |
| 2027-01-01 | [adviser-portal-fund-income.md](../adviser-portal/adviser-portal-fund-income.md) | R23: `/fund-tax`, the routes of the tax of a fund and the nav item Fund tax for the role, read only. No permission is added. Accepted, landed 2027-01-01 |
| 2027-01-01 | [adviser-portal-fund-tax.md](../adviser-portal/adviser-portal-fund-tax.md) | R23: the three tabs of the tax of a fund with the pages under them, and the tax lines of an account, for the role, read only. No permission is added. Accepted, landed 2027-01-01 |
| 2027-01-01 | [adviser-portal-fund-tax-statements.md](../adviser-portal/adviser-portal-fund-tax-statements.md) | R23: the two routes of the tax year of a fund for the role, read only, and the state of an exit notice with no link. No permission is added. Accepted, landed 2027-01-01 |
| 2027-01-01 | [adviser-portal-fund-update.md](../adviser-portal/adviser-portal-fund-update.md) | R23: `/fund-updates`, `/fund-updates/:managedFundId`, the routes of the fund updates of a fund and the nav item Fund updates for the role, read only. No permission is added. Accepted, landed 2027-01-01 |
| 2027-01-01 | [adviser-portal-fund-limits.md](../adviser-portal/adviser-portal-fund-limits.md) | R23: `/fund-limits`, the routes of the limits of a fund and the nav item Fund limits for the role, read only. No permission is added. Accepted, landed 2027-01-01 |
