---
title: Adviser Portal — Identity check pages
status: accepted
language: en
created: 2026-12-17
updated: 2026-12-18
related:
  - README.md
  - frontend-conventions.md
  - adviser-portal-due-diligence.md
  - adviser-portal-due-diligence-enhanced.md
  - adviser-portal-due-diligence-screening.md
  - adviser-portal-due-diligence-entities.md
  - adviser-portal-dashboard.md
  - ../roadmaps/kyc-roadmap.md
  - ../features/due-diligence-identity-checks.md
  - ../features/due-diligence-evidence.md
  - ../features/due-diligence-decision.md
  - ../features/deposit-matching.md
  - ../features/compliance-role.md
  - ../glossary.md
---

# Adviser Portal — Identity check pages

Portal cut for the identity checks of a person of a due diligence record, and for the link of an electronic verification. It is the fifth of the nine portal specs of [kyc-roadmap.md](../roadmaps/kyc-roadmap.md) §9.2, and it draws roadmap item **KY9**. It consumes [features/due-diligence-identity-checks.md](../features/due-diligence-identity-checks.md), accepted and landed (2026-12-16). Backend contracts live in that Feature Spec. This file owns the page scope, the field bindings, the words and the acceptance rows `IC` in the Adviser Portal. It needs [adviser-portal-due-diligence-entities.md](adviser-portal-due-diligence-entities.md) landed: a check is of a party, and a related party has its page there.

Since KY9 a person of the firm can ask the Tenant's identity check provider about a person, and a verification can rest on the answer and say what binds the person to the identity. No page asks for a check, shows one or completes a link. The tab shows a verification that rests on a check as an electronic verification with no source.

**No server change.** No route, prefix, table, permission or problem code.

**Status is `accepted`** (2026-12-18), and it landed on 2026-12-18. The ten points of "Points confirmed" were confirmed as recommended on 2026-12-18, and the changes of "Changes to other docs" were made when it was accepted. No mockup was drawn for it: the pages are looked at in a browser before the cut lands ("Tests").

No page of this cut gives a result a tick, a colour or a verdict, says that an identity "was verified by" a provider, or says that a link "was matched" (due-diligence-identity-checks R25, R31; roadmap P1, P9). A result says what a source answered. A verification and a link are what a person of the firm stated.

Backend prerequisites (landed):

- `POST …/parties/{partyId}/identity-checks` and `POST …/identity-checks/{checkId}/cancel` (due-diligence-identity-checks R10 to R14).
- `identityChecks` and `link` on the write of a verification (R23, R24, R27), and `POST …/verifications/{verificationId}/link/complete` (R28, R29).
- `identityCheckProvider`, and `identityChecks` and `linkOpen` on each party, on the evidence read; `identityChecks` and `link` on each verification (R32).
- `linkOpen` on each party of the staff read (R33).
- `GET /transactions?customerId=&type=TransferIn`, whose items carry `bankReceipt` (deposit-matching R36).

Session stays the BFF cookie. All calls go through `/api`.

---

## Current slice

**In**

- In the evidence of each person: a table of the identity checks, with what was sent, to whom and where, and what each source said; "Ask for a check"; "Cancel".
- A form as a page to ask for a check: the choice of a document and the consent.
- On the form of a verification: the checks it rests on, the source of an electronic verification, and the link.
- In the verifications table: the checks and the link of each verification, and "Complete the link".
- A form as a page to complete a link, with the choice of a deposit for a link by first payment.
- An open link beside the party, on the status card and on the decision card.
- On the page of a document: a check that waits holds its removal.

**Out**

- The identity check setting of a Tenant, and `GET /identity-check-connections`. The Back Office's: [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) (accepted and landed 2026-12-18).
- A check that the person takes part in: a sign-in at an identity service, a comparison of a face. The port carries a comparison of data only (R8). Candidate KY12.
- A page that reads again by itself while a check waits, as for a screening.
- A count or a list of open links across the firm. No read lists them.
- A help text on which sources are enough. The form says what a result is.
- The Customer Portal. A Customer reads nothing new (R34).

---

## Routes

Routes in **bold** are new.

| Path | Who | Notes |
| --- | --- | --- |
| **`/customers/:id/due-diligence/identity-checks/new`** | as `/customers/:id/due-diligence` | Ask for a check. `?party=<partyId>`; with none, the Customer party |
| **`/customers/:id/due-diligence/verifications/:verificationId/link`** | the same | Complete a link |
| `/customers/:id/due-diligence`, `…/parties/:partyId` | as today | The checks in the evidence; the open link |
| `/customers/:id/due-diligence/verifications/new` | as today | The checks, the source and the link |
| `/customers/:id/due-diligence/documents/:documentId` | as today | The sentence of a check that waits |
| `/customers/:id/due-diligence/submissions/:number` | as today | The checks and the link of each verification it rests on |

- The two new routes show the header of the Customer and the tabs with Due diligence current (PS34). Each returns to the page it was opened from: the tab, or the page of the party.
- Everyone who records evidence asks, cancels, reads and completes: a TenantAdmin, the Adviser of the Customer and a ComplianceOfficer (R2). No gate of this cut asks `compliancePermissions`.
- A ComplianceOfficer opens the two routes; they join the routes of compliance-role R23.

---

## Calls

`C` stands for `/users/customers/{customerId}`.

| Call | When | Notes |
| --- | --- | --- |
| `GET C/due-diligence/evidence` | As today | `identityCheckProvider`; the checks and `linkOpen` of each party; `identityChecks` and `link` of each verification |
| `GET C/due-diligence` | As today | `linkOpen` on each party; the `rowVersion` of the record |
| `POST C/due-diligence/parties/{partyId}/identity-checks` | Save on the form of a check | `{ document, consent, rowVersion }` |
| `POST C/due-diligence/identity-checks/{checkId}/cancel` | "Cancel" | `{}` |
| `POST C/due-diligence/parties/{partyId}/verifications` | Save on the form of a verification | Also `identityChecks` and `link` |
| `POST C/due-diligence/verifications/{verificationId}/link/complete` | Save on the form of a link | `{ completedOn, note, receipt }` |
| `GET /transactions?customerId=&type=TransferIn&page=&pageSize=20` | The form of a link by first payment | The deposits of the Customer; the form keeps those with a `bankReceipt` |

---

## Words

| Value | Word |
| --- | --- |
| A check `Pending` | Waiting for an answer |
| A check `Answered` | Answered |
| A check `Cancelled` | Cancelled |
| A result `Matched` | Matched |
| A result `NotMatched` | Not matched |
| A result `NotChecked` | Not checked |
| `link.mechanism` `Biometric` | A comparison of the face with the document |
| `link.mechanism` `FirstPayment` | A first payment from a bank account in the person's name |
| `link.mechanism` `InPersonVisit` | A visit in person with the original document |
| `link.mechanism` `Other` | Something else |
| A link with `open` `true` | Open, in the tone `attention` |
| A link with `open` `false` | Complete |

- The three words of a result are plain text in one weight. They have no colour, no icon and no badge, and "Not matched" is not drawn as an error (R25).
- The status of a check is text, not a badge: a check waits for a provider, not for a person.
- "Open" is the one tone of this cut: an open link waits for a person of the firm. Beside it, wherever it is shown: "An open link stops nothing." (R30).
- A failure of a send reads as the failures of a screening do ([adviser-portal-due-diligence-screening.md](adviser-portal-due-diligence-screening.md), "Words and tones").

---

## Identity checks, in the evidence of a person

A third table of the evidence of a party of the kind `Person`, after Verifications: on the tab for the Customer party, and on the page of a related party. An entity has none (R9). Oldest first, as the read gives them.

| Column | From | Notes |
| --- | --- | --- |
| Asked | `requestedAt`, `requestedBy` | The instant and the name |
| Checked | `checked`, `document` | "<name>, born <date of birth>"; under it the type and the country of the document, "no document", or "<type> (removed)" when `removed` is `true` |
| Sent to | `connection`, `countryName` | "<connection>, which holds it in <country>" |
| Status | `status`, `answeredAt`, `reference`, `cancelled` | "Waiting for an answer"; "Answered <instant>, reference <reference>"; "Cancelled by <name> on <instant>" |
| | | "Cancel", for a check that waits |

Under the row of a check:

- **The results**, for an answered check: one line for each source, "<source>: name <word>, date of birth <word>, document <word>", and the `detail` when there is one. With no result: "No source had anything to say."
- **A check that waits and failed**: "Tried <n> times, last on <instant>: <failure>. The platform tries again by itself."
- **A cancelled check with attempts**: "It was tried <n> times before it was cancelled. The provider may hold the details." (R14).
- `matchesParticulars` `false`: "For a name or a date of birth that was changed since. A verification cannot rest on it." (R15, R23).
- `inEvidence` `true`: "A verification rests on this check."
- **The consent**: "Consent: <how>, given on <givenOn>."

Over the table:

- "Ask for a check", which opens the form for this party.
- A sentence, always: "A result says whether a source holds what it was sent. It is not a verification: a person of your firm reads the results and records what they verified." (R25).
- In the place of the button, the first that applies: `identityCheckProvider` is `null`: "Your firm has no identity check provider. Record a check you made elsewhere as a verification by electronic check, with its source."; the party has no family name or no date of birth: "Add the name and the date of birth to the record first."; the party holds 20 checks that are not cancelled: "A party holds at most 20 identity checks."
- With no check: "No identity check."

**"Cancel"** asks for confirmation: "The check is sent no more. If it was already tried, the provider may hold the details." It sends `{}` and reads the evidence again. A 400 `errors.Status` means it was answered in between: the page shows the server's sentence and reads the evidence again.

A former party shows its checks and no button.

---

## The form of a check

`/customers/:id/due-diligence/identity-checks/new`. It reads the record and the evidence.

| Field | Control | Sent as |
| --- | --- | --- |
| Document | Radio buttons: "No document", then each document of the party that is of the group `Identity` and holds a number, as its type, its country and its masked number | `document`, `null` or the id |
| Consent given on | A date input, empty when the form opens | `consent.givenOn` |
| How the person agreed | An input of the width `long`, at most 500 characters. "Signed application form, section 4." | `consent.how` |

- **What is sent**, over the fields, with the values of the record read: "To <connection>, which holds what it is sent in <countryName>: the name <legal name> and the date of birth <date>." With a document chosen: "and the type, the country, the number and the expiry date of the <type>". Then: "No address, no copy of a document and nothing else is sent." (R18).
- **The statement**, over the buttons: "You are stating that <name> agreed on <day> that their details are compared with electronic sources." Under it: "The platform records your statement. It holds no form and asks the customer nothing." (R12).
- The date of the consent is not opened on today's date: the person types the day the party agreed.
- The body carries `rowVersion` of the record read. A 409 shows the sentence of a stale record of the form of a verification, reads the record again, keeps what was typed and sends nothing by itself.
- A 400 is shown at its field (`errors.Document`, `errors.Consent`); `errors.Party` and `errors.IdentityCheck` as a sentence over the form.
- "Ask for the check" returns to the page it was opened from, where the check reads "Waiting for an answer". Under the table then: "The answer comes within a few minutes. Open this page again to see it."
- Opened for an entity, for a former party or with no provider, the form is not shown, and the sentence of its case is, with a link back.

---

## The form of a verification

`/customers/:id/due-diligence/verifications/new`. Three changes.

**Identity checks.** A list of checkboxes "Identity checks this rests on", shown for every method while "Name" or "Date of birth" is ticked and the party has a check that is `Answered` and whose `matchesParticulars` is `true`.

- Each entry: when it was asked, its document, and its results in one line each, as the table shows them.
- At most 5. Sent as `identityChecks`, the ids; left out when none is ticked.
- Under the list: "The platform reads no result. Tick the checks you read, and say in your statement what you verified." (R25).

**The source of an electronic check.** For "Electronic check": "Source" is marked required only while no identity check is ticked. With a check ticked, "Source" and "Source reference" are optional, with: "The results name their sources. Add a source only for a check made outside the platform." (R24). The sentence of the method becomes: "An electronic source or an identity service answered. Tick the identity checks, or name the source of a check made outside the platform."

**The link.** A section "What binds the person to the identity", shown for "Electronic check" only.

| Field | Control | Sent as |
| --- | --- | --- |
| How | Radio buttons: "Not stated"; then the four mechanisms, each with its sentence | `link` `null` for the first; `link.mechanism` otherwise |
| Note | A text area, at most 1,000 characters. Marked required for "Something else" | `link.note` |
| Done on | A date input, empty when the form opens. Not shown for a first payment | `link.completedOn`, `null` when empty |

| Mechanism | Sentence |
| --- | --- |
| A comparison of the face with the document | The person's face was compared with the photograph of their document, with a test that a live person was present, by a provider or a tool outside this platform. |
| A first payment from a bank account in the person's name | The first deposit into the customer's account will come from a bank account in the person's name. You complete this link later, by naming the deposit. |
| A visit in person with the original document | The person visits your firm and shows the original document. |
| Something else | Anything else your firm's programme names. Say what in the note. |

- Under "Done on": "Leave it empty when it has not happened yet. The link is then open, and you complete it later. An open link stops nothing: the record can be submitted and approved with it." (R28, R30).
- Under the section: "A link is your firm's statement. The platform compares no face and matches no payer." (R31).
- A 400 is shown at its field (`errors.IdentityChecks`, `errors.Source`, `errors.Link`).

---

## The verifications table

Under the row of a verification, wherever the table is drawn (the tab, the page of a party, "It rests on" of a submission):

- "Rests on <n> identity checks", when `identityChecks` is not empty, with the day each was asked.
- **The link**, when `link` is not `null`: the mechanism, then "Open" with the button "Complete the link", or "Complete: done on <on>, recorded by <name> on <instant>". The note of the link and the note of its completion are under it.
- **The receipt of a first payment**, when `completed.receipt` is not `null`: "Deposit of <valueDate> from <payerName>, account <payerAccount>", with a link to the Transaction for a caller who may open it. Under it: "As the bank gave it on the day the link was completed."
- A method with no link shows nothing. "Complete the link" is not shown for a withdrawn verification.

---

## The form of a link

`/customers/:id/due-diligence/verifications/:verificationId/link`. It reads the evidence and finds the verification among the parties. A verification that is withdrawn, has no link or has a complete one shows "This verification has no open link." and no form.

| Field | Control | Sent as |
| --- | --- | --- |
| Done on | A date input, required. Empty when the form opens | `completedOn` |
| Deposit | For a first payment only: the list below | `receipt`, the id of the Transaction, or `null` |
| Note | A text area, at most 1,000 characters. Marked required for a first payment with no deposit chosen | `note` |

**The deposits.** The form reads `GET /transactions?customerId=&type=TransferIn`, newest first, with the pager, and lists the items that have a `bankReceipt` and are neither a Reversal nor reversed: the value date, the amount and the currency, the account, the payer name and the masked payer account. One can be chosen with a radio button, or "No deposit: I say how I know in the note".

- Choosing a deposit fills "Done on" with its value date, which the person may change.
- Over the list, the name on the record beside the question the person answers: "The record names <legal name>. Is this payer account in that person's name?" The form marks no row and compares nothing (R29, R31).
- Under the list: "The platform shows the last four characters of the payer account and the name the paying bank sent. It cannot tell at which bank the account is. The platform keeps a copy of these as they are today."
- With no such deposit: "No deposit from a bank statement line yet." and the note.
- The statement over the buttons names the mechanism: "You are stating that this link was made on <day>." Under it: "A completion cannot be changed. If it is wrong, withdraw the verification and record another." (R28).
- A 400 is shown at its field (`errors.Link`, `errors.Receipt`, `errors.Note`).
- "Save" returns to the page it was opened from and reads the evidence and the record again.

---

## An open link, where a person decides

- **Beside a party**, in Particulars on the tab and in the table of related parties, for a party whose `linkOpen` is `true`: "A link of an electronic verification is open." in the tone `attention`.
- **The status card** gains one line while any party has `linkOpen` `true`: "<n> open link of an electronic verification. An open link stops nothing."
- **The decision card**, over its fields, for each party with `linkOpen` `true`: "<name>: a link of an electronic verification is open. The person is not yet bound to the identity that was verified. An approval is not held by it." The card disables nothing (R30).
- The lines are drawn from the staff read. The mechanism is in the verifications table.

---

## The page of a document

When a check of the document's party that names this document is `Pending`, "Remove document" is not shown, and in its place: "An identity check of this document waits for its answer. Cancel the check first." (R26). A 409 `document_in_evidence` that still comes reads the evidence again.

---

## Acceptance (IC)

| ID | Behaviour |
| --- | --- |
| IC1 | The evidence of a party of the kind `Person`, on the tab and on the page of a related party, has the table "Identity checks" with the columns of its section, oldest first. An entity has no such table. |
| IC2 | An answered check lists one line for each result with the three words, and the detail; with no result, the sentence. The three words have no colour, icon or badge. |
| IC3 | A check that waits shows its failure with the attempts; a cancelled one with attempts shows its sentence; one whose `matchesParticulars` is `false`, one whose `inEvidence` is `true` and the consent read as written. |
| IC4 | "Ask for a check" is shown with a provider, a name and a date of birth on the record, and fewer than 20 checks; otherwise the sentence of the first case that applies is in its place. A former party has no button. |
| IC5 | "Cancel" is shown for a check that waits, asks for confirmation, sends `{}` and reads the evidence again. |
| IC6 | The form of a check lists "No document" and the identity documents of the party that hold a number, each with its masked number. It says what is sent, to which connection and in which country, with the values of the record read. It sends `{ document, consent, rowVersion }`. The date of the consent is empty when the form opens. |
| IC7 | A 400 of the form is at its field or over the form as written; a 409 reads the record again, keeps what was typed and sends nothing by itself. Opened for an entity, a former party or a firm with no provider, it shows the sentence and no form. |
| IC8 | The form of a verification lists the answered checks of the party that are of the particulars, while Name or Date of birth is ticked, for every method, and sends the ticked ones as `identityChecks`. A check that is not of the particulars is not listed. |
| IC9 | For "Electronic check", Source is marked required only while no check is ticked. |
| IC10 | The section of the link is shown for "Electronic check" only, with "Not stated" and the four mechanisms and their sentences. It sends `link` `null`, or `{ mechanism, note, completedOn }` with `completedOn` `null` when the date is empty. For a first payment the date is not shown. The note is marked required for "Something else". |
| IC11 | Under a verification the table shows the checks it rests on and its link: "Open" with "Complete the link", or "Complete" with the day, who recorded it and when, and the notes. A completed first payment shows the value date, the payer name and the masked payer account. |
| IC12 | The form of a link asks for the day, and for a first payment lists the deposits of the Customer that have a `bankReceipt` and are not reversed, with "No deposit". It sends `{ completedOn, note, receipt }`. The note is marked required for a first payment with no deposit. A verification with no open link shows the sentence and no form. |
| IC13 | The form of a link marks no deposit and compares no name. It shows the name on the record and the question beside the list. |
| IC14 | A party whose `linkOpen` is `true` has the line beside it, the status card has its line, and the decision card has one line for each such party. "Approve" is not disabled by an open link. |
| IC15 | The page of a document that a waiting check names shows the sentence and no "Remove document". |
| IC16 | The page of a submission shows, under each verification it rests on, its checks and its link. |
| IC17 | No page says that a provider or the platform "verified" a person, gives a result a verdict, or says that a payer "matches". The sentence that an open link stops nothing is beside every "Open". |
| IC18 | DB1 to DB5 of [adviser-portal-due-diligence.md](adviser-portal-due-diligence.md) hold for a consent, a result and a receipt. |

---

## Tests

The portal tests of `src/AdviserPortal` will be the executable form of the rows. Suggested places:

| Rows | Where |
| --- | --- |
| IC1–IC5 | `features/dueDiligence/IdentityChecks.test.tsx`, with the check item of due-diligence-identity-checks §8.1: a check that waits, one that failed, one answered with two results, one with none, one cancelled, one that is no longer of the particulars |
| IC6, IC7 | `features/dueDiligence/IdentityCheckForm.test.tsx` |
| IC8–IC10 | `features/dueDiligence/VerificationForm.test.tsx` |
| IC11, IC16 | `features/dueDiligence/DueDiligenceTab.test.tsx` and `SubmissionPage.test.tsx` |
| IC12, IC13 | `features/dueDiligence/LinkForm.test.tsx`, with a deposit from a bank statement line, a hand entry and a reversed deposit |
| IC14 | `features/dueDiligence/DueDiligenceTab.test.tsx` and `DecisionCard.test.tsx` |
| IC15 | `features/dueDiligence/IdentityDocumentPages.test.tsx` |
| IC17 | `dueDiligenceWords.test.ts`, and a test that the cells of a result carry no tone |
| IC18 | `DueDiligenceBrowser.test.tsx` |

Do not re-prove here what the server decides: which document a check may name, when a check is of the particulars, what a verification may rest on, which Transaction a receipt may be.

The pages are looked at in a browser before the cut lands, at a wide and a narrow window, in both themes, on the rich seed, which holds an answered check with two results that match, one whose date of birth did not match beside one that waits, a verification with a complete link `Biometric` and one with an open link `FirstPayment` (due-diligence-identity-checks §9.1): the table; the form of a check; the form of a verification with checks and each mechanism; the form of a link, with a deposit that the simulator's bank sent; the decision card with an open link.

### Suggested cuts

Each a failing-tests commit and then its code. Each depends only on those before it.

| Cut | What | Rows |
| --- | --- | --- |
| 1 | The words; the table of checks, read only | IC1–IC3 |
| 2 | The form of a check, "Cancel", and the sentence on the page of a document | IC4–IC7, IC15 |
| 3 | The checks and the source on the form of a verification | IC8, IC9 |
| 4 | The link on the form of a verification, and in the verifications table | IC10, IC11, IC16 |
| 5 | The form of a link | IC12, IC13 |
| 6 | The open link beside a party, on the status card and on the decision card | IC14 |
| 7 | The words, what stays in the browser | IC17, IC18 |

---

## Messages

| Situation | Message |
| --- | --- |
| Over the table of checks | A result says whether a source holds what it was sent. It is not a verification: a person of your firm reads the results and records what they verified. |
| No provider | Your firm has no identity check provider. Record a check you made elsewhere as a verification by electronic check, with its source. |
| No result | No source had anything to say. |
| Cancelled after an attempt | It was tried 2 times before it was cancelled. The provider may hold the details. |
| No longer of the particulars | For a name or a date of birth that was changed since. A verification cannot rest on it. |
| Confirm "Cancel" | The check is sent no more. If it was already tried, the provider may hold the details. |
| What is sent | To simulator, which holds what it is sent in New Zealand: the name Casey Ngata and the date of birth 1992-11-03, and the type, the country, the number and the expiry date of the Passport. No address, no copy of a document and nothing else is sent. |
| The statement of a check | You are stating that Casey Ngata agreed on 2026-12-16 that their details are compared with electronic sources. The platform records your statement. It holds no form and asks the customer nothing. |
| After asking | The answer comes within a few minutes. Open this page again to see it. |
| Under the checks, on the form of a verification | The platform reads no result. Tick the checks you read, and say in your statement what you verified. |
| The source, with a check ticked | The results name their sources. Add a source only for a check made outside the platform. |
| Under "Done on" | Leave it empty when it has not happened yet. The link is then open, and you complete it later. An open link stops nothing: the record can be submitted and approved with it. |
| Under the link | A link is your firm's statement. The platform compares no face and matches no payer. |
| Over the deposits | The record names Casey Ngata. Is this payer account in that person's name? |
| Under the deposits | The platform shows the last four characters of the payer account and the name the paying bank sent. It cannot tell at which bank the account is. The platform keeps a copy of these as they are today. |
| No deposit | No deposit from a bank statement line yet. |
| Under the statement of a link | A completion cannot be changed. If it is wrong, withdraw the verification and record another. |
| No open link | This verification has no open link. |
| An open link, on the decision card | Casey Ngata: a link of an electronic verification is open. The person is not yet bound to the identity that was verified. An approval is not held by it. |
| A check holds a document | An identity check of this document waits for its answer. Cancel the check first. |

---

## Points confirmed

Each point states the recommendation, which the sections above are written by, and the alternative. All ten were confirmed as recommended on 2026-12-18.

1. **The checks are a third table of the evidence of a person, not a page of their own.** Recommended: a check is evidence of identity (R9), and the person who records a verification reads the documents, the earlier verifications and the results together (PS8). The evidence read carries them, so the table costs no call. Alternative: a page "Identity checks" under the tab, as the screening has, which separates the results from the verification that rests on them.
2. **A result is plain text with no tone.** Recommended: the platform reads no result (R25), and a green "Matched" beside a party reads as the platform saying that the identity is verified. The person reads three words for each source. Alternative: a tone for "Not matched", so that it stands out among ten results.
3. **The forms of a check and of a link are pages.** Recommended: each writes, each has a choice from a list and a statement to read before saving, and the form of a link has a paged list of deposits (PS8). Alternative: dialogs, as "Withdraw" is.
4. **The form of a check says what is sent, to whom and in which country, before it is sent.** Recommended: a check sends a document number to an outside party, and principle 12 of the Privacy Act is why the connection has a country at all (R5, R18). The person who states the consent should read what the consent is for. Alternative: the two fields only.
5. **The date of a consent is not opened on today's date.** Recommended: a consent is given before the check is asked for, often on a form signed days earlier, and a date that is already filled in is a date nobody typed. Alternative: today's date, as "Verified on" has.
6. **The link is a section of the form of a verification, with "Not stated" as its first choice.** Recommended: the link is optional (R27), a firm may hold that one source gives both assurances, and the platform checks no pathway. A person who states none sees that they stated none. Alternative: no choice preselected, which reads as a required field.
7. **The deposits of a link by first payment are listed from the Transactions of the Customer, and the form marks none.** Recommended: the read exists, its items carry what the bank said, and the question "is this the person's account" is the person's (R29, R31). The form puts the name on the record beside the list. Alternative: a typed id of a Transaction, or a mark on the oldest deposit, which is the platform saying which payment was the first.
8. **An open link is said on the status card and on the decision card, and disables nothing.** Recommended: R30 asks that nobody decides without seeing it, and that nothing is held by it. The tone `attention` on "Open" is the one mark; the sentence that it stops nothing is beside it. Alternative: a line in the evidence only.
9. **No list of the open links of the firm.** Recommended: no read lists them, and a link by first payment is completed by the person who watches for the Customer's first deposit. An alert of the rule `PayerName` says `firstPaymentLinkOpen` when the first payer does not fit (account-monitoring R10). Alternative: a server read of the verifications with an open link, and a nav item.
10. **No glossary term.** Recommended: identity check, identity check provider, link and consent are terms since KY9.

### Found while writing

- **The evidence read is where the checks are.** The staff read has `linkOpen` only, so the decision card can say that a link is open and not by which mechanism without a second look at the table.
- **A check may be asked for while the record is submitted, and a link completed** (R10, R28). The line "The record is submitted" over the verifications does not hide either button.
- **The list of Transactions takes `type` and `customerId`, and no filter says "from a bank statement line".** The form keeps the items with a `bankReceipt`, so a page of 20 may show fewer rows than 20. The pager is of the server's list.
- **A ComplianceOfficer holds `transactions.read`** (compliance-role R9), so the form of a link lists the deposits for the role. The link from a receipt to its Transaction is shown to a role that may open the page of a Transaction, which the officer may after [adviser-portal-account-monitoring.md](adviser-portal-account-monitoring.md).
- **A verification of the method `Reliance` takes no link** (R27). The section is for the electronic check only, so nothing is to do when the method of reliance joins the form.
- **A removed document on a check reads with its type alone.** The cell says "(removed)".

---

### Found while building

- **"Ask for a check" carries `?party=` for a related party only**, as the other buttons of the evidence do; the form of the Customer party has none.
- **The form of a check returns with a state of the router**, which the table of checks reads to say "The answer comes within a few minutes. Open this page again to see it." Nothing of it is stored.
- **The statement of a check is shown once the day of the consent is typed**; the sentence under it is always shown.
- **The form of a check for an entity** reads "An identity check is of a person. An entity has none.", with the link back, in the place of the form.
- **The body of a verification leaves `link` out for a method other than an electronic check**, as it leaves `identityChecks` out with none ticked. For an electronic check, "Not stated" sends `link` `null`.
- **The note of a link is labelled "Note of the link"**, beside the note of the verification.
- **No choice of the list of deposits is preselected**, "No deposit" included, and the note is marked required while no deposit is chosen. An amount is printed with the decimal places of its currency.
- **"Complete the link" is on the tab and on the page of a party.** The page of a submission has no action (DD21), so it shows an open link with no button.
- **The receipt of a first payment is a link for a role that opens the page of a Transaction**, a TenantAdmin and an Adviser; for a ComplianceOfficer it is text until [adviser-portal-compliance-officer-accounts.md](adviser-portal-compliance-officer-accounts.md) lands.
- **The line of an open link beside the Customer party is inside the block Particulars**, for a person and for an entity.
- **The guard tests of IC17 and IC18 held from the start.**
- **In the browser**, at 1400 and 420 px in both themes with the calls answered from fixtures and not by the backend: the radio of a mechanism, of a deposit and of a document stood in the middle of a label of two lines. It is on the first line now. At a narrow window the tables of checks and of verifications scroll as the other tables do, and the lines under a row wrap at the width of the table.

---

## Where the code and its tests are

The paths are under `src/AdviserPortal/src/`. The fixtures are `test/dueDiligence.tsx`, with the check item of due-diligence-identity-checks §8.1.

| Part | Code | Tests |
| --- | --- | --- |
| The calls and the words | `features/dueDiligence/dueDiligenceApi.ts`, `dueDiligenceLabels.ts` | — |
| The table of checks, "Ask for a check" and "Cancel" (IC1 to IC5) | `features/dueDiligence/IdentityChecks.tsx`, `PartyEvidence.tsx` | `IdentityChecks.test.tsx` |
| The form of a check (IC6, IC7) | `features/dueDiligence/IdentityCheckForm.tsx`; `features/customers/customerPageRoutes.tsx` | `IdentityCheckForm.test.tsx`, `app/complianceOfficer.test.tsx` |
| The checks, the source and the link on the form of a verification (IC8 to IC10) | `features/dueDiligence/VerificationForm.tsx` | `VerificationForm.test.tsx`, `VerificationLink.test.tsx` |
| The lines under a verification (IC11, IC16) | `features/dueDiligence/VerificationLinkLines.tsx`, `dueDiligenceParts.tsx`, `SubmissionPage.tsx` | `VerificationLink.test.tsx` |
| The form of a link (IC12, IC13) | `features/dueDiligence/LinkForm.tsx` | `LinkForm.test.tsx` |
| An open link (IC14) | `features/dueDiligence/DueDiligenceTab.tsx`, `DecisionCard.tsx` | `VerificationLink.test.tsx` |
| The page of a document (IC15) | `features/dueDiligence/IdentityDocumentPage.tsx` | `IdentityDocumentPages.test.tsx` |
| The words, what stays in the browser (IC17, IC18) | — | `dueDiligenceWords.test.ts`, `DueDiligenceBrowser.test.tsx` |

---

## Still open

- A list of the open links of the firm.
- A check the person takes part in, and a consent the Customer gives in the Customer Portal (candidate KY12).
- A page that reads again while a check waits.
- The identity check setting of a Tenant in the Back Office: [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) (accepted and landed 2026-12-18).

---

## Changes to other docs

Made on 2026-12-18, when this file was accepted. The rows of the landing are made with the code.

| Doc | Change |
| --- | --- |
| [adviser-portal-due-diligence.md](adviser-portal-due-diligence.md) | DD6, DD11, DD12, DD19, DD20, DD21: a clause each that points here. "Still open": the pages of the identity checks leave it. History row |
| [adviser-portal-due-diligence-entities.md](adviser-portal-due-diligence-entities.md) | "The page of a party": the table of checks is on it |
| [adviser-portal-page-structure.md](adviser-portal-page-structure.md) | Routes: the two routes. History row |
| [README.md](README.md) | The row of this file |
| [features/due-diligence-identity-checks.md](../features/due-diligence-identity-checks.md) | §9: the pages are this file. History row |
| [features/compliance-role.md](../features/compliance-role.md) | R23: the two routes for the role. History row |
| [features/bff-adviser-portal.md](../features/bff-adviser-portal.md) | §8.3: the `/users` row names the pages that call the checks and the link; the `/transactions` row names the form of a link. History row |
| [kyc-roadmap.md](../roadmaps/kyc-roadmap.md) | §9 step 9 and §9.2: accepted. With the code: §3, a page asks for a check and completes a link |
| [docs/README.md](../README.md), [function-plan.md](../function-plan.md) | "Current work" names this file as open |

---

## History

What changed in this file after it was written. The text of each change is in git.

| Date | Change |
| --- | --- |
| 2026-12-18 | Accepted. The ten points confirmed as recommended; "Changes to other docs" made. Not landed |
| 2026-12-18 | Landed as written, in seven cuts. "Found while building" and "Where the code and its tests are" added. The pages were looked at in a browser at 1400 and 420 px in both themes, with the calls answered from fixtures and not by the backend |
| 2026-12-18 | "Out" and "Still open": the Back Office form is [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) (accepted 2026-12-18, not landed). No rule changed |
| 2026-12-18 | The Back Office pages of [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) landed as written. No rule changed |
