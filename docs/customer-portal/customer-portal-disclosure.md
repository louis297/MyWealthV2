---
title: Customer Portal — Disclosure
status: accepted
language: en
created: 2026-12-24
updated: 2026-12-24
related:
  - README.md
  - customer-portal.md
  - customer-portal-advice.md
  - customer-portal-advisory-fees.md
  - customer-portal-look.md
  - ../roadmaps/advice-roadmap.md
  - ../roadmaps/custodial-roadmap.md
  - ../features/advice-disclosure.md
  - ../features/advice-document.md
  - ../features/advisory-fee-accrual.md
  - ../features/bff-customer-portal.md
  - ../adviser-portal/adviser-portal-disclosure.md
  - ../backoffice/back-office-disclosure.md
  - ../glossary.md
---

# Customer Portal — Disclosure

Portal cut for what a Customer reads of disclosure: what their adviser's firm gave them about itself, in the words they were given. It is the third of the three portal specs for the pages of item **AD7** of [advice-roadmap.md](../roadmaps/advice-roadmap.md); the first is [back-office-disclosure.md](../backoffice/back-office-disclosure.md) and the second [adviser-portal-disclosure.md](../adviser-portal/adviser-portal-disclosure.md). It consumes the Customer's own reads of [features/advice-disclosure.md](../features/advice-disclosure.md), its R38, accepted and landed (2026-12-23). Backend contracts live in that Feature Spec. This file owns the page scope, the field bindings, the words and the acceptance rows C127 to C139 in the Customer Portal.

The roadmap's Q11 says that a Customer reads the disclosure lines, and the Feature Spec gives the Customer two reads. Before this cut no page called them.

This cut adds a fourth section to the page Advice, with one row for each time the Customer was given disclosure, and a page under it that shows one of them with the firm's texts as they were on that day. Everything is read only (custodial-roadmap D6; roadmap P9).

It needs **no server change**. Both calls are under the prefix `/users`, which the BFF of this portal proxies (bff-customer-portal R20).

**Status is `accepted`** (2026-12-24), and it landed on 2026-12-24. The eight points of "Points confirmed" were confirmed on 2026-12-24, as recommended, and the changes of "Changes to other docs" were made when it was accepted. It was built after [adviser-portal-disclosure.md](../adviser-portal/adviser-portal-disclosure.md), whose pages record the lines that this cut shows. No mockup was drawn for it: the pages were looked at in a browser before the cut landed ("Tests").

Nothing on a page of this cut tells a Customer that they have or have not been given everything, that the firm's information changed, or that a disclosure meets a rule (advice-disclosure R38, R41). A page shows what a person of the firm recorded as given, in the firm's words, and says whom to tell when it is wrong. Opening a page gives the Customer nothing in the firm's records: no read writes a disclosure line (advice-disclosure R3).

---

## Current slice

**In**

- On `/advice`: a fourth section, **What the firm told you about itself**, under "Advice you were given".
- `/advice/disclosures/:disclosureId`: one disclosure line as it was given, with the texts of its sections, the advisory fee rates of that day, what the firm stated about the Customer's adviser, and the Customer's acknowledgement when there is one.

**Out**

- Any write: a tick that the Customer received or read the information (AD11), and a request for it in writing. The page says to ask the adviser.
- Any state: that a section was not given, that one changed since, that a stage is or is not complete, and `disclosure` of an advice record. The server tells a Customer none of them (advice-disclosure R38), and no page says them in other words.
- The firm's disclosure statement as it is today, and its versions (advice-disclosure point 20, alternative A). A Customer reads what they were given.
- A withdrawn line. The server lists none to a Customer, and its address shows "Not found".
- The notes of a line and of an acknowledgement, who recorded them, and whether the Customer was told that the information is available in writing. The server leaves the first three out; the page does not show the fourth (point 5).
- Anything of disclosure on the page of an advice record and on the page of an account. The advice document of a record prints the firm's statement of the given day (advice-document R27).
- A notice or an email when a line is recorded (advice-disclosure R3).
- A download of a line as a file.

---

## Routes

Routes in **bold** are new.

| Path | Who | Notes |
| --- | --- | --- |
| **`/advice/disclosures/:disclosureId`** | Customer | One disclosure line of their own that is in force |
| `/advice` | Customer | Gains the fourth section |

The nav does not change. On the new route the item Advice is current. An id the server answers 404 for shows "Not found" on that address, as an advice record of another Customer does (C120).

---

## Session

Unchanged.

---

## API calls

| Call | When | Notes |
| --- | --- | --- |
| `GET /users/me/disclosures` | `/advice` | `{ items }`: the lines in force, the latest `givenOn` first, without their texts |
| `GET /users/me/disclosures/{disclosureId}` | The page of a line | With the texts as they were given |

The page Advice then sends four reads. The cut sends no other call.

---

## Dates and words

Days are shown as the portal shows a day, in the words of [customer-portal-advice.md](customer-portal-advice.md).

| Value | Shown as |
| --- | --- |
| Section `Products`, `Limits`, `Reliability`, `Fees`, `Conflicts`, `Complaints`, `Duties` | "What we give advice on", "The limits of our advice", "Reliability events", "Fees for advice", "Conflicts of interest and incentives", "Complaints", "Our duties" |
| `channel` | "in person", "by phone", "by video call", "by email", "by post", "another way", as in [customer-portal-advice.md](customer-portal-advice.md) |
| `inWriting` `true` | "in writing" |
| `inWriting` `false` | "It was told to you and not given in writing. You can read it here, and you can ask your adviser for it in writing." |
| `financialAdviser` `true` | "<name> is a financial adviser and gives advice on behalf of <firm>." |
| An acknowledgement | "You told the firm on <day>, <channel>, that you received this." |

The headings of the sections are those the advice document prints (advice-document R27), so that a Customer finds the same headings in the file and on the page. "We" and "our" in them are the firm, as in its texts. `<firm>` is `firm` of the line, the name a document prints for the Tenant.

No word of this cut has a tone. The words "not given", "changed", "complete", "incomplete", "missing", "required" and "up to date" are on no page of this cut, but for two fixed sentences of the page of a line that use them and say no state of this Customer: that of `inWriting` `false`, and the one at the foot of the page (C137).

---

## Field bindings

### `/advice`

**What the firm told you about itself**, the fourth section, from the list.

Under the heading: "What your adviser's firm gave you about itself: what it gives advice on, what it charges, how to complain. Each entry shows it as you were given it."

| Shows | From | Notes |
| --- | --- | --- |
| "Nothing of this kind is recorded yet." | An empty list | Nothing else of the section |
| A row per line: "Given to you on <day>, <channel>" as a link to the page of the line | `givenOn`, `channel`, `id` | The latest first, as the read gives them |
| Under it, the headings of the sections the line names, in the order of the statement, joined with commas | `sections` | Left out for a line with no section |
| "About your adviser, <name>" | `adviser.name` | Left out when `adviser` is `null` |
| "You told the firm on <day> that you received it." | `acknowledgedOn` | Left out when `null`. Nothing is shown in its place |

The row shows no version, no "in writing", and no mark of any kind.

### The page of a line

`/advice/disclosures/:disclosureId`. Top to bottom:

| Block | Shows | From |
| --- | --- | --- |
| Heading | "What you were given on <day>" | `givenOn` |
| How | "<firm> gave you this <channel>, in writing." Or "<firm> gave you this <channel>." with the sentence of `inWriting` `false` | `firm`, `channel`, `inWriting` |
| The firm's words | "These are the firm's own words, as they were on that day." Then each section the line names, in the order of the statement, under its heading, with its text as paragraphs. Under them: "Version <n> of the firm's statement." | `statement`. Left out when it is `null` |
| The fee rates of that day | Under the text of "Fees for advice": "The firm's advisory fee rates on <day>", one block per currency with its rates in the words of C62 of [customer-portal-advisory-fees.md](customer-portal-advisory-fees.md), and "These were the rates on that day. The rates of an account today are on the page of the account." | `advisoryFeeSchedules`. Left out when the item carries none, or an empty list |
| Your adviser | "Your adviser then: <name>." Then the sentence of `financialAdviser` when it is `true`, and "Reliability events" with the text when `reliability` holds something | `adviser`. Left out when it is `null` |
| Your acknowledgement | The sentence of the acknowledgement | `acknowledgement`. Left out when it is `null`, with nothing in its place |

At the foot of the page: "This is a record of what your adviser's firm gave you. The firm may have changed its information since: this page shows it as you were given it. If you were not given this, or it is not what you were told, tell your adviser or the firm."

The page shows nothing of `writtenOffered`.

---

## Acceptance

| ID | Role / state | Action | Expected |
| --- | --- | --- | --- |
| C127 | Customer with no line in force | Open `/advice` | The fourth section, under "Advice you were given", with its sentence under the heading and "Nothing of this kind is recorded yet.". The page sends `GET /users/me/disclosures` with its three other reads. |
| C128 | Customer with lines | `/advice` | A row per line, the latest first: the day and the channel in words as a link; the headings of its sections in the words of "Dates and words"; "About your adviser, <name>" only for a line that names one; the sentence of the acknowledgement only for a line that has one. No version and no mark. |
| C129 | Customer | Follow the link of a row | `/advice/disclosures/<id>` opens, with the nav item Advice current. |
| C130 | Customer | The page of a line given in writing; one not given in writing | The heading with the day; the firm's name and the channel in words; "in writing", or the sentence of `inWriting` `false`. The same for both values of `writtenOffered`. |
| C131 | Customer | The page of a line with sections | Each section the line names under its heading, in the order of the statement, with its text as paragraphs; the sentence over them and the version under them. A line with no section shows no such block. |
| C132 | Customer | The page of a line that names "Fees for advice" | Under its text, the advisory fee rates of the day of the line, one block per currency, in the words of C62, with their sentence. A line that does not name it, and an empty list, show no rates. |
| C133 | Customer | The page of a line that names an adviser | "Your adviser then: <name>." with the name the line kept; the sentence of a financial adviser only when `financialAdviser` is `true`; "Reliability events" with the text only when there is one. A line with no adviser shows no such block. |
| C134 | Customer | The page of a line with an acknowledgement, and one with none | The sentence with the day and the channel; with none, no block and no sentence in its place. |
| C135 | Customer | Open a line that the server answers 404 for: a withdrawn one, another Customer's, an unknown id | "Not found" on that address. |
| C136 | Customer | Any page of this cut | No form, no button that writes, and no call other than the two `GET`s. The page Advice sends four reads. C121 of [customer-portal-advice.md](customer-portal-advice.md) counts eight `GET`s and the download. |
| C137 | Customer | Any page of this cut | The words "not given", "changed", "complete", "incomplete", "missing", "required" and "up to date" are not on it outside the two fixed sentences of the page of a line that "Dates and words" names, and nothing is drawn in a tone. |
| C138 | Customer | Any page of this cut | Nothing of a line, a text or a reliability event is in storage, in the title of the browser tab or in an address; an address holds the id of the line (C123). |
| C139 | Customer | The page of an advice record, of an account, the Dashboard and Profile | Nothing of disclosure is shown, and none of them sends a call of this cut. |

---

## Tests

The portal tests of `src/CustomerPortal` are the executable form of the rows. Their fixtures, the Customer's own items of the Feature Spec, are in `src/test/advice.tsx`.

| Rows | Where |
| --- | --- |
| C127 to C129 | `features/advice/DisclosuresSection.test.tsx`; `features/advice/AdvicePage.test.tsx`, for the four sections and the four reads |
| C130 to C135 | `features/advice/DisclosurePage.test.tsx` |
| C136 to C139 | `features/advice/adviceReadOnly.test.tsx`, which reads the sources for writes and words, and opens the pages for what they call and what stays in the browser; for C139 the Dashboard, Profile, the page of an account and the page of an advice record |

What the server decides is not proved here: which lines a Customer reads, what is left out of an item, the rates of a day.

The pages were looked at in a browser before the cut landed, at 1280, 800 and 390 pixels, in both themes, with the calls answered from fixtures: the two lines of Riley Chen of advice-disclosure §1.1, a line that was told and not written, and a Customer with none.

### Settled while building

- **The page of a line has three headings under its own**: "The firm's words", "Your adviser" and "Your acknowledgement". Each is left out with its block.
- **The rates of each currency stand under "Accounts in <currency>"**, since the rates of C62 name no currency.
- **The sentence under the heading of the section stands over an empty list too** (C127).
- **Two fixed sentences use the words "not given" and "changed"**: that of a line that was told and not written, and the one at the foot of the page. Both are of this file and say no state of the Customer, so C137 names them.
- **The day in the heading of the page is kept on one line**, on a narrow screen too.

---

## Points confirmed

Each point states the recommendation, which the sections above are written by, and the alternative. All eight were confirmed on 2026-12-24, as recommended.

1. **A fourth section of the page Advice, and a page per line. No nav item.** Recommended: [customer-portal-advice.md](customer-portal-advice.md) names disclosure as a later part of that page, and the firm's disclosure is about its advice. Alternative: a section of Profile, or a nav item "About the firm".
2. **The headings of the sections are those of the advice document.** Recommended: a Customer finds the same headings in the file they download and on the page (advice-document R27). Alternative: headings of the portal's own, in "your adviser's firm" form, such as "What the firm gives advice on".
3. **The page prints the name of the firm.** Recommended: the read of a line carries `firm`, the name a document prints (advice-disclosure R37), and a disclosure is about who the firm is. The section on `/advice` still says "your adviser's firm": the list carries no name. Alternative: "your adviser's firm" on the page too.
4. **The fee rates of the day are shown in the words of the account page, with a sentence that points to today's rates.** Recommended: the Customer reads the same form of a rate in both places (C62), and is told that the rates of a past day are not those of today. Alternative: the rates with no sentence.
5. **Whether the Customer was told that the information is available in writing is not shown.** Recommended: it is a fact the firm keeps about its own conduct, and the page tells the Customer what follows either way: they can read it here, and they can ask for it in writing. Alternative: "You were told that you can have this in writing on request." when `writtenOffered` is `true`.
6. **A line with no acknowledgement shows nothing in its place.** Recommended: "You have not confirmed this" would be a state, and the Customer cannot confirm anything here (AD11). Alternative: "No acknowledgement is recorded. Tell your adviser that you received this."
7. **No state, and not the firm's statement of today.** Recommended: as the server (advice-disclosure R38, its point 20). The foot of the page says in general that the firm may have changed its information. Alternative A of that point, the current statement for a Customer, needs a read that does not exist.
8. **Nothing on the page of an advice record.** Recommended: the Customer's read of a record carries no `disclosure` and names no line, and the advice document prints the statement of the given day. Alternative: a link "What the firm told you about itself" on every record, to the section.

### Found while writing

- **A Customer reads the reliability events of their adviser here.** The server returns them on the Customer's own read (advice-disclosure R38, R40). The form of an adviser statement in the Adviser Portal says so ([adviser-portal-disclosure.md](../adviser-portal/adviser-portal-disclosure.md)).
- **A line that the firm withdraws leaves the list without a word.** Its address then shows "Not found". The Customer is told nothing of a withdrawal, as of a withdrawn advice record.
- **The firm's name on an old line is the name of today.** Firm details have no versions (advice-disclosure, "Found while writing").
- **A statement about an adviser that holds `financialAdviser` `false` and no reliability event shows the name only.** The advice document prints no sentence for it either (advice-document R27).
- **The rates of a line whose day is the day after the current UTC day may still change for one day** (advice-disclosure, "Found while writing"). The page shows what the read gives.
- **Reading a line here is not a giving.** A line that was told and not written can be read here in full, and the platform records nothing when it is opened (advice-disclosure R3).
- **The rich seed has lines for three Customers since the Adviser Portal cut** (rich-demo-seed R42). The pages were looked at with fixtures.

---

## Still open

- The firm's disclosure statement of today for a Customer (advice-disclosure point 20).
- The Customer's own acknowledgement (AD11).
- A link between an advice record and the disclosure that was given for it (point 8).
- A download of a line, and a notice when one is recorded.

---

## Changes to other docs

Made on 2026-12-24, when this file was accepted. The parts marked "with the code" were made when it landed.

| Doc | Change |
| --- | --- |
| [customer-portal.md](customer-portal.md) | "Current slice" and "Routes": the route, and the fourth section of `/advice`. "API calls": the two reads. "Acceptance": the section "Advice" points to C127–C139 here |
| [customer-portal-advice.md](customer-portal-advice.md) | "Current slice": `/advice` has a fourth section, drawn by this file. C109: four sections. C121: eight `GET`s and the download. "Out" and "Still open": disclosure has its spec. History row |
| [README.md](README.md) | The row of this file: accepted |
| [features/bff-customer-portal.md](../features/bff-customer-portal.md) | Route table: the pages of this file call the two reads. R20 does not change. History row |
| [features/advice-disclosure.md](../features/advice-disclosure.md) | §9: the Customer's pages are this file. "Still open": the pages have their specs. History row |
| [advice-roadmap.md](../roadmaps/advice-roadmap.md) | AD7 and §9 row 7: the three portal specs and their state. With the code: §3, the Customer reads what they were given |
| [docs/README.md](../README.md), [function-plan.md](../function-plan.md) | "Current work" names this file as open |

---

## History

What changed in this file after it was written. The text of each change is in git.

| Date | Change |
| --- | --- |
| 2026-12-24 | Written, for review. Eight points wait for confirmation |
| 2026-12-24 | Accepted. The eight points confirmed, as recommended; "Changes to other docs" made. Not landed |
| 2026-12-24 | Landed. "Tests" says where the tests are, the suggested cuts are gone, and "Settled while building" is new. C137 and "Dates and words": the two fixed sentences of the page of a line may use the words "not given" and "changed". No other row changed |
