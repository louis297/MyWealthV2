---
title: Adviser Portal — Advice tab: fact find and risk profile
status: accepted
language: en
created: 2026-12-23
updated: 2026-12-24
related:
  - README.md
  - frontend-conventions.md
  - adviser-portal.md
  - adviser-portal-page-structure.md
  - adviser-portal-page-pass.md
  - adviser-portal-due-diligence.md
  - adviser-portal-advice-records.md
  - ../roadmaps/advice-roadmap.md
  - ../features/fact-finds.md
  - ../features/risk-profiles.md
  - ../features/advice-records.md
  - ../features/net-worth.md
  - ../features/compliance-role.md
  - ../features/customers.md
  - ../features/rich-demo-seed.md
  - ../features/bff-adviser-portal.md
  - ../customer-portal/customer-portal-advice.md
  - ../backoffice/back-office-advice.md
  - ../glossary.md
---

# Adviser Portal — Advice tab: fact find and risk profile

Portal cut for what advice rests on: the fact find of a Customer and the risk profile. It is the first of the four portal specs of item **AD6** of [advice-roadmap.md](../roadmaps/advice-roadmap.md), "pages for the first five items", and it draws the items **AD1** and **AD2**. It consumes [features/fact-finds.md](../features/fact-finds.md) and [features/risk-profiles.md](../features/risk-profiles.md), both accepted and landed (2026-12-22). Backend contracts live in those Feature Specs. This file owns the page scope, the field bindings, the words and the acceptance rows `AV` in the Adviser Portal.

Before this cut a firm could write a fact find and record a risk profile assessment over the API only.

This cut adds a tab **Advice** to the customer page, with two sections, and the pages under it: the form of the fact find, the form that records an assessment, and the page of one assessment. The advice records are a third section of the same tab, drawn by [adviser-portal-advice-records.md](adviser-portal-advice-records.md).

It needs **one server change**, in "Server part": the rich seed gives some of its Customers a fact find and an assessment. No route, table, permission or problem code.

**Status is `accepted`** (2026-12-23), and it landed on 2026-12-23. The eleven points of "Points confirmed" were confirmed on 2026-12-23, as recommended, and the changes of "Changes to other docs" were made when it was accepted. No mockup was drawn for it: the pages were looked at in a browser before the cut landed ("Tests").

Nothing on a page of this cut says that a fact find is enough for advice, that a questionnaire measures anything, or that a profile suits a Customer (fact-finds R33; risk-profiles R37; roadmap P6). A page says what the Customer told the firm, what the answers add up to by the firm's own table, and what a person of the firm set.

Backend prerequisites (landed):

- `GET` and `PUT /users/customers/{customerId}/fact-find` (fact-finds R23 to R26).
- `GET /users/customers/{customerId}/risk-profile`, `GET …/risk-profile/assessments/{assessmentId}`, `POST …/risk-profile/assessments` and `POST …/assessments/{assessmentId}/withdraw` (risk-profiles R21, R26, R29, R30).
- `GET /tenants/{tenantId}/risk-questionnaire`, `GET …/risk-questionnaire/versions/{number}` and `POST …/risk-questionnaire/preview` (risk-profiles R14, R19). An assessment is recorded on the current version, or on an earlier one for answers of its time, and the preview takes any version (risk-profiles R19, R21; 2026-12-24).
- `GET /currencies` for the currency of a line.

Session stays the BFF cookie. All calls go through `/api`.

---

## Current slice

**In**

- On the customer page, the tab **Advice** (`/customers/:id/advice`), third in the row.
- Its section **Fact find**: the four parts with the day of each, what is missing, the sums of the lines, and the net worth the platform holds beside them.
- The form of the fact find (`/customers/:id/advice/fact-find/edit`).
- Its section **Risk profile**: the risk profile of the Customer with the assessment it comes from, and every assessment the Customer has.
- The form that records an assessment (`/customers/:id/advice/risk-profile/new`), with the preview of what the answers give.
- The page of one assessment (`/customers/:id/advice/risk-profile/assessments/:assessmentId`), with its withdrawal.
- The server part.

**Out**

- The advice records, their forms and their list: [adviser-portal-advice-records.md](adviser-portal-advice-records.md). The page of one version of a fact find is there too, since a kept version comes with the advice record.
- The risk questionnaire as a page that a SystemAdmin writes: [back-office-advice.md](../backoffice/back-office-advice.md). This portal reads it.
- What the Customer reads: [customer-portal-advice.md](../customer-portal/customer-portal-advice.md).
- A mark on the Customers list for a Customer with no fact find or no risk profile, and a filter (fact-finds R28; risk-profiles R32).
- A fold of the lines of a fact find into one currency (fact-finds point 6).
- A comparison of a part of the fact find with an answer of an assessment (risk-profiles R34).
- A projection of a goal, which is on an advice record (AD9; [goal-projections.md](../features/goal-projections.md), accepted and landed 2026-12-23), and a notice that a fact find or a profile is old (AD10).
- A draft of an assessment that is saved before it is recorded. The form keeps what was chosen while it is open and nowhere else.

---

## Routes

Routes in **bold** are new.

| Path | Who | Notes |
| --- | --- | --- |
| **`/customers/:id/advice`** | TenantAdmin, Adviser, ComplianceOfficer | The tab Advice |
| **`/customers/:id/advice/fact-find/edit`** | TenantAdmin, Adviser | The form of the fact find |
| **`/customers/:id/advice/risk-profile/new`** | TenantAdmin, Adviser | The form that records an assessment. With `?from=<assessmentId>` it records a withdrawn assessment again (AV19) |
| **`/customers/:id/advice/risk-profile/assessments/:assessmentId`** | as the tab | The page of one assessment |
| `/customers/:id` and its other tabs | as today | The tab row gains Advice |

- The customer page has the tabs **Accounts**, **Due diligence**, **Advice**, **Performance**, **Tax details**, **Bank accounts** and **Reports**, in this order: seven. For a ComplianceOfficer: **Due diligence**, **Advice**, **Accounts** and **Bank accounts**, read only. The limit of [adviser-portal-page-structure.md](adviser-portal-page-structure.md) PS7 becomes seven (point 1).
- Every page of this cut shows the header of the Customer and the tabs with Advice current, and the nav item Customers is current (PS34). The forms are pages of their own and return to the tab (PS8).
- A person **may write** when their role is TenantAdmin or Adviser. A ComplianceOfficer reads: the tab shows no action for the role, the two form routes show the sentence "Your role reads this and does not change it.", and the page sends no write.
- A Customer the caller cannot see is the "Not found" of the customer page, as today.

---

## Session

Unchanged. A ComplianceOfficer opens the tab and the page of an assessment; they join the routes of compliance-role R23.

---

## Calls

`C` stands for `/users/customers/{customerId}`. `T` stands for `/tenants/{tenantId}` with the Tenant of the signed-in person.

| Call | When | Notes |
| --- | --- | --- |
| `GET C/fact-find` | The tab; the form | The whole item, with `missing`, `totals` and `netWorth` |
| `PUT C/fact-find` | "Save" of the form | The whole document, with the `rowVersion` of the read |
| `GET C/risk-profile` | The tab; the page of an assessment, for a person who may write | `current`, `assessments`, `currentQuestionnaireVersion`. The page reads it for the sentences of the dialog "Withdraw" (AV20) |
| `GET C/risk-profile/assessments/{assessmentId}` | The page of an assessment | |
| `GET T/risk-questionnaire` | The form of an assessment | The current version |
| `GET C/risk-profile/assessments/{assessmentId}`, then `GET T/risk-questionnaire/versions/{number}` | The form with `?from=` | The withdrawn assessment and the version it answered; the current version is not read |
| `POST T/risk-questionnaire/preview` | "Work out" on that form | `{ version, answers }`; stores nothing |
| `POST C/risk-profile/assessments` | "Record" | Returns `{ id }` |
| `POST C/risk-profile/assessments/{assessmentId}/withdraw` | "Withdraw", with a note | |
| `GET /currencies?enabledOnly=true` | The form of the fact find | The currency of a line |

All of them are under the prefixes `/users`, `/tenants` and `/currencies`, which the BFF proxies. The tab sends the reads of its sections, and `GET /users/customers/{id}/advice-review` for the line above them, and no other (PS5); with the section Disclosure also `GET C/disclosures` ([adviser-portal-disclosure.md](adviser-portal-disclosure.md); accepted and landed 2026-12-24). They are read again each time the tab is opened (DB5 of [adviser-portal-due-diligence.md](adviser-portal-due-diligence.md)).

---

## Words

| Value | Shown as |
| --- | --- |
| `missing`: `FinancialSituation`, `Needs`, `Goals` | "Financial situation", "Needs", "Goals" |
| Kind of a line: `Income`, `Spending`, `Asset`, `Debt` | "Income (a year)", "Spending (a year)", "Asset", "Debt" |
| Importance of a goal: `Essential`, `Important`, `NiceToHave` | "Essential", "Important", "Nice to have" |
| Kind of a question: `Tolerance`, `Capacity` | "Counts towards the score", "Can lower the profile" |
| `departure`: `None`, `Lower`, `Higher` | nothing; "Set lower than the answers give"; "Set higher than the answers give" |
| `aboveCeiling` `true` | "Above the ceiling that the answers set" |
| `profileOnList` `false` | "This profile is no longer on the firm's list." |
| An assessment that is current, in force and not current, withdrawn | "Current", "Earlier", "Withdrawn" |

No word of this cut has a tone of attention or of success. A departure, a profile above the ceiling and a missing part are plain text: each says what the record holds, and none says that something is wrong (risk-profiles R28; fact-finds R20). The words "suitable", "appropriate", "valid" and "risk rating" are on no page of this cut (AV17).

---

## The tab Advice

`/customers/:id/advice`. Two sections in this cut, top to bottom: Fact find, Risk profile. [adviser-portal-advice-records.md](adviser-portal-advice-records.md) (accepted and landed 2026-12-23) adds a third under them, Advice records, and two lines to the section Fact find: that advice rests on the working version when it is kept, and the links to the earlier versions. Above them one sentence: "What your firm holds for its advice to this customer. The customer reads it in their portal, except who wrote it." [advice-review.md](../features/advice-review.md) (R45; accepted and landed 2026-12-24) adds one line above the sections, which says whether the Customer is due for advice review, with a link to the Review page; that page is in [adviser-portal-advice-records.md](adviser-portal-advice-records.md), "The review of advice". [adviser-portal-disclosure.md](adviser-portal-disclosure.md) (accepted and landed 2026-12-24) adds a fourth section, last on the tab, Disclosure, and draws it.

### Fact find

| Shows | From | Notes |
| --- | --- | --- |
| "No fact find yet." and, for a person who may write, the button "Start the fact find" | `version` `null` | Nothing else of the section |
| "Still missing: <names>." or "Every part holds something." | `missing` | Under it, always: "This says which parts hold something. It does not say that the facts are enough for a piece of advice." |
| **Financial situation**: "Said on <day>", or "Not asked yet." | `situation` | |
| A table of the lines: What, Kind, Amount | `situation.lines` | In the order of the read. The amount with its currency |
| "Can put aside in a year: <amount>" | `situation.savingsPerYear` | Left out when `null` |
| The note | `situation.note` | As paragraphs |
| "Sums of the lines", one row per currency: Income, Spending, Assets, Debts | `totals` | Left out when empty. Nothing is subtracted and nothing is folded |
| **Needs** and **Investment experience**: "Said on <day>" and the text, or "Not asked yet." | `needs`, `experience` | |
| **Goals**: "Said on <day>" and a table: Goal, Importance, Amount in today's money, By | `goals.items` | An empty amount and an empty day are "—" |
| **On the platform**: the folded total with its currency and time, and a link "Net worth" to the tab Accounts | `netWorth.folded`, `netWorth.asOf` | Under it: "What the customer holds in accounts with your firm and in accounts recorded here. Debts are not counted in it, so do not add it to the sums above." |
| "Last changed <instant> by <name>" | `updatedAt`, `updatedBy` | |
| "Edit the fact find" | | For a person who may write. Opens the form |

### The form of the fact find

`/customers/:id/advice/fact-find/edit`. It reads the fact find and sends the whole document, built from the read by one function, so that a part the form does not show is never cleared (fact-finds R25).

| Field | Sends | Notes |
| --- | --- | --- |
| For each of the four parts, a checkbox "Asked" and a date "The customer said this on" | `null` for a part that is not ticked; `statedOn` | A part that is ticked for the first time gets today's date; the date of a part that exists is never changed by the form itself. Unticking a part that holds something asks: "This removes what is written in this part." |
| Lines: rows of Kind, What, Amount, Currency, with "Add a line" and a remove button per row | `situation.lines` | The currency starts as the reporting currency of the Tenant. At most 50 rows; the 50th hides "Add a line" |
| "Can put aside in a year": an amount and a currency | `situation.savingsPerYear` | Both empty sends `null` |
| "Anything else about their situation" | `situation.note` | |
| "What the customer needs" | `needs.text` | |
| "What the customer has invested in before" | `experience.text` | The hint: "If they have never invested, say so." |
| Goals: rows of Goal, Importance, Amount in today's money with a currency, By (a date), with "Add a goal" and a remove button | `goals.items` | A goal that was read keeps its `id`; a new row has none. At most 20 |

- Under the lines: "Lines are for what is not an account here: a salary, a home, a mortgage. Accounts with your firm and accounts recorded here are counted from the platform." (fact-finds R10).
- "Save" sends `PUT C/fact-find` and returns to the tab. A 400 is shown at its part by its key (`errors.Lines` under the lines, `errors.Goals` under the goals, and so on). A 409 shows "Someone saved this while you were writing, so yours is not saved. Load what they saved and lose what you typed, or keep yours: the next save then replaces theirs.", reads the fact find again, and offers "Load what they saved" and "Keep mine". "Save" is disabled until one is chosen, and neither sends anything (AV7).
- "Cancel" returns to the tab and sends nothing.

### Risk profile

| Shows | From | Notes |
| --- | --- | --- |
| "No risk profile yet." and, for a person who may write, "Record an assessment" | `current` `null` | With earlier assessments that are all withdrawn, the table below is still shown |
| "Risk profile: <profile>" with its description under it | `current.profile`, `current.profileDescription` | |
| "From the answers the customer gave on <day>, to version <n> of your firm's questionnaire (<name>)." | `current.statedOn`, `questionnaireVersion`, `questionnaireName` | With a link "The answers" to the page of the assessment |
| "The answers add up to <score>, which your firm's table reads as <profile>." | `score`, `scoreProfile` | |
| "Answers <numbers> set a ceiling of <profile>." | `ceiling`, `ceilingFrom` | Left out with no ceiling |
| The words of `departure`, `aboveCeiling` and `profileOnList`, and the reason | `reason` | Each only when it applies |
| "Your firm's questionnaire is now version <n>. This assessment answers version <m>." | `currentQuestionnaireVersion` | Only when the two differ. It asks for nothing |
| A table "Assessments": Said on, Profile, Compared with the answers, Recorded, Status | `assessments` | In the order of the read. A row opens the page of the assessment |
| "Record an assessment" | | For a person who may write |

### The form that records an assessment

`/customers/:id/advice/risk-profile/new`. It reads the current questionnaire.

- When `starting` is `true`, a notice at the top: "This is the example questionnaire that comes with the platform. Nobody has tested whether it measures anything. Your firm can have its own written." (risk-profiles R7, R37).
- "The customer gave these answers on": a date, today to start.
- Each question in the order of the version, with its text and one radio button per answer. The score and the ceiling of an answer are not shown beside it while the person asks the questions; a switch "Show what each answer counts for" shows them.
- "Work out" is enabled when every question has an answer. It sends the preview and shows the outcome with the sentences of the section Risk profile. Changing an answer hides the outcome until "Work out" is pressed again.
- After an outcome: "The profile you set" as a select of the profiles of the version, in the firm's order, starting at the worked-out profile. While it is the worked-out profile no reason is asked and `profile` is sent as `null`. With another, "Why you set another profile" is required. Under the select: "The platform works out a profile from your firm's own table. You set the profile, and you may set another with a reason."
- "Anything else that was said": the note, with the hint "For a company or a trust, say who answered." (risk-profiles R4, R24).
- "Record" is enabled once there is an outcome for the answers shown. It sends `POST C/risk-profile/assessments` and opens the page of the new assessment. A 400 `errors.QuestionnaireVersion` shows "Your firm's questionnaire changed while this form was open. Start again with the new questions." with a button that reads the questionnaire again and clears the answers. Any other 400 is shown at its field.
- Nothing of the answers is kept when the form is left (AV16).

**Recording a withdrawn assessment again** (AV19). With `?from=<assessmentId>` the form is headed "Record the assessment again". It reads that assessment and the version of the questionnaire it answered, which may be an earlier one than the firm's questionnaire of now (risk-profiles R21), and opens with the questions of that version and with the day, the answers and the note of the assessment.

- A notice at the top: "You are recording again the assessment of <day>, which was withdrawn. These are the questions of version <n> of your firm's questionnaire (<name>), which it answered. Correct what was wrong, work it out and record it."
- The profile and its reason are not filled in: the person works the answers out again and sets the profile from what they give now.
- "Record" sends the number of that version. A 400 `errors.QuestionnaireVersion` shows "Answers of this day are not recorded on version <n>: your firm wrote the next version of its questionnaire before that day. Check the day.", and no button for new questions.
- "Cancel" returns to the page of the withdrawn assessment.
- An assessment that is in force shows "This assessment is in force. Withdraw it before you record it again." and no form. An id that is no assessment of the Customer shows "Not found".
- The address holds the id of the assessment and nothing of its answers (AV16).

### The page of one assessment

`/customers/:id/advice/risk-profile/assessments/:assessmentId`.

| Shows | From |
| --- | --- |
| "Assessment of <day>", with "Current", "Earlier" or "Withdrawn" | `statedOn`, `current`, `withdrawn` |
| The sentences of the section Risk profile | the same fields |
| A table of the answers: the question, the answer chosen, its score or its ceiling | `answers` |
| The reason and the note | `reason`, `note` |
| "Recorded <instant> by <name>" | `recordedAt`, `recordedBy` |
| "Withdrawn <instant> by <name>: <note>" | `withdrawn` |
| "Withdraw", for a person who may write and an assessment that is not withdrawn | |
| "Record again", for a person who may write and a withdrawn assessment: a link to the form with `?from=` and the id | `id`, `withdrawn` |

"Withdraw" opens a dialog with a required note and the sentences "Withdraw an assessment that was recorded by mistake: for the wrong customer, with a wrong answer, or twice. It stays on the file as withdrawn, and the customer no longer reads it. A withdrawal cannot be taken back." It sends the withdrawal, then reads the assessment again. A 400 `errors.Status` shows the server's sentence in the dialog, and any other failure "The request failed."; the dialog and the note stay (AV14).

Under those sentences the dialog says what the withdrawal leads to (AV20), from the assessments of the Customer in the order of the read, which is the order the current one is taken in (risk-profiles R27, R29):

- For the current assessment, when another one is in force: "After this, the customer's risk profile is <profile>, from the assessment of <day>.", with the first assessment of the read that is in force and is not this one.
- For the current assessment, when no other is in force: "After this, the customer has no risk profile."
- For an assessment that is not the current one: "The customer's risk profile does not change: it does not come from this assessment."
- Always: 'To correct it, withdraw it and then choose "Record again": the form opens with these answers.'

While the assessments are not read, the dialog shows the last sentence alone. The sentences say what the server will work out; they stop nothing.

---

## Server part

One change, to the Feature Spec that owns the rule.

### S1. The rich seed

[rich-demo-seed.md](../features/rich-demo-seed.md) gains a rule: as a step of the platform side on a full run, the Customers of the Custodial accounts of its R19 get a fact find and a risk profile assessment, written by their Adviser through the commands of the two features, from invented facts (roadmap P10; fact-finds point 19; risk-profiles point 20).

- Every such Customer but two has a complete fact find with three to six lines in NZD, savings per year and one to three goals. One has a fact find with the goals missing, and one has none.
- Every such Customer but three has one assessment on the starting questionnaire with the worked-out profile set. One has two assessments, the later one set lower with a reason. One has an assessment that sets a profile above its ceiling with a reason, and one of the Customers has an assessment that is withdrawn and no other.
- The step is `RichSeedAdvice`. A top-up run writes none of it (rich-demo-seed R4), as it writes no purpose of a portfolio. `TestSeed` and the demo seed do not change.

Tests: `RichSeeding/RichSeedAdvicePlanTests` of `Application.UnitTests` for what the step plans, and `RichSeed/RichSeedWholeRunTests`, that a whole run leaves a Customer in each of the states above, and that a second run changes nothing.

---

## Acceptance (AV)

| ID | Behaviour |
| --- | --- |
| AV1 | The customer page shows the tab Advice third for a TenantAdmin and an Adviser, and second of four for a ComplianceOfficer. The tab reads the fact find, the risk profile, the advice records and, for the line above the sections, the review of the advice, and no other tab's read; with the fourth section also the disclosure of the Customer ([adviser-portal-disclosure.md](adviser-portal-disclosure.md) DS12; accepted and landed 2026-12-24). |
| AV2 | A Customer with no fact find shows "No fact find yet.", and "Start the fact find" only to a person who may write. |
| AV3 | The section Fact find shows each part with its day or "Not asked yet.", the lines in the order of the read, savings per year, the note, the texts and the goals, with "—" for an empty amount and day. |
| AV4 | The missing parts are named in the words of "Words", with the sentence that says what that does not mean. The sums are one row per currency and are left out with no line. Nothing is subtracted on the page. |
| AV5 | "On the platform" shows the folded total of `netWorth` with its sentence about debts and the link to the tab Accounts. |
| AV6 | The form sends the whole document built from the read: a part that is not ticked as `null`, a goal that was read with its `id`, and the `rowVersion` of the read. A part ticked for the first time gets today's date, and the date of a part that exists is not changed by the form. |
| AV7 | A 400 of the save is shown at its part. After a 409 "Save" is disabled until the person has chosen: "Load what they saved" fills the form with the fact find as it is now; "Keep mine" leaves what was typed, and the next save sends the `rowVersion` of the fact find as it is now, with a goal that the other person removed as a new one. "Cancel" sends nothing. |
| AV8 | The section Risk profile shows the profile with its description, the day, the version, the score with its profile, the ceiling with its questions when there is one, and the words of a departure, of a profile above the ceiling and of a profile off the list only when they apply. |
| AV9 | The table of assessments lists every assessment with its status in words, and a row opens its page. A Customer with no assessment in force shows "No risk profile yet.". |
| AV10 | The form of an assessment shows the notice of the starting questionnaire only when `starting` is `true`, and shows no score or ceiling of an answer until the switch is turned on. |
| AV11 | "Work out" is enabled when every question is answered, sends the preview and shows its outcome. A changed answer hides the outcome. "Record" is enabled only with an outcome for the answers shown. |
| AV12 | With the worked-out profile selected the form sends `profile` `null` and no reason. With another profile the reason is required and both are sent. |
| AV13 | "Record" sends the assessment and opens its page. A 400 `errors.QuestionnaireVersion` shows its sentence and the button that starts again. |
| AV14 | The page of an assessment shows the answers with what each counts for, who recorded it, and the withdrawal when there is one. "Withdraw" opens the dialog with a required note and its sentences, sends the withdrawal and reads again. A request that failed keeps the dialog and the note, and says so; a 409 closes it with the conflict notice. |
| AV15 | A ComplianceOfficer sees the two sections and the page of an assessment with no action, and the two form routes show the sentence for the role and send no call. |
| AV16 | DB1, DB3, DB4 and DB5 of [adviser-portal-due-diligence.md](adviser-portal-due-diligence.md) hold for a fact find, the answers of an assessment, a reason and a note: nothing of them is in storage, in an address, in the console or in the title of the browser tab. |
| AV17 | No page of this cut holds the words "suitable", "appropriate", "valid" or "risk rating", and no part, departure or mark is drawn in a tone of attention. |
| AV18 | The server part: the rich seed (S1), by its test. |
| AV19 | The page of a withdrawn assessment offers "Record again" to a person who may write. The form then reads that assessment and the version it answered, opens with its day, its answers and its note and with no profile set, says which assessment it records again, and sends the number of that version to the preview and to the record. A 400 `errors.QuestionnaireVersion` shows the sentence about the day and no button for new questions; "Cancel" returns to the page of the withdrawn assessment; an assessment in force gets the sentence and no form. |
| AV20 | The dialog "Withdraw" says what the risk profile of the Customer is after the withdrawal: the profile and the day of the next assessment in force, that the Customer has none, or that it does not change for an assessment that is not the current one; and how to record the assessment again. A ComplianceOfficer, who has no dialog, sends no read for it. |

---

## Tests

The portal tests of `src/AdviserPortal` are the executable form of the rows.

| Rows | Where |
| --- | --- |
| AV1, AV2–AV5 | `features/advice/FactFindSection.test.tsx` |
| AV6, AV7 | `features/advice/FactFindFormPage.test.tsx` |
| AV8, AV9 | `features/advice/RiskProfileSection.test.tsx` |
| AV10–AV13 | `features/advice/AssessmentFormPage.test.tsx`, with the starting questionnaire and with a written one |
| AV14 | `features/advice/AssessmentPage.test.tsx` |
| AV19 | `features/advice/AssessmentPage.test.tsx`, `AssessmentFormPage.test.tsx` |
| AV20 | `features/advice/AssessmentPage.test.tsx` |
| AV15 | `app/complianceOfficer.test.tsx` |
| AV16 | `features/advice/AdviceBrowser.test.tsx` |
| AV17 | `features/advice/adviceWords.test.ts`, which reads the sources of `features/advice` for the words and the tones |
| AV18 | Functional tests: "Server part" |

What the server decides is not proved here: the shape of a fact find, what a set of answers gives, which assessment is current, who may read a Customer.

The pages were looked at in a browser before the cut landed, at 1280, 800 and 390 pixels, in both themes, with the calls answered from fixtures. Two faults of older pages were found on the way and are fixed with this cut:

- At 800 pixels the seven tabs made the whole page scroll sideways. The row of tabs scrolls now, as PS7 of [adviser-portal-page-structure.md](adviser-portal-page-structure.md) says.
- The tab Settings of an account did not open for a TenantAdmin or an Adviser. The gate of its route did not hand on what the account page gives its tabs. `features/accounts` has a test that opens the tab through the routes of the app.

The form with `?from=`, the page of a withdrawn assessment and the dialog "Withdraw" with its sentences (AV19, AV20) were looked at in a browser on 2026-12-24, at 1280 and 390 pixels, in both themes, with the calls answered from fixtures and not by the backend. One fault was found and fixed: the sentences under the first one of the dialog were drawn larger than it.

---

## Points confirmed

Each point states the recommendation, which the sections above are written by, and the alternative. All eleven were confirmed on 2026-12-23, as recommended.

1. **A seventh tab on the customer page, and PS7 allows seven.** Recommended: the roadmap asks for "a tab Advice on the customer page". The customer page has six tabs, which PS7 calls the most a page has. Advice is a job of its own beside due diligence, and the row scrolls sideways at a narrow window already. Alternative: Tax details and Bank accounts become one tab "Tax and bank", which keeps six and moves two routes.
2. **Advice is third, after Due diligence.** Recommended: the two records about who the Customer is stand together, before what the Customer holds earns. Alternative: last, since it is the newest.
3. **One tab with sections, and the forms as pages.** Recommended: the fact find and the risk profile are read together, as what advice rests on, and a tab holds no tabs (PS7, PS8). Alternative: two tabs, "Fact find" and "Risk profile", which makes eight with the advice records.
4. **The form of the fact find is one page for the four parts.** Recommended: the write is one document with one row version (fact-finds R25), and an Adviser fills in what they learned in one meeting. Alternative: a form per part, each of which would still send the whole document.
5. **A part has a checkbox "Asked", and the form never changes a day by itself.** Recommended: `null` means "not asked yet" (fact-finds R6), and the day is what the person states (R7). Alternative: the day of a part moves to today whenever the part is changed, which is wrong for the correction of a typing error.
6. **The score of an answer is hidden while the questions are asked.** Recommended: a person who reads the questions to a Customer should not see which answer scores high; the guide the risk profile spec read lists a hint of the right answer among poor practice. The switch shows it. Alternative: always shown.
7. **The preview comes before the record, and the form sends `profile` `null` for the worked-out profile.** Recommended: the person sees what the answers give before they set a profile (risk-profiles point 10). Alternative: record at once and show the outcome on the page of the assessment.
8. **A newer version of the questionnaire is said and asks for nothing.** Recommended: an assessment stays in force (risk-profiles R13); when a profile is too old is AD10's. Alternative: say nothing.
9. **The net worth is one figure with a link.** Recommended: the folded total, with the sentence about debts. The tab Accounts has the rest. Alternative: the per-currency table of the net worth read on this tab too.
10. **No mark on the Customers list.** Recommended: the server gives the list no field for it (fact-finds R28), and what is due for a look is AD10's list. Alternative: a server change for a mark "No fact find".
11. **The rich seed gets fact finds and assessments in this cut.** Recommended: the pages are looked at on seeded data, and the next cut seeds advice records that rest on them. Alternative: fixtures only, as the pages of the KYC roadmap were looked at.

### Found while writing

- **PS7 says "at most six", and PS16 says "six, the most a page has".** Both change with point 1.
- **The portal knows a role and one flag, `compliancePermissions`.** There is no list of permissions on `GET /users/me`. So "may write" is the role TenantAdmin or Adviser, which are the holders of `advice.manage` (advice-records R2) and of the Customer permissions that the two routes take today.
- **The net worth holds no debt.** The fact find spec warns that a page must not add the net worth and the debts of the lines (fact-finds §11, "Found while writing"). The sentence under "On the platform" is for that.
- **The Customer reads the note of an assessment and of a situation.** The first sentence of the tab says that the Customer reads what is written here.
- **A fact find may have been written in another currency than the Tenant reports in.** The sums stay per currency, so a page shows two rows and no total.

---

## Still open

- The advice records on the tab: [adviser-portal-advice-records.md](adviser-portal-advice-records.md).
- A mark and a filter on the Customers list (point 10).
- A fold of the sums (fact-finds point 6).
- A profile that is too old, and a fact find that changed after advice (AD10), have their spec: [advice-review.md](../features/advice-review.md) (accepted and landed 2026-12-24). The tab gets a line, and the reasons are on the Review page.
- A projection beside the goals of the fact find. A projection is on an advice record ([goal-projections.md](../features/goal-projections.md) R27; accepted and landed 2026-12-23), and none is shown here.
- An answer form that a Customer fills in (AD11).

---

## Changes to other docs

Made on 2026-12-23, when this file was accepted. The rows of the landing were made with the code.

| Doc | Change |
| --- | --- |
| [adviser-portal-page-structure.md](adviser-portal-page-structure.md) | Routes: the four routes. PS7: at most seven tabs. PS16: the tab Advice, third of seven, and second of four for a ComplianceOfficer. History row |
| [adviser-portal.md](adviser-portal.md) | Routes: the four routes |
| [adviser-portal-page-pass.md](adviser-portal-page-pass.md) | "Tones": no word of the Advice tab has a tone |
| [adviser-portal-compliance-officer-accounts.md](adviser-portal-compliance-officer-accounts.md) | The tabs of the customer page for the role: four |
| [README.md](README.md) | The row of this file |
| [features/fact-finds.md](../features/fact-finds.md), [features/risk-profiles.md](../features/risk-profiles.md) | §9: the pages are this file. §9.1: the rich seed. History rows |
| [features/rich-demo-seed.md](../features/rich-demo-seed.md) | A new rule for the fact finds and the assessments (S1), and its row in §9. History row |
| [features/compliance-role.md](../features/compliance-role.md) | R23: the tab Advice and the page of an assessment for the role. History row |
| [features/bff-adviser-portal.md](../features/bff-adviser-portal.md) | §8.3: the pages of this file call the routes of the fact find and the risk profile, and the read and the preview of the questionnaire |
| [advice-roadmap.md](../roadmaps/advice-roadmap.md) | §9 step 6 and its list of portal specs: accepted. With the code: §1.1, a page shows the fact find and the risk profile |
| [docs/README.md](../README.md), [function-plan.md](../function-plan.md) | "Current work" names this file as open |

---

## History

What changed in this file after it was written. The text of each change is in git.

| Date | Change |
| --- | --- |
| 2026-12-23 | Written, for review. Eleven points wait for confirmation |
| 2026-12-23 | Accepted. The eleven points confirmed, as recommended; "Changes to other docs" made. Not landed |
| 2026-12-23 | [adviser-portal-advice-records.md](adviser-portal-advice-records.md): the tab has a third section, and the section Fact find says "kept" and links the earlier versions. No row of this file changed. Accepted, not landed |
| 2026-12-23 | Landed. "Tests" says where the tests are, and the suggested cuts are gone. No row changed |
| 2026-12-23 | [goal-projections.md](../features/goal-projections.md): "Out" and "Still open", a projection is on an advice record and none is shown beside the goals. No row changed. Accepted, not landed |
| 2026-12-23 | [goal-projections.md](../features/goal-projections.md): landed. No row changed |
| 2026-12-24 | [advice-review.md](../features/advice-review.md) | "The tab Advice": a line above the sections that says whether the Customer is due for advice review. "Still open". No rule of the fact find or the risk profile sections changed. Accepted, not landed |
| 2026-12-24 | [advice-review.md](../features/advice-review.md) | Landed: the line above the sections. AV1 and "Calls": the tab sends the review read too |
| 2026-12-24 | "The form of the fact find" and AV7: after a 409 the person chooses which version to write on. AV14: the dialog stays open when its request failed. Found by the review of the advice items |
| 2026-12-24 | [adviser-portal-disclosure.md](adviser-portal-disclosure.md): "The tab Advice", a fourth section, Disclosure, drawn by that file. AV1 and "Calls": the tab sends the read of the disclosure too. Accepted, not landed |
| 2026-12-24 | [adviser-portal-disclosure.md](adviser-portal-disclosure.md): the fourth section landed as written |
| 2026-12-24 | [risk-profiles.md](../features/risk-profiles.md) R19, R21: "Routes", "Calls", "The form that records an assessment", "The page of one assessment" and AV19: a withdrawn assessment is recorded again from its page, on the version of the questionnaire it answered, with its day, its answers and its note. "The page of one assessment" and AV20: the dialog "Withdraw" says what the risk profile is after the withdrawal. Found by the review of the advice items. Accepted and landed |
