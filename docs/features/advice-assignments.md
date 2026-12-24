---
title: "Assignments that follow advice"
status: accepted
language: en
owner: ""
created: 2026-12-23
last_updated: 2026-12-24
related:
  - ../roadmaps/advice-roadmap.md
  - ../roadmaps/custodial-roadmap.md
  - ../roadmaps/performance-roadmap.md
  - ../function-plan.md
  - ../future-plans.md
  - advice-records.md
  - advice-disclosure.md
  - advice-review.md
  - portfolios.md
  - rebalances.md
  - orders.md
  - tenants.md
  - accounts.md
  - custody-modes.md
  - account-closure.md
  - customers.md
  - compliance-role.md
  - portfolio-purpose.md
  - risk-profiles.md
  - fact-finds.md
  - due-diligence-decision.md
  - bff-adviser-portal.md
  - bff-customer-portal.md
  - ../adviser-portal/adviser-portal-portfolios.md
  - ../backoffice/back-office.md
  - ../customer-portal/customer-portal.md
  - ../adr/0013-roles-authorization-single-user-table.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../glossary.md
---

# Assignments that follow advice

Item **AD5** of [advice-roadmap.md](../roadmaps/advice-roadmap.md), step 5 of its §9: "an assignment that follows advice". It writes the roadmap's **Q8** and **Q19** as rules, and answers the points of the item's "Also decide". It builds on [advice-records.md](advice-records.md) (AD4; accepted and landed 2026-12-23), which gives it a recommendation with an id.

Today an Adviser assigns a model portfolio to a Custodial account with one field, the portfolio ([portfolios.md](portfolios.md)). The assignment keeps who assigned and when. It keeps no reason and names no advice. When it is removed, nothing keeps the day or the person, and no read gives the assignments an account had before.

This slice adds four things.

- The **advice link** of an assignment: the recommendation of an advice record that the assignment follows, or a note that says why it follows none. A person names it when they assign, or later on a route of its own. The platform works out a status from it: `Follows`, `Differs`, `NotInForce` or `NoAdvice`.
- A **setting** of the Tenant, off to start. While it is on, a portfolio is assigned only on advice: the assignment must name a recommendation for that account and that portfolio, of a record that is in force, that was given within so many months, and that the Customer accepted. This is the one place where the advice roadmap stops something.
- The **removal** of an assignment keeps its day, its person and its kind, and a read gives the **history** of the assignments of an account.
- An **order** on an account that follows no portfolio may name an advice record.

The Customer's Adviser or a TenantAdmin names the advice. A ComplianceOfficer reads the history. A SystemAdmin writes the setting with the firm.

It changes no rebalance, no weight change and no assignment that exists. It has no page: the assign dialog and the Back Office setting are AD6. It raises no review reason (AD10).

New: the table `AssignmentAdviceLinks`, three columns on `AccountPortfolioAssignments`, one on `Orders` and two on `Tenants` (one script); two routes (§8); fields on the assign route, on the read of an account's portfolio, on the order item and on the tenant item; one problem code, `advice_required`; two glossary terms. No permission, domain event, outbox event, port, job or AppHost resource. No change to a portal, a BFF allow-list, a report, a seed or the simulator.

**Status is `accepted` (2026-12-23), landed 2026-12-23.** It is a build contract. Where the code and its tests are: §12. The twenty points of §11 were confirmed as recommended on 2026-12-23. The docs listed in §13 were changed with the acceptance, and the parts marked "with the code" when it landed. What building it found is in §11, "Found while building". It names the recommendations, the permissions and the tables of [advice-records.md](advice-records.md).

Nothing in this spec claims that an assignment which follows advice is suitable, that a firm which turns the setting on meets the Financial Markets Conduct Act 2013 or the code of conduct, or that an assignment with no advice breaks a rule (roadmap P1, P6). A status says what a person of the firm named.

---

## 1. Summary

| | Today | After this slice |
| --- | --- | --- |
| Why a portfolio was assigned | Not held | The **advice link** of the assignment: a recommendation of an advice record, or a note (R4, R5) |
| When it is named | — | At the assign, or later for the Active assignment, on a route of its own. Each naming is a line that is added (R8, R9) |
| An assignment from before this slice | — | Stays as it is, with no link. A person may link it later (R9, R17) |
| What the platform says of a link | — | Its **status**: `Follows`, `Differs`, `NotInForce` or `NoAdvice`, worked out at each read (R10) |
| An assignment with no advice | Every assignment | Is taken and reads `NoAdvice`, while the Tenant's setting is off (R2, R10) |
| A firm that assigns only on advice | — | Turns the setting on. An assign then needs a recommendation for the account and the portfolio, in force, given within `adviceMonths`, with a decision that accepts it; else 400 `advice_required` (R12 to R14) |
| The assignments that exist when the setting is turned on | — | Stay. They are rebalanced as before (R15) |
| A removed assignment | `Removed`, with no day and no person | Keeps `removedAt`, who removed it and how: `Unassigned`, `Replaced` or `PortfolioDisabled` (R16) |
| The assignments an account had | No read | `GET /accounts/{id}/portfolio/assignments`, with the advice link of each (R19) |
| An order on an account with no portfolio | A memo | May also name an advice record of the Customer. No mark and no stop (R21) |
| A change of the weights or the purpose of a portfolio | Proposes rebalances | Unchanged. It changes no advice link (R11) |
| Who names advice | — | A holder of `advice.manage`: the Adviser of the Customer, or a TenantAdmin (R1) |

The rule that distinguishes this slice: a person names the advice, the platform says whether the two agree, and the firm chooses whether a disagreement stops the assignment. The platform links nothing by itself, and with the setting off it refuses nothing that it takes today.

### 1.1 Worked example

The Customer of [advice-records.md](advice-records.md) §1.1: Riley Chen, of Adviser A. Riley's advice record "Investing your savings for retirement" was given on 2026-12-29. It has one recommendation, for a new account: `Assign` the portfolio "Growth 80/20". Riley accepted it on 2026-12-31. The firm's setting is off, as it starts.

On 2027-01-05 Adviser A opens a Custodial account for Riley and assigns the portfolio, `POST /accounts/{id}/portfolio`:

```json
{
  "portfolioId": "<the id of Growth 80/20>",
  "recommendationId": "b7e1c9a4-3d52-4f06-9a8b-1c2d3e4f5a60"
}
```

→ 200 `{ "status": "NoChange", "rebalanceId": "…" }`, as an assign answers today: the account holds no cash yet. `GET /accounts/{id}/portfolio` now also returns

```json
"advice": {
  "status": "Follows",
  "recommendation": {
    "id": "b7e1c9a4-3d52-4f06-9a8b-1c2d3e4f5a60",
    "action": "Assign",
    "portfolio": { "id": "<the id of Growth 80/20>", "name": "Growth 80/20" }
  },
  "adviceRecord": {
    "id": "0d3b7a51-9c2e-4f80-8a16-5e4d2c7b9f03",
    "title": "Investing your savings for retirement",
    "givenOn": "2026-12-29",
    "status": "Given",
    "replaced": false,
    "decision": "Accepted"
  },
  "note": null,
  "linkedBy": { "id": "<user publicId>", "name": "Alex Adviser" },
  "linkedAt": "2027-01-05T01:30:00Z"
}
```

| Who asks | Request | Answer |
| --- | --- | --- |
| Adviser A, for another Customer | An assign with `portfolioId` alone, as the portal sends it today | 200. The read says `"status": "NoAdvice"` |
| Adviser A | An assign with `"adviceNote": "The customer chose this portfolio and asked for no advice."` | 200. `NoAdvice`, with the note |
| Adviser A | An assign of "Balanced model" that names Riley's recommendation of "Growth 80/20" | 200. `Differs`: the advice named another portfolio (R10) |
| Adviser A | An assign that names a recommendation of another Customer, of a record in preparation, of a withdrawn or a replaced record, or of another account | 400 `errors.RecommendationId`. Nothing is written (R6) |
| A SystemAdmin | An assign with a `recommendationId` | 403. Naming advice takes `advice.manage` (R1) |
| Adviser A, for an account that was assigned in 2025 | `POST /accounts/{id}/portfolio/advice` with a recommendation of a record given since | 204. The assignment of 2025 has an advice link, and nothing is traded (R9) |
| A SystemAdmin | `PUT /tenants/{id}` with `"advice": { "assignmentNeedsAdvice": true, "adviceMonths": 12 }` | 204. Every assignment that exists stays, and is rebalanced as before (R15) |
| Adviser A, with the setting on | An assign with `portfolioId` alone | 400 `advice_required`. Nothing is written (R13, R14) |
| Adviser A, with the setting on | An assign that names a recommendation of another portfolio; of a record given 14 months ago; of a record with no decision, or a declined one | 400 `advice_required`, each with a detail that says which (R13) |
| Adviser A, with the setting on | The assign of the example | 200 |
| Adviser A, a year later, after a review | New advice replaces the record of 2026 and recommends `Keep`. A sends `POST …/portfolio/advice` with that recommendation | 204. Until then the read said `NotInForce`; now it says `Follows` again (R9, R10) |
| Adviser A | `DELETE /accounts/{id}/portfolio` | 204, as today. The assignment reads `removed: { at, by, kind: "Unassigned" }` (R16) |
| A ComplianceOfficer | `GET /accounts/{id}/portfolio/assignments` | 200: every assignment the account had, with its advice link. An assign → 403, as today |
| Riley, in the Customer Portal's session | `GET /accounts/{id}/portfolio` | 200, with a short `advice`: the name of the portfolio and the advice record it follows, and nothing else. For an account whose link does not read `Follows`, `advice` is `null` (R20) |
| Adviser A, on an account that follows no portfolio | `POST /orders` with `"adviceRecordId"` of a given record of the Customer | 201. The order item names the record. An order with none is placed as today (R21) |
| Anyone | A rebalance, a weight change, a change of the purpose | As today. No link changes (R11) |

What the example shows:

- **Naming is one field.** The recommendation holds the account, the action and the portfolio, so the platform can compare without asking more.
- **Off, it marks. On, it stops one route.** The setting changes what an assign needs and nothing else.
- **A link can come later.** An old assignment, and an assignment that new advice says to keep, are linked without a new assign.

---

## 2. Scope

**In**

- Domain: the advice link of an `AccountPortfolioAssignment` and its status; the removal with its day, person and kind; the advice settings of a `Tenant` and the gate that reads them; the advice record of an `Order`.
- Application: `AssignPortfolio`, `UnassignPortfolio`, `DisablePortfolio`, `GetAccountPortfolio`, `PlaceOrder` and the tenant write, changed; one new command and one new query, under `src/Application/Portfolios/`.
- Database: one script.
- HTTP: `POST /accounts/{id}/portfolio/advice` and `GET /accounts/{id}/portfolio/assignments`; fields on four routes that exist.
- Tests: §10, with the cross-tenant 404 and the 404 of another Adviser's account.

**Out**

- The assign dialog of the Adviser Portal with a choice of a recommendation, the history on the account page, the advice of an order on its form, and the Back Office form of the setting (AD6; landed 2026-12-23).
- A review reason for an assignment with no advice, with advice that is not in force any more, or whose portfolio changed since the advice (AD10). This slice gives the status that AD10 reads. It has its spec: [advice-review.md](advice-review.md) (accepted and landed 2026-12-24).
- A list of the firm's assignments by the status of their advice link, and a count of them. AD10 gives the list of what is due. That list is `GET /advice-review-reasons` ([advice-review.md](advice-review.md) R40; accepted and landed 2026-12-24).
- A link on an unassign to a recommendation that says `Remove` (point 13).
- A gate on a rebalance, on a weight change, on the confirmation of a rebalance or on an order (R15). The setting is about the assign.
- A consent of the Customer before a rebalance, and an assignment that is not discretionary (AD13).
- The investment authority of a discretionary service as a record (AD12). Assigning a portfolio is still the mandate (rebalances §11, point 3).
- Whether an order was the Customer's own instruction (R23).
- A recommendation of an order, of an Instrument or of an amount. An advice record recommends portfolios, and other advice is words (advice-records R14).
- A second person who approves an assignment that differs from its advice.
- A back-fill of the day and the person of the assignments that were removed before this slice (R17).
- The return of a model portfolio from the history of its assignments (future-plans §16). This slice stores the history that it waits for.
- For a Customer, anything of an advice link but the advice record that the portfolio of an own account follows (R20): no status, no note, no history, and no word when an assignment differs from advice or follows none.

---

## 3. Stories

1. As an Adviser I assign the portfolio I recommended and name my recommendation, so that the account shows the advice it follows.
2. As an Adviser I assign a portfolio that the Customer chose without my advice, and I write that down.
3. As an Adviser I link an account that was assigned years ago to the advice I have given since, without trading anything.
4. As an Adviser, after a review that says "keep", I link the account to the new advice.
5. As a person of the firm I see on an account whether its portfolio follows advice, differs from it, rests on advice that is no longer in force, or follows none.
6. As a firm that wants no portfolio assigned without advice, I have the setting turned on, and from then an assign without advice the Customer accepted is refused.
7. As that firm I know that the accounts which were assigned before keep their portfolio and their rebalances.
8. As a person of the firm I read which portfolios an account followed, from when to when, who assigned each and who removed it.
9. As a ComplianceOfficer I read that history for any account of my firm, and I change nothing.
10. As an Adviser I place an order for a Customer who follows no portfolio and name the advice it comes from.
11. As a Customer I read on my account which advice its portfolio follows, when it follows one, and nothing of mine stops.
12. As the author of the next items I find a status for a review reason (AD10) and the fields for a dialog (AD6).

---

## 4. Rules

### 4.1 Access and common rules

| ID | Rule |
| --- | --- |
| R1 | **Access.** No new permission. `POST /accounts/{id}/portfolio` and `DELETE /accounts/{id}/portfolio` keep their policy and their scope (portfolios R1, R3, R16): `transactions.create` and an account the caller manages. Naming advice takes `advice.manage` as well (advice-records R2): a caller who does not hold it and sends `recommendationId` or `adviceNote` on an assign → 403. `POST /accounts/{id}/portfolio/advice` takes `advice.manage`. `GET /accounts/{id}/portfolio/assignments` takes `portfolios.read` or `advice.read`. `GET /accounts/{id}/portfolio` keeps `portfolios.read` or `accounts.read`. `POST /orders` keeps `orders.place`; both roles that hold it hold `advice.manage`. The setting is written with `tenants.manage` on the tenant routes. Every account route has the scope of `GET /accounts/{id}`: a TenantAdmin and a ComplianceOfficer the accounts of the Tenant, an Adviser the accounts of the Customers assigned to them. Missing or dead Bearer → 401, never 302. A Customer → 403 on the two new routes and on every write. A ComplianceOfficer → 403 on every write. A caller of a disabled Tenant → 403. An account of another Tenant, an account outside the caller's scope and an unknown id → 404, not 403. `{id}` and every JSON `id` are PublicIds. |
| R2 | **With the setting off, nothing is refused that is taken today.** An assign with `portfolioId` alone is taken as before and answers as before. An account is assigned, rebalanced and unassigned whether or not anything names advice (roadmap P5). The setting of R12 is `false` for every Tenant when this slice lands. |
| R3 | **A person names the advice.** The platform never sets, proposes or changes an advice link. It does not look for a recommendation that would fit an assignment, and it links nothing when an advice record is given, accepted, replaced or withdrawn (roadmap P1). |

### 4.2 The advice link of an assignment

| ID | Rule |
| --- | --- |
| R4 | **Advice link.** What an assignment says of the advice behind it. It is made of **lines**, each added by a person and never changed or removed: a recommendation of an advice record, a note, or both. The advice link of an assignment is its last line. An assignment with no line has no advice link, which is how every assignment of today reads. Only an Active assignment gets a line; a removed assignment keeps the lines it had. |
| R5 | **A line.** `recommendationId`: `null`, or the id of a recommendation that R6 allows. `adviceNote`: why the assignment follows no advice, or why it differs from the advice it names, in words; `null`, or trimmed, 1 to 1,000 characters, else 400 `errors.AdviceNote`; an empty string is stored as `null`. A line holds at least one of the two. It keeps who added it, with the name as it was then, and when. The note is the firm's, and a Customer does not read it (R20). |
| R6 | **Which recommendation may be named.** A recommendation (advice-records R11) of an advice record of the account's Customer, whose record is in force: `Given`, not withdrawn and not replaced (advice-records R34). It is for this account, or for a new account (R7). Else 400 `errors.RecommendationId`, `RecommendationId must be a recommendation of an advice record in force of the account's customer, for this account or for a new account.` The answer is the same for an unknown id, a recommendation of another Customer, of a record in preparation, of a withdrawn or a replaced record and of another account, so that it tells a caller nothing about a record they may not read. A recommendation for a new account is not named for an account that its record has a recommendation for: the record says what to do with that account there, and a record names an account once (advice-records R11). It is refused after the checks above, 400 `errors.RecommendationId`, `The advice record has a recommendation for this account. Name that one, not the one for a new account.` What the recommendation says to do is not checked here: a recommendation of another portfolio, and one that says `Remove`, is named and read as `Differs` (R10). |
| R7 | **A recommendation for a new account serves one account at a time.** An account **holds** a recommendation for a new account while its Active assignment names it in its advice link, which is the last line of that assignment (R4). While one account holds it, naming it for another account → 400 `errors.RecommendationId`, `Another account of the customer names this recommendation for a new account. On that account, link other advice, say why it follows none, or take the portfolio off.` The checks of R6 come first, so the sentence is said only of a recommendation that R6 allows: its record is in force and of the account's Customer, and a caller who manages the account reads that record and the other accounts of the Customer. It names no account, no record and no person. An assignment that was removed holds nothing, and neither does an assignment whose last line names another recommendation or none. So a line that was added to the wrong account is put right on that account: a person adds a line there that names the right advice or says why the account follows none (R9), or takes the portfolio off it, and the other account then names the recommendation. The line that was wrong stays in the history (R19). Two accounts never hold one recommendation at the same moment, so advice for two new accounts is still two recommendations (advice-records R11). One after the other they may, and each line keeps who named it and when. The platform does not check when the account was opened. |
| R8 | **At the assign.** `POST /accounts/{id}/portfolio` takes `recommendationId` and `adviceNote` beside `portfolioId`, both optional. With one or both, the new assignment starts with a line. With neither it has none. The checks of R6 and R7 come after the checks the assign has today, so an account that is not eligible and a portfolio that is already assigned answer as before (portfolios R4, R5). When a check of this spec refuses, nothing is written: no assignment, no line, no rebalance, and the earlier assignment stays Active. The answer of a taken assign does not change: 200 `{ status, rebalanceId }`, and a failed plan still leaves the assignment Active with its line (rebalances R10). |
| R9 | **Later.** `POST /accounts/{id}/portfolio/advice` with `{ recommendationId, adviceNote }` → 204. It adds a line to the Active assignment of the account. At least one of the two is required, else 400 `errors.AdviceNote`, `Name a recommendation or write an AdviceNote.` An account with no Active assignment → 400 `errors.Assignment`, `The account follows no portfolio.` It proposes no rebalance, changes no assignment and no order, and is not checked against the setting (R15). It is for an assignment that was made without a link, for an assignment whose advice was replaced by advice that says to keep the portfolio, and for a note that a person adds afterwards. A line with a note and no recommendation takes an earlier link away: the assignment then reads `NoAdvice`. The route takes no `Idempotency-Key`: a second equal request adds a second equal line. A line that is added here also closes the open advice review reasons about the assignment, in its transaction ([advice-review.md](advice-review.md) R27; accepted and landed 2026-12-24). |
| R10 | **The status of a link.** Worked out at each read, from the last line and from what the record it names is at that moment. `NoAdvice`: the assignment has no line, or its last line names no recommendation. `NotInForce`: the record of the recommendation is withdrawn, or replaced by a later record. `Follows`: the record is in force, and the recommendation names the portfolio of the assignment, as an `Assign`, a `Change` or a `Keep`. `Differs`: the record is in force, and the recommendation names another portfolio or says `Remove`. The status says what was named. It does not say that the assignment is right, that the advice was good, or that the Customer agreed: the decision of the record is shown beside it (R18). |
| R11 | **What does not change a link.** A change of the weights, the settings or the purpose of the portfolio; a rebalance, proposed, confirmed or ended; a new assessment or a new fact find of the Customer; a decision recorded on the advice record; a reassignment of the Customer. None of them adds a line. A weight change by the firm still proposes a rebalance for every assigned account, whether or not the account follows advice (portfolios R12): nothing is stopped, and what it means for advice that was given is AD10's. The portfolio an advice record keeps is the portfolio as it was given (advice-records R27), so an assignment may read `Follows` while its portfolio has other weights today. What AD10 does with it: for an assignment that reads `Follows`, a change of the suited profiles, and of the target lines while the firm names that, raises an advice review reason; no link changes ([advice-review.md](advice-review.md) R16, R17; accepted and landed 2026-12-24). |

### 4.3 The setting, and what it refuses

| ID | Rule |
| --- | --- |
| R12 | **Advice settings.** The tenant item carries `advice`: `{ assignmentNeedsAdvice, adviceMonths }`. `assignmentNeedsAdvice`: `true` or `false`, whether a portfolio is assigned only on advice. `adviceMonths`: a whole number from 1 to 120, how old the advice may be. It is read on `GET /tenants/by-code/{code}`, `GET /tenants/{id}` and `GET /tenants` with their access as it is (tenants R1, R1a), by every caller who reads the item. `POST /tenants` and `PUT /tenants/{id}` take an optional `advice`: omitted or `null` gives the starting value on create, `false` and 12, and leaves the settings unchanged on update; when it is sent it replaces the settings, and both members must be in it. A wrong shape → 400 `errors.Advice`. A SystemAdmin writes it, with the firm, as the due diligence settings are written (roadmap Q6). Every Tenant that exists when this slice lands has `false` and 12. Changing it changes no assignment and raises no domain event. The disclosure setting of a Tenant is an object of its own beside it, `disclosure`; `advice` keeps its two members ([advice-disclosure.md](advice-disclosure.md) R30; accepted and landed 2026-12-23). |
| R13 | **The gate.** While `assignmentNeedsAdvice` is `true`, `POST /accounts/{id}/portfolio` is taken only when all of these hold. It names a recommendation that R6 and R7 allow. The recommendation names the portfolio being assigned, as an `Assign`, a `Change` or a `Keep`. The `givenOn` of its record is not more than `adviceMonths` months before the current UTC day. The decision of its record (advice-records R33) is `Accepted` or `AcceptedInPart`. This is the roadmap's Q8: "an advice record given to that Customer for that account and portfolio within so many months", with the acceptance added (point 9). A note does not stand in for a recommendation. |
| R14 | **The refusal.** An assign that fails R13 → 400 with the problem code `advice_required`, title `Advice is required`, and a detail that says which part failed: `This firm assigns a portfolio only on advice. Name a recommendation of an advice record of the customer.`; `… The recommendation named is for another portfolio.`; `… The advice named was given more than <n> months ago.`; `… The customer has not accepted the advice named.` The detail names no Customer, no record and no person. Nothing is written (R8). The order of the checks of an assign is: the shape of the body (400), the account (404), the permission to name advice (403), the checks of today (400 `account_not_eligible`, 400 `portfolio_inactive`, 400 `rebalance_in_progress`, 409 `portfolio_already_assigned`), the recommendation (400 `errors.RecommendationId`), the gate (400 `advice_required`), and then the assignment with its proposal. |
| R15 | **What the gate leaves alone.** Every assignment that is Active when the setting is turned on stays Active, with or without a link (roadmap Q8, P5). The gate is on the assign and on nothing else: not on `POST /accounts/{id}/rebalance`, on `POST /portfolios/{id}/rebalance`, on the proposals of a weight change, on the confirmation or the waves of a rebalance, on `POST /accounts/{id}/portfolio/advice`, on an unassign, on the disabling of a portfolio or on an order. An assignment that was made under the gate is not undone when its advice is replaced or withdrawn, when its age passes `adviceMonths`, or when the setting changes. A caller who cannot name advice, a SystemAdmin among them, assigns nothing in a Tenant with the setting on. |

### 4.4 The removal, and the history

| ID | Rule |
| --- | --- |
| R16 | **A removed assignment keeps how it ended.** When an assignment becomes `Removed` it keeps `RemovedAt`, the time; who removed it; and the kind. `Unassigned`: a person took the portfolio off the account (`DELETE /accounts/{id}/portfolio`). `Replaced`: a person assigned another portfolio to the account, which removes the one before (portfolios R5). `PortfolioDisabled`: a person disabled the portfolio, which removes every Active assignment of it (portfolios R22). The person is the caller of that request. Nothing else removes an assignment today. An unassign and the disabling of a portfolio answer as before. A removal also closes the open advice review reasons about the assignment, in its transaction ([advice-review.md](advice-review.md) R28; accepted and landed 2026-12-24). |
| R17 | **Existing data.** No back-fill. An assignment that was removed before this slice has no day, no person and no kind, and the history gives all three as `null`. Every assignment that exists has no advice line. A person may link an Active one (R9). |
| R18 | **The portfolio of an account.** `GET /accounts/{id}/portfolio` gains `assignmentId`, `assignedAt` and `advice`. For a caller who holds `advice.read` it is `{ status, recommendation, adviceRecord, note, linkedBy, linkedAt }`; a Customer gets the short form of R20, and any other caller gets none. `recommendation` is `null` or `{ id, action, portfolio }`, with `portfolio` as `{ id, name }` or `null` for a `Remove`. `adviceRecord` is `null` or `{ id, title, givenOn, status, replaced, decision }` of the record of the recommendation as it is at the read: `status` is `Given` or `Withdrawn`, `replaced` is `true` or `false`, and `decision` is the outcome of its decision or `null`. `linkedBy` is `{ id, name }` with the name kept. An assignment with no line has `status` `NoAdvice` and `null` for the other five. An account that follows no portfolio answers 404, as today. |
| R19 | **The history.** `GET /accounts/{id}/portfolio/assignments` → 200 with every assignment the account had, the Active one first and then by `assignedAt`, latest first, as a list that is not paged. Each: `{ id, portfolio: { id, name }, status, assignedAt, assignedBy, removed, advice, adviceLines }`. `assignedBy` is `{ id, name }` with the name of today, or `null` when the stored id is no person of the platform. `removed` is `null` for the Active assignment, else `{ at, by, kind }`, each `null` for an assignment removed before this slice (R17). `advice` is that of R18; for a caller without `advice.read`, a SystemAdmin, both `advice` and `adviceLines` are left out. `adviceLines` is every line, the latest first: `{ recommendationId, adviceRecord: { id, title }, note, linkedBy, linkedAt }`, with `adviceRecord` `null` for a line with no recommendation. An account with no assignment answers 200 with an empty list. |
| R20 | **What a Customer reads.** A Customer holds neither `portfolios.read` nor `advice.read`, so the history answers 403. `GET /accounts/{id}/portfolio`, which a Customer may call for an own account, returns `assignmentId` and `assignedAt` to every caller, and to a Customer a short `advice`: `{ portfolio: { name }, adviceRecord: { id, title, givenOn } }`, the name of the portfolio the account follows and the advice record whose recommendation the assignment names. It is returned only while the status of the link is `Follows` (R10) and the record is `Given`, which is a record the Customer reads (advice-records R40). In every other case `advice` is `null`: for `Differs`, for `NotInForce`, for `NoAdvice`, and for an account with no line. The short form carries no status, no note, no person, no id of a recommendation or of a portfolio. So a Customer learns which advice the portfolio of an account follows, and is never told by the platform that an assignment differs from advice, rests on advice that is no longer in force, or follows none: those are words for the firm (R26). A caller who is neither a Customer nor a holder of `advice.read`, which is a SystemAdmin, gets no `advice`. |

### 4.5 An order that names advice

| ID | Rule |
| --- | --- |
| R21 | **Place.** `POST /orders` takes an optional `adviceRecordId`: the id of an advice record of the account's Customer that is `Given` when the order is placed. Else 400 `errors.AdviceRecordId`, `AdviceRecordId must be a given advice record of the account's customer.` It says which advice the order comes from, for example a line of the other advice of a record (advice-records R14). It is not a recommendation: an advice record recommends no order. It carries no mark and no stop: an order with none is placed as today, the setting of R12 does not read it, and the platform does not compare the order with the record (roadmap Q19). It is part of the body that the `Idempotency-Key` covers. The preview does not take it. An order of a rebalance has none. |
| R22 | **The order item.** The item of an order gains `adviceRecord`: `null` or `{ id, title, givenOn }`. For a Customer who reads an own order it is `null` when the record is withdrawn since, as the Customer does not read a withdrawn record (advice-records R40). Nothing else of an order changes: its statuses, its reservations, its fills and its memo are as they are. The link stays when the record is replaced or withdrawn later. |
| R23 | **What is not asked.** Whether an order is the Customer's own instruction. Carrying out an instruction is not advice under the Act (§11), so the difference has a meaning; a field for it would be a statement of a person with no record of the instruction behind it. A person writes it in the memo. An order that names no advice record is an ordinary order, and reads as nothing more. |

### 4.6 What stays, and what it never says

| ID | Rule |
| --- | --- |
| R24 | **Not due diligence, and not in a log.** No read of this spec returns a risk rating, a restriction or anything of a due diligence record, and no read of those specs returns an advice link (roadmap P3). No log line, validation message or problem detail carries an `adviceNote`. The assign command and the link command print the account and the ids they carry, and no text. |
| R25 | **No new event, no job.** An assign and an unassign raise `PortfolioAssigned` and `PortfolioUnassigned` as today, with nothing added to them. The link route raises no domain event. No job runs for an advice link or for the setting. With [advice-review.md](advice-review.md) (R22, R23; accepted and landed 2026-12-24) a daily job reads the links and writes advice review reasons; it adds no line and removes no assignment. |
| R26 | **No claim.** No field, name or message of this spec says that an assignment is suitable, authorised or compliant. `Follows` says that a person named a recommendation of that portfolio. `advice_required` says what a firm's own setting asks for. An assignment that reads `NoAdvice` is not marked as wrong: a Customer may have asked for a portfolio without advice (roadmap P1, P6). |
| R27 | **What later items find.** AD6 finds the two fields of the assign, the link route, the history, `advice` on the read and on the tenant item, and `adviceRecord` on an order. AD10 finds the status of R10 for each Active assignment: `NoAdvice` and `NotInForce` are its reasons "assigned without advice", and it compares the portfolio of today with the one the record keeps for an assignment that reads `Follows`. AD8 prints nothing of an assignment. The spec of AD10 is [advice-review.md](advice-review.md) (accepted and landed 2026-12-24): an assignment with no line is the reason `AssignedWithoutAdvice`, only for a firm that names it; `NotInForce` is the reason `AdviceNotInForce`; an assignment whose last line is a note, and one that reads `Differs`, raise none. |

Policies: none added. `advice.manage` names advice on an assign and on the link route; `portfolios.read` or `advice.read` reads the history.

---

## 5. Domain

| Type | Kind | Notes |
| --- | --- | --- |
| `AccountPortfolioAssignment` | entity (existing) | `RemovedAt`, `RemovedBy`, `RemovalKind`; its advice lines. `Assign(…, advice)` starts with a line when one is given. `Remove(kind, by, at)` in the place of `Remove()`. `LinkAdvice(entry, at)` adds a line to an Active assignment (R9). `AdviceStatus(recommendation)` is R10 |
| `RecommendationState` | value object (new) | A recommendation as it is at a moment: action, portfolio, whether its record is in force, the given day, the decision. R10 and R13 read it |
| `AssignmentAdviceLink` | entity (new), child of an assignment | The recommendation or none, `Note`, who added it with the name, when. Never changed |
| `AssignmentRemovalKind` | enum (new) | `Unassigned`, `Replaced`, `PortfolioDisabled` |
| `AdviceLinkStatus` | enum (new) | `NoAdvice`, `Follows`, `Differs`, `NotInForce` |
| `AdviceSettings` | value object (new), on `Tenant` | `AssignmentNeedsAdvice`, `AdviceMonths`. `Tenant.Advice` and `SetAdvice(settings)`; `Tenant.Create` gives `false` and 12 |
| `AdviceGate` | static (new) | `Check(settings, recommendation, portfolioId, today)` returns nothing, or the first part of R13 that failed. A pure function |
| `AdviceRequiredException` | problem (new) | `Kind = Rule`, which answers 400, code `advice_required` (R14) |
| `Order` | aggregate (existing) | `AdviceRecordId`, set at the placement and never changed |
| `AdviceRecord`, `AdviceRecommendation`, `Portfolio`, `Rebalance` | — | Unchanged |

Invariants:

- A line belongs to one assignment and to its Tenant, and holds a recommendation, a note or both.
- A line is added only to an Active assignment, and no line is changed or removed.
- An assignment that is `Removed` after this slice has a time and a kind. An Active assignment has neither.
- `AdviceStatus` and `AdviceGate.Check` depend on what they are given and on nothing else: no clock but the day passed in, no store.
- `AdviceMonths` is from 1 to 120.
- The advice record of an order is of the Tenant of the order.

That a recommendation is of the account's Customer, that its record is in force, and that a recommendation for a new account serves one account (R6, R7) are held by Application, which reads them. The domain cannot hold them afterwards: a record is replaced or withdrawn without the assignment (R10).

Domain events:

- None added. `PortfolioAssigned` and `PortfolioUnassigned` are raised as today.

Update [domain-model.md](../domain-model.md) in the same change.

---

## 6. Database

Forward only. Do not add EF migrations.

Script `database/schema/0098_advice_assignments.sql`, after the script of [advice-records.md](advice-records.md); the number is the next free one when it is built.

| Table | Change | Index / FK |
| --- | --- | --- |
| `AccountPortfolioAssignments` | add `RemovedAt datetimeoffset NULL`, `RemovedBy nvarchar(450) NULL`, `RemovalKind tinyint NULL` | CHECK `RemovalKind` null or 0 to 2; CHECK `RemovedAt` and `RemovalKind` both set or both null; CHECK both null while `Status` is Active |
| `AssignmentAdviceLinks` | add. `Id`, `TenantId`, `AssignmentId`, `RecommendationId NULL`, `Note nvarchar(1000) NULL`, `LinkedByUserId`, `LinkedByName nvarchar(200)`, `LinkedAt`. Audit. No PublicId and no RowVersion: a line is never addressed over HTTP and never changed | Index `(AssignmentId, LinkedAt)`; index on `RecommendationId`. FK `(TenantId, AssignmentId)` → `AccountPortfolioAssignments (TenantId, Id)`; `(TenantId, RecommendationId)` → `AdviceRecommendations (TenantId, Id)`; `(TenantId, LinkedByUserId)` → `Users (TenantId, Id)`. CHECK `RecommendationId` or `Note` is set |
| `Tenants` | add `AssignmentNeedsAdvice bit NOT NULL` default 0, `AdviceMonths int NOT NULL` default 12 | CHECK `AdviceMonths` 1 to 120 |
| `Orders` | add `AdviceRecordId NULL` | Index on `AdviceRecordId`. FK `(TenantId, AdviceRecordId)` → `AdviceRecords (TenantId, Id)` |

Every FK is RESTRICT. No back-fill (R17): the script writes no line, and every row that exists gets `NULL` in the new columns of an assignment and of an order, and `0` and `12` on its Tenant.

`RemovedBy` is a text, as `AssignedBy` is: the PublicId of the caller. A SystemAdmin removes assignments too and has no Tenant, so a tenant composite key to `Users` cannot hold every remover. `LinkedByUserId` is a key: only a holder of `advice.manage` adds a line, and that is a person of the Tenant.

The composite keys use `UQ_AccountPortfolioAssignments_TenantId_Id`, which exists (`0053`), and the unique keys `(TenantId, Id)` of `AdviceRecommendations` and `AdviceRecords`, which the script of the advice record adds.

These are held by Application, since they need a read: the rules of R6 and R7, and that the advice record of an order is given and of the account's Customer (R21).

Update [database-design.md](../database-design.md) in the same change.

---

## 7. Application use cases

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Command | `AssignPortfolio` (existing) | unchanged | Takes `recommendationId` and `adviceNote` (R1, R5 to R8); the gate (R13, R14); the earlier assignment is removed as `Replaced` (R16) |
| Command | `LinkAssignmentAdvice` (new) | none | R1, R5 to R7, R9 |
| Command | `UnassignPortfolio`, `DisablePortfolio` (existing) | unchanged | The removal keeps the caller, the time and the kind (R16) |
| Query | `GetAccountPortfolio` (existing) | the item with `assignmentId`, `assignedAt` and `advice` | R10, R18, R20 |
| Query | `GetAccountPortfolioAssignments` (new) | the list of R19 | R1, R10, R19 |
| Command | `PlaceOrder` (existing) | unchanged | Takes `adviceRecordId` (R21) |
| Query | The reads of an order (existing) | the item with `adviceRecord` | R22 |
| Command | `CreateTenant`, `UpdateTenant` (existing) | unchanged | Take `advice` (R12) |
| Query | The reads of a Tenant (existing) | the item with `advice` | R12 |

Where each rule lives:

| Rule | Where |
| --- | --- |
| The shape of a line (R5) | `AccountPortfolioAssignment` in Domain; the validators report what it refuses |
| Which recommendation may be named (R6, R7) | One reader in Application, `AdviceLinkReader`, which the assign and the link command both call: it loads the recommendation with its record, the Customer of the account, whether a later given record replaces the record, whether the record of a recommendation for a new account has a recommendation for the account (R6), and whether the Active assignment of another account holds it (R7) |
| The status of a link (R10) | `AccountPortfolioAssignment.AdviceStatus` in Domain; the two reads call it |
| The gate (R13) | `AdviceGate.Check` in Domain, called by `AssignPortfolio` with the Tenant's settings and the current UTC day |
| The removal (R16) | `AccountPortfolioAssignment.Remove(kind, by, at)`, at its three callers |
| `advice` in full for a holder of `advice.read`, short for a Customer and only for `Follows`, none for another caller (R18, R20) | `GetAccountPortfolio`, by `ICurrentUser.Holds` and the role |
| The settings (R12) | `Tenant.SetAdvice`, as the other settings of a Tenant |
| Nothing of a note in the request log (R24) | `AssignPortfolioCommand` is a class today; it and `LinkAssignmentAdviceCommand` have a `ToString()` that names the command, the account and the ids, and no text |

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| POST | `/accounts/{id}/portfolio` | unchanged; `advice.manage` too when advice is named | unchanged; takes `recommendationId` and `adviceNote` (R8) | as today, and 400 `errors.RecommendationId` / 400 `errors.AdviceNote` / 400 `advice_required` / 403 |
| POST | `/accounts/{id}/portfolio/advice` | `advice.manage` | 204 (R9) | 400 / 401 / 403 / 404 |
| GET | `/accounts/{id}/portfolio/assignments` | `portfolios.read` or `advice.read` | 200 list (R19) | 401 / 403 / 404 |
| GET | `/accounts/{id}/portfolio` | unchanged | the item gains `assignmentId`, `assignedAt` and `advice` (R18) | — |
| DELETE | `/accounts/{id}/portfolio` | unchanged | unchanged; the removal is kept (R16) | — |
| POST | `/orders` | unchanged | unchanged; takes `adviceRecordId` (R21) | 400 `errors.AdviceRecordId` |
| GET | `/orders`, `/orders/{id}` | unchanged | the item gains `adviceRecord` (R22) | — |
| POST, PUT | `/tenants`, `/tenants/{id}` | unchanged | take `advice` (R12) | 400 `errors.Advice` |
| GET | `/tenants`, `/tenants/{id}`, `/tenants/by-code/{code}` | unchanged | the item gains `advice` (R12) | — |

Two routes are new, both under the prefix `/accounts`, which the Adviser Portal BFF proxies. The Customer Portal BFF proxies `/accounts` too; both new routes answer 403 to a Customer. No allow-list changes, and no page calls the new routes or sends the new fields in this slice.

### 8.1 Bodies

The assign with a recommendation, and `advice` on the read, are in §1.1.

An assign with a note and no recommendation: `{ "portfolioId": "…", "adviceNote": "The customer chose this portfolio and asked for no advice." }`.

The link route: `{ "recommendationId": "e2a6f0c8-71b3-4d95-a4e7-9b8c7d6e5f41", "adviceNote": null }`.

The read of an account with an assignment that nothing links, for a holder of `advice.read`:

```json
{
  "accountId": "a1c3e5f7-2b4d-4c6e-9f80-1a2b3c4d5e6f",
  "portfolioId": "…",
  "status": "Active",
  "assignmentId": "7e5d3c1b-9a8f-4e6d-b4c2-0f1e2d3c4b5a",
  "assignedAt": "2025-08-14T22:10:00Z",
  "rebalance": null,
  "advice": { "status": "NoAdvice", "recommendation": null, "adviceRecord": null, "note": null, "linkedBy": null, "linkedAt": null }
}
```

The history, `GET /accounts/{id}/portfolio/assignments`, for Riley's account after the review of §8.1 of the advice record spec, cut short:

```json
[
  {
    "id": "4b8e1f20-6c3d-4a97-b5e2-8d7c6f5e4a31",
    "portfolio": { "id": "…", "name": "Balanced model" },
    "status": "Active",
    "assignedAt": "2027-11-10T02:00:00Z",
    "assignedBy": { "id": "<user publicId>", "name": "Alex Adviser" },
    "removed": null,
    "advice": { "status": "Follows", "recommendation": { "id": "e2a6f0c8-71b3-4d95-a4e7-9b8c7d6e5f41", "action": "Change", "portfolio": { "id": "…", "name": "Balanced model" } }, "adviceRecord": { "id": "…", "title": "Your portfolio after the review of 2027", "givenOn": "2027-11-04", "status": "Given", "replaced": false, "decision": "Accepted" }, "note": null, "linkedBy": { "id": "…", "name": "Alex Adviser" }, "linkedAt": "2027-11-10T02:00:00Z" },
    "adviceLines": [
      { "recommendationId": "e2a6f0c8-71b3-4d95-a4e7-9b8c7d6e5f41", "adviceRecord": { "id": "…", "title": "Your portfolio after the review of 2027" }, "note": null, "linkedBy": { "id": "…", "name": "Alex Adviser" }, "linkedAt": "2027-11-10T02:00:00Z" }
    ]
  },
  {
    "id": "9d2c4b6a-1e3f-4a5b-8c7d-0e9f8a7b6c5d",
    "portfolio": { "id": "…", "name": "Growth 80/20" },
    "status": "Removed",
    "assignedAt": "2027-01-05T01:30:00Z",
    "assignedBy": { "id": "<user publicId>", "name": "Alex Adviser" },
    "removed": { "at": "2027-11-10T02:00:00Z", "by": { "id": "<user publicId>", "name": "Alex Adviser" }, "kind": "Replaced" },
    "advice": { "status": "NotInForce", "recommendation": { "id": "b7e1c9a4-3d52-4f06-9a8b-1c2d3e4f5a60", "action": "Assign", "portfolio": { "id": "…", "name": "Growth 80/20" } }, "adviceRecord": { "id": "0d3b7a51-9c2e-4f80-8a16-5e4d2c7b9f03", "title": "Investing your savings for retirement", "givenOn": "2026-12-29", "status": "Given", "replaced": true, "decision": "Accepted" }, "note": null, "linkedBy": { "id": "…", "name": "Alex Adviser" }, "linkedAt": "2027-01-05T01:30:00Z" },
    "adviceLines": [ /* one line */ ]
  }
]
```

The same read for Riley, the Customer, of the account of §1.1: `"assignmentId": "…", "assignedAt": "2027-01-05T01:30:00Z", "advice": { "portfolio": { "name": "Growth 80/20" }, "adviceRecord": { "id": "0d3b7a51-9c2e-4f80-8a16-5e4d2c7b9f03", "title": "Investing your savings for retirement", "givenOn": "2026-12-29" } }`. After the review of 2027, and until the account is linked to the new advice, Riley's read has `"advice": null`.

The setting on the tenant item: `"advice": { "assignmentNeedsAdvice": false, "adviceMonths": 12 }`.

An order that names advice: the body of orders §8.1 with `"adviceRecordId": "0d3b7a51-9c2e-4f80-8a16-5e4d2c7b9f03"`. The order item then carries `"adviceRecord": { "id": "0d3b7a51-9c2e-4f80-8a16-5e4d2c7b9f03", "title": "Investing your savings for retirement", "givenOn": "2026-12-29" }`.

The refusal of the gate:

```json
{
  "type": "…",
  "title": "Advice is required",
  "status": 400,
  "code": "advice_required",
  "detail": "This firm assigns a portfolio only on advice. The advice named was given more than 12 months ago."
}
```

### 8.2 Errors

One problem code is new, `advice_required` ([api-design.md](../api-design.md) §4.2). Every other refusal is ordinary validation (400 with `errors`) or an answer that the routes give today.

| Case | Answer |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| A Customer or a ComplianceOfficer on an assign, an unassign or the link route; a Customer on the history | 403 |
| A caller without `advice.manage` who sends `recommendationId` or `adviceNote` on an assign | 403 (R1) |
| A caller of a disabled Tenant | 403 |
| An account of another Tenant; an account outside the caller's scope; an unknown id | 404, not 403 |
| What an assign refuses today: an account that is not eligible, an inactive portfolio, a rebalance in progress, the same portfolio again | As today (portfolios §8.2) |
| A `recommendationId` that is unknown, of another Customer, of a record in preparation, withdrawn or replaced, or of another account | 400 `errors.RecommendationId`, with one message for all of them (R6) |
| A recommendation for a new account, named for an account that its record has a recommendation for | 400 `errors.RecommendationId`, with the sentence of R6 |
| A recommendation for a new account that another account holds | 400 `errors.RecommendationId`, with the sentence of R7 |
| An `adviceNote` longer than 1,000 characters; the link route with neither field | 400 `errors.AdviceNote` |
| The link route on an account that follows no portfolio | 400 `errors.Assignment` |
| An assign in a Tenant with the setting on that names no recommendation, a recommendation of another portfolio or a `Remove`, advice older than `adviceMonths`, or advice with no decision or a declined one | 400 `advice_required` (R13, R14) |
| An `adviceRecordId` on an order that is unknown, of another Customer, in preparation or withdrawn | 400 `errors.AdviceRecordId` (R21) |
| An `advice` on a tenant write without both members, with `adviceMonths` outside 1 to 120 or not a whole number, or with another member | 400 `errors.Advice` (R12) |
| Any field this spec does not name on the link route | 400 |

No message repeats a note that was sent (R24). An assignment that reads `NoAdvice`, `Differs` or `NotInForce` is not an error.

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these rules.

---

## 9. UI

None in this slice. The pages are four portal specs of AD6, all accepted and landed 2026-12-23: [adviser-portal-advice.md](../adviser-portal/adviser-portal-advice.md) (the tab Advice with the fact find and the risk profile), [adviser-portal-advice-records.md](../adviser-portal/adviser-portal-advice-records.md) (the advice records and the advice of an assignment), [customer-portal-advice.md](../customer-portal/customer-portal-advice.md) (what the Customer reads) and [back-office-advice.md](../backoffice/back-office-advice.md) (the risk questionnaire and the advice settings of a Tenant). In short, AD6 has the pages: in the Adviser Portal the choice of a recommendation and the note in the Assign control of the account page, the advice link and the history in its Portfolio section, a "Link advice" action, and the advice record on the order form; in the Back Office the two settings on the form of a Tenant.

Until they land:

- The Assign control of today sends `portfolioId` alone, so every assignment made in the portal reads `NoAdvice`.
- In a Tenant with the setting on, that control gets 400 `advice_required` and shows the server's detail, as it shows the detail of every refusal (adviser-portal-portfolios P13). So the setting should be turned on for a firm only when it assigns over the API, or after AD6.
- The setting is written over the API. The Back Office tenant form sends no `advice`, which leaves it unchanged (R12).

### 9.1 Seeds and hosting

- No change to `webapi --seed-demo`, `TestSeed`, the Development smoke seed or the rich seed. Every seeded assignment has no advice link, and every seeded Tenant has the setting off (point 18). The rich seed links two of its assignments with the pages (rich-demo-seed R40; accepted and landed 2026-12-23).
- The script of §6 runs with the schema applicator on the next start of `webapi` or `worker`. It adds six columns and one empty table.
- No AppHost resource, no secret, no job. The simulator does not change.

---

## 10. Tests

The tests are the executable form of §4; §12 says where each part is tested. The partitions are `Portfolios`, `Orders`, `Tenants` and `AdviceRecords`. The new functional fixtures are `[Parallelizable]`. There is no test of the simulator or of a portal: neither changes.

---

## 11. Locked in this spec

No new ADR.

| Item | Lock |
| --- | --- |
| The advice link | Lines on an assignment, each a recommendation, a note or both, added by a person and never changed; the link is the last line |
| What may be named | A recommendation of a record in force of the account's Customer, for this account or for a new one; a recommendation for a new account serves one account at a time, and never an account that its record has a recommendation for |
| When | At the assign, and later for the Active assignment on a route of its own |
| The status | `NoAdvice`, `Follows`, `Differs` or `NotInForce`, worked out at each read |
| The setting | `advice` on the tenant item: `assignmentNeedsAdvice`, `false` to start, and `adviceMonths`, 12 to start; a SystemAdmin writes it |
| The gate | On the assign only: a recommendation for the account and the portfolio, in force, given within `adviceMonths`, accepted. Else 400 `advice_required` |
| What exists | No assignment is changed or undone by the setting, and nothing is back-filled |
| The removal | A time, the caller and one of three kinds |
| The history | Every assignment of an account with its link, for `portfolios.read` or `advice.read` |
| An order | May name a given advice record of the Customer; no mark, no stop |
| Who | `advice.manage` names advice; a Customer reads which advice record the portfolio of an own account follows, while it follows one, and nothing else |
| Script | One: one table, six columns |
| Problem code | `advice_required` |
| Permissions, events, ports, jobs, pages, seeds | None |

### What was read for this spec

Read on 2026-12-23 from the local copies in `laws/`, each already read on that day for [advice-records.md](advice-records.md). A person advises and assigns; the platform says whether the two agree (roadmap P1).

| What this spec does | What was read |
| --- | --- |
| A setting that stops an assign until advice is named (R12, R13) | FMA, information sheet "Record keeping for financial advice providers" (May 2022), the part "Develop arrangements for keeping records", read again: a firm's arrangements "could also take the form of a digital tool that helps guide your advice process and requires relevant records to be submitted before progressing to the next stage of the interaction". The sheet gives it as one way and asks for none |
| The firm chooses, and the setting starts off (R2, R12) | Financial Markets Conduct Act 2013, as at 2 November 2026, section 431Q, read again: a provider "must take all reasonable steps to ensure that" the people it engages comply. Nothing read says what those steps are. FMA, guide to the requirements of a full financial advice provider licence, version 11 (December 2026), the part on the advice process: a documented process covers "Steps taken to deliver financial advice" |
| An assignment with no advice is taken, and is not marked as wrong (R2, R26) | The Act, Schedule 5 clause 7, read again: a person does not give financial advice merely by "carrying out an instruction from a person to acquire or dispose of, or not to acquire or dispose of, a financial advice product for that person" |
| The acceptance of the Customer under the gate (R13) | The record keeping sheet, the part "Ongoing advice": "evidence to demonstrate that the client has understood and agreed to the change". Code of Professional Conduct for Financial Advice Services, version 2, standard 4, commentary: the client decides "whether to follow the financial advice" |
| A link that follows a `Keep` (R9, R10) | The Act, section 431C(1)(a): advice is a recommendation "about acquiring or disposing of (or not acquiring or disposing of)" a product |
| An order may name advice, and the instruction is not asked (R21, R23) | Schedule 5 clause 7, as above. The roadmap's §8.1 notes that the difference between advice and an instruction has a meaning in the Act |
| The history of assignments (R16, R19) | FMA, "Standard Conditions for full financial advice provider licences" (November 2020), condition 1, as the record keeping sheet quotes it: records "created in a timely manner" and kept in a form "that ensures the integrity of the information" |

Not read:

- The Act's sections on a discretionary service, 432A to 441, and the FMA's DIMS licensing guide, again. The roadmap read them. Whether assigning a portfolio is the grant of an investment authority, and what that authority must hold, is candidate AD12; this spec changes nothing of "assigning a portfolio is the mandate" (rebalances §11, point 3).
- The disclosure regulations. An assignment gives no disclosure (AD7).
- Anything about how long advice stays good. Nothing read fixes a time for advice alone; the 12 months that `adviceMonths` starts with is the interval the regulator expects at least of a discretionary service made for one investor (roadmap §2, "Looking at a discretionary service again"), and it is a starting value.

Nothing read says that an assignment of a model portfolio must name a record of advice, or that a platform must stop one that does not. The link and the setting are choices of this spec.

### Points confirmed

Each point states the recommendation, written into the rules above, and the alternative. All twenty were confirmed as recommended on 2026-12-23, with the acceptance.

1. **The server only; the dialog and the Back Office setting are AD6** (§9; the item's "Changes" names "the assign dialog", and AD6 names "the advice named in the assign dialog" again). Recommended: AD6. The dialog needs the list of a Customer's recommendations in force and the form of an advice record beside it, which are pages of AD4 that do not exist yet. The cost: until AD6 a link is named over the API, and the setting should stay off for a firm that assigns in the portal. Alternative: a minimal dialog here, with a field for a recommendation id and a note.
2. **An assignment names a recommendation, not an advice record** (R5, R6; advice-records R43; the item says "names the advice record"). Recommended: the recommendation holds the account, the action and the portfolio, so one field gives the platform all it compares. Alternative: the record, and the platform looks in it for a recommendation of that account.
3. **The link is lines that are added, and has a route of its own** (R4, R9). Recommended: an assignment from before this slice can be linked without a new assign, which would propose a rebalance; an assignment whose advice was replaced by a `Keep` can follow the new advice; and nothing a person named is overwritten. Alternative: two fields on the assignment, written once at the assign, which leaves every assignment of today without advice for good.
4. **Neither field is asked for while the setting is off** (R2, R8; the item says "names the advice record it follows, or says in words why it follows none"). Recommended: an assign with `portfolioId` alone is taken, so the portal of today and every script keep working on the day this lands (roadmap P5). It reads `NoAdvice`. Alternative: a note is required when no recommendation is named, from the first day, with the dialog in this slice.
5. **Four statuses, worked out at the read** (R10). Recommended: `NoAdvice`, `Follows`, `Differs` and `NotInForce`. The last follows a record that is replaced or withdrawn after the link was made, with no write to the assignment. Alternative: the status is stored at the assign and never changes, and AD10 works out the rest.
6. **A recommendation of another Customer, of a record that is not in force or of another account is refused, in one way** (R6). Recommended: a link to it would be false whatever the setting says. One message for all, so that an Adviser learns nothing about a record they may not read. Alternative: marks for these too.
7. **A recommendation of another portfolio is named and marked** (R6, R10; the item: "the platform marks an assignment … whose advice recommended another portfolio"). Recommended: as the item, with the setting off. A Customer may have declined the advice and asked for another portfolio, and the note says so. With the setting on it is refused (R13). Alternative: refuse it always.
8. **A recommendation for a new account serves one account** (R7). Recommended: one piece of advice for one new account should not stand behind the portfolios of many. Alternative: no rule, and a mark. Since 2026-12-24 it serves one account at a time, and no longer the first account for good ("Found while building").
9. **Under the setting the Customer must have accepted** (R13; roadmap Q8 does not ask for it; advice-records R43 leaves it here). Recommended: `Accepted` or `AcceptedInPart`. A firm that turns the setting on wants advice that was given and agreed, and the roadmap's own example records the acceptance before the assign. `AcceptedInPart` passes, because the part is words that the platform cannot read. Alternative: the decision is shown and not asked for, as Q8 says.
10. **The gate is on the assign and on nothing else** (R15; roadmap Q8: "an assignment made before the setting was on stays"). Recommended: no rebalance, weight change or link is refused, and no assignment is undone when its advice ages or is replaced. That is AD10's reason, and a stop there would leave an account between two portfolios. Alternative: the gate also refuses a manual rebalance of an account whose link is not `Follows`.
11. **`adviceMonths` counts from the given day of the record, and starts at 12** (R12, R13). Recommended: the day the advice was given to the Customer, which a person states (advice-records R25). 12 is a starting value (§11). Alternative: count from the day of the decision; or no age at all, since AD10 raises a reason for old advice.
12. **A problem code, `advice_required`, with a detail that says which part failed** (R14). Recommended: the dialog of AD6 must tell this refusal from a validation error and say what to do. One code and four details. Alternative: four codes; or 400 at `errors.RecommendationId`.
13. **An unassign names no advice** (§2). Recommended: `DELETE` takes no body, and a removal is never gated. A recommendation that says `Remove` is followed by an unassign that the history shows with its day and its person. Alternative: a new route `POST /accounts/{id}/portfolio/unassign` that takes a recommendation and a note.
14. **The removal keeps the caller as a text, and three kinds** (R16, §6). Recommended: as `AssignedBy` is kept today, because a SystemAdmin removes assignments too. The read gives the name of today. Alternative: a key to `Users` with the name kept, and `null` for a SystemAdmin.
15. **The history is read with `portfolios.read` or `advice.read`, and a Customer reads nothing new** (R1, R19, R20). Recommended: a ComplianceOfficer holds no portfolio permission and should read which portfolios an account followed and on what advice. A Customer's page is AD6. Alternative: `accounts.read`, which a Customer holds, with the notes left out for them. Changed on 2026-12-23, with the portal specs of AD6: a Customer still reads no history, and reads a short `advice` on the read of an own account's portfolio, only for a link that reads `Follows` (R20). The first form of R20 gave a Customer no `advice`.
16. **Naming advice takes `advice.manage`** (R1). Recommended: a SystemAdmin may assign today and reads no advice record, so the two fields are refused for them. Alternative: whoever may assign may name advice.
17. **An order may name an advice record, with no mark and no stop, and the instruction is not asked** (R21, R23; roadmap Q19 and §8.1). Recommended: as Q19. The record, not a recommendation, since an advice record recommends no order. §8.1 asks to look at "the Customer's own instruction" again: it stays not asked, because a flag with no record of the instruction behind it would read as more than it is. Alternative: an optional `basis` on an order, `Advice`, `Instruction` or not said.
18. **No seed, no event, no job** (§9.1, R25). Recommended: as the specs before. The rich seed links its assignments with the pages (AD6). Alternative: an event `AssignmentAdviceLinked` for AD10.
19. **A change of the weights or the purpose changes no link and stops nothing** (R11; the item's "Also decide"). Recommended: as the item. AD10 raises the reason. Alternative: the read compares the portfolio of today with the one the record keeps and marks a difference now.
20. **The words and the routes** (§8). Recommended: "advice link", its "status", `recommendationId` and `adviceNote`; `POST /accounts/{id}/portfolio/advice` and `GET /accounts/{id}/portfolio/assignments`; `advice` on the tenant item. Alternative: `/accounts/{id}/assignments` for the history.

Two glossary terms are new, in [glossary.md](../glossary.md): **Advice link (of an assignment)** and **Advice settings (of a Tenant)**.

### Found while writing

- **The roadmap names the assign dialog twice.** AD5 lists it under "Changes" and AD6 under "What". Point 1 settles it.
- **`AssignedBy` is a text, not a key.** It holds the PublicId of the caller, or `system`. So the history gives a name of today for the person who assigned, and `null` when the id is no person. The lines of a link keep the name as it was.
- **A SystemAdmin may assign.** It holds `transactions.create`. In a Tenant with the setting on it can assign nothing, since it cannot name advice (R15).
- **A `Keep` makes no new assignment.** An advice record that says to keep the portfolio is followed by doing nothing. Without the link route the assignment would read `NotInForce` after every review.
- **`Follows` reads the portfolio by its id.** The portfolio may have other weights today than when the advice was given. The record keeps it as it was (advice-records R27), and AD10 compares.
- **The Customer may call `GET /accounts/{id}/portfolio`.** It takes `accounts.read`. So the full `advice`, with the firm's note and the status, is for a holder of `advice.read` only. A Customer gets the short form of R20, and learns the day of the assignment as before.
- **The Customer Portal shows no portfolio today.** No page of it calls that read. The short `advice` carries the name of the portfolio, so that the page of an account can say which portfolio the account follows without a portfolio route, which a Customer cannot call.
- **An assign that replaces a portfolio writes two rows in one request.** The earlier assignment is `Removed` as `Replaced`, by the caller, at the time the new one is assigned.
- **The disabling of a portfolio removes many assignments at once.** Each keeps the same caller and time.
- **With the setting on, the portal of today cannot assign.** Its control shows the server's detail and has no field for a recommendation. §9 says so, and the Back Office form of the setting comes with the dialog.
- **Script `0032` removed assignments on External accounts by a script.** Those rows have no day and no person, as every row removed before this slice.
- **The history is what the return of a model portfolio waits for** (future-plans §16; performance-roadmap §7). From this slice an assignment has a start and an end. The assignments removed before it have a start only.
- **An order names a record, and the record may be about anything.** The platform does not check that the other advice of the record speaks of that Instrument.

### Found at acceptance

- **Two accepted specs wait to be built, in an order.** [advice-records.md](advice-records.md) first, then this one. The README names both as open, in that order.
- **The types of this spec are in the section of the advice record.** [domain-model.md](../domain-model.md) §8.45 gains a second table, and [database-design.md](../database-design.md) a section §11.42 beside §11.41, with a pointer in §11.6.
- **portfolios gets four rules of its own, R29 to R32**, which point here for the fields, as R26 to R28 point to the purpose of a portfolio.
- **compliance-role R12 lists five reads of accounts.** The history of an account's assignments is a sixth thing the role reads, under `advice.read`, which it holds from the advice record spec. No permission changes.

### Found while building

- **An assign by a SystemAdmin failed before this slice.** The proposal kept the SystemAdmin as the person who proposed it, and that column takes only a person of the Tenant, so the assign and `POST /accounts/{id}/rebalance` answered 500. A proposal of a SystemAdmin now names nobody (rebalances §8.1).
- **The locks, in one order.** An assign locks the portfolio first (portfolios R33, 2026-12-24). An assign and a link lock the account, and then the Tenant when they name a recommendation, so that two accounts cannot take the same recommendation for a new account at the same moment (R7). Nothing that locks the Tenant first locks an account.
- **An `adviceNote` of any value needs `advice.manage`**, an empty one too. Leaving the field out is how a caller names nothing.
- **`replaced` is `false` for a withdrawn record**, as in the lists of the advice records: a record that is not `Given` is not replaced. Its status says why it is not in force.
- **The name of a recommended portfolio is that of today**, as is that of the assigned one. The advice record keeps the name it had when it was given.
- **A Customer reads `"advice": null`; a SystemAdmin reads no `advice` at all.** The first has a form of the field, and the second none (R18, R20).
- **`adviceRecordId` joins the hash of the `Idempotency-Key` only when it is sent.** So a replay of an order that was placed before this slice still answers its original 201.
- **A recommendation for a new account is held, not taken for good** (R7; decided 2026-12-24, after the landing). As it was first built, the first account that named such a recommendation kept it for ever, also after its assignment was removed and after a later line named other advice. One line on the wrong account spent the recommendation: the right account could never name it, and with the setting on it could not be assigned until the Customer had accepted new advice. Now the Active assignment whose last line names the recommendation holds it, and nothing else does. What that gives up: with the setting on, one accepted recommendation can stand behind the assign of a second account, after a person added a line to the first one that names other advice or none. Both assignments stay, and every line keeps its person and its time. The alternative was to keep the first rule and add a release that only a TenantAdmin makes, with a note; it needs a route, a stored release and a page for a mistake that a line already answers.
- **A recommendation for a new account is not named for an account that its record speaks of** (R6; decided 2026-12-24, after the landing). A record with "keep the portfolio" for one account and "assign this portfolio" for a new account let a person name the second for the first account, and with the setting on the gate took it. The record names an account at most once, so the recommendation for that account is the one to name. When both refusals of a recommendation for a new account apply, this one is said: it tells the person which recommendation to name.

Still open, not this slice:

- The pages, the dialog, the history, the link action, the advice of an order and the setting in the Back Office, have their portal specs (AD6; §9)
- Review reasons for `NoAdvice`, `NotInForce`, a portfolio that changed, and old advice (AD10). They have their spec: [advice-review.md](advice-review.md) (accepted and landed 2026-12-24)
- A list of the firm's assignments by the status of their link
- An unassign that names a `Remove` (point 13)
- A gate on a rebalance (point 10)
- The basis of an order (point 17)
- The mandate of a discretionary service, and a service that is not discretionary (AD12, AD13)
- What a Customer reads when an account follows no advice, or differs from it: nothing, by R20. Whether a firm wants to say more is not decided
- The return of a model portfolio (future-plans §16)

---

## 12. Where the code and its tests are

| Part | Code | Tests |
| --- | --- | --- |
| The script (§6) | `database/schema/0098_advice_assignments.sql`; `src/Infrastructure/Data/Configurations/AccountPortfolioAssignmentConfiguration.cs`, `OrderConfiguration.cs`, `TenantConfiguration.cs` | integration `AppliedSchema/AdviceAssignmentsSchemaTests.cs`, `TenantCompositeKeysSchemaTests.cs`, `PortfoliosSchemaTests.cs` |
| The advice settings of a Tenant (R12) | `src/Domain/AdviceRecords/AdviceSettings.cs`, `src/Domain/Entities/Tenant.cs`; `src/Application/Tenants/AdviceRule.cs` | unit `Entities/TenantAdviceSettingsTests.cs`; functional `Tenants/TenantAdviceSettingsTests.cs` |
| The removal (R16) | `src/Domain/Entities/AccountPortfolioAssignment.cs`; `src/Application/Portfolios/PortfolioCaller.cs` | unit `Entities/AssignmentRemovalTests.cs`; functional `Portfolios/AssignmentHistoryTests.cs` |
| The advice link and its status (R4, R5, R10) | `src/Domain/Entities/AssignmentAdviceLink.cs`, `AccountPortfolioAssignment.cs`; `src/Domain/AdviceRecords/RecommendationState.cs` | unit `Entities/AssignmentAdviceLinkTests.cs`, `AssignmentAdviceStatusTests.cs` |
| The assign that names advice, and the read of an account's portfolio (R1, R6 to R8, R18, R20) | `src/Application/Portfolios/AdviceLinkReader.cs`, `AssignmentAdviceDto.cs`, `Commands/AssignPortfolio/`, `Queries/GetAccountPortfolio/` | functional `Portfolios/AssignWithAdviceTests.cs` |
| The link route (R9) | `src/Application/Portfolios/Commands/LinkAssignmentAdvice/`; `src/Web/Endpoints/Accounts.cs` | unit `Common/Security/AdviceRequestAccessTests.cs`; functional `Portfolios/LinkAssignmentAdviceTests.cs` |
| The gate (R13 to R15) | `src/Domain/AdviceRecords/AdviceGate.cs`; `src/Application/Common/Exceptions/AdviceRequiredException.cs` | unit `AdviceRecords/AdviceGateTests.cs`; functional `Portfolios/AdviceGateTests.cs` |
| The history (R17, R19) | `src/Application/Portfolios/Queries/GetAccountPortfolioAssignments/` | functional `Portfolios/AssignmentHistoryTests.cs` |
| The advice record of an order (R21, R22) | `src/Domain/Entities/Order.cs`; `src/Application/Orders/Commands/PlaceOrder.cs`, `OrderReader.cs` | functional `Orders/PlaceOrderAdviceRecordTests.cs` |
| Not in a log (R24) | the `ToString()` of `AssignPortfolioCommand` and `LinkAssignmentAdviceCommand` | functional `Portfolios/AssignAdvicePrivacyTests.cs` |

---

## 13. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-12-23), and the parts marked "with the code" when it landed on the same day. Each changed rule says that it is accepted and landed.

| Doc | Change |
| --- | --- |
| [advice-roadmap.md](../roadmaps/advice-roadmap.md) | §9 row 5: accepted. AD5: its spec and what it decided, with the points of "Also decide" answered. §8: Q8 and Q19 are written as rules, with the rule ids; Q8 is refined by point 9. §8.1: the row of Q19 is looked at again and stands (R23). AD6: the dialog, the history and the setting are its pages (point 1). AD10: what it finds (R27). With the code: §1.1 and §3, what the platform holds |
| [advice-records.md](advice-records.md) | R43: an assignment names a recommendation of a record in force, and the gate asks for an accepting decision. "Still open": the assignment has a spec. History row |
| [portfolios.md](portfolios.md) | Intro and §1: an assignment has an advice link and a kept removal, owned by this spec. New rules: the two fields of the assign and the gate; the link route; the removal; `advice` on the read and the history. R5, R15, R22: the removal has a kind. §5: the members, the child and the two enums. §6: the columns and the table. §7, §8, §8.1, §8.2: the routes, the fields and `advice_required`. §11: a lock row. History row |
| [rebalances.md](rebalances.md) | R10: the assign takes two more fields and may answer `advice_required`; nothing else of a proposal changes. §11 point 3 and "Still open": assigning is still the mandate; the advice behind an assignment is named, and a firm may ask for it. History row |
| [orders.md](orders.md) | R6: `adviceRecordId`. R15: `adviceRecord` on the item. §8.1: the two bodies. History row |
| [tenants.md](tenants.md) | A new rule R33: the advice settings on the item. §8: the field. History row |
| [compliance-role.md](compliance-role.md) | R12: the role also reads the history of an account's assignments, with `advice.read`. No permission changes. History row |
| [adviser-portal-portfolios.md](../adviser-portal/adviser-portal-portfolios.md) | Backend prerequisites: the assign takes two optional fields and may answer `advice_required`, whose detail the control shows as P13 says. No page rule changes before AD6. History row |
| [back-office.md](../backoffice/back-office.md), [customer-portal.md](../customer-portal/customer-portal.md) | None. Checked at acceptance: the tenant form sends no `advice`, and no page of the Customer Portal reads the portfolio of an account |
| [bff-adviser-portal.md](bff-adviser-portal.md), [bff-customer-portal.md](bff-customer-portal.md) | The route tables: the two new routes under `/accounts`, with "no page calls it yet"; for the Customer Portal, that both answer 403 and that `GET /accounts/{id}/portfolio` gives a Customer the short `advice` of R20 |
| [api-design.md](../api-design.md) | §4.2: `advice_required`. §6: the Portfolios row gains the two routes, the Orders row and the Tenants row the fields. §7.3, §7.6, §7.12: the setting, the assign, the link route, the history and the order. §3.1: no row changes; the owner note of `advice.manage` names the assign and the link route, and that of `advice.read` the history. Change log |
| [domain-model.md](../domain-model.md) | The section of the advice record: the advice link, the removal, `AdviceSettings`, `AdviceGate`, the two enums and `Order.AdviceRecordId`. Change log |
| [database-design.md](../database-design.md) | §9: the script, not written yet. §11.6: the three columns. A new section for `AssignmentAdviceLinks`, the two columns of `Tenants` and the column of `Orders`. Change log |
| [glossary.md](../glossary.md) | The two terms: accepted, not landed. "Portfolio": an assignment may name the advice it follows. "Recommendation (of an advice record)": named by an advice link. "Order": may name an advice record |
| [performance-roadmap.md](../roadmaps/performance-roadmap.md) §7, [future-plans.md](../future-plans.md) §16 | The history of assignments has a spec; what was removed before it has no end day |
| `laws/INDEX.md` (not in the repository) | Changed with this spec, on 2026-12-23: the parts read again for it |
| [function-plan.md](../function-plan.md) §7 | The row "Advice documents / SoA": the spec of AD5 is accepted and not built. History row. With the code: §3, what is built |
| [future-plans.md](../future-plans.md) §14 | AD5 has a spec and its state |
| [features/README.md](README.md), [README.md](../README.md), [index.md](../index.md) | Status: AD5 accepted, not landed. "Current work" of the README names this spec as open, after the advice record |

---

## 14. History

| Date | Change |
| --- | --- |
| 2026-12-23 | Written, for review. Twenty points wait for confirmation |
| 2026-12-23 | Accepted. The twenty points of §11 confirmed as recommended; the docs of §13 changed. "Found at acceptance" added to §11 |
| 2026-12-23 | [customer-portal-advice.md](../customer-portal/customer-portal-advice.md): R18, R20, §7, §8.1, the tests and point 15. A Customer reads a short `advice` on the read of an own account's portfolio, the name of the portfolio and the advice record it follows, only while the link reads `Follows`; the first form gave a Customer none. No other rule changed. Still accepted, not landed |
| 2026-12-23 | [adviser-portal-advice-records.md](../adviser-portal/adviser-portal-advice-records.md), [customer-portal-advice.md](../customer-portal/customer-portal-advice.md), [back-office-advice.md](../backoffice/back-office-advice.md): §9 names the portal specs of the pages, §9.1 the rich seed, and "Still open" that the pages have a spec. No rule changed but R18 and R20, in the row above. Accepted, not landed |
| 2026-12-23 | Landed. R19 says what a caller without `advice.read` gets. "Found while building" added to §11. §10 says what is tested and §12 where; the test plan and the suggested commits they held are gone |
| 2026-12-23 | [adviser-portal-advice-records.md](../adviser-portal/adviser-portal-advice-records.md): the choice of advice in the Assign control, "Link advice", the earlier assignments and the advice of an order landed, with the rich seed of §9.1. No rule changed |
| 2026-12-23 | [customer-portal-advice.md](../customer-portal/customer-portal-advice.md): the line on the page of a Customer's account landed, which reads the short `advice` of R20. No rule changed |
| 2026-12-23 | [back-office-advice.md](../backoffice/back-office-advice.md): the form of the two settings landed. No rule changed |
| 2026-12-23 | [advice-disclosure.md](advice-disclosure.md): R12 names the disclosure setting of a Tenant, an object beside `advice`. No rule changed. Accepted, not landed |
| 2026-12-23 | [advice-disclosure.md](advice-disclosure.md): disclosure for advice landed. No rule changed |
| 2026-12-24 | [advice-review.md](advice-review.md): R9 and R16, a new line and a removal close advice review reasons; R11, R25 and R27 name the spec of the review, its reasons about an assignment and its daily job. §2 "Out" and "Still open": the review has a spec. No rule of a link, of the gate or of the history changed. Accepted, not landed |
| 2026-12-24 | [advice-review.md](advice-review.md): landed. No rule changed |
| 2026-12-24 | R7, §7, §8.2 and point 8: a recommendation for a new account serves one account at a time. The Active assignment whose last line names it holds it; a removed assignment and an earlier line hold nothing. The refusal has a sentence of its own, which says what to do on the other account. R6: a recommendation for a new account is not named for an account that its record has a recommendation for. Found by the review of the advice items |
