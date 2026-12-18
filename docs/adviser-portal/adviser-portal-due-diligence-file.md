---
title: Adviser Portal — Due diligence file and end of relationship pages
status: accepted
language: en
created: 2026-12-17
updated: 2026-12-18
related:
  - README.md
  - frontend-conventions.md
  - adviser-portal-due-diligence.md
  - adviser-portal-due-diligence-reliance.md
  - adviser-portal-dashboard.md
  - adviser-portal-page-structure.md
  - adviser-portal-page-pass.md
  - adviser-portal-reports.md
  - ../roadmaps/kyc-roadmap.md
  - ../features/due-diligence-file-and-register.md
  - ../features/due-diligence-evidence.md
  - ../features/accounts.md
  - ../features/customers.md
  - ../features/compliance-role.md
  - ../features/bff-adviser-portal.md
  - ../glossary.md
---

# Adviser Portal — Due diligence file and end of relationship pages

Portal cut for the due diligence file of a Customer and for the end of a business relationship. It is the seventh of the nine portal specs of [kyc-roadmap.md](../roadmaps/kyc-roadmap.md) §9.2, and it draws what roadmap item **KY11** left without a page. It consumes [features/due-diligence-file-and-register.md](../features/due-diligence-file-and-register.md), accepted 2026-12-16 and landed 2026-12-17. Backend contracts live in that Feature Spec. This file owns the page scope, the field bindings, the words and the acceptance rows `DF` in the Adviser Portal. The Due Diligence Register has its form on `/reports` already (adviser-portal-reports D132).

Since KY11 a file is made and an end is stated over the API only. A Customer with an end in force shows nothing on the customer page, and the New account form sends its request and shows the server's refusal.

**No server change.** No route, prefix, table, permission or problem code.

**Status is `accepted`** (2026-12-18), and it landed on 2026-12-18. The nine points of "Points confirmed" were confirmed as recommended on 2026-12-18, and the changes of "Changes to other docs" were made when it was accepted. No mockup was drawn for it: the pages are looked at in a browser before the cut lands ("Tests").

No page of this cut says that a record "must be destroyed" on a day, or that a file "is complete for" a law (due-diligence-file-and-register R9; roadmap P9). A page shows the keep-until day as the platform works it out, and says what a file holds and does not hold.

Backend prerequisites (landed):

- `relationship` on the Customer item and list (due-diligence-file-and-register R10).
- `POST` and `GET /users/customers/{customerId}/relationship-ends`, and `POST …/relationship-ends/{id}/withdraw` (R5, R6, R10).
- The problem code `business_relationship_ended` on `POST /accounts` and `POST /accounts/{id}/reopen` (R7).
- `POST /users/customers/{customerId}/due-diligence/file` and `GET …/due-diligence/file/exports` (R15 to R17).
- `recordKeeping` on the tenant item (R11).

Session stays the BFF cookie. All calls go through `/api`.

---

## Current slice

**In**

- In the header of the customer page and on the Customers list: that the business relationship ended, with the day and the keep-until day.
- On the tab Due diligence: a section for the end of the relationship, with its history, and for a TenantAdmin the actions to record an end and to withdraw one.
- On the New account form and on the page of a Closed account: the sentence of `business_relationship_ended`, before anything is sent.
- On the tab Due diligence, for a holder of the compliance permissions: "Make the file", with its reason and the choice of copies, the download, and the list of the files made.

**Out**

- The record keeping settings of a Tenant. A SystemAdmin writes them; the Back Office form is [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) (accepted and landed 2026-12-18).
- A filter of the Customers list by an ended relationship. The list takes none (R10).
- "Overdue for review" on a page. The file and the register print it (R13).
- Removing anything on or after the keep-until day. Candidate KY16.
- A view of a file in the page. A file is made to be handed to someone outside the firm (point 3).
- The Customer Portal. A Customer reads nothing of this (R54).

---

## Routes

No new route. Pages that change:

| Path | Who | Change |
| --- | --- | --- |
| `/customers/:id` and its tabs | as today | The line of the header |
| `/customers/:id/due-diligence` | as today | The sections "End of the business relationship" and "Due diligence file" |
| `/customers` | as today | The mark |
| `/customers/:id/accounts/new`, `/accounts/:id` | as today | The sentence in the place of the form's button, and of "Reopen" |

Three gates, and none asks for the same thing:

| Thing | Who | Asked how |
| --- | --- | --- |
| The line of the header, the mark of the list, the sentence on the forms | Everyone who reads the Customer | The Customer item carries `relationship` for every reader (R10) |
| The history of the ends | A TenantAdmin and a ComplianceOfficer | The gate "may this caller read the whole firm", as "Who read this" has (compliance-role R10, R24) |
| Recording and withdrawing an end | A TenantAdmin, in every Tenant | The role: the two writes take `customers.manage` and are no compliance permission (R1) |
| The file and the files made | A holder of the compliance permissions | `compliancePermissions` of the current user (compliance-role R24) |

---

## Calls

`C` stands for `/users/customers/{customerId}`.

| Call | When | Notes |
| --- | --- | --- |
| `GET /users/customers/{id}`, `GET /users/customers` | As today | `relationship` |
| `GET C/relationship-ends?page=&pageSize=20` | The tab Due diligence, for a TenantAdmin and a ComplianceOfficer | Newest first. An Adviser sends no such call |
| `POST C/relationship-ends` | "Record the end of the relationship" | `{ endedOn, note }` |
| `POST C/relationship-ends/{id}/withdraw` | "Withdraw" | `{ note }` |
| `GET C/due-diligence/file/exports?page=&pageSize=20` | The tab, for a holder of the compliance permissions | Newest first |
| `POST C/due-diligence/file` | "Make the file" | `{ copies, reason }`. The answer is the bytes of a PDF or of an archive |
| `GET /accounts?customerId=&status=Open&pageSize=1` | The dialog of an end, when it opens | Whether an account is open, said before the form is sent |

The answer of `POST C/due-diligence/file` is not kept by the portal's cache of reads. It is fetched by a call of its own, as a copy of a document is (DB2 of [adviser-portal-due-diligence.md](adviser-portal-due-diligence.md)).

---

## Words and tones

| Value | Word | Tone | Why this tone |
| --- | --- | --- | --- |
| `relationship` not `null` | Relationship ended | `neutral` | A statement of the firm. Nothing waits for anyone |
| An end with `withdrawn` `null` | In force | `neutral` | |
| An end with `withdrawn` not `null` | Withdrawn | `neutral` | |
| A file made, `form` `Whole` | The whole file | | |
| A file made, `form` `Reliance` | For another firm | | |

- `endedOn` and `keepUntil` are days and are shown as they are. `recordedAt`, `madeAt` and a withdrawal's `at` are instants.
- The keep-until day always reads "Records kept until <day>". No page says "delete", "destroy" or "expires".

---

## The end of a business relationship

### In the header and on the list

- **The header of the customer page**, on every tab, for a Customer whose `relationship` is not `null`: the badge "Relationship ended" beside the status, and under the line of the email: "The business relationship ended on <endedOn>. Records kept until <keepUntil>."
- **The Customers list**: the badge "Relationship ended" after the status badge. No day, and no filter.
- A Customer whose end was withdrawn has `relationship` `null` and shows neither.

### The section

A section "End of the business relationship" on the tab Due diligence, after Restriction.

**Everyone** who reads the tab sees, when `relationship` is not `null`: "The business relationship ended on <endedOn>. Records kept until <keepUntil>. No account is opened or reopened for this customer while this stands." With `relationship` `null` an Adviser sees no section.

**A TenantAdmin and a ComplianceOfficer** also see the ends of the Customer, from `GET …/relationship-ends`, newest first, with the pager:

| Column | From |
| --- | --- |
| Ended on | `endedOn` |
| State | "In force" or "Withdrawn" |
| Recorded | `recordedBy`, `recordedAt` |
| Note | `note` |
| Withdrawn | `withdrawn`: by whom, when, and the note |

Under the table: "The keep-until day is the day of the end plus <retentionYears> years, the number your firm set. It is the last day of the time your firm keeps these records for. Nothing happens on it: the platform removes nothing." The number is `recordKeeping.retentionYears` of the tenant item.

With no end: "No end of the business relationship is recorded."

**A TenantAdmin** has two actions.

- **"Record the end of the relationship"**, when no end is in force. It opens a dialog.
  - "Ended on", a date input, required, empty when the dialog opens. "The day the customer stopped being a customer of your firm."
  - "Note", a text area, required, at most 1,000 characters. "How the relationship ended."
  - Over the buttons: "While an end is in force no account is opened or reopened for this customer. It disables nobody: the customer can still sign in. It can be withdrawn." (R7, R8).
  - **An open account.** When the dialog opens it reads `GET /accounts?customerId=&status=Open&pageSize=1`. With a `totalCount` above 0 the fields are not shown, and in their place: "This customer has an open account. Close every account before you record the end of the relationship.", with a link to the tab Accounts. The server still decides: a 400 `errors.Accounts` shows its sentence.
  - It sends `{ endedOn, note }`. A 400 is at its field (`errors.EndedOn`, `errors.Note`); `errors.Status` shows the server's sentence and reads the section again.
- **"Withdraw"**, on the end in force. It opens a dialog with a required note, at most 1,000 characters, and: "Use this to correct a wrong day, or when the customer comes back. The end stays on the record as withdrawn. The customer then has no keep-until day." (R6). It sends `{ note }`.
- After either, the page reads the Customer item and the ends again.
- A ComplianceOfficer sees the table and neither action, and under the table: "A firm administrator records and withdraws an end."

---

## No account while an end is in force

The server refuses with `business_relationship_ended` (R7). The pages say so before they send, from the Customer item, as they do for the gate of KY3 (DD25).

- **The New account form** (`/customers/:id/accounts/new`). For a Customer whose `relationship` is not `null`, the button "Create account" is disabled, for both custody modes, and over it is: "An account can be opened once the end of the business relationship is withdrawn." For a TenantAdmin the sentence has a link "End of the business relationship" to the section of the tab.
- This sentence is shown before those of DD25: the server checks the end first (R7).
- **The page of a Closed account** (`/accounts/:id`), Custodial or External. "Reopen" is not shown for a Customer whose `relationship` is not `null`, and the same sentence is in its place. The page reads the Customer item for every Closed account; until now it read it for a Closed Custodial account only.
- A refusal that still comes is shown as its `detail`, as every problem is.

---

## The due diligence file

A section "Due diligence file" on the tab Due diligence, after "End of the business relationship", for a holder of the compliance permissions. Every other caller sees no section and sends no call of it.

The section has a second button, "Make a file for another firm", after "Make the file": the reliance file, with its dialog and its download, drawn in [adviser-portal-due-diligence-reliance.md](adviser-portal-due-diligence-reliance.md) ("Make a file for another firm", RL12; accepted 2026-12-18). A row of a reliance file in "Files made" is drawn by this cut, since the read returns it.

### Make the file

A button "Make the file". It is shown for every Customer, with or without a record (R3). It opens a dialog.

| Field | Control | Sent as |
| --- | --- | --- |
| Reason | An input of the width `long`, required, at most 500 characters. "For whom the file is made, or why." | `reason` |
| With the copies of the documents | A checkbox, not ticked | `copies` |

Three sentences over the buttons:

- "The file holds everything your firm holds about this customer for due diligence: every submission, rating, hit, review, restriction and alert. It holds no suspicion record and no full document number." (R14, R19).
- "The platform keeps no file. It records that you made one, when and why." (R17).
- While the checkbox is ticked: "The file is then an archive with each copy beside it. Putting a copy in is recorded as a read of that copy, with your name." (R16). On a host whose `upload.enabled` of the evidence read is `false`, in the place of the checkbox: "This site holds no copies of documents."

**The download.**

- "Make the file" sends `POST C/due-diligence/file` with `fetch`, with `cache: "no-store"`, and reads the answer into memory.
- While it waits the dialog shows "Making the file…" and its buttons are disabled. A file is made in the request and may take some seconds.
- The portal then saves the bytes through the browser: an object URL, and a link with the file name `due-diligence-file-{customerId}-{yyyyMMdd}`, the id of the Customer and the UTC day, with `.pdf` or `.zip` by the content type of the answer. The name holds no name of a person. The portal sets it because the BFF's proxy passes no `Content-Disposition` (adviser-portal-due-diligence, "Found while writing").
- The object URL is revoked when the save has started, and the bytes are dropped. The portal shows no file in the page.
- The dialog then reads: "The file was made. It is in your browser's downloads. It is now outside the platform: keep it and hand it on as your firm's rules say."
- A 400 `errors.Reason` is at the field. A 400 `errors.Copies` shows the server's sentence, which says to make the file without copies when the copies are too large for one archive (R16). Any other failure reads "The file was not made." with the `detail`; nothing was recorded unless the list below shows a row.
- After the dialog closes the page reads the files made again.

### Files made

A table from `GET …/file/exports`, newest first, with the pager.

| Column | From | Notes |
| --- | --- | --- |
| Made | `madeAt`, `madeBy` | The instant and the name |
| File | `form`, `arrangement`, `requestedOn` | "The whole file"; or "For another firm: <firmName>", and "asked for on <requestedOn>" when it is not `null` |
| Reason | `reason` | |
| Copies | `copies`, `copiesIncluded`, `copiesMissing` | "Without copies"; or "<n> copies"; and "<m> could not be read" when `copiesMissing` is above 0 |

- Under the table: "A row says that the platform made a file. It does not say that the file was received."
- With no row: "No file was made for this customer."

---

## Acceptance (DF)

| ID | Behaviour |
| --- | --- |
| DF1 | A Customer whose `relationship` is not `null` has the badge "Relationship ended" in the header of the customer page on every tab and in the Customers list, and the header has the line with `endedOn` and `keepUntil`. With `relationship` `null` neither is shown. |
| DF2 | The tab Due diligence shows the sentence of an end in force to everyone who reads it. A TenantAdmin and a ComplianceOfficer see the table of the ends from `GET …/relationship-ends`, with the sentence of the keep-until day and the `retentionYears` of the tenant item; an Adviser sends no such call and sees no table. |
| DF3 | A TenantAdmin sees "Record the end of the relationship" when no end is in force, also in a Tenant that reserves compliance. The dialog reads whether an account is open: with one, it shows the sentence and no field; with none, the two fields and the sentence, and it sends `{ endedOn, note }`. The date is empty when the dialog opens. |
| DF4 | A TenantAdmin sees "Withdraw" on the end in force, which asks for a note and sends `{ note }`. After either action the Customer item and the ends are read again. A ComplianceOfficer sees neither action and the sentence. |
| DF5 | On the New account form of a Customer with an end in force the button is disabled for both custody modes, with the sentence, which is shown before those of DD25. On the page of a Closed account of such a Customer, Custodial or External, "Reopen" is replaced by the sentence. |
| DF6 | A caller whose `compliancePermissions` is `true` sees the section "Due diligence file" with "Make the file" and the files made. Every other caller, a TenantAdmin of a Tenant that reserves compliance among them, sees no section and sends neither call. |
| DF7 | The dialog asks for a reason and offers the copies, shows its sentences, and sends `{ copies, reason }` with `fetch` and `cache: "no-store"`. On a host with the upload off it shows the sentence in the place of the checkbox and sends `copies` `false`. |
| DF8 | The answer is saved through the browser under `due-diligence-file-{customerId}-{yyyyMMdd}` with `.pdf` or `.zip` by its content type; the object URL is revoked; the bytes are in no store of the portal and are not shown in the page. The dialog then shows the sentence of a file made. |
| DF9 | A 400 `errors.Reason` is at its field; `errors.Copies` shows the server's sentence. While the call waits the buttons are disabled. |
| DF10 | The table "Files made" lists the rows with the columns of its section, a row of the form `Reliance` with the firm and the day it asked. It is read again after a file is made. |
| DF11 | No page says "delete", "destroy" or "expires" of a record, and the keep-until day reads "Records kept until". |
| DF12 | DB1 to DB5 of [adviser-portal-due-diligence.md](adviser-portal-due-diligence.md) hold for the note of an end, the reason of a file and the bytes of a file. |

---

## Tests

The portal tests of `src/AdviserPortal` will be the executable form of the rows. Suggested places:

| Rows | Where |
| --- | --- |
| DF1 | `features/customers/CustomerDetailPage.test.tsx` and `CustomersListPage.test.tsx` |
| DF2–DF4 | `features/dueDiligence/RelationshipEnd.test.tsx`, as a TenantAdmin, as a TenantAdmin of a Tenant that reserves compliance, as a ComplianceOfficer and as an Adviser |
| DF5 | `features/accounts/CreateAccountPage.test.tsx` and `AccountDetailPage.test.tsx` |
| DF6–DF10 | `features/dueDiligence/DueDiligenceFile.test.tsx`: the body sent, the object URL made and revoked, the file name, the two refusals, the table |
| DF11 | `dueDiligenceWords.test.ts` |
| DF12 | `DueDiligenceBrowser.test.tsx` |

Do not re-prove here what the server decides: when an end may be stated, the keep-until day, what a file prints, which copies an archive holds, that a making is recorded.

The pages are looked at in a browser before the cut lands, at a wide and a narrow window, in both themes, on the rich seed, which holds a Customer with an end in force and one whose end was withdrawn (due-diligence-file-and-register §9.1): the header and the section as each role; the two dialogs; the New account form of that Customer; "Make the file" without copies and, on a host with the upload on, with them, and the file opened from the downloads.

### Suggested cuts

Each a failing-tests commit and then its code. Each depends only on those before it.

| Cut | What | Rows |
| --- | --- | --- |
| 1 | The words; the badge and the line of the header, the mark of the list, the sentence of the section | DF1, DF2 |
| 2 | The table of the ends; "Record the end of the relationship" and "Withdraw" | DF2–DF4 |
| 3 | The sentence on the New account form and on the page of a Closed account | DF5 |
| 4 | "Make the file" and the download | DF6–DF9 |
| 5 | The files made; the words, what stays in the browser | DF10–DF12 |

---

## Messages

| Situation | Message |
| --- | --- |
| The header | The business relationship ended on 2027-08-14. Records kept until 2032-08-14. |
| The section, an end in force | The business relationship ended on 2027-08-14. Records kept until 2032-08-14. No account is opened or reopened for this customer while this stands. |
| Under the table of the ends | The keep-until day is the day of the end plus 5 years, the number your firm set. It is the last day of the time your firm keeps these records for. Nothing happens on it: the platform removes nothing. |
| No end | No end of the business relationship is recorded. |
| The dialog of an end | While an end is in force no account is opened or reopened for this customer. It disables nobody: the customer can still sign in. It can be withdrawn. |
| An open account | This customer has an open account. Close every account before you record the end of the relationship. |
| The dialog of a withdrawal | Use this to correct a wrong day, or when the customer comes back. The end stays on the record as withdrawn. The customer then has no keep-until day. |
| A ComplianceOfficer, under the table | A firm administrator records and withdraws an end. |
| No account | An account can be opened once the end of the business relationship is withdrawn. |
| What a file holds | The file holds everything your firm holds about this customer for due diligence: every submission, rating, hit, review, restriction and alert. It holds no suspicion record and no full document number. |
| What is recorded | The platform keeps no file. It records that you made one, when and why. |
| With copies | The file is then an archive with each copy beside it. Putting a copy in is recorded as a read of that copy, with your name. |
| The upload is off | This site holds no copies of documents. |
| While it is made | Making the file… |
| A file made | The file was made. It is in your browser's downloads. It is now outside the platform: keep it and hand it on as your firm's rules say. |
| A failure | The file was not made. |
| Under the files made | A row says that the platform made a file. It does not say that the file was received. |
| No file | No file was made for this customer. |

---

## Points confirmed

Each point states the recommendation, which the sections above are written by, and the alternative. All nine were confirmed as recommended on 2026-12-18.

1. **The end of a relationship is a line in the header and a section of the tab Due diligence; the two actions are in the section.** Recommended: the header says what the Customer is on every tab, as "Restricted" does, and the Customer item carries the fact for every reader. The history has notes that only two roles read, and the actions belong beside it, as "Restrict" and "Lift" are beside the restrictions. due-diligence-file-and-register §9 put the actions in the header; a third and a fourth button there, shown for every Customer of whom most never leave, is noise. Alternative: "Record the end of the relationship" in the header beside "Disable".
2. **The dialog of an end says that an account is open before the form is sent.** Recommended: the server refuses an end while an account is open (R5), and a person who has typed a note should not learn it after. It is one call of one row. Alternative: the form as it is, with the server's sentence.
3. **A file is saved to the person's disk and is not shown in the page.** Recommended: a copy of a document is viewed and not downloaded, because nobody outside needs it (adviser-portal-due-diligence point 9). A file is the opposite: it is made to be handed to an auditor or a supervisor, and its making is recorded with a reason. The dialog says that the file is then outside the platform. Alternative: a view in the page with a "Save" button, which shows a document of forty pages in a dialog first.
4. **The portal sets the file name.** Recommended: the proxy of the BFF passes the status, the content type, `Cache-Control` and the body, and no `Content-Disposition`. The name is the server's own pattern, built from the id and the day. Alternative: a rule of the proxy that passes `Content-Disposition`, a server change for one header.
5. **"Make the file" is a dialog, not a page.** Recommended: it is one text and one checkbox, and what it makes is not a row the person then works on. Alternative: a page `…/due-diligence/file`, with the files made under the form.
6. **A row of a reliance file is drawn by this cut.** Recommended: the read returns the rows of both forms since KY14, and a list that left some out would say that fewer files left the firm than did. The button that makes one comes with its own cut. Alternative: this cut after the cut of reliance.
7. **The mark on the Customers list has no day and no filter.** Recommended: the list takes no filter by it (R10), and the day is on the page of the Customer. Alternative: "ended <day>" under the badge, in a column that already holds two badges.
8. **A TenantAdmin of a Tenant that reserves compliance records an end and makes no file.** Recommended: that is what the two permissions say (R1; compliance-role R10), and the three gates of "Routes" write it down so that no page asks one question for both.
9. **No glossary term.** Recommended: due diligence file, end of the business relationship and keep-until day are terms since KY11.

### Found while writing

- **Two roles read the history of the ends and one writes it.** A ComplianceOfficer reads the ends with `due-diligence.manage` and holds no `customers.manage`; a TenantAdmin of a Tenant that reserves compliance holds `customers.manage` and no compliance permission.
- **The page of a Closed External account reads the Customer item now.** DD25 read it for a Closed Custodial account only; an end refuses a reopen of both custody modes.
- **`keepUntil` follows the setting of the moment** (R9). A change of `retentionYears` changes the day on the next read, and the sentence under the table prints the number of the tenant item, which the shell reloads with the page.
- **A file that was made and not received stays recorded** (R17). The sentence under the table says what a row means.
- **An archive on a host with the upload off holds no copy**, or the copies of the time before. The dialog does not offer it there, by the `upload.enabled` the tab already reads.
- **The largest answer the portal holds in memory is an archive of up to 200 MiB**, the default of the host's limit (R16). The bytes are dropped once the save has started.

---

### Found while building

- **The sentence of an end on the New account form is over the button**, and while an end is in force the sentences of DD25 are not shown. A TenantAdmin gets the link "End of the business relationship" to the section, which has the anchor `#relationship-end`; every other caller gets the sentence alone. In the place of "Reopen" the sentence stands where the sentence of DD25 stands.
- **The page of an account reads the Customer item for every Closed account.** The test of DD25 that said an External account reads none now says that it does.
- **The dialog of an end waits for the read of an open account** before it shows its fields; with an open account it offers no button to send.
- **The file is fetched by a function of `documentFiles.ts`**, beside the calls of a copy, with `cache: "no-store"` and the request header of a write. Its refusal carries the errors by key: `errors.Reason` and `errors.Copies` are shown at their place, and every other refusal reads "The file was not made." with the detail. The files made are read again when the dialog closes.
- **The page of the customer kept the formatting of the code base.** A formatter with no project config had reformatted it with "Tell the firm" ([adviser-portal-account-monitoring.md](adviser-portal-account-monitoring.md)); this cut put it back, with that button kept.
- **The words test of the due diligence pages** refused a comment that named the set of permissions by a word it keeps out; the comments say "the set of permissions". DF11 allows the column "Expires" of a document, which is the expiry of the document and not of a record.
- **The guard tests of DF11 and DF12 held from the start.**
- **In the browser**, at 1400 and 420 px in both themes with the calls answered from fixtures and not by the backend: nothing needed a change.

---

## Where the code and its tests are

The paths are under `src/AdviserPortal/src/`. The fixtures are those of `test/dueDiligence.tsx`, whose firm has `recordKeeping`, and the bodies of due-diligence-file-and-register §8.1 in the tests.

| Part | Code | Tests |
| --- | --- | --- |
| The reads and the writes of an end, and the files made | `features/dueDiligence/relationshipApi.ts`; `features/customers/customersApi.ts` (`relationship`); `shared/types/tenant.ts` (`recordKeeping`) | — |
| The header, the list and the section of an end (DF1 to DF4) | `features/customers/CustomerDetailPage.tsx`, `CustomersListPage.tsx`; `features/dueDiligence/RelationshipEndSection.tsx`, `dueDiligenceLabels.ts` | `features/dueDiligence/RelationshipEnd.test.tsx` |
| No account while an end is in force (DF5) | `features/dueDiligence/CustodialGate.tsx`; `features/accounts/CreateAccountPage.tsx`, `AccountDetailPage.tsx` | `features/dueDiligence/CustodialGate.test.tsx` |
| The file and the files made (DF6 to DF10) | `features/dueDiligence/DueDiligenceFileSection.tsx`, `documentFiles.ts` | `features/dueDiligence/DueDiligenceFile.test.tsx` |
| The words, what stays in the browser (DF11, DF12) | — | `dueDiligenceWords.test.ts`, `DueDiligenceFile.test.tsx` |

---

## Still open

- The record keeping settings of a Tenant in the Back Office: [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) (accepted and landed 2026-12-18).
- A filter of the Customers list by an ended relationship.
- "Overdue for review" on a page.
- A rule of the BFF's proxy for `Content-Disposition`.
- The removal of records after the keep-until day (candidate KY16), and a hold on it.

---

## Changes to other docs

Made on 2026-12-18, when this file was accepted. The rows of the landing are made with the code.

| Doc | Change |
| --- | --- |
| [adviser-portal-due-diligence.md](adviser-portal-due-diligence.md) | DD1, DD2, DD25: a clause each that points here. "Still open": the pages of the file and of the end leave it. History row |
| [adviser-portal-dashboard.md](adviser-portal-dashboard.md) | D17, D21, D33: the New account form and "Reopen" for a Customer with an end in force. History row |
| [adviser-portal-page-structure.md](adviser-portal-page-structure.md) | PS10, PS17: the line of the header of the customer page. History row |
| [adviser-portal-page-pass.md](adviser-portal-page-pass.md) | "Tones": the mark "Relationship ended" |
| [adviser-portal.md](adviser-portal.md) | Cut C, the Customers list: the mark |
| [README.md](README.md) | The row of this file |
| [features/due-diligence-file-and-register.md](../features/due-diligence-file-and-register.md) | §9: the pages are this file, and the actions of an end are on the tab. History row |
| [features/bff-adviser-portal.md](../features/bff-adviser-portal.md) | §8.3: the `/users` row names the pages that call the file and the ends. History row |
| [kyc-roadmap.md](../roadmaps/kyc-roadmap.md) | §9 step 11 and §9.2: accepted. With the code: §3, a page makes a file and records an end |
| [docs/README.md](../README.md), [function-plan.md](../function-plan.md) | "Current work" names this file as open |

---

## History

What changed in this file after it was written. The text of each change is in git.

| Date | Change |
| --- | --- |
| 2026-12-18 | Accepted. The nine points confirmed as recommended; "Changes to other docs" made. Not landed |
| 2026-12-18 | Landed as written, in five cuts. "Found while building" and "Where the code and its tests are" added. The pages were looked at in a browser at 1400 and 420 px in both themes, with the calls answered from fixtures and not by the backend |
| 2026-12-18 | "The due diligence file": the second button, "Make a file for another firm", drawn in [adviser-portal-due-diligence-reliance.md](adviser-portal-due-diligence-reliance.md). "Out": the reliance file leaves it. That spec is accepted, not landed |
| 2026-12-18 | The second button, "Make a file for another firm", landed as written, by [adviser-portal-due-diligence-reliance.md](adviser-portal-due-diligence-reliance.md). No rule changed |
| 2026-12-18 | "Out" and "Still open": the Back Office form is [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) (accepted 2026-12-18, not landed). No rule changed |
| 2026-12-18 | The Back Office pages of [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) landed as written. No rule changed |
