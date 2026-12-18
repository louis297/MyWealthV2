---
title: "Due diligence decision and the gate"
status: accepted
language: en
owner: ""
created: 2026-12-14
last_updated: 2026-12-18
related:
  - account-monitoring.md
  - ../customer-portal/customer-portal-due-diligence.md
  - ../adviser-portal/adviser-portal-due-diligence.md
  - ../roadmaps/kyc-roadmap.md
  - ../roadmaps/custodial-roadmap.md
  - ../function-plan.md
  - due-diligence-records.md
  - due-diligence-evidence.md
  - customers.md
  - tenants.md
  - tenant-custody-modes.md
  - accounts.md
  - custody-modes.md
  - client-money-accounts.md
  - deposit-matching.md
  - bank-returns.md
  - withdrawals.md
  - orders.md
  - rebalances.md
  - in-kind-transfers.md
  - migration-batches.md
  - account-closure.md
  - adjustment-review.md
  - identity-auth.md
  - demo-tenant-seed.md
  - rich-demo-seed.md
  - rich-seed-outside-development.md
  - bff-adviser-portal.md
  - bff-customer-portal.md
  - ../smoke-test.md
  - ../adr/0013-roles-authorization-single-user-table.md
  - ../adr/0020-account-custody-mode.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../glossary.md
  - ../known-issues/four-eyes-rule-separates-accounts.md
  - ../known-issues/request-log-prints-record-requests.md
  - due-diligence-file-and-register.md
  - compliance-role.md
  - due-diligence-reliance.md
---

# Due diligence decision and the gate

Item **KY3** of [kyc-roadmap.md](../roadmaps/kyc-roadmap.md), step 3 of its §9: "the decision and the gate". It writes the roadmap's **Q4**, **Q5**, **Q6** and **Q11** as rules, finishes **Q2** and **Q15**, writes **Q9** as far as it concerns a risk rating, and answers the points of the item's "Also decide".

Since KY1 a Customer has a due diligence record, and since KY2 each party of it has evidence of identity ([due-diligence-records.md](due-diligence-records.md), [due-diligence-evidence.md](due-diligence-evidence.md)). Both are things a person of the firm wrote down. Nobody decides on them, and nothing depends on them: the person who creates a Customer can open a Custodial account for them in the next minute, and the account takes money from that moment.

This slice adds three things:

- **The decision.** The person who prepared a record **submits** it. A TenantAdmin other than that person **approves** or **declines** it. An approval carries the level of due diligence that was applied and a **risk rating** with its reason. What was decided on is kept as it was.
- **The gate.** A Custodial account is opened only for a Customer whose record is approved.
- **The restriction.** A mark a TenantAdmin sets on a Customer, with a reason. It stops what comes in, and never the way out.

It is the first item of the roadmap that changes what a flow does. It has no page (KY4).

New: the status of a submission and of a record; six actions and two reads under `/users/customers/{customerId}/due-diligence`; three routes under `/users/customers/{customerId}/restrictions`; the list of risk ratings on a Tenant; fields and two filters on the Customer item and list; the permissions `due-diligence.approve` and `customers.restrict`; the problem codes `due_diligence_not_ready`, `due_diligence_not_approved` and `customer_restricted`; the unmatched reason `CustomerRestricted` and the migration issue of the same name; one script; six glossary terms. No domain event, outbox event, job, port, setting of a host or AppHost resource. No change to a BFF allow-list, a report or the simulator.

**Status is `accepted` (2026-12-14), landed 2026-12-14.** It is a build contract. Where the code and its tests are: §14. The twenty-four points of §11 were confirmed as recommended on 2026-12-14. Point 15 among them refines the wording of the roadmap's Q4: a restriction refuses a buy order and not a sell order. The docs listed in §13 were changed with the acceptance, and the rows marked "with the code" when it landed. What building it found is in §11, "Found while building".

Nothing in this spec claims that a firm which approves a record here has conducted customer due diligence as the law asks (roadmap P9). §11 names what was read for it.

---

## 1. Summary

| | Today | After this slice |
| --- | --- | --- |
| Whether anyone decided on a record | Nobody does | A submission is submitted, then approved or declined by a TenantAdmin other than the submitter (R9, R15 to R17) |
| The status of a record | None | `None`, `InPreparation`, `Submitted`, `Declined` or `Approved`, with the state of a change that waits (R5) |
| A risk rating | Not held | Set by the person who approves, with a reason, from the list of the Tenant (R19, R23) |
| The level of due diligence | Not held | `Standard`, on every approval (R18) |
| What was approved | — | Kept as it was: the particulars, the relationship, the verifications it rests on, who submitted, who decided and when, the Adviser of that day (R20) |
| A change after an approval | — | A new submission beside the approved one, which stands until the new one is approved (R11, R21) |
| A Custodial account | Opens for any Customer | Opens, and reopens, only for a Customer whose record is approved (R26, R27) |
| A Customer who was there before | — | Has no record, reads as `None`, and keeps every account and every flow (R29) |
| A way to stop a Customer | Disable, which also ends the sign-in | A restriction: no new Custodial account, receipt, buy order, rebalance or transfer in. Withdrawals, sell orders, transfers out and an account closure go on (R30 to R36) |
| Who sees what | — | The rating and its reason: a TenantAdmin. That a Customer is restricted: the staff. The reason: a TenantAdmin. The Customer: `Approved` or `InProgress`, and nothing else (R38, R39, R43) |
| An External account | Opens for any Customer | Unchanged |

The rule that distinguishes this slice: the platform decides nothing about a Customer. A person of the firm approves, rates and restricts; the platform keeps what they decided and holds one door shut until they have (roadmap P1).

### 1.1 Worked example

Jordan Lee is the Customer of [due-diligence-records.md](due-diligence-records.md) §1.1 and [due-diligence-evidence.md](due-diligence-evidence.md) §1.1. On 2026-12-16 the record is complete and Adviser A has recorded a passport and a verification of the name and the date of birth. Taylor is a TenantAdmin of the firm.

| Day | Who | Call | Answer |
| --- | --- | --- | --- |
| 16 Dec | Adviser A | `POST /accounts` for Jordan with `custodyMode: "Custodial"` | 400 `due_diligence_not_approved`. Nothing is written |
| 16 Dec | Adviser A | `POST /accounts` with `custodyMode: "External"` | 201, as today |
| 16 Dec | Adviser A | `POST …/due-diligence/submit` | 204. The record is `Submitted`. The `PUT` of KY1 now answers 400 `errors.Status` |
| 17 Dec | Adviser A | `POST …/due-diligence/approve` | 403: an Adviser does not hold `due-diligence.approve` |
| 17 Dec | Taylor | `GET …/due-diligence`, `GET …/due-diligence/evidence`, and the copy of the passport | 200. The read of the copy is recorded (due-diligence-evidence R34) |
| 17 Dec | Taylor | `POST …/due-diligence/approve` with `{ "level": "Standard", "riskRating": "Low", "riskRatingReason": "New Zealand resident, salary earner, deposits as expected for a retirement plan.", "rowVersion": "…" }` | 204. The record is `Approved`: submission 1, submitted by A, approved by Taylor, rated Low |
| 17 Dec | Adviser A | `POST /accounts`, Custodial | 201. The account has its deposit reference |
| 17 Dec | Adviser A | `GET …/due-diligence` | 200 with `"status": "Approved"`, who approved and when. No rating and no reason: A does not hold `due-diligence.approve` |
| 17 Dec | Jordan | `GET /users/me/due-diligence` | 200 with `"status": "Approved"` and the particulars. No rating, no level, no name of who decided |

On 2027-02-01 Jordan takes the family name "Lee-Tane":

1. A sends `POST …/due-diligence/submissions` → 201 `{ "number": 2 }`: submission 2, in preparation, a copy of submission 1. The record reads `"status": "Approved", "change": "InPreparation"`.
2. A saves the new name with the `PUT` of KY1, records the new passport and a verification of `Name`, and submits. `"change": "Submitted"`.
3. Until Taylor decides, submission 1 stands. Every flow works as before.
4. Taylor approves and keeps the rating. Submission 2 is the approved one; submission 1 is kept with what it held.

On 2027-03-10 Taylor learns something that the firm wants to look at before it takes more money. Taylor sends `POST /users/customers/{customerId}/restrictions` with `{ "reason": "…" }` → 201.

| Then | Answer |
| --- | --- |
| A payment that quotes Jordan's deposit reference arrives | The line is `Unmatched` with `CustomerRestricted`. Nothing is posted. Taylor returns it to the payer, or lifts the restriction and matches it by hand |
| A places a buy order | 400 `customer_restricted`. The detail names no reason |
| A places a sell order, requests a withdrawal to Jordan's verified bank account, or requests an account closure | As today. A second person approves the withdrawal, as today |
| A reads the Customer | `"restricted": true`. No reason |
| Jordan signs in | As today. Nothing on any read of Jordan's says "restricted" |
| Taylor sends `POST …/restrictions/{id}/lift` with a note | 204. The line that waits in suspense is not matched again by itself (deposit-matching R20) |

What the example shows:

- **Two people.** A prepared and submitted; Taylor decided. A cannot approve, and a TenantAdmin who submits cannot approve their own submission.
- **What was approved is kept.** The second approval did not change the first.
- **The gate is one door.** It is on opening a Custodial account. After it, nothing stops by itself.
- **A restriction stops what comes in.** The money and the securities of a Customer can always leave.

---

## 2. Scope

**In**

- Domain: the status of a submission, and the actions on `DueDiligenceRecord`; the decision; `CustomerRestriction`; the risk ratings of a `Tenant`; the new values of `UnmatchedReason` and `MigrationIssueCode`.
- Application: nine commands and three queries under `src/Application/DueDiligence/` and `src/Application/Users/`; the gate and the restriction check, called by the flows of R26, R27 and R33; the reads of KY1 and of customers with their new fields.
- Database: one script.
- HTTP: the routes of §8.
- Seeds: `TestSeed` and the rich seed (§9.1).
- Tests: §10, with the cross-tenant 404 and the 404 of another Adviser's Customer on every route, and one helper for the fixtures of every Custodial flow.

**Out**

- A page: KY4. That item also writes the labels of the new reasons on the pages that exist (§9).
- The enhanced level, a source of wealth with evidence, a verified address, and an approval the firm reserves for a senior person: KY5. `Enhanced` is a reserved name of the level (R18).
- Screening, a hit, and whether an approval waits for an answer: KY6. The gate of this slice does not wait for one: the Act lets the check for a politically exposed person follow the start of the relationship (section 26(1)). KY6 has its spec: an approval is held by a hit that is not decided, and by a missing answer while the Tenant's setting says so ([due-diligence-screening.md](due-diligence-screening.md); accepted 2026-12-14, landed 2026-12-15).
- A reason to look at a record again, a list of what is due, a review date per rating, and a decision that no update is needed: KY7. This slice gives a record a state and a time; it raises nothing. KY7 has its spec: review reasons that the `worker` raises for an approved record, a date of the next review by the risk rating, and a no-update decision; a record that is due stops nothing ([due-diligence-review.md](due-diligence-review.md); accepted 2026-12-15, landed 2026-12-15).
- A company, a trust and further parties: KY8. KY8 has its spec ([due-diligence-entities.md](due-diligence-entities.md); accepted 2026-12-15, landed 2026-12-15).
- A rating the platform computes or proposes (R19; roadmap Q11).
- Taking an approval back. No route un-approves; what stops a Customer is a restriction (R22, point 8).
- An account that opens before verification is complete, which the Act allows as an exception (section 16(3)). No setting offers it (R7, point 4).
- A restriction on one Account, a restriction that ends by a date, and a restriction that also stops a withdrawal. A firm that must not let money leave does not approve the withdrawal (R34).
- Cancelling live orders or open transfers when a restriction is set (R35).
- The end of a business relationship as a fact the platform stores, and the day a record may be destroyed: KY11, KY16. The end has its rules, and the keep-until day is shown: [due-diligence-file-and-register.md](due-diligence-file-and-register.md) R4 to R9 (accepted 2026-12-16, landed 2026-12-17). The removal is still KY16.
- A suspicion record and a report: KY10. This slice has no field for either, and no text of it is shown to a Customer (R43).
- A notice to anyone. A person finds a submitted record on the list of R42.
- A compliance role: KY15. Both new permissions go to the TenantAdmin (roadmap Q6). Its spec: [compliance-role.md](compliance-role.md) (accepted 2026-12-17, landed 2026-12-17).
- A fix of the four-eyes rule ([known issue](../known-issues/four-eyes-rule-separates-accounts.md)). The approval of this slice is as strong as the firm's care with its logins (R17).

---

## 3. Stories

1. As an Adviser I submit the record of my Customer when it is complete and verified, and I am told what is missing when it is not.
2. As a TenantAdmin I read a submitted record and its evidence, set a risk rating with my reason, and approve it; or I decline it, or send it back with a note.
3. As a TenantAdmin I cannot approve a record I submitted myself.
4. As an Adviser I cannot open a Custodial account for a Customer whose record is not approved, and the refusal tells me why.
5. As an Adviser I change the address of an approved Customer in a new submission, and the approved one stands until the change is approved.
6. As a TenantAdmin I restrict a Customer with a reason, and from that moment no receipt is posted, no buy order is placed and no securities are transferred in for them.
7. As a TenantAdmin I can still pay a restricted Customer out and close their account.
8. As an Adviser I see that my Customer is restricted. I do not see why.
9. As a Customer I read whether the firm has approved my record. I never read a rating, a note or that I am restricted.
10. As a TenantAdmin I list the Customers by the state of their record: none, in preparation, submitted, declined, approved, with a change waiting, restricted.
11. As a firm that used the platform before this slice, I keep every account and every flow, and I see which Customers have no record.
12. As the firm I read, years later, what a record held on the day it was approved, who approved it and on which evidence.
13. As a SystemAdmin I set the risk ratings a firm uses, each with the band the identity verification code words its steps for.
14. As the author of the next items I find a status to raise a reason on, a rating to read, and a restriction to set.

---

## 4. Rules

### 4.1 Access

| ID | Rule |
| --- | --- |
| R1 | **Access.** Two new permissions, both held by the TenantAdmin only: `due-diligence.approve` and `customers.restrict`. Submit, return, start, discard and the two reads of submissions take `customers.manage` (TenantAdmin) or `customers.manage-own` (Adviser), with the scope of every `/users/customers` route (customers R17). Approve and decline take `due-diligence.approve`. The three routes of a restriction take `customers.restrict`. Missing or dead Bearer → 401, never 302. A SystemAdmin and a Customer → 403 on every route of this spec; an Adviser → 403 on approve, decline and the routes of a restriction. A disabled current Tenant → 403 (identity-auth §4.5). Every id in a path or a body is a PublicId; a submission is named by its number. A Customer of another Tenant, a Customer who is not assigned to the calling Adviser, an id that is not a Customer, an unknown id, a restriction of another Customer, and a submission number the record does not have → 404, not 403. A third permission, `due-diligence.approve-enhanced`, also held by the TenantAdmin only, is needed with `due-diligence.approve` for an approval at the level `Enhanced` ([due-diligence-enhanced.md](due-diligence-enhanced.md) R1, R3; accepted 2026-12-14, landed 2026-12-14). Since the compliance role the three permissions are among the eight compliance permissions: a ComplianceOfficer holds them, and a TenantAdmin holds them unless the Tenant reserves compliance, in which case a TenantAdmin → 403 where an Adviser gets it. Submit, return, start, discard and the two reads also take a third name, `due-diligence.manage`, which a ComplianceOfficer holds, with every Customer of the Tenant in scope ([compliance-role.md](compliance-role.md) R8, R10, R11, R15; accepted 2026-12-17, landed 2026-12-17). |
| R2 | **Who does what.** The Adviser of the Customer or a TenantAdmin prepares and submits. A TenantAdmin other than the submitter decides (R17). A TenantAdmin restricts. A Customer writes nothing (roadmap Q13). A ComplianceOfficer prepares and submits too, and decides and restricts. Where this spec says "a TenantAdmin" for a decision, a restriction or a read behind `due-diligence.approve` or `customers.restrict`, it means a holder of that permission ([compliance-role.md](compliance-role.md) R20; accepted 2026-12-17, landed 2026-12-17). |
| R3 | **A Disabled Customer.** Their record is submitted and decided, and they are restricted and unrestricted, as an Active one (due-diligence-records R3). The status of a record and a restriction are not `UserStatus`, do not read it and do not change it: a Customer whose record is declined, or who is restricted, signs in and reads as before (roadmap P2). |

### 4.2 The status of a submission and of a record

| ID | Rule |
| --- | --- |
| R4 | **Status of a submission.** One of five. `InPreparation`: the `PUT` of KY1 replaces its content. `Submitted`: it waits for a decision and does not change. `Approved` and `Declined`: decided, and never changed again. `Discarded`: a submission in preparation that was given up (R12). Every submission that exists when this slice lands is `InPreparation`. The **current submission** of a record is the one with the highest number that is not `Discarded`. A record has at most one submission that is `InPreparation` or `Submitted`. |
| R5 | **Status of a record.** Worked out from its submissions and stored on the record. `Approved` when the record has an approved submission; otherwise the status of the current submission: `InPreparation`, `Submitted` or `Declined`. A Customer with no record reads as `None`. `change` says what waits beside an approval: `null` when the record is not `Approved` or its current submission is the latest approved one; otherwise the status of the current submission (`InPreparation`, `Submitted` or `Declined`). The **approved submission** of a record is the approved one with the highest number. The record also keeps `since`, the time its status or its change last changed. |
| R6 | **What a write of KY1 may change.** `PUT /users/customers/{customerId}/due-diligence` writes only a current submission that is `InPreparation`, and the first write of a Customer, which creates the record (due-diligence-records R22). When the current submission is `Submitted` → 400 `errors.Status`, `The record is submitted and cannot be changed. Return it to preparation first.` When it is `Approved` or `Declined` → 400 `errors.Status`, `The record is <approved / declined>. Start a new submission to change it.` |
| R7 | **Ready.** A record is **ready** when its current submission has nothing `missing` (due-diligence-records R18) and no party of it has anything `unverified` (due-diligence-evidence R28). Only a ready record is submitted (R9). No setting lets a record be submitted, or an account be opened, while a name or a date of birth is unverified. At the enhanced level `missing` and `unverified` also name each source the firm examines, and `unverified` the address, so such a record is ready only when it has them ([due-diligence-enhanced.md](due-diligence-enhanced.md) R16 to R18; accepted 2026-12-14, landed 2026-12-14). With related parties, ready reads every party in the submission: nothing of the record's list and of no related party's list is missing, and nothing is unverified that the level asks of a party ([due-diligence-entities.md](due-diligence-entities.md) R23, R24, R30; accepted 2026-12-15, landed 2026-12-15). A verification whose link is open covers as any other, so a record with an open link is ready when nothing is missing or unverified; the staff read says `linkOpen` ([due-diligence-identity-checks.md](due-diligence-identity-checks.md) R30; accepted 2026-12-16, landed 2026-12-16). A verification by reliance covers as any other, and verification records that are awaited hold nothing, so such a record is ready when nothing is missing or unverified; the staff read says `reliedOn` and `relianceRecordsAwaited` ([due-diligence-reliance.md](due-diligence-reliance.md) R16, R20, R33; accepted and landed 2026-12-17). |
| R8 | **Evidence and the current submission.** Where [due-diligence-evidence.md](due-diligence-evidence.md) R23 and R28 say "the submission in preparation", they mean the current submission: a verification copies the name and the date of birth from it and names it, and `unverified` is worked out against it. While the current submission is `Submitted`, a verification is neither recorded nor withdrawn → 400 `errors.Status`, `The record is submitted. Return it to preparation to change its evidence.` So the person who decides reads the evidence that the submission rests on, and it is the same when they decide. While it is `Approved` or `Declined`, a verification may be recorded and names that submission. A document and a copy may be added at any time, and a document on which no verification rests may be removed, as before. |

### 4.3 Submit, return, start, discard

Every action is a `POST` under `/users/customers/{customerId}/due-diligence` and acts on the current submission.

| Action | Route | Permission | From | To |
| --- | --- | --- | --- | --- |
| Submit | `/submit` | `customers.manage` or `customers.manage-own` | `InPreparation` | `Submitted` |
| Return | `/return` | the same | `Submitted` | `InPreparation` |
| Approve | `/approve` | `due-diligence.approve` | `Submitted` | `Approved` |
| Decline | `/decline` | `due-diligence.approve` | `Submitted` | `Declined` |
| Start | `/submissions` | `customers.manage` or `customers.manage-own` | `Approved` or `Declined` | a new submission, `InPreparation` |
| Discard | `/discard` | the same | `InPreparation`, after a decided one | `Discarded` |

| ID | Rule |
| --- | --- |
| R9 | **Submit.** `POST …/submit` → 204. The record must be ready (R7), else 400 `due_diligence_not_ready`; the staff read says what is missing and what is unverified. The submission becomes `Submitted` and keeps the caller's id, their name as it is then, and the time. It also keeps, for each party, the verifications in force that cover its name or its date of birth at that moment (due-diligence-evidence R28): they are the evidence the submission **rests on**. At the enhanced level those are the verifications that cover anything the level asks for, the address and the examined sources among them ([due-diligence-enhanced.md](due-diligence-enhanced.md) R19; accepted 2026-12-14, landed 2026-12-14). It also keeps the review reasons of the record that are open at that moment, which it **answers** ([due-diligence-review.md](due-diligence-review.md) R23; accepted 2026-12-15, landed 2026-12-15). With related parties it keeps, for each party in the submission, the verifications that cover something the level asks of that party ([due-diligence-entities.md](due-diligence-entities.md) R34; accepted 2026-12-15, landed 2026-12-15). A verification is kept with the identity checks it rests on ([due-diligence-identity-checks.md](due-diligence-identity-checks.md) R23; accepted 2026-12-16, landed 2026-12-16). A verification by reliance is kept as any other, with the name of the other firm it kept ([due-diligence-reliance.md](due-diligence-reliance.md) R15, R16; accepted and landed 2026-12-17). |
| R10 | **Return.** `POST …/return` with `{ "note" }` (trimmed, 1 to 1,000 characters, else 400 `errors.Note`) → 204. The submission is `InPreparation` again and can be written. It keeps who returned it, when and the note, of the last return only; who submitted it and what it rested on are cleared. Anyone who may write the record may return it: the submitter takes a submission back, and a TenantAdmin sends one back. A return is not a decision, so the four-eyes rule does not apply to it. A return also clears the review reasons the submission answered ([due-diligence-review.md](due-diligence-review.md) R23; accepted 2026-12-15, landed 2026-12-15). |
| R11 | **Start.** `POST …/submissions` → 201 `{ "number" }`. When the current submission is `Approved` or `Declined`, the record gets a new submission with the next number, `InPreparation`, whose content is a copy of the current one: the particulars of each party and the relationship. Otherwise → 400 `errors.Status`, `A new submission can be started only when the record is approved or declined.` This is how a change after an approval is made, how a declined record is prepared again, and how a rating is looked at again: a submission whose content equals the one before it may be submitted (roadmap Q15, P4). The copy holds every party in the current submission, with what each related party is to the Customer ([due-diligence-entities.md](due-diligence-entities.md) R34; accepted 2026-12-15, landed 2026-12-15). |
| R12 | **Discard.** `POST …/discard` → 204, for a current submission that is `InPreparation` when the record has an earlier submission that is `Approved` or `Declined`. Otherwise → 400 `errors.Status`. The submission becomes `Discarded` with who and when, and its content is cleared: the particulars of each party and the relationship become empty. It was a working paper, and what it held is not kept (due-diligence-records R30). The row stays, because a verification may name it (due-diligence-evidence R23); such a verification keeps the values it verified. The current submission is then the one before it. The first submission of a record cannot be discarded: a record is never deleted (due-diligence-records R4). The related parties leave a discarded submission, which holds the Customer party alone ([due-diligence-entities.md](due-diligence-entities.md) R9, R34; accepted 2026-12-15, landed 2026-12-15). |
| R13 | **Every action.** The body carries `rowVersion`, the row version of the record that the staff read returned; missing → 400 `errors.RowVersion`, stale → 409 `stale_row_version`. Each action changes the row version. A submission that is not in the "From" status of the table → 400 `errors.Status`, `The record is <status> and cannot be <submitted / returned / approved / declined / discarded>.` No `Idempotency-Key`: the status and the row version make a repeat a 400 or a 409. A body with any field its rule does not name → 400. For a Customer with no record, submit → 400 `due_diligence_not_ready`, since everything is missing, and every other action → 400 `errors.Status`, `The customer has no due diligence record.` It is not a 404: 404 means that the caller cannot see the Customer (due-diligence-records R21). |
| R14 | **Numbers.** Submissions are numbered from 1 and a number is never used again, also not after a discard. |

### 4.4 The decision

| ID | Rule |
| --- | --- |
| R15 | **Approve.** `POST …/approve` with `level` (R18), `riskRating` and `riskRatingReason` (R19), an optional `note` (trimmed, 1 to 1,000 characters) and `rowVersion` → 204. The submission becomes `Approved`. An approval is held, with 400 `due_diligence_not_screened`, while a hit of a party of the submission is not decided and, while the Tenant's `approvalWaits` is `true`, while a party has no screening that covers it ([due-diligence-screening.md](due-diligence-screening.md) R33, R34, R40; accepted 2026-12-14, landed 2026-12-15). An approval also closes the review reasons its submission answers ([due-diligence-review.md](due-diligence-review.md) R24; accepted 2026-12-15, landed 2026-12-15). |
| R16 | **Decline.** `POST …/decline` with `{ "note", "rowVersion" }` → 204; `note` is required (trimmed, 1 to 1,000 characters, else 400 `errors.Note`): it says why. The submission becomes `Declined`. A decline carries no level and no rating. |
| R17 | **Four eyes.** Approve and decline are refused when the caller is the person who submitted the submission → 400 `errors.Status`, `A due diligence record must be approved by someone other than the person who submitted it.` This holds for every Tenant, also one with a single TenantAdmin: there an Adviser submits, or the firm has a second TenantAdmin (withdrawals R28). The rule compares the person who decides with the person who submitted, and with nobody else: a TenantAdmin who wrote a particular or recorded a verification may decide on a submission that another person submitted. It compares two person ids, not two humans ([known issue](../known-issues/four-eyes-rule-separates-accounts.md)). The person who decides is a holder of `due-diligence.approve`, a ComplianceOfficer among them: an officer who submitted does not decide, and in a Tenant that reserves compliance the person who decides is an account that no TenantAdmin created ([compliance-role.md](compliance-role.md) R19; accepted 2026-12-17, landed 2026-12-17). |
| R18 | **Level.** `level` is required on approve: the level of due diligence the firm applied. The only value a write accepts is `Standard`. `Enhanced` and `Simplified` are reserved names: a write that sends one → 400 `errors.Level`, `Level must be Standard.` Any other value → 400. KY5 opens `Enhanced`. `Enhanced` is open: `level` is `Standard` or `Enhanced` and must be the level the submission was prepared at, else 400 `errors.Level`; `Simplified` stays reserved, with the message `Level must be Standard or Enhanced.` ([due-diligence-enhanced.md](due-diligence-enhanced.md) R4, R5; accepted 2026-12-14, landed 2026-12-14). |
| R19 | **Risk rating.** `riskRating` is required on approve: the name of one rating of the Tenant's list (R23), matched after trimming and without regard to case; else 400 `errors.RiskRating`, `RiskRating must be a risk rating of the firm.` `riskRatingReason` is required: trimmed, 1 to 1,000 characters, else 400 `errors.RiskRatingReason`. The person who approves sets both. The platform computes no rating and proposes none (roadmap Q11, P1). A rating is changed by a later approval: a new submission (R11), submitted and approved. |
| R20 | **What a decided submission keeps.** Its content, as it was submitted: the particulars of each party and the relationship. Who submitted it and when; who decided and when; each with the name as it was then. The note. For an approval: the level, the name and the band of the risk rating as the Tenant's list had them (R23), and the reason. The Adviser of the Customer at the decision, id and name, because the platform keeps no history of assignments. The verifications it rests on (R9). None of it is changed by any later write: not by a later submission, a change of the Tenant's list, a reassignment of the Customer, a rename of a person, or the withdrawal of a verification (roadmap P4). It also keeps the enhanced part and the source of wealth with the content, and the indicators the platform held at the decision ([due-diligence-enhanced.md](due-diligence-enhanced.md) R29; accepted 2026-12-14, landed 2026-12-14). It also keeps `screened`, whether the record was screened at the decision, and two more indicators ([due-diligence-screening.md](due-diligence-screening.md) R39; accepted 2026-12-14, landed 2026-12-15). It also keeps its parties as they were: who was in it, the particulars of each, and what each related party was to the Customer. The kind of holder is the record's, and it is fixed once the record has a decision ([due-diligence-entities.md](due-diligence-entities.md) R6, R34; accepted 2026-12-15, landed 2026-12-15). The band it keeps gives the numbers of the monitoring rules for the Customer while the submission is the approved one ([account-monitoring.md](account-monitoring.md) R32; accepted 2026-12-16, landed 2026-12-16). |
| R21 | **What a decision does.** An approval makes the record `Approved` and its submission the approved submission. An earlier approved submission stays `Approved` and is kept as it was. A decline while the record has no approved submission leaves the gate shut. A decline of a later submission takes nothing back: the approved submission stands, the record stays `Approved` with `"change": "Declined"`, and no flow is stopped. A firm that wants to stop the Customer sets a restriction (R30). An approval is also a review of the record: the day of its next review is counted from it ([due-diligence-review.md](due-diligence-review.md) R10, R29; accepted 2026-12-15, landed 2026-12-15). |
| R22 | **What an approval is not.** It is the statement of one person of the firm that they approved a record on a day. It is not a claim that the identity is verified as the law asks or that the firm has met its duties (roadmap P9). No route takes an approval back. When a verification that the approved submission rests on is withdrawn later, the staff read says so (`evidenceWithdrawn`, R39) and nothing is stopped: a person decides what follows (roadmap Q4). A new submission needs no new verification while the name and the date of birth are the same: the earlier ones still cover them, and the Act does not ask a firm to verify again what it verified before (section 11(4)). The withdrawal of a verification that the approved submission rests on also raises a review reason, `EvidenceWithdrawn`, which stops nothing either ([due-diligence-review.md](due-diligence-review.md) R14; accepted 2026-12-15, landed 2026-12-15). |

### 4.5 The risk ratings of a Tenant

| ID | Rule |
| --- | --- |
| R23 | **The list.** Every Tenant has **risk ratings**: a list of 1 to 10 entries in an order, each `{ "name", "band" }`. `name`: trimmed, 1 to 50 characters, used once in the list without regard to case, stored as typed. `band`: `Low`, `Medium` or `High`, the three ratings the Identity Verification Code of Practice 2026 words its steps for; a firm with another scale says here how each of its ratings maps to them. The starting list is `Low` / `Low`, `Medium` / `Medium`, `High` / `High`. It is a starting value and not a rule of law: the scale is the firm's (roadmap P10). Each entry also says whether the rating needs the enhanced level, `requiresEnhanced`, which starts as `true` for the band `High`; an approval at `Standard` with such a rating → 400 `errors.Level` ([due-diligence-enhanced.md](due-diligence-enhanced.md) R28, R33; accepted 2026-12-14, landed 2026-12-14). Each entry also says after how many months a record with the rating is due for review again, `reviewMonths`: `null` or 1 to 120, which starts as `null` for the band `Low`, 24 for `Medium` and 12 for `High` ([due-diligence-review.md](due-diligence-review.md) R31; accepted 2026-12-15, landed 2026-12-15). The band of a rating also gives the numbers of the monitoring rules of the Tenant's `monitoring`, and a Customer with no approved submission gets those of `High` ([account-monitoring.md](account-monitoring.md) R30, R32; accepted 2026-12-16, landed 2026-12-16). |
| R24 | **Who writes it.** A SystemAdmin, with the Tenant (`tenants.manage`), as the allowed custody modes and the firm details are written. `riskRatings` is optional on `POST /tenants` (omitted or `null`: the starting list) and on `PUT /tenants/{id}` (omitted or `null`: unchanged; present: the array replaces the list). A wrong shape → 400 `errors.RiskRatings`, `RiskRatings must list 1 to 10 ratings, each with a name of 1 to 50 characters used once and a band of Low, Medium or High.` The tenant item carries `riskRatings` on every read of it. The script gives every Tenant that exists the starting list, and a Tenant made through the Domain factory without a stated list gets it too. `requiresEnhanced` is optional on each entry of a write, and the tenant item carries it ([due-diligence-enhanced.md](due-diligence-enhanced.md) R33; accepted 2026-12-14, landed 2026-12-14). `reviewMonths` is optional on each entry of a write, and the tenant item carries it ([due-diligence-review.md](due-diligence-review.md) R31, R42; accepted 2026-12-15, landed 2026-12-15). |
| R25 | **A change of the list changes no decision.** A decided submission keeps the name and the band it was given (R20). A rating that is renamed or removed stays on the approvals that carry it. Only approve reads the list. |

### 4.6 The gate

| ID | Rule |
| --- | --- |
| R26 | **The gate on opening.** `POST /accounts` with `custodyMode: "Custodial"` needs a Customer whose record is `Approved` (R5), else 400 `due_diligence_not_approved`, title `Due diligence is not approved`, detail `A Custodial account can be opened once the customer's due diligence record is approved.` No account is written. It holds for every caller that can create an account: a TenantAdmin, an Adviser, and a SystemAdmin with `tenantId`. It runs in the handler after the checks of tenant-custody-modes R8 and the client money account check (client-money-accounts R11, R12): first the restriction (R33), then this rule. An External account needs no record and opens as today (roadmap P3, Q2). Before the restriction and this rule, the handler refuses a Customer whose business relationship has ended: 400 `business_relationship_ended`, for a Custodial and for an External account ([due-diligence-file-and-register.md](due-diligence-file-and-register.md) R7; accepted 2026-12-16, landed 2026-12-17). |
| R27 | **The gate on reopening.** `POST /accounts/{id}/reopen` of a Custodial account runs the same two checks, after the Disabled-Customer check (accounts R6): a reopened account takes receipts again under its deposit reference. A Closed account that is already Open answers 204 as today (accounts R12). Reopening an External account does not change. A reopen for a Customer whose business relationship has ended is refused with 400 `business_relationship_ended`, after the Disabled-Customer check and before the two checks above, for both custody modes ([due-diligence-file-and-register.md](due-diligence-file-and-register.md) R7; accepted 2026-12-16, landed 2026-12-17). |
| R28 | **One door.** No other flow reads the status of a record. A record whose change was declined, whose evidence was withdrawn, or that was never approved while its Customer holds accounts from before (R29), stops nothing on an account that exists: receipts are matched, orders are placed and withdrawals are paid as today. What stops an account that exists is a restriction (roadmap Q4). A record that is due for review stops nothing either: no flow reads a review reason ([due-diligence-review.md](due-diligence-review.md) R8; accepted 2026-12-15, landed 2026-12-15). |
| R29 | **Customers that exist when this slice lands.** Nothing is back-filled. A Customer with no record reads as `None`; one with a record from KY1 reads as `InPreparation`. Each keeps the accounts they have, Custodial ones too, and every flow on them. A new Custodial account, and the reopening of a Closed one, needs an approved record. The list of R42 shows them. They are not the "existing customers" of the Act, which are customers from before the Act applied to a firm (section 5(1)), and the platform does not say what a firm owes for them (roadmap Q5). |

### 4.7 The restriction

| ID | Rule |
| --- | --- |
| R30 | **Restriction.** A mark on a Customer, set by a TenantAdmin with a reason, in force until a TenantAdmin lifts it. `POST /users/customers/{customerId}/restrictions` with `{ "reason" }` (trimmed, 1 to 1,000 characters, else 400 `errors.Reason`) → 201 `{ "id" }`. It keeps who set it, with the name as it is then, and when. A Customer has at most one restriction in force: a second → 400 `errors.Customer`, `The customer is already restricted.` A Customer needs no record and no account to be restricted. The platform also sets a restriction, in the name of the person who decided, when a screening hit on a sanctions list is marked as a match, with a reason that says so ([due-diligence-screening.md](due-diligence-screening.md) R36; accepted 2026-12-14, landed 2026-12-15). An alert of account monitoring sets no restriction and lifts none: a firm that wants to stop a Customer after an alert sets one by hand ([account-monitoring.md](account-monitoring.md) R6; accepted 2026-12-16, landed 2026-12-16). |
| R31 | **Lift.** `POST /users/customers/{customerId}/restrictions/{id}/lift` with `{ "note" }` (trimmed, 1 to 1,000 characters, else 400 `errors.Note`) → 204. It keeps who lifted it, when and the note. A restriction that is already lifted → 400 `errors.Restriction`, `The restriction is already lifted.` One person may set and lift: the four-eyes rule does not apply. A restriction is never changed otherwise and never deleted; a Customer who is restricted again gets a new one. |
| R32 | **A restricted Customer** is one with a restriction in force. |
| R33 | **What a restriction refuses.** For a restricted Customer, on Custodial accounts only: |

| Flow | Refusal |
| --- | --- |
| Opening a Custodial account, and reopening one (R26, R27) | 400 `customer_restricted` |
| A receipt that deposit matching would post (deposit-matching R17) | The line becomes `Unmatched` with the new reason `CustomerRestricted`, checked directly after `CustomerDisabled`. Nothing is posted |
| A TenantAdmin's match of a receipt to an Account of the Customer (`POST /statement-lines/{id}/match` with `accountId`) | 400 `customer_restricted` |
| A buy order (`POST /orders` with side `Buy`) | 400 `customer_restricted` |
| A rebalance: propose, confirm and each wave (rebalances R6) | `account_not_eligible`, `The account's customer is restricted.` |
| An in-kind transfer `In`: request and approve | 400 `customer_restricted` |
| A migration batch with an entry for an Account of the Customer | The new issue `CustomerRestricted` on the entry, after `CustomerDisabled`; the batch is not valid (migration-batches R9) |

| ID | Rule |
| --- | --- |
| R34 | **What a restriction never refuses.** A withdrawal to a verified nominated bank account, requested and approved as today, and its payout. Adding, verifying, rejecting and removing a nominated bank account. An account closure. A sell order. An in-kind transfer `Out`. A transfer of cash or a conversion between two Custodial accounts of the Customer. An adjustment request and its approval. Every write on an External account, and opening one. Every read, and the sign-in. And what the platform books from an outside fact or from its own runs: a fill, a broken trade, a trade settlement, a dividend and its tax, a corporate action, interest, the advisory fee, a returned payout (deposit-matching R19, orders R29, corporate-actions R13). A firm whose relationship with a Customer ends gives the Customer's funds back (roadmap §2), so the way out stays open; whether a payment may leave in a given case is decided by the TenantAdmin who approves the withdrawal or the transfer out, which a second person does today. |
| R35 | **What is already under way.** Setting a restriction cancels nothing. A live order stays with the broker and its fills are booked; an approved transfer in that the custodian completes is booked. A person cancels what should not go on, with the routes of today. |
| R36 | **Where the check runs.** In each flow of R33 directly after its Disabled-Customer check, under the Account lock where the flow has one. It reads the restriction in force at that moment. A lift does not replay anything: a receipt that went to suspense is matched by a TenantAdmin (deposit-matching R20). |
| R37 | **The refusal.** `customer_restricted` is a 400 with the title `Customer is restricted` and a detail that names the action and never the reason, for example `Cannot place a buy order while the customer is restricted. A firm administrator can lift the restriction.` Only staff reach a route that returns it. The last sentence of the detail becomes `The firm can lift the restriction.`, since in a Tenant that reserves compliance a firm administrator cannot ([compliance-role.md](compliance-role.md) R20; accepted 2026-12-17, landed 2026-12-17). |
| R38 | **Who knows.** That a Customer is restricted is on the Customer item and list for the staff who read the Customer (`restricted`, R42). The reason, who set it, the note of a lift and the history are read with `customers.restrict` only (`GET /users/customers/{customerId}/restrictions` → the restrictions of the Customer, newest first, in the list envelope). A Customer is never told: no read a Customer can call carries the mark, a reason, the unmatched reason of a line or an issue of a batch (roadmap P8). A ComplianceOfficer holds `customers.restrict`; a TenantAdmin of a Tenant that reserves compliance does not, and reads the mark and no reason ([compliance-role.md](compliance-role.md) R8, R15; accepted 2026-12-17, landed 2026-12-17). |

### 4.8 The reads

| ID | Rule |
| --- | --- |
| R39 | **The staff read.** `GET /users/customers/{customerId}/due-diligence` (due-diligence-records R20) returns the content of the current submission and gains: `status` and `change` (R5); `since`; `ready` (R7); `submission`, `{ number, status, submittedBy, submittedAt, returned, decision }` of the current submission, where `returned` is `null` or `{ by, at, note }` and `decision` is `null` or the object below; and `approved`, `null` or `{ number, decision, evidenceWithdrawn }` of the approved submission. A decision is `{ outcome, by, at, adviser, level, note, riskRating, riskRatingReason }`: `outcome` is `Approved` or `Declined`; `riskRating` is `{ name, band }`. `evidenceWithdrawn` is `true` when a verification the approved submission rests on has been withdrawn since. A person is `{ id, name }` with the name the submission kept. For a Customer with no record: `"status": "None"`, `false` for `ready`, and `null` for the rest. It also gains `level`, `enhanced`, `indicators` and `relationship.sourceOfWealth`, and each decision `indicators` ([due-diligence-enhanced.md](due-diligence-enhanced.md) R34; accepted 2026-12-14, landed 2026-12-14). It also gains `screening`: whether an answer of the screening is there and whether the Tenant's approvals wait for one, and, for a caller who holds `due-diligence.screen`, whether the record is screened, how many hits wait and which kinds have a match; each decision gains `screened` ([due-diligence-screening.md](due-diligence-screening.md) R39, R41; accepted 2026-12-14, landed 2026-12-15). It also gains `review`: whether the record is due for review and since when, when it was last reviewed, the kinds of the open review reasons the caller may read, and, for a caller who holds `due-diligence.approve`, the day of the next review ([due-diligence-review.md](due-diligence-review.md) R34; accepted 2026-12-15, landed 2026-12-15). Each party entry also gains `reliedOn` and `relianceRecordsAwaited`, and `review.reasons` may name the kind `RelianceEnded` ([due-diligence-reliance.md](due-diligence-reliance.md) R21, R33; accepted and landed 2026-12-17). |
| R40 | **What only the people who decide read.** `riskRating`, `riskRatingReason` and the `note` of an approval are returned to a caller who holds `due-diligence.approve`. For any other caller the three fields are left out of the decision. The level, who decided and when, and the note of a decline or of a return are read by everyone who reads the record: the person who prepared a record must know why it came back (roadmap Q9). A ComplianceOfficer holds `due-diligence.approve`; a TenantAdmin of a Tenant that reserves compliance does not, and reads a decision as an Adviser reads it ([compliance-role.md](compliance-role.md) R15; accepted 2026-12-17, landed 2026-12-17). |
| R41 | **The submissions.** `GET …/due-diligence/submissions` → the submissions of the record in the list envelope, newest number first: `number`, `status`, `submittedBy`, `submittedAt`, `returned`, `decision`, and `discarded` (`null` or `{ by, at }`). `GET …/due-diligence/submissions/{number}` → one, with its content (`parties` with `id`, `kind`, `role` and `person`; `relationship`) and `restsOn`, the ids of the verifications it rests on; the evidence read returns each of them (due-diligence-evidence R31). A discarded submission has empty content. R40 holds for both. Each line also has `level`, and one submission its enhanced part ([due-diligence-enhanced.md](due-diligence-enhanced.md) R35; accepted 2026-12-14, landed 2026-12-14). Each decision also has `screened` ([due-diligence-screening.md](due-diligence-screening.md) R39; accepted 2026-12-14, landed 2026-12-15). One submission also has `answers`, the review reasons it answers ([due-diligence-review.md](due-diligence-review.md) R37; accepted 2026-12-15, landed 2026-12-15). |
| R42 | **The Customer item and list.** The item of `GET /users/customers/{id}` and each item of `GET /users/customers` gain `dueDiligence`, `{ "status", "change", "since" }`, and `restricted` (`true` or `false`). The list gains two filters: `dueDiligenceStatus`, one or more names of `None`, `InPreparation`, `Submitted`, `Declined` and `Approved`, comma-separated (an unknown name → 400 `errors.DueDiligenceStatus`), and `restricted` (`true` or `false`; any other value → 400 `errors.Restricted`). They combine with the other filters by "and", inside the caller's scope. This is the list of the Customers with no record that due-diligence-records R25 left to this item. The item gains no rating, no level and no name of a person. A third filter, by the current submission, is R48. `dueDiligence` also gains `reviewDue`, and the list a filter of the same name ([due-diligence-review.md](due-diligence-review.md) R40; accepted 2026-12-15, landed 2026-12-15). |
| R43 | **The Customer's own read.** `GET /users/me/due-diligence` (due-diligence-records R24) gains `status`: `Approved` when the record is `Approved`, else `InProgress`. It returns the particulars of the current submission, as today. Nothing else of this spec reaches a Customer: no `change`, no level, no rating, no note, no name of who submitted or decided, no restriction (roadmap P8, Q13). The words a page shows for the two values are KY4's: "Approved" and "In progress" ([customer-portal-due-diligence.md](../customer-portal/customer-portal-due-diligence.md) C102; accepted 2026-12-14, landed 2026-12-14). |
| R44 | **The tenant item** carries `riskRatings` (R24). |
| R48 | **A filter by the current submission.** `GET /users/customers` takes an optional `dueDiligenceSubmissionStatus`: one or more names of `None`, `InPreparation`, `Submitted`, `Declined` and `Approved`, comma-separated; an unknown name → 400 `errors.DueDiligenceSubmissionStatus`. It keeps the Customers whose record has a current submission (R4) of one of those statuses, and with `None` the Customers with no record. For a record that is the `change` of R5 when it is not `null`, and the `status` otherwise. It combines with the other filters by "and", inside the caller's scope, before paging, and `totalCount` counts the filtered set. The Customer item does not change. `dueDiligenceStatus` (R42) filters by the status of the record, so it does not list a change that waits beside an approval; this filter does. Added by [adviser-portal-due-diligence.md](../adviser-portal/adviser-portal-due-diligence.md), "Server part" S1 (accepted 2026-12-14, landed 2026-12-14). |

### 4.9 What never leaves, and what stays

| ID | Rule |
| --- | --- |
| R45 | **Nowhere else.** A rating, its reason, a note of a decision or of a return, and the reason or the note of a restriction are returned by the routes of this spec and by nothing else: no report, no export, no item of another resource. No domain event and no outbox event is raised by an action of this spec, and no job runs for it. Two documents print them since: the due diligence file of a Customer, for a holder of `due-diligence.file`, with every decision, rating, reason and note and the reasons of the restrictions; and the Due Diligence Register, with the state of each record, the level, the rating and the days of the approvals, and the mark of a restriction without its reason ([due-diligence-file-and-register.md](due-diligence-file-and-register.md) R53; accepted 2026-12-16, landed 2026-12-17). A reliance file prints none of them: it holds the day and the level of the approval, and no rating, reason or note ([due-diligence-reliance.md](due-diligence-reliance.md) R25, R26; accepted and landed 2026-12-17). |
| R46 | **Not in a log.** No log line, validation message or problem detail carries a note, a reason or the name of a rating. The request log names the command, the caller, the Customer and the ids of the path; each command of this spec that carries a text is a class whose `ToString()` prints that and nothing else ([known issue](../known-issues/request-log-prints-record-requests.md)). A test proves it for actions that succeed and actions that fail. |
| R47 | **What stays.** A submission is never deleted; a decided one is never changed. A restriction is never deleted. The records of how a business relationship was established, and of a risk rating with the dates of its reviews, are kept for at least 5 years after the relationship ends (the Act, section 51(1); regulations 12AC(2) and 15N(2)); this slice deletes nothing by a date, and the end of that time is KY16. A review reason and a no-update decision are never deleted either ([due-diligence-review.md](due-diligence-review.md) R45; accepted 2026-12-15, landed 2026-12-15). Since then the day through which the records of a Customer who has left are kept is shown, as the keep-until day; nothing is removed on it, and the removal is still KY16 ([due-diligence-file-and-register.md](due-diligence-file-and-register.md) R9, R56; accepted 2026-12-16, landed 2026-12-17). |

Policies added: `due-diligence.approve`, `customers.restrict`.

---

## 5. Domain

| Type | Kind | Notes |
| --- | --- | --- |
| `DueDiligenceRecord` | aggregate (changed) | Gains `Status`, `ChangeStatus` and `StatusAt` (R5), and the actions `Submit(by, at, restsOn)`, `Return(by, at, note)`, `Approve(by, at, level, rating, reason, note, adviser)`, `Decline(by, at, note, adviser)`, `StartSubmission(by, at)` and `Discard(by, at)`. `Prepare` (due-diligence-records §5) refuses a current submission that is not in preparation (R6). `CurrentSubmission` and `ApprovedSubmission` are R4 and R5. `IsReady(unverified)` is R7; what is unverified is given to it by the handler |
| `DueDiligenceSubmission` | entity (changed) | Gains `Status`; who submitted, returned, decided and discarded it, each with a kept name and a time; the notes; `Level`; `RiskRatingName`, `RiskRatingBand`, `RiskRatingReason`; the Adviser at the decision; the verifications it rests on |
| `DueDiligenceSubmissionStatus` | enum (new) | `InPreparation = 0`, `Submitted = 1`, `Approved = 2`, `Declined = 3`, `Discarded = 4`. A record's `Status` uses the first four and its `ChangeStatus` 0, 1 and 3 |
| `DueDiligenceLevel` | enum (new) | `Standard`. Reserved names, accepted by no write: `Enhanced`, `Simplified` |
| `RiskBand` | enum (new) | `Low`, `Medium`, `High` |
| `RiskRating` | value object (new) | `Name` and `Band`. Holds the shape of R23 |
| `Tenant` | aggregate (changed) | Gains `RiskRatings`, an ordered list of `RiskRating`. `Tenant.Create` gives the starting list; `SetRiskRatings(list)` holds R23 |
| `CustomerRestriction` | aggregate (new) | Tenant, Customer, `Reason`, who set it and when, who lifted it, when and the note. `Set(…)` holds R30; `Lift(by, at, note)` holds R31; `InForce` |
| `UnmatchedReason` | enum (existing) | Add `CustomerRestricted = 15` |
| `MigrationIssueCode` | enum (existing) | Add `CustomerRestricted`, with the next free value, reported after `CustomerDisabled` |
| `IdentityVerification` | — | Unchanged. It names the current submission (R8) |

Invariants:

- A record has at most one submission that is `InPreparation` or `Submitted`.
- A `Submitted`, `Approved` or `Declined` submission has who submitted it and when. An `Approved` or `Declined` one has who decided and when. An `Approved` one has a level, a rating with its band, and a reason; a `Declined` one has a note and none of the three.
- The person who decided is not the person who submitted.
- A `Discarded` submission has empty content, and a number above 1.
- A record's `Status` is `Approved` exactly when it has an approved submission.
- A Tenant has 1 to 10 risk ratings with different names.
- A Customer has at most one restriction that is not lifted. A lifted one has who, when and a note, all three.
- The actions depend on the record, the caller and the time they are given, and on nothing else: no clock, no store.

Domain events:

- None.

Update [domain-model.md](../domain-model.md) in the same change.

---

## 6. Database

| Table | Change | Index / FK |
| --- | --- | --- |
| `DueDiligenceRecords` | alter. Add `Status int` (0 for every row that exists), `ChangeStatus int NULL`, `StatusAt datetimeoffset` (the row's last change for every row that exists) | CHECK `Status` 0 to 3; CHECK `ChangeStatus` is null, 0, 1 or 3; CHECK `ChangeStatus` only when `Status = 2`. Index `(TenantId, Status)` |
| `DueDiligenceSubmissions` | alter. Add `Status int` (0 for every row that exists); `SubmittedByUserId NULL`, `SubmittedByName nvarchar(200) NULL`, `SubmittedAt NULL`; `ReturnedByUserId NULL`, `ReturnedByName nvarchar(200) NULL`, `ReturnedAt NULL`, `ReturnNote nvarchar(1000) NULL`; `DecidedByUserId NULL`, `DecidedByName nvarchar(200) NULL`, `DecidedAt NULL`, `DecisionNote nvarchar(1000) NULL`; `Level int NULL`, `RiskRatingName nvarchar(50) NULL`, `RiskRatingBand int NULL`, `RiskRatingReason nvarchar(1000) NULL`; `AdviserUserId NULL`, `AdviserName nvarchar(200) NULL`; `DiscardedByUserId NULL`, `DiscardedAt NULL` | FK of each user column, with `TenantId`, → `Users`. Unique filtered `(RecordId) WHERE Status IN (0, 1)`. CHECK `Status` 0 to 4; CHECK the three submit columns all set when `Status` is 1, 2 or 3 and all null otherwise; CHECK the four return columns all set or all null; CHECK who decided, when and the Adviser set exactly when `Status` is 2 or 3; CHECK `Level`, the rating name, its band and its reason all set when `Status = 2` and all null otherwise; CHECK `Level = 0`; CHECK `RiskRatingBand` 0 to 2; CHECK `DecisionNote` set when `Status = 3`; CHECK the two discard columns set exactly when `Status = 4`; CHECK `Number > 1` when `Status = 4` |
| `DueDiligenceSubmissionVerifications` | add. `SubmissionId`, `VerificationId`, `TenantId` | PK `(SubmissionId, VerificationId)`. FK `(TenantId, SubmissionId)` → `DueDiligenceSubmissions`; `(TenantId, VerificationId)` → `DueDiligenceVerifications`. Index `(VerificationId)` |
| `TenantRiskRatings` | add. `TenantId`, `Position int`, `Name nvarchar(50)`, `Band int`. Three rows for every Tenant that exists | PK `(TenantId, Position)`. Unique `(TenantId, Name)`. FK `TenantId` → `Tenants`. CHECK `Position` 0 to 9; CHECK `Band` 0 to 2 |
| `CustomerRestrictions` | add. `Id`, `PublicId`, `TenantId`, `CustomerId`, `Reason nvarchar(1000)`, `SetByUserId`, `SetByName nvarchar(200)`, `SetAt`, `LiftedByUserId NULL`, `LiftedByName nvarchar(200) NULL`, `LiftedAt NULL`, `LiftNote nvarchar(1000) NULL`. RowVersion + audit | `PublicId` unique. Unique `(TenantId, Id)`. FK `(TenantId, CustomerId)`, `(TenantId, SetByUserId)` and `(TenantId, LiftedByUserId)` → `Users`. Unique filtered `(CustomerId) WHERE LiftedAt IS NULL`. Index `(CustomerId, SetAt)`. CHECK the four lift columns all set or all null |
| `BankStatementLines` | alter. `CK_BankStatementLines_UnmatchedReason` allows 15 | — |

Every FK is RESTRICT. No Customer gets a record and no record gets a decision from the script (R29). A discarded submission keeps its rows in `DueDiligencePersonParticulars` with every value null, which the CHECKs of script `0082` allow. The issues of a migration batch are never stored (migration-batches R11), so the new issue needs no column.

Script: `database/schema/0084_due_diligence_decision.sql`.

Update [database-design.md](../database-design.md) in the same change. Do not add EF migrations.

---

## 7. Application use cases

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Command | `SubmitDueDiligence` (new) | none | R1, R7, R9, R13 |
| Command | `ReturnDueDiligence` (new) | none | R1, R10, R13 |
| Command | `ApproveDueDiligence` (new) | none | R1, R13, R15, R17 to R20 |
| Command | `DeclineDueDiligence` (new) | none | R1, R13, R16, R17, R20 |
| Command | `StartDueDiligenceSubmission` (new) | number | R1, R11, R13 |
| Command | `DiscardDueDiligenceSubmission` (new) | none | R1, R12, R13 |
| Command | `RestrictCustomer` (new) | id | R1, R30 |
| Command | `LiftCustomerRestriction` (new) | none | R1, R31 |
| Query | `GetDueDiligenceSubmissions`, `GetDueDiligenceSubmission` (new) | envelope; item | R1, R40, R41 |
| Query | `GetCustomerRestrictions` (new) | envelope | R1, R38 |
| Command | `SaveCustomerDueDiligence`, `RecordIdentityVerification`, `WithdrawIdentityVerification` (changed) | as today | R6, R8 |
| Query | `GetCustomerDueDiligence`, `GetMyDueDiligence`, `GetCustomers`, `GetCustomerById` (changed) | their items with the new fields | R39, R40, R42, R43 |
| Command | `CreateTenant`, `UpdateTenant`; the tenant reads (changed) | as today | R23, R24, R44 |
| Command | `CreateAccount`, `ReopenAccount` (changed) | as today | R26, R27, R33 |
| Flows | `ProcessStatementLines`, the match of a statement line, the order checks, the rebalance eligibility, the in-kind transfer rules, the migration batch validator (changed) | as today | R33, R36 |

The actions on a record are in `src/Application/DueDiligence/`, that of KY1 and KY2; the feature partition stays `DueDiligence`. The commands and the read of a restriction are with the Customer commands in `src/Application/Users/`. Every use case of a Customer route loads the Customer with the scope of the Customer routes and gets the same 404.

Where each rule lives:

| Rule | Where |
| --- | --- |
| The statuses and what each action may do (R4 to R6, R9 to R17, R20, R21) | `DueDiligenceRecord` in Domain |
| Ready (R7) | The handler works out `unverified` with the reader of KY2 and gives it to the aggregate |
| What a submission rests on (R9) | The submit handler asks the verifications of each party for what they cover (due-diligence-evidence R28) |
| The rating is on the Tenant's list (R19) | The approve handler reads the Tenant; the validator holds the shape |
| The gate (R26, R27) | One service, `DueDiligenceGate`, called by `CreateAccount` and `ReopenAccount` |
| The restriction check (R33, R36) | One service, `CustomerRestrictions.IsRestrictedAsync` and `EnsureNotRestrictedAsync`, called by each flow of R33 beside its Disabled-Customer check |
| What only the people who decide read (R40) | The readers ask the current user for `due-diligence.approve` |
| Nothing of a text in the request log (R46) | Each command with a note or a reason is a class whose `ToString()` names the command and the ids of the path |

No port. No job: nothing in this slice happens without a person.

---

## 8. API

Under `/users/customers/{customerId}`; the table leaves that prefix out.

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| POST | `/due-diligence/submit` | `customers.manage` or `customers.manage-own` | 204 (R9) | 400 / 401 / 403 / 404 / 409 |
| POST | `/due-diligence/return` | the same | 204 (R10) | 400 / 401 / 403 / 404 / 409 |
| POST | `/due-diligence/approve` | `due-diligence.approve` | 204 (R15) | 400 / 401 / 403 / 404 / 409 |
| POST | `/due-diligence/decline` | `due-diligence.approve` | 204 (R16) | 400 / 401 / 403 / 404 / 409 |
| POST | `/due-diligence/submissions` | `customers.manage` or `customers.manage-own` | 201 `{ number }` (R11) | 400 / 401 / 403 / 404 / 409 |
| POST | `/due-diligence/discard` | the same | 204 (R12) | 400 / 401 / 403 / 404 / 409 |
| GET | `/due-diligence/submissions` | the same | 200 envelope (R41) | 401 / 403 / 404 |
| GET | `/due-diligence/submissions/{number}` | the same | 200 item (R41) | 401 / 403 / 404 |
| POST | `/restrictions` | `customers.restrict` | 201 `{ id }` (R30) | 400 / 401 / 403 / 404 |
| POST | `/restrictions/{id}/lift` | `customers.restrict` | 204 (R31) | 400 / 401 / 403 / 404 |
| GET | `/restrictions` | `customers.restrict` | 200 envelope (R38) | 401 / 403 / 404 |

Changed:

| Method | Route | Change |
| --- | --- | --- |
| GET, PUT | `/users/customers/{customerId}/due-diligence` | The read gains the fields of R39; the write is refused outside preparation (R6) |
| GET | `/users/me/due-diligence` | `status` (R43) |
| POST | `…/due-diligence/parties/{partyId}/verifications`, `…/due-diligence/verifications/{verificationId}/withdraw` | Refused while the record is submitted (R8) |
| GET | `/users/customers`, `/users/customers/{id}` | `dueDiligence` and `restricted`; two filters on the list (R42), and a third, `dueDiligenceSubmissionStatus` (R48; accepted 2026-12-14, landed 2026-12-14) |
| POST, PUT, GET | `/tenants`, `/tenants/{id}`, `/tenants/by-code/{code}` | `riskRatings` (R24, R44) |
| POST | `/accounts`, `/accounts/{id}/reopen` | The gate and the restriction for a Custodial account (R26, R27, R33) |
| POST | `/orders`, `/in-kind-transfers`, `/in-kind-transfers/{id}/approve`, `/statement-lines/{id}/match`; the rebalance routes | The restriction (R33) |
| GET | `/statement-lines[/{id}]`, `/migration-batches/{id}` | `unmatchedReason` may be `CustomerRestricted`; an issue may have the code `CustomerRestricted` |

Both BFFs proxy the prefixes `/users`, `/accounts` and `/tenants` already, so no allow-list changes. The Customer Portal's BFF forwards the new routes too, and `webapi` answers 403 to a Customer. No page calls a new route in this slice.

### 8.1 Bodies

Approve, `POST …/due-diligence/approve`:

```json
{
  "level": "Standard",
  "riskRating": "Low",
  "riskRatingReason": "New Zealand resident, salary earner, deposits as expected for a retirement plan.",
  "note": null,
  "rowVersion": "<base64>"
}
```

Decline and return: `{ "note": "…", "rowVersion": "<base64>" }`. Submit, start and discard: `{ "rowVersion": "<base64>" }`.

The staff item, `GET /users/customers/{customerId}/due-diligence`, for a TenantAdmin after the two approvals of §1.1. The fields of KY1 and KY2 are as before and are cut short here:

```json
{
  "holderKind": "Individual",
  "parties": [ { "id": "0b9f…8d90", "kind": "Person", "role": "Customer", "person": { "…": "…" }, "unverified": [] } ],
  "relationship": { "…": "…" },
  "missing": [],
  "status": "Approved",
  "change": null,
  "since": "2027-02-03T02:15:00Z",
  "ready": true,
  "submission": {
    "number": 2,
    "status": "Approved",
    "submittedBy": { "id": "<user publicId>", "name": "Alex Adviser" },
    "submittedAt": "2027-02-02T22:40:00Z",
    "returned": null,
    "decision": {
      "outcome": "Approved",
      "by": { "id": "<user publicId>", "name": "Taylor Admin" },
      "at": "2027-02-03T02:15:00Z",
      "adviser": { "id": "<user publicId>", "name": "Alex Adviser" },
      "level": "Standard",
      "note": null,
      "riskRating": { "name": "Low", "band": "Low" },
      "riskRatingReason": "Unchanged. A change of name on marriage, with the new passport seen."
    }
  },
  "approved": {
    "number": 2,
    "decision": { "…": "the same object" },
    "evidenceWithdrawn": false
  },
  "updatedBy": { "id": "<user publicId>", "name": "Alex Adviser" },
  "updatedAt": "2027-02-02T22:38:00Z",
  "rowVersion": "<base64>"
}
```

The same read by Adviser A has `decision` without `note`, `riskRating` and `riskRatingReason`.

One line of `GET …/due-diligence/submissions`:

```json
{
  "number": 1,
  "status": "Approved",
  "submittedBy": { "id": "<user publicId>", "name": "Alex Adviser" },
  "submittedAt": "2026-12-16T03:00:00Z",
  "returned": null,
  "decision": { "outcome": "Approved", "by": { "id": "<user publicId>", "name": "Taylor Admin" }, "at": "2026-12-17T01:20:00Z", "adviser": { "id": "<user publicId>", "name": "Alex Adviser" }, "level": "Standard" },
  "discarded": null
}
```

`GET …/due-diligence/submissions/1` adds `parties`, `relationship` and `"restsOn": ["a90b…"]`.

A restriction, in the envelope of `GET …/restrictions`:

```json
{
  "id": "<publicId>",
  "reason": "…",
  "setBy": { "id": "<user publicId>", "name": "Taylor Admin" },
  "setAt": "2027-03-10T00:30:00Z",
  "lifted": null
}
```

`lifted` is `null` or `{ "by", "at", "note" }`.

The new fields of a Customer item:

```json
{
  "dueDiligence": { "status": "Approved", "change": "Submitted", "since": "2027-02-02T22:40:00Z" },
  "restricted": false
}
```

A Customer with no record has `{ "status": "None", "change": null, "since": null }`.

The Customer's own item gains `"status": "Approved"` or `"status": "InProgress"`.

The tenant item gains:

```json
{
  "riskRatings": [
    { "name": "Low", "band": "Low" },
    { "name": "Medium", "band": "Medium" },
    { "name": "High", "band": "High" }
  ]
}
```

### 8.2 Errors

| Case | Answer |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| A SystemAdmin or a Customer on a route of §8; an Adviser on approve, decline or a route of a restriction | 403 |
| A caller of a disabled Tenant | 403 |
| A Customer of another Tenant; a Customer not assigned to the calling Adviser; an id that is not a Customer; an unknown id; a restriction of another Customer; a submission number the record does not have | 404, not 403 |
| `rowVersion` not in the body of an action | 400 `errors.RowVersion` |
| A stale `rowVersion` | 409 `stale_row_version` |
| An action on a submission that is not in its "From" status; a start while a submission is open; a discard of the first submission | 400 `errors.Status` |
| Submit while something is missing or unverified, or for a Customer with no record | 400 `due_diligence_not_ready` |
| Any other action for a Customer with no record | 400 `errors.Status` |
| Approve or decline by the person who submitted | 400 `errors.Status` |
| `level` missing, `Enhanced`, `Simplified` or unknown | 400 `errors.Level` |
| `riskRating` missing or not on the Tenant's list | 400 `errors.RiskRating` |
| `riskRatingReason` missing or longer than 1,000 characters | 400 `errors.RiskRatingReason` |
| A note that is required and missing, or longer than 1,000 characters | 400 `errors.Note` |
| The `PUT` of KY1 while the current submission is not in preparation | 400 `errors.Status` |
| A verification recorded or withdrawn while the record is submitted | 400 `errors.Status` |
| A restriction without a reason | 400 `errors.Reason` |
| A second restriction in force | 400 `errors.Customer` |
| A lift of a lifted restriction | 400 `errors.Restriction` |
| `riskRatings` of a wrong shape on a tenant write | 400 `errors.RiskRatings` |
| An unknown name in `dueDiligenceStatus`; a `restricted` that is not `true` or `false` | 400 `errors.DueDiligenceStatus` / `errors.Restricted` |
| An unknown name in `dueDiligenceSubmissionStatus` (R48) | 400 `errors.DueDiligenceSubmissionStatus` |
| A Custodial account opened or reopened for a Customer whose record is not approved | 400 `due_diligence_not_approved` |
| A flow of R33 for a restricted Customer, but a rebalance | 400 `customer_restricted` |
| A rebalance for a restricted Customer | `account_not_eligible` |
| Any field a rule does not name | 400 |

For a Customer with no record the list of submissions is an empty envelope, and the read of one submission is 404.

Three problem codes are new in the registry of [api-design.md](../api-design.md) §4.2:

| `code` | Status | Meaning | Extra fields |
| --- | --- | --- | --- |
| `due_diligence_not_ready` | 400 | The due diligence record has something missing or unverified, so it cannot be submitted; the read of the record says what. | — |
| `due_diligence_not_approved` | 400 | The Customer's due diligence record is not approved, so a Custodial account cannot be opened or reopened. | — |
| `customer_restricted` | 400 | The Customer is restricted, so this action is refused. | — |

The pages on the routes that return them: the New account form and the reopen action of the Account page, Place order, the in-kind transfer form and its approval, and the match of a bank receipt, all in the Adviser Portal. None needs special handling: each shows `detail` (api-design C7). KY4 puts a reason beside a Custodial account that cannot be opened yet, by reading `dueDiligence.status` before the form is sent.

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these rules.

---

## 9. UI

None in this slice. The section "Due diligence" of the Customer page, the list of what waits, the mark of a restricted Customer and the Customer's own status are KY4, with a spec in `adviser-portal/` and one in `customer-portal/`. The staff pages are [adviser-portal-due-diligence.md](../adviser-portal/adviser-portal-due-diligence.md) (accepted 2026-12-14, landed 2026-12-14): the tab Due diligence of the customer page, the decision card, the restriction, the column and the filters of the Customers list, the count of what waits for a decision, and the reason beside a Custodial account that cannot be opened. The Customer's page is [customer-portal-due-diligence.md](../customer-portal/customer-portal-due-diligence.md) (accepted 2026-12-14, landed 2026-12-14): a section "Your details" on the Profile page.

Three pages that exist meet a value they do not know:

- The Bank receipts page labels each unmatched reason (deposit-matching D34), and the migration batch page labels each issue. The label of `CustomerRestricted` on the Bank receipts pages is "Customer restricted", and the migration batch page shows the message of an issue and needs none ([adviser-portal-due-diligence.md](../adviser-portal/adviser-portal-due-diligence.md) DD26). Both landed on 2026-12-14.
- The Back Office tenant form does not send `riskRatings`, so a Tenant made there gets the starting list and an update leaves the list alone. The form for it is [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) (accepted and landed 2026-12-18), on a page of its own, `/tenants/{id}/due-diligence`; the tenant form still sends none.

### 9.1 Seeds, fixtures and hosting

- **The script** runs with the schema applicator on the next start of `webapi` or `worker`. Every record that exists becomes `InPreparation`, every Tenant gets the starting list, and no Customer is approved or restricted. On a host that holds Customers, every Custodial account goes on working, and no new one opens until a record is approved (R29).
- **`TestSeed`.** The Customer of each demo firm gets an approved record: invented particulars, one passport as fields with an invented number and no copy, a verification by the firm's Adviser, submitted by the Adviser and approved by the firm's TenantAdmin with the rating `Low`. Idempotent on the Customer having a record. The seed's Custodial demo account is written through the Domain factory as today and does not pass the gate; the record makes the data read true.
- **The rich seed.** Before it opens the Custodial accounts of rich-demo-seed R19 with `CreateAccount`, the seed gives the Customer of each an approved record, through the commands and by the people the flow names: the Customer's Adviser writes, records a document and a verification and submits; the demo TenantAdmin approves. The ratings are mostly `Low`, some `Medium`, one `High`. Among the Customers without a Custodial account, at any scale: one with no record; one in preparation with something missing; one ready and not submitted; one submitted; one declined; and among the approved ones, one with a change in preparation and one with a change submitted. After the work in progress of rich-demo-seed R24 and R25 is written, the second demo TenantAdmin restricts one approved Customer who holds a Custodial account, and restricts and lifts another. Every person is invented (roadmap P12).
- **Copies in the rich seed.** On a host whose upload is on, each seeded document gets one copy: a generated placeholder image that says it is a sample. On a host whose upload is off, the showcase among them, the documents have no copy (due-diligence-evidence R18; roadmap Q16).
- **A database the rich seed has already run on.** The top-up run (rich-demo-seed R4) gives each rich-seed Customer who has no record the record the full run gives, once: it writes nothing when any rich-seed Customer has a record. Without it the showcase would show every Customer as `None`.
- **`webapi --seed-demo` and the smoke data.** No change. The demo tenant gets the starting list with the Tenant. The smoke account is External ([smoke-test.md](../smoke-test.md)), so the gate does not meet it.
- **Functional fixtures.** One helper gives a Customer an approved record straight in the database: a record, one submission with the four items filled, and a decision by a second person, through the Domain types. Every fixture that opens a Custodial account over HTTP calls it for the Customer first. No setting turns the gate off: a host that could switch it off would have no gate.
- No setting of a host, no AppHost resource, no secret. The simulator does not change.

---

## 10. Tests

Suggested layout; the tests are the executable form of §4. The feature partition is `DueDiligence`; the flows of R26, R27 and R33 are tested in the partition of each flow.

| Project | Where | Assert |
| --- | --- | --- |
| Domain.UnitTests | `DueDiligence/DueDiligenceDecisionTests` | R4, R5, R9 to R17, R20, R21: each action from each status; the record's status and change after each; a decision by the submitter refused; a decline of a later submission leaves the approved one; start copies the content and takes the next number; discard clears the content, falls back to the submission before, and is refused for submission 1; numbers after a discard; `Prepare` refused outside preparation; a rename of a person after a decision leaves the kept name |
| Domain.UnitTests | `Tenants/TenantRiskRatingsTests`, `Users/CustomerRestrictionTests` | R23: the starting list; 0, 1, 10 and 11 entries; a name used twice in another case; an unknown band. R30, R31: set, lift once and twice, the three fields of a lift |
| Application.UnitTests | `DueDiligence/ApproveDueDiligenceValidatorTests` and the validators of the other actions | Each 400 of §8.2 at its field with its message; a reserved level; no message holds a text that was sent |
| Application.FunctionalTests | `DueDiligence/DueDiligenceSubmitTests` | R1, R6 to R10, R13: submit a ready record; `due_diligence_not_ready` with one item missing and with one particular unverified; the `PUT` of KY1 and a verification refused while submitted, a document and a copy accepted; return by the submitter and by a TenantAdmin, the note kept, the record writable again; a stale row version → 409; another Adviser → 404; a SystemAdmin and a Customer → 403; no Bearer → 401 not 302; the two-tenant fixture → 404 and nothing changed |
| Application.FunctionalTests | `DueDiligence/DueDiligenceDecisionTests` | R15 to R22: approve by a second TenantAdmin; approve by an Adviser → 403; approve and decline by the submitter → 400; a rating that is not on the list; the rating matched in another case and stored as the list has it; decline with and without a note; after an approval the read returns the decision, the Adviser and the kept names; a verification withdrawn after the approval → `evidenceWithdrawn`, and an account still opens; the two-tenant fixture → 404 |
| Application.FunctionalTests | `DueDiligence/DueDiligenceSubmissionsTests` | R11, R12, R14, R39 to R41: start after an approval and after a decline; start refused while one is open; the change beside the approval through its three states; a second approval keeps the first submission as it was; discard; the list and one submission, with `restsOn`; an Adviser reads no rating, reason or approval note and reads the note of a decline; a TenantAdmin reads all; an unknown number → 404 |
| Application.FunctionalTests | `DueDiligence/GetMyDueDiligenceTests` (extended) | R43: `InProgress` with no record, in preparation, submitted and declined; `Approved` after an approval and with a change waiting; the item holds no level, rating, note, name of staff or restriction; every new route → 403 for a Customer |
| Application.FunctionalTests | `DueDiligence/DueDiligencePrivacyTests` (extended) | R45, R46: after each action and each restriction that succeeds and one of each that fails, no captured log line holds a note, a reason or the name of a rating; no outbox row was written; no report and no other item holds them |
| Application.FunctionalTests | `Users/CustomerRestrictionTests`, `Users/GetCustomersTests` (extended) | R30 to R32, R38, R42: set, lift, a second in force, a second lift; an Adviser → 403 on the three routes and reads `restricted` on the Customer; the list of restrictions newest first; the two filters alone and with `search`; an Adviser's list holds only their Customers; a Customer with no record is `None`; the two-tenant fixture → 404 |
| Application.FunctionalTests | `Tenants/TenantRiskRatingsTests` | R23, R24, R44: create without the field gives the starting list; create and update with a list; update without the field leaves it; each wrong shape; a TenantAdmin reads it on the own firm's item; a change of the list leaves an approval as it was (R25) |
| Application.FunctionalTests | `Accounts/CustodialGateTests` | R26 to R29: a Custodial open for a Customer with no record, in preparation, submitted and declined → 400 `due_diligence_not_approved` and no account; for an approved one → 201; with a declined change after an approval → 201; an External open for a Customer with no record → 201; a SystemAdmin with `tenantId` meets the gate; reopen of a Closed Custodial account with and without an approval; a Customer with a Custodial account from before and no record still gets a receipt matched |
| Application.FunctionalTests | `BankFeed/`, `StatementLines/`, `Orders/`, `Rebalances/`, `InKindTransfers/`, `MigrationBatches/`, one fixture each: `…RestrictedCustomerTests` | R33, R35, R36: each row of the table of R33 for a restricted Customer, and the same call after the lift; the unmatched reason is `CustomerRestricted` and comes after `CustomerDisabled`; a line that went to suspense stays there after the lift |
| Application.FunctionalTests | `Withdrawals/RestrictedCustomerWithdrawalTests`, `AccountClosures/…`, and one case in the fixtures of sell orders, transfers out, internal transfers, conversions and adjustment requests | R34: each flow works for a restricted Customer as for another; a fill of a live buy order is booked after the restriction is set |
| Application.FunctionalTests | `RichSeed/` (extended), `ShowcaseSeed/` (the full run only) | §9.1: the files of the rich seed in each state; every Customer with a Custodial account has an approved record; a top-up run on a database seeded without records adds them once |
| Infrastructure.IntegrationTests | All of it (the change touches `database/schema/`); `AppliedSchema/DueDiligenceDecisionSchemaTests` | The new columns, tables, keys and CHECKs; the tenant composite keys; two open submissions of one record refused; an approved row without a rating refused; a declined row with one refused; two restrictions in force refused; the starting list on a Tenant the script met; reason 15 accepted on a statement line |

No Simulator.Tests: the simulator does not change. No portal test: no page changes. The new functional fixtures are `[Parallelizable]`.

The fixtures of every Custodial flow change by one call (§9.1). They are in the partitions of those flows, so the commit that adds the gate runs every partition that opens a Custodial account; in practice that is the full suite.

---

## 11. Locked in this spec

No new ADR. [ADR 0013](../adr/0013-roles-authorization-single-user-table.md) keeps its decision; the two permissions are rows of the role permission table in [api-design.md](../api-design.md) §3.1.

| Item | Lock |
| --- | --- |
| Status | On a submission: `InPreparation`, `Submitted`, `Approved`, `Declined`, `Discarded`. On a record: `None`, `InPreparation`, `Submitted`, `Declined`, `Approved`, with `change` |
| Actions | Submit, return, approve, decline, start, discard; each with the row version of the record |
| Ready | Nothing missing and nothing unverified, with no exception |
| Decision | A TenantAdmin other than the submitter; a level, a rating with a reason, a note; kept as it was |
| Level | `Standard`; `Enhanced` and `Simplified` reserved |
| Risk rating | Set by a person; a name of the Tenant's list, kept with its band |
| The list | 1 to 10 names with a band; `Low`, `Medium`, `High` to start; written by a SystemAdmin with the Tenant |
| The gate | Opening and reopening a Custodial account; nothing else |
| Customers from before | No record, nothing stopped |
| Restriction | Set and lifted by a TenantAdmin; stops what comes in; never the way out |
| Readers | The rating, its reason and the reasons of a restriction: the TenantAdmin. The mark: the staff. The Customer: `Approved` or `InProgress` |
| Script | One |
| Permissions | `due-diligence.approve`, `customers.restrict` |
| Problem codes | `due_diligence_not_ready`, `due_diligence_not_approved`, `customer_restricted` |
| Events, jobs, ports, settings of a host, pages | None |

### What was read for this spec

Read on 2026-12-14 from local copies (roadmap §11, S2, S18): of the Anti-Money Laundering and Countering Financing of Terrorism Act 2009 as at 1 July 2026, the definitions of business relationship, existing customer and senior manager in section 5(1), and sections 11, 14, 16, 17, 22, 22A, 26, 31, 37, 50 and 51 again; of the AML/CFT (Requirements and Compliance) Regulations 2011 as at 19 May 2026, regulations 12AB, 12AC, 15J and 15N; Part III of the introduction of the Identity Verification Code of Practice 2026; clauses 8 to 10 of the bill of the roadmap's S21. And, fetched on the same day from the Department of Internal Affairs, "Guidance: Customer Risk-Rating", version 1.0, May 2025, in full (the roadmap's S19 had searched it by keyword only). The platform records; the firm decides what its own programme needs (roadmap P1).

| What this spec does | What was read |
| --- | --- |
| No Custodial account before an approval (R26) | Section 14(1)(a): standard due diligence when a firm "establishes a business relationship with a new customer". Section 16(2): verification is carried out "before establishing a business relationship". Section 37(1)(a): a firm that does not conduct due diligence "must not establish a business relationship with the customer" |
| No account before verification is complete (R7) | Section 16(3) lets verification follow where it is "essential not to interrupt normal business practice", the risks are managed by "transaction limitations and account monitoring", and it is completed as soon as practicable. The platform has neither a transaction limit nor account monitoring (KY10), so it does not offer the exception |
| A rating on every approval, by a person (R19) | Regulation 12AC(1): a firm "must risk-rate a new customer when conducting customer due diligence in the circumstances described in sections 14 and 22". The guidance, paragraphs 13, 18 and 19: no one model; "a simple manual risk-rating process" may do for a small firm; a larger one may use an automated solution or "a qualitative assessment made by an employee onboarding the customer". Paragraph 21: an initial rating, checked "upon completion of all required CDD verification steps", which is where the approval stands |
| The reason is required, and each rating is kept with its day (R19, R20, R47) | Regulation 12AC(2): the firm "must keep a record of the customer's risk rating". The guidance, paragraph 27: records of a rating, "including dates of review or update, must be kept"; paragraph 28: "Recording the reasons for all risk-rating decisions made will assist". The guidance asks for the reason as good practice; this spec makes it required |
| A band of low, medium or high for each rating (R23) | The code, Part III of its introduction: it "adopts descriptors for risk ratings of 'low', 'medium' and 'high'", and another descriptor "should be calibrated" to that scale. The guidance, paragraphs 16 and 17: three ratings for most firms, more categories or a score for others |
| A rating is changed by a new approval (R11, R19) | Regulation 12AC(2): the rating is reviewed "as appropriate, in accordance with section 31". Regulation 15J(1)(a): customer information is updated after its review, according to the level of risk. The guidance, paragraphs 23 to 25. When a review is due is KY7 |
| The level on every approval, `Standard` only (R18) | Section 11(3): the type of due diligence is "at least standard" in the circumstances of section 14 and enhanced in those of section 22. Section 17(b): the firm obtains "sufficient information to determine whether the customer should be subject to enhanced customer due diligence"; the decision that it is not is the firm's, and the level records it. Section 22(1)(d) and regulation 12AB are KY5 |
| The gate does not wait for a screening (R26) | Section 26(1): the check for a politically exposed person is made "as soon as practicable after establishing a business relationship" |
| A new submission rests on earlier verifications (R22) | Section 11(4): a firm need not obtain or verify again what it obtained and verified before, unless it has reasonable grounds to doubt it |
| A restriction never stops the way out (R34) | Section 37(1)(b): a firm that does not conduct due diligence "must terminate any existing business relationship with the customer". Roadmap §2: when a relationship ends the funds go back to the customer; the judgment that says so was not read. Whether a payment may leave in a given case, for example where property is frozen, is the firm's (roadmap §2, "Sanctions") |
| Customers from before are not rated by the platform (R29) | Section 5(1): an existing customer is one from before the Act applied to the firm. The guidance, paragraph 26: firms "should consider" rating customers from before 1 June 2025 "when undertaking ongoing CDD" |
| What a decision keeps, and for how long (R20, R47) | Section 51(1)(a): "records that are relevant to the establishment of the business relationship". Regulation 15N(2): the records of section 51(1)(a) and (c) are kept for at least 5 years after the end of the relationship. Section 50(3)(a) for the records of identity |
| A Customer reads no rating, note or restriction (R43) | Section 37(1)(e): the possibility of a suspicious activity report is disclosed only to the people of section 46(2). The safe rule for a page is to show none of what the firm thinks (roadmap P8) |
| Two people (R17) | Nothing in the sections read asks that a second person approves a new customer. Senior management approval is named for a politically exposed person (section 26(2)(a)) and as an additional enhanced measure (regulation 12AB(3)(d)): KY5 and KY6. The second person here is the roadmap's P7 |

Not read for this spec: the supervisor's programme guidance and its guidance on customer due diligence beyond the risk-rating guideline; sections 39A to 48 on suspicious activity reports past their first lines; the Privacy Act again. Not checked: whether a rule made under section 156B adds to what section 14 or regulation 12AC ask; whether a later version of the Act or of the regulations exists; where the bill stands. The legislation site refuses a fetch, so these need a person.

### Points confirmed

Each point states the recommendation, written into the rules above, and the alternative. All twenty-four were confirmed as recommended on 2026-12-14.

1. **The status is on the submission, and the record's status is worked out from it** (R4, R5; roadmap Q15, P4). Recommended. KY1 built submissions for this. A record is `Approved` once it has an approved submission, and `change` says what waits beside it, so the roadmap's "approved, with a change waiting" needs no sixth status. Alternative: one status on the record and a copy of the particulars at approval.
2. **A new submission is started by an action, and a submission in preparation can be discarded** (R6, R11, R12). Recommended. After a decision the `PUT` of KY1 is refused until a person starts a new submission, so saving a form by mistake never creates something that needs an approval. A discard clears what the working paper held and keeps the row, because a verification may name it. Alternative: the first `PUT` after a decision creates the next submission by itself; then a discard is still needed, and a submission equal to the approved one cannot be told from a mistake.
3. **Return is not a decision** (R10). Recommended: the submitter takes a submission back and a TenantAdmin sends one back, with a note, and neither is under the four-eyes rule. Alternative: only a holder of `due-diligence.approve` returns, so a submitter who sees a mistake must ask.
4. **Only a record with nothing missing and nothing unverified is submitted, and nothing opens before** (R7; roadmap KY3 "Also decide"). Recommended: no. The exception of section 16(3) rests on transaction limits and account monitoring, and the platform has neither. Alternative: a Tenant setting that lets a record be approved with something unverified, with a mark on the account.
5. **The evidence does not move while a record is submitted** (R8, R9). Recommended. A verification is neither recorded nor withdrawn then, and the submission keeps which verifications it rests on. The person who decides then decides on what they read, and the snapshot of the roadmap's P4 names its evidence. This adds one refusal to two routes of KY2. Alternative: the evidence stays free and approve checks again that nothing is unverified; a verification replaced between the read and the decision would go unseen, because a write of the evidence does not change the row version of the record.
6. **The four-eyes rule compares the person who decides with the person who submitted** (R17; roadmap P7, Q6). Recommended: as every four-eyes rule of the platform. In a firm of two, the TenantAdmin who met the Customer and verified the passport approves what the Adviser submitted. Alternative: the person who decides must also not have written the submission or recorded a verification it rests on; a firm with one TenantAdmin could then approve nothing that TenantAdmin touched.
7. **A decline carries a note and nothing else, and a declined record can be prepared again** (R11, R16, R21; roadmap KY3 "Also decide"). Recommended. A decline of a later submission leaves the earlier approval and stops nothing. Alternative: a decline is final for the Customer; or a decline of a change shuts the gate again.
8. **No route takes an approval back** (R22). Recommended: what stops an approved Customer is a restriction, which says why and can be lifted. Alternative: a "revoke" action that makes the record not approved; with accounts already open it would stop nothing by itself, so it would be a second mark beside the restriction.
9. **The level is on every approval, with one value** (R18). Recommended: `Standard` now, `Enhanced` and `Simplified` reserved, as the kinds of holder were. KY5 decides whether `Simplified` is ever offered. Alternative: no field until KY5.
10. **The risk ratings are a list of names with a band, written by a SystemAdmin with the Tenant, and an approval keeps the name and the band** (R19, R23 to R25; roadmap KY3 "Also decide", P10, Q11). Recommended. It needs no route, no permission and no page; the starting list fits the code's three words. A rating has no id: an approval copies the name and the band, so a later change of the list touches no decision, and a rating that was renamed stays on old approvals as it was. Alternatives: a TenantAdmin writes the list, with routes and a permission of its own, which is closer to "the firm's own scale" and is what KY7's settings may want; or ratings with ids, so that a rename follows through to old approvals.
11. **An Adviser does not read the rating, its reason or the note of an approval** (R40; roadmap Q9). Recommended, as Q9: a TenantAdmin only. An Adviser reads who decided, the level, and the note of a decline or a return. The person who writes a decline note is writing to the Adviser. Alternative: the Adviser of the Customer reads the rating too, since they prepare the next submission.
12. **What a decided submission keeps** (R20; roadmap P4). Recommended: the content, the names as they were, the Adviser of that day, and the verifications it rests on. Alternative: ids only, with the names read at the time of the read; then a person who is renamed changes the history.
13. **The gate is on opening and on reopening a Custodial account** (R26, R27; roadmap KY3 "Also decide"). Recommended: yes for reopening. A reopened account takes money under its old deposit reference, which is what the gate is for. It differs from a Tenant that stops allowing a custody mode, where a reopen is not refused (tenant-custody-modes R9): that setting is about new business of the firm, and this is about one Customer. Alternative: the gate on opening only.
14. **Customers that exist keep everything, and nothing is back-filled** (R29; roadmap Q5). Recommended, as Q5. Alternative: a restriction on every Customer with no approved record from a date the firm sets; that is the firm's decision, which it can make by hand today with R30.
15. **A restriction refuses a buy order and not a sell order** (R33, R34; roadmap Q4). This refines the wording of Q4, which says "orders"; it was confirmed with the others, and the roadmap's Q4 says so now. Recommended. Q4's reason is that the way out must stay open. Cash leaves by a withdrawal; a holding leaves as cash only after it is sold, and an account closure needs an account that holds nothing. With every order refused, a restricted Customer's securities could leave only in kind, or the restriction would have to be lifted for the sale, which lets receipts and buys in for that time. The proceeds of a sale stay in the account until a second person approves a withdrawal, so the sale lets nothing out by itself. Alternative: every order is refused, as Q4 was worded, and a firm that must not deal in a Customer's assets at all has that from the platform.
16. **A transfer or a conversion between the Customer's own Custodial accounts, and an adjustment request, are not refused** (R34). Recommended: none brings anything in, and a conversion may be needed to pay out in the currency of the bank account. Alternative: a restricted Customer is treated as a Disabled one, for whom all three are refused.
17. **One TenantAdmin sets and lifts a restriction, and only the mark is shown to an Adviser** (R30, R31, R38; roadmap P7). Recommended. Setting one is urgent, and one set by mistake must be liftable. The reason may say what the firm suspects, so it stays with the people who restrict. Alternative: a lift by a TenantAdmin other than the one who set it; or the reason shown to the Adviser of the Customer.
18. **A receipt for a restricted Customer waits in suspense, and a match by hand is refused** (R33; roadmap Q4). Recommended: the same place as a receipt for a Disabled Customer, with a reason of its own. The TenantAdmin returns it with the routes of bank-returns, or lifts the restriction and matches it. Alternative: the receipt is posted and the cash is held in the account, which puts money the firm did not want into the ledger.
19. **Two permissions, both for the TenantAdmin** (R1; roadmap Q6). Recommended: `due-diligence.approve` for the decision and for reading a rating; `customers.restrict` for a restriction and its reasons. A compliance role (KY15) would hold both. Alternative: one permission for both.
20. **The state of a record is on the Customer list, with two filters** (R42; due-diligence-records R25). Recommended: the Customers page shows it, and "what waits" is the same list with a filter, in the scope the list already has. Alternative: a list route of its own under `/due-diligence`, which needs a new prefix on the BFF.
21. **A Customer reads `Approved` or `InProgress`** (R43; roadmap Q13, P8). Recommended: one fact, and no word that tells a Customer what the firm thinks. A declined Customer reads `InProgress`; the firm tells them what it decided. Alternative: the status as the staff read it, `Declined` included.
22. **The seeds and the fixtures** (§9.1; roadmap Q5, P12). Recommended: `TestSeed` and the rich seed give their people records through the commands, with a record in each state; the top-up run adds them once to a database that was seeded before; one helper for the tests; and no setting that turns the gate off. Alternative: the gate behind a setting of the host that the tests leave off, which is one line in the fixtures and a switch on every host.
23. **No event and no notice** (R45). Recommended: nothing reads one yet. KY7 and KY10 run on the `worker` and read the tables. Alternative: an outbox event for an approval and for a restriction now, for a consumer that does not exist.
24. **The names of the three problem codes, and that a not-ready submit is a code** (§8.2). Recommended: `due_diligence_not_ready` as `migration_batch_not_valid` is, with the detail on the read; `due_diligence_not_approved` and `customer_restricted` so that a page can explain a refusal without reading a sentence. Alternative: ordinary validation at `errors.CustodyMode`, as the Tenant's custody modes are refused.

Six glossary terms are new, in [glossary.md](../glossary.md): **Due diligence status**, **Decision (on a due diligence record)**, **Level of due diligence**, **Risk rating**, **Due diligence gate** and **Restriction (of a Customer)**.

### Found while writing

- **The kind of holder is on the record, not in a submission.** An approved submission therefore does not freeze it. With one value that changes nothing. KY8 decides whether a record can change its kind, and puts the kind into the snapshot if it can. KY8 decided it: the kind cannot change once the record has a decision, so every decided submission has the kind of its record and no snapshot keeps one ([due-diligence-entities.md](due-diligence-entities.md) R6; accepted 2026-12-15, landed 2026-12-15).
- **Regulation 15N(2) names the time for the records of section 51(1)(a) and (c).** The roadmap's §2, row "Records", says that the Act names a time only for the records of the programme and that the guidance gives the rest the same 5 years. The regulation gives it. The row was corrected when this spec was accepted (§13).
- **The risk-rating guidance was read in full for the first time.** Nothing in it changes an answer of the roadmap. It asks that the dates of a review or an update of a rating are kept (paragraph 27), which each approval does.
- **The platform does not know when a business relationship starts or ends.** The gate treats the opening of a Custodial account as the start. A firm that advises on External accounts has a relationship before that, and decides for itself when to approve (roadmap Q2). The end is a question of reports-roadmap F2 and of KY16. Since [due-diligence-file-and-register.md](due-diligence-file-and-register.md) (accepted 2026-12-16, landed 2026-12-17) a TenantAdmin states the end; the start is still not held.
- **The gate is as strong as the four-eyes rule.** A TenantAdmin who knows an Adviser's password can submit as the Adviser and approve as themselves ([known issue](../known-issues/four-eyes-rule-separates-accounts.md)). The issue names this approval in its list since the acceptance.
- **A Tenant with one TenantAdmin and no Adviser can approve nothing.** As it can pay no withdrawal today (withdrawals R28).
- **A restricted Customer with an Active portfolio assignment.** The assignment stays and no rebalance runs. A rebalance that is between two waves when the restriction is set fails at its next wave, as it does when a Customer is disabled.
- **Reinvested dividends.** A dividend that a company pays in shares to an account that reinvests is booked for a restricted Customer too: it is a fact of the outside (R34).
- **A receipt that waits because of a restriction is the Customer's money in the firm's trust account.** It is in suspense, not in the ledger (custodial-roadmap D7). How long a firm may hold it there is the firm's question.
- **`since` is the time of the last change of the status or of the change.** KY4's "in preparation for longer than a number of days" reads it. It is not the time of the last write of a particular, which is `updatedAt`.
- **The Customer reads the particulars of the current submission**, also when it is a change that nobody has approved yet. It is what the firm holds about them now. KY4 may want to show the approved ones instead.
- **`customers.md` R19 says "Do not seed a demo Customer".** The seeds have created Customers since the custodial work. Not changed here.

### Found while building

- **`StatusAt` is a `datetimeoffset`**, as every time column of the schema, not the `datetime2` §6 first named. `Status` and `StatusAt` have defaults (0 and the time of the insert), so the script needs no second pass over the rows and a row written without them by an older reader is in preparation.
- **The tables of §6 are kept, and four domain types more than §5 names:** `DueDiligenceActor` (a person with the name of that moment, which every action takes), `DueDiligenceStatusException` (a refusal of the status, which the handlers turn into `errors.Status`), `DueDiligenceSubmissionVerification` (a row of the verifications a submission rests on) and `TenantRiskRating` (a row of the list of a Tenant).
- **A replaced list of risk ratings deletes the stored rows first**, in the transaction of the update, then writes the new ones: a name may move to another position, and the unique key on the name would refuse an update row by row. An update that changes only the list leaves the row version of the Tenant as it was.
- **A discard keeps no name.** §6 names no column for it, so the reads show who discarded a submission with the name the person has now. Every other person a submission names is shown with the name it kept.
- **The decision leaves fields out, not null.** An approval read by a caller without `due-diligence.approve` has no `note`, `riskRating` or `riskRatingReason`; a decline has its `note` for everyone; a caller who decides reads all of them, `null` where a decline has none. Three shapes of the same object do it.
- **The order of the checks of an approval:** the validator (400 before 404, as in KY1), the Customer in scope (404), the row version (409), the rating on the Tenant's list (`errors.RiskRating`), then the status and the four-eyes rule (`errors.Status`). A rating that is not on the list is refused before the status.
- **The submissions are a paged list**, with `page` (from 1) and `pageSize` (1 to 100, default 20), as the other lists.
- **One load of the Customer for every route under `/users/customers/{customerId}`**, `CustomerScope.CustomerAsync`; the reader of KY1 calls it, and so do the routes of a restriction.
- **The restriction is read without the tenant filter** once the flow has found the Customer, so that the bank feed job, which runs for every Tenant, reads it too. A preview of a buy order is refused as a buy order is, because both run the same order checks. The detail of `customer_restricted` names these actions: open a Custodial account, reopen a Custodial account, match a receipt to an account of the customer, place a buy order, transfer securities in. The migration issue says "The customer of … is restricted."
- **Two pages meet a name they have no label for** (§9). The Bank receipts page shows `CustomerRestricted` as it is, since its label falls back to the name; the migration batch page shows the message of an issue, not a label of its code. KY4 writes the labels.
- **The rich seed approves before it opens.** The records step runs before the Custodial accounts of rich-demo-seed R19 and the two of the firm work; the restrictions run after the firm work and before the close. The states of a Customer without a Custodial account are written as far as the scale has such Customers: every one at scale 1, none at the scale of the whole-run test (0.125), where every active Customer gets a Custodial account. A unit test checks them at scale 1. The copy of a seeded document is a PNG that QuestPDF draws, which says "SAMPLE" and that it is no identity document.
- **The fixtures.** `DueDiligenceFixture.ApproveAsync` is called by the shared helper that opens a Custodial account, and by the five fixtures that post the account themselves. The full functional suite was run with the gate in place before it was committed.
- **Tests of earlier slices that changed with this one:** a KY1 test compares the Customer item before and after a write and leaves `dueDiligence` out of it now; the schema tests that used the unmatched reason 15 as out of range use 16; the integration tests that delete a Tenant delete its risk ratings first.
- **The tests of R34, R35, R45 and R46 held when they were written.** Each was checked to fail once on a local change that was not committed: the R34 tests with a helper that also disabled the Customer (the fill of R35 is booked even then, as R34 says), and the privacy tests with two commands that printed their texts.

Still open, not this slice:

- The states of a Customer without a Custodial account in the rich seed at a scale too small to have such Customers
- The Back Office form for the risk ratings: [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) (accepted and landed 2026-12-18). The staff pages and the labels of the new reasons landed with their spec: [adviser-portal-due-diligence.md](../adviser-portal/adviser-portal-due-diligence.md) (accepted 2026-12-14, landed 2026-12-14)
- The enhanced level and an approval reserved for a senior person (KY5: [due-diligence-enhanced.md](due-diligence-enhanced.md), accepted 2026-12-14, landed 2026-12-14)
- Whether an approval waits for a screening answer (KY6: [due-diligence-screening.md](due-diligence-screening.md), accepted 2026-12-14, landed 2026-12-15)
- A reason to look again, a review date per rating, withdrawn evidence as a reason, and a record that names a rating the list no longer has (KY7: [due-diligence-review.md](due-diligence-review.md), accepted 2026-12-15, landed 2026-12-15)
- The kind of holder in the snapshot: decided by KY8, which fixes the kind once a record has a decision, so no snapshot keeps it ([due-diligence-entities.md](due-diligence-entities.md) R6, accepted 2026-12-15, landed 2026-12-15)
- A rule that reads the rating (KY10)
- The register and the day a record may go (KY11, KY16). The register and the keep-until day have their spec: [due-diligence-file-and-register.md](due-diligence-file-and-register.md) (accepted 2026-12-16, landed 2026-12-17); the removal is KY16
- A compliance role that holds the two permissions (KY15). Specified: [compliance-role.md](compliance-role.md) (accepted 2026-12-17, landed 2026-12-17), where the role holds both and a Tenant may reserve them to it
- Risk ratings written by a TenantAdmin (point 10)
- A history of the returns of a submission; only the last is kept
- Cancelling live orders when a restriction is set
- A fix of the four-eyes rule

---

## 12. Suggested commits

The repository should build after each commit. Agents split each line into red then green.

1. The script `0084_due_diligence_decision.sql` and the mapping of its columns and tables.
2. The risk ratings of a Tenant: the starting list, the tenant writes and reads.
3. The status of a submission and of a record: submit with `due_diligence_not_ready`, return, and the refusals of the `PUT` of KY1 and of the two verification routes.
4. The decision: approve and decline, the four-eyes rule, the level, the rating, what a decided submission keeps; the permission `due-diligence.approve`.
5. Start and discard; the two reads of submissions; the new fields of the staff read, with what only the people who decide read.
6. The Customer's own read: `status`.
7. The Customer item and list: `dueDiligence`, and the filter.
8. The test helper for an approved record, called by every fixture that opens a Custodial account; then the gate on opening and on reopening.
9. The restriction: set, lift, the list; the permission `customers.restrict`; `restricted` on the Customer item and list, and the filter.
10. What a restriction refuses, one flow at a time: opening and reopening; receipts, by matching and by hand; buy orders; rebalances; transfers in; migration batches.
11. What a restriction never refuses: the tests of R34 and R35.
12. Nothing of a note, a reason or a rating in a log, an event or another item.
13. `TestSeed` and the rich seed, with the top-up run. Then the landing: the docs of §13.

---

## 13. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-12-14), except the rows marked "with the code", which changed when it landed (2026-12-14). Each changed rule says that it is accepted and landed.

| Doc | Change |
| --- | --- |
| [kyc-roadmap.md](../roadmaps/kyc-roadmap.md) | §9 row 3 and KY3: its spec and what it decided. §8: Q4, Q5, Q6 and Q11 are written as rules, with the rule ids; Q4 with the refinement of point 15; Q2, Q9 and Q15 gain their rule ids. §2, row "Records": regulation 15N(2). §11: S19, the risk-rating guidance, read in full. With the code: §1.1, §1.2 and §3, what the platform holds and does |
| [due-diligence-records.md](due-diligence-records.md) | R6: the status and the actions are here. R19: an incomplete record is not submitted. R20, R24: the new fields. R22: the write is refused outside preparation. R25, R26: the Customer item and list carry the state of a record. "Still open": KY3 has its spec. History row |
| [due-diligence-evidence.md](due-diligence-evidence.md) | R23, R28: "the current submission". R22, R27: refused while the record is submitted. R29: `unverified` now stops a submit. "Still open": KY3 has its spec. A new section, History |
| [customers.md](customers.md) | "What belongs to a Customer besides the person": the decision under the due diligence record, and a new entry, the restriction. R18: the two filters. §8.1, §8.2: `dueDiligence` and `restricted`. §8: the routes of a restriction. History row |
| [tenants.md](tenants.md) | The risk ratings: the rule, the item, the two bodies. History row |
| [accounts.md](accounts.md), [custody-modes.md](custody-modes.md) | accounts R6 and R22, custody-modes R4: the restriction and the gate, last in the order of an open; accounts R6: both on a reopen of a Custodial account. History rows |
| [tenant-custody-modes.md](tenant-custody-modes.md), [client-money-accounts.md](client-money-accounts.md) | None. Checked at acceptance (2026-12-14): the order of an open after their checks is in accounts R22 and custody-modes R4 |
| [deposit-matching.md](deposit-matching.md) | R17, R18: a Customer who is not restricted; the reason `CustomerRestricted` (15), after `CustomerDisabled`. R20: a lift matches nothing again. R26: the match by hand refuses a restricted Customer. History row |
| [withdrawals.md](withdrawals.md), [account-closure.md](account-closure.md), [adjustment-review.md](adjustment-review.md), [bank-returns.md](bank-returns.md) | One line each: a restriction does not stop it (R34); bank-returns: a receipt that waits with `CustomerRestricted` is returned as any other. History rows |
| [orders.md](orders.md), [rebalances.md](rebalances.md) | orders R7: a buy order for a restricted Customer. rebalances R6: the Customer is not restricted. History rows |
| [in-kind-transfers.md](in-kind-transfers.md) | R22, R31: a transfer `In` for a restricted Customer, at the request and at the approval. History row |
| [migration-batches.md](migration-batches.md) | R9: the issue `CustomerRestricted`. History row |
| [api-design.md](../api-design.md) | §3.1: the two permissions. §4.2: the three codes. §6: the Customers and Tenants rows. §7.3, §7.4, §7.6: the routes, the items, the cases. Change log |
| [domain-model.md](../domain-model.md) | A new section §8.33: the status and the actions of a record, the decision, `CustomerRestriction`, the risk ratings of a Tenant. §8.31 points to it. §4.1: the risk ratings. §7: the line on KYC. Change log |
| [database-design.md](../database-design.md) | §9: the script, not written yet. A new section §11.28: the new columns, and the tables `DueDiligenceSubmissionVerifications`, `TenantRiskRatings` and `CustomerRestrictions`. Change log |
| [adr/0013-roles-authorization-single-user-table.md](../adr/0013-roles-authorization-single-user-table.md) | None: the table of permissions is in api-design. Checked at acceptance |
| [glossary.md](../glossary.md) | The six terms: accepted. "Submission": its five statuses. "Four-eyes rule": it applies to the decision on a due diligence record. "Due diligence record", "Customer", "Suspense": one clause each |
| [known-issues/four-eyes-rule-separates-accounts.md](../known-issues/four-eyes-rule-separates-accounts.md) | "Problem": the approval of a due diligence record is a fourth rule with the same gap |
| [known-issues/request-log-prints-record-requests.md](../known-issues/request-log-prints-record-requests.md) | "Why it matters now": the commands of this slice |
| [demo-tenant-seed.md](demo-tenant-seed.md), [rich-demo-seed.md](rich-demo-seed.md), [rich-seed-outside-development.md](rich-seed-outside-development.md) | With the code. rich-demo-seed: a rule for the records, R4 for the top-up run, R19 for the order, §9 for the coverage. The other two: one line each |
| [smoke-test.md](../smoke-test.md) | None: the smoke account is External. Checked at acceptance |
| [bff-adviser-portal.md](bff-adviser-portal.md), [bff-customer-portal.md](bff-customer-portal.md) | The route tables: the new routes under the prefix `/users`, with "no page calls it yet"; for the Customer Portal, that `webapi` answers 403 |
| [function-plan.md](../function-plan.md) | §7, the row "KYC / AML": the spec is accepted and not built. With the code: §3 and §4, what is built; §7: "KYC / AML" is built for one person |
| [features/README.md](README.md), [README.md](../README.md), [index.md](../index.md) | Status: KY3 accepted. "Current work" of the README names this spec as open |

---

## 14. Where the code and its tests are

| Part | Code | Tests |
| --- | --- | --- |
| Statuses and actions of a record (R4 to R21) | `src/Domain/Entities/DueDiligenceRecord.cs`, `DueDiligenceSubmission.cs`, `DueDiligenceSubmissionVerification.cs`; `src/Domain/DueDiligence/DueDiligenceActor.cs`, `DueDiligenceStatusException.cs`; `src/Domain/Enums/DueDiligenceSubmissionStatus.cs`, `DueDiligenceLevel.cs` | unit `tests/Domain.UnitTests/DueDiligence/DueDiligenceDecisionTests.cs` |
| Risk ratings and the restriction in the domain (R23, R30, R31) | `src/Domain/DueDiligence/RiskRating.cs`; `src/Domain/Entities/Tenant.cs`, `TenantRiskRating.cs`, `CustomerRestriction.cs`; `src/Domain/Enums/RiskBand.cs` | unit `tests/Domain.UnitTests/Entities/TenantRiskRatingsTests.cs`, `CustomerRestrictionTests.cs` |
| Tables and mapping (§6) | `database/schema/0084_due_diligence_decision.sql`; `src/Infrastructure/Data/Configurations/DueDiligenceRecordConfiguration.cs`, `TenantConfiguration.cs` | integration `AppliedSchema/DueDiligenceDecisionSchemaTests.cs`, `TenantCompositeKeysSchemaTests.cs` |
| Risk ratings on the tenant routes (R23 to R25, R44) | `src/Application/Tenants/RiskRatingsRule.cs`, `TenantDto.cs`, `Commands/CreateTenant`, `Commands/UpdateTenant`, `Queries/` | functional `Tenants/TenantRiskRatingsTests.cs`; `DueDiligence/DueDiligenceDecisionTests.cs` (R25) |
| Submit, return and the refusals of the write and the evidence (R6 to R10, R13) | `src/Application/DueDiligence/SubmitDueDiligence.cs`, `ReturnDueDiligence.cs`, `DueDiligenceActions.cs`; `SaveCustomerDueDiligence.cs`, `RecordIdentityVerification.cs`, `WithdrawIdentityVerification.cs`; `src/Application/Common/Exceptions/DueDiligenceNotReadyException.cs`; `src/Web/Endpoints/DueDiligenceRecords.cs` | functional `DueDiligence/DueDiligenceSubmitTests.cs` (with `DecisionHttp.cs`) |
| The decision and `due-diligence.approve` (R15 to R22) | `DecideDueDiligence.cs`; `src/Application/Common/Security/Policies.cs`, `RolePermissions.cs`; `src/Web/DependencyInjection.cs` | unit `tests/Application.UnitTests/DueDiligence/DecisionValidatorTests.cs`, `Common/Security/RolePermissionsTests.cs`; functional `DueDiligenceDecisionTests.cs` |
| Start, discard and the reads (R11, R12, R14, R39 to R41) | `StartAndDiscardSubmission.cs`, `GetDueDiligenceSubmissions.cs`, `SubmissionView.cs`, `DueDiligenceReader.cs`, `DueDiligenceDto.cs` | functional `DueDiligenceSubmissionsTests.cs` |
| The Customer's own read (R43) | `GetMyDueDiligence.cs` | functional `GetMyDueDiligenceTests.cs` |
| The Customer item and list (R42) | `src/Application/Users/CustomerDto.cs`, `CustomerStates.cs`, `CustomerScope.cs`, `Queries/GetCustomers`, `Queries/GetCustomerById` | functional `Users/Customers/CustomerDueDiligenceStateTests.cs` |
| The gate (R26 to R29) | `src/Application/DueDiligence/DueDiligenceGate.cs`; `DueDiligenceNotApprovedException.cs`; `src/Application/Accounts/Commands/CreateAccount`, `Commands/ReopenAccount` | functional `Accounts/CustodialGateTests.cs`; the helper `DueDiligence/DueDiligenceFixture.cs` |
| The restriction (R30 to R32, R38) | `src/Application/Users/Restrictions/CustomerRestrictionCommands.cs`, `src/Application/Users/CustomerRestrictions.cs`; `CustomerRestrictedException.cs`; `src/Web/Endpoints/CustomerRestrictions.cs` | functional `Users/Customers/CustomerRestrictionTests.cs` (with `DueDiligence/RestrictionHttp.cs`) |
| What a restriction refuses (R33, R36) | `CreateAccount`, `ReopenAccount`; `src/Application/BankFeed/ProcessStatementLines.cs`; `src/Application/StatementLines/Commands/StatementLineCommands.cs`; `src/Application/Orders/OrderChecks.cs`; `src/Application/Rebalances/ProposeRebalance.cs`; `src/Application/InKindTransfers/InKindTransferRules.cs`; `src/Domain/Migrations/MigrationBatchValidation.cs`, `src/Application/MigrationBatches/MigrationBatchValidator.cs` | functional `Accounts/RestrictedCustomerOpenTests.cs`, `BankFeed/RestrictedCustomerDepositTests.cs`, `Orders/RestrictedCustomerOrderTests.cs`, `Rebalances/RestrictedCustomerRebalanceTests.cs`, `InKindTransfers/RestrictedCustomerTransferTests.cs`, `MigrationBatches/RestrictedCustomerMigrationTests.cs`; unit `tests/Domain.UnitTests/Migrations/MigrationBatchValidationTests.cs` |
| What a restriction never refuses (R34, R35) | — | functional `DueDiligence/RestrictionWayOutTests.cs` |
| Nothing in a log, an event or another item (R45, R46) | the `ToString()` of the command classes | functional `DueDiligencePrivacyTests.cs` |
| Seeds (§9.1) | `src/Infrastructure/Data/TestSeed.cs`; `src/Infrastructure/Data/RichSeeding/RichSeedDueDiligence.cs`, `RichSeed.cs` | integration `AppliedSchema/TestSeedDueDiligenceTests.cs`; unit `tests/Application.UnitTests/RichSeeding/RichSeedDueDiligencePlanTests.cs`; functional `RichSeed/RichSeedDueDiligenceChecks.cs` in `RichSeedWholeRunTests.cs` |
---
## 15. History
What changed in this file after it landed. The text of each change is in git (`git log -p -- docs/features/due-diligence-decision.md`).
| Date | With | Change here |
| --- | --- | --- |
| 2026-12-16 | [account-monitoring.md](account-monitoring.md) | R20, R23: the band an approval kept gives the numbers of the monitoring rules. R30: an alert sets no restriction. No rule changed. Accepted, not landed |
| 2026-12-16 | [account-monitoring.md](account-monitoring.md) | R20, R23, R30: landed as written. No rule changed |
| 2026-12-15 | [due-diligence-entities.md](due-diligence-entities.md) | R7, R9: ready and "rests on" over every party of the submission. R11, R12: a new submission copies the parties, and a discard clears them. R20: a decided submission keeps its parties; the kind of holder is fixed after a decision. "Found while building" and "Still open": the kind in the snapshot is decided. Accepted, not landed |
| 2026-12-15 | [due-diligence-entities.md](due-diligence-entities.md) | Landed with the code: the rules named in the row above hold as written. No rule changed |
| 2026-12-14 | [adviser-portal-due-diligence.md](../adviser-portal/adviser-portal-due-diligence.md) | A new rule, R48: the filter `dueDiligenceSubmissionStatus` of the Customer list. R42, §8 and §8.2 point to it. §9: the staff pages and the label of `CustomerRestricted`. "Still open": the pages leave it. Accepted, not landed |
| 2026-12-14 | [customer-portal-due-diligence.md](../customer-portal/customer-portal-due-diligence.md) | R43: the words of the two values. §9: the Customer's page. Accepted, not landed |
| 2026-12-14 | [adviser-portal-due-diligence.md](../adviser-portal/adviser-portal-due-diligence.md), [customer-portal-due-diligence.md](../customer-portal/customer-portal-due-diligence.md) | Landed: R48, the staff pages and the label of `CustomerRestricted`, and the Customer's page with the words of R43, as built; R43, R48, §8, §9 and "Still open" say so. No rule changed |
| 2026-12-14 | [due-diligence-enhanced.md](due-diligence-enhanced.md) | R1: a third permission, for an approval at the enhanced level. R7, R9: ready and "rests on" at that level. R18: `Enhanced` is open. R20: the enhanced part and the indicators. R23, R24: `requiresEnhanced`. R39, R41: the new fields. "Still open": KY5 has its spec. Accepted, not landed |
| 2026-12-14 | [due-diligence-enhanced.md](due-diligence-enhanced.md) | Landed: the third permission, ready and "rests on" at the enhanced level, the level `Enhanced`, the kept indicators and `requiresEnhanced`, as built. The KY3 tests of the level now read the messages of the enhanced spec. No rule changed |
| 2026-12-14 | [due-diligence-screening.md](due-diligence-screening.md) | R15: what holds an approval. R20: a decision keeps `screened` and two more indicators. R30: a match on a sanctions list sets a restriction. R39, R41: the new fields. §2 "Out" and "Still open": screening has its spec. Accepted, not landed |
| 2026-12-15 | [due-diligence-screening.md](due-diligence-screening.md) | Landed: R15, R20, R30, R39 and R41 as the screening spec says them. An approval is refused at `due_diligence_not_screened` after the status and the four-eyes rule, and a decision from before reads `screened` `null`. No rule changed |
| 2026-12-15 | [due-diligence-review.md](due-diligence-review.md) | R9, R10: a submit keeps the review reasons it answers, and a return clears them. R15, R21: an approval closes them, and is a review. R22: withdrawn evidence raises a reason. R23, R24: `reviewMonths`. R28: a record that is due stops nothing. R39, R41, R42: the new fields and the filter. R47: what stays. §2 "Out" and "Still open": the reasons have their spec. Accepted, not landed |
| 2026-12-15 | [due-diligence-review.md](due-diligence-review.md) | Landed with the code: the rules named in the row above hold as written. No rule changed |
| 2026-12-16 | [due-diligence-identity-checks.md](due-diligence-identity-checks.md) | R7: an open link changes no cover. R9: a verification is kept with its identity checks. No rule changed. Accepted, not landed |
| 2026-12-16 | [due-diligence-identity-checks.md](due-diligence-identity-checks.md) | R7, R9: landed as written. A record with an open link is submitted and approved, and a Custodial account opens; the submissions read keeps the ids of the verifications a submission rests on, and each keeps its checks |
| 2026-12-16 | [due-diligence-file-and-register.md](due-diligence-file-and-register.md) | R45: the due diligence file and the register print the decisions, the ratings and the mark of a restriction. R26, R27: a Customer whose business relationship has ended opens no account, before the restriction and the gate. R47, §2 "Out", "Found while writing" and "Still open": the end of a business relationship and the keep-until day. No rule of a decision changed. Accepted, not landed |
| 2026-12-17 | [due-diligence-file-and-register.md](due-diligence-file-and-register.md) | The rows of 2026-12-16 above landed as written. No rule changed |
| 2026-12-17 | [compliance-role.md](compliance-role.md) | R1, R2, R17, R38, R40: a holder of the permission where the spec says a TenantAdmin; `due-diligence.manage` as a third name. R37: the last sentence of the detail of `customer_restricted`. §2 "Out" and "Still open". No rule of a decision or a restriction changed in what it asks. Accepted, not landed |
| 2026-12-17 | [compliance-role.md](compliance-role.md) | The row above landed as written: the detail of `customer_restricted` ends `The firm can lift the restriction.` (R37). No other rule changed |
| 2026-12-17 | [due-diligence-reliance.md](due-diligence-reliance.md) | R7, R9: a verification by reliance covers and is kept as any other, and awaited verification records hold nothing. R39: the two fields on a party, and the kind `RelianceEnded`. R45: a reliance file holds no rating, reason or note. The decision, the level and the rating are the firm's as before. Accepted, not landed |
| 2026-12-17 | [due-diligence-reliance.md](due-diligence-reliance.md) | The row above landed as written. No rule changed |
| 2026-12-18 | [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) | §9 and "Still open": the Back Office form of the risk ratings is that file. No rule changed. Accepted, not landed |
| 2026-12-18 | [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) | The row above landed as written. No rule changed |
