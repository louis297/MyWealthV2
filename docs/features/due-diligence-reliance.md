---
title: "Due diligence done by someone else"
status: accepted
language: en
owner: ""
created: 2026-12-17
last_updated: 2026-12-17
related:
  - ../roadmaps/kyc-roadmap.md
  - ../roadmaps/reports-roadmap.md
  - ../function-plan.md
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
  - compliance-role.md
  - migration-batches.md
  - custody-modes.md
  - customers.md
  - tenants.md
  - reports.md
  - bff-adviser-portal.md
  - bff-customer-portal.md
  - ../adviser-portal/adviser-portal-due-diligence.md
  - ../adr/0013-roles-authorization-single-user-table.md
  - ../adr/0021-outside-parties-behind-ports.md
  - ../architecture.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../glossary.md
  - ../known-issues/request-log-prints-record-requests.md
---

# Due diligence done by someone else

Candidate **KY14** of [kyc-roadmap.md](../roadmaps/kyc-roadmap.md), the second of the order its §9.1 suggests: "due diligence done by someone else". It writes the roadmap's **Q22** as rules, confirmed with it, and answers the four points of the candidate's "Also decide".

Today every verification on a due diligence record is the statement of a person of the firm that they verified something, by one of four methods ([due-diligence-evidence.md](due-diligence-evidence.md) R24, R26). A firm often does not verify a Customer itself. It takes over Customers from a previous provider, it gets Customers through another firm that already knows them, it is in a group with the firm that holds the assets, or it pays an outsourcing firm to do the checks. Such a firm has no place to say so: it records the method `Other` with a note, or `InPerson` for a meeting that nobody of the firm attended. The other direction has no place either. A firm that is asked by another firm for what it holds to identify a Customer has only the due diligence file, which is whole: it prints the rating, the hits and the alerts, and those never leave the firm ([due-diligence-file-and-register.md](due-diligence-file-and-register.md) R18).

The Act lets a firm rely on someone else for its customer due diligence in three ways: on a member of its designated business group (section 32), on another reporting entity or its equivalent overseas (section 33), and on an agent (section 34). The firm that relies stays responsible in each.

This slice adds three things:

- **A reliance arrangement.** The firm's record of its arrangement with one other firm: who that firm is, on what basis the due diligence is done by someone else, in which direction, and since when.
- **A verification by reliance.** A fifth method of a verification, `Reliance`, which names an arrangement. With it come the **verification records**: whether the firm asked the other firm for the copies of what it used to verify, and whether they came.
- **A reliance file.** What the firm hands to a firm that relies on it: the identity information of an approved record and, as an archive, the copies of the documents. It holds nothing of what the firm thinks of the Customer.

New: the resource `/reliance-arrangements` (five routes); one permission, `reliance-arrangements.manage`, a ninth compliance permission; the method `Reliance` on a verification, with two routes for its verification records; `POST /users/customers/{customerId}/due-diligence/reliance-file`; a ninth kind of review reason, `RelianceEnded`; a mark and two counts in the Due Diligence Register; one script; four glossary terms. No domain event, outbox event, port, job or queue, and no problem code. No page. No change to how a record is submitted, decided or rated, to a screening, to the gate on Custodial accounts or to a restriction.

**Status is `accepted` (2026-12-17), landed 2026-12-17.** It is a build contract. Where the code and its tests are: §14. The twenty-three points of §11 were confirmed as recommended on 2026-12-17. The docs listed in §13 were changed with the acceptance, and the rows marked "with the code" when it landed. What building it found is in §11, "Found while building".

Nothing in this spec claims that a firm which records an arrangement here may rely on the other firm, that a verification by reliance meets a condition of the Act, or that a reliance file is the identity information or the verification information the Act asks one firm to give another (roadmap P9). §11 names what was read for it.

---

## 1. Summary

| | Today | After this slice |
| --- | --- | --- |
| A verification that another firm made | The method `Other` with a note, or a wrong method | The method **`Reliance`**, which names a reliance arrangement (R13 to R15) |
| Which firms the firm relies on, and since when | Not held | **Reliance arrangements** of the direction `Inward`, written by a holder of the compliance permissions (R5 to R12) |
| The copies of what the other firm used to verify | Not held, or uploaded with nothing that says where they came from | The **verification records** of a verification by reliance: not requested, requested or received, with the documents that came (R17 to R19) |
| A record whose other firm is gone | Nothing says so | A review reason, `RelianceEnded`, when the copies never came (R21) |
| Who decides on such a record, and who rates the Customer | A second person of the firm | The same. Reliance is a kind of evidence, not a kind of approval (R16) |
| A Customer who came in a migration batch, or who was there before the gate | A record that the firm completes like any other, with no place for what the previous provider sent | The same record, with a verification by reliance on the previous provider (R22) |
| What the firm hands to a firm that relies on it | The whole file, which is not for another firm | The **reliance file**: the identity information of the approved record, and as an archive the copies (R23 to R29) |
| Who took a file of a Customer, and for which firm | A row per whole file | The same rows, with the form of the file and the other firm (R28) |
| The register | No word on reliance | A mark on the line of a record that rests on another firm, and two counts (R31) |
| What the platform checks about the other firm | — | Nothing. A person of the firm states it (R4) |

The rule that distinguishes this slice: it gives a place to what another firm did, and moves no duty. The record is still the firm's own. It is prepared, submitted, decided, rated, screened and reviewed as every record is, and a verification by reliance covers what any verification covers.

### 1.1 Worked example

The firm of [compliance-role.md](compliance-role.md) §1.1: the TenantAdmins Taylor and Riley, Adviser A, and the compliance officer Morgan Reid. Every firm, person, number and reference is invented.

**Customers from a previous provider.** In March 2027 the firm takes over forty Customers of Kauri Wealth Limited, an advice firm that gives up its custody service. Kauri agrees in writing on 1 March to give the firm what it holds to identify each of them. Morgan sends `POST /reliance-arrangements`:

```json
{
  "direction": "Inward",
  "basis": "ReportingEntity",
  "firmName": "Kauri Wealth Limited",
  "country": "NZ",
  "registration": "FSP000000",
  "agreedOn": "2027-03-01",
  "note": "Kauri is on the Financial Service Providers Register and files an annual AML/CFT report. Its letter of 1 March confirms that it keeps identity records for five years after a customer leaves and sends copies within five working days of a request."
}
```

→ 201 `{ "id": "5e7a…" }`.

Adviser A creates the Customer Robin Tane and writes the record from the identity information that Kauri sent on 2 March: the name, the date of birth and the address. Then A records the verification, `POST …/due-diligence/parties/{partyId}/verifications`:

```json
{
  "verifies": ["Name", "DateOfBirth"],
  "method": "Reliance",
  "relianceArrangement": "5e7a…",
  "documents": [],
  "verifiedOn": "2027-03-02",
  "sourceReference": "KW-004417",
  "rowVersion": "<the row version of the record>"
}
```

→ 201. The party reads `"unverified": []` and `"reliedOn": true`. A submits. Morgan reads on the evidence read that the name and the date of birth rest on Kauri Wealth Limited, with the verification records not requested, and approves at the level `Standard` with the rating `Low`. A Custodial account opens for Robin, and the migration batch brings the positions in ([migration-batches.md](migration-batches.md)).

**The copies.** On 10 March the firm asks Kauri for its copies. A sends `POST …/due-diligence/verifications/{verificationId}/records/request` with `{ "requestedOn": "2027-03-10" }`. The party now reads `"relianceRecordsAwaited": true`. On 12 March Kauri sends a scan of the passport it saw in 2021. A records the passport as an identity document, uploads the scan as its copy, and sends `POST …/records/receive`:

```json
{ "receivedOn": "2027-03-12", "documents": ["<the passport's id>"] }
```

The verification now rests on the passport too, so the passport and its copy cannot be removed, and the party reads `"relianceRecordsAwaited": false`.

**The other firm goes.** Kauri is wound up in September. Morgan sends `POST /reliance-arrangements/5e7a…/end` with `{ "endedOn": "2027-09-30", "note": "Kauri Wealth Limited was removed from the register." }`. No new verification can name the arrangement. The next review check raises a review reason `RelianceEnded` on each approved record that rests on Kauri and whose copies never came: six of the forty. Robin's record raises none. Nothing is stopped. For each of the six a person of the firm verifies the Customer again and has a new submission approved, or Morgan makes a no-update decision with a note.

**The other direction.** Casey Ngata, a Customer of the firm with an approved record, sets up a family trust with Harbour Trustees Limited, a trustee company. Harbour asks the firm for what it holds to identify Casey, and the firm agrees. Morgan creates an arrangement of the direction `Outward` for Harbour, and sends `POST /users/customers/<Casey's id>/due-diligence/reliance-file`:

```json
{ "arrangement": "9c1b…", "reason": "Harbour Trustees opens a trust for the customer and relies on our identification." }
```

→ 200 `application/pdf`. The PDF names Casey as the approved submission has it, with the date of birth and the address, says that the record was approved on 16 December 2026 at the level `Standard`, and prints the verification of that day with the passport it rests on, its number as `****4321`. It prints no rating, no hit, no alert and no name of a person of the firm. On 4 May Harbour asks for the copies. Morgan sends the same call with `"copies": true` and `"requestedOn": "2027-05-04"`, and gets an archive with the PDF and the copy of the passport. The platform wrote two rows that say which file was made for Harbour, when and by whom, and one recorded read of the copy.

What the example shows:

- **Reliance is evidence, not a way round the decision.** A second person approved Robin and gave the rating, as for every Customer.
- **The firm says what the other firm is.** The platform looked nothing up and compared nothing.
- **The copies are a fact with a state.** Whether the firm asked, and whether they came, is on the record. Nothing waits for them.
- **A firm that is gone leaves a reason to look.** Only where the firm holds no copy.
- **What leaves is the identity and how it was verified.** What the firm thinks of the Customer stays.

---

## 2. Scope

**In**

- Domain: `RelianceArrangement`; the method `Reliance`, the arrangement and the verification records on `IdentityVerification`; the kind `RelianceEnded` of a review reason; the form of a `DueDiligenceFileExport`.
- Application: the commands and queries of §7 for an arrangement (`src/Application/DueDiligence/Reliance/`); the verification command and the evidence readers with the new method; the two commands of the verification records; the review check with the ninth kind; the reader, the content, the PDF and the archive of the reliance file; the reader and the generator of the register; `RolePermissions` with the ninth compliance permission.
- Infrastructure: the mappings.
- Database: one script.
- HTTP: the routes of §8.
- Tests: §10, with the cross-tenant 404 on every route that takes an id.

**Out**

- A page. The pages of an arrangement, of a verification by reliance and of the reliance file come with the portal spec of the pages of KY5 to KY11 (§9). Until it landed, on 2026-12-18 ([adviser-portal-due-diligence-reliance.md](../adviser-portal/adviser-portal-due-diligence-reliance.md)), all of it was used over the API.
- The class exemption for the customers of a licensed managing intermediary (Class Exemptions Notice, Part 5): a record that is approved with no identity verified, on the written confirmations of the intermediary. It expires at the close of 31 December 2027 (point 15).
- Simplified due diligence on the other firm itself, which that exemption asks for, and due diligence on a firm as a customer of the Tenant in general. `Simplified` stays a reserved name (due-diligence-decision R18).
- Two Tenants that share one Customer, and a file that the platform passes from one Tenant to another. A Tenant is one firm (roadmap Q22; point 21); the other firm is outside the platform, also when it is a Tenant.
- The other things a member of a designated business group may share: a risk assessment, a part of a programme, a suspicious activity report made for another member (the Act, section 32(1)(b) to (d)).
- An agent that monitors transactions or files reports for the firm (section 34 as the outsourcing guidance reads it). An arrangement of this slice is about customer due diligence.
- The vetting and the training of an agent, and the list of agents that a firm's programme holds (regulation 15G). The arrangements of the basis `Agent` may help a firm write that list; the platform does not say that they are it.
- A check of the other firm: a search of the Financial Service Providers Register, a list of reporting entities, a country list. The platform holds none (R4).
- A count of working days, a deadline and a reminder for verification records (R17, R29).
- A hold on an approval while verification records are awaited (point 12).
- A reliance by the firm for the risk rating, the screening, the review or the account monitoring. The firm does each itself, as today (R16).
- An approved entity or an approved class of entities, with which a relying firm would not be responsible (section 33(3A)). The guidance says that there is none.
- A load of many records from a file of the previous provider, and a link between a migration batch and an arrangement (R22).
- A copy of the written agreement with the other firm. The arrangement holds a day and a note.
- A record of what the Customer was told, and of their agreement, before a file goes to another firm (R29).
- A reliance file that an Adviser makes, a reliance file that is stored, and a file that the platform sends (point 17).
- A list of the Customers whose records rest on one arrangement, as a route. The register prints the mark for each Customer (R31).
- A seed. No seeded Tenant gets an arrangement (point 22).
- Anything for a Customer to read (R35).

---

## 3. Stories

1. As a compliance officer I record that my firm relies on another firm for its due diligence, on what basis and since when, and what we did to satisfy ourselves about that firm.
2. As an Adviser I say that the name and the date of birth of my Customer were verified by a firm we rely on, and on which day its identity information came.
3. As an Adviser who takes over Customers from a previous provider, I complete each record from what that provider sent, and a second person of my firm approves and rates each Customer.
4. As a person who decides on a record, I see that it rests on another firm, which firm, and whether we hold its copies.
5. As an Adviser I record that we asked the other firm for its copies, and later that they came, with the documents they are.
6. As a compliance officer I end an arrangement with a firm we no longer rely on, and I find each record that rests on it without a copy on the list of what is due for review.
7. As a firm that uses an outsourcing firm for identity checks, I record its work as what it is: a verification that our agent made.
8. As a compliance officer I make the file of one Customer for a firm that relies on us, and it holds the Customer's identity and how we verified it, and nothing we decided about the Customer beyond the approval.
9. As a compliance officer I make that file again with the copies when the other firm asks for them, and I record the day it asked.
10. As the firm I read who made a file of a Customer, of which form, for which firm and when.
11. As a compliance officer I read in the register which records rest on another firm, and how many await copies.
12. As an Adviser I can make no reliance file and write no arrangement.
13. As a Customer I read nothing new.
14. As the author of the pages I find, for each party, whether it rests on another firm and whether copies are awaited, without working it out from the verifications.

---

## 4. Rules

### 4.1 Access, and what reliance is here

| ID | Rule |
| --- | --- |
| R1 | **Access.** One new permission, `reliance-arrangements.manage`: `POST /reliance-arrangements`, `PUT /reliance-arrangements/{id}` and `POST /reliance-arrangements/{id}/end`. The two reads of an arrangement take it or one of the three names that prepare a record: `customers.manage`, `customers.manage-own` and `due-diligence.manage`. A verification by reliance and the two routes of its verification records are under `/users/customers/{customerId}/due-diligence` and take those three names, with the scope of every `/users/customers` route (due-diligence-evidence R1). The reliance file takes `due-diligence.file` (due-diligence-file-and-register R1). Missing or dead Bearer → 401, never 302. A SystemAdmin and a Customer → 403 on every route of this spec. An Adviser → 403 on the three writes of an arrangement and on the reliance file, also for their own Customer. A disabled current Tenant → 403 (identity-auth §4.5). Every id in a path or a body is a PublicId. On the routes of `/reliance-arrangements`, an arrangement of another Tenant and an unknown id → 404, not 403. A Customer of another Tenant, a Customer who is not assigned to the calling Adviser, an id that is not a Customer, an unknown id, and a verification that does not belong to the Customer in the path → 404. An arrangement that a body names and that is not one of the Tenant → 400 at its field, as an unknown one (R13, R24). |
| R2 | **A ninth compliance permission.** `reliance-arrangements.manage` joins the set of [compliance-role.md](compliance-role.md) R8, which then has nine: a role holds all nine or none, under either value of `compliance.reserved`, and the test of the role table asserts it. So a ComplianceOfficer holds it, a TenantAdmin holds it unless the Tenant reserves compliance, and no other role does. What a ComplianceOfficer holds is then seventeen permissions (changes compliance-role R9). `compliancePermissions` on `GET /users/me` still says whether the caller holds the set. |
| R3 | **Who does what.** A holder of the compliance permissions writes, changes and ends the reliance arrangements of the Tenant, and makes a reliance file. The Adviser of a Customer, a TenantAdmin and a ComplianceOfficer read the arrangements, record a verification by reliance, and record that verification records were asked for and that they came. A second person decides on the record, as today (due-diligence-decision R17). A SystemAdmin reads and writes nothing of this spec. A Customer reads nothing of it (R35). The `worker` raises the review reason of R21 in the review check and generates the register; it makes no file. |
| R4 | **What reliance is here, and what the platform does not check.** An arrangement and a verification by reliance are statements of people of the firm. The platform keeps them and checks their shape. It does not check that the other firm is a reporting entity or is supervised, that it has a business relationship with the Customer, that it did its due diligence to the standard of the Act, that it consents, or that it keeps records and can give them within 5 working days (the Act, section 33(2); regulations 13B and 13C). It looks up no register and no list of countries. The firm that relies stays responsible for its own customer due diligence (sections 32(2) and 33(3)); the platform moves none of it, and no read says that a record "is verified by" the other firm as a fact. A read says that a person of the firm stated it (roadmap P1, P9). |

### 4.2 The reliance arrangement

| ID | Rule |
| --- | --- |
| R5 | **Reliance arrangement.** The Tenant's record of its arrangement with one other firm under which customer due diligence is done by someone else. It belongs to the Tenant, not to a Customer: one arrangement serves every Customer it concerns. It has a direction (R6), a basis (R7), the other firm (R8), the day the two agreed and a note (R8), who wrote it, with the name as it is then, and when. It is **in force** until it is **ended** (R10). It is never deleted. |
| R6 | **Direction.** `Inward`: the firm relies on the other firm, which does due diligence that the firm uses. `Outward`: the other firm relies on the firm. The direction is fixed at the create. Two firms that rely on each other have two arrangements. A verification by reliance names an `Inward` arrangement (R13), and a reliance file an `Outward` one (R24). |
| R7 | **Basis.** In what capacity the firm that does the due diligence does it; for `Inward` that is the other firm, and for `Outward` the Tenant's firm. One of four. `ReportingEntity`: as a reporting entity under the Act (section 33(2)(a)(i)). `OverseasEquivalent`: as a person resident in another country who is supervised or regulated for AML/CFT purposes (section 33(2)(a)(ii)); `Inward` only, and with a `country` other than `NZ`. `BusinessGroupMember`: as a member of the same designated business group (section 32). `Agent`: as an agent that the relying firm authorised (section 34). The basis is fixed at the create: another basis is another arrangement. It is what the firm says the arrangement is. The platform reads it nowhere but on a page and in a document: every rule of this spec holds for the four alike. |
| R8 | **Create.** `POST /reliance-arrangements` with `{ "direction", "basis", "firmName", "country", "registration", "agreedOn", "note" }` → 201 `{ "id" }`. `direction` and `basis` are required, each a name of R6 and R7, else 400 `errors.Direction` or `errors.Basis`; `OverseasEquivalent` with `Outward` → 400 `errors.Basis`, `An outward arrangement is not of the basis OverseasEquivalent.` `firmName` is required: trimmed, 1 to 200 characters, the legal name of the other firm, stored as typed, else 400 `errors.FirmName`. `country` is required: a code of `Countries` (instrument-tax-attributes R5, R6), where the other firm is resident, stored upper case, else 400 `errors.Country`; `OverseasEquivalent` with `NZ` → 400 `errors.Country`, `An overseas equivalent is resident in another country than New Zealand.` `registration` is optional: trimmed, 1 to 100 characters, a number of the other firm in a public register, in the firm's words, else 400 `errors.Registration`. `agreedOn` is required: the day the firm that does the due diligence agreed to do it for the other and to give what it holds, or, for an agent, the day it was authorised; a day as `yyyy-MM-dd` from 1900-01-01 to the day after the current UTC day, else 400 `errors.AgreedOn`. `note`: trimmed, 1 to 2,000 characters; required for `Inward`, where it says what the firm did to satisfy itself that it may rely on the other firm, and optional for `Outward`; else 400 `errors.Note`, `Note is required for an inward arrangement and must be at most 2,000 characters.` A body with any field this rule does not name → 400. A Tenant holds at most 500 arrangements, in force or ended; the next → 400 `errors.Arrangements`, `A tenant holds at most 500 reliance arrangements.` Two arrangements may name the same firm: the platform compares no names. |
| R9 | **Change.** `PUT /reliance-arrangements/{id}` with `{ "firmName", "country", "registration", "agreedOn", "note", "rowVersion" }` → 204, while the arrangement is in force; an ended one → 400 `errors.Status`, `The reliance arrangement has ended.` The five fields replace those of the arrangement, by the rules of R8 for its direction and its basis. `direction` and `basis` in the body → 400. A stale `rowVersion` → 409. The arrangement keeps who changed it last and when, and no history of its values. A verification and a file that named the arrangement before keep the firm name they were written with (R15, R28). |
| R10 | **End.** `POST /reliance-arrangements/{id}/end` with `{ "endedOn", "note", "rowVersion" }` → 204. `endedOn` is required: a day from `agreedOn` to the day after the current UTC day, else 400 `errors.EndedOn`. `note` is required: trimmed, 1 to 1,000 characters, why the arrangement ended, else 400 `errors.Note`. An arrangement that has ended → 400 `errors.Status`. A stale `rowVersion` → 409. The arrangement keeps who ended it, with the name as it is then, and when. An end is not undone: a firm that relies on the other firm again writes a new arrangement. From the write on, no verification by reliance names the arrangement (R13) and no reliance file is made for it (R24). What was written before stays as it is (R20). |
| R11 | **The reads.** `GET /reliance-arrangements` → the arrangements of the caller's Tenant in the list envelope, in the order of the firm name without regard to case, then of the id. Optional filters: `direction`, `Inward` or `Outward`; `status`, `InForce` or `Ended`; `basis`, one or more names of R7, comma-separated; `search`, a part of the firm name. An unknown name → 400 at `errors.Direction`, `errors.Status` or `errors.Basis`. `GET /reliance-arrangements/{id}` → one. The item: `id`, `direction`, `basis`, `firmName`, `country`, `countryName`, `registration`, `agreedOn`, `note`, `status`, `createdBy`, `createdAt`, `ended` (`null`, or `{ on, by, at, note }`), `verificationsInForce`, `recordsAwaited`, `filesMade` and `rowVersion`. `verificationsInForce` is the number of verifications in force that name the arrangement, `recordsAwaited` how many of those have verification records that were requested and have not come, and `filesMade` the number of reliance files made for it; the first two are 0 for an `Outward` arrangement and the third for an `Inward` one. Every reader of R1 gets the whole item. It names no Customer. |
| R12 | **What an arrangement is not.** It is not the written agreement between the two firms, which the firm keeps. It is not an outside party of the platform: the platform exchanges nothing with the other firm, and there is no port ([ADR 0021](../adr/0021-outside-parties-behind-ports.md)). It is not a setting of the Tenant: a person of the firm writes it, and it keeps who and when. It does not say that the other firm is a customer of the firm. |

### 4.3 A verification by reliance

| ID | Rule |
| --- | --- |
| R13 | **The method `Reliance`.** Changes due-diligence-evidence R24. `method` takes a fifth name, `Reliance`: another firm did the due diligence, and the firm relies on it. Such a verification names `relianceArrangement`, the id of an arrangement of the Tenant that is `Inward` and in force; with none → 400 `errors.RelianceArrangement`, `A verification by reliance names a reliance arrangement.`; with one that is unknown, of another Tenant, `Outward` or ended → 400 `errors.RelianceArrangement`, `RelianceArrangement must be an inward reliance arrangement of the firm that has not ended.` `relianceArrangement` with another method → 400 `errors.RelianceArrangement`, `Only a verification by reliance names a reliance arrangement.` `documents` is 0 to 5 documents of the party, as for every method, and none is needed: the other firm holds the evidence. `identityChecks` is as for every method (due-diligence-identity-checks R23). `source` is refused, as for every method but `Electronic`. `sourceReference` is optional: trimmed, 1 to 100 characters, the reference the other firm uses for the Customer or for its check; so it is taken for `Electronic` and `Reliance` and refused for the other three. `note` is optional, and required where another rule asks for it: with a source or with `Structure` (due-diligence-enhanced R24; due-diligence-entities R29). `link` is refused, as for every method but `Electronic`. The rest of the body, and the `rowVersion`, are as today. |
| R14 | **What it says.** A verification by reliance is the statement of the caller that the firm received the identity information of the party from the other firm and relies on that firm for the verification of what `verifies` names. `verifiedOn` is the day that information came, in the range of due-diligence-evidence R25. The platform does not compare it with `agreedOn` of the arrangement. It keeps no day on which the other firm itself verified: the copies say that, when they come. `verifies` takes every name that a verification of the party takes: `Name`, `DateOfBirth`, `Address`, `SourceOfWealth`, `SourceOfFunds`, `Structure` and `Authority`, by the rules of today. The Act lets a firm rely on another for every procedure of its customer due diligence, at the standard and at the enhanced level (section 33(1)). The values the verification keeps are those of the record, as for every method (due-diligence-evidence R23): what the other firm said is what a person of the firm typed into the record. |
| R15 | **What it keeps.** The arrangement, and the firm name of the arrangement as it was at the write (roadmap P4). The caller is the person who says so, with the name as it is then (due-diligence-evidence R26). No field names a person of the other firm. |
| R16 | **It covers as any other, and nothing else changes.** A verification by reliance is in force, covers, is withdrawn and is kept by a submit as every verification is (due-diligence-evidence R27, R28; due-diligence-decision R9). So `unverified`, ready, the submit, the decision and the gate read it as before. The person who decides is still a holder of `due-diligence.approve` other than the person who submitted, and sets the level and the risk rating with a reason (due-diligence-decision R17 to R19): the firm rates every Customer itself. Each person under due diligence is screened as before (due-diligence-screening R11; due-diligence-entities R32), the record is reviewed as before, and the account monitoring reads the Customer as before. No level, no indicator and no status says "reliance": it is a method of the evidence. What the platform adds is that nobody decides without seeing it (R33). |
| R17 | **Verification records.** The copies of the records that the other firm used to verify, which the Act lets the relying firm ask for (section 33(2)(c)(ii); regulation 14 calls them verification information). Each verification by reliance has a state of them: `NotRequested`, where it starts; `Requested`; `Received`. The days are typed by a person. The platform counts no working days, shows no deadline and sends no reminder: the 5 working days of the Act are the other firm's to meet and the firm's to follow, and a Tenant has no calendar of working days. |
| R18 | **Requested.** `POST …/due-diligence/verifications/{verificationId}/records/request` with `{ "requestedOn" }` → 204. `requestedOn` is required: the day the firm asked, in the range of due-diligence-evidence R25, else 400 `errors.RequestedOn`. The verification must be by reliance, in force and `NotRequested`; else 400 `errors.Records`: `Only a verification by reliance has verification records.`, `The verification is withdrawn.`, or `The verification records are already requested or received.` It keeps who recorded the request, with the name as it is then, and when. A request is not undone. |
| R19 | **Received.** `POST …/due-diligence/verifications/{verificationId}/records/receive` with `{ "receivedOn", "documents", "note" }` → 204, from `NotRequested` or from `Requested`: a firm may get the copies without asking. `receivedOn` is required: a day in the range of due-diligence-evidence R25 and, when a request is recorded, not before `requestedOn`; else 400 `errors.ReceivedOn`. `documents` is a list of 0 to 5 ids of documents of the same party that are not removed, without a repeat, and none that the verification rests on already; else 400 `errors.Documents`. The verification **rests on** them from then on, as on the documents of its write, so none of them and no copy of one is removed (due-diligence-evidence R14, R19); each is marked as having come with the verification records. A person records each document and uploads its copy before this call, by the routes of today. `note` is optional: trimmed, 1 to 1,000 characters, what came, else 400 `errors.Note`. With no document, `note` is required: 400 `errors.Note`, `Say what was received when no document is named.` The verification must be by reliance, in force and not `Received`; else 400 `errors.Records`, with the first two messages of R18 or `The verification records are already received.` It keeps who recorded the receipt, with the name as it is then, and when. A receipt is not undone. The platform does not check that a named document has a copy: a host may run with the upload off (due-diligence-evidence R18). |
| R20 | **What the two calls do not change.** Each is allowed whatever the status of the record, also `Submitted`: it adds a fact and changes no cover (as the completion of a link, due-diligence-identity-checks R28). Neither changes the row version of the record. A verification whose records are awaited, and one whose records were never asked for, covers as any other: nothing waits for a copy, and a record is approved without one. The Act asks the other firm for the copies "on request", and whether the firm asks is the firm's choice. An arrangement that ends changes no verification either: each stays in force and covers as before. |
| R21 | **`RelianceEnded`, a ninth kind of review reason.** Changes due-diligence-review §4.3. A verification by reliance that the approved submission rests on is in force, the arrangement it names has ended, and its verification records are not `Received`. The review check raises it, in the daily run and on demand (due-diligence-review R19 to R21). Fact key: the id of the verification, so each raises one reason at most. Detail: `verification`, its id, and `arrangement`, its id. No setting turns this kind off. It is read by everyone who reads the record, as `EvidenceWithdrawn` is (due-diligence-review R38): the verification and the arrangement behind it are read by the same people. It is closed as every reason is, by the approval of a submission that was submitted while it was open or by a no-update decision with a note (due-diligence-review R24, R25). It stops nothing (due-diligence-review R8). A verification whose records were received raises none: the firm holds what the other firm held. The list of the firm's reasons takes the kind in its filter. |
| R22 | **Customers from a previous provider, and from before the gate.** No rule of its own. A Customer who came in a migration batch, and one who was on the platform before the gate (due-diligence-decision R29), gets a record as every Customer does: a person of the firm writes the particulars, here from what the previous provider sent, records a verification by reliance that names the arrangement with that provider, and submits; a second person approves and rates. A migration batch still creates no Customer, no Account and no record (migration-batches R4, R7), and the `previousProvider` of its header is a text that names no arrangement (migration-batches R3). Whether a provider that a Customer has left still "has a business relationship with the customer", which the Act asks of the firm relied on (section 33(2)(b)), is for the firm to answer before it relies (R4). |

### 4.4 The reliance file

| ID | Rule |
| --- | --- |
| R23 | **Reliance file.** One document of what the firm holds to identify one Customer, made for a firm that relies on the Tenant's firm: the identity information of the approved submission of the record and how each part of it was verified, and, as an archive, the copies of the documents. It is a second document beside the due diligence file, which stays whole (due-diligence-file-and-register R18). It is made when a person asks, in the request, on `webapi`, and the platform stores no file: what it stores is that a file was made (R28). This is the item's "what this firm hands to a firm that relies on it". |
| R24 | **Make one.** `POST /users/customers/{customerId}/due-diligence/reliance-file` with `{ "arrangement", "copies", "requestedOn", "reason" }` → 200. `arrangement` is required: the id of an arrangement of the Tenant that is `Outward` and in force, else 400 `errors.Arrangement`, `Arrangement must be an outward reliance arrangement of the firm that has not ended.`, also for one of another Tenant. The record of the Customer must be `Approved` (due-diligence-decision R5), else 400 `errors.Status`, `A reliance file is made for a customer whose due diligence record is approved.` `reason` is required: trimmed, 1 to 500 characters, why the file is made, in the firm's words, else 400 `errors.Reason`. `copies` is optional, a boolean, `false` when left out. `requestedOn` is optional: the day the other firm asked, in the range of due-diligence-evidence R25, else 400 `errors.RequestedOn`. With `copies` `false` the answer is the PDF; with `true` it is an archive (R27). Both carry the headers of a due diligence file (due-diligence-file-and-register R15), with the file name `reliance-file-{customer PublicId}-{yyyyMMdd}` and `.pdf` or `.zip`. A body with any field this rule does not name → 400. There is no `Idempotency-Key`: a second call makes a second file and a second record of it. A file is made for an Active and for a Disabled Customer, and whether or not an end of the business relationship is in force. |
| R25 | **What it prints.** The PDF is built in code with QuestPDF, with the page, the fonts and the conventions for times, names of enums and `null` of a due diligence file (due-diligence-file-and-register R21, §4.5). It has a header, four numbered sections and a footer on every page with the name of the firm, "Reliance file, customer {customer PublicId}, made {time}" and "Page {n} of {m}". **Header:** "Reliance file"; the firm details of the Tenant, or "Tenant: {name}" when none is set (customer-statement R31, R32); "For: {firm name of the arrangement}"; "Customer id: {PublicId}"; "Made: {time}"; "With copies: {n} in this archive, {m} left out", or "Without copies"; and "Times are UTC. Document numbers are masked." **Section 1, "The customer":** the kind of holder; the legal name of the Customer party; "Approved: {day}, at the level {level}", from the approved submission; and "First approved: {day}". **Section 2, "Identity information":** every party in the approved submission, the Customer party first, each as that submission holds it (due-diligence-decision R20; due-diligence-entities R34): its kind and its role, its particulars, and for a related party its positions, its beneficial ownership, whether it acts on behalf and on what authority. For an approval at the level `Enhanced`: each source that the enhanced part says the firm examines, as the submission states it. **Section 3, "Verification":** each verification that the approved submission rests on, the oldest first, numbered "V1", "V2": the party, what it verified with every value it kept, the method, the day, the source and its reference, the documents it rests on by their numbers in this section, the identity checks it rests on with the time of the answer, the reference and each result by source, the mechanism of a link with "open" or the day it was completed, and "Withdrawn on {day}" for one that was withdrawn since. For a verification by reliance: "By reliance on {firm name}, {basis}", and the state of its verification records with their days. Under it, each document that a printed verification rests on, numbered from `01`: the type, the group, the description, the issuing country, the masked number, the issue and the expiry day with "(expired)", the certification, and its copies, each with the content type, the size, the SHA-256 and, in an archive, its name there. **Section 4, "What to know about this file":** always, in this order. (a) "This file prints what the firm held to identify this customer on {time}, from the due diligence record it approved on {day}. It was made for {firm name}." (b) "A verification is the statement of a person of the firm. The platform judged no document and compared no name." (c) "Not in this file: what the firm decided about the customer beyond the approval and its level, and anything about the customer's accounts." (d) "A firm that relies on this file stays responsible for its own customer due diligence. This file does not say that either firm has met a requirement of the law." |
| R26 | **What is never in it.** The risk rating, its reason and the note of a decision; the indicators; the circumstances and the reason of the enhanced part, and what the firm says of the exception for a trust; the purpose of the relationship, the expected deposits and the expected activity, which are about the firm's own relationship; the tax residency; a screening and a hit; a review reason and a no-update decision; a restriction; an alert; a suspicion record, a count of them and any word that one exists (account-monitoring R39); an end of the business relationship and the keep-until day; an earlier submission and a former party; a document on which no printed verification rests; a note of a verification, of a related party, of a link or of verification records, and the reason of a withdrawal; a payer name and a payer account of a link by first payment; the reason of this file; a full document number; the name of a person of the firm, and of another Customer; an internal id, a storage key and a row version. So the file holds the first two levels of the roadmap's Q9, the particulars and the evidence, and nothing of the third. |
| R27 | **The archive.** A ZIP that holds `reliance-file.pdf` and, under `copies/`, each copy of each document that section 3 prints, named as in an archive of a due diligence file (due-diligence-file-and-register R16). Each copy is read from the document store and checked against its stored hash; one whose bytes are missing or do not match is left out, and the PDF says so on its line. For each copy that is put in, the platform writes one recorded read of the kind `Copy` by the caller (due-diligence-evidence R34). The limit `DueDiligence:Documents:MaxArchiveBytes` holds, with the answer of that rule. |
| R28 | **The record of a file made.** Changes due-diligence-file-and-register R17. A reliance file writes one row of the same table: the Customer; who made it, with the name as it is then; when; the reason; the copies; and three things a whole file leaves empty: the form, the arrangement with the firm name as it was at the write, and `requestedOn`. The row and the recorded reads are committed before the first byte of the response is sent. `GET …/due-diligence/file/exports` returns the rows of both forms, each with `form` (`Whole` or `Reliance`), `arrangement` (`null`, or `{ id, firmName }`) and `requestedOn`. A row from before this slice reads `"form": "Whole"`. A due diligence file prints both forms in its section 8, with the firm and the day it asked (R30). |
| R29 | **What a reliance file is not.** It is a document that a person of the firm makes and hands over. The platform sends it to nobody and tells the other firm nothing. It does not say that the firm conducted customer due diligence to the standard of the Act, and it is not the firm's consent to be relied on: the arrangement holds the day the firm agreed. `requestedOn` and the time of the making are two facts for a firm that wants to show how fast it answered; the platform counts nothing between them. Whether the Customer was told that their information goes to the other firm, and on what ground it may go, is the firm's to settle before it makes a file (Privacy Act 2020, principles 3 and 11). The other firm may use what it gets only to comply with the Act (section 35), which the platform cannot hold it to. |

### 4.5 The due diligence file and the register

| ID | Rule |
| --- | --- |
| R30 | **The due diligence file.** Changes due-diligence-file-and-register R25 and R30. Section 3 prints, for a verification by reliance, the firm name it kept, the basis of the arrangement, whether the arrangement has ended and on which day, and the verification records: the state, the days, who recorded the request and the receipt, the note, and which of its documents came with them. Section 8, "Files made before", prints the form of each row and, for a reliance file, the firm it was made for and the day it asked. No other section changes: section 5 prints a reason of the kind `RelianceEnded` as it prints every kind. The file prints no list of the arrangements of the Tenant. |
| R31 | **The register.** Changes due-diligence-file-and-register R37, R41, R45, R47 and R48. A line gains `reliance`: `null`, or `{ firms, recordsAwaited }` for a record that is `Approved` and whose approved submission rests on a verification by reliance that is in force; `firms` is the firm names those verifications kept, each once, in the order of the name, and `recordsAwaited` is `true` when one of them has verification records that are `Requested`. The counts of now gain two: how many records have `reliance`, and how many of those have `recordsAwaited`. Section 1 prints them after "Approved with no next review day", as "Approved, resting on the due diligence of another firm" and "… with verification records awaited". In section 3 the column "Marks" gains "Reliance: {firms}", the names separated by semicolons, and "Records awaited". Section 4 gains a sentence after (c): "Reliance means that a person of the firm recorded that another firm verified the customer, or a person behind the customer. The firm approved and rated the customer itself." The counts of a year do not change: the questions of the annual report that are near reliance ask about the firm and about how a customer came to it, which the register does not count (due-diligence-file-and-register R46; §11). |

### 4.6 The reads

| ID | Rule |
| --- | --- |
| R32 | **The evidence read.** Changes due-diligence-evidence R31. A verification item gains `reliance`: `null` for another method, or `{ "arrangement": { id, firmName, basis, ended }, "records": { state, requestedOn, requestedBy, receivedOn, receivedBy, note, documents } }`. `firmName` is the name the verification kept; `basis` and `ended` (`null`, or the day) are those of the arrangement now. `records.documents` holds the ids of the documents that came with the verification records; the `documents` of the item holds every document the verification rests on, those among them. A person is `{ id, name }` with the name kept. Each party entry gains `reliedOn`, `true` when a verification by reliance that is in force covers something of the party, and `relianceRecordsAwaited`, `true` when such a verification has records that are `Requested`. A former party is returned with its verifications as today. This read is still not recorded. |
| R33 | **The staff read, and the submissions.** Changes due-diligence-records R20 and due-diligence-decision R39. Each party entry of `GET /users/customers/{customerId}/due-diligence` gains `reliedOn` and `relianceRecordsAwaited`, as R32 has them. `review.reasons` names the kind `RelianceEnded` where it is open (due-diligence-review R34). The page of one submission returns the verifications of `restsOn` in their state of today, a verification by reliance among them (due-diligence-decision R41). Neither field is kept on a decision: a decided submission keeps the verifications it rests on, each keeps its method and its firm name, and the request and the receipt keep their times, so a reader can tell what a decision was shown. |
| R34 | **The Adviser Portal of today.** No page changes in this slice. The tab Due diligence prints a method it does not know by its name, so a verification by reliance reads "Reliance" in the verifications table, with its day and who recorded it, and without the firm. The form of a verification still offers four methods. A person records a verification by reliance, the verification records, an arrangement and a reliance file over the API until the portal spec lands (§9). The Adviser Portal BFF proxies `/users` already; `/reliance-arrangements` is a prefix for the portal spec, and the allow-list does not change. The portal spec is [adviser-portal-due-diligence-reliance.md](../adviser-portal/adviser-portal-due-diligence-reliance.md) (accepted 2026-12-18, landed 2026-12-18): its pages read "Another firm verified" with the firm and the verification records, and it added the prefix ("Server part" S1). |
| R35 | **A Customer reads nothing of it.** `GET /users/me/due-diligence` and every other read a Customer can call return what they return today: `unverified` as it is worked out, and the type and the day of each document. No read tells a Customer which firm the firm relies on, that a file went to another firm, or the state of verification records. The Customer Portal does not change. |

### 4.7 What never leaves, and what stays

| ID | Rule |
| --- | --- |
| R36 | **Nowhere else.** An arrangement is returned by the routes of `/reliance-arrangements`, by the evidence read as far as R32 says, and by the two documents as far as R25, R30 and R31 say. A reliance file is the third document that prints something of a due diligence record, after the due diligence file and the register (due-diligence-file-and-register R53), and there is no fourth. No domain event and no outbox event is raised by a write of this spec. The `worker` reads an arrangement in the review check and in the register, and calls no outside party for it. |
| R37 | **Not in a log.** No log line, validation message or problem detail carries a firm name, a registration, a note or a reason of this spec, a reference of the other firm, or a byte of a file. A validation message names the field and the rule, never the value. The request log names the command, the caller and the ids of the path; each command of this spec that carries a text is a class whose `ToString()` prints that and nothing else ([known issue](../known-issues/request-log-prints-record-requests.md)). A test proves it for writes that succeed, writes that fail and a reliance file. |
| R38 | **What stays.** An arrangement is never deleted, ended or not. A verification by reliance is kept as every verification is, with the request and the receipt of its records. The row of a reliance file made is never changed or deleted. This slice deletes nothing by a date. A reliance file leaves no copy on the platform; what a firm does with one it has downloaded, and what the other firm keeps of it, is outside the platform, and is one of the places the removal of KY16 cannot reach (due-diligence-file-and-register R56). |

Policies added: `reliance-arrangements.manage`.

---

## 5. Domain

| Type | Kind | Notes |
| --- | --- | --- |
| `RelianceArrangement` | aggregate (new) | Tenant, `PublicId`, `Direction`, `Basis`, `FirmName`, `Country`, `Registration`, `AgreedOn`, `Note`, who wrote it with the kept name and when, and the end: the day, who with the kept name, when, the note. `Create(…)` holds R6 to R8; `Change(…)` holds R9; `End(endedOn, by, at, note)` holds R10; `InForce` |
| `RelianceDirection` | enum (new) | `Inward`, `Outward` |
| `RelianceBasis` | enum (new) | `ReportingEntity`, `OverseasEquivalent`, `BusinessGroupMember`, `Agent` |
| `VerificationMethod` | enum (changed) | Gains `Reliance = 4` |
| `IdentityVerification` | aggregate (changed) | Gains the arrangement and the firm name it kept, and the verification records: the request (the day, who with the kept name, when) and the receipt (the day, who with the kept name, when, the note). `Record(…)` holds R13 and R14; `RequestRecords(…)` holds R18; `ReceiveRecords(…)` holds R19 and adds the documents; `RecordsState` |
| `IdentityVerificationDocument` | entity (changed) | Gains whether the document came with the verification records |
| `RelianceRecordsState` | enum (new) | `NotRequested`, `Requested`, `Received`. Worked out from the two days, not stored |
| `ReviewReasonKind` | enum (changed) | Gains `RelianceEnded = 8` |
| `DueDiligenceFileExport` | entity (changed) | Gains `Form`, the arrangement with the firm name it kept, and `RequestedOn` |
| `DueDiligenceFileForm` | enum (new) | `Whole`, `Reliance` |
| `DueDiligenceRecord`, `DueDiligenceParty`, `IdentityDocument`, `DueDiligenceScreening`, `ScreeningHit`, `NoUpdateDecision`, `CustomerRestriction`, `MonitoringAlert`, `SuspicionRecord`, `MigrationBatch`, `Tenant` | — | Unchanged |

Invariants:

- An arrangement, the verifications and the files that name it are of one Tenant.
- An `OverseasEquivalent` arrangement is `Inward` and has a country other than `NZ`.
- An arrangement that has ended has a day, who, when and a note; one in force has none of the four.
- A verification has an arrangement and a kept firm name when its method is `Reliance`, and neither otherwise. The arrangement is `Inward`.
- Only a verification by reliance has a request or a receipt of verification records. A receipt is not before a request.
- A document that came with the verification records is a document the verification rests on.
- A file made has an arrangement when its form is `Reliance`, and none otherwise. The arrangement is `Outward`.

Domain events:

- None.

Update [domain-model.md](../domain-model.md) in the same change.

---

## 6. Database

| Table | Change | Index / FK |
| --- | --- | --- |
| `RelianceArrangements` | add. `Id`, `PublicId`, `TenantId`, `Direction int`, `Basis int`, `FirmName nvarchar(200)`, `Country char(2)`, `Registration nvarchar(100) NULL`, `AgreedOn date`, `Note nvarchar(2000) NULL`, `CreatedByUserId`, `CreatedByName nvarchar(200)`, `CreatedAt`, `EndedOn date NULL`, `EndedByUserId NULL`, `EndedByName nvarchar(200) NULL`, `EndedAt NULL`, `EndNote nvarchar(1000) NULL`. RowVersion + audit | `PublicId` unique. Unique `(TenantId, Id)`. FK `(TenantId, CreatedByUserId)` and `(TenantId, EndedByUserId)` → `Users`. Index `(TenantId, Direction, FirmName)`. CHECK `Direction` 0 or 1; CHECK `Basis` 0 to 3; CHECK `Basis <> 1` or (`Direction = 0` and `Country <> 'NZ'`); CHECK `Note` set when `Direction = 0`; CHECK the five columns of an end all set or all null; CHECK `EndedOn >= AgreedOn` |
| `DueDiligenceVerifications` | alter. Add `RelianceArrangementId int NULL`, `RelianceFirmName nvarchar(200) NULL`, `RecordsRequestedOn date NULL`, `RecordsRequestedByUserId NULL`, `RecordsRequestedByName nvarchar(200) NULL`, `RecordsRequestedAt NULL`, `RecordsReceivedOn date NULL`, `RecordsReceivedByUserId NULL`, `RecordsReceivedByName nvarchar(200) NULL`, `RecordsReceivedAt NULL`, `RecordsNote nvarchar(1000) NULL`. `CK_…_Method` becomes 0 to 4; `CK_…_SourceReference` takes `Method` 2 or 4 | FK `(TenantId, RelianceArrangementId)` → `RelianceArrangements`; the two user columns → `Users`. Index `(RelianceArrangementId)` where it is set. CHECK the arrangement and its name both set iff `Method = 4`; CHECK the four columns of a request all set or all null, and the same for the four of a receipt; CHECK no column of the records set unless `Method = 4`; CHECK `RecordsNote` only with a receipt; CHECK `RecordsReceivedOn >= RecordsRequestedOn` when both are set |
| `DueDiligenceVerificationDocuments` | alter. Add `WithRecords bit NOT NULL`, default `0` | None new |
| `DueDiligenceReviewReasons` | alter. Add `RelianceArrangementId int NULL`. `CK_…_Kind` becomes 0 to 8. `CK_…_Detail` is dropped and added again: `VerificationId` is set for the kinds 4 and 8 and for no other, and `RelianceArrangementId` for the kind 8 only | FK `(TenantId, RelianceArrangementId)` → `RelianceArrangements` |
| `DueDiligenceFileExports` | alter. Add `Form int NOT NULL`, default `0`; `RelianceArrangementId int NULL`; `RelianceFirmName nvarchar(200) NULL`; `RequestedOn date NULL` | FK `(TenantId, RelianceArrangementId)` → `RelianceArrangements`. CHECK `Form` 0 or 1; CHECK the arrangement and its name both set iff `Form = 1`; CHECK `RequestedOn` only with `Form = 1` |
| The tables of a record, of a submission, of a screening, of an alert and of a migration batch | none | — |

Every FK is RESTRICT. No back-fill: every verification that exists has a method from 0 to 3 and no arrangement, and every file made is `Whole`.

The firm name and the registration are plain columns, as the firm details of a Tenant are.

Script: `database/schema/0093_due_diligence_reliance.sql`, or the next free number when it is built.

Update [database-design.md](../database-design.md) in the same change. Do not add EF migrations.

---

## 7. Application use cases

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Command | `CreateRelianceArrangement` (new) | id | R1, R5 to R8 |
| Command | `ChangeRelianceArrangement` (new) | none | R1, R9 |
| Command | `EndRelianceArrangement` (new) | none | R1, R10 |
| Query | `GetRelianceArrangements`, `GetRelianceArrangement` (new) | envelope; item | R1, R11 |
| Command | `RecordIdentityVerification` (changed) | id | R13 to R15 |
| Command | `RequestVerificationRecords`, `ReceiveVerificationRecords` (new) | none | R1, R18 to R20 |
| Service | The review check (changed) | — | R21 |
| Query | `MakeRelianceFile` (new) | the bytes and their type | R1, R23 to R28. It writes a `DueDiligenceFileExport` and, in an archive, `DocumentRead`s |
| Query | `GetDueDiligenceFileExports` (changed) | envelope | R28 |
| Query | `GetCustomerEvidence`, `GetCustomerDueDiligence`, `GetDueDiligenceSubmission`, the review reads (changed) | their items with the new fields | R32, R33 |
| Query | `MakeDueDiligenceFile` (changed) | as today | R30 |
| Service | The reader and the generator of the Due Diligence Register (changed) | — | R31 |
| Static | `RolePermissions` (changed) | The set of nine | R2 |

The use cases of an arrangement and of the reliance file are in `src/Application/DueDiligence/Reliance/`; the feature partition stays `DueDiligence`. The register is in `src/Application/Reports/DueDiligenceRegister/`, partition `Reports`. `RolePermissions` is shared code that every feature calls: the last commit of the slice runs every test project in full.

`MakeRelianceFile` is a query that writes rows, as `MakeDueDiligenceFile` is: what it returns is what the caller asked for, and the rows are the platform's own record of the asking.

Where each rule lives:

| Rule | Where |
| --- | --- |
| The shape of an arrangement, its change and its end (R6 to R10) | `RelianceArrangement` in Domain; the validators report what the domain refuses |
| Which arrangement a verification may name (R13) | The handler loads the arrangement under the tenant filter and gives it to `IdentityVerification.Record`, which refuses one that is `Outward` or ended |
| The state of the verification records, and the documents that come with them (R17 to R19) | `IdentityVerification` in Domain; the handler loads the documents of the party, as the verification command does today |
| What a document in evidence is (R19) | The query of today: a row of `DueDiligenceVerificationDocuments`. Nothing new asks it |
| The ninth kind (R21) | The review check, beside `EvidenceWithdrawn`, over the verifications the approved submission rests on |
| What a reliance file prints, and what it never prints (R25, R26) | A content type of its own, `RelianceFileContent`, built by a reader that asks the readers of the evidence and of one submission and takes no other. The PDF prints the content and nothing else, so what is not in the content cannot be on a page |
| The record of a file made (R28) | `DueDiligenceFileExport`, written by both file queries before the response starts |
| The mark and the counts of the register (R31) | The reader of the register |
| Nothing of a value in the request log (R37) | Each command that carries a text is a class |

No port and no job. The review check runs on the queue and at the time of today.

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| GET | `/reliance-arrangements` | `reliance-arrangements.manage`, `customers.manage`, `customers.manage-own` or `due-diligence.manage` | 200 envelope (R11) | 400 / 401 / 403 |
| GET | `/reliance-arrangements/{id}` | the same | 200 item | 401 / 403 / 404 |
| POST | `/reliance-arrangements` | `reliance-arrangements.manage` | 201 `{ id }` (R8) | 400 / 401 / 403 |
| PUT | `/reliance-arrangements/{id}` | the same | 204 (R9) | 400 / 401 / 403 / 404 / 409 |
| POST | `/reliance-arrangements/{id}/end` | the same | 204 (R10) | 400 / 401 / 403 / 404 / 409 |
| POST | `/users/customers/{customerId}/due-diligence/verifications/{verificationId}/records/request` | `customers.manage`, `customers.manage-own` or `due-diligence.manage` | 204 (R18) | 400 / 401 / 403 / 404 |
| POST | `/users/customers/{customerId}/due-diligence/verifications/{verificationId}/records/receive` | the same | 204 (R19) | 400 / 401 / 403 / 404 |
| POST | `/users/customers/{customerId}/due-diligence/reliance-file` | `due-diligence.file` | 200 PDF or ZIP (R24) | 400 / 401 / 403 / 404 |

Changed:

| Method | Route | Change |
| --- | --- | --- |
| POST | `…/due-diligence/parties/{partyId}/verifications` | The method `Reliance` with `relianceArrangement`; `sourceReference` for it (R13) |
| GET | `…/due-diligence/evidence` | `reliance` on a verification; `reliedOn` and `relianceRecordsAwaited` on a party (R32) |
| GET | `/users/customers/{customerId}/due-diligence`, `…/due-diligence/submissions/{number}` | The two fields on a party; the kind `RelianceEnded` (R33) |
| GET, POST | `…/due-diligence/review`, `…/review/reasons`, `…/review/check`, `/review-reasons` | The ninth kind, with its detail (R21) |
| GET | `…/due-diligence/file/exports` | `form`, `arrangement` and `requestedOn` on each row (R28) |
| POST | `…/due-diligence/file` | What sections 3 and 8 print (R30) |
| POST, GET | The report `due-diligence-register` | The mark, the two counts and the sentence (R31) |
| every | The routes behind a compliance permission | No change of policy. A holder now holds nine (R2) |
| GET | `/users/me/due-diligence` and every read a Customer can call | None |

List envelope: `{ items, page, pageSize, totalCount }`; page default 1, pageSize default 20, max 100.

Both BFFs proxy the prefix `/users` already, so no allow-list changes. `/reliance-arrangements` was not proxied until a portal spec asked for it (R34): [adviser-portal-due-diligence-reliance.md](../adviser-portal/adviser-portal-due-diligence-reliance.md) ("Server part" S1) added it to the Adviser Portal BFF, which proxies it since 2026-12-18. The Customer Portal BFF does not.

### 8.1 Bodies

An arrangement, `POST /reliance-arrangements`, here an outsourcing firm that verifies for the firm:

```json
{
  "direction": "Inward",
  "basis": "Agent",
  "firmName": "Example Onboarding Services Limited",
  "country": "NZ",
  "registration": null,
  "agreedOn": "2027-02-01",
  "note": "Service agreement of 1 February 2027. The agent verifies identity face to face under our programme and sends its report and copies with each customer."
}
```

The item of an arrangement:

```json
{
  "id": "<publicId>",
  "direction": "Inward",
  "basis": "ReportingEntity",
  "firmName": "Kauri Wealth Limited",
  "country": "NZ",
  "countryName": "New Zealand",
  "registration": "FSP000000",
  "agreedOn": "2027-03-01",
  "note": "<what the firm did to satisfy itself>",
  "status": "Ended",
  "createdBy": { "id": "<user publicId>", "name": "Morgan Reid" },
  "createdAt": "2027-03-01T22:10:00Z",
  "ended": {
    "on": "2027-09-30",
    "by": { "id": "<user publicId>", "name": "Morgan Reid" },
    "at": "2027-10-01T01:02:00Z",
    "note": "Kauri Wealth Limited was removed from the register."
  },
  "verificationsInForce": 40,
  "recordsAwaited": 2,
  "filesMade": 0,
  "rowVersion": "<opaque>"
}
```

An end, `POST /reliance-arrangements/{id}/end`:

```json
{ "endedOn": "2027-09-30", "note": "Kauri Wealth Limited was removed from the register.", "rowVersion": "<opaque>" }
```

A verification by reliance, `POST …/parties/{partyId}/verifications`: §1.1.

What a verification item gains on the evidence read, after §1.1 "The copies":

```json
{
  "method": "Reliance",
  "documents": ["<the passport's id>"],
  "sourceReference": "KW-004417",
  "reliance": {
    "arrangement": { "id": "5e7a…", "firmName": "Kauri Wealth Limited", "basis": "ReportingEntity", "ended": null },
    "records": {
      "state": "Received",
      "requestedOn": "2027-03-10",
      "requestedBy": { "id": "<user publicId>", "name": "Alex Adviser" },
      "receivedOn": "2027-03-12",
      "receivedBy": { "id": "<user publicId>", "name": "Alex Adviser" },
      "note": null,
      "documents": ["<the passport's id>"]
    }
  }
}
```

and what its party entry gains:

```json
{ "reliedOn": true, "relianceRecordsAwaited": false }
```

The detail of a review reason of the kind `RelianceEnded`:

```json
{ "verification": "<verification publicId>", "arrangement": "<arrangement publicId>" }
```

A reliance file, `POST …/due-diligence/reliance-file`:

```json
{ "arrangement": "9c1b…", "copies": true, "requestedOn": "2027-05-04", "reason": "Harbour Trustees asked for the verification records." }
```

A row of `GET …/due-diligence/file/exports` for it:

```json
{
  "id": "<publicId>",
  "form": "Reliance",
  "arrangement": { "id": "9c1b…", "firmName": "Harbour Trustees Limited" },
  "requestedOn": "2027-05-04",
  "madeBy": { "id": "<user publicId>", "name": "Morgan Reid" },
  "madeAt": "2027-05-05T02:40:00Z",
  "reason": "Harbour Trustees asked for the verification records.",
  "copies": true,
  "copiesIncluded": 1,
  "copiesMissing": 0
}
```

### 8.2 Errors

| Case | Answer |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| A SystemAdmin or a Customer on any route of §8; an Adviser on a write of an arrangement or on the reliance file; a TenantAdmin of a Tenant that reserves compliance on either | 403 |
| A caller of a disabled Tenant | 403 |
| An arrangement of another Tenant, or an unknown id, on a route of `/reliance-arrangements` | 404, not 403 |
| A Customer of another Tenant; a Customer not assigned to the calling Adviser; an id that is not a Customer; a verification of another Customer | 404, not 403 |
| An arrangement with an unknown `direction` or `basis`; `OverseasEquivalent` with `Outward` or with `NZ`; a required field missing; a text longer than its limit; a day out of its range | 400 at its field |
| An `Inward` arrangement with no `note` | 400 `errors.Note` |
| The 501st arrangement of a Tenant | 400 `errors.Arrangements` |
| A change or an end of an arrangement that has ended | 400 `errors.Status` |
| `direction` or `basis` in the body of a change | 400 |
| A stale `rowVersion` on a change or an end | 409 |
| A verification by reliance with no arrangement; with one that is unknown, of another Tenant, `Outward` or ended; an arrangement on another method | 400 `errors.RelianceArrangement` |
| `source` or `link` on a verification by reliance | 400 `errors.Source` / `errors.Link`, as today |
| A request or a receipt of records on a verification of another method, on a withdrawn one, or in a state that does not take it | 400 `errors.Records` |
| `requestedOn` or `receivedOn` missing, no day or out of its range; a receipt before its request | 400 at its field |
| A receipt that names a document of another party, a removed one, one the verification rests on already, a repeat or a sixth | 400 `errors.Documents` |
| A receipt with no document and no note | 400 `errors.Note` |
| A reliance file with no arrangement, or one that is unknown, of another Tenant, `Inward` or ended | 400 `errors.Arrangement` |
| A reliance file for a Customer whose record is not `Approved` | 400 `errors.Status` |
| A reliance file with no reason; copies larger than the host puts in one archive | 400 `errors.Reason` / `errors.Copies` |
| Any field a rule does not name | 400 |

No problem code is new. No message repeats a value that was sent (R37).

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these rules.

---

## 9. UI

None in this slice. The staff pages are [adviser-portal-due-diligence-reliance.md](../adviser-portal/adviser-portal-due-diligence-reliance.md) (accepted 2026-12-18, landed 2026-12-18). Since they landed, the group Compliance of the Adviser Portal has the item Reliance arrangements: the list and the page of an arrangement for everyone who prepares records, and the create, the change and the end for a holder of the compliance permissions. The form of a verification offers "Another firm verified" with an inward arrangement in force, and the verifications table no longer prints the word "Reliance" of R34. Under a verification by reliance are the firm, whether its arrangement has ended, and the verification records, with "Record the request" and the form of a receipt. A party that rests on another firm is said beside the party and on the decision card, in no tone of attention; a holder of the compliance permissions makes a file for another firm in the section of the due diligence file; and a review reason of an ended arrangement links to the arrangement.

What the portal spec of the pages of KY5 to KY11 has to cover for this item, in the Adviser Portal: a page of the arrangements of the firm, with the create, the change and the end for a holder of the compliance permissions and the list for everyone who prepares records; the method "Another firm verified" on the form of a verification, with the arrangement from a list of the `Inward` ones in force; on a verification by reliance, the firm, whether the arrangement has ended, and the verification records with "Record the request" and "Record the receipt"; the marks of `reliedOn` and `relianceRecordsAwaited` beside a party and on the decision card; and, beside the button of the due diligence file, "Make a file for another firm" with the `Outward` arrangements in force. It asks `compliancePermissions` of the current user, not the role (compliance-role R24).

The Back Office and the Customer Portal get nothing.

### 9.1 Seeds, fixtures and hosting

- **The script** runs with the schema applicator on the next start of `webapi` or `worker`. It back-fills nothing.
- **Seeds.** No change to `webapi --seed-demo`, `TestSeed`, the seed base or the rich seed: no seeded Tenant has an arrangement, and no seeded record rests on one (point 22).
- **Functional fixtures.** No helper of another slice changes. One new helper, `RelianceFixture.ArrangementAsync(accessToken, direction, basis, firmName)`, creates an arrangement over `POST /reliance-arrangements` with the token of a holder of the compliance permissions, the TenantAdmin of the world or an officer that `RelianceFixture.OfficerAsync(tenant)` creates and gives a token.
- **The showcase.** It gets the routes and no data. Its upload is off, so an archive of a reliance file there holds no copy (due-diligence-evidence R18).
- **Hosting.** No setting, no AppHost resource, no secret, no queue. `webapi` makes the reliance file, as it makes the due diligence file, because the copies are mounted there only.

---

## 10. Tests

Suggested layout; the tests are the executable form of §4.

| Project | Where | Assert |
| --- | --- | --- |
| Domain.UnitTests | `DueDiligence/RelianceArrangementTests` | R6 to R10: each direction with each basis, `OverseasEquivalent` refused with `Outward` and with `NZ`; each field at its bounds; a note required for `Inward` and not for `Outward`; a change keeps the direction and the basis; an end with a day before `agreedOn` refused; a second end and a change after the end refused |
| Domain.UnitTests | `DueDiligence/IdentityVerificationRelianceTests` | R13 to R19: the method with an `Inward` arrangement in force; an `Outward` and an ended one refused; no arrangement on another method; `sourceReference` taken and `source` and `link` refused; each name of `verifies`; the kept firm name after the arrangement is renamed; the three states; a request twice; a receipt without a request, after one, and twice; a receipt before its request; the documents added and marked; a document it rests on already refused; nothing on a withdrawn verification; `Covers` unchanged by a request, a receipt and an end |
| Application.UnitTests | `Common/Security/RolePermissionsComplianceTests` (extended) | R2: nine names in the set; for every role and both values of the setting, all nine or none; a ComplianceOfficer holds seventeen, name by name |
| Application.UnitTests | The validators of the arrangement commands, of the two records commands and of the reliance file | Each 400 of §8.2 at its field with its message; no message holds the value sent |
| Application.UnitTests | `DueDiligence/Reliance/RelianceFileContentTests` | R25, R26: the content of an individual, of a trust with related parties and of an approval at the enhanced level; from fixtures with a rating, a hit, an alert, a restriction, notes and an earlier submission, the content and the text of the PDF hold none of them, no full number and no name of a person of the firm |
| Application.FunctionalTests | `DueDiligence/Reliance/RelianceArrangementTests` | R1, R5 to R11: create, read, list with each filter, change, end; a ComplianceOfficer and a TenantAdmin write; an Adviser reads and → 403 on the three writes; a TenantAdmin of a Tenant that reserves compliance reads and → 403 on the writes; a SystemAdmin and a Customer → 403; no Bearer → 401 not 302; `rowVersion` 409; the counts of the item; the two-tenant fixture → 404 |
| Application.FunctionalTests | `DueDiligence/Reliance/VerificationByRelianceTests` | R13 to R16, R22, R32, R33: an Adviser records one for an assigned Customer; `unverified` empties; the record is submitted, and decided by another person with a rating; a Custodial account opens; an arrangement of another Tenant → 400 and nothing stored; an ended one → 400; `reliedOn` on the two reads; a record at the enhanced level whose address and source rest on reliance is ready; a Customer from before the gate gets an approved record this way; another Adviser → 404; the two-tenant fixture → 404 |
| Application.FunctionalTests | `DueDiligence/Reliance/VerificationRecordsTests` | R17 to R20: request, then `relianceRecordsAwaited`; receive with a document, then the document answers 409 `document_in_evidence` on a removal and the flag is `false`; receive with no document and no note → 400; both calls on a `Submitted` record; the row version of the record unchanged; a record with records awaited is approved |
| Application.FunctionalTests | `DueDiligence/Reliance/RelianceEndedReviewTests` | R21: after an end, the check on demand raises one reason for an approved record that rests on the arrangement without records, none for one with records received, none for a record that was never approved, and none a second time; the reason is read by an Adviser; a no-update decision closes it; nothing is stopped: a receipt is matched and an order is placed |
| Application.FunctionalTests | `DueDiligence/Reliance/RelianceFileTests` | R23 to R29: a PDF and an archive with the headers and the file names; the text of the PDF holds the particulars, the verification and the masked number, and not the rating, its reason, the hit, the alert or the name of the person who approved; an archive writes one recorded read per copy and the row with `form`, `arrangement` and `requestedOn`; an `Inward` arrangement, an ended one and one of another Tenant → 400; a record that is not approved → 400; an Adviser → 403; the list of files made returns both forms; the two-tenant fixture → 404 |
| Application.FunctionalTests | `DueDiligence/File/` and `Reports/DueDiligenceRegister/` (extended) | R30, R31: the due diligence file prints the firm, the records and the form of a file made before; the register prints the mark, the firms, "Records awaited", the two counts and the sentence, and nothing for a record whose reliance was withdrawn |
| Application.FunctionalTests | `DueDiligence/DueDiligencePrivacyTests` (extended) | R35 to R37: a Customer reads nothing new; after each write of this spec that succeeds and one that fails, and after a reliance file, no captured log line holds the firm name, the registration, a note, the reason or the reference; no outbox row was written |
| Infrastructure.IntegrationTests | All of it (the change touches `database/schema/`); `AppliedSchema/DueDiligenceRelianceSchemaTests` | The new table with its keys and CHECKs; the tenant composite keys; a verification of the method 4 without an arrangement refused, and one of the method 0 with one; a receipt before a request refused; a file of the form 1 without an arrangement refused; a reason of the kind 8 |

No Simulator.Tests: the simulator does not change. No portal test: no page changes. The new functional fixtures are `[Parallelizable]`: each makes its own Tenants, people and arrangements.

---

## 11. Locked in this spec

No new ADR. [ADR 0013](../adr/0013-roles-authorization-single-user-table.md) is not touched: a permission is a name in code, and the set of the compliance permissions is the one its amendment of 2026-12-17 describes. [ADR 0021](../adr/0021-outside-parties-behind-ports.md) is not touched: the other firm is not an outside party of the platform (R12).

| Item | Lock |
| --- | --- |
| A reliance arrangement | A record of the Tenant with a direction, a basis, the other firm, a day and a note; in force until ended; never deleted |
| Direction and basis | `Inward`, `Outward`; `ReportingEntity`, `OverseasEquivalent`, `BusinessGroupMember`, `Agent`; both fixed at the create |
| Who writes one | A holder of `reliance-arrangements.manage`, the ninth compliance permission |
| A verification by reliance | The fifth method; it names an `Inward` arrangement in force and keeps the firm name; it verifies anything a verification verifies and covers as any other |
| Verification records | Not requested, requested, received; typed days; documents that come are documents the verification rests on; nothing waits for them |
| The decision | Unchanged: a second person, a level, a rating |
| An arrangement that ends | No new verification and no new file; a review reason `RelianceEnded` where the records never came |
| The reliance file | A document of its own, for an `Outward` arrangement in force and an approved record; the identity information and the verifications of the approved submission, and in an archive the copies; made with `due-diligence.file`; not stored |
| What it never holds | The rating, a hit, an alert, a suspicion record, a note, a name of a person of the firm, a full document number |
| The register | A mark, two counts of now and one sentence |
| What the platform checks about the other firm | Nothing |
| Script | `0093_due_diligence_reliance.sql`: one table, four altered |
| Events, ports, jobs, queues, problem codes, pages, seeds | None |

### What was read for this spec

Read on 2026-12-17 from local copies (roadmap §11, S16, S18 and S19): the Department of Internal Affairs' "Guidance: Reliance on Another Reporting Entity", version 1.0, July 2026, in full; its "Guidance: Outsourcing to a Third-Party Agent", version 1.0, July 2026, in full; of the Anti-Money Laundering and Countering Financing of Terrorism Act 2009 as at 1 July 2026, sections 32 to 37, the definitions of identity information and verification information in section 5(1), and section 50 again; of the AML/CFT (Requirements and Compliance) Regulations 2011 as at 19 May 2026, regulations 13B, 13C, 13D, 14 and 15G, and questions 5.10 and 8.1 of Schedule 2; the AML/CFT (Class Exemptions) Amendment Notice 2026 Amendment Notice 2026 (LI 2026/346), Parts 5 and 6 in full with its explanatory note; the Ministry of Justice's page "Renewal of the AML/CFT (Class Exemptions) Notice 2018", as saved on 2026-12-16. The platform records; the firm decides what its own programme needs (roadmap P1).

| What this spec does | What was read |
| --- | --- |
| Three ways of reliance and one for an overseas firm, as the bases of an arrangement (R7) | The heading "Reliance on third parties" over sections 32 to 34. Section 33(2)(a): the person relied on is "a reporting entity" or "a person who is resident in a country with sufficient anti-money laundering and countering financing of terrorism systems and measures in place and who is supervised or regulated for AML/CFT purposes". Section 32(1)(a): a member of a designated business group may rely on another member. Section 34: a firm "may authorise a person to be its agent and rely on that agent to conduct the customer due diligence procedures" |
| An agent is an arrangement and not a provider behind a port (R7, R12) | The outsourcing guidance, paragraphs 15 and 16: third-party agents "are not a reporting entity and are acting as the reporting entity's agent under section 34"; "your agent is an extension of your business". Paragraph 44: using third-party software "differs from relying on an agent", because the firm controls it. So the identity check provider of KY9 is not an agent, and the glossary says so already |
| The firm stays responsible, and the platform moves no duty (R4, R16) | Section 33(3): the reporting entity that relies "and not the person carrying out the customer due diligence procedure, is responsible". Section 32(2), the same for a group. The reliance guidance, paragraph 7: "the responsibility (and liability) for ensuring your CDD obligations are met lies with you". The outsourcing guidance, paragraph 24: the outsourced part "does not exist in isolation from your wider CDD and AML/CFT obligations", which include the nature and purpose of the relationship, whether enhanced due diligence applies, and the review of what the firm holds |
| The identity information is typed into the record, and an assurance is not enough (R14) | Section 33(2)(c)(i): the other firm "has provided to the reporting entity relevant identity information before the reporting entity establishes a business relationship". The reliance guidance, paragraph 16(c): "It is not permitted for the other reporting entity to merely provide you assurance that CDD has been conducted". Identity information is what sections 15, 19 and 23 ask for (section 5(1)) |
| A verification by reliance comes before the approval, and the approval before the account (R16) | Section 33(2)(c)(i), "before". A record is submitted only with nothing unverified, and a Custodial account opens only for an approved record (due-diligence-decision R7, R26), so the identity information is on the record before the firm takes a dollar |
| Reliance for every particular, the address and a source among them (R14) | Section 33(1): the other person conducts "the customer due diligence procedures required for customer due diligence under this Act". The reliance guidance, paragraph 16(c): "all identity information required under the Act (whether as part of standard or enhanced CDD)" |
| Verification records as copies, on request, with typed days (R17 to R19) | Section 33(2)(c)(ii): "relevant verification information as soon as practicable on request by the reporting entity, but within 5 working days of the request". Regulation 14: verification information "means a copy of the records used by the person being relied on to verify the customer's identity". The outsourcing guidance, paragraph 24: the firm retains "records of the data, documents or information used for the purpose of identity verification, including when you use a third-party provider" |
| The note of an inward arrangement (R8) | Regulation 13B: the firm "must take reasonable steps to satisfy itself" that the person relied on has record-keeping measures to the standard of the Act and can give verification information within 5 working days. Regulation 13C: for a person in another country the firm "must, before relying on the person, consider the level of risk". Section 33(2)(d): the person "consents". The reliance guidance, paragraph 18: the firm's procedures for this "can be included within your process to obtain their consent" |
| A review reason when the other firm is gone and no copy is held (R21) | The outsourcing guidance, paragraph 24: "Your obligation continues even if you cease the outsourcing relationship with a particular provider." The reliance guidance, paragraph 7: a firm must "regularly assess the arrangement" |
| A previous provider is the firm's question (R22) | Section 33(2)(b): "the person has a business relationship with the customer concerned", in the present tense |
| What the firm hands over: identity information, then copies (R23 to R27) | Section 33(2)(c) and (d) read from the other side: a firm that is relied on gives the identity information, gives the verification information on request, and consents "to providing all relevant information". Regulation 14 for what the copies are |
| No rating, hit or alert in a reliance file (R26) | Identity information and verification information are defined by sections 15 to 24 and 28 (section 5(1)); a risk rating (regulation 12AC), a result of account monitoring (section 31) and a suspicion (section 40) are not among them. Section 46: a suspicious activity report, and that one exists, are disclosed to few |
| Several arrangements, and a firm that relied on someone itself (R5, R25) | The reliance guidance, paragraph 24: "There are no restrictions on the number of CDD arrangements you can enter." Paragraph 25: a firm may rely on due diligence that the other firm got from a third party, "provided that the reporting entity (or equivalent) can provide you with the verification information when you request it" |
| No approved entity (§2) | Section 33(3A). The reliance guidance, paragraph 23: "at the date of publication of this guidance, there are no approved entities nor any approved class of entities" |
| The class exemption is not built on (§2, point 15) | The amendment notice, Part 5: a firm whose customers include licensed managing intermediaries and their customers is exempt from "the requirement to conduct standard customer due diligence under sections 14 to 17" for them, on conditions, among them a written confirmation "that the licensed managing intermediary has undertaken customer due diligence on the LMI customer". Clause 8: it "will expire at the close of 31 December 2027". The Ministry's page: the exemptions were extended for one year "while they are no longer considered fit for purpose", and the aim is "to shift from a broad exemption model to more targeted accountability and transparency" |
| No count of a year in the register (R31) | Schedule 2, question 5.10: "Outside a DBG, do you outsource any CDD requirements to third parties (as set out in sections 32 to 34 of the Act)?", a yes or a no about the firm. Question 8.1: the share of new customers accepted through "Domestic intermediaries/agents/third-party referral" and through overseas ones, which is how a customer came to the firm, and not who verified them |

Not read for this spec: the Department's two guidance documents on designated business groups, "Scope" and "Formation and Change", which are not held; section 36 beyond its words, on the privacy protections inside a group; the first amendment notice of 2026 to the class exemptions notice, which is not held; the Privacy Act again, for principle 11 and a disclosure to another agency; the Financial Markets Conduct Act, for what a custodian and a licensed adviser owe each other. Not checked: whether a rule made under section 156B prescribes a condition for section 33(2)(e) or for section 34 beside regulations 13B and 13C; whether an entity or a class was approved under section 33(3A) since July 2026; whether the class exemption of Part 5 was changed after 30 October 2026; where the bill of the roadmap's S21 stands, which as introduced would replace designated business groups by reporting groups. The legislation site refuses a fetch, so these need a person.

### Points confirmed

Each point states the recommendation, written into the rules above, and the alternative. All twenty-three were confirmed as recommended on 2026-12-17.

1. **One spec for both directions** (§1). Recommended: the arrangement, its permission and the record of a file made are shared, and the outward part is small. Alternative: two specs, the reliance file after the rest; the roadmap allows either.
2. **Reliance is a method of a verification, not a level** (R13, R16; roadmap "Also decide"). Recommended, as the roadmap: it is the model the evidence already has, a record reads `unverified` or not by the rules of today, and the decision of a second person with a rating is untouched. Alternative: a level `Relied` beside `Standard` and `Enhanced`, with a record that needs no verification of its own; then every rule that reads a level has a third case, and the firm's own rating has no evidence under it.
3. **An arrangement is a record of the Tenant, named by each verification** (R5, R13). Recommended: the consent and the firm's own assurance are per firm, forty Customers of one provider name one row, and ending it finds what rests on it. Alternative: the other firm as fields typed on each verification, which needs no resource and compares nothing.
4. **Four bases, an agent among them** (R7). Recommended: sections 32 to 34 are one heading in the Act, the three are one model on the platform, and a firm that uses an outsourcing firm has the same wrong choice of method today. Alternative: sections 32 and 33 only, and an agent's verification stays `Other` with a note until a spec of its own.
5. **A ninth compliance permission writes arrangements** (R1, R2). Recommended: whom a firm relies on is a decision of its programme, and it belongs to the people who decide on records. Its cost: "eight" becomes "nine" in the docs that name the set. Alternatives: `due-diligence.approve` for it, and no new name; or a setting that a SystemAdmin writes with the Tenant, as the screening connection is.
6. **Everyone who prepares records reads the arrangements** (R1, R11). Recommended: an Adviser chooses one on a verification, and an arrangement says nothing about a Customer. Alternative: the name and the id only for an Adviser, and the note for a holder of the permission.
7. **The platform checks nothing about the other firm** (R4, R8). Recommended (roadmap P1): what a reporting entity is, and which countries have sufficient systems, are legal questions with no list the platform could hold. Alternative: a required `registration` for the basis `ReportingEntity`, as a mark that somebody looked.
8. **`verifiedOn` is the day the identity information came** (R14). Recommended: it is the one day the firm knows and the one the Act puts before the relationship. Alternative: a second, optional day on which the other firm says it verified.
9. **Reliance may verify every particular** (R14). Recommended: section 33(1) covers every procedure, and a firm that relies for a name and verifies an address itself records two verifications. Alternative: `Name` and `DateOfBirth` only, so that the enhanced level is always the firm's own work.
10. **Verification records have three states and typed days, and the platform counts nothing** (R17 to R19, R29). Recommended: a Tenant has no time zone and no calendar of working days, and a deadline the platform shows would read as a rule it enforces. Alternative: `requestedOn` plus seven calendar days shown as "expected by".
11. **Documents that come with the records become documents the verification rests on** (R19). Recommended: the copies are then held in evidence, cannot be removed, and are printed with the verification. It is the second thing, after the completion of a link, that is added to a verification after its write. Alternative: the copies are ordinary documents of the party, and the receipt is a day and a note.
12. **Nothing waits for verification records** (R20). Recommended: the Act asks for them on request, and a firm that wants them first asks before it submits. Alternative: a Tenant setting under which an approval waits while records are `Requested`, as an approval waits for a screening.
13. **An arrangement that ends raises a review reason where the records never came** (R21). Recommended: it is the one moment at which a record that rested on another firm's files rests on nothing the firm can reach, and the list of what is due is where the firm looks. Alternative: no reason; the evidence read says `ended`, and the register prints the mark.
14. **No indicator, and nothing new on a decision** (R16, R33). Recommended: an indicator is a fact about a Customer that bears on the level, and reliance is a fact about the evidence, which the person who decides reads on the evidence read. Alternative: an indicator `Reliance`, kept on each decision.
15. **The class exemption is not built on** (§2). Recommended: it ends at the close of 31 December 2027, the supervisor calls it no longer fit for purpose, and it would need a record that passes the gate with no identity on it. A firm that used it has section 33 here, which is where the supervisor points. Alternative: a record that a holder of the compliance permissions approves on the two written confirmations of the intermediary, with a mark, until that day.
16. **Customers of a migration batch and from before the gate take the same path** (R22; roadmap "Also decide"). Recommended: what a previous provider sent goes into the record as particulars, with a verification by reliance that names the provider; the batch stays what it is. Alternative: a migration batch names an arrangement, and its post creates a record in preparation for each Customer.
17. **The reliance file is a document of its own, made with `due-diligence.file`** (R23, R24; roadmap "Also decide"). Recommended: the due diligence file stays whole, which its spec asks, and one permission covers every file of a Customer that leaves the platform. Alternatives: a parameter `form` on the route of the due diligence file; or the Adviser of the Customer makes a reliance file too, since it holds nothing an Adviser does not read.
18. **What the reliance file prints** (R25, R26). Recommended: the approved submission's parties with their particulars, the level, the examined sources at the enhanced level, and the verifications with their documents; no rating, no note, no name of a person of the firm. The level is printed because the other firm must know what was done; the circumstances and the reason are not, because they are what the firm thinks. Alternative: no level and no source, so that nothing of the enhanced part leaves.
19. **The PDF is the identity information, and the archive adds the verification records** (R24, R27). Recommended: it is the two steps of section 33(2)(c), on the two forms a due diligence file already has. Alternative: one form, always with the copies.
20. **The register gets a mark, two counts of now and a sentence** (R31; roadmap "Also decide"). Recommended: a firm reads which records rest on someone else and where copies are awaited; the questions of the annual report near it are not counts of customers. Alternative: also a count per arrangement, on a section of its own.
21. **A Tenant stays one firm, and the other firm is outside the platform** (§2; roadmap Q22). Recommended, as the roadmap: reports-roadmap F5 is not discussed, and nothing here needs it. Two Tenants that rely on each other each write an arrangement and hand a file over by hand. Alternative: wait for F5.
22. **No seed and no page** (§9, §9.1). Recommended: without a page an arrangement shows nothing in Development, and the pages are one portal spec with those of KY5 to KY11. Alternative: the rich seed gives the demo tenant one arrangement and one record that rests on it, so that the register shows the mark.
23. **The names** (§5, §8). Recommended: "reliance arrangement" and `/reliance-arrangements`; `Inward` and `Outward`; the four bases; the method `Reliance`; "verification records"; "reliance file" and `…/due-diligence/reliance-file`; `RelianceEnded`; `reliance-arrangements.manage`; the file `due-diligence-reliance.md`.

Four glossary terms are new, accepted with this spec, in [glossary.md](../glossary.md): **Reliance arrangement**, **Verification by reliance**, **Verification records** and **Reliance file**.

### Found while writing

- **A previous provider may no longer be a firm the Act lets one rely on.** Section 33(2)(b) asks that the firm relied on "has" a business relationship with the customer. A provider whose customer has left it may not. The migration case is the one the roadmap names first, so R22 says whose question this is.
- **Regulation 13B has a narrower heading than its text.** Its heading names the overseas person of section 33(2)(a)(ii); its text says "the person described in section 33(2)(a)", and the guidance reads it for every firm relied on (paragraph 17(a)). The note of R8 is asked of every inward arrangement.
- **An agent is not the firm relied on of section 33.** No business relationship with the customer is asked of it, the 5 working days are not in section 34, and its records are the firm's own. The states of R17 still fit: a firm wants to know whether it holds the copies. The words of the Act for the three are in §11, and R7 keeps them apart by the basis.
- **A verification is no longer always the caller's own verifying.** due-diligence-evidence R26 says that the person who verified is the caller. With this method the caller says that another firm verified. The rule is reworded with the acceptance (§13).
- **The identity check provider is not an agent.** The outsourcing guidance says that using software the firm controls is not reliance (paragraph 44). The glossary already keeps "an agent that conducts due diligence for the firm" out of that term.
- **A firm can rely for the enhanced level too.** An address and a source verified by another firm make a record at the enhanced level ready. The approval at that level is still the firm's own, under `due-diligence.approve-enhanced`.
- **A chain is printed, not hidden.** A reliance file of a record that itself rests on reliance says so, with the name of the firm behind it (R25). The guidance allows such a chain when the copies can still be had.
- **The level leaves in a reliance file.** "Enhanced" tells the other firm that something made this firm look closer, and not what. It is the least that lets the other firm judge what was done (point 18).
- **A reliance file is a disclosure of personal information.** The platform records who made it and for which firm, and nothing of what the Customer was told. The firm needs its own ground (R29).
- **Nobody is told when a file goes out.** The Adviser of the Customer does not read the files made (due-diligence-file-and-register R1), so they do not learn that a firm relies on their Customer's record.
- **An arrangement cannot be reopened.** A firm that ended one by mistake writes a new one; the verifications that named the old one keep naming it, and raise `RelianceEnded` where no copy is held. A person closes those reasons with a note.
- **The Adviser Portal prints an unknown method by its name.** So a verification by reliance is not hidden on the tab of today, and it is not explained there either (R34).
- **The compliance set grows by a name.** Every doc that says "eight" changes (§13). The test of the set, not the number, is what holds it.
- **Two Tenants of one platform that rely on each other type the same particulars twice.** That is Q22, and it stays as it is.

### Found while building

- **The status of an arrangement is worked out.** `RelianceArrangement.Status`, of a new enum `RelianceArrangementStatus` (`InForce`, `Ended`), comes from the end and is not stored, as `RelianceRecordsState` comes from the two days. The filter `status` of R11 reads it.
- **The words the rules leave to the builder.** `Direction must be Inward or Outward.`; `Basis must be ReportingEntity, OverseasEquivalent, BusinessGroupMember or Agent.`; `FirmName is required and must be at most 200 characters.`; `Country is required and must be a country code.`; `Registration must be 1 to 100 characters when it is given.`; `AgreedOn is required and must be a day from 1900-01-01 to the day after the current day.`; `EndedOn is required and must be a day from the day agreed to the day after the current day.`; `Note is required and must be at most 1,000 characters.` for an end; `RowVersion is required.`; `RequestedOn is required and must be a date from 1900-01-01 to the day after the current UTC day.`; `ReceivedOn is required and must be a date from 1900-01-01 to the day after the current UTC day, and not before the day of the request.`; `Documents must name at most 5 documents of the party that are not removed, without a repeat, and none the verification rests on already.`; and for the filters of the list `Status must be InForce or Ended.` and a list of the four bases. The message of a method now names five methods, and the one of a refused `sourceReference` names `Electronic` and `Reliance`.
- **The order of the checks of a change and an end.** The status comes before the row version: a change or an end of an arrangement that has ended answers 400 `errors.Status` whatever row version is sent, and a stale row version on one in force answers 409.
- **The page of one submission is as it was.** R33 gives `reliedOn` and `relianceRecordsAwaited` to the party of the staff read, and R32 to the party of the evidence read; §8 lists the submission page in the same row for the kind `RelianceEnded`. The party of a submission did not gain the two fields, and its `restsOn` stays a list of ids, whose state the evidence read gives.
- **The reliance file uses the renderer of the due diligence file.** `RelianceFileContent` is the content of R25 and nothing else; `RelianceFileReader.Project` builds it from the staff read, the submissions, the approved submission and the evidence read, and is unit-tested on the fixtures of a due diligence file, which hold a rating, a decision note, a note of a verification, an alert, a restriction and an earlier submission. `RelianceFile.Build` chooses the words, and `DueDiligenceFilePdf` lays them out, so the page, the fonts, the footer and "Page {n} of {m}" are those of a due diligence file. The packer of an archive takes the name of the PDF, `reliance-file.pdf`. A copy of a reliance file is numbered in the order of section 3 and named in the archive as in a due diligence file. The PDF was looked at once: the label "Source of funds, as the firm examines it" wraps under the label column, which is as wide as in a due diligence file.
- **The domain refuses an inward arrangement for a reliance file.** `DueDiligenceFileExport.RecordReliance` throws on an arrangement that is not `Outward`, as the invariant of §5 says; the handler has refused it before, at `errors.Arrangement`.
- **No foreign key to `Tenants`.** §6 names none for `RelianceArrangements`; the composite keys to `Users` hold the Tenant of a row, as for the ends of a business relationship. The script runs in one transaction, with the statements that name a new column run through `EXEC`.
- **The register reads verifications.** Its reader read no verification before this slice; it now reads, of a verification by reliance in force, the firm name it kept and whether its records are awaited, and nothing else.
- **The counts of an arrangement.** `verificationsInForce` counts the verifications by reliance that name the arrangement and are not withdrawn, whatever the status of their record; `recordsAwaited` those of them that are requested and not received; `filesMade` the rows of a file made that name it.
- **Tests that passed from the start:** the privacy tests of R35 to R37, as every command of the slice is a class whose `ToString` names ids only; the refusal of a field that no rule names on the create, which the binding refuses; and the test that a record whose reliance was withdrawn, one not approved and one verified in person carry no mark in the register.
- **Where the tests are, against §10.** The validators are not tested on their own: the refusals are domain unit tests (`RelianceArrangementTests`, `IdentityVerificationRelianceTests`, `DueDiligenceFileExportRelianceTests`) and functional tests at each field. `RelianceFileContentTests` is in `Application.UnitTests/DueDiligence/`, beside the tests of a due diligence file, and what that file prints of reliance is `DueDiligenceFileRelianceTests` there. The archive is `DueDiligence/Reliance/RelianceFileArchiveTests`, not parallel, as the archive of a due diligence file is. The privacy tests are `DueDiligence/Reliance/ReliancePrivacyTests`, beside the others of the slice, and not an extension of `DueDiligencePrivacyTests`. The register is `Reports/DueDiligenceRegister/RegisterRelianceTests` and `DueDiligenceRegisterReportTests`.
- **The commits follow §12,** each line a red and a green commit, but line 12, a commit of tests only, as they passed.
- **Earlier tests that changed:** two schema tests that took the kind 8 as out of range take 9; the test of the compliance permissions names nine and seventeen; `ReviewReasonAccessTests` gives everyone six kinds; `GetReviewReasonsTests` expects the message of the filter with `RelianceEnded`; the report test of the register expects six sentences.

Still open, not this slice:

- The pages, with those of KY5 to KY11 (§9)
- The class exemption, should it be renewed or replaced by a rule of the supervisor (point 15)
- Two Tenants that share one Customer (roadmap Q22; reports-roadmap F5)
- A load of many records from a previous provider's file
- A hold on an approval while verification records are awaited (point 12)
- A deadline or a reminder for verification records
- A record of what the Customer was told before a file goes to another firm
- The vetting, the training and the list of a firm's agents (regulation 15G), and an agent that monitors transactions
- A copy of the agreement with the other firm
- A list of the Customers that rest on one arrangement, as a route
- The removal of what a reliance file took out of the platform (KY16)

---

## 12. Suggested commits

The repository should build after each commit. Agents split each line into red then green.

1. The script `0093_due_diligence_reliance.sql`, the two enums and the mapping.
2. The ninth compliance permission, and the test of the set.
3. A reliance arrangement: create, read, list.
4. Change and end of an arrangement.
5. A verification by reliance: the method, the arrangement, the kept firm name; `reliance` and `reliedOn` on the reads.
6. The verification records: the request, the receipt with its documents, `relianceRecordsAwaited`.
7. The review reason `RelianceEnded`.
8. The reliance file as a PDF, with the record of a file made and the list of both forms.
9. The reliance file as an archive, with the recorded reads.
10. The due diligence file: sections 3 and 8.
11. The register: the mark, the counts and the sentence.
12. Nothing of this spec in a log. Then the landing: the docs of §13.

---

## 13. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-12-17), and the rows marked "with the code" when it landed (2026-12-17). Each changed rule says that it is accepted and landed.

| Doc | Change |
| --- | --- |
| [kyc-roadmap.md](../roadmaps/kyc-roadmap.md) | KY14 and §9.1 row 2: its spec and what it decided. §8.1: Q22 confirmed, with the rule ids. §8: Q9 gains the rule ids for a reliance file. §10: the documents the item touches. §11: what was read of S16, S18 and S19. With the code: §1.1 and §3 |
| [due-diligence-evidence.md](due-diligence-evidence.md) | R24: the fifth method, `relianceArrangement`, and `sourceReference` for it. R26: with the method `Reliance` the caller says that another firm verified. R14, R19: a document that came with verification records is in evidence. R31: `reliance` on a verification, the two fields on a party. R37: a reliance file prints the evidence of an approved submission. History row |
| [due-diligence-records.md](due-diligence-records.md) | R20: the two fields on a party. R27: a reliance file prints the particulars of an approved submission. History row |
| [due-diligence-decision.md](due-diligence-decision.md) | R7, R9: a verification by reliance covers and is kept as any other; awaited records hold nothing. R39: the two fields on a party, and the ninth kind. R45: a reliance file prints no rating, reason or note. History row |
| [due-diligence-review.md](due-diligence-review.md) | R4, R17 and §4.3: a ninth kind, `RelianceEnded`, as a new rule R16b. R38: who reads it. History row |
| [due-diligence-enhanced.md](due-diligence-enhanced.md), [due-diligence-entities.md](due-diligence-entities.md), [due-diligence-identity-checks.md](due-diligence-identity-checks.md) | A clause each: an address and a source (R24 of the first), a structure and an authority (R29 of the second) may be verified by reliance; a link is still for `Electronic` only (R27 of the third). The rule "Nowhere else" of each (R40, R46, R45): what a reliance file prints of it. History row each |
| [account-monitoring.md](account-monitoring.md) | R39: a reliance file holds no alert and no suspicion record. History row |
| [due-diligence-file-and-register.md](due-diligence-file-and-register.md) | R17: the form, the arrangement and `requestedOn` of a row. R18: a due diligence file is whole, and the reliance file is a document of its own. R25, R30: what sections 3 and 8 print. R37, R41, R45, R47, R48: the mark, the two counts and the sentence. R53: a third document. §2 "Out" and "Still open": the line that names KY14. History row |
| [compliance-role.md](compliance-role.md) | R8: nine permissions. R9: seventeen. §11 "Locked": the set. A new section, History |
| [migration-batches.md](migration-batches.md), [custody-modes.md](custody-modes.md) | None. Checked at acceptance: a batch creates no record and names no arrangement, and the gate reads the status of a record as before |
| [customers.md](customers.md) | "What belongs to a Customer besides the person": a verification by reliance and the reliance file under the due diligence record. History row |
| [tenants.md](tenants.md) | None: an arrangement is no setting of a Tenant |
| [bff-adviser-portal.md](bff-adviser-portal.md), [bff-customer-portal.md](bff-customer-portal.md) | The first: the `/users` row names the two routes of verification records and the reliance file, with "no page calls it yet"; `/reliance-arrangements` waits for the portal spec. The second: none |
| [adviser-portal-due-diligence.md](../adviser-portal/adviser-portal-due-diligence.md) | "Still open": the pages of an arrangement, of a verification by reliance and of the reliance file. DD11: a method the page does not know is printed by its name. History row |
| [architecture.md](../architecture.md) | §6, "Outside parties": a firm that is relied on is not one, and has no port. Changelog |
| [api-design.md](../api-design.md) | §3.1: the permission, as a ninth row with the mark of the compliance permissions. §6: a row for `/reliance-arrangements`. §7.4: the routes, the method and the new fields. Change log |
| [domain-model.md](../domain-model.md) | A new section §8.41: `RelianceArrangement` and the changed types of §5. Change log |
| [database-design.md](../database-design.md) | §9: the script, not written yet. A new section §11.37 for the table and the altered ones. Change log |
| [glossary.md](../glossary.md) | The four terms: accepted. "Verification (of identity)", "Evidence of identity", "Review reason", "Due diligence file", "Due Diligence Register", "Compliance permissions", "ComplianceOfficer", "Migration batch" and "Outside party": one clause each |
| [known-issues/request-log-prints-record-requests.md](../known-issues/request-log-prints-record-requests.md) | "Why it matters now": the commands of this slice |
| [reports-roadmap.md](../roadmaps/reports-roadmap.md) | F5: KY14 was written for one firm that relies on a firm outside the platform, and does not need the answer |
| [function-plan.md](../function-plan.md) | §7, the row "KYC / AML": the spec is accepted and not built. With the code: §3 and §7, what is built |
| [features/README.md](README.md), [README.md](../README.md), [index.md](../index.md) | Status: KY14 accepted. "Current work" of the README names this spec as open |

---

## 14. Where the code and its tests are

| Part | Code | Tests |
| --- | --- | --- |
| The script (§6) | `database/schema/0093_due_diligence_reliance.sql` | integration `AppliedSchema/DueDiligenceRelianceSchemaTests.cs`, `TenantCompositeKeysSchemaTests.cs` |
| The ninth compliance permission (R2) | `src/Application/Common/Security/Policies.cs`, `RolePermissions.cs`; `src/Web/DependencyInjection.cs` | unit `Common/Security/RolePermissionsComplianceTests.cs` |
| A reliance arrangement (R5 to R12) | `src/Domain/Entities/RelianceArrangement.cs`; `src/Domain/Enums/RelianceDirection.cs`, `RelianceBasis.cs`, `RelianceArrangementStatus.cs`; `src/Application/DueDiligence/Reliance/RelianceArrangements.cs`; `src/Web/Endpoints/RelianceArrangements.cs`; `src/Infrastructure/Data/Configurations/RelianceArrangementConfiguration.cs` | unit `DueDiligence/RelianceArrangementTests.cs`; functional `DueDiligence/Reliance/RelianceArrangementTests.cs`, `RelianceArrangementChangeTests.cs` (with `RelianceFixture.cs`) |
| A verification by reliance (R13 to R16, R32, R33) | `src/Domain/Enums/VerificationMethod.cs`; `src/Domain/Entities/IdentityVerification.cs` (`RelianceRefusalsOf`, `RelianceArrangementId`, `RelianceFirmName`); `src/Application/DueDiligence/RecordIdentityVerification.cs`, `EvidenceReader.cs` (`ReliedOn`, `Reliance`), `EvidenceDto.cs`, `DueDiligenceDto.cs`, `GetCustomerEvidence.cs`, `DueDiligenceReader.cs`; `src/Infrastructure/Data/Configurations/DueDiligenceEvidenceConfiguration.cs` | unit `DueDiligence/IdentityVerificationRelianceTests.cs`; functional `DueDiligence/Reliance/VerificationByRelianceTests.cs` |
| The verification records (R17 to R20) | `src/Domain/Enums/RelianceRecordsState.cs`; `src/Domain/Entities/IdentityVerification.cs` (`RequestRecords`, `ReceiveRecords`, `RecordsState`, `IdentityVerificationDocument.WithRecords`); `src/Application/DueDiligence/Reliance/VerificationRecords.cs`; `src/Web/Endpoints/DueDiligenceEvidence.cs` | unit `DueDiligence/IdentityVerificationRelianceTests.cs`; functional `DueDiligence/Reliance/VerificationRecordsTests.cs` |
| `RelianceEnded` (R21) | `src/Domain/Enums/ReviewReasonKind.cs`; `src/Domain/Entities/DueDiligenceReviewReason.cs` (`RaiseRelianceEnded`); `src/Application/DueDiligence/ReviewChecks.cs`, `ReviewReasonView.cs`, `ReviewDto.cs`, `GetReviewReasons.cs`; `src/Infrastructure/Data/Configurations/DueDiligenceReviewConfiguration.cs` | unit `DueDiligence/DueDiligenceReviewReasonTests.cs`, `ReviewReasonAccessTests.cs`; functional `DueDiligence/Reliance/RelianceEndedReviewTests.cs` |
| The reliance file (R23 to R29) | `src/Domain/Enums/DueDiligenceFileForm.cs`; `src/Domain/Entities/DueDiligenceFileExport.cs` (`RecordReliance`); `src/Application/DueDiligence/Reliance/MakeRelianceFile.cs`, `RelianceFileReader.cs`, `RelianceFileContent.cs`, `RelianceFile.cs`; `src/Application/DueDiligence/File/GetDueDiligenceFileExports.cs`, `DueDiligenceFileArchive.cs`; `src/Web/Endpoints/DueDiligenceFiles.cs`; `src/Infrastructure/Data/Configurations/DueDiligenceRecordConfiguration.cs` | unit `Entities/DueDiligenceFileExportRelianceTests.cs`, `DueDiligence/RelianceFileContentTests.cs`; functional `DueDiligence/Reliance/RelianceFileTests.cs`, `RelianceFileArchiveTests.cs` |
| The due diligence file (R30) | `src/Application/DueDiligence/File/DueDiligenceFile.cs` | unit `DueDiligence/DueDiligenceFileRelianceTests.cs` |
| The register (R31) | `src/Application/Reports/DueDiligenceRegister/DueDiligenceRegisterRead.cs`, `DueDiligenceRegisterReader.cs`, `DueDiligenceRegisterReport.cs` | unit `Reports/DueDiligenceRegisterReportTests.cs`; functional `Reports/DueDiligenceRegister/RegisterRelianceTests.cs` |
| Privacy (R35 to R37) | the `ToString()` of the command classes | functional `DueDiligence/Reliance/ReliancePrivacyTests.cs` |

---

## 15. History

What changed in this file after it landed. The text of each change is in git (`git log -p -- docs/features/due-diligence-reliance.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-12-18 | [adviser-portal-due-diligence-reliance.md](../adviser-portal/adviser-portal-due-diligence-reliance.md) | R34 and §8: the prefix `/reliance-arrangements` is added by that file. §9: the staff pages are that file. Accepted, not landed |
| 2026-12-18 | [adviser-portal-due-diligence-reliance.md](../adviser-portal/adviser-portal-due-diligence-reliance.md) | The staff pages landed. §2 "Out", R34 and §8: they and the prefix landed. §9: what the pages do now. No rule changed |
