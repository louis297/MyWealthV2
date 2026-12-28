---
title: "Due diligence records"
status: accepted
language: en
owner: ""
created: 2026-12-12
last_updated: 2026-12-28
related:
  - account-monitoring.md
  - ../customer-portal/customer-portal-due-diligence.md
  - ../adviser-portal/adviser-portal-due-diligence.md
  - ../roadmaps/kyc-roadmap.md
  - due-diligence-evidence.md
  - due-diligence-decision.md
  - ../roadmaps/reports-roadmap.md
  - ../function-plan.md
  - ../future-plans.md
  - ../deployment.md
  - customers.md
  - identity-auth.md
  - interest-run.md
  - instrument-tax-attributes.md
  - currencies.md
  - withdrawals.md
  - rich-seed-outside-development.md
  - bff-adviser-portal.md
  - bff-customer-portal.md
  - ../customer-portal/customer-portal.md
  - ../adviser-portal/adviser-portal.md
  - ../adr/0013-roles-authorization-single-user-table.md
  - ../adr/0020-account-custody-mode.md
  - ../adr/0021-outside-parties-behind-ports.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../glossary.md
  - ../known-issues/request-log-prints-record-requests.md
  - due-diligence-file-and-register.md
  - compliance-role.md
  - due-diligence-reliance.md
  - fund-tax-statements.md
---

# Due diligence records

Item **KY1** of [kyc-roadmap.md](../roadmaps/kyc-roadmap.md), step 1 of its §9: "the due diligence record and a person's particulars". It writes the roadmap's **Q2**, **Q3** and **Q15** as rules, as far as they concern a record, and answers the points of the item's "Also decide".

Today a Customer is a name of 1 to 200 characters, an email address and a login ([customers.md](customers.md) R3, R4). Nothing says that the name is a legal name. The platform holds no date of birth and no address, and nothing about why the Customer is with the firm.

This slice adds the **due diligence record** of a Customer: who the Customer is (the legal name, the date of birth, the address) and why they are here (the purpose of the relationship, where the money comes from, what the firm expects to be paid in). An Adviser or a TenantAdmin writes it. The Customer reads their own particulars. The record says what is still missing.

It is a form and a store. It verifies nothing (KY2), nobody approves it (KY3), it stops no flow (KY3), and it has no page (KY4). Every later item of the roadmap hangs on what it stores, so it stores it in the shape they need: a record has **parties**, and what the firm holds is kept in **submissions**.

New: the tables `DueDiligenceRecords`, `DueDiligenceSubmissions`, `DueDiligenceParties` and `DueDiligencePersonParticulars` (one script); the routes `GET` and `PUT /users/customers/{customerId}/due-diligence` and `GET /users/me/due-diligence`; five glossary terms. No permission, problem code, domain event, outbox event, setting, port, job or AppHost resource. No change to a portal, a BFF allow-list, a report, a seed or the simulator.

**Status is `accepted` (2026-12-12), landed 2026-12-12.** It is a build contract. Where the code and its tests are: §13. Point 3 of §11 was decided by the user on 2026-12-12: the legal name has three fields. The other seventeen points were confirmed as recommended on the same day, point 7 by name and the rest with the acceptance. The docs listed in §12 were changed with the acceptance, and the rows marked "with the code" when it landed. What building it found is in §11, "Found while building".

Nothing in this spec claims that a firm which fills in a record has met the law (roadmap P9). §11 names the sections of the law that were read for it.

---

## 1. Summary

| | Today | After this slice |
| --- | --- | --- |
| The legal name of a Customer | Not held. `Users.Name` is what a person typed | `firstName`, `middleNames` and `familyName` on the record, beside `Users.Name`, which does not change (R9, R26) |
| The date of birth | Not held | On the record (R10) |
| An address | Not held | On the record: up to four lines and a country (R11) |
| Why the Customer is with the firm | Not held | The purpose of the relationship, the source of funds in the Customer's words, the deposits the firm expects in a year, the activity it expects (R14 to R17) |
| What kind of holder a Customer is | Not held ([ADR 0020](../adr/0020-account-custody-mode.md) left it to "a later KYC domain") | `holderKind` on the record. Only `Individual` can be chosen (R5) |
| Who writes it | — | The Adviser of the Customer, or a TenantAdmin, with the Customer permissions of today (R1, R2) |
| What the Customer sees | — | Their own particulars and what is still missing (R24) |
| Whether a file is complete | — | `missing` on both reads: what the record still lacks (R18) |
| A Custodial account | Opens for any Customer | Unchanged. The gate is KY3 |

The rule that distinguishes this slice: it records what a person of the firm was told, and decides nothing. A record that is complete is one in which four things are filled in. Whether they are true is KY2, and whether they are enough is KY3.

### 1.1 Worked example

A Tenant has a Customer, Jordan Lee, created on 2026-12-14 by Adviser A with the name "Jordan Lee". Nothing was ever saved for Jordan's record.

`GET /users/customers/{customerId}/due-diligence` by Adviser A on 2026-12-14:

```json
{
  "holderKind": null,
  "parties": [],
  "relationship": {
    "purpose": null,
    "sourceOfFunds": null,
    "expectedDeposits": null,
    "expectedActivity": null
  },
  "missing": ["FamilyName", "DateOfBirth", "Address", "Purpose"],
  "updatedBy": null,
  "updatedAt": null,
  "rowVersion": null
}
```

Adviser A has met Jordan once and knows the name and the purpose. A sends `PUT /users/customers/{customerId}/due-diligence`:

```json
{
  "holderKind": "Individual",
  "parties": [
    {
      "role": "Customer",
      "person": {
        "firstName": "Jordan",
        "middleNames": "Mere",
        "familyName": "Lee",
        "dateOfBirth": null,
        "address": null
      }
    }
  ],
  "relationship": {
    "purpose": "Long-term savings for retirement, in a managed portfolio.",
    "sourceOfFunds": null,
    "expectedDeposits": null,
    "expectedActivity": null
  },
  "rowVersion": null
}
```

→ 204. The record is created, with its first submission and one party, the Customer. The read now returns the party with its id, `"missing": ["DateOfBirth", "Address"]`, and a `rowVersion`.

On 2026-12-15 Jordan gives the rest. A sends the whole document again, with the `rowVersion` of the read, the date of birth `1984-03-17`, the address, `"sourceOfFunds": "Salary as a teacher, and the sale of a house in 2025."` and `"expectedDeposits": { "amount": 60000, "currency": "NZD" }` → 204. The read returns `"missing": []`.

| Who asks | Route | Answer |
| --- | --- | --- |
| Jordan, in the Customer Portal's session | `GET /users/me/due-diligence` | 200: the kind of holder, the three name fields, the date of birth, the address, `"missing": []`. No purpose, no source of funds, no expected deposits, no name of who wrote it |
| Jordan | `GET /users/customers/{customerId}/due-diligence` | 403, as on every `/users/customers` route |
| Adviser B, who is not Jordan's Adviser | the same route | 404 |
| A TenantAdmin of the Tenant | the same route | 200, the full item |
| A TenantAdmin of another Tenant | the same route | 404 |
| Anyone | `GET /users/customers/{customerId}` | The Customer item of today. `name` is still "Jordan Lee" |

What the example shows:

- **A record is filled in over days.** A write may leave things empty. The record says what is missing; nothing is refused for being incomplete.
- **The legal name stands beside the name.** "Jordan Mere Lee" is on the record. The portals go on showing "Jordan Lee".
- **The Customer reads who the firm says they are**, and not what the firm wrote about why they are here.
- **Nothing else changed.** Jordan can sign in, and a Custodial account can be opened for Jordan on either day, as today.

---

## 2. Scope

**In**

- Domain: `DueDiligenceRecord` with its `DueDiligenceSubmission`, its `DueDiligenceParty` and the `PersonParticulars` of a party; the enums `HolderKind`, `PartyKind` and `PartyRole`; what is missing from a submission.
- Application: one command and two queries, under `src/Application/DueDiligence/`.
- Database: one script for the four tables.
- HTTP: the three routes of §8.
- Tests: §10, with the cross-tenant 404 and the 404 of another Adviser's Customer.

**Out**

- Evidence of identity: a document seen, its number, a copy of it, who verified what: KY2. This slice stores a name and a date of birth and does not say that anyone verified them.
- The status of a record (in preparation, submitted, approved, declined), the two actions that move it, the risk rating, the level of due diligence and the gate on Custodial accounts: KY3. A record in this slice has no status.
- A page in the Adviser Portal or the Customer Portal: KY4.
- A company, a trust, a beneficial owner, a person acting on behalf of a Customer, joint holders: KY8. `Company` and `Trust` are reserved names of `holderKind` (R5). KY8 has its spec: the two kinds are open and a record has related parties ([due-diligence-entities.md](due-diligence-entities.md); accepted 2026-12-15, landed 2026-12-15). Joint holders stay out.
- The source of wealth or funds as a statement with evidence, and a verified address: KY5.
- Screening, and a question whether the Customer is a politically exposed person: KY6. It has its spec ([due-diligence-screening.md](due-diligence-screening.md); accepted 2026-12-14, landed 2026-12-15).
- A list of the Customers that have no record or an incomplete one: KY3 and KY4 (roadmap Q5).
- A phone number of a Customer. It is wanted, and it is a contact detail, not a particular: it goes on the Customer beside the email address, in a change to [customers.md](customers.md) that is a slice of its own (R12, point 7).
- An occupation, a nationality, a place of birth, a gender, a title, a former name, a second address (R12).
- The number of an identity document (KY2, roadmap Q8) and the IRD number, which is kept on the tax profile and not here ([fund-tax-statements.md](fund-tax-statements.md) R4; accepted 2026-12-28, landed 2026-12-28).
- Tax residency. It stays in the tax profile, where the interest run reads it (R12).
- A postal address for the delivery of a statement, and printing an address on a report ([reports-roadmap.md](../roadmaps/reports-roadmap.md) F1).
- A write by the Customer: KY12.
- A history of the changes made before a record is approved (R30).
- A delete, and the end of retention: KY16.
- A notice to the person about what is collected and why, and a formal request to read or correct it. Both are the firm's (Privacy Act 2020, principles 3, 6 and 7).
- Encryption of the stored particulars by the application. They are columns of the database, as the number of a nominated bank account is. How the volume is protected is decided with [deployment.md](../deployment.md) before a real firm uses the platform (roadmap Q7).
- A change to the request log (§11, "Found while writing").

---

## 3. Stories

1. As an Adviser I write down who my Customer is, their legal name, date of birth and address, and why they are investing, so that the firm has it in one place.
2. As an Adviser I save what I know today and add the rest tomorrow, and the record tells me what is still missing.
3. As a TenantAdmin I read and correct the record of any Customer of my firm.
4. As a Customer I read the name, date of birth and address the firm holds for me, and what it still needs.
5. As an Adviser I cannot read the record of another Adviser's Customer, and I cannot tell whether that Customer exists.
6. As the firm I know that nothing of a record is in a log, a report or a list.
7. As the author of the next item I find a party to hang evidence on, and a submission to approve.

---

## 4. Rules

### 4.1 Access

| ID | Rule |
| --- | --- |
| R1 | **Access.** No new permission. `GET` and `PUT /users/customers/{customerId}/due-diligence` take `customers.manage` (TenantAdmin) or `customers.manage-own` (Adviser), with the scope of every `/users/customers` route (customers R17): a TenantAdmin the Customers of the Tenant, an Adviser the Customers assigned to them. `GET /users/me/due-diligence` takes `users.me`. Missing or dead Bearer → 401, never 302. A SystemAdmin and a Customer on the two staff routes → 403. A disabled current Tenant → 403 on all three (identity-auth §4.5). `{customerId}` and every JSON id are PublicId. A Customer of another Tenant, a Customer who is not assigned to the calling Adviser, an id that is not a Customer, and an unknown id → 404, not 403. The two staff routes also take a third name, `due-diligence.manage`, which a ComplianceOfficer holds, with every Customer of the Tenant in scope ([compliance-role.md](compliance-role.md) R10, R11; accepted 2026-12-17, landed 2026-12-17). |
| R2 | **Who writes.** The Adviser of the Customer or a TenantAdmin. One person is enough: a write to a record is not a decision, and the second person comes with the decision in KY3 (roadmap P7, Q6). A Customer writes nothing (roadmap Q13; custodial-roadmap D6). A ComplianceOfficer writes too, for any Customer of the Tenant ([compliance-role.md](compliance-role.md) R10; accepted 2026-12-17, landed 2026-12-17). |
| R3 | **A Disabled Customer.** Their record is read and written as that of an Active one, as their tax profile is (interest-run R6). The record does not read or change `UserStatus` (roadmap P2). |

### 4.2 The record, its submission and its parties

| ID | Rule |
| --- | --- |
| R4 | **Due diligence record.** What a firm holds to know who a Customer is and why the Customer is with the firm. A Customer has at most one. It is created by the first write (R22); creating a Customer creates none. A Customer with no record is not an error: the reads return the empty item of R21. A record is never deleted. The record is there for every Customer, whatever accounts they have: an External account needs none, and whether a Custodial account will need one is KY3 (roadmap P3, Q2). The keep-until day of a Customer who has left is shown since, and removes nothing ([due-diligence-file-and-register.md](due-diligence-file-and-register.md) R9, R56; accepted 2026-12-16, landed 2026-12-17). |
| R5 | **Kind of holder.** `holderKind` says what the Customer is. It is required on every write. The only value a write accepts is `Individual`: one person. `Company` and `Trust` are reserved names, as the account types `Property` and `Credit` are (accounts §1): a write that sends one → 400 `errors.HolderKind`, `HolderKind must be Individual.` Any other value → 400. A Customer stays one `User` with one login whatever the kind (roadmap Q3; function-plan §0). This is the dimension [ADR 0020](../adr/0020-account-custody-mode.md) left to "a later KYC domain"; it is on the record, not on the Account and not on the `User`. `Company` and `Trust` are open: `holderKind` is `Individual`, `Company` or `Trust`, and no name is reserved. The write may send another kind than the stored one only while the record has no decision and its Customer party has no evidence and no screening ([due-diligence-entities.md](due-diligence-entities.md) R4, R6; accepted 2026-12-15, landed 2026-12-15). |
| R6 | **Submission.** One whole set of what the firm holds for a record: the particulars of each party (R8) and the relationship (§4.4). A record has one or more, numbered from 1. In this slice a record has exactly one, number 1, and it is **in preparation**: every write replaces its content (R22). This slice stores no status. KY3 adds the status and the actions: a submission that was approved no longer changes, and a change after an approval is a new submission beside it, which stands in for nothing until it is approved in turn (roadmap P4, Q15). The tables are built for that now, so that KY3 adds columns and moves none. The status and the actions are in [due-diligence-decision.md](due-diligence-decision.md) R4 to R16 (accepted 2026-12-14, landed 2026-12-14): a submission is `InPreparation`, `Submitted`, `Approved`, `Declined` or `Discarded`; a record has at most one that is in preparation or submitted; and the **current submission** of a record is the one with the highest number that is not discarded. |
| R7 | **Parties.** A party is a person a record is about, with a role. Every record has exactly one party of the role `Customer`: the Customer itself. It is created with the record and never removed. For `Individual` its kind is `Person`. It has a PublicId, returned as `id` on the staff read, so that KY2 can attach evidence to it. This slice has no other role and no other kind; `Entity` is a reserved name of the kind. A party of a record is not an outside party of [ADR 0021](../adr/0021-outside-parties-behind-ports.md): it is a person the record is about, not a system the platform talks to. A record of one person therefore has one party (roadmap P11). The Act treats a Customer who is an individual as their own beneficial owner unless the firm has grounds to suspect that they act for someone else (section 11(2)); a second person on a record is KY8. The kind `Entity` is open, and a party has the role `Customer` or `Related`. The Customer party of a `Company` or a `Trust` is an entity. A record may hold up to 29 **related parties** in a submission, each a person or an entity behind the Customer or acting for it. A party is **in** a submission when the content of that submission names it, and where this spec says "each party" it means the parties in the submission ([due-diligence-entities.md](due-diligence-entities.md) R8 to R12; accepted 2026-12-15, landed 2026-12-15). |
| R8 | **Where the particulars are.** The particulars of a person belong to a party in a submission: one set per party of the kind `Person` and submission. They are not columns of the `User`. |

### 4.3 The particulars of a person

Each may be `null`, which means "not provided yet". A string that is empty after trimming is stored as `null`.

| ID | Rule |
| --- | --- |
| R9 | **Name.** `firstName`, `middleNames` and `familyName`: the person's full legal name, as the identity document shows it that the firm will verify it from. Each is trimmed, 1 to 100 characters, and stored as typed, with its case. `firstName` is the first given name; it may be more than one word ("Mary Anne"). `middleNames` holds every other given name, in the order the document prints them and separated by spaces. Where a document prints the given names together, the person who writes the record says where the first name ends. A person who has one name has it in `familyName`, and the other two are `null`. `middleNames` without `firstName` → 400 `errors.MiddleNames`, `MiddleNames needs FirstName.` Longer than 100 → 400 `errors.FirstName`, `errors.MiddleNames` or `errors.FamilyName`. |
| R10 | **Date of birth.** `dateOfBirth`, a day as `yyyy-MM-dd`. It must be a day of the calendar, on or after 1900-01-01 and on or before the current UTC day, else 400 `errors.DateOfBirth`, `DateOfBirth must be a date from 1900-01-01 to today.` The platform does not work out an age and refuses none. |
| R11 | **Address.** `address` is `null` or `{ "lines": [...], "country": "NZ" }`: where the person lives. `lines` has 1 to 4 entries, each trimmed and 1 to 100 characters; an empty entry, no entry or a fifth → 400 `errors.Lines`. `country` is a code of `Countries` (instrument-tax-attributes R5, R6), trimmed and stored upper case, else 400 `errors.Country`, `Country must be an ISO 3166-1 alpha-2 country code.` Both are required when `address` is not `null`. The platform does not check that the address exists or that it is not a postal box. A read also returns `countryName`, the English short name of the code, because neither BFF proxies `/countries`. |
| R12 | **Nothing else.** The record holds no occupation, nationality, place of birth, gender, title or former name, no number of an identity document and no tax number. Tax residency stays in the tax profile and is not copied (interest-run R2). A firm whose programme asks for more writes it in the texts of §4.4. The record holds no phone number either: a phone number is a way to reach the Customer, as the email address is, and belongs with it on the `User` (point 7). The IRD number stays there too: it may be stored on the tax profile, and is not on the record ([fund-tax-statements.md](fund-tax-statements.md) R4; accepted 2026-12-28, landed 2026-12-28). |

### 4.4 The relationship

Each may be `null`. The texts are free text: the platform holds no list of purposes or of sources (roadmap P10).

| ID | Rule |
| --- | --- |
| R13 | **Where it is.** The relationship belongs to the submission, not to a party: it is about the Customer and the firm. |
| R14 | **Purpose.** `purpose`: the nature and purpose of the business relationship, in words. Trimmed, 1 to 1,000 characters, else 400 `errors.Purpose`. |
| R15 | **Source of funds.** `sourceOfFunds`: where the money the Customer will pay in comes from, in the Customer's words. Trimmed, 1 to 1,000 characters, else 400 `errors.SourceOfFunds`. It is a statement. This slice holds no evidence for it and nobody verifies it (KY5). From enhanced due diligence on, a verification can say that a person verified it, and at the enhanced level the firm says whether it examines this source ([due-diligence-enhanced.md](due-diligence-enhanced.md) R9, R23; accepted 2026-12-14, landed 2026-12-14). |
| R16 | **Expected deposits.** `expectedDeposits` is `null` or `{ "amount": 60000, "currency": "NZD" }`: what the firm expects the Customer to pay in over a year, all accounts together, as one figure in one currency. `amount` is 0 or more, has at most 4 decimal places and is below 1,000,000,000,000, else 400 `errors.Amount`. `currency` is an enabled currency of the catalog, else 400 `errors.Currency`. Both are required when it is not `null`. Nothing compares a deposit with it in this slice; KY10 may. KY10 does: the monitoring rule `ExpectedDeposits` compares the deposits of 365 days with a share of it, and the account activity puts the two side by side ([account-monitoring.md](account-monitoring.md) R11, R35; accepted 2026-12-16, landed 2026-12-16). No rule of the record changes. |
| R17 | **Expected activity.** `expectedActivity`: how the firm expects the Customer to use the accounts, in words, for example how often money comes in and whether securities are transferred in. Trimmed, 1 to 1,000 characters, else 400 `errors.ExpectedActivity`. |
| R31 | **Source of wealth, and the enhanced part.** `sourceOfWealth`: where the whole of the Customer's wealth comes from, in words; trimmed, 1 to 1,000 characters, else 400 `errors.SourceOfWealth`; `null` until someone writes it. The submission may also hold an **enhanced part**, `enhanced`: one or more circumstances, a reason, and which of the two sources the firm examines. A submission with one is prepared at the level `Enhanced`, and one without at `Standard`. Both belong to the submission, as the rest of the relationship. Field rules: [due-diligence-enhanced.md](due-diligence-enhanced.md) R4 to R12 (accepted 2026-12-14, landed 2026-12-14). |

### 4.5 What is missing

| ID | Rule |
| --- | --- |
| R18 | **Missing.** Both reads return `missing`: the items the record still lacks, as a list of names in this order: `FamilyName`, `DateOfBirth`, `Address`, `Purpose`. A record with no item missing is **complete**. A Customer with no record lacks all four. The list is worked out at the read from the submission in preparation and is not stored. The four are what the Act asks a firm to obtain for a customer who is one person: the full name, the date of birth and the address (section 15(a), (b) and (d)) and the nature and purpose of the relationship (section 17(a)). `firstName`, `middleNames`, `sourceOfFunds`, `expectedDeposits` and `expectedActivity` are never in the list. For a submission at the enhanced level the list goes on with `SourceOfWealth` and `SourceOfFunds`, each when the firm examines that source and its text is `null` ([due-diligence-enhanced.md](due-diligence-enhanced.md) R16; accepted 2026-12-14, landed 2026-12-14). The Customer's own read never lists them (R24). For a `Company`, a `Trust` and a record with related parties the list takes the names and the order of [due-diligence-entities.md](due-diligence-entities.md) R23, and each related party carries a list of its own (R24 there); for an `Individual` with no related party it is the list of this rule (accepted 2026-12-15, landed 2026-12-15). |
| R19 | **What complete does not mean.** No flow reads `missing` in this slice: a write is never refused because the record is incomplete, and nothing is opened or stopped by it. An incomplete record is not submitted ([due-diligence-decision.md](due-diligence-decision.md) R7, R9; accepted 2026-12-14, landed 2026-12-14). Complete means that four items are filled in. It does not mean that they are true, verified, or enough for the firm's programme (roadmap P1, P9). |

### 4.6 The reads and the write

| ID | Rule |
| --- | --- |
| R20 | **The staff read.** `GET /users/customers/{customerId}/due-diligence` → 200 with the item of §8.1: `holderKind`; `parties`, one entry with `id`, `kind`, `role` and `person` (`firstName`, `middleNames`, `familyName`, `dateOfBirth`, `address` with `lines`, `country`, `countryName`); `relationship` (`purpose`, `sourceOfFunds`, `expectedDeposits`, `expectedActivity`); `missing`; `updatedBy` (`{ id, name }` of the person who last wrote); `updatedAt`; `rowVersion`. It returns the submission in preparation. Each party entry also gets `unverified`: which of `Name` and `DateOfBirth` no verification in force covers ([due-diligence-evidence.md](due-diligence-evidence.md) R28, R36; accepted 2026-12-13, landed 2026-12-14). The write does not take the field. The read returns the content of the current submission and also gets `status`, `change`, `since`, `ready`, `submission` and `approved` ([due-diligence-decision.md](due-diligence-decision.md) R39, R40; accepted 2026-12-14, landed 2026-12-14). It also gets `level`, `enhanced`, `indicators` and `relationship.sourceOfWealth` ([due-diligence-enhanced.md](due-diligence-enhanced.md) R34; accepted 2026-12-14, landed 2026-12-14). It also gets `screening`: whether an answer of the screening is there, and more for a caller who holds `due-diligence.screen` ([due-diligence-screening.md](due-diligence-screening.md) R41; accepted 2026-12-14, landed 2026-12-15). It also gets `review`: whether the record is due for review, and the kinds of the open review reasons the caller may read ([due-diligence-review.md](due-diligence-review.md) R34; accepted 2026-12-15, landed 2026-12-15). It returns every party in the current submission: `entity` for an entity, the fields of a related party, `underDueDiligence` on each party and `missing` on a related one; `enhanced` carries `riskMitigated` ([due-diligence-entities.md](due-diligence-entities.md) R41; accepted 2026-12-15, landed 2026-12-15). Each party entry also gets `linkOpen`: whether a verification in force of the party that covers something has a link that is still open ([due-diligence-identity-checks.md](due-diligence-identity-checks.md) R30, R33; accepted 2026-12-16, landed 2026-12-16). `review.reasons` may name the kind `MonitoringAlert`, for a caller who holds `monitoring-alerts.manage` ([account-monitoring.md](account-monitoring.md) R23, R36; accepted 2026-12-16, landed 2026-12-16). Each party entry also carries `reliedOn` and `relianceRecordsAwaited`: whether a verification by reliance in force covers something of the party, and whether such a verification has verification records that were requested and have not come ([due-diligence-reliance.md](due-diligence-reliance.md) R33; accepted and landed 2026-12-17). |
| R21 | **No record.** For a Customer with no record the staff read returns 200 with `holderKind` `null`, `parties` empty, a `relationship` whose four fields are `null`, all four names in `missing`, and `null` for `updatedBy`, `updatedAt` and `rowVersion`. It is not a 404: 404 means that the caller cannot see the Customer (R1). |
| R22 | **The write.** `PUT /users/customers/{customerId}/due-diligence` → 204. The body is the whole document: `holderKind` (R5), `parties`, `relationship` and `rowVersion`. `parties` has exactly one entry, with `role` `Customer` and a `person` object with the fields of §4.3; anything else → 400 `errors.Parties`, `Parties must hold the customer and nothing else.` An entry may carry the `id` the read returned; an `id` that is not the stored one → 400 `errors.Parties`. `relationship` is an object with the four fields of §4.4. A field that is left out is read as `null`, so a write replaces everything: what the body does not carry is cleared. The first write creates the record, its submission number 1 and its Customer party; a later write replaces the content of the submission in preparation. A body with `tenantId`, `customerId`, `kind`, `missing` or any field this rule does not name → 400. The write is refused while the current submission is not in preparation: 400 `errors.Status`; after a decision a person starts a new submission first ([due-diligence-decision.md](due-diligence-decision.md) R6, R11; accepted 2026-12-14, landed 2026-12-14). The body also takes `relationship.sourceOfWealth` and `enhanced`, which is `null` or the enhanced part; left out, each is `null`, as every other field ([due-diligence-enhanced.md](due-diligence-enhanced.md) R6, R10; accepted 2026-12-14, landed 2026-12-14). `parties` takes 1 to 30 entries: exactly one of the role `Customer` and the others of the role `Related`, each with a `person` or an `entity`; a related party that the body leaves out leaves the submission, and a wrong shape has the message of that spec ([due-diligence-entities.md](due-diligence-entities.md) R40; accepted 2026-12-15, landed 2026-12-15). |
| R23 | **Row version.** `rowVersion` is required on the write: the value the read returned, and `null` while the Customer has no record. A stale value, `null` when a record exists, and a value when none exists → 409 `stale_row_version`. The token is that of the record: every write of this spec changes it, whichever table the change falls in. A write of the evidence of identity does not change it; a verification names it, so that it is of the particulars the person read ([due-diligence-evidence.md](due-diligence-evidence.md) R23; accepted 2026-12-13, landed 2026-12-14). |
| R24 | **The Customer's own read.** `GET /users/me/due-diligence` → 200 for a caller who is a Customer: `holderKind`; `parties`, one entry with `kind`, `role` and `person`; `missing`; `updatedAt`. It has no `relationship`, no `updatedBy`, no party `id` and no `rowVersion`: the texts of §4.4 are written by the firm and may hold what the firm thinks, and a Customer sees none of that (roadmap P8, Q13). A Customer with no record gets the empty form of R21 with the same fields left out. A caller of any other role → 404, as on `GET /users/me/tax-profile` (interest-run R5). The party entry also gets `unverified` and `documents`, the type and the time of each identity document of the party, and nothing else of the evidence ([due-diligence-evidence.md](due-diligence-evidence.md) R35; accepted 2026-12-13, landed 2026-12-14). The item also gets `status`, `Approved` or `InProgress`, and nothing else of the decision ([due-diligence-decision.md](due-diligence-decision.md) R43; accepted 2026-12-14, landed 2026-12-14). For a record at the enhanced level it stays as it is: `missing` lists only the four names of R18, `unverified` only `Name` and `DateOfBirth`, `documents` only identity documents, and nothing says the level ([due-diligence-enhanced.md](due-diligence-enhanced.md) R37; accepted 2026-12-14, landed 2026-12-14). Nothing of a screening or of a hit is on it ([due-diligence-screening.md](due-diligence-screening.md) R45; accepted 2026-12-14, landed 2026-12-15). Nothing of a review reason or of a no-update decision is on it ([due-diligence-review.md](due-diligence-review.md) R41; accepted 2026-12-15, landed 2026-12-15). For a `Company`, a `Trust` and a record with related parties it returns the Customer party, the names and the positions of the related parties, and in full the particulars of the party that holds the login; a record of an `Individual` with no related party reads as before ([due-diligence-entities.md](due-diligence-entities.md) R44; accepted 2026-12-15, landed 2026-12-15). |
| R25 | **No list of records.** No route lists records. The Customer item and list carry the state of a record, `dueDiligence`, and the mark `restricted`, and the list takes two filters for them ([due-diligence-decision.md](due-diligence-decision.md) R42; accepted 2026-12-14, landed 2026-12-14); they carry nothing of what a record holds. `dueDiligence` also carries `reviewDue`, with a filter on the list ([due-diligence-review.md](due-diligence-review.md) R40; accepted 2026-12-15, landed 2026-12-15). |

### 4.7 What stays, and what never leaves

| ID | Rule |
| --- | --- |
| R26 | **The name of a Customer does not change.** `Users.Name` stays the name the portals, the lists and the reports show, and stays 1 to 200 characters in one field (customers R3). A write to a record does not read or change it, and renaming a Customer does not change the record. The Customer item of customers §8.1 gains no field from a write of the record; the state of a record is on it by R25. |
| R27 | **Nowhere else.** The particulars and the relationship are returned by the three routes of this spec and by nothing else: no list, no report, no export, no other item. No domain event and no outbox event is raised by a write, so nothing carries them to another process. One more response holds a name and a date of birth: the evidence read returns, in a verification, the ones that verification kept, to the callers of the staff read ([due-diligence-evidence.md](due-diligence-evidence.md) R31; accepted 2026-12-13, landed 2026-12-14). From screening on, one thing leaves the platform: the `worker` sends the name and the date of birth of a party, and nothing else, to the screening provider of the Tenant's connection ([due-diligence-screening.md](due-diligence-screening.md) R18, R56; accepted 2026-12-14, landed 2026-12-15). From identity checks on, a second thing leaves: when a person of the firm asks for an identity check, the `worker` sends the name and the date of birth of the party and, when the check names one, the type, the issuing country, the number and the expiry date of one identity document, to the identity check provider of the Tenant's connection ([due-diligence-identity-checks.md](due-diligence-identity-checks.md) R18, R45; accepted 2026-12-16, landed 2026-12-16). Two documents print them since: the due diligence file of a Customer, for a holder of `due-diligence.file`, and the Due Diligence Register, which prints the legal name and the country of the address of the Customer party and nothing else of them ([due-diligence-file-and-register.md](due-diligence-file-and-register.md) R53; accepted 2026-12-16, landed 2026-12-17). A third document prints particulars since, the reliance file, for a holder of `due-diligence.file`: those of the parties in the approved submission, and nothing of the relationship but a source that the firm examined at the enhanced level ([due-diligence-reliance.md](due-diligence-reliance.md) R25, R26; accepted and landed 2026-12-17). |
| R28 | **Not in a log.** No log line, validation message or problem detail carries a value of §4.3 or §4.4. A validation message names the field and the rule, never the value that was sent. The request log names the command, the caller and the Customer, and none of the values of the body (§11, "Found while writing", says why this needs care). A test proves it for a write that succeeds and for one that fails. |
| R29 | **No event.** A write raises no domain event. No job runs for a record. |
| R30 | **Who and when.** A record keeps who last wrote it and when (`updatedBy`, `updatedAt`). What a write replaced is not kept: the submission is in preparation, and what was approved is what must be kept as it was (roadmap P4), which starts in KY3. |

Policies: none added.

---

## 5. Domain

| Type | Kind | Notes |
| --- | --- | --- |
| `DueDiligenceRecord` | aggregate (new), at most one per Customer | Tenant, Customer, `HolderKind`, its submissions and its parties, `RowVersion`. `Open(tenant, customer, holderKind, by, at)` creates it with submission 1 and the Customer party. `Prepare(holderKind, customerParticulars, relationship, by, at)` replaces the content of the submission in preparation and refreshes the record (R22, R23). `Missing()` is R18 |
| `DueDiligenceSubmission` | entity (new), child | `Number`, the relationship (`Purpose`, `SourceOfFunds`, `ExpectedDeposits` as `Money?`, `ExpectedActivity`), the particulars of each party, `UpdatedByUserId`, `UpdatedAt`. No status in this slice |
| `DueDiligenceParty` | entity (new), child | `PublicId`, `Kind`, `Role` |
| `PersonParticulars` | value object (new) | `FirstName`, `MiddleNames`, `FamilyName`, `DateOfBirth` (`DateOnly?`), `Address?`. Holds R9 and R10 |
| `Address` | value object (new) | 1 to 4 lines and a country code of `Countries`. Holds R11 |
| `HolderKind` | enum (new) | `Individual`. Reserved names, accepted by no write: `Company`, `Trust` |
| `PartyKind` | enum (new) | `Person`. Reserved name: `Entity` |
| `PartyRole` | enum (new) | `Customer` |
| `DueDiligenceItem` | enum (new) | `FamilyName`, `DateOfBirth`, `Address`, `Purpose`: the names of R18 |
| `User`, `CustomerTaxProfile` | — | Unchanged |

Invariants:

- A Customer has at most one record. The record and its Customer are of one Tenant, and the `User` it names has the role Customer.
- A record has exactly one party of the role `Customer`.
- A record has at least one submission, and in this slice exactly one.
- A submission has one set of particulars for each party of the kind `Person`.
- An address has a country and at least one line. Expected deposits have an amount and a currency.
- `Missing()` depends on the submission in preparation and on nothing else: no clock, no store.

Domain events:

- None.

Update [domain-model.md](../domain-model.md) in the same change.

---

## 6. Database

| Table | Change | Index / FK |
| --- | --- | --- |
| `DueDiligenceRecords` | add. `Id`, `TenantId`, `CustomerId`, `HolderKind int`. RowVersion + audit. No PublicId: a record is reached through its Customer | Unique `(CustomerId)`. Unique `(TenantId, Id)`. FK `(TenantId, CustomerId)` → `Users (TenantId, Id)`. CHECK `HolderKind = 0` |
| `DueDiligenceSubmissions` | add. `Id`, `TenantId`, `RecordId`, `Number int`, `Purpose nvarchar(1000) NULL`, `SourceOfFunds nvarchar(1000) NULL`, `ExpectedDepositsAmount decimal(18,4) NULL`, `ExpectedDepositsCurrency char(3) NULL`, `ExpectedActivity nvarchar(1000) NULL`, `UpdatedByUserId`, `UpdatedAt`. Audit | Unique `(RecordId, Number)`. Unique `(TenantId, Id)`. FK `(TenantId, RecordId)` → `DueDiligenceRecords`; `(TenantId, UpdatedByUserId)` → `Users`; `ExpectedDepositsCurrency` → `Currencies`. CHECK `Number >= 1`; CHECK amount and currency both set or both null; CHECK `ExpectedDepositsAmount >= 0` |
| `DueDiligenceParties` | add. `Id`, `PublicId`, `TenantId`, `RecordId`, `Kind int`, `Role int`. Audit | `PublicId` unique. Unique `(TenantId, Id)`. FK `(TenantId, RecordId)` → `DueDiligenceRecords`. CHECK `Kind = 0`; CHECK `Role = 0`. Unique filtered `(RecordId) WHERE Role = 0`: one Customer party per record |
| `DueDiligencePersonParticulars` | add. `SubmissionId`, `PartyId`, `TenantId`, `FirstName nvarchar(100) NULL`, `MiddleNames nvarchar(100) NULL`, `FamilyName nvarchar(100) NULL`, `DateOfBirth date NULL`, `AddressLine1` to `AddressLine4 nvarchar(100) NULL`, `AddressCountry char(2) NULL` | PK `(SubmissionId, PartyId)`. FK `(TenantId, SubmissionId)` → `DueDiligenceSubmissions`; `(TenantId, PartyId)` → `DueDiligenceParties`. CHECK `MiddleNames` only when `FirstName` is set; CHECK `DateOfBirth >= '1900-01-01'`; CHECK `AddressCountry` and `AddressLine1` both set or both null; CHECK a later address line only when the line before it is set |

Every FK is RESTRICT. No back-fill: a Customer without a row has no record (R4). The CHECKs on `HolderKind`, `Kind` and `Role` allow one value each; the item that opens a reserved name widens its CHECK.

The country is not a foreign key: `Countries` is a constant list in Domain and has no table (instrument-tax-attributes R6).

Script: `database/schema/0082_due_diligence_records.sql`. It also has the index `IX_DueDiligencePersonParticulars_PartyId`, for the FK to the party.

Update [database-design.md](../database-design.md) in the same change. Do not add EF migrations.

---

## 7. Application use cases

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Query | `GetCustomerDueDiligence` (new) | the item of R20 | R1, R20, R21 |
| Query | `GetMyDueDiligence` (new) | the item of R24 | R1, R24 |
| Command | `SaveCustomerDueDiligence` (new) | none | R1 to R3, R5, R9 to R11, R14 to R17, R22, R23 |

The feature folder is `src/Application/DueDiligence/`. The three load the Customer with the scope of the Customer routes: the same load, and the same 404, as `GetCustomerTaxProfile` and `SetCustomerTaxProfile`.

Where each rule lives:

| Rule | Where |
| --- | --- |
| The shape of a name, a date of birth and an address (R9 to R11) | `PersonParticulars` and `Address` in Domain; the validator calls them |
| The shape of the relationship (R14 to R17) | The validator, and `DueDiligenceSubmission` |
| What is missing (R18) | `DueDiligenceRecord.Missing()` in Domain, and one static form of it for a Customer with no record |
| One Customer party; one submission in preparation (R6, R7) | `DueDiligenceRecord` |
| Who may, and the 404s (R1) | The command and the two queries |
| Nothing of a value in the request log (R28) | The command is a class, not a record, and its `ToString()` names the command and the Customer and none of its properties |

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| GET | `/users/customers/{customerId}/due-diligence` | `customers.manage` or `customers.manage-own` | 200 item (R20, R21) | 401 / 403 / 404 |
| PUT | `/users/customers/{customerId}/due-diligence` | `customers.manage` or `customers.manage-own` | 204 (R22) | 400 / 401 / 403 / 404 / 409 |
| GET | `/users/me/due-diligence` | `users.me` | 200 item (R24) | 401 / 403 / 404 |

Both BFFs proxy the prefix `/users` already (bff-adviser-portal R20, bff-customer-portal R20). No allow-list changes, and no portal calls the routes in this slice.

### 8.1 Bodies

The write, `PUT /users/customers/{customerId}/due-diligence`, for a record that exists:

```json
{
  "holderKind": "Individual",
  "parties": [
    {
      "id": "0b9f3c52-7d1e-4a86-9c15-2e6a4f7b8d90",
      "role": "Customer",
      "person": {
        "firstName": "Jordan",
        "middleNames": "Mere",
        "familyName": "Lee",
        "dateOfBirth": "1984-03-17",
        "address": {
          "lines": ["12 Example Street", "Kelburn", "Wellington 6012"],
          "country": "NZ"
        }
      }
    }
  ],
  "relationship": {
    "purpose": "Long-term savings for retirement, in a managed portfolio.",
    "sourceOfFunds": "Salary as a teacher, and the sale of a house in 2025.",
    "expectedDeposits": { "amount": 60000, "currency": "NZD" },
    "expectedActivity": "A first deposit, then a deposit each month."
  },
  "rowVersion": "<base64>"
}
```

The staff item, `GET /users/customers/{customerId}/due-diligence`, after that write:

```json
{
  "holderKind": "Individual",
  "parties": [
    {
      "id": "0b9f3c52-7d1e-4a86-9c15-2e6a4f7b8d90",
      "kind": "Person",
      "role": "Customer",
      "person": {
        "firstName": "Jordan",
        "middleNames": "Mere",
        "familyName": "Lee",
        "dateOfBirth": "1984-03-17",
        "address": {
          "lines": ["12 Example Street", "Kelburn", "Wellington 6012"],
          "country": "NZ",
          "countryName": "New Zealand"
        }
      },
      "unverified": ["Name", "DateOfBirth"]
    }
  ],
  "relationship": {
    "purpose": "Long-term savings for retirement, in a managed portfolio.",
    "sourceOfFunds": "Salary as a teacher, and the sale of a house in 2025.",
    "expectedDeposits": { "amount": 60000, "currency": "NZD" },
    "expectedActivity": "A first deposit, then a deposit each month."
  },
  "missing": [],
  "updatedBy": { "id": "<user publicId>", "name": "Alex Adviser" },
  "updatedAt": "2026-12-15T02:10:00Z",
  "rowVersion": "<base64>"
}
```

The item of a Customer with no record is the first block of §1.1.

The Customer's own item, `GET /users/me/due-diligence`:

```json
{
  "holderKind": "Individual",
  "parties": [
    {
      "kind": "Person",
      "role": "Customer",
      "person": {
        "firstName": "Jordan",
        "middleNames": "Mere",
        "familyName": "Lee",
        "dateOfBirth": "1984-03-17",
        "address": {
          "lines": ["12 Example Street", "Kelburn", "Wellington 6012"],
          "country": "NZ",
          "countryName": "New Zealand"
        }
      },
      "unverified": ["Name", "DateOfBirth"],
      "documents": []
    }
  ],
  "missing": [],
  "updatedAt": "2026-12-15T02:10:00Z"
}
```

With no record: `"holderKind": null`, `"parties": []`, all four names in `missing`, `"updatedAt": null`.

`unverified` on the party entry of both items, and `documents` on the party entry of the Customer's own, are the fields of [due-diligence-evidence.md](due-diligence-evidence.md) (R35, R36; landed 2026-12-14). The blocks above show a record with no verification and no document; that spec's §8.1 shows them after a verification.

The write and the staff item also carry `relationship.sourceOfWealth` and `enhanced`, and the staff item `level` and `indicators`; the blocks above leave them out. They are the fields of [due-diligence-enhanced.md](due-diligence-enhanced.md) (R34 and its §8.1; accepted 2026-12-14, landed 2026-12-14).

### 8.2 Errors

All refusals are ordinary validation (400 with `errors`), except the stale row version. No `code` or `target` of [api-design.md](../api-design.md) §4.1 is added.

| Case | Answer |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| A SystemAdmin or a Customer on a `/users/customers/…/due-diligence` route | 403 |
| A caller of a disabled Tenant | 403 |
| A Customer of another Tenant; a Customer not assigned to the calling Adviser; an id that is not a Customer; an unknown id | 404, not 403 |
| `GET /users/me/due-diligence` by a caller who is not a Customer | 404 |
| `holderKind` missing, `Company`, `Trust` or unknown | 400 `errors.HolderKind` |
| `parties` missing, empty, with two entries, with a role that is not `Customer`, without `person`, or with an `id` that is not the stored one | 400 `errors.Parties` |
| A name longer than 100 characters | 400 `errors.FirstName` / `errors.MiddleNames` / `errors.FamilyName` |
| `middleNames` without `firstName` | 400 `errors.MiddleNames` |
| A date of birth that is no day, before 1900-01-01 or after today | 400 `errors.DateOfBirth` |
| An address with no line, an empty line, a fifth line or a line longer than 100 characters | 400 `errors.Lines` |
| An address with no country, or a code that is not in `Countries` | 400 `errors.Country` |
| A text of the relationship longer than 1,000 characters | 400 at its field |
| Expected deposits with a negative amount, more than 4 decimal places, no amount or no currency; a currency that is not enabled | 400 `errors.Amount` / `errors.Currency` |
| `tenantId`, `customerId`, or any field R22 does not name | 400 |
| `rowVersion` not in the body | 400 `errors.RowVersion` |
| A stale `rowVersion`; `null` when a record exists; a value when none exists | 409 `stale_row_version` |

No message repeats a value that was sent (R28). An incomplete record is not an error (R19).

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these rules.

---

## 9. UI

None in this slice. The section "Due diligence" of the Customer page in the Adviser Portal, and the Customer's own particulars on the Profile page of the Customer Portal, are KY4, with a spec in `adviser-portal/` and one in `customer-portal/`. The staff pages are [adviser-portal-due-diligence.md](../adviser-portal/adviser-portal-due-diligence.md) (accepted 2026-12-14, landed 2026-12-14): the tab Due diligence with the particulars and the relationship, and the form of the record at `/customers/:id/due-diligence/edit`. The Customer's page is [customer-portal-due-diligence.md](../customer-portal/customer-portal-due-diligence.md) (accepted 2026-12-14, landed 2026-12-14): their own particulars and what is still needed, on the Profile page.

### 9.1 Seeds and hosting

- No change to `webapi --seed-demo`, `TestSeed`, the Development smoke seed or the rich seed. No seeded Customer gets a record in this slice (point 14).
- The script of §6 runs with the schema applicator on the next start of `webapi` or `worker`. Every Customer that exists has no record.
- No setting, no AppHost resource, no secret. The simulator does not change.
- The showcase holds no record after this slice, so it holds no particulars of anyone. Only the owner signs in there today ([rich-seed-outside-development.md](rich-seed-outside-development.md)). Nothing stops a person who is signed in from typing the particulars of a real person into a record, as nothing stops them from typing a real bank account number today. The roadmap's Q16 is about documents, which come with KY2; logins for visitors ([future-plans.md](../future-plans.md) §6) decide what a shared login may write.

---

## 10. Tests

Suggested layout; the tests are the executable form of §4. The feature partition is `DueDiligence`.

| Project | Where | Assert |
| --- | --- | --- |
| Domain.UnitTests | `DueDiligence/DueDiligenceRecordTests` | R4 to R8: `Open` makes submission 1 and one Customer party of the kind `Person`; `Prepare` replaces the content and keeps the party and its PublicId; a second Customer party cannot be added; R18: `Missing()` for nothing filled, each of the four alone, all four, and the four items that never count |
| Domain.UnitTests | `DueDiligence/PersonParticularsTests`, `AddressTests` | R9 to R11: trimming, an empty string as `null`, 100 and 101 characters, one name only, a middle name without a first name; a date before 1900, on today, after today; 1, 4 and 5 lines, an empty line, a code in and out of `Countries`, lower case stored upper |
| Application.UnitTests | `DueDiligence/SaveCustomerDueDiligenceValidatorTests` | R5, R14 to R17, R22: each 400 of §8.2 at its field with its message; a reserved kind; two parties; a wrong role; a text of 1,000 and of 1,001 characters; an amount with 5 decimal places; amount without currency |
| Application.FunctionalTests | `DueDiligence/GetCustomerDueDiligenceTests` | R1, R20, R21: the empty item for a Customer with no record; the item after a write, with `countryName` and `updatedBy`; a TenantAdmin and the assigned Adviser → 200; another Adviser → 404; a SystemAdmin and a Customer → 403; no Bearer → 401 not 302; the two-tenant fixture: another Tenant's Customer id → 404 |
| Application.FunctionalTests | `DueDiligence/SaveCustomerDueDiligenceTests` | R2, R3, R22, R23, R26, R30: the first write creates the record and the read returns it; a partial write, then a full one; a field left out is cleared; the party id stays across writes; a Disabled Customer is written; `Users.Name` and the Customer item are unchanged; each 409 of R23; the 400s over HTTP for one case per field; another Adviser → 404 and nothing stored; the two-tenant fixture: a write to another Tenant's Customer → 404 and nothing stored; a currency that is not enabled → 400 |
| Application.FunctionalTests | `DueDiligence/GetMyDueDiligenceTests` | R24: a Customer reads their own particulars and `missing`; the item has no `relationship`, `updatedBy`, party `id` or `rowVersion`; with no record the empty form; a TenantAdmin, an Adviser and a SystemAdmin → 404; a Customer cannot reach another Customer's record by any route |
| Application.FunctionalTests | `DueDiligence/DueDiligencePrivacyTests` | R27, R28: after a write that succeeds and one that fails validation, no captured log line holds the family name, the date of birth, an address line or a text of the relationship; no outbox row was written; `GET /users/customers` and `GET /users/customers/{id}` hold none of them |
| Infrastructure.IntegrationTests | All of it (the change touches `database/schema/`); `AppliedSchema/DueDiligenceSchemaTests` | The four tables with their keys and CHECKs; the tenant composite keys; one record per Customer; one Customer party per record; a reserved `HolderKind`, `Kind` or `Role` refused by the CHECK; address lines in order; no middle names without a first name; amount and currency together |

No Simulator.Tests: the simulator does not change. No portal test: no page changes. The new functional fixtures are `[Parallelizable]`.

---

## 11. Locked in this spec

No new ADR. [ADR 0020](../adr/0020-account-custody-mode.md) left "the legal structure of the holder" to a later KYC domain; R5 is where it lands, and the ADR gets a dated note when this spec is accepted.

| Item | Lock |
| --- | --- |
| The record | At most one per Customer, created by the first write, never deleted |
| Its shape | A record has submissions and parties; the particulars of a person belong to a party in a submission; the relationship belongs to the submission |
| In this slice | One submission, in preparation; one party, the Customer, of the kind `Person` |
| Kind of holder | `Individual`; `Company` and `Trust` were reserved and are open with KY8, with related parties ([due-diligence-entities.md](due-diligence-entities.md) R4, R8; accepted 2026-12-15, landed 2026-12-15) |
| Particulars | First name, middle names, family name, date of birth, an address of 1 to 4 lines and a country |
| Relationship | Purpose, source of funds, expected deposits in a year, expected activity |
| Complete | Family name, date of birth, address and purpose are filled. Read, not stored; nothing depends on it yet |
| Who | The Customer permissions of today; one person; the Customer reads their own particulars |
| The write | The whole document by `PUT`, with the row version of the record |
| `Users.Name` | Unchanged, beside the legal name |
| Elsewhere | Returned by three routes and nothing else; in no log |
| Script | One: four tables |
| Permissions, problem codes, events, settings, ports, jobs, pages, seeds | None |

### The law read for this spec

Read on 2026-12-12 from local copies (roadmap §11, S17 and S18): the Anti-Money Laundering and Countering Financing of Terrorism Act 2009 as at 1 July 2026, and the Privacy Act 2020 as at 8 October 2026. The platform records; the firm decides what its own programme needs (roadmap P1).

| What this spec does | What was read |
| --- | --- |
| A record for the Customer; one party for one person (R4, R7) | Section 11(1): due diligence is done on the customer, any beneficial owner and any person acting on behalf. Section 11(2): a customer who is an individual is treated as their own beneficial owner unless the firm has reasonable grounds to suspect otherwise |
| Name, date of birth, address (R9 to R11, R18) | Section 15: the full name, the date of birth, the address or registered office. Section 15(c) and (e), the relationship to the customer and a company identifier, do not apply to a customer who is one person |
| The address is written down and not verified (R11) | Section 16(1)(a): the firm satisfies itself that what section 15 asks for is correct, "other than the information obtained under section 15(d)". At the enhanced level it is verified according to the level of risk (section 24(1)(b)): KY5 |
| Purpose (R14, R18) | Section 17(a): "information on the nature and purpose of the proposed business relationship" |
| Source of funds, expected deposits, expected activity (R15 to R17) | Section 17(b): "sufficient information to determine whether the customer should be subject to enhanced customer due diligence". Section 31(2)(a): later activity is compared with "the reporting entity's knowledge about the customer and the customer's business and risk profile". The Act names none of the three fields at the standard level; they are optional here |
| No field beyond these (R12) | Privacy Act, principle 1: personal information is collected only when it is necessary for a lawful purpose |
| The Customer reads their particulars (R24) | Privacy Act, principle 3(1)(g) names "the rights of access to, and correction of, information". The principles on access and correction themselves (6 and 7) were not read; a formal request is the firm's |
| Few readers, no log (R1, R27, R28) | Privacy Act, principle 5 (roadmap §2): safeguards against access the agency did not authorise |
| Nothing is deleted (R4) | Section 50: the records of identity are kept for at least 5 years after the business relationship ends. Section 51: the firm keeps the records of how the relationship was established and of its nature and purpose. The end of that time is KY16 |

Not read for this spec, because it does not rest on them: the regulations, the identity verification code of practice (KY2), and anything on companies and trusts (KY8). No rule made under section 156B of the Act was looked for; one could add to what section 15 asks (section 15(f)).

### Points confirmed

Each point states the recommendation, written into the rules above, and the alternative. Point 3 was decided by the user; the other seventeen were confirmed as recommended on 2026-12-12.

1. **A record has submissions and parties from this slice on** (R6 to R8; roadmap P4, P11, Q15). Recommended: four tables now. The roadmap's confirmed answer is that each approved submission is a whole snapshot and that a change after an approval is a new submission beside it. With the particulars on a party in a submission, KY3 adds a status and freezes rows, KY2 hangs evidence on a party, and KY8 adds parties; none of them moves a column. Alternative: the particulars as columns of one row per Customer, as the tax profile is, and a snapshot table added by KY3 that copies them at approval. It is smaller today and leaves two sets of the same columns later.
2. **The name "submission" for a set that is still being prepared** (R6). Recommended: it is the roadmap's word for the unit that is approved and kept, and one name for one row through its life is simpler than two. "A submission in preparation" reads a little oddly. Alternative: "version", which collides with the row version in the same JSON; or "draft" until it is submitted and "submission" after, which is two names for one row.
3. **First name, middle names and family name, in place of one full name** (R9). Decided by the user on 2026-12-12: three fields. The roadmap's working field is "the full legal name", and the first form of this spec had two fields, given names and family name. Fields can always be joined into one name, and one name cannot be split without asking the person again; a provider of electronic identity checks (KY9) is likely to ask for the three apart. A person with one name has it in the family name. The cost: a passport prints the given names together, so the person who writes the record decides where the first name ends. Alternatives that were not taken: one field `fullName` of 1 to 200 characters, which fits every naming custom without a rule; two fields, given names and family name, which follow the document and leave the split to KY9.
4. **An address is 1 to 4 lines and a country** (R11; roadmap KY1 "Also decide"). Recommended: as the roadmap. Lines fit every country and are what a statement prints; the country is the one part a later item reads (the facts of KY5, the non-resident count of the annual report in KY11). Alternative: street, suburb, city, region and postcode as fields, which suits New Zealand and Australia and fits other countries badly.
5. **A write may be partial, and "complete" is four items** (R18, R19, R22). Recommended: a file is gathered over days, and the roadmap's "smallest file that is complete" names these four beside what KY2 and KY3 add. Alternative: every write must carry the four, as a tax profile write carries all three attributes; then nothing can be saved until the Customer has given everything.
6. **Expected deposits are an amount in a currency** (R16). Recommended: the roadmap asks for "the deposits and activity the firm expects", and a rule of KY10 ("deposits far beyond the activity the file expects") can only compare a number. One figure a year in one currency is an estimate, and the text beside it holds the rest. Alternative: text only, and KY10 adds a figure when it knows what it compares.
7. **No occupation or nationality, and the phone number goes on the Customer, not on the record** (R12; roadmap KY1 "Also decide" asks about the phone number). Recommended for the first two: none. Section 15 names neither, the Privacy Act asks that only what is needed is collected, and the source of funds in the Customer's words usually says what a person does for a living. A field is easy to add when an item needs it. The phone number: it was asked for on 2026-12-12, as something a firm always needs of a Customer, and the answer then was that it may come later if it does not fit here. It does not fit here for two reasons. The particulars are kept in submissions, so from KY3 on a new phone number would be a new submission that a second person approves, as a new address is; that is right for an address, which the Act asks for, and wrong for a phone number. And a phone number is how the firm reaches a Customer, which is what the email address on the `User` is. It belongs there: a column of `Users`, a field of the Customer item, of the create and the update of a Customer and of `/users/me`. That changes an accepted spec and a form of the Adviser Portal, and it needs one rule of its own: the update of a Customer replaces the name today, and a body without the new field must leave a stored number alone. It is a small slice of its own, not part of the KYC roadmap. Alternative: an optional phone number in the particulars of this slice, which ships it sooner and puts it behind an approval later.
8. **The legal name stands beside `Users.Name`** (R26; roadmap KY1 "Also decide"). Recommended: as the roadmap. `Name` is on every list, report and page, and a Customer may be known by a name that is not their legal one. Alternative: the legal name replaces `Name`, which changes what every report prints on the day a record is first written.
9. **Tax residency stays in the tax profile** (R12; roadmap KY1 "Also decide"). Recommended: as the roadmap. The interest run and the dividends read it there, and the country of the address is not a tax residency.
10. **The Customer reads their particulars and what is missing, and not the relationship** (R24; roadmap Q13, P8). Recommended: the roadmap's answer names "their own particulars". The four texts and the figure are typed by the firm, and a free text can hold a judgment. Alternative: the Customer also reads the purpose and the source of funds, which are meant to be their own words.
11. **No new permission, and one person writes** (R1, R2; roadmap Q9, Q6). Recommended: the roadmap's first level, "the particulars: whoever can read the Customer today". The second person belongs to the approval. Alternative: a permission `due-diligence.manage`, which would let a firm keep an Adviser from the particulars of their own Customer; no role needs that today.
12. **One `PUT` of the whole document, with `parties` as a list of one** (R22). Recommended: an Adviser fills in one form and saves it, with one row version; and the list keeps the shape a trust needs (roadmap P11). The cost is a list that always has one entry for now. Alternative: `person` in place of `parties` on the write, simpler today and a second shape in KY8; or a route per party, which is two calls and two row versions for one form.
13. **A Customer with no record reads as an empty item, not as 404** (R21). Recommended: as a tax profile that was never saved, and 404 keeps its one meaning on these routes. The `null` row version says that nothing is saved.
14. **No seed gets a record** (§9.1; roadmap P12, Q5). Recommended: the roadmap gives the seeded people approved files when the gate lands, in KY3, and a record without a status and without a page shows nothing in Development. Alternative: the rich seed gives two thirds of its Customers a record now, some of them incomplete, so that KY4 starts with data.
15. **Nothing is kept of what a write replaced** (R30). Recommended: before an approval a record is a working paper, and the roadmap keeps "what was approved". Alternative: a row per write, which is a history of typing errors with personal information in it.
16. **The date of birth runs from 1900-01-01 to the current UTC day, and no age is refused** (R10). Recommended: the bounds catch a mistyped year, and whether a firm takes a Customer who is a minor is the firm's. A day that has begun in New Zealand and not yet in UTC is refused for some hours; it would be the birthday of a Customer born that morning.
17. **The reserved names** (R5, R7). Recommended: `Company` and `Trust` for the kind of holder and `Entity` for the kind of party, named now and accepted by nothing, as the roadmap's Q3 asks. KY8 may add others (a partnership, an estate). Alternative: no reserved name until KY8.
18. **The routes are under `/users/customers` and `/users/me`** (§8; roadmap KY1 "Changes"). Recommended: "a sub-resource of a Customer, as the tax profile is". Both BFFs proxy the prefix. Alternative: a namespace `/due-diligence`, which the later items (a list for a TenantAdmin, alerts) may want anyway and can add then.

Five glossary terms are new, in [glossary.md](../glossary.md): **Due diligence record**, **Submission (of a due diligence record)**, **Party (of a due diligence record)**, **Particulars** and **Kind of holder**.

### Found while writing

- **The request log prints the values of some requests.** Three pipeline behaviours log the request object, and the logger writes its `ToString()`: a request declared as a class prints its type name, and one declared as a `record` prints every property with its value. It is a known issue with the details: [request-log-prints-record-requests.md](../known-issues/request-log-prints-record-requests.md). R28 asks that the command of this slice prints no value and that a test proves it. A rule for every request is a change of its own.
- **Neither BFF proxies `/countries`.** The route exists for any authenticated caller (instrument-tax-attributes R6), and no portal page calls it. The reads of this slice return `countryName` so that a page can show an address. The form of KY4 needs the list of countries to choose from, and adds the prefix to the allow-list of the Adviser Portal's BFF then.
- **`existing customer` is a term of the Act.** It means a customer from before the Act applied to the firm (section 5(1)). This spec says "a Customer that exists" or "a Customer with no record" and never "existing customer".
- **A Customer who acts for someone else has no field.** Section 11(2) treats an individual as their own beneficial owner unless the firm suspects otherwise. Until KY8 a record has no second person, so a firm that learns of one writes it in the purpose.
- **A notice to the person is the firm's.** Principle 3 of the Privacy Act asks that a person is made aware of what is collected, why, under which law and by whom. The platform has no such text. The Customer's own read shows them what is held, once KY4 gives it a page.
- **Principles 6 and 7 of the Privacy Act, on access and correction, were not read.** R24 does not rest on them.
- **`customers.md` §1 still says that there is no Customer Portal client.** The glossary and [customer-portal.md](../customer-portal/customer-portal.md) say otherwise. Not changed here.
- **The Customer Statement prints no address.** The address of this slice is the one [reports-roadmap.md](../roadmaps/reports-roadmap.md) F1 waits for; printing it and sending to it stay with F1. Whether that address is where a person lives or where their post goes is a question for F1.

### Found while building

- **The request log named the command and not the Customer.** A command declared as a class prints its type name and nothing else, so the Customer that R28 asks the log to name was not in it. `SaveCustomerDueDiligenceCommand.ToString()` prints the name of the command and the Customer's PublicId. The [known issue](../known-issues/request-log-prints-record-requests.md) says so in its workaround.
- **The test of R28 reads what the host logged.** The functional web host captures every line it logs (`CapturedWebApiLogs`, cleared before each test). The test writes a record, then sends a write that fails validation, one with a stale row version and one with an unknown field, and finds none of the values in any line.
- **A field the rule does not name is refused by the reader of the body**, as on the tax profile: 400 with a title and no `errors`. Each object of the body refuses its own unknown fields, so `kind` on a party and `occupation` on a person are refused the same way.
- **A party `id` on the first write is 400 `errors.Parties`**: there is no stored id for it to match. The row version is checked first, so a `rowVersion` sent with no record is 409.
- **A `dateOfBirth` that is an empty string is 400 `errors.DateOfBirth`.** It is not a day, and it is not read as `null`.
- **An amount is read by its value.** `60000.00000` has five decimal places as typed and is taken, since it is an amount of four. The read returns the amount as the column `decimal(18,4)` holds it.
- **Every write changes the record's row version.** The handler marks the record changed, so a write that changes only the submission or the particulars still changes the token (R23).
- **Three domain types more than §5 names:** `DueDiligenceRelationship`, the value of §4.4 that holds R14 to R17; `DueDiligencePersonParticulars`, the entity of the fourth table; and `DueDiligenceRefusal`, a field and a message. The validator reports what the domain refuses, so a rule and its message are written once.
- **The load of the Customer is the tax profile's**, written again in `DueDiligenceReader.CustomerAsync`: the same query and the same 404. One helper for both is a refactor of its own.

Still open, not this slice:

- The status, the decision, the risk rating and the gate (KY3: [due-diligence-decision.md](due-diligence-decision.md), accepted 2026-12-14, landed 2026-12-14)
- The pages (KY4): the staff pages landed with their spec, [adviser-portal-due-diligence.md](../adviser-portal/adviser-portal-due-diligence.md) (accepted 2026-12-14, landed 2026-12-14), and so did the Customer's page, [customer-portal-due-diligence.md](../customer-portal/customer-portal-due-diligence.md) (the same)
- The enhanced level, the source of wealth and a verification of a source (KY5: [due-diligence-enhanced.md](due-diligence-enhanced.md), accepted 2026-12-14, landed 2026-12-14)
- Companies, trusts and further parties (KY8: [due-diligence-entities.md](due-diligence-entities.md), accepted 2026-12-15, landed 2026-12-15). Other kinds of holder and joint holders stay open
- A page for the list of the Customers with no record or an incomplete one: it is the Customers list with its filters ([adviser-portal-due-diligence.md](../adviser-portal/adviser-portal-due-diligence.md), "The Customers list"; the filters are due-diligence-decision R42 and R48)
- A list of purposes or of sources of funds to choose from, as a Tenant setting
- A history of the writes before an approval
- A rule for the whole request log ([known issue](../known-issues/request-log-prints-record-requests.md))
- A phone number of a Customer, as a contact detail on the `User` (point 7)
- Encryption of the particulars at rest (with deployment.md, roadmap Q7)

---

## 12. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-12-12), except the rows marked "with the code", which changed when it landed (2026-12-12). Each changed rule says that it is accepted and landed.

| Doc | Change |
| --- | --- |
| [kyc-roadmap.md](../roadmaps/kyc-roadmap.md) | §9 row 1: accepted. KY1: its spec and what it decided, the three name fields in place of one among them. §8: Q2, Q3 and Q15 are written as rules, with the rule ids. With the code: §1.1 and §3, what the platform holds; §1.2, the row on the name of a Customer |
| [customers.md](customers.md) | "What belongs to a Customer besides the person": a third entry, the due diligence record, with its three routes, who writes and what the Customer reads. R3: `Name` is not the legal name. §8: the sub-resource. "Still open": a phone number of a Customer (point 7). History row |
| [interest-run.md](interest-run.md) | R2: tax residency stays in the tax profile and is not on the due diligence record. History row |
| [accounts.md](accounts.md), [custody-modes.md](custody-modes.md) | None. Checked at acceptance (2026-12-12): a Custodial account opens as today; the gate is KY3 |
| [bff-adviser-portal.md](bff-adviser-portal.md), [bff-customer-portal.md](bff-customer-portal.md) | The route tables: the new routes under the prefix `/users`, with "no page calls it yet" |
| [customer-portal.md](../customer-portal/customer-portal.md), [adviser-portal.md](../adviser-portal/adviser-portal.md) | None. Checked at acceptance (2026-12-12): no page reads or writes a record before KY4 |
| [api-design.md](../api-design.md) | §6: the Customers row gains the sub-resource. §7.4: the three routes, the item, the 400 and 409 cases. Change log |
| [domain-model.md](../domain-model.md) | A new section §8.31: `DueDiligenceRecord`, its submission, its party, `PersonParticulars`, `Address`, the enums. §7: the line on KYC names what is still out. Change log |
| [database-design.md](../database-design.md) | §9: the script, not written yet. A new section §11.26 for the four tables. Change log |
| [adr/0020-account-custody-mode.md](../adr/0020-account-custody-mode.md) | A line under "Links": the legal structure of the holder is `holderKind` on the due diligence record (R5). The body is not rewritten |
| [glossary.md](../glossary.md) | The five terms: accepted, not landed. "Customer": has at most one due diligence record. "Tax profile": it is not a due diligence record |
| [function-plan.md](../function-plan.md) §7 | The row "KYC / AML": the spec of the record is accepted and not built; the rest is planned. With the code: §3, what is built |
| [features/README.md](README.md), [README.md](../README.md), [index.md](../index.md) | Status: KY1 accepted. "Current work" of the README names this spec |
| [known-issues/request-log-prints-record-requests.md](../known-issues/request-log-prints-record-requests.md) | The status of this spec |
| [reports-roadmap.md](../roadmaps/reports-roadmap.md) | With the code: F1 has an address to send to |

---

## 13. Where the code and its tests are

| Part | Code | Tests |
| --- | --- | --- |
| Particulars and address (R9 to R11) | `src/Domain/DueDiligence/PersonParticulars.cs`, `Address.cs`, `DueDiligenceRefusal.cs` | unit `tests/Domain.UnitTests/DueDiligence/PersonParticularsTests.cs`, `AddressTests.cs` |
| Record, submission, party, relationship, what is missing (R4 to R8, R14 to R18) | `src/Domain/Entities/DueDiligenceRecord.cs`, `DueDiligenceSubmission.cs`, `DueDiligenceParty.cs`, `DueDiligencePersonParticulars.cs`; `src/Domain/DueDiligence/DueDiligenceRelationship.cs`; `src/Domain/Enums/HolderKind.cs`, `PartyKind.cs`, `PartyRole.cs`, `DueDiligenceItem.cs` | unit `DueDiligenceRecordTests.cs`, `DueDiligenceRelationshipTests.cs` |
| Tables and mapping (§6) | `database/schema/0082_due_diligence_records.sql`; `src/Infrastructure/Data/Configurations/DueDiligenceRecordConfiguration.cs` | integration `AppliedSchema/DueDiligenceSchemaTests.cs`, `TenantCompositeKeysSchemaTests.cs`; `Data/TenantQueryFilterTests.cs` |
| Staff read (R1, R20, R21) | `src/Application/DueDiligence/GetCustomerDueDiligence.cs`, `DueDiligenceReader.cs`, `DueDiligenceDto.cs`; `src/Web/Endpoints/DueDiligenceRecords.cs` | functional `tests/Application.FunctionalTests/DueDiligence/GetCustomerDueDiligenceTests.cs` (with `DueDiligenceHttp.cs`) |
| Write (R2, R3, R5, R9 to R11, R14 to R17, R22, R23, R26, R30) | `SaveCustomerDueDiligence.cs`; `DueDiligenceRecords.cs` | unit `tests/Application.UnitTests/DueDiligence/SaveCustomerDueDiligenceValidatorTests.cs`; functional `SaveCustomerDueDiligenceTests.cs` |
| The Customer's own read (R24) | `GetMyDueDiligence.cs`; `src/Web/Endpoints/Users.cs` | functional `GetMyDueDiligenceTests.cs` |
| Nothing in a log, an event or another item (R27, R28) | `SaveCustomerDueDiligence.cs` (`ToString()`) | functional `DueDiligencePrivacyTests.cs`; `tests/Application.FunctionalTests/Infrastructure/CapturedWebApiLogs.cs` |

---

## 14. History

What changed in this file after it was accepted. The text of each change is in git (`git log -p -- docs/features/due-diligence-records.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-12-16 | [account-monitoring.md](account-monitoring.md) | R16: a monitoring rule compares the deposits of 365 days with `expectedDeposits`. R20: the kind `MonitoringAlert` in `review.reasons`. No rule changed. Accepted, not landed |
| 2026-12-16 | [account-monitoring.md](account-monitoring.md) | R16, R20: landed as written. No rule changed |
| 2026-12-16 | [due-diligence-identity-checks.md](due-diligence-identity-checks.md) | R20: `linkOpen` on a party entry of the staff read. R27: the check of an identity is a second thing that leaves the platform. Accepted, not landed |
| 2026-12-16 | [due-diligence-identity-checks.md](due-diligence-identity-checks.md) | R20, R27: landed as written. `linkOpen` is on every party entry of the staff read, `false` for a party with no open link |
| 2026-12-15 | [due-diligence-entities.md](due-diligence-entities.md) | R5: three kinds, none reserved, and when the kind may change. R7: a party of the kind `Entity` and of the role `Related`; the parties of a submission. R18: the names of `missing` by kind. R20, R22, R24: the new fields of the reads and the write. §2 "Out" and "Still open": companies and trusts have their spec. Accepted, not landed |
| 2026-12-15 | [due-diligence-entities.md](due-diligence-entities.md) | Landed with the code: the rules named in the row above hold as written. No rule changed |
| 2026-12-15 | [due-diligence-review.md](due-diligence-review.md) | R20: `review` on the staff read. R24: the Customer's read gets nothing of a review. R25: `reviewDue` on the Customer item and list. Accepted, not landed |
| 2026-12-15 | [due-diligence-review.md](due-diligence-review.md) | Landed with the code: the rules named in the row above hold as written. No rule changed |
| 2026-12-15 | [due-diligence-screening.md](due-diligence-screening.md) | Landed: R20, R24 and R27 as the screening spec says them. No rule changed |
| 2026-12-14 | [due-diligence-screening.md](due-diligence-screening.md) | R20: `screening` on the staff read. R24: the Customer's read holds nothing of it. R27: the name and the date of birth of a party leave the platform in a check. §2 "Out": screening has its spec. Accepted, not landed |
| 2026-12-14 | [due-diligence-enhanced.md](due-diligence-enhanced.md) | R15: a verification can cover the source of funds. A new rule, R31: `sourceOfWealth` and the enhanced part. R18: two more names at the enhanced level. R20, R22: the new fields. R24: what the Customer's read leaves out. §8.1: a note on the new fields. "Still open": KY5 has its spec. Accepted, not landed |
| 2026-12-14 | [due-diligence-enhanced.md](due-diligence-enhanced.md) | Landed: `sourceOfWealth` and the enhanced part, the two names of `missing` at the enhanced level, the new fields of the write and the staff read, and what the Customer's read leaves out, as built. No rule changed |
| 2026-12-14 | [adviser-portal-due-diligence.md](../adviser-portal/adviser-portal-due-diligence.md), [customer-portal-due-diligence.md](../customer-portal/customer-portal-due-diligence.md) | Landed: the staff pages, the prefix `/countries` of the Adviser Portal BFF and the Customer's page as built; §9 and "Still open" say so. No rule changed |
| 2026-12-14 | [customer-portal-due-diligence.md](../customer-portal/customer-portal-due-diligence.md) | §9: the Customer's page. "Still open": the pages have their specs. No rule changed. Accepted, not landed |
| 2026-12-14 | [adviser-portal-due-diligence.md](../adviser-portal/adviser-portal-due-diligence.md) | §9: the staff pages. "Still open": the pages and the list have their spec. The BFF of the Adviser Portal gains the prefix `/countries`, which "Found while writing" left to KY4. No rule changed. Accepted, not landed |
| 2026-12-14 | [due-diligence-decision.md](due-diligence-decision.md) | R6: the status of a submission and the actions on it. R19: an incomplete record is not submitted. R20, R24: the new fields of the two reads. R22: the write is refused outside preparation. R25, R26: the state of a record on the Customer item and list. "Still open": KY3 has its spec. Accepted, not landed |
| 2026-12-14 | [due-diligence-evidence.md](due-diligence-evidence.md) | That spec landed: R20, R23, R24 and R27 say so. §8.1: the two items show `unverified` and `documents`. "Still open": KY2 leaves it. No rule changed |
| 2026-12-13 | [due-diligence-evidence.md](due-diligence-evidence.md) | R20, R24: `unverified` on a party entry, and `documents` on the Customer's own. R23: a write of the evidence does not change the row version. R27: the evidence read returns the name and the date of birth a verification kept. §8.1: a note on the new fields. Accepted, not landed |
| 2026-12-16 | [due-diligence-file-and-register.md](due-diligence-file-and-register.md) | R27: the due diligence file and the register print the particulars. R4: the keep-until day is shown; nothing is deleted. No rule of the record changed. Accepted, not landed |
| 2026-12-17 | [due-diligence-file-and-register.md](due-diligence-file-and-register.md) | The rows of 2026-12-16 above landed as written. No rule changed |
| 2026-12-17 | [compliance-role.md](compliance-role.md) | R1, R2: `due-diligence.manage` as a third name, and a ComplianceOfficer among the people who write. No rule of a record changed. Accepted, not landed |
| 2026-12-17 | [compliance-role.md](compliance-role.md) | R1, R2: landed as written. No rule changed |
| 2026-12-17 | [due-diligence-reliance.md](due-diligence-reliance.md) | R20: `reliedOn` and `relianceRecordsAwaited` on a party. R27: the reliance file prints the particulars of an approved submission. No rule of a record changed. Accepted, not landed |
| 2026-12-17 | [due-diligence-reliance.md](due-diligence-reliance.md) | The row above landed as written. No rule changed |
| 2026-12-28 | [fund-tax-statements.md](fund-tax-statements.md) | §2 and R12: a note that the IRD number is stored on the tax profile and not on the record. No rule changed. Accepted 2026-12-28, landed 2026-12-28 |
