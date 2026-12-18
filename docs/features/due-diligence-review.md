---
title: "Ongoing due diligence: reasons to review"
status: accepted
language: en
owner: ""
created: 2026-12-15
last_updated: 2026-12-18
related:
  - ../roadmaps/kyc-roadmap.md
  - ../roadmaps/custodial-roadmap.md
  - account-monitoring.md
  - ../function-plan.md
  - due-diligence-records.md
  - due-diligence-evidence.md
  - due-diligence-decision.md
  - due-diligence-enhanced.md
  - due-diligence-screening.md
  - customers.md
  - tenants.md
  - interest-run.md
  - withdrawals.md
  - identity-auth.md
  - demo-tenant-seed.md
  - rich-demo-seed.md
  - rich-seed-outside-development.md
  - bff-adviser-portal.md
  - bff-customer-portal.md
  - ../adviser-portal/adviser-portal-due-diligence.md
  - ../customer-portal/customer-portal-due-diligence.md
  - ../adr/0013-roles-authorization-single-user-table.md
  - ../adr/0017-background-worker.md
  - ../architecture.md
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

# Ongoing due diligence: reasons to review

Item **KY7** of [kyc-roadmap.md](../roadmaps/kyc-roadmap.md), step 7 of its §9: "ongoing due diligence". It writes the roadmap's **Q12** as rules and answers the three points of the item's "Also decide".

Since KY3 a second person approves the due diligence record of a Customer, with a risk rating. After that day nothing looks at the record again. A Customer moves abroad, a verification is withdrawn, a screening brings a match, two years pass: the record stays `Approved`, and nobody is told. The firm must "regularly review" what it holds about a Customer (the Act, section 31), and the supervisor asks that a firm which reviews a file and changes nothing records that too.

This slice adds four things:

- **A review reason.** A stored line that says why an approved record should be looked at again: a date the firm set for its risk rating has come, a change the firm named, a match of a screening, evidence that was withdrawn, or a person who says so.
- **A review check.** The `worker` looks at every approved record once a day and writes the reasons it finds. A person can have one record looked at now.
- **Two ways to close a reason, and both are records.** A new submission that a second person approves, as a change is made since KY3. Or a **no-update decision**: one person says that they looked and that nothing needs to change, with a note.
- **Review settings.** How many months after a review a record of each risk rating is due again, and which changes of a Customer's circumstances the firm names as a reason.

A record that is **due for review** stops nothing. It is on a list for a person (roadmap Q4). It has no page; the pages are a portal spec that follows (§9).

New: six routes under `/users/customers/{customerId}/due-diligence/review`; `GET /review-reasons`; `review` on the staff read of the record; `reviewDue` on the Customer item with a filter on the list; `review` on the Tenant and `reviewMonths` on each risk rating; the recurring job `due-diligence-review` on the queue `due-diligence`; one script; five glossary terms. No permission, problem code, domain event, outbox event, port, setting of a host or AppHost resource. No change to a BFF allow-list, a report or the simulator.

**Status is `accepted` (2026-12-15), landed 2026-12-15.** It is a build contract. Where the code and its tests are: §14. The twenty-five points of §11 were confirmed as recommended on 2026-12-15. The docs listed in §13 were changed with the acceptance, and the rows marked "with the code" when it landed. What building it found is in §11, "Found while building".

Nothing in this spec claims that a firm which closes its review reasons here has conducted ongoing customer due diligence as the law asks (roadmap P9). §11 names what was read for it.

---

## 1. Summary

| | Today | After this slice |
| --- | --- | --- |
| A reason to look at an approved record again | Not held | A **review reason** of the record: its kind, what raised it and when (R4, R10 to R16) |
| Who finds a reason | Nobody | The `worker`, once a day, for every approved record; a person, for one record at once; a person who writes one by hand (R16, R19 to R21) |
| A date for the next review | None | Worked out from the last review and the months the Tenant set for the risk rating, and for the enhanced level (R10, R29) |
| A change of the tax residency after an approval | The indicator changes on the read, and nobody is told | A reason, while the Tenant names that change (R11) |
| A verification the approval rests on is withdrawn | `evidenceWithdrawn` on the read | Also a reason (R14) |
| A hit marked as a match for an approved Customer | An indicator, and a restriction for a sanctions list | Also a reason, which one person cannot close alone (R13, R27) |
| An expired identity document | `expired` on the document | Unchanged, and shown beside the reasons. It raises nothing (R18) |
| A record with an open reason | — | **Due for review**. Nothing is stopped by it (R7, R8) |
| How a reason is closed | — | By the approval of a submission that answers it, or by a no-update decision of one person with a note (R23 to R28) |
| What the firm sets | — | `reviewMonths` on each risk rating, and `review` on the Tenant: the changes it names and the months for the enhanced level (R30, R31) |
| Who reads what | — | The staff who read the Customer read that a record is due, and the reasons of facts they may read. A Customer reads nothing (R38, R41) |
| A Custodial account | Opens for an approved Customer | Unchanged. The gate reads "approved" (R8) |

The rule that distinguishes this slice: the platform says why a record should be looked at, and a person looks. The platform starts no submission, changes no status and no rating, and stops no flow because a record is due (roadmap P1, Q4).

### 1.1 Worked example

The firm of [due-diligence-screening.md](due-diligence-screening.md) §1.1 has two TenantAdmins, Taylor and Riley, and Adviser A. Its risk ratings are the starting list: `Low` with no `reviewMonths`, `Medium` with 24 and `High` with 12. Its `review` names both changes and gives the enhanced level 12 months. Every person is invented.

**A change the firm named.** Jordan Lee's approved submission is number 2, approved on 3 February 2027 with the rating `Low` ([due-diligence-decision.md](due-diligence-decision.md) §1.1). A `Low` rating has no months, so the record has no next review date. On 3 May 2027 Jordan tells A that they have moved to Australia, and A saves the tax profile with `Overseas`.

| When | Who | What happens |
| --- | --- | --- |
| 3 May, 16:00 UTC | The `worker` | The review check finds that the tax residency is no longer what the approval showed. It writes a reason: `TaxResidencyChanged`, from `NewZealand` to `Overseas`. The record is due for review |
| 4 May | Adviser A | `GET /users/customers?reviewDue=true` lists Jordan. `GET …/due-diligence/review` returns the reason |
| 4 May | Adviser A | `POST …/due-diligence/submissions` → submission 3. A saves the address in Australia, records a verification and submits. Submission 3 **answers** the reason |
| 5 May | Taylor | Approves with the rating `Medium` and a reason. The reason is closed: by the approval of submission 3 |
| after | — | `Medium` has 24 months: the next review is on 5 May 2029 |

No flow stopped between 3 May and 5 May, and none would have stopped had nobody looked.

**No update is needed.** Sam Rivers was approved on 17 December 2026 with the rating `Medium`. On 17 December 2028 the check writes `ScheduledReview`. Riley reads the record, the evidence and the account, and finds nothing to change:

```json
{ "reasons": ["<the reason's id>"], "note": "Scheduled review. Particulars confirmed with the customer by phone on 15 December; deposits as expected; rating stays." }
```

`POST …/due-diligence/review/no-update` → 201. The reason is closed by that decision, the approved submission and its rating stand, and the next review is on 18 December 2030, 24 months after the day of the decision. One person was enough (R26).

**A match.** Morgan Tan is approved at the enhanced level. After the repeated screening of 15 January 2027, Riley marks a hit as a match as a politically exposed person ([due-diligence-screening.md](due-diligence-screening.md) §1.1). The next check writes `ScreeningMatch`.

- A reads `"due": true` and an empty list of reasons: an Adviser reads no hit, and no reason that names one (R38).
- Taylor sends a no-update decision for the reason → 400 `errors.Reasons`: a match is not closed by one person while the hit is a match (R27).
- A prepares a new submission with the circumstance `PoliticallyExposedPerson` and submits it. Taylor approves at `Enhanced`. The reason is closed by that approval.

**An expired passport.** On 1 March 2030 the passport that Jordan's verification rests on has expired. The check writes nothing. The review read lists the document under `expiredDocuments`, for the person who next looks at the record.

**A person says so.** A customer tells A on the phone that they sold their business. A sends `POST …/due-diligence/review/reasons` with a note → 201: a reason of the kind `RaisedByPerson`. The record is due until someone answers it.

What the example shows:

- **A reason is raised once.** The same fact does not come back after a person has closed it.
- **Due is not stopped.** A list tells a person, and a person decides.
- **Both ways to close are records.** Years later the firm reads who looked, when, and what they decided.
- **The cautious way is always open.** A new submission and a second person's approval close any reason. The quick way, by one person, closes all but a match.

---

## 2. Scope

**In**

- Domain: `DueDiligenceReviewReason`, `NoUpdateDecision`, the review settings of a `Tenant`, `ReviewMonths` on a risk rating, the function that works out the next review day.
- Application: the service of the review check; three commands and four queries under `src/Application/DueDiligence/`; the changes of submit, return and approve; the reads of KY1 and of customers with their new fields; the tenant writes and reads.
- Infrastructure: the recurring job `due-diligence-review`; the mappings.
- Database: one script.
- HTTP: the routes of §8.
- Seeds: the rich seed (§9.1).
- Tests: §10, with the cross-tenant 404 and the 404 of another Adviser's Customer on every route.

**Out**

- A page. The Adviser Portal gets the reasons of a record, the no-update decision and the list of what is due from a portal spec of its own, and the Back Office gets the settings from another (§9).
- Anything that stops because a record is due, or has been due for long. What stops a Customer is a restriction, which a person sets (due-diligence-decision R30; roadmap Q4).
- A submission that the platform starts by itself, and a status the platform changes by itself (R8, point 9).
- A word for a record that has been due for more than a number of days ("overdue"), and a setting for that number: KY11, whose register prints it. A reason carries the time it was raised. The word, the setting and the register have their spec: [due-diligence-file-and-register.md](due-diligence-file-and-register.md) R11, R13 (accepted 2026-12-16, landed 2026-12-17).
- A reason for a hit that nobody has decided. Such a hit is on the list of hits (due-diligence-screening R44), with a decision of its own (R17, point 3).
- A reason for an expired document (R18, point 4).
- An alert of account monitoring as a reason: KY10 adds the kind when it has alerts. The review of a Customer's account activity that section 31(4)(a) of the Act asks for is that item. KY10 has its spec: an alert that a person closes as not explained raises a reason of the kind `MonitoringAlert`, and the account activity of 365 days is a read beside the expectation ([account-monitoring.md](account-monitoring.md) R23, R35; accepted 2026-12-16, landed 2026-12-16).
- A count or a setting for records that have been in preparation for longer than a number of days, which the pages of KY4 left to "the settings of KY7" (point 21). Such a record is not approved, and this slice is about records that are.
- An interval of the repeated screening per risk rating, which due-diligence-screening left to this item (point 21). `repeatDays` stays one number of the Tenant.
- A stored run of the check, with its counts, and a trigger for a whole Tenant (point 15).
- The additional measures of regulation 12AB as fields. "Enhanced monitoring" of a business relationship has, from this slice, a shorter time to the next review; the rest is KY10.
- A company, a trust and further parties: KY8. A new party comes in a submission, which a second person approves. KY8 has its spec, and adds no kind of reason ([due-diligence-entities.md](due-diligence-entities.md) R35; accepted 2026-12-15, landed 2026-12-15).
- A notice to anyone. A person finds a record that is due on a list (R39, R40).
- A compliance role: KY15. Its spec: [compliance-role.md](compliance-role.md) (accepted 2026-12-17, landed 2026-12-17).
- Review settings written by a TenantAdmin (point 14).
- The end of a business relationship as a fact, and the day a record may be destroyed: KY11, KY16. The end has its rules, and the keep-until day is shown: [due-diligence-file-and-register.md](due-diligence-file-and-register.md) R4 to R9 (accepted 2026-12-16, landed 2026-12-17). The removal is still KY16.

---

## 3. Stories

1. As a TenantAdmin I read one list of the records of my firm that are due for review, the oldest first, with the reason of each.
2. As an Adviser I see which of my Customers are due for review, and why, as far as I may read the reason.
3. As the firm I am told when the date we set for a Customer's risk rating has come.
4. As the firm I am told when a Customer's tax residency changes after we approved them, because we named that change.
5. As a TenantAdmin I am told when a verification that an approval rests on was withdrawn, and when a hit was marked as a match after the approval.
6. As an Adviser I write down a reason myself when a Customer tells me something that the firm should look at.
7. As an Adviser I answer the reasons with a new submission, in which I confirm or change the particulars and the evidence, and a TenantAdmin approves it and looks at the rating again.
8. As a TenantAdmin I record that I reviewed a record and that nothing needs to change, with a note, and the reasons I name are closed.
9. As a TenantAdmin I cannot close a match of a screening by myself while the hit is a match.
10. As a TenantAdmin I have one record looked at now, without waiting for the next day.
11. As an Adviser or a TenantAdmin I see which identity documents of an approved record have expired, and nothing asks me to act on that alone.
12. As a firm whose Customer is due for review, I lose no flow: receipts, orders and withdrawals go on.
13. As a SystemAdmin I set, for each risk rating of a firm, after how many months a record is due again, and which changes the firm names.
14. As a Customer I read nothing of a review: not that one is due, not a reason, not a decision.
15. As the firm I read, years later, each date on which a record and its risk rating were reviewed, by whom, and what was decided.
16. As the author of the next items I find a reason to add a kind to (KY8, KY10), and the dates of the last and the next review to print (KY11).

---

## 4. Rules

### 4.1 Access

| ID | Rule |
| --- | --- |
| R1 | **Access.** No new permission. The reads of §4.7 under `/users/customers/{customerId}/due-diligence/review`, the reason a person raises (R16), the check on demand (R21) and `GET /review-reasons` take `customers.manage` (TenantAdmin) or `customers.manage-own` (Adviser), with the scope of every `/users/customers` route (customers R17). The no-update decision (R25) takes `due-diligence.approve`. The settings are written with the Tenant (`tenants.manage`). Missing or dead Bearer → 401, never 302. A SystemAdmin and a Customer → 403 on every route of this spec but the tenant routes; an Adviser → 403 on the no-update decision. A disabled current Tenant → 403 (identity-auth §4.5). Every id in a path or a body is a PublicId. A Customer of another Tenant, a Customer who is not assigned to the calling Adviser, an id that is not a Customer and an unknown id → 404, not 403. The routes that take the two names also take a third, `due-diligence.manage`, which a ComplianceOfficer holds, with every Customer of the Tenant in scope; the no-update decision takes `due-diligence.approve` as before, which a ComplianceOfficer holds and a TenantAdmin of a Tenant that reserves compliance does not ([compliance-role.md](compliance-role.md) R8, R10, R11, R15; accepted 2026-12-17, landed 2026-12-17). |
| R2 | **Who does what.** The `worker` looks at every approved record once a day and writes the reasons it finds. The Adviser of the Customer or a TenantAdmin reads the reasons they may read (R38), raises one by hand, has a record checked now, and prepares and submits the submission that answers them. A TenantAdmin decides that no update is needed, or approves the submission, as since KY3. A Customer writes nothing and reads nothing of this spec (R41). A ComplianceOfficer does each of these too; where this spec says "a TenantAdmin" for the no-update decision or the approval, it means a holder of `due-diligence.approve` ([compliance-role.md](compliance-role.md) R20; accepted 2026-12-17, landed 2026-12-17). |
| R3 | **A Disabled Customer, and a record that is not approved.** Only a record whose status is `Approved` has reasons (R5): for any other, and for a Customer with no record, the reads return an empty review, and the writes of R16, R21 and R25 answer 400 `errors.Status`, `The customer has no approved due diligence record.` The daily check leaves a Disabled Customer out (R20). Their open reasons stay, are read and are closed as those of an Active one, and a person may raise a reason or have the record checked for them. |

### 4.2 A review reason

| ID | Rule |
| --- | --- |
| R4 | **Review reason.** A stored line that says why an approved due diligence record should be looked at again. It belongs to the record. It has a `kind` (§4.3), the time it was raised, who raised it (a person for `RaisedByPerson`, nobody for a reason the check wrote), the detail of its kind, and a status: `Open` or `Closed`. A closed reason keeps how it was closed (R24, R25). A reason is never deleted, and nothing of it changes but its status and what closed it. From KY10 a reason may also be raised by a person's closing of an alert of account monitoring (R16a). A ninth kind, `RelianceEnded`, is written by the check (R16b). |
| R5 | **Raised against the approved submission.** A reason is raised only while the record is `Approved`, and it keeps the number of the approved submission of that moment (due-diligence-decision R5): it says that something may no longer be as that approval had it. A record that was never approved has no reason; what it lacks is on `missing`, `unverified` and its status. |
| R6 | **Once per fact.** Each reason the check writes has a **fact key**, worked out by its kind (§4.3). A record has at most one reason of a kind with a fact key, open or closed, for the life of the record: the check never raises a second one. So a fact that a person looked at and closed does not come back the next day. A new fact has another key: another due date, another hit, another verification. A reason a person raises has no key and is always written. |
| R7 | **Due for review.** A record is **due for review** while it has a reason that is `Open`. `dueSince` is the time the oldest of them was raised. Both are worked out at the read and are not stored. A record that has been due for more than `reviewOverdueDays` of the Tenant is **overdue for review**; that too is worked out at a read, and only the due diligence file and the register print it ([due-diligence-file-and-register.md](due-diligence-file-and-register.md) R11, R13; accepted 2026-12-16, landed 2026-12-17). |
| R8 | **Due stops nothing, and reopens nothing.** No flow reads a reason or that a record is due. The gate of KY3 opens for an approved record, due or not; a receipt is matched, an order is placed and a withdrawal is paid as before (due-diligence-decision R28). Being due is not a status: the record stays `Approved`, its `change` is as before, and the Customer reads `Approved` (R41). The platform starts no submission, returns none, and takes no approval back, whatever the reason and however long it has been open. A firm that wants to stop a Customer sets a restriction (due-diligence-decision R30). This is the roadmap's Q4. Being overdue stops nothing either ([due-diligence-file-and-register.md](due-diligence-file-and-register.md) R13; accepted 2026-12-16, landed 2026-12-17). |
| R9 | **What a reason is not.** It is not a finding about a Customer, and it does not say that anything is wrong: it says that a fact the platform holds has changed, or that a day has come. It is not an alert of account monitoring and not a record of a suspicion (KY10). The note of a reason a person raises is read by everyone who reads the record (R38), so it is not the place for a suspicion or for a report to the Police, which a firm discloses to few people (the Act, section 46; due-diligence-enhanced R8). |

### 4.3 The kinds

Seven kinds, and from KY10 an eighth. The check writes the first six; a person writes the seventh; the closing of an alert writes the eighth (R16a; [account-monitoring.md](account-monitoring.md) R23, accepted 2026-12-16, landed 2026-12-16). "The approval" is the decision of the approved submission of the record.

| ID | Rule |
| --- | --- |
| R10 | **`ScheduledReview`: the day the firm set has come.** The **interval** of a record is a number of months: `reviewMonths` of the entry of the Tenant's risk ratings whose name equals the rating name the approval kept, without regard to case (R31); and, when the approval is at the level `Enhanced`, `enhancedReviewMonths` of the Tenant (R30). When both are set, the smaller is the interval; when neither is set, or the rating is no longer on the list (R15), the record has no interval and no scheduled review. `nextReviewOn` is the UTC day of the last review (R29) plus the interval in calendar months; a day that the month does not have becomes its last day. The check raises the reason when `nextReviewOn` is on or before the current UTC day. Fact key: `nextReviewOn`. Detail: `dueOn`. The interval is read when the check runs, from the settings of that moment. |
| R11 | **`TaxResidencyChanged`.** While the Tenant's `changes` name it (R30): the tax residency of the Customer's tax profile (interest-run R2; a profile that was never saved reads `NewZealand`) is not the one the approval was shown. What the approval was shown is the indicator `TaxResidencyOverseas` it kept (due-diligence-enhanced R29): kept means `Overseas`, not kept means `NewZealand`. An approval that kept no indicators, from before KY5, raises none. A change in either direction counts. Fact key: the number of the approved submission and the residency now. Detail: `from` and `to`. |
| R12 | **`BankAccountName`.** While the Tenant's `changes` name it: the Customer has a nominated bank account that is `Pending` or `Verified` (withdrawals R7) whose `accountName` does not hold the family name of the Customer party in the approved submission. Both names are compared by their letters and digits only, without regard to case and with diacritics removed; "holds" means that the family name, so reduced, is a part of the account name, so reduced. Fact key: the id of the nominated bank account, so each account raises one reason at most. Detail: `nominatedBankAccount`, its id. This is a comparison of two texts. It does not say whose account it is: an account name that holds the family name may be another person's, and one that does not may be the Customer's own (R17 names what it leaves out). For a Customer whose approved submission is of a `Company` or a `Trust`, the name that the account name must hold is the legal name of the Customer party; for a `Trust` the family name of a party with the position `Trustee` in that submission will do as well ([due-diligence-entities.md](due-diligence-entities.md) R35; accepted 2026-12-15, landed 2026-12-15). |
| R13 | **`ScreeningMatch`.** A party of the kind `Person` of the approved submission has a hit whose status is `Match` and whose latest `Matched` action is later than the approval (due-diligence-screening R25, R30). A match that was there at the approval raises none: the approval was shown it, as an indicator (due-diligence-screening R38, R39). Fact key: the id of the hit. Detail: `hit`, its id, and `hitKind`. No setting turns this kind off. |
| R14 | **`EvidenceWithdrawn`.** A verification that the approved submission rests on has been withdrawn (due-diligence-decision R9, R22; due-diligence-evidence R27). Fact key: the id of the verification. Detail: `verification`, its id. No setting turns this kind off. `evidenceWithdrawn` on the staff read stays as it is. |
| R15 | **`RiskRatingNotOnList`.** The rating name the approval kept is the name of no entry of the Tenant's risk ratings, without regard to case: the list was changed since (due-diligence-decision R25). Fact key: the number of the approved submission. Detail: `riskRating`, the name. No setting turns this kind off. Such a record has no interval (R10), so this reason is what brings it in front of a person, who gives it a rating of the list of today with a new approval. |
| R16 | **`RaisedByPerson`.** `POST …/due-diligence/review/reasons` with `{ "note" }` → 201 `{ "id" }`. `note` is required: trimmed, 1 to 1,000 characters, else 400 `errors.Note`. It says what the person learned and why the record should be looked at. The reason keeps the caller, with the name as it is then, and the time. It has no fact key. It is the way a material change that a person meets in their work with a Customer comes onto the list. |
| R16a | **`MonitoringAlert`** ([account-monitoring.md](account-monitoring.md) R23; accepted 2026-12-16, landed 2026-12-16). When a holder of `monitoring-alerts.manage` closes an alert of account monitoring as `Unexplained` and the Customer's record is `Approved`, the closing writes, in its transaction, one reason of this kind for each such alert, raised against the approved submission. Fact key: the alert. Detail: `alert`, its id, and `rule`, the rule of the alert. It names no person: the person is on the alert. It is closed as any reason is (R24, R25). The check writes none, and an alert that is open or closed as `Explained` raises none. |
| R16b | **`RelianceEnded`** ([due-diligence-reliance.md](due-diligence-reliance.md) R21; accepted and landed 2026-12-17). A verification by reliance that the approved submission rests on is in force, the reliance arrangement it names has ended, and its verification records are not `Received`. Fact key: the id of the verification, so each raises one reason at most. Detail: `verification`, its id, and `arrangement`, the id of the arrangement. No setting turns this kind off. The check writes it, in the daily run and on demand (R19 to R21), and it is closed as every reason is (R24, R25). A verification whose records were received raises none. |
| R17 | **What is not a reason.** A new address, a new name and, from KY8, a new party: each comes in a new submission, which a second person approves, so the review has already happened when the fact is on the record. A hit that is `Open` or `NotAMatchProposed`: it is on the list of hits, where a person decides it (due-diligence-screening R44); what makes a record due is a match. A change that was declined, a restriction, an indicator, the level: each is on the record's read already. An expired document (R18). A deposit, a payer or a transaction (KY10). The kind of a later item is added by its spec: an alert (KY10), a change of the people behind an entity (KY8). KY10 adds the kind `MonitoringAlert`, raised when a person closes an alert as not explained, not when a rule raises the alert; a deposit, a payer and a transaction are still no reason ([account-monitoring.md](account-monitoring.md) R23; accepted 2026-12-16, landed 2026-12-16). KY8 added no kind: a party that is new, that leaves or that becomes something else comes in a new submission, and a person who learns of such a change raises a reason by hand ([due-diligence-entities.md](due-diligence-entities.md) R35; accepted 2026-12-15, landed 2026-12-15). KY14 adds the kind `RelianceEnded`: a reliance arrangement that ends is a reason only for a record whose verification records never came ([due-diligence-reliance.md](due-diligence-reliance.md) R21; accepted and landed 2026-12-17). |
| R18 | **An expired document is information.** The review read lists `expiredDocuments`: each document of a party, not removed, on which a verification rests that the approved submission rests on, and whose `expiryDate` is before the current UTC day (due-diligence-evidence R11), as `{ id, party, type, expiryDate }`. The list is worked out at the read. It raises no reason and makes no record due: the supervisor says that the expiry of an identity document "does not in itself trigger a requirement to update a customer's CDD information" (§11). |

### 4.4 The review check

| ID | Rule |
| --- | --- |
| R19 | **Review check.** One look at one approved record: the platform works out R10 to R15 and writes each reason that R6 allows, in one database transaction, together with the time of the check. It reads local tables only and calls no outside party. A check that finds nothing writes only its time. A check does not change the row version of the record, and neither does any write of this spec: the reasons, the decisions and the time of the check are in tables of their own. A check closes no reason: a fact that is gone again leaves its reason open for a person. |
| R20 | **The daily job.** `worker` registers one recurring job, `due-diligence-review`, on the new queue `due-diligence`, daily at 16:00 UTC (cron `0 16 * * *`), with no automatic Hangfire retries. For each Tenant that is not disabled, one after another, it checks every record whose status is `Approved` and whose Customer is not `Disabled`. A failure for one record is logged with the Customer's PublicId and does not stop the next; a run in which any check failed is reported to Hangfire as failed after every record was tried. A second run on the same day writes no reason that the first wrote (R6). |
| R21 | **On demand.** `POST …/due-diligence/review/check` with an empty body → 204: the check of R19 for this record, in the request. It is for a person who has just changed something and does not want to wait for the next day. A record that is not approved → R3. A Disabled Customer's record is checked. |
| R22 | **When the platform last looked.** The review read returns `checkedAt`, the time of the last check of the record, `null` before the first. A reader then knows how old the list of reasons is; a job that failed for days shows here. |

### 4.5 Closing a reason

| ID | Rule |
| --- | --- |
| R23 | **A submission answers the reasons that are open when it is submitted.** Extends due-diligence-decision R9. `POST …/due-diligence/submit` also keeps, in its transaction, every reason of the record that is `Open` at that moment: the submission **answers** them. They are what the person who prepared the submission had in front of them, as the verifications it rests on are. All open reasons are kept, also those the submitter may not read (R38). A return to preparation (due-diligence-decision R10) clears them, as it clears what the submission rests on. The first submission of a record answers nothing: a record that is not approved has no reason. |
| R24 | **An approval closes what its submission answers.** Extends due-diligence-decision R15 and R21. When a submission is approved, each reason it answers that is still `Open` becomes `Closed`, in the transaction of the approval: closed by `Approval`, with the number of the submission, the person who approved and the time. A reason that was raised while the submission waited is not answered by it and stays open; the person who approved may close it with a no-update decision, or it waits for the next submission. A decline closes nothing: the reasons stay open, and the declined submission keeps which ones it answered. |
| R25 | **No-update decision.** `POST …/due-diligence/review/no-update` with `{ "reasons", "note" }` → 201 `{ "id" }`: the statement of a person of the firm that they reviewed what the firm holds about the Customer and that nothing needs to be updated. `reasons`: a list of 1 to 50 ids, without a repeat, each of a reason of this record that is `Open` and that the caller may read (R38); else 400 `errors.Reasons`, `Reasons must name open review reasons of this record.` `note` is required: trimmed, 1 to 1,000 characters, else 400 `errors.Note`. It says what the person looked at and why nothing changes. Each named reason becomes `Closed`: closed by `NoUpdate`, with the id of the decision, the person and the time. The decision keeps the person, with the name as it is then, the time, the note, the reasons it closed, and the number of the approved submission of that moment, so that what it left unchanged is known. It is never changed and never deleted. A body with any field the rule does not name → 400. A reason that a submitted submission answers may be named; the approval then closes the others. |
| R26 | **One person.** A no-update decision is made by one holder of `due-diligence.approve`, who may also be the person who raised the reason. The four-eyes rule does not apply: the decision changes nothing on the record, the approved submission and its rating stand as a second person approved them, and nothing is opened by it. The exception is R27. |
| R27 | **A match is not closed by one person.** A no-update decision that names a `ScreeningMatch` reason whose hit is `Match` at that moment → 400 `errors.Reasons`, `A screening match is closed by the approval of a new submission, or by a no-update decision once the hit is no longer a match.` Nothing is written. Such a reason is closed by an approval (R24), which a second person gives and which, for a match as a politically exposed person, must be at the enhanced level with that circumstance (due-diligence-screening R35). When the match was taken back (reopened, dismissed and confirmed; due-diligence-screening R29), a no-update decision closes the reason. |
| R28 | **What a no-update decision is not.** It is the statement of one person of the firm, on a day. It is not a new approval: it sets no rating and no level, and it verifies nothing. It does not say that the firm conducted ongoing customer due diligence as the law asks, or that the Customer's information is correct (roadmap P9). A person who finds that something must change does not make it: they start a new submission (due-diligence-decision R11). |
| R29 | **The last review.** A record was last **reviewed** at the later of two times: the approval of its approved submission, and its latest no-update decision. The reads return it as `lastReviewedAt`, and R10 counts from its UTC day. Every no-update decision moves it, whatever reasons it names: the person looked at the record. So do an approval that answered no reason and the approval of a change that a Customer asked for: each is a decision of a second person on the whole record, with its rating. |

### 4.6 The settings

| ID | Rule |
| --- | --- |
| R30 | **The review settings of a Tenant.** Every Tenant has `review`: `{ "changes", "enhancedReviewMonths" }`. `changes`: a list of none, one or both of `TaxResidencyChanged` and `BankAccountName`, without a repeat: the changes of a Customer's circumstances that the firm names as a reason. `enhancedReviewMonths`: `null`, or an integer from 1 to 120 (R10). A SystemAdmin writes it with the Tenant (`tenants.manage`), as the screening settings are written: `review` is optional on `POST /tenants` (omitted or `null`: both changes and 12) and on `PUT /tenants/{id}` (omitted or `null`: unchanged; present: the object replaces both, and both must be in it). A wrong shape → 400 `errors.Review`, `Review must give changes as a list of TaxResidencyChanged and BankAccountName without a repeat, and enhancedReviewMonths as null or a number from 1 to 120.` The script gives every Tenant that exists both changes and 12. |
| R31 | **`reviewMonths`.** Changes due-diligence-decision R23 and R24. Each entry of `riskRatings` is `{ "name", "band", "requiresEnhanced", "reviewMonths" }`. `reviewMonths` is `null` or an integer from 1 to 120: after how many months a record with this rating is due for review again. On a write it may be left out, and is then `null` for the band `Low`, 24 for `Medium` and 12 for `High`, as `requiresEnhanced` follows the band when it is left out (due-diligence-enhanced R33). The starting list is `Low` / `null`, `Medium` / 24, `High` / 12. The script gives every rating that exists the value its band gives. A wrong value → 400 `errors.RiskRatings`. Only the review check and the reads of §4.7 read it, and an approval keeps nothing of it. |
| R32 | **Starting values, not rules of law.** The Act says "regularly review" and names no interval (section 31(4)). The supervisor does not consider a review necessary "in the absence of a risk-based reason or trigger", does not expect ongoing reviews of customers that are clearly low risk, and says that a review of a high-risk customer "should be more frequent than a medium risk customer" (§11). The numbers 12 and 24, the empty value for `Low`, and the two changes are where a firm starts; how often it reviews and what it calls a trigger come from its own programme (roadmap P10, Q12). A firm that reads "regularly" as a calendar sets a number for every rating. |
| R33 | **A change of the settings.** The next check reads the settings as they are then. A shorter interval makes records due at the next check; a longer one, or an empty one, closes no reason that is open. A change that is taken off the list raises no new reason and closes none. No write of the settings starts a check. |

### 4.7 The reads

| ID | Rule |
| --- | --- |
| R34 | **The staff read.** `GET /users/customers/{customerId}/due-diligence` (due-diligence-records R20) gains `review`. For a record that is not `Approved`, and for a Customer with no record: `null`. Otherwise `{ "due", "dueSince", "lastReviewedAt", "reasons" }`: `due` and `dueSince` are R7; `reasons` is the kinds of the open reasons that the caller may read (R38), each once, in the order of §4.3. A caller who holds `due-diligence.approve` also reads `nextReviewOn` (R10; `null` when the record has no interval). `due` is `true` also when the caller may read none of the open reasons, as an Adviser reads `restricted` without its reason (due-diligence-decision R38). |
| R35 | **The review read.** `GET …/due-diligence/review` → `{ "approved", "due", "dueSince", "lastReviewedAt", "nextReviewOn", "checkedAt", "reasons", "expiredDocuments" }`. `approved` is the number of the approved submission, `null` when the record is not approved; then `due` is `false`, the lists are empty and the rest is `null`. `reasons` holds every open reason the caller may read, the oldest first, as the item of §8.1. `nextReviewOn` is left out for a caller who does not hold `due-diligence.approve`. `expiredDocuments` is R18. |
| R36 | **The reasons of a record.** `GET …/due-diligence/review/reasons` → every reason of the record that the caller may read, open and closed, in the list envelope, the newest first. Optional filter `status`: `Open` or `Closed`; any other value → 400 `errors.Status`. |
| R37 | **The no-update decisions of a record.** `GET …/due-diligence/review/decisions` → the no-update decisions of the record in the list envelope, the newest first: `id`, `by`, `at`, `submission` (the number of the approved submission of that moment), `reasons` (the ids of the reasons it closed that the caller may read) and `note`. `note` is returned to a caller who holds `due-diligence.approve` and left out for any other, as the note of an approval is (due-diligence-decision R40). `GET …/due-diligence/submissions/{number}` gains `answers`: the ids of the reasons the submission answers that the caller may read, beside `restsOn`. |
| R38 | **Who reads which reason.** Everyone who reads the record reads the reasons of the kinds `ScheduledReview`, `TaxResidencyChanged`, `BankAccountName`, `EvidenceWithdrawn` and `RaisedByPerson`, with their detail and, for the last, its note. `ScreeningMatch` is read only by a caller who holds `due-diligence.screen`, as a hit is (due-diligence-screening R41). `RiskRatingNotOnList` is read only by a caller who holds `due-diligence.approve`, as a rating is (due-diligence-decision R40). A reason the caller may not read is in no list, no count and no `reasons` of a decision for that caller; it still makes the record `due`. `MonitoringAlert` is read only by a caller who holds `monitoring-alerts.manage`, as an alert is, and only such a caller names one in a no-update decision (R25; [account-monitoring.md](account-monitoring.md) R23, R36; accepted 2026-12-16, landed 2026-12-16). Every TenantAdmin holds the three permissions today, and an Adviser none. The three are among the eight compliance permissions, which a role holds all together or not at all: a ComplianceOfficer holds them, and a TenantAdmin unless the Tenant reserves compliance, in which case a TenantAdmin reads the reasons an Adviser reads ([compliance-role.md](compliance-role.md) R8, R15; accepted 2026-12-17, landed 2026-12-17). `RelianceEnded` is read by everyone who reads the record, as `EvidenceWithdrawn` is ([due-diligence-reliance.md](due-diligence-reliance.md) R21; accepted and landed 2026-12-17). |
| R39 | **The reasons of the firm.** `GET /review-reasons` → the reasons of the Customers in the caller's scope (customers R17) that the caller may read (R38), in the list envelope, the one raised first at the top, each with `customer` (`{ id, name }`). Optional filters: `status`, one or more of `Open` and `Closed`, comma-separated; `kind`, one or more names of §4.3; an unknown name → 400 `errors.Status` or `errors.Kind`. This is the list of what is due and why: `status=Open`. From KY10 `kind` takes `MonitoringAlert`, which filters to nothing for a caller who may not read it ([account-monitoring.md](account-monitoring.md) R36; accepted 2026-12-16, landed 2026-12-16). |
| R40 | **The Customer item and list.** `dueDiligence` on the item of `GET /users/customers/{id}` and on each item of `GET /users/customers` gains `reviewDue`, `true` or `false` (R7; `false` for a Customer with no record). The list gains the filter `reviewDue` (`true` or `false`; any other value → 400 `errors.ReviewDue`), which combines with the other filters by "and", inside the caller's scope, before paging. This is "the list of KY4" that the roadmap puts a record on: the Customers list, with a filter. The item gains no reason, no date and no kind. |
| R41 | **A Customer reads nothing.** `GET /users/me/due-diligence` returns what it returns today: `Approved` for a record that is due, and no reason, no date of a review, no decision. That a firm looks at a Customer again, and why, is what the firm thinks of them (roadmap P8, Q13). What a page says to a Customer when a review asks them for something is a later portal spec. |
| R42 | **The tenant item** carries `review` (R30) and `reviewMonths` on each risk rating (R31), on every read of it. A TenantAdmin and an Adviser read both on their own firm's item (`tenants.read`), as they read the risk ratings. |

### 4.8 What never leaves, and what stays

| ID | Rule |
| --- | --- |
| R43 | **Nowhere else.** A reason, its note, a no-update decision and its note are returned by the routes of §8 and by nothing else: no report, no export, no item of another resource. No domain event and no outbox event is raised, and nothing leaves the platform. Two documents print them since: the due diligence file of a Customer, for a holder of `due-diligence.file`, with every reason and every no-update decision with its note; and the Due Diligence Register, with the days of the last and the next review and whether each record is due or overdue, and no reason ([due-diligence-file-and-register.md](due-diligence-file-and-register.md) R53; accepted 2026-12-16, landed 2026-12-17). |
| R44 | **Not in a log.** No log line, validation message or problem detail carries a note of this spec. The job logs the Tenant, the Customer's PublicId and a count, and a failure by its type. The request log names the command, the caller, the Customer and the ids of the path; each command of this spec that carries a note is a class whose `ToString()` prints that and nothing else ([known issue](../known-issues/request-log-prints-record-requests.md)). A test proves it for writes that succeed, writes that fail and a run of the job. |
| R45 | **What stays.** A reason and a no-update decision are never deleted. With the approvals, they are the dates on which a record and its risk rating were reviewed, which the supervisor asks a firm to keep (regulation 12AC(2); the risk-rating guidance, paragraph 27, as §11 quotes it) for at least 5 years after the business relationship ends; this slice deletes nothing by a date, and the end of that time is KY16. Since then the day through which the records of a Customer who has left are kept is shown, as the keep-until day; nothing is removed on it, and the removal is still KY16 ([due-diligence-file-and-register.md](due-diligence-file-and-register.md) R9, R56; accepted 2026-12-16, landed 2026-12-17). |

Policies added: none.

---

## 5. Domain

| Type | Kind | Notes |
| --- | --- | --- |
| `DueDiligenceReviewReason` | aggregate (new) | Tenant, record, `PublicId`, `Kind`, `FactKey` (`null` for `RaisedByPerson`), the number of the approved submission it was raised against, when, who with the kept name (or nobody), `Note`, the detail of its kind, `Status`, and how it was closed: `ClosedHow`, who with the kept name, when, the submission or the decision. `Raise…(…)` per kind hold R10 to R16, and `RaiseForAlert(…)` R16a from KY10; `CloseByApproval(submission, by, at)` and `CloseByNoUpdate(decision, by, at)` hold R24 and R25 |
| `ReviewReasonKind` | enum (new) | `ScheduledReview`, `TaxResidencyChanged`, `BankAccountName`, `ScreeningMatch`, `EvidenceWithdrawn`, `RiskRatingNotOnList`, `RaisedByPerson`; `MonitoringAlert` from KY10 ([account-monitoring.md](account-monitoring.md) §5; accepted 2026-12-16, landed 2026-12-16) |
| `ReviewReasonStatus` | enum (new) | `Open`, `Closed` |
| `ReviewClosedHow` | enum (new) | `Approval`, `NoUpdate` |
| `NoUpdateDecision` | aggregate (new) | Tenant, record, `PublicId`, the approved submission of that moment, who with the kept name, when, `Note`. `Decide(…)` holds R25 and R27; it is given the reasons and whether each match still stands |
| `ReviewSchedule` | static function (new) | `NextReviewOn(lastReviewedOn, ratingMonths, enhancedMonths, isEnhanced)` → a day or none. Holds the interval and the month arithmetic of R10. No clock |
| `AccountNameComparison` | static function (new) | `Holds(accountName, familyName)`: the reduction and the comparison of R12 |
| `ReviewSettings` | value object (new) | `Changes`, `EnhancedReviewMonths`. Holds the shape of R30 |
| `RiskRating` | value object (changed) | Gains `ReviewMonths` (R31) |
| `Tenant` | aggregate (changed) | Gains `Review`. `Tenant.Create` gives both changes and 12; `SetReview(settings)` |
| `DueDiligenceSubmission` | entity (changed) | Gains the reasons it answers (R23) |
| `DueDiligenceRecord` | aggregate (changed) | `Submit(…)` takes the open reasons; `Return(…)` clears them; `Approve(…)` returns the reasons to close. `LastReviewedAt(latestNoUpdateAt)` is R29 |
| `DueDiligenceReviewCheck` | entity (new) | One row per record: when the platform last checked it (R22) |
| `IdentityVerification`, `ScreeningHit`, `CustomerRestriction`, the tax profile, `NominatedBankAccount` | — | Unchanged. The check reads them |

Invariants:

- A reason belongs to a record that has an approved submission, and names one.
- A reason of a kind other than `RaisedByPerson` has a fact key and no person; a `RaisedByPerson` reason has a person, a note and no key.
- A record has at most one reason per kind and fact key.
- A `Closed` reason has how, who and when, and names a submission exactly when it was closed by `Approval` and a decision exactly when by `NoUpdate`. An `Open` reason has none of them.
- A no-update decision closed at least one reason.
- A Tenant's `EnhancedReviewMonths` and a rating's `ReviewMonths` are `null` or 1 to 120.
- The functions and the actions depend on what they are given, and on nothing else: no clock, no store.

Domain events:

- None.

Update [domain-model.md](../domain-model.md) in the same change.

---

## 6. Database

| Table | Change | Index / FK |
| --- | --- | --- |
| `DueDiligenceReviewReasons` | add. `Id`, `PublicId`, `TenantId`, `RecordId`, `Kind int`, `FactKey nvarchar(100) NULL`, `SubmissionId`, `RaisedAt`, `RaisedByUserId NULL`, `RaisedByName nvarchar(200) NULL`, `Note nvarchar(1000) NULL`, `DueOn date NULL`, `ResidencyFrom int NULL`, `ResidencyTo int NULL`, `NominatedBankAccountId NULL`, `HitId NULL`, `VerificationId NULL`, `RiskRatingName nvarchar(50) NULL`, `Status int`, `ClosedHow int NULL`, `ClosedAt NULL`, `ClosedByUserId NULL`, `ClosedByName nvarchar(200) NULL`, `ClosedBySubmissionId NULL`, `ClosedByDecisionId NULL`. RowVersion + audit | `PublicId` unique. Unique `(TenantId, Id)`. Unique filtered `(RecordId, Kind, FactKey) WHERE FactKey IS NOT NULL`. FK `(TenantId, RecordId)` → `DueDiligenceRecords`; `(TenantId, SubmissionId)` and `(TenantId, ClosedBySubmissionId)` → `DueDiligenceSubmissions`; `(TenantId, RaisedByUserId)` and `(TenantId, ClosedByUserId)` → `Users`; `(TenantId, NominatedBankAccountId)` → `NominatedBankAccounts`; `(TenantId, HitId)` → `DueDiligenceScreeningHits`; `(TenantId, VerificationId)` → `DueDiligenceVerifications`; `(TenantId, ClosedByDecisionId)` → `DueDiligenceNoUpdateDecisions`. Index `(TenantId, Status, RaisedAt)` for the list of R39; index `(RecordId, Status)`. CHECK `Kind` 0 to 6; `Status` 0 to 1; `ClosedHow` null or 0 to 1. CHECK a row of the kind 6 has a person, a name, a note and no key, and any other kind a key and no person. CHECK the four closing columns and one of the two closing ids set exactly when `Status = 1`, the submission for `ClosedHow = 0` and the decision for 1. CHECK each detail column only for its kind. Script `0090` (KY10) adds `AlertId NULL` with the FK `(TenantId, AlertId)` → `MonitoringAlerts`, and the kind 7 as a kind with a key, no person and the one detail column `AlertId` ([account-monitoring.md](account-monitoring.md) §6; accepted 2026-12-16, landed 2026-12-16) |
| `DueDiligenceNoUpdateDecisions` | add. `Id`, `PublicId`, `TenantId`, `RecordId`, `SubmissionId`, `DecidedByUserId`, `DecidedByName nvarchar(200)`, `DecidedAt`, `Note nvarchar(1000)`. Audit | `PublicId` unique. Unique `(TenantId, Id)`. FK `(TenantId, RecordId)` → `DueDiligenceRecords`; `(TenantId, SubmissionId)` → `DueDiligenceSubmissions`; `(TenantId, DecidedByUserId)` → `Users`. Index `(RecordId, DecidedAt)` |
| `DueDiligenceSubmissionReviewReasons` | add. `SubmissionId`, `ReasonId`, `TenantId` | PK `(SubmissionId, ReasonId)`. FK `(TenantId, SubmissionId)` → `DueDiligenceSubmissions`; `(TenantId, ReasonId)` → `DueDiligenceReviewReasons`. Index `(ReasonId)` |
| `DueDiligenceReviewChecks` | add. `RecordId`, `TenantId`, `CheckedAt` | PK `(RecordId)`. FK `(TenantId, RecordId)` → `DueDiligenceRecords` |
| `TenantRiskRatings` | alter. Add `ReviewMonths int NULL`. Every row that exists gets the value of its band: null, 24 or 12 | CHECK `ReviewMonths` null or 1 to 120 |
| `Tenants` | alter. Add `ReviewTaxResidencyChanged bit NOT NULL` with the default 1, `ReviewBankAccountName bit NOT NULL` with the default 1, `ReviewEnhancedMonths int NULL`. Every row that exists gets 1, 1 and 12 | CHECK `ReviewEnhancedMonths` null or 1 to 120 |
| `DueDiligenceRecords`, `DueDiligenceSubmissions`, the tables of the evidence and of the screening, `NominatedBankAccounts`, `CustomerTaxProfiles` | none | — |

Every FK is RESTRICT. No record gets a reason from the script: the first check writes what it finds. A set of names is stored as one `bit` column per name, as in scripts `0085` and `0086`. Nothing is added to `DueDiligenceRecords`, so that a check does not change the row version of a record (R19).

Script: `database/schema/0087_due_diligence_review.sql`.

Update [database-design.md](../database-design.md) in the same change. Do not add EF migrations.

---

## 7. Application use cases

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Service | `ReviewChecks.CheckAsync(record)` (new) | the reasons it wrote | R5, R6, R10 to R15, R19 |
| Service | `RunReviewChecks` (new) | — | R20 |
| Command | `CheckDueDiligenceReview` (new) | none | R1, R3, R21 |
| Command | `RaiseReviewReason` (new) | id | R1, R3, R16 |
| Command | `DecideNoUpdate` (new) | id | R1, R3, R25 to R27 |
| Query | `GetDueDiligenceReview` (new) | item | R1, R18, R35, R38 |
| Query | `GetCustomerReviewReasons`, `GetNoUpdateDecisions` (new) | envelope | R1, R36 to R38 |
| Query | `GetReviewReasons` (new) | envelope | R1, R38, R39 |
| Command | `SubmitDueDiligence`, `ReturnDueDiligence`, `ApproveDueDiligence` (changed) | none | R23, R24 |
| Query | `GetCustomerDueDiligence`, `GetDueDiligenceSubmission` (changed) | their items with the new fields | R34, R37 |
| Query | `GetCustomers`, `GetCustomerById` (changed) | their items with `reviewDue` | R40 |
| Query | `GetMyDueDiligence` | — | Unchanged (R41) |
| Command | `CreateTenant`, `UpdateTenant`; the tenant reads (changed) | as today | R30, R31, R42 |

The use cases are in `src/Application/DueDiligence/`, with the tenant ones in `src/Application/Tenants/` and the Customer reads in `src/Application/Users/`; the feature partitions are `DueDiligence`, `Tenants` and `Users`. The job is in `src/Infrastructure/DueDiligence/`.

Where each rule lives:

| Rule | Where |
| --- | --- |
| The interval and the next review day (R10) | `ReviewSchedule` in Domain. One reader, `ReviewReader`, gives it the approval, the latest no-update decision and the settings; the check and the reads call it |
| The comparison of the two names (R12) | `AccountNameComparison` in Domain |
| What each kind reads (R11 to R15) | `ReviewChecks`, which loads the tax profile, the nominated bank accounts, the hits, the verifications and the Tenant's list for one record |
| Once per fact (R6) | The unique index, and `ReviewChecks`, which reads the keys of the record before it writes; a conflict of the index leaves the reason to the check that won |
| What a submission answers and what an approval closes (R23, R24) | `DueDiligenceRecord` in Domain, given the open reasons by the handlers |
| The no-update decision and the match (R25, R27) | `NoUpdateDecision` in Domain; the handler reads the status of each named hit |
| Who reads which reason (R38) | One function, `ReviewReasonAccess`, asked by every reader and by the no-update handler; it asks the current user for `due-diligence.screen` and `due-diligence.approve` |
| No note in a log (R44) | The commands are classes whose `ToString()` prints no value; the job logs ids and counts |

No port: nothing of this slice calls an outside party.

---

## 8. API

Under `/users/customers/{customerId}/due-diligence`; the table leaves that prefix out.

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| GET | `/review` | `customers.manage` or `customers.manage-own` | 200 item (R35) | 401 / 403 / 404 |
| GET | `/review/reasons` | the same | 200 envelope (R36) | 400 / 401 / 403 / 404 |
| POST | `/review/reasons` | the same | 201 `{ id }` (R16) | 400 / 401 / 403 / 404 |
| POST | `/review/check` | the same | 204 (R21) | 400 / 401 / 403 / 404 |
| POST | `/review/no-update` | `due-diligence.approve` | 201 `{ id }` (R25) | 400 / 401 / 403 / 404 |
| GET | `/review/decisions` | `customers.manage` or `customers.manage-own` | 200 envelope (R37) | 401 / 403 / 404 |

Elsewhere:

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| GET | `/review-reasons` | `customers.manage` or `customers.manage-own` | 200 envelope (R39) | 400 / 401 / 403 |

Changed:

| Method | Route | Change |
| --- | --- | --- |
| GET | `/users/customers/{customerId}/due-diligence` | `review` (R34) |
| GET | `…/due-diligence/submissions/{number}` | `answers` (R37) |
| POST | `…/due-diligence/submit`, `…/return`, `…/approve` | A submit keeps the open reasons, a return clears them, an approval closes them (R23, R24). No answer changes |
| GET | `/users/customers`, `/users/customers/{id}` | `dueDiligence.reviewDue`; the filter `reviewDue` on the list (R40) |
| POST, PUT, GET | `/tenants`, `/tenants/{id}`, `/tenants/by-code/{code}` | `review`, and `reviewMonths` on each risk rating (R30, R31, R42) |
| GET | `/users/me/due-diligence` | None (R41) |

List envelope: `{ items, page, pageSize, totalCount }`; page default 1, pageSize default 20, max 100.

Both BFFs proxy the prefix `/users` already, so the routes under a Customer need no allow-list change; `webapi` answers 403 to a Customer. `/review-reasons` is a new prefix: the Adviser Portal BFF gets it with the portal spec that first calls it (§9), [adviser-portal-due-diligence-review.md](../adviser-portal/adviser-portal-due-diligence-review.md) ("Server part" S1; accepted 2026-12-17).

### 8.1 Bodies

`review` on the staff read, for a TenantAdmin, on the morning of 4 May 2027 in §1.1:

```json
{
  "review": {
    "due": true,
    "dueSince": "2027-05-03T16:00:04Z",
    "lastReviewedAt": "2027-02-03T02:15:00Z",
    "reasons": ["TaxResidencyChanged"],
    "nextReviewOn": null
  }
}
```

The same read by Adviser A has no `nextReviewOn`.

The review read, `GET …/due-diligence/review`:

```json
{
  "approved": 2,
  "due": true,
  "dueSince": "2027-05-03T16:00:04Z",
  "lastReviewedAt": "2027-02-03T02:15:00Z",
  "nextReviewOn": null,
  "checkedAt": "2027-05-03T16:00:04Z",
  "reasons": [ { "…": "a reason item" } ],
  "expiredDocuments": []
}
```

A reason item:

```json
{
  "id": "<publicId>",
  "kind": "TaxResidencyChanged",
  "status": "Open",
  "raisedAt": "2027-05-03T16:00:04Z",
  "raisedBy": null,
  "note": null,
  "submission": 2,
  "detail": { "from": "NewZealand", "to": "Overseas" },
  "answeredBy": null,
  "closed": null
}
```

`submission` is the number of the approved submission the reason was raised against. `answeredBy` is the number of the submitted submission that answers the reason, or `null`. `closed` is `null`, or `{ "how", "by", "at", "submission", "decision" }`: `how` is `Approval` or `NoUpdate`, with the number of the submission for the first and the id of the decision for the second, the other `null`. `raisedBy` and `note` are set for `RaisedByPerson` only. `detail` by kind:

| Kind | `detail` |
| --- | --- |
| `ScheduledReview` | `{ "dueOn": "2028-12-17" }` |
| `TaxResidencyChanged` | `{ "from": "NewZealand", "to": "Overseas" }` |
| `BankAccountName` | `{ "nominatedBankAccount": "<publicId>" }` |
| `ScreeningMatch` | `{ "hit": "<publicId>", "hitKind": "PoliticallyExposedPerson" }` |
| `EvidenceWithdrawn` | `{ "verification": "<publicId>" }` |
| `RiskRatingNotOnList` | `{ "riskRating": "Elevated" }` |
| `RaisedByPerson` | `null` |

An entry of `expiredDocuments`: `{ "id": "<publicId>", "party": "<publicId>", "type": "Passport", "expiryDate": "2030-02-28" }`.

A reason raised by a person, `POST …/review/reasons`: `{ "note": "…" }`.

A no-update decision, `POST …/review/no-update`: the body of §1.1. One item of `GET …/review/decisions`, for a TenantAdmin:

```json
{
  "id": "<publicId>",
  "by": { "id": "<user publicId>", "name": "Riley Admin" },
  "at": "2028-12-18T01:10:00Z",
  "submission": 1,
  "reasons": ["<reason publicId>"],
  "note": "Scheduled review. Particulars confirmed with the customer by phone on 15 December; deposits as expected; rating stays."
}
```

One item of `GET /review-reasons` is a reason item with:

```json
{ "customer": { "id": "<user publicId>", "name": "Jordan Lee" } }
```

The new field of a Customer item:

```json
{ "dueDiligence": { "status": "Approved", "change": null, "since": "2027-02-03T02:15:00Z", "reviewDue": true } }
```

The tenant item gains:

```json
{
  "riskRatings": [
    { "name": "Low", "band": "Low", "requiresEnhanced": false, "reviewMonths": null },
    { "name": "Medium", "band": "Medium", "requiresEnhanced": false, "reviewMonths": 24 },
    { "name": "High", "band": "High", "requiresEnhanced": true, "reviewMonths": 12 }
  ],
  "review": { "changes": ["TaxResidencyChanged", "BankAccountName"], "enhancedReviewMonths": 12 }
}
```

### 8.2 Errors

| Case | Answer |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| A SystemAdmin or a Customer on a route of §8; an Adviser on the no-update decision | 403 |
| A caller of a disabled Tenant | 403 |
| A Customer of another Tenant; a Customer not assigned to the calling Adviser; an id that is not a Customer; an unknown id | 404, not 403 |
| A reason by hand, a check or a no-update decision for a Customer with no approved record | 400 `errors.Status` |
| A reason by hand without a note, or with one longer than 1,000 characters; the same for a no-update decision | 400 `errors.Note` |
| A no-update decision with no reason, more than 50, a repeat, or an id that is not an open reason of this record that the caller may read | 400 `errors.Reasons` |
| A no-update decision that names a `ScreeningMatch` reason whose hit is a match | 400 `errors.Reasons` |
| An unknown `status` on `…/review/reasons`; an unknown name in `status` or `kind` of `GET /review-reasons` | 400 `errors.Status` / `errors.Kind` |
| A `reviewDue` that is not `true` or `false` on `GET /users/customers` | 400 `errors.ReviewDue` |
| `review` of a wrong shape on a tenant write | 400 `errors.Review` |
| A `reviewMonths` that is not `null` or 1 to 120 on a tenant write | 400 `errors.RiskRatings` |
| Any field a rule does not name | 400 |

No problem code is new. A second no-update decision for the same reasons answers 400 `errors.Reasons`, since they are closed; no `Idempotency-Key` is needed.

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these rules.

---

## 9. UI

None in this slice. The pages are a portal spec in `adviser-portal/`, which this spec does not write, [adviser-portal-due-diligence-review.md](../adviser-portal/adviser-portal-due-diligence-review.md) (accepted 2026-12-17, landed 2026-12-18), and a Back Office spec for the settings of a Tenant, [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) (accepted and landed 2026-12-18). What the first has to cover: on the tab Due diligence, that a record is due, since when, and its reasons, for an Adviser and for a TenantAdmin; the dates of the last and the next review; the expired documents; "Raise a reason" and "Check now"; the no-update decision, with its note and the refusal of R27; which reasons a submission answers, on the decision card; the mark and the filter on the Customers list; the list of the firm's reasons, with a count beside "Waiting for someone"; and the past reviews of a record. It also adds the prefix `/review-reasons` to the Adviser Portal BFF. The Customer Portal has no change (R41).

Since that spec landed (2026-12-18), the tab Due diligence says whether an approved record is due, since when and why, with the last and the next review; a Review page under the tab lists the open reasons in words, raises a reason, has the record checked now, closes reasons with a no-update decision for a holder of the compliance permissions, and lists the expired documents and the past reviews; the decision card says which reasons an approval closes; the Customers list marks and filters the records that are due; and the list Review reasons, with its count on the nav and in "Waiting for someone", is there for an Adviser too.

- **The Back Office tenant form** sends neither `review` nor `riskRatings`, so a Tenant made there gets the starting values, and an update leaves them alone.

### 9.1 Seeds, fixtures and hosting

- **The script** runs with the schema applicator on the next start of `webapi` or `worker`. Every Tenant gets both changes and 12 months for the enhanced level, and every rating the months of its band. No reason is written. The first run of the job checks every approved record: on a host with records approved more than 12 or 24 months ago, or with tax profiles changed since, the list fills on that day.
- **`TestSeed` and the demo tenant.** No change. The Customer of each demo firm is approved with `Low`, which has no interval, and nothing of theirs has changed. The demo tenant gets the starting values with the Tenant.
- **The rich seed.** After the records, the screenings and the work in progress are written, the seed makes four approved Customers due, through the commands and by the people a flow names, as far as the scale has such Customers. One: the Customer's Adviser raises a reason by hand, with the note `Sample data: an invented reason.` Two: the Adviser saves the tax profile with `Overseas` and has the record checked, which raises `TaxResidencyChanged`. Three: the Adviser raises a reason by hand, starts a new submission and submits it, so that it answers the reason and waits. Four: a reason by hand that the demo TenantAdmin closes with a no-update decision. The seed then has the record of the Customer with the match on a sanctions list checked (due-diligence-screening §9.1), which raises `ScreeningMatch`. No seeded record has a `ScheduledReview`: the seed approves on the day it runs. Every person is invented (roadmap P12).
- **A database the rich seed has already run on.** The top-up run (rich-demo-seed R4) adds the same once: it writes nothing when any rich-seed record has a reason.
- **Functional fixtures.** No helper changes. Nothing reads that a record is due, so no fixture of another slice meets this one; an approval in a test answers and closes nothing, because its record has no reason. A test of the job calls the service of R20 with a clock it sets.
- **Hosting.** No setting of a host, no AppHost resource, no secret. The `worker` gets one queue and one job. The simulator does not change.

---

## 10. Tests

Suggested layout; the tests are the executable form of §4. The feature partitions are `DueDiligence`, `Tenants` and `Users`.

| Project | Where | Assert |
| --- | --- | --- |
| Domain.UnitTests | `DueDiligence/ReviewScheduleTests` | R10: no interval with neither number; the rating's months alone; the enhanced months alone, and only at the level `Enhanced`; the smaller of the two; a day the month lacks (31 August plus 6 months; 29 February plus 12); the day before, the day and the day after |
| Domain.UnitTests | `DueDiligence/AccountNameComparisonTests` | R12: the same name in another case; a hyphen, an apostrophe and spaces on either side; a diacritic on one side; a joint account that holds the name; a name that does not; an empty reduction |
| Domain.UnitTests | `DueDiligence/DueDiligenceReviewReasonTests`, `NoUpdateDecisionTests` | R4, R24, R25, R27: each kind with its detail and its key; a person's reason without a note refused; closing by an approval and by a decision; closing twice refused; a decision with no reason, with a closed one, with a match that stands refused, with a match that was taken back accepted |
| Domain.UnitTests | `DueDiligence/DueDiligenceDecisionTests` (extended) | R23, R24, R29: a submit takes the open reasons; a return clears them; an approval returns them to close; a decline returns none; the last review after an approval, after a no-update decision, and after both |
| Domain.UnitTests | `Entities/TenantReviewSettingsTests`, `TenantRiskRatingsTests` (extended) | R30, R31: the starting values; each list of changes; 0, 1, 120 and 121 months; the months a band gives when the field is left out |
| Application.UnitTests | The validators of `RaiseReviewReason` and `DecideNoUpdate`; `ReviewReasonAccessTests` | Each 400 of §8.2 at its field with its message; no message holds a text that was sent. R38: a caller with neither permission, with one, with both |
| Application.FunctionalTests | `DueDiligence/ReviewCheckTests` | R5, R6, R10 to R15, R19, R21, R22: each kind raised by a check on demand, with its detail; nothing for a record in preparation, submitted or declined → 400; a second check writes nothing; a reason that was closed is not raised again; a new approval and a new fact raise a new one; a scheduled review at the edge of its day, with the clock of the test; a tax residency changed in each direction, and unchanged; an approval from before KY5 raises none; a bank account `Pending`, `Verified`, `Rejected` and `Removed`; a match before the approval and after it; a rating renamed on the list; a kind taken off `changes`; the row version of the record is as before; `checkedAt`; another Adviser → 404; the two-tenant fixture → 404 and nothing written |
| Application.FunctionalTests | `DueDiligence/ReviewJobTests` | R20, R33: every approved record of two Tenants checked; a disabled Tenant and a Disabled Customer left out; a failure for one record does not stop the next; a second run on the same day writes nothing; a shorter interval makes a record due at the next run, a longer one closes nothing |
| Application.FunctionalTests | `DueDiligence/RaiseReviewReasonTests` | R1, R3, R16: an Adviser and a TenantAdmin raise one; two by hand are two reasons; a Customer with no record and a record in preparation → 400; a Disabled Customer's approved record accepted; a SystemAdmin and a Customer → 403; no Bearer → 401 not 302; the two-tenant fixture → 404 |
| Application.FunctionalTests | `DueDiligence/ReviewAnswerTests` | R23, R24: a submit answers the open reasons, and `answers` lists them; a return clears them; an approval closes them with the submission and the approver; a reason raised while the submission waits stays open after the approval; a decline closes nothing; the next review day counts from the approval |
| Application.FunctionalTests | `DueDiligence/NoUpdateDecisionTests` | R25 to R29: one TenantAdmin closes one reason and several; an Adviser → 403; a reason of another Customer, a closed one and a repeat → 400; the decision is kept with the approved number; `lastReviewedAt` and `nextReviewOn` move; the approved submission and its rating are as before; a match that stands → 400 and nothing written; after the match was taken back → 201; the same call twice → 400 |
| Application.FunctionalTests | `DueDiligence/ReviewReadsTests`, `GetReviewReasonsTests` | R18, R34 to R39: `review` is `null` before an approval; an Adviser reads `due` `true` with no reason for a record whose one reason is a match, and reads no `nextReviewOn` and no note of a decision; a TenantAdmin reads all; the expired documents of the approved evidence, and not one that no verification rests on; the reasons of a record with the filter; the list of the firm, oldest first, with each filter, in the caller's Tenant, and for an Adviser only their Customers |
| Application.FunctionalTests | `Users/Customers/CustomerReviewDueTests` | R40: `reviewDue` on the item and the list; the filter alone and with `search` and `dueDiligenceStatus`; a wrong value → 400; a Customer with no record is `false` |
| Application.FunctionalTests | `DueDiligence/ReviewStopsNothingTests` | R8: for a Customer whose record is due, a Custodial account opens, a receipt is matched, a buy order is placed and a withdrawal is requested and approved, as for another; the record reads `Approved` |
| Application.FunctionalTests | `DueDiligence/GetMyDueDiligenceTests` (extended), `DueDiligencePrivacyTests` (extended) | R41, R43, R44: the Customer's item holds nothing of this spec for a record with open and closed reasons; every new route → 403 for a Customer; after each write that succeeds, one of each that fails and a run of the job, no captured log line holds a note; no outbox row was written |
| Application.FunctionalTests | `Tenants/TenantReviewSettingsTests`, `TenantRiskRatingsTests` (extended) | R30, R31, R42: create without the fields; create and update with them; update without them; each wrong shape; a rating without `reviewMonths` gets the value of its band; a TenantAdmin reads both on the own firm's item |
| Application.FunctionalTests | `RichSeed/` (extended), `ShowcaseSeed/` (the full run only) | §9.1: the four states and the match; the top-up run adds them once |
| Infrastructure.IntegrationTests | All of it (the change touches `database/schema/`); `AppliedSchema/DueDiligenceReviewSchemaTests`, `AppliedSchema/DueDiligenceReviewJobTests` | The new tables, keys and CHECKs; the tenant composite keys; two reasons of one record, kind and key refused; a person's reason with a key refused; a closed row without who refused; the values the script gave the Tenants and the ratings it met. The job registered once on the queue `due-diligence` with its cron |

No Simulator.Tests: the simulator does not change. No portal test: no page changes. The new functional fixtures are `[Parallelizable]`.

---

## 11. Locked in this spec

No new ADR. [ADR 0017](../adr/0017-background-worker.md) applies as written: the job runs on the `worker` and reads local tables. [ADR 0013](../adr/0013-roles-authorization-single-user-table.md) keeps its decision, and no permission is added.

| Item | Lock |
| --- | --- |
| A reason | Of an approved record; stored; raised once per fact; `Open` or `Closed`; never deleted |
| Kinds | `ScheduledReview`, `TaxResidencyChanged`, `BankAccountName`, `ScreeningMatch`, `EvidenceWithdrawn`, `RiskRatingNotOnList`, `RaisedByPerson` |
| Due | A record with an open reason. Nothing stops, and nothing is started |
| The check | Daily on the `worker` for every approved record of a Customer who is not Disabled; on demand for one record |
| Closing | The approval of a submission that was submitted while the reason was open; or a no-update decision that names it |
| No-update decision | One holder of `due-diligence.approve`, with a note; not for a match that stands |
| The last review | The later of the approval and the latest no-update decision |
| The interval | `reviewMonths` of the rating and, at the enhanced level, `enhancedReviewMonths` of the Tenant; the smaller |
| Settings | `review` on the Tenant (`changes`, `enhancedReviewMonths`) and `reviewMonths` on each rating; written by a SystemAdmin; start at both changes, 12, and null / 24 / 12 |
| Readers | The staff who read the Customer; a match with `due-diligence.screen`; a rating that is gone, the next review day and the note of a decision with `due-diligence.approve`. The Customer: nothing |
| Lists | `GET /review-reasons`; `reviewDue` on the Customer item, with a filter |
| Job | `due-diligence-review`, queue `due-diligence`, 16:00 UTC |
| Script | `0087_due_diligence_review.sql` |
| Permissions, problem codes, events, ports, pages | None |

### What was read for this spec

Read on 2026-12-15. From local copies (roadmap §11, S3, S18): of the Anti-Money Laundering and Countering Financing of Terrorism Act 2009 as at 1 July 2026, sections 14(1) and 31; of the AML/CFT (Requirements and Compliance) Regulations 2011 as at 19 May 2026, regulations 12AB, 12AC and 15J; of the Department of Internal Affairs' "Guidance: Enhanced Customer Due Diligence", version 2.0, paragraphs 30, 31, 34 and 43 to 48. Fetched on the same day from the Department's page for financial institutions (the roadmap's S1 and S19; neither is held locally): "Guidance: AML/CFT Programme", whose version history ends in July 2026, the definition of "material change" and Part 3, paragraphs 101 to 125, with its check list K to M; and "Guidance: Customer Risk-Rating", version 1.0, May 2025, paragraphs 20 to 31. The platform records; the firm decides what its own programme needs (roadmap P1).

| What this spec does | What was read |
| --- | --- |
| A record is looked at again when there is a reason, and not on a calendar that the platform sets (R10, R30 to R32) | Section 31(4)(b): a firm must "regularly review any customer information obtained under sections 15, 17, 19, 21, 23, 25, 26, 27, 29, and 30". The Act names no interval. The programme guidance, paragraph 111: "The Department does not consider it necessary for you to review CDD information, activity or transaction behaviour in the absence of a risk-based reason or trigger for doing so. This means you are not expected to conduct ongoing reviews of customers that are clearly low risk"; paragraph 117: a firm need only consider updating "when there is a risk-based reason or trigger for doing so" |
| A date per risk rating, sooner for a higher risk, and none for the lowest to start (R10, R31) | Section 31(3)(b): the firm has regard to "the level of risk involved". The programme guidance, paragraph 109: a risk-based reason is "a scheduled review of a customer that you have previously determined higher risk"; "Your review of a customer you have assessed as high-risk should be more frequent than a medium risk customer". The risk-rating guidance, paragraph 23: the rating "should inform the intensity and frequency of ongoing CDD and account monitoring" |
| A date for a record at the enhanced level (R10, R30) | Section 31(3)(a): the firm has regard to "the type of customer due diligence conducted when the business relationship with the customer was established". Regulation 12AB(3)(c): "enhanced monitoring of a business relationship" is one of the additional measures. The enhanced due diligence guidance, paragraph 30: "You should be more frequent and thorough in your scrutiny of a higher risk customer's transactions and activities" |
| A change of the tax residency, and a reason a person raises (R11, R16) | The programme guidance: a material change is "an event, activity, or situation that you identify during interactions with your customer (and/or through ongoing customer due diligence (CDD) and account monitoring) that could change their level of ML/TF risk"; paragraph 108: a trigger is "significant change in the products or service you provide or in their personal circumstances, such as they move abroad". The enhanced due diligence guidance, paragraph 48: a customer who "has moved to a higher risk jurisdiction" |
| An expired document raises nothing (R18) | The programme guidance, paragraph 120: the Department does not consider it necessary "that you regularly reverify a person's biographical information if you have verified this previously (unless there are concerns regarding their identity or it is otherwise necessary, for instance a name change). The expiry of an identity document does not in itself trigger a requirement to update a customer's CDD information." |
| Withdrawn evidence is a reason (R14) | The same paragraph: "unless there are concerns regarding their identity". A verification that a person of the firm withdrew is such a concern, on the firm's own record |
| A no-update decision is a record (R25) | The programme guidance, paragraph 121: "In circumstances when you review CDD information held for a customer and determine there is no need to update it, this decision should be recorded against the customer's file for future reference." |
| A review by a new submission, with a verification of what changed and the rating looked at again (R23, R24) | Regulation 15J(1)(a): the firm must, "according to the level of risk involved", "update any customer information following its review under section 31(4)(b) of the Act and take reasonable steps to verify this information". Regulation 12AC(2): the firm must "review the customer's risk rating, as appropriate, in accordance with section 31". The programme guidance, paragraph 115. Every approval sets the rating with a reason (due-diligence-decision R19) |
| The next review is counted from the last one (R29) | Regulation 15J(2): in determining how far information must be updated or verified, the firm "must consider when customer due diligence was last conducted in relation to the customer and the adequacy of the information held" |
| The dates of the reviews are kept (R45) | The risk-rating guidance, paragraph 27: "Records of a customer's risk-rating, including dates of review or update, must be kept", for at least five years after the end of the business relationship; paragraph 28: recording the reasons "will assist when you next review the customer's risk rating" |
| A match is closed by a new approval (R27) | Section 26(2), as due-diligence-screening read it: senior management approval to continue, and the source of wealth or funds. The programme guidance, paragraph 103: "Ongoing CDD and account monitoring may also trigger enhanced CDD" |
| Due stops nothing (R8) | Section 31 asks for a review and names no consequence of one that is late. Section 37, as due-diligence-decision read it, speaks of due diligence that is not conducted; whether a review that is late is that, for a given Customer, is the firm's judgment, and what the platform has for it is a restriction (roadmap Q4) |
| The triggers and the frequency are settings (R30 to R32) | The programme guidance, paragraph 110: "Your framework/methodology for determining your risk-based triggers and frequency of your reviews should be documented in your programme"; check list K |
| The review of account activity is not here (§2) | Section 31(4)(a): "regularly review the customer's account activity and transaction behaviour". The programme guidance, paragraphs 106, 107 and 112 to 113: account monitoring runs beside ongoing due diligence, and each may trigger the other. KY10 |
| Customers from before are not treated apart (R5) | Section 14(1)(c) and the programme guidance, paragraph 116, speak of an "existing customer", which is a customer from before the Act applied to the firm (due-diligence-decision R29). The platform holds no such mark; a Customer with no approved record has no reason and is on the list as `None` or `InPreparation` |

Not read for this spec: the supervisor's wire transfer and prescribed transaction guidance; sections 39A to 48 on suspicious activity reports; the parts of the programme guidance outside Part 3 and the definition named above; the Privacy Act again. Not checked: whether a rule made under section 156B adds to section 31(4), whose paragraph (c) names such rules, or to regulations 12AC and 15J; whether a later version of the Act, of the regulations or of the two guidance documents exists; where the bill of the roadmap's S21 stands, and whether it changes section 31. The legislation site refuses a fetch, so these need a person.

### Points confirmed

Each point states the recommendation, written into the rules above, and the alternative. All twenty-five were confirmed as recommended on 2026-12-15.

1. **A reason is a stored line of the record, raised once per fact** (R4 to R6). Recommended. A reason that is worked out at each read, as an indicator is, cannot be closed: the changed tax residency would make the record due for ever, or until someone edits the fact. Stored, it has a time, a person who closed it and a way it was closed, which is the record the supervisor asks for. Alternative: no stored reason, and a no-update decision that says until when it holds.
2. **Seven kinds** (R10 to R16; the item's "What"). Recommended: the date, two changes the firm names, a match, withdrawn evidence, a rating that left the list, and a person. The roadmap also names "a new address abroad" and "a new party": since KY3 both come in a new submission that a second person approves, so they are no reason (R17). An alert is KY10's.
3. **A match makes a record due; a hit that is not decided does not** (R13, R17; the item's "a hit of a repeated screening"; due-diligence-screening §2). Recommended. A hit that waits has a list and a decision of its own, by two people when it is not a match. A reason for it would be a second line for the same work, and it would have to end by itself when the hit is dismissed, without anyone looking at the record. What changes what the firm knows about a Customer is the match. Alternative: a reason for every hit of an approved Customer that is not decided, which the platform closes when the hit becomes "not a match".
4. **An expired document is information and raises nothing** (R18; the item's "What"; due-diligence-evidence point 11). Recommended, as the roadmap and the supervisor say. It is listed on the review read of the record, not on the list of the firm, which holds reasons only. Alternative: a third change that a firm may name, off at the start, for a firm whose programme verifies again on expiry.
5. **The tax residency is compared with what the approval was shown, in both directions** (R11). Recommended: the tax profile keeps no history, and the approval keeps the indicator. A Customer who comes back to New Zealand has changed circumstances too. Alternative: only a change to `Overseas`.
6. **A nominated bank account whose name does not hold the Customer's family name** (R12; the item's "a nominated bank account in another name"). Recommended: a comparison a person can foresee, with the limits R12 names. Each account raises one reason at most. Alternatives: every new nominated bank account is a reason, as the roadmap's §10 words it, which a firm with many Customers would close by habit; or no such kind, and the payer and the payee are left to KY10.
7. **The interval: months per rating, months for the enhanced level, the smaller of the two; 24, 12 and none to start** (R10, R30 to R32; roadmap Q12). Recommended, as Q12: a date per rating, empty for the lowest. The enhanced level has its own number because a rating of any band is accepted at that level (due-diligence-enhanced R27) and the Act names the type of due diligence beside the risk. Alternatives: a number per band and not per rating; no number for the level; every rating starts empty, and a firm turns its calendar on.
8. **Every no-update decision and every approval is a review, and the next date counts from it** (R29). Recommended: each is a person's look at the record. Alternative: only a decision that closes a `ScheduledReview` moves the date, so a record that was looked at in March for a change is still due in June by the calendar.
9. **Nothing reopens a record by itself, and nothing stops** (R8; the item's "Also decide": which changes reopen a file by themselves; roadmap Q4). Recommended: none. Every reason puts a line on a list, and a person starts the submission. A submission that the platform started would wait in preparation with nobody behind it, and a status that fell back from `Approved` would be a second gate, which Q4 decided against. Alternative: a kind that the Tenant marks starts a submission; or a record that is due for more than a number of days restricts the Customer.
10. **A submission answers the reasons that are open when it is submitted, and its approval closes those** (R23, R24). Recommended: the person who decides then closes what the submission was prepared for, as it rests on the verifications of that moment, and a reason that arrived while it waited is not closed unseen. Its cost: such a reason needs a decision of its own after the approval. Alternative: an approval closes every reason that is open at its moment.
11. **A no-update decision takes one person, a holder of `due-diligence.approve`** (R25, R26; the item's "Also decide": whether it takes a second person). Recommended. The decision changes nothing that a second person approved, and opens nothing. With starting values, every `Medium` and `High` record comes up on a calendar, and most reviews end with no change: two people for each would double the work for the decision that has the least effect. Its cost: one TenantAdmin can close a changed tax residency alone, where a new submission would have needed a second person. Alternatives: an Adviser or a TenantAdmin proposes and another TenantAdmin confirms, as "not a match" is decided; or a Tenant setting chooses.
12. **A match is not closed by a no-update decision while the hit is a match** (R27). Recommended: it is the one reason where the law names what follows, and due-diligence-screening R35 already asks the next approval for the enhanced level. Alternative: any reason is closed by one person, and the indicator alone reminds the firm.
13. **Two kinds are settings, and four are always raised** (R30; the item's "each a Tenant setting"). Recommended: `changes` holds what a firm chooses to call a trigger. A match, withdrawn evidence and a rating that left the list say that an approval no longer rests on what it rested on; a firm that could turn them off would have a list that hides them. The date is governed by its numbers. Alternative: one switch per kind.
14. **The settings are written by a SystemAdmin with the Tenant, and every Tenant that exists gets the starting values** (R30, R31, §9.1). Recommended: no route, no page and no permission, as for the risk ratings and the screening. Its cost is in §9: on a host with old approvals, reasons appear on the first day and can be closed over the API only until the pages land. Alternatives: a TenantAdmin writes them, which is closer to "the firm's own programme"; or the Tenants that exist start with no number and no change.
15. **A daily job and a check of one record on demand, with no stored run** (R19 to R22; roadmap §1.4). Recommended: the check reads local tables, writes each reason once and can run again at any time, so a run has nothing to report but its failures, which Hangfire holds; each record says when it was last checked. Alternative: a stored run with its counts and a trigger for a whole Tenant, as the interest run has.
16. **The daily check leaves out a Disabled Customer and a disabled Tenant** (R3, R20). Recommended, as the repeated screening does. The platform does not know when a business relationship ends; a Customer who is disabled is its nearest fact. A person can still have such a record checked. Alternative: every approved record is checked, whatever the Customer's status. Since [due-diligence-file-and-register.md](due-diligence-file-and-register.md) (accepted 2026-12-16, landed 2026-12-17) a TenantAdmin states the end of a business relationship; the check does not read it, and still leaves out a Disabled Customer.
17. **A person raises a reason by hand, an Adviser too** (R16). Recommended: the supervisor's first example of a trigger is what a person learns in their work with a customer, and the Adviser is that person. The note is read by everyone who reads the record, so it is not the place for a suspicion. Alternative: only a TenantAdmin raises one.
18. **Who reads which reason** (R34, R38; roadmap Q9). Recommended: a reason is read by whoever may read the fact behind it, as an indicator is. An Adviser reads that a record is due also when they may read none of its reasons, and reads `ScheduledReview`, since they prepare the review; they do not read the next review day, which follows from the rating. Alternative: every reason is read by a TenantAdmin only, and an Adviser reads `reviewDue` alone.
19. **One list of the firm's reasons, and a mark with a filter on the Customer list** (R39, R40; the item's "the list of KY4"). Recommended. The Customers list is ordered by name and shows the state of a record; the list of reasons is ordered by age and says why. It is a new prefix on the BFF, which the portal spec adds. Alternative: only the mark and the filter, and the reason is read on each record.
20. **No new permission** (R1). Recommended: the reads follow the Customer, and the decision belongs to the people who approve. Alternative: a permission `due-diligence.review` for the no-update decision, which a compliance role (KY15) could hold without the approval.
21. **Three things that other specs left to this item are not in it** (§2). Recommended. A count of records "in preparation for longer than a number of days" ([adviser-portal-due-diligence.md](../adviser-portal/adviser-portal-due-diligence.md) point 5): such a record is not approved, the Customers list shows since when, and a number of days for it is a setting of the page that shows it. An interval of the repeated screening per risk rating (due-diligence-screening point 7): a second number on each rating, for a job that asks every party every 30 days already. A word and a number for "overdue": KY11 prints it and decides it. Alternative: any of the three here.
22. **The seeds** (§9.1; roadmap P12). Recommended: the rich seed shows a reason by hand, a changed tax residency, a reason that a waiting submission answers, a no-update decision and a match; `TestSeed` does not change; no fixture changes, because nothing reads that a record is due. Alternative: the seed writes an approval with a past date straight in the database, to show a scheduled review.
23. **No page in this slice, and a portal spec next** (§9). Recommended, as every server slice before. Alternative: one spec for the server and the pages.
24. **The names** (§5, §8). Recommended: `review`, `reviewDue`, "review reason", "due for review", "no-update decision", "review check"; the kinds of §4.3; `reviewMonths`, `enhancedReviewMonths`, `changes`; the routes `…/due-diligence/review`, `…/review/reasons`, `…/review/check`, `…/review/no-update`, `…/review/decisions` and `/review-reasons`; the job `due-diligence-review`; the file `due-diligence-review.md` beside its five siblings. "Review" is also a value of a doc's `status` and a word of [adjustment-review.md](adjustment-review.md); in the glossary the new terms say "of a due diligence record".
25. **A Customer reads nothing** (R41; roadmap P8, Q13). Recommended. Alternative: the Customer reads "we are reviewing your details", which a later portal spec may add when a review asks them for something.

Five glossary terms are new, in [glossary.md](../glossary.md): **Review reason**, **Due for review**, **Review (of a due diligence record)**, **No-update decision** and **Review check**.

### Found while writing

- **The roadmap's worked example has a day that this spec does not give.** Its day 700 says that an expired passport is "a line on the list". Here it is a line on the review read of the record; the list of the firm holds reasons, and an expired document is none (point 4).
- **A reason and a hit are two lists.** A TenantAdmin looks at the hits that wait (due-diligence-screening R44) and at the reasons (R39). The portal spec shows both counts side by side.
- **An Adviser can be due without a reason to read.** A record whose only reason is a match reads `"due": true` and nothing else for its Adviser. The Adviser learns more when a TenantAdmin tells them, or when the record needs the circumstance (due-diligence-screening, "Found while writing").
- **A submitter answers reasons they may not read.** A submit keeps every open reason, a match included. The person who approves holds every permission today. A role that approved without `due-diligence.screen` (KY15) would close a reason it cannot read, and that item decides it. That item decided that the compliance permissions are one set, so a person who approves reads every kind and the case does not arise ([compliance-role.md](compliance-role.md) R8; accepted 2026-12-17, landed 2026-12-17).
- **A record with a rating that left the list has no next review day.** `RiskRatingNotOnList` brings it up once. When a person closes that reason with a no-update decision, nothing brings the record up again by a date until a new approval gives it a rating of the list.
- **The comparison of R12 is rough.** "Lee" is a part of "Fleet Holdings", so that account raises nothing; a partner with the same family name raises nothing; a Customer whose bank prints a former name raises a reason that a person closes. It is a line for a person, not a check of an account holder.
- **A tax residency that changes and changes back within one approval raises one reason.** The key is the residency now; a second change to the same value after a person closed the first raises nothing until the next approval.
- **The check is a day behind at most.** A reason for a fact of this morning appears at 16:00 UTC, which is early morning in New Zealand, unless a person asks for the check.
- **The first run on a host with history.** Every record approved more than its interval ago becomes due on one day. With the starting values that is every `Medium` record older than 24 months and every `High` or enhanced one older than 12; no host has such records yet.
- **A no-update decision is as strong as the firm's care with its logins**, as every decision of one person is. The four-eyes rule and its known issue are not in play here, by point 11.
- **`since` on the Customer item does not move** when a record becomes due: it is the time of the status (due-diligence-decision R5), and being due is not a status.
- **The Customer still reads the particulars of the current submission**, also of a review that nobody has approved yet (due-diligence-decision, "Found while writing").
- **The review of account activity is half of section 31.** This slice reviews what the firm holds about who the Customer is; what the Customer does is KY10. Until that item lands, a firm reads the account by hand when it reviews a record.
- **The programme guidance and the risk-rating guidance are not in the local folder of the law.** Both were fetched from the Department's page for this spec. A person may add them to the folder, with its index.

### Found while building

- **The order of the checks of a no-update decision:** the validator (`errors.Reasons` for no reason, more than 50 or a repeat; `errors.Note`), the permission (403), the Customer in scope (404), an approved record (`errors.Status`), then each named id must be a reason of this record of a kind the caller may read (`errors.Reasons`), then the record's own refusals: a reason that is not open (`errors.Reasons`) and last R27, a match that stands (`errors.Reasons` with its own message). Nothing is written before the last check.
- **Messages the rules do not spell out:** `Status must be Open or Closed.` on `GET …/review/reasons`; `Status must name one or more of Open and Closed, comma-separated.` and `Kind must name one or more of ScheduledReview, TaxResidencyChanged, BankAccountName, ScreeningMatch, EvidenceWithdrawn, RiskRatingNotOnList and RaisedByPerson, comma-separated.` on `GET /review-reasons`, names compared with their case; `ReviewDue must be true or false.`. A `reviewMonths` that is not `null` or a whole number of 1 to 120 is refused with the message of the list of KY3 at `errors.RiskRatings`. A note reuses `Note is required and must be at most 1000 characters.`.
- **The fact keys:** `ScheduledReview` keys by the day as `yyyy-MM-dd`; `TaxResidencyChanged` by the number of the approved submission and the residency now, as `2:Overseas`; `RiskRatingNotOnList` by the number; the other three by the internal id of the account, the hit or the verification. A key never leaves the platform.
- **The tenant writes:** `reviewMonths` left out takes the band's value, and `"reviewMonths": null` takes none; the command remembers whether the member was sent, since a JSON null and a missing member read alike. The members of `review` are read without regard to case, as every field of those writes, and the names of the changes with their case; a third member is a wrong shape.
- **The items:** `raisedBy` and `closed.by` are `{ id, name }` with the name as it was kept. A record that is not approved has a review read with `approved` `null`; a TenantAdmin still reads `nextReviewOn`, as `null`. `expiredDocuments` is ordered by the expiry date.
- **The check** reads the record, the Tenant and the facts without the Tenant's filter, as the job runs with no caller. It writes the reasons and the time of the check in one transaction; when the unique index refuses a reason that another check wrote in the meantime, it reads the keys again and tries once more. A match is a hit of a party of the kind `Person` whose status is `Match` and whose latest `Matched` action is later than the approval's `DecidedAt`. A rating is on the list as `RiskRatingNamed` finds it: trimmed and without regard to case.
- **The job** logs a failure with the Customer's PublicId and the name of the exception type, and one line per Tenant with its PublicId and two counts. `ReviewChecks.CheckAsync` is virtual so that a test can make one record fail.
- **The seeds:** the four states go to the approved Customers of the Custodial accounts that are neither a change, nor restricted, nor the match as a politically exposed person, in the order `ByHand`, `TaxResidency`, `Answered`, `NoUpdate`; the changed tax residency goes to the first of them who is not `Overseas`. At the scale 0.125 fewer states are reached; the plan test proves the order. On a top-up run the Customer whose change already waits gets the reason and answers nothing of it.
- **The commits differ from §12 in two places.** The mapping of each table landed with the behaviour that first reads it, not with the script; and the green commit of the script came after the red commit of the settings, since the full integration run it waited for was still going.
- **Earlier tests that changed with the rules they test:** the whole-run test's helpers that remove the rich seed's screenings and records remove their review rows first, as the reasons point at hits and verifications. No other earlier test changed.
- **The tests of R8, R41, R43 and R44 passed from the start:** no flow reads a reason, the new commands print the Customer only, and the job logs ids, counts and failure types. A trial that printed the note of a reason by hand made the privacy test fail, and was not kept.

Still open, not this slice:

- The settings of a Tenant in the Back Office: [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) (accepted and landed 2026-12-18)
- What a page says to a Customer when a review asks them for something
- An alert as a kind of reason, and the review of account activity (KY10): its spec is [account-monitoring.md](account-monitoring.md) (accepted 2026-12-16, landed 2026-12-16)
- A change of the people behind an entity as a kind of reason: not taken up by KY8, where such a change is a new submission ([due-diligence-entities.md](due-diligence-entities.md) R35 and point 20, accepted 2026-12-15, landed 2026-12-15)
- The dates of the last and the next review in the register, and a word for "overdue" (KY11). Its spec: [due-diligence-file-and-register.md](due-diligence-file-and-register.md) (accepted 2026-12-16, landed 2026-12-17).
- A compliance role, and a permission of its own for the no-update decision (KY15). The role is specified: [compliance-role.md](compliance-role.md) (accepted 2026-12-17, landed 2026-12-17); the no-update decision keeps `due-diligence.approve` (its point 12)
- A second person for a no-update decision (point 11)
- A reason for an expired document that a firm may turn on (point 4)
- A stored run of the check, with a trigger for a Tenant (point 15)
- An interval of the repeated screening per risk rating, and a count of records in preparation for long (point 21)
- Review settings written by a TenantAdmin (point 14)
- A notice to the person who has work to do
- A time zone of a Tenant: every day of this spec is a UTC day

---

## 12. Suggested commits

The repository should build after each commit. Agents split each line into red then green.

1. The script `0087_due_diligence_review.sql` and the mapping of its tables and columns.
2. The review settings of a Tenant and `reviewMonths` on a risk rating: the starting values, the tenant writes and reads.
3. A review reason and the review read: a reason a person raises; the reasons of a record; who reads which.
4. The next review day and `ScheduledReview`, with the check on demand and `checkedAt`.
5. `TaxResidencyChanged` and `BankAccountName`, with the Tenant's `changes`.
6. `ScreeningMatch`, `EvidenceWithdrawn` and `RiskRatingNotOnList`.
7. A submission answers the open reasons, a return clears them, and an approval closes them.
8. The no-update decision: one person, the note, the last review, the list of decisions; a match that stands is refused.
9. `review` on the staff read, the expired documents, and `reviewDue` on the Customer item with its filter.
10. The list of the firm's reasons.
11. The job `due-diligence-review` on the queue `due-diligence`.
12. A record that is due stops nothing; the Customer's reads, unchanged; nothing of a note in a log, an event or another item.
13. The rich seed, with the top-up run. Then the landing: the docs of §13.

---

## 13. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-12-15), and the rows marked "with the code" when it landed (2026-12-15). Each changed rule says that it is accepted and landed.

| Doc | Change |
| --- | --- |
| [kyc-roadmap.md](../roadmaps/kyc-roadmap.md) | §9 row 7 and KY7: its spec and what it decided. §8: Q12 is written as rules, with the rule ids. §10: the documents the item touches. §11: what was read again of S1, S3, S18 and S19. §5.1: day 700, where the line is. With the code: §1.1 and §3, what the platform holds and does |
| [due-diligence-decision.md](due-diligence-decision.md) | R9, R10: a submit keeps the reasons it answers, and a return clears them. R15, R21: an approval closes them. R22: withdrawn evidence is also a reason. R23, R24: `reviewMonths`. R28: a record that is due stops nothing. R39, R41, R42: the new fields and the filter `reviewDue`. R47: the dates of the reviews. §2 "Out" and "Still open": the reasons have their spec. History row |
| [due-diligence-enhanced.md](due-diligence-enhanced.md) | R31: a review date reads the level. R33: `reviewMonths` beside `requiresEnhanced`. §2 "Out" and "Still open": the review date has its spec. History row |
| [due-diligence-screening.md](due-diligence-screening.md) | R37: a match after an approval makes the record due, and one person does not close that reason. §2 "Out" and "Still open": the reason has its spec, and an interval per rating is not taken up. A new section, History |
| [due-diligence-evidence.md](due-diligence-evidence.md) | R11: an expired document is listed on the review read and raises nothing. R27: the withdrawal of a verification that an approval rests on raises a reason. "Still open": the line for an expired document has its spec. History row |
| [due-diligence-records.md](due-diligence-records.md) | R20: `review` on the staff read. R24: the Customer's read is unchanged. R25: `reviewDue` on the Customer item. History row |
| [customers.md](customers.md) | "What belongs to a Customer besides the person": the review reasons and the no-update decisions under the due diligence record. R18: `reviewDue` and its filter. §8.1, §8.2: the field and the filter. History row |
| [tenants.md](tenants.md) | A new rule, R27, for `review`. R25 and §8.1: `reviewMonths` on each risk rating. History row |
| [interest-run.md](interest-run.md) | R7: a change of the tax residency may raise a review reason of the due diligence record; the profile itself does not change. History row |
| [withdrawals.md](withdrawals.md) | R12: a nominated bank account whose account name does not hold the Customer's family name may raise a review reason; no rule of the account changes. History row |
| [architecture.md](../architecture.md) | §10: the queue `due-diligence` and its job. Change log |
| [api-design.md](../api-design.md) | §6: the Customers row and the new resource. §7.3: `review` and `reviewMonths` on the Tenant. §7.4: the routes, the items, the cases. Change log. No permission and no code |
| [domain-model.md](../domain-model.md) | A new section §8.36: the review reason, the no-update decision, the settings of a Tenant. §8.33 points to it. §4.1: the settings. §7: the line on KYC. Change log |
| [database-design.md](../database-design.md) | §9: the script, not written yet. A new section §11.31 for the tables and columns. Change log |
| [glossary.md](../glossary.md) | The five terms: accepted. "Risk rating": `reviewMonths`. "Due diligence status": being due is not a status. "Due diligence record", "Decision (on a due diligence record)", "Hit (of a screening)", "Tax profile": one clause each |
| [known-issues/request-log-prints-record-requests.md](../known-issues/request-log-prints-record-requests.md) | "Why it matters now": the commands of this slice |
| [known-issues/four-eyes-rule-separates-accounts.md](../known-issues/four-eyes-rule-separates-accounts.md) | None: a no-update decision is not under the rule |
| [adviser-portal-due-diligence.md](../adviser-portal/adviser-portal-due-diligence.md) | "Still open": the pages of the review are a portal spec of their own, and the count of records in preparation for long stays open (point 21). No rule changes |
| [customer-portal-due-diligence.md](../customer-portal/customer-portal-due-diligence.md) | None: the Customer's read does not change (R41) |
| [bff-adviser-portal.md](bff-adviser-portal.md), [bff-customer-portal.md](bff-customer-portal.md) | The route tables: the new routes under the prefix `/users`, with "no page calls it yet"; for the Customer Portal, that `webapi` answers 403. No allow-list change |
| [rich-demo-seed.md](rich-demo-seed.md), [rich-seed-outside-development.md](rich-seed-outside-development.md) | With the code. rich-demo-seed: a rule for the reasons and the decision, R4 for the top-up run, §9 for the coverage. The other: one line |
| [demo-tenant-seed.md](demo-tenant-seed.md), [smoke-test.md](../smoke-test.md), [simulator.md](simulator.md) | None |
| [adr/0013-roles-authorization-single-user-table.md](../adr/0013-roles-authorization-single-user-table.md), [adr/0017-background-worker.md](../adr/0017-background-worker.md) | None: no permission is added, and the queue is in architecture |
| [function-plan.md](../function-plan.md) | §7, the row "KYC / AML": the spec is accepted and not built. With the code: §3 and §7, what is built |
| [features/README.md](README.md), [README.md](../README.md), [index.md](../index.md) | Status: KY7 accepted. "Current work" of the README names this spec as open |

---

## 14. Where the code and its tests are

| Part | Code | Tests |
| --- | --- | --- |
| Tables and mapping (§6) | `database/schema/0087_due_diligence_review.sql`; `src/Infrastructure/Data/Configurations/DueDiligenceReviewConfiguration.cs`, `DueDiligenceRecordConfiguration.cs`, `TenantConfiguration.cs` | integration `AppliedSchema/DueDiligenceReviewSchemaTests.cs`, `AppliedSchema/TenantCompositeKeysSchemaTests.cs` |
| The settings of a Tenant and `reviewMonths` (R30, R31, R42) | `src/Domain/DueDiligence/ReviewSettings.cs`, `RiskRating.cs`; `src/Domain/Entities/Tenant.cs`, `TenantRiskRating.cs`; `src/Application/Tenants/ReviewRule.cs`, `RiskRatingsRule.cs`, `TenantDto.cs`, `CreateTenant.cs`, `UpdateTenant.cs` | unit `tests/Domain.UnitTests/Entities/TenantReviewSettingsTests.cs`, `TenantRiskRatingsTests.cs`; functional `Tenants/TenantReviewSettingsTests.cs`, `TenantRiskRatingsTests.cs` |
| A review reason, a reason by hand, the reasons of a record and who reads which (R4 to R6, R16, R36, R38) | `src/Domain/Entities/DueDiligenceReviewReason.cs`; `src/Domain/Enums/ReviewReasonKind.cs`, `ReviewReasonStatus.cs`, `ReviewClosedHow.cs`; `src/Application/DueDiligence/RaiseReviewReason.cs`, `GetCustomerReviewReasons.cs`, `ReviewReasonAccess.cs`, `ReviewReasonView.cs`, `ReviewDto.cs`; `src/Web/Endpoints/DueDiligenceReviews.cs` | unit `DueDiligence/DueDiligenceReviewReasonTests.cs`, `ReviewReasonAccessTests.cs`, `RaiseReviewReasonValidatorTests.cs`; functional `DueDiligence/RaiseReviewReasonTests.cs`, `ReviewReasonsReadTests.cs` (with `ReviewHttp.cs`) |
| The check and its kinds (R10 to R15, R19, R21, R22) | `src/Domain/DueDiligence/ReviewSchedule.cs`, `AccountNameComparison.cs`; `src/Domain/Entities/DueDiligenceReviewCheck.cs`; `src/Application/DueDiligence/ReviewChecks.cs`, `ReviewReader.cs`, `CheckDueDiligenceReview.cs` | unit `DueDiligence/ReviewScheduleTests.cs`, `AccountNameComparisonTests.cs`; functional `DueDiligence/ReviewCheckTests.cs`, `ReviewCheckChangesTests.cs`, `ReviewCheckFactsTests.cs` |
| What a submission answers and what an approval closes (R23, R24, R37) | `src/Domain/Entities/DueDiligenceRecord.cs`, `DueDiligenceSubmission.cs`, `DueDiligenceSubmissionReviewReason.cs`; `src/Application/DueDiligence/SubmitDueDiligence.cs`, `DecideDueDiligence.cs`, `GetDueDiligenceSubmissions.cs` | unit `DueDiligence/DueDiligenceDecisionTests.cs`; functional `DueDiligence/ReviewAnswerTests.cs` |
| The no-update decision and the last review (R25 to R29, R37) | `src/Domain/Entities/NoUpdateDecision.cs`; `src/Application/DueDiligence/DecideNoUpdate.cs`, `GetNoUpdateDecisions.cs` | unit `DueDiligence/NoUpdateDecisionTests.cs`, `DecideNoUpdateValidatorTests.cs`; functional `DueDiligence/NoUpdateDecisionTests.cs` |
| The reads (R18, R34, R35, R39, R40) | `src/Application/DueDiligence/GetDueDiligenceReview.cs`, `DueDiligenceReader.cs`, `GetReviewReasons.cs`; `src/Application/Users/CustomerStates.cs`, `CustomerDto.cs`, `Queries/GetCustomers/GetCustomers.cs`; `src/Web/Endpoints/ReviewReasons.cs`, `Customers.cs` | functional `DueDiligence/ReviewReadsTests.cs`, `GetReviewReasonsTests.cs`, `Users/Customers/CustomerReviewDueTests.cs` |
| The job (R20) | `src/Application/DueDiligence/RunReviewChecks.cs`; `src/Infrastructure/DueDiligence/DueDiligenceReviewJob.cs`; `src/Infrastructure/DependencyInjection.cs`; `src/Worker/Program.cs` | functional `DueDiligence/ReviewJobTests.cs`; integration `AppliedSchema/DueDiligenceReviewJobTests.cs` |
| Stops nothing, the Customer's reads and privacy (R8, R41, R43, R44) | the `ToString()` of the command classes | functional `DueDiligence/ReviewStopsNothingTests.cs`, `ReviewPrivacyTests.cs` |
| Seeds (§9.1) | `src/Infrastructure/Data/RichSeeding/RichSeedDueDiligence.cs`, `RichSeed.cs` | unit `RichSeeding/RichSeedDueDiligencePlanTests.cs`; functional `RichSeed/RichSeedDueDiligenceChecks.cs` in `RichSeedWholeRunTests.cs` |

---

## 15. History

What changed in this file after it was accepted. The text of each change is in git (`git log -p -- docs/features/due-diligence-review.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-12-15 | [due-diligence-entities.md](due-diligence-entities.md) | R12: the name of an entity, and a trustee's family name. R17: no kind is added for a change of the people behind a Customer. §2 "Out" and "Still open": companies and trusts have their spec. Accepted, not landed |
| 2026-12-15 | [due-diligence-entities.md](due-diligence-entities.md) | Landed with the code: the rules named in the row above hold as written. No rule changed |
| 2026-12-16 | [account-monitoring.md](account-monitoring.md) | R4, §4.3, R16a, R17: an eighth kind, `MonitoringAlert`, written by the closing of an alert as `Unexplained`. R38, R39: who reads it and names it, and the filter `kind`. §5, §6: the enum and the column `AlertId`. §2 "Out" and "Still open": an alert has its spec. Accepted, not landed |
| 2026-12-16 | [account-monitoring.md](account-monitoring.md) | R4, §4.3, R16a, R17, R38, R39, §5, §6: landed as written. The staff read takes whether its caller reads alerts beside screening and ratings, and the message of the filter `kind` names the eighth kind. No rule changed |
| 2026-12-16 | [due-diligence-file-and-register.md](due-diligence-file-and-register.md) | R43: the due diligence file and the register. R7, R8: "overdue for review", which stops nothing. R45: the keep-until day. §2 "Out", point 16 and "Still open": the word "overdue", the register and the end of a business relationship have their spec. No rule of a reason changed. Accepted, not landed |
| 2026-12-17 | [due-diligence-file-and-register.md](due-diligence-file-and-register.md) | The rows of 2026-12-16 above landed as written. No rule changed |
| 2026-12-17 | [compliance-role.md](compliance-role.md) | R1, R2, R38: `due-diligence.manage` as a third name; a holder of `due-diligence.approve` where the spec says a TenantAdmin; the three reading permissions are in the set of the compliance permissions. "Found while writing" and "Still open". No rule of a reason changed. Accepted, not landed |
| 2026-12-17 | [compliance-role.md](compliance-role.md) | The row above landed as written. `ReviewReasonAccess.Readable(UserRole)` is gone: the kinds a caller reads are worked out from what the caller holds (`ICurrentUser.Holds`), and no reader asks with a role alone. No rule changed |
| 2026-12-17 | [due-diligence-reliance.md](due-diligence-reliance.md) | R4, R17 and a new rule R16b: a ninth kind, `RelianceEnded`, for a verification by reliance whose arrangement ended and whose verification records never came. R38: everyone who reads the record reads it. Accepted, not landed |
| 2026-12-17 | [due-diligence-reliance.md](due-diligence-reliance.md) | The row above landed as written. No rule changed |
| 2026-12-17 | [adviser-portal-due-diligence-review.md](../adviser-portal/adviser-portal-due-diligence-review.md) | §8: the prefix `/review-reasons` is that spec's server part. §9: the pages are that spec. No rule changed. Accepted, not landed |
| 2026-12-18 | [adviser-portal-due-diligence-review.md](../adviser-portal/adviser-portal-due-diligence-review.md) | §9: the portal spec landed, and the three bullets of "Until that spec lands" on the pages are one paragraph of what the pages do now; the bullet on the Back Office stays. No rule changed |
| 2026-12-18 | [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) | §9 and "Still open": the settings of a Tenant in the Back Office are that file. No rule changed. Accepted, not landed |
| 2026-12-18 | [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) | The row above landed as written. No rule changed |
