---
title: "The due diligence file and the register"
status: accepted
language: en
owner: ""
created: 2026-12-16
last_updated: 2026-12-28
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
  - reports.md
  - custodian-reconciliation-report.md
  - customer-statement.md
  - report-schedule-period.md
  - accounts.md
  - account-closure.md
  - customers.md
  - tenants.md
  - identity-auth.md
  - demo-tenant-seed.md
  - rich-demo-seed.md
  - rich-seed-outside-development.md
  - bff-adviser-portal.md
  - bff-customer-portal.md
  - ../adviser-portal/adviser-portal-reports.md
  - ../adviser-portal/adviser-portal-due-diligence.md
  - ../adr/0013-roles-authorization-single-user-table.md
  - ../adr/0017-background-worker.md
  - ../architecture.md
  - ../deployment.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../glossary.md
  - ../known-issues/request-log-prints-record-requests.md
  - compliance-role.md
  - due-diligence-reliance.md
  - fund-tax-statements.md
---

# The due diligence file and the register

Item **KY11** of [kyc-roadmap.md](../roadmaps/kyc-roadmap.md), step 11 of its §9, the last item of its order: "the file and the register". It writes the roadmap's **Q14** as rules, as far as a day is shown and nothing is removed, and answers the five points of the item's "Also decide".

Since KY1 the platform stores who a Customer is, how the firm knew, who decided, what a list said, when the record was looked at again and what the Customer did that did not fit. Each part is read through its own routes, a part at a time, by a person who is signed in. Nothing puts the parts of one Customer together for a person outside the firm, and nothing lists every Customer of the firm on one page. A firm must produce its records when it is asked, "within 20 working days after notice is given" or "as soon as possible" when the notice says it is urgent (the Act, section 52(2) and (3)), and must answer a report each year about how many customers it has and of what kinds (section 60). The platform also does not know when a Customer stops being one, so it cannot say until when a record must be kept.

This slice adds four things:

- **The end of a business relationship.** A TenantAdmin states the day a Customer stopped being a customer of the firm. The platform then opens no account for that Customer, and shows the day until which the records are kept.
- **The due diligence file.** One document of everything the firm holds about one Customer for due diligence, made when a TenantAdmin asks, as a PDF, or as an archive with the copies of the documents beside it. It is not stored; that it was made is.
- **The Due Diligence Register.** A twelfth catalog report, scope `Tenant`: every Customer of the firm on one line, with the state of the record, the level, the risk rating, the days of the approvals and of the reviews, and the counts that the annual report of a firm asks about.
- **Overdue for review.** A word and a number of days, which [due-diligence-review.md](due-diligence-review.md) left to this item.

New: the resource `/users/customers/{customerId}/relationship-ends` (three routes); `POST /users/customers/{customerId}/due-diligence/file` and `GET …/due-diligence/file/exports`; one permission, `due-diligence.file`, held by the TenantAdmin; one problem code, `business_relationship_ended`; `recordKeeping` on the Tenant; `relationship` on the Customer item; the catalog report `due-diligence-register`; one host setting, `DueDiligence:Documents:MaxArchiveBytes`; a form on `/reports` of the Adviser Portal; one script; five glossary terms. No domain event, outbox event, port, job or queue. No change to a due diligence record, to its evidence, to a screening, to a review reason or to an alert. No simulator change.

**Status is `accepted` (2026-12-16), landed 2026-12-17.** It is a build contract. Where the code and its tests are: §14. The twenty-four points of §11 were confirmed as recommended on 2026-12-16. The docs listed in §13 were changed with the acceptance, and the rows marked "with the code" when it landed. What building it found is in §11, "Found while building".

Nothing in this spec claims that a firm which hands over a file made here has produced the records the law asks for, that a count of the register is an answer of the firm's annual report, or that a record may be destroyed on the day the platform shows (roadmap P9). §11 names what was read for it.

---

## 1. Summary

| | Today | After this slice |
| --- | --- | --- |
| The records of one Customer for a person outside the firm | Nine sets of routes, read by a person who is signed in | The **due diligence file**: one PDF of all of it, made when it is asked for (R14 to R31) |
| The copies of the documents | Opened one at a time, each read recorded | With the file, in one archive, each still recorded as a read (R16) |
| Who made a file, and for whom | — | A record of each file made, with the reason the person gave (R17) |
| A list of every Customer with the state of the record | The Customers list, which carries no level, no rating and no date of a review | The **Due Diligence Register**, a PDF for a TenantAdmin (R32 to R48) |
| The numbers the annual report asks about | Counted by hand | Counts of what the platform holds, each beside the question it helps with (R39, R40, R46) |
| A record that has been due for review for long | "Due", since a time | **Overdue for review**, after a number of days the Tenant sets (R13) |
| When a Customer stops being one | Not held. A Disabled Customer is the nearest fact | The **end of the business relationship**: a day that a TenantAdmin states (R4 to R6) |
| An account for a Customer who has left | Opened like any other | Refused until the end is withdrawn (R7) |
| Until when a record must be kept | Not shown | The **keep-until day**, on the Customer item, in the file and in the register (R9) |
| What is removed after that day | Nothing | Nothing. The removal is KY16 (R56) |
| Who reads a file and a register | — | A TenantAdmin. An Adviser and a Customer read neither (R1, R54) |

The rule that distinguishes this slice: it prints and counts what the other items store, and decides nothing. A file and a register hold no figure, date or word that a route of an earlier spec does not give, but two that this spec defines: whether a record is overdue, and the keep-until day. The one thing this slice lets a person state is that a Customer has left.

### 1.1 Worked example

The firm of [account-monitoring.md](account-monitoring.md) §1.1: two TenantAdmins, Taylor and Riley, and Adviser A. Its `recordKeeping` is the starting value of R11: 5 years, 30 days. Every person, amount and reference is invented.

**A notice.** On Thursday 3 June 2027 the firm's supervisor asks, in writing, for the records the firm holds of Casey Ngata. Taylor sends `POST /users/customers/<Casey's id>/due-diligence/file`:

```json
{ "copies": true, "reason": "Notice of the supervisor of 3 June 2027." }
```

→ 200 `application/zip`, the file name `due-diligence-file-<Casey's id>-20270603.zip`. The archive holds:

```text
due-diligence-file.pdf
copies/01-Passport-e4a2….jpg
copies/02-SaleAgreement-91c7….pdf
```

The PDF has nine sections. Its first page says who Casey is to the firm today: an individual, approved on 22 March 2027 at the level `Enhanced` with the rating `Medium`, last reviewed on that day, next review on 22 March 2028, not due, not restricted, screened with no hit. Section 2 prints both submissions as they were decided: the first, approved on 16 December 2026 with the rating `Low`, and the second, with the expected deposits of 200,000 NZD and the circumstance `UnusualTransactions`. Section 3 prints the passport with its number as `****4321`, the two copies with their SHA-256, and each verification with the name and the day it kept. Section 7 prints the four alerts of January and March with what each rule found and how Taylor closed them. No page says that the firm formed a suspicion or reported one (R19).

The platform wrote one row that says Taylor made a file with copies on 3 June for that reason, and two recorded reads of a copy (R16, R17). Nothing else changed, and no file is kept on the platform.

**The year.** A schedule of the register runs on 1 July 2027 at 02:00 UTC. Its PDF counts the year from 1 July 2026 to 30 June 2027 (R39):

| Line of section 2 | Count |
| --- | --- |
| Customers in the year | 27 |
| … with a due diligence record approved on or before 30 June 2027 | 21 |
| … with no such record, and an account opened on or before that day | 4 |
| … with neither | 2 |
| Politically exposed person: a match or the circumstance on the record | 1 |
| A trust, or a vehicle for holding personal assets | 3 |
| Address outside New Zealand | 2 |

Under the table stands: "These are counts of what the platform holds. The answers of the annual report are the firm's." The four Customers with an account and no approved record are the Customers from before the gate (due-diligence-decision R29); the firm decides what they are to it.

**A Customer leaves.** Jordan Lee asks to close. The last account completes its closure on 14 August 2027 ([account-closure.md](account-closure.md)). On 16 August Riley sends `POST /users/customers/<Jordan's id>/relationship-ends`:

```json
{ "endedOn": "2027-08-14", "note": "The customer asked to close. The last account was closed and paid out on 14 August." }
```

→ 201 `{ "id": "…" }`. Jordan's Customer item now carries `"relationship": { "endedOn": "2027-08-14", "keepUntil": "2032-08-14" }`. The next register prints "Ended 2027-08-14. Keep until 2032-08-14" on Jordan's line. `POST /accounts` for Jordan answers 400 `business_relationship_ended` until a TenantAdmin withdraws the end. On 15 August 2032 the register begins to count Jordan under "Kept past the keep-until day", and nothing is removed.

What the example shows:

- **A file is made, not kept.** The firm has it in seconds, and the platform keeps who made it and why.
- **A file is whole.** It has the rating, the hits and the alerts, so it is for the firm, its auditor and its supervisor, and never for the Customer.
- **The register counts; the firm answers.** Each count says what was counted.
- **The end is a person's statement.** The platform does not work it out from a closure or from a status.
- **The day is shown, and nothing follows from it yet.**

---

## 2. Scope

**In**

- Domain: `BusinessRelationshipEnd`, `DueDiligenceFileExport`, the record keeping settings of a `Tenant`, the two functions of R9 and R13.
- Application: the commands and queries of §7 for the end of a relationship (`src/Application/Users/RelationshipEnds/`); the check that `CreateAccount` and `ReopenAccount` call; the reader, the content, the PDF and the archive of the file (`src/Application/DueDiligence/File/`); the request side, the reader, the content, the PDF and the generator of the register (`src/Application/Reports/DueDiligenceRegister/`); the tenant writes and reads.
- Infrastructure: the mappings; the demo seed and `TestSeed` grant the report; the rich seed (§9.1).
- Database: one script.
- HTTP: the routes of §8.
- Adviser Portal: the form, the schedule form and the rows of the register on `/reports`.
- Tests: §10, with the cross-tenant 404 on every route that takes an id.

**Out**

- A page for the file and for the end of a relationship. The tab Due diligence gets a button for the file, the list of files made and the end of the relationship from a portal spec of its own, with the pages of KY5 to KY10 (§9).
- Removing anything: a copy, a particular, a record, a report execution. The end of retention is KY16 (R56).
- A file for the Customer: what a person may ask to read about themselves under the Privacy Act is the firm's to answer, and a whole file is not it (R19, R54).
- A file of some parts only, for example what another firm may rely on (the Act, section 33; KY14). KY14 has its spec: the reliance file, a document of its own ([due-diligence-reliance.md](due-diligence-reliance.md) R23 to R29; accepted and landed 2026-12-17).
- A file that is stored, a file made by a schedule, and files of many Customers in one request (point 2).
- A suspicion record in any document, and a count of them (account-monitoring R39).
- The Transactions of a Customer. A transaction record is the ledger, which the Customer Transactions Report and the Customer Statement print ([reports.md](reports.md) §9.1, §9.2e).
- The tax profile beyond the tax residency, and the nominated bank accounts. They are not due diligence records, as the glossary says.
- The recorded reads of a document in the file (due-diligence-evidence R33). They say who opened what, not who the Customer is.
- A route or a page that gives the register as data, a file of rows beside the PDF, and a filter of the register (point 14).
- The register of a past day. The lines are of the moment it is made; only the counts of R40 take a year (point 15).
- The answers of the annual report: the firm's products and services, its transactions, its channels of onboarding, and every question of its Parts 1, 2, 4 and 5. The register counts customers (R40).
- A count by the channel a Customer was taken on through. The platform holds the method of a verification, not how a Customer came to the firm (§11).
- The level, the rating or the kind of holder on the Customer item and list, and a filter by them (due-diligence-enhanced point 19; due-diligence-entities "Still open"). The register prints them.
- `overdue` on the staff read of the record, on the reads of a review and on the Customer item, with a filter (point 9).
- A change of the review check, of the repeated screening or of the monitoring check for a Customer whose relationship has ended. Each leaves out what it leaves out today (R8).
- The end of a relationship worked out by the platform, from a closure or from a Disabled Customer (point 5), and a statement made by the platform when the last account closes ([reports-roadmap.md](../roadmaps/reports-roadmap.md) F2).
- Settings written by a TenantAdmin, and a compliance role that holds `due-diligence.file`: KY15. The role has its spec, [compliance-role.md](compliance-role.md) (accepted 2026-12-17, landed 2026-12-17): it holds `due-diligence.file`, and the settings stay with the SystemAdmin.
- A notice to anyone.

---

## 3. Stories

1. As a TenantAdmin I make the file of one Customer and hand it to my auditor or my supervisor on the day I am asked.
2. As a TenantAdmin I make it with the copies of the documents, in one archive.
3. As a reader of a file I see what was approved, by whom, on what evidence and with which rating, as it was on the day, and what was changed later.
4. As a reader of a file I see each screening and each decision on a hit, each review and each alert, with who decided and why.
5. As the firm I read who made a file of a Customer, when and for whom.
6. As the firm I know that no file of a Customer is left on the platform, and that no file holds a suspicion record or a full document number.
7. As a TenantAdmin I print the register of my firm: every Customer with the state of the record, the level, the rating and the days of the last approval and of the next review.
8. As a TenantAdmin I see which records are due for review and which are overdue.
9. As a TenantAdmin I schedule the register for 1 July, and I find the counts of the year that ended on 30 June beside the questions of the annual report.
10. As a TenantAdmin I state the day a Customer stopped being a customer, with a note, and I withdraw it when it was wrong or the Customer comes back.
11. As the firm I am refused an account for a Customer who has left, until a TenantAdmin withdraws the end.
12. As a TenantAdmin I read, on the Customer, in the file and in the register, the day until which the records of a Customer who has left are kept.
13. As a TenantAdmin I see in the register how many records are kept past that day.
14. As a SystemAdmin I set for a firm how many years it keeps records after a relationship ends, and after how many days a record that is due is overdue.
15. As an Adviser I read that a Customer of mine has left and until when the records are kept, and I can make no file and read no register.
16. As a Customer I read nothing of this slice.
17. As the author of the removal (KY16) I find the day a relationship ended, the keep-until day, and every place that holds a copy of what a file or a register printed.

---

## 4. Rules

### 4.1 Access

| ID | Rule |
| --- | --- |
| R1 | **Access.** One new permission, `due-diligence.file`, held by the TenantAdmin only: `POST /users/customers/{customerId}/due-diligence/file` and `GET …/due-diligence/file/exports`. The three routes of `/users/customers/{customerId}/relationship-ends` take `customers.manage`, which only the TenantAdmin holds. The register is a report of scope `Tenant`: `reports.tenant.create` and `reports.tenant.read` (R33). The settings are written with the Tenant (`tenants.manage`). Missing or dead Bearer → 401, never 302. A SystemAdmin and a Customer → 403 on every route of this spec but the tenant routes. An Adviser → 403 on the two file routes, on the three routes of an end, and on a request, a schedule and an execution of the register, also for their own Customer. A disabled current Tenant → 403 (identity-auth §4.5). Every id in a path or a body is a PublicId. A Customer of another Tenant, an unknown id, an id that is not a Customer and an end of another Customer → 404, not 403. `due-diligence.file` is one of the eight compliance permissions: a ComplianceOfficer holds it, and a TenantAdmin holds it unless the Tenant reserves compliance. The read of the ends also takes `due-diligence.manage`; the two writes of an end stay with `customers.manage`. The register takes `due-diligence.register` (R33) ([compliance-role.md](compliance-role.md) R8, R10, R13, R15; accepted 2026-12-17, landed 2026-12-17). |
| R2 | **Who does what.** A TenantAdmin states and withdraws the end of a relationship, makes a file, reads who made one, and asks for, schedules and downloads the register. A SystemAdmin writes the settings of a Tenant and reads no file and no register. An Adviser reads `relationship` on the Customer item (R10) and nothing else of this spec. A Customer writes nothing and reads nothing (R54). The `worker` generates the register; it makes no file. This is the item's "who may make it". A ComplianceOfficer makes a file, reads who made one, reads the ends of a relationship and asks for, schedules and downloads the register; a TenantAdmin states and withdraws an end in every Tenant ([compliance-role.md](compliance-role.md) R9, R10, R13; accepted 2026-12-17, landed 2026-12-17). |
| R3 | **A Disabled Customer, and a Customer with no record.** A file is made for every Customer of the Tenant, whatever the Customer's status and whatever the record holds. For a Customer with no due diligence record the file says so and prints what there is: restrictions, alerts, the ends of the relationship and the files made before. The register lists every Customer (R36). The end of a relationship is stated for an Active or a Disabled Customer alike; it reads no `UserStatus` and changes none. |

### 4.2 The end of a business relationship

| ID | Rule |
| --- | --- |
| R4 | **End of the business relationship.** The statement of a TenantAdmin that a Customer stopped being a customer of the firm on a day. It belongs to a Customer, not to a due diligence record: a Customer from before the gate has accounts and no record, and leaves all the same. It has a day, `endedOn`; a note; who stated it, with the name as it is then, and when; and, when it was withdrawn, who withdrew it, when and why. An end that is not withdrawn is **in force**, and a Customer has at most one in force. An end is never deleted, and nothing of it changes but its withdrawal. The platform states no end by itself: it does not know why accounts were closed, and a Customer with no account may still be advised by the firm (point 5). |
| R5 | **State it.** `POST /users/customers/{customerId}/relationship-ends` with `{ "endedOn", "note" }` → 201 `{ "id" }`. `endedOn` is required: a day as `yyyy-MM-dd`, from the UTC day the Customer was created to the day after the current UTC day, else 400 `errors.EndedOn`, `EndedOn must be a day from the day the customer was created to the day after the current day.` `note` is required: trimmed, 1 to 1,000 characters, else 400 `errors.Note`: how the relationship ended, in the firm's words. Then, in this order: the Customer is one of the caller's Tenant, else 404; the Customer has no end in force, else 400 `errors.Status`, `The end of the business relationship is already recorded.`; no Account of the Customer is `Open`, Custodial or External, else 400 `errors.Accounts`, `The customer has an open account. Close every account before the end of the business relationship is recorded.` A body with any field this rule does not name → 400. The platform does not compare `endedOn` with the day an account was closed: it keeps no such day (§11, "Found while writing"). |
| R6 | **Withdraw it.** `POST /users/customers/{customerId}/relationship-ends/{id}/withdraw` with `{ "note" }` → 204, while the end is in force; else 400 `errors.Status`, `The end of the business relationship is already withdrawn.` `note` is required: trimmed, 1 to 1,000 characters, else 400 `errors.Note`. The end keeps who withdrew it, with the name as it is then, when and the note. It is the way to correct a wrong day (withdraw, then state again) and the way a Customer comes back. A withdrawn end counts for nothing: the Customer has no keep-until day, and an account opens under the rules of today. One person states and one withdraws, who may be the same; the four-eyes rule does not apply, because neither lets money move. |
| R7 | **What it refuses.** While a Customer has an end in force, `POST /accounts` for that Customer and `POST /accounts/{id}/reopen` of an Account of that Customer answer 400 `business_relationship_ended`, title `The business relationship has ended`, detail `An account can be opened once the end of the business relationship is withdrawn.` No account is written. It holds for both custody modes and for every caller that can create an account: a TenantAdmin, an Adviser, and a SystemAdmin with `tenantId`. It runs in the handler after the checks of tenant-custody-modes R8 and the client money account check, and before the restriction and the gate (due-diligence-decision R26); on a reopen it runs after the Disabled-Customer check (accounts R6) and before those two. So a Customer with an end in force has no open account: R5 asks for it when the end is stated, and this rule keeps it. A reopen of an Account that is already `Open` answers 204 as today (accounts R12); R5 makes sure there is none. |
| R8 | **What it does not change.** Nothing else reads an end. The Customer signs in and reads their reports as before: an end is not `UserStatus`, and it disables nobody. No restriction is set or lifted. A receipt that names the deposit reference of a closed account waits in suspense as today. The due diligence record stays as it is and takes writes, submissions and decisions as before. The review check and the repeated screening go on for a Customer who is not Disabled, and leave a Disabled one out, as their specs say (due-diligence-review R20; due-diligence-screening R13); the monitoring check finds no new fact, since no account is open. A firm that wants those checks to stop disables the Customer, which it can do once every account is closed (customers R11). |
| R9 | **The keep-until day.** For a Customer with an end in force: `endedOn` plus `retentionYears` of the Tenant (R11), in calendar years; a 29 February becomes 28 February. The reads return it as `keepUntil`, worked out at the read with the setting of that moment and not stored. It is the last day of the time for which the firm keeps the records the platform holds about that Customer for due diligence: the record with its submissions and parties, the evidence with its copies, the decisions, the screenings and the hits, the review reasons and the no-update decisions, the identity checks, the restrictions, the alerts and the suspicion records. It is not a day on which anything happens. The platform removes nothing on it or after it (R56), and no read says that a record "must be destroyed": whether a firm has a lawful reason to keep a record longer is the firm's to decide (the Act, section 54(2) and (3)). The Transactions of a Customer have a time of their own, counted from each transaction (section 49(3)), and are not under this day. A Customer with no end in force has no keep-until day. |
| R10 | **Where it is read.** The item of `GET /users/customers/{id}` and every item of `GET /users/customers` gain `relationship`: `null`, or `{ "endedOn", "keepUntil" }` for a Customer with an end in force, for every caller who reads the Customer, an Adviser among them. The note, who stated or withdrew an end and the ends that were withdrawn are read with `customers.manage` only: `GET /users/customers/{customerId}/relationship-ends` → the ends of the Customer in the list envelope, the newest first, each `{ id, endedOn, note, recordedBy, recordedAt, withdrawn }`, where `withdrawn` is `null` or `{ by, at, note }`. A note may say why the firm ended a relationship, which is what the firm thinks of the Customer (roadmap P8); so it is read as the reason of a restriction is (due-diligence-decision R38). The list of Customers takes no filter by it in this slice. `GET /users/me/due-diligence` and every other read a Customer can call do not change. The list of the ends is also read with `due-diligence.manage`, by a ComplianceOfficer ([compliance-role.md](compliance-role.md) R10; accepted 2026-12-17, landed 2026-12-17). |

### 4.3 The record keeping settings, and "overdue"

| ID | Rule |
| --- | --- |
| R11 | **The record keeping settings of a Tenant.** Every Tenant has `recordKeeping`: `{ "retentionYears", "reviewOverdueDays" }`. `retentionYears` is a whole number from 5 to 50: the years after the end of a business relationship for which the firm keeps its records (R9). `reviewOverdueDays` is a whole number from 1 to 365: the days after which a record that is due for review is overdue (R13). A SystemAdmin writes it with the Tenant (`tenants.manage`), as the review settings are written (tenants R27): `recordKeeping` is optional on `POST /tenants` (omitted or `null`: the starting value) and on `PUT /tenants/{id}` (omitted or `null`: unchanged; present: the object replaces the setting, and both members must be in it). A wrong shape → 400 `errors.RecordKeeping`, `RecordKeeping must give retentionYears from 5 to 50 and reviewOverdueDays from 1 to 365.` The starting value is 5 and 30. The script gives it to every Tenant that exists. The item of a Tenant carries `recordKeeping` on every read of it, for every caller who reads the item: neither number says anything about a Customer. |
| R12 | **A floor from the Act, and two starting values.** The Act asks that the records of identity and of a business relationship are kept for "a period of at least 5 years after the end of that business relationship" (section 50(3)(a); regulation 15N(2)), so the platform takes no number below 5. Above it the number is the firm's: another enactment or its own business may ask for longer (section 54(3)). The Act names no number of days for a review (section 31), so 30 is where a firm starts and no rule of law (roadmap P10). A change of either number changes what the next read works out, for every Customer, and writes nothing. |
| R13 | **Overdue for review.** A due diligence record is **overdue for review** when it is due for review (due-diligence-review R7) and the UTC day of `dueSince` plus `reviewOverdueDays` is before the current UTC day. `dueDays` is the number of days from the UTC day of `dueSince` to the current UTC day. Both are worked out at the read and not stored. Being overdue stops nothing and starts nothing, as being due does (due-diligence-review R8): no flow reads it, the record stays `Approved`, and a person decides what follows. In this slice the file and the register print it, and no route returns it (point 9). It is counted from the oldest open reason, whoever may read that reason. |

### 4.4 The file

| ID | Rule |
| --- | --- |
| R14 | **Due diligence file.** One document of what the firm holds about one Customer for due diligence at the moment it is made: every submission with its content and its decision as they were, every party with its evidence, every screening and hit, every review reason and no-update decision, every restriction, every alert, and every end of the relationship. It is made when a person asks, in the request, on `webapi`. The platform stores no file: the bytes are in the response and nowhere else. What it stores is that a file was made (R17). This is the item's "a catalog report or a download of its own": a download (point 2). |
| R15 | **Make a file.** `POST /users/customers/{customerId}/due-diligence/file` with `{ "copies", "reason" }` → 200. `reason` is required: trimmed, 1 to 500 characters, else 400 `errors.Reason`, `Reason is required and must be at most 500 characters.`: for whom the file is made, or why, in the firm's words. `copies` is optional, a boolean, `false` when left out; another value → 400 `errors.Copies`. With `copies` `false` the answer is the PDF, `application/pdf`. With `copies` `true` it is an archive, `application/zip` (R16). Both carry `Content-Disposition: attachment` with the file name `due-diligence-file-{customer PublicId}-{yyyyMMdd}` and `.pdf` or `.zip`, `Cache-Control: no-store` and `X-Content-Type-Options: nosniff`. The name holds the id of the Customer and the UTC day, and no name of a person. A body with any field this rule does not name → 400. There is no `Idempotency-Key`: a second call makes a second file and a second record of it. |
| R16 | **The archive.** A ZIP that holds `due-diligence-file.pdf` and, under `copies/`, each copy of each document of each party of the record, a former party too, that the evidence read returns (due-diligence-evidence R31): `copies/{nn}-{type}-{copy PublicId}.{ext}`, where `nn` is the number the PDF gives the copy in section 3, from `01`, `type` is the type of its document, and `ext` is `jpg`, `png` or `pdf` by its content type. A name holds no name of a person and no document number. Each copy is read from the document store and checked against its stored hash, as a download is (due-diligence-evidence R20); a copy whose bytes are missing or do not match is left out, and the PDF says "Not in this archive: the stored copy could not be read" on its line. For each copy that is put in, the platform writes one recorded read of the kind `Copy` by the caller (due-diligence-evidence R34), so the reads of a document stay complete. The copies of one archive add up to at most `DueDiligence:Documents:MaxArchiveBytes` of the host, by their stored sizes: default 209,715,200 (200 MiB), from 1,048,576 to 1,073,741,824, and a value outside that stops `webapi` at start-up. Above it → 400 `errors.Copies`, `The copies of this customer are larger than this host puts in one archive. Make the file without copies and open each copy on its own.`, and nothing is recorded. An archive is made on a host with the upload off: such a host has no copy to put in, or the copies of the time before (due-diligence-evidence R18). |
| R17 | **The record of a file made.** Each file writes one row: the Customer; who made it, with the name as it is then; when; the reason; whether it had copies, how many were put in and how many were left out. The row and the recorded reads of R16 are committed before the first byte of the response is sent; when they cannot be written, nothing is returned. The row is never changed or deleted. `GET /users/customers/{customerId}/due-diligence/file/exports` → the rows of the Customer in the list envelope, the newest first, each `{ id, madeBy, madeAt, reason, copies, copiesIncluded, copiesMissing }`. A file that was recorded and then not received (a connection that broke) stays recorded: the row says that the platform produced it. Each row also has `form`, `Whole` or `Reliance`; a row of a reliance file has the reliance arrangement, with the firm name as it was at the write, and `requestedOn`, and a row from before reads `Whole`. The list returns the rows of both forms ([due-diligence-reliance.md](due-diligence-reliance.md) R28; accepted and landed 2026-12-17). |
| R18 | **A file is whole.** A file holds every part of R22 to R31 for every caller who may make one, and has no shorter form. It prints what the routes of the earlier specs return to a caller who holds `due-diligence.approve`, `due-diligence.screen`, `customers.restrict` and `monitoring-alerts.manage`: the rating and its reason, the notes of approvals and of no-update decisions, the day of the next review, the hits and their actions, the reasons of restrictions and the alerts. So `due-diligence.file` reads through those four, and it is given only to a role that holds them: a test of the role table asserts it. Every TenantAdmin holds all five today. A firm that wants fewer readers of a file needs the role of KY15. The five are among the eight compliance permissions, which every role holds all together or not at all, under either value of `compliance.reserved`; the test of the role table asserts that, and this rule with it. The role of KY15 is the ComplianceOfficer ([compliance-role.md](compliance-role.md) R8; accepted 2026-12-17, landed 2026-12-17). The reliance file is a document of its own, with a route of its own, and no shorter form of this one: a due diligence file is still whole ([due-diligence-reliance.md](due-diligence-reliance.md) R23; accepted and landed 2026-12-17). |
| R19 | **What is never in a file.** A suspicion record, a count of them and `suspicionRecords` of an alert: a suspicion record is in no document the platform makes (account-monitoring R39), and a file leaves the firm's small circle. A full document number: every number is masked as every read but one masks it (due-diligence-evidence R10), so making a file is no recorded read of a number. The name of another Customer: where a document has the same number as one of another Customer, the file says that it has, and not whose (due-diligence-evidence R30). A fact key, an internal id, a storage key and a row version. The Transactions, the nominated bank accounts, the tax profile beyond the tax residency, and the recorded reads of a document (§2). An IRD number, masked or in full ([fund-tax-statements.md](fund-tax-statements.md) R6; accepted 2026-12-28, landed 2026-12-28). |
| R20 | **What is read.** The file is built from the items the routes of the earlier specs give, through the same readers, each read once in one request and without paging: the Customer item; the staff read of the record and every submission (due-diligence-records R20; due-diligence-decision R39, R41); the evidence read (due-diligence-evidence R31; due-diligence-identity-checks R32); the screenings and the hits (due-diligence-screening R42, R43); the review read, every reason and every no-update decision (due-diligence-review R35 to R37); the restrictions (due-diligence-decision R38); the alerts of the Customer (account-monitoring R34); the ends of the relationship (R10); the files made before (R17); the tax residency of the tax profile (interest-run R2); the firm details and the name of the Tenant. The builder adds nothing up and compares nothing. It works out two things, by the functions of R9 and R13: the keep-until day and whether the record is overdue. Every other word, day and name on the page is a field of one of those items. A file is made whatever the state of the record. |
| R21 | **Times, names and words.** An instant is printed in UTC as `yyyy-MM-dd HH:mm UTC` and a day as `yyyy-MM-dd`. A person is printed by the name the item kept (a submission, a decision, a verification, an action on a hit, a closing) or, where an item keeps none, by the name the person has when the file is made, as the read gives it. An enum is printed by its name as the API returns it (`Approved`, `NotAMatchProposed`, `PayerName`): a reader of a file sets it beside the firm's programme, and the names are the stable ones. A text a person wrote is printed in full. A value that is `null` is printed as "Not provided". An amount has the decimal places of its currency. |

### 4.5 What the file prints

The PDF is built in code with QuestPDF, A4 portrait with margins of 36 points, with the fonts of every report ([reports.md](reports.md) §9.3). It has a header, nine numbered sections in the order below, and a footer on every page with the name of the firm, "Due diligence file, customer {customer PublicId}, made {time}" and "Page {n} of {m}". A section with nothing to print has "None." under its heading. The words of each label and sentence are those of this section.

| ID | Rule |
| --- | --- |
| R22 | **Header.** "Due diligence file"; the firm details of the Tenant, as a document that speaks for the firm prints them (customer-statement R31, R32), or "Tenant: {name}" when none is set; "Customer: {name}", the name of the Customer item; "Customer id: {PublicId}"; "Made: {time} by {name}"; "Made for: {reason}"; "With copies: {n} in this archive, {m} left out", or "Without copies"; and the two sentences "This file holds what the firm has decided and noted about the customer. It is not for the customer." and "Times are UTC. Document numbers are masked." |
| R23 | **Section 1, "Summary".** The lines of what holds today, each a field of a read: "Kind of holder"; "Legal name", from the Customer party of the reference submission of R38; "Login" (`Active`, `Disabled` or `PendingActivation`); "Adviser"; "Record" (`status`, `change`, `since`); "Approved" (the number of the approved submission, the day, the level, the rating as "{name} ({band})"), or "Never approved"; "First approved" (the day of the first approved submission); "Last reviewed"; "Next review" (the day, or "None set"); "Review" ("Not due", "Due since {day}" or "Overdue, due since {day}, {dueDays} days"); "Screening" (`state`, `screened`, the number of hits to decide, the kinds of the matches); "Indicators"; "Link open" (yes for a party whose `linkOpen` is `true`); "Restricted" (yes with the day it was set, or no); "Tax residency"; "Business relationship" ("Not ended", or "Ended {endedOn}. Keep until {keepUntil}"). For a Customer with no record the lines of the record read "No due diligence record". |
| R24 | **Section 2, "Submissions".** Every submission of the record, the oldest first, each under "Submission {number}, {status}". Its lines: who submitted it and when; a return, with its note; the decision: the outcome, who, when, the Adviser of that day, the level, the rating with its reason, the note, the indicators the decision kept and whether the record was screened then; a discard. Then its content as the submission holds it (due-diligence-decision R20; due-diligence-entities R34): each party with its kind, its role, its particulars, and for a related party its positions, its beneficial ownership, whether it acts on behalf and on what authority, whether it holds the login, and its note; the relationship, with the source of wealth; the enhanced part, with its circumstances, its reason, what the firm examines and the text of `riskMitigated`. Then the verifications it rests on, each by the number section 3 gives it, and the review reasons it answers, each by the number section 5 gives it. For the current submission the section also prints `missing` and each party's `unverified`. A discarded submission prints its lines and "Discarded. Its content was cleared." |
| R25 | **Section 3, "Parties and evidence".** Every party of the record, the Customer party first, then the related parties of the current submission, then the former parties, each under its name, its kind and "Former party" where it is one. For each: its **documents**, each with the type, the group, the description, the issuing country, the masked number, the issue and the expiry day with "(expired)" by `expired`, the certification, who recorded it and when, whether a verification rests on it, "The same number is recorded for another customer of the firm" when `sameNumber` names one or says `elsewhere`, and its copies, each numbered from `01` through the file, with the content type, the size, the SHA-256, who uploaded it and when, and in an archive its name there or the sentence of R16; its **verifications**, each numbered "V1", "V2" through the file, with the method, what it verifies, every value it kept, whether that still matches the particulars, the documents and the identity checks it rests on, the day, the source and its reference, the note, who verified and when, a withdrawal with its reason, and the link with its mechanism, its note and its completion, the receipt among it; and its **identity checks**, each with the status, what was checked, the document it named, the consent, the connection and its country, who asked and when, the attempts and the last failure, the answer with its time and its reference, each result by source, and a cancellation. A removed document and a removed copy are not printed, as the read does not return them. For a verification by reliance the section also prints the firm name it kept, the basis of the arrangement, whether the arrangement has ended and on which day, and the verification records: the state, the days, who recorded the request and the receipt, the note, and which documents came with them ([due-diligence-reliance.md](due-diligence-reliance.md) R30; accepted and landed 2026-12-17). |
| R26 | **Section 4, "Screening".** The provider of the Tenant and its two settings, as `GET …/screening` gives them, and whether the record is screened. Then every screening of the record, the oldest first: the party, the kind, the status, the trigger, the name and the date of birth it screened and the submission they came from, the connection, when it was asked for and answered, the reference, "The provider had more hits than it returned" by `moreHits`, for an own search who searched, what and on which day, and each result as the answer carried it. Then every hit, the one seen first at the top: the party, the kind, the source, its content, the status, when it was first and last seen, whether it was in the latest answer, the restriction it set, and each action with who, when and the note. |
| R27 | **Section 5, "Review".** The lines of `GET …/review`: the approved submission, whether the record is due and since when, whether it is overdue, when it was last reviewed, the next review, and when the platform last checked it. Then every review reason, the oldest first, numbered "R1", "R2": the kind, the detail of its kind in words, when it was raised, by whom and the note for one a person raised, the submission it was raised against, the submission that answers it, and how it was closed, by whom and when. Then every no-update decision: who, when, the approved submission of that moment, the reasons it closed and the note. Then the expired documents, as the read lists them, under "Expired documents. An expired document is information and raises no reason." |
| R28 | **Section 6, "Restrictions and the business relationship".** Every restriction, the newest first: the reason, who set it and when, and who lifted it, when and the note. Then every end of the relationship, the newest first: the day, the note, who stated it and when, and the withdrawal. Then "Keep until: {keepUntil}", with the sentence of R31 (f), or "The business relationship has not been recorded as ended." |
| R29 | **Section 7, "Account monitoring".** Every alert of the Customer, the oldest first: the rule, when it was raised, by whom and the note for an alert by hand, the kind and the id of its subject, the Account, the band, the detail as it was found, and the closing: the outcome, who, when and the note. Then the sentence "An alert says that two things the platform holds differ, or that a person wrote a note. It is not a finding about the customer." No line of this section, and none of the file, names a suspicion record (R19). |
| R30 | **Section 8, "Files made before".** The rows of R17 for this Customer, without the one this file wrote, the newest first: when, by whom, the reason, and whether it had copies. Each row is printed with its form and, for a reliance file, with the firm it was made for and the day that firm asked ([due-diligence-reliance.md](due-diligence-reliance.md) R30; accepted and landed 2026-12-17). |
| R31 | **Section 9, "What to know about this file".** Always, in this order. (a) "This file prints what the platform held about this customer on {time}. It was made for {reason}. The platform keeps no copy of it." (b) "A submission that was decided is printed as it was on the day of the decision. Parties and evidence are printed as they are today." (c) "A verification is the statement of the person who made it. The platform judged no document and compared no name." (d) "A hit is a possible match that a list returned. A match is the decision of a person of the firm, and a decision that a hit is not a match was confirmed by a second person." (e) "Not in this file: the transactions of the customer, which the Customer Transactions Report and the Customer Statement print; the customer's bank accounts and tax details; and the copies of the documents, unless this file is in an archive." (f) "Keep until is the day through which the firm keeps these records under its own setting, counted from the day it recorded that the relationship ended. The platform removes nothing on that day." It is left out when the relationship has not ended. (g) "This file is the firm's own record. It does not say that the firm has met a requirement of the law, and the platform does not check it against one." |

Sources for the sentences: due-diligence-decision R20 for (b); due-diligence-evidence R23 and due-diligence-identity-checks R23 for (c); due-diligence-screening R24 to R32 for (d); R9 for (f); roadmap P9 for (g). No sentence is a quotation.

### 4.6 The register

| ID | Rule |
| --- | --- |
| R32 | **Catalog row.** Report `due-diligence-register` (PublicId `4c9e7b15-2a6d-4f83-b1c7-8e3f0d5a2acc`), name "Due Diligence Register", function "Every customer of the firm with the state of the due diligence record, the level, the risk rating, the days of the approvals and the reviews, and counts of customers for a year.", scope `Tenant`, allowed triggers `["manual","scheduled"]`, active. The script of §6 inserts it when no row has the code. A SystemAdmin grants it per Tenant like any report (reports R3); a new Tenant is not granted it. |
| R33 | **Access.** No new permission. As every report of scope `Tenant` (reports R6): `reports.tenant.create` to request and to schedule, `reports.tenant.read` to list and download, which only a TenantAdmin holds; an Adviser and a Customer → 403 on a request, a schedule and an execution of it; a SystemAdmin → 403; a report that is not granted or not active → 404. An execution is seen by every TenantAdmin of the Tenant. The register prints the rating of every Customer and whether a match stands, which the routes give only with `due-diligence.approve` and `due-diligence.screen`: the report does not ask for them, because a TenantAdmin holds all, and no other role holds any (R18; point 13). Changed by the compliance role: a request, a schedule, a list, a read and a download of this report take `due-diligence.register`, one of the compliance permissions, in the place of `reports.tenant.create` and `reports.tenant.read`, and an execution and a schedule of it are seen by the holders of that permission in the Tenant and by no other caller. So a ComplianceOfficer reads the register and no other Tenant-scoped report, and a TenantAdmin of a Tenant that reserves compliance does not read it ([compliance-role.md](compliance-role.md) R13; accepted 2026-12-17, landed 2026-12-17). |
| R34 | **Parameters of a request.** `{ "to": "yyyy-MM-dd" }`, optional: the last day of the counting year (R39). A day from 2000-01-01 to the current UTC day, else 400 `errors.to`, `to must be a day from 2000-01-01 to the current day.` A value of another type, and any other field, a `tenantId`, a `from` and a `period` too → 400 `errors.parameters`, `parameters are not valid.` The stored snapshot is `{}`, or `{ to }` when it was sent. No `asOf`: the register is of the moment the PDF is made, which its header prints. |
| R35 | **The schedule.** A schedule takes `{}`. `to` on a schedule → 400 `errors.to`, `A schedule counts the year that ends on the day before each run and takes no to.` Its `cron` is any expression the schedule routes take (reports §8.1); the report has no schedule period, since its lines are of now (report-schedule-period R16). When the recurring job fires, the schedule side gives the job the snapshot `{}`. The policy of the scope is the whole scope check of an edit and of a disable. So a schedule on 1 July counts the year from 1 July to 30 June, which is the period the supervisor's annual report covers today (§11). |
| R36 | **Who is on the register.** Every person of the Tenant with the role Customer, one line each: Active, Disabled or pending, with a record or with none, with an end of the relationship or without. Nobody is left off by a status: a firm keeps the records of a Customer who has left, and the register is where it reads until when. The lines are in the order of the Customer's name, without regard to case, then of the id. |
| R37 | **The line of a Customer.** Each field is what a read of an earlier spec gives for that Customer, as a caller who holds the permissions of R18 reads it: `customer` (`{ id, name }`), `userStatus`, `createdOn`, `adviser` (the name of the Adviser of now); `holderKind` and `legalName`, from the reference submission (R38), `null` with no record; `record` (`{ status, change, since }`, due-diligence-decision R5); `approved`, `null` or `{ submission, on, level, riskRating: { name, band }, firstOn }`, where `on` is the UTC day of the decision of the approved submission and `firstOn` that of the first approved submission of the record; `review`, `null` for a record that is not `Approved`, else `{ lastReviewedOn, nextReviewOn, due, dueSince, overdue, dueDays }` (due-diligence-review R7, R10, R29; R13); `screening` (`{ screened, hitsToDecide }`, due-diligence-screening R41); `marks` (R38); `restricted`; `openAlerts`, the number of the Customer's alerts that are `Open`; `hasAccount` and `firstAccountOn`, the UTC day the Customer's first Account was created, Custodial or External, open or closed; and `relationship`, `null` or `{ endedOn, keepUntil }` (R9). A line also has `reliance`: `null`, or `{ firms, recordsAwaited }` for a record that is `Approved` and whose approved submission rests on a verification by reliance that is in force ([due-diligence-reliance.md](due-diligence-reliance.md) R31; accepted and landed 2026-12-17). |
| R38 | **The reference submission, and the three marks.** The **reference submission** of a record is its approved submission while the record is `Approved`, and its current submission otherwise; a Customer with no record has none. The legal name of a line is that of the Customer party in it: the first, middle and family names of a person, or the legal name of an entity. Three marks are read from it, and each is what the platform holds, not what the Customer is. **`politicallyExposed`**: `true` when a party of the kind `Person` in the reference submission has a hit of the kind `PoliticallyExposedPerson` with the status `Match` (due-diligence-screening R26), or when the enhanced part of the reference submission names the circumstance `PoliticallyExposedPerson` (due-diligence-enhanced R7). A hit of a former party does not count. **`personalAssetVehicle`**: `true` when the kind of holder is `Trust`, or when the enhanced part names the circumstance `PersonalAssetVehicle` (due-diligence-entities R25). **`residence`**: `NewZealand` when the country of the address of the Customer party is `NZ`, `Overseas` with that `country` when it is another, and `NotKnown` when the party has no address or the Customer has no record. For a person the address is where the person lives; for an entity it is its registered office or, when it has none, its address (due-diligence-entities R13). The mark reads no tax residency, no citizenship, no address of a related party and no country of formation. |
| R39 | **The counting year.** `to` is the day of the snapshot, or, when it has none, the UTC day before the day the PDF is made. `from` is the day after the day one calendar year before `to`: 2026-07-01 for 2027-06-30. A Customer is **in the year** when the UTC day the Customer was created is on or before `to`, and the Customer has no end in force whose `endedOn` is before `from`. A Customer is **there at the end of the year** when they are in the year and have no end in force whose `endedOn` is on or before `to`. An end that was withdrawn counts for nothing. The year is the only thing of the register that reads the past: it reads three days the platform keeps (the creation of a Customer, of an Account, and the first approval) and the day a person stated. |
| R40 | **The counts of the year.** Over the Customers in the year: how many there are, and of them how many have `approved.firstOn` on or before `to`; how many have no such approval and `firstAccountOn` on or before `to`; and how many have neither. Then, over the same Customers, with the marks as they are when the register is made: how many have `politicallyExposed`; how many have `personalAssetVehicle`; how many have the residence `Overseas`, and for up to five countries, the ones with the most such Customers first and then by code, the country and its count. Then, over the Customers there at the end of the year, the number and the share in percent, to one decimal place, of each of five kinds: an `Individual` with the residence `NewZealand`; an `Individual` with `Overseas`; a `Company` or a `Trust` with `NewZealand`; a `Company` or a `Trust` with `Overseas`; and "Not known", a Customer with no record or with no address. Then: the Customers created on a day from `from` to `to`; the ends in force whose `endedOn` is on a day from `from` to `to`; and the alerts raised on a day from `from` to `to`, with how many of those are closed as `Explained`, closed as `Unexplained` and still `Open`. The reader gives every count and every share; the generator divides nothing. |
| R41 | **The counts of now.** Over every Customer on the register: how many there are; how many for each `record.status`, and how many with a `change` that is not `null`; the approved records by level and by band, in six cells; how many are due for review and how many of those are overdue; how many approved records have no next review day; how many Customers are restricted; how many records have a hit to decide; how many Customers have an open alert; how many have an end in force; and how many of those have a `keepUntil` before the current UTC day. The last is "Kept past the keep-until day". Two more counts: how many records have `reliance`, and how many of those have verification records that are awaited ([due-diligence-reliance.md](due-diligence-reliance.md) R31; accepted and landed 2026-12-17). |
| R42 | **What is read** (reports-roadmap P1). The generator binds the stored snapshot and reads the register once, through one reader, with the Tenant of the execution, the day `to` of R39 and the time it starts. The reader gives the lines of R37 and the counts of R40 and R41, by the functions the reads of the earlier specs use for a state, a review day and "screened", with no person's permission in the way: a report has no caller. It reads no document, no copy, no verification, no particular but the name and the country of R38, no note and no reason. The generator forms no figure and compares nothing. |
| R43 | **A read, and one stored copy** (reports-roadmap P7). Generation writes the result file and the status of its execution and nothing else. An execution is `Succeeded` whatever the register holds; a Tenant with no Customer gets a register that says so. The PDF is stored as every report is, in the report store, and is downloaded by a TenantAdmin as long as the execution is there (reports §6.3). It names every Customer of the firm with a rating, so it is one of the places the removal of KY16 has to look at (R56). |

### 4.7 What the register prints

The PDF is built in code with QuestPDF, A4 landscape with margins of 30 points, with the layout and the fonts of the Funds Under Management Report (reports §9.3). It has a header, four numbered sections in the order below, and a footer on every page with the Tenant's name, "Due Diligence Register, {time}" and "Page {n} of {m}". It has no chart. The words of each sentence and label are those of this section.

| ID | Rule |
| --- | --- |
| R44 | **Header.** The report name; "Tenant: {name}", and not the firm details: the register is the firm's own paper (customer-statement R32); "As at: {time}", the time the generator started; "Year counted: {from} to {to}"; "Record keeping: {retentionYears} years after the end of a business relationship. Overdue for review after {reviewOverdueDays} days."; and "Times are UTC. A day is a UTC day." |
| R45 | **Section 1, "The firm today".** The counts of R41, each on a line with its label: "Customers"; "No due diligence record", "In preparation", "Waiting for a decision", "Declined", "Approved", for the five values of `record.status` in that order; "Approved, with a change that is not decided"; a table of the approved records with the rows "Standard" and "Enhanced" and the columns "Low", "Medium" and "High"; "Due for review"; "Overdue for review"; "Approved with no next review day"; "Restricted"; "With a hit to decide"; "With an open alert"; "Business relationship ended"; "Kept past the keep-until day". Under the last, when it is above 0: "The platform removes nothing. Whether a record is kept longer is the firm's decision." After "Approved with no next review day" stand "Approved, resting on the due diligence of another firm" and "… with verification records awaited" ([due-diligence-reliance.md](due-diligence-reliance.md) R31; accepted and landed 2026-12-17). |
| R46 | **Section 2, "The year {from} to {to}".** A table with three columns, "Count", "What was counted" and "Helps with". Its rows are the counts of R40 in their order, each with the words of that rule for what was counted. The third column names the question of the annual report that the count is near: "7.1, customers the firm had a business relationship with during the year" beside the four counts of Customers in the year; "7.2, politically exposed persons"; "7.3, trusts and other vehicles for holding personal assets"; "7.4, non-residents"; "10.2, the countries of non-resident customers" beside the countries; "7.5, types of customers at the end of the year" beside the five kinds; "8.1, new customers" beside the Customers created in the year; and nothing beside the ends and the alerts. Under the table, always: "These are counts of what the platform holds. The answers of the annual report are the firm's." and "The year is counted from the day a customer was created to the day a relationship was recorded as ended. The marks are those of the records as they are today, not as they were at the end of the year." and "Not counted: overseas government bodies, how a customer came to the firm, and anything about transactions." |
| R47 | **Section 3, "Customers".** One row per line of R37, in the order of R36, with no limit, in ten columns. "Customer": the name; under it the legal name when it differs, without regard to case; "(disabled)" for a Disabled Customer. "Kind": the kind of holder, or empty. "Adviser". "Record": the words of section 1 for `record.status`, the day of `since`, and ", change in preparation", ", change waiting for a decision" or ", change declined" by `change`. "Level and rating": "{level}, {rating name} ({band})", or empty. "Approved": "{firstOn}", and "to {on}" after it when the two differ. "Reviewed": "{lastReviewedOn}; next {nextReviewOn}", or "; no next review day". "Review": empty, "Due since {day}", or "Overdue, due for {dueDays} days". "Marks": those that hold, separated by commas, from "PEP", "Trust or vehicle", "Overseas ({country})", "Restricted", "Hits to decide: {n}", "Not screened" for an approved record whose `screened` is `false`, and "Open alerts: {n}". "Relationship": "Ended {endedOn}. Keep until {keepUntil}", or empty. A Tenant with no Customer prints "None." in place of the table. "Marks" also takes "Reliance: {firms}", the names separated by semicolons, and "Records awaited" ([due-diligence-reliance.md](due-diligence-reliance.md) R31; accepted and landed 2026-12-17). |
| R48 | **Section 4, "What to know about this report".** Always, in this order. (a) "Each line is what the platform held about a customer at {time}. The level, the rating and the days of approval are those of the approved submission of the record." (b) "A record is due for review while it has an open review reason, and overdue when it has been due for more than {reviewOverdueDays} days. Neither stops anything on an account." (c) "PEP means that a person of the firm marked a screening hit as a match, or named the circumstance on the record. Trust or vehicle means that the customer is a trust, or that the record names the circumstance. Overseas is the country of the address the record holds for the customer. None of the three is a finding of the platform." (d) "Keep until is the day through which the firm keeps the records of a customer whose relationship it recorded as ended, under its own setting. The platform removes nothing on that day." (e) "This report names every customer of the firm. It is the firm's own record. It does not say that the firm has met a requirement of the law." A sentence follows (c): "Reliance means that a person of the firm recorded that another firm verified the customer, or a person behind the customer. The firm approved and rated the customer itself." ([due-diligence-reliance.md](due-diligence-reliance.md) R31; accepted and landed 2026-12-17). |

Sources for the sentences: due-diligence-decision R20 for (a); due-diligence-review R7, R8 and R13 for (b); R38 for (c); R9 for (d); roadmap P9 for (e). No sentence is a quotation.

### 4.8 Entry points and seeds

| ID | Rule |
| --- | --- |
| R49 | **Adviser Portal, the form.** On `/reports`, the Reports tab of a TenantAdmin lists the report with "The firm" in the column **For** (adviser-portal-reports D52). "Run" shows one control, "Count the year that ends on", a date input with no later day than today offered, which opens with the latest 30 June that is on or before today, and under it the line "{from} to {to}". Generate sends `{ reportId, parameters: { to } }`. A 400 is shown at the form with the server's message. The page contract is [adviser-portal-reports.md](../adviser-portal/adviser-portal-reports.md), a new row D132 (§13). |
| R50 | **Adviser Portal, the schedule form and the rows.** "New schedule" offers the report by the rule of today. Its form has no parameter: the frequency, the time and Active of every schedule with no schedule period (adviser-portal-reports "Cron presets"), and for this report a fourth frequency, "Yearly, on 1 July", which is selected for a new schedule and sends the cron `{minute} {hour} 1 7 *`; the time input opens at 02:00. Under it stands "Each run counts the year that ends on the day before it." It sends `parameters: {}`. In the tables of Schedules and History a row of this report shows, as its parameters, "Year to {to}" when the snapshot has `to`, and "Year to the day before the run" when it has none. The column **For** is "The firm". |
| R51 | **No other entry point.** The Customers list and the customer page get no link to the register. The file and the end of a relationship have no page in this slice (§9). An Adviser sees no Tenant-scoped report. The Customer Portal does not change. The Back Office lists the catalog row and its grant as it does for every report, with no change; its tenant form sends no `recordKeeping`, which the Back Office writes on the page of [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) (accepted and landed 2026-12-18). |
| R52 | **Grants.** `webapi --seed-demo` and `TestSeed` grant `due-diligence-register` to the demo tenant with the eleven reports they grant today (demo-tenant-seed R8): twelve grants, by the same rule, so a run on a demo tenant that has eleven adds the twelfth. Other tenants are not auto-granted. |

### 4.9 What never leaves, and what stays

| ID | Rule |
| --- | --- |
| R53 | **Two documents, and nowhere else.** The earlier specs each say that what they hold is returned by their own routes and by nothing else: no report and no export (due-diligence-records R27; due-diligence-evidence R37; due-diligence-decision R45; due-diligence-enhanced R40; due-diligence-screening R56; due-diligence-review R43; due-diligence-entities R46; due-diligence-identity-checks R45; account-monitoring R38, R39). This spec adds two places and no third. The file prints all of it but what R19 names, for a holder of `due-diligence.file`. The register prints, for each Customer, the fields of R37 and nothing else of a record. No domain event and no outbox event is raised, and the platform sends a file and a register to nobody: a person downloads them. A third document since: the reliance file, which prints the identity information and the verifications of an approved submission for a firm that relies on the Tenant's firm, and nothing of the rating, the hits or the alerts ([due-diligence-reliance.md](due-diligence-reliance.md) R23 to R26, R36; accepted and landed 2026-12-17). |
| R54 | **Not for a Customer, and not for an Adviser.** Neither document is a report of scope `Customer`, so no Customer lists, requests or downloads one (reports R5), and the Customer Portal BFF proxies nothing new. `GET /users/me/due-diligence` and every other read a Customer can call return what they return today. An Adviser makes no file and reads no register: each holds the rating, the hits and the alerts of a Customer, which an Adviser does not read (roadmap P8, Q9). What an Adviser reads is `relationship` on the Customer item. |
| R55 | **Not in a log.** No log line, validation message or problem detail carries the reason of a file, the note of an end or of a withdrawal, a name or a value that a file or a register prints, or a byte of either. The request log names the command, the caller and the ids of the path; each command of this spec that carries a text is a class whose `ToString()` prints that and nothing else ([known issue](../known-issues/request-log-prints-record-requests.md)). The report job logs the execution and the Tenant, as it does for every report. A test proves it for writes that succeed, writes that fail, a file and a register. |
| R56 | **What stays.** An end of a relationship and the record of a file made are never deleted. This slice deletes nothing by a date: it shows the keep-until day, and the removal after it is KY16. A file leaves no copy on the platform. A register leaves one, the PDF of its execution, and an archive of a file leaves recorded reads of copies; with the rows of R17 they are what KY16 finds when it asks where the records of a Customer went. What a firm does with a file it has downloaded is outside the platform. |

Policies added: `due-diligence.file`.

---

## 5. Domain

| Type | Kind | Notes |
| --- | --- | --- |
| `BusinessRelationshipEnd` | aggregate (new) | Tenant, Customer, `PublicId`, `EndedOn`, `Note`, who stated it with the kept name, when, and the withdrawal: who with the kept name, when, the note. `State(…)` holds the shape of R5; `Withdraw(by, at, note)` holds R6; `InForce` |
| `DueDiligenceFileExport` | entity (new), written once | Tenant, Customer, `PublicId`, who with the kept name, when, `Reason`, `WithCopies`, `CopiesIncluded`, `CopiesMissing` |
| `RecordKeepingSettings` | value object (new) | `RetentionYears`, `ReviewOverdueDays`. Holds the limits of R11, `KeepUntil(endedOn)` of R9 and `Overdue(dueSince, today)` of R13. No clock |
| `Tenant` | aggregate (changed) | Gains `RecordKeeping`. `Tenant.Create` gives the starting value; `SetRecordKeeping(settings)` |
| `DocumentRead` | entity (existing) | Unchanged. An archive writes rows of the kind `Copy` |
| `User`, `Account`, `DueDiligenceRecord`, `IdentityDocument`, `IdentityVerification`, `DueDiligenceScreening`, `ScreeningHit`, `DueDiligenceReviewReason`, `NoUpdateDecision`, `DueDiligenceIdentityCheck`, `CustomerRestriction`, `MonitoringAlert`, `SuspicionRecord` | — | Unchanged. The file and the register read them; neither reads a suspicion record |
| `Report`, `TenantReport`, `ReportSchedule`, `ReportExecution` | existing | No change. The catalog gains a row, not a type |

Invariants:

- A Customer has at most one end that is in force.
- An end has a day, a note, who stated it and when. A withdrawn end has who, when and a note; an end in force has none of the three.
- A Customer with an end in force has no `Open` account. The statement checks it (R5) and the account handlers keep it (R7); it is an Application rule, since an Account does not know an end.
- A record of a file made has a reason, and counts of copies that are 0 unless it was made with copies.
- `RetentionYears` is 5 to 50 and `ReviewOverdueDays` 1 to 365.
- The two functions depend on what they are given, and on nothing else.

Domain events:

- None.

Update [domain-model.md](../domain-model.md) in the same change.

---

## 6. Database

| Table | Change | Index / FK |
| --- | --- | --- |
| `BusinessRelationshipEnds` | add. `Id`, `PublicId`, `TenantId`, `CustomerId`, `EndedOn date`, `Note nvarchar(1000)`, `RecordedByUserId`, `RecordedByName nvarchar(200)`, `RecordedAt`, `WithdrawnByUserId NULL`, `WithdrawnByName nvarchar(200) NULL`, `WithdrawnAt NULL`, `WithdrawalNote nvarchar(1000) NULL`. RowVersion + audit | `PublicId` unique. Unique `(TenantId, Id)`. Unique filtered `(CustomerId) WHERE WithdrawnAt IS NULL`. FK `(TenantId, CustomerId)`, `(TenantId, RecordedByUserId)` and `(TenantId, WithdrawnByUserId)` → `Users`. Index `(TenantId, EndedOn)` for the register. CHECK the four withdrawal columns set together or not at all |
| `DueDiligenceFileExports` | add. `Id`, `PublicId`, `TenantId`, `CustomerId`, `MadeByUserId`, `MadeByName nvarchar(200)`, `MadeAt`, `Reason nvarchar(500)`, `WithCopies bit`, `CopiesIncluded int`, `CopiesMissing int`. Audit; no RowVersion: a row is written once | `PublicId` unique. Unique `(TenantId, Id)`. FK `(TenantId, CustomerId)` and `(TenantId, MadeByUserId)` → `Users`. Index `(CustomerId, MadeAt)`. CHECK both counts 0 or more, and 0 when `WithCopies = 0` |
| `TenantRecordKeepingSettings` | add. `TenantId`, `RetentionYears int NOT NULL`, `ReviewOverdueDays int NOT NULL` | PK `(TenantId)`. FK → `Tenants`. CHECK each number within the limits of R11. Every Tenant that exists gets a row with the starting value |
| `Reports` | One row, `due-diligence-register` (R32), inserted when no row has the code | None |
| `ReportSchedules`, `ReportExecutions` | none. `ParametersJson` holds `{}` or `{ to }` | — |
| `DueDiligenceDocumentReads` | none. An archive writes rows of the kind `Copy` | — |
| `Users`, `Accounts`, the tables of due diligence and of account monitoring | none | — |

Every FK is RESTRICT. No Customer gets an end from the script. The settings are in a table of their own, as the monitoring settings are (script `0090`), so that the script gives each Tenant its starting value in one insert.

Script: `database/schema/0091_due_diligence_file_and_register.sql`, or the next free number when it is built.

Update [database-design.md](../database-design.md) in the same change. Do not add EF migrations.

---

## 7. Application use cases

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Command | `StateRelationshipEnd` (new) | id | R1, R5 |
| Command | `WithdrawRelationshipEnd` (new) | none | R1, R6 |
| Query | `GetRelationshipEnds` (new) | envelope | R1, R10 |
| Service | `BusinessRelationships.EnsureNotEndedAsync(customer)` (new) | — | R7 |
| Command | `CreateAccount`, `ReopenAccount` (changed) | as today | R7 |
| Query | `GetCustomers`, `GetCustomerById` (changed) | their items with `relationship` | R9, R10 |
| Command | `MakeDueDiligenceFile` (new) | the bytes, the content type and the file name | R1, R15 to R19 |
| Query | `GetDueDiligenceFileExports` (new) | envelope | R1, R17 |
| Service | `DueDiligenceFileReader` (new) | the items of R20, each read once with every part | R18, R20 |
| Static | `DueDiligenceFile` (new) | `Build(items, madeBy, madeAt, reason, copies)` → the content of the PDF as plain records: the header, the nine sections, every label and sentence of §4.5. No I/O | R21 to R31 |
| Static | `DueDiligenceFilePdf`, `DueDiligenceFileArchive` (new) | `Render(content)` → the PDF bytes; `Pack(pdf, copies)` → the ZIP bytes | Layout; the names of R16 |
| Static | `DueDiligenceRegisterBinder` (new) | A request, a schedule or a stored snapshot → the binding and the snapshot | R34, R35 |
| Service | `DueDiligenceRegisterReportRequests` (new) | `IScheduledReportRequests` for the code | R34, R35 |
| Service | `DueDiligenceRegisterReader` (new) | `ReadAsync(tenantId, to, now)` → the lines and the counts | R36 to R42 |
| Static | `DueDiligenceRegisterReport`, `DueDiligenceRegisterPdf` (new) | `Build(register, tenantName, settings, generatedAt)` → the content; `Render(content)` → the PDF bytes | R44 to R48 |
| Service | `DueDiligenceRegisterReportGenerator` (new) | `IReportGenerator` for the code. Registered in `AddReports` | R39, R42, R43 |
| Command | `CreateTenant`, `UpdateTenant`; the tenant reads (changed) | as today | R11 |
| Command | `RequestReport`, the schedule commands; job `ReportJob` | — | No change: each resolves the report by its code (reports §7.1) |
| Query | `GetMyDueDiligence`, every read of an earlier spec | — | Unchanged (R54) |
| Seed | `DemoCatalog.ReportCodes` | — | Gains `due-diligence-register` (R52) |

The use cases of an end are in `src/Application/Users/RelationshipEnds/`, beside the restrictions; those of the file in `src/Application/DueDiligence/File/`; those of the register in `src/Application/Reports/DueDiligenceRegister/`; the tenant ones in `src/Application/Tenants/`. The feature partitions are `Users`, `Accounts`, `DueDiligence`, `Reports` and `Tenants`.

Where each rule lives:

| Rule | Where |
| --- | --- |
| The shape of an end and of its withdrawal (R5, R6) | `BusinessRelationshipEnd` in Domain; the validators for the body |
| No open account at the statement, and no account after it (R5, R7) | `StateRelationshipEnd` reads the Accounts of the Customer; `BusinessRelationships.EnsureNotEndedAsync`, called by `CreateAccount` and `ReopenAccount` before `CustomerRestrictions` and `DueDiligenceGate` |
| The keep-until day and "overdue" (R9, R13) | `RecordKeepingSettings` in Domain. `CustomerStates` asks it for the Customer item; the file and the register readers ask it for their lines |
| Everything a file reads (R20) | `DueDiligenceFileReader`, which calls the readers of the earlier specs (`DueDiligenceReader`, `SubmissionView`, `EvidenceReader`, `ScreeningReader`, `ReviewReader`, the query of the alerts) with a caller that holds every part, so that a file and a route print the same fields |
| What is never in a file (R19) | `DueDiligenceFile.Build`, which has no field for it; the reader does not load a suspicion record or a full number |
| Every label and sentence of the file (R21 to R31) | `DueDiligenceFile.Build`. The one place the words of the file are chosen |
| The copies, the cap, the hash and the recorded reads (R16) | `MakeDueDiligenceFile`, with `IIdentityDocumentStore` and the options of the document store |
| The row before the first byte (R17) | `MakeDueDiligenceFile` builds the bytes, commits the row and the reads, then returns the bytes |
| The reference submission, the marks, the year and every count (R38 to R41) | `DueDiligenceRegisterReader`. It reads sets, not a Customer at a time: the Customers, their records with the approved and the current submission, the open reasons, the hits, the alerts, the Accounts and the ends |
| The state of a record, the review days and "screened" (R37) | The functions the reads use today: `CustomerStates`, `ReviewSchedule` with `ReviewReader`, and the rule of `ScreeningReader`. The register reader gives them sets |
| Every label and sentence of the register (R44 to R48) | `DueDiligenceRegisterReport.Build` |
| No text in a log (R55) | The commands are classes whose `ToString()` prints no value |

No port: nothing of this slice calls an outside party. No job: a file is made in its request, and the register by the report job that exists.

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| POST | `/users/customers/{customerId}/relationship-ends` | `customers.manage` | 201 `{ id }` (R5) | 400 / 401 / 403 / 404 |
| POST | `/users/customers/{customerId}/relationship-ends/{id}/withdraw` | the same | 204 (R6) | 400 / 401 / 403 / 404 |
| GET | `/users/customers/{customerId}/relationship-ends` | the same | 200 envelope (R10) | 401 / 403 / 404 |
| POST | `/users/customers/{customerId}/due-diligence/file` | `due-diligence.file` | 200 `application/pdf` or `application/zip` (R15, R16) | 400 / 401 / 403 / 404 |
| GET | `/users/customers/{customerId}/due-diligence/file/exports` | the same | 200 envelope (R17) | 401 / 403 / 404 |

Changed:

| Method | Route | Change |
| --- | --- | --- |
| POST | `/accounts`, `/accounts/{id}/reopen` | 400 `business_relationship_ended` for a Customer with an end in force (R7) |
| GET | `/users/customers`, `/users/customers/{id}` | `relationship` on each item (R10) |
| POST, PUT, GET | `/tenants`, `/tenants/{id}`, `/tenants/by-code/{code}` | `recordKeeping` (R11) |
| POST, GET | `/reports/request`, `/reports/schedules`, `/reports/executions`, `…/download` | The report `due-diligence-register`, with `reports.tenant.*` (R32 to R35) |
| GET | `/users/me/due-diligence`, every route of an earlier due diligence spec, `/monitoring-alerts`, `/suspicion-records` | None (R54) |

List envelope: `{ items, page, pageSize, totalCount }`; page default 1, pageSize default 20, max 100.

Both BFFs proxy the prefix `/users` already. No page calls the file routes yet (§9); how the Adviser Portal BFF passes a response of the size of an archive is for the portal spec that first calls them, as the proxy rules of a copy were (bff-adviser-portal R25, R26). `webapi` answers 403 to a Customer on every new route. `/reports` is proxied today.

### 8.1 Bodies

An end, `POST …/relationship-ends`, and its withdrawal:

```json
{ "endedOn": "2027-08-14", "note": "The customer asked to close. The last account was closed and paid out on 14 August." }
```

```json
{ "note": "The customer has opened a new account with us. The end no longer stands." }
```

An item of `GET …/relationship-ends`, after the withdrawal:

```json
{
  "id": "<publicId>",
  "endedOn": "2027-08-14",
  "note": "The customer asked to close. The last account was closed and paid out on 14 August.",
  "recordedBy": { "id": "<user publicId>", "name": "Riley Admin" },
  "recordedAt": "2027-08-16T01:05:00Z",
  "withdrawn": {
    "by": { "id": "<user publicId>", "name": "Taylor Admin" },
    "at": "2028-02-01T22:40:00Z",
    "note": "The customer has opened a new account with us. The end no longer stands."
  }
}
```

`withdrawn` is `null` while the end is in force.

The new field of a Customer item, for a Customer with an end in force:

```json
{ "relationship": { "endedOn": "2027-08-14", "keepUntil": "2032-08-14" } }
```

It is `null` for every other Customer.

A file, `POST …/due-diligence/file`:

```json
{ "copies": true, "reason": "Notice of the supervisor of 3 June 2027." }
```

An item of `GET …/due-diligence/file/exports`:

```json
{
  "id": "<publicId>",
  "madeBy": { "id": "<user publicId>", "name": "Taylor Admin" },
  "madeAt": "2027-06-03T03:12:00Z",
  "reason": "Notice of the supervisor of 3 June 2027.",
  "copies": true,
  "copiesIncluded": 2,
  "copiesMissing": 0
}
```

The tenant item gains:

```json
{ "recordKeeping": { "retentionYears": 5, "reviewOverdueDays": 30 } }
```

A request for the register with a year, a request for the year to yesterday, and a schedule:

```json
{ "reportId": "4c9e7b15-2a6d-4f83-b1c7-8e3f0d5a2acc", "parameters": { "to": "2027-06-30" } }
```

```json
{ "reportId": "4c9e7b15-2a6d-4f83-b1c7-8e3f0d5a2acc", "parameters": {} }
```

```json
{
  "reportId": "4c9e7b15-2a6d-4f83-b1c7-8e3f0d5a2acc",
  "parameters": {},
  "cron": "0 2 1 7 *",
  "isActive": true
}
```

### 8.2 Errors

| Case | Answer |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| A SystemAdmin or a Customer on a route of §8; an Adviser on a file route, on a route of an end, or on a request, a schedule or an execution of the register | 403 |
| A caller of a disabled Tenant | 403 |
| A Customer of another Tenant; an unknown id; an id that is not a Customer; an end of another Customer | 404, not 403 |
| The register not granted or not active | 404 |
| An end without `endedOn`, or with a day out of its range | 400 `errors.EndedOn` |
| An end, or a withdrawal, without a note, or with one longer than 1,000 characters | 400 `errors.Note` |
| An end for a Customer who has one in force; a withdrawal of an end that is withdrawn | 400 `errors.Status` |
| An end for a Customer with an `Open` account | 400 `errors.Accounts` |
| `POST /accounts` or a reopen for a Customer with an end in force | 400 `business_relationship_ended` |
| A file without a reason, or with one longer than 500 characters | 400 `errors.Reason` |
| A file with `copies` that is no boolean; an archive whose copies are larger than the host's limit | 400 `errors.Copies` |
| `recordKeeping` of a wrong shape on a tenant write | 400 `errors.RecordKeeping` |
| A register with a `to` that is no day, before 2000-01-01 or after the current UTC day | 400 `errors.to` |
| A register with any other field, a `from` and a `period` too | 400 `errors.parameters` |
| A schedule of the register with `to` | 400 `errors.to` |
| Any field a rule does not name | 400 |

No message repeats a value that was sent (R55). One problem code is new, `business_relationship_ended`, a 400 by rule C1 of api-design §4.2; every other refusal is ordinary validation. A copy that cannot be read is no error: the file is made and says so (R16). A record that is not approved, a Customer with no record and a Tenant with no Customer are no errors either.

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these rules.

---

## 9. UI

| Portal | Page | Change |
| --- | --- | --- |
| Adviser Portal | `/reports`, the tabs Reports, Schedules and History, for a TenantAdmin | The form (R49), the schedule form and the rows (R50). Contract: adviser-portal-reports D132 |

Nothing else in this slice. The file and the end of a relationship get their pages from a portal spec in `adviser-portal/`, which this spec does not write: [adviser-portal-due-diligence-file.md](../adviser-portal/adviser-portal-due-diligence-file.md) (accepted 2026-12-18, landed 2026-12-18), which puts the two actions of an end on the tab Due diligence and not in the header. What it has to cover for this slice: on the tab Due diligence, for a TenantAdmin, "Make the file" with the reason and the choice of copies, a download that is not kept by the browser (as a copy is not, adviser-portal-due-diligence "What stays in the browser"), and the list of files made; in the header of the customer page, the end of the relationship with the keep-until day, and for a TenantAdmin the actions to state and to withdraw it with their notes; on the New account form, the sentence of `business_relationship_ended` before the form is sent; and, for the Back Office, `recordKeeping` on the tenant form.

Since the staff pages landed (2026-12-18), the header of the customer page and the Customers list say that a relationship ended, with the keep-until day; the tab Due diligence has the section of an end, with its history for a TenantAdmin and a ComplianceOfficer and the two actions for a TenantAdmin; the New account form and "Reopen" say before anything is sent that no account opens while an end is in force; and a holder of the compliance permissions makes the file on the tab, saves it through the browser and reads the files made. The register is asked for on `/reports` like every Tenant-scoped report. The Back Office tenant form still sends no `recordKeeping`, so a Tenant made there gets the starting value, and an update leaves it alone.

No BFF allow-list changes. The Customer Portal does not change (R54).

### 9.1 Seeds, fixtures and hosting

- **The script** runs with the schema applicator on the next start of `webapi` or `worker`. Every Tenant gets the starting settings. The report is active and granted to nobody. No end and no record of a file is written.
- **`TestSeed` and the demo tenant.** The twelfth grant (R52), and the starting settings that come with a Tenant. The demo tenant on the VPS gets the grant when an operator runs `webapi --seed-demo` again ([deployment.md](../deployment.md) §12).
- **The rich seed.** After the companies and the trusts and before the account monitoring, which stays the last step of the seed, the seed states the end of the relationship of one Customer who has no open account, as far as the scale has one: through the command, by the demo TenantAdmin, with the seed's day as its day and the note `Sample data: an invented end of a relationship.`; and for a second such Customer an end that the demo TenantAdmin withdraws with the note `Sample data: an invented withdrawal.` The two are the first rich-seed Customers by email that hold no open account; at every scale those are the two Disabled Customers, who hold none. The day is the seed's own: the seed creates its Customers on the day it runs, and R5 takes no day before a Customer was created (found while building; the spec first said 40 days before). It makes no file: a file is made by a person for a reason. So the register of the seeded firm shows records in each state, a record that is due, a restricted Customer, a trust, a company, a match as a politically exposed person where the seed has one, and one ended relationship with its keep-until day. Every person is invented (roadmap P12).
- **A database the rich seed has already run on.** The top-up run (rich-demo-seed R4) adds the same once: it writes nothing when any rich-seed Customer has an end.
- **Functional fixtures.** No helper of another slice changes: no fixture has an end, so no account is refused. One new helper, `RelationshipFixture.EndAsync`, gives a Customer an end through the command after it has closed the Customer's accounts.
- **The showcase.** It is seeded, the upload is off and only the owner signs in there. A file made there has no copy to put in an archive. The register of the showcase names invented people only.
- **Hosting.** One setting of `webapi`, `DueDiligence:Documents:MaxArchiveBytes`, with a default; [deployment.md](../deployment.md) names it. No AppHost resource, no secret, no queue, no job. The `worker` still does not read the document store (due-diligence-evidence R37): it makes the register, which holds no copy. The simulator does not change.

---

## 10. Tests

Suggested layout; the tests are the executable form of §4. The feature partitions are `Users`, `Accounts`, `DueDiligence`, `Reports` and `Tenants`.

| Project | Where | Assert |
| --- | --- | --- |
| Domain.UnitTests | `Entities/BusinessRelationshipEndTests`, `Entities/TenantRecordKeepingSettingsTests` | R4 to R6: an end without a note refused; a withdrawal with who, when and a note; a withdrawal twice refused. R9, R11, R13: the starting value; each number at its two bounds and outside them; the keep-until day of 5 and of 7 years, and of a 29 February; overdue on the day after the last day, and not on the last day; `dueDays` |
| Application.UnitTests | The validators of `StateRelationshipEnd`, `WithdrawRelationshipEnd` and `MakeDueDiligenceFile`; `Reports/DueDiligenceRegisterBinderTests`; `Common/Security/RolePermissionsTests` (extended) | Each 400 of §8.2 at its field with its message; no message holds a text that was sent. R34, R35: each shape of the parameters, on a request and on a schedule. R18: every role that holds `due-diligence.file` holds the four other permissions |
| Application.UnitTests | `DueDiligence/DueDiligenceFileTests`, `Reports/DueDiligenceRegisterReportTests` | R21 to R31 and R44 to R48, on the content records: every label and sentence; "None." for an empty section; "Not provided" for a `null`; a discarded submission; a former party; a masked number and no full one; a copy that is left out; no field and no word of a suspicion record; the words of each state, each mark and each count; a Tenant with no Customer |
| Application.FunctionalTests | `Users/RelationshipEndTests` | R1, R4 to R6, R10: state and withdraw; a second end while one is in force → 400; an open account, Custodial and External → 400 and nothing written; a day before the Customer was created and a day in the future → 400; state again after a withdrawal; the list with the notes for a TenantAdmin; an Adviser → 403 on the three routes and reads `relationship` on the item of their own Customer; a SystemAdmin and a Customer → 403; no Bearer → 401 not 302; the two-tenant fixture → 404 and nothing written |
| Application.FunctionalTests | `Accounts/RelationshipEndedAccountTests` | R7, R8: a create of each custody mode and a reopen → 400 `business_relationship_ended` with its title and detail, and no account; for a SystemAdmin with `tenantId` too; after a withdrawal the account opens under the gate of today; the Customer still signs in; no restriction was written; the record takes a write |
| Application.FunctionalTests | `Users/CustomerRelationshipTests`, `Tenants/TenantRecordKeepingSettingsTests` | R9 to R11: `relationship` `null` and set, on the item and on the list; `keepUntil` follows a change of `retentionYears`; create without the field, create and update with it, update without it, each wrong shape; an Adviser reads `recordKeeping` on the firm's item |
| Application.FunctionalTests | `DueDiligence/DueDiligenceFileTests` | R1, R3, R14 to R20: a PDF for a Customer with an approved record, with one in preparation and with none; the content the handler built holds each submission, party, verification, check, screening, hit, reason, decision, restriction, alert and end that the routes return for a TenantAdmin; the headers of the response; a second call makes a second row; the list of files made; an Adviser, a SystemAdmin and a Customer → 403; the two-tenant fixture → 404, and no row |
| Application.FunctionalTests | `DueDiligence/DueDiligenceFileArchiveTests` | R16, R17: the entries of the ZIP and their names; one recorded read of the kind `Copy` per copy, by the caller; a copy whose bytes were removed from the store is left out, counted and said on its line; copies above the host's limit → 400 and neither a row nor a read; an archive on a host with the upload off; the row is there when the response is read |
| Application.FunctionalTests | `DueDiligence/DueDiligenceFilePrivacyTests` | R19, R53 to R55: for a Customer with a suspicion record, a document read in full and a document with the number of another Customer, the bytes of the PDF hold no ground, no reference, no full number and no name of the other Customer; every new route → 403 for a Customer, and the Customer's reads are byte for byte what they were; after each write that succeeds and one of each that fails, no captured log line holds a reason, a note, or a name the file printed; no outbox row was written |
| Application.FunctionalTests | `Reports/DueDiligenceRegisterReaderTests` | R36 to R41: one line per Customer of the Tenant, in order, a Disabled one and one with no record among them; the fields of a line for each state of a record, with a change, at each level; first and last approval after a second approval; the review days, due, and overdue at each side of the setting; each mark, by a match, by a circumstance and by a hit of a former party that does not count; the residence of a person, of an entity and of a Customer with no address; the year: a Customer created after `to`, an end before `from`, an end in the year and a withdrawn end; each count of R40 and R41; the shares add up to 100.0; two Tenants, each with its own lines |
| Application.FunctionalTests | `Reports/DueDiligenceRegisterReportTests` | R32 to R35, R42, R43: a request with and without `to`; each 400; a schedule and its run, whose year ends the day before; an Adviser and a Customer → 403; not granted → 404; the execution succeeds for a Tenant with no Customer; the PDF is downloaded by a second TenantAdmin of the Tenant |
| Application.FunctionalTests | `RichSeed/` (extended), `ShowcaseSeed/` (the full run only) | §9.1: the end in force and the withdrawn one; the top-up run adds them once; the twelfth grant |
| Infrastructure.IntegrationTests | All of it (the change touches `database/schema/`); `AppliedSchema/DueDiligenceFileAndRegisterSchemaTests`, `TestSeedReportsTests` (extended) | The new tables, keys and CHECKs; the tenant composite keys; a second end in force of one Customer refused; a withdrawal with no note refused; a row of a file with copies counted and `WithCopies` 0 refused; the settings the script gave the Tenants it met; the catalog row; the twelve grants |
| Adviser Portal tests | `features/reports` | D132: the report is listed for a TenantAdmin and not for an Adviser; the date opens at the latest 30 June with a fixed clock and sends `to`; a 400 is shown at the form; the schedule form offers "Yearly, on 1 July" for this report and for no other, and sends `parameters: {}` with the cron `0 2 1 7 *`; the rows show the year |

No Simulator.Tests: the simulator does not change. The new functional fixtures are `[Parallelizable]`, but `DueDiligenceFileArchiveTests`, which writes to the folder of the document store as the tests of a copy do.

The two PDFs are looked at on a page before the slice lands, with the rich seed (reports-roadmap P9): the file of a trust with three submissions, and the register of the seeded firm. What is seen may change the widths of §4.7 and the order of the lines of §4.5, and is written under "Found while building".

---

## 11. Locked in this spec

No new ADR. [ADR 0013](../adr/0013-roles-authorization-single-user-table.md) keeps its decision: the permission goes to an existing role, and the table of permissions is in api-design. [ADR 0017](../adr/0017-background-worker.md) applies as written: the register is generated on the `worker`; a file is made in its request because the copies are on `webapi` only.

| Item | Lock |
| --- | --- |
| The end of a business relationship | Of a Customer; stated by a TenantAdmin with a day and a note; at most one in force; withdrawn, never deleted; no account opens while it is in force; nothing else reads it |
| The keep-until day | `endedOn` plus `retentionYears`; worked out at the read; nothing happens on it |
| Settings | `recordKeeping` on the Tenant: `retentionYears` 5 to 50, `reviewOverdueDays` 1 to 365; written by a SystemAdmin; 5 and 30 to start |
| Overdue for review | Due for more than `reviewOverdueDays` days; printed by the file and the register; it stops nothing |
| The file | Of one Customer; made in the request on `webapi`; a PDF, or a ZIP with the copies; whole; not stored; each making recorded with a reason |
| Never in a file | A suspicion record; a full document number; the name of another Customer |
| The register | Catalog report `due-diligence-register`, scope `Tenant`, manual and scheduled; one line per Customer of the Tenant, of the moment it is made; counts for a year that ends on `to` |
| Readers | The file: `due-diligence.file`. The register: `reports.tenant.*`. The notes of an end: `customers.manage`. `relationship` on the Customer item: the staff who read the Customer. An Adviser and a Customer: no file and no register |
| Problem code | `business_relationship_ended` |
| Script | `0091_due_diligence_file_and_register.sql` |
| Events, ports, jobs, queues | None |

### What was read for this spec

Read on 2026-12-16 from local copies (roadmap §11, S1, S15, S18, S22): of the Anti-Money Laundering and Countering Financing of Terrorism Act 2009 as at 1 July 2026, sections 49 to 55 and 60, and the definition of a business relationship in section 5(1); of the AML/CFT (Requirements and Compliance) Regulations 2011 as at 19 May 2026, regulations 9, 12AC and 15N, and of its Schedule 2 the questions 5.8 to 5.11, 7.1 to 7.5, 8.1 and 10.2; of the Department of Internal Affairs' "AML/CFT Programme Guidance", paragraphs 148 to 163 with its check list S and T; of its "User Guide: Annual AML/CFT Report", version 4, June 2021, the introduction and the guidance on questions 5.11, 7.1 to 7.5, 8.1 and 10.2; and its page "Annual AML/CFT Report", updated June 2026, as saved on 2026-12-16. The platform records; the firm decides what its own programme needs (roadmap P1).

| What this spec does | What was read |
| --- | --- |
| A file that is made at once (R14, R15) | Section 52(2): a firm that is required to produce records on notice produces them by the date the notice gives, or "within 20 working days after notice is given"; section 52(3): or "as soon as possible" when the notice says that it is urgent. The programme guidance, paragraph 152: records "must be kept in a form that is immediately accessible" |
| A file in English, as a document (R21) | Section 52(1)(a): records are kept "in written form in the English language, or so as to enable the records to be readily accessible and readily convertible into written form in the English language". The texts a person wrote are printed as written; the platform translates nothing |
| The copies beside the file (R16) | Section 50(1): the records "reasonably necessary to enable the nature of the evidence used" for an identification "to be readily identified at any time"; section 50(2)(a): they may comprise "a copy of the evidence so used". The programme guidance, paragraph 151: "This should be a copy of the evidence used to verify the person's identity" |
| All the records of one Customer in one place, with fewer readers for some (R14, R18, R19) | The programme guidance, check list T: "all records related to a particular customer are readily accessible/centrally stored for ease of review", and "there should be controls relating to access of sensitive or confidential information for each customer, such as for copies of previous SARs or written findings of examinations" |
| The decisions with who made them and why (R24, R26, R27, R29) | The programme guidance, paragraph 150: records let a firm "demonstrate your compliance with your AML/CFT obligations to the Department, and the reasons for the decisions you have made"; paragraph 157: decisions, "and who makes those decisions, are clear, logical and justifiable" |
| The rating with the days of its reviews, on the file and on the register (R23, R27, R37) | Regulation 12AC(2): a firm "must keep a record of the customer's risk rating and review the customer's risk rating, as appropriate". The risk-rating guidance, paragraph 27, as due-diligence-review read it |
| No suspicion record in a file (R19) | Section 46, as account-monitoring read it; check list T, above. Section 49A asks a firm to keep a copy of a report it made, and that copy is not on the platform |
| The end of a relationship as a day a person states (R4, R5) | Section 50(3)(a): the records of identity are kept for "a period of at least 5 years after the end of that business relationship". Regulation 15N(2): the records of section 51(1)(a) and (c) "for a period at least 5 years after the end of the reporting entity's business relationship with the relevant customer". Section 5(1): a business relationship is one "that has an element of duration or that is expected by the reporting entity … to have an element of duration". Neither says when one ends; the firm knows |
| No number below 5 years (R11, R12) | The two provisions above: "at least 5 years" |
| A keep-until day that removes nothing and names no duty (R9, R56) | Section 54(1): a firm "must take all practicable steps to ensure that every record retained … and every copy of that record, is destroyed as soon as practicable after the expiry of the period". Section 54(2) and (3): not "in any case where there is a lawful reason for retaining that record", which includes complying with another enactment, enabling the firm "to carry on its business", and the detection, investigation or prosecution of an offence. Section 55: no other enactment that asks for a record is limited |
| The Transactions are not under that day (R9) | Section 49(3)(a): a transaction record is kept for "at least 5 years after the completion of that transaction", or longer when the supervisor or the Commissioner says so |
| Every copy counts (R56) | Section 54(1): "and every copy of that record". The register's PDF and a downloaded file are copies |
| The counts of the year (R40, R46) | Schedule 2, question 7.1: "Estimate the number of customers your reporting entity had a business relationship with during the year"; 7.2: how many of them "are classified as politically exposed persons (PEP)? (Include your customers that are beneficially owned, controlled by, or for the benefit of a PEP.)"; 7.3: how many "are a trust or another vehicle for holding personal assets"; 7.4: how many "are non-residents"; 7.5: "Estimate, as at the end of the reporting period, the percentages of the following types of customers", six types; 8.1: the proportion of "new customers" by the method they were accepted through; 10.2: "the top 5 countries … according to where the largest numbers of your non-resident customers are" |
| Customers who left in the year are counted (R39) | The user guide, on 7.1: "Include active, inactive and dormant customers. Include all customers who have only had a short-term business relationship and closed their account during the 12-month period" |
| A hit of a related party counts for the mark (R38) | Question 7.2, above: customers "beneficially owned, controlled by, or for the benefit of a PEP" |
| The address, and not the tax residency or the citizenship, for "non-resident" (R38) | The user guide, on 7.4: "individuals (natural persons) who are not ordinarily resident in New Zealand, and entities (non-natural persons) who do not have their principal place of business in New Zealand"; on 7.5: "the residency (citizenship) status of customers is not relevant in this question" |
| A year that ends on a day the firm names, and 30 June to start (R34, R39, R49) | The user guide, introduction: "the 12-month period from 1 July to 30 June in each year (reporting period)". The Department's page: the report "covers the reporting period from 1 July 2025 – 30 June 2026" and is submitted "any time between 1 July and 31 August 2026". Section 60(3): "at a time appointed by the AML/CFT supervisor" |
| Counts, and not answers (R46; roadmap P9) | The form says "Estimate". Its declaration: "all answers are true and correct", by a person of the firm with the authority to submit it |
| No count by risk rating among the counts of the year (R41 has one, R40 none) | Schedule 2 asks for none. The table of level and band is in section 1, for the firm's own programme |

Not read for this spec: the form of the annual report as AML Online shows it, which is not public; any rule made under section 156B, whose paragraphs sections 49, 51, 52 and 60 now name in place of regulations; the Department's "before you start" checklist for financial institutions; sections 132 and 133 of the Act and any other power under which a supervisor asks for records; sections 32 to 34 again, for what a firm hands to another firm that relies on it; the Privacy Act again, and in it principles 6, 9 and 11 and Part 4, for a request by a person to read what is held about them and for a disclosure of a file; the Tax Administration Act and the Financial Markets Conduct Act, for a record a firm must keep longer. Not checked: whether a later version of the Act, of the regulations, of the guidance or of the user guide exists; where the bill of the roadmap's S21 stands, and whether it changes sections 49 to 55 and 60. The legislation site refuses a fetch, so these need a person.

### Points confirmed

Each point states the recommendation, written into the rules above, and the alternative. All twenty-four were confirmed as recommended on 2026-12-16.

1. **Three things in one spec: the end of a relationship, the file and the register** (§1). Recommended: the file and the register both print the keep-until day, which needs the end, and neither is a build of more than a few days. Alternative: the end of a relationship as a spec of its own first, since it is the one part that changes a flow.
2. **The file is a download of its own, made in the request and not stored** (R14, R15; the item's "a catalog report or a download of its own"). Recommended. The copies are on `webapi` only, so a report made on the `worker` cannot hold them; a report execution is kept for ever today, and a stored file would be a second copy of every personal detail of a Customer, which the removal of KY16 would have to find; and a firm that is asked today has the file today. Its cost: a file is made in a request, so a very large record makes a slow request, and no History lists it but the list of R17. Alternatives: a catalog report of scope `Tenant` with `customerId`, without copies; or both.
3. **A file is whole, under one permission that only a role with the other four holds** (R1, R18). Recommended: a file with holes by the reader's permissions would be handed over as "the file" and not be it. Alternative: no new permission, and a file route that asks for the four; or a file that leaves out what its caller may not read and says so.
4. **Each file is recorded, with a reason that the person types** (R15, R17). Recommended: a file is the largest disclosure the platform makes about a Customer, and "who took it, and for whom" is the first question after one is lost. Its cost: one more text that is the firm's to word. Alternative: the row without a reason.
5. **The end of a relationship is the statement of a TenantAdmin, and the platform works out none** (R4, R5; due-diligence-decision §2 "Out"; reports-roadmap F2). Recommended (roadmap P1). The platform keeps no day on which an account was closed and none on which a Customer was disabled, a firm may advise a Customer who holds no account, and a Disabled Customer may be enabled again. Alternatives: the later of the last closure and the disabling, with a new column for each; or a statement that the platform proposes when the last account closes, which is F2.
6. **No account opens while an end is in force** (R7). Recommended: the keep-until day then always belongs to a Customer with no open account, and the removal of KY16 can rest on it. Its cost: a fourth check in the two handlers that open an account, a problem code, and one more refusal for an External account, which roadmap P3 kept free of the gate. Alternative: no refusal; the register lists "ended, with an open account" for a person to put right.
7. **An end needs every account closed, and not a Disabled Customer** (R5, R8). Recommended (roadmap P2): a Customer who has left may still sign in and read their statements, and the due diligence status is not the login. Alternative: an end only for a Disabled Customer, so that the review check and the repeated screening stop with it.
8. **`retentionYears` is a setting from 5, and the day is worked out at the read** (R9, R11, R12; roadmap Q14, P10). Recommended: 5 is the Act's own floor, and the years above it are the firm's. A change of the setting moves every day, which is what a firm that changes its policy means. Alternative: the day stored on the end when it is stated, so that a later change of the setting leaves it.
9. **"Overdue" is a number of days of the Tenant, printed by the two documents and returned by no route** (R13; due-diligence-review point 21). Recommended: the item was given the word and the number, and the register is where a firm reads it. Alternative: `overdue` on the staff read, on the review read and on the Customer item with a filter, in this slice.
10. **The file prints alerts and their closings, and never a suspicion record** (R19, R29; account-monitoring R39). Recommended: an alert with its closing is a written finding of the firm's monitoring, which a supervisor asks to see with the file; a suspicion record is what the law keeps to the fewest people. Alternative: no part of account monitoring in a file.
11. **Document numbers are masked in a file** (R19). Recommended: the copy shows the number to a reader who has the archive, and a file without copies then holds none. Alternative: full numbers, with one recorded read of a number per document for each file.
12. **A copy in an archive is a recorded read of that copy, and the archive has a size limit of the host** (R16). Recommended: "who opened this copy" stays a complete list, and a request does not build an archive of any size. Alternative: no recorded read, since the row of the file says it; no limit.
13. **The register is a catalog report of scope `Tenant`, asked for and read with `reports.tenant.*`** (R32, R33; the item's "What"). Recommended, as the roadmap has it: it is the firm's paper about itself, with a schedule and a History, like the three reports of the firm before it. Its cost: a stored PDF that names every Customer with a rating, read by every TenantAdmin. Alternative: a read under a permission of its own first, and the report as its print, as the Funds Under Management Report has.
14. **No route gives the register as data, and it has no page** (§2). Recommended for this slice: every list a page needs is there (the Customers list with its filters, `/review-reasons`, `/screening-hits`, `/monitoring-alerts`), and a register as data would be a second Customers list with the rating on it. Alternative: `GET /due-diligence/register` for a TenantAdmin.
15. **The lines are of now; only the counts take a year, by three kept days and one stated day** (R36, R39). Recommended: the platform does not keep what a record was on a past day in a form that can be listed, and a count that pretended to would be wrong. Its cost: a register made in August for a year to 30 June shows the marks of August, and says so. Alternative: a register as at a past day, rebuilt from the decided submissions and the times of the actions.
16. **The counts of the year are the platform's counts beside the questions of the annual report, not its answers** (R40, R46; the item's "whether the register's counts are exactly the figures of the annual report"). Recommended (roadmap P9): the form asks a firm to estimate customers it had a business relationship with, and the platform knows Customers, records and accounts. So question 7.1 gets three counts that a firm adds as it sees itself. Alternative: one number per question, by a definition the platform chooses.
17. **A Customer is in the year from the day they were created to the day a relationship was recorded as ended** (R39). Recommended: both days are there for every Customer. The first is early for a Customer who was typed in and approved a month later, which the three counts of 7.1 show. Alternative: from the first approval or the first account, which leaves out the Customers from before the gate and those who are advised only.
18. **"Politically exposed" is a match or the circumstance; "vehicle" is a trust or the circumstance; "overseas" is the address of the Customer party** (R38; due-diligence-screening point 13; due-diligence-entities "Still open"). Recommended: each reads what a person of the firm decided or wrote, and none is worked out. Their limits are said on the page: a beneficial owner abroad is not seen, and the form's test for an entity is its principal place of business, which the platform does not hold. Alternative: the tax residency for "non-resident", which is a different question that the form itself sets aside.
19. **A year is named by its last day, `to`, and a schedule counts the year to the day before its run** (R34, R35). Recommended: one date, with 30 June offered, and a yearly schedule on 1 July that needs no parameter. A schedule period does not fit: the latest whole calendar year ends on 31 December. Alternative: `from` and `to`, at most 366 days, as the two reports of the firm take them.
20. **Every Customer is on the register, a Disabled one and one who has left too** (R36). Recommended: the register is where a firm reads which records it still keeps and until when. Alternative: a parameter that leaves out Customers whose relationship has ended.
21. **The register prints the rating and the marks of every Customer** (R37, R47; roadmap Q9). Recommended: Q9 keeps a rating out of "a report of another kind", and this is the report of this kind, for the people who read ratings. Alternative: counts only, and no line per Customer.
22. **Neither document claims anything, and both say so** (R31, R48; roadmap P9). Recommended.
23. **The seeds, and the pages** (§9, §9.1; roadmap P12). Recommended: the rich seed states one end and withdraws another, and makes no file; the register has its form on `/reports`, because a report in the list needs one; the file and the end wait for the portal spec that draws KY5 to KY10. Alternative: a button for the file on the tab Due diligence in this slice.
24. **The names** (§5, §8). Recommended: "due diligence file" and "file"; "Due Diligence Register" and "register"; "end of the business relationship", `relationship-ends`, `endedOn`; "keep-until day", `keepUntil`; "overdue for review"; `recordKeeping`, `retentionYears`, `reviewOverdueDays`; the permission `due-diligence.file`; the code `business_relationship_ended`; the report `due-diligence-register`; the file `due-diligence-file-and-register.md`. The law's words are "business relationship", "retain" and "destroy"; this spec says "keep until" so that nobody reads the day as an order to destroy.

Five glossary terms are new, accepted with this spec, in [glossary.md](../glossary.md): **Due diligence file**, **Due Diligence Register**, **End of the business relationship**, **Keep-until day** and **Overdue for review**.

### Found while writing

- **The form of the annual report is in the regulations.** The roadmap took the form as not public, with the user guide of 2021 as its only description. Regulation 9 says that the report "must be in the appropriate form set out in Schedule 2, 2A, or 2B", and Schedule 2, as replaced on 1 July 2018, is in the local copy of the regulations; the Department's page names it as what "determines the content". Since 1 July 2026 section 60(2)(a) says "the approved form (if any)", and whether a form was approved since was not checked. The questions this spec quotes are those of Schedule 2, and the user guide is read for what its words mean.
- **The reporting year is the supervisor's choice.** Section 60(3) leaves the time to the supervisor, and the year from 1 July to 30 June is on its page, not in the Act. So `to` is a parameter and 30 June a starting value of a form.
- **The platform keeps no day of a closure and none of a disabling.** An Account has a status and the time of its last write, and so has a person. A register cannot say "closed since", and R5 cannot check `endedOn` against a closure. A firm that wants the day types it, in the end and in its note.
- **A Customer from before the gate has no approved record and may have left.** The register lists them with "No due diligence record", their account and, once stated, their end. What a firm owes for them is the firm's question, as roadmap Q5 says.
- **A Customer who was declined is in the counts.** A person who was typed in and never taken on is a Customer on the platform until a TenantAdmin states an end, and is among "with neither" in the year. A firm that wants them out states the end on the day of the decline.
- **A customer of the form is not always one Customer of the platform.** A Customer is one login, and joint holders are not built (roadmap Q3; function-plan §7). A firm that took a couple on as two Customers counts two, and one that took them on as one counts one.
- **The mark "PEP" is wider than a match of the Customer.** A beneficial owner who is a match marks the Customer, as the form asks. A named beneficiary is screened only when a TenantAdmin asks (due-diligence-screening R11), so "for the benefit of a PEP" is counted only where the firm looked.
- **"Trust or vehicle" follows what a person named.** A company that holds one family's assets is counted only when its record names the circumstance `PersonalAssetVehicle`; the platform does not judge that a company is one (due-diligence-entities R26).
- **A register is a stored copy.** Its PDF names every Customer with a rating and stays in the report store while its execution does, and "result retention" is still open in [reports.md](reports.md). A firm that schedules it each month keeps twelve of them a year. KY16 has to take them in, and until then the fewer are made the better: a yearly schedule is the form's starting value for that reason.
- **A file that was downloaded is outside the platform.** Section 54 speaks of "every copy". The row of R17 says that a copy left and for whom; getting it back or destroying it is the firm's.
- **The reason of a file may name a person.** "Notice of the supervisor" is harmless; "Police inquiry, Detective …" is not, and every holder of `due-diligence.file` reads it in the list of files made and on the next file. It is the one text of this spec that a careful firm words with care, as the reason of a restriction is (due-diligence-decision R38).
- **An alert in a file may show a payer who is not the Customer.** The detail of a `PayerName` alert holds a payer name and a masked account, as the alert does. A file is handed to people who may read the alert.
- **A file is not what a Customer may ask for.** A person may ask a firm for what it holds about them. A whole file holds what the firm thinks, and may hold what the law forbids telling them; the firm answers such a request from the Customer's own read and from the Customer Portal, and this slice adds nothing for it.
- **A file holds the particulars of people who are not the Customer.** The related parties of a company or a trust are in it, with their dates of birth and addresses. The firm collected them for due diligence (due-diligence-entities, on principle 3A), and a file for a supervisor is that purpose; a file for anyone else is the firm's to weigh.
- **Making a file reads everything once.** A record of ten years with thirty parties is some hundreds of rows and a PDF of a hundred pages; the copies are the weight, which is why they have a limit and the PDF has none.
- **`due-diligence.file` is the widest permission of the roadmap.** It reads through four others. KY15 has to decide whether a compliance role holds it, and a role that holds it without `suspicion-records.manage` still reads no suspicion record. It decided that the role holds it, with the four others, as one set ([compliance-role.md](compliance-role.md) R8; accepted 2026-12-17, landed 2026-12-17).
- **The four-eyes rule is not here.** One person states an end and one makes a file. Neither moves money, and the known issue of that rule does not grow.
- **The end of a relationship does not stop the daily checks.** A Customer who has left and is not Disabled is still checked for review reasons and screened again every 30 days, with a name and a date of birth sent to the provider. Disabling the Customer stops both. Whether an end should stop them by itself is a small change to two jobs, and it is in "Still open".

### Found while building

- **The day of the rich seed's end.** §9.1 first said that the seed's end is 40 days before the seed's day. The seed creates its Customers on the day it runs, and R5 takes no day before a Customer was created, so the end is on the seed's day (§9.1 says so now). The two Customers are the first rich-seed Customers by email that hold no open account; every active one of the seed holds an External account, so at every scale they are the two Disabled Customers, who hold none.
- **How the file reads what the routes give (R20).** The reader asks the handler of each route for its item, with the caller of the request and with no paging, and not through the request pipeline, whose validators cap a page at 100: the caller holds `due-diligence.file`, which only a role with the four permissions of R18 holds, so every part is there. The alerts are read through the view of the alert route and not its handler, so that the suspicion records that name an alert are never loaded (R19). Every reason of the record is read through `GET …/review/reasons`, since the review read lists the open ones only.
- **The words R21 to R31 leave to the builder.** A party is printed by the name the read gives, and a former party by the name of the latest submission that holds it. A party's unverified items read "Unverified: {name}: {items}", as a long name overflowed a label on the page. A copy reads "{content type}, {size} bytes, SHA-256 {hash}, uploaded {time} by {name}", with "; in the archive as {name}" or the sentence of R16 in an archive. The detail of a review reason is said in words (`The review day … came`, `The tax residency changed from … to …`, …), naming a verification by its number and a hit, an alert or a bank account by its id. The sentence (a) of R31 leaves out the full stop that ends a reason.
- **`copies` is read as a JSON value**, so that a value that is no boolean is refused at `errors.Copies` and not as a body that does not bind; `null` is taken as `false`.
- **The archive is built in memory** with `System.IO.Compression`: the limit of R16 holds what a request may hold. The copies the evidence read returns are numbered in the order of section 3 by one function, which the PDF and the archive both call.
- **The register's year of a Customer** reads the stored `Created` of the Customer and of the first Account, and the UTC day of the decision of the first approved submission; the shares of R40 are rounded by the largest remainder to one decimal place, so that they add up to 100.0. A Tenant with no Customer has five shares of 0.0.
- **The rows of the register's PDF** wrap within their column; the PDF was looked at with the rich seed (the file of the seed's approved trust, six pages, and of the Customer with the most submissions, three, four pages; and the register of the seeded firm, three pages; the seed has no trust with three submissions), and the footer of the file was kept to one line.
- **The commits differ from §12 in four places:** the mapping of each table landed with the behaviour that first reads it, not with the script; sections 1 to 9 of the file landed as one behaviour with two red commits (lines 6 to 8 of §12), as one builder writes them; the lines and the counts of the register's reader landed as one behaviour (lines 11 and 12); and the tests that nothing of a text reaches a log (line 14) were one commit, since they passed from the start.
- **Earlier tests that changed:** the tests that list every catalog report name the twelfth, and the counts and log lines of the demo seed's grants say twelve; the integration tests that delete their Tenants delete the Tenant's record keeping settings first, as they delete its monitoring settings.
- **The privacy tests of R19 and R55 passed from the start:** the commands print their ids only, and the file has no field for a suspicion record.

Still open, not this slice:

- The pages: the file, the list of files made and the end of a relationship in the Adviser Portal. `recordKeeping` in the Back Office is [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) (accepted and landed 2026-12-18)
- The end of retention, with every place that holds a copy (KY16)
- A statement of the end that the platform proposes when the last account closes (reports-roadmap F2)
- The review check and the repeated screening for a Customer whose relationship has ended and who is not Disabled
- `overdue` on the reads and on the Customers list, with a filter (point 9)
- The register as data, as rows in a file, and with a filter (point 14)
- The register of a past day (point 15)
- A file of some parts, and a file for another firm that relies on this one (KY14: [due-diligence-reliance.md](due-diligence-reliance.md), accepted and landed 2026-12-17; the reliance file)
- A file for the Customer, for a request under the Privacy Act
- The Transactions of a Customer in the same archive, as the Customer Transactions Report
- A count of new Customers by the channel they came through, which needs a field the platform does not hold
- The principal place of business of an entity, and an address abroad of a beneficial owner, for the mark "Overseas"
- Settings written by a TenantAdmin, and a compliance role that makes files (KY15). The role is specified: [compliance-role.md](compliance-role.md) (accepted 2026-12-17, landed 2026-12-17); settings written by a person of the firm are still open
- A notice to the people who have work to do
- A time zone of a Tenant: every day of this spec is a UTC day
- Result retention of report executions ([reports.md](reports.md) "Still open")

---

## 12. Suggested commits

The repository should build after each commit. Agents split each line into red then green.

1. The script `0091_due_diligence_file_and_register.sql` and the mapping of its tables.
2. The record keeping settings of a Tenant: the starting value, the tenant writes and reads.
3. The end of a relationship: state, withdraw, the list; who reads the notes.
4. `relationship` and `keepUntil` on the Customer item and list.
5. No account while an end is in force: the create, the reopen and the problem code.
6. The file as a PDF: the permission, the reader, the content of sections 1 and 2, and the record of a file made with its list.
7. The file, sections 3 to 5: parties and evidence, screening, review, with "overdue".
8. The file, sections 6 to 9; what is never in it.
9. The archive: the copies, their names, the recorded reads, a copy that cannot be read, the limit of the host.
10. The register: the catalog row, the grants, the parameters of a request and of a schedule.
11. The register reader: the lines, the reference submission and the marks.
12. The register reader: the year and the counts.
13. The register: the content, the PDF and the generator.
14. Nothing of a text in a log; the reads of a Customer and of an Adviser, unchanged.
15. The Adviser Portal: the form, the schedule form and the rows of the register (D132).
16. The rich seed, with the top-up run. Then the two PDFs looked at on a page, and the landing: the docs of §13.

---

## 13. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-12-16), and the rows marked "with the code" when it landed (2026-12-17). Each changed rule says that it is accepted and landed.

| Doc | Change |
| --- | --- |
| [kyc-roadmap.md](../roadmaps/kyc-roadmap.md) | §9 row 11 and KY11: its spec and what it decided. §8: Q14 is written as rules (R4 to R13, R56), and Q9 gains the rule ids for a file and the register. §10: the documents the item touches. §11: what was read again of S1, S15, S18 and S22, and that Schedule 2 of the regulations holds the form of the annual report. §1.2: the row "Nothing is purged, and nothing has a retention period". The candidates KY12 to KY16 were looked at again after the acceptance, in a change of the roadmap alone. With the code: §1.1 and §3, what the platform holds and does |
| [reports-roadmap.md](../roadmaps/reports-roadmap.md) | F2: "a definition of when a Customer stops being a client" has one, the end of the business relationship; the trigger at the last closure stays open |
| [reports.md](reports.md) | Intro, §6, §6.1, §7.1, a new §9.2j, §10, §12: a twelfth report `due-diligence-register`, scope `Tenant`, manual and scheduled, with no schedule period; twelve demo grants; its form on `/reports`. "Still open": result retention now has a reader, KY16. History row |
| [report-schedule-period.md](report-schedule-period.md) | R16: `due-diligence-register` among the reports that take no `period`. History row |
| [due-diligence-records.md](due-diligence-records.md), [due-diligence-evidence.md](due-diligence-evidence.md), [due-diligence-decision.md](due-diligence-decision.md), [due-diligence-enhanced.md](due-diligence-enhanced.md), [due-diligence-screening.md](due-diligence-screening.md), [due-diligence-review.md](due-diligence-review.md), [due-diligence-entities.md](due-diligence-entities.md), [due-diligence-identity-checks.md](due-diligence-identity-checks.md) | The rule "Nowhere else" of each (R27; R37; R45; R40; R56; R43; R46; R45): the due diligence file and the register are two more places, by R53 here. The rule "What stays" of each (R4; R39; R47; R41; R58; R45; R47; R47): the keep-until day is shown, and the removal is still KY16. "Still open" of each: the line that names KY11. No other rule changes. History row each |
| [due-diligence-evidence.md](due-diligence-evidence.md) | Also R34: an archive of a file writes a recorded read of the kind `Copy` for each copy it holds. R18: the setting `MaxArchiveBytes` |
| [due-diligence-decision.md](due-diligence-decision.md) | Also R26, R27: the check of an end runs before the restriction and the gate. §2 "Out" and "Found while writing": the end of a business relationship is a fact the platform stores since this spec; its start is still not |
| [due-diligence-review.md](due-diligence-review.md) | Also R7, R8 and §2 "Out": "overdue for review" has its rule and its setting here, and stops nothing. Point 16: a Disabled Customer is no longer the nearest fact to an end |
| [due-diligence-enhanced.md](due-diligence-enhanced.md) | Also R31, R38: the register reads the level and the circumstances; the Customer item still carries no level |
| [account-monitoring.md](account-monitoring.md) | R38, R39: a file prints the alerts of a Customer and their closings, and the register counts alerts; a suspicion record is in neither. R41 and "Still open": the keep-until day. History row |
| [accounts.md](accounts.md) | R6: a create or a reopen for a Customer with an end of the business relationship in force → 400 `business_relationship_ended`, before the restriction and the gate. History row |
| [custody-modes.md](custody-modes.md) | R4: the order of the checks of the handler that opens an account. History row |
| [account-closure.md](account-closure.md) | R3: the completion of the last closure states no end of the relationship; a TenantAdmin does. No rule changes. History row |
| [customers.md](customers.md) | "What belongs to a Customer besides the person": the ends of the business relationship and the files made. R18, §8.1: `relationship` on the item. R11: an end needs every account closed and no Disabled Customer. History row |
| [tenants.md](tenants.md) | A new rule, R30, for `recordKeeping`, and the item of §8.1. History row |
| [architecture.md](../architecture.md) | §9: the folder of the report; a file is made on `webapi`, in the request. No job and no queue. Change log |
| [deployment.md](../deployment.md) | The setting `DueDiligence:Documents:MaxArchiveBytes` of `webapi`. With the code |
| [api-design.md](../api-design.md) | §3.1: the permission. §4.2: the problem code. §6: the Customers row. §7.3: `recordKeeping`. §7.4: the routes, the items, the cases. §7.6: the refusal of an account. §7.8: the report. Change log. No code |
| [domain-model.md](../domain-model.md) | A new section §8.40: the end of a business relationship, the record of a file made and the record keeping settings. §4.1: the settings. §7: the line on KYC. §11: the catalog row. Change log |
| [database-design.md](../database-design.md) | §9: the script, not written yet. A new section §11.35 for the three tables and the row. Change log |
| [glossary.md](../glossary.md) | The five terms: accepted. "Due for review": "overdue" has its entry. "Due diligence record", "Customer", "Restriction (of a Customer)", "Report", "Suspicion record": one clause each |
| [known-issues/request-log-prints-record-requests.md](../known-issues/request-log-prints-record-requests.md) | "Why it matters now": the commands of this slice |
| [known-issues/four-eyes-rule-separates-accounts.md](../known-issues/four-eyes-rule-separates-accounts.md) | None: a statement of an end and a file are not under the rule |
| [adviser-portal-reports.md](../adviser-portal/adviser-portal-reports.md) | A new row D132: the form, the schedule form and the rows of the Due Diligence Register. "Cron presets": a fourth preset, "Yearly, on 1 July" (`0 2 1 7 *` at 02:00), offered for this report only. Backend prerequisites: a twelfth seeded report and its PublicId. Tests and "Still open" |
| [adviser-portal-due-diligence.md](../adviser-portal/adviser-portal-due-diligence.md) | "Still open": the file has its routes, and its button, the list of files made and the end of a relationship are for the portal spec that follows. No rule changes |
| [customer-portal-due-diligence.md](../customer-portal/customer-portal-due-diligence.md) | None: no read of a Customer changes (R54) |
| [bff-adviser-portal.md](bff-adviser-portal.md), [bff-customer-portal.md](bff-customer-portal.md) | The route tables: the routes of an end and of a file under the prefix `/users`, with "no page calls it yet"; for the Customer Portal, that `webapi` answers 403. No allow-list change |
| [demo-tenant-seed.md](demo-tenant-seed.md) | R8: a twelfth grant. With the code |
| [rich-demo-seed.md](rich-demo-seed.md), [rich-seed-outside-development.md](rich-seed-outside-development.md) | With the code. rich-demo-seed: a rule for the two ends, R4 for the top-up run, §9 for the coverage. The other: one line |
| [smoke-test.md](../smoke-test.md), [simulator.md](simulator.md) | None |
| [adr/0013-roles-authorization-single-user-table.md](../adr/0013-roles-authorization-single-user-table.md), [adr/0017-background-worker.md](../adr/0017-background-worker.md) | None: the table of permissions is in api-design, and no job is added |
| [function-plan.md](../function-plan.md) | §7, the row "KYC / AML": the spec is accepted and not built; the row "NZ regulation and record retention" points to it. With the code: §3, §6 and §7, what is built, and twelve catalog reports |
| [features/README.md](README.md), [README.md](../README.md), [index.md](../index.md) | Status: KY11 accepted. "Current work" of the README names this spec as open |

---

## 14. Where the code and its tests are

| Part | Code | Tests |
| --- | --- | --- |
| Tables and mapping (§6) | `database/schema/0091_due_diligence_file_and_register.sql`; `src/Infrastructure/Data/Configurations/DueDiligenceRecordConfiguration.cs` (`BusinessRelationshipEndConfiguration`, `DueDiligenceFileExportConfiguration`), `TenantConfiguration.cs`; `src/Infrastructure/Data/ApplicationDbContext.cs` | integration `AppliedSchema/DueDiligenceFileAndRegisterSchemaTests.cs`, `AppliedSchema/TenantCompositeKeysSchemaTests.cs`, `AppliedSchema/ReportsSchemaTests.cs` |
| The record keeping settings (R9, R11 to R13) | `src/Domain/DueDiligence/RecordKeepingSettings.cs`; `src/Domain/Entities/Tenant.cs`, `TenantRecordKeepingSettings.cs`; `src/Application/Tenants/RecordKeepingRule.cs`, `TenantDto.cs`, `CreateTenant.cs`, `UpdateTenant.cs` | unit `Entities/TenantRecordKeepingSettingsTests.cs`; functional `Tenants/TenantRecordKeepingSettingsTests.cs` |
| The end of a business relationship (R4 to R6, R10) | `src/Domain/Entities/BusinessRelationshipEnd.cs`; `src/Application/Users/RelationshipEnds/RelationshipEndCommands.cs`, `BusinessRelationships.cs`; `src/Web/Endpoints/RelationshipEnds.cs` | unit `Entities/BusinessRelationshipEndTests.cs`, `Users/RelationshipEndValidatorTests.cs`; functional `Users/RelationshipEndTests.cs` (with `RelationshipHttp.cs`) |
| `relationship` on the Customer item (R9, R10) | `src/Application/Users/CustomerDto.cs`, `CustomerStates.cs`, `GetCustomers.cs`, `GetCustomerById.cs` | functional `Users/CustomerRelationshipTests.cs` |
| No account while an end is in force (R7, R8) | `src/Application/Common/Exceptions/BusinessRelationshipEndedException.cs`; `BusinessRelationships.EnsureNotEndedAsync`; `src/Application/Accounts/Commands/CreateAccount/CreateAccount.cs`, `ReopenAccount/ReopenAccount.cs` | functional `Accounts/RelationshipEndedAccountTests.cs` |
| The file (R1, R14 to R31) | `src/Domain/Entities/DueDiligenceFileExport.cs`; `src/Application/DueDiligence/File/` (`MakeDueDiligenceFile.cs`, `GetDueDiligenceFileExports.cs`, `DueDiligenceFileReader.cs`, `DueDiligenceFileItems.cs`, `DueDiligenceFile.cs`, `DueDiligenceFileContent.cs`, `DueDiligenceFilePdf.cs`, `DueDiligenceFileArchive.cs`); `src/Application/DueDiligence/IdentityDocumentStorageOptions.cs`; `src/Application/Common/Security/Policies.cs`, `RolePermissions.cs`; `src/Web/Endpoints/DueDiligenceFiles.cs`, `DependencyInjection.cs` | unit `DueDiligence/DueDiligenceFileTests.cs`, `DueDiligenceFileSectionsTests.cs` (with `DueDiligenceFileFixture.cs`), `MakeDueDiligenceFileValidatorTests.cs`, `Common/Security/RolePermissionsTests.cs`; functional `DueDiligence/DueDiligenceFileTests.cs`, `DueDiligenceFileArchiveTests.cs`, `DocumentStoreHostingTests.cs` (with `FileHttp.cs`) |
| The register (R32 to R48) | `src/Application/Reports/DueDiligenceRegister/` (`DueDiligenceRegisterBinder.cs`, `DueDiligenceRegisterReportRequests.cs`, `DueDiligenceRegisterReader.cs`, `DueDiligenceRegisterRead.cs`, `DueDiligenceRegisterReport.cs`, `DueDiligenceRegisterContent.cs`, `DueDiligenceRegisterPdf.cs`, `DueDiligenceRegisterReportGenerator.cs`); `src/Application/Reports/ReportServices.cs` | unit `Reports/DueDiligenceRegisterBinderTests.cs`, `Reports/DueDiligenceRegisterReportTests.cs`; functional `Reports/DueDiligenceRegister/RequestDueDiligenceRegisterReportTests.cs`, `DueDiligenceRegisterReaderTests.cs`, `GenerateDueDiligenceRegisterReportTests.cs` (with `RegisterReportHttp.cs`) |
| Privacy (R19, R53 to R55) | the `ToString()` of the command classes | functional `DueDiligence/DueDiligenceFilePrivacyTests.cs` |
| Adviser Portal (R49, R50) | `src/AdviserPortal/src/features/reports/DueDiligenceRegisterGenerate.tsx`, `ReportsPage.tsx`, `ReportSchedules.tsx`, `ReportHistory.tsx`, `cron.ts`, `reportLabels.ts` | `ReportsPage.test.tsx` (D132), `cron.test.ts` |
| Seeds (R52, §9.1) | `src/Infrastructure/Data/DemoCatalog.cs`; `src/Infrastructure/Data/RichSeeding/RichSeedDueDiligence.RelationshipEnds.cs`, `RichSeedDueDiligence.cs`, `RichSeed.cs`; `tests/Application.FunctionalTests/FunctionalTestSetup.cs` (the catalog row) | integration `AppliedSchema/TestSeedReportsTests.cs`, `DemoTenantSeedTests.cs`; functional `RichSeed/RichSeedDueDiligenceChecks.cs` in `RichSeedWholeRunTests.cs` |

---

## 15. History

| Date | With | Change here |
| --- | --- | --- |
| 2026-12-17 | [compliance-role.md](compliance-role.md) | R1, R2, R10, R18: a holder of `due-diligence.file` where the spec says a TenantAdmin; the read of the ends also with `due-diligence.manage`. R33: the register takes `due-diligence.register` in the place of `reports.tenant.*`. §2 "Out", "Found while writing" and "Still open". Accepted, not landed |
| 2026-12-17 | [compliance-role.md](compliance-role.md) | The row above landed as written. A request, a schedule, a list, a read and a download of the register ask `due-diligence.register`; a row of it answers 404 to a caller of the Tenant without that permission. No rule changed |
| 2026-12-17 | [due-diligence-reliance.md](due-diligence-reliance.md) | R17: the form, the arrangement and `requestedOn` of a row. R18: the reliance file is a document of its own. R25, R30: what sections 3 and 8 print of reliance. R37, R41, R45, R47, R48: the mark `reliance`, two counts and a sentence in the register. R53: a third document. §2 "Out" and "Still open": KY14 has its spec. Accepted, not landed |
| 2026-12-17 | [due-diligence-reliance.md](due-diligence-reliance.md) | The row above landed as written. No rule changed |
| 2026-12-18 | [adviser-portal-due-diligence-file.md](../adviser-portal/adviser-portal-due-diligence-file.md) | §9: the pages are that file, and the actions of an end are on the tab. Accepted, not landed |
| 2026-12-18 | [adviser-portal-due-diligence-file.md](../adviser-portal/adviser-portal-due-diligence-file.md) | The staff pages landed. §9: the bullets of the pages until then are a paragraph of what the pages do now. No rule changed |
| 2026-12-18 | [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) | R51 and "Still open": the Back Office writes `recordKeeping` on the page of that file. No rule changed. Accepted, not landed |
| 2026-12-18 | [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) | The row above landed as written. No rule changed |
| 2026-12-28 | [fund-tax-statements.md](fund-tax-statements.md) | R19: an IRD number is never in a file. Accepted 2026-12-28, landed 2026-12-28 |
