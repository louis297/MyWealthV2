---
title: Customer Portal — Advice
status: review
language: en
created: 2026-12-23
updated: 2026-12-23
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

Portal cut for what a Customer reads of advice: what they told the firm, their risk profile, and the advice they were given. It is the third of the four portal specs of item **AD6** of [advice-roadmap.md](../roadmaps/advice-roadmap.md). It consumes the Customer's own reads of [features/fact-finds.md](../features/fact-finds.md) and [features/risk-profiles.md](../features/risk-profiles.md), both accepted and landed (2026-12-22), and of [features/advice-records.md](../features/advice-records.md), accepted on 2026-12-23 and not landed. Backend contracts live in those Feature Specs. This file owns the page scope, the field bindings, the words and the acceptance rows C108 to C123 in the Customer Portal.

The roadmap's principle P4 says that the Customer reads their advice, and the three Feature Specs each give the Customer a read of their own. No page calls any of them.

This cut adds a nav item **Advice** with one page of three sections, and three pages under it: one assessment, one advice record, and one version of the fact find. Everything is read only (custodial-roadmap D6; roadmap P9).

It needs **no server change**. Every call is under the prefix `/users`, which the BFF of this portal proxies.

**Status is `review` (2026-12-23).** It is not a build contract. The nine points of "Points to confirm" wait for confirmation, and the changes of "Changes to other docs" are made when it is accepted. The sections of the fact find and the risk profile can be built now; the advice records and the page of a version are built after [features/advice-records.md](../features/advice-records.md) has landed ("Suggested cuts"). No mockup was drawn for it: the pages are looked at in a browser before the cut lands.

Nothing on a page of this cut tells a Customer that advice is suitable for them, that a portfolio fits them, or that a questionnaire measured anything (roadmap P6). A page shows what the firm recorded, in the firm's words, and says whom to tell when it is wrong.

---

## Current slice

**In**

- The nav item **Advice** (`/advice`), between Accounts and Reports.
- On `/advice`: the sections "What you told us", "Your risk profile" and "Advice you were given".
- `/advice/risk-profile/:assessmentId`: one assessment, with the answers.
- `/advice/records/:recordId`: one advice record as it was given.
- `/advice/fact-find/:number`: one version of the fact find, as an advice record found it.

**Out**

- Any write: an answer, a correction, a tick that the Customer read or accepts the advice (AD11). The page says to tell the adviser.
- The advice document as a file (AD8). When it exists, the page of a record links to it.
- The disclosure the Customer was given (AD7), and a projection of a goal (AD9).
- On the page of an account: which advice its portfolio follows. The read of an account's portfolio gives a Customer no advice link (advice-assignments R20). See "Still open".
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
| `GET /users/me/advice-records` | `/advice`, once advice-records has landed | The given records |
| `GET /users/me/risk-profile/assessments/{assessmentId}` | The page of an assessment | |
| `GET /users/me/advice-records/{recordId}` | The page of a record | |
| `GET /users/me/fact-find/versions/{number}` | The page of a version | |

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
| `profileMatch` `NotStated` | "Your adviser's firm lists no risk profile for this portfolio." |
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
| Other advice | The text | `otherAdvice` |
| What changed from the earlier advice | The text | `changeFromEarlier` |
| Your decision | The sentence of the outcome, "on <day>, <channel>", and the note; earlier entries under it. With none: "No decision is recorded yet. Tell your adviser what you decide." | `decision`, `decisions` |

A recommendation: the account by its name as a link to its page, or "A new account"; the action in words; the portfolio by its name; the sentence of its profile match; then "Why", "What it may bring", "What can go wrong", "What else was considered" and "What the change means", each with its text and left out when empty; "For your goals: <names>". Under it, folded shut to start, "The portfolio as it was recommended to you": its description, its objective, its lines as a table (Investment, Share) and its mix by kind of asset, with the sentence "Portfolios change over time. This is how it was on the day of the advice."

At the foot of the page: "This is a record of what your adviser told you. If it is not what you were told, tell your adviser or the firm."

### The page of a version of the fact find

`/advice/fact-find/:number`: the section "What you told us" read from the version, with the heading "What you had told us when the advice was given" and no other block.

---

## Acceptance

| ID | Role / state | Action | Expected |
| --- | --- | --- | --- |
| C108 | Customer | Shell | The nav shows Advice between Accounts and Reports, and it is current on the four routes of this cut. |
| C109 | Customer with nothing recorded | Open `/advice` | The opening sentence, and the three sections each with its sentence for nothing. No action anywhere. |
| C110 | Customer with a fact find | `/advice` | Each part with its day and its content, "Not recorded yet." for a part that is `null`, and "Last changed". No list of missing parts, no sums and no net worth. |
| C111 | Customer with a risk profile | `/advice` | The profile with its description, the day, the link to the answers, and the sentences of a departure and of `aboveCeiling` only when they apply, with the reason. |
| C112 | Customer with earlier assessments | `/advice` | A link per earlier assessment. A withdrawn one is in no list, as the server sends none. |
| C113 | Customer | Open the page of an assessment | The questions with the answers chosen, the sum in one sentence, the limit with its questions, the reason and the note. No score beside an answer. |
| C114 | Customer with given records | `/advice` | A row per record with its title, day, the name of who gave it, and the decision in words or "No decision recorded yet."; "Replaced by later advice" where `replaced` is `true`. |
| C115 | Customer | Open the page of a record | The heading, what it covers with its limits and the day, what it was based on, the recommendations, the other advice and the decision, as written. |
| C116 | Customer | A recommendation | The account, the action and the portfolio in words; the sentence of its profile match, with the reason for `NotNamed`; the texts that hold something. |
| C117 | Customer | Open "The portfolio as it was recommended to you" | The description, the objective, the lines and the mix from the record, with its sentence. The page calls no portfolio route. |
| C118 | Customer | A record that was replaced, and the one that replaced it | Each names the other with a link. A link is not shown when the read gives `null`. |
| C119 | Customer | Open the page of a version | The version as the section shows a fact find, under its heading. |
| C120 | Customer | Open an assessment, a record or a version that the server answers 404 for | "Not found" on that address. |
| C121 | Customer | Any page of this cut | No form, no button that writes, and no call other than the six `GET`s. |
| C122 | Customer | Any page of this cut | The words "suitable", "appropriate", "risk rating" and "score of" are not on it, and nothing is drawn in a tone. |
| C123 | Customer | Any page of this cut | Nothing of a fact find, an answer or a record is in storage, in an address or in the title of the browser tab. |

---

## Tests

The portal tests of `src/CustomerPortal` will be the executable form of the rows: `features/advice/AdvicePage.test.tsx` (C109 to C112, C114), `AssessmentPage.test.tsx` (C113), `AdviceRecordPage.test.tsx` (C115 to C118), `FactFindVersionPage.test.tsx` (C119), the shell test (C108), and one test that reads the sources of `features/advice` for writes and words (C121, C122) with a browser test for C123. The fixtures are the Customer's own items of the three Feature Specs.

Do not re-prove here what the server decides: what a Customer may read, which records are listed, what is left out of an item.

### Suggested cuts

| Cut | What | Rows | Needs |
| --- | --- | --- | --- |
| 1 | The nav item, the page and the section "What you told us" | C108, C109, C110 | Landed |
| 2 | "Your risk profile" and the page of an assessment | C111 to C113 | Landed |
| 3 | "Advice you were given", the page of a record and the page of a version | C114 to C120 | advice-records landed |
| 4 | Read only, the words, what stays in the browser | C121 to C123 | |

---

## Points to confirm

Each point states the recommendation, which the sections above are written by, and the alternative.

1. **A nav item "Advice" with one page of three sections.** Recommended: the roadmap asks for "a page where the Customer reads their fact find, their answers, their profile and their advice", and it is a subject of its own beside Accounts and Reports. Alternative: sections on the Profile page, under "Your details", which is about who the Customer is.
2. **Read only, with a sentence that says whom to tell.** Recommended: the Customer Portal writes nothing (custodial-roadmap D6), and the Code asks that a client can check the assumptions about them. Alternative: wait for AD11.
3. **The Customer reads the profile match and the reason for a departure, in sentences.** Recommended: the server returns both (advice-records R40), and a Customer who was advised a portfolio outside their profile should read why. The sentence says "lists", which is the firm's statement and not a verdict. Alternative: show the reason only, without saying what the firm lists.
4. **The portfolio as it was recommended is folded shut, with a sentence that portfolios change.** Recommended: it is the one place a Customer reads a model portfolio, and it is the portfolio of that day. The page of the account shows what the account holds now. Alternative: always open.
5. **No list of missing parts, no sums and no net worth on this page.** Recommended: "missing" is the firm's work list, the sums are the Customer's own figures added up, and the Dashboard has the net worth. Alternative: show all three, as the read returns them.
6. **The answers are shown, and the score of each answer is not.** Recommended: the server returns the scores (risk-profiles R31), and the page shows the sum and which answers set a limit, in sentences. A column of scores invites reading the questionnaire as a test with right answers. Alternative: the column, as the read gives it.
7. **The name of the person who gave the advice is shown.** Recommended: the server returns names and no ids (advice-records R40). Alternative: "your adviser" only.
8. **Three pages under `/advice`, not dialogs.** Recommended: each can be linked and reloaded, as the account pages are. Alternative: everything on one long page.
9. **No change to the page of an account.** Recommended: the server gives a Customer no advice link (advice-assignments R20). The page of a record links to the account it names. Alternative: a server change so that the account page says which advice its portfolio follows.

### Found while writing

- **A Customer reads the description of a portfolio for the first time here.** The firm wrote it for its own people ([portfolio-purpose.md](../features/portfolio-purpose.md) R13). The form of a purpose in the Adviser Portal does not say that a Customer may read it through advice.
- **The note of a risk profile assessment and of the financial situation are shown.** The server returns both to the Customer; the Adviser Portal says so on its tab.
- **A decision line shows no "what was done to check understanding".** The server leaves it out, so an earlier entry and a later one may differ only in the day.
- **The fact find section shows the working version, which may be newer than what any advice rests on.** The page of a record links to the version it rests on.
- **A withdrawn assessment can be the one an advice record names.** The record still shows the profile and its description, and has no link to the assessment, which the server would answer 404 for.

---

## Still open

- The advice behind the portfolio of an account, on the page of the account (point 9).
- The advice document (AD8) and the disclosure (AD7) on the page of a record.
- The projection of a goal (AD9).
- A way for the Customer to answer, to correct and to accept (AD11).

---

## Changes to other docs

Made when this file is accepted. The rows of the landing are made with the code.

| Doc | Change |
| --- | --- |
| [customer-portal.md](customer-portal.md) | "Current slice" and "Routes": the four routes. "API calls": the six reads. C2: the nav has five items. "Acceptance": a section "Advice" that points to C108–C123 here |
| [customer-portal-look.md](customer-portal-look.md) | The nav has five items |
| [README.md](README.md) | The row of this file |
| [features/bff-customer-portal.md](../features/bff-customer-portal.md) | Route table: the pages of this file call the six reads. R20 does not change. History row |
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
