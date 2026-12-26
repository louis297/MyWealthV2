---
title: "Advice document"
status: accepted
language: en
owner: ""
created: 2026-12-23
last_updated: 2026-12-26
related:
  - ../roadmaps/advice-roadmap.md
  - ../roadmaps/reports-roadmap.md
  - ../function-plan.md
  - ../future-plans.md
  - advice-records.md
  - advice-disclosure.md
  - advice-assignments.md
  - fact-finds.md
  - risk-profiles.md
  - portfolio-purpose.md
  - reports.md
  - report-batches.md
  - trade-confirmation.md
  - customer-statement.md
  - advisory-fee-accrual.md
  - trade-fees.md
  - net-worth.md
  - outbox.md
  - compliance-role.md
  - demo-tenant-seed.md
  - rich-demo-seed.md
  - bff-adviser-portal.md
  - bff-customer-portal.md
  - ../adviser-portal/adviser-portal-advice-records.md
  - ../adviser-portal/adviser-portal-reports.md
  - ../customer-portal/customer-portal-advice.md
  - ../customer-portal/customer-portal.md
  - ../adr/0017-background-worker.md
  - ../adr/0018-transactional-outbox.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../glossary.md
  - fund-dealing.md
---

# Advice document

Item **AD8** of [advice-roadmap.md](../roadmaps/advice-roadmap.md), step 8 of its §9: "the advice document". It writes the roadmap's **Q18** as rules, and answers the four points of the item's "Also decide". It builds on [advice-records.md](advice-records.md) (AD4; landed 2026-12-23), whose give it listens to, on [advice-disclosure.md](advice-disclosure.md) (AD7; accepted and landed 2026-12-23), whose texts it prints, and on the report made by an event of [trade-confirmation.md](trade-confirmation.md).

Today a Customer reads the advice they were given on a page of the Customer Portal. They have nothing to keep: no file that says what the firm advised on that day, what it rested on, what it costs and who the firm is. The firm has the record, and no paper of it.

This slice adds a thirteenth catalog report, the **Advice Document**: a PDF that the platform makes by itself when a person gives an advice record. It prints the record as it was given: what the advice covers, each recommendation with its reasons and its risks, what the advice rests on, what following it costs, and the firm's disclosure. It is made once, stored for good, and never changed. The firm reads it from the advice record, and the Customer downloads it from the page of that record.

It is the second report made by an event, and the first that is made for every Customer: no person turns it on for one.

New: the catalog row `customer-advice-document` (one script); the domain event `AdviceRecordGiven`; two routes (§8); `document` on the item and the lists of an advice record; a line on the page of a record in the Adviser Portal and a link in the Customer Portal; one glossary term. The seeds grant thirteen reports. No table, column, permission, problem code, setting, queue or AppHost resource. No change to the Back Office.

**Status is `accepted` (2026-12-23), landed 2026-12-23.** It is a build contract. Where the code and its tests are: §12. The twenty-two points of §11 were confirmed as recommended on 2026-12-23. The docs listed in §13 were changed with the acceptance; the parts marked "with the code" changed when it landed. It was built after [advice-disclosure.md](advice-disclosure.md) had landed.

Nothing in this spec claims that an advice document is a document the law asks for, that advice which it prints is suitable, or that a Customer who can download it was given anything (roadmap P1, P6). It prints what people of the firm wrote and what the platform kept.

---

## 1. Summary

| | Today | After this slice |
| --- | --- | --- |
| A document of advice | None. The Customer reads a page | An **advice document**, a PDF for each advice record that is given (R1, R6) |
| Who gets one | — | Every Customer of a Tenant the report is granted to. No person turns it on for a Customer (R6, R8) |
| When it is made | — | When the give is delivered to the `worker`, seconds after it. A give never waits for it (R3, R5) |
| One give, one document | — | An event key on the execution, `{adviceRecordId}:Document` (R7) |
| A record given before this slice, or before the grant | — | Has no document until a person asks for it, once (R9, R12) |
| A document that failed | — | A holder of `advice.manage` has it made, or a TenantAdmin has it made again (R9, R10) |
| What it prints | — | The record as it was given, the fact find it rests on, the fees of the given day, and the firm's disclosure as it was on that day (R19 to R28) |
| A record that is replaced | — | Its document stays. The later record has a document of its own (R13) |
| A record that is withdrawn | — | The file stays, the firm still reads it, and the Customer no longer can (R13, R32) |
| Where the firm finds it | — | On the advice record: `document` on the item and on a line of the lists (R31) |
| Where the Customer finds it | — | On the page of the record; one route gives the file (R32) |
| A disclosure line | Written by a person | Still written by a person. The document writes none (R34) |

The rule that distinguishes this slice: the document adds nothing to the advice. Every word and every figure in it is a field that a person wrote or that the platform kept when the record was given. A document made a year later prints the same advice.

### 1.1 Worked example

The firm and the Customer of [advice-records.md](advice-records.md) §1.1 and [advice-disclosure.md](advice-disclosure.md) §1.1: Riley Chen, of the Adviser Alex Adviser. The firm's Tenant has the report granted. Its disclosure statement has version 1, written on 2026-12-21.

| Time (UTC) | What happens |
| --- | --- |
| 2026-12-29 03:20:00 | Alex gives the record "Investing your savings for retirement", `givenOn` 2026-12-29, by email. The give keeps what advice-records R27 lists, and stores an `AdviceRecordGiven` event in the outbox, in the same database transaction (R5) |
| 03:20:08 | The outbox job delivers the event. The handler finds the record `Given` and stores an execution of `customer-advice-document` with the trigger kind `Event`, the event key `{adviceRecordId}:Document` and the snapshot `{ customerId, adviceRecordId }`, and queues its job (R6, R7) |
| 03:20:10 | The report job makes the PDF |

The document has seven parts (R19 to R28): A record that keeps a goal projection has one more, 4a, "What this may lead to" (R43; accepted and landed 2026-12-23).

| Part | What it prints for Riley |
| --- | --- |
| Header | The firm block; "Advice Document"; "Investing your savings for retirement"; "For: Riley Chen"; "Given on 2026-12-29, by email, by Alex Adviser"; "Your adviser: Alex Adviser"; a reference |
| 1. What this advice covers | The scope, its limits, and "We explained this to you on 2026-12-23." |
| 2. What we recommend | "1. A new account: put this account into the portfolio Growth 80/20." The portfolio as it was: its description, its objective, its target lines and its asset mix with the growth share of 80. "Our firm lists this portfolio for your risk profile (Growth)." Then the reasons, the benefits, the risks, the alternatives, and the goal it serves, "Retire at 65" |
| 3. Other advice | "Keep three months of spending at the bank, …" |
| 4. What this advice rests on | Version 1 of the fact find: the lines of the financial situation with their sums, what Riley can put aside, the needs, the experience and the goal, each with the day Riley said it. The risk profile Growth with its description, from the answers of 2026-12-23. The net worth as it was recorded at the give |
| 5. What it costs | The advisory fee schedule of 2026-12-29 for NZD, and the trade fee schedule of that day, each as a small table |
| 6. About {firm} | Each section of the disclosure statement, version 1, that has a text, under its own heading; "Alex Adviser is a financial adviser and gives advice on behalf of {firm}." |
| 7. About this document | Four statements, among them "This is a record of the advice {firm} gave you. It is not new advice." |

| Who asks | Request | Answer |
| --- | --- | --- |
| Alex | The read of the record, a few seconds after the give | `"document": { "executionId": "…", "status": "Succeeded" }` (R31) |
| Alex | `GET /reports/executions/{executionId}/download` | 200, the PDF. The report takes `advice.read` on the report routes (R2) |
| Riley, in the Customer Portal's session | The read of the record; then `GET /users/me/advice-records/{adviceRecordId}/document` | `"document": { "madeAt": "2026-12-29T03:20:10Z" }`; 200, the PDF (R32) |
| Riley | `GET /reports/executions/{executionId}/download` | 404. A Customer does not read this report on the report routes (R2, R33) |
| A ComplianceOfficer of the Tenant | The same download | 200 |
| Adviser B, who is not Riley's Adviser | The same download | 404 |
| Alex, for a record that was given on 2026-12-23, before this slice | The read; then `POST …/advice-records/{adviceRecordId}/document` | `"document": null`; 202 `{ "id" }`. The document prints the record as it was given on 2026-12-23 (R9, R18) |
| Alex | The same `POST` again | 400 `errors.Status`: the document exists or is being made (R9) |
| The outbox | Delivers the event of 03:20:00 a second time | The handler finds an execution with the key and stores nothing (R7) |
| A SystemAdmin, in March 2027 | Writes version 2 of the disclosure statement | Riley's document is the file of December, unchanged (R14) |
| Alex, in November 2027 | Gives a record that replaces the one of 2026 | A second document. The first stays, and Riley downloads both (R13) |
| Alex | Withdraws a record that was given under the wrong Customer | The file stays and Alex still downloads it. That Customer's read of the record answers 404, and so does the route of its document (R13, R32) |
| Alex, in a Tenant the report is not granted to | `give`; the read | 204, as today. `"document": null`: the handler stored nothing (R6) |
| A TenantAdmin | `GET /users/customers/{id}/automatic-reports` | As today. The advice document is not in the list: it has no choice (R8) |
| Anyone | A save, a decision, an assign, a disclosure line | As today. None of them makes or changes a document |

What the example shows:

- **Nobody asks for it.** The give does.
- **A give does not wait.** The record is given whether or not a file can be made.
- **It is a print of what was kept.** The portfolio, the fact find, the fees and the disclosure are those of the given day, whenever the file is made.
- **The Customer's access follows the record.** A record the Customer reads has a document the Customer reads, and no other.

---

## 2. Scope

**In**

- Domain: the event `AdviceRecordGiven`, raised by `AdviceRecord`.
- Application: the handler of the event; the request side and the event side of the report; its generator, with its content and its PDF; the command that makes a document by hand; the Customer's own read of the file; `document` on the reads of an advice record; the event side of a report says whether it reads the choice of a Customer (R8); the report's own permission on the report routes (R2).
- Database: one script, for the catalog row.
- HTTP: the two routes of §8; `document` on routes that exist.
- Adviser Portal: the line "Document" on the page of a record. Customer Portal: the link on the page of a record.
- Infrastructure: `webapi --seed-demo` and `TestSeed` grant the report (R38).
- Tests: §10, with the cross-tenant 404 and a two-tenant test that an event of one Tenant stores no execution in the other.

**Out**

- A document that a person asks for by a request, a schedule or a batch (R1). The one route of R9 makes the document of one given record that has none.
- A document of a record in preparation: a draft, a preview or a proof. A record is printed when it is given.
- A document that is made again because something changed: a decision, a replacement, a withdrawal, a new version of the disclosure statement, a new fee schedule or a new name (R14).
- A notice that a record was withdrawn or replaced, as a second document (point 9).
- The decision of the Customer in the document. It comes after the give; the record holds it (advice-records R32).
- The working out of a projection of a goal. The document prints the ones that the record keeps ([goal-projections.md](goal-projections.md); accepted and landed 2026-12-23; R43).
- The answers of the risk questionnaire, the score and the ceiling. The Customer reads the assessment in the portal (risk-profiles R31).
- The firm's notes about its own conduct, `conduct` and `understanding` (advice-records R15, R40).
- A disclosure line written by the platform (R34), and sending the document: an email, a notice, or a mark that the Customer opened it (reports-roadmap F1; roadmap §7).
- The Customer's tick that they read the document (AD11).
- A signature, and a place to sign.
- A choice of on or off for a Customer (R8), and a setting of the Tenant that turns the document off. A firm that does not want it has no grant.
- A grant for every Tenant by the script. A report is granted to a Tenant by a SystemAdmin, as every report is (reports §5).
- A text of the firm in the document that is not in the record, the firm details or the disclosure statement: a letter, a covering note, a footer of the firm's own.
- A logo, a language other than English, a file format other than PDF.
- The investment proposal of a discretionary service (AD12), and a statement that the document is one.
- A purge of old files (reports §6.3), and a store of its own for this file (point 17).
- A change to how a record is written, given, decided on, replaced or withdrawn.
- The Back Office.

---

## 3. Stories

1. As a Customer I download, from the page of the advice I was given, a document that says what the firm advised me, why, what can go wrong, what it rests on, what it costs and who the firm is.
2. As a Customer I find that the document of advice I got a year ago still says what it said then, although my portfolio, the fees and the firm's texts have changed.
3. As an Adviser I give a record and find its document on the record a moment later, without asking for it.
4. As an Adviser I see that a document could not be made, and I have it made.
5. As an Adviser I have the document made for a record that I gave before my firm had the report.
6. As a TenantAdmin or a ComplianceOfficer I open the document of any advice record of my firm, and I read what the Customer was given.
7. As a firm I know that a record given under the wrong Customer, once it is withdrawn, can no longer be downloaded by that Customer.
8. As the platform I take a give whether or not a document can be made for it, and I make each document once however often its event is delivered.
9. As an operator I know that the files are made for the advice a person gave, one per record, and not in bulk by a schedule.
10. As the author of the next item I find a document with a place for the projection of a goal (AD9).

---

## 4. Rules

### 4.1 The report in the catalog

| ID | Rule |
| --- | --- |
| R1 | **Catalog row.** Code `customer-advice-document`, PublicId `b84d2f17-5c3a-4e69-9a0d-7f1c6e2b3d45`, name "Advice Document", function "The advice a firm gave a Customer, as a document: what it covers, each recommendation with its reasons and risks, what it rests on, what it costs and the firm's disclosure.", scope `Customer`, allowed triggers `["event"]`, active. It has no request by hand, no schedule and no batch: `POST /reports/request`, `POST /reports/schedules` and `POST /reports/batches` with its id → 404, because the trigger is not allowed (reports R3). A Tenant uses it only when it is granted (reports §5). |
| R2 | **Access.** No new permission. On the report routes the report names a permission of its own, `advice.read`, which stands in the place of `reports.customer.read` (reports R6): `GET /reports` lists the report to a holder of `advice.read`, and an execution of it is listed, read and downloaded by a holder of `advice.read` in the scope of the Customer routes (customers R17; compliance-role R11): a TenantAdmin and a ComplianceOfficer for the Customers of the Tenant, an Adviser for the Customers assigned to them. A Customer holds no `advice.read`, so no report route gives a Customer this report or an execution of it: 404 on `GET /reports/executions/{id}` and on its download, and no row in a list. A Customer reads the document of an own record on `GET /users/me/advice-records/{adviceRecordId}/document`, with `users.me` (R32). `POST /users/customers/{customerId}/advice-records/{adviceRecordId}/document` takes `advice.manage`, with the scope and the 404s of the advice record routes (advice-records R1). `POST /reports/executions/{id}/retry` keeps `reports.tenant.create` (trade-confirmation R27). Missing or dead Bearer → 401, never 302. An execution of another Tenant, a Customer outside the caller's scope, and an id that is no execution → 404, not 403. Every `{id}` in a path and every JSON `id` is a PublicId. |
| R3 | **A give does not wait.** A record is given as today (advice-records R25 to R29), whether the report is granted or not, and whether a file can be made or not. The only thing added to the database transaction of a give is the stored event (R5). No rule of this slice can refuse or delay a give, a decision, a replacement or a withdrawal. |
| R4 | **Stored once** (roadmap Q18). The document of a record is one file, made once by the report pipeline and kept for good (reports §6.3). No read makes a document, and no read makes one again. The file is what was made, and the given record is what it was made from. |

### 4.2 From a give to a document

| ID | Rule |
| --- | --- |
| R5 | **The event.** `AdviceRecordGiven` is raised by the `AdviceRecord` when it becomes `Given`. It carries three values and no entity: `TenantId`, the PublicId of the record, and `OccurredAt`, the platform time. It is stored in the outbox in the database transaction of the give (outbox R1), with its Tenant in the column. A save, a discard, a decision, a replacement and a withdrawal raise nothing. This amends advice-records R47, which says that no write raises an event. |
| R6 | **The handler.** When `AdviceRecordGiven` is handled on the `worker`, the handler reads the record. The document is made when the record is `Given` at that moment: a record that was withdrawn between the give and the delivery gets none. The Customer of the document is the Customer of the record, whatever their status. The handler hands the Customer, the snapshot and the event key to the service that stores an execution for an event (trade-confirmation R6), which stores one when the report is active, is granted to the Tenant and allows the trigger `event`. Otherwise it stores nothing and the event is done: nothing records that a document was not made. The choice of a Customer is not asked for (R8). |
| R7 | **Event key, snapshot, and once.** The event key is the PublicId of the record, a colon and `Document`: `{adviceRecordId}:Document`. The snapshot is `{ "customerId": "uuid", "adviceRecordId": "uuid" }`; `customerId` is there so that the `customerId` filter of executions works (reports R18). Among the executions of a Tenant and a report that are not `Failed`, an event key is unique (trade-confirmation R7), so an event that is delivered twice, and an event that meets a document a person asked for, make one document. |
| R8 | **No choice per Customer.** The advice document is not an automatic report of a Customer (report-batches R31): it is made for every Customer of a Tenant that has the grant, and nobody turns it on or off for one. `GET /users/customers/{id}/automatic-reports` does not list it, and `PUT /users/customers/{id}/automatic-reports/{reportId}` with its id → 404. The event side of a report says whether the report reads the choice: the trade confirmation does, and this report does not. The rule of report-batches R35 is about volume, a report that is made again and again without anyone asking. This one is made once for each piece of advice that a person gave (the item's "Also decide"). The Unit Confirmation reads no choice either ([fund-dealing.md](fund-dealing.md) R38; accepted 2026-12-26, landed 2026-12-26). |
| R9 | **Made by a person.** `POST /users/customers/{customerId}/advice-records/{adviceRecordId}/document` → 202 `{ "id" }`, the id of a new execution with the snapshot and the event key of R7, the trigger kind `Event` and the caller as the person who triggered it; its job is queued. It takes no body. It is for a given record that has no document: a record that was given before this slice or before the Tenant had the grant, a record whose event was never delivered, and a record whose document failed. Refusals, each 400 `errors.Status`: the record is in preparation → `The advice record is not given.`; it is withdrawn → `The advice record was withdrawn.`; an execution with its key is not `Failed` → `The document of this advice record exists or is being made.`; the report is not active or not granted to the Tenant → `The advice document is not available to this firm.` A replaced record is taken as any other given record. There is no limit on the number of tries after a failure. No text of a record can make every try fail: a character that the fonts do not have prints as a small box with a question mark (reports §9.3). |
| R10 | **Made again by a TenantAdmin.** `POST /reports/executions/{id}/retry` makes a `Failed` execution of this report again, as it does for the trade confirmation (trade-confirmation R27), with the report's own check: the record is withdrawn → 400 `errors.Status`, `This advice record was withdrawn.` The route of R9 does the same for a holder of `advice.manage`, by the record. |
| R11 | **A handler that fails.** A handler that throws is the outbox's: the message is tried again, five times, and is then dead-lettered (outbox §11). A dead-lettered event makes no document, and nothing tells anyone. The record then reads `"document": null`, and a person makes the document (R9). The handler does not throw for a document that is not to be made (R6). |
| R12 | **The records given before.** The script makes no document, and no job looks for given records without one. A record that was given before this slice lands reads `"document": null` until a person asks (R9). Its document prints what the record kept, so it reads as it would have on the given day, apart from what R18 names. |
| R13 | **Replaced and withdrawn.** A record that is replaced keeps its document, and the later record gets one of its own when it is given; each prints its own record, and the later one names the earlier (R20). A record that is withdrawn keeps its file: it was made, and the firm reads what the wrong Customer could read. No second document says that a record was withdrawn or replaced. After a withdrawal no new document is made for the record (R9, R10), and the Customer no longer reads the one that exists (R32). |
| R14 | **Never changed.** An execution that has ended does not change, and neither does its file (report-schedule-period R19). Nothing that happens after the give makes a document again: not a decision, a new version of the disclosure statement or of an adviser statement, a new fee schedule, new firm details, a new name of a person, or a change of a portfolio. |

### 4.3 Generation

| ID | Rule |
| --- | --- |
| R15 | **What is read.** The generator takes the platform time as `readAt` and reads: (a) the advice record, as its staff item gives it (advice-records R37), with everything the give kept; (b) the version of the fact find that the record names, as its read gives it, with `missing` and the sums of its lines (advice-records R41), or none; (c) the name and the firm details of the Tenant (customer-statement R29 to R31) and the name of the Customer, as they are at `readAt`; (d) for each currency of the Tenant, the advisory fee schedule that applies on `givenOn` (advisory-fee-accrual R4), and for each quote currency the trade fee schedule whose `effectiveFrom` is the latest on or before `givenOn` (trade-fees R5, R7); (e) the version of the disclosure statement that is looked at as of `givenOn` (advice-disclosure R29) among those written at or before `givenAt`, with its texts; (f) the version of the adviser statement, chosen in the same way, of the person the record keeps as the Adviser (advice-records R27), when that person is an Adviser. It reads no price, no valuation, no balance, no assessment answer, no decision and no disclosure line. The projections it prints are part of (a) (R43). |
| R16 | **Refusals.** Each ends the execution `Failed` with the failure kind `Refused` and the message, and writes no file (report-batches R15): the record is not found in the Tenant, or its Customer is not the Customer of the snapshot → `The advice record of this document was not found.`; the record is `InPreparation` → `This advice record is not given.`; the record is `Withdrawn` → `This advice record was withdrawn.` The first two cannot happen to an execution the handler or the route of R9 made; they are the checks every generator makes again (reports §2). |
| R17 | **No figure is formed.** Every amount, weight, percentage and date the document prints is a field of what R15 reads: a kept field of the record, a field of the fact find version or a sum its read gives, a field of a schedule. The generator adds nothing up, works out no fee for a sum of money, and projects nothing (roadmap P8). A goal projection that it prints was worked out at the give, and every figure of it is a kept field of the record ([goal-projections.md](goal-projections.md) R36; accepted and landed 2026-12-23). |
| R18 | **Repeatable.** The record, the fact find version, a fee schedule in effect and a version of a statement never change (advice-records R31, R28; advisory-fee-accrual R7; advice-disclosure R5, R13). A version of a statement that was written after the give is not read, also when it was written on the given day (R15). So a document that is made later, or made after a failure, has the same content as one made at the give, apart from what is read at `readAt`: its generation time, the firm block, the name of the Customer, and the name and currency of an account that a recommendation is about, which the record does not keep. Two more can differ. A trade fee schedule that was still pending on the given day can have been changed since (R26). And "What this changes" is printed only while the earlier record is given (R20); since 2026-12-24 a replaced record is not withdrawn (advice-records R35), so only a pair from before that day can lose the part. |

### 4.4 What the PDF prints

The PDF is built in code with QuestPDF, A4 portrait with margins of 30 points, in the body size, the heading sizes, the firm block and the footer of the trade confirmation (trade-confirmation §4.5). It is a document of several pages. The words of each sentence and label are those of this section, and the words for a kind of line, an importance, an action and a channel are those of the Customer Portal ([customer-portal-advice.md](../customer-portal/customer-portal-advice.md), "Dates and words"). `{firm}` is the first line of the firm block. A part whose content is empty is left out with its heading, unless its rule gives a sentence for that case. The measures were settled on pages drawn from seeded data ([reports-roadmap.md](../roadmaps/reports-roadmap.md) P9): the title is 18 points bold; the heading of a part is 14 points bold with a rule under it; the subject line and the heading inside a part are 12 points bold; the head of a table is 9 points bold; the body is 10 points; the footer is 8.5 points. Lines of a part stand 4 points apart, with 14 points more before a part, 8 before a heading, 4 before a label and 8 before a closing sentence. A heading is never the last line of a page.

| ID | Rule |
| --- | --- |
| R19 | **Header and footer.** The header: the firm block (customer-statement R31); the title "Advice Document"; the `title` of the record; "For: {name of the Customer}"; "Given on {givenOn}, {channel}, by {given.by.name}"; "Your adviser: {given.adviser.name}"; "Reference: {reference}", the first 8 characters of the PublicId of the record; "Generated: {time} (UTC)". The footer on every page: the name of the Customer, "Advice Document" with the reference, and "Page {n} of {m}". |
| R20 | **Part 1, "What this advice covers".** `scope.text`. Under "What it does not cover": `scope.limits`, when it is set. Then "We explained this to you on {scope.explainedOn}." When the record replaces one that the Customer reads: under "What this changes", "This advice replaces our advice "{title}" of {givenOn of the earlier record}." and `changeFromEarlier`. |
| R21 | **Part 2, "What we recommend".** One block for each recommendation, numbered in the order of the record. Its first line: the account, as "{name} ({currency})" or "A new account", and the action in words, with the name of the portfolio for `Assign` and `Change`, and the name of the portfolio the account followed for `Keep`, `Change` and `Remove`. Then, when the recommendation has a portfolio, "The portfolio as it was on {givenOn}": its description and its objective when set; a table of its target lines with the symbol, the name and the weight; a table of its asset mix by category with the share that is not categorised; and "Growth share: {growthShare} %", left out when the read gives none. Then the sentence of R22. Then each text that is set, under its heading: "Why we recommend this" (`reasons`), "What it may bring" (`benefits`), "What can go wrong" (`risks`), "What else we looked at" (`alternatives`), "What changes for you" (`whatChanges`). Then "The goals this serves:" with the names of the goals, when it names any. A record with no recommendation has no part 2. |
| R22 | **The profile match of a recommendation** (the item's "Also decide"). One sentence in plain text, by the kept `profileMatch`. `Named`: "Our firm lists this portfolio for your risk profile ({profile})." `NotNamed`: "Our firm does not list this portfolio for your risk profile ({profile}). Our reason for recommending it to you:" and `departureReason`, in the same type and place as any other sentence. `NotStated`: "Our firm lists no risk profile for this portfolio. Our reason for recommending it to you:" and `departureReason`; the first sentence alone for a record that keeps no reason, which was given before one was asked for (advice-records R23; accepted and landed 2026-12-25). `NoProfile`: "No risk profile was recorded for you when this advice was given." A recommendation with no portfolio has none. The document prints a marked recommendation as any other: no colour, no box, no word such as "warning", and no sentence of the platform beside the firm's reason. |
| R23 | **Part 3, "Other advice".** `otherAdvice`. |
| R24 | **Part 4, "What this advice rests on".** Three blocks. "What you told us": the fact find version the record names, with "As you told us; version {n}." For each of its four parts that holds something, the day the Customer said it; the lines of the financial situation in a table with the kind, the name, the amount and the currency, and under it the sums the read gives for each currency; what the Customer can put aside in a year; the note; the needs; the investment experience; the goals with the name, the importance, the amount and the target date. Then, when `factFind.missing` is not empty, "Not recorded when this advice was given:" with the names of the parts. With no fact find: "This advice rests on no record of your financial situation and goals." "Your risk profile": "{profile}", its description, and "From the answers you gave on {statedOn}." With none: "No risk profile was recorded for you when this advice was given." "What you hold, as the platform recorded it at {netWorth.asOf}": the folded total with its currency, and a line for each currency of the read; when the folded figure is not complete, "Not everything could be converted to {currency}." With an empty net worth the block is left out. |
| R25 | **Part 5, "What it costs".** "The fees of {firm} on {givenOn}." Under "Advisory fee, a year, on the value of an account": for each currency a table of the bands of the schedule, "From {from}" and "{ratePercent} %". Under "Fee on a trade": for each quote currency a table of the bands, with "At least {minimum}" and "At most {cap}" when they are set. Then "The fees can change. The fees that apply to an account are shown on its page." A kind of fee with no schedule on that day is left out, and with neither the part is left out. The document works out no fee for the Customer's money (R17). |
| R26 | **A trade fee schedule of the given day.** An advisory fee schedule that applies on a day on or before today never changes (advisory-fee-accrual R7). A trade fee schedule is in effect by another cut-off date (trade-fees R9), so the row for `givenOn` can still be pending when the document is made, and may then be changed. The document prints the row as it is at `readAt`. This is the one figure of the document that a later making could print otherwise (R18). |
| R27 | **Part 6, "About {firm}".** First the adviser statement of R15 (f), when there is one: "{name} is a financial adviser and gives advice on behalf of {firm}." when `financialAdviser` is `true`, and `reliability` under "Reliability events" when it is set. Then each section of the disclosure statement of R15 (e) that has a text, in the order of advice-disclosure R6, under its heading: "What we give advice on" (`Products`), "The limits of our advice" (`Limits`), "Reliability events" (`Reliability`), "Fees for advice" (`Fees`), "Conflicts of interest and incentives" (`Conflicts`), "Complaints" (`Complaints`), "Our duties" (`Duties`). Under them: "This is the disclosure statement of {firm}, version {n}." With version 0 on that day, or no text in any section, the sections are left out, and with no adviser statement too the part is left out. The part has headings of the size of every other part and stands on its own, not in a footer or in smaller type. |
| R28 | **Part 7, "About this document".** Four statements, each printed as written. (1) "This is a record of the advice {firm} gave you on {givenOn}. It is not new advice." (2) "The words of the advice are those of {firm} and of the person who gave it. The figures about you are what {firm} recorded." (3) "Check that what this document says about you is right. If it is not, or if you do not understand a part of it, tell {firm}." and, when the firm details have a contact line, that line after it. (4) "You decide whether to follow this advice. Tell your adviser what you decide." Under them: "Every date is a UTC date, except the days that you or {firm} stated." |
| R29 | **What it does not print.** The firm's notes about its conduct, `conduct`, and anything of a decision. The answers, the score and the ceiling of the assessment, and whether the assessment was withdrawn since. The state of the Customer's disclosure, a disclosure line and an acknowledgement. An id of a person, a risk rating and anything of a due diligence record. A balance, a holding, a return and a valuation of an account. A projection that the record does not keep (R43). A fee in money. A place to sign. No statement that the advice is suitable, that it meets a law or a code, or that the document is one a regulation asks for, and no name of one (roadmap P6). |

### 4.5 Found from the advice record

| ID | Rule |
| --- | --- |
| R30 | **One document for a record.** The document of a record is the newest execution, by `created`, with the event key of R7. A record has none, one that is `Queued` or `Running`, one that `Succeeded`, or one that `Failed`, with earlier failed ones behind it. |
| R31 | **`document` for the firm.** The item of an advice record (advice-records R37) and a line of the two lists (advice-records R39) gain `document`: `null`, or `{ "executionId", "status" }` with `Queued`, `Running`, `Succeeded` or `Failed`. It is `null` for a record in preparation. Every caller who reads the record on a staff route gets it; the same people can read the execution (R2). The file is downloaded with `GET /reports/executions/{executionId}/download`. No filter of a list reads it. |
| R32 | **The Customer's document.** The Customer's own item and list (advice-records R40) gain `document`: `{ "madeAt" }`, the time the newest execution ended, when it `Succeeded`, and otherwise `null`. A Customer is not told that a document is being made or that one failed. `GET /users/me/advice-records/{adviceRecordId}/document` (`users.me`) → 200 with the file, `application/pdf`, for a record that the Customer reads, which is a record of their own that is `Given`, and whose document `Succeeded`. It answers 404 for a record in preparation, a withdrawn one, another Customer's and an unknown id, for a record with no succeeded document, and for a caller who is not a Customer. So the Customer's access to a file follows the record: when a record is withdrawn, the Customer reads neither. |
| R33 | **On the report routes.** `GET /reports/executions` leaves an execution made by an event off unless `triggerKind` asks for it (trade-confirmation R26), so no History lists an advice document unasked. With `triggerKind=Event` a holder of `advice.read` gets the executions of this report in their scope (R2), and a Customer gets none of them. `GET /reports/executions/{id}` and its download answer 404 to a Customer for an execution of this report. A list of reports that a person can ask for leaves the report off, as it leaves off every report whose triggers are neither `manual` nor `scheduled` (trade-confirmation R32). |

### 4.6 Disclosure, and what a download means

| ID | Rule |
| --- | --- |
| R34 | **The document writes no disclosure line.** It prints the firm's disclosure statement, and it gives nothing: a file that a Customer can download is not a line, as a text that a Customer can read is not one (advice-disclosure R3, R43). A person who gives the Customer the document, by email or on paper, records a disclosure line with the sections it holds, as for any other giving. The state of a Customer's disclosure, the mark on an advice record and the gate of a give read lines, and never a document. The platform does not record that a Customer downloaded a file. |

### 4.7 The portals

The page contracts are [adviser-portal-advice-records.md](../adviser-portal/adviser-portal-advice-records.md), new rows AR27 and AR28, and [customer-portal-advice.md](../customer-portal/customer-portal-advice.md), a new row C125 (§13).

| ID | Rule |
| --- | --- |
| R35 | **Adviser Portal, the page of a record.** A record that is `Given` or `Withdrawn` shows a line "Document", from `document` of the item. `Succeeded`: a link "Advice document (PDF)" that downloads the file. `Queued` or `Running`: "Being made", and the page reads the record again every 5 seconds until the document is made or failed. `Failed`: "Could not be made", and for a holder of `advice.manage` a button "Make the document", which calls the route of R9 and reads the record again. `null` on a given record: in the first two minutes after `givenAt` the event of the give may still be on its way, so the page shows "Being made" and reads again likewise; after that, "No document was made for this record." and, for a holder of `advice.manage`, the same button. A 400 is shown at the button with the server's message. A withdrawn record shows the link when there is a file and never the button, with "The customer can no longer download it." A ComplianceOfficer sees the line and no button. The lists show nothing of a document. |
| R36 | **Customer Portal, the page of a record.** The page of one advice record shows a link "Download this advice (PDF)" when `document` of the Customer's item is not `null`. It downloads the file from the route of R32. With `null` the page shows nothing of a document. The list shows nothing of it. The link keeps nothing in the browser beyond the download (customer-portal-advice C123). |
| R37 | **Elsewhere.** The Reports pages of both portals and the section "Automatic reports" of a Customer page show nothing of this report (R8, R33). |

### 4.8 Seeds

| ID | Rule |
| --- | --- |
| R38 | **Grants.** `webapi --seed-demo` and `TestSeed` grant `customer-advice-document` to the demo tenant with the twelve reports they grant today (demo-tenant-seed R8): thirteen grants, by the same rule, so a run on a demo tenant that has twelve adds the thirteenth. Other tenants are not granted it by a seed or by the script. |
| R39 | **The rich seed.** No change. It gives its advice records through the commands (rich-demo-seed R40), so on a new demo database each give stores its event, and the `worker` makes a document for each given record when it first runs. A database the rich seed has already run on is not touched: its records read `"document": null`, and a person makes a document in the portal. |

### 4.9 What stays, and what it never says

| ID | Rule |
| --- | --- |
| R40 | **Not in a log.** The event carries ids. The handler, the generator and the two routes log the ids of the Tenant, the Customer, the record and the execution, and no text of a record, of a fact find or of a statement. A failure message names the rule and no value (R16). |
| R41 | **No claim.** No field, name or sentence of this spec says that the advice is suitable, that a document was given, received or read, or that the document meets a rule. `Succeeded` says that a file was made. `document` on a Customer's item says that a file can be downloaded. Statement 1 of R28 is the sentence of no claim that the item asks for (roadmap P6). |
| R42 | **What later items find.** AD9 finds a part to add between parts 4 and 5, "What this may lead to", for a record that keeps a projection; a record given before AD9 keeps none and its document has no such part. AD10 finds nothing here: a review ends in a new record, which has a document of its own. AD11 finds the download as the place where a Customer could say that they read the advice. A later report made by an event for every Customer finds an event side that does not read the choice (R8). AD9 has its spec, [goal-projections.md](goal-projections.md) (accepted and landed 2026-12-23), and its part is R43. |
| R43 | **Part 4a, "What this may lead to"** (accepted and landed 2026-12-23). The document of a record that keeps at least one goal projection has this part between part 4 and part 5: for each projection what the money counted towards a goal may be worth on the goal's day, in today's money, what that was worked out from and the assumptions behind it, then the statements about them. Its words, its table and the print of a rounded figure are those of [goal-projections.md](goal-projections.md) R35. It is printed from kept fields only (R15, R17). A record that keeps none, a record given before that spec landed among them, has no such part, and a document that exists is not made again. |

Policies: none added. On the report routes this report takes `advice.read`; the two new routes take `advice.manage` and `users.me`.

---

## 5. Domain

| Type | Kind | Notes |
| --- | --- | --- |
| `AdviceRecordGiven` | event (new) | `TenantId`, `AdviceRecordId` (PublicId), `OccurredAt`. Raised by `AdviceRecord.Give` |
| `AdviceRecord` | aggregate (changed) | `Give` raises the event. No other change |
| `ReportExecution`, `Report`, `TenantReport`, `CustomerAutomaticReport` | entity | Unchanged. The event key and the trigger kind `Event` are those of the trade confirmation |

Invariants:

- A domain event carries values, not an entity.
- An execution of this report has the trigger kind `Event` and the event key of its record, whether a handler or a person made it.
- Among the executions of a Tenant and this report that are not `Failed`, at most one names a record.

Domain events:

- `AdviceRecordGiven` (new). The first event of the advice records.

Update [domain-model.md](../domain-model.md) in the same change.

---

## 6. Database

| Table | Change | Index / FK |
| --- | --- | --- |
| `Reports` | insert the row of R1, when no row has its code | — |
| `ReportExecutions`, `OutboxMessages`, `AdviceRecords` | none. The event is a row like any, and the execution uses the column `EventKey` and its indexes (`0078`) | — |

Script: `database/schema/0100_advice_document.sql`, or the next free number when it is built.

No back-fill: no record that exists gets an execution (R12). The read of R31 finds the document of a record by the index `(TenantId, EventKey)` of the trade confirmation.

Update [database-design.md](../database-design.md) in the same change. Do not add EF migrations.

---

## 7. Application use cases

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Handler | `QueueAdviceDocument` (new, on `AdviceRecordGiven`) | — | R6, R7 |
| Service | `CustomerAdviceDocumentReportRequests` (new) | — | `IReportRequests` and `IEventReportRequests`. Its request by hand is never reached (R1). It does not read the choice (R8), names `advice.read` (R2), and its check before a retry is R10 |
| Service | `CustomerAdviceDocumentReportGenerator` (new), with its content and its PDF | The file | R15 to R29. The content is a record built from the reads; the PDF prints the record |
| Command | `MakeAdviceDocument` (new) | execution id | R2, R9 |
| Query | `GetMyAdviceDocument` (new) | The file | R32 |
| Service | `AdviceDocuments.ForRecordsAsync(recordIds)` (new) | The document of each record | R30. One query on the index of the event key |
| Query | `GetCustomerAdviceRecord`, `GetCustomerAdviceRecords`, `GetAdviceRecords`, `GetMyAdviceRecords`, `GetMyAdviceRecord` (changed) | The items with `document` | R31, R32 |
| Port | `IEventReportRequests` (changed) | — | Gains whether the report reads the choice of a Customer (R8). The trade confirmation answers yes |
| Service | `ReportEventExecutions.QueueAsync` (changed) | — | Takes the person, for an execution that a person asks for (R9) |
| Query | `GetCustomerAutomaticReports`; Command `SetCustomerAutomaticReport` (changed) | — | R8: a batch side, or an event side that reads the choice |
| Aggregate | `AdviceRecord.Give` (changed) | — | R5 |
| Seed | `--seed-demo`, `TestSeed` (changed) | — | R38 |
| Internal | `ReportJob.Execute`, `GiveAdviceRecord`, `RetryReportExecution`, the outbox processor | — | No change. The report routes read a report's own permission as they do for the Due Diligence Register (reports R6); here it is checked with the scope of the Customer routes |

Where each rule lives:

| Rule | Where |
| --- | --- |
| When the event is raised (R5) | `AdviceRecord` in Domain |
| Grant, trigger, key, once (R6, R7) | `ReportEventExecutions`, unchanged but for the person |
| Whether a record gets a document (R6, R9, R10) | One function, `AdviceDocumentRule.Refusal(status, documentStatus)`, which the handler, the command and the check before a retry call, so the three never disagree |
| What is printed (R19 to R29) | The generator's content record, built from the readers that the routes use: `AdviceRecordReader`, `FactFindReader`, the two fee schedule readers, `DisclosureReader` |
| Who reads an execution of this report (R2, R33) | The report's own permission, with `CustomerScope` |
| The Customer's access (R32) | `GetMyAdviceDocument`, which loads the record as `GetMyAdviceRecord` does and then the file |

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| POST | `/users/customers/{customerId}/advice-records/{adviceRecordId}/document` | `advice.manage` | 202 `{ "id" }`, the id of the new execution (R9) | 400 / 401 / 403 / 404 |
| GET | `/users/me/advice-records/{adviceRecordId}/document` | `users.me` | 200, the file, `application/pdf` (R32) | 401 / 404 |
| GET | `/users/customers/{customerId}/advice-records`, `…/{adviceRecordId}`, `/advice-records` | unchanged | 200. The item and a line have `document` (R31) | unchanged |
| GET | `/users/me/advice-records`, `/users/me/advice-records/{adviceRecordId}` | unchanged | 200. The item and a line have `document` (R32) | unchanged |
| POST | `…/advice-records/{adviceRecordId}/give` | unchanged | unchanged. The give stores an event (R5) | unchanged |
| GET | `/reports`, `/reports/executions`, `/reports/executions/{id}`, `/reports/executions/{id}/download` | `advice.read` for this report (R2) | unchanged for every other report | a Customer → 404 for an execution of this report |
| POST | `/reports/executions/{id}/retry` | unchanged | 202. Also for this report (R10) | 400 `errors.Status` for a withdrawn record |
| GET, PUT | `/users/customers/{id}/automatic-reports`, `…/{reportId}` | unchanged | The list leaves this report off; the `PUT` with its id → 404 (R8) | — |

Two routes are new, both under the prefix `/users`, which both BFFs proxy already. The report routes are under `/reports`, which both proxy. No allow-list changes.

### 8.1 Bodies

`document` on the staff item of a record: `"document": { "executionId": "7c2e9a41-3b5d-4f68-8e17-0a9b1c2d3e4f", "status": "Succeeded" }`, and `"document": null` for a record with none.

On the Customer's own item: `"document": { "madeAt": "2026-12-29T03:20:10Z" }`, or `"document": null`.

The snapshot of an execution: `{ "customerId": "<user publicId>", "adviceRecordId": "0d3b7a51-9c2e-4f80-8a16-5e4d2c7b9f03" }`. Its event key: `0d3b7a51-9c2e-4f80-8a16-5e4d2c7b9f03:Document`.

The answer of `POST …/document`: `{ "id": "7c2e9a41-3b5d-4f68-8e17-0a9b1c2d3e4f" }`.

The file of `GET /users/me/advice-records/{adviceRecordId}/document` has the name `advice-{reference}.pdf`, with the reference of R19.

### 8.2 Errors

No problem code is added. Every refusal is ordinary validation (400 with `errors`) or an answer that the routes give today.

| Case | Answer |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| A SystemAdmin, a ComplianceOfficer or a Customer on `POST …/document` | 403 |
| A caller of a disabled Tenant | 403 |
| A Customer of another Tenant; a Customer not assigned to the calling Adviser; an `{adviceRecordId}` that is not of that Customer | 404, not 403 |
| `POST …/document` for a record in preparation or a withdrawn one; for a record whose document exists or is being made; in a Tenant the report is not active for or not granted to | 400 `errors.Status`, with the message of R9 |
| `POST …/document` with a body that has any field | 400 |
| `GET /users/me/advice-records/{adviceRecordId}/document` for a record in preparation, a withdrawn one, another Customer's or an unknown one; for a record with no succeeded document; by a caller who is not a Customer | 404 |
| A Customer on `GET /reports/executions/{id}` or its download, for an execution of this report | 404 |
| A holder of `advice.read` on an execution of this report whose Customer is outside their scope | 404 |
| A retry of a failed execution of this report whose record is withdrawn | 400 `errors.Status` (R10) |
| A request, a schedule or a batch with the id of this report | 404 (R1) |
| `PUT /users/customers/{id}/automatic-reports/{reportId}` with the id of this report | 404 (R8) |

A record with `"document": null`, a document that is being made and one that failed are not errors of a read.

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these rules.

---

## 9. UI

Two small changes, in the page contracts of the portals (R35, R36; §13):

- **Adviser Portal**: the line "Document" on the page of a record, with the download, the two states in words, and "Make the document".
- **Customer Portal**: the link "Download this advice (PDF)" on the page of a record.

No new page, no nav item, and nothing on a Reports page. The Back Office does not change: the report is granted to a Tenant on the page that grants every report.

### 9.1 Seeds and hosting

- The script of §6 runs with the schema applicator on the next start of `webapi` or `worker`. It inserts one catalog row.
- A Tenant gets documents from the moment a SystemAdmin grants the report. The demo tenant has the grant by the seeds (R38).
- The `worker` makes the file and `webapi` serves it, from the volume that both mount (reports §6.3). No new volume, queue, secret or AppHost resource.
- A document is made within seconds of a give while the `worker` runs. While it is down, the events wait in the outbox, and the documents are made when it is back.
- The file of an advice document holds more about a person than any other report: income, debts and goals. It lies in the report store with every other report, under `{tenantPublicId}/{executionPublicId}.pdf`, and is served only through the two ways of R2 and R32 (point 17).
- The showcase has the grant. Its `worker` makes a document for each record that a visitor gives there, from whatever the visitor typed.

---

## 10. Tests

The tests are the executable form of §4; §12 says where each part is tested. The partitions are `AdviceDocuments`, `AdviceRecords` and `Reports`. The new functional fixtures are `[Parallelizable]`.

---

## 11. Locked in this spec

No new ADR. [ADR 0018](../adr/0018-transactional-outbox.md) carries the event, as it carries those of a fill.

| Item | Lock |
| --- | --- |
| The report | `customer-advice-document`, scope `Customer`, made by an event only |
| When | When `AdviceRecordGiven` is handled, for a record that is still `Given`, in a Tenant with the grant |
| For whom | Every Customer. No choice per Customer |
| Once | The event key `{adviceRecordId}:Document`; a person makes the document of a given record that has none |
| What it prints | The record as it was given, the fact find version, the net worth, the fees of the given day, the disclosure statement and the adviser statement as of that day; seven parts ; an eighth, 4a, for a record that keeps a goal projection (R43) |
| A marked recommendation | One sentence in plain text, with the firm's reason for `NotNamed` and `NotStated` |
| After the give | The file never changes; a replaced record keeps its document; a withdrawn record keeps its file and the Customer no longer reads it |
| Who reads | A holder of `advice.read`, on the report routes, in the scope of the Customer routes; the Customer through one route of the record |
| Disclosure | The document writes no disclosure line |
| Script | One: the catalog row |
| Tables, columns, permissions, problem codes, settings | None |

### What was read for this spec

Read on 2026-12-23 from the local copies in `laws/`. Nothing that was read prescribes a document of advice (roadmap §2): the document is a choice of the roadmap, and its parts are a reading of what a firm records and what a Customer needs to decide.

| What this spec does | What was read |
| --- | --- |
| The parts of the document (R20 to R25) | Code of Professional Conduct for Financial Advice Services, version 2, standard 4 and its commentary, read again: "Understanding the financial advice includes the client having sufficient comprehension of the content, risks and consequences of the financial advice, and of the nature of any ongoing and other services related to the financial advice, to be able to make timely and informed decisions about the financial advice, such as: whether the financial advice is based on valid assumptions about the client's circumstances; whether to follow the financial advice; whether the fees and costs associated with following the financial advice, such as those of any financial advice product or platform, are acceptable; whether and when to seek additional financial advice." |
| The fact find and the risk profile in the document (R24), and statement 3 (R28) | The same commentary: the client decides "whether the financial advice is based on valid assumptions about the client's circumstances" |
| The fees of the given day, of the firm and of a trade (R25) | The same commentary: "the fees and costs associated with following the financial advice, such as those of any financial advice product or platform" |
| The scope, the reasons, the benefits and the risks (R20, R21) | FMA, information sheet "Record keeping for financial advice providers" (May 2022), the part "When giving financial advice", read again for [advice-disclosure.md](advice-disclosure.md): "b. the financial advice given, including the nature and scope of advice given; c. the basis on which the recommendations have been made to the client (e.g. suitability); d. the benefits and risks of following the advice that were communicated to the client" |
| The disclosure statement in the document, as a part of its own (R27) | Financial Markets Conduct Regulations 2014, as at 1 July 2026, regulation 229E(3), read again for advice-disclosure: the information of clause 6 is given "before, or at the same time as, the advice is given". Regulation 229H(1): information that is given "is presented in a clear, concise, and effective manner", "if it is presented with other information, is given prominence", and "if it is presented in writing, is in a format, font, and type size that are easily readable" |
| Every section that has a text, and not the two of the second stage only (R27) | Regulation 229E(2)(b): with the advice, "if any of the information set out in clause 5(1) of Schedule 21A has materially changed since the client was last given it", "an updated version of the information or an explanation of what has changed" |
| The document writes no line, and claims no giving (R34, R41) | Financial Markets Conduct Act 2013, section 431O(1), read again for advice-disclosure: it is "a person who gives regulated financial advice" who "must make the prescribed information available". Schedule 21A clause 6(2): a person may point to information that "is available on an Internet site that is maintained by or on behalf of P"; the Customer Portal is not held to be such a site by anything read |
| A file that is made once and never changed (R4, R14) | FMA, "Standard Conditions for full financial advice provider licences" (November 2020), condition 1, as the record keeping sheet quotes it and as [advice-records.md](advice-records.md) read it: records "kept in a form (which may be electronic) and manner that ensures the integrity of the information" |
| No sentence that the advice is suitable (R28, R29) | Section 431P(1), read again for advice-disclosure, on a statement that "is false or misleading or is likely to mislead" |

Not read:

- Anything that prescribes the content of a document of advice. The roadmap found none in the Act, the Regulations, the Code or the licence conditions, and that search was not made again.
- The investment proposal of a discretionary service, Schedule 21 clauses 25 to 32 of the Regulations, again. The advice document is not one (AD12).
- The Privacy Act 2020 for a file with a person's financial situation in the report store. The file is served to the people who read the record and to the Customer; how a firm keeps and removes files is kyc-roadmap KY16.
- The Electronic provisions of the Contract and Commercial Law Act 2017 on giving information in electronic form. The platform gives nothing (R34).
- Whether the Regulations, the Act or the Code have a later version. Not checked again since 2026-12-22 (`laws/INDEX.md`, "Things to check by hand").

### Points confirmed

Each point states the recommendation, written into the rules above, and the alternative. All twenty-two were confirmed as recommended on 2026-12-23, with the acceptance.

1. **Built after AD7, and it prints the disclosure** (R15, R27; the item says "AD7 and AD9 each add a section when they land"). Recommended: AD7 is accepted, so this spec names its texts and is built after it. Alternative: no part 6 now, and AD7 adds it at its landing, which leaves two specs to change one generator.
2. **A catalog report made by an event only** (R1; roadmap Q18). Recommended: as the trade confirmation: stored once by the report pipeline. Alternative: a file made on each download from the given record, which is what Q18 rules out.
3. **For every Customer, with no choice** (R8; the item's "Also decide"). Recommended: as the item. The event side of a report says whether it reads the choice, and report-batches R35 is narrowed to reports of volume. Alternative: off for a Customer until a TenantAdmin turns it on, as the trade confirmation is.
4. **Only for a Tenant that has the grant, and no grant by the script** (R6, R38). Recommended: as every report. A firm that keeps advice records and has no grant gets no documents, and its records read `"document": null`. Alternative: the script grants the report to every Tenant that exists, and a new Tenant gets it on create.
5. **The event `AdviceRecordGiven`, with ids only** (R5; advice-records point 23 left the event to this item). Recommended: one event, from the give. Alternative: events for a decision, a replacement and a withdrawal too, for subscribers that do not exist.
6. **A person makes the document of a given record that has none** (R9, R12; the item asks what the records given before get). Recommended: one route with `advice.manage`, which serves a record from before the slice, a late grant, a lost event and a failure. Nothing is made in bulk. Alternative A: nothing for the records given before, as a trade from before the confirmation has none. Alternative B: the script or a job makes a document for every given record.
7. **A late document prints what the record kept** (R15, R18). Recommended: the fees, the disclosure statement and the adviser statement are read as of `givenOn`, so a document made a year later is the document of the given day. Alternative: a late document prints the firm's texts of the day it is made, and says so.
8. **The firm block and the Customer's name are those of the moment** (R15, R18). Recommended: neither has versions, and both identify the paper. Alternative: the give keeps both on the record, which changes advice-records R27.
9. **A withdrawn record keeps its file, and no notice is made** (R13). Recommended: the file is what was readable; the firm keeps it, and the Customer's access ends with the record. Alternative: a second document, "this advice was recorded by mistake", which would go to the Customer it was wrongly given to.
10. **The Customer's access follows the record** (R2, R32). Recommended: the report takes `advice.read` on the report routes, which a Customer does not hold, and the Customer downloads through a route of the record. A ComplianceOfficer then reads the file too. Alternative: `reports.customer.read` as for every Customer report, with a check of the record's status on each read of an execution, and no file for a ComplianceOfficer.
11. **Seven parts, the advice before what it rests on** (R19 to R28). Recommended: what it covers, the recommendations, the other advice, what it rests on, the costs, the firm, the document. Alternative: the facts first, as a fact find comes first in the work.
12. **The fact find is printed in full** (R24). Recommended: the Customer checks the facts that the advice assumed, which is what the Code's commentary names. Alternative: the goals and the sums only, with a sentence that the rest is in the portal, which makes a shorter file with less in it about a person.
13. **The risk profile without the answers** (R24, R29). Recommended: the profile, its description and the day. The answers are up to 40 questions and are in the portal. Alternative: the answers as an annex.
14. **A marked recommendation is printed as any other** (R22; the item's "Also decide"). Recommended: the sentence the Customer Portal uses, in the firm's voice, with the firm's reason for `NotNamed`, and no mark of the platform. Alternative: a heading "Outside your risk profile" over such a recommendation.
15. **Both kinds of fee, as schedules, and no fee in money** (R25, R26). Recommended: the advisory fee schedule and the trade fee schedule of the given day, as tables. Alternative A: the advisory fee only, since a trade fee schedule of a past day is less firmly fixed. Alternative B: an estimate of a year's fee on the money of the fact find, which is a figure the platform would form.
16. **Every section of the disclosure statement that has a text** (R27). Recommended: the whole statement of the given day, so that the advice carries the firm's current disclosure. Alternative: the two sections of the second stage only, as the item says "the disclosure of r 229E".
17. **The file lies in the report store** (§9.1; reports §6.3). Recommended: as Q18 says, by the report pipeline. The copies of identity documents have a store of their own (due-diligence-evidence §7.1); a report file is a made document and not a copy of an original. Alternative: a store of its own for advice documents, with its own root.
18. **The document writes no disclosure line** (R34; advice-disclosure R43 left it here). Recommended: a person records a giving. Alternative: a succeeded document writes a line for the sections it prints, with the channel `Other`, which would count as given what nobody handed over.
19. **A holder of `advice.manage` makes a failed document, and a TenantAdmin retries** (R9, R10). Recommended: both routes work, by one rule. Alternative: the retry route alone, which leaves an Adviser waiting for a TenantAdmin.
20. **The Customer is told nothing of a failure** (R32). Recommended: `document` is there when a file is there. Alternative: "Your document is being prepared".
21. **The pages are in the slice** (R35, R36). Recommended: one line and one link, as the trade confirmation had its links. Alternative: a portal spec of their own.
22. **The words** (R1, R19; roadmap Q15). Recommended: "advice document", "Advice Document" on the paper, and `document` in the API. "Statement of advice" is not used. Alternative: "Record of advice" as the title on the paper.

One glossary term is new, in [glossary.md](../glossary.md): **Advice document**.

### Found while writing

- **The roadmap says "AD7 and AD9 each add a section when they land".** AD7 landed on 2026-12-23, before this spec was built, so this spec holds its part (point 1). AD9 has no spec, and R42 names its place.
- **The trade confirmation is made by an event and is an automatic report.** Its spec ties the two: "a report made by an event is an automatic report" (trade-confirmation R28). This one is the first that is not, so the event side gains a second answer (R8), and report-batches R31, R32 and R35 are narrowed.
- **A Customer-scoped execution is visible to its Customer** (reports R5). For this report that would let a Customer keep downloading the document of a withdrawn record. The report's own permission closes the report routes to a Customer, and one route of the record opens the file (point 10).
- **A ComplianceOfficer holds no `reports.customer.read`.** With `advice.read` as the report's permission the role reads the document of a record that it can read.
- **The record does not keep the Customer's name.** advice-records R27 keeps the names of the person who gave it and of the Adviser. The document prints the Customer's name of the moment (point 8).
- **The person the record keeps as the Adviser may be a TenantAdmin only as the person who gave it.** `given.adviser` is always the Customer's Adviser or the Adviser the give names (advice-records R25; accepted and landed 2026-12-24), who has the role Adviser, so R15 (f) finds an adviser statement or none. The person who gave the record, when another, is named in the header and has no statement printed.
- **A trade fee schedule is in effect by its own cut-off date.** A row for a day on or before today can still be pending, and a pending row can change (trade-fees R9 to R11). R26 says what the document prints then.
- **`givenOn` may be long before the give.** A record of old advice, typed in today, keeps today's portfolio under an old day (advice-records, "Found while writing"). Its document prints the fees and the disclosure statement of that old day, and version 0 when the firm had none then.
- **The showcase gets a file for each record a visitor gives.** One file per give, by a person. The trade confirmation is off by default for the reason of volume; this report cannot be made in bulk.
- **The disclosure statement can be long.** Seven sections of up to 4,000 characters are about four pages. The document is not held to a number of pages.
- **A document made by R9 for a record of a Tenant that had no disclosure statement on the given day has no part 6.** The firm gave its disclosure another way then, or not at all; the document does not say which.

### Found at acceptance

- **Two accepted specs waited to be built, in an order.** [advice-disclosure.md](advice-disclosure.md) first, then this one. It landed on 2026-12-23.
- **trade-confirmation had no History section.** It was changed by no later spec until this one. It gets a §15.
- **reports-roadmap has no history table.** Its principle P11 names the advice document in its own row.
- **The script is `0100` after `0099`**, which was not written yet either; each number was the next free one when it is built.
- **advice-records R47 now names two things that were added to a give**: a setting that is read, from disclosure, and an event that is raised, from this spec. The rule keeps its id.
- **The page contracts get their rows now.** AR27 and AR28 of the Adviser Portal and C125 of the Customer Portal were marked accepted and not landed, as rows of a landed portal spec, until this one landed.

### Found while building

- **An execution has no field for the time it ended.** `madeAt` of R32 is the time of its last write. An execution that ended is not written again (R14), so the two are the same.
- **A ComplianceOfficer may now ask for the executions of the scope `Customer`.** `GET /reports/executions?scope=Customer` answered 403 to the role, which held no permission in that scope. With R2 it answers 200, with the executions of this report only. `?scope=Book` is still 403.
- **A person and a delivery may ask for the same document at one moment.** The unique event key lets one execution in. The person whose execution is not stored gets the 400 of R9, that the document exists or is being made.
- **Two sentences say that a record was withdrawn.** The route of R9 answers `The advice record was withdrawn.`; the generator and the retry route say `This advice record was withdrawn.`, as R10 and R16 write them.
- **Four sentences of the PDF close more than the text above them**: the day the scope was explained, the goals a recommendation serves, that fees can change, and the version of the disclosure statement. Each stands 8 points away from the text above it, so that none reads as a part of it.
- **A heading was left alone at the foot of a page.** The documents of the rich seed showed it. Headings that follow each other are now one item with the start of the block after them, and move to the next page together.

Still open, not this slice:

- The projection of a goal as a part of the document has its spec: [goal-projections.md](goal-projections.md) (AD9; accepted and landed 2026-12-23; R43)
- The Customer's tick that they read it (AD11)
- Sending the document, and a notice that one waits (reports-roadmap F1)
- A document in bulk for the records given before (point 6)
- A draft of a record in preparation as a PDF
- A store of its own, and a purge (point 17; kyc-roadmap KY16)
- A covering text of the firm, and a logo
- The investment proposal of a discretionary service (AD12)

---

## 12. Where the code and its tests are

| Part | Code | Tests |
| --- | --- | --- |
| The catalog row and the grants (§6, R1, R38) | `database/schema/0100_advice_document.sql`; `src/Infrastructure/Data/DemoCatalog.cs` | integration `AppliedSchema/AdviceDocumentSchemaTests.cs`, `AppliedSchema/DemoTenantSeedTests.cs` |
| The event of a give (R5) | `src/Domain/Events/AdviceRecordGiven.cs`; `src/Domain/Entities/AdviceRecord.cs` | unit `AdviceRecords/AdviceRecordTests.cs` |
| The event side that reads no choice (R8) | `src/Application/Reports/IReportRequests.cs` | functional `AdviceDocuments/AdviceDocumentAccessTests.cs` |
| The handler, the key and the rule (R6, R7, R9, R10) | `src/Application/Reports/CustomerAdviceDocument/EventHandlers/QueueAdviceDocument.cs`, `CustomerAdviceDocumentReportRequests.cs`, `AdviceDocumentRule.cs`, `AdviceDocuments.cs` | unit `AdviceDocuments/AdviceDocumentRuleTests.cs`; functional `AdviceDocuments/AdviceDocumentEventTests.cs`; integration `Data/WorkerOutboxHandlersTests.cs` |
| The content and the PDF (R13 to R29) | `src/Application/Reports/CustomerAdviceDocument/AdviceDocumentSourceReader.cs`, `AdviceDocumentReport.cs`, `AdviceDocumentContent.cs`, `AdviceDocumentPdf.cs`, `CustomerAdviceDocumentReportGenerator.cs` | unit `AdviceDocuments/AdviceDocumentContentTests.cs`, `AdviceDocumentPdfTests.cs`; functional `AdviceDocuments/AdviceDocumentGenerationTests.cs` |
| Who reads an execution (R2, R33) | `src/Application/Reports/ReportPermissions.cs`, `ReportExecutionVisibility.cs` | functional `AdviceDocuments/AdviceDocumentAccessTests.cs` |
| `document` on the reads of a record (R30 to R32) | `src/Application/Reports/CustomerAdviceDocument/AdviceDocuments.cs`; `src/Application/AdviceRecords/` | functional `AdviceDocuments/AdviceDocumentAccessTests.cs` |
| The Customer's file (R32) | `src/Application/AdviceRecords/GetMyAdviceDocument.cs`; `src/Web/Endpoints/Users.cs` | functional `AdviceDocuments/AdviceDocumentAccessTests.cs` |
| A document made by a person, and the retry (R9, R10) | `src/Application/AdviceRecords/MakeAdviceDocument.cs`; `src/Application/Reports/ReportEventExecutions.cs`; `src/Web/Endpoints/CustomerAdviceRecords.cs` | functional `AdviceDocuments/MakeAdviceDocumentTests.cs` |
| Not in a log (R40) | nothing of its own | functional `AdviceDocuments/AdviceDocumentPrivacyTests.cs` |
| The Adviser Portal (R35) | `src/AdviserPortal/src/features/advice/AdviceRecordDocument.tsx`, `AdviceRecordPage.tsx`, `adviceRecordsApi.ts` | vitest `features/advice/AdviceRecordDocument.test.tsx` |
| The Customer Portal (R36) | `src/CustomerPortal/src/features/advice/AdviceRecordPage.tsx`, `features/reports/reportDownload.ts` | vitest `features/advice/AdviceRecordDocument.test.tsx`, `adviceReadOnly.test.tsx` |

---

## 13. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-12-23), and the parts marked "with the code" when it landed on the same day. Each changed rule says that it is accepted and landed.

| Doc | Change |
| --- | --- |
| [advice-roadmap.md](../roadmaps/advice-roadmap.md) | §9 row 8: accepted. AD8: its spec and what it decided, with the points of "Also decide" answered. §8: Q18 is written as rules, with the rule ids. AD9: what it finds (R42). With the code: §1.1 and §3, what the platform holds, and "No document of the platform says what the firm advised" |
| [advice-records.md](advice-records.md) | R25, R47: a give raises `AdviceRecordGiven`. R37, R39, R40: `document` on the items and the lines, and the Customer's route of the file. R44: what AD8 reads. §5: the event. §8: the two routes. "Still open": the document has a spec. History row |
| [advice-disclosure.md](advice-disclosure.md) | R43: the document prints every section that has a text, as of the given day, and writes no line. "Still open": the same. History row |
| [reports.md](reports.md) | R6: a second report with a permission of its own, `advice.read`, with the scope of the Customer routes. R20, R21: an event side says whether it reads the choice of a Customer. A new §9.2k for the Advice Document. §10: nothing on a Reports page. History row |
| [report-batches.md](report-batches.md) | R31, R32, R35: a report made by an event has a choice only when its event side reads it; the advice document does not. History row |
| [trade-confirmation.md](trade-confirmation.md) | R5, R28: the event side says that the trade confirmation reads the choice. §7: `IEventReportRequests` and the person on `ReportEventExecutions.QueueAsync`. A new §15, History |
| [compliance-role.md](compliance-role.md) | R12: the role reads the advice document of a record with `advice.read`, and `GET /reports` lists that report to it. No permission changes. History row |
| [demo-tenant-seed.md](demo-tenant-seed.md) | R8: thirteen grants. History row. With the code: the count in §10 |
| [rich-demo-seed.md](rich-demo-seed.md) | R40: its given records get a document on a new database. No rule changes. History row |
| [outbox.md](outbox.md) | R10: `AdviceRecordGiven` and its handler. History row |
| [adviser-portal-advice-records.md](../adviser-portal/adviser-portal-advice-records.md) | "The page of a record": the line "Document". New rows AR27 and AR28. "Still open": the document has a spec. History row |
| [customer-portal-advice.md](../customer-portal/customer-portal-advice.md) | "The page of a record": the link. A new row C125; C121 names a seventh `GET`. "Still open": the document has a spec. History row |
| [customer-portal.md](../customer-portal/customer-portal.md), [adviser-portal-reports.md](../adviser-portal/adviser-portal-reports.md) | None. Checked at acceptance: a Reports page lists no report made by an event only |
| [bff-adviser-portal.md](bff-adviser-portal.md), [bff-customer-portal.md](bff-customer-portal.md) | The route tables: `POST …/advice-records/{adviceRecordId}/document` for the Adviser Portal, and `GET /users/me/advice-records/{adviceRecordId}/document` for the Customer Portal, a file, under the existing `/users` prefix |
| [api-design.md](../api-design.md) | §6: the Customers row and the Reports row. §7.4: the two routes and `document`. §7.8: the thirteenth report, its permission and its trigger. §3.1: the owner notes of `advice.read` and `advice.manage`. Change log |
| [domain-model.md](../domain-model.md) | §6: the event `AdviceRecordGiven`. Change log, which names the catalog row and the event side |
| [database-design.md](../database-design.md) | §9: the script, not written yet. §14: the catalog row. Change log |
| [glossary.md](../glossary.md) | The term: accepted, not landed. "Advice record": a given record has an advice document. "Automatic report": not every report made by an event has a choice. "Event key": the key of an advice document |
| [function-plan.md](../function-plan.md) §6, §7 | §7: the row "Advice documents / SoA": the spec of AD8 is accepted and not built. History row. With the code: §3 and §6, what is built |
| [future-plans.md](../future-plans.md) §14 | AD8 has a spec and its state |
| [reports-roadmap.md](../roadmaps/reports-roadmap.md) | Its principle P11, in its own row: the advice document is made for one piece of advice that a person gave, not in numbers, so it is the first report made by an event that reads no choice |
| `laws/INDEX.md` (not in the repository) | Changed with this spec, on 2026-12-23: standard 4 of the Code read again |
| [features/README.md](README.md), [README.md](../README.md), [index.md](../index.md) | Status: AD8 accepted, not landed. "Current work" of the README names this spec as open, after disclosure |

---

## 14. History

| Date | Change |
| --- | --- |
| 2026-12-23 | Written, for review. Twenty-two points wait for confirmation |
| 2026-12-23 | Accepted. The twenty-two points of §11 confirmed as recommended; the docs of §13 changed. "Found at acceptance" added to §11 |
| 2026-12-23 | Landed. "Found while building" added to §11. §10 says what is tested and §12 where; the test plan and the suggested commits they held are gone |
| 2026-12-23 | [goal-projections.md](goal-projections.md): a new rule R43, part 4a for a record that keeps a goal projection. R15, R17, R29 and R42 name it; §1 and §11 the eighth part. No other part changed. Accepted, not landed |
| 2026-12-23 | [goal-projections.md](goal-projections.md): R43 landed. One year of spending is printed as "1 year" |
| 2026-12-24 | R35: a document on its way reads "Being made" from the give on, and the page follows it. Found by the review of the advice items |
| 2026-12-24 | [reports.md](reports.md) §9.3: R9, no text of a record can make every try fail. Found by the review of the advice items |
| 2026-12-24 | R15, R18: a statement written after the give is not printed, whenever the document is made; R18 names every thing that can differ. Found by the review of the advice items |
| 2026-12-24 | [advice-disclosure.md](advice-disclosure.md) R29: a version of a statement counts from the day in New Zealand on which it was written. R15 (e) and (f) choose by it, so a version written on the morning after the given day is not printed. No rule of this file changed ([resolved/disclosure-compared-by-utc-day.md](../known-issues/resolved/disclosure-compared-by-utc-day.md)) |
| 2026-12-24 | [advice-records.md](advice-records.md) R25, R27: a give may name the Adviser who gave the advice, and the document names the Adviser that the record keeps, as before. No rule changed. Accepted and landed |
| 2026-12-25 | [advice-records.md](advice-records.md) R23: R22, the reason is printed for `NotStated` too. Accepted and landed |
| 2026-12-26 | [fund-dealing.md](fund-dealing.md) accepted: R8, a second report that reads no choice. Accepted, landed 2026-12-26 |
