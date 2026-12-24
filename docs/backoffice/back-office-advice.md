---
title: Back Office — Advice settings and the risk questionnaire
status: accepted
language: en
created: 2026-12-23
updated: 2026-12-24
related:
  - README.md
  - back-office.md
  - back-office-due-diligence.md
  - ../roadmaps/advice-roadmap.md
  - ../features/risk-profiles.md
  - ../features/advice-assignments.md
  - ../features/advice-records.md
  - ../features/portfolio-purpose.md
  - ../features/tenants.md
  - ../adviser-portal/adviser-portal-advice.md
  - ../adviser-portal/adviser-portal-advice-records.md
  - ../glossary.md
---

# Back Office — Advice settings and the risk questionnaire

Back Office cut for what a SystemAdmin writes with a firm for its advice: the firm's risk questionnaire with its list of risk profiles, and the two advice settings of a Tenant. It is the fourth of the four portal specs of item **AD6** of [advice-roadmap.md](../roadmaps/advice-roadmap.md). It consumes [features/risk-profiles.md](../features/risk-profiles.md), accepted and landed (2026-12-22), and [features/advice-assignments.md](../features/advice-assignments.md), accepted and landed (2026-12-23). Backend contracts live in those Feature Specs. This file owns the page scope, the field bindings, the words and the acceptance rows `BO-A` in the Back Office.

Before this cut a firm's questionnaire was written over the API only, so every Tenant still had the starting example. The setting of AD5 that makes advice a condition of an assign had no form either.

This cut adds a page **Advice** of a Tenant, `/tenants/{id}/advice`, with the questionnaire as it is and the group "Assignments"; a form that writes a new version of the questionnaire, with a try-out of answers; and a page of an earlier version.

It needs **no server change**. The Back Office calls `webapi` with the Bearer of the SystemAdmin, and every route existed.

**Status is `accepted`** (2026-12-23), and it landed on 2026-12-23. The nine points of "Points confirmed" were confirmed on 2026-12-23, as recommended, and the changes of "Changes to other docs" were made when it was accepted.

Nothing on a page of this cut says that a questionnaire is valid, that a score is right, or that a firm which turns the setting on meets a rule (risk-profiles R37; advice-assignments R26). The page checks the shape of what is typed and says what the platform does with it.

Backend prerequisites:

- Landed: `GET /tenants/{tenantId}/risk-questionnaire`, `GET …/risk-questionnaire/versions/{number}`, `PUT …/risk-questionnaire` with `replaces`, and `POST …/risk-questionnaire/preview` (risk-profiles R12, R14, R19). `GET /portfolios?tenantId=`, with the suited profiles of each portfolio (portfolio-purpose R26).
- Landed too: `advice` on `GET /tenants/{id}` and on `PUT /tenants/{id}` (advice-assignments R12).

---

## Current slice

**In**

- A page **Advice** of a Tenant, `/tenants/{id}/advice`: the group "Assignments" with its Save, and the current version of the risk questionnaire, read only, with a list of its versions.
- A form that writes a new version, `/tenants/{id}/advice/risk-questionnaire/new`, filled in from the current version: the name, the profiles and the questions with their answers; a try-out of answers; and a step that says which portfolios name a profile that the new version drops.
- A page of one version, `/tenants/{id}/advice/risk-questionnaire/versions/{number}`.
- A button "Advice" on the tenant detail, and one sentence on the new tenant form.

**Out**

- A draft of a questionnaire, a copy from another Tenant, an import from a file (risk-profiles §2).
- A TenantAdmin who writes the questionnaire or the setting (roadmap Q6). The Adviser Portal reads both.
- The disclosure statement of the firm and the disclosure setting (AD7): the group Disclosure of this page, drawn by [back-office-disclosure.md](back-office-disclosure.md) (accepted and landed 2026-12-24). The review of advice (AD10) is the group "Review of advice" ([advice-review.md](../features/advice-review.md) R47; accepted and landed 2026-12-24). The assumptions of a projection (AD9) are the group "Projection assumptions" ([goal-projections.md](../features/goal-projections.md) R37; accepted and landed 2026-12-23).
- The advice records and the assignments of a Tenant. A SystemAdmin holds no advice permission (advice-records R2).
- Any check of whether a questionnaire is a good one (risk-profiles R11).

---

## Routes

Routes in **bold** are new.

| Path | Who | Notes |
| --- | --- | --- |
| **`/tenants/{id}/advice`** | SystemAdmin | The advice settings and the questionnaire of the Tenant. Reached from the tenant detail page |
| **`/tenants/{id}/advice/risk-questionnaire/new`** | SystemAdmin | The form of a new version |
| **`/tenants/{id}/advice/risk-questionnaire/versions/{number}`** | SystemAdmin | One version, read only |
| **`/tenants/{id}/advice/projection-assumptions/new`** | SystemAdmin | The form of a new version of the projection assumptions (accepted and landed 2026-12-23) |
| **`/tenants/{id}/advice/projection-assumptions/versions/{number}`** | SystemAdmin | One version of them, read only (accepted and landed 2026-12-23) |
| **`/tenants/{id}/advice/disclosure-statement/new`** and **`/tenants/{id}/advice/disclosure-statement/versions/{number}`** | SystemAdmin | The form of a new version of the disclosure statement, and one version, read only. Both are of [back-office-disclosure.md](back-office-disclosure.md) (accepted and landed 2026-12-24) |
| `/tenants/{id}` | SystemAdmin | Gains the button "Advice" beside "Due diligence" |
| `/tenants/new` | SystemAdmin | Gains one sentence under the form |

Another role that reaches a new page is shown `/forbidden`, as for every Back Office page (BO3).

---

## The page Advice

It opens with `GET /tenants/{id}` and `GET /tenants/{id}/risk-questionnaire`. The last group on the page is Disclosure, with a read of its own, `GET /tenants/{id}/disclosure-statement`; [back-office-disclosure.md](back-office-disclosure.md) draws it (accepted and landed 2026-12-24). The heading is "Advice" with the name of the Tenant as a link to `/tenants/{id}`. A Tenant that is not found shows the failure, as the tenant detail page does.

### Assignments

The rules S2 to S5 of [back-office-due-diligence.md](back-office-due-diligence.md) hold for this group: its Save sends `PUT /tenants/{id}` with `name`, `rowVersion` and `advice`, whole, and no other setting of the Tenant; after a 204 the page reads the item again and says "Saved."; a 400 `errors.Advice` is shown at the group, and a 409 above it.

| Field | Member | Notes |
| --- | --- | --- |
| "Assign a portfolio only on advice" (a checkbox) | `assignmentNeedsAdvice` | Under it: "While this is on, a portfolio is assigned to an account only when the assignment names a recommendation for that account and that portfolio, from advice that is in force, was given within the months below, and was accepted by the customer. Assignments that exist are not touched, and no rebalance is stopped." |
| "Advice may be this many months old" | `adviceMonths` | A whole number from 1 to 120. Shown always, and read by the platform only while the checkbox is on |

Turning the checkbox on and pressing Save first asks: "Turn this on for <tenant>? From then the people of the firm can assign a portfolio only with advice. Check with the firm that it records its advice on the platform." Turning it off asks nothing.

### Review of advice

[advice-review.md](../features/advice-review.md) R34 to R36, R47; accepted and landed 2026-12-24. The second group, under "Assignments". The rules S2 to S5 of [back-office-due-diligence.md](back-office-due-diligence.md) hold for it too: its Save sends `PUT /tenants/{id}` with `name`, `rowVersion` and `adviceReview`, whole, and no other setting of the Tenant; after a 204 the page reads the item again and says "Saved."; a 400 `errors.AdviceReview` is shown at the group, and a 409 above it.

Under the heading: "When the people of the firm are told to look at advice again. Nothing here stops an assignment, a rebalance or an order."

| Field | Member | Notes |
| --- | --- | --- |
| "Advice is due for review after this many months" | `reviewMonths` | A whole number from 1 to 120, or empty for none |
| "A risk profile is asked again after this many months" | `riskProfileMonths` | A whole number from 1 to 120, or empty for none |
| "The fact find was changed after the advice" (a checkbox) | `kinds` holds `FactFindChanged` | |
| "The customer's risk profile is another one than the advice rests on" | `RiskProfileChanged` | |
| "The firm changed which risk profiles a portfolio suits" | `SuitedProfilesChanged` | For the accounts that follow the portfolio on advice |
| "The firm changed the target weights of a portfolio" | `PortfolioWeightsChanged` | For the same accounts |
| "An account follows a portfolio and names no advice" | `AssignedWithoutAdvice` | |

Saving with the last checkbox newly ticked first asks: "Turn this on for <tenant>? At the next daily check every assignment of the firm that names no advice gets a reason." Nothing else asks.

Under the group: "Two reasons are always raised: an assessment that advice rests on was withdrawn, and an account that follows advice which was replaced or withdrawn. These numbers are a start. Set them from the firm's own advice process."

### Risk questionnaire

Read only on this page.

- "Version <n>: <name>", with "written <instant>" or, for version 1, "the example that comes with the platform". For version 1, while it is the current one, a notice: "This firm still has the example questionnaire. It shows the shape. Nobody has tested whether it measures anything, and the firm should have its own."
- "Risk profiles, from the least risk to the most": a table of Name, Description, "From a score of" (`scoreFrom`, or "Set by a person only").
- "Questions": each with its number, its kind in words ("Counts towards the score", "Can lower the profile"), its text, and its answers as a table of Answer, Score, Ceiling.
- "The lowest possible score is <a> and the highest is <b>."
- "Earlier versions": a link per number below the current one, to its page. With none the line is left out.
- The button "Write a new version".

### Projection assumptions

[goal-projections.md](../features/goal-projections.md) R37; accepted and landed 2026-12-23. The third group, under "Risk questionnaire", read only on this page, from `GET /tenants/{id}/projection-assumptions`.

- "Version <n>", with "written <instant>" or, for version 1, "the starting values that come with the platform". For version 1, while it is the current one, a notice: "This firm still has the starting assumptions. They are the rates that the regulations set for the yearly projection of a KiwiSaver member, and the firm should state its own."
- The `basis`, left out when it is `null`.
- "Inflation", "Growth of what a customer adds each year" and "Return while a sum is spent", each as "<x> % a year".
- "Return a year, after fees and tax": a table with one row for each profile of the firm's current list, in its order, with its percentage or "No return: no projection can assume this profile"; under them a row for each return whose profile is not on the list, with "No longer a risk profile of the firm".
- "Earlier versions": a link per number below the current one, to its page. With none the line is left out.
- The button "Write a new version".

**The form**, `/tenants/{id}/advice/projection-assumptions/new`, starts with the content of the current version: "Where the firm takes its figures from" (`basis`, at most 500 characters, with the hint "A customer reads this under a projection."), the three percentages, and one row for each profile of the current list with a percentage that may be left empty. A return whose profile is no longer on the list is not carried over, and the form names it. The page checks that the three percentages are there, that each percentage is from 0 to 20 with at most 2 decimal places, and that at least one profile has a return; every other check is the server's, and a 400 is shown at its field. "Save" sends the whole document with `replaces`. After a 204 the page Advice says "Version <n> is now the firm's projection assumptions. The projections of advice that was given are not changed." A 409 is shown as the questionnaire form shows it.

**The page of a version**, `…/projection-assumptions/versions/{number}`: the block above for one version, with the heading "Version <n> of the projection assumptions of <tenant>" and, when it is not the current one, "This version is no longer the current one. The projections that used it still read by it." No action.

### The page of a version

The questionnaire block of the page Advice, read from `GET …/versions/{number}`, with `GET /tenants/{id}` for the name and `GET /tenants/{id}/risk-questionnaire` for the number of the current one; with the heading "Version <n> of the risk questionnaire of <tenant>" and, when it is not the current one, "This version is no longer the current one. The assessments that answered it still read by it." No action.

---

## The form of a new version

`/tenants/{id}/advice/risk-questionnaire/new`. It reads the current version and starts with its content, so a small change is a small edit. It holds one document and sends it whole (risk-profiles R12).

| Part | Fields | Notes |
| --- | --- | --- |
| Name | "Name of this version" | Required, at most 100 characters. It starts empty: the name of the example is not carried over |
| Profiles | Rows of Name, Description and "From a score of", with "Add a profile", a remove button and up and down buttons on each | 2 to 10 rows, in the order from the least risk to the most. "From a score of" may be empty: "Set by a person only" |
| Questions | Cards, each with its kind (two choices), its text, and its answers as rows; "Add a question", a remove button and up and down buttons on each card | 1 to 40 cards |
| Answers of a question | Rows of the text and, for a question that counts towards the score, "Score" (0 to 100), or, for one that can lower the profile, "Ceiling" (a select of the profiles of the form, and "None") | 2 to 6 rows |

- Renaming a profile renames it in every ceiling select of the form. Removing a profile that an answer names as its ceiling sets that answer to "None" and says so at the answer.
- Under the profiles: "The first profile that has a score starts at 0, and the scores rise down the list." Under the questions: "The platform adds up the scores of the answers. An answer with a ceiling can only lower the profile; it never adds to the score."
- The page checks what it can before it sends, each with a sentence at its part: a name; 2 to 10 profiles with names used once; a first score of 0 and rising scores; at least one question that counts towards the score; 2 to 6 answers on each question; a text on every row; a score on every answer that counts. Every other check is the server's, and a 400 at `errors.Name`, `errors.Profiles` or `errors.Questions` is shown at its part with the server's sentence.

**Try answers.** A panel beside the questions: one select per question with its answers, and the outcome under them. It sends nothing while the form differs from a stored version: the outcome is worked out by the page for the document in the form, and the panel says "Worked out here, for the questions as you have them now. The platform works it out again when an adviser records an assessment." (point 4).

**Save.** It first reads `GET /portfolios?tenantId=<id>` and compares the profile names of the form with the suited profiles of the firm's portfolios. When a name that a portfolio states is not in the form, a step lists each such portfolio with the names it would lose: "These portfolios name a risk profile that this version does not have. The name stays on the portfolio and is marked as no longer on the firm's list, until a person of the firm states its purpose again." with "Save anyway" and "Back to the form". Then it sends `PUT …/risk-questionnaire` with `replaces`, the number of the version the form was read from.

- After a 204 the page opens `/tenants/{id}/advice` and says "Version <n> is now the firm's questionnaire. The assessments that exist are not changed."
- A 409 says "Someone wrote a new version while this form was open. Open the new version and make your change again." with a link to the page Advice. What was typed stays on the screen until the person leaves.

---

## The tenant pages

- `/tenants/{id}` gains the button "Advice" beside "Due diligence", which opens `/tenants/{id}/advice`.
- `/tenants/new` gains one sentence under the form: "A new tenant starts with the example risk questionnaire and with assignments that need no advice. Both are changed on its Advice page."

---

## Acceptance (BO-A)

| ID | Behaviour |
| --- | --- |
| BO-A1 | `/tenants/{id}/advice` opens with `GET /tenants/{id}` and `GET /tenants/{id}/risk-questionnaire`, and shows "Advice" with the name of the Tenant as a link to its page. A Tenant that is not found shows the failure. |
| BO-A2 | The group Assignments shows the checkbox and the months from `advice`. Its Save sends `PUT /tenants/{id}` with `name`, `rowVersion` and `advice`, and with every other setting of the Tenant left out or `null`. After the 204 the page reads the item again and says "Saved.". |
| BO-A3 | Turning the checkbox on asks its question before the Save is sent, and turning it off asks nothing. The months field takes a whole number from 1 to 120, and the Save is disabled while it is empty. |
| BO-A4 | A 400 `errors.Advice` is shown at the group with the server's sentence, and a 409 above it as "This tenant changed. Reload the page.". |
| BO-A5 | The questionnaire block shows the version with its name and when it was written, the profiles in their order with "Set by a person only" for one with no score, each question with its kind in words and its answers with a score or a ceiling, and the lowest and the highest score. |
| BO-A6 | For version 1 the block says that it is the platform's example, with its notice while it is the current one. For a written version there is no notice. |
| BO-A7 | "Earlier versions" links every number below the current one. The page of a version shows that version read only, and says that it is no longer current when it is not. |
| BO-A8 | The form opens with the content of the current version and an empty name. Profiles and questions can be added, removed and moved, within their limits. |
| BO-A9 | Renaming a profile renames it in every ceiling select. Removing a profile sets the answers that named it to "None" and says so. The kind of a question decides whether its answers show a score or a ceiling. |
| BO-A10 | The page shows its own sentences for the checks it makes and does not send while one fails. A 400 of the server is shown at the part of its key. |
| BO-A11 | "Try answers" shows the score, the profile of the score, the ceiling with its questions and the worked-out profile for the document in the form, with its sentence, and sends no call. Its outcome equals what the server's preview gives for the same document once it is stored. |
| BO-A12 | Save reads the portfolios of the Tenant. With a portfolio whose suited profile is not in the form it shows the step with each portfolio and name; without one it sends at once. |
| BO-A13 | Save sends the whole document with `replaces`. After the 204 the page Advice shows the new version and its sentence. A 409 shows its sentence and the link. |
| BO-A14 | The tenant detail shows the button "Advice", and the new tenant form its sentence. |
| BO-A15 | A caller who is not a SystemAdmin is shown `/forbidden` on the three routes. |
| BO-A16 | No page of this cut holds the words "valid", "validated", "suitable" or "compliant". |
| BO-A17 | Accepted and landed 2026-12-23 ([goal-projections.md](../features/goal-projections.md) R37). The page Advice shows the group "Projection assumptions" with the version, its origin, the notice of the starting values while version 1 is current, the basis, the three percentages and the table of returns, with a profile that has no return and a return whose profile left the list, and links to the earlier versions. |
| BO-A18 | Accepted and landed 2026-12-23 ([goal-projections.md](../features/goal-projections.md) R9, R37). The form starts with the content of the current version, has a row for each profile of the current list, and sends the whole document with `replaces`. Its own checks stop a send; a 400 is shown at its field and a 409 with its sentence; after a 204 the page Advice names the new version. |
| BO-A19 | Accepted and landed 2026-12-23 ([goal-projections.md](../features/goal-projections.md) R37). The page of a version shows it with no action and says when it is no longer the current one. BO-A15 and BO-A16 hold for the two new pages. |
| BO-A20 | Accepted and landed 2026-12-24 ([advice-review.md](../features/advice-review.md) R47). The page Advice shows the group "Review of advice" under "Assignments", with the two numbers and the five checkboxes of the item, an empty number for `null`, and the sentences over and under the group. |
| BO-A21 | Accepted and landed 2026-12-24 ([advice-review.md](../features/advice-review.md) R34, R47). Its Save sends `name`, `rowVersion` and `adviceReview`, whole, and no other setting; an empty number is sent as `null`; a 400 `errors.AdviceReview` is shown at the group and a 409 above it. |
| BO-A22 | Accepted and landed 2026-12-24 ([advice-review.md](../features/advice-review.md) R36, R47). Saving with "An account follows a portfolio and names no advice" newly ticked first asks its question; no other change asks. The tenant form sends no `adviceReview`. |

---

## Tests

The Back Office tests of `tests/Application.FunctionalTests/BackOffice` are the executable form of the rows. What a page does over the interactive circuit is tested in plain classes. The questionnaires they read are in `RiskQuestionnaireDocuments.cs`: the starting one, and one that a firm wrote.

| Rows | Where |
| --- | --- |
| BO-A2, BO-A5, BO-A7, BO-A12, BO-A13 | `BackOfficeApiTests.cs`: the PUT of the group with what it leaves out; the reads of a questionnaire and of a version; the PUT of a questionnaire with `replaces`; the portfolios, page after page |
| BO-A8 to BO-A10, BO-A12, BO-A13 | `RiskQuestionnaireFormTests.cs` |
| BO-A11 | `RiskTryOutTests.cs`, which gives the same outcome as `RiskQuestionnaireVersion.Outcome` for the document the form sends, for the starting questionnaire, a written one and a changed form, 3,000 sets of answers each |
| BO-A2, BO-A3 | `AdviceSettingsFormTests.cs` |
| BO-A1 to BO-A3, BO-A5 to BO-A8, BO-A11, BO-A13, BO-A14 | `BackOfficeAdviceTests.cs`, a part of `BackOfficePageTests`: the prerendered pages over the stub, for a Tenant on the starting values and for one with a written version |
| BO-A4 | `BackOfficeValidationErrorsTests.cs` |
| BO-A15 | `BackOfficeForbiddenTests.cs` |
| BO-A16 | `BackOfficeAdviceWordsTests.cs`, which reads the sources of the pages |
| BO-A20, BO-A21 | `AdviceReviewSettingsFormTests.cs`; `BackOfficeAdviceTests.cs`, for the group as it is drawn; `BackOfficeApiTests.cs`, for the PUT with what it leaves out |
| BO-A22 | `AdviceReviewSettingsFormTests.cs` |

What the server decides is not proved here: the shape of a version, what a set of answers gives, the stale `replaces`, the gate of the setting.

The pages were looked at in a browser before the cut landed, wide and narrow, and used there, with a stub in place of the platform API: a form filled in and saved, a refusal of each kind, the step of the portfolios, the try-out, and the setting turned on and off.

---

## Points confirmed

Each point states the recommendation, which the sections above are written by, and the alternative. All nine were confirmed on 2026-12-23, as recommended.

1. **One page "Advice" of a Tenant, beside "Due diligence".** Recommended: the roadmap asks for "the settings of a Tenant for advice", and the later items add groups to it (AD7, AD9, AD10). Alternative: the two settings as a seventh group of the due diligence page, which mixes two laws on one page (roadmap P3).
2. **The questionnaire is read on the page and written on a form of its own.** Recommended: it is a large document that becomes a version when it is saved, so it has no Save per part. Alternative: an editor on the page itself.
3. **The form starts from the current version, with an empty name.** Recommended: most changes are small, and a version named "Starting example" that a firm changed would mislead. Alternative: an empty form.
4. **The try-out is worked out by the page.** Recommended: the server's preview takes answers to a stored version only (risk-profiles R19; since 2026-12-24 the current one or an earlier one), and the person wants to try the questions they are writing. The Back Office does not reference the Domain assembly, so the page repeats the four rules of an outcome (risk-profiles R15 to R18) in a plain class of its own, and a test in the functional test project, which references both, holds it equal to `RiskQuestionnaireVersion.Outcome`. Alternative A: a server change, so that the preview takes a document that is not stored. Alternative B: no try-out until the version is saved, then the server's preview on the page Advice.
5. **The page says which portfolios name a profile that the new version drops, and saves anyway.** Recommended: a new version changes no portfolio (risk-profiles R13), and the name stays and is marked. The firm should hear it before, and the write is not refused. This is the open point of the portfolio purpose spec. Alternative: no step.
6. **The page checks the shape it can check, and the server the rest.** Recommended: a sentence at the part is better than a round trip for a missing name. Alternative: the server only.
7. **Turning the setting on asks once.** Recommended: it is the one setting of advice that stops something, and with it on a firm that names no advice cannot assign. Alternative: no question, as the other settings of a Tenant have none.
8. **A SystemAdmin reads no advice record here.** Recommended: the role holds no advice permission. Alternative: a count of the firm's assignments with no advice beside the setting, which needs a read that does not exist.
9. **No seed.** Recommended: every seeded Tenant keeps the starting questionnaire and the setting off, so that the portals show the first day of a firm. Alternative: the rich seed writes a version 2 for the demo Tenant.

### Found while writing

- **The Back Office host does not reference the Domain assembly.** It references `Shared` and `ServiceDefaults` only, and calls `webapi` for everything else. So the try-out is a second copy of four small rules, held equal to the first by a test (point 4).
- **A ceiling is the name of a profile of the same document.** The form keeps it as a reference to a row, so that a rename follows; the document it sends holds the name (risk-profiles R10).
- **The name of version 1 is "Starting example".** The form does not carry it over (point 3).
- **`adviceMonths` is stored while the setting is off.** The page shows it always, so that turning the setting on does not surprise with a value nobody saw.
- **A SystemAdmin reads the portfolios of a Tenant with `tenantId`** (portfolios R17), which is what the step of point 5 uses.

### Settled while building

- **The notice of the example is shown only while version 1 is the current one.** It says that the firm still has the example, which is not so on the page of version 1 of a firm that wrote its own. That page still says "the example that comes with the platform" (BO-A6).
- **An answer that counts needs a score, and the page says so.** The try-out needs it too. The first list of the page's checks did not name it (BO-A10).
- **A question keeps the scores and the ceilings of its answers when its kind is changed**, and sends the one that its kind reads. A change of the kind and back loses nothing (BO-A9).
- **The step of the portfolios takes the place of the form until it is answered.** "Back to the form" shows the form as it was (BO-A12).
- **"Save anyway" of a form that another write overtook brings the form back** with the sentence of the 409, and what was typed.
- **The page Advice reads the number of the version that was written from its address**, `?written=<n>`, and says its sentence only while that version is the current one (BO-A13).

---

## Still open

- A TenantAdmin who writes the questionnaire (roadmap Q6).
- A draft, and a try-out of a version by an Adviser before it is in force.
- How many assessments answered each version, on the page of a version.
- Disclosure (AD7) has its spec and the rows BO-DS1 to BO-DS18 ([back-office-disclosure.md](back-office-disclosure.md); accepted and landed 2026-12-24). The review of advice (AD10) has its spec and the rows BO-A20 to BO-A22 ([advice-review.md](../features/advice-review.md); accepted and landed 2026-12-24). The assumptions of a projection (AD9) have their spec and the rows BO-A17 to BO-A19 (accepted and landed 2026-12-23).

---

## Changes to other docs

Made on 2026-12-23, when this file was accepted. The rows of the landing were made with the code.

| Doc | Change |
| --- | --- |
| [back-office.md](back-office.md) | Routes: the three routes. The tenant detail has the button "Advice" |
| [README.md](README.md) | The row of this file |
| [back-office-due-diligence.md](back-office-due-diligence.md) | "The tenant pages": the button "Advice" is beside "Due diligence". No rule changes |
| [features/risk-profiles.md](../features/risk-profiles.md) | §9: the Back Office page of a questionnaire is this file. "Still open": the draft stays open. History row |
| [features/portfolio-purpose.md](../features/portfolio-purpose.md) | "Still open": the page that says how many portfolios name a dropped profile is this file. History row |
| [features/advice-assignments.md](../features/advice-assignments.md) | §9: the form of the setting is this file. History row |
| [features/tenants.md](../features/tenants.md) | R32, R33: the pages that write them |
| [advice-roadmap.md](../roadmaps/advice-roadmap.md) | §9 step 6 and its list of portal specs: accepted |
| [docs/README.md](../README.md), [function-plan.md](../function-plan.md) | "Current work" names this file as open |

---

## History

What changed in this file after it was written. The text of each change is in git.

| Date | Change |
| --- | --- |
| 2026-12-23 | Written, for review. Nine points wait for confirmation |
| 2026-12-23 | Accepted. The nine points confirmed, as recommended; "Changes to other docs" made. Not landed |
| 2026-12-23 | Landed. BO-A6 and BO-A10 as built: the notice only while version 1 is current, and a score on every answer that counts. "Tests" says where the tests are, the suggested cuts are gone, and "Settled while building" is new |
| 2026-12-23 | [goal-projections.md](../features/goal-projections.md): "Routes" gains two pages, "The page Advice" the group "Projection assumptions" with its form and the page of a version, and the acceptance table the rows BO-A17 to BO-A19. Accepted, not landed |
| 2026-12-23 | [goal-projections.md](../features/goal-projections.md): BO-A17 to BO-A19 landed as written |
| 2026-12-24 | [advice-review.md](../features/advice-review.md): the group "Review of advice" under "Assignments", with its fields, its question and its sentences; BO-A20 to BO-A22; "Out" and "Still open". Accepted, not landed |
| 2026-12-24 | [advice-review.md](../features/advice-review.md): BO-A20 to BO-A22 landed as written |
| 2026-12-24 | [back-office-disclosure.md](back-office-disclosure.md): "Routes" gains two pages, "The page Advice" the group Disclosure, last on the page, which that file draws; "Out" and "Still open". No row of this file changed. Accepted, not landed |
| 2026-12-24 | [back-office-disclosure.md](back-office-disclosure.md): the two pages and the group Disclosure landed as written |
