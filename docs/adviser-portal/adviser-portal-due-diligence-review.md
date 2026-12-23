---
title: Adviser Portal — Review pages
status: accepted
language: en
created: 2026-12-17
updated: 2026-12-24
related:
  - README.md
  - frontend-conventions.md
  - adviser-portal-due-diligence.md
  - adviser-portal-due-diligence-screening.md
  - adviser-portal-nav-groups.md
  - adviser-portal-dashboard-work-first.md
  - adviser-portal-page-structure.md
  - adviser-portal-page-pass.md
  - ../roadmaps/kyc-roadmap.md
  - ../features/due-diligence-review.md
  - ../features/due-diligence-decision.md
  - ../features/due-diligence-screening.md
  - ../features/account-monitoring.md
  - ../features/due-diligence-reliance.md
  - ../features/compliance-role.md
  - ../features/customers.md
  - ../features/bff-adviser-portal.md
  - ../glossary.md
---

# Adviser Portal — Review pages

Portal cut for ongoing due diligence: that an approved record is due for review, why, and what a person did about it. It is the third of the nine portal specs of [kyc-roadmap.md](../roadmaps/kyc-roadmap.md) §9.2, and it draws roadmap item **KY7**. It consumes [features/due-diligence-review.md](../features/due-diligence-review.md), accepted and landed (2026-12-15). Backend contracts live in that Feature Spec. This file owns the page scope, the field bindings, the words and the acceptance rows `RV` in the Adviser Portal.

Since KY7 the `worker` checks every approved record once a day and writes review reasons. No page shows that a record is due, so the reasons of a firm stay open until someone reads them over the API, and a no-update decision is made there only.

It needs **one server change**, in "Server part": the prefix `/review-reasons` on the allow-list of this portal's BFF. No route, table, permission or problem code.

**Status is `accepted`** (2026-12-17), and it landed on 2026-12-17. The twelve points of "Points confirmed" were confirmed as recommended on 2026-12-17, and the changes of "Changes to other docs" were made when it was accepted. No mockup was drawn for it: the pages are looked at in a browser before the cut lands ("Tests").

Nothing on a page of this cut says that something is wrong with a Customer, or that a review "was passed" (due-diligence-review R9, R28; roadmap P9). A reason says that a fact changed or that a day came. A page says so, and says what a person of the firm decided, with their name and the day.

Backend prerequisites (landed):

- `review` on the staff read (due-diligence-review R34), and `answers` on the read of one submission (R37).
- `GET …/due-diligence/review`, `…/review/reasons` and `…/review/decisions` (R35 to R37).
- `POST …/review/reasons`, `…/review/check` and `…/review/no-update` (R16, R21, R25).
- `GET /review-reasons` (R39).
- `dueDiligence.reviewDue` on the Customer item and list, and the filter `reviewDue` (R40).

Session stays the BFF cookie. All calls go through `/api`.

---

## Current slice

**In**

- In the nav group Compliance, the item **Review reasons** (`/review-reasons`): the reasons of the firm, or of an Adviser's own Customers, with a count of the open ones.
- A line for that count in "Waiting for someone" on the Dashboard.
- On the Customers list: the mark "Due for review" and a filter.
- On the tab Due diligence: that the record is due, since when and why; the day of the last review and, for a person who approves, of the next.
- A page under the tab, **Review** (`/customers/:id/due-diligence/review`): the open reasons in words, "Raise a reason", "Check now", the no-update decision, the expired documents and the past reviews.
- On the decision card and on the page of a submission: which reasons the submission answers.
- The server part.

**Out**

- The review settings of a Tenant and the months of each rating. A SystemAdmin writes them; the Back Office form is [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) (accepted and landed 2026-12-18).
- "Overdue for review". Only the due diligence file and the register print it (R7).
- A count of records in preparation for long. KY7 brought no setting for it (adviser-portal-due-diligence point 5).
- A notice, an email, a reminder.
- The Customer Portal. A Customer reads nothing of this (R41).

---

## Routes

Routes in **bold** are new.

| Path | Who | Notes |
| --- | --- | --- |
| **`/review-reasons`** | TenantAdmin, Adviser, ComplianceOfficer | The reasons in the caller's scope |
| **`/customers/:id/due-diligence/review`** | as `/customers/:id/due-diligence` | The review of one record |
| `/customers/:id/due-diligence` | as today | The row of the status card; the decision card |
| `/customers/:id/due-diligence/submissions/:number` | as today | What the submission answers |
| `/customers` | as today | The mark and the filter |
| `/dashboard`, the shell | as today | The line, the item and the count |

- The Review page shows the header of the Customer and the tabs with Due diligence current, and the nav item Customers is current (PS34). On `/review-reasons` the item Review reasons is current.
- A caller reads the reasons the server returns to them and no other (R38). No gate of this cut asks a role for a kind of reason.
- The gates that ask `compliancePermissions` of the current user: the no-update decision, the day of the next review, and the note of a no-update decision. A caller without them, a TenantAdmin of a Tenant that reserves compliance among them, has the page of an Adviser there (compliance-role R15, R24).

---

## Session

Unchanged. A ComplianceOfficer opens the two new routes; they join the routes of compliance-role R23.

---

## Calls

`C` stands for `/users/customers/{customerId}`.

| Call | When | Notes |
| --- | --- | --- |
| `GET C/due-diligence` | The tab, as today | `review` |
| `GET C/due-diligence/review` | The Review page; the tab, only while a decision card is shown for a record that has an approval | The open reasons, each with `answeredBy` |
| `GET C/due-diligence/review/reasons?status=Closed&page=&pageSize=20` | The Review page, when "Closed reasons" is opened | Newest first |
| `GET C/due-diligence/review/decisions?page=&pageSize=20` | The Review page, when "No-update decisions" is opened | Newest first |
| `POST C/due-diligence/review/reasons` | "Raise a reason" | `{ note }` |
| `POST C/due-diligence/review/check` | "Check now" | An empty body |
| `POST C/due-diligence/review/no-update` | "No update needed", for a holder of the compliance permissions | `{ reasons, note }` |
| `GET /review-reasons?status=&kind=&page=&pageSize=20` | The list | Needs the BFF prefix of "Server part" |
| `GET /review-reasons?status=Open&pageSize=1` | The shell | Its `totalCount` is the count of the nav and of the Dashboard line |
| `GET /users/customers?…&reviewDue=true` | The Customers list, with the filter | |

---

## Words and tones

| Value | Word | Tone | Why this tone |
| --- | --- | --- | --- |
| `review.due` `true`; `reviewDue` `true` | Due for review | `attention` | It waits for a person of the firm |
| A reason `Open` | Open | `attention` | |
| A reason `Closed` | Closed | `done` | A person looked and decided |

A reason in words, from its `kind` and `detail`. A kind the page does not know is printed by its name.

| Kind | Words |
| --- | --- |
| `ScheduledReview` | The review date your firm set has come: <dueOn>. |
| `TaxResidencyChanged` | The tax residency changed from <from> to <to>. `NewZealand` reads "New Zealand", `Overseas` "overseas" |
| `BankAccountName` | A nominated bank account is in a name that does not hold the name on the record. |
| `ScreeningMatch` | A screening hit (<hitKind>) was marked as a match after the approval. |
| `EvidenceWithdrawn` | A verification the approval rests on was withdrawn. |
| `RiskRatingNotOnList` | The risk rating "<riskRating>" is no longer on your firm's list. |
| `RaisedByPerson` | The note, as the person wrote it |
| `MonitoringAlert` | An alert of account monitoring (<name of the rule>) was closed as not explained. With a link "Alert" to `/monitoring-alerts/{alert}`, from its `detail` ([adviser-portal-account-monitoring.md](adviser-portal-account-monitoring.md), "A review reason of an alert"; accepted 2026-12-18) |
| `RelianceEnded` | A reliance arrangement has ended, and the other firm's verification records never came. |

- The short name of a kind, for a filter and for a list of kinds: Review date; Tax residency; Bank account name; Screening match; Evidence withdrawn; Risk rating; Raised by a person; Monitoring alert; Reliance ended.
- Who raised a reason: "by <name>" for `RaisedByPerson`; "by the platform's check" for every other kind, which names no person (R4).
- How a reason was closed, from `closed`: "by the approval of submission <n>, by <name> on <instant>" for `Approval`; "by a no-update decision of <name> on <instant>" for `NoUpdate`.
- `dueSince`, `lastReviewedAt`, `checkedAt`, `raisedAt` and a closing's `at` are instants. `nextReviewOn`, `dueOn` and an `expiryDate` are days and are shown as they are.

---

## The Customers list

- **The mark.** In the column Due diligence, after the badges of the state: the badge "Due for review" when `dueDiligence.reviewDue` is `true`.
- **A fourth filter**, a checkbox "Due for review", kept in the address as `reviewDue=true` and sent as `reviewDue=true`. It combines with the other filters by "and". The checkbox off sends no parameter.
- The list reads no reason: the item carries none (R40).

---

## The tab Due diligence

### The status card

One row joins the card for a record whose `review` is not `null`, which is a record with an approval.

| Shows | From | Notes |
| --- | --- | --- |
| The badge "Due for review" and "since <instant>" | `review.due`, `dueSince` | Only while `due` is `true` |
| The reasons | `review.reasons` | The short names of the kinds, with commas. With an empty list while `due` is `true`: "The reasons are read by the people of your firm who decide." (R34) |
| "Last reviewed <instant>" | `lastReviewedAt` | |
| "Next review on <day>" | `nextReviewOn` | Only when the read carries the field. `null` reads "No review date: the rating has no interval." |
| The link "Review" | | Opens the Review page |
| "Being due stops nothing. A person of the firm decides what follows." | Fixed (R8) | Only while `due` is `true` |

### The decision card

For a record with an approval and a change that waits for a decision, the card says what the approval closes. The tab then reads `GET …/review` and counts the open reasons by `answeredBy`.

- "Approving this submission closes <n> review reasons: <short names>." for the reasons whose `answeredBy` is the number of the current submission (R23, R24).
- "<m> were raised after it was submitted. The approval does not close them." for the open reasons whose `answeredBy` is `null`.
- With neither, nothing is shown.
- The numbers are of the reasons the caller may read.

### One submission

The page of a submission gains, beside "It rests on": "It answers <n> review reasons." from `answers`, with a link to the Review page, where a closed reason names the submission that closed it. With an empty list nothing is shown.

---

## The Review page

`/customers/:id/due-diligence/review`. It reads the review read. Top to bottom: the summary, the open reasons with their actions, the expired documents, the past reviews.

A record that is not approved (`approved` `null`) shows one sentence and nothing else: "This customer has no approved due diligence record. A review is of an approved record." (R3).

### The summary

| Shows | From | Notes |
| --- | --- | --- |
| "Due for review since <instant>" or "Not due for review" | `due`, `dueSince` | |
| "The approved record is submission <n>." with a link | `approved` | |
| "Last reviewed <instant>" | `lastReviewedAt` | |
| "Next review on <day>" | `nextReviewOn` | As on the status card |
| "The platform last checked this record <instant>." or "The platform has not checked this record yet." | `checkedAt` | |
| "Check now" | | Sends `POST …/review/check`, then reads the review, the record and the count again. It asks for no confirmation: a check writes only what the daily check would write (R19, R21) |

Under it: "The platform checks every approved record once a day. A reason says that a fact changed or that a day came. It does not say that anything is wrong, and it stops nothing."

### Open reasons

A table from `reasons`, the oldest first.

| Column | From | Notes |
| --- | --- | --- |
| A checkbox | | Only for a holder of the compliance permissions |
| Reason | `kind`, `detail`, `note` | The words of "Words and tones" |
| Raised | `raisedAt`, `raisedBy` | The instant, and who |
| For | `submission` | "submission <n>", the approval it was raised against, as a link |
| Answered | `answeredBy` | "Submission <n> answers it and waits for a decision." with a link; empty for `null` |

- Beside a reason of the kind `ScreeningMatch`: a link "Screening" to the Screening page, for a caller who reads it; and "One person does not close this while the hit is a match." (R27).
- Beside one of the kind `BankAccountName`: a link "Bank accounts" to `/customers/:id/bank-accounts`, for a caller who sees that tab.
- Beside one of the kind `EvidenceWithdrawn`: a link "Evidence" to the tab.
- Beside one of the kind `RelianceEnded`, here and in the list of the firm's reasons: the links "Arrangement", to `/reliance-arrangements/{arrangement}`, and "Evidence", to the tab, from its `detail` ([adviser-portal-due-diligence-reliance.md](adviser-portal-due-diligence-reliance.md), "A review reason of an ended arrangement", RL13; accepted 2026-12-18).
- With no open reason: "No open reason."
- When `due` is `true` and the table is empty: "This record is due for a reason that the people of your firm who decide read."

**What a person does about a reason**, said under the table: "To update the record, choose "Change the record" on the Due diligence tab. A submission answers the reasons that are open when it is submitted, and its approval closes them. When nothing needs to change, a person who decides says so with "No update needed"."

### Raise a reason

A button over the table, for everyone who reads the record. It opens a dialog with a required note, at most 1,000 characters, and two sentences: "Say what you learned and why the record should be looked at again." and "Everyone who reads this record reads the note. Do not write a suspicion here." (R9, R16). It sends `POST …/review/reasons`, then reads the review, the record, the Customer item and the count again. A 400 `errors.Note` is shown in the dialog; `errors.Status` shows the server's sentence.

### No update needed

For a holder of the compliance permissions. The button is under the table and is disabled until a reason is ticked.

- It opens a dialog that lists the ticked reasons in words, a required note, at most 1,000 characters ("What you looked at and why nothing changes."), and the statement that is kept: "You are stating that you reviewed what the firm holds about this customer and that nothing needs to be updated. This sets no rating and verifies nothing. If something must change, change the record instead." (R25, R28).
- It sends `{ reasons, note }` with the ids of the ticked reasons, at most 50.
- One person decides, and it may be the person who raised the reason (R26). The dialog says nothing of a second person.
- A 400 `errors.Reasons` shows the server's sentence in the dialog, which is how the refusal of a match that stands is said (R27). A 400 `errors.Note` is at the note.
- After a 201 the page reads the review, the record, the Customer item and the count again.
- A caller without the compliance permissions sees no checkbox and no button, and under the table: "A person of your firm who decides can say that no update is needed."

### Expired documents

From `expiredDocuments`. A list: the type of the document, as a link to its page, and "expired <expiryDate>". Over it: "These documents have expired since they were used to verify. This is information: an expired document makes no record due." (R18). With an empty list the section is not shown.

### Past reviews

Two sections, each closed when the page opens. Opening one sends its call.

- **No-update decisions**, from `GET …/review/decisions`, newest first, with the pager: When (`at`), By, "for submission <n>", the number of reasons it closed, and the note. The note is drawn only when the read carries it (R37).
- **Closed reasons**, from `GET …/review/reasons?status=Closed`, newest first, with the pager: Reason, Raised, and how it was closed.

The approvals of the record are its submissions, on the tab. This page does not list them again.

---

## The reasons of the firm

`/review-reasons`, from `GET /review-reasons`. The title is "Review reasons". An Adviser sees the reasons of their own Customers; a TenantAdmin and a ComplianceOfficer those of the firm (R39).

| Column | From | Notes |
| --- | --- | --- |
| Customer | `customer` | The name, a link to the Review page of that Customer |
| Reason | `kind`, `detail`, `note` | In words |
| Raised | `raisedAt`, `raisedBy` | |
| Status | `status`, `closed` | The badge; for a closed reason, how it was closed, under it |
| Answered | `answeredBy` | "Submission <n> waits for a decision"; empty for `null` |

Two filters, each kept in the address:

| Filter | Control | Address | Sent |
| --- | --- | --- | --- |
| Status | A select: Open; Closed; All | `status=` with `Open`, `Closed` or `All` | `status=Open`, `status=Closed`, or no parameter |
| Reason | A select: All, then the nine short names | `kind=` with the name of the kind | `kind=` |

- The list opens on "Open", which is also what an address with no status shows.
- The list has no action: a reason is answered or closed on the Review page of its Customer.
- A list with no row under "Open" and no other filter reads "No record is due for review."; under another filter "No reason matches these filters." and "Clear filters".
- A kind the caller may not read filters to no row (R39). The select lists all nine for every caller: which kinds exist is no secret, and which Customer has one is.
- The pager of the portal, 20 to a page. The server orders the list: the one raised first at the top.

---

## The nav and "Waiting for someone"

- **The item Review reasons**, `/review-reasons`, in the group Compliance after Screening hits, for a TenantAdmin, an Adviser and a ComplianceOfficer. So an Adviser sees the group, with this one item.
- **The item shows a count**: the `totalCount` of `GET /review-reasons?status=Open&pageSize=1`, on the fill `count`, only when above 0. It is the sixth count of the shell, and the first that an Adviser has.
- **"Waiting for someone" gains a line**, third in the panel, after Screening hits:

| Line | Words | Count | Link | Who |
| --- | --- | --- | --- | --- |
| Review reasons | open | The count of the nav item | `/review-reasons` | TenantAdmin, Adviser |

- An Adviser now has the panel, with this one line; the Dashboard sends this one count call for an Adviser. With [advice-review.md](../features/advice-review.md) (R43; accepted and landed 2026-12-24) an Adviser's panel has a second line, Advice reviews, which is a list of its own: a review reason of this spec is of a due diligence record, and neither list holds a line of the other.
- The count is of reasons, not of Customers, and of the reasons the caller may read. A Customer with two open reasons counts twice. The filter "Due for review" of the Customers list counts Customers.
- A ComplianceOfficer has no Dashboard and sees the count on the nav only.

---

## Server part

One change, to the Feature Spec that owns the rule, made in place when this file was accepted.

### S1. The prefix `/review-reasons`

[bff-adviser-portal.md](../features/bff-adviser-portal.md) R20 and §8.3: the allow-list of the Adviser Portal BFF gains `/review-reasons` (`GET`; `customers.manage`, `customers.manage-own` or `due-diligence.manage`; due-diligence-review R39). The list and the count call it. due-diligence-review §8 left the prefix to this cut. The Customer Portal BFF does not gain it.

Test, written first, in `Bff/BffApiTests`: a signed-in session is proxied to `GET /review-reasons`.

---

## Acceptance (RV)

| ID | Behaviour |
| --- | --- |
| RV1 | The nav shows the item Review reasons in the group Compliance, after Screening hits, to a TenantAdmin, an Adviser and a ComplianceOfficer. An Adviser sees the group with this item only. |
| RV2 | The item shows the `totalCount` of `GET /review-reasons?status=Open&pageSize=1` when it is above 0, for each of the three roles, and a folded group shows it in its sum. "Waiting for someone" has the line Review reasons after Screening hits for a TenantAdmin, and as its one line for an Adviser, with that count and the link. |
| RV3 | `/review-reasons` lists the reasons with the columns of "The reasons of the firm", each in the words of its kind. It opens on "Open" and sends `status=Open`. The two filters are kept in the address and sent as written. The name of a Customer opens the Review page of that Customer. The list has no action. |
| RV4 | The Customers list shows the badge "Due for review" for an item whose `dueDiligence.reviewDue` is `true`, and the checkbox "Due for review" sends `reviewDue=true` and is kept in the address. |
| RV5 | The status card shows, for a record whose `review` is not `null`: the badge and "since" while `due` is `true`, the short names of `reasons`, "Last reviewed", the link "Review", and "Next review on" only when the read carries `nextReviewOn`. With `due` `true` and no reason in the read it shows the sentence of that case. With `review` `null` it shows no row. |
| RV6 | The Review page shows the header of the Customer and the tabs with Due diligence current. For a record that is not approved it shows the sentence and no action. |
| RV7 | The summary shows what the review read carries, and "Check now" sends `POST …/review/check` and reads the review, the record and the count again. |
| RV8 | Each open reason is a row with its words, who raised it and when, the submission it was raised against, and the submission that answers it. A kind the page does not know is printed by its name. The links of `ScreeningMatch`, `BankAccountName` and `EvidenceWithdrawn` are as written. |
| RV9 | "Raise a reason" opens a dialog with a required note and its two sentences, sends `{ note }`, and reads the review, the record, the Customer item and the count again. |
| RV10 | A holder of the compliance permissions sees a checkbox on each open reason and "No update needed", disabled until one is ticked. The dialog lists the ticked reasons, asks for a note, shows the statement, and sends `{ reasons, note }`. A 400 `errors.Reasons` is shown in the dialog. A caller without the permissions sees no checkbox, no button and the sentence in their place, and sends no such call. |
| RV11 | The expired documents are listed with their sentence, each a link to the page of its document; with none the section is not shown. |
| RV12 | "No-update decisions" and "Closed reasons" send their calls only when opened. The note of a decision is drawn only when the read carries it. A closed reason says how it was closed. |
| RV13 | For a record with an approval and a change that waits, the decision card says how many reasons the approval closes, with their short names, and how many were raised since. The tab sends the review read only then. The page of a submission says how many reasons it answers, with the link. |
| RV14 | No page says that a reason is a finding, that a Customer "failed" or "passed" a review, or that something is wrong. The sentence that being due stops nothing is on the status card and on the Review page. |
| RV15 | DB1 to DB5 of [adviser-portal-due-diligence.md](adviser-portal-due-diligence.md) hold for the note of a reason and of a decision. |
| RV16 | The server part: the prefix `/review-reasons` (S1), by its test. |

---

## Tests

The portal tests of `src/AdviserPortal` will be the executable form of the rows. Suggested places:

| Rows | Where |
| --- | --- |
| RV1, RV2 | `layouts/ShellLayout.test.tsx`, "nav groups" and "nav counts"; the Dashboard test "Waiting for someone", for a TenantAdmin and for an Adviser |
| RV3 | `features/review/ReviewReasonsPage.test.tsx` |
| RV4 | `features/customers/CustomersListPage.test.tsx` |
| RV5, RV13 | `features/dueDiligence/DueDiligenceTab.test.tsx`, `DecisionCard.test.tsx` and `SubmissionPage.test.tsx`, with the `review` object of due-diligence-review §8.1 as read by a holder and by an Adviser |
| RV6–RV12 | `features/review/ReviewPage.test.tsx`, with the review read of §8.1: a record that is not approved; one that is not due; one with a reason of each kind; one that is due for a reason the caller may not read |
| RV14 | A test that reads the sources of `features/review` for the words |
| RV15 | `features/dueDiligence/DueDiligenceBrowser.test.tsx` |
| RV16 | Functional test: "Server part" |

Do not re-prove here what the server decides: what raises a reason, who reads which kind, what a submission answers, what a no-update decision may close, the day of the next review.

The pages are looked at in a browser before the cut lands, at a wide and a narrow window, in both themes, on the rich seed, which holds a record with a reason by hand, one with `TaxResidencyChanged`, one whose submitted change answers a reason, one closed by a no-update decision and one with `ScreeningMatch` (due-diligence-review §9.1): the list as a TenantAdmin and as an Adviser; the Review page of each; the two dialogs; the status card; the Customers list under the filter.

### Suggested cuts

Each a failing-tests commit and then its code. Each depends only on those before it.

| Cut | What | Rows |
| --- | --- | --- |
| 1 | The server part | RV16 |
| 2 | The words; the mark and the filter of the Customers list; the row of the status card | RV4, RV5 |
| 3 | The Review page, read only: the summary, the open reasons, the expired documents, the past reviews | RV6, RV8, RV11, RV12 |
| 4 | "Check now" and "Raise a reason" | RV7, RV9 |
| 5 | The no-update decision | RV10 |
| 6 | What a submission answers, on the decision card and on the page of a submission | RV13 |
| 7 | The list of the firm's reasons, the item of the nav, the count and the line of the Dashboard | RV1–RV3 |
| 8 | The words, what stays in the browser | RV14, RV15 |

---

## Messages

| Situation | Message |
| --- | --- |
| Due, on the status card | Being due stops nothing. A person of the firm decides what follows. |
| Due for a reason the caller may not read | The reasons are read by the people of your firm who decide. |
| No interval | No review date: the rating has no interval. |
| Not approved, on the Review page | This customer has no approved due diligence record. A review is of an approved record. |
| Under the summary | The platform checks every approved record once a day. A reason says that a fact changed or that a day came. It does not say that anything is wrong, and it stops nothing. |
| Never checked | The platform has not checked this record yet. |
| No open reason | No open reason. |
| Under the open reasons | To update the record, choose "Change the record" on the Due diligence tab. A submission answers the reasons that are open when it is submitted, and its approval closes them. When nothing needs to change, a person who decides says so with "No update needed". |
| A match that stands | One person does not close this while the hit is a match. |
| The dialog of a reason by hand | Say what you learned and why the record should be looked at again. Everyone who reads this record reads the note. Do not write a suspicion here. |
| The statement of a no-update decision | You are stating that you reviewed what the firm holds about this customer and that nothing needs to be updated. This sets no rating and verifies nothing. If something must change, change the record instead. |
| No permission to decide | A person of your firm who decides can say that no update is needed. |
| Over the expired documents | These documents have expired since they were used to verify. This is information: an expired document makes no record due. |
| The decision card | Approving this submission closes 2 review reasons: Tax residency, Raised by a person. 1 was raised after it was submitted. The approval does not close it. |
| The list, nothing is due | No record is due for review. |

---

## Points confirmed

Each point states the recommendation, which the sections above are written by, and the alternative. All twelve were confirmed as recommended on 2026-12-17.

1. **The review of a record is a page under the tab, with one row on the status card.** Recommended: reading reasons, raising one and saying that no update is needed are a job apart from preparing a record, done months after the approval, and the page also holds the history of that job (PS8). The status card says that the record is due and why, and links to the page. Alternative: a section "Review" on the tab, the eighth, with a table, three actions and two lists of past work in the same scroll as the evidence.
2. **The list of the firm's reasons is a nav item, "Review reasons", for an Adviser too.** Recommended: adviser-portal-due-diligence point 2 left "a page for the reasons to look again" to KY7. A reason is not on the Customer item, so the Customers list can say that a Customer is due and not why. The route serves an Adviser with their own Customers, and the reasons of an Adviser's Customers are the Adviser's work: the Adviser prepares the update. Alternative: no page, and only the filter "Due for review" of the Customers list.
3. **A count on the item for every role that sees it, and the first line of "Waiting for someone" that an Adviser has.** Recommended: an open reason waits for a person, and for most reasons that person is the Adviser, who talks to the Customer and prepares the change. Without a count an Adviser learns that a record is due only by opening a list. It gives an Adviser the panel, with one line and one call. Alternative: the count for a holder of the compliance permissions only, as the counts of today are for the people who decide; an Adviser then has the item and the filter and no count.
4. **The count is of reasons the caller may read, not of Customers that are due.** Recommended: the link then lists what the count counted, which is the rule of the panel. The Customers list has the other view. Alternative: the count of `GET /users/customers?reviewDue=true`, which also counts a Customer who is due for a reason the caller may not read, and whose link is `/customers?reviewDue=true`.
5. **The no-update decision is a dialog over ticked reasons, not a page.** Recommended: it is one text, as a decline and a return are, and the person ticks the reasons in the table where they read them (adviser-portal-due-diligence point 6). Alternative: a page `…/review/no-update`, with the reasons and the particulars beside the note.
6. **A match that stands is not marked on its checkbox; the server's sentence is shown.** Recommended: whether the hit is still a match is on the screening read, which this page does not send, and the row says the rule in one sentence. Alternative: the page sends the screening read for a holder and disables the checkbox.
7. **"Check now" asks for no confirmation.** Recommended: a check writes what the daily check would write and nothing else, and it cannot be taken back or need to be. Alternative: a confirmation, as "Ask again" has, which sends something to an outside party.
8. **The decision card says which reasons an approval closes, and the tab reads the review for it only then.** Recommended: the person who approves a change should know that the approval also ends a review, and which reasons stay open after it (R24). The call is sent only for a record with an approval and a change that waits. Alternative: nothing on the card; the Review page shows `answeredBy`.
9. **The page of a submission says how many reasons it answers and links to the Review page.** Recommended: the read gives ids, and the reasons in words are one call of a paged list away; the closed reasons of the Review page name the submission that closed them. Alternative: the reasons in words on the page of the submission, with a call of the reasons of the record.
10. **The past reviews are two lists that are closed until opened.** Recommended: the question of the day is what is open; the lists of the past are for an audit and each is a paged call. The approvals are the submissions of the tab and are not repeated. Alternative: one timeline of approvals, no-update decisions and closed reasons, built by the page from three reads.
11. **"Overdue for review" is on no page.** Recommended: R7 gives it to the file and the register only, and no read returns it. Alternative: a server change that returns it, with a second tone for the badge.
12. **No glossary term.** Recommended: review reason, due for review, review and no-update decision are terms since KY7. "Review reasons" is the label of a nav item.

### Found while writing

- **The staff read gives the kinds of the open reasons, not the reasons.** The status card shows kinds; the reasons with their detail are on the Review page.
- **`due` may be `true` with no reason in the read**, for a caller who may read none of the open ones (R34). Both places have a sentence for it.
- **A reason of the kind `BankAccountName` names a nominated bank account by id**, and the tab Bank accounts lists the accounts by name. The page links to the tab and does not name the account. A ComplianceOfficer does not see that tab (compliance-role R23), so the link is not shown to the role.
- **A reason of the kind `EvidenceWithdrawn` names a verification by id.** The verifications table of the tab shows the withdrawn ones with their reason; the page links to the tab.
- **The count of an Adviser can be 0 while a Customer of theirs is due**, when the one open reason is of a kind an Adviser does not read. The mark on the Customers list still shows.
- **A no-update decision moves the day of the next review whatever it names** (R29). The dialog does not say so; the status card shows the new day after it.
- **The list of the firm has no filter by Customer or by Adviser.** `GET /review-reasons` takes none. The Customers list has both, with the filter "Due for review".

### Found while building

- **The status card says "Review reasons:" before the short names of the kinds.** The table of "The status card" names what is shown and not its words; the row of the review comes after the row of the screening.
- **The decision card names each kind once.** Two reasons of one kind that an approval closes read "closes 2 review reasons: Raised by a person". The numbers are in the singular for one ("closes 1 review reason", "1 was raised … does not close it").
- **The fixtures of an approved record carry a review.** `approved()` and `approvedWithChange()` of `test/dueDiligence.tsx` read a record that is not due, last reviewed at the approval, with a next review a year on; every other record reads `review` `null`. The tests of the tab that existed passed with the new row.
- **The tests of the nav and of the Dashboard held 25 items for a TenantAdmin, 13 for an Adviser and five counts.** They hold 26 and 14 and six: a TenantAdmin of a Tenant that reserves compliance keeps the group Compliance with Review reasons only, and an Adviser has the group with that item, its count and the panel with its one line. The test of the user menu counted the links of the nav, and counts 26 and 14.
- **The route `/review-reasons` asks the role, not `compliancePermissions`.** It has a `RoleGate` for the three roles; `canReadReviewReasons` in `features/session/roles.ts` gives the item and the count to the same roles.
- **A page may hold at most 50 ticked reasons.** A fifty-first checkbox is disabled until one is unticked.
- **"Check now" reads the review, the record and the count again, and not the Customer item**, as "The summary" says. "Raise a reason" and a no-update decision read all four.
- **The list of the firm's reasons is an endpoint of the store from the cut of "Check now"**, so that a test holds the count as the shell does and sees it read again.
- **The tests of what stays in the browser passed from the start**: the page holds a note in the state of a dialog only, and reads the review again each time it is opened. The words test caught its own rule in a comment of `reviewLabels.ts`, which was reworded.
- **The checkbox cell had a fixed width**, which control-widths CW12 refuses; the full run of the portal caught it, and it has none.
- **In the browser**, at 1400 and 420 px in both themes with the calls answered from fixtures and not by the backend, the cell Raised of the open reasons did not wrap on a narrow window, which left the reason one word a line. The reasons, the notes, the days and how a reason was closed now wrap with a least width, and the expired documents are in a card. The portal's flaky unhandled `_location` error after the teardown of a test file shows in some full runs, as before this cut; every test passes.

## Where the code and its tests are

The paths are under `src/AdviserPortal/src/`. The fixtures are `test/dueDiligence.tsx`, with the bodies of due-diligence-review §8.1. The server part is `src/BffAdviserPortal/ApiProxy.cs`, tested in `tests/Application.FunctionalTests/Bff/BffApiTests.cs` and `BffCustomer/CustomerBffTests.cs`.

| Part | Code | Tests |
| --- | --- | --- |
| The reads, the writes and the words | `features/review/reviewApi.ts`, `reviewLabels.ts`; `features/dueDiligence/dueDiligenceApi.ts` (`review`, `answers`); `features/customers/customersApi.ts` (`reviewDue`) | the files below |
| The Customers list (RV4) | `features/customers/CustomersListPage.tsx` | `CustomersListPage.test.tsx` |
| The status card (RV5) | `features/dueDiligence/DueDiligenceTab.tsx` (`ReviewRow`) | `DueDiligenceTab.test.tsx` |
| The Review page (RV6 to RV12) | `features/review/ReviewPage.tsx`, `NoUpdateDialog.tsx`; `features/screening/NoteDialog.tsx`; `features/customers/customerPageRoutes.tsx` | `features/review/ReviewPage.test.tsx`, `ReviewActions.test.tsx` |
| What a submission answers (RV13) | `features/dueDiligence/DecisionCard.tsx` (`ReviewSentences`), `SubmissionPage.tsx` | `DecisionCard.test.tsx`, `SubmissionPage.test.tsx` |
| The list, the nav, the count, the Dashboard line (RV1 to RV3) | `features/review/ReviewReasonsPage.tsx`; `layouts/navGroups.ts`, `navCounts.ts`, `ShellLayout.tsx`; `features/dashboard/WaitingPanel.tsx`; `features/session/roles.ts`; `app/router.tsx` | `ReviewReasonsPage.test.tsx`, `layouts/ShellLayout.test.tsx`, `features/dashboard/DashboardPage.test.tsx`, `app/router.test.tsx`, `app/complianceOfficer.test.tsx` |
| The words, what stays in the browser (RV14, RV15) | — | `features/review/reviewWords.test.tsx`, `features/dueDiligence/DueDiligenceBrowser.test.tsx` |

---

## Still open

- The review settings of a Tenant and the months of each rating in the Back Office: [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) (accepted and landed 2026-12-18).
- "Overdue for review" on a page.
- A filter of the firm's reasons by Adviser.
- One timeline of the reviews of a record.
- What a page says to a Customer when a review asks them for something (R41).

---

## Changes to other docs

Made on 2026-12-17, when this file was accepted. The rows of the landing are made with the code.

| Doc | Change |
| --- | --- |
| [adviser-portal-nav-groups.md](adviser-portal-nav-groups.md) | "Groups": the item Review reasons, with its count; the numbers of groups and items of each role. "Counts" and NG2, NG7: six calls, and an Adviser has one count. History row |
| [adviser-portal-dashboard-work-first.md](adviser-portal-dashboard-work-first.md) | "Waiting for someone": the line Review reasons; six counts; an Adviser has the panel with one line. WF rows that say an Adviser sees none. History row |
| [adviser-portal-due-diligence.md](adviser-portal-due-diligence.md) | DD3, DD6, DD21, DD23: a clause each that points here. "Still open": the pages of the review and "a page of its own for the list" leave it. History row |
| [adviser-portal-due-diligence-screening.md](adviser-portal-due-diligence-screening.md) | "Out": the review reason of a match leaves it |
| [adviser-portal-page-structure.md](adviser-portal-page-structure.md) | Routes: the two routes. History row |
| [adviser-portal-page-pass.md](adviser-portal-page-pass.md) | "Tones": due for review, and the status of a reason |
| [adviser-portal.md](adviser-portal.md) | Routes: `/review-reasons`; the Customers list has the mark and the fourth filter |
| [README.md](README.md) | The row of this file |
| [features/bff-adviser-portal.md](../features/bff-adviser-portal.md) | §8.3: the prefix `/review-reasons` (S1). History row |
| [features/due-diligence-review.md](../features/due-diligence-review.md) | §8 and §9: the pages are this file, and the prefix is added. History row |
| [features/compliance-role.md](../features/compliance-role.md) | R23: the two routes for the role. History row |
| [kyc-roadmap.md](../roadmaps/kyc-roadmap.md) | §9 step 7 and §9.2: accepted. With the code: §3, a page shows that a record is due |
| [docs/README.md](../README.md), [function-plan.md](../function-plan.md) | "Current work" names this file as open |

---

## History

What changed in this file after it was written. The text of each change is in git.

| Date | Change |
| --- | --- |
| 2026-12-17 | Accepted. The twelve points confirmed as recommended; "Changes to other docs" made. Not landed |
| 2026-12-18 | Landed as written, in eight cuts. "Found while building" and "Where the code and its tests are" added. The pages were looked at in a browser at 1400 and 420 px in both themes, with the calls answered from fixtures and not by the backend |
| 2026-12-18 | "Words and tones": the words of a `MonitoringAlert` reason name its rule and link to its alert; "Out": the link leaves, by [adviser-portal-account-monitoring.md](adviser-portal-account-monitoring.md), accepted 2026-12-18. Not landed |
| 2026-12-18 | The words and the link of a `MonitoringAlert` reason landed as written, on the Review page and in the list of the firm's reasons. No rule changed |
| 2026-12-18 | "Open reasons": the links "Arrangement" and "Evidence" of a `RelianceEnded` reason; "Out": the link leaves, by [adviser-portal-due-diligence-reliance.md](adviser-portal-due-diligence-reliance.md), accepted 2026-12-18. Not landed |
| 2026-12-18 | The links "Arrangement" and "Evidence" of a `RelianceEnded` reason landed as written, on the Review page and in the list of the firm's reasons. No rule changed |
| 2026-12-18 | "Out" and "Still open": the Back Office form is [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) (accepted 2026-12-18, not landed). No rule changed |
| 2026-12-18 | The Back Office pages of [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) landed as written. No rule changed |
| 2026-12-24 | [advice-review.md](../features/advice-review.md) | "The nav and Waiting for someone": an Adviser's panel gets a second line with that spec. No rule changed. Accepted, not landed |
| 2026-12-24 | [advice-review.md](../features/advice-review.md) | Landed: an Adviser's panel has its second line. No rule changed |
