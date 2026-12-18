---
title: Adviser Portal — Reliance pages
status: accepted
language: en
created: 2026-12-17
updated: 2026-12-18
related:
  - README.md
  - frontend-conventions.md
  - adviser-portal-due-diligence.md
  - adviser-portal-due-diligence-entities.md
  - adviser-portal-due-diligence-identity-checks.md
  - adviser-portal-due-diligence-review.md
  - adviser-portal-due-diligence-file.md
  - adviser-portal-nav-groups.md
  - adviser-portal-page-structure.md
  - ../roadmaps/kyc-roadmap.md
  - ../features/due-diligence-reliance.md
  - ../features/due-diligence-evidence.md
  - ../features/due-diligence-file-and-register.md
  - ../features/compliance-role.md
  - ../features/bff-adviser-portal.md
  - ../glossary.md
---

# Adviser Portal — Reliance pages

Portal cut for due diligence done by someone else: the reliance arrangements of a firm, a verification by reliance with its verification records, and the reliance file. It is the eighth of the nine portal specs of [kyc-roadmap.md](../roadmaps/kyc-roadmap.md) §9.2, and it draws roadmap candidate **KY14**. It consumes [features/due-diligence-reliance.md](../features/due-diligence-reliance.md), accepted and landed (2026-12-17). Backend contracts live in that Feature Spec. This file owns the page scope, the field bindings, the words and the acceptance rows `RL` in the Adviser Portal. It needs [adviser-portal-due-diligence-file.md](adviser-portal-due-diligence-file.md) landed, whose section holds the button of the reliance file, and [adviser-portal-due-diligence-identity-checks.md](adviser-portal-due-diligence-identity-checks.md), which draws what is under a verification.

Since KY14 a verification has a fifth method, `Reliance`. The form of a verification offers four, and the verifications table prints the word "Reliance" with no firm. An arrangement, the verification records and a reliance file are written over the API only.

It needs **one server change**, in "Server part": the prefix `/reliance-arrangements` on the allow-list of this portal's BFF. No route, table, permission or problem code.

**Status is `accepted`** (2026-12-18), and it landed on 2026-12-18. The ten points of "Points confirmed" were confirmed as recommended on 2026-12-18, and the changes of "Changes to other docs" were made when it was accepted. No mockup was drawn for it: the pages are looked at in a browser before the cut lands ("Tests").

No page of this cut says that a party "is verified by" another firm as a fact, that the other firm "is approved", or that either firm met a requirement of the law (due-diligence-reliance R4, R29; roadmap P1, P9). A page says that a person of the firm stated that another firm verified, and that the firm decides and rates every Customer itself.

Backend prerequisites (landed):

- `GET /reliance-arrangements`, `GET /reliance-arrangements/{id}`, `POST`, `PUT` and `POST …/{id}/end` (due-diligence-reliance R8 to R11).
- The method `Reliance` with `relianceArrangement` on the write of a verification (R13, R14).
- `POST …/verifications/{verificationId}/records/request` and `…/records/receive` (R18, R19).
- `reliance` on a verification, and `reliedOn` and `relianceRecordsAwaited` on a party, on the evidence read and the staff read (R32, R33).
- `POST …/due-diligence/reliance-file` (R24), and `form`, `arrangement` and `requestedOn` on a row of the files made (R28).
- The kind `RelianceEnded` of a review reason (R21).

Session stays the BFF cookie. All calls go through `/api`.

---

## Current slice

**In**

- In the nav group Compliance, the item **Reliance arrangements** (`/reliance-arrangements`): the list for everyone who prepares records; the create, the change and the end for a holder of the compliance permissions.
- On the form of a verification: the method "Another firm verified", with the choice of an arrangement.
- Under a verification by reliance: the firm, whether its arrangement has ended, and the verification records, with "Record the request" and "Record the receipt".
- A party that rests on another firm's due diligence, said beside the party and on the decision card.
- In the section "Due diligence file" of the tab: "Make a file for another firm".
- The links of a review reason of the kind `RelianceEnded`.
- The server part.

**Out**

- A check of the other firm. The platform checks nothing about it, and no page looks up a register (R4).
- A count of working days, a deadline or a reminder for verification records (R17).
- A link between a migration batch and an arrangement (R22).
- A list of the Customers whose records rest on an arrangement. An arrangement names no Customer (R11); the register prints the mark (R31).
- The class exemption for the customers of a licensed managing intermediary. The server spec does not build on it.
- The Back Office and the Customer Portal. Neither gets anything (R35).

---

## Routes

Routes in **bold** are new.

| Path | Who | Notes |
| --- | --- | --- |
| **`/reliance-arrangements`** | TenantAdmin, Adviser, ComplianceOfficer | The arrangements of the firm |
| **`/reliance-arrangements/new`** | A holder of the compliance permissions | Record an arrangement |
| **`/reliance-arrangements/:id`** | TenantAdmin, Adviser, ComplianceOfficer | One arrangement |
| **`/reliance-arrangements/:id/edit`** | A holder of the compliance permissions | Change one |
| **`/customers/:id/due-diligence/verifications/:verificationId/records`** | as `/customers/:id/due-diligence` | Record the receipt of verification records |
| `/customers/:id/due-diligence/verifications/new` | as today | The fifth method |
| `/customers/:id/due-diligence`, `…/parties/:partyId` | as today | What is under a verification by reliance; the marks; the button of the reliance file |
| `/customers/:id/due-diligence/review`, `/review-reasons` | as today | The links of a `RelianceEnded` reason |

- On the four routes of an arrangement the item Reliance arrangements is current. The route of the receipt shows the header of the Customer and the tabs with Due diligence current.
- A caller without the compliance permissions who opens `…/new` or `…/edit` sees the list, or the page of the arrangement, and sends no write.
- An id the firm does not have shows "Not found".
- A ComplianceOfficer opens the five routes; they join the routes of compliance-role R23.

---

## Calls

`C` stands for `/users/customers/{customerId}`.

| Call | When | Notes |
| --- | --- | --- |
| `GET /reliance-arrangements?direction=&status=&basis=&search=&page=&pageSize=20` | The list | Needs the BFF prefix of "Server part" |
| `GET /reliance-arrangements?direction=Inward&status=InForce&pageSize=100` | The form of a verification, when "Another firm verified" is chosen | The arrangements to choose from |
| `GET /reliance-arrangements?direction=Outward&status=InForce&pageSize=100` | The dialog of a reliance file | The same |
| `GET /reliance-arrangements/{id}` | The page and the edit form of an arrangement | With `rowVersion` |
| `POST /reliance-arrangements`, `PUT /reliance-arrangements/{id}`, `POST /reliance-arrangements/{id}/end` | The form; "End the arrangement" | |
| `POST C/due-diligence/parties/{partyId}/verifications` | Save on the form of a verification | `method` `Reliance` with `relianceArrangement` |
| `POST C/due-diligence/verifications/{verificationId}/records/request` | "Record the request" | `{ requestedOn }` |
| `POST C/due-diligence/verifications/{verificationId}/records/receive` | Save on the form of a receipt | `{ receivedOn, documents, note }` |
| `POST C/due-diligence/reliance-file` | "Make a file for another firm" | `{ arrangement, copies, requestedOn, reason }`. The answer is the bytes of a PDF or of an archive |

---

## Words and tones

| Value | Word | Tone |
| --- | --- | --- |
| `direction` `Inward` | Your firm relies on it | |
| `direction` `Outward` | It relies on your firm | |
| `basis` `ReportingEntity` | Reporting entity | |
| `basis` `OverseasEquivalent` | Overseas equivalent | |
| `basis` `BusinessGroupMember` | Member of the same business group | |
| `basis` `Agent` | Agent | |
| An arrangement `InForce` | In force | `neutral` |
| An arrangement `Ended` | Ended | `neutral` |
| `method` `Reliance` | Another firm verified | |
| `records.state` `NotRequested` | Verification records not requested | |
| `records.state` `Requested` | Verification records requested | |
| `records.state` `Received` | Verification records received | |
| `reliedOn` `true` | Rests on another firm's due diligence | `neutral` |
| `relianceRecordsAwaited` `true` | Verification records awaited | `neutral` |

- The basis says in what capacity the firm that does the due diligence does it: for "Your firm relies on it" that is the other firm, for "It relies on your firm" your own firm (R7). The form says so under the select.
- Neither mark has the tone `attention`: verification records wait for the other firm, and nothing on the platform waits for them (R20).
- The firm of a verification is the name the verification kept, which may not be the name of the arrangement today (R15).

---

## The arrangements of the firm

`/reliance-arrangements`, from `GET /reliance-arrangements`. The title is "Reliance arrangements". Over the list: "An arrangement is your firm's record of its arrangement with one other firm. It is not the written agreement, which your firm keeps. The platform checks nothing about the other firm." (R4, R12).

| Column | From | Notes |
| --- | --- | --- |
| Firm | `firmName`, `countryName` | The name as a link to the page of the arrangement; the country under it |
| Direction | `direction` | |
| Basis | `basis` | |
| Agreed on | `agreedOn` | |
| Status | `status`, `ended.on` | The badge; "on <day>" under "Ended" |
| In use | `verificationsInForce`, `recordsAwaited`, `filesMade` | For "Your firm relies on it": "<n> verifications in force" and, when above 0, "<m> with records awaited". For "It relies on your firm": "<n> files made" |

Four filters, each kept in the address:

| Filter | Control | Address and parameter |
| --- | --- | --- |
| Search | An input, a part of the firm name | `search=` |
| Direction | A select: All; Your firm relies on it; It relies on your firm | `direction=` with `Inward` or `Outward` |
| Status | A select: In force; Ended; All | `status=` with `InForce` or `Ended`; `All` in the address sends none |
| Basis | A select: All, then the four | `basis=` |

- The list opens on "In force".
- "New arrangement" is shown to a holder of the compliance permissions.
- A list with no row and no filter but the status reads "No reliance arrangement."; otherwise "No arrangement matches these filters." and "Clear filters".
- The pager of the portal, 20 to a page. The server orders the list by the firm name.

---

## One arrangement

`/reliance-arrangements/:id`.

- **The fields**: the firm name, the country, the registration, the direction, the basis, "Agreed on", the note, "Recorded by <name> on <instant>", the status badge.
- **In use**: the numbers of the list, each on its line. "It names no customer. The Due Diligence Register marks the records that rest on another firm." (R11, R31).
- **The end**, for an ended one: "Ended on <on>", "by <name> on <instant>", and the note.
- **Actions**, for a holder of the compliance permissions, while the arrangement is in force: "Edit" and "End the arrangement".

**"End the arrangement"** opens a dialog.

- "Ended on", a date input, required. "Note", required, at most 1,000 characters: "Why the arrangement ended."
- Over the buttons: "An end is not undone. No new verification names this arrangement and no file is made for it. What was recorded before stays as it is." For "Your firm relies on it" also: "An approved record that rests on it, and whose verification records never came, becomes due for review at the next check." (R10, R21).
- It sends `{ endedOn, note, rowVersion }`. A 400 is at its field (`errors.EndedOn`, `errors.Note`); `errors.Status` shows the server's sentence. A 409 shows the conflict notice and reads the arrangement again.

---

## The form of an arrangement

`/reliance-arrangements/new` and `…/:id/edit`.

| Field | Control | Notes |
| --- | --- | --- |
| Direction | Two radio buttons: "Your firm relies on this firm" and "This firm relies on your firm" | Required. On the edit form it is text: the direction is fixed (R6) |
| Basis | A select of the four. "Overseas equivalent" is offered only for "Your firm relies on this firm" | Required. On the edit form it is text (R7). Under it, the sentence of the basis chosen, below |
| Firm name | An input of the width `long`, at most 200 characters. "The legal name of the other firm." | Required |
| Country | A select from `GET /countries`. "Where the other firm is resident." | Required. For "Overseas equivalent", New Zealand is not offered |
| Registration | An input, at most 100 characters. "A number of the other firm in a public register." | Optional |
| Agreed on | A date input, empty when the form opens. "The day the firm that does the due diligence agreed to do it and to give what it holds; for an agent, the day it was authorised." | Required |
| Note | A text area, at most 2,000 characters | Marked required for "Your firm relies on this firm": "What your firm did to satisfy itself that it may rely on this firm." Optional otherwise |

The sentence of each basis, in the words of R7:

| Basis | Sentence |
| --- | --- |
| Reporting entity | The firm that does the due diligence does it as a reporting entity under the Act. |
| Overseas equivalent | It is resident in another country and is supervised or regulated there for AML/CFT purposes. |
| Member of the same business group | The two firms are members of the same designated business group. |
| Agent | It acts as an agent that the relying firm authorised. |

- Under the form: "The platform keeps what you state here and checks none of it: not that the other firm is supervised, not that it consents, not that it can give its records. The firm that relies stays responsible for its own due diligence." (R4).
- The create sends the seven fields; the change sends `{ firmName, country, registration, agreedOn, note, rowVersion }`. A 400 is at its field (`errors.Direction`, `errors.Basis`, `errors.FirmName`, `errors.Country`, `errors.Registration`, `errors.AgreedOn`, `errors.Note`); `errors.Arrangements` and `errors.Status` as a sentence over the form. A 409 shows the conflict notice and keeps what was typed.
- On the edit form, over the fields: "A verification and a file that named this arrangement before keep the firm name they were written with." (R9).
- A 201 opens the page of the arrangement. "Save" on the edit form returns to it.

---

## The form of a verification

`/customers/:id/due-diligence/verifications/new`. A fifth method.

| Method | Sentence |
| --- | --- |
| Another firm verified | Another firm did the due diligence, and your firm relies on it. Choose the arrangement. No document is needed: the other firm holds the evidence. |

With it chosen:

| Field | Change |
| --- | --- |
| Arrangement | A select of the arrangements of `GET /reliance-arrangements?direction=Inward&status=InForce`, each as its firm name and its basis. Required. Sent as `relianceArrangement` |
| What you verified | Every checkbox the party has, as for every method (R14) |
| Documents | Shown, with none required |
| Verified on | The label reads "Information received on": the day the identity information came from the other firm |
| Source reference | Shown, optional. "The reference the other firm uses for this customer or for its check." Source is not shown |
| The link | Not shown: only an electronic check takes one |
| Note | Marked required where another rule asks for it: with a source of wealth or of funds, or with a structure |

- **The statement** over the buttons: "You are stating that your firm received the identity information of <party> from <firm name> and relies on that firm for the verification of: …", then what is ticked, with the values of the record read, as for every method.
- Under it: "Your firm stays responsible. A second person of your firm still decides on this record and rates the customer." (R16).
- **No arrangement to choose.** When the list is empty, the method can be chosen and the select is replaced by: "Your firm has no arrangement in force under which it relies on another firm." For a holder of the compliance permissions with a link "Record one" to the form of an arrangement; for every other caller: "A person of your firm who decides records one." "Save" is disabled.
- A 400 `errors.RelianceArrangement` is shown at the select. It also comes when the arrangement ended while the form was open; the form then reads the list again.

---

## Under a verification by reliance

In the verifications table, wherever it is drawn. The column Method reads "Another firm verified". Under the row:

- "By reliance on <firmName> (<basis>)", the name as a link to the page of the arrangement.
- "The arrangement ended on <ended>." when `arrangement.ended` is not `null`.
- **The verification records**, from `records`:

| State | Shows | Buttons |
| --- | --- | --- |
| `NotRequested` | "Verification records not requested." | "Record the request", "Record the receipt" |
| `Requested` | "Verification records requested on <requestedOn>, recorded by <name>." | "Record the receipt" |
| `Received` | "Verification records received on <receivedOn>, recorded by <name>." Then the request, when there was one; the note; and "Came with them:" with the type of each document of `records.documents` as a link | None |

- Under the records, while they are not received: "Your firm may ask the other firm for the copies it used to verify. The platform counts no days and sends no reminder. Nothing waits for the copies." (R17, R20).
- The buttons are not shown for a withdrawn verification. They are shown while the record is submitted: each adds a fact and changes no cover (R20).

**"Record the request"** opens a dialog with "Requested on", a date input, required, opened on today's date of the browser, and: "A request is not undone." It sends `{ requestedOn }`. A 400 `errors.RequestedOn` is at the field; `errors.Records` shows the server's sentence and reads the evidence again.

### The form of a receipt

`/customers/:id/due-diligence/verifications/:verificationId/records`. It reads the evidence and finds the verification. A verification that is not by reliance, is withdrawn or has records that are received shows the sentence of its case and no form.

| Field | Control | Sent as |
| --- | --- | --- |
| Received on | A date input, required, opened on today's date of the browser | `receivedOn` |
| Documents that came | A checkbox for each document of the party that is not removed and that the verification does not rest on already: its type, its description and, for an identity document, its masked number. At most 5 | `documents` |
| Note | A text area, at most 1,000 characters. "What came." Marked required while no document is ticked | `note` |

- Over the list: "Record each document that came and add its copy first, on the page of the party. Then tick it here." with a link back.
- Under it: "The verification rests on these documents from then on. They and their copies can no longer be removed." (R19).
- The statement: "You are stating that the verification records of <firm name> came on <day>." Under it: "A receipt is not undone."
- A 400 is at its field (`errors.ReceivedOn`, `errors.Documents`, `errors.Note`); `errors.Records` as a sentence over the form.
- "Save" returns to the page it was opened from and reads the evidence and the record again.

---

## A party that rests on another firm

From `reliedOn` and `relianceRecordsAwaited` of the staff read.

- **Beside a party**, in Particulars on the tab, in the table of related parties and on the page of a party: "Rests on another firm's due diligence", and after it "Verification records awaited" when that flag is `true`.
- **The decision card**, over its fields, for each party with `reliedOn` `true`: "<name>: a person of your firm recorded that another firm verified this party. Your firm decides and rates this customer itself." With `relianceRecordsAwaited` `true`: "Its verification records were requested and have not come." The card disables nothing (R16, R20).
- The firm is in the verifications table of the party, which the tab shows under the card for the Customer party.

---

## Make a file for another firm

A second button in the section "Due diligence file" of the tab ([adviser-portal-due-diligence-file.md](adviser-portal-due-diligence-file.md)), for a holder of the compliance permissions. It opens a dialog.

| Field | Control | Sent as |
| --- | --- | --- |
| For | A select of the arrangements of `GET /reliance-arrangements?direction=Outward&status=InForce`, each as its firm name. Required | `arrangement` |
| Reason | An input of the width `long`, required, at most 500 characters | `reason` |
| The other firm asked on | A date input, optional | `requestedOn`, `null` when empty |
| With the copies of the documents | A checkbox, not ticked | `copies` |

Sentences over the buttons:

- "The file holds what your firm held to identify this customer when it approved the record: the particulars of each party, the level, and each verification with its documents. It holds no rating, hit, alert or note, nothing about the customer's accounts, and no name of a person of your firm." (R25, R26).
- "The platform sends the file to nobody. Whether the customer was told that their information goes to the other firm is for your firm to settle before you make it." (R29).
- With the checkbox ticked: the sentence of copies of the due diligence file.

In the place of the button, the first that applies:

- The record is not `Approved`: "A file for another firm is made for a customer whose due diligence record is approved." (R24).
- The firm has no arrangement of that direction in force: "Your firm has no arrangement in force under which another firm relies on it."

The download is that of the due diligence file (DF8 of [adviser-portal-due-diligence-file.md](adviser-portal-due-diligence-file.md)), with the file name `reliance-file-{customerId}-{yyyyMMdd}`. A 400 is at its field (`errors.Arrangement`, `errors.Reason`, `errors.RequestedOn`, `errors.Copies`); `errors.Status` shows the server's sentence. After the dialog closes the page reads the files made again, where the row reads "For another firm: <firm name>".

---

## A review reason of an ended arrangement

On the Review page and in the list of the firm's reasons, a reason of the kind `RelianceEnded` gains two links, from its `detail`: "Arrangement", to `/reliance-arrangements/{arrangement}`, and "Evidence", to the tab Due diligence of the Customer. Its words are those of [adviser-portal-due-diligence-review.md](adviser-portal-due-diligence-review.md).

---

## The nav

- **The item Reliance arrangements**, `/reliance-arrangements`, last in the group Compliance, for a TenantAdmin, an Adviser and a ComplianceOfficer. It has no count: nothing in the list waits for a person.

---

## Server part

One change, to the Feature Spec that owns the rule, made in place when this file was accepted.

### S1. The prefix `/reliance-arrangements`

[bff-adviser-portal.md](../features/bff-adviser-portal.md) R20 and §8.3: the allow-list of the Adviser Portal BFF gains `/reliance-arrangements` (`GET`, `POST`, `PUT`; due-diligence-reliance R1). due-diligence-reliance R34 left the prefix to this cut. The Customer Portal BFF does not gain it.

Tests, written first, in `Bff/BffApiTests`: a signed-in session is proxied to `GET /reliance-arrangements`, and a `PUT` to one arrangement carries its JSON body.

---

## Acceptance (RL)

| ID | Behaviour |
| --- | --- |
| RL1 | The nav shows Reliance arrangements last in the group Compliance, to a TenantAdmin, an Adviser and a ComplianceOfficer, with no count. |
| RL2 | `/reliance-arrangements` lists the arrangements with the columns of its section and the sentence over it. It opens on "In force". The four filters are kept in the address and sent as written. "New arrangement" is shown only to a caller whose `compliancePermissions` is `true`. |
| RL3 | The page of an arrangement shows its fields, what it is in use for, and its end. A holder of the compliance permissions sees "Edit" and "End the arrangement" while it is in force; every other caller sees neither and sends no write. |
| RL4 | "End the arrangement" asks for a day and a note, shows its sentences, the one of the review only for an inward arrangement, and sends `{ endedOn, note, rowVersion }`. A 409 reads the arrangement again and sends nothing again. |
| RL5 | The form of an arrangement has the fields of its section. "Overseas equivalent" is offered only for an inward one, and New Zealand is then not offered as its country. The note is marked required for an inward one. The edit form shows the direction and the basis as text and sends the five fields with the `rowVersion`. A 400 is at its field. |
| RL6 | The form of a verification offers the method "Another firm verified". With it, the select of the inward arrangements in force is shown and required, Source is not shown, Source reference is, the link is not, and the date reads "Information received on". It sends `method` `Reliance` and `relianceArrangement`. |
| RL7 | With no inward arrangement in force the select is replaced by the sentence of the caller's case and "Save" is disabled. |
| RL8 | The statement of a verification by reliance names the party, the firm and what is ticked, with the sentence that the firm stays responsible. |
| RL9 | Under a verification by reliance the table shows the firm with its basis as a link, the end of the arrangement when it has one, and the state of the verification records with their days and names. The buttons are those of the state, and none for a withdrawn verification. |
| RL10 | "Record the request" asks for a day and sends `{ requestedOn }`. The form of a receipt lists the documents of the party that the verification does not rest on, marks the note required while none is ticked, and sends `{ receivedOn, documents, note }`. Opened for a verification that takes no receipt, it shows the sentence and no form. |
| RL11 | A party whose `reliedOn` is `true` has the words beside it, with "Verification records awaited" by its flag, in no tone of attention. The decision card has one line for each such party and disables nothing. |
| RL12 | "Make a file for another firm" is shown to a holder of the compliance permissions in the section of the file. For a record that is not approved, or a firm with no outward arrangement in force, the sentence of the case is in its place. The dialog sends `{ arrangement, copies, requestedOn, reason }`, and the answer is saved as `reliance-file-{customerId}-{yyyyMMdd}` with `.pdf` or `.zip`, as DF8 has it. |
| RL13 | A reason of the kind `RelianceEnded` has the links "Arrangement" and "Evidence". |
| RL14 | No page says that a party "is verified by" another firm without "a person of your firm recorded", and none says that the other firm is approved, checked or supervised. No page shows a number of days or a deadline for verification records. |
| RL15 | DB1 to DB5 of [adviser-portal-due-diligence.md](adviser-portal-due-diligence.md) hold for the note of a receipt and the bytes of a reliance file. The filters of the list of arrangements hold a part of a firm name, which is no value of a Customer's record. |
| RL16 | The server part: the prefix `/reliance-arrangements` (S1), by its tests. |

---

## Tests

The portal tests of `src/AdviserPortal` will be the executable form of the rows. Suggested places:

| Rows | Where |
| --- | --- |
| RL1 | `layouts/ShellLayout.test.tsx`, "nav groups" |
| RL2–RL5 | `features/reliance/RelianceArrangements.test.tsx`, as a holder of the compliance permissions and as an Adviser, with the item of due-diligence-reliance §8.1 |
| RL6–RL8 | `features/dueDiligence/VerificationForm.test.tsx` |
| RL9, RL10 | `features/dueDiligence/RelianceRecords.test.tsx`, with a verification in each state of its records and one whose arrangement has ended |
| RL11 | `features/dueDiligence/DueDiligenceTab.test.tsx` and `DecisionCard.test.tsx` |
| RL12 | `features/dueDiligence/DueDiligenceFile.test.tsx` |
| RL13 | `features/review/ReviewPage.test.tsx` |
| RL14 | A test that reads the sources of `features/reliance` and `features/dueDiligence` for the words |
| RL15 | `DueDiligenceBrowser.test.tsx` |
| RL16 | Functional tests: "Server part" |

Do not re-prove here what the server decides: which arrangement a verification or a file may name, what a verification by reliance covers, when records may be requested or received, what a reliance file prints and leaves out.

The pages are looked at in a browser before the cut lands, at a wide and a narrow window, in both themes, with the calls answered from fixtures: no seed holds an arrangement (due-diligence-reliance §9.1). The list with an arrangement of each direction and an ended one; the form for each direction; the form of a verification by reliance; a verification in each state of its records; the form of a receipt; the decision card of a record that rests on another firm; the dialog of a reliance file.

### Suggested cuts

Each a failing-tests commit and then its code. Each depends only on those before it.

| Cut | What | Rows |
| --- | --- | --- |
| 1 | The server part | RL16 |
| 2 | The words; the list and the page of an arrangement, read only; the item of the nav | RL1–RL3 |
| 3 | The form of an arrangement, and "End the arrangement" | RL4, RL5 |
| 4 | The fifth method on the form of a verification | RL6–RL8 |
| 5 | What is under a verification by reliance; "Record the request"; the form of a receipt | RL9, RL10 |
| 6 | The marks beside a party and on the decision card; the links of a review reason | RL11, RL13 |
| 7 | "Make a file for another firm" | RL12 |
| 8 | The words, what stays in the browser | RL14, RL15 |

---

## Messages

| Situation | Message |
| --- | --- |
| Over the list | An arrangement is your firm's record of its arrangement with one other firm. It is not the written agreement, which your firm keeps. The platform checks nothing about the other firm. |
| In use, on the page | It names no customer. The Due Diligence Register marks the records that rest on another firm. |
| The dialog of an end | An end is not undone. No new verification names this arrangement and no file is made for it. What was recorded before stays as it is. An approved record that rests on it, and whose verification records never came, becomes due for review at the next check. |
| Under the form of an arrangement | The platform keeps what you state here and checks none of it: not that the other firm is supervised, not that it consents, not that it can give its records. The firm that relies stays responsible for its own due diligence. |
| The edit form | A verification and a file that named this arrangement before keep the firm name they were written with. |
| The method | Another firm did the due diligence, and your firm relies on it. Choose the arrangement. No document is needed: the other firm holds the evidence. |
| The statement of a verification | You are stating that your firm received the identity information of Jordan Lee from Kauri Wealth Limited and relies on that firm for the verification of: the name Jordan Mere Lee; the date of birth 1984-03-17. Your firm stays responsible. A second person of your firm still decides on this record and rates the customer. |
| No inward arrangement | Your firm has no arrangement in force under which it relies on another firm. |
| Under the records | Your firm may ask the other firm for the copies it used to verify. The platform counts no days and sends no reminder. Nothing waits for the copies. |
| Over the documents of a receipt | Record each document that came and add its copy first, on the page of the party. Then tick it here. |
| Under them | The verification rests on these documents from then on. They and their copies can no longer be removed. |
| The decision card | Jordan Lee: a person of your firm recorded that another firm verified this party. Your firm decides and rates this customer itself. Its verification records were requested and have not come. |
| What a reliance file holds | The file holds what your firm held to identify this customer when it approved the record: the particulars of each party, the level, and each verification with its documents. It holds no rating, hit, alert or note, nothing about the customer's accounts, and no name of a person of your firm. |
| Before it is made | The platform sends the file to nobody. Whether the customer was told that their information goes to the other firm is for your firm to settle before you make it. |
| Not approved | A file for another firm is made for a customer whose due diligence record is approved. |
| No outward arrangement | Your firm has no arrangement in force under which another firm relies on it. |

---

## Points confirmed

Each point states the recommendation, which the sections above are written by, and the alternative. All ten were confirmed as recommended on 2026-12-18.

1. **The arrangements are a nav item of the group Compliance, read by everyone who prepares records.** Recommended: an arrangement belongs to the firm and names no Customer, an Adviser reads the list to know which firm to name, and a holder of the compliance permissions writes it. It is the last item, with no count. Alternative: a tab of a page "Firm setup", where the settings of the firm that a TenantAdmin writes are; but a TenantAdmin of a Tenant that reserves compliance does not write it.
2. **The method reads "Another firm verified", not "Reliance".** Recommended: the person who records it says what happened, and "reliance" is the word of the law for it. The page says who stated it. Alternative: "By reliance", the name of the API.
3. **The date of a verification by reliance is labelled "Information received on".** Recommended: R14 says that `verifiedOn` is the day the identity information came, and the platform keeps no day on which the other firm verified. A label "Verified on" would be typed with the other firm's day. Alternative: the label of every method, with a sentence under it.
4. **The verification records are drawn under their verification, with a dialog for the request and a page for the receipt.** Recommended: the request is one date; the receipt has a list of documents to tick and a rule about what can no longer be removed (PS8). Both are where the verification is read. Alternative: a page "Verification records" under the tab, which lists the verifications by reliance of every party.
5. **The two marks have no tone of attention, and the decision card disables nothing.** Recommended: nothing waits for a copy and a record is approved without one (R20); what the platform adds is that nobody decides without seeing it (R16). Alternative: `attention` on "Verification records awaited", which reads as something that holds the record.
6. **With no arrangement to choose, the method is shown and cannot be saved.** Recommended: a person who looks for the method finds it and learns what is missing and who records it. Alternative: the method left out of the form until the firm has an inward arrangement.
7. **"Make a file for another firm" is a second button of the section of the file.** Recommended: due-diligence-reliance §9 asks for it there, the two files are made by the same people, and the list of files made shows both. Alternative: a button on the page of an outward arrangement, which names no Customer and so would need a choice of one.
8. **The dialog of a reliance file says that telling the Customer is the firm's to settle.** Recommended: R29 names principles 3 and 11 of the Privacy Act as the firm's question before a file is made, and this is the one place a person reads before personal information leaves the firm. It asks for no tick: the platform records no such statement. Alternative: no sentence.
9. **The list opens on the arrangements in force.** Recommended: those are the ones a person chooses from; the ended ones are one select away. Alternative: all.
10. **No glossary term.** Recommended: reliance arrangement, verification by reliance, verification records and reliance file are terms since KY14.

### Found while writing

- **The staff read says that a party rests on another firm, and not on which.** The firm is on the verification, in the evidence read, which the tab reads as well.
- **A select of arrangements lists up to 100.** A Tenant holds at most 500, in force or ended (R8); a firm with more than 100 inward arrangements in force would need a search in the select.
- **An arrangement may end while a form that names it is open.** The server refuses at the field, and the form reads the list again.
- **The basis of a verification is the basis of the arrangement now**, and the firm name is the one the verification kept (R32). Both are fixed or kept, so they do not drift; the end is of now.
- **A document that came with verification records is in evidence** from the receipt on, so its page shows "A verification rests on this document" and no "Remove", by the rule of today.
- **An Adviser reads every arrangement of the firm, with its note** (R11). The note of an inward arrangement says what the firm did to satisfy itself; it is about a firm, not about a Customer.

---

### Found while building

- **The party of the statement of a verification by reliance, and of the line of the decision card, is named by its legal name**, as the line of an open link is: "Jordan Mere Lee". The table "Messages" writes "Jordan Lee".
- **The words test of the due diligence pages (DD28) allows "another firm verified"**, the method a person records (point 2).
- **Two NG9 tests of the shell count the items of the nav.** They say 29 for a TenantAdmin and 15 for an Adviser now.
- **Under the select of a basis the form says whose capacity the basis is**, words this file did not give: "The basis is that of the other firm, which does the due diligence." for an inward arrangement, and "The basis is that of your firm, which does the due diligence." for an outward one. The select has the width `long`, after the look in the browser, so that "Member of the same business group" is not cut.
- **The edit form of an ended arrangement opens the page of the arrangement**; the server refuses the change anyway (`errors.Status`). The heading of the edit form is "Edit the arrangement", with the firm name under it.
- **A 409 of "End the arrangement" shows the conflict notice**, reads the arrangement again and disables the button of the dialog, so nothing is sent again. An end reads the review and the review reasons again.
- **The form of a receipt says each case with no form**: "This verification does not rest on another firm.", "This verification was withdrawn." and "The verification records of this verification were received."; a verification the evidence does not hold shows "Not found". The link of the sentence over the documents reads "Back to the documents". The documents it offers are the party's documents that the verification does not rest on yet; the evidence read holds no removed document.
- **The dialog "Record the request" says under its title** "The day your firm asked the other firm for its verification records."
- **The lines under a verification by reliance are a row under the verification** in the verifications table, as the lines of a link are; the submission page draws them with no button.
- **The marks beside a party are two badges of the tone `neutral`.** On the tab they are under Particulars, with the line of an open link.
- **The section of the file reads the outward arrangements in force only for an approved record.** The sentence of the case stands over the files made. The select of a reliance file names the firm only. The choice of copies, and "This site holds no copies of documents." when the upload is off, are shared by both dialogs.
- **The verification form reads the inward arrangements only once the method is chosen.**
- **The guard tests of RL14 and RL15 held from the start**, and are one commit of tests.
- **In the browser**, at 1400 and 420 px in both themes with the calls answered from fixtures and not by the backend: only the width of the select of a basis changed. The verifications table scrolls sideways at 420 px, as it did.

---

## Where the code and its tests are

The paths are under `src/AdviserPortal/src/`. The fixtures are `test/reliance.ts`, with the bodies of due-diligence-reliance §8.1, and `arrangements` in the world of `test/dueDiligence.tsx`, answered by direction and status. The server part (S1) is `src/BffAdviserPortal/ApiProxy.cs`, tested in `tests/Application.FunctionalTests/Bff/BffApiTests.cs` and `BffCustomer/CustomerBffTests.cs`.

| Part | Code | Tests |
| --- | --- | --- |
| The reads and the writes of an arrangement, the words | `features/reliance/relianceApi.ts`, `relianceLabels.ts` | — |
| The nav and the routes (RL1) | `layouts/navGroups.ts`; `app/router.tsx` | `layouts/ShellLayout.test.tsx`, `app/router.test.tsx`, `app/complianceOfficer.test.tsx` |
| The list, the page, the form and the end (RL2 to RL5) | `features/reliance/RelianceArrangementsPage.tsx`, `RelianceArrangementPage.tsx`, `RelianceArrangementForm.tsx` | `features/reliance/RelianceArrangements.test.tsx` |
| The fifth method (RL6 to RL8) | `features/dueDiligence/VerificationForm.tsx`, `dueDiligenceApi.ts`, `dueDiligenceLabels.ts` | `features/dueDiligence/VerificationForm.test.tsx` |
| Under a verification, the request, the receipt (RL9, RL10) | `features/dueDiligence/RelianceLines.tsx`, `RelianceReceiptForm.tsx`, `dueDiligenceParts.tsx`, `PartyEvidence.tsx`; `features/customers/customerPageRoutes.tsx` | `features/dueDiligence/RelianceRecords.test.tsx` |
| The marks and the decision card (RL11) | `features/dueDiligence/RelianceLines.tsx`, `DueDiligenceTab.tsx`, `PartyPage.tsx`, `DecisionCard.tsx` | `features/dueDiligence/RelianceMarks.test.tsx` |
| The reliance file (RL12) | `features/dueDiligence/DueDiligenceFileSection.tsx`, `documentFiles.ts` | `features/dueDiligence/DueDiligenceFile.test.tsx` |
| A review reason of an ended arrangement (RL13) | `features/review/RelianceEndedLinks.tsx`, `ReviewPage.tsx`, `ReviewReasonsPage.tsx` | `features/review/ReviewPage.test.tsx`, `ReviewReasonsPage.test.tsx` |
| The words, what stays in the browser (RL14, RL15) | — | `features/reliance/relianceWords.test.ts`, `features/dueDiligence/DueDiligenceBrowser.test.tsx`, `DueDiligenceFile.test.tsx` |

---

## Still open

- A search in the select of arrangements.
- A list of the records that rest on one arrangement, on a page.
- Something that reminds a person of verification records that were requested.
- The verification records of every party on one page.

---

## Changes to other docs

Made on 2026-12-18, when this file was accepted. The rows of the landing are made with the code.

| Doc | Change |
| --- | --- |
| [adviser-portal-nav-groups.md](adviser-portal-nav-groups.md) | "Groups": the item Reliance arrangements; the numbers of items of each role. History row |
| [adviser-portal-due-diligence.md](adviser-portal-due-diligence.md) | DD6, DD11, DD20: a clause each that points here; DD11 no longer prints "Reliance" by its name. "Still open": the pages of reliance leave it. History row |
| [adviser-portal-due-diligence-file.md](adviser-portal-due-diligence-file.md) | "The due diligence file": the second button. "Out": the reliance file leaves it |
| [adviser-portal-due-diligence-review.md](adviser-portal-due-diligence-review.md) | "Open reasons": the links of a `RelianceEnded` reason. "Out": it leaves |
| [adviser-portal-page-structure.md](adviser-portal-page-structure.md) | Routes: the five routes. History row |
| [adviser-portal.md](adviser-portal.md) | Routes: `/reliance-arrangements` |
| [README.md](README.md) | The row of this file |
| [features/bff-adviser-portal.md](../features/bff-adviser-portal.md) | §8.3: the prefix `/reliance-arrangements` (S1). History row |
| [features/due-diligence-reliance.md](../features/due-diligence-reliance.md) | R34 and §9: the pages are this file, and the prefix is added. History row |
| [features/compliance-role.md](../features/compliance-role.md) | R23: the five routes for the role. History row |
| [kyc-roadmap.md](../roadmaps/kyc-roadmap.md) | §9.1, the row of KY14, and §9.2: accepted. With the code: §3, a page records an arrangement and a verification by reliance |
| [docs/README.md](../README.md), [function-plan.md](../function-plan.md) | "Current work" names this file as open |

---

## History

What changed in this file after it was written. The text of each change is in git.

| Date | Change |
| --- | --- |
| 2026-12-18 | Accepted. The ten points confirmed as recommended; "Changes to other docs" made. Not landed |
| 2026-12-18 | Landed as written, in eight cuts. "Found while building" and "Where the code and its tests are" added. The pages were looked at in a browser at 1400 and 420 px in both themes, with the calls answered from fixtures and not by the backend |
