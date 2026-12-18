---
title: Adviser Portal — Account monitoring pages
status: accepted
language: en
created: 2026-12-17
updated: 2026-12-18
related:
  - README.md
  - frontend-conventions.md
  - adviser-portal-due-diligence.md
  - adviser-portal-due-diligence-screening.md
  - adviser-portal-due-diligence-review.md
  - adviser-portal-compliance-officer-accounts.md
  - adviser-portal-nav-groups.md
  - adviser-portal-dashboard-work-first.md
  - adviser-portal-page-structure.md
  - adviser-portal-page-pass.md
  - ../roadmaps/kyc-roadmap.md
  - ../features/account-monitoring.md
  - ../features/due-diligence-review.md
  - ../features/due-diligence-identity-checks.md
  - ../features/compliance-role.md
  - ../features/bff-adviser-portal.md
  - ../features/tenants.md
  - ../glossary.md
---

# Adviser Portal — Account monitoring pages

Portal cut for the alerts of account monitoring, the account activity of a Customer and the suspicion records of a firm. It is the sixth of the nine portal specs of [kyc-roadmap.md](../roadmaps/kyc-roadmap.md) §9.2, and it draws roadmap item **KY10**. It consumes [features/account-monitoring.md](../features/account-monitoring.md), accepted and landed (2026-12-16). Backend contracts live in that Feature Spec. This file owns the page scope, the field bindings, the words and the acceptance rows `AM` in the Adviser Portal. It needs [adviser-portal-due-diligence-review.md](adviser-portal-due-diligence-review.md) landed, which draws the reason that a closing raises.

Since KY10 the `worker` writes alerts every 15 minutes, and they are read and closed over the API only. A firm has alerts that stay open. An Adviser who sees something has no place in the portal to say so.

It needs **one server change**, in "Server part": the prefixes `/monitoring-alerts` and `/suspicion-records` on the allow-list of this portal's BFF. No route, table, permission or problem code.

**Status is `accepted`** (2026-12-18), and it landed on 2026-12-18. The twelve points of "Points confirmed" were confirmed as recommended on 2026-12-18, and the changes of "Changes to other docs" were made when it was accepted. No mockup was drawn for it: the pages are looked at in a browser before the cut lands ("Tests").

No page of this cut says that an alert is a finding, that a Customer did something "unusual" or "suspicious", or that a closing "cleared" anyone (account-monitoring R7, R24, R29; roadmap P9). And no page that an Adviser or a Customer can open says that a Customer has an alert or a suspicion record (R27, R37; roadmap P8).

Backend prerequisites (landed):

- `GET /monitoring-alerts`, `GET /monitoring-alerts/{id}`, `POST /monitoring-alerts` and `POST /monitoring-alerts/close` (account-monitoring R15, R21, R34).
- `GET /suspicion-records`, `GET /suspicion-records/{id}`, `POST /suspicion-records` and `POST /suspicion-records/{id}/decide` (R25, R26, R28).
- `GET /users/customers/{customerId}/account-activity` (R35).
- The kind `MonitoringAlert` of a review reason (R23, R36).

Session stays the BFF cookie. All calls go through `/api`.

---

## Current slice

**In**

- In the nav group Compliance, for a holder of the compliance permissions: the item **Alerts** (`/monitoring-alerts`), with a count of the open ones, and the item **Suspicion records** (`/suspicion-records`), with no count.
- A line for the count of alerts in "Waiting for someone" on the Dashboard.
- The list of alerts; a page for one alert, with its detail in words, its subject, the other alerts of the Customer, and the closing of one alert or of several.
- "Tell the firm" in the header of the customer page, for everyone who reads the Customer.
- On the tab Due diligence: the account activity of 365 days beside the expectation.
- The list of suspicion records, a form as a page to open one, and a page for one record with its decision.
- The link from a review reason of the kind `MonitoringAlert` to its alert.
- The server part.

**Out**

- The monitoring settings of a Tenant. A SystemAdmin writes them; the Back Office form is [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) (accepted and landed 2026-12-18). The page of an alert prints the numbers the alert kept.
- A mark, a count or a list of alerts on the Customers list, on the page of an account, of a Transaction, of a withdrawal or of a transfer. Those pages are read by an Adviser (R37).
- Anything that an Adviser reads of an alert after raising one. The answer does not come back through the platform (R15).
- A recorded read of a suspicion record, and fewer readers than every holder (R28).
- Sending a report, a deadline, a count of working days (R26, R29).
- The pages of an account and of what moved on it for a ComplianceOfficer: [adviser-portal-compliance-officer-accounts.md](adviser-portal-compliance-officer-accounts.md) (accepted and landed 2026-12-18). The subject of an alert and its account are links for the role too.
- The Customer Portal. A Customer reads nothing of this (R37).

---

## Routes

Routes in **bold** are new.

| Path | Who | Notes |
| --- | --- | --- |
| **`/monitoring-alerts`** | A holder of the compliance permissions | The alerts of the firm |
| **`/monitoring-alerts/:id`** | The same | One alert |
| **`/suspicion-records`** | The same | The suspicion records of the firm |
| **`/suspicion-records/new`** | The same | Open a record. `?customerId=` and `?alerts=` with ids |
| **`/suspicion-records/:id`** | The same | One record, and its decision |
| `/customers/:id` and its tabs | as today | "Tell the firm" in the header |
| `/customers/:id/due-diligence` | as today | The account activity |
| `/customers/:id/due-diligence/review`, `/review-reasons` | as today | The link of a `MonitoringAlert` reason |
| `/dashboard`, the shell | as today | The line, the two items and the count |

- "A holder of the compliance permissions" is a caller whose `compliancePermissions` is `true` (compliance-role R24). Every other caller who opens one of the five new routes sees `/forbidden`, and the portal sends none of their calls.
- On the two routes of an alert the item Alerts is current; on the three of a suspicion record, the item Suspicion records.
- An id the firm does not have shows "Not found".
- A ComplianceOfficer opens the five routes; they join the routes of compliance-role R23.

---

## Calls

| Call | When | Notes |
| --- | --- | --- |
| `GET /monitoring-alerts?status=&rule=&customerId=&page=&pageSize=20` | The list; the other alerts of a Customer on the page of an alert; the form of a suspicion record | Needs the BFF prefix of "Server part" |
| `GET /monitoring-alerts?status=Open&pageSize=1` | The shell, for a holder only | The count of the nav and of the Dashboard line |
| `GET /monitoring-alerts/{id}` | The page of an alert | |
| `POST /monitoring-alerts/close` | "Close" | `{ alerts, outcome, note }` |
| `POST /monitoring-alerts` | "Tell the firm" | `{ customerId, accountId, note }` |
| `GET /users/customers/{customerId}/account-activity` | The tab Due diligence | |
| `GET /accounts?customerId=` | "Tell the firm" | The accounts of the Customer, for the choice of one. The customer page reads them already on the tab Accounts |
| `GET /suspicion-records?status=&customerId=&page=&pageSize=20` | The list | Needs the BFF prefix |
| `GET /suspicion-records/{id}` | The page of a record | With `rowVersion` |
| `POST /suspicion-records` | Save on the form | `{ customerId, formedOn, grounds, alerts }` |
| `POST /suspicion-records/{id}/decide` | "Decide" | `{ decision, reportedOn, reference, note, rowVersion }` |
| `GET /users/customers?search=&pageSize=10` | The form of a suspicion record, when it was opened with no Customer | The choice of a Customer |

---

## Words and tones

| Value | Word | Tone | Why this tone |
| --- | --- | --- | --- |
| An alert `Open` | Open | `attention` | It waits for a person of the firm |
| An alert closed as `Explained` | Closed: explained | `neutral` | A person looked. It is no finding (point 5) |
| An alert closed as `Unexplained` | Closed: not explained | `neutral` | The same; what follows is the review |
| A suspicion record `Open` | Open | `attention` | It waits for a decision |
| A suspicion record `Reported` | Reported | `neutral` | What a person of the firm typed |
| A suspicion record `NotReported` | Not reported | `neutral` | |

The name of a rule, and the alert in words from its `detail`:

| Rule | Name | Words |
| --- | --- | --- |
| `PayerName` | Payer name | A deposit of <amount> <currency>, value date <valueDate>, was paid by "<payerName>", account <payerAccount>. That name does not hold the name on the approved record. With `payerName` `null`: The bank gave no payer name. |
| `ExpectedDeposits` | Expected deposits | <received> <currency> came in from <from> to <to>, in <deposits> deposits. That is more than <percent> % of the <expected.amount> <currency> a year that submission <submission> expects. |
| `InAndOut` | In and out | A withdrawal of <amount> <currency> was requested. From <from> to <to>, <paidIn> came in (<deposits> deposits) and <paidOut> was asked out (<withdrawals> withdrawals). The smaller is at least <percent> % of the larger. |
| `NewPayee` | New payee | A withdrawal was requested on <requestedOn> to a bank account that was verified on <verifiedOn>, fewer than <days> days before. |
| `OwnerChange` | Owner change | A transfer of securities <in / out> says that the beneficial owner changes. |
| `RaisedByPerson` | Raised by a person | The note, as the person wrote it |

One more line for some:

- `PayerName`: "Earlier deposits from this payer: <earlierDeposits>." And, when `firstPaymentLinkOpen` is `true`: "A link by first payment was open at that moment."
- `ExpectedDeposits` and `InAndOut` with `complete` `false`: "An amount had no exchange rate and is left out of the sum."

**What a rule cannot tell**, one sentence under the words of an alert (R7, R10 to R14):

| Rule | Sentence |
| --- | --- |
| `PayerName` | The rule compares two texts. It does not say whose account paid. |
| `ExpectedDeposits` | The rule adds deposits up and compares them with what the record expects. |
| `InAndOut` | The rule reads amounts and days. It does not know that the money that leaves is the money that came. |
| `NewPayee` | The rule counts days between two dates. |
| `OwnerChange` | The flag is what the person who requested the transfer said. |

- The band reads "Watched as: <band>", from `band`; it is not shown for `RaisedByPerson`. The page prints the band the alert kept and does not say why: a Customer with no approved record is watched as `High` (R32).
- A kind or a rule the page does not know is printed by its name, with its detail as the read gives it, field by field.

---

## The alerts of the firm

`/monitoring-alerts`, from `GET /monitoring-alerts`. The title is "Alerts". Over the list, one sentence: "An alert says that two things the platform holds differ, or that a person wrote a note. It does not say that anything is wrong, and it stops nothing."

| Column | From | Notes |
| --- | --- | --- |
| Customer | `customer` | The name, as text |
| Alert | `rule`, `detail`, `note` | The name of the rule as a link to the page of the alert; under it the first sentence of its words, or the first 200 characters of the note |
| Raised | `raisedAt`, `raisedBy` | The instant; "by <name>" for an alert by hand |
| Watched as | `band` | |
| Status | `status`, `closed` | The badge; for a closed alert, by whom and when, under it |

Three filters, each kept in the address:

| Filter | Control | Address | Sent |
| --- | --- | --- | --- |
| Status | A select: Open; Closed; All | `status=` | `status=Open`, `status=Closed`, or no parameter |
| Rule | A select: All, then the six names | `rule=` | `rule=` |
| Customer | No control. A line "Alerts of <name>" with "Show all customers", when the address has `customerId=` | `customerId=` | `customerId=` |

- The list opens on "Open". An address with a `customerId` and no status opens on "All": a person who comes from a Customer wants the closed ones too.
- The name of the Customer of the filter line is the `customer.name` of the first item; with no item the line reads "Alerts of one customer".
- The list has no action and no checkbox. Alerts are closed on the page of one.
- A list with no row under "Open" and no other filter reads "No alert is open."; otherwise "No alert matches these filters." and "Clear filters".
- The pager of the portal, 20 to a page. The server orders the list: the one raised first at the top.

---

## One alert

`/monitoring-alerts/:id`, from `GET /monitoring-alerts/{id}`. Top to bottom: the alert, its closing or the button to close it, the other alerts of the Customer.

### The alert

| Shows | From | Notes |
| --- | --- | --- |
| The name of the rule and the status badge | `rule`, `status` | |
| The Customer | `customer` | The name, a link to the tab Due diligence of the Customer |
| The alert in words, its extra line, and what the rule cannot tell | `detail`, `note` | "Words and tones" |
| "Raised <instant>" and, for an alert by hand, "by <name>" | `raisedAt`, `raisedBy` | Otherwise "by the platform's check" |
| "Watched as: <band>" | `band` | |
| The subject | `subject`, `accountId` | "The deposit", "The withdrawal" or "The transfer", a link to `/transactions/:id`, `/withdrawals/:id` or `/transfers/:id`; and "The account", a link to `/accounts/:id`. For a caller who may open that page; otherwise text |
| "The numbers are those of your firm's settings at that moment. A later change of the settings changes no alert." | Fixed (R8) | For an alert of a rule with a number |
| The closing | `closed` | "Closed as explained" or "Closed as not explained", "by <name> on <instant>", and the note |
| The review reason | `reviewReason` | When not `null`: "This closing made the due diligence record due for review." with a link to the Review page of the Customer |
| Suspicion records | `suspicionRecords` | When not empty: the link "Suspicion records that name this alert", to `/suspicion-records?customerId=`. No number and no badge |

Two links under the alert, for the person who looks into it: "Account activity", to the tab Due diligence of the Customer, and "Open a suspicion record", to the form with this Customer and this alert.

### Other alerts of this customer

A table from `GET /monitoring-alerts?customerId=`, the open ones first, with the pager: a checkbox on each open one; Alert, as in the list of the firm; Raised; Status. This alert is not in it. With none: "No other alert of this customer."

### Close

A button "Close", for an open alert. It closes this alert and every alert that is ticked in the table.

- It opens a dialog that names the alerts it closes, each by its rule and its day.
- **Outcome**, two radio buttons with a sentence each, nothing preselected:
  - "Explained": "What your firm knows of the customer accounts for what the alert shows. Nothing follows on the platform."
  - "Not explained": "It does not. The customer's due diligence record becomes due for review, when it is approved. This does not say that your firm suspects anything." (R22 to R24).
- **Note**, required, at most 2,000 characters: "What you looked at and what you found."
- Under them: "One person closes an alert. A closed alert is not opened again. A suspicion is a record of its own, and no outcome names one."
- It sends `{ alerts, outcome, note }` with at most 50 ids. A 400 `errors.Alerts`, `errors.Outcome` or `errors.Note` is shown in the dialog. `errors.Alerts` usually means that a colleague closed one in between: the page reads the alert and the table again.
- After a 204 the page reads the alert, the table and the count of the nav again.

---

## Tell the firm

A button in the header of the customer page, on every tab, for everyone who reads the Customer: a TenantAdmin, the Adviser of the Customer and a ComplianceOfficer (R15).

- It opens a dialog. **What you saw**, a text area, required, at most 2,000 characters. **Account**, a select: "No account in particular", then the accounts of the Customer by name, Custodial and External.
- Over the buttons: "This goes to the people of your firm who look at alerts. You will not see it again here, and no answer comes back through the platform. The customer is not told."
- It sends `{ customerId, accountId, note }`, `accountId` `null` for no account.
- After a 201 the dialog shows: "Sent." A holder of the compliance permissions also gets a link to the page of the alert. Every other caller gets no link: the role cannot read the alert (R1).
- A 400 `errors.Note` or `errors.AccountId` is shown at its field.
- Nothing on the customer page changes after it, for any role: no mark, no count, no line.

---

## The account activity

A section "Account activity" on the tab Due diligence, after Relationship and the block "Level of due diligence" that ED7 of [adviser-portal-due-diligence-enhanced.md](adviser-portal-due-diligence-enhanced.md) puts next to it, from `GET …/account-activity`. It is what a person puts beside "Expected deposits in a year" (R35). Everyone who reads the record reads it.

| Shows | From | Notes |
| --- | --- | --- |
| "From <from> to <to>, on Custodial accounts" | `from`, `to` | |
| Expected deposits | `expectedDeposits`, `submission` | The amount with its currency, and "(submission <n>)". "No expectation on an approved record." for `null` |
| Deposits | `deposits` | "<count> deposits", each amount of `byCurrency` with its currency, and, when `folded` is not `null`, "<amount> <currency> in the currency of the expectation". With `complete` `false`: "An amount had no exchange rate and is left out." |
| Payouts | `payouts` | "<count> payouts" and each amount of `byCurrency` |
| Transfers of securities | `inKindTransfers` | "<in> in, <out> out, <changingOwner> that change the beneficial owner" |
| Payers | `payers` | A table: Payer name, Account (masked), Deposits, Last on. Up to 20, as sent |
| "The platform checked the accounts through <instant>." | `checkedThrough` | |
| Alerts | `alerts` | Only when the read carries the field: "<open> open, <closed> closed", a link to `/monitoring-alerts?customerId=` |

- The section puts the two numbers side by side and draws no line, no colour and no percent between them: the rule `ExpectedDeposits` compares, and a person decides.
- An Adviser's read has no `alerts`, and the page draws no row and no placeholder for it.
- A Customer with nothing on Custodial accounts shows zeros and "No payer."

---

## Suspicion records

For a holder of the compliance permissions. Over each of the three pages, one sentence: "This is your firm's own note. The platform reports nothing to anyone, and nobody without this permission can tell that a record exists." (R27, R29).

### The list

`/suspicion-records`, from `GET /suspicion-records`, newest first. The title is "Suspicion records".

| Column | From |
| --- | --- |
| Formed on | `formedOn`, a link to the page of the record |
| Customer | `customer`, the name |
| Status | `status`, a badge |
| Opened | `openedBy`, `openedAt` |
| Decided | `decision`: by whom and when; for `Reported` the day and the reference |

- A filter Status (All; Open; Reported; Not reported), kept in the address as `status=`. The list opens on "All". A filter line for `customerId=`, as the alerts have.
- "New suspicion record" opens the form with no Customer.
- A list with no row reads "No suspicion record."

### The form

`/suspicion-records/new`. It returns to the page of the new record.

| Field | Control | Sent as |
| --- | --- | --- |
| Customer | With `customerId` in the address: the name, as text. Without: an input that lists the Customers whose name or email matches, from `GET /users/customers?search=`, to choose one | `customerId` |
| Formed on | A date input, required, empty when the form opens. "The day the suspicion was formed." | `formedOn` |
| Grounds | A text area, required, at most 4,000 characters. "What is suspected and why, in your firm's words." | `grounds` |
| Alerts | A checkbox for each alert of the Customer, open and closed, as its rule and its day, from `GET /monitoring-alerts?customerId=`. Those of `alerts` in the address are ticked. At most 50 | `alerts` |

- Under Alerts: "A suspicion needs no alert. Naming an alert does not close it." (R25).
- A 400 is shown at its field (`errors.FormedOn`, `errors.Grounds`, `errors.Alerts`).

### One record

`/suspicion-records/:id`.

- **The record**: the Customer, as a link to the tab Due diligence; "Formed on <formedOn>"; the grounds; the alerts it names, each as a link to its page; "Opened by <name> on <instant>"; the status badge.
- **The decision**, for a decided record: "Reported on <reportedOn>, reference <reference>" or "Not reported"; "by <name> on <instant>"; the note. Under it: "A decided record is never changed. A further report, or a suspicion that comes back, is a new record."
- **Decide**, a card for an open record:
  - Two radio buttons, nothing preselected: "Reported" and "Not reported".
  - For "Reported": "Reported on", a date input, required; "Reference", an input, required, at most 100 characters, "The reference the receiver of the report gave."; "Note", optional.
  - For "Not reported": "Note", required, at most 4,000 characters.
  - Over the button: "The platform sends no report and holds no copy of one. "Reported" records what you type here." (R29).
  - It sends `{ decision, reportedOn, reference, note, rowVersion }`, with `reportedOn` and `reference` `null` for "Not reported". A 400 is at its field (`errors.Decision`, `errors.ReportedOn`, `errors.Reference`, `errors.Note`); `errors.Status` shows the server's sentence. A 409 shows the conflict notice, reads the record again and sends nothing again.
- The page shows no count of days since `formedOn` and names no day by which anything is due (R26).

### What stays in the browser

The rules DB1 to DB5 of [adviser-portal-due-diligence.md](adviser-portal-due-diligence.md) hold for an alert and a suspicion record, and two more:

| ID | Rule |
| --- | --- |
| AB1 | The title of the browser tab on the three routes of a suspicion record is the title of the portal with no word of the page. A history of the browser then lists no "suspicion". |
| AB2 | The reads of a suspicion record are not kept by the portal's cache of reads after the page is left: each page reads again when it opens, and a sign-out leaves nothing of one in memory. |

---

## A review reason of an alert

On the Review page and in the list of the firm's reasons ([adviser-portal-due-diligence-review.md](adviser-portal-due-diligence-review.md)), a reason of the kind `MonitoringAlert` reads "An alert of account monitoring (<name of the rule>) was closed as not explained.", with a link "Alert" to `/monitoring-alerts/{alert}`, from its `detail`. Only a caller who may read the reason sees it (R23), and that caller may open the alert.

---

## The nav and "Waiting for someone"

- **Two items join the group Compliance**, after Review reasons, both for a holder of the compliance permissions: **Alerts**, `/monitoring-alerts`, and **Suspicion records**, `/suspicion-records`.
- **Alerts shows a count**: the `totalCount` of `GET /monitoring-alerts?status=Open&pageSize=1`, on the fill `count`, only when above 0. It is the seventh count of the shell.
- **Suspicion records shows no count**, ever, and is in no sum.
- **"Waiting for someone" gains a line**, fourth in the panel, after Review reasons:

| Line | Words | Count | Link | Who |
| --- | --- | --- | --- | --- |
| Alerts | open | The count of the nav item | `/monitoring-alerts` | A holder of the compliance permissions |

- No line, count or word of a suspicion record is on the Dashboard.
- A ComplianceOfficer has no Dashboard and sees the count on the nav only.

---

## Server part

One change, to the Feature Spec that owns the rule, made in place when this file was accepted.

### S1. The prefixes `/monitoring-alerts` and `/suspicion-records`

[bff-adviser-portal.md](../features/bff-adviser-portal.md) R20 and §8.3: the allow-list of the Adviser Portal BFF gains `/monitoring-alerts` (`GET`, `POST`; account-monitoring R1) and `/suspicion-records` (`GET`, `POST`; `suspicion-records.manage`). account-monitoring §8 left both to this cut. The Customer Portal BFF never gets them.

Tests, written first, in `Bff/BffApiTests`: a signed-in session is proxied to `GET /monitoring-alerts` and to `GET /suspicion-records`; a `POST` to each carries its JSON body and the antiforgery header as every write does.

---

## Acceptance (AM)

| ID | Behaviour |
| --- | --- |
| AM1 | The nav shows Alerts and Suspicion records in the group Compliance, after Review reasons, to a caller whose `compliancePermissions` is `true`, and to no other. The five new routes show `/forbidden` for every other caller, who sends none of their calls. |
| AM2 | Alerts shows the `totalCount` of `GET /monitoring-alerts?status=Open&pageSize=1` when above 0; Suspicion records shows no count and adds to no sum. "Waiting for someone" has the line Alerts after Review reasons, and nothing of a suspicion record. |
| AM3 | `/monitoring-alerts` lists the alerts with the columns of its section and the sentence over it. It opens on "Open"; with `customerId` in the address and no status, on "All", with the filter line. The filters are kept in the address and sent as written. The list has no action. |
| AM4 | The page of an alert shows the alert in the words of its rule with its extra line, what the rule cannot tell, who raised it, the band, the subject and the account as links for a caller who may open them, and the sentence about the settings. A rule the page does not know is printed by its name. |
| AM5 | A closed alert shows its outcome, who closed it, when and the note; with a `reviewReason`, the sentence and the link to the Review page. With `suspicionRecords` not empty it shows one link with no number. |
| AM6 | "Other alerts of this customer" lists them, the open ones first, with a checkbox on each open one. "Close" opens a dialog that names this alert and the ticked ones, with the two outcomes and their sentences, nothing preselected, and a required note, and sends `{ alerts, outcome, note }`. After it the alert, the table and the count are read again. |
| AM7 | "Tell the firm" is in the header of the customer page on every tab, for a TenantAdmin, an Adviser and a ComplianceOfficer. It sends `{ customerId, accountId, note }`. After a 201 a holder of the compliance permissions sees a link to the alert and every other caller sees "Sent." and no link. The dialog says that no answer comes back and that the customer is not told. |
| AM8 | After "Tell the firm" nothing on the customer page, the Customers list or an account page differs, for any role. No page that an Adviser can open draws a mark, a count or a word of an alert. |
| AM9 | The tab Due diligence shows the section "Account activity" with the rows of its section, for everyone who reads the record. The row Alerts is drawn only when the read carries `alerts`. Nothing compares the deposits with the expectation by a colour, a mark or a percent. |
| AM10 | `/suspicion-records` lists the records with the columns of its section and the filter. "New suspicion record" opens the form. |
| AM11 | The form opened with `customerId` shows the Customer as text and the alerts of that Customer, those of `alerts` ticked; opened without, it asks for a Customer first. It sends `{ customerId, formedOn, grounds, alerts }` and opens the page of the new record. The date is empty when the form opens. |
| AM12 | The page of a record shows the record and, for an open one, the card "Decide" with the fields of each choice; for a decided one, the decision and no card. "Decide" sends the body as written with the `rowVersion`. A 409 reads the record again and sends nothing again. No page shows a number of days or a day by which anything is due. |
| AM13 | A reason of the kind `MonitoringAlert` reads with its words and the link to its alert, on the Review page and in the list of the firm's reasons. |
| AM14 | No page says "unusual", "suspicious activity", "cleared" or "flagged" of a Customer, and the sentences of R7 and R29 are on the pages named. |
| AM15 | DB1 to DB5 hold for an alert, a note and a suspicion record, and AB1 and AB2 for a suspicion record. |
| AM16 | The server part: the two prefixes (S1), by their tests. |

---

## Tests

The portal tests of `src/AdviserPortal` will be the executable form of the rows. Suggested places:

| Rows | Where |
| --- | --- |
| AM1, AM2 | `layouts/ShellLayout.test.tsx`, "nav groups" and "nav counts"; the Dashboard test "Waiting for someone"; the route cases of `app/router.test.tsx` |
| AM3 | `features/monitoring/AlertsPage.test.tsx` |
| AM4–AM6 | `features/monitoring/AlertPage.test.tsx`, with the alert item of account-monitoring §8.1 and the detail of each rule |
| AM7, AM8 | `features/monitoring/TellTheFirm.test.tsx`, as each role; `features/customers/CustomerDetailPage.test.tsx` and `CustomersListPage.test.tsx` as an Adviser, with a Customer who has alerts |
| AM9 | `features/dueDiligence/DueDiligenceTab.test.tsx`, with the account activity of §8.1 as read by a holder and by an Adviser |
| AM10–AM12 | `features/monitoring/SuspicionRecords.test.tsx` |
| AM13 | `features/review/ReviewPage.test.tsx` and `ReviewReasonsPage.test.tsx` |
| AM14 | A test that reads the sources of `features/monitoring` for the words |
| AM15 | A test that drives the pages of a suspicion record, then reads the title of the tab, `localStorage`, `sessionStorage`, the address and the cache of reads for the grounds and the reference of the fixtures |
| AM16 | Functional tests: "Server part" |

Do not re-prove here what the server decides: what raises an alert, the numbers of a band, what a closing writes, who reads a suspicion record, that a caller without the permission learns nothing.

The pages are looked at in a browser before the cut lands, at a wide and a narrow window, in both themes, on the rich seed, which holds an open alert by hand, an open `NewPayee` alert, one closed as explained, one closed as not explained with its review reason, and a suspicion record decided as reported (account-monitoring §9.1): the list; each alert; the closing dialog; "Tell the firm" as an Adviser; the account activity; the three pages of a suspicion record. A `PayerName` alert is made by hand on a seeded host: a receipt of the simulator's bank with a deposit reference and another payer name.

### Suggested cuts

Each a failing-tests commit and then its code. Each depends only on those before it.

| Cut | What | Rows |
| --- | --- | --- |
| 1 | The server part | AM16 |
| 2 | The words; the list of alerts and the page of one, read only | AM3–AM5 |
| 3 | The other alerts of a Customer, and "Close" | AM6 |
| 4 | "Tell the firm" | AM7, AM8 |
| 5 | The account activity on the tab | AM9 |
| 6 | The suspicion records: the list, the form, the page and its decision | AM10–AM12 |
| 7 | The two items of the nav, the count and the line of the Dashboard; the link of a review reason | AM1, AM2, AM13 |
| 8 | The words, what stays in the browser | AM14, AM15 |

---

## Messages

| Situation | Message |
| --- | --- |
| Over the list of alerts | An alert says that two things the platform holds differ, or that a person wrote a note. It does not say that anything is wrong, and it stops nothing. |
| The settings of an alert | The numbers are those of your firm's settings at that moment. A later change of the settings changes no alert. |
| A closing that raised a reason | This closing made the due diligence record due for review. |
| The outcome "Explained" | What your firm knows of the customer accounts for what the alert shows. Nothing follows on the platform. |
| The outcome "Not explained" | It does not. The customer's due diligence record becomes due for review, when it is approved. This does not say that your firm suspects anything. |
| Under the closing | One person closes an alert. A closed alert is not opened again. A suspicion is a record of its own, and no outcome names one. |
| "Tell the firm" | This goes to the people of your firm who look at alerts. You will not see it again here, and no answer comes back through the platform. The customer is not told. |
| After "Tell the firm" | Sent. |
| No expectation | No expectation on an approved record. |
| An amount with no rate | An amount had no exchange rate and is left out. |
| Over the pages of a suspicion record | This is your firm's own note. The platform reports nothing to anyone, and nobody without this permission can tell that a record exists. |
| Under the alerts of the form | A suspicion needs no alert. Naming an alert does not close it. |
| Over "Decide" | The platform sends no report and holds no copy of one. "Reported" records what you type here. |
| A decided record | A decided record is never changed. A further report, or a suspicion that comes back, is a new record. |
| The list of alerts, nothing open | No alert is open. |

---

## Points confirmed

Each point states the recommendation, which the sections above are written by, and the alternative. All twelve were confirmed as recommended on 2026-12-18.

1. **Alerts are closed on the page of one alert, with the other alerts of the Customer beside it.** Recommended: a closing takes alerts of one Customer (R21), and the person who closes one wants to see what else that Customer has. The list of the firm mixes Customers, so a checkbox there would need a rule for a mixed choice. Alternative: checkboxes on the list of the firm, enabled only under a filter by Customer.
2. **"Tell the firm" is a button in the header of the customer page, for every role that reads the Customer.** Recommended: what a person saw is about the Customer and not about one tab, and an Adviser must find it where they work (PS3). It is a dialog: one text and one select. Alternative: a section on the tab Due diligence, where an Adviser who works on the accounts does not look.
3. **After "Tell the firm" an Adviser sees "Sent." and nothing else, on any page.** Recommended: R15 says that the answer does not come back through the platform, and R37 that no page an Adviser reads marks a Customer. Alternative: a list "What I told the firm" for an Adviser, which needs a read the server does not have, by design.
4. **The account activity is a section of the tab Due diligence, beside the relationship, for everyone who reads the record.** Recommended: it is the number that stands beside "Expected deposits in a year", and the person who prepares a review reads both (R35). It costs one call on a tab that sends three. Alternative: on the Review page only, which an Adviser opens less often; or on the tab Accounts, away from the expectation.
5. **A closed alert has the tone `neutral`, whatever its outcome.** Recommended: "not explained" is no finding and no suspicion (R24), and a tone on it would be read as one. What follows from it has its own badge: "Due for review". Alternative: `attention` for "not explained".
6. **The page of an alert links to the suspicion records that name it with one plain link, for a holder only.** Recommended: the read gives the ids to a holder alone (R28), every reader of the page is a holder, and a person who closes an alert should know that a record names it. It has no number, no badge and no tone, so nothing on the screen stands out to a person who looks over a shoulder. Alternative: no link, and the records are found from their own list.
7. **Suspicion records are a nav item with no count, and nothing of them is on the Dashboard, the Customers list or the customer page.** Recommended: account-monitoring §9 asks for pages "that no other page links to with a count or a mark". The item is in the nav of a holder, where the label says that such a list exists and nothing about any Customer. Alternative: no nav item, and the list reached from the page of the alerts only.
8. **The decision of a suspicion record is a card on the page of the record.** Recommended: the person decides with the grounds in front of them, as on the decision card of a record. Alternative: a page `…/decide`.
9. **The title of the browser tab of a suspicion record names nothing, and its reads are not kept** (AB1, AB2). Recommended: the Act lets few people know that a report exists (section 46; account-monitoring R27), and a browser history and a cache of reads outlive the page. Alternative: the rules of every other page.
10. **A new suspicion record with no alert chooses its Customer by a search.** Recommended: a suspicion may come from a conversation (R25), so the form must open without an alert, and the Customers list has the search already. Alternative: the form only from the page of an alert and from a Customer.
11. **No count of working days and no due day on any page.** Recommended: R26 says so, and a number of days on a page would read as the platform's view of a deadline of the law.
12. **No glossary term.** Recommended: alert, monitoring rule, suspicion record and account activity are terms since KY10. "Tell the firm" is the label of a button.

### Found while writing

- **An alert item names its subject by kind and id, and the Account by id.** The page links to the pages of today and reads nothing of the subject itself: what the rule compared is in `detail`, as it was found (R8).
- **`GET /monitoring-alerts` takes one `customerId` and has no search.** The list of the firm is filtered by a Customer only through a link that carries the id.
- **The tenant item carries `monitoring` for a holder** (R33). No page of this cut reads it: an alert keeps the numbers it used.
- **An Adviser who is also the person the firm asks about an alert** hears of it from a colleague, outside the platform. The closing note may say so.
- **A TenantAdmin of a Tenant that reserves compliance raises an alert by hand and reads none**, as an Adviser does (compliance-role R15).
- **The search of the form of a suspicion record lists every Customer of the firm** for a holder, an officer among them (compliance-role R11).
- **A suspicion record names alerts that may be open.** Its page links to each; closing them is a separate act (R27).

---

### Found while building

- **The account activity follows the block "Level of due diligence"**, which ED7 of the enhanced pages puts next to Relationship. The section of the account activity and DD10 say so since cut 5.
- **"Tell the firm" is in the header for a ComplianceOfficer too**, beside no "Edit" and no "Disable". The dialog asks for the note before it sends ("Write what you saw."), and "Done" closes it after "Sent.". The test of the page of a submission lists the button among those of the header.
- **The dialog of a closing asks for an outcome and a note before it sends** ("Choose an outcome.", "Write what you looked at and what you found."). A refusal of the server is shown in the dialog, and the call's tags read the alert, the table and the count again.
- **The other alerts of a Customer are read 20 to a page**, with the server's pager, and the open ones are put first within the page.
- **The form of a suspicion record reads the Customer item** for the name of a Customer of the address, and up to 100 alerts of the Customer for the checkboxes. The page of a record names its alerts by their rule and day from the same read, and "An alert" for one that is not on it. The form leaves the checks of a day and of the grounds to the server, whose refusals are shown at their fields.
- **AB2 is met by the cache of reads:** the two reads of a suspicion record are dropped as soon as no page uses them, and each page reads again when it opens. A sign-out leaves nothing of them.
- **A review reason of the kind `MonitoringAlert` names its rule** from the `detail`; a rule the page does not know is printed by its name.
- **The guard tests of AM14 and AM15 held from the start.** The test that the page of a record names no day leaves out the grounds, which are the firm's own words.
- **In the browser**, at 1400 and 420 px in both themes with the calls answered from fixtures and not by the backend: nothing needed a change. At a narrow window the tables of alerts and of records scroll as the other tables do.

---

## Where the code and its tests are

The paths are under `src/AdviserPortal/src/`. The fixtures are `test/monitoring.tsx`, with the bodies of account-monitoring §8.1. The server part is `src/BffAdviserPortal/ApiProxy.cs`, tested in `tests/Application.FunctionalTests/Bff/BffApiTests.cs` and `BffCustomer/CustomerBffTests.cs`.

| Part | Code | Tests |
| --- | --- | --- |
| The calls and the words | `features/monitoring/monitoringApi.ts`, `monitoringLabels.ts` | — |
| The list of alerts (AM3) | `features/monitoring/AlertsPage.tsx` | `AlertsPage.test.tsx` |
| One alert, the other alerts and Close (AM4 to AM6) | `features/monitoring/AlertPage.tsx`, `CloseAlertsDialog.tsx` | `AlertPage.test.tsx` |
| Tell the firm (AM7, AM8) | `features/monitoring/TellTheFirm.tsx`; `features/customers/CustomerDetailPage.tsx` | `TellTheFirm.test.tsx` |
| The account activity (AM9) | `features/monitoring/AccountActivitySection.tsx`; `features/dueDiligence/DueDiligenceTab.tsx` | `AccountActivity.test.tsx` |
| The suspicion records (AM10 to AM12) | `features/monitoring/SuspicionRecordsPage.tsx`, `SuspicionRecordForm.tsx`, `SuspicionRecordPage.tsx` | `SuspicionRecords.test.tsx` |
| The nav, the count, the Dashboard line and the routes (AM1, AM2) | `layouts/navGroups.ts`, `navCounts.ts`, `ShellLayout.tsx`; `features/dashboard/WaitingPanel.tsx`; `app/router.tsx` | `layouts/ShellLayout.test.tsx`, `features/dashboard/DashboardPage.test.tsx`, `app/router.test.tsx`, `app/complianceOfficer.test.tsx` |
| A review reason of an alert (AM13) | `features/review/reviewLabels.ts`, `ReviewPage.tsx`, `ReviewReasonsPage.tsx` | `ReviewPage.test.tsx`, `ReviewReasonsPage.test.tsx` |
| The words, what stays in the browser (AM14, AM15) | — | `monitoringWords.test.ts`, `MonitoringBrowser.test.tsx` |

---

## Still open

- The monitoring settings of a Tenant in the Back Office: [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) (accepted and landed 2026-12-18).
- Closing alerts of several Customers at once.
- A recorded read of a suspicion record, and readers fewer than every holder.
- Something for an Adviser after "Tell the firm".
- A search of the list of alerts by Customer.

---

## Changes to other docs

Made on 2026-12-18, when this file was accepted. The rows of the landing are made with the code.

| Doc | Change |
| --- | --- |
| [adviser-portal-nav-groups.md](adviser-portal-nav-groups.md) | "Groups": the items Alerts, with its count, and Suspicion records, with none; the numbers of items of each role. "Counts" and NG7: seven calls. History row |
| [adviser-portal-dashboard-work-first.md](adviser-portal-dashboard-work-first.md) | "Waiting for someone": the line Alerts; seven counts. History row |
| [adviser-portal-due-diligence.md](adviser-portal-due-diligence.md) | DD2, DD10: the account activity on the tab. "Still open": the pages of account monitoring leave it. History row |
| [adviser-portal-due-diligence-review.md](adviser-portal-due-diligence-review.md) | "Words and tones" and "Open reasons": the link of a `MonitoringAlert` reason. "Out": it leaves |
| [adviser-portal-page-structure.md](adviser-portal-page-structure.md) | Routes: the five routes. PS17: "Tell the firm" in the header of the customer page. History row |
| [adviser-portal-page-pass.md](adviser-portal-page-pass.md) | "Tones": the statuses of an alert and of a suspicion record |
| [adviser-portal.md](adviser-portal.md) | Routes: the two lists |
| [README.md](README.md) | The row of this file |
| [features/bff-adviser-portal.md](../features/bff-adviser-portal.md) | §8.3: the two prefixes (S1). History row |
| [features/account-monitoring.md](../features/account-monitoring.md) | §8 and §9: the pages are this file, and the prefixes are added. History row |
| [features/compliance-role.md](../features/compliance-role.md) | R23: the five routes for the role, and "Tell the firm". History row |
| [kyc-roadmap.md](../roadmaps/kyc-roadmap.md) | §9 step 10 and §9.2: accepted. With the code: §3, a page shows and closes an alert |
| [docs/README.md](../README.md), [function-plan.md](../function-plan.md) | "Current work" names this file as open |

---

## History

What changed in this file after it was written. The text of each change is in git.

| Date | Change |
| --- | --- |
| 2026-12-18 | Accepted. The twelve points confirmed as recommended; "Changes to other docs" made. Not landed |
| 2026-12-18 | "The account activity": after the block Level of due diligence, which ED7 puts next to Relationship |
| 2026-12-18 | Landed as written, in eight cuts. "Found while building" and "Where the code and its tests are" added. The pages were looked at in a browser at 1400 and 420 px in both themes, with the calls answered from fixtures and not by the backend |
| 2026-12-18 | "Out": the subject of an alert is a link for a ComplianceOfficer once [adviser-portal-compliance-officer-accounts.md](adviser-portal-compliance-officer-accounts.md) lands. Accepted, not landed |
| 2026-12-18 | The subject of an alert and its account are links for a ComplianceOfficer: [adviser-portal-compliance-officer-accounts.md](adviser-portal-compliance-officer-accounts.md) landed. No rule changed |
| 2026-12-18 | "Out" and "Still open": the Back Office form is [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) (accepted 2026-12-18, not landed). No rule changed |
| 2026-12-18 | The Back Office pages of [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) landed as written. No rule changed |
