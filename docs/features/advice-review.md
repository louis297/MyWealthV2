---
title: "Review of advice: reasons to look again"
status: accepted
language: en
owner: ""
created: 2026-12-24
last_updated: 2026-12-24
related:
  - ../roadmaps/advice-roadmap.md
  - ../roadmaps/kyc-roadmap.md
  - ../function-plan.md
  - ../future-plans.md
  - fact-finds.md
  - risk-profiles.md
  - portfolio-purpose.md
  - advice-records.md
  - advice-assignments.md
  - advice-disclosure.md
  - advice-document.md
  - goal-projections.md
  - due-diligence-review.md
  - portfolios.md
  - rebalances.md
  - customers.md
  - tenants.md
  - compliance-role.md
  - identity-auth.md
  - rich-demo-seed.md
  - rich-seed-outside-development.md
  - demo-tenant-seed.md
  - bff-adviser-portal.md
  - bff-customer-portal.md
  - ../adviser-portal/adviser-portal-advice.md
  - ../adviser-portal/adviser-portal-advice-records.md
  - ../adviser-portal/adviser-portal-due-diligence-review.md
  - ../adviser-portal/adviser-portal-nav-groups.md
  - ../adviser-portal/adviser-portal-dashboard-work-first.md
  - ../customer-portal/customer-portal-advice.md
  - ../backoffice/back-office-advice.md
  - ../adr/0013-roles-authorization-single-user-table.md
  - ../adr/0017-background-worker.md
  - ../architecture.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../glossary.md
  - ../known-issues/request-log-prints-record-requests.md
---

# Review of advice: reasons to look again

Item **AD10** of [advice-roadmap.md](../roadmaps/advice-roadmap.md), step 10 of its §9: "review of advice". It is the last item of the roadmap's order. It answers the three points of the item's "Also decide", and it takes up what the specs before it left to it: [advice-records.md](advice-records.md) R29 and R44 (AD4), [advice-assignments.md](advice-assignments.md) R11 and R27 (AD5), [portfolio-purpose.md](portfolio-purpose.md) point 12 (AD3) and [risk-profiles.md](risk-profiles.md), "how long a profile is good for" (AD2). All of them have landed.

Since AD4 a person of the firm gives an advice record, and the platform keeps what the advice rested on. Before this slice nothing looked at the advice again after that day. The Customer changes jobs and the fact find is written anew, the firm states that a portfolio suits other risk profiles, two years pass: the record stays as it was given, the account follows its portfolio, and nobody is told. The regulator expects a firm that gives ongoing advice to think about how its advice stays suitable, and asks it to keep "details of any ongoing review of advice" (§11).

This slice adds four things:

- **An advice review reason.** A stored line that says why the advice of a Customer should be looked at again: the firm's interval has passed, the fact find or the risk profile changed after the advice, the risk profile is older than the firm allows, a portfolio that an account follows on advice is no longer the one that was recommended, an account follows a portfolio that no advice in force stands behind, or a person says so.
- **An advice review check.** The `worker` looks at the advice of every Customer once a day and writes the reasons it finds. A person can have one Customer looked at now.
- **Ways to close a reason, each a record.** New advice: a later advice record that replaces the earlier one. A new advice line of the assignment. Or a **no-new-advice decision**: one person says that they looked at the advice again and gave the Customer no new advice, with a note.
- **Advice review settings.** After how many months advice is due for review, how old a risk profile may be, and which changes the firm names as a reason.

A Customer who is **due for advice review** loses nothing: no flow reads a reason (roadmap P5). The reasons are on one list, with a count in the nav and a line on the Dashboard, for an Adviser too.

New: six routes under `/users/customers/{customerId}/advice-review`; `GET /advice-review-reasons`; `adviceReview` on the Tenant; the recurring job `advice-review` on the new queue `advice`; one script with three tables and seven columns; in the Adviser Portal a nav item with its list, a line of "Waiting for someone", a Review page under the tab Advice and a line on the page of an advice record; in the Back Office a group on the page Advice of a Tenant; a step of the rich seed; five glossary terms. No permission, problem code, domain event, outbox event, port, setting of a host or AppHost resource. One heading of the Customer Portal changes (R48). No change to a report or the simulator.

**Status is `accepted` (2026-12-24), landed 2026-12-24.** It is a build contract. Where the code and its tests are: §12. The twenty-eight points of §11 were confirmed as recommended on 2026-12-24, and checking the spec against the code and the pages changed three things, which "Found at acceptance" in §11 names. The docs listed in §13 were changed with the acceptance; the parts marked "with the code" changed when it landed.

Nothing in this spec claims that advice which was reviewed here is still suitable, that a firm which closes its reasons meets the Financial Markets Conduct Act 2013 or the code of conduct, or that a Customer with no open reason needs no advice (roadmap P1, P6). A reason says that a fact the platform holds has changed or that a day has come. A status says what a person of the firm did.

---

## 1. Summary

| | Before this slice | After this slice |
| --- | --- | --- |
| A reason to look at given advice again | Not held | An **advice review reason** of the Customer: its kind, what it is about, what raised it and when (R5, R11 to R20) |
| Who finds a reason | Nobody | The `worker`, once a day; a person, for one Customer at once; a person who writes one by hand (R20, R22 to R24) |
| A day for the next review of advice | None | Worked out for each advice record in force, from its given day or the last no-new-advice decision and the months the Tenant set (R11, R33) |
| A fact find that is written again after advice | A new version starts, and nobody is told | A reason, while the Tenant names that change (R12) |
| A new risk profile, or a withdrawn assessment that advice rests on | `withdrawn` on the read of the record | A reason (R13, R15) |
| A risk profile that is years old | Nothing expires | A reason, after the months the Tenant set (R14) |
| The firm restates what a portfolio suits, or changes its weights | A rebalance is proposed. No advice is touched | A reason for each account that follows that portfolio on advice, while the Tenant names the change (R16, R17) |
| An assignment whose advice was replaced or withdrawn | `NotInForce` on the account | Also a reason (R19) |
| An assignment with no advice line | `NoAdvice` on the account | A reason, while the Tenant names it. It is off to start (R18) |
| A Customer with an open reason | — | **Due for advice review**. Nothing is stopped by it (R8, R9) |
| How a reason is closed | — | By new advice, by a new advice line, by the end of what it is about, or by a no-new-advice decision of one person with a note (R26 to R29) |
| A review that changes nothing | Not recorded | A **no-new-advice decision**, which keeps the fact find version and the assessment it looked at (R29, R31) |
| A review that ends in "keep your portfolio" | An advice record with `Keep`, when a person writes one | The same. That is advice, and a decision is not the place for it (R32) |
| What the firm sets | — | `adviceReview` on the Tenant: two numbers of months and the changes it names (R34) |
| Who reads | — | Everyone who reads the advice of the Customer. A Customer reads nothing of it (R41) |
| The pages | — | A list with a count, a line of "Waiting for someone", a Review page under the tab Advice, a line on the page of a record, a group in the Back Office (R43 to R47) |

The rule that distinguishes this slice: the platform says why advice should be looked at, and a person looks. The platform gives no advice, replaces no record, changes no assignment and stops no flow because a Customer is due (roadmap P1, P5).

### 1.1 Worked example

The Customer of [advice-records.md](advice-records.md) §1.1 and [advice-assignments.md](advice-assignments.md) §1.1: Riley Chen, of Adviser A. Riley's advice record "Investing your savings for retirement" was given on 2026-12-29 and accepted on 2026-12-31. It rests on version 1 of the fact find and on the assessment of 2026-12-23, with the profile Growth. Since 2027-01-05 Riley's account follows "Growth 80/20", and the assignment names the recommendation: its advice link reads `Follows`. The firm has the starting settings: 12 months for advice, 36 months for a risk profile, and the changes `FactFindChanged`, `RiskProfileChanged` and `SuitedProfilesChanged`. Every person is invented.

**A change the firm named.** On 2027-03-10 Riley tells A about a new job, and A saves the fact find with the new income. That write starts version 2 (advice-records R28).

| When | Who | What happens |
| --- | --- | --- |
| 10 March, 16:30 UTC | The `worker` | The advice review check finds that the record rests on version 1 and the fact find is at version 2. It writes a reason: `FactFindChanged`, from 1 to 2, about that record. Riley is due for advice review |
| 11 March | Adviser A | `GET /advice-review-reasons?status=Open` lists the reason. `GET …/advice-review` returns it, with the record and "next review on 2027-12-29" |
| 11 March | Adviser A | Finds that the higher income changes nothing in the advice, and says nothing new to Riley. `POST …/advice-review/decisions` with the reason and a note → 201 |
| after | — | The reason is closed by that decision. The decision keeps version 2 of the fact find and the assessment of 2026-12-23. The record was last reviewed on 2027-03-11, so its next review is on 2028-03-11 |

```json
{ "reasons": ["<the reason's id>"], "note": "New job from 1 March, income up by about a fifth. The goal, the time to it and what Riley can bear are as before. No new advice given." }
```

**The interval, and a review that ends in advice.** On 2028-03-11 the check writes `ScheduledReview` for the record. A meets Riley on 14 March. Nothing has changed, and A tells Riley to stay in the portfolio. That is a recommendation, so A does not make a decision: A writes an advice record that names the earlier one in `replaces`, with one recommendation, `Keep`, and a `changeFromEarlier`, and gives it (advice-records R16, R25).

- The give closes the reason, in its transaction: closed by `NewAdvice`, with the new record.
- Riley's assignment still names the recommendation of 2026, whose record is now replaced: its link reads `NotInForce` (advice-assignments R10). A sends `POST /accounts/{id}/portfolio/advice` with the new recommendation that day → 204, and the link reads `Follows` again.
- Had A not linked it, the check of that evening would have written `AdviceNotInForce` for the account, and the later line would have closed it.

**The firm restates a portfolio.** In June 2028 a TenantAdmin changes the suited profiles of "Growth 80/20" from Growth to Aggressive. The next check writes `SuitedProfilesChanged` for Riley: the account follows the portfolio on advice that kept it as "Growth". It writes one for every other account that follows it on advice. A change of the weights writes nothing in this firm: it has not named `PortfolioWeightsChanged`.

| Who asks | Request | Answer |
| --- | --- | --- |
| Adviser A | A decision that names a reason of another Customer, or a closed one | 400 `errors.Reasons`. Nothing is written (R29) |
| Adviser A, at month 10, with no reason open | A decision with an empty `reasons` and a note about the yearly meeting | 201. The next review of each record counts from that day (R29, R33) |
| Adviser A | `POST …/advice-review/reasons` with a note | 201: a reason of the kind `RaisedByPerson` |
| Adviser A | `POST …/advice-review/check` | 204. The check of the evening, now |
| A TenantAdmin | Withdraws the assessment of 2026-12-23 | 204, as today. The next check writes `AssessmentWithdrawn` for each record in force that rests on it (R15) |
| A ComplianceOfficer | `GET /advice-review-reasons`, `GET …/advice-review` | 200, 200. Every write → 403 |
| Adviser B, who is not Riley's Adviser | Any route of Riley's review | 404 |
| Riley, in the Customer Portal's session | Any route of this spec | 403. Riley's own reads of advice hold nothing new (R41) |
| A SystemAdmin | `PUT /tenants/{id}` with `adviceReview` that names `AssignedWithoutAdvice` too | 204. The next check writes a reason for each assignment of the firm that has no advice line (R18, R36) |
| Anyone | An assign, a rebalance, an order, a give for a Customer who is due | As today. Nothing reads a reason (R9) |
| On 2029-12-23, if Riley's current assessment is still the one of 2026 | The check | `RiskProfileAge`: the answers are 36 months old (R14) |

What the example shows:

- **A reason is raised once per fact**, and it says what it is about: a record, an account, both or the Customer.
- **Due is not stopped.** A list tells a person, and a person decides.
- **Two ends of a review, and the platform does not choose between them.** New advice is an advice record. "No new advice" is a decision. A recommendation to keep is advice.
- **What a person did to the thing closes the reason about it.** A reason about a record ends with the record that replaces it; a reason about an assignment ends with its next advice line.

---

## 2. Scope

**In**

- Domain: `AdviceReviewReason`, `NoNewAdviceDecision`, the advice review settings of a `Tenant`, the functions that work out the next review day and compare a portfolio as it was kept with the portfolio of today.
- Application: the service of the check; three commands and four queries under `src/Application/AdviceReviews/`; the closings in the give and the withdrawal of an advice record, in the link of advice, and in the three writes that remove an assignment; the tenant writes and reads.
- Infrastructure: the recurring job `advice-review`; the mappings.
- Database: one script.
- HTTP: the routes of §8, and the prefix `/advice-review-reasons` on the Adviser Portal BFF.
- Pages: §4.8 and §9.
- Seeds: the rich seed (R49).
- Tests: §10, with the cross-tenant 404 and the 404 of another Adviser's Customer on every route.

**Out**

- Anything that stops because a Customer is due, or has been due for long: no gate on an assign, a rebalance, an order or a give (R9; roadmap P5). The one stop of the roadmap is on the assign, and a setting of its own turns it on (advice-assignments R13).
- A word and a number for a Customer who has been due for long ("overdue"). A reason carries the time it was raised.
- An advice record that the platform starts, replaces or withdraws, and a line of an assignment that the platform adds (R4; roadmap P1).
- A reason for a change of the firm's disclosure statement or of an adviser statement. What a Customer has not been given again is the state of their disclosure (advice-disclosure R25 to R27), and a list of it belongs to the pages of disclosure, which have no spec yet (point 14).
- A reason for a new version of the firm's projection assumptions (goal-projections R44; point 14).
- A reason for an assignment whose advice link reads `Differs` (R21).
- A reason for a change of the value, the return or the holdings of an account, for a goal whose day comes near, and for a growth share that moved (R21).
- The yearly report of a discretionary service, and the monitoring of an investment authority (reports-roadmap F5; AD12).
- A second person who confirms a no-new-advice decision, and a permission of its own for it (point 18).
- A reason that a ComplianceOfficer raises (point 23).
- Anything a Customer reads of a review, and a notice to a Customer or to a person of the firm (R41).
- A field on the Customer item, the account item or the item of an advice record, and a filter of the Customers list or of the list of advice records by "due" (R42).
- A stored run of the check, with its counts, and a trigger for a whole Tenant (point 21).
- Advice review settings written by a TenantAdmin (point 22).
- A time zone of a Tenant: every day of this spec is a UTC day.

---

## 3. Stories

1. As an Adviser I read one list of the advice of my Customers that is due for review, the oldest first, with the reason of each.
2. As a TenantAdmin or a ComplianceOfficer I read that list for the whole firm.
3. As the firm I am told when the months we set have passed since a piece of advice was given or last looked at.
4. As an Adviser I am told when the fact find of a Customer was written again after my advice, and when their risk profile is another one than my advice rests on.
5. As the firm I am told when an assessment that advice rests on was withdrawn, and when a risk profile is older than we allow.
6. As the firm I am told which accounts follow a portfolio on advice after we changed what that portfolio suits, and, if we choose, after we changed its weights.
7. As an Adviser I am told when an account of my Customer follows a portfolio on advice that I have replaced since.
8. As a firm that wants every assignment to follow advice, I name that, and I get the list of the assignments that follow none.
9. As an Adviser I write down a reason myself when a Customer tells me something that I should look at.
10. As an Adviser I end a review with new advice that replaces the earlier advice, and the reasons about the earlier advice are closed with it.
11. As an Adviser I record that I looked at the advice again and gave no new advice, with a note, and the reasons I name are closed.
12. As an Adviser I record the yearly meeting before any reason is open, and the next review counts from that day.
13. As an Adviser I have one Customer looked at now, without waiting for the next day.
14. As a firm whose Customer is due for advice review, I lose no flow: assigns, rebalances and orders go on.
15. As a SystemAdmin I set, for a firm, the months for advice, the months for a risk profile, and the changes it names.
16. As a Customer I read nothing of a review: not that one is due, not a reason, not a decision.
17. As the firm I read, years later, each day on which the advice of a Customer was looked at again, by whom, what they had in front of them and what they decided.

---

## 4. Rules

### 4.1 Access and common rules

| ID | Rule |
| --- | --- |
| R1 | **Access.** No new permission. The reads under `/users/customers/{customerId}/advice-review` and `GET /advice-review-reasons` take `advice.read`. The reason a person raises (R20), the check on demand (R24) and the no-new-advice decision (R29) take `advice.manage` (advice-records R2). All of them have the scope of every `/users/customers` route (customers R17; compliance-role R11): a TenantAdmin and a ComplianceOfficer the Customers of the Tenant, an Adviser the Customers assigned to them. The settings are written with the Tenant (`tenants.manage`). Missing or dead Bearer → 401, never 302. A SystemAdmin and a Customer → 403 on every route of this spec but the tenant routes; a ComplianceOfficer → 403 on the three writes. A caller of a disabled Tenant → 403 (identity-auth §4.5). A Customer of another Tenant, a Customer who is not assigned to the calling Adviser, an id that is not a Customer and an unknown id → 404, not 403. Every id in a path or a body is a PublicId. |
| R2 | **Who does what.** The `worker` looks at the advice of every Customer once a day and writes the reasons it finds. The Adviser of the Customer or a TenantAdmin reads the reasons, raises one by hand, has a Customer checked now, makes a no-new-advice decision, and writes and gives the advice record or adds the advice line that closes a reason, as since AD4 and AD5. A ComplianceOfficer reads and writes nothing. A Customer writes nothing and reads nothing of this spec (R41). |
| R3 | **Which Customers.** A Customer has reasons from the first one that is raised; creating a Customer creates none. A person raises a reason and makes a decision for any Customer in scope, whatever the status of the Customer, of their due diligence record or of their business relationship (advice-records R4). The daily check leaves a Disabled Customer out (R23); their open reasons stay, and are read and closed as those of an Active one. A Customer that is a company or a trust has reasons as a person has (roadmap Q16). |
| R4 | **The platform advises nothing.** A reason starts nothing: the platform opens no advice record, replaces and withdraws none, adds no advice line and removes no assignment, whatever the reason and however long it has been open. No route of this spec returns a portfolio, a recommendation or a text that the platform chose (advice-records R5; roadmap P1). |

### 4.2 An advice review reason

| ID | Rule |
| --- | --- |
| R5 | **Advice review reason.** A stored line that says why the advice of a Customer should be looked at again. It belongs to the Customer. It has a `kind` (§4.3); what it is about, which is an advice record, an assignment of a Custodial account, both or neither; the time it was raised; who raised it (a person for `RaisedByPerson`, nobody for a reason the check wrote); the detail of its kind; and a status, `Open` or `Closed`. A closed reason keeps how it was closed (R26 to R29). A reason is never deleted, and nothing of it changes but its status and what closed it. It is a list of its own: it is not a review reason of a due diligence record, it shares no table, route or page with one, and neither list holds a line of the other (roadmap P3; point 2). |
| R6 | **The records the check looks at.** A given advice record that is in force, which is not replaced and not withdrawn (advice-records R34), and whose decision is not `Declined` (advice-records R33), unless it replaces an earlier record. A record with no decision is looked at: the Customer has not answered, or nobody recorded it. A record that the Customer declined and that replaces nothing is advice that nothing follows, and the check passes it by. A record that the Customer declined and that replaces an earlier one is looked at: the Customer stays with what they had, the earlier record is replaced and is not looked at, and with neither of the two the Customer would fall out of the review with nobody told. Its give was the last look at the Customer's advice, so its months count from its own given day (R33), and new advice names it in `replaces` as any other. A record in preparation is no advice yet. In this spec "a record that is looked at" means this. |
| R7 | **Once per fact.** Each reason the check writes has a **fact key**, worked out by its kind (§4.3). A Customer has at most one reason of a kind with a fact key, open or closed: the check never raises a second one. So a fact that a person looked at and closed does not come back the next day. A new fact has another key: another due day, another version, another assessment, another assignment. Two closed reasons do not count, because nobody looked at the fact as it is now. One that was closed by `NewAdvice`, when the record that closed it was withdrawn since: that advice was given by mistake, and it answered nothing. And a closed `AdviceNotInForce`: nothing closes it while the link reads `NotInForce` (R27 to R29), so a link that reads it again is a new fact. When the check finds the fact of such a reason, it writes a new reason with a key that also names the closed one. The closed one stays as it is. A reason a person raises has no key and is always written: one that a withdrawn record closed is raised again by a person only. |
| R8 | **Due for advice review.** A Customer is **due for advice review** while they have a reason that is `Open`. `dueSince` is the time the oldest of them was raised. Both are worked out at the read and are not stored. |
| R9 | **Due stops nothing.** No flow reads a reason or that a Customer is due. A portfolio is assigned, with or without the gate of advice-assignments R13, a rebalance is proposed and confirmed, an order is placed, an advice record is written and given, and an account is opened and closed as before. Being due is no status of a Customer, of an advice record or of an assignment: a record that has an open reason is still in force, its read is as it was given, and the advice link of an assignment reads what it read. The gate of the assign still counts `adviceMonths` from the given day of the record (advice-assignments R13); a no-new-advice decision does not make a record younger for it. |
| R10 | **What a reason is not.** It is not a finding about a Customer or about an Adviser, and it does not say that advice is unsuitable or was wrong: it says that a fact the platform holds has changed, or that a day has come. It names no risk rating, no hit, no alert and nothing of a due diligence record (R50). The note of a reason a person raises is read by everyone who reads the advice of the Customer, so it is not the place for a suspicion (due-diligence-review R9). |

### 4.3 The kinds

Ten kinds. The check writes the first nine; a person writes the tenth. "Named" means that the Tenant's `kinds` hold the name (R34). "Today" is the current UTC day.

| ID | Rule |
| --- | --- |
| R11 | **`ScheduledReview`: the months the firm set have passed.** About a record that is looked at (R6). `nextReviewOn` of the record is the day it was last reviewed (R33) plus `reviewMonths` of the Tenant, in calendar months; a day that the month does not have becomes its last day. While `reviewMonths` is `null` a record has no `nextReviewOn` and no scheduled review. The check raises the reason when `nextReviewOn` is on or before today and the record has no open `ScheduledReview`: while one is open, another day says nothing new, also when the firm changed its months (R36). Fact key: the record and `nextReviewOn`. Detail: `dueOn`. The months are read when the check runs, from the settings of that moment. |
| R12 | **`FactFindChanged`.** While named. About a record that is looked at: the working version of the Customer's fact find has a higher number than the version the record keeps, or the record rests on no fact find and the Customer has one now (advice-records R27, R28). A version that a no-new-advice decision kept (R31) was looked at: when the Customer's latest decision was made after the record was given, the working version must have a higher number than the one the decision kept, too. Every other write after the give counts, since the first of them starts the new version: the platform cannot tell a corrected spelling from a new job, and a person reads which it is. Fact key: the record and the number of the working version. Detail: `fromVersion`, `null` for a record that rests on none, and `toVersion`. |
| R13 | **`RiskProfileChanged`.** While named. About a record that is looked at: the risk profile of the Customer, which is the profile set in their current assessment (risk-profiles R27), has another name than the profile the record keeps, without regard to case; or one of the two is there and the other is not. A later assessment that sets the same profile raises nothing: the profile did not change. Neither does the profile that a person looked at: when the Customer's latest no-new-advice decision was made after the record was given, the risk profile must also have another name than the profile of the assessment that the decision kept, or none (R31). Fact key: the record and the current assessment, or the word `none`. Detail: `from` and `to`, each a name or `null`, and `assessment`, the id of the current one or `null`. |
| R14 | **`RiskProfileAge`: the risk profile is older than the firm allows.** About the Customer. The Customer has a record that is looked at and a current assessment, and the stated day of that assessment (risk-profiles R22) plus `riskProfileMonths` of the Tenant, counted as R11 counts, is on or before today. While `riskProfileMonths` is `null` nothing is raised. Fact key: the assessment, so each raises one reason at most. Detail: `assessment`, `statedOn` and `dueOn`. It asks for nothing by itself: an assessment is still in force, and still the risk profile of the Customer, however old it is (risk-profiles R20). |
| R15 | **`AssessmentWithdrawn`.** About a record that is looked at: the assessment the record keeps has been withdrawn (risk-profiles R26; advice-records R29). No setting turns this kind off: the advice no longer rests on what it rested on. Fact key: the record and the assessment. Detail: `assessment`. `withdrawn` on the read of the record stays as it is. |
| R16 | **`SuitedProfilesChanged`.** While named. About a record and an assignment: an Active assignment of a Custodial account of the Customer whose advice link reads `Follows` (advice-assignments R10), and the recommendation it names. The names of the suited profiles of the portfolio today (portfolio-purpose R14) are not the names the recommendation keeps (advice-records R27), compared as two sets without regard to case. Fact key: the assignment, the recommendation and the names of today. Detail: `recommendation`, `portfolio` (`{ id, name }`), `from` and `to`, the two lists of names. It is a comparison of two lists. It does not say that the portfolio no longer suits the Customer (R54). |
| R17 | **`PortfolioWeightsChanged`.** While named. About a record and an assignment, as R16. The target lines of the portfolio today are not the lines the recommendation keeps: another set of Instruments, or another weight for one of them. Fact key: the assignment, the recommendation and the lines of today. Detail: `recommendation` and `portfolio`. It is off to start: in a service where the firm decides the trades, a change of the weights is the service, and the rebalance it proposes is not touched (advice-assignments R11; rebalances §11, point 3). |
| R18 | **`AssignedWithoutAdvice`.** While named. About an assignment: an Active assignment of a Custodial account of the Customer that has no advice line (advice-assignments R4). An assignment whose last line is a note with no recommendation raises nothing: a person said why it follows no advice. Fact key: the assignment. Detail: `portfolio`. It is off to start: every assignment from before AD5 has no line (advice-assignments R17), and a Customer may have chosen a portfolio without advice. |
| R19 | **`AdviceNotInForce`.** About an assignment: an Active assignment whose advice link reads `NotInForce`, which means that the record of the recommendation it names was replaced or withdrawn. No setting turns this kind off. Fact key: the assignment and that record. Detail: `portfolio`; the item names the record that is no longer in force, as information: the reason is about the assignment, and nothing that happens to that record closes it. It is how an account comes back to a person after a review that ended in new advice, until its assignment names the new recommendation. |
| R20 | **`RaisedByPerson`.** `POST …/advice-review/reasons` with `{ "note" }` → 201 `{ "id" }`. About the Customer. `note` is required: trimmed, 1 to 1,000 characters, else 400 `errors.Note`, `Note is required and must be at most 1000 characters.` It says what the person learned and why the advice should be looked at. The reason keeps the caller, with the name as it is then, and the time. It has no fact key. A Customer with no advice record and no assignment takes one too: that a Customer should get advice is a reason. |
| R21 | **What is not a reason.** A decision of the Customer, recorded or missing. A departure, which the record keeps with its reason (advice-records R23). An assignment whose link reads `Differs`: a person named a recommendation of another portfolio, knowingly, and the account page says so. A new version of the risk questionnaire, of the disclosure statement, of an adviser statement or of the projection assumptions. A new Adviser of the Customer. A change of the description or the objective of a portfolio, of its rebalance settings, or of the asset categories of an Instrument. The value, the return and the holdings of an account. A goal whose day has come. Anything of a due diligence record. A person who learns of one of these and finds that the advice should be looked at raises a reason by hand. |

### 4.4 The advice review check

| ID | Rule |
| --- | --- |
| R22 | **Advice review check.** One look at the advice of one Customer: the platform works out R11 to R19 and writes each reason that R7 allows, in one database transaction, together with the time of the check. It reads local tables only and calls no outside party. A check that finds nothing writes only its time. A check changes no row of an advice record, a fact find, an assessment, a portfolio or an assignment, and no row version of them. A check closes no reason: a fact that is gone again, such as a risk profile that is set back, leaves its reason open for a person. |
| R23 | **The daily job.** `worker` registers one recurring job, `advice-review`, on the new queue `advice`, daily at 16:30 UTC (cron `30 16 * * *`), with no automatic Hangfire retries. For each Tenant that is not disabled, one after another, it checks every Customer who is not `Disabled` and who has a given advice record or an Active assignment. A failure for one Customer is logged with the Customer's PublicId and does not stop the next; a run in which any check failed is reported to Hangfire as failed after every Customer was tried. A second run on the same day writes no reason that the first wrote (R7). |
| R24 | **On demand.** `POST …/advice-review/check` with an empty body → 204: the check of R22 for this Customer, in the request. It is for a person who has just changed something and does not want to wait for the next day. A Disabled Customer is checked. A Customer with no advice record and no assignment is checked too, and nothing is found. |
| R25 | **When the platform last looked.** The review read returns `checkedAt`, the time of the last check of the Customer, `null` before the first. A reader then knows how old the list of reasons is; a job that failed for days shows here. |

### 4.5 Closing a reason

A reason is closed in one of four ways. Each keeps how, who and when. No way reopens a reason.

| ID | Rule |
| --- | --- |
| R26 | **New advice.** Extends advice-records R25. The give of an advice record closes, in its transaction, two sets of reasons of its Customer that are `Open` at that moment. When the record names an earlier one in `replaces`: each reason about that earlier record (R11 to R13, R15 to R17). And each reason about the Customer (R14, R20): the person who gives advice has them in front of them, as the page of a record says (R46). Each becomes `Closed`: closed by `NewAdvice`, with the id of the record that was given, the person who gave it and the time. A give closes no reason about another record and none about an assignment alone. A give that the platform refuses closes nothing. |
| R27 | **A new advice line.** Extends advice-assignments R9. A line that a person adds to an Active assignment on `POST /accounts/{id}/portfolio/advice` closes, in its transaction, each open reason about that assignment (R16 to R19): closed by `AdviceLinked`, with the person and the time. A line with a recommendation and a line with a note alone both close them: in each case a person said, with the reasons in front of them, what advice the assignment follows or why it follows none. A line that is added at the assign belongs to a new assignment, which has no reason yet. |
| R28 | **What ends.** A reason about a thing that is gone is closed by the write that took it away, in its transaction: closed by `Ended`, with the caller of that write and the time. The withdrawal of an advice record (advice-records R35) closes each open reason about that record. The removal of an assignment, by an unassign, by the assign of another portfolio or by the disabling of its portfolio (advice-assignments R16), closes each open reason about that assignment. Nothing else ends a reason: not a closed account, which has no Active assignment before it closes (account-closure R5), not a Disabled Customer, and not a decision of `Declined` that is recorded on a record while a reason about it is open; a person closes that one. |
| R29 | **No-new-advice decision.** `POST …/advice-review/decisions` with `{ "reasons", "note" }` → 201 `{ "id" }`: the statement of a person of the firm that they looked at the advice of the Customer again and gave the Customer no new advice. `reasons`: a list of 0 to 50 ids, without a repeat, each of a reason of this Customer that is `Open`; else 400 `errors.Reasons`, `Reasons must name open advice review reasons of this customer.` The list may be empty only for a Customer who has a record that is looked at (R6): a person records a review that no reason asked for, such as a yearly meeting; for any other Customer an empty list → 400 `errors.Reasons`, `Name a reason, or give the customer advice first.` `note` is required: trimmed, 1 to 2,000 characters, else 400 `errors.Note`. It says what the person looked at and why no new advice follows. Each named reason becomes `Closed`: closed by `Decision`, with the id of the decision, the person and the time. Any kind may be named, with one limit: an `AdviceNotInForce` whose assignment still reads `NotInForce` is refused, 400 `errors.Reasons`, `An account that follows advice no longer in force is settled on the account: link it to advice in force, or say there why it follows none.` The fact still holds, and a line on the account answers it (R27). When the link reads something else, as after the withdrawal of the record that replaced its advice, a decision closes it. A refused decision closes none of the reasons it names. The decision keeps the person, with the name as it is then, the time, the note and what R31 lists. It is never changed and never deleted. A body with any field the rule does not name → 400. No `Idempotency-Key`: a second decision for the same reasons answers 400, since they are closed. |
| R30 | **One person.** A no-new-advice decision is made by one holder of `advice.manage`: the Adviser of the Customer or a TenantAdmin, who may also be the person who gave the advice or raised the reason. Nothing read asks for a second person, and the duty is on the person who advises (roadmap Q5; advice-records R3). A TenantAdmin and a ComplianceOfficer read every decision of the firm's Customers, with its note (R39). |
| R31 | **What a decision keeps.** The working version of the Customer's fact find at that moment, by its number, or none when the Customer has no fact find; and the Customer's current assessment, by its id, or none. They are what the person had in front of them. The decision marks that working version as **kept**, as a give does (advice-records R28): it is never changed again, the next write of the fact find starts a new version, and a write of the fact find that read before the decision answers 409 `stale_row_version`. The check compares with them from then on (R12, R13): what the person had in front of them raises no reason that evening. So a later change of the fact find is a new fact, with a key of its own (R12), and the firm can show years later what the Customer had told it when it decided that no new advice was needed (roadmap P2). The reads of a fact find do not say what kept a version, so the pages say "advice or a review of advice" where they said "advice" (R45, R48). An assessment never changes, so its id is enough. The decision copies no portfolio, no net worth and no advice record: every given record is kept as it was, and the reasons the decision closed name what they were about. |
| R32 | **A decision is not advice, and "keep" is advice.** A no-new-advice decision records that a person looked and that the firm told the Customer nothing new. It is no advice record: it has no scope, no recommendation and no decision of the Customer, the Customer does not read it (R41), and no advice document is made for it. A person who tells a Customer to keep a portfolio, to change it or to leave it makes a recommendation, which the Act calls financial advice also when it is about not acquiring or disposing (§11): they write an advice record, with `Keep`, `Change` or `Remove`, that replaces the earlier one (advice-records R11, R16), and its give closes the reasons (R26). The platform cannot tell what a person said to a Customer, so it chooses neither way for them and refuses neither; the form of the decision says where the line is (R45). This is the item's second "Also decide". |
| R33 | **The last review.** A record that is looked at was last **reviewed** on the later of two days: its `givenOn`, and the UTC day of the latest no-new-advice decision of its Customer. The reads return it as `lastReviewedOn`, and R11 counts from it. Every no-new-advice decision moves it for every record of the Customer, whatever reasons it names: the person looked at the advice of the Customer. A give moves nothing for another record: new advice of another scope is not a look at this one. A record that replaces another starts from its own given day. |

### 4.6 The settings

| ID | Rule |
| --- | --- |
| R34 | **The advice review settings of a Tenant.** Every Tenant has `adviceReview`: `{ "reviewMonths", "riskProfileMonths", "kinds" }`. `reviewMonths`: `null`, or an integer from 1 to 120 (R11). `riskProfileMonths`: `null`, or an integer from 1 to 120 (R14). `kinds`: a list of none to all five of `FactFindChanged`, `RiskProfileChanged`, `SuitedProfilesChanged`, `PortfolioWeightsChanged` and `AssignedWithoutAdvice`, without a repeat: the reasons that the firm names. A SystemAdmin writes it with the Tenant (`tenants.manage`), as the advice settings are written (advice-assignments R12; roadmap Q6): `adviceReview` is optional on `POST /tenants` (omitted or `null`: the starting values) and on `PUT /tenants/{id}` (omitted or `null`: unchanged; present: the object replaces all three, and all three must be in it). A wrong shape → 400 `errors.AdviceReview`, `AdviceReview must give reviewMonths and riskProfileMonths as null or a number from 1 to 120, and kinds as a list of FactFindChanged, RiskProfileChanged, SuitedProfilesChanged, PortfolioWeightsChanged and AssignedWithoutAdvice without a repeat.` It is an object of its own beside `advice` and `disclosure` (tenants R33, R35), which keep their members. The starting values are 12, 36 and the first three names. The script gives them to every Tenant that exists. Changing the settings raises no domain event. |
| R35 | **Starting values, not rules of law.** Nothing read fixes how often advice is looked at again, how old a risk profile may be, or which change calls for a review (§11). The regulator's licensing guide for a discretionary service has two figures: a review "at least annually" for a service made for one investor, and updated advice "every two to three years" for a service to a class of investors when nothing material changed. 12 is the first, as the roadmap recommends; 36 is the far end of the second, used here for the age of a risk profile, which that guide does not speak of. The three names that are on to start are changes of what the advice rests on: what the Customer told the firm, the Customer's risk profile, and the firm's own statement about the portfolio. The two that are off are ordinary events in a firm that has not asked for them (R17, R18). A firm sets all of it from its own advice process (roadmap P5). |
| R36 | **A change of the settings.** The next check reads the settings as they are then. Fewer months make records due at the next check, but for a record that has an open `ScheduledReview` already (R11); more months, or `null`, close no reason that is open. A name that is added raises reasons at the next check for every fact that is there then: adding `AssignedWithoutAdvice` puts every assignment of the firm that has no line on the list. A name that is taken off raises no new reason and closes none. No write of the settings starts a check. |

### 4.7 The reads

| ID | Rule |
| --- | --- |
| R37 | **The review read.** `GET …/advice-review` → `{ "due", "dueSince", "checkedAt", "lastDecisionAt", "reasons", "records", "riskProfile" }`. `due` and `dueSince` are R8. `lastDecisionAt` is the time of the latest no-new-advice decision, or `null`. `reasons` holds every open reason, the oldest first, as the item of §8.1. `records` holds every record that is looked at (R6), the one given last first: `{ id, title, givenOn, lastReviewedOn, nextReviewOn }`, with `nextReviewOn` `null` while the Tenant has no `reviewMonths`. `riskProfile` is `null` for a Customer with no current assessment, else `{ assessmentId, profile, statedOn, reviewOn }`, with `reviewOn` the day of R14, `null` while the Tenant has no `riskProfileMonths`. A Customer with nothing gets `false`, `null` and empty lists: it is not a 404, which means that the caller cannot see the Customer. |
| R38 | **The reasons of a Customer.** `GET …/advice-review/reasons` → every reason of the Customer, open and closed, in the list envelope, the newest first. Optional filter `status`: `Open` or `Closed`; any other value → 400 `errors.Status`. |
| R39 | **The decisions of a Customer.** `GET …/advice-review/decisions` → the no-new-advice decisions of the Customer in the list envelope, the newest first: `id`, `by` (`{ id, name }`, the name kept), `at`, `note`, `reasons` (the ids of the reasons it closed), `factFindVersion` (a number or `null`) and `assessment` (an id or `null`). |
| R40 | **The reasons of the firm.** `GET /advice-review-reasons` → the reasons of the Customers in the caller's scope, in the list envelope, the one raised first at the top, each with `customer` (`{ id, name }`). Optional filters: `status`, one or more of `Open` and `Closed`, comma-separated; `kind`, one or more names of §4.3; `customerId`. An unknown name → 400 `errors.Status` or `errors.Kind`; a `customerId` outside the caller's scope gives an empty list. This is the list of what is due and why: `status=Open`. An Adviser reads the reasons of the Customers assigned to them today, whoever gave the advice. |
| R41 | **Who reads, and what a Customer reads.** Every holder of `advice.read` in scope reads every reason of every kind, with its detail and its note, and every decision with its note. No kind is kept from an Adviser: a reason holds nothing that the Adviser of the Customer may not read already. A Customer reads nothing: no route under `/users/me` returns a reason, a decision, a day of a review or that the Customer is due, and the Customer's own reads of advice, of an account and of a fact find are as they were (advice-records R40; advice-assignments R20). A review is the firm's work, and its end is either advice, which the Customer reads as a record, or nothing new. The one thing a Customer can see is that their fact find has another kept version (advice-records R41), which a decision may cause (R31). |
| R42 | **The tenant item, and nothing elsewhere.** The tenant item carries `adviceReview` (R34) on every read of it; a TenantAdmin, an Adviser and a ComplianceOfficer read it on their own firm's item (`tenants.read`). The Customer item and list, the account item, `GET /accounts/{id}/portfolio`, the item and the lists of an advice record, the reads of a fact find and of an assessment, and every report are unchanged: no field says that a Customer is due, and no list is filtered by it. A page that needs it calls the review read. |

### 4.8 The pages

In the slice. The words of a page are in §9; these rules say what each page does.

| ID | Rule |
| --- | --- |
| R43 | **Adviser Portal: the nav and "Waiting for someone".** The group "Customers and accounts" gains the item **Advice reviews**, `/advice-reviews`, after Advice records, for a TenantAdmin, an Adviser and a ComplianceOfficer. It shows a count: the `totalCount` of `GET /advice-review-reasons?status=Open&pageSize=1`, on the fill `count`, only when above 0. It is the eighth count of the shell and the second that an Adviser has. "Waiting for someone" on the Dashboard gains the line **Advice reviews**, fifth, after Alerts, with that count and a link to the list, for a TenantAdmin and an Adviser: an Adviser's panel then has two lines. The count is of reasons, not of Customers. The BFF of the portal passes the prefix `/advice-review-reasons` (`GET`). |
| R44 | **Adviser Portal: the list.** `/advice-reviews`, from `GET /advice-review-reasons`, 20 to a page. Columns: Customer, a link to the Review page of that Customer; Reason, in the words of §9; About, the advice record by its title and the account by its name, each a link, or "—"; Raised, the instant and who; Status, and for a closed reason how it was closed. Two filters, kept in the address: Status (Open, Closed, All; it opens on Open) and Reason (All, then the ten kinds). The list has no action. |
| R45 | **Adviser Portal: the tab Advice and the Review page.** The tab Advice of a Customer gains a line above its sections, from the review read: "Due for advice review since {instant}: {n} open reasons." in the tone `attention`, or "Not due for advice review.", each with a link "Review". The page `/customers/:id/advice/review`, with the tab Advice current, shows top to bottom: the summary (due or not, when the platform last looked, "Check now"); "Advice that is looked at", a row for each entry of `records` with its last and its next review; the risk profile with its stated day and "to be asked again by {reviewOn}"; the open reasons, each in words with what it is about and a link to it; "Raise a reason"; "No new advice", the form of the decision; and, closed until opened, the past decisions and the closed reasons. A person who may write sees the three actions; a ComplianceOfficer sees none. The form of the decision ticks the open reasons but an `AdviceNotInForce`, takes the note, and states what is kept (§9). After each write the page reads the review and the count again. The section Fact find of the tab and the page of a version of a fact find say "Advice or a review of advice rests on this version" where they said "Advice rests on this version" (R31; adviser-portal-advice-records AR2). |
| R46 | **Adviser Portal: the page of an advice record.** A record that is looked at gains a line "Review", from the review read: "Last looked at {lastReviewedOn}. Next review on {nextReviewOn}.", or without the second sentence while there is no day; and under it each open reason about that record, in words, with a link to the Review page. The form of a record in preparation and the dialog "Give" say, when the Customer has an open reason that the give would close (R26): "Giving this record closes {n} open review reasons." with a link. The section Portfolio of an account shows, under the advice link, each open reason about its assignment in words. A page of this cut marks nothing as wrong. |
| R47 | **Back Office.** The page Advice of a Tenant gains a group **Review of advice** after "Assignments", with its own Save, which sends `PUT /tenants/{id}` with `name`, `rowVersion` and `adviceReview`, whole, and no other setting, as the group Assignments does (back-office-advice). Fields: "Advice is due for review after this many months" and "A risk profile is asked again after this many months", each a whole number from 1 to 120 or empty for none; and five checkboxes, one for each name of `kinds`, each with one sentence that says what is raised. Saving with `AssignedWithoutAdvice` newly ticked first asks: "Turn this on for {tenant}? At the next daily check every assignment of the firm that names no advice gets a reason." The tenant form sends no `adviceReview`. |
| R48 | **Customer Portal.** No page of it calls a route of this spec, and no page shows anything of a review (R41). One heading changes: the page of a version of the fact find reads "What you had told us then", where it read "What you had told us when the advice was given". A version may now be kept by a decision that the Customer does not read (R31), and the page is reached from an advice record or by its address. |
| R49 | **The rich seed.** After the step of rich-demo-seed R40, on a full run, the two Customers of that step who have a given record in force get a review state, written by their Adviser through the commands of this feature. The second Customer of the Custodial accounts, whose record was given with a departure and waits for a decision: the Adviser saves the fact find again as it reads, with one line more, which starts version 2, and has the Customer checked, which raises `FactFindChanged` about that record; the reason stays open. The third Customer, whose first record is replaced by one that says `Keep`: the Adviser raises a reason by hand, with the note `Sample data: an invented reason.`, and closes it with a no-new-advice decision, with the note `Sample data: an invented review.`; that Customer has no fact find, so the decision keeps none. The first Customer, whose one record was withdrawn, gets nothing. No seeded record has a `ScheduledReview`: the seed gives its records within days of its run. No seeded assignment names a replaced record, so nothing raises `AdviceNotInForce`. A top-up run writes none of it (rich-demo-seed R4). `TestSeed` and the demo seed do not change; every seeded Tenant gets the starting settings with the script. |

### 4.9 What stays, and what it never says

| ID | Rule |
| --- | --- |
| R50 | **Not due diligence.** No read of this spec returns a risk rating, a level, a restriction, a hit, an alert or a review reason of a due diligence record, and no read of those specs returns an advice review reason or a no-new-advice decision. The due diligence file, the reliance file and the Due Diligence Register print nothing of them, and no monitoring rule reads them (roadmap P3; advice-records R45). The two lists share a shape and nothing else. |
| R51 | **Nowhere else, and not in a log.** A reason, its note, a decision and its note are returned by the routes of §8 and by nothing else: no report, no export, no advice document, no item of another resource. No log line, validation message or problem detail carries a note or a detail of a reason. The job logs the Tenant, the Customer's PublicId and a count, and a failure by its type. The request log names the command, the caller and the Customer; each command of this spec that carries a note is a class whose `ToString()` prints that and nothing else ([known issue](../known-issues/request-log-prints-record-requests.md)). A test proves it for writes that succeed, writes that fail and a run of the job. |
| R52 | **No event, no permission, no problem code.** No write of this spec raises a domain event or an outbox event; the give of an advice record raises `AdviceRecordGiven` as before, with nothing added to it. No permission and no problem code is added. One job and one queue are new (R23). |
| R53 | **What stays.** A reason and a no-new-advice decision are never deleted, and neither is the version of a fact find that a decision keeps. With the given records they are the days on which the advice of a Customer was looked at again. This spec shows no keep-until day; what a removal after the firm's time would be is kyc-roadmap KY16 (roadmap Q14; advice-records R36). |
| R54 | **No claim.** No field, name or sentence of this spec says that advice is or is not suitable, that a review "was passed", or that a Customer with no open reason is well advised. `Closed` says that a person did something, and which. `NewAdvice` says that a record was given. `Decision` says what a person stated. "Due" says that a line waits. A reason of R16 or R17 compares two lists of the firm's own statements and does not say that a portfolio fits or does not fit anyone (roadmap P1, P6). |

Policies added: none. `advice.read` reads the review; `advice.manage` raises a reason, has a Customer checked and decides.

---

## 5. Domain

| Type | Kind | Notes |
| --- | --- | --- |
| `AdviceReviewReason` | aggregate (new) | Tenant, Customer, `PublicId`, `Kind`, `FactKey` (`null` for `RaisedByPerson`), the advice record or none, the assignment or none, when, who with the kept name (or nobody), `Note`, the detail of its kind, `Status`, and how it was closed: `ClosedHow`, who with the kept name, when, the advice record or the decision. `Raise…(…)` per kind hold R11 to R20; `Close(how, by, at, …)` holds R26 to R29; `Follow(earlierId)` gives a reason the key of R7 for a fact whose earlier reason does not count |
| `AdviceReviewReasonKind` | enum (new) | `ScheduledReview`, `FactFindChanged`, `RiskProfileChanged`, `RiskProfileAge`, `AssessmentWithdrawn`, `SuitedProfilesChanged`, `PortfolioWeightsChanged`, `AssignedWithoutAdvice`, `AdviceNotInForce`, `RaisedByPerson`. `IsAboutRecord`, `IsAboutAssignment` and `IsAboutCustomer` say what a kind is about (R5) |
| `AdviceReviewReasonStatus` | enum (new) | `Open`, `Closed` |
| `AdviceReviewClosedHow` | enum (new) | `NewAdvice`, `AdviceLinked`, `Ended`, `Decision` |
| `NoNewAdviceDecision` | aggregate (new) | Tenant, Customer, `PublicId`, who with the kept name, when, `Note`, the fact find version or none, the assessment or none. `Decide(…)` holds R29: it is given the reasons, each with whether its assignment still reads `NotInForce`, and whether the Customer has a record that is looked at |
| `AdviceReviewSchedule` | static function (new) | `NextOn(lastOn, months)` → a day or none: the month arithmetic of R11 and R14. `LastReviewedOn(givenOn, latestDecisionOn)` is R33. No clock |
| `PortfolioComparison` | static function (new) | `NamesDiffer(kept, today)` and `LinesDiffer(kept, today)` hold R16 and R17; `KeyOf(…)` gives the part of a fact key for a set of names or of lines, the same for the same set whatever its order |
| `AdviceReviewSettings` | value object (new) | `ReviewMonths`, `RiskProfileMonths`, `Kinds`. Holds the shape of R34 |
| `Tenant` | aggregate (changed) | Gains `AdviceReview`. `Tenant.Create` gives the starting values; `SetAdviceReview(settings)` |
| `AdviceReviewCheck` | entity (new) | One row per Customer: when the platform last checked (R25) |
| `FactFind` | aggregate (unchanged) | `Keep(at)` is called by the decision too (R31) |
| `AdviceRecord`, `AdviceRecommendation`, `AccountPortfolioAssignment`, `RiskProfileAssessment`, `Portfolio` | — | Unchanged. The check reads them, and the closings are called beside their writes |

Invariants:

- A reason belongs to one Customer of its Tenant.
- A reason of a kind other than `RaisedByPerson` has a fact key and no person; a `RaisedByPerson` reason has a person, a note and no key.
- A reason names an advice record exactly when its kind is about a record or is `AdviceNotInForce`, and an assignment exactly when its kind is about an assignment.
- A Customer has at most one reason per kind and fact key. A key that follows a closed reason (R7) holds the id of that reason.
- A `Closed` reason has how, who and when; it names an advice record exactly when it was closed by `NewAdvice` and a decision exactly when by `Decision`. An `Open` reason has none of them.
- `ReviewMonths` and `RiskProfileMonths` are `null` or 1 to 120, and `Kinds` holds each name at most once.
- The functions and the actions depend on what they are given, and on nothing else: no clock, no store.

Domain events:

- None.

Update [domain-model.md](../domain-model.md) in the same change.

---

## 6. Database

Forward only. Do not add EF migrations.

Script `database/schema/0102_advice_review.sql`; the number is the next free one when it is built.

| Table | Change | Index / FK |
| --- | --- | --- |
| `AdviceReviewReasons` | add. `Id`, `PublicId`, `TenantId`, `CustomerId`, `Kind tinyint`, `FactKey nvarchar(200) NULL`, `AdviceRecordId NULL`, `AssignmentId NULL`, `RaisedAt`, `RaisedByUserId NULL`, `RaisedByName nvarchar(200) NULL`, `Note nvarchar(1000) NULL`, `DetailJson nvarchar(max) NULL`, `Status tinyint`, `ClosedHow tinyint NULL`, `ClosedAt NULL`, `ClosedBy nvarchar(450) NULL`, `ClosedByName nvarchar(200) NULL`, `ClosedByAdviceRecordId NULL`, `ClosedByDecisionId NULL`. RowVersion + audit | `PublicId` unique. Unique `(TenantId, Id)`. Unique filtered `(CustomerId, Kind, FactKey) WHERE FactKey IS NOT NULL`. FK `(TenantId, CustomerId)` and `(TenantId, RaisedByUserId)` → `Users (TenantId, Id)`; `(TenantId, AdviceRecordId)` and `(TenantId, ClosedByAdviceRecordId)` → `AdviceRecords`; `(TenantId, AssignmentId)` → `AccountPortfolioAssignments`; `(TenantId, ClosedByDecisionId)` → `AdviceReviewDecisions`. Index `(TenantId, Status, RaisedAt)` for the list of R40; index `(CustomerId, Status)`; indexes on `AdviceRecordId` and on `AssignmentId` for the closings. CHECK `Kind` 0 to 9; `Status` 0 to 1; `ClosedHow` null or 0 to 3. CHECK a row of the kind 9 has a person, a name, a note and no key, and any other kind a key and no person. CHECK `ClosedHow`, `ClosedAt`, `ClosedBy` and `ClosedByName` set exactly when `Status = 1`, `ClosedByAdviceRecordId` exactly for `ClosedHow = 0` and `ClosedByDecisionId` exactly for 3. CHECK `AdviceRecordId` and `AssignmentId` set as the kind asks |
| `AdviceReviewDecisions` | add. `Id`, `PublicId`, `TenantId`, `CustomerId`, `DecidedByUserId`, `DecidedByName nvarchar(200)`, `DecidedAt`, `Note nvarchar(2000)`, `FactFindVersionId NULL`, `AssessmentId NULL`. Audit | `PublicId` unique. Unique `(TenantId, Id)`. FK `(TenantId, CustomerId)` and `(TenantId, DecidedByUserId)` → `Users (TenantId, Id)`; `(TenantId, FactFindVersionId)` → `FactFindVersions`; `(TenantId, AssessmentId)` → `RiskProfileAssessments`. Index `(CustomerId, DecidedAt)` |
| `AdviceReviewChecks` | add. `CustomerId`, `TenantId`, `CheckedAt` | PK `(CustomerId)`. FK `(TenantId, CustomerId)` → `Users (TenantId, Id)` |
| `Tenants` | alter. Add `AdviceReviewMonths int NULL`, `RiskProfileReviewMonths int NULL`, and five `bit NOT NULL` columns, `AdviceReviewFactFindChanged`, `AdviceReviewRiskProfileChanged`, `AdviceReviewSuitedProfilesChanged`, `AdviceReviewPortfolioWeightsChanged` and `AdviceReviewAssignedWithoutAdvice`. Every row that exists gets 12, 36, 1, 1, 1, 0 and 0 | CHECK each number null or 1 to 120 |
| `AdviceRecords`, `AdviceRecommendations`, `AccountPortfolioAssignments`, `AssignmentAdviceLinks`, `FactFinds`, `FactFindVersions`, `RiskProfileAssessments`, `Portfolios` | none | — |

Every FK is RESTRICT. No Customer gets a reason from the script: the first check writes what it finds. A set of names is stored as one `bit` column per name, as in script `0087`. Nothing is added to `AdviceRecords` or to `AccountPortfolioAssignments`, so that a check and a closing change no row version of them (R22).

`ClosedBy` is a text, the PublicId of the caller, as `RemovedBy` of an assignment is (advice-assignments §6): a SystemAdmin removes an assignment too and has no Tenant, so a tenant composite key to `Users` cannot hold every person who ends a reason.

`DetailJson` holds the detail of a kind as its read returns it, written once and never queried, as the alert of account monitoring keeps its detail. Everything that a rule compares, a list filters on or a closing joins on is a column: the kind, the key, the record, the assignment and the status.

These are held by Application, since they need a read: that a named reason is of the Customer and open (R29), that the record or the assignment of a reason is the Customer's, and that an empty decision is for a Customer with a record that is looked at.

Update [database-design.md](../database-design.md) in the same change.

---

## 7. Application use cases

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Service | `AdviceReviewChecks.CheckAsync(customer)` (new) | the reasons it wrote | R6, R7, R11 to R19, R22 |
| Service | `RunAdviceReviewChecks` (new) | — | R23 |
| Service | `AdviceReviewClosings` (new) | the number it closed | R26 to R28 |
| Command | `CheckAdviceReview` (new) | none | R1, R24 |
| Command | `RaiseAdviceReviewReason` (new) | id | R1, R20 |
| Command | `DecideNoNewAdvice` (new) | id | R1, R29 to R31 |
| Query | `GetAdviceReview` (new) | item | R1, R37 |
| Query | `GetCustomerAdviceReviewReasons`, `GetNoNewAdviceDecisions` (new) | envelope | R1, R38, R39 |
| Query | `GetAdviceReviewReasons` (new) | envelope | R1, R40 |
| Command | `GiveAdviceRecord`, `WithdrawAdviceRecord` (changed) | unchanged | R26, R28 |
| Command | `LinkAssignmentAdvice`, `AssignPortfolio`, `UnassignPortfolio`, `DisablePortfolio` (changed) | unchanged | R27, R28 |
| Command | `CreateTenant`, `UpdateTenant`; the tenant reads (changed) | as today | R34, R42 |
| Query | The Customer's own reads of advice | — | Unchanged (R41) |

The new use cases are in `src/Application/AdviceReviews/`, and the job in `src/Infrastructure/AdviceReviews/`. The feature partitions are `AdviceReviews`, `AdviceRecords`, `Portfolios`, `FactFinds` and `Tenants`.

Where each rule lives:

| Rule | Where |
| --- | --- |
| The next review day and the last review (R11, R14, R33) | `AdviceReviewSchedule` in Domain. One reader, `AdviceReviewReader`, gives it the given day, the latest decision and the settings; the check and the reads call it |
| The comparison of a kept portfolio with the portfolio of today (R16, R17) | `PortfolioComparison` in Domain. The check reads the kept portfolio as the read of the record gives it (`AdviceSnapshots`), and no SQL reads into the stored JSON |
| The status of an advice link (R16 to R19) | `AccountPortfolioAssignment.AdviceStatus`, as it is (advice-assignments R10) |
| What each kind reads (R11 to R19) | `AdviceReviewChecks`, which loads the given records, the fact find, the assessments, the Active assignments with their links and the portfolios for one Customer |
| Once per fact (R7) | The unique index, and `AdviceReviewChecks`, which reads the reasons of the Customer before it writes, with the status of the records that closed them; a conflict of the index leaves the reason to the check that won |
| What a give, a withdrawal, a line and a removal close (R26 to R28) | `AdviceReviewClosings`, called by the six handlers inside their transaction. It reads and writes rows of `AdviceReviewReasons` only |
| The decision (R29 to R31) | `NoNewAdviceDecision` in Domain; the handler reads the reasons, the records that are looked at, the fact find and the current assessment, and calls `FactFind.Keep` |
| No note in a log (R51) | The commands are classes whose `ToString()` prints no value; the job logs ids and counts |

No port: nothing of this slice calls an outside party.

---

## 8. API

Under `/users/customers/{customerId}/advice-review`; the table leaves that prefix out.

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| GET | (the prefix itself) | `advice.read` | 200 item (R37) | 401 / 403 / 404 |
| GET | `/reasons` | `advice.read` | 200 envelope (R38) | 400 / 401 / 403 / 404 |
| POST | `/reasons` | `advice.manage` | 201 `{ id }` (R20) | 400 / 401 / 403 / 404 |
| POST | `/check` | `advice.manage` | 204 (R24) | 401 / 403 / 404 |
| POST | `/decisions` | `advice.manage` | 201 `{ id }` (R29) | 400 / 401 / 403 / 404 / 409 |
| GET | `/decisions` | `advice.read` | 200 envelope (R39) | 401 / 403 / 404 |

Elsewhere:

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| GET | `/advice-review-reasons` | `advice.read` | 200 envelope (R40) | 400 / 401 / 403 |

Changed:

| Method | Route | Change |
| --- | --- | --- |
| POST | `…/advice-records/{adviceRecordId}/give` | Closes reasons (R26). No answer changes |
| POST | `…/advice-records/{adviceRecordId}/withdraw` | Closes reasons (R28). No answer changes |
| POST | `/accounts/{id}/portfolio/advice` | Closes reasons (R27). No answer changes |
| POST, DELETE | `/accounts/{id}/portfolio`; the disabling of a portfolio | A removed assignment closes its reasons (R28). No answer changes |
| POST, PUT, GET | `/tenants`, `/tenants/{id}`, `/tenants/by-code/{code}` | `adviceReview` (R34, R42) |
| PUT | `/users/customers/{customerId}/fact-find` | A write that read before a no-new-advice decision → 409, as after a give (R31) |
| GET | `/users/me/…` | None (R41) |

List envelope: `{ items, page, pageSize, totalCount }`; page default 1, pageSize default 20, max 100.

Both BFFs proxy the prefix `/users` already, so the routes under a Customer need no allow-list change; `webapi` answers 403 to a Customer. `/advice-review-reasons` is a new prefix: the Adviser Portal BFF gets it in this slice (R43), and the Customer Portal BFF does not.

A decision answers 409 `stale_row_version` only when the fact find it keeps was written by another request between its read and its write; the caller sends it again.

### 8.1 Bodies

The review read, `GET …/advice-review`, on the morning of 11 March 2027 in §1.1:

```json
{
  "due": true,
  "dueSince": "2027-03-10T16:30:05Z",
  "checkedAt": "2027-03-10T16:30:05Z",
  "lastDecisionAt": null,
  "reasons": [ { "…": "a reason item" } ],
  "records": [
    {
      "id": "0d3b7a51-9c2e-4f80-8a16-5e4d2c7b9f03",
      "title": "Investing your savings for retirement",
      "givenOn": "2026-12-29",
      "lastReviewedOn": "2026-12-29",
      "nextReviewOn": "2027-12-29"
    }
  ],
  "riskProfile": { "assessmentId": "<publicId>", "profile": "Growth", "statedOn": "2026-12-23", "reviewOn": "2029-12-23" }
}
```

A reason item:

```json
{
  "id": "<publicId>",
  "kind": "FactFindChanged",
  "status": "Open",
  "raisedAt": "2027-03-10T16:30:05Z",
  "raisedBy": null,
  "note": null,
  "adviceRecord": { "id": "0d3b7a51-9c2e-4f80-8a16-5e4d2c7b9f03", "title": "Investing your savings for retirement", "givenOn": "2026-12-29" },
  "account": null,
  "detail": { "fromVersion": 1, "toVersion": 2 },
  "closed": null
}
```

`adviceRecord` is the record the reason is about, or `null`; for `AdviceNotInForce` it is the record that is no longer in force. `account` is `{ id, name }` of the account of the assignment the reason is about, or `null`. `raisedBy` and `note` are set for `RaisedByPerson` only. `closed` is `null`, or `{ "how", "by", "at", "adviceRecord", "decision" }`: `how` is `NewAdvice`, `AdviceLinked`, `Ended` or `Decision`; `by` is `{ id, name }` with the name kept; `adviceRecord` is `{ id, title }` of the record that was given, for `NewAdvice`, and `decision` the id of the decision, for `Decision`; each is `null` otherwise. `detail` by kind:

| Kind | About | `detail` |
| --- | --- | --- |
| `ScheduledReview` | a record | `{ "dueOn": "2028-03-11" }` |
| `FactFindChanged` | a record | `{ "fromVersion": 1, "toVersion": 2 }` |
| `RiskProfileChanged` | a record | `{ "from": "Growth", "to": "Balanced", "assessment": "<publicId>" }` |
| `RiskProfileAge` | the Customer | `{ "assessment": "<publicId>", "statedOn": "2026-12-23", "dueOn": "2029-12-23" }` |
| `AssessmentWithdrawn` | a record | `{ "assessment": "<publicId>" }` |
| `SuitedProfilesChanged` | a record and an assignment | `{ "recommendation": "<publicId>", "portfolio": { "id": "…", "name": "Growth 80/20" }, "from": ["Growth"], "to": ["Aggressive"] }` |
| `PortfolioWeightsChanged` | a record and an assignment | `{ "recommendation": "<publicId>", "portfolio": { "id": "…", "name": "Growth 80/20" } }` |
| `AssignedWithoutAdvice` | an assignment | `{ "portfolio": { "id": "…", "name": "Balanced model" } }` |
| `AdviceNotInForce` | an assignment | `{ "portfolio": { "id": "…", "name": "Growth 80/20" } }` |
| `RaisedByPerson` | the Customer | `null` |

A reason raised by a person, `POST …/advice-review/reasons`: `{ "note": "…" }`.

A no-new-advice decision, `POST …/advice-review/decisions`: the body of §1.1. One item of `GET …/advice-review/decisions`:

```json
{
  "id": "<publicId>",
  "by": { "id": "<user publicId>", "name": "Alex Adviser" },
  "at": "2027-03-11T01:10:00Z",
  "note": "New job from 1 March, income up by about a fifth. The goal, the time to it and what Riley can bear are as before. No new advice given.",
  "reasons": ["<reason publicId>"],
  "factFindVersion": 2,
  "assessment": "<publicId>"
}
```

One item of `GET /advice-review-reasons` is a reason item with:

```json
{ "customer": { "id": "<user publicId>", "name": "Riley Chen" } }
```

The tenant item gains:

```json
{ "adviceReview": { "reviewMonths": 12, "riskProfileMonths": 36, "kinds": ["FactFindChanged", "RiskProfileChanged", "SuitedProfilesChanged"] } }
```

### 8.2 Errors

| Case | Answer |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| A SystemAdmin or a Customer on a route of §8; a ComplianceOfficer on a write | 403 |
| A caller of a disabled Tenant | 403 |
| A Customer of another Tenant; a Customer not assigned to the calling Adviser; an id that is not a Customer; an unknown id | 404, not 403 |
| A reason by hand without a note, or with one longer than 1,000 characters | 400 `errors.Note` |
| A decision without a note, or with one longer than 2,000 characters | 400 `errors.Note` |
| A decision with more than 50 reasons, a repeat, or an id that is not an open reason of this Customer | 400 `errors.Reasons` |
| A decision with no reason for a Customer who has no record that is looked at | 400 `errors.Reasons` |
| A decision that names an `AdviceNotInForce` whose assignment still reads `NotInForce` | 400 `errors.Reasons` |
| A decision whose fact find was written in the meantime | 409 `stale_row_version` |
| An unknown `status` on `…/advice-review/reasons`; an unknown name in `status` or `kind` of `GET /advice-review-reasons` | 400 `errors.Status` / `errors.Kind` |
| `adviceReview` of a wrong shape on a tenant write | 400 `errors.AdviceReview` |
| Any field a rule does not name | 400 |

No problem code is new.

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these rules.

---

## 9. UI

The pages of R43 to R47 are in this slice. The portal specs that own those pages are changed in place when this spec is accepted (§13); this section holds the words.

**Words and tones.** "Due for advice review" and an open reason are in the tone `attention`: they wait for a person of the firm. A closed reason is `done`. No reason is in a tone of a fault.

A reason in words, from its `kind`, its `detail` and what it is about. A kind the page does not know is printed by its name.

| Kind | Words |
| --- | --- |
| `ScheduledReview` | The review date your firm set has come: {dueOn}. |
| `FactFindChanged` | The fact find was changed after this advice: the advice rests on version {fromVersion}, and the fact find is at version {toVersion}. With no `fromVersion`: "The advice rests on no fact find, and the customer has one now." |
| `RiskProfileChanged` | The customer's risk profile is {to}. This advice rests on {from}. With a `null`: "no risk profile" in its place. |
| `RiskProfileAge` | The customer's answers to the risk questionnaire are from {statedOn}. Your firm asks again after {n} months. |
| `AssessmentWithdrawn` | The risk profile assessment that this advice rests on was withdrawn. |
| `SuitedProfilesChanged` | Your firm now states {portfolio} for {to}. When this advice was given it stated it for {from}. An empty list reads "no risk profile". |
| `PortfolioWeightsChanged` | The target weights of {portfolio} are no longer those of the advice that this account follows. |
| `AssignedWithoutAdvice` | This account follows {portfolio}, and nothing says which advice that follows. |
| `AdviceNotInForce` | This account follows {portfolio} on advice that was replaced or withdrawn. |
| `RaisedByPerson` | The note, and "Raised by {name}". |

How a reason was closed, in words: `NewAdvice` "Closed by new advice: {title}, given by {name}"; `AdviceLinked` "Closed when {name} named the advice of the account"; `Ended` "Closed when the advice was withdrawn" or "Closed when the portfolio was taken off the account"; `Decision` "Closed by {name}: no new advice", with a link to the decision on the Review page.

**The Review page.** Under the summary, always: "The platform looks at the advice of every customer once a day. A reason says that something changed or that a day came. It does not say that the advice is wrong, and it stops nothing."

- "Check now" sends the check and reads the review and the count again. It asks for no confirmation.
- "Raise a reason" opens a dialog with a required note, at most 1,000 characters, and the sentence "Say what you learned and why the advice should be looked at again."
- Beside a reason about a record: a link to the page of the record, and "Replace with new advice", which opens the form of a new record with `replaces` (adviser-portal-advice-records). Beside a reason about an account: a link to the tab Settings of the account, where "Link advice" is.
- What a person does about a reason, said under the table: "If you give the customer new advice, also advice to keep what they have, write an advice record that replaces the earlier one: giving it closes the reasons about the earlier advice. If an account should name other advice, link it on the account. If you looked and told the customer nothing new, record that below."

**The form "No new advice".** For a person who may write. It lists the open reasons with a checkbox each, all ticked to start but an `AdviceNotInForce`, and a required note, at most 2,000 characters, with the hint "What you looked at, and why no new advice follows." The statement that is kept, over the button: "You are stating that you looked at this customer's advice again and gave them no new advice. The platform keeps the fact find and the risk profile as they are now. If you told the customer to keep, change or leave a portfolio, that is advice: write an advice record instead." While an `AdviceNotInForce` is open, a sentence under the list says: "An account that follows advice no longer in force is settled on the account: link it to advice in force, or say there why it follows none." With no open reason the form has no list and says: "No reason is open. You can still record that you looked at this customer's advice; the next review then counts from today." It is not shown for a Customer with no reason and no advice that is looked at. A 400 shows the server's sentence at its field; a 409 says "The fact find was changed a moment ago. Read it and try again." and reads the page again.

**The Back Office group.** Under the heading: "When the people of the firm are told to look at advice again. Nothing here stops an assignment, a rebalance or an order." The five checkboxes: "The fact find was changed after the advice"; "The customer's risk profile is another one than the advice rests on"; "The firm changed which risk profiles a portfolio suits"; "The firm changed the target weights of a portfolio"; "An account follows a portfolio and names no advice". Under the group: "Two reasons are always raised: an assessment that advice rests on was withdrawn, and an account that follows advice which was replaced or withdrawn. These numbers are a start. Set them from the firm's own advice process."

### 9.1 Seeds, fixtures and hosting

- **The script** runs with the schema applicator on the next start of `webapi` or `worker`. Every Tenant gets the starting settings. No reason is written. The first run of the job checks every Customer with advice or an assignment: on a host with records given more than 12 months ago, with fact finds or risk profiles changed since their advice, or with assignments whose advice was replaced, the list fills on that day.
- **`TestSeed` and the demo tenant.** No change.
- **The rich seed.** R49.
- **Functional fixtures.** No helper changes. A give, a withdrawal, a link and a removal in a test of another slice close nothing, because their Customer has no reason. A test of the job calls the service of R23 with a clock it sets.
- **Hosting.** No setting of a host, no AppHost resource, no secret. The `worker` gets one queue and one job. The simulator does not change.

---

## 10. Tests

Suggested layout; the tests are the executable form of §4. The feature partitions are `AdviceReviews`, `AdviceRecords`, `Portfolios`, `FactFinds` and `Tenants`.

| Project | Where | Assert |
| --- | --- | --- |
| Domain.UnitTests | `AdviceReviews/AdviceReviewScheduleTests` | R11, R14, R33: no day with no months; a day the month lacks (31 August plus 6 months; 29 February plus 12); the day before, the day and the day after; the last review from the given day, from a later decision and from an earlier one |
| Domain.UnitTests | `AdviceReviews/PortfolioComparisonTests` | R16, R17: the same names in another order and another case; a name added and one taken away; two empty lists; the same lines in another order; another weight; another Instrument; the key of a set is the same in any order and differs for another set |
| Domain.UnitTests | `AdviceReviews/AdviceReviewReasonTests`, `NoNewAdviceDecisionTests` | R5, R26 to R29: each kind with its detail, its key and what it is about; a person's reason without a note refused; each way of closing; closing twice refused; a decision with a closed reason, with a repeat, with 51 reasons refused; an empty decision with and without a record that is looked at |
| Domain.UnitTests | `Entities/TenantAdviceReviewSettingsTests` | R34: the starting values; each list of kinds; 0, 1, 120 and 121 months; `null` |
| Application.UnitTests | The validators of `RaiseAdviceReviewReason` and `DecideNoNewAdvice` | Each 400 of §8.2 at its field with its message; no message holds a text that was sent |
| Application.FunctionalTests | `AdviceReviews/AdviceReviewCheckTests` | R6, R7, R11 to R15, R22, R24, R25: each kind about a record raised by a check on demand, with its detail; nothing for a record in preparation, a replaced, a withdrawn and a declined one; a second check writes nothing; a reason that was closed is not raised again; a scheduled review at the edge of its day, with the clock of the test; a fact find written again, and one first written after advice that rests on none; a new assessment with another profile, with the same profile, and none left; a withdrawn assessment; a risk profile at the edge of its months, and none for a Customer with no record that is looked at; a kind taken off `kinds`; the row versions of the record and the fact find are as before; `checkedAt`; another Adviser → 404; the two-tenant fixture → 404 and nothing written |
| Application.FunctionalTests | `AdviceReviews/AdviceReviewAssignmentTests` | R16 to R19: suited profiles changed for a link that reads `Follows`, and nothing for `Differs`, `NoAdvice` and `NotInForce`; weights changed only while named; an assignment with no line only while named, and none for a note; a link that reads `NotInForce` after a replacement and after a withdrawal; a `Keep` compares the portfolio the account followed |
| Application.FunctionalTests | `AdviceReviews/AdviceReviewJobTests` | R23, R36: every Customer with advice or an assignment of two Tenants checked; a disabled Tenant and a Disabled Customer left out; a failure for one Customer does not stop the next; a second run on the same day writes nothing; fewer months make a record due at the next run, more close nothing; a name added raises at the next run |
| Application.FunctionalTests | `AdviceReviews/RaiseAdviceReviewReasonTests` | R1, R3, R20: an Adviser and a TenantAdmin raise one; two by hand are two reasons; a Customer with no advice takes one; a ComplianceOfficer, a SystemAdmin and a Customer → 403; no Bearer → 401 not 302; the two-tenant fixture → 404 |
| Application.FunctionalTests | `AdviceReviews/AdviceReviewClosingTests` | R26 to R28: a give that replaces closes the reasons about the earlier record and those about the Customer, and none about another record or an assignment; a give that replaces nothing closes those about the Customer only; a refused give closes nothing; a line with a recommendation and a line with a note each close the reasons of the assignment; a withdrawal, an unassign, the assign of another portfolio and the disabling of a portfolio close theirs as `Ended`, with the caller |
| Application.FunctionalTests | `AdviceReviews/NoNewAdviceDecisionTests` | R29 to R33: an Adviser closes one reason and several, of any kind; a ComplianceOfficer → 403; a reason of another Customer, a closed one and a repeat → 400; an empty list with and without a record that is looked at; the decision keeps the fact find version and the assessment; the version reads `kept`, the next write of the fact find starts a new one, and a write that read before answers 409; `lastReviewedOn` and `nextReviewOn` move for every record of the Customer; the same call twice → 400; the gate of the assign still counts from the given day |
| Application.FunctionalTests | `AdviceReviews/AdviceReviewReadsTests`, `GetAdviceReviewReasonsTests` | R37 to R40: the review read of a Customer with nothing; the records and their days; `riskProfile`; the reasons of a Customer with the filter; the decisions; the list of the firm, oldest first, with each filter, in the caller's Tenant, and for an Adviser only their Customers |
| Application.FunctionalTests | `AdviceReviews/AdviceReviewStopsNothingTests` | R9: for a Customer who is due, a portfolio is assigned with the gate on and off, a rebalance is confirmed, an order is placed and an advice record is given, as for another; the record reads in force and the link reads `Follows` |
| Application.FunctionalTests | `AdviceReviews/AdviceReviewPrivacyTests` | R41, R50, R51: the Customer's own reads of advice hold nothing of this spec for a Customer with open and closed reasons; every new route → 403 for a Customer; after each write that succeeds, one of each that fails and a run of the job, no captured log line holds a note; no outbox row was written; the due diligence file holds nothing of a reason |
| Application.FunctionalTests | `Tenants/TenantAdviceReviewSettingsTests` | R34, R42: create without the field; create and update with it; update without it; each wrong shape; a TenantAdmin reads it on the own firm's item |
| Application.FunctionalTests | `Bff/BffApiTests` (extended) | R43: a signed-in session is proxied to `GET /advice-review-reasons` |
| Application.FunctionalTests | `RichSeed/` (extended), `ShowcaseSeed/` (the full run only) | R49: the open reason of the check, the reason by hand with its decision, and nothing for the first Customer; the top-up run writes none |
| Infrastructure.IntegrationTests | All of it (the change touches `database/schema/`); `AppliedSchema/AdviceReviewSchemaTests`, `AppliedSchema/AdviceReviewJobTests` | The new tables, keys and CHECKs; the tenant composite keys; two reasons of one Customer, kind and key refused; a person's reason with a key refused; a closed row without who refused; the values the script gave the Tenants it met. The job registered once on the queue `advice` with its cron |
| Adviser Portal (vitest) | The shell, the Dashboard, `AdviceReviewsPage`, `AdviceReviewPage`, the tab Advice, the page of a record, the section Portfolio | R43 to R46: the item, its count and the eight calls; the line of the panel, for an Adviser two lines; the list with its filters; the Review page with each kind in words, the three actions and none for a ComplianceOfficer; the form of the decision with its statement, the empty case, a 400 and a 409; the line on the tab, on a record and under an advice link; the sentence of a kept version of the fact find |
| Application.FunctionalTests | `BackOffice/AdviceReviewSettingsFormTests`, `BackOffice/BackOfficeAdviceTests`, `BackOffice/BackOfficeApiTests` | R47: the group with its seven fields, its Save, the question for `AssignedWithoutAdvice`, a 400 and a 409 |

No Simulator.Tests: the simulator does not change. One Customer Portal test changes with the heading of R48. The new functional fixtures are `[Parallelizable]`. The pages of the Adviser Portal were looked at in a browser, in both themes and at 390 pixels, before the slice landed, with the calls answered from fixtures and not from the rich seed.

---

## 11. Locked in this spec

No new ADR. [ADR 0017](../adr/0017-background-worker.md) applies as written: the job runs on the `worker` and reads local tables. [ADR 0013](../adr/0013-roles-authorization-single-user-table.md) keeps its decision, and no permission is added.

| Item | Lock |
| --- | --- |
| A reason | Of a Customer; stored; about a record, an assignment, both or neither; raised once per fact; `Open` or `Closed`; never deleted |
| Kinds | `ScheduledReview`, `FactFindChanged`, `RiskProfileChanged`, `RiskProfileAge`, `AssessmentWithdrawn`, `SuitedProfilesChanged`, `PortfolioWeightsChanged`, `AssignedWithoutAdvice`, `AdviceNotInForce`, `RaisedByPerson` |
| The records that are looked at | Given, in force, and not declined, or declined and in the place of an earlier record |
| Due | A Customer with an open reason. Nothing stops, and nothing is started |
| The check | Daily on the `worker` for every Customer who is not Disabled and has advice or an assignment; on demand for one Customer. It closes nothing |
| Closing | `NewAdvice`, by the give of a record that replaces, and for the reasons about the Customer by any give; `AdviceLinked`, by a new line of the assignment; `Ended`, by a withdrawal or a removal; `Decision`, by a no-new-advice decision |
| No-new-advice decision | One holder of `advice.manage`, with a note; 0 to 50 reasons; it keeps the fact find version, which it marks as kept, and the assessment. It is not advice |
| The last review | The later of the given day of the record and the latest decision of the Customer |
| Settings | `adviceReview` on the Tenant (`reviewMonths`, `riskProfileMonths`, `kinds`); written by a SystemAdmin; start at 12, 36 and three names |
| Readers | Every holder of `advice.read` in scope, every kind. The Customer: nothing |
| Lists | `GET /advice-review-reasons`, with a count in the nav and a line of "Waiting for someone" |
| Job | `advice-review`, queue `advice`, 16:30 UTC |
| Script | `0102_advice_review.sql`, or the next free number |
| Permissions, problem codes, events, ports | None |

### What was read for this spec

Read on 2026-12-23, from the local copies in `laws/` (roadmap §11). The platform records; the firm decides what its own advice process needs (roadmap P1).

| What this spec does | What was read |
| --- | --- |
| A firm looks at given advice again, and the platform helps it see when (R5, R11) | The monitoring insights (S5), "Suitability of advice", recommendations: "Advisers also need to think about how suitability is maintained if they provide ongoing advice. Advisers should consider a client's current and possible future needs and circumstances to ensure the advice remains suitable throughout the lifecycle of a product." Its spotlight names as good practice advisers who "proactively reached out to their clients to assess if the product was still suitable for their current circumstances" |
| A recommendation to keep is advice, and a decision is not the place for it (R32) | The Act (S9), section 431C(1)(a): a person gives financial advice if the person "makes a recommendation or gives an opinion about acquiring or disposing of (or not acquiring or disposing of) a financial advice product". S5, "Understanding of regulated financial advice", among its findings: "A client review resulted in a recommendation to keep an existing financial advice product in place, which the adviser did not consider to be regulated financial advice"; and: advisers who do not know the difference "may not know when advice should be reviewed". The licensing guide for a discretionary service (S12), page 20: "Any review of the suitability of the DIMS for your investor's personal circumstances is NOT covered by your DIMS licence. This is financial advice and must meet the requirements in the FMC Act." |
| A review that ends in new advice says what it changes (R26; advice-records R16) | The record keeping sheet (S11), "Ongoing advice": "where financial advice is given that may result in a material change to the client's initial financial advice, we expect to see a record of the explanation given to the client about the impact or consequence of the change on the original advice, and evidence to demonstrate that the client has understood and agreed to the change." The advice record holds both since AD4 (`changeFromEarlier`, the decision with `understanding`) |
| Every review is a record, also one that changes nothing (R29, R31, R53) | S11, "When giving financial advice", item h: the firm keeps "details of any ongoing review of advice". The self-assessment tool (S4): "Details of any ongoing reviews of the advice." The licence guide (S13), page 25, lists "advice reviews" among the records that show how a firm met its obligations. S5, "Record keeping", good practice: a system "that captured all client interactions including advice reviews and key changes to client circumstances, to help demonstrate the ongoing suitability of advice given" |
| Changes of the Customer's circumstances are reasons (R12, R13) | The code of conduct (S1), standard 3, commentary: reasonable grounds for "the client's circumstances that are relevant to the financial advice, such as their financial situation, needs, goals, and risk tolerance". S5, as quoted above: "key changes to client circumstances" |
| The months for advice start at 12 (R11, R35) | S12, page 20, minimum standard 2: "You regularly recommend to your investors that they get updated financial advice or reconsider their investment objectives (as appropriate)"; for a service personalised for an individual investor "you should review the investor's circumstances and the portfolio allocations at least annually"; for a service to a class of investors "you should encourage your investor to get updated financial advice when their personal situation changes (or is likely to change) or every two to three years if there is no material change in their circumstances". Nothing read gives a number for advice outside a discretionary service |
| The months for a risk profile start at 36 (R14, R35) | Nothing read says how old a risk profile may be. The figure is the far end of "every two to three years" above, which is about updated advice and not about a questionnaire. S5 found advisers who "did not conduct risk tolerance assessments" at all |
| What the firm names, and how often, are settings (R34 to R36) | Nothing read prescribes a trigger or an interval for a review of advice. S13 asks a firm for its own documented advice process |
| A Customer knows that the service goes on (R41, "Still open") | S1, standard 4, commentary: the client understands "the nature of any ongoing and other services related to the financial advice", to decide among other things "whether and when to seek additional financial advice". What the firm tells a Customer about its reviews is in the nature and scope of the advice record, which the Customer reads; this slice shows a Customer nothing more |
| A reason holds only what advice needs (R50) | S1, standard 5, commentary: client information "should only be used, retained or disclosed" for the purpose of giving financial advice to the client, for a directly related purpose, as the law requires or permits, or as the client agreed. Roadmap P3 keeps the records of advice apart from the due diligence record for it |

Not read for this spec: the Act again beyond section 431C; Schedule 5 clause 16, on advice given as part of a discretionary service, which advice-records R8 rests on; the standard conditions (S3) themselves, of which condition 1 was read as S13 quotes it; the guidance on reasonable grounds (S10), which was searched for "ongoing" and "review" and holds neither; the rest of S12 and S13; the FMA's guidance on discretionary services, to which S12 points for "investor reviews, and the scope of incidental advice", which is not held (`laws/INDEX.md`, "Missing"). Not checked: whether a later version of any of these exists.

### Points confirmed

Each point states the recommendation, written into the rules above, and the alternative. All twenty-eight were confirmed as recommended on 2026-12-24, with the acceptance.

1. **The pages are in the slice** (§4.8, §9). Recommended, as AD3, AD8 and AD9 did: the item's "What" names the list, the count and the Dashboard line, and a reason that nobody sees is no use to an Adviser. Alternative: a server slice now and two portal specs after it, as AD7 and KY7 did; the roadmap then ends with three sets of pages owed.
2. **A list of its own, with the shape of the due diligence review reasons** (R5, R50; the item's first "Also decide"; roadmap P3). Recommended: its own tables, routes, job, queue and pages. An Adviser then has two lists with similar names, Review reasons and Advice reviews. Alternative: new kinds of the due diligence review reason, which would put advice inside a due diligence record and its file.
3. **A reason belongs to the Customer and says what it is about** (R5). Recommended: a record, an assignment, both or neither. Advice belongs to a Customer (roadmap Q3), and what closes a reason follows from what it is about (point 15). Alternative: every reason belongs to one advice record, which leaves no place for an assignment with no advice.
4. **Ten kinds** (R11 to R20; the item's "What"). Recommended: the five of the item, split where two facts differ (the fact find and the risk profile; the weights and the suited profiles), with a withdrawn assessment (advice-records R29), advice that is no longer in force (advice-assignments R27) and a person. Two are always raised, five are named by the firm, two follow a number, and one is a person's.
5. **The check looks at given records in force that the Customer did not decline** (R6). Recommended: declined advice has nothing that follows it, and a yearly reason for it would be closed by habit. A record with no decision is looked at. Alternative: every record in force. Changed on 2026-12-24: a declined record that replaces an earlier one is looked at ("Decided after the review of the advice items").
6. **The interval is per record, counted from its given day or the Customer's latest decision; 12 months to start; `null` for none** (R11, R33, R35; the item's third "Also decide"). Recommended. Two records with two scopes have two days; a decision is a look at all of the Customer's advice and moves both. Alternatives: one day per Customer, counted from the latest give of any record; a number per risk profile.
7. **A risk profile is due after 36 months, by a number of its own** (R14, R35; risk-profiles, "how long a profile is good for"). Recommended, with the source named as weak. It expires nothing: the assessment stays the risk profile of the Customer. Alternatives: `null` to start, so that nothing is raised until a firm sets a number; or one number for both.
8. **Any write of the fact find after the advice is a reason, once per new version** (R12). Recommended: the platform cannot tell a correction from a change, and a firm that finds it too much takes the name off. Alternative: only a change of chosen fields, such as a goal or `savingsPerYear`.
9. **The risk profile is compared by its name; a withdrawn assessment is a kind of its own, always raised** (R13, R15). Recommended: a new assessment that sets the same profile confirms the advice and raises nothing. Alternative: any new current assessment is a reason.
10. **What a portfolio suits is compared as two lists of names** (R16; portfolio-purpose point 12). Recommended: a comparison a person can foresee. Its cost: a firm that adds a profile to a portfolio raises a reason for Customers whose own profile is still named. Alternative: a reason only when `Portfolio.MatchFor` for the profile the record keeps gives another answer than the record keeps.
11. **A change of the weights is a kind that is off to start** (R17; the item of AD5, "what a change of weights by the firm means"). Recommended: any other line or weight counts, and a firm that wants it names it. In a firm that changes its models every quarter it would put every Customer on the list every quarter. Alternatives: on to start; or a reason only when the growth share moves by more than a number of points, which is a threshold nothing read gives.
12. **An assignment with no advice line is a kind that is off to start, and a note answers it** (R18; advice-assignments R27). Recommended: with it on, the first check would list every assignment from before AD5. A firm that turns on `assignmentNeedsAdvice` will want it, and the Back Office says what it does. Alternatives: on to start; or raised exactly while `assignmentNeedsAdvice` is on, with no name of its own.
13. **Advice that is no longer in force is always raised for the assignment that names it** (R19). Recommended: it is the open end of every review that ends in new advice, until a person links the account. Alternative: a name of the firm.
14. **A change of the disclosure and a change of the projection assumptions are no kinds** (§2; the "Finds" of AD7 and AD9 in the roadmap). Recommended. A new disclosure statement is owed to every Customer and is no reason to look at one Customer's advice; its list belongs to the pages of disclosure. New assumptions change no advice that was given, and the kept projection says which version it used. Alternative: either as a name of `kinds`, off to start.
15. **A give closes the reasons about the record it replaces, and the reasons about the Customer** (R26; advice-records R44). Recommended: "a new record that names the old one in `replaces` is how a review ends in new advice". The reasons about the Customer close with any give, as a due diligence submission answers what was open when it was submitted. Alternatives: a give closes every open reason of the Customer; or a give closes nothing, and a person names the reasons that new advice answers.
16. **A new advice line closes the reasons of its assignment, and what ends closes its own** (R27, R28). Recommended: the person acted on the very thing, and a reason about a withdrawn record or a removed assignment has nothing left to look at. Its cost: six handlers of two accepted slices call the closings. Alternative: the daily check closes what has lost its subject, which leaves such a reason on the list for up to a day.
17. **A no-new-advice decision is not an advice record, and the platform says where the line is** (R29, R32; the item's second "Also decide"). Recommended: the roadmap asks whether a review that changes nothing "may need to be an advice record of a small scope". When the person recommends to keep, it does, and AD4 has `Keep` for it. When the person told the Customer nothing new, there is no advice to record, and a decision is the record of the review. The platform cannot know which happened, so the form says it and a person chooses. Alternative: every review ends in an advice record, and there is no decision.
18. **One person decides, the Adviser too** (R30; roadmap Q5). Recommended: the duty is on the person who advises, and a TenantAdmin and a ComplianceOfficer read every decision. Alternatives: only a TenantAdmin decides; or a Tenant setting asks for a second person.
19. **A decision keeps the fact find version and the assessment, and marks the version as kept** (R31; roadmap P2). Recommended: the firm can show what it knew when it decided that no new advice was needed, and the next change of the fact find is a new fact. Its cost: a fact find gets a version for each decision that a change follows. Alternative: a decision keeps nothing, and a later write of the same version raises no second reason.
20. **A decision may name no reason, and every decision moves the last review of every record of the Customer** (R29, R33). Recommended: a yearly meeting before the day is a review too. Its cost: a decision that closes a small reason also moves the day. Alternatives: at least one reason; or only a decision that names a `ScheduledReview` moves the day.
21. **A daily job and a check of one Customer on demand, with no stored run; the check closes nothing** (R22 to R25). Recommended, as the due diligence review check. Alternative: a stored run with its counts.
22. **The settings are written by a SystemAdmin with the Tenant, and every Tenant that exists gets the starting values** (R34, R47; roadmap Q6). Recommended. On a host with history, reasons appear on the first day (§9.1). Alternatives: a TenantAdmin writes them; or the Tenants that exist start with no number and no name.
23. **Every holder of `advice.read` reads every kind, and a ComplianceOfficer writes nothing** (R1, R41). Recommended: nothing of a reason is kept from the Adviser of the Customer, and the role reads advice and does not write it (advice-records R3). Alternative: a ComplianceOfficer raises a reason by hand, as the firm's oversight.
24. **A Customer reads nothing of a review** (R41; roadmap P4). Recommended: a reason is a line of the firm's work, and the end of a review is either advice, which the Customer reads, or nothing new. Alternative: the Customer reads "your adviser last looked at your advice on …" from the decisions and the given days.
25. **No field on another item, and one list of the firm** (R40, R42). Recommended: the pages call the review read, and no accepted item changes. Alternative: `adviceReviewDue` on the Customer item with a filter of the Customers list, as due diligence has `reviewDue`.
26. **The seeds** (R49; roadmap P10). Recommended: two Customers of the rich seed, one with a reason of the check and one with a decision; no fixture changes. Alternative: the seed writes a record with a past given day straight in the database, to show a scheduled review.
27. **The names** (§5, §8). Recommended: "advice review reason", "due for advice review", "advice review check", "no-new-advice decision", "advice review settings"; the kinds of §4.3; `adviceReview`, `reviewMonths`, `riskProfileMonths`, `kinds`; the routes `…/advice-review`, `…/advice-review/reasons`, `…/advice-review/check`, `…/advice-review/decisions` and `/advice-review-reasons`; the portal pages `/advice-reviews` and `/customers/:id/advice/review`; the job `advice-review`; the file `advice-review.md`. "Review reason" alone stays the word of a due diligence record.
28. **No permission, no problem code and no event; a queue of its own** (R1, R23, R52). Recommended: `advice.read` and `advice.manage` cover it, and the queue `advice` keeps the job apart from the queue `due-diligence` (roadmap P3). Alternative: the job on the queue `due-diligence`.

Five glossary terms are new, in [glossary.md](../glossary.md): **Advice review reason**, **Due for advice review**, **Advice review check**, **No-new-advice decision** and **Advice review settings (of a Tenant)**.

### Found at acceptance

- **The rich seed has two Customers with advice in force, not three, and no assignment that names a replaced record.** The step of rich-demo-seed R40 writes for the first three Customers of the Custodial accounts: the first has one record, withdrawn; the second a record given with a departure and one in preparation; the third a record and the review that replaces it, with the account linked to the new recommendation. R49 said "three of the Customers that have a given record in force" and a check that raises `AdviceNotInForce`. It now names the second and the third Customer and what each gets, and says that nothing raises `AdviceNotInForce`. The seed gives its records up to twelve days before its run, not on the day.
- **The pages say why a version of a fact find is kept, and a decision is a second cause.** The Adviser Portal says "Advice rests on this version" and "kept … because advice rests on it" (adviser-portal-advice-records AR2), and the Customer Portal heads the page of a version "What you had told us when the advice was given". With R31 a version may be kept by a decision. R31, R45 and R48 now give the new words, and the Customer Portal has one heading that changes, where the spec said "no change".
- **The open reasons of an assignment for a ComplianceOfficer are on the block Portfolio and advice**, which [adviser-portal-advice-records.md](../adviser-portal/adviser-portal-advice-records.md) owns, and not in adviser-portal-compliance-officer-accounts. §13 follows.
- **Checked and found as written:** the give marks the fact find as changed whether or not its version was kept before (`GiveAdviceRecord`), so a decision that does the same answers a late write of the fact find with 409 as R31 says; a version that is kept already keeps its first time; the kept portfolio of a recommendation holds the id and the weight of each line and the names of the suited profiles (`AdvicePortfolioDto`), so R16 and R17 compare without a new column; the list of the firm's advice records answers an empty list for a `customerId` outside the caller's scope, as R40 does; the shell has seven counts today, and an Adviser one; no write but an unassign, the assign of another portfolio and the disabling of a portfolio removes an assignment, and an account is closed only with none.

### Found while writing

- **The roadmap's worked example, day 372.** "Talks to the Customer. Nothing changed. Records that no new advice is needed." That is a decision only when the Adviser recommended nothing. An Adviser who says "stay in the portfolio" gives advice (R32), and the day then ends with an advice record that says `Keep`.
- **The guide has two numbers, and a model portfolio looks like the second.** A portfolio that many accounts follow is nearer to a service "for a class of investors", for which the guide says two to three years, than to one made for a single investor. The starting 12 is the roadmap's and the more careful of the two; a firm may set 24 or 36.
- **Two numbers of months about advice.** `adviceMonths` says how old advice may be when a portfolio is assigned under the gate (advice-assignments R12). `reviewMonths` says when advice is looked at again. A decision moves the second and not the first (R9), so a firm with the gate on that reviews without new advice finds an old record refused at the next assign.
- **After new advice the account comes up once more.** A give that replaces a record leaves every assignment that named the earlier one at `NotInForce`. A person who links the account on the same day sees no reason; otherwise the evening's check writes `AdviceNotInForce`. The dialog "Give" could say so; this spec leaves the words of that dialog as they are, but for the sentence of R46.
- **A record whose replacement is withdrawn is in force again** (advice-records R34), with its reasons closed by `NewAdvice`. The reasons that the withdrawn record had closed do not count (R7), so the next check raises again what still holds: a review day that has passed, a changed fact find, a changed risk profile. A reason that a person had raised is not raised again.
- **A record that is declined after a reason was raised** keeps the reason open, and the check no longer looks at it unless it replaces an earlier record (R6). A person closes the reason.
- **A risk profile is due once per assessment.** A person who closes `RiskProfileAge` with a decision is not asked again for that assessment. A firm that wants a yearly prompt asks the questionnaire again.
- **Weights that change and change back.** The key of R17 is the set of lines of today. Lines that return to a set that was once raised and closed raise nothing.
- **`Differs` is nobody's reason.** An assignment that names a recommendation of another portfolio stays as the account page shows it. After advice that says `Change`, a person who links before assigning the new portfolio reads `Differs` until they assign.
- **An Adviser's list follows the Customer.** A reason about advice that another Adviser gave is on the list of the Adviser the Customer is assigned to today (R40), as the advice records are (advice-records R39).
- **A decision can meet a write of the fact find.** Both move the row version of the fact find, so one of two requests at the same moment answers 409.
- **advice-records R44 said that AD10 compares `givenOn` with the firm's interval.** It does, and also the day of the latest decision.
- **The FMA's guidance on discretionary services is not held.** The licensing guide points to it for investor reviews and for the scope of incidental advice. It is on the list of what is missing in `laws/INDEX.md`.

### Decided after the review of the advice items

The code and the docs of AD1 to AD10 were reviewed on 2026-12-24, after the landing. Five orders of events that no rule named were found, and in each the Customer or an account fell out of the review with nobody told, or a person was asked twice about one thing. Decided on the same day:

- **A Customer who declines a replacement stays in the review** (R6). The declined record is looked at, since the earlier one is replaced. The alternative was to look at the earlier record again: it can no longer be named in `replaces`, its reasons were closed by the give of the later one, and the fact find it rests on is older than what the person had in front of them at that give. The cost: a Customer who declined every record of a chain is looked at once per interval with nothing that follows the advice.
- **What a decision kept is what the check compares with** (R12, R13, R31). Before, a yearly meeting that updated the fact find and ended in "no new advice" raised a reason about that same update in the evening.
- **A decision does not close an `AdviceNotInForce` that still holds** (R29), as a no-update decision does not close a screening match that stands (due-diligence-review R27). An account that such a decision closed before this change is raised again at the next check (R7).
- **One open `ScheduledReview` for a record** (R11). A change of `reviewMonths` had raised a second one for every record that was due.
- **A withdrawn record gives back what it had closed** (R7). No script was needed: the key of the new reason names the closed one, and the unique index stays as it is.

### Found while building

- **The key of R16 and R17 is a hash.** Ten names of 100 characters do not fit a key of 200, so the last part of the key is the SHA-256 of the sorted names in one case, or of the sorted Instruments with their weights.
- **`AdviceNotInForce` keeps its record as information only.** It is about the assignment. A give and a withdrawal that close the reasons about a record leave it open, and so does the count that the dialog "Give" shows.
- **`Ended` does not say what ended.** For a reason about a record and an assignment the read cannot tell a withdrawal from a removal, so the page says "Closed when the advice was withdrawn or the portfolio was taken off the account".
- **The account of a reason opens where the reader finds the reasons**: Settings, and Holdings for a ComplianceOfficer, who has no tab Settings.
- **The sentence that says how to close a reason is shown only while one is open**, and only to a person who may write.
- **The Back Office is tested with NUnit** under `tests/Application.FunctionalTests/BackOffice/`. §10 named vitest until the landing.
- **Each FK column of the two tables has an index**, also the ones §6 did not name.

Still open, not this slice:

- What a Customer reads of a review (point 24), and a notice to anyone
- A reason for a changed disclosure, with the pages of disclosure, and for new projection assumptions (point 14)
- A ComplianceOfficer who raises a reason (point 23)
- A second person for a decision, and a setting for it (point 18)
- A word and a number for "overdue", and a report of the reviews of a year
- `adviceReviewDue` on the Customer item with a filter (point 25)
- A reason by chosen fields of the fact find (point 8), and by the growth share (point 11)
- Advice review settings written by a TenantAdmin (point 22)
- A time zone of a Tenant

---

## 12. Where the code and its tests are

| Part | Code | Tests |
| --- | --- | --- |
| The script (§6) | `database/schema/0102_advice_review.sql`; `src/Infrastructure/Data/Configurations/AdviceReviewConfiguration.cs`, `TenantConfiguration.cs` | integration `AppliedSchema/AdviceReviewSchemaTests.cs`, `AppliedSchema/TenantCompositeKeysSchemaTests.cs` |
| The advice review settings (R34 to R36, R42) | `src/Domain/AdviceReviews/AdviceReviewSettings.cs`; `src/Application/Tenants/AdviceReviewRule.cs` | unit `Entities/TenantAdviceReviewSettingsTests.cs`; functional `Tenants/TenantAdviceReviewSettingsTests.cs` |
| A reason, and one that a person raises (R5, R7, R20) | `src/Domain/Entities/AdviceReviewReason.cs`; `src/Application/AdviceReviews/RaiseAdviceReviewReason.cs` | unit `AdviceReviews/AdviceReviewReasonTests.cs`, `AdviceReviews/AdviceReviewValidatorTests.cs`; functional `AdviceReviews/RaiseAdviceReviewReasonTests.cs` |
| The reads (R8, R37 to R40) | `src/Application/AdviceReviews/GetAdviceReview.cs`, `GetCustomerAdviceReviewReasons.cs`, `GetNoNewAdviceDecisions.cs`, `GetAdviceReviewReasons.cs`, `AdviceReviewReader.cs`, `AdviceReviewReasonView.cs`; `src/Web/Endpoints/AdviceReviews.cs`, `AdviceReviewReasons.cs` | functional `AdviceReviews/AdviceReviewReadsTests.cs`, `AdviceReviews/GetAdviceReviewReasonsTests.cs` |
| The check and its nine kinds (R6, R11 to R19, R22, R24, R25) | `src/Domain/AdviceReviews/AdviceReviewSchedule.cs`, `PortfolioComparison.cs`; `src/Application/AdviceReviews/AdviceReviewChecks.cs`, `CheckAdviceReview.cs` | unit `AdviceReviews/AdviceReviewScheduleTests.cs`, `AdviceReviews/PortfolioComparisonTests.cs`; functional `AdviceReviews/AdviceReviewCheckTests.cs`, `AdviceReviews/AdviceReviewAssignmentTests.cs` |
| The job (R23) | `src/Application/AdviceReviews/RunAdviceReviewChecks.cs`; `src/Infrastructure/AdviceReviews/AdviceReviewJob.cs`; `src/Worker/Program.cs` | functional `AdviceReviews/AdviceReviewJobTests.cs`; integration `AppliedSchema/AdviceReviewJobTests.cs` |
| New advice, a new line and what ends (R26 to R28) | `src/Application/AdviceReviews/AdviceReviewClosings.cs`, called from `src/Application/AdviceRecords/` and `src/Application/Portfolios/Commands/` | functional `AdviceReviews/AdviceReviewClosingTests.cs` |
| The no-new-advice decision (R29 to R33) | `src/Domain/Entities/NoNewAdviceDecision.cs`; `src/Application/AdviceReviews/DecideNoNewAdvice.cs` | unit `AdviceReviews/NoNewAdviceDecisionTests.cs`; functional `AdviceReviews/NoNewAdviceDecisionTests.cs` |
| Nothing is stopped, nothing is told (R9, R41, R50, R51) | — | functional `AdviceReviews/AdviceReviewStopsNothingTests.cs`, `AdviceReviews/AdviceReviewPrivacyTests.cs` |
| The Adviser Portal (R43 to R46) | `src/AdviserPortal/src/features/adviceReview/`; `src/BffAdviserPortal/ApiProxy.cs` | vitest `features/adviceReview/`, `layouts/ShellLayout.test.tsx`, `features/dashboard/DashboardPage.test.tsx`; functional `Bff/BffApiTests.cs` |
| The Back Office (R47) | `src/BackOffice/Components/Pages/TenantAdvice.razor`, `AdviceReviewSettingsForm.cs` | functional `BackOffice/AdviceReviewSettingsFormTests.cs`, `BackOffice/BackOfficeAdviceTests.cs`, `BackOffice/BackOfficeApiTests.cs` |
| The Customer Portal (R48) | `src/CustomerPortal/src/features/advice/FactFindVersionPage.tsx` | vitest `features/advice/FactFindVersionPage.test.tsx` |
| The rich seed (R49) | `src/Infrastructure/Data/RichSeeding/RichSeedAdviceRecords.cs` | functional `RichSeed/RichSeedWholeRunTests.cs`, with `RichSeed/RichSeedAdviceRecordChecks.cs` |

---

## 13. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-12-24). The parts marked "with the code" changed when it landed, on the same day.

| Doc | Change |
| --- | --- |
| [advice-roadmap.md](../roadmaps/advice-roadmap.md) | §9 row 10 and AD10: its spec and what it decides. §5.1: day 372, in the words of R32. §8: Q5 names R30. §10: the documents the item touches. §11: what was read again of S1, S4, S5, S9, S11, S12 and S13. With the code: §1.1, §1.4 and the first paragraph, every item of the order is built |
| [advice-records.md](advice-records.md) | R25, R35: a give and a withdrawal close advice review reasons. R28: a no-new-advice decision keeps a version too. R29: a withdrawn assessment raises a reason. R44: what AD10 is. R47: a job reads advice records. §2 "Out": the review has its spec. History row |
| [advice-assignments.md](advice-assignments.md) | R9, R16: a new line and a removal close advice review reasons. R11: what a change of the weights and of the purpose raises. R25: a job reads the links. R27: what AD10 does with the status. §2 "Out". History row |
| [fact-finds.md](fact-finds.md) | R5: a version that a no-new-advice decision looked at is kept too. "Still open". History row |
| [risk-profiles.md](risk-profiles.md) | R20, R26: an old assessment and a withdrawn one may raise an advice review reason; nothing expires. "Still open": how long a profile is good for has its spec. History row |
| [portfolio-purpose.md](portfolio-purpose.md) | R14, R29: a change of the suited profiles may raise an advice review reason for the accounts that follow the portfolio on advice. "Still open". History row |
| [portfolios.md](portfolios.md), [rebalances.md](rebalances.md) | One sentence each: a change of the target lines may raise an advice review reason while the firm names it, and no proposal and no rebalance changes. History rows |
| [goal-projections.md](goal-projections.md), [advice-disclosure.md](advice-disclosure.md) | R44 of the first and R43 of the second: a change of the assumptions and of the disclosure is no advice review reason (point 14). No rule changes. History rows |
| [due-diligence-review.md](due-diligence-review.md) | None. Its reasons are another list (R50) |
| [tenants.md](tenants.md) | A new rule, R37, for `adviceReview`, and a sentence in §8. History row |
| [customers.md](customers.md) | "What belongs to a Customer besides the person": the advice review reasons and the no-new-advice decisions. No field on the item |
| [compliance-role.md](compliance-role.md) | R12: the role reads the reasons and the decisions, with `advice.read`, and writes none. R23: the two pages of the portal for the role. No permission changes. History row |
| [architecture.md](../architecture.md) | §10: the queue `advice` and its job. Change log |
| [api-design.md](../api-design.md) | §3.1: what `advice.read` and `advice.manage` cover. §6: the Customers row and the new resource. §7.3: `adviceReview` on the Tenant. §7.4: the routes, the items, the cases. Change log. No permission and no code |
| [domain-model.md](../domain-model.md) | A new section, §8.48, for the advice review reason, the no-new-advice decision and the settings of a Tenant. §4.1: the settings. Change log |
| [database-design.md](../database-design.md) | §9: the script. A new section, §11.45, for the tables and columns. Change log |
| [glossary.md](../glossary.md) | The five terms: accepted. "Review reason", "Due for review", "No-update decision", "Review check": each names its advice counterpart under "not". "Advice record", "Advice link", "Advice settings", "Version (of a fact find)", "Risk profile assessment": one clause each |
| [known-issues/request-log-prints-record-requests.md](../known-issues/request-log-prints-record-requests.md) | "Why it matters now": the commands of this slice |
| [bff-adviser-portal.md](bff-adviser-portal.md), [bff-customer-portal.md](bff-customer-portal.md) | The first: the allow-list gains `/advice-review-reasons`, and the route table the new routes under `/users`. The second: the routes under `/users`, for which `webapi` answers 403. No allow-list change there |
| [adviser-portal-advice.md](../adviser-portal/adviser-portal-advice.md) | The tab Advice: the line above the sections (R45). Routes: the Review page. History row |
| [adviser-portal-advice-records.md](../adviser-portal/adviser-portal-advice-records.md) | A new section, "The review of advice": the Review page, the list `/advice-reviews`, the line "Review" on the page of a record, the sentence in the form and in "Give", the reasons under an advice link and in the block Portfolio and advice (R44 to R46), with the words of §9 by reference. Routes, calls, acceptance rows AR32 to AR40. The sentence of a kept version (AR2). "Out": the review reasons have their pages. History row |
| [adviser-portal-nav-groups.md](../adviser-portal/adviser-portal-nav-groups.md) | Groups: the item Advice reviews with its count; the numbers of items of each role. Counts, NG1, NG2, NG7: eight calls, and an Adviser has two. History row |
| [adviser-portal-dashboard-work-first.md](../adviser-portal/adviser-portal-dashboard-work-first.md) | "Waiting for someone": a line Advice reviews, fifth, and eight counts; an Adviser has two lines. WF6, WF7, WF8, WF15. History row |
| [adviser-portal-due-diligence-review.md](../adviser-portal/adviser-portal-due-diligence-review.md) | "The nav and Waiting for someone": an Adviser's panel has a second line since this spec. No rule changes |
| [back-office-advice.md](../backoffice/back-office-advice.md) | The group "Review of advice" (R47), with its words and acceptance rows. History row |
| [customer-portal-advice.md](../customer-portal/customer-portal-advice.md) | The heading of the page of a version of the fact find (R48), and C119. No read of the Customer changes (R41). History row |
| [rich-demo-seed.md](rich-demo-seed.md), [rich-seed-outside-development.md](rich-seed-outside-development.md) | With the code. rich-demo-seed: a rule for the three states and the check, R4 for the top-up run, §9 for the coverage. The other: one line |
| [demo-tenant-seed.md](demo-tenant-seed.md), [smoke-test.md](../smoke-test.md), [simulator.md](simulator.md), [reports.md](reports.md), [advice-document.md](advice-document.md) | None |
| [adr/0013-roles-authorization-single-user-table.md](../adr/0013-roles-authorization-single-user-table.md), [adr/0017-background-worker.md](../adr/0017-background-worker.md) | None: no permission is added, and the queue is in architecture |
| [function-plan.md](../function-plan.md), [future-plans.md](../future-plans.md) | function-plan §7, the row "Advice documents / SoA", and future-plans §14: the spec is accepted and not built. With the code: function-plan §3 and §7, what is built |
| [features/README.md](README.md), [README.md](../README.md), [index.md](../index.md) | Status: AD10 accepted. "Current work" of the README names this spec as open |

---

## 14. History

What changed in this file after it was accepted. The text of each change is in git (`git log -p -- docs/features/advice-review.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-12-24 | — | Accepted. The twenty-eight points of §11 confirmed as recommended; the docs of §13 changed. R31, R45, R48, R49, §10 and §13 changed by the check against the code and the pages: "Found at acceptance" added to §11 |
| 2026-12-24 | — | Landed. §12 says where the code and its tests are, in the place of the suggested commits. §10: the Back Office is tested with NUnit. "Found while building" added to §11. No rule changed |
| 2026-12-24 | Review of the advice items | R6, R7, R11, R12, R13, R29, R31, R36, R45, §5, §7, §8.2, §9: five orders of events that no rule named. "Decided after the review of the advice items" added to §11 |
