---
title: "Disclosure for advice"
status: accepted
language: en
owner: ""
created: 2026-12-23
last_updated: 2026-12-24
related:
  - ../roadmaps/advice-roadmap.md
  - ../roadmaps/kyc-roadmap.md
  - ../roadmaps/custodial-roadmap.md
  - ../function-plan.md
  - ../future-plans.md
  - advice-records.md
  - advice-assignments.md
  - advice-document.md
  - fact-finds.md
  - risk-profiles.md
  - tenants.md
  - advisers.md
  - tenant-admins.md
  - customers.md
  - compliance-role.md
  - advisory-fee-accrual.md
  - trade-fees.md
  - customer-statement.md
  - bff-adviser-portal.md
  - bff-customer-portal.md
  - ../adviser-portal/adviser-portal-advice-records.md
  - ../customer-portal/customer-portal-advice.md
  - ../backoffice/back-office-advice.md
  - ../adr/0013-roles-authorization-single-user-table.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../glossary.md
  - ../known-issues/request-log-prints-record-requests.md
---

# Disclosure for advice

Item **AD7** of [advice-roadmap.md](../roadmaps/advice-roadmap.md), step 7 of its §9: "disclosure". It writes the roadmap's **Q6**, **Q4** and **Q11** as rules as far as they concern disclosure, adds the acknowledgement that its §8.1 leaves to this item (the row of Q12), and answers the four points of the item's "Also decide". It builds on [advice-records.md](advice-records.md) (AD4; accepted and landed 2026-12-23), whose give it may stop.

Today the platform holds what a firm advised a Customer and what the advice rested on. Nothing says what the firm told the Customer about itself: which products it advises on, what limits its advice, what the advice costs, which conflicts of interest it has, how to complain, and which duties bind it. The regulations prescribe that information, and the times at which a Customer is given it. The lines a document prints about the firm are a name, an address, a contact and one free line (tenants R24).

This slice adds five things.

- The **disclosure statement** of a firm: the firm's own texts in seven sections, in versions that never change. A person of the firm says, at each write, which sections the new version changes materially.
- The **adviser statement** of an Adviser: whether the person is a financial adviser, and any reliability event, in versions too.
- The **disclosure lines** of a Customer: one line each time a person of the firm gave the Customer disclosure, with the day, the channel, the sections, the versions, and the Customer's acknowledgement when there is one.
- What a Customer **has and has not been given**, worked out from the lines: each section reads `NotGiven`, `Given` or `Changed`, and each of the two stages of the regulations reads `Complete` or `Incomplete`.
- A **setting** of the Tenant, off to start. While it is on, an advice record is given only when the disclosure of the first stage was complete on the day of the advice. With it off the platform marks the record and stops nothing.

A SystemAdmin writes the disclosure statement with the firm. A TenantAdmin writes the adviser statement of an Adviser. The Customer's Adviser or a TenantAdmin records a line. A ComplianceOfficer reads. The Customer reads what they were given.

It gives no disclosure by itself: the platform sends nothing, and a person records what a person gave. It makes no document (AD8), keeps no complaint (AD14) and has no page.

New: the tables `DisclosureStatementVersions`, `DisclosureStatementSections`, `AdviserStatementVersions`, `DisclosureLines` and `DisclosureLineSections`, one column on `Tenants` and one on `AdviceRecords` (one script); fourteen routes (§8); fields on the tenant item and on the item and the lists of an advice record; one problem code, `disclosure_required`; four glossary terms. No permission, domain event, outbox event, port, job or AppHost resource. No change to a portal, a BFF allow-list, a report, a seed or the simulator.

**Status is `accepted` (2026-12-23), landed 2026-12-23.** It is a build contract. Where the code and its tests are: §12. The twenty-four points of §11 were confirmed as recommended on 2026-12-23. The docs listed in §13 were changed with the acceptance, and the parts marked "with the code" when it landed. What building it found is in §11, "Found while building". It names the give, the item and the tables of [advice-records.md](advice-records.md), which has landed.

Nothing in this spec claims that a text of a disclosure statement holds what the regulations ask for, that a Customer who reads `Complete` was given disclosure in time, or that a firm which turns the setting on meets the Financial Markets Conduct Act 2013 or its regulations (roadmap P1, P6). A state says what people of the firm wrote and recorded.

---

## 1. Summary

| | Today | After this slice |
| --- | --- | --- |
| What a firm tells a Customer about itself | Four lines for a document (firm details) | A **disclosure statement**: seven sections of the firm's own text (R5, R6) |
| A change of that text | — | A new **version**. A person says which sections it changes materially (R8, R9) |
| The fees of advice in the statement | — | A text, and beside it the advisory fee schedules of the day, which are read and not typed (R12) |
| What a firm says of an Adviser | A name | An **adviser statement**: whether the person is a financial adviser, and any reliability event (R13) |
| That a Customer was given disclosure | Not held | A **disclosure line**: the day, the channel, whether in writing, the sections and the versions (R17, R18) |
| The Customer's acknowledgement | Not held | Added to a line once, by a person of the firm (R21) |
| A line recorded by mistake | — | Is withdrawn with a note, and kept (R22) |
| What a Customer has been given | Nobody can say | Each section reads `NotGiven`, `Given` or `Changed`; each stage reads `Complete` or `Incomplete` (R25 to R27) |
| An advice record and disclosure | Not related | The record says whether the disclosure of the first stage was complete. A given record keeps what was worked out (R31, R34) |
| A firm that gives advice only after its disclosure | — | Turns the setting on. A give then needs a complete first stage on the day of the advice; else 400 `disclosure_required` (R30, R32) |
| The advice records that exist when the setting is turned on | — | Stay as they are (R33) |
| Who writes | — | A SystemAdmin the statement, a TenantAdmin the adviser statement, a holder of `advice.manage` a line (R1, R2) |
| Who reads | — | A holder of `advice.read`; the Customer the lines of their own, with the texts as they were given (R1, R38) |

The rule that distinguishes this slice: the firm writes, a person gives, and the platform counts. The platform writes no word of a disclosure, sends nothing to a Customer, and does not judge whether a change matters. It compares two numbers, the version a Customer was given and the version in which a person said a section last changed materially, and it says what follows.

### 1.1 Worked example

The firm and the Customer of [advice-records.md](advice-records.md) §1.1: Riley Chen, of the Adviser Alex Adviser. Every text below is invented for the example and is not a text to copy.

On 2026-12-21 a SystemAdmin writes the firm's first disclosure statement, `PUT /tenants/{tenantId}/disclosure-statement`:

```json
{
  "replaces": 0,
  "sections": [
    { "section": "Products", "text": "We give advice on our own model portfolios of listed shares and funds, held in an account with us. We give no advice on the products of another provider." },
    { "section": "Limits", "text": "We give no advice on insurance, loans, KiwiSaver funds or property." },
    { "section": "Fees", "text": "We charge no fee for the advice itself. If you open an account with us you pay our advisory fee on the value of the account, taken from the account each month at the rates shown with this statement, and a fee on each trade." },
    { "section": "Conflicts", "text": "We earn our advisory fee only on money that is held with us, so we gain when you invest with us. Our advisers are paid a salary and no commission. A second person of our firm reads a sample of the advice of each adviser every quarter." },
    { "section": "Complaints", "text": "Tell your adviser, or write to complaints@firm.example. We answer within 2 working days. If we cannot settle your complaint, you can take it free of charge to the Example Dispute Resolution Scheme, which is independent of us: 0800 000 000." },
    { "section": "Duties", "text": "We and our advisers must meet the standards of competence of the code of conduct, put your interests first, exercise care, diligence and skill, and meet the standards of ethical behaviour, conduct and client care of the code." }
  ],
  "materialChanges": [],
  "changeNote": null
}
```

→ 204. The statement has version 1. The section `Reliability` has no text: the firm states no reliability event.

On the same day a TenantAdmin writes the adviser statement of Alex Adviser, `PUT /users/advisers/{id}/adviser-statement` with `{ "replaces": 0, "financialAdviser": true, "reliability": null, "material": true }` → 204, version 1.

On 2026-12-23 Alex meets Riley, explains what the advice will cover, and emails the firm's disclosure. Alex records it, `POST /users/customers/{customerId}/disclosures`:

```json
{
  "givenOn": "2026-12-23",
  "channel": "Email",
  "inWriting": true,
  "statementVersion": 1,
  "sections": ["Products", "Limits", "Fees", "Conflicts"],
  "adviserId": "<the id of Alex Adviser>",
  "adviserVersion": 1,
  "note": null
}
```

→ 201 `{ "id": "…" }`. `GET /users/customers/{customerId}/disclosures` now says `"natureAndScope": "Complete"` and `"advice": "Incomplete"`: `Complaints` and `Duties` read `NotGiven`.

On 2026-12-24 Riley answers the email: "Received, thank you." Alex records it, `POST …/disclosures/{disclosureId}/acknowledgement` with `{ "acknowledgedOn": "2026-12-24", "channel": "Email", "note": null }` → 204.

On 2026-12-29 Alex gives the advice record of advice-records §1.1, and in the same email the two sections of the second stage. Alex records a second line with `"sections": ["Complaints", "Duties"]`. Both stages now read `Complete`.

| Who asks | Request | Answer |
| --- | --- | --- |
| Alex | The read of Riley's advice record, before the give | The record has `"disclosure": { "natureAndScope": "Complete" }` (R31) |
| Alex, for a Customer with no line; the firm's setting is off | `give` on an advice record | 204. The given record keeps `"natureAndScope": "Incomplete"`. Nothing is refused (R32, R34) |
| A SystemAdmin | `PUT /tenants/{id}` with `"disclosure": { "adviceNeedsDisclosure": true }` | 204. No advice record that exists changes (R30, R33) |
| Alex, for that Customer, with the setting on | The read of a record in preparation; then `give` | `missing` holds `Disclosure`. The give → 400 `disclosure_required`, with a detail that names the sections (R32) |
| Alex | A line for that Customer with the four sections and the adviser statement, dated the day after the advice; then `give` with the day of the advice | 201; 400 `disclosure_required`: the disclosure was given after the day of the advice (R29, R32) |
| A SystemAdmin, on 2027-03-10 | A new version of the statement with a new text of `Fees`, `"materialChanges": ["Fees"]` and `"changeNote": "Our advisory fee on the first $500,000 rises from 1.00 % to 1.10 % a year from 1 April 2027."` | 204, version 2. Riley's read now says `Changed` for `Fees`, and `"natureAndScope": "Incomplete"` (R9, R25) |
| A SystemAdmin, on the same day | A version 3 that corrects a spelling in `Limits`, with `"materialChanges": []` | 204. `Limits` still reads `Given` for Riley: the person said that the change is not material (R9) |
| Alex, at the review of 2027-11-04, with the setting on | `give` on the new advice record | 400 `disclosure_required`. Alex tells Riley about the new fee, records a line with `"sections": ["Fees"]` and `"statementVersion": 3`, and gives the record: 204 |
| A TenantAdmin | Reassigns Riley to another Adviser, whose adviser statement Riley was never given | Riley's read says `NotGiven` for the adviser statement, and `"natureAndScope": "Incomplete"` (R26) |
| A TenantAdmin, the day after | `give` on a record of advice that Alex gave Riley before the reassignment, with `adviserId` of Alex | 204. The state is that of Alex's statement on the day of the advice, `"natureAndScope": "Complete"`, and the record keeps Alex as the Adviser (R26, R32, R34; accepted and landed 2026-12-24) |
| Alex | A line with `"statementVersion": 3` and `"givenOn": "2026-12-23"` | 400 `errors.GivenOn`: version 3 was written on 2027-03-10 (R18) |
| Alex | A line with `"sections": ["Reliability"]` | 400 `errors.Sections`: that version has no text for it (R18) |
| Alex | `POST …/disclosures/{disclosureId}/withdraw` with a note, for a line recorded under the wrong Customer | 204. The line counts for nothing from then on, and the Customer does not read it (R22) |
| Riley, in the Customer Portal's session | `GET /users/me/disclosures/{disclosureId}` | 200: the day, the channel, the four texts as version 1 has them, the advisory fee rates of that day, that Alex Adviser is a financial adviser who gives advice on behalf of the firm, and the acknowledgement. No state, no note, no id of a person (R38) |
| Riley | `GET /users/customers/{customerId}/disclosures` | 403, as on every `/users/customers` route |
| Adviser B, who is not Riley's Adviser | The same route | 404 |
| A ComplianceOfficer of the Tenant | The same route; the statement | 200, 200. Every write → 403 |
| An Adviser | `PUT /tenants/{tenantId}/disclosure-statement`; `PUT /users/advisers/{id}/adviser-statement` | 403, 403 |
| Anyone | An assign, a rebalance, an order, a fact find, an assessment | As today. Nothing of this slice is in them |

What the example shows:

- **The firm writes once, and a person gives many times.** One statement serves every Customer. A line says which part of which version one Customer got.
- **A change counts when a person says it counts.** Version 2 makes `Fees` read `Changed` for every Customer who was given it before. Version 3 changes nothing for anyone.
- **Only what changed is given again.** Riley gets the new fee in 2027, and not the whole statement.
- **Off, it marks. On, it stops one route.** The setting changes what a give needs and nothing else.

---

## 2. Scope

**In**

- Domain: `DisclosureStatementVersion` with its sections; `AdviserStatementVersion`; `DisclosureLine` with its acknowledgement and its withdrawal; the state of a Customer's disclosure as a pure function of the versions, the lines and a day; the disclosure setting of a `Tenant` and the gate that reads it; the disclosure state that an `AdviceRecord` shows and keeps.
- Application: a new folder `src/Application/Disclosure/` with five commands and nine queries; `GiveAdviceRecord`, the reads and the lists of an advice record, and the tenant write, changed.
- Database: one script.
- HTTP: the fourteen routes of §8; fields on routes that exist.
- Tests: §10, with the cross-tenant 404 and the 404 of another Adviser's Customer.

**Out**

- Every page: the group "Disclosure" of the page Advice of a Tenant in the Back Office, the adviser statement on the Advisers page and the disclosure of a Customer on the tab Advice of the Adviser Portal, and what the Customer reads in the Customer Portal. They are three portal specs (§9, point 1).
- The firm's public page of regulation 229C. It is the firm's own Internet site (roadmap §7). The licence statement and the summary of licence conditions of Schedule 21A clause 4(1)(a) and (b) are for that page only, and the statement has no section for them (point 3).
- A document of the disclosure statement, as a PDF or a print. AD8 prints the sections of the second stage in the advice document, or says where they are.
- A disclosure that the platform gives: an email, a notice in the Customer Portal, or a line that the platform writes when a Customer opens a page (R3). The email port sends nothing today (reports-roadmap F1).
- A write by the Customer, and the Customer's own tick that they received the disclosure (AD11; roadmap P9).
- A copy of a file with a line, such as a signed acknowledgement or the email that was sent.
- A complaint, its register, and the information of regulation 229F given within 2 working days (AD14). The section `Complaints` holds the text that a firm would give.
- An adviser statement for a TenantAdmin, who may also give an advice record (point 9).
- Whether a person is registered as a financial adviser, a registration number, what the person is competent to advise on, and a nominated representative (AD15).
- Whether a Customer is a retail client or a wholesale client (AD16). The regulations apply to retail clients; the platform does not know who is one (R4).
- A gate on the second stage, and a check that the acknowledgement is there (points 12, 17).
- A list of the firm's Customers by the state of their disclosure, a count of them, and a review reason when the statement changes (AD10). AD10 has its spec and raises none: [advice-review.md](advice-review.md) (accepted and landed 2026-12-24). The list stays with the pages of disclosure.
- A notice to every Customer when a new version is written. The regulations ask for the change when the next advice is given (§11).
- An effective date of a version, and a version that is pending (point 4).
- A conflicts register of the firm, and a commission as a structured line with an amount. The section `Conflicts` is text.
- The trade fee schedule beside the statement. The text of `Fees` says that following advice costs fees (R12).
- An import of the disclosure that a firm gave before it used the platform (R18).
- A disclosure for a discretionary investment management service: the investment proposal and the client agreement (AD12).
- A delete of a line, a keep-until day, and the end of retention: kyc-roadmap KY16.

---

## 3. Stories

1. As a SystemAdmin I write the disclosure texts of a firm with the firm, section by section, and each write is a new version.
2. As a SystemAdmin I say which sections a new version changes materially, so that a correction of a spelling asks nothing of anyone.
3. As a TenantAdmin I state for each Adviser whether they are a financial adviser and whether a reliability event happened to them.
4. As an Adviser I read what my firm states about me.
5. As an Adviser I record that I gave a Customer the firm's disclosure: on which day, how, which sections of which version, and my own statement.
6. As an Adviser I record that the Customer acknowledged it, when they do.
7. As an Adviser I see, before I advise, what the Customer has not been given yet and what changed since they were given it.
8. As an Adviser I give a Customer only the section that changed, and the platform counts the rest as given.
9. As an Adviser I withdraw a line that I recorded under the wrong Customer.
10. As a firm that wants no advice given before its disclosure, I have the setting turned on, and from then a give without it is refused.
11. As a TenantAdmin I find the advice records that were given while the disclosure was incomplete.
12. As a ComplianceOfficer I read the statement, its versions and the lines of any Customer of my firm, and I change nothing.
13. As a Customer I read what I was given, as it was worded then, and that I acknowledged it.
14. As the firm I can show, years later, which words a Customer was given on which day, although the statement has changed since.
15. As the author of the next items I find the sections that the advice document prints (AD8) and a state to raise a reason from (AD10).

---

## 4. Rules

### 4.1 Access and common rules

| ID | Rule |
| --- | --- |
| R1 | **Access.** No new permission. `PUT /tenants/{tenantId}/disclosure-statement` takes `tenants.manage`. The two reads of a disclosure statement take `tenants.manage` or `advice.read`: a SystemAdmin names any Tenant, and every other caller reads the Tenant of their token, the id of another Tenant → 404, as on the risk questionnaire (risk-profiles R1). The three routes under `/users/advisers/{id}/adviser-statement` take `advisers.manage`, with the scope of the Adviser routes (advisers R17). `GET /users/me/adviser-statement` takes `users.me`. The reads under `/users/customers/{customerId}/disclosures` take `advice.read` and the writes `advice.manage`, with the scope of every `/users/customers` route (customers R17; compliance-role R11): a TenantAdmin and a ComplianceOfficer the Customers of the Tenant, an Adviser the Customers assigned to them. `GET /users/me/disclosures` and `GET /users/me/disclosures/{disclosureId}` take `users.me`. The setting is written with `tenants.manage` on the tenant routes. Missing or dead Bearer → 401, never 302. A Customer → 403 on every staff route; a ComplianceOfficer → 403 on every write; a SystemAdmin → 403 on the routes of a Customer's disclosures and of an adviser statement. A caller of a disabled Tenant → 403 (identity-auth §4.5). A Customer of another Tenant, a Customer who is not assigned to the calling Adviser, an id that is not a Customer or not an Adviser, and an unknown id → 404, not 403. A `{disclosureId}` that is not a line of that Customer → 404. Every `{id}` in a path and every JSON `id` is a PublicId. This is the roadmap's Q4 for disclosure. |
| R2 | **Who writes.** A SystemAdmin writes the disclosure statement, with the firm, as the risk questionnaire and the due diligence settings are written (roadmap Q6). A TenantAdmin writes the adviser statement of an Adviser, as a TenantAdmin writes every other field of an Adviser (advisers R1). The Adviser of the Customer or a TenantAdmin records a line, records its acknowledgement and withdraws it. One person is enough. A ComplianceOfficer reads and does not write. A Customer writes nothing (roadmap P9; custodial-roadmap D6). |
| R3 | **A person gives, and the platform records.** No route of this spec gives a Customer anything. The platform sends no email and no notice. That a Customer can read a text in the Customer Portal is not a line, and no read writes one. The platform writes no text of a statement: a Tenant starts with none, and there is no starting example (point 5). It works out what a Customer was given from the lines that people recorded, and from nothing else (roadmap P1). |
| R4 | **Any Customer.** The lines of a Disabled Customer, of a restricted Customer and of a Customer whose business relationship has ended are read and written as any other. A Customer that is a company or a trust has lines as a person has. No rule of this spec reads `UserStatus`, a restriction, the end of a relationship, the state of a due diligence record or the kind of holder. No field says that a Customer is a retail client or a wholesale client: the regulations that were read apply to retail clients (§11), the platform does not know who is one, and the setting of R30 holds for every Customer of the Tenant (point 24). |

### 4.2 The disclosure statement of a firm

| ID | Rule |
| --- | --- |
| R5 | **Disclosure statement.** The firm's own texts about itself and its advice, which its people give to a Customer. A Tenant has one. It has versions, numbered from 1, and a version is one whole document: a text or none for each of the seven sections of R6. The version with the highest number is the **current version**. A version is written once and never changed or deleted: a change is a new version (R8). A Tenant for which no version was written has version 0: no text in any section. "Disclosure statement" is the platform's word for the texts together. The regulations prescribe information and not a document (§11). |
| R6 | **Sections.** A fixed list of seven, in this order. `Products`: the types of financial advice products the firm gives advice about and, when it advises on the products of particular providers only, that it does so and who they are. `Limits`: the material limits or restrictions on the nature and scope of the advice. `Reliability`: each reliability event that happened to the firm, with the date. `Fees`: the fees, expenses and other amounts a Customer will or may pay for the advice, when and in what circumstances, their amount or how it is worked out, the terms of payment, and that acting on the advice will or may cost fees. `Conflicts`: each conflict of interest and the steps taken to manage it; and each commission or other incentive, when it is given, by whom and to whom, its amount or value, and the steps taken. `Complaints`: how to complain, an overview of the firm's complaints process, and its dispute resolution scheme with its name, its contact details and that it is free and independent. `Duties`: the duties that bind the firm and the people who advise for it. The text of a section is `null`, or trimmed, 1 to 4,000 characters; an empty string is stored as `null`. A section with `null` says that the firm states nothing there. What each section is for comes from Schedule 21A (§11). The platform does not check that a text says it (R11). |
| R7 | **Two stages.** Each section belongs to one stage, after the two times of the regulations. `NatureAndScope`, the information given when the nature and scope of the advice is known (regulation 229D): `Products`, `Limits`, `Reliability`, `Fees` and `Conflicts`, with the adviser statement of R13. `Advice`, the information given when the advice is given (regulation 229E): `Complaints` and `Duties`. A person may give every section at one time, and the platform asks for no order between the two stages. `Fees` and `Conflicts` hold what both clauses ask for: what is not known at the first time is given at the second, and the firm's text says what it can. |
| R8 | **The write.** `PUT /tenants/{tenantId}/disclosure-statement` → 204. The body is the whole document: `replaces`, `sections`, `materialChanges` and `changeNote`. `sections` is a list of 0 to 7 entries `{ section, text }`, each section at most once; a section that is left out, or sent with `null`, has no text. `changeNote`: what this version changes, in words that a person of the firm could say to a Customer; `null`, or trimmed, 1 to 1,000 characters. The document becomes a new version with the next number, and is the current version at once. `replaces` is required: the number of the current version as the caller read it, which is 0 while no version was written. Not the current number → 409 `stale_row_version`. Two writes with the same `replaces` store one version, and the other answers 409. A document equal to the current one is taken, and is a new version. A version with no text in any section is taken. An unknown section, a section twice or a text that is too long → 400 `errors.Sections`. A body with `version`, `tenantId`, `changedIn` or any field this spec does not name → 400. `replaces` not in the body → 400 `errors.Replaces`. |
| R9 | **A material change is a person's statement.** `materialChanges` is a list of 0 to 7 section names, each once: the sections that this version changes materially, as the person who writes it says. A name must be a section that has a text in this version, else 400 `errors.MaterialChanges`. Each section with a text has `changedIn`, the number of the version that last changed it materially: the number of this version when the section had no text in the version before, or when `materialChanges` names it; otherwise the `changedIn` it had in the version before. So a section that gets its first text is always changed, a new text that is not named changes nothing for anyone, and a section may be named although its text is the same, which is how a firm says that something the text points at has changed, for example the advisory fee schedule (R12). The platform compares no texts to decide, and it does not say that a change is or is not material (roadmap P1; the item's "Also decide"). The test the person applies is the firm's reading of regulation 229B(3). |
| R10 | **What a new version changes.** From that moment the reads return it, and a line may name it. No line changes. The state of a Customer is worked out at each read, so a section that the version changed materially reads `Changed` for every Customer who was given it before (R25). Nothing is sent to anyone, no advice record that was given changes (R33), and no domain event is raised. |
| R11 | **What the platform does not check.** That a text says what its section is for; that it holds every item the Schedule asks for; that it is clear, concise and effective, or given free of charge; that a section which has no text does not apply to the firm; that two versions differ; that a section which is not named in `materialChanges` did not change in a way that matters. The firm answers for its words. |
| R12 | **The fees are read.** The advisory fee is not typed into the statement (roadmap P8; the item's "Also decide"). Every read that returns the section `Fees` returns `advisoryFeeSchedules` beside it: for each currency the advisory fee schedule that applies on the day, `{ currency, effectiveFrom, bands }` with the bands as advisory-fee-accrual R2 has them, sorted by currency; an empty list when the Tenant has none. The day is the current UTC day for the statement and for the state of a Customer, and `givenOn` for a line. A schedule in effect never changes (advisory-fee-accrual R7), so the rates of a line's day read the same on any later day, and a line keeps no copy of them. Every caller who may read the statement or the line reads them, a ComplianceOfficer and the Customer too. The text of `Fees` says the rest: when the fee is taken, what else may be charged, and that trades cost a fee. The trade fee schedule is not returned. A new advisory fee schedule changes no version and no state: the read marks it (R28), and the firm writes a version that names `Fees` when it holds that the change is material (R9). |

### 4.3 The adviser statement

| ID | Rule |
| --- | --- |
| R13 | **Adviser statement.** What the firm states about one Adviser for its disclosure. `financialAdviser`: `true` or `false`, whether the person is a financial adviser who gives advice on behalf of the firm. `reliability`: each reliability event that happened to the person, with enough detail to identify it and its date; `null`, or trimmed, 1 to 2,000 characters. It has versions, numbered from 1, that never change, as the statement of the firm has. An Adviser for whom none was written has version 0: no adviser statement. Only a `User` with the role Adviser has one (point 9). The name of the person is not part of it: a read gives the name of the person, and a line keeps the name as it was (R18). |
| R14 | **The write.** `PUT /users/advisers/{id}/adviser-statement` with `{ replaces, financialAdviser, reliability, material }` → 204. It becomes a new version with the next number, the current one at once. `replaces`: the number of the current version, 0 while none was written; not the current number → 409 `stale_row_version`. `financialAdviser` is required, else 400 `errors.FinancialAdviser`. A `reliability` that is too long → 400 `errors.Reliability`. `material`: `true` or `false`, required, whether this version changes the statement materially, as the person who writes it says; else 400 `errors.Material`. `changedIn` of a version is its own number when `material` is `true` or when it is version 1, and otherwise the `changedIn` of the version before. An event that leaves the text only because its 5 years have passed is one case where a person may say `false` (§11). A statement is written for an Adviser of any status. It keeps who wrote it, with the name as it was then, and when. |
| R15 | **The reads.** `GET /users/advisers/{id}/adviser-statement` → 200 with the current version: `{ adviser: { id, name }, version, financialAdviser, reliability, changedIn, writtenBy: { id, name }, writtenAt, versions }`, where `versions` lists every version, the latest first, as `{ version, writtenAt, material }`. For version 0: `version` 0, `versions` empty and `null` for the rest but `adviser`. `GET /users/advisers/{id}/adviser-statement/versions/{number}` → 200 with that version in the same shape without `versions`; a number that is not a version of that Adviser → 404. `GET /users/me/adviser-statement` → the first item for a caller who is an Adviser, without `writtenBy`; for a caller of any other role → 404. |
| R16 | **What it does not say.** That the person is registered as a financial adviser, that the registration was looked up, what the person may advise on, or that no reliability event happened: `reliability` `null` says that the firm states none. The platform reads `financialAdviser` in no rule. Who may give which advice is AD15. |

### 4.4 The disclosure lines of a Customer

| ID | Rule |
| --- | --- |
| R17 | **Disclosure line.** The record that a person of the firm gave one Customer disclosure on one day: some sections of one version of the disclosure statement, the adviser statement of one Adviser, or both. A Customer has none, one or many. A line is created whole by one request (R18) and never changed after, with two things added beside it: the acknowledgement, once (R21), and the withdrawal (R22). A line that is not withdrawn is **in force**. |
| R18 | **Record.** `POST /users/customers/{customerId}/disclosures` → 201 `{ "id" }`. `givenOn`: the day the Customer was given it; a day as `yyyy-MM-dd` from 1900-01-01 to the day after the current UTC day; required, else 400 `errors.GivenOn`. `channel`: how, a value of advice-records R25, `InPerson`, `Phone`, `VideoCall`, `Email`, `Post` or `Other`; required, else 400 `errors.Channel`. `inWriting` and `writtenOffered`: R19. `sections`: a list of 0 to 7 section names, each once. `statementVersion`: the number of the version of the statement that was given; required with at least one section and refused with none, else 400 `errors.StatementVersion`. It is a version of the Tenant from 1 up, the current one or an earlier one, and each named section has a text in it; else 400 `errors.Sections`. `adviserId`: `null`, or the id of an Adviser of the Tenant, of any status; a caller who is an Adviser names only themself; else 400 `errors.AdviserId`. `adviserVersion`: required with `adviserId` and refused without it; a version of that Adviser's statement from 1 up; else 400 `errors.AdviserVersion`. A line has at least one section or an adviser, else 400 `errors.Sections`. `givenOn` is not before the day on which a named version was written, which is the day in New Zealand (R29): a text cannot be given before it exists; else 400 `errors.GivenOn`. `note`: what else the firm wants to keep about the giving, for example that a change was explained in words; `null`, or trimmed, 1 to 1,000 characters, else 400 `errors.Note`. A line keeps who recorded it, with the name as it was then, when, and the name of the named Adviser as it was then. The route takes no `Idempotency-Key`: a second equal request makes a second line, which a person withdraws. A firm cannot record here what it gave before its statement was on the platform: such a line would name words that the platform does not hold. |
| R19 | **In writing.** `inWriting`: `true` or `false`, required: whether the information was given in writing, on paper, in an email or as a file. Else 400 `errors.InWriting`. `writtenOffered`: required when `inWriting` is `false`, and then `true` or `false`: whether the Customer was told that the information is available in writing on request. It is `null` or left out when `inWriting` is `true`; else 400 `errors.WrittenOffered`. The platform refuses nothing because of either value and works nothing out from them. The line says what the person states. |
| R20 | **Not twice.** A line may carry one section, some or all. The platform never asks that a section which reads `Given` is given again, and a line that gives it again is taken. A person gives a Customer an updated text or an explanation of what changed; the line names the section and the version either way, and the `note` may say which it was. |
| R21 | **Acknowledgement.** `POST …/disclosures/{disclosureId}/acknowledgement` with `{ acknowledgedOn, channel, note }` → 204, for a line in force that has none. It records that the Customer said they received what the line names, as a person of the firm heard or read it (roadmap P9, §8.1). `acknowledgedOn`: a day from the line's `givenOn` to the day after the current UTC day; required, else 400 `errors.AcknowledgedOn`. `channel`: how the Customer said so, a value of R18; required. `note`: `null`, or trimmed, 1 to 1,000 characters. It keeps who recorded it, with the name as it was then, and when. It is set once and never changed: a second one → 400 `errors.Acknowledgement`, `The disclosure line has an acknowledgement.` A line whose acknowledgement was recorded wrongly is withdrawn and recorded again. No rule of the platform asks for an acknowledgement: a line with none counts as a line with one (R25, R32). |
| R22 | **Withdraw.** `POST …/disclosures/{disclosureId}/withdraw` with `{ note }` → 204, for a line in force. `note`: why, in words; trimmed, 1 to 1,000 characters, required, else 400 `errors.Note`. The line keeps everything it had and gains who withdrew it, with the name as it was then, when, and the note. It is for a line that was recorded by mistake: under the wrong Customer, twice, or with the wrong version. A withdrawn line counts for nothing (R25), takes no acknowledgement, and is not read by the Customer (R38). A withdrawal is not taken back; a second one → 400 `errors.Status`. An advice record that was given while the line was in force is not changed (R33). |
| R23 | **Nothing is removed.** A version of a disclosure statement, a version of an adviser statement and a line are never deleted, withdrawn or not. This spec shows no keep-until day. The licence condition that was read for the advice record asks for at least 7 years (advice-records R36); what a removal after it would be is kyc-roadmap KY16 (roadmap Q14). |

### 4.5 What a Customer has been given

| ID | Rule |
| --- | --- |
| R24 | **Worked out, never stored.** The state of a Customer's disclosure is worked out at each read from three things: the versions of the disclosure statement, the versions of the adviser statement of the Customer's Adviser, and the lines of the Customer that are in force. No write stores it, and no job works it out. One place stores a result: an advice record that is given (R34). |
| R25 | **The state of a section.** For each section that has a text in the version looked at, one of three. `NotGiven`: no line in force names the section. `Given`: among the lines in force that name it, the highest `statementVersion` is at or above the `changedIn` of the section. `Changed`: lines name it, and each of them is of a version below that `changedIn`. A section with no text has no state and is not listed. A line of a version in which the section had another text still counts while no version since changed the section materially: that is what "not material" means here. |
| R26 | **The state of the adviser statement.** It is that of the Adviser to whom the Customer is assigned at the moment it is worked out; the platform keeps no history of a Customer's Advisers (roadmap §1.1). One of four. `NoStatement`: that Adviser has version 0. `NotGiven`: no line in force names that Adviser. `Given`: among the lines in force that name that Adviser, the highest `adviserVersion` is at or above the `changedIn` of the version looked at. `Changed`: lines name that Adviser, each of a version below it. A line that names another Adviser counts for nothing here, so a Customer who is assigned to a new Adviser reads `NotGiven` until a line names that person. The give of an advice record is the one place that can look at another Adviser: when it names the Adviser who gave the advice (advice-records R25; accepted and landed 2026-12-24), the state is worked out with the statement of that person and the lines that name them. |
| R27 | **The state of a stage.** `Complete` or `Incomplete`. `NatureAndScope` is `Complete` when at least one of its five sections has a text, each of them that has a text reads `Given`, and the adviser statement reads `Given`. `Advice` is `Complete` when at least one of its two sections has a text and each of them that has a text reads `Given`. Otherwise the stage is `Incomplete`. So a firm that has written nothing is `Incomplete` for every Customer: there was nothing to give. `Complete` says that lines name every part at a version that counts. It does not say that the Customer was given it in time, understood it, or was given what the regulations ask for (R41). |
| R28 | **The mark of a new fee schedule.** When the section `Fees` reads `Given` or `Changed`, the state carries `feeScheduleChangedOn`: the latest `effectiveFrom`, among the advisory fee schedules of the Tenant that are in effect, that is after the `givenOn` of the latest line in force that names `Fees`; `null` when there is none. It is a mark for people: the fee that applies has a row that the Customer was not shown. It changes no state and stops nothing (R12; point 7). |
| R29 | **As of a day.** The state can be worked out for a day `D`: the version of the disclosure statement looked at is the one with the highest number that was written on or before `D`, and version 0 when none was; the version of the adviser statement likewise; and only the lines in force with `givenOn` on or before `D` count. The day of a write is the day in New Zealand at that moment, by the Domain rule New Zealand time (fif-report R13), and not the UTC day: `D` is a day that a person typed, and it is the day where that person is. A version that was written on `D` itself is looked at, whatever the time of the advice was: the platform knows the day of the advice and not the time. The Adviser is still the one of the moment, or the one a give names (R26). The reads of §4.7 look at the current versions and at every line in force. The give of an advice record uses its `givenOn` (R32, R34). The function depends on what it is given and on nothing else: no clock and no store. |

### 4.6 The setting, and the give of an advice record

| ID | Rule |
| --- | --- |
| R30 | **Disclosure setting.** The tenant item carries `disclosure`: `{ adviceNeedsDisclosure }`, `true` or `false`: whether an advice record is given only after the disclosure of the first stage. It is read on `GET /tenants/by-code/{code}`, `GET /tenants/{id}` and `GET /tenants` with their access as it is (tenants R1, R1a), by every caller who reads the item. `POST /tenants` and `PUT /tenants/{id}` take an optional `disclosure`: omitted or `null` gives `false` on create and leaves the setting unchanged on update; when it is sent it must hold `adviceNeedsDisclosure` as a boolean and nothing else, else 400 `errors.Disclosure`. A SystemAdmin writes it, with the firm (roadmap Q6). Every Tenant that exists when this slice lands has `false`. Changing it changes no advice record and no line, and raises no domain event. It is an object of its own, and not a member of `advice` (tenants R33), which is sent whole with its two members (point 16). |
| R31 | **What an advice record says of disclosure.** The item of an advice record (advice-records R37) gains `disclosure`: `{ natureAndScope }`, `Complete` or `Incomplete`. For a record in preparation it is the state of the Customer at the read (R27), whatever the setting says. For a record that is `Given` or `Withdrawn` it is what the give kept (R34), and `null` for a record that was given before this slice. A line of the two lists (advice-records R39) gains `disclosure`, `Complete`, `Incomplete` or `null`, and both lists take the filter `disclosure` with those two names, which gives the given and the withdrawn records by what they keep and the records in preparation by the state of the moment. So a TenantAdmin and a ComplianceOfficer find the records that were given with an incomplete first stage, as they find those with a departure. The Customer's own reads of an advice record carry no `disclosure` (R38). This is the mark of the roadmap's P5: it is there with the setting off. |
| R32 | **The gate.** While `adviceNeedsDisclosure` is `true`, `POST …/advice-records/{adviceRecordId}/give` is taken only when the stage `NatureAndScope` of the record's Customer is `Complete` as of the `givenOn` of the give (R29). Else 400 with the problem code `disclosure_required`, title `Disclosure is required`, and a detail that says which part failed. When the stage is `Complete` at the moment of the give and `Incomplete` as of `givenOn`, the detail is `This firm gives advice only after its disclosure. The disclosure was given after the day of the advice.` Otherwise it is the first of these four that holds as of `givenOn`. `… The firm had no disclosure statement on the day of the advice.`, when no section of the stage has a text. `… The customer has not been given these sections, or they have changed since: <names>.` `… The adviser who gave the advice has no adviser statement.` `… The customer has not been given the statement of the adviser who gave the advice, or it has changed since.` The detail names sections, and no Customer, no person and no text. The Adviser is the one the give names, else that of the Customer at that moment (R26), for the state as of `givenOn` and for the state at the give (accepted and landed 2026-12-24). The gate comes after every check the give has today (advice-records R25, R26), so a record that needs anything else answers as before. Nothing is written when it refuses. The read of a record in preparation gains the name `Disclosure` in `missing`, last of the names of the record (advice-records R21), while the setting is `true` and the stage is `Incomplete` at the read. The read knows no named Adviser, so it looks at the Customer's Adviser of the moment. With the setting `false` the name is never there and no give is refused: the record is given, and keeps `Incomplete` (roadmap P5). |
| R33 | **What the gate leaves alone.** Every advice record that is `Given` when the setting is turned on stays as it is. The gate is on the give and on nothing else: not on the create, the save or the discard of a record, on a decision, on a withdrawal, on a fact find or an assessment, on the assign of a portfolio, which has a gate of its own (advice-assignments R13), on a rebalance or on an order. A record that was given under the gate is not undone when a line it counted is withdrawn, when a version changes a section materially, when the Customer gets another Adviser, or when the setting changes. The gate asks for the first stage only: the sections `Complaints` and `Duties` are not asked for, and neither is an acknowledgement (points 12, 17). |
| R34 | **What the give keeps.** The give of an advice record works out the state of the stage `NatureAndScope` as of its `givenOn`, for the Adviser of R32, in the transaction of the give, and keeps it on the record with the rest of advice-records R27. It is never worked out again: a later line, a withdrawal of a line and a new version change nothing in a given record (advice-records R31). The record keeps one value and no copy of a line or of a text: a line and a version never change, and both can be read on any later day. |

### 4.7 The reads

| ID | Rule |
| --- | --- |
| R35 | **The statement.** `GET /tenants/{tenantId}/disclosure-statement` → 200 with the current version: `version`; `writtenAt`, `null` for version 0; `changeNote`; `sections`, all seven in the order of R6, each `{ section, stage, text, changedIn }` with `null` for a section that has no text; `advisoryFeeSchedules` (R12); and `versions`, every version with the latest first, as `{ version, writtenAt, materialChanges, changeNote }`, where `materialChanges` lists the sections whose `changedIn` is that version. `GET /tenants/{tenantId}/disclosure-statement/versions/{number}` → 200 with that version in the same shape without `versions` and without `advisoryFeeSchedules`; a number that is not a version of the Tenant, 0 among them → 404. Every caller who may read it reads all of it. A Customer reads no statement as such (R38). |
| R36 | **The disclosure of a Customer.** `GET /users/customers/{customerId}/disclosures` → 200 with the state and the lines: `statementVersion`, the current version; `natureAndScope` and `advice` (R27); `sections`, one entry for each section that has a text in the current version, `{ section, stage, state, changedIn, given, changes, feeScheduleChangedOn }`, where `given` is `null` or `{ lineId, statementVersion, givenOn }` of the line in force with the highest version that names the section, the latest day first among equals, `changes` lists the versions after the given one that changed the section materially, as `{ version, writtenAt, changeNote }`, and `feeScheduleChangedOn` is on `Fees` only (R28); `adviser`: `{ person: { id, name }, version, financialAdviser, reliability, state, changedIn, given }` for the Customer's Adviser (R26), with `null` for the three of the statement when the state is `NoStatement`; and `lines`, every line of the Customer with the latest `givenOn` first, withdrawn ones too, each as the item of R37 without its texts. The list is not paged. |
| R37 | **One line.** `GET /users/customers/{customerId}/disclosures/{disclosureId}` → 200: `id`; `givenOn`; `channel`; `inWriting`; `writtenOffered`; `firm`, the name a document prints for the Tenant today (customer-statement R29); `statement`, `null` or `{ version, sections }` with each named section as `{ section, stage, text }` in the order of R6, the text as that version has it; `advisoryFeeSchedules` of `givenOn` when the line names `Fees`, and otherwise left out; `adviser`, `null` or `{ id, name, version, financialAdviser, reliability }` with the name the line kept and the rest as that version has it; `note`; `recordedBy` (`{ id, name }`) and `recordedAt`; `acknowledgement`, `null` or `{ on, channel, note, recordedBy, recordedAt }`; `withdrawn`, `null` or `{ by, at, note }`. A line reads the same on every later day, apart from `firm`. |
| R38 | **The Customer's own reads.** `GET /users/me/disclosures` → the lines of the caller that are in force, the latest `givenOn` first, as `{ items }`, each as R37 without its texts. `GET /users/me/disclosures/{disclosureId}` → 200 with one of them, and 404 for a withdrawn line, another Customer's and an unknown id. The item is that of R37 with these left out: `note`, `recordedBy`, `recordedAt`, `withdrawn`, the `id` of the Adviser, and `note` and `recordedBy` of the acknowledgement. So a Customer reads what they were given, in the words of the version they were given, with the rates of that day, what the firm stated about their Adviser, and that they acknowledged it (roadmap P4, Q11). A Customer reads no state: not `NotGiven`, `Changed` or `Incomplete`, not the current version of the statement, and no `disclosure` on an advice record. Those are words for the firm, as the status of an advice link is (advice-assignments R20). A caller of any other role → 404 on both, as on `GET /users/me/fact-find`. |
| R39 | **Nothing elsewhere.** The Customer item and the Customer list, the Adviser item and the Adviser list, the account item, and every report are unchanged. No field of them says that a Customer was given disclosure or that an Adviser has a statement. The portal specs add what a page needs. |

### 4.8 What stays, and what it never says

| ID | Rule |
| --- | --- |
| R40 | **Not due diligence, and not in a log.** No read of this spec returns a risk rating, a restriction or anything of a due diligence record, and no read of those specs returns anything of a disclosure (roadmap P3). The `reliability` of an adviser statement is information about a person: it is returned by the reads of R15, R36, R37 and R38 and by nothing else. No log line, validation message or problem detail carries a `reliability`, a note of a line, of an acknowledgement or of a withdrawal. A validation message names the field and the rule, never the value that was sent. The request log names the command, the caller and the ids. |
| R41 | **No claim.** No field, name or message of this spec says that a disclosure is complete in law, timely, clear or compliant. `Given` says that a line names a section at a version that counts. `Complete` says that for every part of a stage. `disclosure_required` says what a firm's own setting asks for. `financialAdviser` says what the firm states. An acknowledgement says what a person of the firm recorded (roadmap P1, P6). |
| R42 | **No event, no job.** No write of this spec raises a domain event or an outbox event, and no job runs for a statement, a line or the setting. The give of an advice record raises nothing new. |
| R43 | **What later items find.** AD8 finds the two sections of the stage `Advice` of the version that is current on the given day, to print in the advice document or to say where they are, the adviser statement and the fee schedules of that day; it decides whether a document that a Customer can read is itself a giving that writes a line. AD10 finds the state of a Customer and `disclosure` on a record in force, for a reason such as "the disclosure changed since the advice". AD14 finds the text of `Complaints`. AD15 finds the adviser statement as the place where what a person may advise on would be stated. AD11 finds the acknowledgement as the first thing a Customer could say for themselves. The portal specs find every field of §8. The spec of AD8 is [advice-document.md](advice-document.md) (accepted and landed 2026-12-23): the advice document prints every section of the version of the given day that has a text, with the adviser statement of the Adviser the record keeps, and it writes no disclosure line (its R27, R34). The spec of AD10 raises no reason from a state of disclosure: a new statement is owed to every Customer and is no reason to look at one Customer's advice ([advice-review.md](advice-review.md) §2, point 14; accepted and landed 2026-12-24). |

Policies: none added. `tenants.manage` writes the statement and the setting; `advisers.manage` writes and reads an adviser statement; `advice.read` and `advice.manage` read and write the disclosure of a Customer.

---

## 5. Domain

| Type | Kind | Notes |
| --- | --- | --- |
| `DisclosureStatementVersion` | aggregate (new), per Tenant and number | Tenant, `Number`, `ChangeNote`, its sections, when it was written. `Write(tenantId, content, previous)` holds R8 and R9: it takes the next number and sets `ChangedIn` of each section from the version before. Never changed |
| `DisclosureStatementSection` | entity (new), child | `Section`, `Text`, `ChangedIn` |
| `DisclosureStatementContent` | value (new) | What a write carries. `Refusals()` holds the shape of R6, R8 and R9 with every message. `AdviserStatementContent` and `DisclosureLineContent` do the same for R13 and for R18 and R19 |
| `AdviserStatementVersion` | aggregate (new), per Adviser and number | Tenant, the Adviser, `Number`, `FinancialAdviser`, `Reliability`, `ChangedIn`, who wrote it with the name, when. `Write(…)` holds R14. Never changed |
| `DisclosureLine` | aggregate (new), none, one or many per Customer | Tenant, Customer, `GivenOn`, `Channel`, `InWriting`, `WrittenOffered`, the statement version or none with its sections, the adviser statement version or none with the name kept, `Note`, who recorded it with the name, when; the acknowledgement; the withdrawal. `Record(…)` holds the shape of R18 and R19. `Acknowledge(…)` holds R21. `Withdraw(by, at, note)` holds R22 |
| `DisclosureState` | value (new) | The state of each section, of the adviser statement and of the two stages. `DisclosureStates.Of(statementVersions, adviserVersions, lines, day)` is R25 to R27 and R29, and `FeeScheduleChangedOn(lines, firstDays)` is R28. Pure functions |
| `DisclosureSection` | enum (new) | `Products`, `Limits`, `Reliability`, `Fees`, `Conflicts`, `Complaints`, `Duties`. `StageOf(section)` is R7 |
| `DisclosureStage` | enum (new) | `NatureAndScope`, `Advice` |
| `SectionState` | enum (new) | `NotGiven`, `Given`, `Changed` |
| `AdviserStatementState` | enum (new) | `NoStatement`, `NotGiven`, `Given`, `Changed` |
| `StageState` | enum (new) | `Complete`, `Incomplete` |
| `DisclosureSettings` | value object (new), on `Tenant` | `AdviceNeedsDisclosure`. `Tenant.Disclosure` and `SetDisclosure(settings)`; `Tenant.Create` gives `false` |
| `DisclosureGate` | static (new) | `Check(settings, onTheDay, now)` returns nothing, or a `DisclosureGateFailure`: the part of R32 that failed, with the sections it names. A pure function |
| `DisclosureRequiredException` | problem (new) | `Kind = Rule`, which answers 400, code `disclosure_required` (R32) |
| `AdviceRecord` | aggregate (existing) | `DisclosureState`, set by the give and never changed. `Give(…)` takes it with the basis. `Needs(basis)` returns `AdviceGap.Disclosure` when the basis says that the setting is on and the stage is `Incomplete`. `GiveRefusals` leaves it out: the gate answers for it |
| `AdviceGap` | enum (existing) | Gains `Disclosure` |
| `AdviceChannel` | enum (existing) | Unchanged. A line and an acknowledgement use it |
| `User`, `AdvisoryFeeSchedule` | — | Unchanged |

Invariants:

- A version of a disclosure statement belongs to one Tenant, has a number from 1, and has at most one row for each section. `ChangedIn` of a section is from 1 to the number of its version.
- A version of an adviser statement belongs to one `User` with the role Adviser, of the same Tenant, and its `ChangedIn` is from 1 to its number.
- No version of either kind is changed or deleted.
- A line and its Customer are of one Tenant, and the `User` it names as the Customer has the role Customer. It has a section or an adviser statement. Its sections are sections with a text in its version.
- `WrittenOffered` is set exactly when `InWriting` is `false`.
- Nothing of a line changes after it is recorded. An acknowledgement is set at most once, on a line in force, and its day is not before `GivenOn`. A line is withdrawn at most once.
- `DisclosureStates.Of` and `DisclosureGate.Check` depend on what they are given and on nothing else.
- The `DisclosureState` of an advice record is `null` while it is in preparation.

That a version is of the Tenant, that the named Adviser is of the Tenant, and that `givenOn` is not before a version was written are held by Application, which reads them.

Domain events:

- None.

Update [domain-model.md](../domain-model.md) in the same change.

---

## 6. Database

Forward only. Do not add EF migrations.

Script `database/schema/0099_advice_disclosure.sql`; the number is the next free one when it is built.

| Table | Change | Index / FK |
| --- | --- | --- |
| `DisclosureStatementVersions` | add. `Id`, `TenantId`, `Number int`, `ChangeNote nvarchar(1000) NULL`. Audit, which holds the time of the write. No PublicId: a version is reached through its Tenant and its number | Unique `(TenantId, Number)`. Unique `(TenantId, Id)`. FK `TenantId` → `Tenants`. CHECK `Number >= 1` |
| `DisclosureStatementSections` | add. `Id`, `TenantId`, `VersionId`, `Section tinyint`, `Text nvarchar(4000)`, `ChangedIn int` | Unique `(VersionId, Section)`. FK `(TenantId, VersionId)` → `DisclosureStatementVersions`. CHECK `Section` 0 to 6; CHECK `ChangedIn >= 1` |
| `AdviserStatementVersions` | add. `Id`, `TenantId`, `AdviserId`, `Number int`, `FinancialAdviser bit`, `Reliability nvarchar(2000) NULL`, `ChangedIn int`, `WrittenByUserId`, `WrittenByName nvarchar(200)`, `WrittenAt`. Audit. No PublicId | Unique `(AdviserId, Number)`. Unique `(TenantId, Id)`. FK `(TenantId, AdviserId)` and `(TenantId, WrittenByUserId)` → `Users (TenantId, Id)`. CHECK `Number >= 1`; CHECK `ChangedIn` from 1 to `Number` |
| `DisclosureLines` | add. `Id`, `PublicId`, `TenantId`, `CustomerId`, `GivenOn date`, `Channel tinyint`, `InWriting bit`, `WrittenOffered bit NULL`, `StatementVersionId NULL`, `AdviserStatementVersionId NULL`, `AdviserName nvarchar(200) NULL`, `Note nvarchar(1000) NULL`, `RecordedByUserId`, `RecordedByName nvarchar(200)`, `RecordedAt`. The acknowledgement, all `NULL` until it is recorded: `AcknowledgedOn date`, `AcknowledgedChannel tinyint`, `AcknowledgementNote nvarchar(1000)`, `AcknowledgedByUserId`, `AcknowledgedByName nvarchar(200)`, `AcknowledgedAt`. The withdrawal, all `NULL` until then: `WithdrawnByUserId`, `WithdrawnByName nvarchar(200)`, `WithdrawnAt`, `WithdrawalNote nvarchar(1000)`. RowVersion + audit | `PublicId` unique. Unique `(TenantId, Id)`. Index `(CustomerId, GivenOn)`. FK `(TenantId, CustomerId)`, `(TenantId, RecordedByUserId)`, `(TenantId, AcknowledgedByUserId)` and `(TenantId, WithdrawnByUserId)` → `Users (TenantId, Id)`; `(TenantId, StatementVersionId)` → `DisclosureStatementVersions`; `(TenantId, AdviserStatementVersionId)` → `AdviserStatementVersions`. CHECK `Channel` 0 to 5; CHECK `AcknowledgedChannel` null or 0 to 5; CHECK `WrittenOffered` set exactly when `InWriting` is 0; CHECK `StatementVersionId` or `AdviserStatementVersionId` is set; CHECK `AdviserName` set exactly when `AdviserStatementVersionId` is; CHECK `AcknowledgedOn`, the channel, the person, the name and the time all set or all null, and `AcknowledgedOn >= GivenOn`; CHECK the four withdrawal columns all set or all null |
| `DisclosureLineSections` | add. `LineId`, `Section tinyint`, `TenantId` | PK `(LineId, Section)`. FK `(TenantId, LineId)` → `DisclosureLines`. CHECK `Section` 0 to 6 |
| `Tenants` | add `AdviceNeedsDisclosure bit NOT NULL` default 0 | — |
| `AdviceRecords` | add `DisclosureState tinyint NULL` | CHECK null or 0 to 1; CHECK null while `Status` is 0 |

Every FK is RESTRICT. No back-fill: a Tenant without a row has version 0, an Adviser without a row has no adviser statement, a Customer without a row has no line, every Tenant gets `0`, and every advice record that exists gets `NULL`, which the read gives as `null` (R31). The script gives each FK column that no key leads with an index.

The person who writes a version of a disclosure statement is a SystemAdmin, who has no Tenant, so the table has no key to `Users` for that person: the audit columns hold who and when, as on `RiskQuestionnaireVersions`. A version of an adviser statement is written by a TenantAdmin, and its writer is a key.

The token of a line is on no route: `Acknowledge` and `Withdraw` use it so that two at once store one, as the withdrawal of an assessment does (risk-profiles §6).

These are held by the domain or by Application, since they span rows or need a read: that a section of a line has a text in the line's version; that `ChangedIn` follows from the version before (R9, R14); that `GivenOn` is not before a version was written (R18).

Update [database-design.md](../database-design.md) in the same change.

---

## 7. Application use cases

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Command | `WriteDisclosureStatement` (new) | none | R1, R6, R8, R9 |
| Query | `GetDisclosureStatement`, `GetDisclosureStatementVersion` (new) | the items of R35 | R1, R12, R35 |
| Command | `WriteAdviserStatement` (new) | none | R1, R13, R14 |
| Query | `GetAdviserStatement`, `GetAdviserStatementVersion`, `GetMyAdviserStatement` (new) | the items of R15 | R1, R15 |
| Command | `RecordDisclosureLine` (new) | the PublicId | R1, R4, R18, R19 |
| Command | `AcknowledgeDisclosureLine` (new) | none | R1, R21 |
| Command | `WithdrawDisclosureLine` (new) | none | R1, R22 |
| Query | `GetCustomerDisclosures` (new) | the item of R36 | R1, R25 to R29, R36 |
| Query | `GetCustomerDisclosureLine` (new) | the item of R37 | R1, R12, R37 |
| Query | `GetMyDisclosures`, `GetMyDisclosureLine` (new) | the items of R38 | R1, R38 |
| Command | `GiveAdviceRecord` (existing) | unchanged | The gate, and what the give keeps (R32, R34) |
| Query | `GetCustomerAdviceRecord`, `GetCustomerAdviceRecords`, `GetAdviceRecords` (existing) | the items with `disclosure`, and `missing` with `Disclosure` | R31, R32 |
| Command | `CreateTenant`, `UpdateTenant` (existing) | unchanged | Take `disclosure` (R30) |
| Query | The reads of a Tenant (existing) | the item with `disclosure` | R30 |

The feature folder is `src/Application/Disclosure/`. Every request about a Customer loads the Customer with the scope of the Customer routes: the same load, and the same 404, as the fact find and the advice record.

Where each rule lives:

| Rule | Where |
| --- | --- |
| The shape of a statement, and `changedIn` (R6, R8, R9) | `DisclosureStatementContent.Refusals` and `DisclosureStatementVersion.Write` in Domain; the validator reports what they refuse |
| The shape of a line (R18, R19) | `DisclosureLine.Record` in Domain. The handler adds what needs a read: the versions, the Adviser, and the days the versions were written |
| The state (R25 to R29) | `DisclosureStates.Of` in Domain. One reader in Application, `DisclosureMoment`, loads the versions of the statement, the versions of the Advisers' statements and the lines of the Customers asked for, and hands them over with a day. The read of a Customer's disclosures, the read of an advice record and the give all call it, so the three never disagree |
| The gate (R32) | `DisclosureGate.Check` in Domain, called by `GiveAdviceRecord` with the Tenant's setting, the state as of `givenOn` and the state of the moment. `AdviceBasis` (advice-records §5) gains the two states and the setting, so `Needs` and the give read the same thing |
| The fee schedules of a day (R12, R28) | The reader that `GET /accounts/{accountId}/advisory-fee-schedule` uses, asked for every currency of the Tenant and one day |
| The firm's name (R37) | The reader of the firm details that the reports use (customer-statement R29) |
| Who may, and the 404s (R1) | The commands and the queries, with `CustomerScope`; for an adviser statement the load of the Adviser routes |
| Nothing of a value in the request log (R40) | The five commands are classes, not records, and each `ToString()` names the command and the ids and none of its texts |

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| GET | `/tenants/{tenantId}/disclosure-statement` | `tenants.manage` or `advice.read` | 200 item (R35) | 401 / 403 / 404 |
| GET | `/tenants/{tenantId}/disclosure-statement/versions/{number}` | `tenants.manage` or `advice.read` | 200 item (R35) | 401 / 403 / 404 |
| PUT | `/tenants/{tenantId}/disclosure-statement` | `tenants.manage` | 204 (R8) | 400 / 401 / 403 / 404 / 409 |
| GET | `/users/advisers/{id}/adviser-statement` | `advisers.manage` | 200 item (R15) | 401 / 403 / 404 |
| GET | `/users/advisers/{id}/adviser-statement/versions/{number}` | `advisers.manage` | 200 item (R15) | 401 / 403 / 404 |
| PUT | `/users/advisers/{id}/adviser-statement` | `advisers.manage` | 204 (R14) | 400 / 401 / 403 / 404 / 409 |
| GET | `/users/me/adviser-statement` | `users.me` | 200 item (R15) | 401 / 404 |
| GET | `/users/customers/{customerId}/disclosures` | `advice.read` | 200 item (R36) | 401 / 403 / 404 |
| POST | `/users/customers/{customerId}/disclosures` | `advice.manage` | 201 `{ id }` (R18) | 400 / 401 / 403 / 404 |
| GET | `/users/customers/{customerId}/disclosures/{disclosureId}` | `advice.read` | 200 item (R37) | 401 / 403 / 404 |
| POST | `…/disclosures/{disclosureId}/acknowledgement` | `advice.manage` | 204 (R21) | 400 / 401 / 403 / 404 |
| POST | `…/disclosures/{disclosureId}/withdraw` | `advice.manage` | 204 (R22) | 400 / 401 / 403 / 404 |
| GET | `/users/me/disclosures`, `/users/me/disclosures/{disclosureId}` | `users.me` | 200 (R38) | 401 / 404 |
| POST | `…/advice-records/{adviceRecordId}/give` | unchanged | unchanged; the record keeps `disclosure` (R34) | as today, and 400 `disclosure_required` (R32) |
| GET | the reads and the two lists of advice-records §8 | unchanged | the item and the line gain `disclosure`; `missing` may hold `Disclosure`; the lists take the filter `disclosure` (R31, R32) | — |
| POST, PUT | `/tenants`, `/tenants/{id}` | unchanged | take `disclosure` (R30) | 400 `errors.Disclosure` |
| GET | `/tenants`, `/tenants/{id}`, `/tenants/by-code/{code}` | unchanged | the item gains `disclosure` (R30) | — |

The thirteenth row is two routes, so the slice has fourteen new ones. Three are under the prefix `/tenants` and eleven under `/users`. The Adviser Portal BFF proxies both prefixes already (bff-adviser-portal R20), and the Customer Portal BFF proxies `/users` (bff-customer-portal R20). No allow-list changes, and no page calls a new route or sends a new field in this slice.

### 8.1 Bodies

The write of a statement, the write of an adviser statement, a line and an acknowledgement are in §1.1.

The statement, `GET /tenants/{tenantId}/disclosure-statement`, after version 3 of §1.1, cut short:

```json
{
  "version": 3,
  "writtenAt": "2027-03-10T02:15:00Z",
  "changeNote": null,
  "sections": [
    { "section": "Products", "stage": "NatureAndScope", "text": "We give advice on our own model portfolios …", "changedIn": 1 },
    { "section": "Limits", "stage": "NatureAndScope", "text": "We give no advice on insurance, …", "changedIn": 1 },
    { "section": "Reliability", "stage": "NatureAndScope", "text": null, "changedIn": null },
    { "section": "Fees", "stage": "NatureAndScope", "text": "We charge no fee for the advice itself. …", "changedIn": 2 },
    { "section": "Conflicts", "stage": "NatureAndScope", "text": "We earn our advisory fee only on money …", "changedIn": 1 },
    { "section": "Complaints", "stage": "Advice", "text": "Tell your adviser, or write to …", "changedIn": 1 },
    { "section": "Duties", "stage": "Advice", "text": "We and our advisers must …", "changedIn": 1 }
  ],
  "advisoryFeeSchedules": [
    { "currency": "NZD", "effectiveFrom": "2026-01-18", "bands": [ { "from": 0, "ratePercent": 1.0 }, { "from": 500000, "ratePercent": 0.75 } ] }
  ],
  "versions": [
    { "version": 3, "writtenAt": "2027-03-10T02:15:00Z", "materialChanges": [], "changeNote": null },
    { "version": 2, "writtenAt": "2027-03-10T01:50:00Z", "materialChanges": ["Fees"], "changeNote": "Our advisory fee on the first $500,000 rises from 1.00 % to 1.10 % a year from 1 April 2027." },
    { "version": 1, "writtenAt": "2026-12-21T03:00:00Z", "materialChanges": ["Products", "Limits", "Fees", "Conflicts", "Complaints", "Duties"], "changeNote": null }
  ]
}
```

A Tenant that has written none reads `"version": 0`, `"writtenAt": null`, seven sections with `null`, and `"versions": []`.

The disclosure of a Customer, `GET /users/customers/{customerId}/disclosures`, for Riley on 2027-03-11:

```json
{
  "statementVersion": 3,
  "natureAndScope": "Incomplete",
  "advice": "Complete",
  "sections": [
    { "section": "Products", "stage": "NatureAndScope", "state": "Given", "changedIn": 1, "given": { "lineId": "c41d7e02-8a3f-4b65-9d10-2e6f7a8b9c01", "statementVersion": 1, "givenOn": "2026-12-23" }, "changes": [] },
    { "section": "Limits", "stage": "NatureAndScope", "state": "Given", "changedIn": 1, "given": { "lineId": "c41d7e02-8a3f-4b65-9d10-2e6f7a8b9c01", "statementVersion": 1, "givenOn": "2026-12-23" }, "changes": [] },
    {
      "section": "Fees", "stage": "NatureAndScope", "state": "Changed", "changedIn": 2,
      "given": { "lineId": "c41d7e02-8a3f-4b65-9d10-2e6f7a8b9c01", "statementVersion": 1, "givenOn": "2026-12-23" },
      "changes": [ { "version": 2, "writtenAt": "2027-03-10T01:50:00Z", "changeNote": "Our advisory fee on the first $500,000 rises from 1.00 % to 1.10 % a year from 1 April 2027." } ],
      "feeScheduleChangedOn": null
    },
    { "section": "Conflicts", "stage": "NatureAndScope", "state": "Given", "changedIn": 1, "given": { "lineId": "c41d7e02-8a3f-4b65-9d10-2e6f7a8b9c01", "statementVersion": 1, "givenOn": "2026-12-23" }, "changes": [] },
    { "section": "Complaints", "stage": "Advice", "state": "Given", "changedIn": 1, "given": { "lineId": "f09b3a16-5c2d-4e87-a1b4-6d7e8f9a0b12", "statementVersion": 1, "givenOn": "2026-12-29" }, "changes": [] },
    { "section": "Duties", "stage": "Advice", "state": "Given", "changedIn": 1, "given": { "lineId": "f09b3a16-5c2d-4e87-a1b4-6d7e8f9a0b12", "statementVersion": 1, "givenOn": "2026-12-29" }, "changes": [] }
  ],
  "adviser": {
    "person": { "id": "<user publicId>", "name": "Alex Adviser" },
    "version": 1,
    "financialAdviser": true,
    "reliability": null,
    "state": "Given",
    "changedIn": 1,
    "given": { "lineId": "c41d7e02-8a3f-4b65-9d10-2e6f7a8b9c01", "adviserVersion": 1, "givenOn": "2026-12-23" }
  },
  "lines": [
    { "id": "f09b3a16-5c2d-4e87-a1b4-6d7e8f9a0b12", "givenOn": "2026-12-29", "channel": "Email", "inWriting": true, "writtenOffered": null, "statementVersion": 1, "sections": ["Complaints", "Duties"], "adviser": null, "acknowledgedOn": null, "withdrawn": false, "recordedBy": { "id": "<user publicId>", "name": "Alex Adviser" }, "recordedAt": "2026-12-29T03:25:00Z" },
    { "id": "c41d7e02-8a3f-4b65-9d10-2e6f7a8b9c01", "givenOn": "2026-12-23", "channel": "Email", "inWriting": true, "writtenOffered": null, "statementVersion": 1, "sections": ["Products", "Limits", "Fees", "Conflicts"], "adviser": { "id": "<user publicId>", "name": "Alex Adviser", "version": 1 }, "acknowledgedOn": "2026-12-24", "withdrawn": false, "recordedBy": { "id": "<user publicId>", "name": "Alex Adviser" }, "recordedAt": "2026-12-23T04:10:00Z" }
  ]
}
```

A line that was told and not written: `{ "givenOn": "2027-11-04", "channel": "Phone", "inWriting": false, "writtenOffered": true, "statementVersion": 3, "sections": ["Fees"], "adviserId": null, "adviserVersion": null, "note": "Explained the rise of the fee from 1.00 % to 1.10 %. Riley asked for nothing in writing." }`.

One line for the Customer, `GET /users/me/disclosures/{disclosureId}`, the first line of §1.1:

```json
{
  "id": "c41d7e02-8a3f-4b65-9d10-2e6f7a8b9c01",
  "givenOn": "2026-12-23",
  "channel": "Email",
  "inWriting": true,
  "writtenOffered": null,
  "firm": "Example Wealth Limited",
  "statement": {
    "version": 1,
    "sections": [
      { "section": "Products", "stage": "NatureAndScope", "text": "We give advice on our own model portfolios …" },
      { "section": "Limits", "stage": "NatureAndScope", "text": "We give no advice on insurance, …" },
      { "section": "Fees", "stage": "NatureAndScope", "text": "We charge no fee for the advice itself. …" },
      { "section": "Conflicts", "stage": "NatureAndScope", "text": "We earn our advisory fee only on money …" }
    ]
  },
  "advisoryFeeSchedules": [
    { "currency": "NZD", "effectiveFrom": "2026-01-18", "bands": [ { "from": 0, "ratePercent": 1.0 }, { "from": 500000, "ratePercent": 0.75 } ] }
  ],
  "adviser": { "name": "Alex Adviser", "version": 1, "financialAdviser": true, "reliability": null },
  "acknowledgement": { "on": "2026-12-24", "channel": "Email" }
}
```

The withdrawal: `{ "note": "Recorded under the wrong customer. The email went to R. Chan." }`.

The setting on the tenant item: `"disclosure": { "adviceNeedsDisclosure": false }`.

On the item of an advice record: `"disclosure": { "natureAndScope": "Complete" }`.

The refusal of the gate:

```json
{
  "type": "…",
  "title": "Disclosure is required",
  "status": 400,
  "code": "disclosure_required",
  "detail": "This firm gives advice only after its disclosure. The customer has not been given these sections, or they have changed since: Fees."
}
```

### 8.2 Errors

One problem code is new, `disclosure_required` ([api-design.md](../api-design.md) §4.2). Every other refusal is ordinary validation (400 with `errors`), the stale version of a statement, or an answer that the routes give today.

| Case | Answer |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| A Customer on a staff route of this spec; a ComplianceOfficer on a write; a SystemAdmin on a route of a Customer's disclosures or of an adviser statement; a TenantAdmin, an Adviser or a ComplianceOfficer on the write of a statement; an Adviser or a ComplianceOfficer on a route under `/users/advisers` | 403 |
| A caller of a disabled Tenant | 403 |
| A `{tenantId}` that is unknown, or not the caller's own for a caller who is not a SystemAdmin | 404, not 403 |
| A Customer of another Tenant; a Customer not assigned to the calling Adviser; an id that is not a Customer; an Adviser of another Tenant; an id that is not an Adviser; an unknown id; a `{disclosureId}` that is not of that Customer | 404, not 403 |
| A `{number}` that is not a version, 0 among them | 404 |
| `GET /users/me/disclosures…` by a caller who is not a Customer; a withdrawn or an unknown line on the Customer's own read; `GET /users/me/adviser-statement` by a caller who is not an Adviser | 404 |
| A statement with an unknown section, a section twice, or a text longer than 4,000 characters | 400 `errors.Sections` |
| `materialChanges` with an unknown name, a name twice, or a section that has no text in the version | 400 `errors.MaterialChanges` |
| A `changeNote` longer than 1,000 characters | 400 `errors.ChangeNote` |
| `replaces` not in the body of a write of a statement or of an adviser statement | 400 `errors.Replaces` |
| A `replaces` that is not the current number | 409 `stale_row_version` |
| An adviser statement without `financialAdviser` | 400 `errors.FinancialAdviser` |
| A `reliability` longer than 2,000 characters | 400 `errors.Reliability` |
| An adviser statement without `material` | 400 `errors.Material` |
| A line with a `givenOn` that is missing, no day, before 1900-01-01, after the day after the current UTC day, or before the New Zealand day a named version was written | 400 `errors.GivenOn` |
| A line or an acknowledgement with no `channel` or an unknown one | 400 `errors.Channel` |
| A line without `inWriting` | 400 `errors.InWriting` |
| `inWriting` `false` without `writtenOffered`; `inWriting` `true` with one | 400 `errors.WrittenOffered` |
| Sections with no `statementVersion`, or a `statementVersion` with no section; a version that is 0 or not a version of the Tenant | 400 `errors.StatementVersion` |
| An unknown section, a section twice, a section with no text in the named version; a line with no section and no adviser | 400 `errors.Sections` |
| An `adviserId` that is not an Adviser of the Tenant; an Adviser who names another Adviser | 400 `errors.AdviserId` |
| An `adviserId` with no `adviserVersion`, or the other way round; a version that is 0 or not a version of that Adviser | 400 `errors.AdviserVersion` |
| A note of a line or of an acknowledgement longer than 1,000 characters; a withdrawal with no note, or one longer than 1,000 characters | 400 `errors.Note` |
| An `acknowledgedOn` that is missing, no day, before the line's `givenOn` or after the day after the current UTC day | 400 `errors.AcknowledgedOn` |
| An acknowledgement of a line that has one | 400 `errors.Acknowledgement` |
| An acknowledgement or a withdrawal of a withdrawn line | 400 `errors.Status` |
| A give in a Tenant with the setting on, for a Customer whose first stage was not complete on the day of the advice | 400 `disclosure_required` (R32) |
| A `disclosure` on a tenant write without `adviceNeedsDisclosure`, with a value that is no boolean, or with another member | 400 `errors.Disclosure` (R30) |
| A filter `disclosure` of a list of advice records with a value that is not `Complete` or `Incomplete` | 400 |
| Any field this spec does not name, on a route of this spec | 400 |

No message repeats a value that was sent (R40). A section that reads `NotGiven` or `Changed`, a stage that reads `Incomplete`, a line with no acknowledgement and a line that was told and not written are not errors.

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these rules.

---

## 9. UI

None in this slice. The pages are three portal specs (point 1), built in this order:

- **Back Office**: a group "Disclosure" of the page Advice of a Tenant, with the statement, a form that writes a new version and asks which sections it changes materially, the earlier versions, and the setting: [back-office-disclosure.md](../backoffice/back-office-disclosure.md) (accepted and landed 2026-12-24).
- **Adviser Portal**: the adviser statement on the page of an Adviser; the disclosure of a Customer on the tab Advice, with the state, the lines, and the forms of a line, an acknowledgement and a withdrawal; the state beside the give of an advice record, with the words of `Disclosure` and of `disclosure_required`; also the firm's statement, read only, and an Adviser's own statement on Profile: [adviser-portal-disclosure.md](../adviser-portal/adviser-portal-disclosure.md) (accepted and landed 2026-12-24).
- **Customer Portal**: what the Customer was given, on the page Advice: [customer-portal-disclosure.md](../customer-portal/customer-portal-disclosure.md) (accepted and landed 2026-12-24).

The Back Office tenant form and every other group of the page Advice send no `disclosure`, which leaves the setting unchanged (R30).

### 9.1 Seeds and hosting

- No change to `webapi --seed-demo`, `TestSeed`, the Development smoke seed or the rich seed. No seeded Tenant gets a statement, no seeded Adviser an adviser statement and no seeded Customer a line, and every seeded Tenant has the setting off (point 22). The rich seed gets them with the pages (roadmap P10): rich-demo-seed R42 ([adviser-portal-disclosure.md](../adviser-portal/adviser-portal-disclosure.md), S1; accepted and landed 2026-12-24).
- The script of §6 runs with the schema applicator on the next start of `webapi` or `worker`. It creates five empty tables and adds two columns.
- No permission, no AppHost resource, no secret, no job. The simulator does not change.
- The showcase holds no disclosure statement after this slice. Nothing stops a person who is signed in there from typing the reliability events of a real person into an adviser statement, as nothing stops them from typing real income into a fact find (fact-finds §9.1).

---

## 10. Tests

The tests are the executable form of §4; §12 says where each part is tested. The partitions are `Disclosure`, `AdviceRecords` and `Tenants`. The new functional fixtures are `[Parallelizable]`. There is no test of the simulator or of a portal: neither changes.

---

## 11. Locked in this spec

No new ADR. [ADR 0013](../adr/0013-roles-authorization-single-user-table.md) is not amended: no permission is added.

| Item | Lock |
| --- | --- |
| The disclosure statement | One per Tenant; versions from 1 that never change, version 0 with none; seven sections of text in two stages |
| A material change | A person names the sections at the write; `changedIn` of a section follows; the platform compares no texts |
| The fees | A text, with the advisory fee schedules of the day beside it, read and never copied |
| The adviser statement | Of an Adviser: `financialAdviser` and `reliability`, in versions with `material`; a TenantAdmin writes it |
| A disclosure line | Of a Customer: a day, a channel, in writing or not, sections of one version, an adviser statement of one version; never changed; acknowledged once; withdrawn with a note |
| The state | `NotGiven`, `Given` or `Changed` for a section; four values for the adviser statement of the Customer's Adviser; `Complete` or `Incomplete` for a stage; worked out at each read, and for a day |
| The setting | `disclosure` on the tenant item: `adviceNeedsDisclosure`, `false` to start; a SystemAdmin writes it |
| The gate | On the give of an advice record only: the first stage complete as of `givenOn`. Else 400 `disclosure_required` |
| The mark | `disclosure` on an advice record, of the moment while in preparation and kept at the give; a filter on the lists |
| Who | `tenants.manage` writes the statement and the setting; `advisers.manage` the adviser statement; `advice.manage` a line; `advice.read` reads; a Customer reads their lines in force with the texts |
| Script | One: five tables, two columns |
| Problem code | `disclosure_required` |
| Permissions, events, ports, jobs, pages, seeds | None |

### What was read for this spec

Read on 2026-12-23 from the local copies in `laws/`. "The Regulations" are the Financial Markets Conduct Regulations 2014 as at 1 July 2026, and "the Schedule" is their Schedule 21A. The firm writes and a person gives; the platform counts (roadmap P1).

| What this spec does | What was read |
| --- | --- |
| A disclosure is a duty of the person who advises, and its content is prescribed (R3, R5) | Financial Markets Conduct Act 2013, as at 2 November 2026, section 431O(1), read again: "A person who gives regulated financial advice to a client must make the prescribed information available in the prescribed manner when required to do so by the regulations." Regulations 229A to 229K, read in full again; regulation 229A(1) outlines the three kinds: publicly available information, disclosures relating to advice, and complaints information |
| The platform writes no text and claims nothing of one (R3, R11, R41) | Section 431P(1), read again: a person must not make information available under section 431O if there is "a statement in the information that is false or misleading or is likely to mislead" or "an omission from the information that is required by the regulations", and it is "materially adverse from the point of view of the client" |
| The firm may give for its Adviser, and one statement serves all (R2, R5) | Regulation 229J(2): "It is sufficient compliance with A's duty for P to give the information to C directly on A's behalf." |
| The sections `Products`, `Limits` and `Reliability` (R6) | The Schedule, clause 5(1), read in full again: "(a) the types of financial advice products the advice will be given about"; "(b) if some or all of the advice will be given in relation to financial advice products from particular product providers only", a statement to that effect and the names or a description; "(c) a brief explanation of any material limitations or restrictions on the nature and scope of the advice that the client will be given"; "(d) if a reliability event has happened to P or to A (if A is a financial adviser or a nominated representative), a statement to the effect that a reliability event has happened, including enough detail to identify each reliability event that has happened, the person the event happened to, and the date on which each event occurred" |
| The sections `Fees` and `Conflicts` (R6) | Clause 5(2)(b): fees, expenses or other amounts "in relation to the giving of the advice", with "when, or in what circumstances, the amounts will or may become payable", the amount or "how the amount will be determined and, if practicable, an estimate", and "the terms of payment". Clause 5(2)(c) and (d): each conflict of interest with "the steps that have been or will be taken to manage" it, and for each commission or other incentive when it is given, "who it would be given by and to whom", "its amount or value (or how that would be determined)" and the steps. Clause 6(1)(a) to (d): the same "to the extent not already given", and "(b) if the client will or may have to pay fees, expenses, or other amounts in relation to acting on the advice, a statement to that effect" |
| The sections `Complaints` and `Duties` (R6) | Clause 6(1)(e) to (h): "an explanation of how to make a complaint"; "an overview of P's internal complaints process"; of the dispute resolution scheme, that "a complainant has access to a free, independent dispute resolution service", its name and "the scheme's contact details to make a complaint"; and "a statement to the effect that the person giving the advice is bound by the duties in sections 431I, 431K, 431L, and 431M of the Act". Clause 6(3): the statement "does not need to refer to the sections of the Act or recite the precise words of the Act so long as it gives an adequate statement of their general effect" |
| Two stages, and no order asked between them (R7) | Regulation 229D(3) to (5): "A must give the client all of the information set out in clause 5 of Schedule 21A that is applicable", "at the time this regulation applies or, if it is not practicable to do so, as soon as practicable after that time", and "no later than the time when the information in regulation 229E is given". Regulation 229E(3): "before, or at the same time as, the advice is given", or "as soon as practicable after the advice is given". Regulation 229E(4): "Nothing in this regulation prevents A from giving the information required by this regulation at the same time that it gives the information required by regulation 229D." |
| A material change is what a person states (R9, R14) | Regulation 229B(3): "A change to information is a material change … if a reasonable client would expect the change to, or to be likely to, materially influence a decision about whether to seek or obtain advice from a particular person or provider or to act on advice that they have been given." The Schedule, clause 1(2), has the same test for a limitation. Clause 5(4): "The fact that a reliability event no longer needs to be included in the reliability history information merely because of the passage of time does not constitute a material change" |
| Versions that are kept (R5, R8, R13) | FMA, "Financial Advice Provider Monitoring Insights" (30 May 2024), the section "Disclosure", read for this spec: good practice was "advisers reviewing their disclosure to ensure it met the requirements including dates and version control", and "FAPs and advisers should have a process in place to ensure the content of their disclosures remains up to date" |
| The adviser statement (R13) | The Schedule, clause 5(2)(a): "if A is a financial adviser,— (i) a statement that A is a financial adviser; and (ii) a statement that A gives advice on behalf of P; and (iii) A's name, or other information that adequately identifies or allows for identification of A". Clause 3, read in full: a reliability event is a public discipline, a successful proceeding or regulatory action under financial markets legislation, or a conviction for a crime involving dishonesty, each in the 5 years before, and for a provider or a financial adviser a discharge from bankruptcy in the 4 years before |
| The statement of the Customer's Adviser, and a new Adviser (R26) | Clause 5(3): "If a person other than A is likely to give the advice to the client, then the information set out in subclause (1)(d) and (2) in relation to A must be information relating to that other person instead of A". Clause 6(4): "The fact that A is not the person that the information originally provided under clause 5(1)(d) was about is a material change for the purposes of regulation 229E(2)" |
| Not twice, and only what changed (R20, R25) | Regulation 229G(2): a person "does not have to give that information if— (a) the client has previously been given the information; and (b) there has been no material change to the information since the client was given it". Its example: three years later, "The only change that has been made … is that there has been a fee increase. Alice must give Claire the updated information about the fees." Regulation 229I(4): the client may be given "(a) an updated version of the information; or (b) an explanation of what has changed (instead of the information in full)" |
| `inWriting` and `writtenOffered` (R19) | Regulation 229I(2) and (3): "If A gives the information in a form other than in writing, A must ensure that the client has been told that the information is available in writing on request", and "A must, if requested, give the information in writing." |
| The acknowledgement (R21) | FMA, information sheet "Record keeping for financial advice providers" (May 2022), the part "When giving financial advice", read again: the information kept includes "f. the prescribed information provided to the client (for example the disclosures required by the FMC Regulations), including the client's acknowledgement of receipt of any information". Its example: "Your system requires financial advisers to upload disclosure acknowledgments received during the advice process, at the time the nature and scope of advice is known, and when financial advice is given", and "A copy of the disclosure provided to the client has been uploaded on the system." |
| A line keeps the day (R17, R18) | The monitoring insights, "Disclosure": gaps where "disclosure was not provided in a timely manner, including weeks after advice was given", and "disclosure was inconsistent across different documents" |
| The fee schedules beside the text (R12) | The same section: gaps where "the explanation of fees and expenses was unclear" |
| The Customer reads what they were given, again (R38) | Regulation 229G(3): "the client may request that information; and A must give the information to the client as soon as practicable after receiving the request" |
| The setting, and that the firm chooses (R30, R32) | Section 431Q(1), read again: a provider "must take all reasonable steps to ensure that A complies with sections 431I to 431P". The record keeping sheet, read for [advice-assignments.md](advice-assignments.md): a firm's arrangements "could also take the form of a digital tool that helps guide your advice process and requires relevant records to be submitted before progressing to the next stage of the interaction". Nothing read asks a platform to stop advice |
| The gate asks for the first stage, on or before the day of the advice (R32) | Regulation 229D(5), as above |
| No section for the licence, and no public page (§2) | Regulation 229C(2) and 229B(4): the information of clause 4 is made "publicly available", which is "on an Internet site that is maintained by or on behalf of a financial advice provider". The Schedule, clause 4(1)(a) and (b), the licence statement and the summary of licence conditions, is in clause 4 only |
| The section `Conflicts` is the firm's general text (R6) | Section 431K, read again, for "a person connected with the giving of the advice". FMA, guide to the requirements of a full financial advice provider licence, version 11 (December 2026), the part on conflicts: "Conflicts should be listed in a register and reviewed regularly. Conflicts should be disclosed to clients in accordance with Schedule 21A". The conflicts of one piece of advice are on its advice record (advice-records R15) |

Not read:

- The disclosure guide of the Financial Services Council of New Zealand, which the monitoring insights name as a source of practical examples. It is not held, and it was not looked for (`laws/INDEX.md`, "Missing").
- The Financial Service Providers (Registration and Dispute Resolution) Act 2008, which defines a dispute resolution scheme and the registration of a financial adviser. The platform holds a text about a scheme and no fact about a registration.
- Regulation 229F beyond its text, and standard condition 2 on complaints. A complaint is AD14.
- The disclosure for a client money or property service and for a discretionary investment management service. The licence guide says of the first that "At present there are no disclosure requirements prescribed"; the second is AD12.
- The Privacy Act 2020 for the `reliability` of an Adviser, which is information about a person. R40 keeps it to the reads that give disclosure; what a firm tells its Adviser about that is the firm's.
- Whether the Regulations have a version after 1 July 2026, and the list of amendments not yet incorporated. Not checked again since 2026-12-22 (`laws/INDEX.md`, "Things to check by hand").

Nothing read says that disclosure is a document with sections, that a firm keeps versions, or that a platform counts what a client was given. Schedule 21A lists information, and the Regulations say when it is given. The seven sections are a reading of clauses 5 and 6, and the state is a choice of this spec.

### Points confirmed

Each point states the recommendation, written into the rules above, and the alternative. All twenty-four were confirmed as recommended on 2026-12-23, with the acceptance.

1. **The server only; the pages are portal specs that follow** (§9; the item's "Changes" names no page, and AD6 covers the first five items). Recommended: three portal specs after this one, as the KYC items had. The cost: until then everything is written over the API, and the setting should stay off for a firm that works in the portal. Alternative: the pages in this slice, as AD3 had its pages.
2. **One statement with versions, and `changedIn` for each section** (R5, R9; the item says "each group has versions with a day"). Recommended: one document, one form and one number that a line names, while each section still knows the version that last changed it. Alternative: seven documents with their own versions and their own routes, which lets a line name seven numbers.
3. **Seven sections, and none for the licence** (R6, §2). Recommended: the six groups of the item, with the reliability events of the firm as a seventh, since clause 5(1)(d) asks for them of the firm too. Conflicts and incentives are one section, and complaints and the dispute resolution scheme are one. The licence statement is for the public page only (clause 4). Alternative A: nine sections, with incentives and the scheme apart. Alternative B: an eighth section `Licence`, so that the platform holds the whole of clause 4.
4. **A version takes effect when it is written, and has no date** (R8; roadmap Q6 says "dated versions"). Recommended: as the risk questionnaire, which refined Q6 in the same way. A line names the version that was given, so an early write harms nothing. Alternative: an effective date and a pending version, as a fee schedule has.
5. **No starting text** (R3, R5). Recommended: a Tenant starts with version 0. A disclosure in the platform's words would be the platform's statement about a firm. Alternative: a starting text for `Duties` only, which clause 6(3) lets a firm word freely.
6. **A material change is stated by the person who writes the version** (R9; the item's "Also decide"). Recommended: as the item. A section may be named although its text is the same. Alternative A: every change of a text is material. Alternative B: the platform compares the texts and asks only when they differ.
7. **The advisory fee is read, and a new schedule is a mark** (R12, R28; the item's "Also decide"). Recommended: the reads return the schedules of the day beside the text of `Fees`, and a new schedule changes no state: `feeScheduleChangedOn` shows it, and the firm writes a version that names `Fees` when the change is material. One rule then decides what `Changed` means. Alternative A: a schedule that comes into effect after a Customer was given `Fees` makes the section read `Changed`, with no person's statement. Alternative B: the fees are typed, and nothing is read.
8. **A SystemAdmin writes the statement and the setting** (R2, R30; roadmap Q6). Recommended: as Q6, in the Back Office. Alternative: a TenantAdmin writes the statement, since the words are the firm's own.
9. **An adviser statement for an Adviser only, written by a TenantAdmin** (R13, R14; the item says "a field or two on an Adviser"). Recommended: two fields, in versions, on the Adviser routes. A TenantAdmin may give an advice record too (advice-records R3) and has no statement here; a Customer always has an Adviser, and the gate reads that person (point 15). Alternative A: a statement for a TenantAdmin too, written by a SystemAdmin on the TenantAdmin routes. Alternative B: a registration number as a third field, which is AD15's.
10. **A line names its sections and its versions** (R18). Recommended: `sections`, `statementVersion`, `adviserId` and `adviserVersion` are typed, so that a line can say that one section of an earlier version was given. The pages fill them in. Alternative: a line names a stage and always takes the current versions, which cannot record what was given last week under the version before.
11. **In writing, and offered in writing, are asked and decide nothing** (R19). Recommended: two facts that regulation 229I names, stated by the person. Alternative: one free note.
12. **The acknowledgement is recorded by a person of the firm, once, and no rule asks for it** (R21, R33; roadmap §8.1). Recommended: a day, a channel and a note on the line. Alternative A: the gate asks for an acknowledged line. Alternative B: a file of the signed acknowledgement, which needs a document store for advice.
13. **A line is never changed, and a wrong one is withdrawn** (R17, R22). Recommended: as an assessment. Alternative: a line can be corrected while no advice record was given since.
14. **A state for each section, and `Complete` for a stage** (R25 to R27). Recommended: three states that follow from two numbers. A firm with no text reads `Incomplete`. Alternative: one state for the whole statement, which cannot say that only the fees changed.
15. **The adviser statement that counts is that of the Customer's Adviser** (R26, R32). Recommended: the state is then the same for every reader, and `missing` of an advice record never depends on who asks. A record that a TenantAdmin gives for another person's Customer is gated on the Adviser's statement. Alternative: the statement of the person who gives the record, which follows clause 6(4) more closely and makes the read of a record differ by caller.
16. **The setting is an object of its own, `disclosure`** (R30). Recommended: `advice` is sent whole with two members by the Back Office today (advice-assignments R12), and a third member would refuse that form. Alternative: a third member of `advice`, optional on a write.
17. **The gate asks for the first stage, as of the day of the advice** (R29, R32; the item says "while the disclosure of r 229D is missing"). Recommended: as the item. A line dated after the advice does not count, since regulation 229D(5) puts the first stage at or before the second. The second stage travels with the advice, and AD8 prints it. Alternative A: both stages. Alternative B: the state of the moment of the give, whatever the days say.
18. **A mark on the advice record with the setting off, kept at the give** (R31, R34; roadmap P5). Recommended: `disclosure` on the item and on the lists, with a filter, so that a firm finds the records given with an incomplete first stage. Alternative: nothing on an advice record unless the setting is on.
19. **A problem code, `disclosure_required`, with a detail that says which part failed** (R32). Recommended: as `advice_required`. Alternative: 400 at `errors.Disclosure`.
20. **What a Customer reads** (R38; roadmap P4, Q11). Recommended: the lines in force with the texts as they were given, the rates of that day, the statement about their Adviser and the acknowledgement. No state, and not the current version of the statement. Alternative A: the Customer also reads the firm's current statement, which regulation 229G(3) lets them ask for. Alternative B: the Customer also reads that a section changed since.
21. **No list of the firm by state, and no notice on a new version** (§2). Recommended: the Regulations ask for the change at the next advice, and the gate and the mark are there. AD10 may raise a reason. Alternative: `GET /disclosures` with the Customers whose first stage is incomplete.
22. **No seed, no event, no job** (§9.1, R42). Recommended: as the specs before. Alternative: the rich seed gives its firm a statement and its Customers lines now.
23. **The words and the routes** (§8; roadmap Q15). Recommended: "disclosure statement", "adviser statement", "disclosure line", "section", "stage", "acknowledgement"; `/tenants/{tenantId}/disclosure-statement`, `/users/advisers/{id}/adviser-statement` and `/users/customers/{customerId}/disclosures`. Alternative: "disclosure texts" for the statement, since the Regulations name no document.
24. **The setting holds for every Customer** (R4, R30). Recommended: the platform does not know a wholesale client, and a firm that turns the setting on gives its disclosure to all. Alternative: wait for AD16, and leave the setting out until then.

Four glossary terms are new, in [glossary.md](../glossary.md): **Disclosure statement (of a firm)**, **Adviser statement**, **Disclosure line** and **Disclosure setting (of a Tenant)**.

### Found while writing

- **The roadmap names no pages for this item.** AD6 is "pages for the first five items", and AD7 lists settings, fields and a sub-resource. Point 1 settles it.
- **The reliability events are the firm's too.** The item puts them with the Adviser. Clause 5(1)(d) names "P or A", so the statement has a section for the firm's.
- **A TenantAdmin gives advice records and is not an Adviser.** Clause 5(2)(a) is about the person who gives the advice. The platform's person who gives a record may be a TenantAdmin, and no statement exists for one in this slice (point 9). The record keeps who gave it.
- **"The Customer's Adviser" is the one of today.** The platform keeps no history of a Customer's Advisers, so the state as of a past day still reads the Adviser of the moment, unless a give names the Adviser who gave the advice (R26, R29; accepted and landed 2026-12-24).
- **`givenOn` may be the day after the current UTC day**, as on an advice record. An advisory fee schedule for that day may still be pending, and a pending row can change, so the rates of such a line are fixed only a day later.
- **A typed past day can meet a later version.** Advice that was given on Monday and recorded on Wednesday is gated on the statement as it was on Monday (R29). A version written on Tuesday does not refuse it.
- **A version is "written on" a New Zealand day**, since 2026-12-24. It was the UTC day before, which is the day before in New Zealand until 12:00 or 13:00, so a version written on a morning counted for the advice of the day before ([resolved/disclosure-compared-by-utc-day.md](../known-issues/resolved/disclosure-compared-by-utc-day.md)). The latest day a person may type stays the day after the current UTC day (R18, R21), which is never before the day in New Zealand.
- **A firm outside New Zealand** has its versions compared by the New Zealand day too. A Tenant has no time zone. The law that this spec reads is New Zealand's.
- **The limits of one piece of advice are on the advice record** (advice-records R10). The section `Limits` is the firm's general text. The platform does not compare the two.
- **The section `Conflicts` and `conduct.conflicts` of an advice record are two things**: what the firm tells every Customer, and what a person noted about one piece of advice, which the Customer does not read.
- **The firm's name on a line is the name of today.** Firm details have no versions (tenants R24). Regulation 229I(5) asks that the information identifies the provider; a firm that changes its name reads under the new one on old lines.
- **A ComplianceOfficer and a Customer read fee rates here.** Neither holds `fees.read`. Both read the schedules as part of a disclosure, and a Customer already reads the rates of an own account.
- **An Adviser reads the `reliability` of a colleague only in a line of an own Customer**, which an earlier Adviser of that Customer recorded.
- **A statement can be emptied.** A version with no text is taken, and every Customer then reads `Incomplete`. With the setting on, no advice record of the firm can be given until a version has a text again.
- **Regulation 229G is about the client, and the state is too.** A Customer who was given version 1 by one Adviser is not given it again by the next; only the adviser statement is new.

### Found at acceptance

- **The two new sections have the next free numbers.** [domain-model.md](../domain-model.md) §8.46 and [database-design.md](../database-design.md) §11.43. The script is `0099` if no other script is written first.
- **tenants gets two rules, R34 and R35**: the disclosure statement as a sub-resource, and the disclosure setting on the item. advisers gets R19 for the adviser statement.
- **advice-records R47 said that no setting of a Tenant is read.** The give now reads one. The rule keeps its id and says so.
- **api-design §7.3 said that every sub-resource of a Tenant takes `tenants.manage` but two.** The reads of the disclosure statement are a third.
- **The page of an advice record names every entry of `missing` in words** (adviser-portal-advice-records AR4). Its "Backend prerequisites" now say that it has none for `Disclosure`, and why the setting stays off until the portal spec.
- **The roadmap's §1.1 says that the firm details hold nothing about a complaints process.** That row changes with the code.

### Found while building

- **A give has two answers for one gap.** `missing` names `Disclosure` from the state of the moment, and the give looks at the day of the advice. So a record whose `missing` is empty can still be refused, when the disclosure was given after the day a person types, and the detail then says so (R32).
- **The Customer's list of advice records had the line of the staff lists.** It has a line of its own now, without `disclosure` (R31, R38). Its other fields are as before.
- **A list of advice records works out what every record in preparation rests on**, also one with no recommendation: the state of the disclosure is on each line. It reads the versions, the statements and the lines once for the page and not once per record.
- **An acknowledgement and a withdrawal that meet another write of the same line are tried again** on what is stored then. So of several at once one is stored, and the others get the 400 of R21 or R22, never a 409: no token of a line is on a route.
- **The advisory fee schedules of a day have one reader**, `AdvisoryFeeScheduleReader`, which the read of an account's schedule uses too (R12).
- **[database-design.md](../database-design.md) §11.43 had the two values of `DisclosureState` the other way round.** They are in the order of §5: 0 `Complete`, 1 `Incomplete`.

Still open, not this slice:

- The pages have their three portal specs (point 1; §9), and the rich seed its rule with them (accepted and landed 2026-12-24)
- The sections in the advice document have their spec, [advice-document.md](advice-document.md) (AD8; accepted and landed 2026-12-23): every section that has a text is printed, and the document writes no line
- A review reason when the statement changed since advice was given (AD10). Not taken up by its spec: [advice-review.md](advice-review.md) point 14 (accepted and landed 2026-12-24)
- An adviser statement for a TenantAdmin (point 9), and who may advise (AD15)
- The firm's current statement for a Customer (point 20), and the Customer's own acknowledgement (AD11)
- A gate on the second stage or on the acknowledgement (points 12, 17)
- A list of the firm's Customers by the state of their disclosure (point 21)
- The public page and a print of the statement (roadmap §7)
- A complaint and the information of regulation 229F (AD14)
- Wholesale clients (AD16)
- An import of the disclosure given before the platform
- A file with a line
- What a removal after the retention time is (kyc-roadmap KY16)

---

## 12. Where the code and its tests are

| Part | Code | Tests |
| --- | --- | --- |
| The script (§6) | `database/schema/0099_advice_disclosure.sql`; `src/Infrastructure/Data/Configurations/DisclosureConfiguration.cs`, `AdviceRecordConfiguration.cs`, `TenantConfiguration.cs` | integration `AppliedSchema/AdviceDisclosureSchemaTests.cs`, `TenantCompositeKeysSchemaTests.cs` |
| The disclosure statement (R5 to R12, R35) | `src/Domain/Entities/DisclosureStatementVersion.cs`; `src/Domain/Disclosure/DisclosureStatementContent.cs`, `DisclosureSections.cs`; `src/Application/Disclosure/WriteDisclosureStatement.cs`, `GetDisclosureStatement.cs`, `DisclosureReader.cs`; `src/Web/Endpoints/DisclosureStatements.cs` | unit `Disclosure/DisclosureStatementVersionTests.cs`; functional `Disclosure/DisclosureStatementTests.cs` |
| The adviser statement (R13 to R16) | `src/Domain/Entities/AdviserStatementVersion.cs`; `src/Domain/Disclosure/AdviserStatementContent.cs`; `src/Application/Disclosure/WriteAdviserStatement.cs`, `GetAdviserStatement.cs`; `src/Web/Endpoints/AdviserStatements.cs` | unit `Disclosure/AdviserStatementVersionTests.cs`; functional `Disclosure/AdviserStatementTests.cs` |
| A line, its acknowledgement and its withdrawal (R17 to R23, R37) | `src/Domain/Entities/DisclosureLine.cs`; `src/Domain/Disclosure/DisclosureLineContent.cs`; `src/Application/Disclosure/RecordDisclosureLine.cs`, `AcknowledgeDisclosureLine.cs`, `WithdrawDisclosureLine.cs`, `DisclosureLineWrites.cs`, `DisclosureLineReader.cs`, `GetCustomerDisclosureLine.cs`; `src/Web/Endpoints/CustomerDisclosures.cs` | unit `Disclosure/DisclosureLineTests.cs`; functional `Disclosure/DisclosureLineTests.cs` |
| What a Customer has been given (R24 to R29, R36) | `src/Domain/Disclosure/DisclosureStates.cs`, `DisclosureState.cs`; `src/Application/Disclosure/DisclosureMoment.cs`, `GetCustomerDisclosures.cs` | unit `Disclosure/DisclosureStateTests.cs`; functional `Disclosure/CustomerDisclosuresTests.cs` |
| The Customer's own reads (R38) | `src/Application/Disclosure/GetMyDisclosures.cs`, `MyDisclosureDto.cs`; `src/Web/Endpoints/Users.cs` | functional `Disclosure/MyDisclosuresTests.cs` |
| The setting (R30) | `src/Domain/Disclosure/DisclosureSettings.cs`; `src/Domain/Entities/Tenant.cs`; `src/Application/Tenants/DisclosureRule.cs` | unit `Entities/TenantDisclosureSettingsTests.cs`; functional `Tenants/TenantDisclosureSettingsTests.cs` |
| `disclosure` on an advice record, and what a give keeps (R31, R34) | `src/Domain/Entities/AdviceRecord.cs`; `src/Application/AdviceRecords/AdviceMoment.cs`, `AdviceRecordReader.cs`, `AdviceRecordLists.cs`, `GetMyAdviceRecords.cs` | unit `AdviceRecords/AdviceRecordTests.cs`; functional `AdviceRecords/AdviceRecordDisclosureTests.cs` |
| The gate (R32, R33) | `src/Domain/Disclosure/DisclosureGate.cs`; `src/Application/Common/Exceptions/DisclosureRequiredException.cs`; `src/Application/AdviceRecords/GiveAdviceRecord.cs` | unit `Disclosure/DisclosureGateTests.cs`, `AdviceRecords/AdviceRecordGapsTests.cs`; functional `AdviceRecords/AdviceRecordDisclosureTests.cs` |
| Not in a log (R40) | the `ToString()` of the five commands | functional `Disclosure/DisclosurePrivacyTests.cs` |

---

## 13. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-12-23), and the parts marked "with the code" when it landed on the same day. Each changed rule says that it is accepted and landed.

| Doc | Change |
| --- | --- |
| [advice-roadmap.md](../roadmaps/advice-roadmap.md) | §9 row 7: accepted. AD7: its spec and what it decided, with the points of "Also decide" answered. §8: Q4, Q6 and Q11 are written as rules for disclosure, with the rule ids; Q6 is refined by point 4. §8.1: the row of Q12, the acknowledgement is R21. AD8, AD10, AD14 and AD15: what they find (R43). §11: what S2, S5, S9, S11 and S13 read for this spec. With the code: §1.1 and §3, what the platform holds |
| [advice-records.md](advice-records.md) | R21: `Disclosure` among the names of `missing`. R25: the gate after the checks of a give, and `disclosure_required`. R27, R31: the give keeps the disclosure state. R37, R39: `disclosure` on the item and on a line, and the filter. R40: not on the Customer's own read. R47: a setting of a Tenant is read by the give. §5, §6: `DisclosureState` and the column. §8.2: the refusal. "Still open": disclosure has a spec. History row |
| [tenants.md](tenants.md) | Two new rules, R34 and R35: the sub-resource `/tenants/{tenantId}/disclosure-statement`, and the disclosure setting on the item. §8: the routes and the field. History row |
| [advisers.md](advisers.md) | A new rule, R19: the adviser statement of an Adviser, on three routes under `/users/advisers/{id}`, owned by this spec; the Adviser item and the list do not change. §8: the routes. History row |
| [tenant-admins.md](tenant-admins.md) | None. Checked at acceptance: a TenantAdmin has no adviser statement (point 9) |
| [customers.md](customers.md) | "What belongs to a Customer besides the person": a new entry, the disclosure lines, with the routes, who writes and what the Customer reads. §8: the sub-resource. History row |
| [compliance-role.md](compliance-role.md) | R12: the role reads the disclosure statement and the disclosure of a Customer, with `advice.read`, which it holds. No permission changes. History row |
| [advisory-fee-accrual.md](advisory-fee-accrual.md) | R4: the applicable schedules of a day are also returned beside the section `Fees` of a disclosure, to callers who do not hold `fees.read`. No rule of a schedule changes. History row |
| [customer-statement.md](customer-statement.md) | R29: the name a document prints is also read for a disclosure line. History row |
| [advice-assignments.md](advice-assignments.md) | R12: `advice` keeps its two members, and the disclosure setting is an object beside it. No rule changes. History row |
| [adviser-portal-advice-records.md](../adviser-portal/adviser-portal-advice-records.md) | Backend prerequisites: the item carries `disclosure`, `missing` may hold `Disclosure`, and a give may answer `disclosure_required`. No page rule changes before its portal spec. History row |
| [back-office-advice.md](../backoffice/back-office-advice.md), [customer-portal-advice.md](../customer-portal/customer-portal-advice.md), [adviser-portal-advice.md](../adviser-portal/adviser-portal-advice.md) | None. Checked at acceptance: the Back Office form sends no `disclosure`, and no page reads a route of this spec |
| [bff-adviser-portal.md](bff-adviser-portal.md), [bff-customer-portal.md](bff-customer-portal.md) | The route tables: the new routes under `/tenants` and `/users`, with "no page calls it yet"; for the Customer Portal, the two own reads |
| [api-design.md](../api-design.md) | §4.2: `disclosure_required`. §6: the Tenants row gains the sub-resource and the field, the Advisers row the adviser statement, the Customers row the sub-resource, the Advice records row the field and the filter. §7: the fourteen routes, the items, the 400 and 409 cases. §3.1: no row changes; the owner notes of `tenants.manage`, `advisers.manage`, `advice.read` and `advice.manage` name the routes. Change log |
| [domain-model.md](../domain-model.md) | A new section, §8.46: the two kinds of version, `DisclosureLine`, `DisclosureState`, the five enums, `DisclosureSettings` and `DisclosureGate`, with the invariants of §5. §8.45: `AdviceRecord.DisclosureState` and `AdviceGap.Disclosure`. Change log |
| [database-design.md](../database-design.md) | §9: the script, not written yet. A new section, §11.43, for the five tables and the two columns. §11.41: the column of `AdviceRecords`. Change log |
| [glossary.md](../glossary.md) | The four terms: accepted, not landed. "Firm details": not the disclosure statement. "Advice record": says and keeps the state of the first stage of disclosure. "Adviser": may have an adviser statement. "Advice settings (of a Tenant)": the disclosure setting is beside it |
| [known-issues/request-log-prints-record-requests.md](../known-issues/request-log-prints-record-requests.md) | The five commands of this spec among those that print no value |
| `laws/INDEX.md` (not in the repository) | Changed with this spec, on 2026-12-23: the parts read again for it, and the disclosure guide of the Financial Services Council under "Missing" |
| [function-plan.md](../function-plan.md) §7 | The row "Advice documents / SoA": the spec of AD7 is accepted and not built. History row. With the code: §3, what is built |
| [future-plans.md](../future-plans.md) §14 | AD7 has a spec and its state |
| [features/README.md](README.md), [README.md](../README.md), [index.md](../index.md) | Status: AD7 accepted, not landed. "Current work" of the README names this spec as open |

---

## 14. History

| Date | Change |
| --- | --- |
| 2026-12-23 | Written, for review. Twenty-four points wait for confirmation |
| 2026-12-23 | Accepted. The twenty-four points of §11 confirmed as recommended; the docs of §13 changed. "Found at acceptance" added to §11 |
| 2026-12-23 | [advice-document.md](advice-document.md): R43 and "Still open" name the spec of the advice document, which prints the statement as of the given day and writes no disclosure line. No rule changed. Accepted, not landed |
| 2026-12-23 | Landed. "Found while building" added to §11. §10 says what is tested and §12 where; the test plan and the suggested commits they held are gone |
| 2026-12-23 | [advice-document.md](advice-document.md): the advice document landed. No rule changed |
| 2026-12-24 | [advice-review.md](advice-review.md): R43, §2 "Out" and "Still open": a changed statement is no advice review reason. No rule changed. Accepted, not landed |
| 2026-12-24 | [advice-review.md](advice-review.md): landed. No rule changed |
| 2026-12-24 | [back-office-disclosure.md](../backoffice/back-office-disclosure.md), [adviser-portal-disclosure.md](../adviser-portal/adviser-portal-disclosure.md), [customer-portal-disclosure.md](../customer-portal/customer-portal-disclosure.md): §9 and §9.1 name the three portal specs and the rule of the rich seed. No rule changed. Accepted, not landed |
| 2026-12-24 | [back-office-disclosure.md](../backoffice/back-office-disclosure.md) landed: §9, a SystemAdmin writes the statement and the setting on pages. No rule changed |
| 2026-12-24 | [adviser-portal-disclosure.md](../adviser-portal/adviser-portal-disclosure.md) landed: §9, the pages of the firm, the words of `Disclosure` and the give under the setting; §9.1, the rich seed. No rule changed |
| 2026-12-24 | [customer-portal-disclosure.md](../customer-portal/customer-portal-disclosure.md) landed: §9, the Customer reads what they were given on the page Advice. With it every page of this file is built. No rule changed |
| 2026-12-24 | R18, R29, §8.2: the day on which a version was written is the day in New Zealand, and no longer the UTC day. R29 says that a version of the day itself is looked at, as before. A record that was given keeps the state it kept (R34) ([resolved/disclosure-compared-by-utc-day.md](../known-issues/resolved/disclosure-compared-by-utc-day.md)) |
| 2026-12-24 | R26, R29, R32, R34, §1.1: the give of an advice record may name the Adviser who gave the advice, and the state is then that of this person. Two details of `disclosure_required` say "the adviser who gave the advice" in the place of "the customer's adviser". Accepted and landed ([late-advice-of-former-adviser.md](../known-issues/resolved/late-advice-of-former-adviser.md)) |
