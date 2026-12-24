---
title: Customer Portal — Advice
status: accepted
language: en
created: 2026-12-23
updated: 2026-12-25
related:
  - README.md
  - customer-portal.md
  - customer-portal-look.md
  - customer-portal-due-diligence.md
  - ../roadmaps/advice-roadmap.md
  - ../roadmaps/custodial-roadmap.md
  - ../features/fact-finds.md
  - ../features/risk-profiles.md
  - ../features/advice-records.md
  - ../features/advice-assignments.md
  - ../features/portfolio-purpose.md
  - ../features/bff-customer-portal.md
  - ../adviser-portal/adviser-portal-advice.md
  - ../adviser-portal/adviser-portal-advice-records.md
  - ../glossary.md
---

# Customer Portal — Advice

Portal cut for what a Customer reads of advice: what they told the firm, their risk profile, and the advice they were given. It is the third of the four portal specs of item **AD6** of [advice-roadmap.md](../roadmaps/advice-roadmap.md). It consumes the Customer's own reads of [features/fact-finds.md](../features/fact-finds.md) and [features/risk-profiles.md](../features/risk-profiles.md), both accepted and landed (2026-12-22), and of [features/advice-records.md](../features/advice-records.md), accepted and landed on 2026-12-23. Backend contracts live in those Feature Specs. This file owns the page scope, the field bindings, the words and the acceptance rows C108 to C124 in the Customer Portal.

The roadmap's principle P4 says that the Customer reads their advice, and the three Feature Specs each give the Customer a read of their own. No page called any of them before this cut.

This cut adds a nav item **Advice** with one page of three sections, and three pages under it: one assessment, one advice record, and one version of the fact find. On the page of an account it adds one line, which says which portfolio the account follows and which advice that follows. Everything is read only (custodial-roadmap D6; roadmap P9).

It needs **no server change of its own**. Every call is under the prefixes `/users` and `/accounts`, which the BFF of this portal proxies. What a Customer reads on the portfolio of an account is a rule of [features/advice-assignments.md](../features/advice-assignments.md), its R20, which was changed for this cut.

**Status is `accepted`** (2026-12-23), and it landed on 2026-12-23. The nine points of "Points confirmed" were confirmed on 2026-12-23, eight as recommended and point 9 as it now reads, and the changes of "Changes to other docs" were made when it was accepted. No mockup was drawn for it: the pages were looked at in a browser before the cut landed ("Tests").

Nothing on a page of this cut tells a Customer that advice is suitable for them, that a portfolio fits them, or that a questionnaire measured anything (roadmap P6). A page shows what the firm recorded, in the firm's words, and says whom to tell when it is wrong.

---

## Current slice

**In**

- The nav item **Advice** (`/advice`), between Accounts and Reports.
- On `/advice`: the sections "What you told us", "Your risk profile" and "Advice you were given". A fourth, "What the firm told you about itself", is drawn by [customer-portal-disclosure.md](customer-portal-disclosure.md) (accepted and landed 2026-12-24).
- `/advice/risk-profile/:assessmentId`: one assessment, with the answers.
- `/advice/records/:recordId`: one advice record as it was given.
- `/advice/fact-find/:number`: one version of the fact find, as an advice record found it.
- On `/accounts/:id`, for an account held on the platform: the line "Portfolio", when the portfolio of the account follows advice the Customer was given.

**Out**

- Any write: an answer, a correction, a tick that the Customer read or accepts the advice (AD11). The page says to tell the adviser.
- The advice document as a file has its spec, [advice-document.md](../features/advice-document.md) (AD8; accepted and landed 2026-12-23): the page of a record links to it (C125).
- The disclosure the Customer was given (AD7): [customer-portal-disclosure.md](customer-portal-disclosure.md) (accepted and landed 2026-12-24), with a section of `/advice` and a page of its own. A projection of a goal (AD9) is on the page of an advice record (C126; [goal-projections.md](../features/goal-projections.md) R39, accepted and landed 2026-12-23).
- On the page of an account: anything when the portfolio of the account follows no advice, differs from the advice named, or rests on advice that is no longer in force. The server tells a Customer none of these (advice-assignments R20), and the page then shows no line.
- The target weights of the portfolio on the page of an account. The Customer reads the portfolio as it was recommended on the page of the advice record.
- A record in preparation and a withdrawn record. The server lists neither to a Customer (advice-records R40).
- The firm's notes about its own conduct, and what the adviser did to check that the Customer understood. The server leaves them out (advice-records R40).
- The risk questionnaire with the answers that were not chosen. A Customer reads no questionnaire (risk-profiles R31).

---

## Routes

Routes in **bold** are new.

| Path | Who | Notes |
| --- | --- | --- |
| **`/advice`** | Customer | The three sections |
| **`/advice/risk-profile/:assessmentId`** | Customer | One assessment of their own |
| **`/advice/records/:recordId`** | Customer | One given advice record of their own |
| **`/advice/fact-find/:number`** | Customer | One version of their own fact find |
| `/accounts/:id` | Customer | Gains the line "Portfolio" |

The nav is Dashboard, Accounts, Advice, Reports, Profile (C2). On the four routes the item Advice is current. An id or a number the server answers 404 for shows "Not found" on that address, as an account of another Customer does (C6).

---

## Session

Unchanged.

---

## API calls

| Call | When | Notes |
| --- | --- | --- |
| `GET /users/me/fact-find` | `/advice` | The working version, `missing`, `totals`, `netWorth` |
| `GET /users/me/risk-profile` | `/advice` | `current` and the lines of the earlier assessments |
| `GET /users/me/advice-records` | `/advice` | The given records |
| `GET /users/me/risk-profile/assessments/{assessmentId}` | The page of an assessment | |
| `GET /users/me/advice-records/{recordId}` | The page of a record | |
| `GET /users/me/fact-find/versions/{number}` | The page of a version | |
| `GET /accounts/{id}/portfolio` | The page of an own account held on the platform | Its short `advice`. A 404 means that the account follows no portfolio, and shows nothing |

---

## Dates and words

Days are shown as the portal shows a day, instants in the Customer's local time ([customer-portal.md](customer-portal.md), "Instants").

| Value | Shown as |
| --- | --- |
| Kind of a line | "Income (a year)", "Spending (a year)", "Something you own", "Something you owe" |
| Importance of a goal | "Essential", "Important", "Nice to have" |
| `departure` `Lower`, `Higher` | "Your adviser set a lower profile than your answers give.", "Your adviser set a higher profile than your answers give." |
| `aboveCeiling` `true` | "This is above the limit that some of your answers set." |
| `action` of a recommendation | "Put this account into the portfolio", "Keep the portfolio the account has", "Change the account to this portfolio", "Take the portfolio off the account" |
| An account of `null` | "A new account" |
| `profileMatch` `Named` | "Your adviser's firm lists this portfolio for your risk profile (<profile>)." |
| `profileMatch` `NotNamed` | "Your adviser's firm does not list this portfolio for your risk profile (<profile>). Your adviser's reason:" and the reason |
| `profileMatch` `NotStated` | "Your adviser's firm lists no risk profile for this portfolio.", then "Your adviser's reason:" and the reason; the first sentence alone for a record that keeps no reason, which was given before one was asked for (advice-records R23; accepted and landed 2026-12-25) |
| `profileMatch` `NoProfile` | "No risk profile was recorded for you when this advice was given." |
| `channel` | "in person", "by phone", "by video call", "by email", "by post", "another way" |
| `outcome` | "You accepted this advice.", "You declined this advice.", "You accepted part of this advice." |

No word of this cut has a tone. A profile match is a sentence in plain text.

---

## Field bindings

### `/advice`

Over the sections: "This is what your adviser's firm has recorded for its advice to you. You cannot change it here. If something is wrong or has changed, tell your adviser."

**What you told us**, from the fact find.

| Shows | From | Notes |
| --- | --- | --- |
| "Your adviser has not recorded this yet." | `version` `null` | Nothing else of the section |
| **Your money**: "You told us on <day>" and the lines as a table (What, Kind, Amount); "You can put aside in a year: <amount>"; the note | `situation` | A part that is `null` shows "Not recorded yet." under its heading |
| **What you need**, **What you have invested in before**: the day and the text | `needs`, `experience` | |
| **Your goals**: the day and a table (Goal, How much it matters, Amount in today's money, By) | `goals.items` | |
| "Last changed <instant>" | `updatedAt` | |

The page does not show `missing` as a list, the sums of the lines, or the net worth: the Dashboard has the net worth (point 5).

**Your risk profile**, from `current`.

| Shows | From | Notes |
| --- | --- | --- |
| "Your adviser has not recorded a risk profile for you yet." | `current` `null` | |
| "<profile>" with its description | `profile`, `profileDescription` | |
| "From the answers you gave on <day>." with a link "See your answers" | `statedOn`, `id` | |
| The sentence of a departure with the reason; the sentence of `aboveCeiling` | `departure`, `reason`, `aboveCeiling` | Each only when it applies |
| "Earlier:" with a link per earlier assessment, by its day and profile | `assessments` | Left out with none |

Under the section: "A risk profile is your adviser's firm's own name for how much risk fits you. It comes from the firm's own questions."

**Advice you were given**, from the list.

| Shows | From | Notes |
| --- | --- | --- |
| "You have no recorded advice yet." | An empty list | |
| A row per record: the title as a link, "Given on <day> by <name>", and the decision in words or "No decision recorded yet." | `title`, `givenOn`, `givenBy`, `decision` | The latest first, as the read gives them |
| "Replaced by later advice" beside a record | `replaced` | |

### The page of an assessment

`/advice/risk-profile/:assessmentId`: "Your answers of <day>"; the profile with its description; a table of the questions with the answer chosen; "Your answers add up to <score>, which the firm's table reads as <profile>."; the sentence of a ceiling, "Your answers to questions <numbers> set a limit of <profile>."; the sentences of a departure and of `aboveCeiling`, with the reason; the note. The score of each answer is not shown as a column: the row of a question that sets the limit says so, and the sum is one sentence (point 6).

### The page of an advice record

`/advice/records/:recordId`. Top to bottom:

| Block | Shows | From |
| --- | --- | --- |
| Heading | The title; "Given to you on <day>, <channel>, by <name>. Your adviser then: <name>." | `title`, `given` |
| Replaced | "This advice was replaced by <title> of <day>." or "This advice replaced <title> of <day>.", each a link | `replacedBy`, `replaces` |
| What the advice covers | The text; "What it does not cover" with the limits; "Explained to you on <day>" | `scope` |
| What it was based on | "What you had told us then" as a link to `/advice/fact-find/<n>`, or "No record of your situation was used."; "Your risk profile then: <profile>" with its description, or the sentence of `NoProfile` | `factFind`, `riskProfile` |
| What your adviser recommended | One block per recommendation, below | `recommendations` |
| What this may lead to | One block for each projection, below (accepted and landed 2026-12-23) | `projections`; left out when it is empty |
| Other advice | The text | `otherAdvice` |
| What changed from the earlier advice | The text | `changeFromEarlier` |
| Your decision | The sentence of the outcome, "on <day>, <channel>", and the note; earlier entries under it. With none: "No decision is recorded yet. Tell your adviser what you decide." | `decision`, `decisions` |

A recommendation: the account by its name as a link to its page, or "A new account"; the action in words; the portfolio by its name; the sentence of its profile match; then "Why", "What it may bring", "What can go wrong", "What else was considered" and "What the change means", each with its text and left out when empty; "For your goals: <names>". Under it, folded shut to start, "The portfolio as it was recommended to you": its description, its objective, its lines as a table (Investment, Share) and its mix by kind of asset, with the sentence "Portfolios change over time. This is how it was on the day of the advice."

At the foot of the page: "This is a record of what your adviser told you. If it is not what you were told, tell your adviser or the firm."

The advice document ([advice-document.md](../features/advice-document.md) R36; accepted and landed 2026-12-23): when `document` of the item is not `null`, the page shows a link "Download this advice (PDF)", which downloads `GET /users/me/advice-records/{recordId}/document`. With `null` the page shows nothing of a document, and the list shows nothing of it.

The projections ([goal-projections.md](../features/goal-projections.md) R39; accepted and landed 2026-12-23): when `projections` of the item holds any, the block "What this may lead to" shows the opening sentence, one block for each projection with its sentences and its table, the version of the assumptions with its basis, and the three statements, all in the words of goal-projections R35, with "your adviser's firm" for the name of the firm. Under it: "If a figure about you is not right, tell your adviser." The list shows nothing of a projection, and no other page does.

### The page of an account

`/accounts/:id`, for an account held on the platform. Under the cash figures, one line, shown only when the read of the portfolio of the account carries `advice`:

"Portfolio: this account is invested by the portfolio <name>, as advised in <title> (<day>)."

The title is a link to `/advice/records/<id>`. The name is text. With `advice` `null`, and for an account that follows no portfolio, the page shows no line and no sentence in its place: the page does not say that an account follows no advice. An account held elsewhere sends no such call.

### The page of a version of the fact find

`/advice/fact-find/:number`: the section "What you told us" read from the version, with the heading "What you had told us then" and no other block ([advice-review.md](../features/advice-review.md) R48; accepted and landed 2026-12-24): a version may be kept by a review that the Customer does not read, and such a version is reached only by its address. No page of this portal shows anything of a review of advice, and none calls a route of that spec.

---

## Acceptance

| ID | Role / state | Action | Expected |
| --- | --- | --- | --- |
| C108 | Customer | Shell | The nav shows Advice between Accounts and Reports, and it is current on the four routes of this cut. |
| C109 | Customer with nothing recorded | Open `/advice` | The opening sentence, and the four sections each with its sentence for nothing. No action anywhere. The fourth is of [customer-portal-disclosure.md](customer-portal-disclosure.md) (C127; accepted and landed 2026-12-24). |
| C110 | Customer with a fact find | `/advice` | Each part with its day and its content, "Not recorded yet." for a part that is `null`, and "Last changed". No list of missing parts, no sums and no net worth. |
| C111 | Customer with a risk profile | `/advice` | The profile with its description, the day, the link to the answers, and the sentences of a departure and of `aboveCeiling` only when they apply, with the reason. |
| C112 | Customer with earlier assessments | `/advice` | A link per earlier assessment. A withdrawn one is in no list, as the server sends none. |
| C113 | Customer | Open the page of an assessment | The questions with the answers chosen, the sum in one sentence, the limit with its questions, the reason and the note. No score beside an answer. |
| C114 | Customer with given records | `/advice` | A row per record with its title, day, the name of who gave it, and the decision in words or "No decision recorded yet."; "Replaced by later advice" where `replaced` is `true`. |
| C115 | Customer | Open the page of a record | The heading, what it covers with its limits and the day, what it was based on, the recommendations, the other advice and the decision, as written. |
| C116 | Customer | A recommendation | The account, the action and the portfolio in words; the sentence of its profile match, with the reason for `NotNamed` and `NotStated` (accepted and landed 2026-12-25); the texts that hold something. |
| C117 | Customer | Open "The portfolio as it was recommended to you" | The description, the objective, the lines and the mix from the record, with its sentence. The page calls no portfolio route. |
| C118 | Customer | A record that was replaced, and the one that replaced it | Each names the other with a link. A link is not shown when the read gives `null`. |
| C119 | Customer | Open the page of a version | The version as the section shows a fact find, under the heading "What you had told us then" ([advice-review.md](../features/advice-review.md) R48; accepted and landed 2026-12-24). |
| C120 | Customer | Open an assessment, a record or a version that the server answers 404 for | "Not found" on that address. |
| C121 | Customer | Any page of this cut | No form, no button that writes, and no call other than eight `GET`s and the download of C125. Two of the eight are of [customer-portal-disclosure.md](customer-portal-disclosure.md) (C136; accepted and landed 2026-12-24). |
| C122 | Customer | Any page of this cut | The words "suitable", "appropriate", "risk rating" and "score of" are not on it, and nothing is drawn in a tone. |
| C123 | Customer | Any page of this cut | Nothing of a fact find, an answer or a record is in storage, in an address or in the title of the browser tab. |
| C124 | Customer | The page of an own account held on the platform | With `advice` on the read of its portfolio: the line "Portfolio" with the name of the portfolio as text and the advice record as a link to its page. With `advice` `null`, and with a 404 of that read: no line and no sentence in its place. An account held elsewhere sends no such call. |
| C125 | Customer | The page of an advice record | Accepted and landed 2026-12-23 ([advice-document.md](../features/advice-document.md) R36). With `document` on the item: the link "Download this advice (PDF)", which downloads the file from the Customer's route of the record. With `null`: nothing of a document. The download is the seventh `GET` of this cut (C121) and keeps nothing in the browser (C123). |
| C126 | Customer | The page of an advice record | Accepted and landed 2026-12-23 ([goal-projections.md](../features/goal-projections.md) R39). With a projection on the item: the block "What this may lead to" with the figure in today's money, the weekly amount when there is one, the sentence of the comparison, what it was worked out from, the assumptions and the three statements. With none: no such block. It sends no call of its own. |

---

## Tests

The portal tests of `src/CustomerPortal` are the executable form of the rows. Their fixtures, the Customer's own items of the Feature Specs, are in `src/test/advice.tsx`.

| Rows | Where |
| --- | --- |
| C108 to C112, C114 | `features/advice/AdvicePage.test.tsx`; the five items of the nav also in `portal.test.tsx` |
| C113 | `features/advice/AssessmentPage.test.tsx` |
| C115 to C118 | `features/advice/AdviceRecordPage.test.tsx` |
| C119, C120 | `features/advice/FactFindVersionPage.test.tsx` |
| C121 to C123 | `features/advice/adviceReadOnly.test.tsx`, which reads the sources of `features/advice` for writes and words, and opens the four pages for what they call and what stays in the browser |
| C124 | `features/accounts/AccountPortfolioLine.test.tsx` |
| C125 | `features/advice/AdviceRecordDocument.test.tsx` |

What the server decides is not proved here: what a Customer may read, which records are listed, what is left out of an item.

The pages were looked at in a browser before the cut landed, at 1280, 800 and 390 pixels, in both themes, with the calls answered from fixtures and not from the rich seed.

---

## Points confirmed

Each point states the recommendation, which the sections above are written by, and the alternative. All nine were confirmed on 2026-12-23, eight as recommended and point 9 as it now reads.

1. **A nav item "Advice" with one page of three sections.** Recommended: the roadmap asks for "a page where the Customer reads their fact find, their answers, their profile and their advice", and it is a subject of its own beside Accounts and Reports. Alternative: sections on the Profile page, under "Your details", which is about who the Customer is.
2. **Read only, with a sentence that says whom to tell.** Recommended: the Customer Portal writes nothing (custodial-roadmap D6), and the Code asks that a client can check the assumptions about them. Alternative: wait for AD11.
3. **The Customer reads the profile match and the reason for a departure, in sentences.** Recommended: the server returns both (advice-records R40), and a Customer who was advised a portfolio outside their profile should read why. The sentence says "lists", which is the firm's statement and not a verdict. Alternative: show the reason only, without saying what the firm lists.
4. **The portfolio as it was recommended is folded shut, with a sentence that portfolios change.** Recommended: it is the one place a Customer reads a model portfolio, and it is the portfolio of that day. The page of the account shows what the account holds now. Alternative: always open.
5. **No list of missing parts, no sums and no net worth on this page.** Recommended: "missing" is the firm's work list, the sums are the Customer's own figures added up, and the Dashboard has the net worth. Alternative: show all three, as the read returns them.
6. **The answers are shown, and the score of each answer is not.** Recommended: the server returns the scores (risk-profiles R31), and the page shows the sum and which answers set a limit, in sentences. A column of scores invites reading the questionnaire as a test with right answers. Alternative: the column, as the read gives it.
7. **The name of the person who gave the advice is shown.** Recommended: the server returns names and no ids (advice-records R40). Alternative: "your adviser" only.
8. **Three pages under `/advice`, not dialogs.** Recommended: each can be linked and reloaded, as the account pages are. Alternative: everything on one long page.
9. **One line on the page of an account, only while its portfolio follows advice.** The page says which portfolio the account is invested by and which advice that follows, with a link to the record, when the advice link of the assignment reads `Follows`. In every other case it shows nothing: the platform does not tell a Customer that an assignment differs from advice or follows none, which are words for the firm. It needs a change of advice-assignments R20, made with this point while that spec is accepted and not built. The first form of this point was no change to the page of an account. Alternative: also say "This account follows the portfolio <name>." when no advice is named, which needs the name for every assignment and tells a Customer of a portfolio that nobody explained to them.

### Found while writing

- **A Customer reads the description of a portfolio for the first time here.** The firm wrote it for its own people ([portfolio-purpose.md](../features/portfolio-purpose.md) R13). The form of a purpose in the Adviser Portal said nothing of it; it does since this cut ([adviser-portal-portfolios.md](../adviser-portal/adviser-portal-portfolios.md) P23).
- **The note of a risk profile assessment and of the financial situation are shown.** The server returns both to the Customer; the Adviser Portal says so on its tab.
- **A decision line shows no "what was done to check understanding".** The server leaves it out, so an earlier entry and a later one may differ only in the day.
- **The fact find section shows the working version, which may be newer than what any advice rests on.** The page of a record links to the version it rests on.
- **The page of an account is where a Customer first reads that an account follows a portfolio.** The Customer Portal showed no portfolio before this cut. The name comes with the short `advice`, and with the link to the advice that explains it.
- **A withdrawn assessment can be the one an advice record names.** The record still shows the profile and its description, and has no link to the assessment, which the server would answer 404 for.

### Settled while building

- **A limit that one question sets is said in the singular**: "Your answer to question 8 sets a limit of <profile>."
- **A row of the asset mix with no category reads "No kind recorded".** The platform does not guess a category.
- **A recommendation to take a portfolio off an account names the portfolio the account had**, as the record keeps it.
- **A link in a sentence of these pages is underlined**, as "Value on a day" is: nothing else on the page says that it is one.
- **The content beside the nav may be narrower than its widest table.** On a tablet the tables of these pages made the whole page scroll sideways; now a wide table scrolls in its own box, on every page of the portal.

---

## Still open

- What the page of an account says when its portfolio follows no advice that the Customer can read (point 9).
- The disclosure (AD7) has its spec, [customer-portal-disclosure.md](customer-portal-disclosure.md) (accepted and landed 2026-12-24). Nothing of it is on the page of a record (its point 8). The advice document has its spec and its row C125.
- The projection of a goal has its spec and its row C126 (AD9; accepted and landed 2026-12-23).
- A way for the Customer to answer, to correct and to accept (AD11).

---

## Changes to other docs

Made on 2026-12-23, when this file was accepted. The rows of the landing were made with the code.

| Doc | Change |
| --- | --- |
| [customer-portal.md](customer-portal.md) | "Current slice" and "Routes": the four routes, and the line on `/accounts/:id`. "API calls": the seven reads. C2: the nav has five items. "Acceptance": a section "Advice" that points to C108–C124 here |
| [customer-portal-look.md](customer-portal-look.md) | The nav has five items |
| [README.md](README.md) | The row of this file |
| [features/bff-customer-portal.md](../features/bff-customer-portal.md) | Route table: the pages of this file call the six reads under `/users` and `GET /accounts/{id}/portfolio`. R20 does not change. History row |
| [features/advice-assignments.md](../features/advice-assignments.md) | R18, R20: a Customer reads a short `advice` on the portfolio of an own account, only for a link that reads `Follows`. Made on 2026-12-23, with point 9. §9: the Customer's page is this file |
| [features/fact-finds.md](../features/fact-finds.md), [features/risk-profiles.md](../features/risk-profiles.md), [features/advice-records.md](../features/advice-records.md) | §9: the Customer's page is this file. History rows |
| [adviser-portal-portfolios.md](../adviser-portal/adviser-portal-portfolios.md) | P23: the form of a purpose says that a Customer reads the description and the objective through advice |
| [advice-roadmap.md](../roadmaps/advice-roadmap.md) | §9 step 6 and its list of portal specs: accepted. With the code: §3, the Customer reads why the account is invested as it is |
| [docs/README.md](../README.md), [function-plan.md](../function-plan.md) | "Current work" names this file as open |

---

## History

What changed in this file after it was written. The text of each change is in git.

| Date | Change |
| --- | --- |
| 2026-12-23 | Written, for review. Nine points wait for confirmation |
| 2026-12-23 | Point 9 decided: one line on the page of an account, only while its portfolio follows advice (C124), with advice-assignments R20 changed for it |
| 2026-12-23 | Accepted. The nine points confirmed, eight as recommended and point 9 as it now reads; "Changes to other docs" made. Not landed |
| 2026-12-23 | Landed. "Tests" says where the tests are, the suggested cuts are gone, and "Settled while building" is new. No row changed |
| 2026-12-23 | [advice-document.md](../features/advice-document.md): "The page of an advice record" gains the link to the advice document, and the acceptance table the row C125. Accepted, not landed |
| 2026-12-23 | [advice-document.md](../features/advice-document.md): the link and the row C125 landed |
| 2026-12-23 | [goal-projections.md](../features/goal-projections.md): "The page of an advice record" gains the block "What this may lead to", and the acceptance table the row C126. "Still open" loses the projection. Accepted, not landed |
| 2026-12-23 | [goal-projections.md](../features/goal-projections.md): C126 landed. The page writes "your adviser's firm" where the document prints the name of the firm, which the portal does not hold |
| 2026-12-24 | [advice-review.md](../features/advice-review.md): the heading of the page of a version of the fact find, and C119. No read of the Customer changes, and nothing of a review is shown. Accepted, not landed |
| 2026-12-24 | [advice-review.md](../features/advice-review.md): the heading and C119 landed as written |
| 2026-12-24 | [customer-portal-disclosure.md](customer-portal-disclosure.md): "Current slice" and C109, a fourth section of `/advice` that that file draws; C121, eight `GET`s and the download; "Out" and "Still open". Accepted, not landed |
| 2026-12-24 | [customer-portal-disclosure.md](customer-portal-disclosure.md): the fourth section of `/advice`, C109 and C121 landed as written |
| 2026-12-25 | [advice-records.md](../features/advice-records.md) R23: "Dates and words" and C116, the reason is shown for `NotStated` too. Accepted and landed |
