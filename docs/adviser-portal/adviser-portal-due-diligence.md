---
title: Adviser Portal — Due diligence pages
status: accepted
language: en
created: 2026-12-14
updated: 2026-12-18
related:
  - README.md
  - frontend-conventions.md
  - adviser-portal.md
  - adviser-portal-dashboard.md
  - adviser-portal-dashboard-work-first.md
  - adviser-portal-nav-groups.md
  - adviser-portal-page-structure.md
  - adviser-portal-page-pass.md
  - adviser-portal-visual-language.md
  - ../customer-portal/customer-portal-due-diligence.md
  - ../roadmaps/kyc-roadmap.md
  - ../features/due-diligence-records.md
  - ../features/due-diligence-evidence.md
  - ../features/due-diligence-decision.md
  - ../features/customers.md
  - ../features/tenants.md
  - ../features/accounts.md
  - ../features/custody-modes.md
  - ../features/deposit-matching.md
  - ../features/instrument-tax-attributes.md
  - ../features/bff-adviser-portal.md
  - ../known-issues/four-eyes-rule-separates-accounts.md
  - ../glossary.md
  - ../features/compliance-role.md
  - ../features/due-diligence-reliance.md
---

# Adviser Portal — Due diligence pages

Portal cut for the due diligence record of a Customer. It is the Adviser Portal part of step 4 of [kyc-roadmap.md](../roadmaps/kyc-roadmap.md) §9, roadmap item **KY4**: "pages for the first three items". It consumes [features/due-diligence-records.md](../features/due-diligence-records.md) (KY1), [features/due-diligence-evidence.md](../features/due-diligence-evidence.md) (KY2) and [features/due-diligence-decision.md](../features/due-diligence-decision.md) (KY3), all accepted and landed. Backend contracts live in those Feature Specs. This file owns the page scope, the field bindings, the words and the acceptance rows `DD` in the Adviser Portal. The Customer Portal part is [customer-portal-due-diligence.md](../customer-portal/customer-portal-due-diligence.md).

Since KY3 a Custodial account opens only for a Customer whose due diligence record is approved, and no page writes a record, shows one or approves one. A firm can do all of it through the API and none of it in a browser. The New account form offers "Custodial" for every Customer and shows the server's refusal after it is sent.

This cut writes the roadmap's **Q13** as page rules, as far as it concerns the staff, and answers the three points of the item's "Also decide": where the list of what waits is, how a copy of a document is shown, and what a Customer sees (the Customer Portal file).

It needs **three small server changes**, all in "Server part": one optional filter on the list of Customers, one prefix on the allow-list of this portal's BFF, and two rules of the BFF's proxy for the upload and the view of a copy. No table, script, permission, problem code, Domain type or job.

**Status is `accepted`** (2026-12-14), **landed 2026-12-14**. It is the build contract of this cut. The eighteen points of "Points confirmed" were accepted as recommended, and the changes of "Changes to other docs" are made. No mockup was drawn for it: the pages were looked at in a browser before the cut landed ("Found while building"). Where the code and its tests are: "Where the code and its tests are" at the end of this file.

Nothing on a page of this cut says that a Customer "is verified", "is compliant" or "passed" anything (roadmap P9). A page says what a person of the firm did, with their name and the day.

Backend prerequisites (landed):

- The record: `GET` and `PUT /users/customers/{customerId}/due-diligence` (due-diligence-records R20 to R23; due-diligence-decision R6, R39, R40).
- The evidence: `GET …/due-diligence/evidence`, the document, copy and verification routes, and the reads of a document (due-diligence-evidence R7 to R34).
- The actions and the submissions: `POST …/due-diligence/submit`, `/return`, `/approve`, `/decline`, `/submissions`, `/discard`; `GET …/due-diligence/submissions` and `/submissions/{number}` (due-diligence-decision R9 to R17, R41).
- The restriction: `POST` and `GET /users/customers/{customerId}/restrictions`, `POST …/restrictions/{id}/lift` (due-diligence-decision R30, R31, R38).
- `dueDiligence` and `restricted` on the Customer item and list, and the two filters of the list (due-diligence-decision R42).
- `riskRatings` on the tenant item of `GET /tenants/by-code/{code}`, which the shell already loads (due-diligence-decision R24, R44).
- The problem codes `due_diligence_not_ready`, `due_diligence_not_approved`, `customer_restricted`, `document_upload_off`, `document_in_evidence` and `document_copy_unavailable`.
- `GET /countries` (instrument-tax-attributes R6) and `GET /currencies`.

Session stays the BFF cookie. All calls go through `/api`.

---

## Current slice

**In**

- On the page of a Customer: a tab **Due diligence** (`/customers/:id/due-diligence`) with the status of the record and its actions, the particulars and the relationship, the evidence of identity, the submissions, and the restriction. TenantAdmin and Adviser; what a TenantAdmin alone sees and does is named in each section.
- Three forms, each a page: the record (`…/due-diligence/edit`), an identity document (`…/documents/new`) and a verification (`…/verifications/new`).
- A page for one identity document, with its full number on request, its copies, the upload and the view of a copy, and for a TenantAdmin who read it.
- A page for one submission, as it was.
- On the Customers list: a column for the state of the record, a mark for a restricted Customer and three filters.
- For a TenantAdmin: the count of the records that wait for a decision on the nav item Customers, and a line for it in "Waiting for someone" on the Dashboard.
- On the New account form and on the page of a Closed Custodial account: the reason a Custodial account cannot be opened or reopened, before anything is sent.
- The label of the unmatched reason `CustomerRestricted` on the Bank receipts pages.
- The server part.

**Out**

- A page or a nav item of its own for a list of records. The list is the Customers list with a filter (point 2).
- A count or a list of records "in preparation for longer than a number of days". The list shows since when; a number of days is a choice of the firm, and its setting comes with the settings of KY7 (point 5).
- A help text that sets out the pathways of the Identity Verification Code of Practice 2026. The form says what each method records (point 13).
- A download of a copy to the person's disk. A copy is shown in the page (point 9).
- A form for the risk ratings of a firm. A SystemAdmin writes them with the Tenant; the Back Office form is [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) (accepted and landed 2026-12-18).
- A mark of a restricted Customer on the page of an account, on Place order and on the transfer forms. They show the server's refusal, as today (point 16).
- Anything for an Adviser on the Dashboard. An Adviser finds returned and declined records with the filter of the Customers list.
- A notice to anyone, an email, a reminder.
- The enhanced level, screening, a review that is due, companies and trusts: KY5 to KY8. The pages are written so that each adds to them: a party is a block, and a reason to look again is a filter.
- The Customer Portal: [customer-portal-due-diligence.md](../customer-portal/customer-portal-due-diligence.md).

---

## Routes

Routes in **bold** are new.

| Path | Who | Notes |
| --- | --- | --- |
| **`/customers/:id/due-diligence`** | as `/customers/:id` | The tab Due diligence |
| **`/customers/:id/due-diligence/edit`** | the same | The form of the particulars and the relationship |
| **`/customers/:id/due-diligence/documents/new`** | the same | Record an identity document |
| **`/customers/:id/due-diligence/documents/:documentId`** | the same | One identity document |
| **`/customers/:id/due-diligence/verifications/new`** | the same | Record a verification |
| **`/customers/:id/due-diligence/submissions/:number`** | the same | One submission, as it was |
| `/customers` | as today | The column, the mark and the filters |
| `/customers/:id/accounts/new`, `/accounts/:id` | as today | The reason beside Custodial, and beside Reopen |
| `/dashboard`, the shell | as today | The line of "Waiting for someone" and the count of the nav, for a TenantAdmin |
| `/statement-lines`, `/statement-lines/:id` | as today | One label |

The customer page has the tabs **Accounts**, **Due diligence**, **Performance**, **Tax details**, **Bank accounts** and **Reports**, in this order (page structure PS16; point 3). That is six, the most a page has (PS7). The five pages under the tab show the header of the Customer and the tabs, with Due diligence current, and the nav item Customers is current on all of them (PS34). Each form returns to the tab, or to the page of the document it was opened from (PS8).

A Customer the caller cannot read shows "Not found" on every route, as `/customers/:id` does (adviser-portal C15). A document id or a submission number the record does not have shows "Not found" under the header of the Customer.

---

## Session

Unchanged. BFF cookie. Missing / dead session → authorize flow. Wrong role → `/forbidden`.

The portal draws by role, as every page does: a TenantAdmin holds `due-diligence.approve` and `customers.restrict`, an Adviser holds neither (due-diligence-decision R1). The server decides; a 403 shows its sentence.

---

## Calls

`C` stands for `/users/customers/{customerId}`.

| Call | When | Notes |
| --- | --- | --- |
| `GET C/due-diligence` | The tab; the forms of the record and of a verification | The record, with `rowVersion` |
| `GET C/due-diligence/evidence` | The tab; the page of a document; the form of a verification | Parties, documents with masked numbers, verifications, `upload` |
| `GET C/due-diligence/submissions?page=&pageSize=20` | The tab | Newest first |
| `GET C/due-diligence/submissions/{number}` | The page of a submission | With its content and `restsOn` |
| `GET C/restrictions?page=&pageSize=20` | The tab, for a TenantAdmin only | Newest first. An Adviser sends no such call |
| `PUT C/due-diligence` | Save on the form of the record | The whole document |
| `POST C/due-diligence/submit`, `/return`, `/approve`, `/decline`, `/submissions`, `/discard` | The actions of the tab | Each with the `rowVersion` of the record read |
| `POST C/due-diligence/parties/{partyId}/documents` | Save on the form of a document | |
| `GET C/due-diligence/documents/{documentId}` | "Show number" on the page of a document | Recorded by the server at each call. Never sent when a page opens |
| `POST C/due-diligence/documents/{documentId}/files` | "Add a copy" | One file a request, the bytes as the body |
| `GET C/due-diligence/documents/{documentId}/files/{fileId}/content` | "Open" on a copy | Recorded by the server at each call. Never sent when a page opens |
| `DELETE C/due-diligence/documents/{documentId}`, `…/files/{fileId}` | "Remove" | |
| `GET C/due-diligence/documents/{documentId}/reads?page=&pageSize=20` | The page of a document, for a TenantAdmin only | |
| `POST C/due-diligence/parties/{partyId}/verifications` | Save on the form of a verification | With the `rowVersion` of the record |
| `POST C/due-diligence/verifications/{verificationId}/withdraw` | "Withdraw" | |
| `POST C/restrictions`, `POST C/restrictions/{id}/lift` | "Restrict" and "Lift", for a TenantAdmin | |
| `GET /users/customers?…&dueDiligenceSubmissionStatus=&dueDiligenceStatus=&restricted=` | The Customers list | The first parameter is new ("Server part") |
| `GET /users/customers?dueDiligenceSubmissionStatus=Submitted&pageSize=1` | The shell, for a TenantAdmin only | Its `totalCount` is the count of the nav and of the Dashboard line |
| `GET /users/customers/{id}` | The New account form; the page of a Closed Custodial account | `dueDiligence.status` and `restricted`. The customer page reads it already |
| `GET /countries` | The form of the record; the form of a document | Needs the BFF prefix of "Server part" |
| `GET /currencies` | The form of the record | The currency of the expected deposits |

Two answers are not kept by the portal's cache of reads, a full document number and the bytes of a copy, and nothing of a record is written to `localStorage`, `sessionStorage`, an address or the console ("What stays in the browser").

---

## Words and tones

One function gives the word and the tone of each state, beside the status functions of the other features (page pass, "Tones").

| Value | Word | Tone | Why this tone |
| --- | --- | --- | --- |
| `None` | No record | `neutral` | Nothing was asked of anyone yet |
| `InPreparation` | In preparation | `neutral` | A draft (page pass) |
| `Submitted` | Waiting for a decision | `attention` | It waits for a person of the firm |
| `Declined` | Declined | `failed` | A request a person of the firm rejected |
| `Approved` | Approved | `done` | It ended as intended |
| `change` `InPreparation` | Change in preparation | `neutral` | |
| `change` `Submitted` | Change waiting for a decision | `attention` | |
| `change` `Declined` | Change declined | `failed` | |
| `restricted` `true` | Restricted | `attention` | A TenantAdmin set it and a TenantAdmin has to end it |
| A submission that is `Discarded` | Discarded | `neutral` | Set aside by a person |

- **The state of a record** is the badge of `status`, and beside it the badge of `change` when `change` is not `null`. A record that is approved with a change waiting reads "Approved" and "Change waiting for a decision".
- A date of birth, an issue date, an expiry date, a certification date and `verifiedOn` are days and are shown as they are, `1984-03-17`. `since`, `updatedAt`, `recordedAt`, `uploadedAt`, `submittedAt`, a decision's `at` and a read's `readAt` are instants and are shown by `formatInstant` ([frontend-conventions.md](frontend-conventions.md)).
- A person of the firm is shown by the name the read gives, as text. It is the name the record kept, which may not be the person's name of today.
- A legal name is the first name, the middle names and the family name with one space between them, leaving out what is `null`.
- **Missing** items, from `missing`: `FamilyName` "Family name", `DateOfBirth` "Date of birth", `Address` "Address", `Purpose` "Purpose of the relationship", and at the enhanced level `SourceOfWealth` "Source of wealth" and `SourceOfFunds` "Source of funds". **Unverified** particulars, from `unverified` of a party: `Name` "Name", `DateOfBirth` "Date of birth", and at the enhanced level `Address` "Address", `SourceOfWealth` "Source of wealth" and `SourceOfFunds` "Source of funds" ([adviser-portal-due-diligence-enhanced.md](adviser-portal-due-diligence-enhanced.md) "Words"; accepted 2026-12-17).
- The types of an identity document, from `type`: Passport; Travel document; National identity card; Driver licence; Firearms licence; Birth certificate; Citizenship certificate; Photo card; Bank document; Government document; Other. These are the identity documents; the seven supporting documents and their words are in [adviser-portal-due-diligence-enhanced.md](adviser-portal-due-diligence-enhanced.md) "Words" (accepted 2026-12-17).
- The methods of a verification, from `method`: `InPerson` "In person", `CertifiedCopy` "Certified copy", `Electronic` "Electronic check", `Other` "Other".
- The level `Standard` reads "Standard due diligence", and `Enhanced` "Enhanced due diligence". The words of the circumstances, of what the firm examines and of the indicators are in [adviser-portal-due-diligence-enhanced.md](adviser-portal-due-diligence-enhanced.md) "Words" (accepted 2026-12-17).
- A risk rating reads as its `name`, with the band in brackets when the two differ without regard to case: "Low", "Family trust (High)".
- The word "verified" is used only with who and when: "Name: verified by Alex Adviser on 2026-12-16". A particular nothing covers reads "Not verified". No page shows a tick, a shield or a score for a Customer.

---

## The tab Due diligence

`/customers/:id/due-diligence`. Top to bottom: the status card, the particulars, the relationship, the evidence, the submissions, the restriction. The tab reads the record, the evidence and the first page of the submissions; a TenantAdmin's tab also reads the restrictions.

### The status card

| Shows | From | Notes |
| --- | --- | --- |
| The state of the record | `status`, `change` | The badges of "Words and tones" |
| "Since <instant>" | `since` | Not shown for `None` |
| "Last changed by <name> on <instant>" | `updatedBy`, `updatedAt` | Only while the current submission is `InPreparation` |
| "Submitted by <name> on <instant>" | `submission.submittedBy`, `submittedAt` | While the current submission is `Submitted`, `Approved` or `Declined` |
| "Returned by <name> on <instant>" and the note | `submission.returned` | While it is not `null` |
| The decision on the current submission | `submission.decision` | "The decision" below |
| The approval that stands | `approved` | Only when `change` is not `null`: "Approved on <instant> by <name> (submission <number>). It stands until the change is decided.", with a link to the page of that submission |
| The notice of withdrawn evidence | `approved.evidenceWithdrawn` `true` | "A verification that the approved record rests on was withdrawn since. Nothing is stopped by this." |
| What is still to do | `ready`, `missing`, `unverified` | While the current submission is `InPreparation` or there is no record, and `ready` is `false`: "Before this record can be submitted:" and one line for each item, "Family name is missing", "Date of birth is not verified" |
| The actions | | "Actions" below |

**The decision.** For a decision with the outcome `Approved`: "Approved by <name> on <instant>", "Standard due diligence", "Adviser at the decision: <name>", and, where the read carries them, "Risk rating: <rating>", the reason and the note. The read leaves the rating, its reason and the note out for an Adviser (due-diligence-decision R40), and the page then draws none of the three rows and no placeholder for them. For `Declined`: "Declined by <name> on <instant>" and the note, to everyone.

**Actions.** One row of buttons, by the status of the current submission and the role. Every action sends the `rowVersion` of the record read, and reads the record, the evidence and the submissions again when it has answered.

| Current submission | Action | Who | What it does |
| --- | --- | --- | --- |
| No record; `InPreparation` | "Edit" | Both | Opens the form of the record |
| `InPreparation` | "Submit for a decision" | Both | Disabled while `ready` is `false`. Asks for confirmation, then `POST …/submit` |
| `InPreparation`, with an earlier submission that is `Approved` or `Declined` | "Discard this change" | Both | Asks for confirmation ("What was entered in this change is not kept."), then `POST …/discard` |
| `Submitted` | "Return to preparation" | Both | A dialog with a required note, then `POST …/return` |
| `Submitted` | The decision card | TenantAdmin | Below |
| `Approved`; `Declined` | "Change the record" | Both | Asks for confirmation ("This starts a new submission with a copy of this one. The approved record stands until the change is approved." for `Approved`; "This starts a new submission with a copy of this one." for `Declined`), then `POST …/submissions`, then opens the form of the record |

The earlier submission of the third row is known from the submissions read: a submission with a number below the current one that is `Approved` or `Declined`.

**The decision card.** A card "Decision", shown to a TenantAdmin while the current submission is `Submitted`. It is on the tab and not a page of its own, so that the person decides with the record and the evidence in front of them (point 6).

- When the signed-in person is `submission.submittedBy`, by id: "You submitted this record. Another firm administrator decides." and no control (due-diligence-decision R17).
- Otherwise: "Level: Standard due diligence" as text; a select "Risk rating" with the `riskRatings` of the tenant item in their order, nothing preselected; "Reason for the rating", required, at most 1,000 characters; "Note", optional, at most 1,000 characters; the button "Approve" and the button "Decline".
- "Approve" sends `level` `Standard`, `riskRating` as the name chosen, `riskRatingReason`, `note` (or `null`) and `rowVersion`.
- "Decline" opens a dialog with a required note and sends `note` and `rowVersion`. It sends no rating.
- A 400 is shown at its field (`errors.RiskRating`, `errors.RiskRatingReason`, `errors.Note`, `errors.Level`); `errors.Status` as a sentence over the card.
- An Adviser sees, in place of the card: "A firm administrator decides on this record."

**Refusals of an action.** A 409 `stale_row_version` shows the conflict notice of the portal and reads the record again; nothing is sent a second time. `due_diligence_not_ready` reads the record again, which shows what is still to do. Any other 400 shows the server's sentence.

### Particulars and relationship

Two read-only blocks from the staff read. They show the content of the **current submission**. While `change` is not `null` a line over them says so: "This is the change, not the approved record. The approved record is submission <number>.", with a link.

| Block | Rows | From |
| --- | --- | --- |
| Particulars | Kind of holder ("Individual"); Legal name; Date of birth; Address, each line and then the name of the country | `holderKind`; `parties[0].person`; `address.countryName` |
| Relationship | Purpose; Source of funds; Expected deposits in a year, as an amount with its currency; Expected activity | `relationship` |

- A value that is `null` reads "Not provided".
- Beside Legal name and Date of birth: the newest verification in force that covers it, "verified by <name> on <verifiedOn>", or "Not verified" in the tone `attention` when `unverified` names it. The address has no such line: nothing verifies an address at this level (due-diligence-records R11).
- With no record: one sentence, "No due diligence record yet.", and "Edit".
- The blocks are drawn per party from `parties`, so a second party is a second block when KY8 adds one.

### Evidence of identity

From the evidence read, for each party. With no record: "Record the particulars first. Evidence belongs to a record." and no control (due-diligence-evidence R4).

**Identity documents**, a table, oldest first:

| Column | From | Notes |
| --- | --- | --- |
| Document | `type`, `description` | The type as a link to the page of the document; the description under it |
| Issued by | `issuingCountryName` | |
| Number | `number` | Masked, as sent. Empty when `null` |
| Expires | `expiryDate`, `expired` | The day; "(expired)" after it when `expired` is `true` |
| Copies | `copies` | The number of copies |
| In evidence | `inEvidence` | "Yes" when a verification rests on it |
| Same number | `sameNumber` | "Also recorded for another customer" in the tone `attention`, when `customers` is not empty or `elsewhere` is `true` |

Over the table: "Record a document". A party with 20 documents shows "A party holds at most 20 documents." in its place.

**Verifications**, a table, oldest first:

| Column | From | Notes |
| --- | --- | --- |
| Verified | `verifies`, `verified` | "Name: Jordan Mere Lee" and "Date of birth: 1984-03-17", each on its line: the values the verification kept |
| Method | `method`, `source`, `sourceReference` | The method; for an electronic check the source and its reference under it |
| Documents | `documents` | The type of each, as links to their pages |
| On | `verifiedOn` | |
| By | `verifiedBy`, `recordedAt` | The name; "recorded <instant>" under it |
| State | `withdrawn`, `matchesParticulars` | "In force"; "In force, for particulars that were changed since" when `matchesParticulars` is `false`; "Withdrawn by <name> on <instant>" with the reason |
| | | "Withdraw", for a verification in force |

- The `note` of a verification is shown under its row.
- Over the table: "Record a verification". While the current submission is `Submitted` the button and every "Withdraw" are not shown, and a line says "The record is submitted. Return it to preparation to change its verifications." (due-diligence-decision R8). Documents and copies can still be added.
- "Withdraw" opens a dialog with a required reason: "A withdrawn verification stays on the record and cannot be put back."

### Submissions

A table from `GET …/submissions`, newest first, with the pager of the portal: Number, as a link to the page of the submission; Status, a badge; Submitted, by whom and when; Decided, the outcome, by whom and when; Risk rating, a column a TenantAdmin alone has. A discarded submission shows "Discarded by <name> on <instant>". With no record the section is not shown.

### Restriction

- **Everyone** sees, when the Customer item has `restricted` `true`, a notice at the top of the tab: "This customer is restricted. No new Custodial account, receipt, buy order, rebalance or transfer in is taken. Withdrawals, sell orders, transfers out and an account closure go on." The header of the customer page shows the badge "Restricted" beside the status, on every tab.
- **An Adviser** sees nothing else: no reason, no name, no history (due-diligence-decision R38). Under the notice: "A firm administrator can lift the restriction."
- **A TenantAdmin** sees a section "Restriction" from `GET …/restrictions`: for the one in force the reason, "Set by <name> on <instant>" and "Lift"; then the earlier ones, each with its reason, who set it and when, who lifted it and when, and the note.
- "Restrict this customer", when none is in force, opens a dialog with a required reason and the sentence "It stops what comes in for this customer and never the way out. It cancels nothing that is under way: cancel live orders and open transfers yourself." (due-diligence-decision R35), then `POST …/restrictions`.
- "Lift" opens a dialog with a required note and the sentence "A receipt that went to suspense is not matched again by itself." (due-diligence-decision R36), then `POST …/restrictions/{id}/lift`.
- After either the page reads the Customer item and the restrictions again.

---

## The form of the record

`/customers/:id/due-diligence/edit`. It opens with the staff read and writes with `PUT`. It is reached by "Edit" and after "Change the record".

| Field | Control | Sent as |
| --- | --- | --- |
| Kind of holder | Text, "Individual". No control: one value can be chosen (due-diligence-records R5) | `holderKind` `Individual` |
| First name, Middle names, Family name | Three inputs of the width `standard`, in one row | `parties[0].person` |
| Date of birth | A date input | `dateOfBirth` |
| Address | Four inputs "Address line 1" to "4", of the width `long`, and a select "Country" from `GET /countries`, by name | `address`: the lines that are not empty, in order, and `country`. `null` when every line is empty and no country is chosen |
| Purpose of the relationship | A text area | `relationship.purpose` |
| Source of funds | A text area | `sourceOfFunds` |
| Expected deposits in a year | An amount, and a select of the enabled currencies | `expectedDeposits`, `null` when the amount is empty |
| Expected activity | A text area | `expectedActivity` |

- The body is the whole document: `holderKind`, `parties` with one entry (the `id` the read returned, when there is one, `role` `Customer` and `person`), `relationship` and `rowVersion`, which is `null` for a Customer with no record (due-diligence-records R22, R23). An input that is empty is sent as `null`.
- Nothing is required by the form: a record is filled in over days (due-diligence-records R19). Under the buttons: "You can save a part and add the rest later."
- Under the name fields: "As the identity document shows it. A person with one name has it in Family name."
- Over the name and the date of birth, when a verification in force covers either: "Changing the name or the date of birth means it has to be verified again." (due-diligence-evidence R28).
- A 400 is shown at its field, by the name in `errors` (`FirstName`, `MiddleNames`, `FamilyName`, `DateOfBirth`, `Lines`, `Country`, `Purpose`, `SourceOfFunds`, `Amount`, `Currency`, `ExpectedActivity`). `errors.Status` is a sentence over the form with a link back to the tab. A 409 shows the conflict notice and keeps what was typed.
- "Save" returns to the tab. "Cancel" returns to it and sends nothing.
- A current submission that is not `InPreparation`, when the route is opened by its address: the form is not shown, and the sentence of its status is, with a link to the tab: "The record is submitted. Return it to preparation to change it.", or "The record is <approved / declined>. Start a change on the Due diligence tab."

---

## An identity document

### The form

`/customers/:id/due-diligence/documents/new`. It records the fields and no file; copies are added on the page of the document, which the form opens after a 201 (point 8).

| Field | Control | Notes |
| --- | --- | --- |
| Type | A select of the eleven types | Required |
| Description | An input | Marked required for "Other" |
| Issued by | A select from `GET /countries` | Marked required for every type but "Other" |
| Number | An input | Marked required for Passport, Travel document, National identity card, Driver licence and Firearms licence. Not shown for Bank document, with the sentence "The number of a card or of an account is not recorded." |
| Issue date, Expiry date | Date inputs | Expiry date marked required for Passport, Travel document, Driver licence and Firearms licence |
| "This is a certified copy" | A checkbox that shows three fields: "Certified by", "Capacity", "Certified on" | Sent as `certification`, or `null` |

- The marks follow due-diligence-evidence R9. The server decides: a 400 is shown at its field.
- Under the buttons: "A document cannot be changed after it is saved. To correct one, remove it and record it again." (due-diligence-evidence R7).
- The form checks no document against a pathway and says so in no words: it records what a person saw (due-diligence-evidence R6).

### The page

`/customers/:id/due-diligence/documents/:documentId`, from the evidence read: the page finds its document among the parties. Opening it records nothing, because it calls neither recorded route.

- **The fields**: type, description, issued by, number (masked), issue date, expiry date with "(expired)", the certification, "Recorded by <name> on <instant>", and "A verification rests on this document." when `inEvidence` is `true`.
- **"Show number"**, when the document has a number: it calls `GET …/documents/{documentId}` and shows `number` in place of the masked one, with "Hide". Beside the button, before it is pressed: "Showing the number is recorded with your name." The number is held in the state of the page and nowhere else, and is gone when the page is left.
- **Same number**: for each entry of `sameNumber.customers`, "The same document number is recorded for <name>.", the name a link to that Customer's tab. When `elsewhere` is `true`: "The same document number is recorded for another customer of the firm." Both in the tone `attention`. Nothing is refused by it (due-diligence-evidence R30).
- **Copies**, a list: the kind of file ("JPEG image", "PNG image", "PDF"), the size, "Added by <name> on <instant>", "Open", and "Remove" when `inEvidence` is `false`.
- **"Add a copy"**, when `upload.enabled` is `true` and the document has fewer than 10 copies: "Upload" below.
- When `upload.enabled` is `false`, in place of the control: "This site does not take copies of documents. Record the document here and keep the copy in your firm's own files." (roadmap Q16).
- **"Remove document"**, when `inEvidence` is `false`: asks for confirmation ("The document and its copies are removed. This cannot be undone."), sends the `DELETE` and returns to the tab. When `inEvidence` is `true`, in place of both remove actions: "A verification rests on this document, so it and its copies stay." A 409 `document_in_evidence` reads the evidence again.
- **"Who read this"**, for a TenantAdmin: a table from `GET …/reads`, newest first, with the pager: When, Who, What ("The number", or "A copy" with the kind of file when the copy is still listed).

### Upload

- The control is a file input that takes the types of `upload.contentTypes`. One or several files can be chosen; each is sent in a request of its own, one after another.
- Before a file is sent the page checks its type against `upload.contentTypes` and its size against `upload.maxFileBytes`, and names a file it does not send: "<kind> is not a JPEG, a PNG or a PDF." or "The file is larger than 10 MB." with the limit of the read.
- The request is `POST …/documents/{documentId}/files` with the bytes of the file as the body, `Content-Type` the type of the file, and `X-MyWealth-Request: 1`. It is not a form and carries no file name (due-diligence-evidence R16, R17). The name of the file on the person's disk is not shown again after it is chosen and is sent nowhere.
- While a file is sent: "Uploading…", and the control is disabled.
- 413 and 415 show the two sentences above. `errors.Content` shows "The file is not what its type says." `errors.Files` and 409 `document_upload_off` show the server's sentence. Any failure names which file was not stored; the files stored before it stay.
- After the last file the page reads the evidence again.

### Viewing a copy

A copy is shown in the page and is not saved by the portal (point 9).

- "Open" calls the content route with `fetch`, with `cache: "no-store"`, and builds an object URL from the bytes with the `contentType` the evidence read gave for that copy. The type the browser is told is never taken from the bytes.
- A JPEG or a PNG is shown as an image in a dialog, fitted to the window. A PDF is shown in the same dialog by the browser's own viewer, in a frame.
- Beside "Open", before it is pressed: "Opening a copy is recorded with your name." Each press is one recorded read (due-diligence-evidence R34); the page does not fetch a copy to show a preview or a thumbnail.
- When the dialog closes, and when the page is left, the object URL is revoked and the bytes are dropped. They are in no store of the portal.
- The dialog has no "Download" button, and the portal sets no file name.
- 409 `document_copy_unavailable` shows "This copy is recorded, and its file is missing or damaged. It cannot be shown." in the dialog.

Checked when building (2026-12-14), in Chromium: a page served with the BFF's `Content-Security-Policy: frame-ancestors 'none'` (bff-adviser-portal R23) frames its own object URL, and the browser's viewer shows the PDF in the dialog. The policy says who may frame the page, not what the page frames. Firefox and Safari were not looked at; if one refuses, a PDF opens in a new tab from the same object URL, which is revoked when the tab that made it is left.

---

## The form of a verification

`/customers/:id/due-diligence/verifications/new`. It reads the record and the evidence. While the current submission is `Submitted` it shows the sentence of "Verifications" above and no form.

| Field | Control | Notes |
| --- | --- | --- |
| What you verified | Two checkboxes, "Name" and "Date of birth" | One that the record does not hold is disabled, with "Not on the record yet." |
| Method | Four radio buttons, each with one sentence | Below |
| Documents | A checkbox for each document of the party: its type, country and masked number, and "certified copy" when it has a certification | At most 5. Shown for every method |
| Verified on | A date input, opened on today's date of the browser | |
| Source, Source reference | Two inputs | Shown for "Electronic check" only |
| Note | A text area | Marked required for "Other" |

The sentence of each method says what the platform records, in the words of due-diligence-evidence R24:

| Method | Sentence |
| --- | --- |
| In person | You saw the documents with the person present. Choose at least one document. |
| Certified copy | Your firm received a certified copy. Choose at least one document that is recorded as a certified copy. |
| Electronic check | An electronic source or an identity service answered, outside this platform. Name the source. |
| Other | Anything else your firm's programme allows. Say in the note what was done. |

- Over the buttons, the statement that will be kept, with the values of the record read: "You are stating that you verified: the name Jordan Mere Lee; the date of birth 1984-03-17." It names only what is ticked.
- Under it: "The platform records your statement. It does not check whether this is enough under your firm's programme." (due-diligence-evidence R6; roadmap P1).
- The body is `verifies`, `method`, `documents`, `verifiedOn`, `source`, `sourceReference`, `note` and the `rowVersion` of the record read. It carries no name and no date of birth: the server copies them (due-diligence-evidence R23).
- A 400 is shown at its field (`errors.Verifies`, `errors.Method`, `errors.Documents`, `errors.VerifiedOn`, `errors.Source`, `errors.SourceReference`, `errors.Note`); `errors.Status` as a sentence over the form.
- A 409 `stale_row_version` means that the record was written since the form opened: "The record changed. Check the name and the date of birth below, then save again." The form reads the record again, keeps what was chosen, and shows the statement with the new values. It does not send again by itself.
- "Save" returns to the tab.

---

## One submission

`/customers/:id/due-diligence/submissions/:number`, from `GET …/submissions/{number}` and the evidence read. It is what the record held when it was submitted, and what was decided on it (due-diligence-decision R20).

- The title "Submission <number>", its status badge, and the lines of the status card for this submission: submitted, returned, the decision with what the role may read, discarded.
- The blocks Particulars and Relationship of the tab, from the content of the submission, with no line about a verification.
- "It rests on": the verifications of `restsOn`, found by id among the verifications of the evidence read and drawn as the rows of the verifications table, with their state of today. A verification withdrawn since reads so.
- A discarded submission shows "This submission was discarded. What it held was not kept." and no block.
- No action. The page writes nothing.

---

## The Customers list

`/customers`. The columns are Name, Email, Status, **Due diligence**, Adviser, Created.

- **Due diligence**: the state of the record, the badge of `dueDiligence.status` and, when it is not `null`, the badge of `dueDiligence.change`; under them "since <day>", the local day of `dueDiligence.since`, in `muted-foreground`. A Customer with no record shows "No record" and no day.
- **Restricted**: the badge "Restricted" after the status badge of a Customer whose `restricted` is `true`.
- Three filters join the row of filters, each kept in the address, as the filters of the accounts list are:

| Filter | Control | Address | Sent |
| --- | --- | --- | --- |
| Due diligence | A select: All; No record; In preparation; Waiting for a decision; Declined; Approved | `dueDiligence=` with `None`, `InPreparation`, `Submitted`, `Declined` or `Approved` | `dueDiligenceSubmissionStatus=` with the same name |
| Not approved | A checkbox | `notApproved=true` | `dueDiligenceStatus=None,InPreparation,Submitted,Declined` |
| Restricted | A checkbox | `restricted=true` | `restricted=true` |

- **The select filters by the current submission**, so "Waiting for a decision" lists a first submission and a change beside an approval alike, and "In preparation" a first record and a change. "Approved" lists the records with nothing waiting. That is the list of what waits ("Server part").
- **"Not approved" filters by the status of the record**: the Customers for whom no Custodial account can be opened. A Customer with an approval and a declined change is not among them.
- The filters combine by "and", with each other and with Search, "Active only" and Adviser. A change of a filter opens page 1.
- An address with a value the select does not have is read as All.
- A list with no row under a filter shows "No customer matches these filters." and "Clear filters".
- The list reads no record: every word of the column comes from the Customer item (due-diligence-decision R42).

---

## What waits for a decision

For a TenantAdmin. An Adviser sees no count and sends no count call.

- **The nav item Customers shows a count**: the `totalCount` of `GET /users/customers?dueDiligenceSubmissionStatus=Submitted&pageSize=1`, on the fill `count`, only when above 0. It is the fourth count of the shell, read as the three others are ([nav groups](adviser-portal-nav-groups.md), "Counts"), and a folded group "Customers and accounts" shows it.
- **"Waiting for someone" on the Dashboard gains a line**, first in the panel, since the panel follows the order of the nav:

| Line | Words | Count | Link | Who |
| --- | --- | --- | --- | --- |
| Due diligence | waiting for a decision | The count of the nav item Customers | `/customers?dueDiligence=Submitted` | TenantAdmin |

- The rules of the panel hold for the line as written (work first, "Waiting for someone"): the name a screen reader hears, a count of 0, a call that has not answered, a call that failed, and the sum beside the title, which now adds four counts.
- The count includes the records the signed-in TenantAdmin submitted themself, which a colleague decides. "Someone" is the right word here too.
- The count is read again when an action of the tab Due diligence has answered.

---

## The gate, before a form is sent

The server refuses with `due_diligence_not_approved` and `customer_restricted` (due-diligence-decision R26, R27, R33). The pages say so before they send, from the Customer item.

- **The New account form** (`/customers/:id/accounts/new`, D17, D21, D33). The option "Custodial — held on the platform" is shown and cannot be chosen when the Customer's `restricted` is `true` or `dueDiligence.status` is not `Approved`. Under it is one sentence, the first that applies:
  - restricted: "A Custodial account cannot be opened while this customer is restricted."
  - not approved: "A Custodial account can be opened once this customer's due diligence record is approved." with a link "Due diligence" to the tab.
- When Custodial is the firm's only allowed custody mode (D21), the form shows the option, the sentence, and cannot be submitted.
- The External option and everything else of the form are as today. A record with `"change": "Declined"` beside an approval is `Approved`, and the option can be chosen.
- **The page of a Closed Custodial account** (`/accounts/:id`). The action "Reopen" is not shown when the same condition holds for the account's Customer, and the same sentence is in its place. The page reads the Customer item for a Closed Custodial account only.
- A refusal that still comes, because the state changed after the page loaded, is shown as its `detail`, as every problem is (api-design C7). The other routes that can answer `customer_restricted` (Place order, the transfer of securities in and its approval, the match of a bank receipt) show the `detail` as today and gain nothing.

---

## Labels on pages that exist

- **Bank receipts** (D34, D35): the reason `CustomerRestricted` reads "Customer restricted". The actions of an unmatched line are as today: a TenantAdmin returns it to the payer, or lifts the restriction and matches it (due-diligence-decision R33).
- **Migration batches** (D82, D83): the page shows the message of an issue, not a label of its code, so the issue `CustomerRestricted` already reads "The customer of … is restricted." Nothing changes.

---

## What stays in the browser

The record of a Customer is the most personal thing the portal shows (roadmap P5). The server keeps it out of logs and events; the portal keeps it out of what outlives a page.

| ID | Rule |
| --- | --- |
| DB1 | Nothing of a record, of the evidence, of a decision or of a restriction is written to `localStorage`, `sessionStorage`, a cookie or the address of a page. An address holds ids and a submission number. |
| DB2 | A full document number and the bytes of a copy are not held by the portal's cache of reads. Each is fetched by a call of its own, held in the state of the component that shows it, and dropped when that component goes. |
| DB3 | The portal writes no value of a record to the console, and a failed call logs its status and its problem `code`, never a body it sent. |
| DB4 | The title of the browser tab on these routes is the title the customer page has today. It does not hold the legal name, a document or a status. |
| DB5 | The reads of the tab are read again when the tab is opened, not served from an earlier visit: a decision by a colleague is seen on the next visit of the tab. |

---

## Server part

Three changes. Each belongs to the Feature Spec that owns the rule, and was added there in place when this file was accepted (2026-12-14). The text is repeated here so that the cut can be read from one file. If the two differ, the Feature Spec is right.

**Why changes in place and not a Feature Spec of their own.** Together they are one optional parameter on one read, one prefix, and two rules of a proxy. None adds a route, a table, a script, a permission, a problem code or a Domain type, and none changes an answer for a caller of today. The page structure cut added a parameter to two reads the same way ([adviser-portal-page-structure.md](adviser-portal-page-structure.md), "Server part").

### S1. A filter by the current submission

Rule **R48** of [due-diligence-decision.md](../features/due-diligence-decision.md), to which its R42 and [customers.md](../features/customers.md) R18 point:

> `GET /users/customers` takes an optional `dueDiligenceSubmissionStatus`: one or more names of `None`, `InPreparation`, `Submitted`, `Declined` and `Approved`, comma-separated; an unknown name → 400 `errors.DueDiligenceSubmissionStatus`. It keeps the Customers whose record has a **current submission** (R4) of one of those statuses, and with `None` the Customers with no record. For a record that is the `change` of R5 when it is not `null`, and the `status` otherwise. It combines with the other filters by "and", inside the caller's scope, before paging, and `totalCount` counts the filtered set. The Customer item does not change.

**Why it is needed.** `dueDiligenceStatus` filters by the status of the record. A change that waits beside an approval has the status `Approved`, so `dueDiligenceStatus=Submitted` does not list it, and no filter names `change`. A TenantAdmin's count of what waits for a decision would leave out every change of name and of address. The filters combine by "and", so two calls cannot be paged as one list.

Tests, written first, in `Application.FunctionalTests`, `Users/Customers/CustomerDueDiligenceStateTests`, with the two-tenant fixture:

- A Tenant with a Customer in each state (no record; in preparation; submitted; declined; approved; approved with a change in preparation, submitted and declined): each name lists the Customers of "The Customers list" above, and two names list both sets.
- `Submitted` lists the first submission and the change; `Approved` lists only the approved record with nothing waiting.
- With `dueDiligenceStatus=Approved` it lists the changes only; with `search`, `adviserId` and `restricted` it narrows as they do.
- No parameter: the list of today, row for row. An unknown name → 400. An Adviser's list holds only their Customers. Another Tenant's Customers are never listed.

### S2. The prefix `/countries`

[bff-adviser-portal.md](../features/bff-adviser-portal.md) R20 and §8.3: the allow-list of the Adviser Portal BFF gains `/countries` (`GET`; any signed-in caller; instrument-tax-attributes R6). The forms of the record and of a document choose a country from it. due-diligence-records, "Found while writing", left the prefix to this cut. The Customer Portal BFF does not gain it: its page shows `countryName` and chooses nothing.

### S3. A copy through the proxy

Rules **R25** and **R26** of [bff-adviser-portal.md](../features/bff-adviser-portal.md):

> **R25. A body that is a file is sent once.** A proxied request that has a body whose media type is not `application/json` is forwarded as a stream, without the buffer that lets a request be sent again (R7). Before it is forwarded, an access token that has expired, or expires within one minute, is refreshed under §4.1. A 401 from `webapi` is then not retried: the BFF clears its cookie and answers 401, as when a refresh fails.
>
> **R26. `Cache-Control` passes through.** The proxy copies the `Cache-Control` header of a `webapi` response to its own response. It adds none where `webapi` sent none.

**Why R25.** The proxy buffers every request body so that it can send the request again after a refresh, and ASP.NET keeps a buffered body above 30 KiB in a temporary file of the BFF host for the length of the request (due-diligence-evidence, "Found while building"). A copy of a passport would be on that disk for that time, and would stay there if the host stopped in the middle. With R25 the bytes of a copy are in the memory of the BFF as they pass and on no disk but the document store's. Every body the portals send today is JSON, so no request of today changes.

**Why R26.** `webapi` answers the download of a copy with `Cache-Control: no-store` (due-diligence-evidence R20). The proxy copies the status, the content type and the body of a response and no other header, so the browser never saw it. The page also asks with `cache: "no-store"`; R26 makes the server's own word reach the browser.

Both rules are for the Adviser Portal BFF. The Customer Portal BFF forwards the same routes and `webapi` answers 403 to a Customer (due-diligence-evidence §8); it is not changed ("Found while writing").

Tests, written first, beside the BFF's proxy tests: a `POST` with `Content-Type: image/jpeg` and a body above 30 KiB reaches the stub `webapi` whole, and no temporary file was written; the same with an access token one minute from its end is refreshed first and sent once; a 401 from the stub is answered 401 with the cookie cleared and one send; a JSON `POST` that meets a 401 is refreshed and sent again, as today; a response with `Cache-Control: no-store` carries it to the browser, and one without carries none.

---

## Acceptance (DD)

| ID | Behaviour |
| --- | --- |
| DD1 | The customer page has the tabs Accounts, Due diligence, Performance, Tax details, Bank accounts and Reports. `/customers/:id/due-diligence` and the five routes under it show the header of the Customer and the tabs with Due diligence current, and the nav item Customers is current. To a TenantAdmin and an Adviser. A Customer the caller cannot read shows "Not found". To a ComplianceOfficer too, for whom the customer page shows the header and the three tabs Due diligence, Accounts and Bank accounts, in this order, and `/customers/:id` opens Due diligence ([compliance-role.md](../features/compliance-role.md) R23; accepted 2026-12-17, landed 2026-12-17; [adviser-portal-compliance-officer-accounts.md](adviser-portal-compliance-officer-accounts.md) CO1, accepted 2026-12-18). The header also says that the business relationship ended, with the day and the keep-until day ([adviser-portal-due-diligence-file.md](adviser-portal-due-diligence-file.md) DF1; accepted 2026-12-18). |
| DD2 | The tab reads the record, the evidence and the first page of the submissions; a TenantAdmin's tab also reads the restrictions, and an Adviser's sends no restrictions call. No other tab sends any of them (PS35). Opening the tab sends neither the full read of a document nor the content of a copy. The restrictions call is sent for a caller whose `compliancePermissions` is `true` and for no other: a ComplianceOfficer sends it, and a TenantAdmin of a Tenant that reserves compliance does not ([compliance-role.md](../features/compliance-role.md) R24; accepted 2026-12-17, landed 2026-12-17). Every caller's tab also reads the account activity of the Customer ([adviser-portal-account-monitoring.md](adviser-portal-account-monitoring.md) AM9; accepted 2026-12-18). A TenantAdmin's and a ComplianceOfficer's tab also reads the ends of the relationship, and a holder of the compliance permissions' the files made ([adviser-portal-due-diligence-file.md](adviser-portal-due-diligence-file.md) DF2, DF6; accepted 2026-12-18). |
| DD3 | The status card shows the badges of `status` and `change` with the words and tones of "Words and tones", "Since", and the lines of the current submission as written. With `change` not `null` it shows the approval that stands with a link to its submission. With `approved.evidenceWithdrawn` `true` it shows the notice. The card also shows the level of the record ([adviser-portal-due-diligence-enhanced.md](adviser-portal-due-diligence-enhanced.md) ED6; accepted 2026-12-17), and the state of the screening, with the hits to decide and a link for a holder of the compliance permissions ([adviser-portal-due-diligence-screening.md](adviser-portal-due-diligence-screening.md) SC4; accepted 2026-12-17), and for a record with an approval the row of the review: whether it is due, since when and why, the last and the next review, and a link to the Review page ([adviser-portal-due-diligence-review.md](adviser-portal-due-diligence-review.md) RV5; accepted 2026-12-17). |
| DD4 | With no record, or a current submission `InPreparation`, and `ready` `false`, the card lists one line for each name of `missing` and of each party's `unverified`, and "Submit for a decision" is disabled. With `ready` `true` it is enabled and sends `POST …/submit` with the `rowVersion` after a confirmation. At the enhanced level the lines name the sources and the address too ([adviser-portal-due-diligence-enhanced.md](adviser-portal-due-diligence-enhanced.md) ED6; accepted 2026-12-17). For a company or a trust and for a record with related parties, the lines name each party first, and `RelatedParty` is not a line ([adviser-portal-due-diligence-entities.md](adviser-portal-due-diligence-entities.md) EN9; accepted 2026-12-18). |
| DD5 | The actions shown are those of "Actions" for each status and role: Edit; Submit for a decision; Discard this change, only with an earlier decided submission; Return to preparation, with a required note; Change the record, which sends `POST …/submissions` and opens the form. After each the record, the evidence, the submissions and the count of the nav are read again. |
| DD6 | A TenantAdmin who did not submit sees the decision card while the current submission is `Submitted`: the level as text, the select of the tenant item's `riskRatings` with nothing preselected, the reason and the note. "Approve" sends `level`, `riskRating`, `riskRatingReason`, `note` and `rowVersion`. "Decline" asks for a note and sends `note` and `rowVersion`. A 400 is at its field. The card is shown to a caller whose `compliancePermissions` is `true` and who did not submit, a ComplianceOfficer among them, and not by the role ([compliance-role.md](../features/compliance-role.md) R24; accepted 2026-12-17, landed 2026-12-17). The level is the level of the record read, and a rating that needs the enhanced level is said in the select ([adviser-portal-due-diligence-enhanced.md](adviser-portal-due-diligence-enhanced.md) ED13, ED14; accepted 2026-12-17). The card says what of the screening holds the approval before it is sent, and disables "Approve" in the cases of [adviser-portal-due-diligence-screening.md](adviser-portal-due-diligence-screening.md) SC16 (accepted 2026-12-17). For a record with an approval it says how many review reasons the approval closes and how many were raised since ([adviser-portal-due-diligence-review.md](adviser-portal-due-diligence-review.md) RV13; accepted 2026-12-17). For each party with an open link of an electronic verification it says so, and disables nothing ([adviser-portal-due-diligence-identity-checks.md](adviser-portal-due-diligence-identity-checks.md) IC14; accepted 2026-12-18). For each party that rests on another firm's due diligence it says so, with whether its verification records are awaited, and disables nothing ([adviser-portal-due-diligence-reliance.md](adviser-portal-due-diligence-reliance.md) RL11; accepted 2026-12-18). |
| DD7 | A TenantAdmin who is `submission.submittedBy` sees "You submitted this record. Another firm administrator decides." and no control of the card. An Adviser sees "A firm administrator decides on this record." and no card. The first sentence becomes `You submitted this record. Another person decides.`, for a caller with `compliancePermissions` who submitted; the second becomes `This record waits for a decision.`, for a caller without them, a TenantAdmin of a Tenant that reserves compliance among them ([compliance-role.md](../features/compliance-role.md) R24; accepted 2026-12-17, landed 2026-12-17). |
| DD8 | A decision is shown with who, when, the level and the Adviser at the decision. The rating, its reason and the note of an approval are drawn only when the read carries them; an Adviser's page has no row and no placeholder for them, on the tab, in the submissions table and on the page of a submission. The note of a decline and of a return is shown to both. A TenantAdmin of a Tenant that reserves compliance has the page of an Adviser here; a ComplianceOfficer has the rows ([compliance-role.md](../features/compliance-role.md) R15, R24; accepted 2026-12-17, landed 2026-12-17). A decision shows its own level and the indicators it kept ([adviser-portal-due-diligence-enhanced.md](adviser-portal-due-diligence-enhanced.md) ED15; accepted 2026-12-17), and whether the record was screened at the decision ([adviser-portal-due-diligence-screening.md](adviser-portal-due-diligence-screening.md) SC17; accepted 2026-12-17). |
| DD9 | A 409 `stale_row_version` on any action shows the conflict notice, reads the record again and sends nothing again. `due_diligence_not_ready` reads the record again. Another 400 shows the server's sentence. |
| DD10 | Particulars and Relationship show the current submission as written, "Not provided" for a `null`, and the line of the change when `change` is not `null`. Beside the name and the date of birth is the newest verification in force that covers it, or "Not verified". With no record: "No due diligence record yet." Relationship also shows the source of wealth, and the address and each source have a line of their verification by the rule of ED8 of [adviser-portal-due-diligence-enhanced.md](adviser-portal-due-diligence-enhanced.md), and the block "Level of due diligence" follows Relationship (ED7; accepted 2026-12-17). Particulars also shows the kind of holder and the Customer party as a person or as an entity, with the lines of the name, the structure and the address; the related parties are a table of their own and the former parties a section after Evidence ([adviser-portal-due-diligence-entities.md](adviser-portal-due-diligence-entities.md) EN10, EN11, EN16; accepted 2026-12-18). A section "Account activity" follows Relationship and the block "Level of due diligence", with the deposits of 365 days beside the expectation and nothing that compares them ([adviser-portal-account-monitoring.md](adviser-portal-account-monitoring.md) AM9; accepted 2026-12-18). |
| DD11 | The documents table has the columns of "Identity documents", the number masked as sent, "(expired)" by `expired`, and the mark of `sameNumber`. The verifications table has the columns of "Verifications" with the values each verification kept, and "In force, for particulars that were changed since" when `matchesParticulars` is `false`. With no record neither table nor a control is shown. A method the page does not know is printed by its name ([due-diligence-reliance.md](../features/due-diligence-reliance.md) R34; accepted and landed 2026-12-17). A verification by reliance reads "Another firm verified", with its firm and its verification records under it ([adviser-portal-due-diligence-reliance.md](adviser-portal-due-diligence-reliance.md) RL9, RL10; accepted 2026-12-18). The documents are in two tables by `group`, and the verifications table lists an address and a source that a verification kept ([adviser-portal-due-diligence-enhanced.md](adviser-portal-due-diligence-enhanced.md) ED9; accepted 2026-12-17). A third table lists the entity documents of the Customer party, and the evidence of a related party is on its page ([adviser-portal-due-diligence-entities.md](adviser-portal-due-diligence-entities.md) EN12, EN16; accepted 2026-12-18). The evidence of a person has a table of its identity checks, and under a verification are the checks it rests on and its link ([adviser-portal-due-diligence-identity-checks.md](adviser-portal-due-diligence-identity-checks.md) IC1 to IC3, IC11; accepted 2026-12-18). |
| DD12 | While the current submission is `Submitted`, "Record a verification" and "Withdraw" are not shown and the line says why; "Record a document" and the upload are. "Withdraw" asks for a required reason. "Ask for a check" and "Complete the link" are shown while the record is submitted too ([adviser-portal-due-diligence-identity-checks.md](adviser-portal-due-diligence-identity-checks.md), "Found while writing"; accepted 2026-12-18). |
| DD13 | The form of the record opens with the read and sends the whole document: `holderKind` `Individual`, one party with the `id` of the read, `role` `Customer` and `person`, `relationship`, and `rowVersion`, `null` with no record. An empty input is `null`; an address with no line and no country is `null`. Nothing is required. Each 400 is at its field; a 409 keeps what was typed. Opened on a submission that is not in preparation, it shows the sentence of its status and no form. Every body also carries `enhanced` and `relationship.sourceOfWealth`, and a record whose `holderKind` is not `Individual` shows a guard and no form ([adviser-portal-due-diligence-enhanced.md](adviser-portal-due-diligence-enhanced.md) ED1 to ED5; accepted 2026-12-17). Since the company and trust pages the guard goes: the form has the select of the kind of holder and the fields of an entity, and sends every related party as it was read ([adviser-portal-due-diligence-entities.md](adviser-portal-due-diligence-entities.md) EN1 to EN4; accepted 2026-12-18). |
| DD14 | The country select lists `GET /countries` by name and sends the code. The currency select lists the enabled currencies. |
| DD15 | The form of a document has the fields of "The form" with the marks by type, no Number for a Bank document, and the certification behind its checkbox. A 201 opens the page of the document. With `?group=supporting` it is the form of a supporting document ([adviser-portal-due-diligence-enhanced.md](adviser-portal-due-diligence-enhanced.md) ED10; accepted 2026-12-17). With `?group=entity` it is the form of an entity document, and with `?party=` it writes for that party ([adviser-portal-due-diligence-entities.md](adviser-portal-due-diligence-entities.md) EN13, EN14; accepted 2026-12-18). |
| DD16 | The page of a document shows its fields from the evidence read and sends no recorded call when it opens. "Show number" sends `GET …/documents/{documentId}` once for each press and shows the number until "Hide" or until the page is left. The sentences of `sameNumber` are as written. |
| DD17 | With `upload.enabled` `true`, "Add a copy" sends each chosen file in a request of its own with the bytes as the body, the type of the file as `Content-Type` and `X-MyWealth-Request: 1`; a file of another type or above `upload.maxFileBytes` is not sent and is named. With `upload.enabled` `false` the control is not shown and the sentence is. A document with 10 copies shows no control. |
| DD18 | "Open" fetches the content of a copy once for each press, with `cache: "no-store"`, and shows a JPEG or a PNG as an image and a PDF in the browser's viewer, in a dialog, from an object URL made with the `contentType` of the evidence read. The URL is revoked when the dialog closes and when the page is left. No download control is shown. `document_copy_unavailable` shows its sentence. |
| DD19 | "Remove" on a copy and "Remove document" are shown only when `inEvidence` is `false`; otherwise the sentence is. A TenantAdmin sees "Who read this" from `GET …/reads`; an Adviser sees no such table and sends no such call. "Who read this" is shown to a TenantAdmin and to a ComplianceOfficer, the callers who read the whole firm ([compliance-role.md](../features/compliance-role.md) R10, R24; accepted 2026-12-17, landed 2026-12-17). "Remove document" is not shown either while an identity check of the document waits, and the sentence of the check is in its place ([adviser-portal-due-diligence-identity-checks.md](adviser-portal-due-diligence-identity-checks.md) IC15; accepted 2026-12-18). |
| DD20 | The form of a verification has the fields of its section: a particular the record does not hold is disabled; Source and Source reference are shown for the electronic check only; the statement names what is ticked with the values of the record read. It sends no name and no date of birth, and the `rowVersion` of the record. A 409 reads the record again, keeps the choices, shows the new values and sends nothing by itself. It also offers the address and, on the Customer party, the two sources, with the note required for a source ([adviser-portal-due-diligence-enhanced.md](adviser-portal-due-diligence-enhanced.md) ED12; accepted 2026-12-17). With `?party=` it writes for that party, and it offers `Structure` and `Authority` by the kind of the party ([adviser-portal-due-diligence-entities.md](adviser-portal-due-diligence-entities.md) EN13, EN15; accepted 2026-12-18). It lists the answered identity checks a verification may rest on, makes the source of an electronic check optional while one is ticked, and has the section of the link for an electronic check ([adviser-portal-due-diligence-identity-checks.md](adviser-portal-due-diligence-identity-checks.md) IC8 to IC10; accepted 2026-12-18). It offers the method "Another firm verified", with the choice of an inward arrangement in force, and Source reference for it too ([adviser-portal-due-diligence-reliance.md](adviser-portal-due-diligence-reliance.md) RL6 to RL8; accepted 2026-12-18). |
| DD21 | The page of a submission shows its content, its lines with what the role may read, and the verifications of `restsOn` in their state of today. A discarded submission shows its sentence and no block. The page has no action. What a caller may read follows `compliancePermissions`, not the role ([compliance-role.md](../features/compliance-role.md) R24; accepted 2026-12-17, landed 2026-12-17). It also shows the level, the source of wealth, the enhanced part and the indicators of its decision ([adviser-portal-due-diligence-enhanced.md](adviser-portal-due-diligence-enhanced.md) ED16; accepted 2026-12-17), and whether the record was screened at the decision ([adviser-portal-due-diligence-screening.md](adviser-portal-due-diligence-screening.md) SC17; accepted 2026-12-17), and how many review reasons it answers, with a link to the Review page ([adviser-portal-due-diligence-review.md](adviser-portal-due-diligence-review.md) RV13; accepted 2026-12-17). It also shows the kind of holder, the Customer party as a person or an entity, and the related parties that were in it ([adviser-portal-due-diligence-entities.md](adviser-portal-due-diligence-entities.md) EN17; accepted 2026-12-18). Under each verification it rests on are its identity checks and its link ([adviser-portal-due-diligence-identity-checks.md](adviser-portal-due-diligence-identity-checks.md) IC16; accepted 2026-12-18). |
| DD22 | A Customer whose `restricted` is `true` has the badge "Restricted" in the header of the customer page on every tab and in the Customers list, and the notice on the tab. An Adviser sees no reason, no name and no history. A TenantAdmin sees the section, "Restrict this customer" or "Lift", each a dialog with a required text and its sentence, and the earlier restrictions. The section and its two dialogs are shown to a caller whose `compliancePermissions` is `true`; every other caller sees what an Adviser sees ([compliance-role.md](../features/compliance-role.md) R24; accepted 2026-12-17, landed 2026-12-17). |
| DD23 | The Customers list has the column Due diligence with the badges and the day of `since`, and the filters Due diligence, Not approved and Restricted, each kept in the address and sent as "The Customers list" has it. A change of a filter opens page 1. A list with no row shows the sentence and "Clear filters". The column also has the badge "Due for review", and a fourth filter, the checkbox "Due for review" ([adviser-portal-due-diligence-review.md](adviser-portal-due-diligence-review.md) RV4; accepted 2026-12-17). |
| DD24 | For a TenantAdmin the nav item Customers shows the `totalCount` of `GET /users/customers?dueDiligenceSubmissionStatus=Submitted&pageSize=1` when it is above 0, and a folded group shows it in its sum. "Waiting for someone" has the line Due diligence first, with that count and the link `/customers?dueDiligence=Submitted`, and the sum of four counts. An Adviser has no count and no line, and the shell sends no such call for an Adviser. The count and the line are for a caller whose `compliancePermissions` is `true`, a ComplianceOfficer among them; a ComplianceOfficer has no Dashboard, so the role sees the count on the nav only ([compliance-role.md](../features/compliance-role.md) R23, R24; accepted 2026-12-17, landed 2026-12-17). |
| DD25 | On the New account form the Custodial option cannot be chosen for a Customer who is restricted or whose record is not `Approved`, with the sentence of its case and, for the second, the link to the tab. With an approved record and `"change": "Declined"` it can be chosen. On the page of a Closed Custodial account "Reopen" is replaced by the same sentence under the same condition. External is as today. For a Customer with an end of the business relationship in force the button is disabled for both custody modes, and "Reopen" of a Closed account of either mode is replaced, with the sentence of the end, which comes before these ([adviser-portal-due-diligence-file.md](adviser-portal-due-diligence-file.md) DF5; accepted 2026-12-18). |
| DD26 | The reason `CustomerRestricted` reads "Customer restricted" in the list and on the page of a bank receipt. |
| DD27 | DB1 to DB5 hold. |
| DD28 | Every call goes through the BFF `/api` prefix. No page says "verified" without a name and a day, and none says "compliant", "passed" or "cleared". |
| DD29 | The server part: due-diligence-decision R48 (S1), the prefix `/countries` (S2), and bff-adviser-portal R25 and R26 (S3), each by its tests. |

---

## Tests

The portal tests of `src/AdviserPortal` will be the executable form of the rows. Suggested places:

| Rows | Where |
| --- | --- |
| DD1, DD2 | `features/customers/CustomerDetailPage.test.tsx` and the route cases of `app/router.test.tsx` |
| DD3–DD12, DD22 | `features/dueDiligence/DueDiligenceTab.test.tsx`, with the bodies of due-diligence-decision §8.1 and due-diligence-evidence §8.1 as fixtures: a Customer with no record; in preparation and not ready; ready; submitted, read by the submitter, by another TenantAdmin and by an Adviser; approved; approved with each change; declined; restricted, read by each role |
| DD13, DD14 | `features/dueDiligence/DueDiligenceRecordForm.test.tsx` |
| DD15–DD19 | `features/dueDiligence/IdentityDocumentPages.test.tsx`: the bodies sent, the calls a page does not send when it opens, the upload with a file of each kind and one too large, the object URL made and revoked |
| DD20 | `features/dueDiligence/VerificationForm.test.tsx` |
| DD21 | `features/dueDiligence/SubmissionPage.test.tsx` |
| DD23 | `features/customers/CustomersListPage.test.tsx` |
| DD24 | `layouts/ShellLayout.test.tsx`, "nav counts", and the Dashboard test "Waiting for someone" |
| DD25 | `features/accounts/CreateAccountPage.test.tsx` and `AccountDetailPage.test.tsx` |
| DD26 | The tests of the Bank receipts pages |
| DD27 | A test that drives the tab, the forms and a copy, then reads `localStorage`, `sessionStorage`, the address and the cache of reads for the family name, the document number and a note of the fixtures |
| DD28 | A test that reads the sources of `features/dueDiligence` for the three words, as the tests of colour and width read sources |
| DD29 | Functional tests: "Server part" |

The time zone of the tests is `Pacific/Auckland`.

Do not re-prove here what the server decides: what is missing, unverified or ready; what a verification covers; who may decide; what a role may read; the mask of a number; that a read is recorded; the gate and what a restriction refuses; tenant isolation.

Not asserted by a test: how a copy looks in the dialog, and whether a PDF is drawn in a frame. The pages are looked at in a browser before the cut lands, at a wide and a narrow window, in both themes, on the rich seed in Development, which holds a record in each state, a restricted Customer and a sample copy of each document (due-diligence-decision §9.1): the tab in each state as a TenantAdmin and as an Adviser; an upload of a JPEG, a PNG and a PDF and the view of each; the form of the record with a long address; the Customers list under each filter.

### Suggested cuts

Each a failing-tests commit and then its code. Each depends only on those before it.

| Cut | What | Rows |
| --- | --- | --- |
| 1 | The server part: R48, the prefix, R25 and R26 | DD29 |
| 2 | The words and tones; the column, the mark and the filters of the Customers list | DD23, and DD22 for the list |
| 3 | The tab, read only: the status card without actions, the particulars, the relationship, the two tables, the submissions; the page of a submission | DD1–DD3, DD8, DD10, DD11, DD21 |
| 4 | The form of the record, and Edit, Submit, Return, Change the record and Discard | DD4, DD5, DD9, DD13, DD14 |
| 5 | The form and the page of a document, without files | DD15, DD16, DD19 |
| 6 | The upload and the view of a copy | DD17, DD18 |
| 7 | The form of a verification, and Withdraw | DD12, DD20 |
| 8 | The decision card | DD6, DD7 |
| 9 | The restriction | DD22 |
| 10 | The count of the nav and the line of the Dashboard | DD24 |
| 11 | The gate on the New account form and on Reopen; the label of the bank receipts; what stays in the browser | DD25–DD28 |

---

## Messages

| Situation | Message |
| --- | --- |
| No record | No due diligence record yet. |
| What is still to do | Before this record can be submitted: |
| One item of it | Family name is missing. / Date of birth is not verified. |
| The change, over the particulars | This is the change, not the approved record. The approved record is submission 1. |
| The approval that stands | Approved on 2026-12-17 14:20 by Taylor Admin (submission 1). It stands until the change is decided. |
| Evidence withdrawn | A verification that the approved record rests on was withdrawn since. Nothing is stopped by this. |
| Confirm Submit | Submit this record for a decision? It cannot be changed while it waits. |
| Confirm Change the record, approved | This starts a new submission with a copy of this one. The approved record stands until the change is approved. |
| Confirm Change the record, declined | This starts a new submission with a copy of this one. |
| Confirm Discard | What was entered in this change is not kept. |
| The submitter, on the decision card | You submitted this record. Another firm administrator decides. |
| An Adviser, in place of the decision card | A firm administrator decides on this record. |
| The record is submitted, over the verifications | The record is submitted. Return it to preparation to change its verifications. |
| No record, in the evidence | Record the particulars first. Evidence belongs to a record. |
| Under the form of the record | You can save a part and add the rest later. |
| Under the name fields | As the identity document shows it. A person with one name has it in Family name. |
| A covered particular, on the form | Changing the name or the date of birth means it has to be verified again. |
| Under the form of a document | A document cannot be changed after it is saved. To correct one, remove it and record it again. |
| A bank document | The number of a card or of an account is not recorded. |
| Before "Show number" | Showing the number is recorded with your name. |
| Before "Open" | Opening a copy is recorded with your name. |
| The upload is off | This site does not take copies of documents. Record the document here and keep the copy in your firm's own files. |
| A file of another type | It is not a JPEG, a PNG or a PDF. |
| A file too large | The file is larger than 10 MB. |
| `errors.Content` | The file is not what its type says. |
| `document_copy_unavailable` | This copy is recorded, and its file is missing or damaged. It cannot be shown. |
| A document in evidence | A verification rests on this document, so it and its copies stay. |
| Confirm Remove document | The document and its copies are removed. This cannot be undone. |
| The same number, a Customer the caller reads | The same document number is recorded for Morgan Reid. |
| The same number, elsewhere | The same document number is recorded for another customer of the firm. |
| Under the statement of a verification | The platform records your statement. It does not check whether this is enough under your firm's programme. |
| A stale record, on the form of a verification | The record changed. Check the name and the date of birth below, then save again. |
| The withdraw dialog | A withdrawn verification stays on the record and cannot be put back. |
| A discarded submission | This submission was discarded. What it held was not kept. |
| Restricted, on the tab | This customer is restricted. No new Custodial account, receipt, buy order, rebalance or transfer in is taken. Withdrawals, sell orders, transfers out and an account closure go on. |
| The same, to an Adviser | A firm administrator can lift the restriction. |
| The restrict dialog | It stops what comes in for this customer and never the way out. It cancels nothing that is under way: cancel live orders and open transfers yourself. |
| The lift dialog | A receipt that went to suspense is not matched again by itself. |
| Custodial, not approved | A Custodial account can be opened once this customer's due diligence record is approved. |
| Custodial, restricted | A Custodial account cannot be opened while this customer is restricted. |
| The Customers list, no row | No customer matches these filters. |

---

## Points confirmed

Accepted 2026-12-14 as recommended. Each point states the choice, written into the sections above, and the alternative that was not taken.

1. **Two portal specs, with the server part in this one; the ids here are `DD`.** Recommended: roadmap Q18 asks for two portal specs, and the three server changes fit in one section, as the one of the page structure cut did. Alternative: a Feature Spec for the filter and the two proxy rules, accepted before this file, as the accounts list had.
2. **The list of what waits is the Customers list with a filter, not a page of its own** (roadmap KY4 "Also decide"). Recommended: due-diligence-decision point 20 already put the state of a record on the Customer list "with two filters", so that the list is in the scope the Customers list has. A record is reached through its Customer, and a second list of the same people would need the same search, the same Adviser filter and the same paging. It adds no nav item to a nav of 24. Alternative: a page "Due diligence" with a nav item in "Customers and accounts", which gives KY7 a place for the reasons to look again; KY7 can add it when it knows its columns.
3. **A sixth tab, the second.** Recommended: due diligence is a job a reader does apart from the accounts (PS8), and for a new Customer it comes before the first Custodial account. Six is the limit of PS7, so the next view of a Customer needs a decision about the tabs. Alternatives: the last tab; a section on the tab Accounts; or the tabs Tax details and Bank accounts folded into one, which this cut does not do.
4. **A filter by the current submission** (S1). Recommended: without it "waiting for a decision" leaves out every change beside an approval, and that is most of what a firm decides after its first year. One parameter gives the list and the count in one call. Alternative: no server change, and the count and the filter name first submissions only; a change that waits is then found only on the page of its Customer.
5. **No count of records "in preparation for longer than a number of days"** (roadmap KY4 "What"). Recommended: the list shows since when a record has been in its state, and a filter lists the records in preparation. A number of days is a choice of the firm (roadmap P10), the platform has no such setting, and a constant in a page would read as a rule. KY7 brings the settings of a Tenant for the reasons to look again, and a day count belongs with them. The cost: the Customers list is ordered by name, so the oldest record is not first. Alternatives: a constant of 14 days and a second line of the panel, with a filter `since` before a day on the server; or an order of the list by `since`.
6. **The decision is a card on the tab, not a page.** Recommended: the person who approves sets a rating and writes a reason while they read the particulars and the evidence, and a page of its own would take both out of view. It is the one form of this cut that is not a page (PS8 says a form that writes is one). Decline, Return, Restrict, Lift and Withdraw are one text each and are dialogs, as Ignore and Return to payer are on a bank receipt (D37). Alternative: `…/due-diligence/decision`, with a summary of the record above the form.
7. **A count on the nav item Customers and a line in "Waiting for someone", for a TenantAdmin only.** Recommended: the panel lists the counts of the nav, and a decision waits for a TenantAdmin as an approval of a transfer does. It is a fourth call of the shell. An Adviser gets none: what an Adviser waits for (a decision) is not theirs to do, and what waits for them (a returned record) is not on the Customer item. Alternative: no count, and the line only on the Dashboard; or a count for an Adviser of their records that were declined.
8. **A document is recorded first; copies are added on its page.** Recommended: two steps that each succeed or fail alone. A form with files would write the document and then each file, and a file that fails leaves a document the form no longer shows. A document is written once, so the page of the document is where it is checked and completed. Alternative: a file control on the form, with the files sent after the 201.
9. **A copy is shown in the page, from memory, and is not downloaded** (roadmap KY4 "Also decide"). Recommended: a download writes a copy of an identity document into the Downloads folder of whoever opened it, outside every record the platform keeps, which is worse than a browser cache. A view from an object URL leaves nothing behind when the dialog closes; the server sends `no-store`, and R26 lets the browser see it. It does not stop a person from saving what they see, and nothing can. Alternative: a download only, as the server's `Content-Disposition: attachment` suggests, with the file name of the copy's id.
10. **The full number and a copy are fetched only when asked for, and the page says before that the asking is recorded.** Recommended: every call of the two routes writes a row with the person's name (due-diligence-evidence R34), so a page that fetched them to be helpful would fill the list of reads with visits. The person should know before they press. Alternative: the page of a document shows the full number when it opens, which records every visit.
11. **An upload is forwarded without the retry buffer** (S3, R25; due-diligence-evidence "Still open"). Recommended: a temporary file with a passport in it on the BFF host is what the document store was built to avoid, and the change is to one method. A refresh before the send keeps the one thing the buffer was for. Alternative: leave the buffer; the file lasts for the length of a request, and for longer only after a crash.
12. **The words of the states**, as "Words and tones" has them. Recommended: "Waiting for a decision" for `Submitted`, because it says whose turn it is, and "No record" for `None`. A restricted Customer is `attention`. Alternative: the names of the API as they are ("Submitted", "None").
13. **No help text on the pathways of the code of practice** (roadmap KY2 "Also decide"; due-diligence-evidence "Still open"). Recommended: the form says what each method records, in the words of the rule. A text that sets out which documents make up a pathway is a summary of the law on a page: it has to be read again from the code for this cut, kept current as paragraphs 1.4.3 to 1.4.5 start on 1 July 2027, and it would read as the platform's view of what is enough (roadmap P1, P9). A firm's own programme says that. Alternative: a panel beside the form with the four pathways, written from the code and dated, with a line that it is no advice.
14. **The tab shows the current submission, and says so when it is a change.** Recommended: it is what the staff read returns and what the person is working on; the approved record is one link away, on the page of its submission. Alternative: the approved submission first, with the change as a second block that marks what differs.
15. **The gate is said on the form before it is sent, and the option stays in view.** Recommended: a person who does not see "Custodial" asks where it went; one who sees it with a sentence and a link knows what to do next. The server still decides. Alternative: the form as today, with the server's `detail` after it is sent (due-diligence-decision §8.2 says that this needs no handling).
16. **The mark "Restricted" is on the Customers list and on the page of the Customer, not on the pages of an account or on the forms.** Recommended: the account item does not carry the mark, so each of those pages would read the Customer for it; they show the server's sentence, which names the action. Alternative: `restricted` on the account item, a server change, and a notice on the page of the account and on Place order before anything is typed.
17. **What stays in the browser is written as rules with a test** (DB1 to DB5). Recommended: the server proves with a test that no log holds a value of a record, and the portal's cache of reads would hold a full number for as long as the tab is open. Alternative: no rule, as for every other page.
18. **No glossary term.** Recommended: every word of these pages is a term already. Alternative: none.

### Found while writing

- **`dueDiligenceStatus=Submitted` does not list a change that waits.** A record with an approval keeps the status `Approved`, and only `change` says that something waits (due-diligence-decision R5, R42). S1 exists for this.
- **The proxy drops the response headers of `webapi`.** `ApiProxy` copies the status, the content type and the body. So the `Cache-Control: no-store`, the `Content-Disposition` and the `X-Content-Type-Options` of a copy's download (due-diligence-evidence R20) do not reach the browser through a BFF. The BFF sets `nosniff` itself (R23); R26 brings the first across; the second is not needed for a view in the page. The download of a report has the same gap for its file name, which the portal sets itself.
- **The Customer Portal BFF buffers too.** It forwards the upload route, `webapi` answers 403 to a Customer, and the body is buffered before that answer. A signed-in Customer who sends a large body to it puts a file on that host for the length of the request. It holds nothing of anyone else. The same rule R25 on that BFF would end it; it is not in this cut.
- **A TenantAdmin with no colleague cannot approve what they submitted.** The decision card says so. The firm needs an Adviser to submit, or a second TenantAdmin (due-diligence-decision R17).
- **The four-eyes rule compares two logins** ([known issue](../known-issues/four-eyes-rule-separates-accounts.md)). The card compares the signed-in person with `submittedBy` by id, as the server does.
- **The count of what waits includes what the person cannot decide.** No filter says "submitted by someone else".
- **A date typed by a person in New Zealand may be a day ahead of the UTC day.** The server allows the day after the UTC day for `verifiedOn`, an issue date and a certification date (due-diligence-evidence R25), so today's date of the browser is always taken. A date of birth is checked against the UTC day (due-diligence-records R10).
- **The submissions table needs the earlier submissions to know whether Discard is offered.** The staff read does not say whether the current submission has a decided one before it; the first page of the submissions does.
- **A firm with a renamed or removed risk rating** still shows the old name on the approvals that carry it (due-diligence-decision R25). The select offers the list of today.
- **The tenant type of the portal has no `riskRatings` yet.** The read carries it since KY3; the type gains it in this cut.
- **`customers.md` and the page contract gave a Customer page of five tabs.** PS16 and D5 were changed in place when this file was accepted.

### Found while building

- **The pages under the tab are child routes of the customer page.** The forms of the portal were pages of their own beside the customer page (`/customers/:id/edit`, `…/accounts/new`), so they showed no tabs. DD1 asks for the header and the tabs on the five pages, so they are children of `/customers/:id`, and the list of the customer page's routes is one constant (`customerPageRoutes`) that the router and the tests share.
- **A full number and a copy are fetched with `fetch`, not with the store.** The store of reads (RTK Query) would keep both for as long as the tab is open (DB2). The two recorded calls and the upload are three functions of one file; the upload sends the bytes of the file read into memory (at most the limit of the read, 10 MB), which is what every browser and the test runner send alike.
- **The country select has a choice "None".** Without it a country chosen once could not be cleared, and an address with no line and no country is `null` (DD13).
- **The decision card has its own refusals.** A 400 of an approval is shown at its field on the card; a 409 shows the conflict notice there and reads the record again, as the actions of the status card do.
- **Every write of a record re-reads the Customer list**, so the count of the nav (DD24) follows an action with no call of its own: the count is a read of the Customer list, and the writes of the record invalidate the Customer item and list, which carry the state of the record.
- **The browser's PDF viewer has its own download button.** The dialog has none (point 9); the viewer of the browser is not the portal's, and point 9 says that nothing stops a person from saving what they see.
- **Long text in the verifications table.** The state of a withdrawn verification and its note wrap, so that Withdraw stays in view; the browser look found the column cut off.
- **Tests of earlier cuts that changed with this one:** the customer page has six tabs (PS16); the shell and the Dashboard read four counts, and the Dashboard's test of its reads names the call of the Customer list; the test of the bank receipts labels has the reason `CustomerRestricted`.
- **The browser look**, 2026-12-14: Chromium, the calls answered from fixtures and not by the backend: the tab as a TenantAdmin and as an Adviser with a record submitted, with a change beside an approval and a restriction, and with no record; the form of the record with a four-line address; the form of a document and of a verification; the page of a document with the full number shown, a PNG and a PDF copy; the page of a submission; the Customers list; the New account form of a Customer not approved; at 1,400 and 420 px, in both themes.

---

## Still open

- A day count for a record in preparation, as a setting of a Tenant.
- A help text on the pathways of the code of practice.
- The mark of a restricted Customer on the page of an account and on the forms that it refuses.
- Something for an Adviser on the Dashboard: records returned to them, and records declined.
- A download of a copy.
- A print view of a submission.
- The Back Office form for the risk ratings of a firm: [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) (accepted and landed 2026-12-18).
- Rule R25 on the Customer Portal BFF. 
- The pages of KY5 to KY11 for a holder of the compliance permissions: they ask `compliancePermissions` of the current user and not the role ([compliance-role.md](../features/compliance-role.md) R24, §9; accepted 2026-12-17, landed 2026-12-17). The pages of an account and of what moved on it for a ComplianceOfficer are [adviser-portal-compliance-officer-accounts.md](adviser-portal-compliance-officer-accounts.md) (accepted 2026-12-18).
- Whether Firefox and Safari frame a PDF from an object URL under the BFF's frame policy, as Chromium does.
- The notice under a restricted Customer (DD22) still reads "A firm administrator can lift the restriction." for a caller without the compliance permissions, while the server's detail of `customer_restricted` now says "The firm can lift the restriction." ([compliance-role.md](../features/compliance-role.md) R20, "Found while building"). No rule names the portal's sentence.

---

## Changes to other docs

Made when this file was accepted (2026-12-14). Each doc is changed in place, and each changed rule said that it is accepted and not landed; since the cut landed (2026-12-14) they say that it landed. The rows marked "with the code" changed when the cut landed.

| Doc | Change |
| --- | --- |
| [adviser-portal-page-structure.md](adviser-portal-page-structure.md) | Routes: the six routes. PS16: the tab Due diligence, second of six. History row |
| [adviser-portal-dashboard.md](adviser-portal-dashboard.md) | Routes. D5: six tabs. D17, D21: the Custodial option for a Customer who is restricted or not approved (DD25); D33 is unchanged. D34: the label of `CustomerRestricted` (DD26), which D35 shows by the same function. A section "Due diligence pages" that points here. History row |
| [adviser-portal-dashboard-work-first.md](adviser-portal-dashboard-work-first.md) | "Waiting for someone": the line Due diligence, first; four counts. WF6, WF7, WF8, WF15. A new section, History |
| [adviser-portal-nav-groups.md](adviser-portal-nav-groups.md) | "Groups": the count of Customers, for a TenantAdmin. "Counts" and NG7: four calls. History row |
| [adviser-portal-page-pass.md](adviser-portal-page-pass.md) | "Tones", People and accounts: the states of a due diligence record and the mark Restricted |
| [adviser-portal.md](adviser-portal.md) | Cut C, the Customers list: the column, the mark and the filters, with a pointer here |
| [README.md](README.md) | The row of this file: accepted, not landed |
| [features/due-diligence-decision.md](../features/due-diligence-decision.md) | A new rule R48 (S1), with R42, §8 and §8.2 pointing to it. §9: the staff pages are this file, and the label of `CustomerRestricted`. "Still open": the pages and the labels leave it. A new section, History |
| [features/customers.md](../features/customers.md) | R18 and §8.2: `dueDiligenceSubmissionStatus`. History row |
| [features/due-diligence-records.md](../features/due-diligence-records.md), [features/due-diligence-evidence.md](../features/due-diligence-evidence.md) | §9: the staff pages are this file. "Still open": the pages and the buffer of the Adviser Portal BFF leave it; the help text on the pathways stays. History rows |
| [features/bff-adviser-portal.md](../features/bff-adviser-portal.md) | §8.3, the table R20 points to: the prefix `/countries`; the `/users` row names the pages. New rules R25 and R26 (S3). History row |
| [features/bff-customer-portal.md](../features/bff-customer-portal.md) | A History row: R25, R26 and the prefix are not this BFF's |
| [features/instrument-tax-attributes.md](../features/instrument-tax-attributes.md) | R6: a portal page calls `GET /countries` |
| [features/tenants.md](../features/tenants.md) | The risk ratings: the decision card of the Adviser Portal reads them |
| [api-design.md](../api-design.md) | §7.4: the parameter. Change log |
| [kyc-roadmap.md](../roadmaps/kyc-roadmap.md) | KY4 and §9 step 4: accepted, for this portal. §8: Q13 is written as rules, for the staff. With the code: §1.1 and §3, a page shows the record |
| [glossary.md](../glossary.md) | "Waiting for someone": four counts. "Due diligence status": the words a page shows |
| [docs/README.md](../README.md), [function-plan.md](../function-plan.md), [features/README.md](../features/README.md) | "Current work" names this file as open; the roadmap row; §7, the row "KYC / AML"; the paragraph on the roadmap |

---

## Where the code and its tests are

| Part | Code | Tests |
| --- | --- | --- |
| S1, the filter by the current submission (due-diligence-decision R48) | `src/Application/Users/Queries/GetCustomers/GetCustomers.cs`, `src/Application/Users/CustomerStates.cs`, `src/Web/Endpoints/Customers.cs` | functional `Users/Customers/CustomerDueDiligenceStateTests.cs` |
| S2, the prefix `/countries`; S3, R25 and R26 | `src/BffAdviserPortal/ApiProxy.cs` | functional `Bff/BffApiTests.cs` (`Session_ProxiesCountries`), `Bff/BffFileBodyTests.cs` |
| The calls and the words | `src/AdviserPortal/src/features/dueDiligence/dueDiligenceApi.ts`, `dueDiligenceLabels.ts`, `documentFiles.ts`, `problems.tsx`; `features/countries/countriesApi.ts` | the files below |
| The Customers list (DD23, DD22) | `features/customers/CustomersListPage.tsx`, `customersApi.ts` | `features/customers/CustomersListPage.test.tsx` |
| The tab, the six tabs, the submission page (DD1 to DD5, DD8 to DD12, DD21) | `features/dueDiligence/DueDiligenceTab.tsx`, `dueDiligenceParts.tsx`, `SubmissionPage.tsx`, `TextDialog.tsx`; `features/customers/CustomerDetailPage.tsx`, `customerPageRoutes.tsx`; `app/router.tsx` | `features/dueDiligence/DueDiligenceTab.test.tsx`, `DueDiligenceActions.test.tsx`, `SubmissionPage.test.tsx`; `features/customers/CustomerDetailPage.test.tsx` |
| The form of the record (DD13, DD14) | `features/dueDiligence/DueDiligenceRecordForm.tsx` | `DueDiligenceRecordForm.test.tsx` |
| A document, its copies (DD15 to DD19) | `IdentityDocumentForm.tsx`, `IdentityDocumentPage.tsx`, `CopyUpload.tsx`, `CopyViewer.tsx` | `IdentityDocumentPages.test.tsx` |
| A verification (DD12, DD20) | `VerificationForm.tsx` | `VerificationForm.test.tsx` |
| The decision card (DD6, DD7) | `DecisionCard.tsx`; `shared/types/tenant.ts` (`riskRatings`) | `DecisionCard.test.tsx` |
| The restriction (DD22) | `RestrictionSection.tsx`; the badge in `features/customers/CustomerDetailPage.tsx` | `Restriction.test.tsx` |
| The count and the line (DD24) | `layouts/navGroups.ts`, `navCounts.ts`, `ShellLayout.tsx`; `features/dashboard/WaitingPanel.tsx`; `features/session/roles.ts` | `layouts/ShellLayout.test.tsx`, `features/dashboard/DashboardPage.test.tsx` |
| The gate (DD25), the label (DD26) | `features/dueDiligence/CustodialGate.tsx`; `features/accounts/CreateAccountPage.tsx`, `AccountDetailPage.tsx`; `features/statementLines/statementLineLabels.ts` | `features/dueDiligence/CustodialGate.test.tsx`; `features/statementLines/StatementLines.test.tsx` |
| What stays in the browser, the words (DD27, DD28) | — | `features/dueDiligence/DueDiligenceBrowser.test.tsx`, `dueDiligenceWords.test.ts` |

The portal paths are under `src/AdviserPortal/src/`. The fixtures of the portal tests are `src/AdviserPortal/src/test/dueDiligence.tsx`.

---

## History

What changed in this file after it landed. The text of each change is in git.

| Date | With | Section |
| --- | --- | --- |
| 2026-12-17 | [compliance-role.md](../features/compliance-role.md) | DD1, DD2, DD6 to DD8, DD19, DD21, DD22, DD24: the role ComplianceOfficer on the tab, and `compliancePermissions` where a rule said TenantAdmin; the two sentences of DD7. "Still open". Accepted, not landed |
| 2026-12-17 | [compliance-role.md](../features/compliance-role.md) | The row above landed as written. The notice under a restricted Customer (DD22) still reads "A firm administrator can lift the restriction." for a caller without the compliance permissions, while the server's detail of `customer_restricted` now names the firm; no rule names the portal's sentence, so it was not changed, and it is still open. No rule changed |
| 2026-12-17 | [due-diligence-reliance.md](../features/due-diligence-reliance.md) | DD11: a method the page does not know is printed by its name. "Still open": the pages of reliance. No page changed. Accepted, not landed |
| 2026-12-17 | [due-diligence-reliance.md](../features/due-diligence-reliance.md) | The row above landed as written. No rule changed |
| 2026-12-17 | [adviser-portal-due-diligence-enhanced.md](adviser-portal-due-diligence-enhanced.md) | "Words and tones": the level `Enhanced`, the new names of `missing` and `unverified`, the supporting documents. DD3, DD4, DD6, DD8, DD10, DD11, DD13, DD15, DD20, DD21: a clause each that points to the rows ED. "Still open": the pages of the enhanced level leave it. Accepted, not landed |
| 2026-12-17 | [adviser-portal-due-diligence-enhanced.md](adviser-portal-due-diligence-enhanced.md) | The row above landed as written. The blocks Relationship wrap their texts between words, the source of funds and the purpose among them. No rule changed |
| 2026-12-17 | [adviser-portal-due-diligence-screening.md](adviser-portal-due-diligence-screening.md) | DD3, DD6, DD8, DD21: a clause each that points to the rows SC. "Still open": the pages of the screening leave it. Accepted, not landed |
| 2026-12-17 | [adviser-portal-due-diligence-screening.md](adviser-portal-due-diligence-screening.md) | The row above landed as written. The section Restriction has the anchor `#restriction`. No rule changed |
| 2026-12-17 | [adviser-portal-due-diligence-review.md](adviser-portal-due-diligence-review.md) | DD3, DD6, DD21, DD23: a clause each that points to the rows RV. "Still open": the pages of the review and "a page of its own for the list" leave it. Accepted, not landed |
| 2026-12-18 | [adviser-portal-due-diligence-review.md](adviser-portal-due-diligence-review.md) | The clauses of DD3, DD6, DD21 and DD23 landed as written. No rule changed |
| 2026-12-18 | [adviser-portal-due-diligence-entities.md](adviser-portal-due-diligence-entities.md) | DD4, DD10, DD11, DD13, DD15, DD20, DD21: a clause each that points to the rows EN. "Still open": the pages of a company and a trust leave it. Accepted, not landed |
| 2026-12-18 | [adviser-portal-due-diligence-entities.md](adviser-portal-due-diligence-entities.md) | The clauses of DD4, DD10, DD11, DD13, DD15, DD20 and DD21 landed as written. No rule changed |
| 2026-12-18 | [adviser-portal-due-diligence-identity-checks.md](adviser-portal-due-diligence-identity-checks.md) | DD6, DD11, DD12, DD19, DD20, DD21: a clause each that points to the rows IC. "Still open": the pages of the identity checks leave it. Accepted, not landed |
| 2026-12-18 | [adviser-portal-due-diligence-identity-checks.md](adviser-portal-due-diligence-identity-checks.md) | The clauses of DD6, DD11, DD12, DD19, DD20 and DD21 landed as written. No rule changed |
| 2026-12-18 | [adviser-portal-account-monitoring.md](adviser-portal-account-monitoring.md) | DD2, DD10: a clause each that points to the rows AM. "Still open": the pages of account monitoring leave it. Accepted, not landed |
| 2026-12-18 | [adviser-portal-account-monitoring.md](adviser-portal-account-monitoring.md) | DD10: the account activity follows the block Level of due diligence. The clauses of DD2 and DD10 landed. No other rule changed |
| 2026-12-18 | [adviser-portal-due-diligence-file.md](adviser-portal-due-diligence-file.md) | DD1, DD2, DD25: a clause each that points to the rows DF. "Still open": the pages of the file and of the end leave it, and the whole file leaves the line of a download. Accepted, not landed |
| 2026-12-18 | [adviser-portal-due-diligence-file.md](adviser-portal-due-diligence-file.md) | The clauses of DD1, DD2 and DD25 landed as written. No rule changed |
| 2026-12-18 | [adviser-portal-due-diligence-reliance.md](adviser-portal-due-diligence-reliance.md) | DD6, DD11, DD20: a clause each that points to the rows RL; DD11 no longer prints "Reliance" by its name. "Still open": the pages of reliance leave it. Accepted, not landed |
| 2026-12-18 | [adviser-portal-due-diligence-reliance.md](adviser-portal-due-diligence-reliance.md) | The clauses of DD6, DD11 and DD20 landed as written. No rule changed |
| 2026-12-18 | [adviser-portal-compliance-officer-accounts.md](adviser-portal-compliance-officer-accounts.md) | DD1: the customer page of a ComplianceOfficer has three tabs. "Still open": the pages of an account for the role leave it. Accepted, not landed |
| 2026-12-18 | [adviser-portal-compliance-officer-accounts.md](adviser-portal-compliance-officer-accounts.md) | The clause of DD1 landed as written. No rule changed |
| 2026-12-18 | [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) | "Out" and "Still open": the Back Office form is that file. No rule changed. Accepted, not landed |
| 2026-12-18 | [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) | The row above landed as written. No rule changed |
