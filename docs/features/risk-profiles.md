---
title: "Risk profiles"
status: accepted
language: en
owner: ""
created: 2026-12-22
last_updated: 2026-12-24
related:
  - ../roadmaps/advice-roadmap.md
  - ../roadmaps/kyc-roadmap.md
  - ../roadmaps/custodial-roadmap.md
  - ../function-plan.md
  - ../future-plans.md
  - fact-finds.md
  - customers.md
  - tenants.md
  - compliance-role.md
  - tenant-admin-ledger-reads.md
  - due-diligence-decision.md
  - due-diligence-evidence.md
  - due-diligence-entities.md
  - advisory-fee-accrual.md
  - portfolios.md
  - portfolio-purpose.md
  - advice-records.md
  - advice-disclosure.md
  - fif-report.md
  - rich-demo-seed.md
  - bff-adviser-portal.md
  - bff-customer-portal.md
  - ../customer-portal/customer-portal.md
  - ../adviser-portal/adviser-portal.md
  - ../backoffice/back-office.md
  - ../adr/0013-roles-authorization-single-user-table.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../glossary.md
  - ../known-issues/request-log-prints-record-requests.md
---

# Risk profiles

Item **AD2** of [advice-roadmap.md](../roadmaps/advice-roadmap.md), step 2 of its §9: "the risk profile". It writes the roadmap's **Q6** and **Q7** as rules, the rest of **Q16**, and **Q4**, **Q11** and **Q15** as far as they concern a risk profile. It answers the points of the item's "Also decide".

Today the platform holds what a Customer told the firm about their money and their goals ([fact-finds.md](fact-finds.md)). Nothing says how much investment risk the Customer is willing to take, or how much they can afford to take. The code of conduct names risk tolerance beside the financial situation, the needs and the goals, and the regulator found advisers who gave investment advice without asking about it (§11, "What was read for this spec").

This slice adds three things.

- The **risk questionnaire** of a Tenant: the firm's own questions, the answers a Customer can give, and what each answer counts for. It also holds the firm's list of **risk profiles**, from the least risk to the most. A questionnaire has versions, and a version never changes.
- The **risk profile assessment** of a Customer: the answers the Customer gave on one day to one version, the score the platform adds up, the profile that score gives, and the profile a person of the firm set. A person may set another profile than the answers give, with a reason. An assessment is never changed. An older one is kept.
- A **preview**: the platform works out what a set of answers gives, and stores nothing.

The Customer's Adviser or a TenantAdmin records an assessment. A SystemAdmin writes the questionnaire with the firm. The Customer reads their own assessments.

It compares a profile with no portfolio (AD3, AD4), it says nothing about when a profile is too old (AD10), it stops no flow, and it has no page (AD6).

New: the tables `RiskQuestionnaireVersions`, `RiskQuestionnaireProfiles`, `RiskQuestionnaireQuestions`, `RiskQuestionnaireAnswers`, `RiskProfileAssessments` and `RiskProfileAssessmentAnswers` (one script); ten routes (§8); four glossary terms. No permission, problem code, domain event, outbox event, port, job or AppHost resource. No change to a portal, a BFF allow-list, a report, a seed or the simulator.

**Status is `accepted` (2026-12-22), landed 2026-12-22.** It is a build contract. Where the code and its tests are: §12. The twenty-two points of §11 were confirmed as recommended on 2026-12-22. The docs listed in §13 were changed with the acceptance, and the rows marked "with the code" when it landed. What building it found is in §11, "Found while building".

Nothing in this spec claims that a questionnaire measures what it asks about, that a score is right, or that a profile suits a Customer (roadmap P1, P6). The starting questionnaire of §4.3 was invented for this spec, and nobody has tested it.

---

## 1. Summary

| | Today | After this slice |
| --- | --- | --- |
| The firm's risk profiles | Not held | An ordered list of 2 to 10 names, from the least risk to the most, each with a description. It starts as Defensive, Conservative, Balanced, Growth and Aggressive (R5, R9) |
| The firm's questions | Not held | A **risk questionnaire** with versions. A version holds the list of profiles and 1 to 40 questions with 2 to 6 answers each (R6, R10) |
| What an answer counts for | — | An answer of a **tolerance question** has a score. An answer of a **capacity question** has no score and may set a **ceiling**, the highest profile the answer allows (R10) |
| A change of the questionnaire | — | Every write is a new version. A version that exists never changes (R6, R12) |
| A firm that has written none | — | Has the **starting questionnaire**, as version 1 (R7, §4.3) |
| What a Customer answered | Not held | A **risk profile assessment**: one answer to each question of one version, with the day the Customer gave them (R20 to R22) |
| The score | — | The platform adds up the scores of the tolerance answers, reads the profile of that sum from the version, and lowers it to the ceiling when there is one. That is the **worked-out profile** (R15 to R18) |
| The profile of the Customer | Not held | The profile a person of the firm set in the assessment: the worked-out profile, or another one with a reason (R23) |
| A change later | — | A new assessment. The older one is kept, and a wrong one is withdrawn with a note (R20, R26) |
| Who writes | — | A SystemAdmin writes the questionnaire. The Adviser of the Customer, or a TenantAdmin, records and withdraws an assessment (R1 to R3) |
| Who reads | — | The same people, a ComplianceOfficer, and the Customer, who reads their own assessments (R1, R2, R31) |
| The risk rating of due diligence | Set at an approval, never told to the Customer | Unchanged. It is in no read of this spec, and a risk profile is in no read of due diligence (R33) |

The rule that distinguishes this slice: the platform adds up and looks up, and a person decides. The questions, what each answer counts for and the profiles are the firm's. The platform works out one profile from the answers by the firm's own table. A person of the firm sets the profile of the Customer and is free to set another, with a reason that is kept.

### 1.1 Worked example

The Customer of the fact find spec: Riley Chen, a single person aged 40, of Adviser A. The firm has written no questionnaire, so it has the starting one (§4.3): seven tolerance questions, three capacity questions and five profiles.

`GET /tenants/{tenantId}/risk-questionnaire` by Adviser A returns version 1, with `"starting": true`, the five profiles with the lowest sum that gives each, and the ten questions with their answers.

On 2026-12-23 Adviser A asks Riley the questions. Before recording anything, A sends the answers to `POST /tenants/{tenantId}/risk-questionnaire/preview`:

```json
{
  "version": 1,
  "answers": [
    { "question": 1, "answer": 4 },
    { "question": 2, "answer": 4 },
    { "question": 3, "answer": 4 },
    { "question": 4, "answer": 4 },
    { "question": 5, "answer": 2 },
    { "question": 6, "answer": 3 },
    { "question": 7, "answer": 2 },
    { "question": 8, "answer": 4 },
    { "question": 9, "answer": 3 },
    { "question": 10, "answer": 3 }
  ]
}
```

→ 200

```json
{
  "version": 1,
  "score": 19,
  "scoreProfile": "Growth",
  "ceiling": null,
  "ceilingFrom": [],
  "workedOutProfile": "Growth"
}
```

The sum is 3 + 3 + 3 + 4 + 1 + 3 + 2 = 19. The starting questionnaire reads 18 to 23 as Growth. None of Riley's three capacity answers sets a ceiling. Nothing is stored.

A and Riley talk about what Growth means. A records the assessment, `POST /users/customers/{customerId}/risk-profile/assessments`, with the same `answers` and

```json
{
  "questionnaireVersion": 1,
  "statedOn": "2026-12-23",
  "profile": null,
  "reason": null,
  "note": null
}
```

→ 201 `{ "id": "…" }`. `profile` is `null`, so the profile set is the worked-out one, Growth.

A second Customer of the firm, Kiri Walker, is 62 and plans to stop work in four years. Kiri's tolerance answers add up to 21, which is Growth too. To question 8, "When do you expect to start spending most of this money?", Kiri answers "In 3 to 5 years", an answer with the ceiling Conservative. Kiri's other two capacity answers have the ceiling Balanced. The preview returns

```json
{
  "version": 1,
  "score": 21,
  "scoreProfile": "Growth",
  "ceiling": "Conservative",
  "ceilingFrom": [8],
  "workedOutProfile": "Conservative"
}
```

| Who asks | Request | Answer |
| --- | --- | --- |
| Adviser B, Kiri's Adviser | Records with `"profile": null` | 201. The profile set is Conservative; `departure` is `None` |
| Adviser B | Records with `"profile": "Balanced"` and no reason | 400 `errors.Reason` |
| Adviser B | Records with `"profile": "Balanced"` and a reason | 201. `departure` is `Higher` and `aboveCeiling` is `true`. Nothing is refused: the read says what was done (R28) |
| Adviser A | Records for Riley with `"profile": "Balanced"` and the reason "Riley asked for less movement than the answers allow" | 201. `departure` is `Lower` |
| Riley, in the Customer Portal's session | `GET /users/me/risk-profile` | 200: the current assessment with each question, the answer chosen, the score and the profile, and one line for each earlier assessment. No name of who recorded it |
| Riley | `GET /users/customers/{customerId}/risk-profile` | 403, as on every `/users/customers` route |
| Adviser B | The same route with Riley's id | 404 |
| A ComplianceOfficer of the Tenant | The same route | 200. `POST …/assessments` → 403 |
| A SystemAdmin | `PUT /tenants/{tenantId}/risk-questionnaire` with the firm's own questions and `"replaces": 1` | 204. The firm's questionnaire is now version 2. Riley's assessment stays as it was, with the texts of version 1 |
| Adviser A, with the old form still open | Records with `"questionnaireVersion": 1` | 400 `errors.QuestionnaireVersion` |
| Anyone | `GET /users/customers/{customerId}/due-diligence` | The due diligence record of today. Nothing of a risk profile is in it |

What the example shows:

- **Two kinds of question.** A high score cannot hide a short time or a loss the Customer could not bear: the capacity answers are not in the sum, and they can only lower the profile.
- **A person sets the profile.** The platform works one out and a person may depart from it, in either direction, with a reason.
- **What was recorded stays.** A new version of the questionnaire changes no assessment.

---

## 2. Scope

**In**

- Domain: `RiskQuestionnaireVersion` with its profiles, questions and answers; the starting questionnaire; the outcome of a set of answers; `RiskProfileAssessment` with its answers and its withdrawal; the enums `RiskQuestionKind` and `RiskProfileDeparture`.
- Application: three commands and six queries, under `src/Application/RiskProfiles/`.
- Database: one script for the six tables.
- HTTP: the ten routes of §8.
- Tests: §10, with the cross-tenant 404 and the 404 of another Adviser's Customer.

**Out**

- A comparison of a profile with a portfolio (AD4), and what a portfolio suits, which has its own spec: [portfolio-purpose.md](portfolio-purpose.md) (AD3; accepted and landed 2026-12-23). No read of this spec names a portfolio.
- The return a goal needs, which the guide of the CFA Institute calls the need for risk (AD9, AD4).
- A profile for one goal or for one account. This slice has one risk profile per Customer, as the roadmap's AD4 compares it with each recommended portfolio (point 14).
- When a profile is too old, and a review reason for a profile that changed (AD10). This slice keeps the day of each assessment and works nothing out from it. Both have their spec: [advice-review.md](advice-review.md) (accepted and landed 2026-12-24).
- A page in the Adviser Portal, the Customer Portal or the Back Office (AD6).
- A write by the Customer (AD11; roadmap P9).
- A second person who checks an assessment (roadmap Q5).
- A draft of a questionnaire, a version that takes effect on a later day, a copy of a questionnaire from another Tenant, and an import from a file.
- More than one questionnaire per Tenant: one per kind of Customer, per kind of advice or per language.
- A question that is answered in words, with a number or with more than one choice. Every question has one answer chosen from 2 to 6.
- A weight on a question, a score per subject, a check that two answers agree, and any statistic of a questionnaire. The platform holds no evidence that a questionnaire is valid or reliable (R37).
- Fixed fields for a time horizon, a need for cash or a capacity for loss. The firm asks them as capacity questions, in its own words (point 6).
- An assessment with no answers, for a profile set on judgement alone.
- An assessment of two people together. Households and joint accounts are not built (function-plan §7).
- A list of the Customers with no assessment or with a given profile, and a field on the Customer item (R32).
- A field on the tenant item (R13).
- Whether a Customer is a retail client or a wholesale client (AD16).
- A delete, and the end of retention: kyc-roadmap KY16 (roadmap Q14).
- A notice to the person about what is collected and why (Privacy Act 2020, principle 3). It is the firm's.
- A change to the request log ([known issue](../known-issues/request-log-prints-record-requests.md)).

---

## 3. Stories

1. As a SystemAdmin I write a firm's questionnaire with the firm: its profiles, its questions, and what each answer counts for.
2. As a SystemAdmin I change a questionnaire, and I know that no answer a Customer gave before reads differently afterwards.
3. As an Adviser I read my firm's questionnaire, ask my Customer its questions, and see what the answers give before I record anything.
4. As an Adviser I record the answers with the day the Customer gave them, and the profile I set.
5. As an Adviser I set another profile than the answers give, and I write down why.
6. As an Adviser I withdraw an assessment I recorded by mistake, and it stays on the file as withdrawn.
7. As a TenantAdmin I read and record the assessments of any Customer of my firm.
8. As a ComplianceOfficer I read the questionnaire and the assessments of any Customer of my firm, and I change nothing.
9. As a Customer I read what I answered, what it added up to, and which profile the firm set for me and why.
10. As an Adviser I cannot read the assessments of another Adviser's Customer, and I cannot tell whether that Customer exists.
11. As the firm I know that no answer, score or profile is in a log, a report, a list or the due diligence file.
12. As the author of the next items I find a list of profiles for a portfolio to name (AD3), and an assessment with an id for an advice record to rest on (AD4).

---

## 4. Rules

### 4.1 Access

| ID | Rule |
| --- | --- |
| R1 | **Access to the questionnaire.** `PUT /tenants/{tenantId}/risk-questionnaire` takes `tenants.manage` (SystemAdmin). The two reads of a questionnaire take `tenants.manage` or `advice.read`, which a TenantAdmin, an Adviser and a ComplianceOfficer hold. The preview takes `tenants.manage` or `advice.manage`, which a TenantAdmin and an Adviser hold. The two permissions are those of [advice-records.md](advice-records.md) R2 (accepted and landed 2026-12-23). Before it the reads took `tenants.manage`, `customers.manage`, `customers.manage-own` or `due-diligence.manage`, and the preview the first three; the roles are the same. A SystemAdmin names any Tenant, a disabled one too. Every other caller reads the Tenant of their token: the id of another Tenant → 404, not 403, as on the ledger check ([tenant-admin-ledger-reads.md](tenant-admin-ledger-reads.md) R3). A Customer → 403 on all four routes; a TenantAdmin, an Adviser and a ComplianceOfficer → 403 on the `PUT`; a ComplianceOfficer → 403 on the preview. A caller of a disabled Tenant → 403 (identity-auth §4.5). An unknown `{tenantId}` → 404. Missing or dead Bearer → 401, never 302. `{tenantId}` is a PublicId. |
| R2 | **Access to the assessments.** The two reads under `/users/customers/{customerId}/risk-profile` take `advice.read`. The two writes, record and withdraw, take `advice.manage` (advice-records R2; accepted and landed 2026-12-23). All four have the scope of every `/users/customers` route (customers R17; compliance-role R11): a TenantAdmin and a ComplianceOfficer the Customers of the Tenant, an Adviser the Customers assigned to them. `GET /users/me/risk-profile` and `GET /users/me/risk-profile/assessments/{assessmentId}` take `users.me`. A SystemAdmin and a Customer on the four staff routes → 403; a ComplianceOfficer on the two writes → 403. A Customer of another Tenant, a Customer who is not assigned to the calling Adviser, an id that is not a Customer, and an unknown id → 404, not 403. An `{assessmentId}` that is not an assessment of that Customer → 404. `{customerId}`, `{assessmentId}` and every JSON `id` are PublicIds. This is the roadmap's Q4. |
| R3 | **Who writes.** A SystemAdmin writes a questionnaire, with the Tenant, as the due diligence settings are written (roadmap Q6). The Adviser of the Customer or a TenantAdmin records and withdraws an assessment. One person is enough: an assessment is not advice and not a decision about a flow (roadmap Q5). A ComplianceOfficer reads and does not write. A Customer writes nothing (roadmap P9; custodial-roadmap D6). |
| R4 | **Any Customer.** The assessments of a Disabled Customer, of a restricted Customer and of a Customer whose business relationship has ended are read, recorded and withdrawn as any other. A Customer that is a company or a trust has assessments as a person has: the questions are asked of the people who decide for it, and the note of the assessment says who answered (R24; roadmap Q16). No rule of this spec reads `UserStatus`, a restriction, the end of a relationship or the kind of holder of a due diligence record. |

### 4.2 The risk profiles and the questionnaire

| ID | Rule |
| --- | --- |
| R5 | **Risk profile.** A named level of investment risk that a firm uses to say what fits a Customer. A firm has a list of 2 to 10 of them, in an order from the least risk to the most. The platform knows a profile by its name and its place in the list, and nothing else: it holds no asset mix, no figure and no meaning for a name. The list is part of a version of the questionnaire (R6), and **the risk profiles of a Tenant** are those of its current version. A risk profile is not a risk rating, and the two are never shown as one (R33; roadmap P3, Q15). |
| R6 | **Risk questionnaire and its versions.** Every Tenant has one risk questionnaire. It has versions, numbered from 1. A version is one whole document: a name, the list of profiles (R9) and the questions with their answers (R10). The version with the highest number is the **current version**. A version is written once and never changed or deleted: a change is a new version (R12). So an assessment, which names its version, reads the same for good (roadmap Q6, P2). |
| R7 | **The starting questionnaire.** A Tenant for which no version was written has the starting questionnaire of §4.3 as its version 1. It is there for every Tenant, the ones that exist when this slice lands and every one created later, whoever creates it. The platform stores it for a Tenant the first time something needs the row: the first assessment, or the first write of a version. Until then the reads return it from the constant in the code. Version 1 of every Tenant is the starting questionnaire, and a version that a SystemAdmin writes has the number 2 or more. It is a starting value and not a rule of law (roadmap P5, Q7): it shows the shape, and a firm replaces it with its own. |
| R8 | **Name.** `name` says what the version is, for the people of the firm: trimmed, 1 to 100 characters, required, else 400 `errors.Name`. The starting questionnaire is named `Starting example`. |
| R9 | **Profiles.** `profiles` is a list of 2 to 10 entries in the order of R5, each `{ name, description, scoreFrom }`. `name`: trimmed, 1 to 50 characters, used once in the list without regard to case, stored as typed. `description`: what the profile means, in the firm's words, for the Customer who reads it; `null`, or trimmed, 1 to 500 characters; an empty string is stored as `null`. `scoreFrom`: `null`, or a whole number from 0 to 4,000, the lowest sum of scores that gives this profile (R16). At least one profile has a `scoreFrom`. The first profile of the list that has one has 0, and the values rise strictly along the list. A profile with `null` is given by no sum; a person may still set it (R23). Anything else → 400 `errors.Profiles`, `Profiles must list 2 to 10 risk profiles from the least risk to the most, each with a name of 1 to 50 characters used once. ScoreFrom is 0 on the first profile that has one and rises along the list.` |
| R10 | **Questions and answers.** `questions` is a list of 1 to 40 entries, each `{ kind, text, answers }`. `kind` is `Tolerance` or `Capacity`, and at least one question is a `Tolerance` question. `text`: the question as it is asked; trimmed, 1 to 300 characters. `answers` is a list of 2 to 6 entries, each `{ text, score, ceiling }`, with a `text` of 1 to 200 characters after trimming. An answer of a **tolerance question** has a `score`, a whole number from 0 to 100, and no `ceiling`. An answer of a **capacity question** has no `score`, and a `ceiling` that is `null` or the name of a profile of the same document, matched after trimming and without regard to case: the highest profile that this answer allows. A capacity question whose answers all have `null` is taken: the firm records the fact and caps nothing with it. The questions and the answers are stored and returned in the order sent, and each has a `number` from 1 in that order. Anything else → 400 `errors.Questions`, `Questions must list 1 to 40 questions, at least one of the kind Tolerance, each with a text of 1 to 300 characters and 2 to 6 answers. An answer of a Tolerance question has a score from 0 to 100 and no ceiling. An answer of a Capacity question has no score, and a ceiling that is null or a profile of this document.` |
| R11 | **What the platform does not check.** It does not check that every `scoreFrom` can be reached by some set of answers, that a higher answer has a higher score, that the questions ask about investing, or that a ceiling is sensible. The preview (R19) lets a person try a set of answers. |
| R12 | **The write.** `PUT /tenants/{tenantId}/risk-questionnaire` → 204. The body is the whole document: `name`, `profiles`, `questions` and `replaces`. It becomes a new version with the next number, and is the current version at once. `replaces` is required: the number of the current version as the caller read it, which is 1 while no version was written. Not the current number → 409 `stale_row_version`, as a stale row version is answered. Two writes with the same `replaces` store one version, and the other answers 409. A document equal to the current one is taken, and is a new version. A body with `version`, `starting`, `tenantId` or any field this spec does not name → 400. `replaces` not in the body → 400 `errors.Replaces`. |
| R13 | **What a new version changes.** From that moment a new assessment takes the new version, and an earlier one only for answers that were given on or before the day of this write (R21). Every assessment that exists stays as it was recorded: in force, with the questions, the answers and the profile names of its own version, and the current assessment of its Customer is still the current one (R27). The name of a profile that left the list stays on the assessments that used it (roadmap Q7); the reads say whether it is still a profile of the Tenant (R28). Since [portfolio-purpose.md](portfolio-purpose.md) (accepted and landed 2026-12-23) the writes and the reads of a portfolio read the list of profiles of the current version: a suited profile of a portfolio is a name of that list, a new version changes no portfolio, and a name that left the list stays on the portfolio and is marked (portfolio-purpose R14, R15). Nothing else of the platform reads the questionnaire, and the tenant item gains no field. The projection assumptions of a Tenant give a return for a risk profile by its name: a write of them takes the names of the current list, a new version of the questionnaire changes no version of them, and a return whose name left the list stays and is marked ([goal-projections.md](goal-projections.md) R7, R10; accepted and landed 2026-12-23). |
| R14 | **The reads.** `GET /tenants/{tenantId}/risk-questionnaire` → 200 with the current version. `GET /tenants/{tenantId}/risk-questionnaire/versions/{number}` → 200 with that version; a number that is not a version of the Tenant → 404. The item of §8.1: `version`; `starting`, which is `true` for version 1 and for no other; `name`; `createdAt`, the time a written version was written and `null` for version 1; `profiles`; `questions`, each with its `number` and each answer with its `number`; `lowestScore` and `highestScore`, the lowest and the highest sum a set of answers can have. Every caller who may read it reads all of it, the scores and the ceilings too. A Customer reads no questionnaire (R31). |

### 4.3 The starting questionnaire

Invented for this spec. Its subjects are those such a questionnaire asks about. No wording is taken from the investor profiler of Sorted or from the guide of the CFA Institute (§11). Nobody has tested whether it measures anything (R37).

The profiles:

| Name | Description | `scoreFrom` |
| --- | --- | --- |
| Defensive | Wants the value of the money to stay steady, and accepts low growth for that. | 0 |
| Conservative | Accepts small falls in value for a little more growth. | 6 |
| Balanced | Accepts some falls in value for moderate growth over time. | 12 |
| Growth | Accepts large falls in value in some years for higher growth over a long time. | 18 |
| Aggressive | Accepts very large falls in value in some years for the highest growth over a long time. | 24 |

The tolerance questions, each answer with its score. The lowest sum is 0 and the highest is 28.

| # | Question | Answers |
| --- | --- | --- |
| 1 | What matters most to you for this money? | That its value does not go down (0). That its value stays fairly steady, with a little growth (1). Steady value and growth, about equally (2). Growth, even with large ups and downs in some years (3). The most growth, however large the ups and downs (4) |
| 2 | Over one year, how far could the value of your investments fall before you would want to change them? | I would want to change them after any fall (0). After a fall of about 5% (1). After a fall of about 10% (2). After a fall of about 20% (3). A fall in one year would not make me change them (4) |
| 3 | Think of a time when investments you held fell in value by a tenth or more. What did you do? | I sold all or most of them (0). I sold some of them (1). That has not happened to me (2). I kept them (3). I bought more (4) |
| 4 | For how long have you held shares, or funds that hold shares? | Never (0). For less than 3 years (1). For 3 to 10 years (3). For more than 10 years (4) |
| 5 | How much do you know about how shares and funds rise and fall in value? | Nothing (0). A little (1). A fair amount (3). A lot (4) |
| 6 | How do you feel when the value of your investments goes up and down? | Worried. I would rather it did not move (0). Uneasy, but I can live with small moves (1). Calm. Ups and downs are part of investing (3). Interested. A fall can be a time to buy (4) |
| 7 | Which would you regret more? | Losing some of the money I put in (0). Both about the same (2). Missing growth I could have had (4) |

The capacity questions, each answer with its ceiling.

| # | Question | Answers |
| --- | --- | --- |
| 8 | When do you expect to start spending most of this money? | Within 3 years (Defensive). In 3 to 5 years (Conservative). In 5 to 10 years (Balanced). In 10 years or more (none) |
| 9 | Will you need to take money out of these investments regularly to live on? | Yes, for a large part of what I spend (Conservative). Yes, for a small part of what I spend (Balanced). No (none) |
| 10 | If these investments lost a third of their value and took years to come back, what would that mean for you? | I could not pay for things I need (Defensive). I would have to cut back, or put off plans that matter to me (Balanced). It would not change how I live (none) |

The answers have the numbers 1, 2, 3 and so on in the order written here.

### 4.4 What a set of answers gives

A set of answers is one answer to each question of one version. Each rule here is a pure function of the version and the answers: no clock, no store, no Customer.

| ID | Rule |
| --- | --- |
| R15 | **Score.** The sum of the scores of the answers to the tolerance questions. Capacity answers add nothing. |
| R16 | **Profile of the score.** The profile with the highest `scoreFrom` that is not above the score. There is always one, since the first `scoreFrom` is 0 and no score is below 0. |
| R17 | **Ceiling.** Among the answers to the capacity questions that have a ceiling, the profile that is lowest in the list. With none, there is no ceiling. `ceilingFrom` lists the numbers of the questions whose answer has that profile as its ceiling, in rising order. |
| R18 | **Worked-out profile.** The profile of the score, or the ceiling when the ceiling is lower in the list. It is never higher than the profile of the score: a capacity answer can lower a profile and cannot raise one. |
| R19 | **Preview.** `POST /tenants/{tenantId}/risk-questionnaire/preview` with `{ version, answers }` → 200 `{ version, score, scoreProfile, ceiling, ceilingFrom, workedOutProfile }`, worked out by the code that an assessment uses, not by a second one. `version` must be a version of the Tenant, the current one or an earlier one, else 400 `errors.Version`, `Version must be a version of the firm's risk questionnaire.` An earlier version is previewed for an assessment of it that is recorded again (R21); the preview knows no stated day and checks none. `answers` has the shape and the checks of R21. It names no Customer, stores nothing, and its request log holds none of the answers (R35). |

### 4.5 The assessment

| ID | Rule |
| --- | --- |
| R20 | **Risk profile assessment.** The record of what a Customer answered on one day to one version of the firm's questionnaire, and of the profile a person of the firm set from it. A Customer has none, one or many. It is created whole by one request (R21) and never changed after: not its answers, its day, its profile, its reason or its note. A change is a new assessment. It is never deleted; a wrong one is withdrawn (R26). An assessment that is not withdrawn is **in force**. It is never called a "risk assessment", which is a word of the anti-money laundering law. An assessment does not expire: its age may raise an advice review reason, `RiskProfileAge`, after the months the Tenant set, and it stays in force and the risk profile of the Customer ([advice-review.md](advice-review.md) R14; accepted and landed 2026-12-24). |
| R21 | **Record.** `POST /users/customers/{customerId}/risk-profile/assessments` → 201 `{ "id" }`. The body: `questionnaireVersion`, `statedOn`, `answers`, `profile`, `reason`, `note`. `questionnaireVersion` is required. It is the current version of the Tenant, or an earlier version for answers of its time: `statedOn` is on or before the day on which the version after it was written. That day is the day in New Zealand at the moment of the write, by the Domain rule New Zealand time (fif-report R13), as the day of a disclosure version is (advice-disclosure R29): the stated day is a day that a person there typed. The day of the write itself is taken, since the platform knows the day of the answers and not the time. Else 400 `errors.QuestionnaireVersion`, `QuestionnaireVersion must be the current version of the firm's risk questionnaire, or an earlier version for answers given on or before the day the version after it was written.` The current version takes any stated day (R22). So an assessment of an earlier version that was recorded wrongly is withdrawn and recorded again on its version (R26), and answers that were given after the firm changed its questions are not entered on the old ones (point 13). `answers` is a list of `{ question, answer }`, the numbers of R14: exactly one entry for each question of the version, tolerance and capacity, each naming an answer of that question; else 400 `errors.Answers`, `Answers must give one answer of the version to each of its questions.` A body with `tenantId`, `customerId`, `score` or any field this spec does not name → 400. The route takes no `Idempotency-Key`: a second equal request records a second assessment, which a person withdraws. |
| R22 | **Stated day.** `statedOn`: the day the Customer gave the answers, as the person who records it types it. A day as `yyyy-MM-dd`, from 1900-01-01 to the day after the current UTC day, required, else 400 `errors.StatedOn`, `StatedOn is required and must be a date from 1900-01-01 to the day after the current UTC day.` It may be before the day the version was written: a firm may have asked the same questions on paper. |
| R23 | **The profile set, and the reason.** `profile` is `null` or the name of a profile of the version, matched after trimming and without regard to case; else 400 `errors.Profile`, `Profile must be a risk profile of the questionnaire version.` With `null` the profile set is the worked-out profile (R18). A person may name any profile of the list, lower or higher than the worked-out one, a profile above the ceiling and a profile with no `scoreFrom` among them. When the profile named is not the worked-out profile, `reason` is required: why the person set another, in words; trimmed, 1 to 1,000 characters. When it is the worked-out profile, or `null`, `reason` must be `null` or left out. Else 400 `errors.Reason`, `Reason is required when Profile is not the profile the answers give, and is not taken otherwise.` Nothing is refused because of the direction or the size of a departure (roadmap P1, P5): the reads mark it (R28). |
| R24 | **Note.** `note`: what else was said when the answers were given, in words, for example who answered for a company or a trust, or that a question was explained. `null`, or trimmed, 1 to 1,000 characters, else 400 `errors.Note`; an empty string is stored as `null`. It is part of the record and the Customer reads it (R31). This spec adds no internal note. |
| R25 | **What an assessment keeps.** The version; the answer chosen for each question; the stated day; the score, the profile of the score, the ceiling and the worked-out profile, as they were worked out when it was recorded; the profile set; the reason and the note; who recorded it and when. The texts of the questions and the answers and the names of the profiles are those of its version, which never changes (R6). Nothing of it is changed by a later version, a later assessment, a reassignment of the Customer or a rename of a person. |
| R26 | **Withdraw.** `POST /users/customers/{customerId}/risk-profile/assessments/{assessmentId}/withdraw` with `{ "note" }` (trimmed, 1 to 1,000 characters, required, else 400 `errors.Note`) → 204. The assessment is **withdrawn**: it keeps everything of R25 and gains who withdrew it, when and the note. It is for an assessment that was recorded by mistake: for the wrong Customer, with a wrong answer, twice. An assessment that is withdrawn already → 400 `errors.Status`, `The assessment is withdrawn already.` A withdrawal is not taken back; the person records the assessment again, on the version that it answered, also when the firm has written a new version since (R21). Anyone who may record for the Customer may withdraw, the person who recorded it or another. An assessment that a given advice record rests on is withdrawn as any other: nothing in that record changes, and its staff read then says that the assessment is withdrawn (advice-records R29; accepted and landed 2026-12-23). The withdrawal of an assessment that a record in force rests on raises an advice review reason, `AssessmentWithdrawn`, at the next check ([advice-review.md](advice-review.md) R15; accepted and landed 2026-12-24). |
| R27 | **The current assessment.** Of the assessments of a Customer that are in force, the one with the latest stated day; among those of one day, the one recorded last. A Customer with none in force has no current assessment. **The risk profile of a Customer** is the profile set in the current assessment. Nothing stores which one is current: it is worked out at each read. |
| R28 | **Three marks.** Each is worked out at the read, from the assessment and its version, and for `profileOnList` from the current version of the Tenant. `departure`: `None` when the profile set is the worked-out profile, `Lower` when it is lower in the list, `Higher` when it is higher. `aboveCeiling`: `true` when the assessment has a ceiling and the profile set is higher in the list than it. `profileOnList`: `true` when the current version of the Tenant has a profile of the same name, without regard to case. A mark says what the record holds. None of them refuses anything, and none says that a profile is right or wrong (R37). |

### 4.6 The reads of the assessments

| ID | Rule |
| --- | --- |
| R29 | **The staff read.** `GET /users/customers/{customerId}/risk-profile` → 200 `{ current, assessments, currentQuestionnaireVersion }`. `current` is the current assessment (R27) as the item of R30, or `null`. `assessments` has one line for every assessment of the Customer, withdrawn ones too, sorted by stated day, latest first, then by the time recorded, latest first: `{ id, statedOn, questionnaireVersion, profile, departure, recordedAt, withdrawn, current }`, where `withdrawn` and `current` are `true` or `false`. It is not paged. `currentQuestionnaireVersion` is the number of the current version of the Tenant. A Customer with no assessment gets `null`, an empty list and the number: it is not a 404, which means that the caller cannot see the Customer (R2). |
| R30 | **One assessment.** `GET /users/customers/{customerId}/risk-profile/assessments/{assessmentId}` → 200 with the item of §8.1: `id`; `statedOn`; `questionnaireVersion` and `questionnaireName`; `answers`, one entry for each question in the order of the version, `{ question, kind, text, answer, answerText, score, ceiling }`, where `score` is `null` for a capacity question and `ceiling` is `null` for a tolerance question and for a capacity answer with none; `score`, `scoreProfile`, `ceiling`, `ceilingFrom`, `workedOutProfile`; `profile` and `profileDescription`, the description of that profile in the version; `reason`; `note`; `departure`, `aboveCeiling`, `profileOnList`; `current`; `recordedBy` (`{ id, name }`) and `recordedAt`; `withdrawn`, which is `null` or `{ by: { id, name }, at, note }`. A withdrawn assessment is read as any other. |
| R31 | **The Customer's own reads.** `GET /users/me/risk-profile` → 200 `{ current, assessments }` for a caller who is a Customer, and `GET /users/me/risk-profile/assessments/{assessmentId}` → 200 with one assessment. They are the staff reads with three things left out: `recordedBy`; every withdrawn assessment, which is in no list and answers 404 by its id; and `currentQuestionnaireVersion`. Everything else is there, the answers, the score of each answer, the profile, the reason and the note: it is what the Customer said and what the firm made of it, and the Customer checks both (roadmap P4, Q11). A Customer reads no questionnaire: the answers that were not chosen are in no read a Customer can call. A Customer with no assessment in force gets `null` and an empty list. A caller of any other role → 404 on both, as on `GET /users/me/fact-find` (fact-finds R27). |
| R32 | **No list, and nothing on the Customer.** No route lists the assessments of a firm. The Customer item and the Customer list gain no field and no filter in this slice. The fact find reads do not change: `missing` does not name the risk profile (fact-finds R19). |

### 4.7 What stays, and what never leaves

| ID | Rule |
| --- | --- |
| R33 | **Not due diligence.** A risk profile is a record of advice (roadmap P3). No read of this spec returns a risk rating, a level of due diligence, a restriction, a hit, an alert or a review reason. No read of those specs returns anything of a questionnaire or an assessment, and the due diligence file, the reliance file and the Due Diligence Register print nothing of it. No monitoring rule reads an assessment. The list of risk ratings and the list of risk profiles are two lists of a Tenant with nothing in common: a name that is on both means nothing. |
| R34 | **Nowhere else.** The content of an assessment is returned by the four reads of R29 to R31 and by nothing else: no list, no report, no export, no file, no other item. One thing names an assessment since: a given advice record keeps the id of the assessment it rests on, with the stated day and the name and the description of the profile set, and its reads return those four and nothing of the answers (advice-records R27, R37; accepted and landed 2026-12-23). Nothing is copied from a fact find to an assessment or back. The investment experience of a fact find and an answer about experience may say things that are alike; the platform compares neither. |
| R35 | **Not in a log.** No log line, validation message or problem detail carries an answer chosen, a score, a profile, a reason or a note of an assessment or of a preview. A validation message names the field and the rule, never the value that was sent. The request log names the command, the caller and the Customer. A test proves it for a record that succeeds, for one that fails, for a withdrawal and for a preview. The write of a questionnaire is a setting of a firm and holds nothing about a person; it is logged as the other settings of a Tenant are. |
| R36 | **No event, no job.** No write of this spec raises a domain event or an outbox event, and no job runs for a questionnaire or an assessment. |
| R37 | **No claim.** No field, name or message of this spec says that a questionnaire is valid, that a score is right, that a profile suits a Customer or that anything is suitable. The platform recommends no profile: `workedOutProfile` is what the firm's own table gives for the answers. `starting` says that a version is the platform's example. The marks of R28 say what a person did (roadmap P1, P6). |

Policies: none added.

---

## 5. Domain

| Type | Kind | Notes |
| --- | --- | --- |
| `RiskQuestionnaireVersion` | aggregate (new), never changed once created | Tenant, `Number`, `Name`, its profiles and its questions. `Starting(tenant)` is version 1 (R7). `Write(tenant, number, content)` holds R8 to R10. `Outcome(answers)` is R15 to R18 |
| `RiskQuestionnaireContent` | value (new) | What a write carries: the name, the profiles and the questions. `Refusals()` holds the shape of R8 to R10 with every message. `RiskQuestionnaireContent.Starting` is §4.3 |
| `RiskQuestionnaireProfile` | entity (new), child of a version | `Position`, `Name`, `Description`, `ScoreFrom` (`int?`) |
| `RiskQuestionnaireQuestion` | entity (new), child of a version | `Number`, `Kind`, `Text`, its answers |
| `RiskQuestionnaireAnswer` | entity (new), child of a question | `Number`, `Text`, `Score` (`int?`), the profile that is its ceiling, or none |
| `RiskOutcome` | value object (new) | `Score`, `ScoreProfile`, `Ceiling`, `CeilingFrom`, `WorkedOutProfile`: what `Outcome(answers)` returns |
| `RiskProfileAssessment` | aggregate (new), none, one or many per Customer | Tenant, Customer, the version, the chosen answers, `StatedOn`, the outcome as it was worked out, the profile set, `Reason`, `Note`, who recorded it and when, the withdrawal, `RowVersion`. `Record(version, answers, statedOn, profile, reason, note, by, at)` holds R21 to R25. `Withdraw(by, at, note)` holds R26. `Departure()` and `AboveCeiling()` are R28 |
| `RiskQuestionKind` | enum (new) | `Tolerance`, `Capacity` |
| `RiskProfileDeparture` | enum (new) | `None`, `Lower`, `Higher` |
| `Tenant`, `User`, `FactFind`, `DueDiligenceRecord`, `RiskRating` | — | Unchanged |

Invariants:

- A version belongs to one Tenant and has a number that is used once in that Tenant. The numbers of a Tenant have no gap.
- A version has 2 to 10 profiles with names used once, and 1 to 40 questions, at least one of them a tolerance question. A question has 2 to 6 answers.
- A tolerance answer has a score and no ceiling. A capacity answer has no score, and its ceiling is a profile of its own version or none.
- Among the profiles of a version that have a `ScoreFrom`, the first has 0 and the values rise with the position.
- A version that exists is never changed.
- An assessment and its Customer are of one Tenant, and the `User` it names has the role Customer. Its version is a version of that Tenant.
- An assessment has exactly one answer for each question of its version, and each is an answer of that question.
- The score, the profile of the score, the ceiling and the worked-out profile of an assessment are what `Outcome` gives for its answers. Each profile it names is a profile of its version.
- An assessment has a reason exactly when its profile is not its worked-out profile.
- An assessment is withdrawn at most once, and a withdrawal has a person, a time and a note.
- `Outcome`, `Departure()` and `AboveCeiling()` depend on the version and the assessment and on nothing else: no clock, no store.

Domain events:

- None.

Update [domain-model.md](../domain-model.md) in the same change.

---

## 6. Database

| Table | Change | Index / FK |
| --- | --- | --- |
| `RiskQuestionnaireVersions` | add. `Id`, `TenantId`, `Number int`, `Name nvarchar(100)`. Audit. No PublicId: a version is reached through its Tenant and its number | Unique `(TenantId, Number)`. Unique `(TenantId, Id)`. FK `TenantId` → `Tenants`. CHECK `Number >= 1` |
| `RiskQuestionnaireProfiles` | add. `Id`, `TenantId`, `VersionId`, `Position int`, `Name nvarchar(50)`, `Description nvarchar(500) NULL`, `ScoreFrom int NULL` | Unique `(VersionId, Position)`. Unique `(VersionId, Name)`. Unique `(TenantId, Id)`. FK `(TenantId, VersionId)` → `RiskQuestionnaireVersions`. CHECK `Position` 0 to 9; CHECK `ScoreFrom` null or 0 to 4000 |
| `RiskQuestionnaireQuestions` | add. `Id`, `TenantId`, `VersionId`, `Number int`, `Kind int`, `Text nvarchar(300)` | Unique `(VersionId, Number)`. Unique `(TenantId, Id)`. FK `(TenantId, VersionId)` → `RiskQuestionnaireVersions`. CHECK `Number` 1 to 40; CHECK `Kind` in 0 to 1 |
| `RiskQuestionnaireAnswers` | add. `Id`, `TenantId`, `QuestionId`, `Number int`, `Text nvarchar(200)`, `Score int NULL`, `CeilingProfileId NULL` | Unique `(QuestionId, Number)`. Unique `(TenantId, Id)`. FK `(TenantId, QuestionId)` → `RiskQuestionnaireQuestions`; `(TenantId, CeilingProfileId)` → `RiskQuestionnaireProfiles`. CHECK `Number` 1 to 6; CHECK `Score` null or 0 to 100; CHECK not both `Score` and `CeilingProfileId` |
| `RiskProfileAssessments` | add. `Id`, `PublicId`, `TenantId`, `CustomerId`, `VersionId`, `StatedOn date`, `Score int`, `ScoreProfileId`, `CeilingProfileId NULL`, `WorkedOutProfileId`, `ProfileId`, `Reason nvarchar(1000) NULL`, `Note nvarchar(1000) NULL`, `RecordedByUserId`, `RecordedAt`, `WithdrawnByUserId NULL`, `WithdrawnAt NULL`, `WithdrawalNote nvarchar(1000) NULL`. RowVersion + audit | `PublicId` unique. Unique `(TenantId, Id)`. Index `(CustomerId, StatedOn)`. FK `(TenantId, CustomerId)`, `(TenantId, RecordedByUserId)` and `(TenantId, WithdrawnByUserId)` → `Users (TenantId, Id)`; `(TenantId, VersionId)` → `RiskQuestionnaireVersions`; each of the four profile columns with `TenantId` → `RiskQuestionnaireProfiles`. CHECK the three withdrawal columns all set or all null; CHECK `Reason` set exactly when `ProfileId <> WorkedOutProfileId`; CHECK `Score >= 0` |
| `RiskProfileAssessmentAnswers` | add. `AssessmentId`, `QuestionId`, `AnswerId`, `TenantId` | PK `(AssessmentId, QuestionId)`. FK `(TenantId, AssessmentId)` → `RiskProfileAssessments`; `(TenantId, QuestionId)` → `RiskQuestionnaireQuestions`; `(TenantId, AnswerId)` → `RiskQuestionnaireAnswers` |

Every FK is RESTRICT. No back-fill: a Tenant without a row has the starting questionnaire (R7), and a Customer without a row has no assessment. The script gives each FK column that no key leads with an index.

An assessment names its profiles by the rows of its version, and reads their names from them. The rows of a version are never updated, so a name stays as it was (R13). The token of an assessment is on no route: `Withdraw` uses it so that two withdrawals at once store one.

These are held by the domain, since the rows are in other tables: a tolerance answer has a score and a capacity answer has none; the ceiling of an answer is a profile of the answer's own version; an assessment answers every question of its version once, with an answer of that question; and the four profiles of an assessment are profiles of its version.

Script: `database/schema/0095_risk_profiles.sql`.

Update [database-design.md](../database-design.md) in the same change. Do not add EF migrations.

---

## 7. Application use cases

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Query | `GetRiskQuestionnaire` (new) | the item of R14, of the current version or of a number | R1, R7, R14 |
| Command | `WriteRiskQuestionnaire` (new) | none | R1, R7 to R10, R12 |
| Query | `PreviewRiskOutcome` (new) | the item of R19 | R1, R15 to R19 |
| Command | `RecordRiskProfileAssessment` (new) | the PublicId | R2 to R4, R7, R21 to R25 |
| Command | `WithdrawRiskProfileAssessment` (new) | none | R2, R26 |
| Query | `GetCustomerRiskProfile` (new) | the item of R29 | R2, R27 to R29 |
| Query | `GetCustomerRiskProfileAssessment` (new) | the item of R30 | R2, R28, R30 |
| Query | `GetMyRiskProfile`, `GetMyRiskProfileAssessment` (new) | the items of R31 | R2, R31 |

The feature folder is `src/Application/RiskProfiles/`, for the questionnaire too, so that the feature has one partition. The Customer routes load the Customer with the scope of the Customer routes: the same load, and the same 404, as the fact find and the due diligence record.

Where each rule lives:

| Rule | Where |
| --- | --- |
| The shape of a version (R8 to R10) | `RiskQuestionnaireContent.Refusals()` in Domain; the validator reports what it returns, so a rule and its message are written once |
| The starting questionnaire (R7, §4.3) | `RiskQuestionnaireContent.Starting` in Domain. One reader gives the current version of a Tenant, from the rows or from the constant; one writer stores version 1 when a command needs the row |
| What answers give (R15 to R18) | `RiskQuestionnaireVersion.Outcome` in Domain. The preview and `RiskProfileAssessment.Record` both call it |
| The stated day (R22) | The validator, with the clock |
| The profile set and the reason (R23) | `RiskProfileAssessment.Record` |
| The current assessment and the marks (R27, R28) | One reader in Application for R27; `Departure()` and `AboveCeiling()` in Domain |
| Who may, and the 404s (R1, R2) | The commands and the queries |
| Nothing of a value in the request log (R35) | `RecordRiskProfileAssessment`, `WithdrawRiskProfileAssessment` and `PreviewRiskOutcome` are classes, not records, and each `ToString()` names the request and, where there is one, the Customer, and none of its other properties |

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| GET | `/tenants/{tenantId}/risk-questionnaire` | `tenants.manage` or `advice.read` | 200 item (R14) | 401 / 403 / 404 |
| GET | `/tenants/{tenantId}/risk-questionnaire/versions/{number}` | the same two | 200 item (R14) | 401 / 403 / 404 |
| PUT | `/tenants/{tenantId}/risk-questionnaire` | `tenants.manage` | 204 (R12) | 400 / 401 / 403 / 404 / 409 |
| POST | `/tenants/{tenantId}/risk-questionnaire/preview` | `tenants.manage` or `advice.manage` | 200 item (R19) | 400 / 401 / 403 / 404 |
| GET | `/users/customers/{customerId}/risk-profile` | `advice.read` | 200 item (R29) | 401 / 403 / 404 |
| POST | `/users/customers/{customerId}/risk-profile/assessments` | `advice.manage` | 201 `{ id }` (R21) | 400 / 401 / 403 / 404 |
| GET | `/users/customers/{customerId}/risk-profile/assessments/{assessmentId}` | `advice.read` | 200 item (R30) | 401 / 403 / 404 |
| POST | `/users/customers/{customerId}/risk-profile/assessments/{assessmentId}/withdraw` | `advice.manage` | 204 (R26) | 400 / 401 / 403 / 404 |
| GET | `/users/me/risk-profile`, `/users/me/risk-profile/assessments/{assessmentId}` | `users.me` | 200 item (R31) | 401 / 403 / 404 |

The two permissions are those of [advice-records.md](advice-records.md) R2 (accepted and landed 2026-12-23).

The last row is two routes, so the slice has ten, all under two prefixes that exist. The Adviser Portal BFF proxies `/users` and `/tenants` already, and the Customer Portal BFF proxies `/users` (bff-adviser-portal §8.3; bff-customer-portal R20). No allow-list changes, and no portal calls the routes in this slice.

### 8.1 Bodies

The write of a questionnaire, `PUT /tenants/{tenantId}/risk-questionnaire`, cut short:

```json
{
  "name": "Risk questionnaire 2027",
  "profiles": [
    { "name": "Defensive", "description": "Wants the value of the money to stay steady, and accepts low growth for that.", "scoreFrom": 0 },
    { "name": "Balanced", "description": "Accepts some falls in value for moderate growth over time.", "scoreFrom": 3 },
    { "name": "Growth", "description": null, "scoreFrom": 6 },
    { "name": "Aggressive", "description": null, "scoreFrom": null }
  ],
  "questions": [
    {
      "kind": "Tolerance",
      "text": "What matters most to you for this money?",
      "answers": [
        { "text": "That its value does not go down", "score": 0 },
        { "text": "Steady value and growth, about equally", "score": 3 },
        { "text": "The most growth, however large the ups and downs", "score": 6 }
      ]
    },
    {
      "kind": "Capacity",
      "text": "When do you expect to start spending most of this money?",
      "answers": [
        { "text": "Within 5 years", "ceiling": "Defensive" },
        { "text": "Later", "ceiling": null }
      ]
    }
  ],
  "replaces": 1
}
```

Here Aggressive has no `scoreFrom`: no sum gives it, and a person may set it with a reason.

The item of a questionnaire, `GET /tenants/{tenantId}/risk-questionnaire`, for a Tenant with the starting one, cut short:

```json
{
  "version": 1,
  "starting": true,
  "name": "Starting example",
  "createdAt": null,
  "profiles": [
    { "name": "Defensive", "description": "Wants the value of the money to stay steady, and accepts low growth for that.", "scoreFrom": 0 },
    { "name": "Conservative", "description": "Accepts small falls in value for a little more growth.", "scoreFrom": 6 }
  ],
  "questions": [
    {
      "number": 1,
      "kind": "Tolerance",
      "text": "What matters most to you for this money?",
      "answers": [
        { "number": 1, "text": "That its value does not go down", "score": 0, "ceiling": null },
        { "number": 2, "text": "That its value stays fairly steady, with a little growth", "score": 1, "ceiling": null }
      ]
    },
    {
      "number": 8,
      "kind": "Capacity",
      "text": "When do you expect to start spending most of this money?",
      "answers": [
        { "number": 1, "text": "Within 3 years", "score": null, "ceiling": "Defensive" },
        { "number": 4, "text": "In 10 years or more", "score": null, "ceiling": null }
      ]
    }
  ],
  "lowestScore": 0,
  "highestScore": 28
}
```

The preview and its answer are in §1.1. So is the body that records an assessment.

The item of an assessment, `GET /users/customers/{customerId}/risk-profile/assessments/{assessmentId}`, for Kiri Walker when Adviser B set Balanced, cut short:

```json
{
  "id": "8a41c7d2-0b5e-4f63-9c1a-2e7d5b90f3c4",
  "statedOn": "2026-12-23",
  "questionnaireVersion": 1,
  "questionnaireName": "Starting example",
  "answers": [
    { "question": 1, "kind": "Tolerance", "text": "What matters most to you for this money?", "answer": 4, "answerText": "Growth, even with large ups and downs in some years", "score": 3, "ceiling": null },
    { "question": 8, "kind": "Capacity", "text": "When do you expect to start spending most of this money?", "answer": 2, "answerText": "In 3 to 5 years", "score": null, "ceiling": "Conservative" }
  ],
  "score": 21,
  "scoreProfile": "Growth",
  "ceiling": "Conservative",
  "ceilingFrom": [8],
  "workedOutProfile": "Conservative",
  "profile": "Balanced",
  "profileDescription": "Accepts some falls in value for moderate growth over time.",
  "reason": "Kiri will spend this money over twenty years or more, and about a fifth of it in the first five. We agreed that the part for the first five years is held apart.",
  "note": null,
  "departure": "Higher",
  "aboveCeiling": true,
  "profileOnList": true,
  "current": true,
  "recordedBy": { "id": "<user publicId>", "name": "Blair Adviser" },
  "recordedAt": "2026-12-23T03:40:00Z",
  "withdrawn": null
}
```

The staff read of a Customer, `GET /users/customers/{customerId}/risk-profile`:

```json
{
  "current": { /* the item above */ },
  "assessments": [
    { "id": "8a41c7d2-0b5e-4f63-9c1a-2e7d5b90f3c4", "statedOn": "2026-12-23", "questionnaireVersion": 1, "profile": "Balanced", "departure": "Higher", "recordedAt": "2026-12-23T03:40:00Z", "withdrawn": false, "current": true },
    { "id": "1f0b6e93-7c2a-4d18-a5e4-6b3c9d07e2a1", "statedOn": "2026-12-23", "questionnaireVersion": 1, "profile": "Conservative", "departure": "None", "recordedAt": "2026-12-23T03:31:00Z", "withdrawn": true, "current": false }
  ],
  "currentQuestionnaireVersion": 1
}
```

The Customer's own reads are the same items without `recordedBy`, without `currentQuestionnaireVersion` and without the withdrawn line.

### 8.2 Errors

All refusals are ordinary validation (400 with `errors`), except the stale `replaces`. No `code` or `target` of [api-design.md](../api-design.md) §4.1 is added.

| Case | Answer |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| A Customer on a `/tenants/…/risk-questionnaire` route; a TenantAdmin, an Adviser or a ComplianceOfficer on the `PUT`; a ComplianceOfficer on the preview | 403 |
| A SystemAdmin or a Customer on a `/users/customers/…/risk-profile` route; a ComplianceOfficer on record or withdraw | 403 |
| A caller of a disabled Tenant | 403 |
| The id of another Tenant by a caller who is not a SystemAdmin; an unknown `{tenantId}`; a `{number}` that is not a version | 404, not 403 |
| A Customer of another Tenant; a Customer not assigned to the calling Adviser; an id that is not a Customer; an unknown id; an `{assessmentId}` that is not of that Customer | 404, not 403 |
| `GET /users/me/risk-profile…` by a caller who is not a Customer; a withdrawn or unknown `{assessmentId}` on the Customer's own read | 404 |
| A `name` that is missing or longer than 100 characters | 400 `errors.Name` |
| Fewer than 2 profiles or an 11th; a name that is missing, too long or used twice; a description longer than 500 characters; no `scoreFrom` on any profile; a first `scoreFrom` that is not 0; values that do not rise; a value below 0 or above 4,000 | 400 `errors.Profiles` |
| No question or a 41st; no tolerance question; an unknown `kind`; a text that is missing or too long; fewer than 2 answers or a 7th; a tolerance answer with no score, a score outside 0 to 100 or a ceiling; a capacity answer with a score, or with a ceiling that is no profile of the document | 400 `errors.Questions` |
| `replaces` not in the body | 400 `errors.Replaces` |
| `replaces` that is not the number of the current version | 409 `stale_row_version` |
| A preview whose `version` is missing or no version of the Tenant | 400 `errors.Version` |
| `questionnaireVersion` that is missing, that is no version of the Tenant, or that is an earlier version with a `statedOn` after the day the version after it was written | 400 `errors.QuestionnaireVersion` |
| `answers` that leave a question out, name one twice, or name a question or an answer the version does not have | 400 `errors.Answers` |
| `statedOn` that is missing, no day, before 1900-01-01 or after the day after the current UTC day | 400 `errors.StatedOn` |
| `profile` that is no profile of the version | 400 `errors.Profile` |
| A departure with no reason; a reason with no departure; a reason longer than 1,000 characters | 400 `errors.Reason` |
| A note longer than 1,000 characters; a withdrawal with no note | 400 `errors.Note` |
| A withdrawal of an assessment that is withdrawn already | 400 `errors.Status` |
| `tenantId`, `customerId`, `version` on the write of a questionnaire, `score` on a record, or any field this spec does not name | 400 |

No message repeats a value that was sent (R35). A departure, a profile above the ceiling and an assessment on the starting questionnaire are not errors.

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these rules.

---

## 9. UI

None in this slice. The pages are four portal specs of AD6, all accepted and landed 2026-12-23: [adviser-portal-advice.md](../adviser-portal/adviser-portal-advice.md) (the tab Advice with the fact find and the risk profile), [adviser-portal-advice-records.md](../adviser-portal/adviser-portal-advice-records.md) (the advice records and the advice of an assignment), [customer-portal-advice.md](../customer-portal/customer-portal-advice.md) (what the Customer reads) and [back-office-advice.md](../backoffice/back-office-advice.md) (the risk questionnaire and the advice settings of a Tenant). A firm records and reads an assessment on the tab Advice, and the Customer reads their own on the page Advice of the Customer Portal. A SystemAdmin writes a questionnaire on the page Advice of a Tenant in the Back Office, with a try-out that the page works out itself and a test holds equal to R15 to R18.

### 9.1 Seeds and hosting

- No change to `webapi --seed-demo`, `TestSeed`, the Development smoke seed or the rich seed. No seeded Customer gets an assessment and no seeded Tenant gets a written questionnaire in this slice (point 20). Every seeded Tenant has the starting questionnaire, as every Tenant has (R7). The rich seed gives its Customers assessments with the pages (rich-demo-seed R39; accepted and landed 2026-12-23).
- The script of §6 runs with the schema applicator on the next start of `webapi` or `worker`. It creates six empty tables.
- No setting, no AppHost resource, no secret. The simulator does not change.
- The showcase holds no assessment after this slice. Nothing stops a person who is signed in there from recording the answers of a real person, as nothing stops them from typing real income into a fact find (fact-finds §9.1).

---

## 10. Tests

The tests are the executable form of §4; §12 says where each part is tested. The feature partition is `RiskProfiles`. The functional fixtures are `[Parallelizable]`. There is no test of the simulator or of a portal: neither changes.

---

## 11. Locked in this spec

No new ADR.

| Item | Lock |
| --- | --- |
| Risk profiles | An ordered list of 2 to 10 names with a description, from the least risk to the most, held by each version of the questionnaire |
| The questionnaire | One per Tenant, with versions that never change; every write is a new version and the current one at once |
| Its questions | Tolerance questions, whose answers have a score that is summed, and capacity questions, whose answers may set a ceiling |
| The starting questionnaire | §4.3, as version 1 of every Tenant, stored on first use |
| What answers give | The score, the profile of the score, the ceiling, and the worked-out profile, which is the lower of the two |
| The assessment | One request, never changed, kept for good; withdrawn with a note when it was wrong |
| The profile of a Customer | The profile set in the assessment in force with the latest stated day |
| A departure | Any profile of the list, with a reason; marked, never refused |
| Who | A SystemAdmin writes the questionnaire; the Customer permissions of today record and withdraw; those and `due-diligence.manage` read; the Customer reads their own |
| The due diligence record and the fact find | Records of their own beside it; nothing copied either way |
| Elsewhere | An assessment is returned by four routes and nothing else; in no log |
| Script | One: six tables |
| Permissions, problem codes, events, ports, jobs, pages, seeds | None |

### What was read for this spec

Read on 2026-12-22 from the local copies in `laws/`. The platform adds up and looks up; a person of the firm decides (roadmap P1).

| What this spec does | What was read |
| --- | --- |
| A record of risk tolerance at all (R20) | Code of Professional Conduct for Financial Advice Services, version 2, standard 3 and its commentary, read again: reasonable grounds in relation to "the client's circumstances that are relevant to the financial advice, such as their financial situation, needs, goals, and risk tolerance". FMA, guidance "Reasonable grounds for financial advice about financial products" (February 2023), the part "Consider your client's relevant circumstances", read again: "particular attention should be given to your client's risk tolerance when giving financial advice" |
| The word "assessment", and the day of one (R20, R22) | FMA, "Financial Advice Provider Monitoring Insights" (30 May 2024), the section "Suitability of advice", read again: "advisers did not conduct risk tolerance assessments, including when providing advice to vulnerable clients" |
| A reason when a person sets another profile, kept with the record (R23, R28) | The same section: advisers who "gave recommendations for products outside of a client's risk tolerance without rationale" |
| A profile that rests on more than tolerance (R10, R17) | The same guidance, its example four: a client with "a high-risk profile, given their overall appetite for risk, financial position, goals and investment timeframe" |
| The Customer reads the answers and the profile (R31) | The Code, standard 4 and its commentary, read again: the client understands the advice well enough to decide "whether the financial advice is based on valid assumptions about the client's circumstances" |
| Few readers, no log, nothing elsewhere (R2, R34, R35) | The Code, standard 5 and its commentary, read again: client information is used only to give the advice or for a directly related purpose, and "only authorised personnel of the financial advice provider have access" |
| The answers are kept as they were given (R25) | FMA, information sheet "Record keeping for financial advice providers" (May 2022), the part "When giving financial advice", read again: a record of "any information received from the person" and of "the basis on which the recommendations have been made" |
| Tolerance and capacity kept apart, with capacity as a ceiling (R10, R15 to R18) | CFA Institute, "Investment Risk Profiling: A Guide for Financial Advisors" (2020), read in full. It keeps three things apart: the need for risk, the ability to take risk (time horizon, need for liquidity, risk capacity) and the behavioural loss tolerance. "Risk-taking ability sets an upper volatility bound to a portfolio recommendation." Its Appendix A: "Time horizon and risk capacity questions should generally not be included in a risk-tolerance questionnaire", and subjective and objective elements "should not be averaged together" |
| A person may depart, and a low tolerance is not overridden by the platform (R23) | The same guide, the decision rules: "Low behavioral loss tolerance can never be ignored", while an adviser may after counselling move a client higher when need and ability are higher. The judgement is the adviser's |
| The bounds of a questionnaire, and no claim about one (R10, R37) | The same Appendix A: a tool should show evidence of validity and of reliability, a reliability of 0.70 or more, and "an appropriate range is between 7 and 30 items". Its list of poor questions: outside investing, about future behaviour, with 50/50 outcomes, with a hint of the right answer, with trade words, with two subjects in one. The platform checks none of this (R11) |
| The starting names of the profiles (R9, §4.3) | Financial Markets Conduct Regulations 2014, Schedule 7A, which the roadmap read: defensive, conservative, balanced, growth and aggressive are its names for a type of fund. Sorted, "Investor profiler", as saved on 2026-12-22, read again: its 7 questions, the score of each answer and its five ranges; its page also holds a time frame in years for each of the five types |
| A shape with scores and ranges (R9, R10) | The same page. It puts the time before the money is used, the debts and the savings into the one sum; this spec does not (point 6) |

Not read:

- The Financial Markets Conduct Act 2013, again. The roadmap read sections 431A to 431U; no section names a risk profile or a questionnaire, and no rule of this spec rests on one.
- The FMA information sheet "Customer vulnerability – our expectations for providers", which the record keeping sheet points to. It is not held. It matters for the steps an adviser takes with a vulnerable Customer, which is AD4.
- The Privacy Act 2020, again. Principles 1, 5 and 9 were read for the fact find, and they apply here as they do there (fact-finds §11).
- Any study of how well a questionnaire of this kind predicts what an investor does. The guide of the CFA Institute cites some; none was read.

Nothing read says how risk tolerance is asked or scored, which profiles a firm has, or that a questionnaire is needed at all. The guide of the CFA Institute says so of every market it looked at: regulators "have not historically prescribed validity, reliability, design, or interpretation guidelines related to risk-profiling tools". The shape of this spec is a choice.

### Points confirmed

Each point states the recommendation, written into the rules above, and the alternative. All twenty-two were confirmed as recommended on 2026-12-22, with the acceptance.

1. **The list of profiles is part of a version of the questionnaire** (R5, R6; the item says "two settings of a Tenant"). Recommended: one document, written in one request. The ranges and the ceilings of a questionnaire name profiles, so a list that is written by itself can leave the questionnaire naming a profile that is gone, and no assessment could be recorded until someone wrote the questionnaire again. In one document the two cannot disagree. AD3 and AD9 read the list from the current version. Alternative: `riskProfiles` on the tenant item, written with `PUT /tenants/{id}` as the risk ratings are, and a rule for a questionnaire that is out of step with it.
2. **Every write is a new version, in effect at once** (R6, R12; roadmap Q6 says "dated versions that never change once used, as a fee schedule has"). Recommended: a number and the time of writing. A fee schedule takes effect on a later day so that no day is charged at a rate written after it; an assessment names its version, so nothing of the kind can happen here. Alternative: a version with an `effectiveFrom` after today, which a firm would have to wait a day for; or a draft that a SystemAdmin publishes, which is one more state and lets a questionnaire be tried before it is used.
3. **A SystemAdmin writes it, on a sub-resource of the Tenant; the firm's people read it** (R1, R3; roadmap Q6). Recommended: as the roadmap. It is a sub-resource and not a member of the tenant item because it is large, and the tenant item is loaded by the shell of the portal on every start. Alternative: a TenantAdmin writes it, with a permission of its own, which Q6 names as a later choice.
4. **A starting questionnaire for every Tenant, invented, stored on first use** (R7, §4.3; the item's "Also decide"). Recommended: every setting of the plan has a starting value (roadmap P5), a demo needs one, and the texts are our own. It is named `Starting example` and the reads say `starting`. Alternative: no questionnaire until a SystemAdmin writes one, and no assessment until then; it avoids a firm using questions nobody tested, at the cost of a Tenant that cannot use the feature on its first day. Or the questions of Sorted, which are another publisher's text.
5. **A profile has a description** (R9; roadmap Q7 says "names"). Recommended: the Customer reads the profile, and "Growth" alone tells them little. It is the firm's words and optional. Alternative: names only, and AD6 writes fixed texts.
6. **Capacity questions that set a ceiling, apart from the sum** (R10, R15 to R18; the item's "Also decide"). Recommended: the roadmap asks for "separate facts that cap" the profile. Here they are questions of the firm's own, each answer with the highest profile it allows; they are never added up, and the lowest ceiling counts. The firm decides what it asks and what each answer caps. Alternative A: one sum for everything, as the public example does; a high tolerance can then hide a short time. Alternative B: fixed fields of the platform, a time horizon in years and a capacity for loss of three levels, with the firm's table of ceilings; other items could read them, but a fixed set reads as a rule and nothing read fixes one, and the time horizon is of a goal, which the fact find already holds as a target date.
7. **The range of a profile is its `scoreFrom`, and a profile may have none** (R9, R16). Recommended: one number per profile, in the order of the list, as the bands of a fee schedule have a `from`. A profile with none is set by a person only. Alternative: every profile must have a range.
8. **The platform checks the shape of a questionnaire and not its sense** (R11). Recommended. Alternative: refuse a `scoreFrom` above the highest sum, or answers whose scores do not rise; each is a guess at what the firm meant.
9. **A person may set any profile with a reason, and a profile above the ceiling is marked, not refused** (R23, R28; roadmap P1, P5). Recommended: a mark before a stop. The guide of the CFA Institute calls the ability an upper bound; the platform records that a person passed it and why. Alternative: refuse a profile above the ceiling, or a Tenant setting that does.
10. **An assessment is recorded whole and never changed; a preview comes first** (R19 to R21). Recommended: the person sees what the answers give before they decide, and the record has no working state. Alternative: an assessment in preparation that is saved a part at a time and then completed, as a due diligence submission is; it lets the answers come on two days, at the cost of a state, a row version and an action.
11. **An older assessment is kept, and a wrong one is withdrawn** (R20, R26; the item says "an older one is kept"). Recommended. A fact find is a working paper that is kept only when advice used it; an assessment is the outcome of one meeting, with a judgement of a person in it, and the regulator asks whether one was made before the advice. Alternative: one working assessment that a write replaces, kept by use as a fact find version is.
12. **The current assessment is the one with the latest stated day** (R27). Recommended: an assessment that is entered late, from paper, does not take the place of a later one. Alternative: the one recorded last.
13. **Answers go to the current version only** (R21). Recommended: one form, and no answer to questions the firm has dropped. An assessment made on paper with older questions is not entered. Alternative: any version may be named, so that old paper can be entered as it was. Since 2026-12-24 answers go to the version of their day: the current one, or an earlier one for a stated day up to the day the next was written ("Found while building").
14. **One risk profile per Customer** (§2; roadmap Q3). Recommended: as the roadmap, whose AD4 compares the Customer's profile with each recommended portfolio; an Adviser who recommends otherwise for the money of one goal writes that in the advice record. The guide of the CFA Institute works a profile out per goal. Alternative: an assessment may name a goal of the fact find, and a Customer has a profile per goal.
15. **The same for a company or a trust** (R4; roadmap Q16, which leaves it to this spec). Recommended: any Customer may have assessments, the questions are asked of the people who decide, and the note says who answered. An assessment does not read the kind of holder, which is on the due diligence record (roadmap P3). Alternative: an assessment only for a Customer whose record says `Individual`.
16. **No new permission** (R1, R2; roadmap Q4). Recommended: as the fact find, with `due-diligence.manage` for the reads of the ComplianceOfficer. The cost named in the fact find's point 14 grows: compliance-role R10 gains four reads. Alternative: `advice.manage` and `advice.read` now, for both specs.
17. **The Customer reads everything of their assessments but who recorded them** (R31; roadmap P4, Q11). Recommended: the answers, the score of each answer, the profile, the reason and the note. Withdrawn assessments and the questionnaire itself are not shown. Alternative: the sum without the score of each answer, which keeps the firm's table to the firm; or withdrawn assessments too, marked.
18. **Nothing on the tenant item, nothing on the Customer item, no list of the firm** (R13, R32). Recommended: no page reads them yet; AD3 or AD6 adds the field that a page needs. Alternative: `riskProfiles` on the tenant item now, for the portfolio form of AD3, and `riskProfile` on the Customer item.
19. **A profile does not expire here** (§2; the item's "Also decide"). Recommended: this slice keeps the day; AD10 says how old is too old and raises the reason.
20. **No seed gets an assessment** (§9.1; roadmap P10). Recommended: as the fact find's point 19; the rich seed gets them with the pages (AD6) or with AD4. Alternative: the rich seed gives some Customers an assessment now.
21. **The words and the routes** (§8; roadmap Q15). Recommended: "risk profile" for the name on the list and for what a Customer has; "risk questionnaire"; "risk profile assessment" for the record, never "risk assessment"; "ceiling"; "worked-out profile". `/tenants/{tenantId}/risk-questionnaire` and `/users/customers/{customerId}/risk-profile`. Alternative: a namespace `/advice/…`.
22. **`replaces`, answered with 409 `stale_row_version`** (R12). Recommended: the number of the version is the token, and the code that exists says what happened. Alternative: a parent row with a row version of its own.

Four glossary terms are new, in [glossary.md](../glossary.md): **Risk profile**, **Risk questionnaire**, **Risk profile assessment** and **Ceiling (of a risk profile assessment)**.

### Found while writing

- **The roadmap's example adds up another table.** Its §5.1 has 15 + 0 + 40 + 15 + 5 + 7 + 4 = 86, which are the scores of the public example. With the starting questionnaire of this spec the same person has 19, and the profile is Growth in both.
- **The regulator's own example treats a profile as more than appetite.** Example four of the guidance on reasonable grounds names the appetite for risk, the financial position, the goals and the timeframe together. It supports the ceiling.
- **Version 1 is code until it is used.** A Tenant that never recorded an assessment and never wrote a version reads the starting questionnaire from the constant. If a later release changes the constant, such a Tenant reads the new text as its version 1; a Tenant that has the row keeps the old one. No assessment is touched either way.
- **A SystemAdmin has no Tenant.** The time a version was written is kept; the person is in the audit columns and on no read.
- **`due-diligence.manage` opens more reads that are not due diligence.** compliance-role R10 named one, the fact find. This spec adds four (point 16).
- **Three pairs are alike and are kept apart.** The investment experience of a fact find and questions 4 and 5; the target date of a goal and question 8; `savingsPerYear` and question 9. The platform compares none of them (R34). An Adviser who sees that they disagree corrects one.
- **The fact find says `missing` for three circumstances and not for the fourth.** The Code names risk tolerance beside them. It stays so: the fourth is this record, and a page shows both (AD6).
- **A day typed as "today" in New Zealand is tomorrow in UTC for half the day.** The stated day takes the day after the current UTC day, as the fact find does.
- **The guide of the CFA Institute asks for evidence that a tool is valid and reliable.** The platform holds none for any questionnaire, and has none for the starting one. R37 and the header say so; a page and the advice document must not suggest otherwise (AD6, AD8).

### Found while building

- **A record and a write of a questionnaire take the exclusive lock on the Tenant row, in one transaction.** So version 1 is stored once when two first uses meet, two writes with one `replaces` give one 204 and one 409, and no assessment lands on a version that was replaced a moment before. The cost is a short wait for ledger entries of the same Tenant, which read that row.
- **The order of the checks of a record.** The shape of the body, the Customer (404), the version, then the answers, the profile and the reason. A wrong version is reported alone, since the answers cannot be read without the right one. A write checks the shape, the Tenant (404), then `replaces` (409).
- **`null` or left out means just that for a `reason` with no departure** (R23). An empty string is refused there. For a `note` of a record an empty string is stored as `null` (R24).
- **The loser of two withdrawals at once gets the answer of a second withdrawal**, 400 `errors.Status`. Nothing else changes an assessment, so a stale row can mean only that.
- **The Customer's own items keep `withdrawn`**, as `null` on an assessment and `false` on a line. R31 leaves out three things, and that field is not one of them.
- **A route id in a body is refused, not ignored.** The commands hold `TenantId`, `CustomerId` and `AssessmentId` in properties that are not public, so the binding does not know the fields and answers 400.
- **The database finds some names equal that the code does not**, for example a name with a full-width letter. The unique key on the version and the name refuses the write, and the answer is the 400 at `errors.Profiles`.
- **The rules are asked in one place.** `RiskQuestionnaireContent.Refusals()`, `RiskQuestionnaireVersion.AnswersRefusal` and `RiskProfileAssessment.Refusals` hold the rules with every message; the write and the record report what they return, and the domain throws on the same refusals.
- **Answers go to the version of their day** (R21; decided 2026-12-24, after the landing). As it was first built, an assessment took the current version and no other. After the firm wrote a new version, an assessment of the version before that had one wrong answer, or that was recorded under the wrong Customer, could be withdrawn and not recorded again: R26 said "records the assessment again", and the record answered 400. The Customer then had an older assessment as the current one, or none, and new advice was matched against that. Now an earlier version takes answers whose stated day is on or before the day the version after it was written. What stays of point 13: answers that were given after the firm changed its questions are still not entered on the old ones. The stated day is what a person types, as before (R22). The alternative was a field that names the withdrawn assessment a new one corrects; it needs a column, and it cannot name an assessment of another Customer, which is one of the three mistakes R26 lists.
- **The messages the rules leave to the builder** are the constants of `RiskQuestionnaireContent`, `RiskProfileAssessment` and the validators, among them `Note is required and must be at most 1000 characters.` and `Replaces is required; send the number of the current version.` Each names the field and the rule, never the value.

Still open, not this slice:

- The mark of a mismatch between a profile and a portfolio, an assessment that an advice record rests on, and what a withdrawal of it then means, have their spec: [advice-records.md](advice-records.md) R22, R23, R29 (AD4; accepted and landed 2026-12-23). What a portfolio suits has its spec too: [portfolio-purpose.md](portfolio-purpose.md) (AD3; accepted and landed 2026-12-23)
- The pages, with the questionnaire in the Back Office, have their portal specs (AD6; §9)
- When a profile is too old or has changed (AD10). It has its spec: [advice-review.md](advice-review.md) (accepted and landed 2026-12-24)
- A profile per goal (point 14)
- A draft of a questionnaire, and a TenantAdmin who writes it (points 2, 3)
- Permissions of the advice direction (point 16): decided by [advice-records.md](advice-records.md) R2, `advice.read` and `advice.manage` (accepted and landed 2026-12-23)
- A field on the tenant item and on the Customer item (point 18)
- A write by the Customer (AD11)
- Seeded assessments (point 20)
- The FMA information sheet on customer vulnerability was obtained and read for the advice record spec (2026-12-23; advice-records §11)
- A rule for the whole request log ([known issue](../known-issues/request-log-prints-record-requests.md))

---

## 12. Where the code and its tests are

| Part | Code | Tests |
| --- | --- | --- |
| The shape of a questionnaire, and the starting one (R5 to R10, §4.3) | `src/Domain/RiskProfiles/RiskQuestionnaireContent.cs`, `RiskProfileRefusal.cs`; `src/Domain/Entities/RiskQuestionnaireVersion.cs`, `RiskQuestionnaireProfile.cs`, `RiskQuestionnaireQuestion.cs`, `RiskQuestionnaireAnswer.cs`; `src/Domain/Enums/RiskQuestionKind.cs` | unit `RiskProfiles/RiskQuestionnaireContentTests.cs` |
| What a set of answers gives (R15 to R18) | `RiskQuestionnaireVersion.Outcome`; `src/Domain/RiskProfiles/RiskOutcome.cs` | unit `RiskProfiles/RiskOutcomeTests.cs` |
| The assessment, its withdrawal and its marks (R20, R21, R23, R25, R26, R28) | `src/Domain/Entities/RiskProfileAssessment.cs`, `RiskProfileAssessmentAnswer.cs`; `src/Domain/Enums/RiskProfileDeparture.cs` | unit `RiskProfiles/RiskProfileAssessmentTests.cs` |
| The script (§6) | `database/schema/0095_risk_profiles.sql`; `src/Infrastructure/Data/Configurations/RiskProfileConfiguration.cs` | integration `AppliedSchema/RiskProfilesSchemaTests.cs`, `TenantCompositeKeysSchemaTests.cs` |
| The reads of a questionnaire (R1, R7, R14) | `src/Application/RiskProfiles/GetRiskQuestionnaire.cs`, `RiskQuestionnaireReader.cs`, `RiskQuestionnaireDto.cs`; `src/Web/Endpoints/RiskQuestionnaires.cs` | unit `Common/Security/RolePermissionsTests.cs`; functional `RiskProfiles/GetRiskQuestionnaireTests.cs` |
| The write of a questionnaire (R1, R7 to R10, R12) | `src/Application/RiskProfiles/WriteRiskQuestionnaire.cs`; `src/Web/Endpoints/RiskQuestionnaires.cs` | functional `RiskProfiles/WriteRiskQuestionnaireTests.cs` |
| The preview (R19) | `src/Application/RiskProfiles/PreviewRiskOutcome.cs`; `src/Web/Endpoints/RiskQuestionnaires.cs` | functional `RiskProfiles/PreviewRiskOutcomeTests.cs` |
| Record an assessment (R2 to R4, R7, R21 to R25) | `src/Application/RiskProfiles/RecordRiskProfileAssessment.cs`; `src/Web/Endpoints/RiskProfiles.cs` | unit `RiskProfiles/RecordRiskProfileAssessmentValidatorTests.cs`; functional `RiskProfiles/RecordRiskProfileAssessmentTests.cs` |
| The version that answers of a day go to (R21) | `RiskQuestionnaireVersion.TakesAnswersOf` in `src/Domain/Entities/RiskQuestionnaireVersion.cs`; `src/Application/RiskProfiles/RiskQuestionnaireReader.cs` | unit `RiskProfiles/RiskQuestionnaireVersionDaysTests.cs`; functional `RiskProfiles/RecordRiskProfileAssessmentTests.cs`, `WithdrawRiskProfileAssessmentTests.cs` |
| The staff reads (R2, R13, R27 to R30) | `src/Application/RiskProfiles/GetCustomerRiskProfile.cs`, `GetCustomerRiskProfileAssessment.cs`, `RiskProfileReader.cs`, `RiskProfileAssessmentDto.cs`; `src/Web/Endpoints/RiskProfiles.cs` | functional `RiskProfiles/GetCustomerRiskProfileTests.cs` |
| Withdraw (R26) | `src/Application/RiskProfiles/WithdrawRiskProfileAssessment.cs`; `src/Web/Endpoints/RiskProfiles.cs` | functional `RiskProfiles/WithdrawRiskProfileAssessmentTests.cs` |
| The Customer's own reads (R31) | `src/Application/RiskProfiles/GetMyRiskProfile.cs`, `MyRiskProfileDto.cs`; `src/Web/Endpoints/Users.cs` | functional `RiskProfiles/GetMyRiskProfileTests.cs` |
| Privacy (R33 to R36) | the `ToString()` of `RecordRiskProfileAssessmentCommand`, `WithdrawRiskProfileAssessmentCommand` and `PreviewRiskOutcomeQuery` | functional `RiskProfiles/RiskProfilePrivacyTests.cs` |

---

## 13. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-12-22), and the rows marked "with the code" when it landed on the same day. Each changed rule says that it is accepted and landed.

| Doc | Change |
| --- | --- |
| [advice-roadmap.md](../roadmaps/advice-roadmap.md) | §9 row 2: accepted. AD2: its spec and what it decided. §8: Q6 and Q7 are written as rules, with Q16 for a risk profile and Q4, Q11 and Q15 as far as they concern one, with the rule ids; Q6 and Q7 are refined by points 1 and 2. §5.1: the score of the example. With the code: §1.1 and §3, what the platform holds |
| [tenants.md](tenants.md) | A new rule R32: the risk questionnaire as a sub-resource, `/tenants/{tenantId}/risk-questionnaire`, with who writes and who reads, and that the item of a Tenant gains no field. §8: the sub-resource. History row |
| [customers.md](customers.md) | "What belongs to a Customer besides the person": a new entry, the risk profile, with its routes, who records and what the Customer reads. §8: the sub-resource. History row |
| [compliance-role.md](compliance-role.md) | R10: `due-diligence.manage` is also a name on the two reads under `/users/customers/{customerId}/risk-profile` and on the two reads of a questionnaire, and on none of the writes or the preview. History row |
| [tenant-admin-ledger-reads.md](tenant-admin-ledger-reads.md) | None. R1 here follows its R3: a caller who is not a SystemAdmin reads the Tenant of their token, and another id is 404 |
| [fact-finds.md](fact-finds.md) | §2 "Out" and "Still open": the risk profile has its spec, and time horizon and capacity for loss are capacity questions of the questionnaire. R19 does not change. History row |
| [due-diligence-decision.md](due-diligence-decision.md), [due-diligence-file-and-register.md](due-diligence-file-and-register.md), [due-diligence-reliance.md](due-diligence-reliance.md), [account-monitoring.md](account-monitoring.md) | None. Checked at acceptance: no read, file, register or rule of them takes anything of a questionnaire or an assessment (R33) |
| [bff-adviser-portal.md](bff-adviser-portal.md), [bff-customer-portal.md](bff-customer-portal.md) | The route tables: the new routes under the prefixes `/users` and `/tenants`, with "no page calls it yet" |
| [customer-portal.md](../customer-portal/customer-portal.md), [adviser-portal.md](../adviser-portal/adviser-portal.md), [back-office.md](../backoffice/back-office.md) | None. Checked at acceptance: no page reads or writes a questionnaire or an assessment before AD6 |
| [api-design.md](../api-design.md) | §6: the Tenants row and the Customers row each gain the sub-resource. §7.3 and §7.4: the ten routes, the items, the 400 and 409 cases. §3.1: no row changes; the owner notes of `tenants.manage` and `due-diligence.manage` name the routes. Change log |
| [domain-model.md](../domain-model.md) | A new section §8.43: `RiskQuestionnaireVersion` with its profiles, questions and answers, `RiskOutcome`, `RiskProfileAssessment` and the two enums. Change log |
| [database-design.md](../database-design.md) | §9: the script, not written yet. A new section §11.39 for the six tables. Change log |
| [glossary.md](../glossary.md) | The four terms: accepted, not landed. "Risk rating": not a risk profile. "Customer": has none, one or many risk profile assessments. "Fact find": the risk profile is a record of its own beside it |
| `laws/INDEX.md` (not in the repository) | Changed with this spec, on 2026-12-22: what was read for it, and the FMA information sheet on customer vulnerability under "Missing" |
| [function-plan.md](../function-plan.md) §7 | The row "Advice documents / SoA": the spec of the risk profile is accepted and not built. History row. With the code: §3, what is built |
| [future-plans.md](../future-plans.md) §14 | AD2 has a spec and its state |
| [features/README.md](README.md), [README.md](../README.md), [index.md](../index.md) | Status: AD2 accepted, not landed. "Current work" of the README names this spec as open |
| [known-issues/request-log-prints-record-requests.md](../known-issues/request-log-prints-record-requests.md) | The three requests of this spec among those that print no value |

---

## 14. History

| Date | Change |
| --- | --- |
| 2026-12-22 | Written, for review. Twenty-two points wait for confirmation |
| 2026-12-22 | Accepted. The twenty-two points of §11 confirmed as recommended; the docs of §13 changed |
| 2026-12-22 | Landed as written. No rule changed. "Found while building" added to §11. §10 says what is tested and §12 where; the test plan and the suggested commits they held are gone |
| 2026-12-23 | [portfolio-purpose.md](portfolio-purpose.md): R13, §2 "Out" and "Still open". The portfolio writes and reads read the current list of profiles; a new version changes no portfolio. No rule of an assessment or of a questionnaire changed. Accepted, not landed |
| 2026-12-23 | [portfolio-purpose.md](portfolio-purpose.md): the row above landed as written. No rule changed |
| 2026-12-23 | [advice-records.md](advice-records.md): R1, R2 and §8, the routes take `advice.read` and `advice.manage`, with `tenants.manage` where it was. R26: an assessment that a given advice record rests on is withdrawn as any other. R34: an advice record names an assessment and returns its day and its profile. "Still open": the mismatch, the withdrawal and the permissions have a spec. No rule of a questionnaire or of an outcome changed. Accepted, not landed |
| 2026-12-23 | [adviser-portal-advice.md](../adviser-portal/adviser-portal-advice.md), [customer-portal-advice.md](../customer-portal/customer-portal-advice.md), [back-office-advice.md](../backoffice/back-office-advice.md): §9 names the portal specs of the pages, §9.1 the rich seed, and "Still open" that the pages have a spec. No rule changed. Accepted, not landed |
| 2026-12-23 | [advice-records.md](advice-records.md): landed as written. No rule changed |
| 2026-12-23 | [adviser-portal-advice.md](../adviser-portal/adviser-portal-advice.md): the tab Advice landed, and with it the rich seed of §9.1. No rule changed |
| 2026-12-23 | [customer-portal-advice.md](../customer-portal/customer-portal-advice.md): the Customer's page landed. No rule changed |
| 2026-12-23 | [back-office-advice.md](../backoffice/back-office-advice.md): the page of a questionnaire landed. No rule changed |
| 2026-12-23 | [goal-projections.md](goal-projections.md): R13, the projection assumptions name profiles of the current list. No rule of a questionnaire or of an assessment changed. Accepted, not landed |
| 2026-12-23 | [goal-projections.md](goal-projections.md): landed. No rule changed |
| 2026-12-24 | [advice-review.md](advice-review.md): R20 and R26, the age of an assessment and its withdrawal may raise an advice review reason; nothing expires. §2 "Out" and "Still open": how long a profile is good for has a spec. No rule of an assessment changed. Accepted, not landed |
| 2026-12-24 | [advice-review.md](advice-review.md): landed. No rule changed |
| 2026-12-24 | R13, R21, R26, §8.2 and point 13: an earlier version of the questionnaire takes answers whose stated day is on or before the day in New Zealand on which the version after it was written, so that a wrong assessment of an earlier version can be recorded again. R19: the preview takes any version of the Tenant. Found by the review of the advice items |
