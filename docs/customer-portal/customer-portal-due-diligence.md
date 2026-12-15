---
title: Customer Portal — Due diligence
status: accepted
language: en
created: 2026-12-14
updated: 2026-12-15
related:
  - README.md
  - customer-portal.md
  - customer-portal-look.md
  - ../adviser-portal/frontend-conventions.md
  - ../adviser-portal/adviser-portal-due-diligence.md
  - ../roadmaps/kyc-roadmap.md
  - ../features/due-diligence-records.md
  - ../features/due-diligence-evidence.md
  - ../features/due-diligence-decision.md
  - ../features/bff-customer-portal.md
  - ../glossary.md
---

# Customer Portal — Due diligence

Portal cut for what a Customer sees of their due diligence record. It is the Customer Portal part of step 4 of [kyc-roadmap.md](../roadmaps/kyc-roadmap.md) §9, roadmap item **KY4**. It consumes [features/due-diligence-records.md](../features/due-diligence-records.md) (KY1), [features/due-diligence-evidence.md](../features/due-diligence-evidence.md) (KY2) and [features/due-diligence-decision.md](../features/due-diligence-decision.md) (KY3), all accepted and landed. Backend contracts live in those Feature Specs. This file owns the rows the cut adds to the page contract [customer-portal.md](customer-portal.md): the field bindings, the Customer's words and the acceptance. The Adviser Portal part is [adviser-portal-due-diligence.md](../adviser-portal/adviser-portal-due-diligence.md).

Since KY1 a Customer can read, through the API, the name, the date of birth and the address the firm holds for them, and since KY3 whether the firm has approved their record. No page shows any of it. A Customer whose adviser is still collecting a document sees a portal with no account and no word about why.

This cut writes the roadmap's **Q13** as page rules: a Customer reads their own particulars, the status in plain words and what is still needed, and writes nothing.

It needs **no server change**: no route, field, permission or BFF prefix. The one read is `GET /users/me/due-diligence`, under `/users`, which the BFF already proxies ([bff-customer-portal.md](../features/bff-customer-portal.md) R20). It stays read only.

**Status is `accepted`** (2026-12-14), **landed 2026-12-14**. It is the build contract of this cut. The eight points of "Points confirmed" were accepted as recommended, and the changes of "Changes to other docs" are made. Where the code and its tests are: the end of this file.

Backend prerequisites (landed):

- `GET /users/me/due-diligence` (due-diligence-records R24; due-diligence-evidence R35; due-diligence-decision R43): `holderKind`; `parties`, one entry with `kind`, `role`, `person`, `unverified` and `documents` (`type`, `recordedAt`); `missing`; `status`, `Approved` or `InProgress`; `updatedAt`. With no record: `parties` empty, the four names in `missing`, `"status": "InProgress"`.
- The read carries no relationship, no rating, no level, no note, no name of a person of the firm, no document number, no copy and no restriction. This cut asks for none of them.

Session stays the BFF cookie. All calls go through `/api`.

---

## Current slice

**In**

- On the Profile page: a section **Your details** with the status in words, the legal name, the date of birth and the address the firm holds, what is still needed, and the identity documents the firm has recorded, each by its type and its day.
- On the Dashboard of a Customer with no account: one sentence with a link to that section, while the status is not `Approved`.

**Out**

- Any server change, and any write. A Customer types nothing and sends no file (roadmap Q13; custodial-roadmap D6). A Customer who prepares their own record is KY12.
- Why the Customer is with the firm, as the firm wrote it. The read does not carry it (due-diligence-records R24).
- A risk rating, a level of due diligence, a note, a declined record as "declined", who prepared or decided, and a restriction. The read carries none, and no page of this portal names one (roadmap P8).
- A copy of a document, and the number of one, masked or not (due-diligence-evidence R35).
- A history of the record: earlier submissions, earlier names.
- A notice, an email, a count in the nav.
- A sentence on the accounts list or on the page of an account. A Customer opens no account, so there is no form to explain.
- A formal request to read or correct what is held. It is the firm's (roadmap §7).

---

## Routes

None is added. The cut changes `/profile` and `/dashboard`.

---

## Session

Unchanged from [customer-portal.md](customer-portal.md).

---

## API calls

| Call | When | Notes |
| --- | --- | --- |
| `GET /users/me/due-diligence` | Profile page; the Dashboard of a Customer with no account | Own record. A Customer with no record gets the empty form, not a 404 |
| `GET /accounts?page=1&pageSize=1` | Dashboard | New on this page: its `totalCount` says whether the Customer has an account. Own accounts, of every status |

---

## Dates and words

- The date of birth is a day and is shown as it is, `1984-03-17`. `recordedAt` and `updatedAt` are instants and are shown as the local day, the first ten characters of `formatInstant`.
- The legal name is the first name, the middle names and the family name with one space between them, leaving out what is `null`.
- **The page says what the firm did, in the Customer's words.** It says "your firm" and "your adviser". It does not say due diligence, record, submission, verification, compliance, check, review or risk.
- **Two states and no third.** `Approved` reads "Approved" and `InProgress` reads "In progress". A record the firm declined reads "In progress", as the read gives it (due-diligence-decision R43): what the firm decided about a person is told by the firm, not by a page.
- The types of a document, from `type`: Passport; Travel document; National identity card; Driver licence; Firearms licence; Birth certificate; Citizenship certificate; Photo card; Bank document; Government document; Other document.

---

## Field bindings

### "Your details" on the Profile page

A section after Password and before "Bank accounts" (C22) and "Tax details" (C28), in their form: read only, with one line at its end that says how to change it. Top to bottom:

| Part | From | Shows |
| --- | --- | --- |
| Status | `status` | A status badge: "Approved" in the tone `done`, or "In progress" in the tone `progress`. Under it one sentence, below |
| Legal name | `parties[0].person` | The legal name, or "Not provided yet" when the family name is `null` |
| Date of birth | `dateOfBirth` | The day, or "Not provided yet" |
| Address | `address` | Each line, then `countryName`; or "Not provided yet" |
| Still needed | `missing`, `parties[0].unverified` | A list, below. Not shown when it would be empty |
| Identity documents | `parties[0].documents` | A list, oldest first: the type and "recorded <day>". With none: "None recorded yet." |
| Last updated | `updatedAt` | "Last updated <day>". Not shown when `null` |
| The last line | | "To change these details, contact your adviser." |

The sentence under the status:

| Case | Sentence |
| --- | --- |
| `Approved` | Your firm has approved your details. |
| `InProgress`, and the list "Still needed" has a line | Your firm is still collecting your details. |
| `InProgress`, and the list is empty | Your firm has your details and is looking at them. |

The list "Still needed", one line for each name, in this order:

| Name | Line |
| --- | --- |
| `missing` has `FamilyName` | Your full legal name |
| `missing` has `DateOfBirth` | Your date of birth |
| `missing` has `Address` | Your home address |
| `missing` has `Purpose` | Why you are investing with your firm |
| `unverified` has `Name`, and `FamilyName` is not missing | An identity document that shows your name |
| `unverified` has `DateOfBirth`, and `DateOfBirth` is not missing | An identity document that shows your date of birth |

- Over the list: "Your adviser still needs:". Under it: "Your adviser will ask you for these. You cannot send them here."
- A particular that is missing is not also listed as unverified: there is nothing to show a document for yet. When both `Name` and `DateOfBirth` would be listed, they are one line: "An identity document that shows your name and your date of birth".
- With no record (`parties` empty): the status "In progress", "Not provided yet" three times, the four lines of `missing`, and "None recorded yet."
- The list is shown whenever it has a line, also beside "Approved": a record that was approved and is being changed reads `Approved`, and the read returns the particulars the firm holds now (due-diligence-decision R43).
- While the read has not answered the section shows "Loading…". When it fails: "Your details could not be read."
- The section has no form, no button and no link to a document.

### The Dashboard

The Dashboard reads `GET /accounts?page=1&pageSize=1`. When its `totalCount` is 0, and only then, it reads `GET /users/me/due-diligence`. While `status` is `InProgress` it shows one line over its cards: "Your firm is still setting up your details. See what it holds on your Profile.", with "Profile" a link to `/profile`. With `Approved`, with an account, while a read has not answered and when one fails, the line is not shown.

---

## Acceptance

Rows of the page contract, in the form of [customer-portal.md](customer-portal.md). The ids continue its `C` rows.

| ID | Given | When | Then |
| --- | --- | --- | --- |
| C101 | A Customer with a record | Profile page | A section "Your details" after Password and before "Bank accounts", from `GET /users/me/due-diligence`: the status badge with its sentence, Legal name, Date of birth, Address with the name of the country, "Last updated", and the line "To change these details, contact your adviser." No form and no button. |
| C102 | A Customer | Profile page, the status | `Approved`: "Approved" in the tone `done` and "Your firm has approved your details." `InProgress`: "In progress" in the tone `progress`, with "Your firm is still collecting your details." when "Still needed" has a line and "Your firm has your details and is looking at them." when it has none. No other state is shown. |
| C103 | A Customer whose record lacks something | Profile page, "Still needed" | "Your adviser still needs:" and one line for each name of `missing` and of `unverified`, with the words and the order of "Field bindings"; a particular that is missing is not also listed as unverified, and the two documents lines are one when both apply. Under it "Your adviser will ask you for these. You cannot send them here." With nothing to list the part is not shown. It is shown beside "Approved" too when it has a line. |
| C104 | A Customer with documents recorded | Profile page, "Identity documents" | One line for each entry of `documents`, oldest first: the type in words and "recorded <day>". No number, no description and no link. With none: "None recorded yet." |
| C105 | A Customer with no record | Profile page | "In progress", "Not provided yet" for the name, the date of birth and the address, the four lines of `missing`, "None recorded yet.", and no "Last updated". |
| C106 | A Customer with no account | Dashboard | With `status` `InProgress`: the line "Your firm is still setting up your details. See what it holds on your Profile." with the link. With `Approved`: no line. The Dashboard reads `GET /accounts?page=1&pageSize=1`, and sends the due diligence read only when its `totalCount` is 0. |
| C107 | A Customer | Any page | No page shows a risk rating, a level, a note, the word "declined", a name of a person of the firm, a document number or a restriction, and the words of "Dates and words" that the page does not say are in no text of the cut. No route and no BFF prefix is added, and the portal sends no write. |

---

## Tests

Portal tests in `portal.test.tsx`, a block "Customer Portal due diligence (customer-portal-due-diligence C101–C107)", with the Customer's own item of due-diligence-records §8.1 and due-diligence-evidence §8.1 as fixtures: a record that is approved; one in progress with a name of `missing` and both names of `unverified`; one in progress with nothing to list; one with no record; one approved with something unverified; the documents list with two documents and with none; a read that fails. For the Dashboard: a Customer with no account in each status, and a Customer with an account, with the calls sent. For C107: a test that reads the texts of the section for the words it does not say.

The time zone of the tests is `Pacific/Auckland`.

Do not re-prove here what the server decides: what is missing or unverified, the status a Customer reads, what the read leaves out, or that a Customer reads only their own record.

The section is looked at in a browser before the cut lands, at a wide and a narrow window, in both themes, on the rich seed in Development: a Customer with an approved record and one whose record is in preparation.

### Suggested cuts

Each a failing-tests commit and then its code.

| Cut | What | Rows |
| --- | --- | --- |
| 1 | The section "Your details" | C101–C105, C107 |
| 2 | The line of the Dashboard | C106 |

---

## Messages

| Situation | Message |
| --- | --- |
| `Approved` | Your firm has approved your details. |
| `InProgress`, something still needed | Your firm is still collecting your details. |
| `InProgress`, nothing still needed | Your firm has your details and is looking at them. |
| A particular that is `null` | Not provided yet |
| Over "Still needed" | Your adviser still needs: |
| Under "Still needed" | Your adviser will ask you for these. You cannot send them here. |
| Both particulars unverified | An identity document that shows your name and your date of birth |
| No document | None recorded yet. |
| A document | Passport, recorded 2026-12-16 |
| The last line | To change these details, contact your adviser. |
| The read failed | Your details could not be read. |
| The Dashboard, no account, in progress | Your firm is still setting up your details. See what it holds on your Profile. |

---

## Points confirmed

Accepted 2026-12-14 as recommended. Each point states the choice, written into the sections above, and the alternative that was not taken.

1. **A section of the Profile page, not a page of its own** (roadmap KY4 "What"). Recommended: the roadmap names the Profile page, which already holds the two things the firm keeps about a Customer that the Customer cannot change, the bank accounts and the tax details, in the same form. Alternative: a nav item "Your details", which the nav of four items has room for and which KY12 would want when a Customer can write.
2. **Two states, in the words "Approved" and "In progress"** (roadmap Q13, P8, P9). Recommended: the read gives two values and the page shows two. "Approved" says what a person of the firm did; the page does not say "verified", "confirmed" or "complete", which would be the platform's claim. Alternative: softer words, "All set" and "Being set up", which say less about who decided.
3. **A third sentence for a record that lacks nothing and is not approved.** Recommended: such a record is ready, submitted or declined, and the Customer cannot tell which and is not told. "Your firm has your details and is looking at them" is true of the first two and says nothing false of the third; a firm that declines a Customer tells them itself. Alternative: one sentence for every `InProgress`.
4. **"Still needed" names the purpose of the relationship too.** Recommended: `missing` has `Purpose` when the firm has not written why the Customer is here, and the Customer is the person who can say it. The line names the question and not the firm's text, which the read does not carry. Alternative: only the three particulars and the two documents lines, so that the list holds only what the Customer can see on the page.
5. **An unverified particular reads as a document the adviser still needs to see.** Recommended: it is what the Customer can do about it, and it is how most firms verify. A firm that verifies by an electronic check asks for nothing, and the line is then wrong by a little until the adviser records the check. Alternative: "Your name is not confirmed yet", which is true for every method and tells the Customer nothing to do.
6. **The page shows the particulars the firm holds now, also while a change waits beside an approval.** Recommended: it is what the read returns (due-diligence-decision, "Found while writing"), and a Customer who has just told their adviser a new address sees it. The status stays "Approved". Alternative: the approved particulars, which needs a field the read does not have.
7. **A line on the Dashboard for a Customer with no account.** Recommended: it is the one person for whom the portal is otherwise empty, and the line says where to look. A Customer with an account is not shown it, so nobody who is already investing is told that something is "still" open. It costs the Dashboard one read of one account for every Customer. Alternative: no line; the section of the Profile page is enough.
8. **No glossary term.** Recommended: the words of this page are the Customer's and are no terms of the docs.

### Found while writing

- **`missing` and `unverified` can both name the name.** A record with no family name lacks it and has it unverified. The page lists it once, as missing.
- **A declined Customer sees "Your firm has your details and is looking at them."** when nothing is missing. That is the cost of two states (due-diligence-decision point 21). The firm tells a Customer it has declined them.
- **A Customer who was there before KY3 has no record and may hold accounts.** They read "In progress" with four lines still needed, on the Profile page only. Nothing is stopped for them (due-diligence-decision R29), and the page does not say that anything is.
- **A restricted Customer sees nothing of it**, here or on any page: a receipt that waits in suspense is not on a read a Customer can call (due-diligence-decision R38).
- **The page gives no notice of what is collected and why.** Principle 3 of the Privacy Act asks the firm for one (due-diligence-records, "Found while writing"). The section shows a Customer what is held; the notice stays the firm's.
- **The Dashboard does not read the accounts today.** It reads the net worth of the Customer. The line needs one small read more, of one account, to know that there is none; a Customer with an account pays that read and sees nothing new.

### Found while building

- **The section has its own name in the code**, `YourDetailsSection`, and its title is a heading (`role="heading"`), as a screen reader expects of a section of the Profile page.
- **The Dashboard counts the accounts with a read of its own**, `GET /accounts?page=1&pageSize=1` with no custody mode; the accounts list reads each custody mode with 100 rows and is not on the Dashboard.
- **The line is drawn inside the page of the net worth.** While the net worth has not answered, the Dashboard shows its loading sentence and no line; the line comes with the cards.
- **"To change these details, contact your adviser."** is the last line of the tax details too. The tax details test now reads it inside its own card.
- **No word test of the sources.** C107 is proved on what the section shows, in three states, not on its source: the source names the fields of the read, such as `unverified`.
- **The browser look**, 2026-12-14: Chromium, the calls answered from fixtures and not by the backend: the Profile page with an approved record and with one in progress, the Dashboard of a Customer with no account, at 1,280 and 400 px, in both themes.

---

## Still open

- A page of its own, and a Customer who writes their details and sends their documents (KY12).
- The approved particulars beside a change that waits.
- A line for a Customer who holds accounts and has no approved record.
- What the page says when the enhanced level, a screening or a review asks the Customer for more (KY5 to KY7).
- "Your details" for a company and a trust: the entity, the names and the positions of the people behind it, and the particulars of the person who holds the login. A portal spec of its own ([due-diligence-entities.md](../features/due-diligence-entities.md) R44 and §9; accepted 2026-12-15, landed 2026-12-15). Until it lands, this page is a contract for the record of an `Individual` with one party.
- A notice of what is collected and why, as a text of the firm.

---

## Changes to other docs

Made when this file was accepted (2026-12-14). Each doc is changed in place, and each changed row said that it is accepted and not landed; since the cut landed (2026-12-14) they say that it landed. The rows marked "with the code" changed when the cut landed.

| Doc | Change |
| --- | --- |
| [customer-portal.md](customer-portal.md) | "Current slice": the section and the line. Routes: `/profile` and `/dashboard` name them. "API calls used by the portal": the read. A section "Due diligence" that points here for C101–C107. Front matter. History row |
| [customer-portal-look.md](customer-portal-look.md) | "The tone of each status": "Approved" `done` and "In progress" `progress` of this section (C84) |
| [README.md](README.md) | The row of this file: accepted, not landed; it owns the rows C101 to C107 |
| [features/bff-customer-portal.md](../features/bff-customer-portal.md) | Route table: a page calls `GET /users/me/due-diligence`. R20 does not change. History row |
| [features/due-diligence-records.md](../features/due-diligence-records.md), [features/due-diligence-evidence.md](../features/due-diligence-evidence.md), [features/due-diligence-decision.md](../features/due-diligence-decision.md) | §9: the Customer's page is this file. R43 of the last: the words of the two values are here |
| [kyc-roadmap.md](../roadmaps/kyc-roadmap.md) | KY4 and §9 step 4: accepted, for this portal. §8: Q13 is written as rules. With the code: §3, a Customer reads it on a page |
| [docs/README.md](../README.md), [function-plan.md](../function-plan.md), [features/README.md](../features/README.md) | "Current work" names this file as open; the roadmap row; §7, the row "KYC / AML"; the paragraph on the roadmap |

---

## Where the code and its tests are

| Part | Code | Tests |
| --- | --- | --- |
| "Your details" (C101 to C105, C107) | `src/CustomerPortal/src/features/profile/YourDetailsSection.tsx`, `ProfilePage.tsx`, `profileApi.ts` (`getMyDueDiligence`) | `src/CustomerPortal/src/portal.test.tsx`, "Customer Portal due diligence (customer-portal-due-diligence C101–C107)" |
| The line of the Dashboard (C106) | `src/CustomerPortal/src/features/dashboard/DetailsLine.tsx`, `DashboardPage.tsx`; `features/accounts/accountsApi.ts` (`getAccountCount`) | the same block, "the line of the Dashboard (C106)" |
