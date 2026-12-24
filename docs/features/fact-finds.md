---
title: "Fact finds"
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
  - customers.md
  - compliance-role.md
  - net-worth.md
  - risk-profiles.md
  - advice-records.md
  - valuation-history.md
  - custody-mode-grouping.md
  - currencies.md
  - interest-run.md
  - due-diligence-records.md
  - due-diligence-file-and-register.md
  - account-monitoring.md
  - rich-demo-seed.md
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
---

# Fact finds

Item **AD1** of [advice-roadmap.md](../roadmaps/advice-roadmap.md), step 1 of its §9: "the fact find". It writes the roadmap's **Q4**, **Q10**, **Q11**, **Q13**, **Q15** and **Q16** as rules, as far as they concern a fact find, and answers the points of the item's "Also decide".

Today the platform knows nothing that advice rests on. A Customer has a name, an Adviser, accounts and, for the anti-money laundering law, a due diligence record. Nothing says what the Customer earns and owes, what they need, what they have invested in before, or what they want the money for.

This slice adds the **fact find** of a Customer: what the firm learned about the Customer for its advice. It has four parts: the financial situation, the needs, the investment experience and the goals. Each part has the day the Customer said it. The Customer's Adviser or a TenantAdmin writes it. The Customer reads their own. The read shows the net worth the platform holds beside it, and says which parts are still missing.

It is a form and a store, as the due diligence record was in its first slice. It scores nothing (AD2), no advice names it yet (AD4), it projects nothing (AD9), it stops no flow, and it has no page (AD6). Every later item of the roadmap rests on what it stores, so it stores it in the shape they need: a fact find has **versions**, and a goal has an id that stays.

New: the tables `FactFinds`, `FactFindVersions`, `FactFindLines`, `FactFindGoals` and `FactFindVersionGoals` (one script); the routes `GET` and `PUT /users/customers/{customerId}/fact-find` and `GET /users/me/fact-find`; four glossary terms. No permission, problem code, domain event, outbox event, setting, port, job or AppHost resource. No change to a portal, a BFF allow-list, a report, a seed or the simulator.

**Status is `accepted` (2026-12-22), landed 2026-12-22.** It is a build contract. Where the code and its tests are: §12. The twenty points of §11 were confirmed as recommended on 2026-12-22. The docs listed in §13 were changed with the acceptance, and the rows marked "with the code" when it landed. What building it found is in §11, "Found while building".

**The Financial Markets Conduct Act 2013 was not read for this spec.** It was obtained and read later on the day of the acceptance, and no rule of this spec changes (§11, "Read after the acceptance"). What follows is how it stood at the acceptance. The roadmap asks that it is read before this spec (its §9 and §11.1). The platform holds no copy, and the legislation site refuses a fetch. This spec was written without it, and says so here because that departs from the plan. No rule of this spec rests on a section of the Act: what a fact find holds comes from the code of conduct and the regulator's guidance, which were read again for it (§11, "What was read for this spec"). Point 1 of §11 was confirmed on 2026-12-22: the spec is accepted on that ground, and the Act is read before the spec of AD4 at the latest.

Nothing in this spec claims that a firm which fills in a fact find knows its Customer well enough to advise, or that advice which rests on a complete fact find is suitable (roadmap P6).

---

## 1. Summary

| | Today | After this slice |
| --- | --- | --- |
| What a Customer earns, spends, owns and owes outside the platform | Not held | **Lines** of the financial situation: `Income`, `Spending`, `Asset` or `Debt`, each with a name, an amount and a currency (R9, R10) |
| What a Customer can put aside | Not held | `savingsPerYear` (R11) |
| What a Customer needs, and what they have invested in before | Not held | Two texts, `needs` and `experience` (R14, R15) |
| What a Customer wants the money for | Not held. The due diligence record holds the purpose of the relationship, for another law | **Goals**: a name, how much it matters, and an amount and a day when the Customer gave them (R16 to R18) |
| When the Customer said it | — | `statedOn` on each of the four parts (R7) |
| What the Customer has on the platform | The net worth read | The same figures, in the same read as the fact find (R22). Nothing is typed twice |
| Whether the firm asked | — | `missing` on both reads: the parts that have nothing (R19) |
| Who writes it | — | The Adviser of the Customer, or a TenantAdmin, with the Customer permissions of today (R1, R2) |
| Who reads it | — | The same two, a ComplianceOfficer, and the Customer, who reads all of their own (R1, R27) |
| A change after advice was given | — | Not in this slice. A fact find has versions, and AD4 keeps the version an advice record rests on (R5) |
| The due diligence record | — | Unchanged. Nothing is copied from one record to the other (R8) |

The rule that distinguishes this slice: it records what a Customer told the firm, and works out two things from it, the sums of the lines and what is missing. It judges nothing. Whether the facts are enough for a piece of advice depends on the nature and scope of that advice, and is the adviser's to decide.

### 1.1 Worked example

The Customer of the roadmap's §5.1: a single person aged 40. Here the Customer is Riley Chen, of Adviser A, with no account yet. Nothing was ever saved for Riley's fact find.

`GET /users/customers/{customerId}/fact-find` by Adviser A on 2026-12-23:

```json
{
  "version": null,
  "situation": null,
  "needs": null,
  "experience": null,
  "goals": null,
  "missing": ["FinancialSituation", "Needs", "Goals"],
  "totals": [],
  "netWorth": {
    "asOf": "2026-12-23T01:15:00Z",
    "currencies": [],
    "folded": { "currency": "NZD", "total": 0, "complete": true, "currencies": [] },
    "byCustodyMode": []
  },
  "updatedBy": null,
  "updatedAt": null,
  "rowVersion": null
}
```

Adviser A met Riley that morning and talked about money. A sends `PUT /users/customers/{customerId}/fact-find`:

```json
{
  "situation": {
    "statedOn": "2026-12-23",
    "lines": [
      { "kind": "Income", "name": "Salary", "amount": 95000, "currency": "NZD" },
      { "kind": "Spending", "name": "Living costs and mortgage payments", "amount": 71000, "currency": "NZD" },
      { "kind": "Asset", "name": "Home", "amount": 900000, "currency": "NZD" },
      { "kind": "Asset", "name": "Savings at the bank", "amount": 50000, "currency": "NZD" },
      { "kind": "Debt", "name": "Mortgage", "amount": 420000, "currency": "NZD" }
    ],
    "savingsPerYear": { "amount": 6000, "currency": "NZD" },
    "note": "Single, no dependants. Works full time. Expects no large change in the next five years."
  },
  "needs": null,
  "experience": {
    "statedOn": "2026-12-23",
    "text": "Has had a growth fund in a KiwiSaver scheme since 2012. Has never bought shares."
  },
  "goals": null,
  "rowVersion": null
}
```

→ 204. The fact find is created, with version 1. The read now returns the two parts, `"missing": ["Needs", "Goals"]`, and

```json
"totals": [
  { "currency": "NZD", "income": 95000, "spending": 71000, "assets": 950000, "debts": 420000 }
]
```

On 2026-12-28 Riley says what the money is for. A sends the whole document again, with the `rowVersion` of the read, the two parts as they were, and

```json
"needs": {
  "statedOn": "2026-12-28",
  "text": "Wants the savings invested for the long term. Will not need them before retirement. Wants to keep three months of spending at the bank."
},
"goals": {
  "statedOn": "2026-12-28",
  "items": [
    { "name": "Retire at 65", "amount": null, "targetDate": "2051-06-30", "importance": "Essential" }
  ]
}
```

→ 204. The read returns `"missing": []`, and the goal with an `id`.

| Who asks | Route | Answer |
| --- | --- | --- |
| Riley, in the Customer Portal's session | `GET /users/me/fact-find` | 200: the four parts with their days, `missing`, `totals` and `netWorth`. No name of who wrote it and no `rowVersion` |
| Riley | `GET /users/customers/{customerId}/fact-find` | 403, as on every `/users/customers` route |
| Adviser B, who is not Riley's Adviser | the same route | 404 |
| A TenantAdmin of the Tenant | the same route | 200, the full item |
| A ComplianceOfficer of the Tenant | the same route | 200, the full item. `PUT` → 403 |
| A TenantAdmin of another Tenant | the same route | 404 |
| Anyone | `GET /users/customers/{customerId}/due-diligence` | The due diligence record of today. Nothing of the fact find is in it |

Later Riley opens a Custodial account and pays the $50,000 in. The net worth of the read then shows it. The line "Savings at the bank" is still there until Adviser A takes it out: the platform does not know that the two are the same money (R10).

What the example shows:

- **A fact find is filled in over days.** A write may leave parts empty. Each part keeps the day the Customer said it.
- **What the platform holds is read, not typed.** The accounts are in `netWorth`; the lines are for the rest.
- **The Customer reads all of it.** It is what they said.
- **Nothing else changed.** Riley's due diligence record, the gate on a Custodial account and every flow are as they were.

---

## 2. Scope

**In**

- Domain: `FactFind` with its `FactFindVersion`, the lines of a version, `FactFindGoal` and what a version says of a goal; the enums `FactFindLineKind`, `GoalImportance` and `FactFindPart`; what is missing from a version; the sums of its lines.
- Application: one command and two queries, under `src/Application/FactFinds/`.
- Database: one script for the five tables.
- HTTP: the three routes of §8.
- Tests: §10, with the cross-tenant 404 and the 404 of another Adviser's Customer.

**Out**

- The risk profile: a questionnaire, a score and a profile (AD2; [risk-profiles.md](risk-profiles.md), accepted and landed 2026-12-22). The fact find holds no risk tolerance, no time horizon and no capacity for loss: the last two are capacity questions of the firm's risk questionnaire (risk-profiles R10), and the risk profile is a record of its own beside the fact find.
- An advice record, and keeping a version as it was when advice rested on it (AD4). In this slice a fact find has one version, and every write replaces it.
- A projection of a goal, which has its spec: [goal-projections.md](goal-projections.md) (AD9; accepted and landed 2026-12-23). A goal as an income, for example a weekly amount in retirement, is still open: that spec gives a weekly amount and compares it with nothing.
- A review reason when a fact find is old or has changed (AD10). It has its spec: [advice-review.md](advice-review.md) (accepted and landed 2026-12-24): a fact find that was written again after advice raises `FactFindChanged`, while the firm names that change; the age of a fact find raises nothing.
- A page in the Adviser Portal or the Customer Portal (AD6).
- A write by the Customer (AD11; roadmap P9).
- A fact find of two people together. Households and joint accounts are not built (function-plan §7).
- A fold of the lines into one currency (R21, point 6).
- A list of the Customers with no fact find or an incomplete one, and a mark on the Customer item (R28). AD6 or AD10 adds it when a page needs it.
- Fields for an occupation, the people who depend on the Customer, a marital status, a tax rate, a KiwiSaver scheme, an insurance policy or a will (R13).
- A date of birth or an age. It is on the due diligence record and is not copied (R8); a goal carries its own day.
- A line that names an Account of the platform, and a check that a line and an External account are not the same asset (R10).
- A copy of a document, such as a payslip or a loan statement. The fact find holds what the Customer said and no evidence.
- A history of the changes made to a version before advice rests on it (R32).
- A delete, and the end of retention: kyc-roadmap KY16 (roadmap Q14).
- Whether a Customer is a retail client or a wholesale client (AD16). The platform does not know, and the fact find is the same for both.
- The consent of a Customer to the regulator reading their records. The licence condition asks the firm to arrange it; it is the firm's.
- A notice to the person about what is collected and why (Privacy Act 2020, principle 3). It is the firm's, as for the due diligence record.
- A change to the request log ([known issue](../known-issues/request-log-prints-record-requests.md)).

---

## 3. Stories

1. As an Adviser I write down what my Customer earns, spends, owns and owes, what they need and what they want the money for, so that my advice has something to rest on and the firm can show it later.
2. As an Adviser I save what I learned today and add the rest after the next meeting, and each part keeps the day the Customer said it.
3. As an Adviser I see what the Customer holds on the platform beside what they told me, and I do not type a balance the platform already has.
4. As an Adviser I see which parts I have not asked about yet.
5. As a TenantAdmin I read and correct the fact find of any Customer of my firm.
6. As a ComplianceOfficer I read the fact find of any Customer of my firm, and I change nothing.
7. As a Customer I read what the firm wrote down about my situation and my goals.
8. As an Adviser I cannot read the fact find of another Adviser's Customer, and I cannot tell whether that Customer exists.
9. As the firm I know that nothing of a fact find is in a log, a report, a list or the due diligence file.
10. As the author of the next item I find a version for an advice record to rest on, and a goal with an id to project.

---

## 4. Rules

### 4.1 Access

| ID | Rule |
| --- | --- |
| R1 | **Access.** `GET /users/customers/{customerId}/fact-find` takes `advice.read`, which a TenantAdmin, an Adviser and a ComplianceOfficer hold. `PUT` on the same path takes `advice.manage`, which a TenantAdmin and an Adviser hold. The two permissions are those of [advice-records.md](advice-records.md) R2 (accepted and landed 2026-12-23). Before it the read took `customers.manage`, `customers.manage-own` or `due-diligence.manage`, and the write the first two; the roles are the same. Both have the scope of every `/users/customers` route (customers R17; compliance-role R11): a TenantAdmin and a ComplianceOfficer the Customers of the Tenant, an Adviser the Customers assigned to them. `GET /users/me/fact-find` takes `users.me`. Missing or dead Bearer → 401, never 302. A SystemAdmin and a Customer on the two staff routes → 403; a ComplianceOfficer on the `PUT` → 403. A disabled current Tenant → 403 on all three (identity-auth §4.5). `{customerId}` and every JSON id are PublicId. A Customer of another Tenant, a Customer who is not assigned to the calling Adviser, an id that is not a Customer, and an unknown id → 404, not 403. This is the roadmap's Q4. |
| R2 | **Who writes.** The Adviser of the Customer or a TenantAdmin. One person is enough: a write to a fact find is not advice and not a decision. A ComplianceOfficer reads and does not write. A Customer writes nothing (roadmap P9; custodial-roadmap D6). |
| R3 | **Any Customer.** The fact find of a Disabled Customer, of a restricted Customer and of a Customer whose business relationship has ended is read and written as any other. The fact find does not read or change `UserStatus`, a restriction or the end of a relationship. |

### 4.2 The fact find, its versions and its parts

| ID | Rule |
| --- | --- |
| R4 | **Fact find.** What a firm learned about a Customer for its advice: the financial situation, the needs, the investment experience and the goals, as the Customer said them. A Customer has at most one. It is created by the first write (R25); creating a Customer creates none. A Customer with no fact find is not an error: the reads return the empty item of R24. A fact find is never deleted. It is there for every Customer, whatever accounts they have and whatever kind of holder the due diligence record says they are: a company or a trust has the same four parts, and the lines and the texts hold what applies to it (roadmap Q16). |
| R5 | **Version.** One whole set of the four parts. A fact find has one or more, numbered from 1. The version with the highest number is the **working version**: a write replaces its content (R25). A version that a given advice record rests on is **kept**: it is marked with the time and never changed again, and the next write starts a new working version beside it, with the next number and the same content, and then applies what it carries (roadmap P2; [advice-records.md](advice-records.md) R28; accepted and landed 2026-12-23). So a fact find that no advice rests on has exactly one version, number 1. The mark is a column that the advice record spec added. A version that a no-new-advice decision looked at is kept in the same way: so a kept version is one that given advice or a review of advice rests on ([advice-review.md](advice-review.md) R31; accepted and landed 2026-12-24). |
| R6 | **Parts.** A version has four parts: `situation` (§4.3), `needs` and `experience` (§4.4) and `goals` (§4.5). Each is `null`, which means "not asked yet", or an object with a stated day (R7) and its content. A part that is not `null` always has content: R12, R14, R15 and R16 say the least each must hold. |
| R7 | **Stated day.** `statedOn` on a part: the day the Customer said what the part holds, as the person who writes it types it. A day as `yyyy-MM-dd`, from 1900-01-01 to the day after the current UTC day. It is required on every part that is not `null`, else 400 at the key of the part (`errors.Situation`, `errors.Needs`, `errors.Experience`, `errors.Goals`), `<Part>.StatedOn is required and must be a date from 1900-01-01 to the day after the current UTC day.` The platform sets none and changes none: a write that changes a part and leaves its day as it was is taken, since the person may be correcting a typing error. |
| R8 | **Not the due diligence record.** A fact find is a record of its own (roadmap P3, Q10). Nothing is copied from a due diligence record to a fact find or back: no name, date of birth, address, purpose, source of funds or expected deposits. No read of this spec returns anything of a due diligence record, a risk rating, a restriction, a hit, an alert or a review reason. No read of those specs returns anything of a fact find, and the due diligence file, the reliance file and the Due Diligence Register print nothing of it. Two records may say things that are alike, for example the purpose of the relationship and a goal, or the expected deposits and `savingsPerYear`; they are kept for two laws, the platform compares neither pair, and no monitoring rule reads a fact find. |

### 4.3 The financial situation

`situation` is `null` or `{ statedOn, lines, savingsPerYear, note }`.

| ID | Rule |
| --- | --- |
| R9 | **Lines.** `lines` is a list of 0 to 50 entries, `{ kind, name, amount, currency }`, all four required. `kind` is `Income` (what the Customer earns), `Spending` (what the Customer spends), `Asset` (something the Customer owns) or `Debt` (something the Customer owes). `name` says what the line is, in words: trimmed, 1 to 100 characters, stored as typed. `amount` is more than 0, has at most 4 decimal places and is below 1,000,000,000,000. `currency` is an enabled currency of the catalog. For `Income` and `Spending` the amount is for one year; for `Asset` and `Debt` it is the value or the balance on the stated day, as the Customer gave it. The lines are stored and returned in the order sent. A line has no id. Anything wrong with a line, or a 51st → 400 `errors.Lines`, with a message that names the field and the rule and no value. |
| R10 | **What a line is for.** A line is for something that is not an Account on the platform: a salary, a home, a mortgage, a bank account the firm does not record, a KiwiSaver balance. What the Customer holds in Custodial accounts and in External accounts comes from the net worth read (R22; roadmap Q13, P8). The platform does not check that a line and an account are different things. When money of a line moves into an account, a person takes the line out or changes it. A debt is always a line: the platform has no account that holds one (function-plan §5.1). |
| R11 | **Savings per year.** `savingsPerYear` is `null` or `{ amount, currency }`: what the Customer says they can put aside in a year, as one figure in one currency. `amount` is 0 or more, has at most 4 decimal places and is below 1,000,000,000,000; `currency` is an enabled currency of the catalog; both are required when it is not `null`; else 400 `errors.SavingsPerYear`. It is a statement of the Customer, not `Income` less `Spending`: the platform does not subtract. Nothing reads it in this slice; AD9 may. A goal projection takes a figure for one goal, which a person types; `savingsPerYear` is copied into none, and the form of the Adviser Portal shows it as a hint ([goal-projections.md](goal-projections.md) R15, R38; accepted and landed 2026-12-23). |
| R12 | **Note, and the least a situation holds.** `note`: what else the Customer said about their situation, in words, for example who depends on them, their work and what may change. Trimmed, 1 to 2,000 characters, else 400 `errors.Note`; an empty string is stored as `null`. A `situation` that is not `null` holds at least one line, `savingsPerYear` or a `note`; with none → 400 `errors.Situation`, `Situation must hold a line, SavingsPerYear or a Note.` |
| R13 | **Nothing else.** The situation has no field for an occupation, an employer, the people who depend on the Customer, a marital status, health, a tax rate or a product held elsewhere. A firm writes what its advice needs in the names of the lines and in the texts. The reason is the roadmap's: the nature and scope of advice differs, and with it the facts that matter (roadmap §2, "Suitable advice"); a field is easy to add when an item reads it. |

### 4.4 Needs and experience

| ID | Rule |
| --- | --- |
| R14 | **Needs.** `needs` is `null` or `{ statedOn, text }`. `text`: what the Customer needs from their money and from the firm, in words, for example when they will need the money, what they must keep at hand and what they do not want. Trimmed, 1 to 2,000 characters, required, else 400 `errors.Needs`. |
| R15 | **Investment experience.** `experience` is `null` or `{ statedOn, text }`. `text`: what the Customer has invested in before and what they know of it, in words. Trimmed, 1 to 2,000 characters, required, else 400 `errors.Experience`. A Customer who has none has a text that says so. |

### 4.5 Goals

`goals` is `null` or `{ statedOn, items }`.

| ID | Rule |
| --- | --- |
| R16 | **Goal.** `items` is a list of 1 to 20 entries, `{ id, name, amount, targetDate, importance }`. `name`: what the Customer wants, in words; trimmed, 1 to 100 characters, required. `importance`: how much the goal matters to the Customer, `Essential`, `Important` or `NiceToHave`; required. `amount` is `null` or `{ amount, currency }`, with an amount of more than 0, at most 4 decimal places, below 1,000,000,000,000, and an enabled currency of the catalog. `targetDate` is `null` or a day as `yyyy-MM-dd` from 1900-01-01 to 2200-12-31: the day the Customer wants to have reached the goal. A day in the past is taken, since a goal stays on the fact find after its day. The goals are stored and returned in the order sent; the order means nothing. Anything wrong with a goal, no goal or a 21st → 400 `errors.Goals`, with a message that names the field and the rule and no value. |
| R17 | **The id of a goal.** A goal has a PublicId, returned as `id`. A write may carry the `id` the read returned: that goal stays the same goal with what the write says of it. An entry without an `id` is a new goal. An `id` that is not a goal of this fact find, and the same `id` twice → 400 `errors.Goals`. A goal that a write leaves out leaves the working version; when no version names it any more its row is removed. While the fact find has one version that is at once; a kept version may still name the goal, and then its row stays (advice-records R28). The row also stays while a recommendation of an advice record in preparation names the goal, which that record then says it lacks (advice-records R26), and goes with the first write after that. The id is there for the items that follow: a projection is of a goal (AD9), and a recommendation may say which goal it serves (AD4). A goal projection of an advice record names its goal by this id, and its goal keeps its row in the same way ([goal-projections.md](goal-projections.md) R11, R27; accepted and landed 2026-12-23). |
| R18 | **What the amount of a goal means.** The amount is in the money of the stated day: what the goal would cost if it were bought then, as the Customer thinks of it. It is not a sum in the money of the target day. The platform works nothing out from it in this slice and compares it with nothing. AD9 reads it against a projection that is also in today's money (roadmap P7). A goal projection compares its rounded figure with the amount when both are in one currency, and moves neither to the day of the other ([goal-projections.md](goal-projections.md) R23; accepted and landed 2026-12-23). |

### 4.6 What the reads work out

Each is worked out at the read from the working version and is not stored.

| ID | Rule |
| --- | --- |
| R19 | **Missing.** Both reads return `missing`: the parts that are `null`, as a list of names in this order: `FinancialSituation`, `Needs`, `Goals`. A fact find with none missing is **complete**. A Customer with no fact find lacks all three. `experience` is never in the list. The three are the circumstances the code of conduct names beside risk tolerance, which is AD2: "their financial situation, needs, goals, and risk tolerance" (standard 3, commentary). |
| R20 | **What complete does not mean.** No flow reads `missing`: a write is never refused because a fact find is incomplete, and nothing is opened or stopped by it. Complete means that three parts hold something. It does not mean that the facts are true, current, or enough for a piece of advice. Advice of a narrow scope may rest on less, and advice of a wide scope on more (roadmap §2, "Suitable advice"; AD4 decides what an advice record needs). |
| R21 | **Totals.** Both reads return `totals`: one entry per currency that a line is in, sorted by currency code, `{ currency, income, spending, assets, debts }`, each the sum of the amounts of the lines of that kind and currency, 0 when there is none. `savingsPerYear` is in no sum. The sums stay in their own currency: nothing is folded into the reporting currency in this slice (point 6). The platform subtracts nothing: it gives no surplus and no net figure of the lines. With no line `totals` is empty. |
| R22 | **Net worth beside it.** Both reads return `netWorth`: `{ asOf, currencies, folded, byCustodyMode }`, the fields of those names of the Customer's net worth read at that moment (net-worth §8.1; valuation-history R14, R15; custody-mode-grouping R4 to R9), worked out by the code that answers `GET /users/customers/{id}/net-worth`. It is there for a Customer with no fact find too. It is not stored and not part of a version: AD4 keeps what the read said when an advice record is given (roadmap P2, P8). Every role that may call a read of this spec holds `accounts.read`, which that read takes; a test of the role table asserts it. |

### 4.7 The reads and the write

| ID | Rule |
| --- | --- |
| R23 | **The staff read.** `GET /users/customers/{customerId}/fact-find` → 200 with the item of §8.1: `version` (the number of the working version); the four parts; `missing`; `totals`; `netWorth`; `updatedBy` (`{ id, name }` of the person who last wrote); `updatedAt`; `rowVersion`. It also gives `kept`, `true` when the working version is kept and the next write will start a new one, and `versions`, the numbers of the fact find with `keptAt` for each, the latest first (advice-records R41; accepted and landed 2026-12-23). |
| R24 | **No fact find.** For a Customer with no fact find the staff read returns 200 with `version` `null`, the four parts `null`, all three names in `missing`, `totals` empty, `netWorth` as R22, and `null` for `updatedBy`, `updatedAt` and `rowVersion`. It is not a 404: 404 means that the caller cannot see the Customer (R1). |
| R25 | **The write.** `PUT /users/customers/{customerId}/fact-find` → 204. The body is the whole document: `situation`, `needs`, `experience`, `goals` and `rowVersion`. A part that is left out is read as `null`, so a write replaces everything: what the body does not carry is cleared. The first write creates the fact find and its version 1; a later write replaces the content of the working version, or starts a new working version when that one is kept (R5). A body whose four parts are all `null` is taken. A body with `tenantId`, `customerId`, `version`, `missing`, `totals`, `netWorth` or any field this spec does not name → 400. |
| R26 | **Row version.** `rowVersion` is required on the write: the value the read returned, and `null` while the Customer has no fact find. A stale value, `null` when a fact find exists, and a value when none exists → 409 `stale_row_version`. The token is that of the fact find: every write of this spec changes it, whichever table the change falls in. |
| R27 | **The Customer's own read.** `GET /users/me/fact-find` → 200 for a caller who is a Customer: `version`, the four parts with the ids of the goals, `missing`, `totals`, `netWorth` and `updatedAt`, and `kept` and `versions` as R23 gives them. It has no `updatedBy` and no `rowVersion`. Everything else is there: the fact find is what the Customer said, and the Customer checks that the firm wrote it down right (roadmap P4, Q11). This spec adds no internal note of an Adviser. A Customer with no fact find gets the empty form of R24 with the same two fields left out. A caller of any other role → 404, as on `GET /users/me/tax-profile` (interest-run R5). |
| R28 | **No list, and nothing on the Customer.** No route lists fact finds. The Customer item and the Customer list gain no field and no filter in this slice. |
| R34 | **A version by its number** (accepted and landed 2026-12-23; advice-records R41). `GET /users/customers/{customerId}/fact-find/versions/{number}` (`advice.read`) → 200 with that version as the item of R23, without `netWorth` and without `rowVersion`: the net worth of that moment is on the advice record that rests on the version, and a kept version takes no write. `GET /users/me/fact-find/versions/{number}` (`users.me`) → the same as the item of R27. `missing` and `totals` are worked out from that version. A number that is not a version of that fact find → 404. The scope and the other answers are those of R1. |

### 4.8 What stays, and what never leaves

| ID | Rule |
| --- | --- |
| R29 | **Nowhere else.** The content of a fact find is returned by the three routes of this spec, by the read of one version (advice-records R41), and through advice that rests on it: an advice record keeps the goals it serves (advice-records R13, goal-projections R36), and its advice document prints the version it names (advice-document R15). Nothing else gives it: no list, no other report and no export. No domain event and no outbox event is raised by a write, so nothing carries it to another process. |
| R30 | **Not in a log.** No log line, validation message or problem detail carries a value of §4.3 to §4.5. A validation message names the field and the rule, never the value that was sent. The request log names the command, the caller and the Customer, and none of the values of the body. A test proves it for a write that succeeds and for one that fails. |
| R31 | **No event, no job.** A write raises no domain event. No job runs for a fact find. |
| R32 | **Who and when.** A version keeps who last wrote it and when (`updatedBy`, `updatedAt`). What a write replaced is not kept: the working version is a working paper, and what advice rested on is what must be kept as it was (roadmap P2), which starts in AD4. |
| R33 | **No claim.** No field, name or message of this spec says that a fact find is sufficient, that a Customer is known, or that anything is suitable. `missing` and "complete" say which parts hold something (roadmap P1, P6). |

Policies: none added.

---

## 5. Domain

| Type | Kind | Notes |
| --- | --- | --- |
| `FactFind` | aggregate (new), at most one per Customer | Tenant, Customer, its versions and its goals, `RowVersion`. `Open(tenant, customer, by, at)` creates it with version 1. `Record(content, by, at)` replaces the content of the working version and refreshes the fact find (R25, R26). `Missing()` is R19; `Totals()` is R21 |
| `FactFindVersion` | entity (new), child | `Number`; the situation (`SituationStatedOn`, the lines, `SavingsPerYear` as `Money?`, `SituationNote`); `NeedsStatedOn`, `Needs`; `ExperienceStatedOn`, `Experience`; `GoalsStatedOn` and what the version says of each goal; `UpdatedByUserId`, `UpdatedAt`. `KeptAt`, with `FactFind.Keep(at)`, came with the advice record spec, and `FactFind.Record` starts a new version when the working version is kept (advice-records §5; accepted and landed 2026-12-23) |
| `FactFindLine` | entity (new), child of a version | `Position`, `Kind`, `Name`, `Amount` as `Money`. Holds R9 |
| `FactFindGoal` | entity (new), child of the fact find | `PublicId`. The goal as a thing that stays across versions (R17) |
| `FactFindGoalStatement` | entity (new), child of a version | The goal, `Position`, `Name`, `Amount` as `Money?`, `TargetDate` (`DateOnly?`), `Importance`. Holds R16 |
| `FactFindLineKind` | enum (new) | `Income`, `Spending`, `Asset`, `Debt` |
| `GoalImportance` | enum (new) | `Essential`, `Important`, `NiceToHave` |
| `FactFindPart` | enum (new) | `FinancialSituation`, `Needs`, `Goals`: the names of R19 |
| `User`, `DueDiligenceRecord`, `CustomerTaxProfile` | — | Unchanged |

Invariants:

- A Customer has at most one fact find. The fact find and its Customer are of one Tenant, and the `User` it names has the role Customer.
- A fact find has at least one version, and exactly one while no advice record rests on it. A kept version never changes, and at most one version is not kept (advice-records §5).
- A part that holds content has a stated day, and a part with no stated day holds nothing.
- A situation with a stated day holds a line, savings per year or a note.
- A goals part with a stated day holds 1 to 20 goals. A version names a goal at most once.
- A goal belongs to one fact find, and a version names only goals of its own fact find.
- An amount has a currency, and a currency an amount.
- `Missing()` and `Totals()` depend on the working version and on nothing else: no clock, no store.

Domain events:

- None.

Update [domain-model.md](../domain-model.md) in the same change.

---

## 6. Database

| Table | Change | Index / FK |
| --- | --- | --- |
| `FactFinds` | add. `Id`, `TenantId`, `CustomerId`. RowVersion + audit. No PublicId: a fact find is reached through its Customer | Unique `(CustomerId)`. Unique `(TenantId, Id)`. FK `(TenantId, CustomerId)` → `Users (TenantId, Id)` |
| `FactFindVersions` | add. `Id`, `TenantId`, `FactFindId`, `Number int`, `SituationStatedOn date NULL`, `SavingsPerYearAmount decimal(18,4) NULL`, `SavingsPerYearCurrency char(3) NULL`, `SituationNote nvarchar(2000) NULL`, `NeedsStatedOn date NULL`, `Needs nvarchar(2000) NULL`, `ExperienceStatedOn date NULL`, `Experience nvarchar(2000) NULL`, `GoalsStatedOn date NULL`, `UpdatedByUserId`, `UpdatedAt`. Audit | Unique `(FactFindId, Number)`. Unique `(TenantId, Id)`. FK `(TenantId, FactFindId)` → `FactFinds`; `(TenantId, UpdatedByUserId)` → `Users`; `SavingsPerYearCurrency` → `Currencies`. CHECK `Number >= 1`; CHECK savings amount and currency both set or both null, and the amount `>= 0`; CHECK savings and note only when `SituationStatedOn` is set; CHECK `Needs` and `NeedsStatedOn` both set or both null; the same for `Experience` |
| `FactFindLines` | add. `Id`, `TenantId`, `VersionId`, `Position int`, `Kind int`, `Name nvarchar(100)`, `Amount decimal(18,4)`, `Currency char(3)` | Unique `(VersionId, Position)`. FK `(TenantId, VersionId)` → `FactFindVersions`; `Currency` → `Currencies`. CHECK `Kind` in 0 to 3; CHECK `Amount > 0`; CHECK `Position >= 0` |
| `FactFindGoals` | add. `Id`, `PublicId`, `TenantId`, `FactFindId`. Audit | `PublicId` unique. Unique `(TenantId, Id)`. FK `(TenantId, FactFindId)` → `FactFinds` |
| `FactFindVersionGoals` | add. `VersionId`, `GoalId`, `TenantId`, `Position int`, `Name nvarchar(100)`, `Amount decimal(18,4) NULL`, `Currency char(3) NULL`, `TargetDate date NULL`, `Importance int` | PK `(VersionId, GoalId)`. Unique `(VersionId, Position)`. FK `(TenantId, VersionId)` → `FactFindVersions`; `(TenantId, GoalId)` → `FactFindGoals`; `Currency` → `Currencies`. CHECK amount and currency both set or both null, and the amount `> 0`; CHECK `Importance` in 0 to 2; CHECK `Position >= 0` |

Every FK is RESTRICT. No back-fill: a Customer without a row has no fact find (R4). A line or a goal statement in a version with no stated day for its part is refused by the domain, not by a CHECK: the rows are in other tables.

That a version names only goals of its own fact find is held by the domain. The script gives the FK of `FactFindVersionGoals.GoalId` an index.

Script: `database/schema/0094_fact_finds.sql`. The script of the advice record spec, `0097_advice_records.sql`, added `FactFindVersions.KeptAt datetimeoffset NULL`, `NULL` on every row that exists (advice-records §6; accepted and landed 2026-12-23).

Update [database-design.md](../database-design.md) in the same change. Do not add EF migrations.

---

## 7. Application use cases

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Query | `GetCustomerFactFind` (new) | the item of R23 | R1, R19, R21 to R24 |
| Query | `GetMyFactFind` (new) | the item of R27 | R1, R27 |
| Command | `SaveCustomerFactFind` (new) | none | R1 to R3, R6, R7, R9, R11, R12, R14 to R17, R25, R26 |

The feature folder is `src/Application/FactFinds/`. The three load the Customer with the scope of the Customer routes: the same load, and the same 404, as the due diligence record and the tax profile.

Where each rule lives:

| Rule | Where |
| --- | --- |
| The shape of a line, of savings per year, of a text and of a goal (R9, R11, R12, R14 to R16) | `FactFindVersion` and its children in Domain; the validator reports what the domain refuses, so a rule and its message are written once |
| The stated day (R7) | The validator, with the clock; the domain holds that a part with content has a day |
| The id of a goal (R17) | `FactFind.Record` |
| What is missing, and the totals (R19, R21) | `FactFind.Missing()` and `FactFind.Totals()` in Domain, and one static form of each for a Customer with no fact find |
| Net worth beside it (R22) | The two queries call the reader of `GetCustomerNetWorth` for the Customer they loaded |
| Who may, and the 404s (R1) | The command and the two queries |
| Nothing of a value in the request log (R30) | The command is a class, not a record, and its `ToString()` names the command and the Customer and none of its properties |

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| GET | `/users/customers/{customerId}/fact-find` | `advice.read` | 200 item (R23, R24) | 401 / 403 / 404 |
| PUT | `/users/customers/{customerId}/fact-find` | `advice.manage` | 204 (R25) | 400 / 401 / 403 / 404 / 409 |
| GET | `/users/me/fact-find` | `users.me` | 200 item (R27) | 401 / 403 / 404 |
| GET | `/users/customers/{customerId}/fact-find/versions/{number}` | `advice.read` | 200 item (R34) | 401 / 403 / 404 |
| GET | `/users/me/fact-find/versions/{number}` | `users.me` | 200 item (R34) | 401 / 403 / 404 |

The two permissions and the last two rows are those of [advice-records.md](advice-records.md) (accepted and landed 2026-12-23).

Both BFFs proxy the prefix `/users` already (bff-adviser-portal R20, bff-customer-portal R20). No allow-list changes, and no portal calls the routes in this slice.

### 8.1 Bodies

The write, `PUT /users/customers/{customerId}/fact-find`, for a fact find that exists:

```json
{
  "situation": {
    "statedOn": "2026-12-23",
    "lines": [
      { "kind": "Income", "name": "Salary", "amount": 95000, "currency": "NZD" },
      { "kind": "Spending", "name": "Living costs and mortgage payments", "amount": 71000, "currency": "NZD" },
      { "kind": "Asset", "name": "Home", "amount": 900000, "currency": "NZD" },
      { "kind": "Asset", "name": "Savings at the bank", "amount": 50000, "currency": "NZD" },
      { "kind": "Debt", "name": "Mortgage", "amount": 420000, "currency": "NZD" }
    ],
    "savingsPerYear": { "amount": 6000, "currency": "NZD" },
    "note": "Single, no dependants. Works full time. Expects no large change in the next five years."
  },
  "needs": {
    "statedOn": "2026-12-28",
    "text": "Wants the savings invested for the long term. Will not need them before retirement. Wants to keep three months of spending at the bank."
  },
  "experience": {
    "statedOn": "2026-12-23",
    "text": "Has had a growth fund in a KiwiSaver scheme since 2012. Has never bought shares."
  },
  "goals": {
    "statedOn": "2026-12-28",
    "items": [
      {
        "id": "5c1e8a34-2f6b-4d09-b7a1-9e3d6c2f8a10",
        "name": "Retire at 65",
        "amount": null,
        "targetDate": "2051-06-30",
        "importance": "Essential"
      },
      {
        "name": "Help with a first home for a niece",
        "amount": { "amount": 40000, "currency": "NZD" },
        "targetDate": "2034-01-01",
        "importance": "NiceToHave"
      }
    ]
  },
  "rowVersion": "<base64>"
}
```

The staff item, `GET /users/customers/{customerId}/fact-find`, after that write. The four parts are as in the write, and the second goal has an `id` too:

```json
{
  "version": 1,
  "situation": { "statedOn": "2026-12-23", "lines": [ /* as written */ ], "savingsPerYear": { "amount": 6000, "currency": "NZD" }, "note": "…" },
  "needs": { "statedOn": "2026-12-28", "text": "…" },
  "experience": { "statedOn": "2026-12-23", "text": "…" },
  "goals": { "statedOn": "2026-12-28", "items": [ /* as written, each with id */ ] },
  "missing": [],
  "totals": [
    { "currency": "NZD", "income": 95000, "spending": 71000, "assets": 950000, "debts": 420000 }
  ],
  "netWorth": {
    "asOf": "2026-12-28T02:10:00Z",
    "currencies": [ /* the currency shape of net-worth §8.1 */ ],
    "folded": { /* the top-level folded of net-worth §8.1 */ },
    "byCustodyMode": [ /* custody-mode-grouping R4 */ ]
  },
  "updatedBy": { "id": "<user publicId>", "name": "Alex Adviser" },
  "updatedAt": "2026-12-28T02:09:30Z",
  "rowVersion": "<base64>"
}
```

The item of a Customer with no fact find is the first block of §1.1.

The Customer's own item, `GET /users/me/fact-find`, is the staff item without `updatedBy` and `rowVersion`.

### 8.2 Errors

All refusals are ordinary validation (400 with `errors`), except the stale row version. No `code` or `target` of [api-design.md](../api-design.md) §4.1 is added.

| Case | Answer |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| A SystemAdmin or a Customer on a `/users/customers/…/fact-find` route; a ComplianceOfficer on the `PUT` | 403 |
| A caller of a disabled Tenant | 403 |
| A Customer of another Tenant; a Customer not assigned to the calling Adviser; an id that is not a Customer; an unknown id | 404, not 403 |
| `GET /users/me/fact-find` by a caller who is not a Customer | 404 |
| A part without `statedOn`, or with a day that is no day, before 1900-01-01 or after the day after the current UTC day | 400 at the key of the part: `errors.Situation`, `errors.Needs`, `errors.Experience`, `errors.Goals` |
| A situation with no line, no savings per year and no note | 400 `errors.Situation` |
| A line with no kind or an unknown one, no name, a name longer than 100 characters, an amount that is 0, negative, with more than 4 decimal places or too large, no currency or a currency that is not enabled; a 51st line | 400 `errors.Lines` |
| Savings per year with a negative amount, more than 4 decimal places, no amount or no currency; a currency that is not enabled | 400 `errors.SavingsPerYear` |
| A note longer than 2,000 characters | 400 `errors.Note` |
| `needs` or `experience` with no text, or a text longer than 2,000 characters | 400 `errors.Needs` / `errors.Experience` |
| `goals` with no item or a 21st; a goal with no name, a name longer than 100 characters, no importance or an unknown one, an amount that is 0, negative, with more than 4 decimal places or without a currency, a currency that is not enabled, a target date that is no day or outside 1900-01-01 to 2200-12-31; an `id` that is not a goal of this fact find; the same `id` twice | 400 `errors.Goals` |
| `tenantId`, `customerId`, `version`, `missing`, `totals`, `netWorth`, or any field this spec does not name | 400 |
| `rowVersion` not in the body | 400 `errors.RowVersion` |
| A stale `rowVersion`; `null` when a fact find exists; a value when none exists | 409 `stale_row_version` |

No message repeats a value that was sent (R30). An incomplete fact find is not an error (R20).

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these rules.

---

## 9. UI

None in this slice. The pages are four portal specs of AD6, all accepted and landed 2026-12-23: [adviser-portal-advice.md](../adviser-portal/adviser-portal-advice.md) (the tab Advice with the fact find and the risk profile), [adviser-portal-advice-records.md](../adviser-portal/adviser-portal-advice-records.md) (the advice records and the advice of an assignment), [customer-portal-advice.md](../customer-portal/customer-portal-advice.md) (what the Customer reads) and [back-office-advice.md](../backoffice/back-office-advice.md) (the risk questionnaire and the advice settings of a Tenant). A firm writes and reads a fact find on the tab Advice, and the Customer reads their own on the page Advice of the Customer Portal.

### 9.1 Seeds and hosting

- No change to `webapi --seed-demo`, `TestSeed`, the Development smoke seed or the rich seed. No seeded Customer gets a fact find in this slice (point 19). The rich seed gives its Customers fact finds with the pages (rich-demo-seed R39; accepted and landed 2026-12-23).
- The script of §6 runs with the schema applicator on the next start of `webapi` or `worker`. Every Customer that exists has no fact find.
- No setting, no AppHost resource, no secret. The simulator does not change.
- The showcase holds no fact find after this slice. Nothing stops a person who is signed in there from typing the income of a real person into one, as nothing stops them from typing real particulars into a due diligence record (due-diligence-records §9.1).

---

## 10. Tests

The tests are the executable form of §4; §12 says where each part is tested. The feature partition is `FactFinds`. The functional fixtures are `[Parallelizable]`. There is no test of the simulator or of a portal: neither changes.

---

## 11. Locked in this spec

No new ADR.

| Item | Lock |
| --- | --- |
| The fact find | At most one per Customer, created by the first write, never deleted; the same for a person, a company and a trust |
| Its shape | A fact find has versions; a version has four parts, each with a stated day; a goal is a thing of the fact find with an id, and a version says what it is |
| In this slice | One version, the working version; every write replaces it |
| Kept by use | A version that a given advice record rests on is kept, and the next write starts a new one (advice-records R28; accepted and landed 2026-12-23) |
| Financial situation | Lines of four kinds with a name, an amount and a currency; savings per year; a note |
| Needs, experience | A text each |
| Goals | 1 to 20, each with a name and an importance, and an amount and a target date when given |
| Worked out at the read | `missing` (three names), `totals` (per currency, not folded), `netWorth` (the net worth read of the moment) |
| Who | The Customer permissions of today to write; those and `due-diligence.manage` to read; the Customer reads all of their own |
| The write | The whole document by `PUT`, with the row version of the fact find |
| The due diligence record | A record of its own beside it; nothing copied either way |
| Elsewhere | Returned by three routes and nothing else; in no log |
| Script | One: five tables |
| Permissions, problem codes, events, settings, ports, jobs, pages, seeds | None |

### What was read for this spec

Read on 2026-12-22 from the local copies in `laws/`. The platform records; the adviser decides what a piece of advice needs (roadmap P1).

| What this spec does | What was read |
| --- | --- |
| A record of the Customer's circumstances; the three names of `missing` (R4, R19) | Code of Professional Conduct for Financial Advice Services, version 2, standard 3 and its commentary, in full: advice must be suitable "having regard to the nature and scope of the financial advice", which should include reasonable grounds in relation to "the client's circumstances that are relevant to the financial advice, such as their financial situation, needs, goals, and risk tolerance" |
| Few fields, and complete that refuses nothing (R13, R20) | The same commentary: "Depending on the nature and scope of the financial advice, a detailed analysis of the client's circumstances may be required or it may be reasonable to make assumptions about the client's circumstances based on particular characteristics of the client" |
| The Customer reads all of it (R27) | Standard 4 and its commentary, in full: the client understands the advice well enough to decide, among other things, "whether the financial advice is based on valid assumptions about the client's circumstances" |
| Few readers, no log, nothing elsewhere, a record apart from due diligence (R1, R8, R29, R30) | Standard 5 and its commentary, in full: client information is "all information about the client that is collected or held", used only to give the advice, for a directly related purpose, as the law requires or permits, or as the client agreed; "only authorised personnel of the financial advice provider have access". Privacy Act 2020 as at 8 October 2026, principle 5 |
| No field beyond what advice reads (R13) | Privacy Act 2020, principle 1: personal information is collected only when it is necessary for a lawful purpose of the agency |
| What a write replaced is not kept; nothing is deleted (R4, R32) | Standard 5: client information is "retained only for as long as it is required". Privacy Act, principle 9. FMA, "Standard Conditions for full financial advice provider licences" (November 2020), condition 1, in full: records are kept at least 7 years from the latest of four days, one of them "the date any later record is made that refers to or relies upon information in the record". The end of that time is kyc-roadmap KY16 (roadmap Q14) |
| A stated day and who last wrote (R7, R32) | Condition 1: records are created "in a timely manner" and kept in a form "that ensures the integrity of the information" |
| A fact find at all, and its name (R4) | FMA, "Self-assessment tool: Record keeping", in full: a client file shows "the information you received from the client and the recommendations made". FMA, information sheet "Monitoring of licensed Financial Advice Providers" (updated February 2024), in full: the regulator may retain "client 'fact finds' and written explanations of the advice or service provided". This is the one place where a source says "fact find" |
| Goals, needs and the situation as separate things (R6) | FMA, "Financial Advice Provider Monitoring Insights" (30 May 2024), the sections "Suitability of advice" and "Record keeping", read again: findings of recommendations "not in line with the client's needs or goals", of advisers who "made assumptions about affordability due to a client's age", and of a good record that captured "key changes to client circumstances" |

Not read:

- **The Financial Markets Conduct Act 2013** (roadmap §11.1; read since, below). What this spec would take from it, and does not: the Code says that in it "client" means a retail client, and what makes a client retail or wholesale is in the Act. This spec gives every Customer the same fact find and leaves the question to AD16. The duties of the Act that the Code names (sections 431I to 431M and 431Q, as the Code and the Regulations give them) are about giving advice, which starts in AD4.
- The FMA guidance on record keeping for financial advice providers, which the monitoring insights report points to. Not held at the acceptance; read since, below.
- Principle 7 of the Privacy Act, on correction, and Part 4 of that Act, which principle 6 is subject to. Principle 6 was read: a person is entitled to their own information on request. R27 does not rest on it; a formal request is the firm's.
- Whether the Code has a version after version 2, and whether the Regulations changed after 1 July 2026. Not checked.

Read after the acceptance, on 2026-12-22, for the roadmap (its S9 to S11). No rule of this spec changes:

- The Financial Markets Conduct Act 2013 as at 2 November 2026, sections 431A to 431U among others. The duties are about giving advice, as this spec assumed. Section 431C(1)(c) describes an investment plan as resting on "an analysis of the person's current and future overall financial situation (including investment needs)" and "the identification of the person's investment goals", which are the parts of this fact find. A wholesale client is owed some of the duties too, which is a matter for AD4 and AD16.
- The FMA information sheet "Record keeping for financial advice providers" (May 2022). It asks for the details of the person and the information received from them. It names no field.
- The FMA guidance on reasonable grounds for financial advice (February 2023). Among the circumstances an adviser considers it names the portfolio the client has, the needs, the goals and the risk tolerance. The first is the net worth beside the fact find (R22); the last is AD2.

Nothing read says what a fact find must hold, in fields. The parts of this spec are a reading of "financial situation, needs, goals", and the fields are a choice.

### Points confirmed

Each point states the recommendation, written into the rules above, and the alternative. All twenty were confirmed as recommended on 2026-12-22, with the acceptance.

1. **This spec without the Act** (the header; roadmap §9, §11.1). Recommended: accept AD1 without it. No rule here rests on a section of the Act, and what was read says what a fact find is for. The Act is read before AD4, which is where advice is given, and before AD7. Alternative: this spec waits until a person has downloaded the Act into `laws/manual_download/` and it has been read, as the roadmap says; then nothing is accepted on a second-hand account, at the cost of a wait for a text that is unlikely to change a field.
2. **A fact find has versions, kept by use** (R5; the item's "Also decide", roadmap P2). Recommended: five tables now, one working version in this slice, and AD4 keeps a version when an advice record rests on it. Alternative: one row per Customer with its lines, and AD4 copies the content into a snapshot of its own; it is smaller today and leaves two sets of the same columns later. Or a new version on every write, which is a history of typing errors with personal information in it, kept longer than it is needed.
3. **Four parts, each with the day the Customer said it** (R6, R7). Recommended: the roadmap asks for "the day the Customer said it", and an Adviser learns the situation and the goals on different days; AD10 can then say that one part is old. Alternative: one day for the whole fact find, which is simpler and wrong as soon as one part is added later; or a day on each line and each goal, which is more than a person will keep true.
4. **Few fields** (R9 to R15; the item's "Also decide"). Recommended: lines and texts. The situation is lines with a free name, and everything else is words. Alternative: fields for an occupation, dependants, employment, a tax rate, insurance and so on, as a paper fact find has; it suits one kind of advice, and each field is personal information that nothing reads.
5. **Income and spending are for a year** (R9). Recommended: one unit and no arithmetic, as the expected deposits of the due diligence record are for a year. Alternative: a period on each line (week, fortnight, month, year) and a sum for a year worked out by the platform, which needs a rule for weeks in a year.
6. **A line is in any enabled currency, and nothing is folded** (R9, R21; the item's "Also decide"). Recommended: per-currency sums only. For most Customers every line is in the reporting currency and the sums are the answer. A fold of four sums has the three states of each rate (valuation-history R10), and nothing reads a folded figure until AD9. Alternative: fold `totals` into the Tenant's reporting currency as net worth is, so that a page shows one figure beside the folded net worth.
7. **`savingsPerYear` is a fact of the fact find** (R11). Recommended: the roadmap's example has "able to add $6,000 a year" in the fact find, and the projection of AD9 needs contributions. How much goes to which goal is advice, so the figure is one total and not a field of a goal. Alternative: no such field until AD9 says what it needs; an Adviser writes it in the note until then.
8. **Lines are for what is not an account, and nothing checks it** (R10; roadmap Q13). Recommended: as the roadmap. Alternative: a line may name an External account so that the platform can leave one of the two out, which is a link to keep true for little gain.
9. **The net worth is in the read** (R22; roadmap P8, "The read shows the net worth of the platform beside it"). Recommended: one response with the facts and the figures of one moment, by the code of the net worth read. Alternative: the page calls the two reads; then this spec has no rule about net worth, and AD4 calls it when it keeps a snapshot.
10. **What a goal holds** (R16). Recommended: a name and an importance are required; an amount and a day are given when the Customer has them. "Retire at 65" is a goal before anyone has put a figure on it. Three levels of importance, in words. Alternative: all four required, which the roadmap's own example would fail; or a rank by number, which asks for an order the Customer may not have.
11. **The amount of a goal is in today's money** (R18). Recommended: it is how a person states a goal, and the form of the Regulations for a projection is in today's dollars (roadmap §2, P7). The meaning is fixed now because amounts are stored from now. Alternative: the amount is in the money of the target day, which nobody can state without assuming inflation.
12. **A goal has an id from this slice on** (R17). Recommended: AD9 projects a goal and AD4 may name one, and an id that is added later cannot say which stored goal a renamed one was. The cost is two tables for goals. Alternative: goals are rows of a version with no identity until an item needs one.
13. **`missing` is three names, and complete refuses nothing** (R19, R20). Recommended: the three circumstances the Code names that this slice holds; experience is asked and never counted. Alternative: no `missing` at all, since nothing prescribes a fact find; or experience as a fourth name.
14. **No new permission** (R1; roadmap Q4). Recommended: the roadmap's item says "a sub-resource of a Customer, as the due diligence record is", and its AD4 lists the permissions among what it amends. So the writers hold the Customer permissions, and a ComplianceOfficer reads with `due-diligence.manage`, the name under which the role reads a Customer today. The cost: a permission named after due diligence opens an advice read, which sits badly with the roadmap's P3; and compliance-role R10 gains a route. Alternative: two permissions for the direction now, `advice.manage` and `advice.read`, the second held by the ComplianceOfficer too; it is cleaner, and it fixes names before AD4 knows which actions need one.
15. **One `PUT` of the whole document** (R25). Recommended: one form, one row version, as the due diligence record and the tax profile. Alternative: a route per part, so that two people can write two parts at once, with a row version each.
16. **The Customer reads everything but who wrote it** (R27; roadmap P4, Q11). Recommended: as the roadmap; the note of the situation is part of what the Customer said and is shown. Alternative: the Customer also reads the name of the person who wrote; or the note is the firm's and hidden, which would make it an internal note that Q11 asks to keep apart.
17. **The same fact find for a company or a trust** (R4; roadmap Q16). Recommended: the four parts fit an entity as text and lines, and the fact find does not read the kind of holder. Alternative: a fact find only for a Customer whose record says `Individual`, which makes one record depend on the other (roadmap P3).
18. **Nothing is kept of what a write replaced** (R32). Recommended: as the due diligence record before its approval (due-diligence-records R30). Alternative: a row per write.
19. **No seed gets a fact find** (§9.1; roadmap P10). Recommended: a fact find with no page shows nothing in Development; the rich seed gets its fact finds with the pages (AD6), or with AD4 if that lands first. Alternative: the rich seed gives some Customers a fact find now, so that the next items start with data.
20. **The routes and the name** (§8). Recommended: `/users/customers/{customerId}/fact-find` and `/users/me/fact-find`, a sub-resource as the roadmap says, and "fact find" as the regulator's own word. Both BFFs proxy the prefix. Alternative: a namespace `/advice/…`, which AD4 may want for a list of the firm's advice records and can add then.

Four glossary terms are new, in [glossary.md](../glossary.md): **Fact find**, **Version (of a fact find)**, **Financial situation** and **Goal (of a Customer)**.

### Found while writing

- **"Client" is taken.** The glossary's row "Tenant / Firm / Client" uses the word for the firm, and *client money account* is the firm's trust account. The Code and the Regulations say "client" for the person who is advised. This spec says Customer everywhere, and quotes the sources as they are (roadmap Q15).
- **`due-diligence.manage` is on "no other" route.** compliance-role R10 lists the routes that take the name and says that it is on no other. R1 adds one, a read. The rule changes with the acceptance of this spec (§13).
- **A ComplianceOfficer already reads the net worth of a Customer**, through `accounts.read` (compliance-role R12). So `netWorth` in the read shows the role nothing new.
- **Liabilities of net worth are always empty.** No `Credit` account can be opened (function-plan §5.1). A page that shows the debts of the lines beside the net worth must not add the two up as if the net worth had counted debts.
- **Two figures are alike and are kept apart.** `expectedDeposits` of the due diligence record is what the firm expects to be paid in, and the monitoring rule `ExpectedDeposits` reads it (account-monitoring R11). `savingsPerYear` is what the Customer says they can put aside. R8 keeps the monitoring away from the second.
- **The fact find holds no age.** A projection to a retirement day reads the day of a goal. If AD9 needs the age itself, for example for an income to age 90, it says where it reads it; the date of birth is on the due diligence record, which roadmap P3 keeps apart.
- **A day typed as "today" in New Zealand is tomorrow in UTC for half the day.** The stated day takes the day after the current UTC day, as the typed days of the due diligence specs do.
- **The licence condition asks that retail clients consent to the regulator reading the records.** The platform records no such consent. It is the firm's arrangement, and it is named in §2 "Out".

### Found while building

- **Lines have no id, so a write reuses their rows.** The first line of a write takes the first stored row, and so on; extra lines are new rows, and rows that are left over are deleted. Nothing outside a version names a line.
- **The positions of the goals move.** A goal keeps its row across writes (R17), so a new order would break the unique key on the version and the position in the middle of a save. A write gives the goals a run of positions that no stored row has: from 0 when it is free, else after the highest one. The order is what counts; no read returns a position.
- **The order of the checks of a write.** The shape of the body, the Customer (404), the row version (409), then the ids of the goals (400). A caller with a stale read hears that, and not that a goal is unknown. Two first writes at once store one fact find, and the other answers 409.
- **The rules are asked in one place.** `FactFindContent.Refusals()` holds the shape of the four parts with every message. The validator reports what it returns and adds what needs the clock or the catalog: a stated day that is too late, a currency that is not enabled, and a target date that is no day. `FactFind.Record` throws on the same refusals.
- **The messages the rules leave to the builder** are the constants of `FactFindContent`, and `RowVersion is required; send null while the customer has no fact find.` Each names the field and the rule. A message stands once at its key, however many lines or goals break the rule, and does not say which.
- **A value of the wrong JSON type**, for example a word as an amount, is refused by the binding: 400 with no `errors`, and with nothing of the value in the answer or the log.
- **The read loads the lines in a query of their own.** One query for the lines and the goals would return each line once per goal, with the texts of the version on every row.
- **Tests that passed from the start:** the privacy tests of R8 and R28 to R30, as the command was a class with its own `ToString` from its first commit. They were seen to fail with a text put into that `ToString`, which was then taken out. The role table test of R22 passed too: it holds an assumption and adds no rule.

Still open, not this slice:

- The risk profile (AD2) has its spec, [risk-profiles.md](risk-profiles.md) (accepted and landed 2026-12-22): time horizon and capacity for loss are capacity questions of the questionnaire
- The pages (AD6). The review of advice (AD10) has its spec: [advice-review.md](advice-review.md) (accepted and landed 2026-12-24). The projection of a goal (AD9) has its spec: [goal-projections.md](goal-projections.md) (accepted and landed 2026-12-23). What a portfolio is for (AD3) and the advice record that keeps a version (AD4) have their specs: [portfolio-purpose.md](portfolio-purpose.md), and [advice-records.md](advice-records.md) (accepted and landed 2026-12-23)
- Reading the Act, before the spec of AD4 at the latest (point 1)
- A fold of the totals into the reporting currency (point 6)
- Permissions of the advice direction (point 14): decided by [advice-records.md](advice-records.md) R2, `advice.read` and `advice.manage` (accepted and landed 2026-12-23)
- A list or a mark of the Customers without a fact find
- A fact find for two people
- A write by the Customer (AD11)
- Seeded fact finds (point 19)
- A rule for the whole request log ([known issue](../known-issues/request-log-prints-record-requests.md))

---

## 12. Where the code and its tests are

| Part | Code | Tests |
| --- | --- | --- |
| The fact find, its version, its parts and the ids of its goals (R4 to R6, R9, R11, R12, R14 to R17) | `src/Domain/Entities/FactFind.cs`, `FactFindVersion.cs`, `FactFindLine.cs`, `FactFindGoal.cs`, `FactFindGoalStatement.cs`; `src/Domain/FactFinds/FactFindContent.cs`, `FactFindRefusal.cs`; `src/Domain/Enums/FactFindLineKind.cs`, `GoalImportance.cs`, `FactFindPart.cs` | unit `FactFinds/FactFindTests.cs`, `FactFindVersionTests.cs` |
| What is missing, and the totals (R19 to R21) | `FactFind.Missing()`, `FactFind.Totals()`; `src/Domain/FactFinds/FactFindTotal.cs` | unit `FactFinds/FactFindMissingAndTotalsTests.cs` |
| The script (§6) | `database/schema/0094_fact_finds.sql`; `src/Infrastructure/Data/Configurations/FactFindConfiguration.cs` | integration `AppliedSchema/FactFindsSchemaTests.cs`, `TenantCompositeKeysSchemaTests.cs` |
| The staff read (R1, R23, R24) | `src/Application/FactFinds/GetCustomerFactFind.cs`, `FactFindReader.cs`, `FactFindDto.cs`; `src/Web/Endpoints/FactFinds.cs` | functional `FactFinds/GetCustomerFactFindTests.cs` |
| The write (R2, R3, R7, R25, R26) | `src/Application/FactFinds/SaveCustomerFactFind.cs`; `src/Web/Endpoints/FactFinds.cs` | unit `FactFinds/SaveCustomerFactFindValidatorTests.cs`; functional `FactFinds/SaveCustomerFactFindTests.cs` |
| The Customer's own read (R27) | `src/Application/FactFinds/GetMyFactFind.cs`; `src/Web/Endpoints/Users.cs` | functional `FactFinds/GetMyFactFindTests.cs` |
| Net worth beside it (R10, R22) | the two queries, with `NetWorthReader` | unit `Common/Security/RolePermissionsTests.cs`; functional `FactFinds/FactFindNetWorthTests.cs` |
| Privacy (R8, R28 to R30) | the `ToString()` of `SaveCustomerFactFindCommand` | functional `FactFinds/FactFindPrivacyTests.cs` |

---

## 13. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-12-22), and the rows marked "with the code" when it landed on the same day. Each changed rule says that it is accepted and landed.

| Doc | Change |
| --- | --- |
| [advice-roadmap.md](../roadmaps/advice-roadmap.md) | §9 row 1: accepted. AD1: its spec and what it decided. §8: Q4, Q10, Q11, Q13, Q15 and Q16 are written as rules, with the rule ids. §9 and §11.1: what point 1 decided about the Act. With the code: §1.1 and §3, what the platform holds |
| [customers.md](customers.md) | "What belongs to a Customer besides the person": a new entry, the fact find, with its three routes, who writes and what the Customer reads. §8: the sub-resource. History row |
| [compliance-role.md](compliance-role.md) | R10: `due-diligence.manage` is a third name on `GET /users/customers/{customerId}/fact-find`, and not on its `PUT`. History row |
| [net-worth.md](net-worth.md) | R3: the fields `asOf`, `currencies`, `folded` and `byCustodyMode` of the Customer read are also returned by the fact find reads (R22). History row |
| [due-diligence-records.md](due-diligence-records.md), [due-diligence-file-and-register.md](due-diligence-file-and-register.md), [due-diligence-reliance.md](due-diligence-reliance.md), [account-monitoring.md](account-monitoring.md) | None. Checked at acceptance: no read, file, register or rule of them takes anything of a fact find (R8) |
| [bff-adviser-portal.md](bff-adviser-portal.md), [bff-customer-portal.md](bff-customer-portal.md) | The route tables: the new routes under the prefix `/users`, with "no page calls it yet" |
| [customer-portal.md](../customer-portal/customer-portal.md), [adviser-portal.md](../adviser-portal/adviser-portal.md) | None. Checked at acceptance: no page reads or writes a fact find before AD6 |
| [api-design.md](../api-design.md) | §6: the Customers row gains the sub-resource. §7.4: the three routes, the item, the 400 and 409 cases. §3.1: no row changes; the owner note of `due-diligence.manage` names the read. Change log |
| [domain-model.md](../domain-model.md) | A new section §8.42: `FactFind`, its version, its lines, its goals and the enums. Change log |
| [database-design.md](../database-design.md) | §9: the script, not written yet. A new section §11.38 for the five tables. Change log |
| [glossary.md](../glossary.md) | The four terms: accepted, not landed. "Customer": has at most one fact find. "Tenant / Firm / Client": the "client" of the code of conduct is a Customer. "Net worth": also shown beside a fact find |
| `laws/INDEX.md` (not in the repository) | "Missing": the Act was not read for AD1 and is needed before AD4. Held and read since 2026-12-22 |
| [function-plan.md](../function-plan.md) §7 | The row "Advice documents / SoA": the spec of the fact find is accepted and not built. With the code: §3, what is built |
| [future-plans.md](../future-plans.md) §14 | AD1 has a spec and its state |
| [features/README.md](README.md), [README.md](../README.md), [index.md](../index.md) | Status: AD1 accepted, not landed. "Current work" of the README names this spec as open |
| [known-issues/request-log-prints-record-requests.md](../known-issues/request-log-prints-record-requests.md) | The command of this spec among those that print no value |

---

## 14. History

| Date | Change |
| --- | --- |
| 2026-12-22 | Accepted. The twenty points of §11 confirmed as recommended; the docs of §13 changed |
| 2026-12-22 | Landed as written. No rule changed. "Found while building" added to §11. §10 says what is tested and §12 where; the test plan and the suggested commits they held are gone |
| 2026-12-22 | [risk-profiles.md](risk-profiles.md): §2 "Out" and "Still open" name the spec of the risk profile, which answers whether time horizon and capacity for loss are facts or questions. R19 and every other rule are as they were. Accepted, not landed |
| 2026-12-22 | [risk-profiles.md](risk-profiles.md) | Landed as written. No rule changed |
| 2026-12-23 | [advice-records.md](advice-records.md): R1 and §8, the routes take `advice.read` and `advice.manage`. R5, R17, R25, §5, §6: a version that a given advice record rests on is kept, and the next write starts a new one. R23, R27: `kept` and `versions`. A new rule R34 and two routes for a version by its number. §11: a lock row, and two points of "Still open" have a spec. Accepted, not landed |
| 2026-12-23 | [adviser-portal-advice.md](../adviser-portal/adviser-portal-advice.md), [customer-portal-advice.md](../customer-portal/customer-portal-advice.md): §9 names the portal specs of the pages, and §9.1 the rich seed. No rule changed. Accepted, not landed |
| 2026-12-23 | [advice-records.md](advice-records.md): landed. R17 says more than it did: the row of a goal that advice in preparation names stays too |
| 2026-12-23 | [adviser-portal-advice.md](../adviser-portal/adviser-portal-advice.md): the tab Advice landed, and with it the rich seed of §9.1. No rule changed |
| 2026-12-23 | [customer-portal-advice.md](../customer-portal/customer-portal-advice.md): the Customer's page landed. No rule changed |
| 2026-12-23 | [goal-projections.md](goal-projections.md): R11, R17 and R18 name the goal projection, which names a goal by its id, keeps its row and compares its amount. §2 and "Still open": the projection has a spec, and a goal as an income is still open. No rule of a write changed for a goal that no advice names. Accepted, not landed |
| 2026-12-23 | [goal-projections.md](goal-projections.md): landed. No rule changed |
| 2026-12-24 | [advice-review.md](advice-review.md): R5, a version that a no-new-advice decision looked at is kept too. §2 "Out" and "Still open": the review of advice has a spec, and a write after advice may raise a reason. No rule of a write or a read changed. Accepted, not landed |
| 2026-12-24 | [advice-review.md](advice-review.md): landed. No rule changed |
| 2026-12-24 | R29 names what else gives the content of a fact find since the advice record and the advice document landed. No behaviour changed |
