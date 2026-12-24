---
title: "Advice records"
status: accepted
language: en
owner: ""
created: 2026-12-23
last_updated: 2026-12-25
related:
  - ../roadmaps/advice-roadmap.md
  - ../roadmaps/kyc-roadmap.md
  - ../roadmaps/custodial-roadmap.md
  - ../function-plan.md
  - ../future-plans.md
  - fact-finds.md
  - risk-profiles.md
  - portfolio-purpose.md
  - advice-assignments.md
  - advice-disclosure.md
  - advice-document.md
  - goal-projections.md
  - advice-review.md
  - portfolios.md
  - rebalances.md
  - customers.md
  - compliance-role.md
  - tenants.md
  - accounts.md
  - custody-modes.md
  - net-worth.md
  - advisory-fee-accrual.md
  - trade-fees.md
  - account-valuation.md
  - account-performance.md
  - valuation-history.md
  - due-diligence-decision.md
  - due-diligence-records.md
  - due-diligence-file-and-register.md
  - account-monitoring.md
  - bff-adviser-portal.md
  - bff-customer-portal.md
  - ../customer-portal/customer-portal.md
  - ../adviser-portal/adviser-portal.md
  - ../adr/0013-roles-authorization-single-user-table.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../glossary.md
  - ../known-issues/request-log-prints-record-requests.md
  - ../known-issues/resolved/departure-reason-can-be-avoided.md
---

# Advice records

Item **AD4** of [advice-roadmap.md](../roadmaps/advice-roadmap.md), step 4 of its §9: "the advice record". It writes the roadmap's **Q1**, **Q2**, **Q3**, **Q5**, **Q12**, **Q14** and **Q17** as rules, the rest of **Q13**, and **Q4**, **Q11** and **Q15** as far as they concern an advice record. It settles the point that the roadmap's §8.1 leaves to this spec, and it answers the points of the item's "Also decide".

Today the platform holds what a Customer told the firm ([fact-finds.md](fact-finds.md)), how much investment risk fits the Customer ([risk-profiles.md](risk-profiles.md)), and what the firm says each model portfolio is for ([portfolio-purpose.md](portfolio-purpose.md)). Nothing says what the firm advised the Customer to do, why, or what the Customer decided. An Adviser assigns a portfolio to an account, and the reason is in nobody's record.

This slice adds the **advice record** of a Customer: one piece of advice that a person of the firm gave to the Customer. It holds:

- the **nature and scope** of the advice, with its limits and the day they were explained to the Customer;
- one or more **recommendations**, each for one Custodial account or for a new one: assign a portfolio, keep the one it has, change it or remove it, with the reasons, the benefits, the risks and the alternatives considered;
- a free part for advice the platform cannot act on.

A person writes the record while it is **in preparation**. While they write, the platform compares the risk profile of the Customer with what the firm stated about each recommended portfolio. That is the **profile match**. A recommendation whose portfolio does not name the Customer's risk profile is a **departure**, and the record cannot be given until a person has written the reason for it.

Then the person **gives** the record. From that moment it is kept as it was: the texts, the fact find version it rests on, the risk profile assessment, each recommended portfolio with its target lines and its asset mix, the net worth of the Customer, the names of the people and the time. Nothing changes it afterwards. What comes later is added beside it: the **decision** of the Customer as a person of the firm records it, a later record that replaces it, or a withdrawal when it was recorded by mistake.

The Customer's Adviser or a TenantAdmin writes and gives. A ComplianceOfficer reads. The Customer reads the advice records that were given to them.

It links no assignment to advice and refuses no assignment (AD5). It makes no document (AD8), projects nothing (AD9), raises no review reason (AD10), records no disclosure (AD7) and has no page (AD6).

New: the tables `AdviceRecords`, `AdviceRecommendations`, `AdviceRecommendationGoals` and `AdviceDecisions`, and one column on `FactFindVersions` (one script); thirteen routes (§8); two permissions, `advice.read` and `advice.manage`; four glossary terms. No problem code, domain event, outbox event, setting, port, job or AppHost resource. No change to a portal, a BFF allow-list, a report, a seed or the simulator.

**Status is `accepted` (2026-12-23), landed 2026-12-23.** It is a build contract. Where the code and its tests are: §12. The twenty-six points of §11 were confirmed as recommended on 2026-12-23. The docs listed in §13 were changed with the acceptance, and the parts marked "with the code" when it landed. What building it found is in §11, "Found while building".

Nothing in this spec claims that advice which is recorded here is suitable, that a firm which uses it meets the Financial Markets Conduct Act 2013 or the code of conduct, or that a profile match says anything about a Customer (roadmap P1, P6). A status says what a person of the firm did.

---

## 1. Summary

| | Today | After this slice |
| --- | --- | --- |
| What the firm advised a Customer | Not held | An **advice record**: a title, the nature and scope, recommendations and a free part (R6 to R15) |
| Whose it is | — | The Customer's. A recommendation names one Custodial account of the Customer, or a new one (R6, R11) |
| What a recommendation says | — | `Assign` a portfolio, `Keep` the one the account has, `Change` it, or `Remove` it, with the reasons, the benefits, the risks and the alternatives (R11, R12) |
| The risk profile and the portfolio | Never compared | The **profile match** of each recommendation: `Named`, `NotNamed`, `NotStated` or `NoProfile` (R22) |
| A portfolio that does not name the Customer's profile | — | A **departure**. The record is given only with a reason for it (R23) |
| Advice with no fact find or no risk profile | — | Is taken. The record says that it rests on none (R27) |
| When advice is fixed | — | When a person **gives** the record, with the day and the channel (R25) |
| What a given record keeps | — | Its texts, the fact find version, the assessment, each portfolio as it was, the net worth, who gave it and who the Adviser was (R27) |
| A change of the fact find after advice | Every write replaces the one version | The version an advice record rests on is kept. The next write starts a new version (R28) |
| What the Customer decided | Not held | A **decision**, recorded by a person of the firm: `Accepted`, `Declined` or `AcceptedInPart`, with the day and the channel (R32) |
| Advice that is given again | — | A later record names the one it **replaces**. The earlier one stays as it was (R16, R34) |
| A record made by mistake | — | Is **withdrawn** with a note. It is kept (R35) |
| Who writes | — | The Adviser of the Customer, or a TenantAdmin, with `advice.manage` (R1 to R3) |
| Who reads | — | The same two and a ComplianceOfficer, with `advice.read`. The Customer reads the given records of their own (R1, R40) |
| The permissions of the fact find and the risk profile | `customers.manage`, `customers.manage-own`, `due-diligence.manage` | `advice.read` and `advice.manage`. No role gains or loses a route (R2) |

The rule that distinguishes this slice: a person advises, and the platform fixes what was advised. The platform chooses no portfolio and judges no advice. It compares two statements that people of the firm made, the risk profile of the Customer and the suited profiles of a portfolio, and it asks for a reason when they differ. When the record is given, the platform keeps everything the advice rested on, so that the firm can show it later as it was.

### 1.1 Worked example

The Customer of the two specs before: Riley Chen, a single person aged 40, of Adviser A. Riley has a complete fact find, version 1, with one goal, "Retire at 65". Riley's risk profile is Growth, from the assessment of 2026-12-23. Riley has no account yet.

The firm has two portfolios. "Balanced model" states the suited profile Balanced and has a growth share of 59.5 (portfolio-purpose §1.1). "Growth 80/20" states the suited profile Growth.

On 2026-12-23 Adviser A meets Riley and explains what the advice will cover. A opens a record, `POST /users/customers/{customerId}/advice-records`:

```json
{
  "title": "Investing your savings for retirement",
  "scope": {
    "text": "An investment plan for the $50,000 of savings you bring to us, held in an account with us and invested for your retirement.",
    "limits": "We give no advice on your mortgage, your insurance or your KiwiSaver fund. We recommend only portfolios of our own firm.",
    "explainedOn": "2026-12-23"
  }
}
```

→ 201 `{ "id": "…" }`. The record is `InPreparation`.

On 2026-12-29 A writes the recommendation and sends the whole document, `PUT /users/customers/{customerId}/advice-records/{adviceRecordId}`. The body is the one above, with the `rowVersion` of the read, and

```json
"recommendations": [
  {
    "accountId": null,
    "action": "Assign",
    "portfolioId": "<the id of Growth 80/20>",
    "goalIds": ["5c1e8a34-2f6b-4d09-b7a1-9e3d6c2f8a10"],
    "reasons": "You will not need this money for 25 years, and your answers show that you accept large falls in value in some years for higher growth. A portfolio with four fifths in shares fits both.",
    "benefits": "Higher expected growth over 25 years than a portfolio with more bonds.",
    "risks": "The value can fall by a third or more in a bad year and may take several years to come back. You may get back less than you paid in if you need the money early.",
    "alternatives": "Balanced model: smaller falls, and lower expected growth. You have the time to wait out the falls."
  }
],
"otherAdvice": "Keep three months of spending at the bank, outside this account, as you said you want to.",
"conduct": {
  "conflicts": "Our firm earns its advisory fee on the money in the account. We recommend no product of another provider.",
  "extraCare": null
}
```

→ 204. `GET` on the same path now returns the record with `"missing": []` and, on the recommendation, `"profileMatch": "Named"`: Riley's profile is Growth, and "Growth 80/20" names Growth.

A gives the record that day, by email after a call, `POST …/{adviceRecordId}/give`:

```json
{ "givenOn": "2026-12-29", "channel": "Email", "rowVersion": "<base64>" }
```

→ 204. The record is `Given`. It now keeps version 1 of Riley's fact find, the assessment of 2026-12-23 with the profile Growth, "Growth 80/20" with its description, its objective, its suited profiles, its target lines and its asset mix as they are at that moment, Riley's net worth, and the names of A as the person who gave it and as Riley's Adviser.

On 2026-12-31 Riley rings and accepts. A records it, `POST …/{adviceRecordId}/decisions`:

```json
{
  "outcome": "Accepted",
  "decidedOn": "2026-12-31",
  "channel": "Phone",
  "understanding": "Riley described the fall of a third in their own words and said that they would leave the money invested. I asked what would make them take it out early: nothing they expect.",
  "note": null,
  "rowVersion": "<base64>"
}
```

→ 204.

| Who asks | Request | Answer |
| --- | --- | --- |
| Adviser A, before the give | The same record with `"portfolioId"` of "Balanced model" | 204. The read says `"profileMatch": "NotNamed"`, and `missing` of the recommendation holds `DepartureReason` |
| Adviser A | `give` on that record | 400 `errors.Recommendations`. The portfolio does not name Riley's risk profile, and no reason is written (R23) |
| Adviser A | The record again with a `departureReason`, then `give` | 204, 204. The given record keeps `NotNamed` and the reason. Nothing is refused because of the direction of a departure |
| Adviser A, for a Customer with no assessment | A recommendation of any portfolio, then `give` | 204. `profileMatch` is `NoProfile` and `riskProfile` is `null`: the record says that it rests on no risk profile (R22, R27) |
| Adviser A | `PUT` on the given record | 400 `errors.Status`. A given record is not changed (R31) |
| Adviser A, on 2027-01-05 | `PUT /users/customers/{customerId}/fact-find` with a new line | 204. Riley's fact find now has version 2 as its working version. Version 1 stays as the advice record found it (R28) |
| A TenantAdmin, later | Changes the suited profiles of "Growth 80/20" to Aggressive | 204, as today. Riley's advice record still shows the portfolio as it was given, with `Named` (R27, R31) |
| Riley, in the Customer Portal's session | `GET /users/me/advice-records/{adviceRecordId}` | 200: the scope, the recommendation with the portfolio as it was, the profile match, the decision. No `conduct`, no `understanding`, and no id of a person (R40) |
| Riley | `GET /users/customers/{customerId}/advice-records` | 403, as on every `/users/customers` route |
| Adviser B, who is not Riley's Adviser | The same route | 404 |
| A ComplianceOfficer of the Tenant | The same route; `GET /advice-records` | 200, 200. Every write → 403 |
| Adviser A, after a review in a year | A new record with `"replaces"` naming this one and a `changeFromEarlier`, then `give` | 204. The record of 2026 reads `replacedBy`; nothing in it changes (R34) |
| Anyone | `GET /accounts/{id}/portfolio`, an assign, a rebalance | As today. Nothing of this slice is in them (AD5) |

What the example shows:

- **Two steps.** A record is written over days, and then given once. Only the second step fixes anything.
- **The platform compares and asks.** It does not pick "Growth 80/20", and it does not refuse "Balanced model". It asks for a reason.
- **What was given stays.** The fact find, the portfolio and the firm's statement about it all change later. The record does not.
- **The Customer reads their advice**, and not the firm's notes about its own conduct.

---

## 2. Scope

**In**

- Domain: `AdviceRecord` with its recommendations and its decisions; the enums `AdviceRecordStatus`, `AdviceAction`, `ProfileMatch`, `AdviceChannel`, `AdviceOutcome` and `AdviceGap`; what a record still needs before it is given; what a give keeps. `FactFind` keeps a version and starts the next one.
- Application: six commands and five queries under `src/Application/AdviceRecords/`; two queries and one changed command under `src/Application/FactFinds/`; the two permissions in `RolePermissions`, and their names on the routes of the fact find and the risk profile.
- Database: one script for the four tables and the column.
- HTTP: the thirteen routes of §8.
- Tests: §10, with the cross-tenant 404 and the 404 of another Adviser's Customer.

**Out**

- An assignment that names an advice record, a mark on an assignment with no advice, and a refusal of one (AD5; roadmap Q8). No assign, rebalance or order reads an advice record in this slice.
- The advice document, and the event that makes it (AD8).
- The disclosure texts of a firm, the line that says a disclosure was given, the Customer's acknowledgement of it, and a stop while the disclosure of regulation 229D is missing (AD7).
- A projection of a goal, and the projection that an advice record keeps (AD9).
- A review reason, the firm's interval and a "no new advice" decision (AD10). This slice keeps what AD10 compares (R44). They have their spec: [advice-review.md](advice-review.md) (accepted and landed 2026-12-24).
- A page in the Adviser Portal, the Customer Portal or the Back Office, and the prefix `/advice-records` on the Adviser Portal BFF (AD6).
- A second person who looks at an advice record before it is given, and the Tenant setting that asks for one (roadmap Q5; point 16).
- A portfolio that the platform proposes, a list of the portfolios that name the Customer's risk profile, and a filter of `GET /portfolios` by a suited profile (roadmap Q1, P1; AD17).
- A recommendation about an External account, an Instrument, an order, an amount to pay in, insurance, a loan or a KiwiSaver fund, as structured lines. An Adviser writes such advice in the free part (roadmap Q13; AD18).
- A recommendation per goal with its own risk profile. A Customer has one risk profile (risk-profiles point 14).
- Whether a Customer is a retail client or a wholesale client (AD16), and whether a piece of advice is regulated financial advice (R8).
- Whether the person who gives a record may give that kind of advice, and a record of their competence (AD15).
- A write by the Customer, and the Customer's own tick that they read or accept the advice (AD11; roadmap P9).
- An advice record of two people together. Households and joint accounts are not built (function-plan §7).
- A complaint of a Customer about advice (AD14).
- A copy of a file with an advice record, such as a research report or a signed form.
- A copy of the fee schedules, of the holdings of an account or of its return in a given record (R30).
- A change of a given record, and a history of the changes made to a record in preparation (R20, R31).
- A delete of a given record, a keep-until day, and the end of retention: kyc-roadmap KY16 (roadmap Q14).
- A field on the Customer item, on the account item or on the portfolio item (R42).
- A notice to the person about what is collected and why (Privacy Act 2020, principle 3), and the consent of a Customer to the regulator reading their records. Both are the firm's.
- A change to the request log ([known issue](../known-issues/request-log-prints-record-requests.md)).

---

## 3. Stories

1. As an Adviser I write down what my advice to a Customer covers and what it does not, and the day I explained that to them.
2. As an Adviser I recommend a portfolio for an account of my Customer, or for a new account, and I write why, what it may bring, what can go wrong and what else I looked at.
3. As an Adviser I see, while I write, whether the portfolio I recommend names my Customer's risk profile, and I write my reason when it does not.
4. As an Adviser I save the record and finish it after the next meeting, and I see what it still needs.
5. As an Adviser I give the record, and from then on nobody can change what I advised, myself included.
6. As an Adviser I record what the Customer decided, on which day and how they told me, and what I did to check that they understood.
7. As an Adviser I give new advice a year later that replaces the earlier one, and I say what it changes.
8. As an Adviser I withdraw a record that I gave under the wrong Customer.
9. As a TenantAdmin I read every advice record of my firm, and I find those with a departure.
10. As a ComplianceOfficer I read the advice records of any Customer of my firm with what each rested on, and I change nothing.
11. As a Customer I read the advice I was given, with the portfolio as it was recommended to me, and what I decided.
12. As an Adviser I cannot read the advice records of another Adviser's Customer, and I cannot tell whether that Customer exists.
13. As the firm I can show, years later, what a piece of advice rested on, although the fact find, the portfolio and the people have changed since.
14. As the author of the next items I find a recommendation with an id for an assignment to name (AD5), a given record to print (AD8), and what a review compares (AD10).

---

## 4. Rules

### 4.1 Access and common rules

| ID | Rule |
| --- | --- |
| R1 | **Access.** The reads under `/users/customers/{customerId}/advice-records` and `GET /advice-records` take `advice.read`. The writes under `/users/customers/{customerId}/advice-records` take `advice.manage`. All of them have the scope of every `/users/customers` route (customers R17; compliance-role R11): a TenantAdmin and a ComplianceOfficer the Customers of the Tenant, an Adviser the Customers assigned to them. `GET /users/me/advice-records` and `GET /users/me/advice-records/{adviceRecordId}` take `users.me`. Missing or dead Bearer → 401, never 302. A SystemAdmin and a Customer on the staff routes → 403; a ComplianceOfficer on a write → 403. A caller of a disabled Tenant → 403 (identity-auth §4.5). A Customer of another Tenant, a Customer who is not assigned to the calling Adviser, an id that is not a Customer, and an unknown id → 404, not 403. An `{adviceRecordId}` that is not an advice record of that Customer → 404. `{customerId}`, `{adviceRecordId}` and every JSON `id` are PublicIds. This is the roadmap's Q4. |
| R2 | **Two permissions for advice.** `advice.read`: read the fact find, the risk profile and the advice records of a Customer, and the firm's risk questionnaire. A TenantAdmin, an Adviser and a ComplianceOfficer hold it. `advice.manage`: write a fact find, record and withdraw a risk profile assessment, preview a set of answers, and write, give, decide on and withdraw an advice record. A TenantAdmin and an Adviser hold it. A SystemAdmin and a Customer hold neither. The routes of [fact-finds.md](fact-finds.md) and [risk-profiles.md](risk-profiles.md) take the two names in the place of `customers.manage`, `customers.manage-own` and `due-diligence.manage`: each read `advice.read`, each write and the preview `advice.manage`. `tenants.manage` stays on the four routes of a questionnaire where it is today. No role gains or loses a route by this, and a test of the role table asserts it. The scope does not change: `CustomerScope` still gives the whole Tenant to a holder of `customers.manage` or `due-diligence.manage`, and every role that holds `advice.read` holds one of the three Customer names. `due-diligence.manage` is then on no route of advice (compliance-role R10; roadmap P3). A holder of `advice.read` holds `accounts.read`, which the net worth takes (fact-finds R22). |
| R3 | **Who writes.** The Adviser of the Customer or a TenantAdmin writes, gives, records a decision and withdraws. One person is enough: nothing read asks for a second person, and the duty is on the person who gives the advice (roadmap Q5). The person who gives a record need not be the one who wrote it. A ComplianceOfficer reads and does not write. A Customer writes nothing (roadmap P9; custodial-roadmap D6). |
| R4 | **Any Customer.** The advice records of a Disabled Customer, of a restricted Customer and of a Customer whose business relationship has ended are read and written as any other. A Customer that is a company or a trust has advice records as a person has (roadmap Q16). No rule of this spec reads `UserStatus`, a restriction, the end of a relationship, the state of a due diligence record or the kind of holder. |
| R5 | **The platform recommends nothing.** A person chooses every portfolio, every action and every word of a record. No route of this spec returns a portfolio that the platform chose, a list of portfolios for a Customer, or a text that the platform wrote. The platform works out the profile match of a portfolio that a person named (R22) and what a record still needs (R21). This is the roadmap's Q1. |

### 4.2 The advice record

| ID | Rule |
| --- | --- |
| R6 | **Advice record.** The record of one piece of advice that a person of the firm gave, or is preparing to give, to one Customer: the nature and scope, the recommendations and the other advice, with what it rests on. It belongs to the Customer, not to an account (roadmap Q3). A Customer has none, one or many, and may have several in preparation and several given at one time: two pieces of advice with two scopes are two records. Creating a Customer creates none. |
| R7 | **Status.** One of three. `InPreparation`: a person writes it, and nothing of it is advice yet. `Given`: a person gave it to the Customer; it is kept as it was (R27, R31). `Withdrawn`: a given record that a person of the firm says was recorded by mistake (R35). A record goes from `InPreparation` to `Given` and from `Given` to `Withdrawn`, and never back. A record in preparation can be discarded, which removes it (R20). |
| R8 | **One record for every kind of advice.** An advice record does not say whether it is regulated financial advice under the Act, advice to enter a discretionary investment management service, or advice given as part of one. It has no field for it, and no field for a retail or a wholesale client. The first recommendation of a portfolio is advice whichever licence the firm holds; for a later change inside a discretionary service the Act draws the line otherwise (§11), and where it falls for a firm is that firm's legal question. So the firm decides when something it tells a Customer needs a record, and the platform asks for none: no flow of this slice waits for an advice record. This is the roadmap's Q2, and the point its §8.1 leaves to this spec. |
| R9 | **Title.** `title` says what the advice is about, for the Customer and for a list: trimmed, 1 to 100 characters, required from the first write, else 400 `errors.Title`, `Title is required and must be at most 100 characters.` |
| R10 | **Nature and scope.** `scope` is `null` or `{ text, limits, explainedOn }`. `text`: what the advice covers, in words; `null`, or trimmed, 1 to 2,000 characters. `limits`: what the advice does not cover and what limits it, in words, as the Customer was told: for example the products or providers it is confined to, that it rests on little information, or that it relies on another person's assessment; `null`, or trimmed, 1 to 2,000 characters. `explainedOn`: the day the person explained the nature and scope to the Customer; `null`, or a day as `yyyy-MM-dd` from 1900-01-01 to the day after the current UTC day. Else 400 `errors.Scope`. A record is given only with a `text` and an `explainedOn` (R21), and `explainedOn` is not after the day the advice is given (R25). `limits` stays optional: the platform cannot tell advice with no limit from advice whose limits were not written. |
| R11 | **Recommendations.** `recommendations` is a list of 0 to 20 entries, `{ id, accountId, action, portfolioId, goalIds, reasons, benefits, risks, alternatives, whatChanges, departureReason }`. `accountId` is `null`, which means a new Custodial account that the Customer does not have yet, or the id of a Custodial account of this Customer that is `Open`. An External account, a `Closed` account, an account of another Customer and an unknown id are all refused in one way. An account is named by at most one recommendation of a record; several recommendations may be for a new account. `action` is required: `Assign` (assign this portfolio to an account that follows none), `Keep` (keep the portfolio the account follows), `Change` (assign this portfolio in the place of the one the account follows) or `Remove` (take the portfolio off the account). A new account takes `Assign` only. `portfolioId` is required for `Assign` and `Change`, and is the id of a portfolio of the Tenant; it must be `null` or left out for `Keep` and `Remove`. Any Adviser may name any portfolio of the Tenant, as any Adviser may assign it (portfolios PB1). The recommendations are stored and returned in the order sent. Anything else → 400 `errors.Recommendations`, with a message that names the field and the rule and no value. Whether the account follows a portfolio, and whether the portfolio is active, is asked when the record is given (R26). |
| R12 | **The texts of a recommendation.** Each is `null`, or trimmed, 1 to 2,000 characters; an empty string is stored as `null`. `reasons`: why the person recommends this, for this Customer. `benefits`: what following it may bring. `risks`: what can go wrong, and what that would mean for the Customer. `alternatives`: what else the person considered, and why not that. `whatChanges`: for `Change` and `Remove`, what leaving the present portfolio means for the Customer: what is sold, what it costs, and what is given up. `departureReason`: R23. A record is given only when each recommendation has `reasons` and `risks`, and each `Change` and `Remove` has `whatChanges` (R21). `benefits` and `alternatives` are never asked for. A text that is too long → 400 `errors.Recommendations`. |
| R13 | **The goals a recommendation serves.** `goalIds` is a list of 0 to 20 ids of goals of the Customer's fact find (fact-finds R17), each once. Each must be a goal that the working version of the fact find names, at the write and again at the give; else 400 `errors.Recommendations`. A goal may be named by several recommendations, and a recommendation may name none. The platform reads nothing from the link in this slice; AD9 projects a goal, and the advice document says which account serves which goal. A projection of a record is of a goal of the fact find too, whether a recommendation serves that goal or not ([goal-projections.md](goal-projections.md) R27; accepted and landed 2026-12-23). |
| R14 | **Other advice.** `otherAdvice`: advice the platform cannot act on, in words, for example about money held elsewhere, a debt, or what to keep at the bank; `null`, or trimmed, 1 to 4,000 characters, else 400 `errors.OtherAdvice`. It is part of what the Customer was advised, and the Customer reads it. A record is given only with at least one recommendation or with `otherAdvice` (R21). |
| R15 | **The firm's part.** `conduct` is `null` or `{ conflicts, extraCare }`, each `null`, or trimmed, 1 to 2,000 characters, else 400 `errors.Conduct`. `conflicts`: the conflicts of interest the person knew of, and how the Customer's interests were put first. `extraCare`: what more the person did for this Customer, where the Customer's circumstances called for more care, so that the Customer could understand the advice and decide. Neither is asked for by any rule of the platform. They are the firm's notes about its own conduct, they are kept with the record when it is given, and the Customer does not read them (R40; roadmap Q11). They hold no fact of a due diligence record (R45). |
| R16 | **Replaces.** `replaces` is `null` or the id of an advice record of the same Customer that is `Given`; else 400 `errors.Replaces`, `Replaces must be a given advice record of the customer.` `changeFromEarlier`: what this advice changes of the earlier advice, and what that means for the Customer; `null`, or trimmed, 1 to 2,000 characters; it is taken only with `replaces`, else 400 `errors.ChangeFromEarlier`. A record that names one is given only with a `changeFromEarlier` (R21), and only while the named record is still `Given` and no other given record replaces it (R25). What a replacement does to the earlier record is R34. |

### 4.3 A record in preparation

| ID | Rule |
| --- | --- |
| R17 | **Create.** `POST /users/customers/{customerId}/advice-records` → 201 `{ "id" }`. The body is the document of R18 without `rowVersion`; only `title` is required. The record is `InPreparation`. The route takes no `Idempotency-Key`: a second equal request makes a second record, which a person discards. The body may carry `projections`, as R18 says. |
| R18 | **Save.** `PUT /users/customers/{customerId}/advice-records/{adviceRecordId}` → 204, for a record that is `InPreparation`. The body is the whole document: `title`, `scope`, `replaces`, `changeFromEarlier`, `recommendations`, `otherAdvice`, `conduct` and `rowVersion`. A part that is left out is read as `null`, or as an empty list for `recommendations`, so a write replaces everything: what the body does not carry is cleared. A recommendation may carry the `id` the read returned, and then stays the same recommendation; an entry without an `id` is a new one; an `id` that is not a recommendation of this record, and the same `id` twice → 400 `errors.Recommendations`. A body with `tenantId`, `customerId`, `status`, `profileMatch`, `missing`, `given` or any field this spec does not name → 400. A save checks the shape of what it carries (R9 to R16) and never what a record still needs (R21): a record with no scope and no recommendation is saved. The document also takes `projections`, a list of 0 to 20 goal projections, each with a goal, a currency and what a person counts towards the goal; its checks answer 400 `errors.Projections`, and a write that leaves it out clears it ([goal-projections.md](goal-projections.md) R27, R28; accepted and landed 2026-12-23). |
| R19 | **Every write after the first.** Save, discard, give, a decision and a withdrawal carry `rowVersion`, the value the read of the record returned; missing → 400 `errors.RowVersion`, stale → 409 `stale_row_version`. Each of them changes it. A record that is not in the status the action needs → 400 `errors.Status`, `The advice record is <status> and cannot be <saved / discarded / given / decided on / withdrawn>.` No `Idempotency-Key`: the status and the row version make a repeat a 400 or a 409. |
| R20 | **Discard.** `POST …/{adviceRecordId}/discard` with `{ rowVersion }` → 204, for a record that is `InPreparation`. The record and its recommendations are removed, and its id answers 404 from then on. It was a working paper and never advice: nothing of it was given, and nothing names it. What a save replaced is not kept either. A record that was given is never removed (R36). |
| R21 | **What a record still needs.** The read of a record in preparation returns `missing`: the names of what stops a give, as they are at that read. On the record, in this order: `Scope` (no `scope.text`), `ScopeExplainedOn` (no `scope.explainedOn`), `Content` (no recommendation and no `otherAdvice`), `ChangeFromEarlier` (a `replaces` with no `changeFromEarlier`), `Replaces` (the named record is not `Given` any more, or another given record replaces it). On each recommendation, in this order: `Reasons`, `Risks`, `WhatChanges` (a `Change` or a `Remove` without it), `DepartureReason` (R23), `Account` (R26), `Portfolio` (R26), `Goals` (a goal that the working version of the fact find no longer names). A record with nothing missing can be given. `missing` says what the platform asks for. It does not say that a record with nothing missing is good advice (R48). Since [advice-disclosure.md](advice-disclosure.md) (R32; accepted and landed 2026-12-23) the names of the record may end with `Disclosure`: the Tenant's disclosure setting is on, and the first stage of the Customer's disclosure is `Incomplete` at the read. A projection says what stops it in its own `missing`, as a recommendation does, and adds no name to those of the record ([goal-projections.md](goal-projections.md) R29, R30; accepted and landed 2026-12-23). |

### 4.4 What the platform works out

| ID | Rule |
| --- | --- |
| R22 | **Profile match.** For a recommendation that has a portfolio: what the firm's statement about that portfolio says of the Customer's risk profile. The portfolio is the one named, and for `Keep` the one the account follows. The risk profile is the profile set in the Customer's current assessment (risk-profiles R27). One of four values. `NoProfile`: the Customer has no current assessment. Otherwise the answer of `Portfolio.MatchFor` for that profile and the firm's current list of risk profiles (portfolio-purpose R28): `Named`, the portfolio names the profile among its suited profiles; `NotNamed`, it names others and not this one; `NotStated`, it names none that is on the firm's current list. A recommendation with no portfolio, which is a `Remove`, and a `Keep` on an account that follows none, has `null`. `NotStated` and `NoProfile` mean that nothing was compared. They are never read as "suits" or as "does not suit". `NotStated` asks for a reason all the same (R23; accepted and landed 2026-12-25). |
| R23 | **The departure, and the reason that is asked for.** A recommendation whose profile match is `NotNamed` is a **departure**: the person recommends a portfolio that the firm's own statement does not name for this Customer's risk profile. `departureReason` says why, in words. A record with a departure and no `departureReason` on it is not given: 400 `errors.Recommendations`, `A recommendation of a portfolio that does not name the customer's risk profile needs a DepartureReason.` A recommendation whose profile match is `NotStated` is no departure, since the firm stated nothing to depart from, and it needs a `departureReason` too, with the same refusal: the person says why they recommend a portfolio that the firm states for no risk profile. Without it, a person who may state the suited profiles of a portfolio could take them off, or use a new portfolio with none, and be asked for nothing (accepted and landed 2026-12-25; [departure-reason-can-be-avoided.md](../known-issues/resolved/departure-reason-can-be-avoided.md)). That reason is the one thing the platform asks for because of what it worked out. Nothing is refused because of a departure, whatever its direction: a portfolio with more risk than the profile and one with less are treated alike, and the platform does not know which it is. `Named` and `NoProfile` ask for no reason. A `departureReason` that is not asked for is kept. A record that was given with a `NotStated` and no reason, before this rule, stays as it is (R31; accepted and landed 2026-12-25). |
| R24 | **As it is now, then as it was.** While a record is in preparation, the profile match, the risk profile, the fact find and each portfolio in its read are those of the moment of the read. So a new assessment, a new purpose of a portfolio or a new version of the questionnaire changes what the read of a record in preparation says, and may add or take away a departure. When the record is given, the platform works the profile match out once more, in the transaction of the give, and keeps it (R27). It is never worked out again. |

### 4.5 Giving a record

| ID | Rule |
| --- | --- |
| R25 | **Give.** `POST …/{adviceRecordId}/give` with `{ givenOn, channel, adviserId, rowVersion }` → 204, for a record that is `InPreparation`. `givenOn`: the day the advice was given to the Customer, as the person types it; a day as `yyyy-MM-dd` from 1900-01-01 to the day after the current UTC day, and not before `scope.explainedOn`; else 400 `errors.GivenOn`, `GivenOn is required and must be a date from the day the nature and scope was explained to the day after the current UTC day.` `channel`: how it was given, `InPerson`, `Phone`, `VideoCall`, `Email`, `Post` or `Other`; else 400 `errors.Channel`. `adviserId`: the Adviser who gave the advice, when that is not the Adviser to whom the Customer is assigned now, for example because the Customer was assigned to another Adviser before the advice was recorded; left out or `null`, it is the Adviser of the Customer at that moment. A TenantAdmin names any Adviser of the Tenant, of any status, since the person may have left the firm; an Adviser names only themself; else 400 `errors.AdviserId`, the same for an Adviser of another Tenant as for an unknown id. It is looked at after the row version and the status, and before what the record still needs. The platform does not check that the Customer was assigned to that person on `givenOn`: it keeps no history of a Customer's Advisers, and it takes the name as it takes the day (accepted and landed 2026-12-24). The record must need nothing more (R21): each name of `missing` is refused at its key, `errors.Scope`, `errors.Content`, `errors.ChangeFromEarlier`, `errors.Replaces` or `errors.Recommendations`, with a message that names what is missing and no value. The give is one database transaction: it checks, keeps what R27 lists and sets the status, or it changes nothing. In a Tenant whose disclosure setting is on, a give that passes every check of this spec is taken only when the first stage of the Customer's disclosure was complete as of `givenOn`, else 400 `disclosure_required` ([advice-disclosure.md](advice-disclosure.md) R32; accepted and landed 2026-12-23). The give also raises the domain event `AdviceRecordGiven`, stored in the outbox in the same transaction; its handler makes the advice document ([advice-document.md](advice-document.md) R5, R6; accepted and landed 2026-12-23). A give waits for no document. A record with a projection that cannot be worked out is not given: 400 `errors.Projections` ([goal-projections.md](goal-projections.md) R30; accepted and landed 2026-12-23). The give also closes advice review reasons of the Customer, in its transaction: those about the record it replaces, and those about the Customer ([advice-review.md](advice-review.md) R26; accepted and landed 2026-12-24). |
| R26 | **The account and the portfolio at the give.** A recommendation says what to do from where the account is, so the give asks where it is. An account that is named must be `Open` and a Custodial account. `Assign` needs an account with no Active assignment, or a new account. `Keep`, `Change` and `Remove` need an account with an Active assignment. `Change` needs a portfolio other than the one the account follows. A portfolio that is named must be active. A recommendation that fails one of these has `Account` or `Portfolio` in its `missing`, and the give → 400 `errors.Recommendations`, with a message that names the rule, for example `An Assign needs an account that follows no portfolio. Use Change or Keep.` The give reads the account and its assignment; it does not lock them, and it changes neither. An assignment made a moment later does not undo a record that was given. |
| R27 | **What a given record keeps.** Its title, its scope, its recommendations with every text, its other advice and the firm's part, as they were written. `givenOn` and `channel`; `givenAt`, the time of the give; the person who gave it and the Adviser, each with the id and with the name as it was then (roadmap Q17). The Adviser is the one the give names (R25; accepted and landed 2026-12-24), else the Adviser of the Customer at that moment. The fact find: the working version of the Customer's fact find at that moment, by its number (R28), or none when the Customer has no fact find. The risk profile: the Customer's current assessment at that moment, by its id, with the name and the description of the profile set, or none when the Customer has no current assessment (R29). The net worth of the Customer as the net worth read gives it at that moment: `asOf`, `currencies`, `folded` and `byCustodyMode` (fact-finds R22). For each recommendation: its profile match; the portfolio as its read gives it at that moment, which is the name, the base currency, the description, the objective, the suited profiles with `onList`, `purposeStatedAt`, `purposeStatedBy` (accepted and landed 2026-12-25; `null` for a record that was given before), the target lines with the symbol, the name, the weight and the asset categories of each, and the asset mix with the growth share (portfolio-purpose R29); for `Keep`, `Change` and `Remove`, the id and the name of the portfolio the account followed. A record that rests on no fact find or on no risk profile is given as any other, and its read says so with `null`. The give also keeps the state of the first stage of the Customer's disclosure as of `givenOn`, `Complete` or `Incomplete` ([advice-disclosure.md](advice-disclosure.md) R34; accepted and landed 2026-12-23). The give also keeps each projection: its inputs, the value of each account, the assumptions with their version, the day and the figures ([goal-projections.md](goal-projections.md) R31; accepted and landed 2026-12-23). |
| R28 | **The fact find version is kept.** The give marks the working version of the Customer's fact find as **kept**, with the time, and moves the row version of the fact find. A kept version is never changed again. It stays the working version until the next write of the fact find: that write starts a new working version with the next number and the same content, and then applies what it carries (fact-finds R5). So two records that are given with no write between them rest on one version, and a fact find that no advice rests on still has one version. A write of the fact find that read before the give answers 409 `stale_row_version`. A goal stays the same goal across the versions (fact-finds R17), and its row is removed only when no version names it and no recommendation of a record in preparation does. The withdrawal of an advice record does not take the mark back. A projection of a record keeps the row of its goal in the same way ([goal-projections.md](goal-projections.md) R27; accepted and landed 2026-12-23). A no-new-advice decision marks the working version as kept in the same way, so a kept version is one that given advice or such a decision rests on ([advice-review.md](advice-review.md) R31; accepted and landed 2026-12-24). |
| R29 | **The assessment it rests on.** An assessment never changes (risk-profiles R20), so the record keeps its id, and the name and the description of the profile so that they read the same whatever comes later. An assessment that a given record rests on can still be withdrawn (risk-profiles R26): it was recorded by mistake, and that must be sayable. Nothing in the advice record changes. The staff read of the record then says `"withdrawn": true` on its `riskProfile`, and the profile match stays as it was given. What the firm does about advice that rested on a wrong assessment is the firm's decision: a new record that replaces it, or a withdrawal. AD10 raises the reason: `AssessmentWithdrawn`, for each record in force that rests on the assessment and that the Customer did not decline ([advice-review.md](advice-review.md) R15; accepted and landed 2026-12-24). |
| R30 | **What it does not copy.** The advisory fee schedule and the trade fee schedule: both are dated and a row in effect never changes (advisory-fee-accrual R6, R7; trade-fees R9 to R11), so the schedules of the given day can be read on any later day. The holdings and the value of each account: the valuation of an account on a past day gives them (`GET /accounts/{id}/valuation?date=`; account-valuation R2). Its return: account-performance. The texts of the questions and the answers of the assessment: its version never changes (risk-profiles R6). The disclosure a Customer was given: AD7. AD8 decides what the advice document prints of the fees, and reads them by the given day. |
| R31 | **Never changed.** Nothing of R27 is changed by any later write: not by a save, which a given record refuses, a new version of the fact find, a new or a withdrawn assessment, a new purpose or new weights of a portfolio, a disabled portfolio, a closed account, a new version of the questionnaire, a reassignment of the Customer or a rename of a person (roadmap P2). Three things are added beside it and change nothing in it: a decision (R32), a later record that replaces it (R34) and a withdrawal (R35). The disclosure state that a give keeps is part of it: a later disclosure line, a withdrawal of one and a later version of the disclosure statement change nothing in a given record (advice-disclosure R34). A kept projection is part of it: new assumptions of the firm, a new price and a new version of the fact find change nothing in it ([goal-projections.md](goal-projections.md) R31; accepted and landed 2026-12-23). |

### 4.6 After a record was given

| ID | Rule |
| --- | --- |
| R32 | **Decision.** `POST …/{adviceRecordId}/decisions` with `{ outcome, decidedOn, channel, understanding, note, rowVersion }` → 204, for a record that is `Given`. It records what the Customer decided, as a person of the firm heard it (roadmap Q12, P9). `outcome`: `Accepted`, `Declined` or `AcceptedInPart`, required, else 400 `errors.Outcome`. `decidedOn`: the day the Customer said so; a day as `yyyy-MM-dd` from `givenOn` to the day after the current UTC day, required, else 400 `errors.DecidedOn`. `channel`: how the Customer said so, a value of R25, required. `understanding`: what the person did to check that the Customer understood the advice, its risks and what following it means; trimmed, 1 to 2,000 characters, required, else 400 `errors.Understanding`. `note`: what else was said; `null`, or trimmed, 1 to 2,000 characters; required for `AcceptedInPart`, where it says which part the Customer accepted; else 400 `errors.Note`. A decision keeps who recorded it, with the name as it was then, and when. |
| R33 | **Decisions are added, never changed.** A record may get more than one decision: a Customer who accepted a part accepts the rest, or a person corrects what they recorded. Each is a new line, and no line is changed or removed. **The decision** of a record is the line recorded last. A record with no line has no decision, which is a state of its own: the Customer has not answered, or nobody recorded it. A decision changes nothing else: it assigns no portfolio, opens no account and proposes no rebalance. |
| R34 | **Replaced.** A given record is **replaced** while a later record that is `Given` names it in `replaces`. Nothing is written to the earlier record: the reads work it out and return `replacedBy`, the id, the title and the given day of the later one. A given record that is not replaced is **in force**. A record is replaced by at most one record (R16, R25), and a record replaces at most one, so the records of one line of advice form a chain. When the later record is withdrawn, the earlier one is in force again. A replaced record is not withdrawn (R35), so a chain is taken back from its last record, one at a time, and at most one record of a chain is in force. A replaced record is read as any other, by the Customer too. |
| R35 | **Withdraw.** `POST …/{adviceRecordId}/withdraw` with `{ note, rowVersion }` → 204, for a record that is `Given`. `note`: why, in words; trimmed, 1 to 1,000 characters, required, else 400 `errors.Note`. A record that is replaced (R34) is refused, 400 `errors.Status`, `A later advice record replaces this one. Withdraw that one first.`: with the middle of a chain gone, the first record would be in force beside the last, and the Customer would have two pieces of advice about one thing. The withdrawal takes the lock of the give (R25), so a give cannot replace the record in the same moment. The record is `Withdrawn`: it keeps everything of R27 and its decisions, and gains who withdrew it, with the name as it was then, when, and the note. It is for a record that was given by mistake: under the wrong Customer, twice, or before it was finished. It is not for advice that turned out badly or that the firm has changed its mind about; that advice was given, and a later record replaces it. The platform cannot tell the two apart, and the note is what the firm says. A withdrawn record takes no decision. A withdrawal is not taken back. Anyone who may write for the Customer may withdraw, the person who gave the record or another. The staff read a withdrawn record as any other, and the Customer does not read it (R40). A withdrawal also closes the open advice review reasons about the record, in its transaction ([advice-review.md](advice-review.md) R28; accepted and landed 2026-12-24). |
| R36 | **Nothing is removed.** A record that was given is never deleted, withdrawn or not, and neither is a decision, a kept version of a fact find or an assessment. This spec shows no keep-until day. The licence condition that was read asks for at least 7 years from the latest of four days (§11); that is a minimum, and what a removal after it would be is kyc-roadmap KY16. This is the roadmap's Q14. |

### 4.7 The reads

| ID | Rule |
| --- | --- |
| R37 | **One record.** `GET /users/customers/{customerId}/advice-records/{adviceRecordId}` → 200 with the item of §8.1: `id`; `status`; `title`; `scope`; `replaces` and `replacedBy`, each `null` or `{ id, title, givenOn }`; `changeFromEarlier`; `factFind`, `null` or `{ version, missing }`, with `missing` as fact-finds R19 gives it for that version; `riskProfile`, `null` or `{ assessmentId, statedOn, profile, profileDescription, withdrawn }`; `netWorth`; `recommendations`; `otherAdvice`; `conduct`; `missing`; `given`, `null` or `{ on, channel, at, by: { id, name }, adviser: { id, name } }`; `decision`, the line recorded last or `null`, and `decisions`, every line with the latest first, each `{ outcome, decidedOn, channel, understanding, note, recordedBy: { id, name }, recordedAt }`; `withdrawn`, `null` or `{ by: { id, name }, at, note }`; `updatedBy` (`{ id, name }`) and `updatedAt`, the last write while it was in preparation; `rowVersion`. A recommendation is `{ id, account, action, portfolio, heldPortfolio, goals, reasons, benefits, risks, alternatives, whatChanges, departureReason, profileMatch, missing }`: `account` is `null` for a new account or `{ id, name, currency }`; `portfolio` is `null` or the portfolio of R27 with its `id`; `heldPortfolio` is `null` or `{ id, name }`; `goals` is a list of `{ id, name }`. The item also carries `disclosure`, `{ natureAndScope }`: of the moment for a record in preparation, as the give kept it for a given one, and `null` for a record that was given before that spec landed ([advice-disclosure.md](advice-disclosure.md) R31; accepted and landed 2026-12-23). The item also carries `document`, `null` or `{ executionId, status }`: the advice document of the record ([advice-document.md](advice-document.md) R31; accepted and landed 2026-12-23). The item also carries `projections`, a list: of the moment for a record in preparation, as the give kept them for a given one, and empty for a record with none ([goal-projections.md](goal-projections.md) R32; accepted and landed 2026-12-23). |
| R38 | **In preparation and given, in one shape.** For a record in preparation, `factFind`, `riskProfile`, `portfolio`, `heldPortfolio`, `profileMatch` and the names of the goals are those of the moment of the read (R24); `netWorth` and `given` are `null`; `missing` is R21. For a record that is `Given` or `Withdrawn` they are what the record keeps (R27); `missing` is empty on the record and on every recommendation; the name of a goal is the one the kept version of the fact find has. For a record in preparation it is the name in the latest version that names the goal, and `null` when none does: the goal left the fact find, and the recommendation reads `Goals` in `missing` (R26). `account.name` and `account.currency` are always those of the moment of the read: an account is never deleted, and the record keeps its id. |
| R39 | **The lists.** `GET /users/customers/{customerId}/advice-records` → the advice records of the Customer, every status, in the list envelope `{ items, page, pageSize, totalCount }`. `GET /advice-records` → the advice records of the Customers in the caller's scope: for a TenantAdmin and a ComplianceOfficer those of the Tenant, for an Adviser those of the Customers assigned to them today, whoever wrote them. Both are paged with `page` and `pageSize` and sorted alike: the records in preparation first, the one written last at the top, then the others by `givenAt`, latest first. A line is `{ id, customer: { id, name }, status, title, givenOn, givenBy, recommendations, profileMatches, decision, replaced, updatedAt }`: `givenBy` is the name kept, `recommendations` their number, `profileMatches` the distinct values among them in the order of R22, `decision` the outcome of the decision or `null`, `replaced` `true` or `false`. Both take the filters `status`; `decision`, an outcome or `None`; and `profileMatch`, which gives the records with at least one recommendation of that value. `GET /advice-records` also takes `customerId`. A filter value that is not one of its names → 400. For a record in preparation the line gives the profile matches of the moment. A line also carries `disclosure`, and both lists take the filter `disclosure` with `Complete` or `Incomplete` ([advice-disclosure.md](advice-disclosure.md) R31; accepted and landed 2026-12-23). A line also carries `document`, as the item does ([advice-document.md](advice-document.md) R31; accepted and landed 2026-12-23). |
| R40 | **The Customer's own reads.** `GET /users/me/advice-records` → the list of R39 for a caller who is a Customer, with the records that are `Given` and no other: a record in preparation is not advice yet, and a withdrawn one was recorded by mistake. It is not paged and takes no filter: the envelope is that of the other lists, with every line on page 1. `GET /users/me/advice-records/{adviceRecordId}` → 200 with one of them, and 404 for a record in preparation, a withdrawn one, another Customer's and an unknown id. The item is that of R37 with these left out: `conduct`; `understanding` and `recordedBy` on a decision; the `id` of every person, so that `given.by` and `given.adviser` are names; `withdrawn` on `riskProfile`; `purposeStatedBy` on a portfolio (accepted and landed 2026-12-25); `missing`, also on a recommendation, `updatedBy`, `withdrawn` and `rowVersion`. `factFind.missing` stays: it says what the fact find lacked when the advice was given. `replaces` and `replacedBy` are `null` when the record they name is withdrawn. Everything else is there: the scope and its limits, each recommendation with its texts, the portfolio as it was, the profile match and the reason for a departure, the other advice, what it rested on and the decisions. It is the advice the Customer was given, and the Customer checks that it is what they were told (roadmap P4, Q11). A Customer holds no portfolio permission and reads a portfolio here only as it was recommended to them. A caller of any other role → 404 on both, as on `GET /users/me/fact-find` (fact-finds R27). The Customer's own list and item carry no `disclosure` (advice-disclosure R38). The Customer's own item and a line of the list carry `document`, `{ madeAt }` when a file was made and otherwise `null`, and `GET /users/me/advice-records/{adviceRecordId}/document` gives the file of a record that the Customer reads ([advice-document.md](advice-document.md) R32; accepted and landed 2026-12-23). The Customer's own item carries `projections` too, without `missing` ([goal-projections.md](goal-projections.md) R33; accepted and landed 2026-12-23). |
| R41 | **A version of a fact find.** `GET /users/customers/{customerId}/fact-find/versions/{number}` (`advice.read`) → 200 with that version as the staff item of fact-finds R23, without `netWorth` and without `rowVersion`: the net worth of that moment is on the advice record, and a kept version takes no write. `GET /users/me/fact-find/versions/{number}` (`users.me`) → the same as the Customer's own item of fact-finds R27. A number that is not a version of that fact find → 404. The two reads of a fact find that exist gain `kept`, `true` when the working version is kept and the next write will start a new one, and `versions`, the numbers of the fact find with `keptAt` for each, the latest first. `missing` and `totals` of a version are worked out from that version. |
| R42 | **Nothing elsewhere.** The Customer item and the Customer list, the account item, the portfolio item, `GET /accounts/{id}/portfolio`, the reads of an assessment and every report are unchanged. No field says that a Customer has advice, that an account was advised on or that a portfolio was recommended. AD5 and AD6 add what a flow or a page needs. |

### 4.8 What the record means for later items

Not called by anything in this slice. Written here so that AD5, AD8, AD9 and AD10 start from one contract.

| ID | Rule |
| --- | --- |
| R43 | **What an assignment can name.** A recommendation has a PublicId that stays from its first write. It is what an assignment of AD5 can name, and not the record: the recommendation holds the account, or says "a new account", the action and the portfolio. A recommendation counts for AD5 while its record is in force (R34). The decision is on the record, so AD5 reads it there. Whether an assignment may follow advice that the Customer has not accepted is AD5's question. Its spec answers both ([advice-assignments.md](advice-assignments.md) R6, R13; accepted and landed 2026-12-23): the advice link of an assignment names a recommendation of a record in force, for that account or for a new one, and a firm that assigns only on advice asks for a decision that accepts it. |
| R44 | **What the other items read.** AD8 prints a given record from the item of R37 and reads nothing of the moment but the firm details and the fee schedules of the given day. AD9 adds the projection that a record shows, kept as R27 keeps the rest. AD10 compares what a record in force keeps with what is there now: the number of the fact find version with the working version, the assessment with the current one, each portfolio and its suited profiles with the portfolio of today, and `givenOn` with the firm's interval. A new record that names the old one in `replaces` is how a review ends in new advice. The spec of AD8 is [advice-document.md](advice-document.md) (accepted and landed 2026-12-23): the document also prints the fact find version in full, the trade fee schedules of the given day, and the disclosure statement and the adviser statement as of that day, and it reads the name of the Customer at the moment it is made (its R15, R18). What AD9 is: [goal-projections.md](goal-projections.md) (accepted and landed 2026-12-23). A projection is a child of the record, reads the goal from the fact find that the record rests on, and the advice document prints the kept ones. What AD10 is: [advice-review.md](advice-review.md) (accepted and landed 2026-12-24). Its check compares the fact find version, the profile by its name, the assessment when it is withdrawn, and for an account that follows a recommendation the suited profiles and the target lines; it counts the firm's months from `givenOn` or from the Customer's latest no-new-advice decision; and it looks at the records in force that the Customer did not decline. |

### 4.9 What stays, and what it never says

| ID | Rule |
| --- | --- |
| R45 | **Not due diligence.** An advice record is a record of advice (roadmap P3). No read of this spec returns a risk rating, a level of due diligence, a restriction, a hit, an alert or a review reason. No read of those specs returns anything of an advice record, and the due diligence file, the reliance file and the Due Diligence Register print nothing of it. No monitoring rule reads an advice record. Nothing is copied from a due diligence record into one. |
| R46 | **Nowhere else, and not in a log.** The content of an advice record is returned by the reads of §4.7 and by nothing else: no report, no export, no file, no other item. No log line, validation message or problem detail carries a text of a record, a decision or a withdrawal. A validation message names the field and the rule, never the value that was sent. The request log names the command, the caller, the Customer and the record. A test proves it for a save that succeeds, for one that fails, for a give, for a decision and for a withdrawal. |
| R47 | **No event, no job, no setting.** No write of this spec raises a domain event or an outbox event, no job runs for an advice record, and no setting of a Tenant is read. AD8 adds the event that its document needs, with its subscriber (point 23). Since [advice-disclosure.md](advice-disclosure.md) (R30, R32; accepted and landed 2026-12-23) the give reads one setting of the Tenant, `disclosure.adviceNeedsDisclosure`. Since [advice-document.md](advice-document.md) (R5; accepted and landed 2026-12-23) the give raises one domain event, `AdviceRecordGiven`; no other write of this spec raises one. With [advice-review.md](advice-review.md) (R22, R23; accepted and landed 2026-12-24) a daily job reads the given records of a Customer and writes advice review reasons; it changes no row of an advice record. |
| R48 | **No claim.** No field, name or message of this spec says that advice is suitable, appropriate or compliant, that a Customer understood, or that a portfolio fits a Customer. `Given` says that a person of the firm fixed the record and stated a day. `Named` and `NotNamed` say whether a name is on the firm's statement about a portfolio. `missing` says what the platform asks for before a give. `understanding` holds what a person says they did (roadmap P1, P6). |

Policies: `advice.read` and `advice.manage` are added (R2).

---

## 5. Domain

| Type | Kind | Notes |
| --- | --- | --- |
| `AdviceRecord` | aggregate (new), none, one or many per Customer | Tenant, Customer, `Status`, `Title`, the scope, `Replaces`, `ChangeFromEarlier`, its recommendations, `OtherAdvice`, the firm's part, who last wrote and when, what a give keeps, its decisions, the withdrawal, `RowVersion`. `Open(tenant, customer, content, by, at)` creates it. `Write(content, references, by, at)` replaces the content (R18). `Needs(basis)` is R21, on the record and on each recommendation, and `GiveRefusals(basis, givenOn)` is what refuses a give. `Give(basis, givenOn, channel, by, adviser, at)` holds R25 to R27. `Decide(…)` holds R32. `Withdraw(by, at, note)` holds R35 `Write` also takes the projections, and `Give` keeps each result ([goal-projections.md](goal-projections.md) §5; accepted and landed 2026-12-23) |
| `AdviceRecordContent` | value (new) | What a write carries. `Refusals()` holds the shape of R9 to R16 with every message |
| `AdviceRecommendation` | entity (new), child | `PublicId`, `Position`, the account or none, `Action`, the portfolio or none, the goals, the six texts; after the give `ProfileMatch`, the portfolio as it was, and the portfolio the account followed |
| `AdviceDecision` | entity (new), child | `Outcome`, `DecidedOn`, `Channel`, `Understanding`, `Note`, who recorded it with the name, when. Never changed |
| `AdviceProjection` | entity, child ([goal-projections.md](goal-projections.md) §5; accepted and landed 2026-12-23) | `Position`, the goal, the inputs and the accounts it counts; after the give the values, the assumptions and the figures. Never changed after the give |
| `AdviceBasis` | value (new) | What the give is handed, read by Application in the transaction of the give: the working version of the fact find or none; the current assessment with its profile or none; the net worth; for each recommendation the account's status and Active assignment, the portfolio as its read gives it, and the answer of `Portfolio.MatchFor`. With [advice-disclosure.md](advice-disclosure.md) (accepted and landed 2026-12-23) also the Tenant's disclosure setting and the state of the first stage of the Customer's disclosure, of the moment and as of the given day With [goal-projections.md](goal-projections.md) (accepted and landed 2026-12-23) also what each projection of the record gave in the transaction of the give |
| `AdviceRecordStatus` | enum (new) | `InPreparation`, `Given`, `Withdrawn` |
| `AdviceAction` | enum (new) | `Assign`, `Keep`, `Change`, `Remove` |
| `ProfileMatch` | enum (new) | `Named`, `NotNamed`, `NotStated`, `NoProfile`. `ProfileMatches.Of(match, hasProfile)` maps a `SuitedProfileMatch` (R22) |
| `AdviceChannel` | enum (new) | `InPerson`, `Phone`, `VideoCall`, `Email`, `Post`, `Other` |
| `AdviceOutcome` | enum (new) | `Accepted`, `Declined`, `AcceptedInPart` |
| `AdviceGap` | enum (new) | The names of R21; `Disclosure` with advice-disclosure |
| `FactFind`, `FactFindVersion` | aggregate, entity (existing) | `FactFindVersion.KeptAt`. `FactFind.Keep(at)` marks the working version (R28). `FactFind.Record` starts a new version when the working version is kept |
| `Portfolio`, `RiskProfileAssessment`, `Account`, `AccountPortfolioAssignment`, `User` | — | Unchanged. `Portfolio.MatchFor` is called for the first time |

Invariants:

- An advice record and its Customer are of one Tenant, and the `User` it names has the role Customer.
- A record that is `InPreparation` keeps nothing of R27, and has no decision and no withdrawal.
- A record that is `Given` or `Withdrawn` has a given day, a channel, a time, a person and an Adviser, each name kept; a scope with a text and a day that is not after the given day; and a recommendation or other advice.
- Each recommendation of such a record has reasons and risks; a `Change` and a `Remove` have `WhatChanges`; a recommendation with the match `NotNamed`, or with `NotStated` when it was given after that rule (accepted and landed 2026-12-25), has a departure reason; a recommendation with a portfolio has a profile match and the portfolio as it was.
- An `Assign` and a `Change` have a portfolio. A `Remove` has none. A recommendation for a new account is an `Assign`. A record names an account at most once.
- The content of a record that is not `InPreparation` never changes. Its decisions only grow.
- A record is withdrawn at most once, from `Given`, and a withdrawal has a person, a time and a note.
- A record replaces at most one record, of the same Customer, and not itself.
- A kept version of a fact find never changes, and a fact find has at most one version that is not kept: the working version, when it is not kept yet.
- `Needs` and `ProfileMatches.Of` depend on what they are given and on nothing else: no clock, no store.

That a named account is the Customer's, that a portfolio is the Tenant's, and that a replaced record is in force are held by Application, which reads them. The domain cannot hold them afterwards: an account closes and a portfolio is disabled without the record (R31).

Domain events:

- None by this spec. `AdviceRecordGiven`, raised by `Give`, comes with [advice-document.md](advice-document.md) (R5; accepted and landed 2026-12-23).

Update [domain-model.md](../domain-model.md) in the same change.

---

## 6. Database

Forward only. Do not add EF migrations.

Script `database/schema/0097_advice_records.sql`:

| Table | Change | Index / FK |
| --- | --- | --- |
| `AdviceRecords` | add. `Id`, `PublicId`, `TenantId`, `CustomerId`, `Status tinyint`, `Title nvarchar(100)`, `ScopeText nvarchar(2000) NULL`, `ScopeLimits nvarchar(2000) NULL`, `ScopeExplainedOn date NULL`, `ReplacesAdviceRecordId NULL`, `ChangeFromEarlier nvarchar(2000) NULL`, `OtherAdvice nvarchar(4000) NULL`, `Conflicts nvarchar(2000) NULL`, `ExtraCare nvarchar(2000) NULL`, `UpdatedByUserId`, `UpdatedAt`. Kept at the give, all `NULL` before it: `GivenOn date`, `GivenChannel tinyint`, `GivenAt datetimeoffset`, `GivenByUserId`, `GivenByName nvarchar(200)`, `AdviserUserId`, `AdviserName nvarchar(200)`, `FactFindVersionId`, `AssessmentId`, `ProfileName nvarchar(50)`, `ProfileDescription nvarchar(500)`, `NetWorthJson nvarchar(max)`. The withdrawal: `WithdrawnByUserId`, `WithdrawnByName nvarchar(200)`, `WithdrawnAt`, `WithdrawalNote nvarchar(1000)`, all `NULL` until then. RowVersion + audit | `PublicId` unique. Unique `(TenantId, Id)`. Index `(CustomerId, Status)`; index `(TenantId, Status, GivenAt)`; index on `ReplacesAdviceRecordId`. FK `(TenantId, CustomerId)`, `(TenantId, UpdatedByUserId)`, `(TenantId, GivenByUserId)`, `(TenantId, AdviserUserId)` and `(TenantId, WithdrawnByUserId)` → `Users (TenantId, Id)`; `(TenantId, ReplacesAdviceRecordId)` → `AdviceRecords`; `(TenantId, FactFindVersionId)` → `FactFindVersions`; `(TenantId, AssessmentId)` → `RiskProfileAssessments`. CHECK `Status` 0 to 2; CHECK `GivenChannel` null or 0 to 5; CHECK the given day, channel, time, person, the two names, the Adviser and `NetWorthJson` all set when `Status` is 1 or 2 and all null when it is 0; CHECK `ScopeText` and `ScopeExplainedOn` set and `ScopeExplainedOn <= GivenOn` when `Status` is 1 or 2; CHECK the four withdrawal columns all set when `Status` is 2 and all null otherwise; CHECK `ProfileName` set exactly when `AssessmentId` is; CHECK `ChangeFromEarlier` null when `ReplacesAdviceRecordId` is; CHECK `ReplacesAdviceRecordId <> Id` |
| `AdviceRecommendations` | add. `Id`, `PublicId`, `TenantId`, `AdviceRecordId`, `Position int`, `AccountId NULL`, `Action tinyint`, `PortfolioId NULL`, `Reasons`, `Benefits`, `Risks`, `Alternatives`, `WhatChanges` and `DepartureReason`, each `nvarchar(2000) NULL`. Kept at the give: `ProfileMatch tinyint NULL`, `PortfolioJson nvarchar(max) NULL`, `HeldPortfolioId NULL`, `HeldPortfolioName nvarchar(200) NULL`. Audit | `PublicId` unique. Unique `(TenantId, Id)`. Unique `(AdviceRecordId, Position)`. Unique filtered `(AdviceRecordId, AccountId)` where `AccountId` is not null. FK `(TenantId, AdviceRecordId)` → `AdviceRecords`; `(TenantId, AccountId)` → `Accounts`; `(TenantId, PortfolioId)` and `(TenantId, HeldPortfolioId)` → `Portfolios`. CHECK `Action` 0 to 3; CHECK `ProfileMatch` null or 0 to 3; CHECK `Position >= 0`; CHECK `PortfolioId` set for `Assign` and `Change`; CHECK `Action` is `Assign` when `AccountId` is null; CHECK `PortfolioJson` set exactly when `ProfileMatch` is |
| `AdviceRecommendationGoals` | add. `RecommendationId`, `GoalId`, `TenantId` | PK `(RecommendationId, GoalId)`. FK `(TenantId, RecommendationId)` → `AdviceRecommendations`; `(TenantId, GoalId)` → `FactFindGoals` |
| `AdviceDecisions` | add. `Id`, `TenantId`, `AdviceRecordId`, `Outcome tinyint`, `DecidedOn date`, `Channel tinyint`, `Understanding nvarchar(2000)`, `Note nvarchar(2000) NULL`, `RecordedByUserId`, `RecordedByName nvarchar(200)`, `RecordedAt`. Audit. No PublicId and no RowVersion: a line is never addressed over HTTP, and the token of the record guards the write | Index `(AdviceRecordId, RecordedAt)`. FK `(TenantId, AdviceRecordId)` → `AdviceRecords`; `(TenantId, RecordedByUserId)` → `Users (TenantId, Id)`. CHECK `Outcome` 0 to 2; CHECK `Channel` 0 to 5; CHECK `Note` set when `Outcome` is `AcceptedInPart` |
| `AdviceProjections`, `AdviceProjectionAccounts` | Added by the script of [goal-projections.md](goal-projections.md) §6 (accepted and landed 2026-12-23) | Its §6 |
| `FactFindVersions` | add `KeptAt datetimeoffset NULL` | — |

Every FK is RESTRICT. No back-fill: a Customer without a row has no advice record, and every fact find version that exists is not kept. The script gives each FK column that no key leads with an index.

`NetWorthJson` and `PortfolioJson` hold what a read returned, written once at the give and never queried: the object of R27 as JSON, in the names of the API. The alert of account monitoring keeps its detail in the same way (`MonitoringAlerts.DetailJson`). Everything that a rule compares, a list filters on or a later item joins on is a column: the status, the profile match, the account, the portfolio, the version and the assessment.

`PortfolioId` of a given recommendation still points at the portfolio of today, and `PortfolioJson` holds it as it was. For a `Keep` the give sets `PortfolioId` to the portfolio the account followed. `AssessmentId` points at an assessment that may be withdrawn since (R29).

A discard deletes the row of the record with its recommendations and their goal rows (R20). A record in preparation has no decision and nothing names it, so no other row is touched.

These are held by the domain, since they span rows or need a read: what a record needs to be given (R21); that a `Change` names another portfolio than the one the account follows; that the goals of a recommendation are goals of the Customer's fact find; that a record is replaced by at most one given record.

`AdviceRecords` gains `DisclosureState tinyint NULL` with the script of [advice-disclosure.md](advice-disclosure.md) (§6; accepted and landed 2026-12-23): what the give kept, `NULL` for a record in preparation and for a record that was given before that script.

Update [database-design.md](../database-design.md) in the same change.

---

## 7. Application use cases

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Command | `OpenAdviceRecord` (new) | the PublicId | R1, R3, R4, R9 to R17 |
| Command | `SaveAdviceRecord` (new) | none | R1, R9 to R16, R18, R19 |
| Command | `DiscardAdviceRecord` (new) | none | R1, R19, R20 |
| Command | `GiveAdviceRecord` (new) | none | R1, R19, R21 to R29 |
| Command | `RecordAdviceDecision` (new) | none | R1, R19, R32, R33 |
| Command | `WithdrawAdviceRecord` (new) | none | R1, R19, R35 |
| Query | `GetCustomerAdviceRecord` (new) | the item of R37 | R1, R21 to R24, R34, R37, R38 |
| Query | `GetCustomerAdviceRecords`, `GetAdviceRecords` (new) | the lists of R39 | R1, R39 |
| Query | `GetMyAdviceRecords`, `GetMyAdviceRecord` (new) | the items of R40 | R1, R40 |
| Query | `GetCustomerFactFindVersion`, `GetMyFactFindVersion` (new) | the items of R41 | R1, R41 |
| Command | `SaveCustomerFactFind` (existing) | unchanged | Starts a new version when the working version is kept (R28) |
| Query | `GetCustomerFactFind`, `GetMyFactFind` (existing) | the item with `kept` and `versions` | R41 |
| Every request of fact-finds §7 and risk-profiles §7 (existing) | — | unchanged | The names of R2 on the routes; no other change |

The feature folder is `src/Application/AdviceRecords/`. Every request loads the Customer with the scope of the Customer routes: the same load, and the same 404, as the fact find and the risk profile.

Where each rule lives:

| Rule | Where |
| --- | --- |
| The shape of a record (R9 to R16) | `AdviceRecordContent.Refusals()` in Domain; the validator reports what it returns, so a rule and its message are written once. The validator adds what needs the clock or a read: a day that is too late, an account that is not the Customer's, a portfolio that is not the Tenant's, a goal that the fact find does not name, a replaced record that is not given |
| What a record still needs (R21) | `AdviceRecord.Needs` in Domain, handed the same `AdviceBasis` as the give. The read and the give both call it, so the read never says "nothing missing" for a record that the give refuses |
| The profile match (R22) | `Portfolio.MatchFor` and `ProfileMatches.Of` in Domain. One reader in Application gives the risk profile of the Customer (`RiskProfileReader`) and the firm's current list (`CurrentRiskProfiles`), which exist |
| What a give keeps (R27) | One reader builds the `AdviceBasis` in the transaction of the give: the fact find through `FactFindReader`, the net worth through `NetWorthReader`, each portfolio through the mapping of `GetPortfolioById`. The portfolio and the net worth are serialised from the DTOs that the two reads return, so the copy has the names of the API |
| Keeping a version (R28) | `FactFind.Keep` and `FactFind.Record` |
| Replaced, and in force (R34) | One reader in Application: a query for the given record that names this one |
| No withdrawal of a replaced record (R35) | The same query in the handler of the withdrawal, under the lock on the Tenant row that a give takes too |
| Who may, and the 404s (R1) | The commands and the queries, with `CustomerScope` |
| Nothing of a value in the request log (R46) | The six commands are classes, not records, and each `ToString()` names the command, the Customer and the record and none of its other properties |

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| GET | `/users/customers/{customerId}/advice-records` | `advice.read` | 200 list (R39) | 400 / 401 / 403 / 404 |
| POST | `/users/customers/{customerId}/advice-records` | `advice.manage` | 201 `{ id }` (R17) | 400 / 401 / 403 / 404 |
| GET | `/users/customers/{customerId}/advice-records/{adviceRecordId}` | `advice.read` | 200 item (R37) | 401 / 403 / 404 |
| PUT | `/users/customers/{customerId}/advice-records/{adviceRecordId}` | `advice.manage` | 204 (R18) | 400 / 401 / 403 / 404 / 409 |
| POST | `…/advice-records/{adviceRecordId}/discard` | `advice.manage` | 204 (R20) | 400 / 401 / 403 / 404 / 409 |
| POST | `…/advice-records/{adviceRecordId}/give` | `advice.manage` | 204 (R25) | 400 / 401 / 403 / 404 / 409 |
| POST | `…/advice-records/{adviceRecordId}/decisions` | `advice.manage` | 204 (R32) | 400 / 401 / 403 / 404 / 409 |
| POST | `…/advice-records/{adviceRecordId}/withdraw` | `advice.manage` | 204 (R35) | 400 / 401 / 403 / 404 / 409 |
| GET | `/advice-records` | `advice.read` | 200 list (R39) | 400 / 401 / 403 |
| GET | `/users/me/advice-records`, `/users/me/advice-records/{adviceRecordId}` | `users.me` | 200 (R40) | 401 / 403 / 404 |
| POST | `…/advice-records/{adviceRecordId}/document` | `advice.manage` | 202 `{ id }`: the advice document of a given record that has none is made ([advice-document.md](advice-document.md) R9; accepted and landed 2026-12-23) | 400 / 401 / 403 / 404 |
| GET | `/users/me/advice-records/{adviceRecordId}/document` | `users.me` | 200, the file ([advice-document.md](advice-document.md) R32; accepted and landed 2026-12-23) | 401 / 404 |
| GET | `/users/customers/{customerId}/fact-find/versions/{number}` | `advice.read` | 200 item (R41) | 401 / 403 / 404 |
| GET | `/users/me/fact-find/versions/{number}` | `users.me` | 200 item (R41) | 401 / 403 / 404 |
| GET, PUT | the three routes of fact-finds §8 and the ten of risk-profiles §8 | the names of R2 | unchanged; the two fact find reads gain `kept` and `versions` | unchanged |

The tenth row is two routes, so the slice has thirteen new ones. Twelve are under the prefix `/users`, which both BFFs proxy already (bff-adviser-portal R20, bff-customer-portal R20). `/advice-records` is a new prefix, and no BFF proxies it in this slice: no page calls a route of this spec before AD6, whose server part adds the prefix to the Adviser Portal BFF.

### 8.1 Bodies

The create, the save, the give and the decision are in §1.1.

A save with a departure and a change of an account that follows a portfolio:

```json
{
  "title": "Your portfolio after the review of 2027",
  "scope": {
    "text": "A review of how your account with us is invested, after you told us that you will stop work in 2031.",
    "limits": "We looked at this account only.",
    "explainedOn": "2027-11-02"
  },
  "replaces": "0d3b7a51-9c2e-4f80-8a16-5e4d2c7b9f03",
  "changeFromEarlier": "In 2026 we recommended Growth 80/20 for 25 years. You now plan to use a third of the money in four years, so we recommend less in shares.",
  "recommendations": [
    {
      "id": "e2a6f0c8-71b3-4d95-a4e7-9b8c7d6e5f41",
      "accountId": "6f1d2c3b-4a59-4e78-8b6c-7d8e9f0a1b2c",
      "action": "Change",
      "portfolioId": "<the id of Balanced model>",
      "goalIds": ["5c1e8a34-2f6b-4d09-b7a1-9e3d6c2f8a10"],
      "reasons": "A third of this money is needed in four years. Balanced model holds two fifths in bonds and cash.",
      "benefits": null,
      "risks": "Lower expected growth on the part you will not use for many years. The value can still fall, by about a fifth in a bad year.",
      "alternatives": "A second account for the part needed in 2031. You preferred one account.",
      "whatChanges": "About a quarter of your shares are sold and bonds are bought. The trades cost about $60 in fees. Shares sold at a gain are not bought back.",
      "departureReason": "Your risk profile is Growth, and our firm states Balanced model for Balanced. We recommend it because of when you need the money, which your risk profile does not show: your last assessment is of 2026."
    }
  ],
  "otherAdvice": null,
  "conduct": { "conflicts": null, "extraCare": null },
  "rowVersion": "<base64>"
}
```

The item of a given record, `GET /users/customers/{customerId}/advice-records/{adviceRecordId}`, for the record of §1.1 after the decision, cut short:

```json
{
  "id": "0d3b7a51-9c2e-4f80-8a16-5e4d2c7b9f03",
  "status": "Given",
  "title": "Investing your savings for retirement",
  "scope": { "text": "An investment plan for the $50,000 …", "limits": "We give no advice on …", "explainedOn": "2026-12-23" },
  "replaces": null,
  "replacedBy": null,
  "changeFromEarlier": null,
  "factFind": { "version": 1, "missing": [] },
  "riskProfile": {
    "assessmentId": "3c9f5d17-6a2b-4e81-b0d4-7f1a2c3e4b5d",
    "statedOn": "2026-12-23",
    "profile": "Growth",
    "profileDescription": "Accepts large falls in value in some years for higher growth over a long time.",
    "withdrawn": false
  },
  "netWorth": {
    "asOf": "2026-12-29T03:20:00Z",
    "currencies": [],
    "folded": { "currency": "NZD", "total": 0, "complete": true, "currencies": [] },
    "byCustodyMode": []
  },
  "recommendations": [
    {
      "id": "b7e1c9a4-3d52-4f06-9a8b-1c2d3e4f5a60",
      "account": null,
      "action": "Assign",
      "portfolio": {
        "id": "<the id of Growth 80/20>",
        "name": "Growth 80/20",
        "baseCurrency": "NZD",
        "description": "…",
        "objective": "…",
        "suitedProfiles": [ { "name": "Growth", "onList": true } ],
        "purposeStatedAt": "2026-12-23T02:40:00Z",
        "purposeStatedBy": { "id": "<user publicId>", "name": "Alex Adviser" },
        "lines": [ /* each line as portfolio-purpose §8.1 gives it */ ],
        "assetMix": { "categories": [ /* … */ ], "notCategorised": 0, "growthShare": 80 }
      },
      "heldPortfolio": null,
      "goals": [ { "id": "5c1e8a34-2f6b-4d09-b7a1-9e3d6c2f8a10", "name": "Retire at 65" } ],
      "reasons": "You will not need this money for 25 years, …",
      "benefits": "Higher expected growth over 25 years …",
      "risks": "The value can fall by a third or more in a bad year …",
      "alternatives": "Balanced model: smaller falls, …",
      "whatChanges": null,
      "departureReason": null,
      "profileMatch": "Named",
      "missing": []
    }
  ],
  "otherAdvice": "Keep three months of spending at the bank, …",
  "conduct": { "conflicts": "Our firm earns its advisory fee …", "extraCare": null },
  "missing": [],
  "given": {
    "on": "2026-12-29",
    "channel": "Email",
    "at": "2026-12-29T03:20:00Z",
    "by": { "id": "<user publicId>", "name": "Alex Adviser" },
    "adviser": { "id": "<user publicId>", "name": "Alex Adviser" }
  },
  "decision": {
    "outcome": "Accepted",
    "decidedOn": "2026-12-31",
    "channel": "Phone",
    "understanding": "Riley described the fall of a third in their own words …",
    "note": null,
    "recordedBy": { "id": "<user publicId>", "name": "Alex Adviser" },
    "recordedAt": "2026-12-31T01:05:00Z"
  },
  "decisions": [ /* the same line */ ],
  "withdrawn": null,
  "updatedBy": { "id": "<user publicId>", "name": "Alex Adviser" },
  "updatedAt": "2026-12-29T03:12:00Z",
  "rowVersion": "<base64>"
}
```

A record in preparation with nothing written but its title has `"status": "InPreparation"`, `"scope": null`, `"recommendations": []`, `"netWorth": null`, `"given": null` and `"missing": ["Scope", "ScopeExplainedOn", "Content"]`, with `factFind` and `riskProfile` as they are at the read.

A line of a list:

```json
{
  "id": "0d3b7a51-9c2e-4f80-8a16-5e4d2c7b9f03",
  "customer": { "id": "<user publicId>", "name": "Riley Chen" },
  "status": "Given",
  "title": "Investing your savings for retirement",
  "givenOn": "2026-12-29",
  "givenBy": "Alex Adviser",
  "recommendations": 1,
  "profileMatches": ["Named"],
  "decision": "Accepted",
  "replaced": false,
  "updatedAt": "2026-12-29T03:12:00Z"
}
```

The withdrawal: `{ "note": "Given under the wrong customer. The advice was for R. Chan.", "rowVersion": "<base64>" }`.

The Customer's own item is the item above without `conduct`, `missing`, `updatedBy`, `withdrawn` and `rowVersion`, with `"given": { "on", "channel", "at", "by": "Alex Adviser", "adviser": "Alex Adviser" }`, a `riskProfile` without `withdrawn`, and decisions of `{ outcome, decidedOn, channel, note, recordedAt }`.

### 8.2 Errors

All refusals are ordinary validation (400 with `errors`), except the stale row version. No `code` or `target` of [api-design.md](../api-design.md) §4.1 or §4.2 is added by this spec. The give gains one problem code with [advice-disclosure.md](advice-disclosure.md), `disclosure_required` (accepted and landed 2026-12-23).

| Case | Answer |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| A SystemAdmin or a Customer on a staff route of this spec; a ComplianceOfficer on a write | 403 |
| A caller of a disabled Tenant | 403 |
| A Customer of another Tenant; a Customer not assigned to the calling Adviser; an id that is not a Customer; an unknown id; an `{adviceRecordId}` that is not of that Customer; a discarded record | 404, not 403 |
| `GET /users/me/advice-records…` by a caller who is not a Customer; a record in preparation, a withdrawn or an unknown one on the Customer's own read | 404 |
| A `{number}` that is not a version of the fact find | 404 |
| A `title` that is missing or longer than 100 characters | 400 `errors.Title` |
| A scope text or limits longer than 2,000 characters; an `explainedOn` that is no day, before 1900-01-01 or after the day after the current UTC day | 400 `errors.Scope` |
| A 21st recommendation; an `accountId` that is not an Open Custodial account of the Customer; an account twice; no `action` or an unknown one; a new account with another action than `Assign`; an `Assign` or a `Change` with no portfolio; a `Keep` or a `Remove` with one; a `portfolioId` that is no portfolio of the Tenant; a goal that the working version of the fact find does not name, or twice; a text longer than 2,000 characters; an `id` that is not a recommendation of this record, or twice | 400 `errors.Recommendations` |
| An `otherAdvice` longer than 4,000 characters | 400 `errors.OtherAdvice` |
| A text of `conduct` longer than 2,000 characters | 400 `errors.Conduct` |
| A `replaces` that is not a given record of the Customer, or the record itself | 400 `errors.Replaces` |
| A `changeFromEarlier` with no `replaces`, or longer than 2,000 characters | 400 `errors.ChangeFromEarlier` |
| `tenantId`, `customerId`, `status`, `profileMatch`, `missing`, `given`, or any field this spec does not name | 400 |
| `rowVersion` not in the body of a write after the first | 400 `errors.RowVersion` |
| A stale `rowVersion` | 409 `stale_row_version` |
| A save, a discard or a give of a record that is not `InPreparation`; a decision or a withdrawal of a record that is not `Given` | 400 `errors.Status` |
| A give with a `givenOn` that is missing, no day, before `scope.explainedOn` or after the day after the current UTC day | 400 `errors.GivenOn` |
| A give or a decision with no `channel` or an unknown one | 400 `errors.Channel` |
| A give with an `adviserId` that is not an Adviser of the Tenant; an Adviser who names another Adviser | 400 `errors.AdviserId` (R25; accepted and landed 2026-12-24) |
| A give of a record with no scope text or no `explainedOn` | 400 `errors.Scope` |
| A give of a record with no recommendation and no other advice | 400 `errors.Content` |
| A give of a record that replaces one, with no `changeFromEarlier` | 400 `errors.ChangeFromEarlier` |
| A give of a record whose replaced record is withdrawn, or replaced by another given record | 400 `errors.Replaces` |
| A give with a recommendation that lacks reasons or risks; a `Change` or a `Remove` with no `whatChanges`; a departure, or a portfolio with the match `NotStated` (accepted and landed 2026-12-25), with no reason; an account that is closed, or whose assignment does not fit the action; a portfolio that is not active; a goal that the fact find no longer names | 400 `errors.Recommendations` |
| A give in a Tenant whose disclosure setting is on, for a Customer whose first stage of disclosure was not complete as of the day of the advice | 400 `disclosure_required` (advice-disclosure R32; accepted and landed 2026-12-23) |
| A decision with no outcome or an unknown one | 400 `errors.Outcome` |
| A `decidedOn` that is missing, no day, before `givenOn` or after the day after the current UTC day | 400 `errors.DecidedOn` |
| A decision with no `understanding`, or one longer than 2,000 characters | 400 `errors.Understanding` |
| `AcceptedInPart` with no note; a note of a decision longer than 2,000 characters; a withdrawal with no note, or one longer than 1,000 characters | 400 `errors.Note` |
| A filter of a list with a value that is not one of its names | 400 |

No message repeats a value that was sent (R46). A departure or a `NotStated` with a reason, a profile match of `NoProfile`, a record that rests on no fact find, and a record with no decision are not errors.

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these rules.

---

## 9. UI

None in this slice. The pages are four portal specs of AD6, all accepted and landed 2026-12-23: [adviser-portal-advice.md](../adviser-portal/adviser-portal-advice.md) (the tab Advice with the fact find and the risk profile), [adviser-portal-advice-records.md](../adviser-portal/adviser-portal-advice-records.md) (the advice records and the advice of an assignment), [customer-portal-advice.md](../customer-portal/customer-portal-advice.md) (what the Customer reads) and [back-office-advice.md](../backoffice/back-office-advice.md) (the risk questionnaire and the advice settings of a Tenant). The second added the prefix `/advice-records` to the Adviser Portal BFF. The Customer reads their own records on the page Advice of the Customer Portal. The page of a record shows `disclosure`, and has words for `Disclosure` in `missing`, from [adviser-portal-disclosure.md](../adviser-portal/adviser-portal-disclosure.md) (accepted and landed 2026-12-24).

### 9.1 Seeds and hosting

- No change to `webapi --seed-demo`, `TestSeed`, the Development smoke seed or the rich seed. No seeded Customer gets an advice record in this slice (point 24). The rich seed gives some of its Customers advice records with the pages (rich-demo-seed R40; accepted and landed 2026-12-23).
- The script of §6 runs with the schema applicator on the next start of `webapi` or `worker`. It creates four empty tables and adds one column, `NULL` on every row.
- The two permissions are code (`RolePermissions`; [ADR 0013](../adr/0013-roles-authorization-single-user-table.md)). They are not in a token, so a person who is signed in when this lands holds them at the next request.
- No setting, no AppHost resource, no secret, no job. The simulator does not change.
- The showcase holds no advice record after this slice. Nothing stops a person who is signed in there from writing the advice of a real person into one, as nothing stops them from typing real income into a fact find (fact-finds §9.1).

---

## 10. Tests

The tests are the executable form of §4; §12 says where each part is tested. The partitions are `AdviceRecords`, `FactFinds` and `RiskProfiles`. The new functional fixtures are `[Parallelizable]`. There is no test of the simulator or of a portal: neither changes.

---

## 11. Locked in this spec

No new ADR. [ADR 0013](../adr/0013-roles-authorization-single-user-table.md) is not amended: what a role holds is still code, and two names are added to the table of [api-design.md](../api-design.md) §3.1.

| Item | Lock |
| --- | --- |
| The advice record | Of a Customer; none, one or many; `InPreparation`, `Given` or `Withdrawn`; one record for every kind of advice |
| Its content | A title, the nature and scope with its limits and the day they were explained, 0 to 20 recommendations, other advice, and the firm's part |
| A recommendation | One Custodial account or a new one; `Assign`, `Keep`, `Change` or `Remove`; a portfolio of the Tenant; reasons, benefits, risks, alternatives; the goals it serves; an id that stays |
| The profile match | `Named`, `NotNamed`, `NotStated` or `NoProfile`, from `Portfolio.MatchFor` and the Customer's current assessment; of the moment while in preparation, fixed at the give |
| A departure | `NotNamed`. The record is given only with a reason; nothing else follows. `NotStated` is no departure and needs a reason too (accepted and landed 2026-12-25) |
| The give | One request with a day and a channel; refused while anything of `missing` is there; one transaction |
| What a given record keeps | Its content, the fact find version, the assessment with the profile, the net worth, each portfolio as it was, the profile matches, the person and the Adviser with their names, the time |
| The fact find | A version an advice record rests on is kept, and the next write starts a new one |
| After the give | Decisions, added and never changed; a later record that replaces it; a withdrawal with a note. Nothing of the record changes |
| Who | `advice.manage` writes and gives; `advice.read` reads; the Customer reads the given records of their own, without the firm's part |
| The permissions of advice | `advice.read` and `advice.manage`, on the routes of the fact find and the risk profile too; `due-diligence.manage` on none of them |
| The due diligence record | A record of its own; nothing copied either way |
| Elsewhere | Returned by the reads of §4.7 and nothing else; in no log |
| Script | One: four tables, one column |
| Problem codes, events, settings, ports, jobs, pages, seeds | None |

### What was read for this spec

Read on 2026-12-23 from the local copies in `laws/`. A person advises; the platform records, works out and marks (roadmap P1).

| What this spec does | What was read |
| --- | --- |
| What counts as advice, and one record for every kind (R6, R8) | Financial Markets Conduct Act 2013, as at 2 November 2026, section 431C, read again: a person gives financial advice if the person "makes a recommendation or gives an opinion about acquiring or disposing of (or not acquiring or disposing of) a financial advice product", or "designs an investment plan" that purports to be based on "an analysis of the person's current and future overall financial situation (including investment needs)" and "the identification of the person's investment goals", and "includes 1 or more recommendations or opinions on how to realise 1 or more of those goals". Schedule 5 clause 7, read again: a person does not give financial advice merely by "providing factual information", "carrying out an instruction", or "making a recommendation or giving an opinion about a kind of financial advice product in general". Schedule 5 clause 16(1), read again: "Financial advice is not regulated financial advice if the advice is given as part of a discretionary investment management service" that is licensed or exempt |
| `Keep` is a recommendation (R11) | Section 431C(1)(a): "(or not acquiring or disposing of)" |
| The nature and scope, its limits, and the day they were explained (R10, R25) | Section 431J: "A person must not give regulated financial advice to a retail client unless the person has taken reasonable steps to ensure that the client understands the nature and scope of the advice being given, including any limitations on the nature and scope of the advice." FMA, "Financial Advice Provider Monitoring Insights" (30 May 2024), the section "Understanding nature and scope of advice", read again: instances where "the nature and scope of advice was not discussed until after advice was provided" and "limitations of the advice were not explained" |
| What `limits` is for (R10) | FMA, guidance "Reasonable grounds for financial advice about financial products" (February 2023), read in full again: "Limitations might include, for example, that: you had limited time to prepare your advice; limited information about the financial product was available; you relied on another person's assessment; your advice is limited to a specific financial product" |
| Reasons, benefits and risks of a recommendation (R12) | FMA, information sheet "Record keeping for financial advice providers" (May 2022), read in full again: the information kept includes "b. the financial advice given, including the nature and scope of advice given; c. the basis on which the recommendations have been made to the client (e.g. suitability); d. the benefits and risks of following the advice that were communicated to the client". The guidance on reasonable grounds: records should "explain why you are satisfied that the advice is suitable for your client" |
| Alternatives (R12) | Code of Professional Conduct for Financial Advice Services, version 2, standard 3 and its commentary, read again: "If the financial advice includes a comparison between two or more financial advice products, the financial advice should be based on an assessment of each product." The monitoring insights: "two or more products had been considered but there was a lack of comparison to support the recommendation" |
| The profile match, and a reason for a departure (R22, R23) | The monitoring insights, the section "Suitability of advice", read again: advisers who "gave recommendations for products outside of a client's risk tolerance without rationale". The guidance on reasonable grounds: "particular attention should be given to your client's risk tolerance when giving financial advice" |
| Advice with no fact find or no risk profile is taken (R27) | Standard 3, commentary: "Depending on the nature and scope of the financial advice, a detailed analysis of the client's circumstances may be required or it may be reasonable to make assumptions about the client's circumstances based on particular characteristics of the client." The guidance on reasonable grounds: "The nature and scope of the financial advice you are giving will determine the extent of the analysis of the client's circumstances that is required." The monitoring insights, against it: "advisers did not conduct risk tolerance assessments", which "makes it difficult for advisers to demonstrate how their advice was suitable" |
| A portfolio the firm stated, which an Adviser rests on (R22, R27) | Standard 3, commentary: "A person who gives financial advice may rely on another person's assessment of a financial advice product or strategy. The person giving the financial advice should be able to demonstrate that it is reasonable to rely on the other person's assessment." |
| What leaving a portfolio means (`whatChanges`), and what new advice changes of earlier advice (R12, R16) | The record keeping sheet, "Ongoing advice": "where financial advice is given that may result in a material change to the client's initial financial advice, we expect to see a record of the explanation given to the client about the impact or consequence of the change on the original advice, and evidence to demonstrate that the client has understood and agreed to the change". "Advice relating to product replacement": records "to show that the risks, benefits and any conflicts arising from the change were well communicated to the client". The monitoring insights: recommendations "replacing existing products with new ones that would result in a loss of benefits for the client" |
| The decision, and what the person did to check understanding (R32) | Code, standard 4 and its commentary, read again: "A person who gives financial advice must take reasonable steps to ensure that the client understands the financial advice", which includes "sufficient comprehension of the content, risks and consequences of the financial advice" to decide "whether to follow the financial advice". The record keeping sheet, item e: "information that demonstrates the FAP … took reasonable steps to ensure the client understands the financial advice" |
| `extraCare` (R15) | The same item e: "(including any additional steps taken where vulnerable clients may be involved)". Standard 4, commentary: reasonable steps depend on "the skills, experience and vulnerabilities of the client". Standard 1, commentary: "not taking advantage of clients' lack of financial knowledge or other vulnerabilities". FMA, information sheet "Customer vulnerability – our expectations for providers" (updated September 2021), obtained and read in full for this spec: vulnerability is "determined by 'circumstances', rather than being specific to any 'type' of person", and vulnerable customers "may find some channels of communication challenging or stressful, or need more time to understand information and make decisions". It names no field and no step |
| `conflicts` (R15) | Section 431K, read again: a person who knows of a conflict "must give priority to C's interests by taking all reasonable steps to ensure that the advice is not materially influenced by" their own interests or those of a person connected with the giving of the advice. The record keeping sheet, item i: "records to evidence financial advice-related obligations such as details of compliance with the duty to give priority to the client's interests where there is a conflict of interest" |
| A record that is fixed when it is given, with the time and the names (R27, R31) | FMA, "Standard Conditions for full financial advice provider licences" (November 2020), condition 1, as the record keeping sheet quotes it: records "created in a timely manner" and "kept in a form (which may be electronic) and manner that ensures the integrity of the information". The record keeping sheet: "In the absence of records, FAPs may have to rely on their memory", which "will not meet the form and manner requirement"; and a record may "form part of a digital tool that covers the advice process and requires data to be entered about the client interaction at each stage" |
| One person gives, and the firm reads every record (R3, R39) | Sections 431L and 431Q, read again: the person who gives advice exercises "the care, diligence, and skill that a prudent person engaged in the occupation of giving regulated financial advice would exercise", and a provider "must take all reasonable steps to ensure that A complies with sections 431I to 431P". Nothing read asks for a second person. FMA, guide to the requirements of a full financial advice provider licence, version 11 (December 2026), the part on the advice process, read again: a documented process covers "Steps taken to deliver financial advice", "Explaining the nature and scope of advice and testing clients' understanding of it", "Initial client suitability assessment" and "Ongoing client suitability assessment" |
| Nothing is removed, and no keep-until day (R36) | Condition 1: records are kept "for a period of at least 7 years from the later of" the day the record is made, the day the advice is given, "the date any later record is made that refers to or relies upon information in the record", and the end of the life of the product advised on. A record that replaces an earlier one relies on it, so the earlier one's time starts again |
| The Customer reads the advice (R40) | Standard 4, commentary: the client understands the advice well enough to decide "whether the financial advice is based on valid assumptions about the client's circumstances" and "whether the fees and costs associated with following the financial advice … are acceptable" |
| Few readers, no log, the firm's part apart (R1, R15, R46) | Code, standard 5 and its commentary, read again: client information includes "information in work papers and records, and the financial advice given to the client", and "only authorised personnel of the financial advice provider have access" |

Not read:

- The disclosure regulations, 229A to 229J of the Financial Markets Conduct Regulations 2014, and Schedule 21A, again. An advice record holds no disclosure: AD7 reads them. The record keeping sheet asks for "the client's acknowledgement of receipt" of the disclosure, which is AD7's too.
- The Act's sections on a discretionary service, 432A to 441, again. The roadmap read them; R8 rests on what its §2 and §8.1 say of them.
- Schedule 5 clauses 8 to 15 of the Act, the other exclusions from regulated financial advice. An advice record does not say which advice is regulated (R8).
- The Consumer Vulnerability Framework of the Council of Financial Regulators, which the vulnerability sheet follows.
- The FMA's reports on replacement business, which the record keeping sheet points to. They are about insurance.
- Parts B and C of the standard conditions, and the standard conditions of a transitional licence.
- Whether the Code has a version after version 2, whether the Act has one after 2 November 2026, and whether the Financial Markets Conduct Amendment Bill is enacted. Not checked again since 2026-12-22 (`laws/INDEX.md`, "Things to check by hand").

Nothing read says what a record of advice must hold, in fields, or that advice is a document. The record keeping sheet lists the kinds of information and says that the list is "not limited to" them. The parts of this spec are a reading of that list, and the fields are a choice.

### Points confirmed

Each point states the recommendation, written into the rules above, and the alternative. All twenty-six were confirmed as recommended on 2026-12-23, with the acceptance.

1. **Two permissions for advice, on the fact find and the risk profile too** (R2; fact-finds point 14 and risk-profiles point 16 left this to AD4). Recommended: `advice.read` and `advice.manage`, held by the roles that call the routes today, and the routes of the two earlier specs take them, twelve of thirteen: the write of a questionnaire stays with `tenants.manage` alone. Then `due-diligence.manage` opens no advice read, which is the roadmap's P3 from the side of the role table, and AD15 has a name to hang "who may advise" on. No role gains or loses a route. The cost: two landed specs change their policy names, and their access tests run again. Alternative A: no new permission; advice records take the three Customer names as the fact find does, and compliance-role R10 gains more reads that are not due diligence. Alternative B: the two permissions for advice records only, and the fact find and the risk profile stay as they are, which leaves advice under five names.
2. **An advice record belongs to a Customer, and a recommendation names an account** (R6, R11; roadmap Q3). Recommended: as the roadmap. A Customer may have several records at once. Alternative: at most one record in preparation per Customer, which is simpler for a page and wrong for a Customer who gets advice on two things.
3. **The platform recommends nothing, and lists no portfolios for a Customer** (R5; roadmap Q1). Recommended: no route that returns portfolios by the Customer's risk profile in this slice. AD6 decides whether the form of a recommendation filters the firm's portfolios by a suited profile (portfolio-purpose point 20); a filter of the firm's own statements is close to a recommendation, and the page should say what it is. Alternative: `GET /portfolios?suitsProfile=` now.
4. **One record for every kind of advice, and no field says which** (R8; roadmap Q2 and §8.1, "to settle in AD4"). Recommended: as §8.1. The platform cannot know whether a change inside a discretionary service is regulated financial advice, and a field that a person fills in would be a legal statement that the platform then shows. Alternative: a field `kind` with values such as `EnterService`, `ChangeWithinService` and `Other`, which a firm could report on.
5. **Three statuses, and a discard removes the record** (R7, R20). Recommended: a record in preparation is a working paper; it holds personal information that was never used for advice, and the Code asks that client information is kept only while it is needed. Alternative: a status `Discarded` that keeps the row with its content cleared, as a due diligence submission has (due-diligence-decision R12); that row is kept there because a verification may name it, and nothing names a record in preparation.
6. **A title, and the whole document by `PUT`** (R9, R18). Recommended: one form and one row version, as the fact find. A title so that a list, the Customer Portal and the advice document have a name for the record. Alternative: a route per part; or no title, and a list that shows the start of the scope.
7. **What a record needs before it is given** (R21, R25). Recommended: a scope text and the day it was explained; a recommendation or other advice; for each recommendation the reasons and the risks; for a `Change` and a `Remove` what the change means; for a record that replaces one what it changes. The benefits and the alternatives are never asked for. These are the parts the regulator found missing in files (§11), and a record without them is not a record of advice. Alternative A: benefits too, as the record keeping sheet lists "benefits and risks" together. Alternative B: nothing but a title, and marks for the rest, which is the roadmap's P5 read at its widest.
8. **The day the nature and scope was explained is asked for, and is not after the given day** (R10, R25). Recommended: the Act asks that it comes first for a retail client, and the regulator found it done afterwards. The person states a day; the platform checks that the two days are in order and nothing else. Alternative: optional, with a mark when it is missing or later, since the duty of section 431J is owed to a retail client and the platform does not know who is one.
9. **Four actions, checked against the account when the record is given** (R11, R26). Recommended: `Assign`, `Keep`, `Change` and `Remove`, as the item lists them, because a change of what the Customer has needs more words than a first assignment (point 7). The give refuses an action that does not fit where the account is, so that a given record is true to that moment. Alternative A: three actions, with assign and change as one, and the platform reads which it was. Alternative B: no check at the give, and a mark.
10. **Four profile matches, and a reason for `NotNamed` only** (R22, R23; the item: "the record cannot be given until a reason for the departure is written"). Recommended: as the item. `NotStated`, where the firm said nothing about the portfolio, and `NoProfile`, where the Customer has no assessment, are shown and ask for nothing: there is no statement to depart from, and the reasons of the recommendation are asked for anyway. Alternative A: a reason for `NoProfile` too, since the regulator found investment advice with no risk tolerance assessment; it makes the platform ask for words on advice of a narrow scope where no profile is needed. Alternative B: a reason for all three. **Decided otherwise on 2026-12-25 for `NotStated`:** it asks for a reason too. The person who advises may also be the person who states what a portfolio suits (portfolio-purpose R17), so a match that asks for nothing let them avoid the reason. `NoProfile` stays as confirmed.
11. **A record may be given with no fact find and with no risk profile** (R27; the item's "Also decide"). Recommended: yes, and the read says so with `null`. The scope decides how much a person needs to know, and the platform does not read the scope. Alternative: a text that is required when either is missing.
12. **The give keeps what is there, and a person does not choose what the advice rests on** (R27, R28). Recommended: the working version of the fact find and the current assessment, always. A record cannot then claim to rest on less than the firm held. An old fact find shows its age by the stated days of its parts. Alternative: the person names the version and the assessment, or says "none", which lets advice of a narrow scope leave a fact find out and needs a rule for each choice.
13. **What is copied, and how** (R27, R30, §6). Recommended: the portfolio and the net worth as the reads return them, stored as JSON written once; the fact find and the assessment by reference, since a kept version and an assessment never change; the fee schedules, the holdings and the return not at all, since a past day can be read. The roadmap's P2 and P8 name the fees and the holdings among what is kept; this refines them. Alternative A: tables for the lines, the suited profiles and the mix of each copied portfolio, which is five more tables for rows that nothing queries. Alternative B: a copy of the holdings of each named account and of the fee schedules too, so that a record needs no other read to be shown.
14. **The given day is typed, and the time of the give is kept beside it** (R25, R27). Recommended: advice is often given in a meeting and recorded the next day, so the person states the day. What the record keeps is of the time of the give, and both are shown, so a record that was fixed long after its day shows that. Alternative: the given day is the day of the give, always.
15. **The names that are kept** (R27; roadmap Q17). Recommended: the person who gave the record and the Adviser of the Customer at that moment, each with the id and the name, as a due diligence decision keeps them. The Customer reads the names. Alternative: the id only, and the name of today.
16. **No second person, and no setting for one in this slice** (R3; roadmap Q5). Recommended: one person gives. The setting that the roadmap names as possible, a TenantAdmin who looks at a marked record before it is given, is left out: it adds a status and an action, and nothing read asks for it. A TenantAdmin and a ComplianceOfficer find the records with a departure in the list (R39), which serves section 431Q without a gate. Alternative: the setting now, off to start.
17. **The decision is recorded by a person of the firm, as lines that are added** (R32, R33; roadmap Q12). Recommended: an outcome, a day, a channel, what the person did to check understanding, and a note that is required for `AcceptedInPart`. A later line stands in for an earlier one and removes nothing. Alternative A: one decision that is recorded once and withdrawn when wrong. Alternative B: for `AcceptedInPart`, the ids of the recommendations that were accepted, which AD5 could read; the free part has no id, so a note is needed either way.
18. **The Customer does not read the firm's part** (R15, R40; roadmap Q11). Recommended: `conduct` and the `understanding` of a decision are the firm's notes about its own conduct, and a note about a Customer's circumstances is written more freely when it is not a page of the portal. Everything that was advised, with the reason for a departure, is shown. Alternative: the Customer reads all of it, as the roadmap's P4 says of the advice; the Privacy Act gives a person their own information on request in either case, and that request is the firm's.
19. **Replaced by a later record, and withdrawn when it was a mistake** (R16, R34, R35; the item's "Also decide" recommends replacement only). Recommended: both. Advice that the firm gives again is replaced, and the earlier record stays readable by the Customer. A record that was given under the wrong Customer cannot be put right by a replacement, and without a withdrawal that Customer would read it for good. Alternative: replacement only, as the item says, and a record given by mistake is replaced by one that says so.
20. **An assessment that a given record rests on can still be withdrawn** (R29; risk-profiles "Still open"). Recommended: yes, and the read of the record marks it. Refusing would leave a wrong assessment in force because advice used it. Alternative: refuse the withdrawal until the record is withdrawn or replaced.
21. **What a Customer reads** (R40; roadmap P4, Q11). Recommended: the given records, and no record in preparation or withdrawn; each with the portfolio as it was, the profile match and the reason for a departure. A Customer reads a portfolio here for the first time. Alternative: the Customer reads the titles of withdrawn records too, marked; or does not read the profile match, which keeps the firm's statement about a portfolio to the firm.
22. **Nothing is removed, and no keep-until day** (R36; roadmap Q14). Recommended: as the roadmap. Alternative: show the day 7 years after the latest of the days the condition names, as the end of a business relationship shows its keep-until day.
23. **No event, no job and no setting** (R47). Recommended: nothing subscribes in this slice. AD8 adds the event of a give with the report that it makes, as the trade confirmation added its event with its document; a record given before AD8 lands gets its document by a decision of AD8. Alternative: raise `AdviceRecordGiven` now, so that the event exists from the first given record.
24. **No seed, no page, and no BFF prefix** (§9, §8; roadmap P10). Recommended: as the three specs before. The rich seed gets a Customer at each stage with the pages (AD6), which also add `/advice-records` to the Adviser Portal BFF. Alternative: the rich seed gives two Customers an advice record now, so that AD5 starts with data.
25. **A recommendation may name the goals it serves** (R13; fact-finds R17 expects it). Recommended: an optional list of goal ids. AD9 projects a goal and the document says which account serves it. Alternative: no link until AD9 needs it.
26. **The words and the routes** (§8; roadmap Q15). Recommended: "advice record", "recommendation", "nature and scope", "given", "profile match", "departure", "decision" and "in force"; `/users/customers/{customerId}/advice-records` as a sub-resource, and `/advice-records` for the list of the firm. "Statement of advice" is not used. "Decision" is also the word for the approval of a due diligence record, and the glossary keeps the two apart. Alternative: "response" for what the Customer decided; or every route under `/advice-records`.

Four glossary terms are new, in [glossary.md](../glossary.md): **Advice record**, **Recommendation (of an advice record)**, **Profile match** and **Decision (of a Customer on advice)**.

### Found while writing

- **The roadmap's P2 and P8 keep more than this spec copies.** They name the fees, the holdings and the return among what an advice record keeps. The fee schedules are dated and never change once in effect, and the valuation of a past day gives the holdings, so R30 leaves them out (point 13).
- **The vulnerability sheet was not held.** The risk profile spec listed it as needed before this one. It was downloaded and read on 2026-12-23 (`laws/INDEX.md`). It is about a firm's policies, its staff and its channels, and names nothing that a record of one piece of advice must hold.
- **A ComplianceOfficer and a Customer read a portfolio for the first time.** Neither holds `portfolios.read`. Both read the portfolio of a recommendation as the record keeps it, and a ComplianceOfficer also reads it as it is today in a record in preparation. That is part of the advice record, under `advice.read`.
- **"Decision" is taken.** The glossary has "Decision (on a due diligence record)". The new term carries its own bracket, and the routes differ.
- **A backdated entry can change the valuation of a past day** (ledger-replay-roadmap). The net worth is copied for that reason. The holdings of an account on the given day, which are not copied, can read differently later; point 13 names the alternative.
- **A Customer's risk profile may have a name that left the firm's list.** `Portfolio.MatchFor` then answers `NotNamed` or `NotStated`, never `Named`. The person records a new assessment on the current questionnaire, or writes the reason.
- **A `Keep` can be a departure.** When the Customer's profile changed and the account's portfolio no longer names it, keeping the portfolio needs a reason. That is the case a review exists for (AD10).
- **The give reads the account and does not lock it.** An assignment made between the check and the commit is not seen. The record is then true to a moment a little earlier, and AD5 marks an assignment that disagrees with advice.
- **`givenOn` may be long ago.** A firm could enter old advice from paper, and the record would keep today's fact find and today's portfolio under an old day. Both `givenOn` and `givenAt` are shown, so the gap is visible. An import of past advice is not in this slice.
- **The net worth of a new Customer is empty.** The first advice record of a Customer who brings money to the platform keeps a net worth of nothing; what the Customer has is in the lines of the fact find.
- **The advice record has no place for the fees the Customer was told.** The Code asks that the Customer can judge whether the fees and costs of following the advice are acceptable. The fee schedule is shown on the account page, the disclosure of fees is AD7, and the document prints them (AD8). An Adviser may write them into the reasons until then.
- **An Adviser who is not the Customer's Adviser any more** no longer reads the records they gave. The record keeps their name. Advice that they gave and that was not recorded yet is recorded by a TenantAdmin, who names them at the give (R25; accepted and landed 2026-12-24).
- **A portfolio can be disabled after it was recommended.** The record keeps it, and `portfolio.id` then points at a disabled portfolio.
- **The licence condition counts 7 years from the day a later record relies on an earlier one.** A replacement relies on the record it replaces, and a kept fact find version is relied on by every record that rests on it. KY16 will have to read `replaces` and the versions when it works a day out.

### Found at acceptance

- **The policy columns of two landed specs now give names the code does not take yet.** [fact-finds.md](fact-finds.md) §8 and [risk-profiles.md](risk-profiles.md) §8 say `advice.read` and `advice.manage`, with a sentence under each table that says which names the code takes until this spec lands. The roles are the same before and after.
- **compliance-role R10 said "on these routes, and on no other" and then listed five reads of advice.** They go to `advice.read`, and the rule is about due diligence again. Its R9 counts eighteen permissions for the role.
- **The two new sections have the next free numbers.** [domain-model.md](../domain-model.md) §8.45 and [database-design.md](../database-design.md) §11.41. The script is `0097` if no other script is written first; the number is the next free one when it is built.
- **api-design §3.1 has no note of advice on the rows of `customers.manage` and `customers.manage-own`.** So §13's "lose the routes of advice" changes one row there, `due-diligence.manage`.

### Found while building

- **A goal may leave the fact find while a record in preparation names it.** R26 asks for such a goal in `missing`, so its row has to stay after no version names it. A write of the fact find keeps the row while a recommendation of a record in preparation names it, and the first write after that removes it. R28 and fact-finds R17 say so. The name of such a goal reads as in the latest version that names it, or `null` (R38).
- **The order of the checks of a write.** The shape of the body (400), the Customer and the record (404), the row version (409), the status (400 `errors.Status`), then what the body names. So a caller with a stale read hears that before the status. A give names every reason it is refused for at once, each once.
- **The lookups are in the handlers.** The validator holds the shape and the clock. Whether an account is the Customer's, a portfolio the Tenant's, a goal of the fact find and a replaced record given needs the Customer, so the handler asks it and answers at the same keys.
- **The status in a message is in words**: "in preparation", "given", "withdrawn".
- **A record that is given or withdrawn has `replacedBy` only while it is given** (R34). A withdrawn record is not in force, whatever names it.
- **A replaced record cannot be withdrawn** (R35; decided 2026-12-24, after the landing). A chain of three whose middle record was withdrawn had the first and the last in force at once, both open to a new assignment and both looked at by the review. The alternative was to work out "in force" over the whole chain, in every place that asks for it. A chain that was broken before this rule is not repaired: a person withdraws the record that was the mistake.
- **A filter by profile match compares the records in preparation at the read.** Nothing stores their match (R24). The records in preparation in the caller's scope are few, and those of a given one are filtered in the database.
- **`customerId` on `GET /advice-records` with an id the caller cannot see gives an empty list**, as on the other lists of the firm, and not a 404.
- **The Customer's own list has the envelope of the others** with every line on page 1, so `pageSize` is their number.

Still open, not this slice:

- An assignment that names a recommendation, and whether it may follow advice the Customer has not accepted, have their spec: [advice-assignments.md](advice-assignments.md) (AD5; accepted and landed 2026-12-23)
- The pages, the list in the nav, and the BFF prefix have their portal specs (AD6; §9)
- Disclosure, and the Customer's acknowledgement of it, have their spec: [advice-disclosure.md](advice-disclosure.md) (AD7; accepted and landed 2026-12-23)
- The advice document and the event of a give have their spec: [advice-document.md](advice-document.md) (AD8; accepted and landed 2026-12-23)
- The projection of a goal on an advice record has its spec: [goal-projections.md](goal-projections.md) (AD9; accepted and landed 2026-12-23)
- Review reasons: a fact find or a profile that changed after advice, a withdrawn assessment, a portfolio that changed, the firm's interval (AD10) They have their spec: [advice-review.md](advice-review.md) (accepted and landed 2026-12-24).
- A second person before a give (point 16)
- A filter of the portfolios by a suited profile (point 3)
- A copy of the holdings and the fees on a given record (point 13)
- An import of advice that was given before the firm used the platform
- Who may advise on what (AD15), and wholesale clients (AD16)
- A write and a tick by the Customer (AD11)
- Seeded advice records (point 24)
- What a removal after the retention time is (kyc-roadmap KY16)
- A rule for the whole request log ([known issue](../known-issues/request-log-prints-record-requests.md))
- A departure reason that holds when the person who advises also states what the portfolio suits (R23): [known issue](../known-issues/resolved/departure-reason-can-be-avoided.md). Since 2026-12-25 `NotStated` asks for a reason and a given record keeps who stated the purpose. Two ways are left that a person can read from the record and that the platform does not stop: they add the Customer's profile to the portfolio, give the record and take it off again; or they withdraw the Customer's assessment (risk-profiles R26), so that the match reads `NoProfile`, which asks for nothing

---

## 12. Where the code and its tests are

| Part | Code | Tests |
| --- | --- | --- |
| The two permissions (R2) | `src/Application/Common/Security/Policies.cs`, `RolePermissions.cs`; `src/Web/Endpoints/FactFinds.cs`, `RiskProfiles.cs` | unit `Common/Security/RolePermissionsTests.cs`, `AdviceRequestAccessTests.cs`; functional: the tests of access of `FactFinds/` and `RiskProfiles/` |
| The script (§6) | `database/schema/0097_advice_records.sql`; `src/Infrastructure/Data/Configurations/AdviceRecordConfiguration.cs` | integration `AppliedSchema/AdviceRecordsSchemaTests.cs`, `TenantCompositeKeysSchemaTests.cs` |
| The content and its refusals (R9 to R16) | `src/Domain/AdviceRecords/AdviceRecordContent.cs`; `src/Application/AdviceRecords/AdviceRecordDocument.cs`, `AdviceReferenceReader.cs` | unit `AdviceRecords/AdviceRecordContentTests.cs`, `SaveAdviceRecordValidatorTests.cs`; functional `AdviceRecords/WriteAdviceRecordTests.cs` |
| A kept version of the fact find (R28, R41) | `src/Domain/Entities/FactFind.cs`, `FactFindVersion.cs`; `src/Application/FactFinds/GetCustomerFactFindVersion.cs`, `GetMyFactFindVersion.cs`, `FactFindReader.cs` | unit `FactFinds/FactFindVersionKeepTests.cs`; functional `FactFinds/FactFindVersionTests.cs`, `AdviceRecords/AdviceRecordFactFindVersionTests.cs` |
| Create, save, discard and the item (R1, R17 to R20, R37, R38) | `src/Domain/Entities/AdviceRecord.cs`, `AdviceRecommendation.cs`; `src/Application/AdviceRecords/OpenAdviceRecord.cs`, `SaveAdviceRecord.cs`, `DiscardAdviceRecord.cs`, `AdviceRecordCommand.cs`, `GetCustomerAdviceRecord.cs`, `AdviceRecordReader.cs`; `src/Web/Endpoints/CustomerAdviceRecords.cs` | functional `AdviceRecords/WriteAdviceRecordTests.cs` |
| The profile match, and what a record still needs (R21 to R24, R26) | `src/Domain/AdviceRecords/ProfileMatches.cs`, `AdviceNeed.cs`, `AdviceBasis.cs`; `src/Application/AdviceRecords/AdviceMoment.cs` | unit `AdviceRecords/ProfileMatchTests.cs`, `AdviceRecordGapsTests.cs`; functional `AdviceRecords/AdviceRecordMomentTests.cs` |
| The give (R25, R27, R29 to R31) | `src/Application/AdviceRecords/GiveAdviceRecord.cs`, `AdviceSnapshots.cs` | unit `AdviceRecords/AdviceRecordTests.cs`; functional `AdviceRecords/GiveAdviceRecordTests.cs` |
| The decision (R32, R33) | `src/Domain/Entities/AdviceDecision.cs`; `src/Application/AdviceRecords/RecordAdviceDecision.cs` | unit `AdviceRecords/AdviceRecordTests.cs`; functional `AdviceRecords/AdviceDecisionTests.cs` |
| Replaced, and the withdrawal (R16, R34, R35) | `src/Application/AdviceRecords/WithdrawAdviceRecord.cs`, `AdviceRecordReader.cs` | unit `AdviceRecords/AdviceRecordTests.cs`; functional `AdviceRecords/ReplaceAndWithdrawTests.cs` |
| The lists (R39, R42) | `src/Application/AdviceRecords/AdviceRecordLists.cs`, `GetCustomerAdviceRecords.cs`, `GetAdviceRecords.cs`; `src/Web/Endpoints/AdviceRecords.cs` | functional `AdviceRecords/GetAdviceRecordsTests.cs` |
| The Customer's own reads (R40) | `src/Application/AdviceRecords/GetMyAdviceRecords.cs`, `GetMyAdviceRecord.cs`, `MyAdviceRecordDto.cs`; `src/Web/Endpoints/Users.cs` | functional `AdviceRecords/GetMyAdviceRecordsTests.cs` |
| Not due diligence, and not in a log (R45, R46) | the `ToString()` of `AdviceRecordCommand` and `OpenAdviceRecordCommand` | functional `AdviceRecords/AdviceRecordPrivacyTests.cs` |

---

## 13. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-12-23), and the parts marked "with the code" when it landed on the same day. Each changed rule says that it is accepted and landed.

| Doc | Change |
| --- | --- |
| [advice-roadmap.md](../roadmaps/advice-roadmap.md) | §9 row 4: accepted. AD4: its spec and what it decided, with the points of "Also decide" answered. §8: Q1, Q2, Q3, Q5, Q12, Q14 and Q17 are written as rules, with Q13, Q4, Q11 and Q15 for an advice record, with the rule ids; Q4 is refined by point 1. §8.1: the row of Q2 is settled (R8). P2 and P8: what a record copies and what it reads by the day (point 13). AD5, AD8 and AD10: what they find here (R43, R44). §11: the vulnerability sheet as a source, and what S5, S9, S10, S11 and S13 read for this spec. With the code: §1.1, §1.4 and §3, what the platform holds |
| [fact-finds.md](fact-finds.md) | R1: the routes take `advice.read` and `advice.manage`. R5: a version that an advice record rests on is kept, and the next write starts a new one; the fact find has more than one version from then. R17: a goal's row is removed when no version names it, which is no longer at once. R23, R27: `kept` and `versions` on the two reads. R25, R26: a write after a give. New rules for the two reads of a version. §5, §6: `KeptAt`. §8: the two routes. Point 14 and "Still open": the permissions have a spec. History row |
| [risk-profiles.md](risk-profiles.md) | R1, R2: the routes take `advice.read` and `advice.manage`, with `tenants.manage` where it is. R26: an assessment that a given advice record rests on is withdrawn as any other, and the record says so. R34: an advice record names an assessment and keeps the name of its profile. Point 16 and "Still open": the permissions and the withdrawal have a spec. History row |
| [portfolio-purpose.md](portfolio-purpose.md) | R28, R29: `Portfolio.MatchFor` is called by the advice record, and the copy is stored as R27 here says. R27: a Customer and a ComplianceOfficer read a portfolio as an advice record keeps it. "Still open": the comparison has a spec. History row |
| [portfolios.md](portfolios.md) | None. Checked at acceptance: no assign, unassign or rebalance reads an advice record before AD5 |
| [customers.md](customers.md) | "What belongs to a Customer besides the person": a new entry, the advice records, with the routes, who writes and what the Customer reads; the entries of the fact find and the risk profile name the two permissions. §8: the sub-resource. History row |
| [compliance-role.md](compliance-role.md) | R9: a ComplianceOfficer holds `advice.read` too, which makes eighteen permissions. R10: `due-diligence.manage` is no longer a name on the read of a fact find, the four reads of the risk profile and the questionnaire; those take `advice.read`. R11: unchanged, and the scope of an advice read is the scope of the Customer routes. History row |
| [tenants.md](tenants.md) | R32: the reads of a risk questionnaire take `tenants.manage` or `advice.read`, and the preview `tenants.manage` or `advice.manage`. History row |
| [net-worth.md](net-worth.md) | R3: the four fields of the Customer read are also kept by a given advice record (R27). History row |
| [due-diligence-records.md](due-diligence-records.md), [due-diligence-decision.md](due-diligence-decision.md), [due-diligence-file-and-register.md](due-diligence-file-and-register.md), [due-diligence-reliance.md](due-diligence-reliance.md), [account-monitoring.md](account-monitoring.md) | None. Checked at acceptance: no read, file, register or rule of them takes anything of an advice record (R45) |
| [bff-adviser-portal.md](bff-adviser-portal.md), [bff-customer-portal.md](bff-customer-portal.md) | The route tables: the new routes under the prefix `/users`, with "no page calls it yet". bff-adviser-portal: `/advice-records` is not proxied before AD6 |
| [customer-portal.md](../customer-portal/customer-portal.md), [adviser-portal.md](../adviser-portal/adviser-portal.md), [back-office.md](../backoffice/back-office.md) | None. Checked at acceptance: no page reads or writes an advice record before AD6, and no page asks a permission by name |
| [api-design.md](../api-design.md) | §3.1: two rows, `advice.read` and `advice.manage`; the owner notes of `customers.manage`, `customers.manage-own`, `due-diligence.manage` and `tenants.manage` lose the routes of advice. §6: the Customers row gains the sub-resource, a new row "Advice records" for `/advice-records`, and the Tenants row the new names. §7.3 and §7.4: the thirteen routes, the items, the 400 and 409 cases; the names on the routes of the fact find and the risk profile. Change log |
| [domain-model.md](../domain-model.md) | A new section: `AdviceRecord` with its recommendations and decisions, `AdviceBasis` and the six enums, with the invariants of §5. §8.42: `KeptAt`, `FactFind.Keep`, and a fact find with more than one version. Change log |
| [database-design.md](../database-design.md) | §9: the script, not written yet. A new section for the four tables. §11.38: `KeptAt`. Change log |
| [glossary.md](../glossary.md) | The four terms: accepted, not landed. "Version (of a fact find)": kept by a given advice record. "Customer": has none, one or many advice records. "Risk profile assessment": an advice record may rest on it. "Suited profile": compared by the profile match. "Decision (on a due diligence record)": not the decision of a Customer on advice. "Net worth": also kept by a given advice record |
| [ADR 0013](../adr/0013-roles-authorization-single-user-table.md) | None. What a role holds is code, and the table is in api-design §3.1 |
| `laws/INDEX.md` (not in the repository) | Changed with this spec, on 2026-12-23: the vulnerability sheet under "Have", and what was read again for it |
| [function-plan.md](../function-plan.md) §7 | The row "Advice documents / SoA": the spec of AD4 is accepted and not built. History row. With the code: §3, what is built |
| [future-plans.md](../future-plans.md) §14 | AD4 has a spec and its state |
| [features/README.md](README.md), [README.md](../README.md), [index.md](../index.md) | Status: AD4 accepted, not landed. "Current work" of the README names this spec as open |
| [known-issues/request-log-prints-record-requests.md](../known-issues/request-log-prints-record-requests.md) | The six commands of this spec among those that print no value |

---

## 14. History

| Date | Change |
| --- | --- |
| 2026-12-23 | Written, for review. Twenty-six points wait for confirmation |
| 2026-12-23 | Accepted. The twenty-six points of §11 confirmed as recommended; the docs of §13 changed. "Found at acceptance" added to §11 |
| 2026-12-23 | [advice-assignments.md](advice-assignments.md): R43 and "Still open" name the spec of an assignment that follows advice. No rule changed. Accepted, not landed |
| 2026-12-23 | [adviser-portal-advice-records.md](../adviser-portal/adviser-portal-advice-records.md), [customer-portal-advice.md](../customer-portal/customer-portal-advice.md): §9 names the portal specs of the pages, §9.1 the rich seed, and "Still open" that the pages have a spec. No rule changed. Accepted, not landed |
| 2026-12-23 | Landed. R28, R38 and R40 say more than they did: a goal that a record in preparation names, the envelope of the Customer's own list, and `missing` on the Customer's item. "Found while building" added to §11. §10 says what is tested and §12 where; the test plan and the suggested commits they held are gone |
| 2026-12-23 | [advice-assignments.md](advice-assignments.md): an assignment that follows advice landed. No rule changed |
| 2026-12-23 | [adviser-portal-advice-records.md](../adviser-portal/adviser-portal-advice-records.md): the pages of the firm landed, with the prefix `/advice-records` and the rich seed of §9.1. No rule changed |
| 2026-12-23 | [customer-portal-advice.md](../customer-portal/customer-portal-advice.md): the Customer's pages landed. No rule changed |
| 2026-12-23 | [advice-disclosure.md](advice-disclosure.md): R21, R25, R27, R31, R37, R39, R40 and R47 name the disclosure state of a record, the name `Disclosure` in `missing`, the gate of a give and `disclosure_required`; §5, §6 and §8.2 the member, the column and the refusal; "Still open" that disclosure has a spec. No rule of this spec changed for a Tenant whose disclosure setting is off. Accepted, not landed |
| 2026-12-23 | [advice-document.md](advice-document.md): R25 and R47 name the event of a give, `AdviceRecordGiven`; R37, R39 and R40 name `document` on the items and the lines, and the Customer's route of the file; R44 what the document reads; §5 the event, §8 the two routes; "Still open" that the document has a spec. No rule of a write changed: a give is taken as before. Accepted, not landed |
| 2026-12-23 | [advice-disclosure.md](advice-disclosure.md): disclosure for advice landed. No rule changed |
| 2026-12-23 | [advice-document.md](advice-document.md): the advice document landed. No rule changed |
| 2026-12-23 | [goal-projections.md](goal-projections.md): R13, R17, R18, R21, R25, R27, R28, R31, R37, R40 and R44 name `projections` on the document and on the two items, the refusal of a give and what a give keeps; §5 and §6 the child and its two tables; "Still open" that the projection has a spec. No rule changed for a record with no projection. Accepted, not landed |
| 2026-12-23 | [goal-projections.md](goal-projections.md): landed. No rule changed |
| 2026-12-24 | [advice-review.md](advice-review.md): R25 and R35, a give and a withdrawal close advice review reasons; R28, a no-new-advice decision keeps a version of the fact find too; R29, R44 and R47 name the spec of the review and its daily job. §2 "Out" and "Still open": the review has a spec. No rule of a record changed. Accepted, not landed |
| 2026-12-24 | [advice-review.md](advice-review.md): landed. No rule changed |
| 2026-12-24 | R34, R35 and §7: a record that is replaced cannot be withdrawn, and a withdrawal takes the lock of the give. Found by the review of the advice items |
| 2026-12-24 | [adviser-portal-disclosure.md](../adviser-portal/adviser-portal-disclosure.md): §9, the page of a record shows `disclosure` and has words for `Disclosure`. No rule changed. Accepted, not landed |
| 2026-12-24 | [adviser-portal-disclosure.md](../adviser-portal/adviser-portal-disclosure.md): §9, the pages landed. No rule changed |
| 2026-12-24 | R25, R27, §8.2: a give may name the Adviser who gave the advice, `adviserId`, and the record keeps that person as its Adviser. Without it nothing changes. Accepted and landed ([late-advice-of-former-adviser.md](../known-issues/resolved/late-advice-of-former-adviser.md)) |
| 2026-12-24 | "Still open": a departure reason can be avoided by the person who states what a portfolio suits ([departure-reason-can-be-avoided.md](../known-issues/resolved/departure-reason-can-be-avoided.md)). No rule changed |
| 2026-12-25 | R22, R23, R27, R40, §5, §8.2, point 10: a recommendation of a portfolio that names no risk profile of the firm (`NotStated`) needs a reason, as a departure does; a given record keeps who stated the purpose of a portfolio, and the Customer does not read it ([departure-reason-can-be-avoided.md](../known-issues/resolved/departure-reason-can-be-avoided.md)). Accepted and landed |
