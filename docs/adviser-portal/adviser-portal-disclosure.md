---
title: Adviser Portal — Disclosure
status: accepted
language: en
created: 2026-12-24
updated: 2026-12-24
related:
  - README.md
  - frontend-conventions.md
  - adviser-portal.md
  - adviser-portal-advice.md
  - adviser-portal-advice-records.md
  - adviser-portal-page-structure.md
  - adviser-portal-nav-groups.md
  - adviser-portal-page-pass.md
  - adviser-portal-due-diligence.md
  - adviser-portal-advisory-fees.md
  - ../roadmaps/advice-roadmap.md
  - ../features/advice-disclosure.md
  - ../features/advice-records.md
  - ../features/advice-document.md
  - ../features/advisers.md
  - ../features/customers.md
  - ../features/tenants.md
  - ../features/compliance-role.md
  - ../features/advisory-fee-accrual.md
  - ../features/rich-demo-seed.md
  - ../features/bff-adviser-portal.md
  - ../known-issues/resolved/disclosure-compared-by-utc-day.md
  - ../known-issues/resolved/late-advice-of-former-adviser.md
  - ../backoffice/back-office-disclosure.md
  - ../customer-portal/customer-portal-disclosure.md
  - ../glossary.md
---

# Adviser Portal — Disclosure

Portal cut for the disclosure of a firm as its people work with it: they read the firm's disclosure statement, a TenantAdmin writes the adviser statement of each Adviser, and the Customer's Adviser records each time a Customer was given disclosure. It is the second of the three portal specs for the pages of item **AD7** of [advice-roadmap.md](../roadmaps/advice-roadmap.md); the first is [back-office-disclosure.md](../backoffice/back-office-disclosure.md) and the third [customer-portal-disclosure.md](../customer-portal/customer-portal-disclosure.md). It consumes [features/advice-disclosure.md](../features/advice-disclosure.md), accepted and landed (2026-12-23), whose point 1 left the pages to portal specs. Backend contracts live in that Feature Spec. This file owns the page scope, the field bindings, the words and the acceptance rows `DS` in the Adviser Portal.

Before this cut an adviser statement and a disclosure line were written over the API only. The page of an advice record showed nothing of disclosure, and in a Tenant whose disclosure setting is on it could not give a record: it had no words for what is missing.

This cut adds five things.

- The firm's **disclosure statement**, read only, as a nav item.
- The **adviser statement** of an Adviser on the Advisers pages, with the form that writes a new version; and an Adviser's own statement on Profile.
- A section **Disclosure** on the tab Advice of a Customer, with the page of the Customer's disclosure, the form that records a disclosure line, and the page of one line with its acknowledgement and its withdrawal.
- The disclosure **on an advice record**: a line on the page of a record, the words of `Disclosure` among what a record still needs, the give under the firm's setting, and a filter on the list of the firm's records.
- The server part.

It needs **one server change**, in "Server part": the rich seed gives its firm a disclosure statement, its Advisers adviser statements and some of its Customers disclosure lines. No route, table, permission, problem code or BFF prefix: every call is under `/tenants` and `/users`, which the BFF proxies (advice-disclosure §8).

**Status is `accepted`** (2026-12-24), and it landed on 2026-12-24. The sixteen points of "Points confirmed" were confirmed on 2026-12-24, as recommended, and the changes of "Changes to other docs" were made when it was accepted. It was built after [back-office-disclosure.md](../backoffice/back-office-disclosure.md). No mockup was drawn for it: the pages were looked at in a browser before the cut landed ("Tests").

Nothing on a page of this cut says that a disclosure is complete in law, was given in time, or holds what the regulations ask for (advice-disclosure R41; roadmap P1, P6). A page says what the firm wrote, what a person recorded as given, and what the platform counts from that. The portal gives a Customer nothing: a person gives, and records that they did (advice-disclosure R3).

Backend prerequisites (landed):

- `GET /tenants/{tenantId}/disclosure-statement` and `GET …/versions/{number}` (advice-disclosure R35), which a holder of `advice.read` reads for the Tenant of their token.
- The three routes under `/users/advisers/{id}/adviser-statement`, and `GET /users/me/adviser-statement` (advice-disclosure R14, R15).
- The five routes under `/users/customers/{customerId}/disclosures` (advice-disclosure R18, R21, R22, R36, R37).
- `disclosure` on the item of an advice record and on the lines of the two lists, the filter `disclosure`, `Disclosure` in `missing`, and the problem code `disclosure_required` (advice-disclosure R31, R32).
- `disclosure` on the tenant item of `GET /tenants/by-code/{code}` (advice-disclosure R30), which the shell reads already.

Session stays the BFF cookie. All calls go through `/api`.

---

## Current slice

**In**

- The nav item **Disclosure statement** (`/disclosure-statement`) in the group Firm setup, and the page of one version (`/disclosure-statement/versions/:number`). Read only.
- On the page of an Adviser (`/advisers/:id`), for a TenantAdmin: the section **Adviser statement**; the form of a new version (`/advisers/:id/statement/new`); the page of one version (`/advisers/:id/statement/versions/:number`).
- On Profile, for an Adviser: the section **What your firm states about you**, read only.
- On the tab Advice of a Customer: the section **Disclosure**, fourth, under Advice records.
- The page of a Customer's disclosure (`/customers/:id/advice/disclosure`): what the Customer has been given, section by section, the statement about their Adviser, and the disclosure lines.
- The form that records a disclosure line (`/customers/:id/advice/disclosure/new`).
- The page of one line (`/customers/:id/advice/disclosure/:disclosureId`), with "Record the acknowledgement" and "Withdraw".
- On the page of an advice record: the line **Disclosure**; the words of `Disclosure` in "Before this record can be given"; the sentences of the dialog "Give" and the refusal `disclosure_required`. On `/advice-records`: the filter Disclosure.
- The server part.

**Out**

- Writing the disclosure statement and the setting: [back-office-disclosure.md](../backoffice/back-office-disclosure.md). This portal reads both.
- What the Customer reads: [customer-portal-disclosure.md](../customer-portal/customer-portal-disclosure.md).
- Anything that gives a Customer the disclosure: an email, a file to send, a notice in the Customer Portal (advice-disclosure R3). A print or a PDF of the statement (advice-disclosure §2). An Adviser copies the text from the page, or gives the firm's own document.
- A list of the firm's Customers by the state of their disclosure, a count on the nav, a line on the Dashboard, and a mark on the Customers list (point 15). No read gives them (advice-disclosure R39, its point 21).
- A mark on the Advisers list for an Adviser with no statement. The list carries no such field (advice-disclosure R39).
- An adviser statement for a TenantAdmin (advice-disclosure point 9).
- A line that names another Adviser than the one the Customer is assigned to (point 9). The server takes one from a TenantAdmin; the form does not offer it.
- A file with a line, such as the email that was sent or a signed acknowledgement (advice-disclosure §2).
- A change of a line. A wrong line is withdrawn and recorded again (advice-disclosure R17).
- A review reason for a changed statement. [advice-review.md](../features/advice-review.md) raises none (its point 14).

---

## Routes

Routes in **bold** are new.

| Path | Who | Notes |
| --- | --- | --- |
| **`/disclosure-statement`** | TenantAdmin, Adviser, ComplianceOfficer | The firm's disclosure statement, read only |
| **`/disclosure-statement/versions/:number`** | as above | One version |
| **`/advisers/:id/statement/new`** | TenantAdmin | The form of a new version of an adviser statement |
| **`/advisers/:id/statement/versions/:number`** | TenantAdmin | One version of an adviser statement |
| **`/customers/:id/advice/disclosure`** | TenantAdmin, Adviser, ComplianceOfficer | The disclosure of a Customer |
| **`/customers/:id/advice/disclosure/new`** | TenantAdmin, Adviser | The form of a disclosure line |
| **`/customers/:id/advice/disclosure/:disclosureId`** | TenantAdmin, Adviser, ComplianceOfficer | One line |
| `/advisers/:id` | TenantAdmin | Gains the section Adviser statement |
| `/profile` | as today | For an Adviser, gains the section "What your firm states about you" |
| `/customers/:id/advice` | as today | Gains the section Disclosure |
| `/customers/:id/advice/records/:recordId` | as today | The line Disclosure, the words of `Disclosure`, the give |
| `/advice-records` | as today | The filter Disclosure |

- On the two routes under `/disclosure-statement` the nav item Disclosure statement is current. On the routes under `/advisers` the item Advisers is current, as today.
- The pages under `/customers/:id/advice` show the header of the Customer and the tabs with Advice current, and the nav item Customers is current (PS34). The form is a page of its own and returns to the page of the Customer's disclosure (PS8).
- "May write" is as in [adviser-portal-advice.md](adviser-portal-advice.md): a TenantAdmin or an Adviser. A ComplianceOfficer reads the statement, the section, the page of a Customer's disclosure and the page of a line, and sees no action; the form route shows "Your role reads this and does not change it." and sends no call.
- A ComplianceOfficer has no page of an Adviser and reads an adviser statement only where the disclosure of a Customer shows it (compliance-role R11; advice-disclosure R1).
- An Adviser who opens a route under `/advisers` is shown `/forbidden`, as today (C3).

---

## Calls

`C` stands for `/users/customers/{customerId}`. `T` stands for `/tenants/{tenantId}` with the Tenant of the signed-in person. `A` stands for `/users/advisers/{id}`.

| Call | When | Notes |
| --- | --- | --- |
| `GET T/disclosure-statement` | The page Disclosure statement; the form of a line; the page of a version, for the number of the current one | The current version with its texts, the fee schedules of the day and `versions` |
| `GET T/disclosure-statement/versions/{number}` | The page of a version; the form of a line, when an earlier version is chosen | |
| `GET A/adviser-statement` | The page of an Adviser; the form of a new version; the form of a line, for a TenantAdmin, when the versions of the adviser statement are opened | |
| `GET A/adviser-statement/versions/{number}` | The page of a version | |
| `PUT A/adviser-statement` | "Save" of the form | `{ replaces, financialAdviser, reliability, material }` |
| `GET /users/me/adviser-statement` | Profile, for an Adviser only; the form of a line, for an Adviser, when the versions of the adviser statement are opened | Another role would get a 404, and the page does not send it |
| `GET C/disclosures` | The tab Advice; the page of a Customer's disclosure; the form of a line | The state and the lines. The page of an advice record sends no such call: it reads `disclosure` of the item |
| `POST C/disclosures` | "Record" of the form | Returns `{ id }` |
| `GET C/disclosures/{disclosureId}` | The page of a line | With the texts as they were given |
| `POST C/disclosures/{disclosureId}/acknowledgement` | "Record the acknowledgement" | `{ acknowledgedOn, channel, note }` |
| `POST C/disclosures/{disclosureId}/withdraw` | "Withdraw" | `{ note }` |
| `GET /advice-records?…&disclosure=` | The list of the firm's records | The filter |
| `GET /tenants/by-code/{code}` | The shell, as today | `disclosure.adviceNeedsDisclosure` for the sentences of the firm's setting |

The tab Advice sends one read more than today, `GET C/disclosures`. The reads of a Customer's disclosure are read again each time a page is opened (DB5 of [adviser-portal-due-diligence.md](adviser-portal-due-diligence.md)): a line that a colleague recorded is seen on the next visit.

---

## Words

| Value | Shown as |
| --- | --- |
| Section `Products`, `Limits`, `Reliability`, `Fees`, `Conflicts`, `Complaints`, `Duties` | "Products and providers", "Limits of the advice", "Reliability events of the firm", "Fees", "Conflicts of interest and incentives", "Complaints and dispute resolution", "Duties" |
| Stage `NatureAndScope` | "When the nature and scope of the advice is known", and in a sentence "the first stage" |
| Stage `Advice` | "With the advice", and in a sentence "the second stage" |
| State of a section: `NotGiven`, `Given`, `Changed` | "Not given", "Given", "Changed since it was given" |
| State of the adviser statement: `NoStatement`, `NotGiven`, `Given`, `Changed` | "No statement written", "Not given", "Given", "Changed since it was given" |
| State of a stage: `Complete`, `Incomplete` | "All given", "Not all given" |
| `disclosure.natureAndScope` of a given record: `Complete`, `Incomplete`, `null` | "all given", "not all given", "not kept" |
| `channel` | The words of [adviser-portal-advice-records.md](adviser-portal-advice-records.md), "Words" |
| `inWriting` `true` | "In writing" |
| `inWriting` `false`, `writtenOffered` `true` | "Not in writing. The customer was told that it is available in writing on request." |
| `inWriting` `false`, `writtenOffered` `false` | "Not in writing. The customer was not told that it is available in writing." |
| `financialAdviser` `true` | "<name> is a financial adviser and gives advice on behalf of your firm." |
| `financialAdviser` `false` | "Your firm states that <name> is not a financial adviser who gives advice on its behalf." |
| `reliability` `null` | "Your firm states no reliability event for <name>." |
| `material` of a version of an adviser statement | "A material change", "Not a material change" |
| `missing` `Disclosure` | "The disclosure of the first stage is not all given now" |

The names of the sections are those of the Back Office ([back-office-disclosure.md](../backoffice/back-office-disclosure.md), "Words"). The headings a Customer reads are those of the advice document (advice-document R27).

No word of this cut has a tone of its own. A state of a section, of the adviser statement and of a stage is plain text: each says what the lines hold, and none says that something is wrong. The entry of `Disclosure` in "Before this record can be given" is in the tone of that list, as every other entry is. The words "complete", "incomplete", "compliant", "valid" and "in time" are on no page of this cut, but where the sentence under the section Disclosure says that the count does not mean "in time" (DS31).

---

## The firm's disclosure statement

`/disclosure-statement`, the nav item **Disclosure statement** in the group Firm setup, for a TenantAdmin, an Adviser and a ComplianceOfficer, with no count. From `GET T/disclosure-statement`.

Over the page: "Your firm's own words about itself and its advice. You give them to a customer, and then you record on the customer's Advice tab that you did. The platform sends a customer nothing."

- "Version <n>, written <instant>", and "What this version changed: <text>" when `changeNote` holds something.
- For version 0: "Your firm has no disclosure statement yet. It is written with the platform team, in your firm's own words. Until then there is nothing to record as given." Nothing else is shown.
- The seven sections in their order, under the two headings of their stages. Each shows its name, its text as paragraphs or "No text. Your firm states nothing here.", and "Last changed materially in version <n>".
- Under the text of "Fees", from `advisoryFeeSchedules`: "Advisory fee schedules today", one block per currency, "<currency>, from <effectiveFrom>", with its bands as a table (From, Rate a year). With an empty list: "Your firm has no advisory fee schedule today." Under it: "The rates are read from your firm's fee schedules. A customer who is given this section is shown the rates of that day." A TenantAdmin and an Adviser get a link "Advisory fees" to `/fees/advisory`; a ComplianceOfficer gets none.
- "Versions": a table of `versions`, the latest first: Version (a link to its page), Written, Changed materially (the names, or "Nothing"), What it changed (`changeNote`, or "—").
- Under the page: "A new version is written with the platform team."

**The page of a version**, `/disclosure-statement/versions/:number`: that version with the heading "Version <n> of your firm's disclosure statement", its change note and its seven sections; a section whose `changedIn` is its number also says "Changed materially in this version". When it is not the current one: "This version is no longer the current one. The disclosure lines that name it still read by it." It shows no fee schedule. A number that is no version shows "Not found".

---

## The adviser statement

### On the page of an Adviser

`/advisers/:id`, for a TenantAdmin, a section **Adviser statement** under the details, from `GET A/adviser-statement`.

| Shows | From | Notes |
| --- | --- | --- |
| "No statement written. Your firm states nothing about <name> for its disclosure." | `version` 0 | Nothing else of the section but the button |
| "Version <n>, written <instant> by <name>" | `version`, `writtenAt`, `writtenBy` | |
| The sentence of `financialAdviser` | `financialAdviser` | |
| "Reliability events" with the text, or the sentence of `null` | `reliability` | |
| "Last changed materially in version <n>" | `changedIn` | |
| "Versions": a link per version, "Version <n>, written <instant>" with the words of `material` | `versions` | The latest first. Left out with one version or none |
| "Write a statement" for version 0, else "Write a new version" | | Opens the form |

Under the section: "A customer who is given this statement reads it. It says what your firm states. The platform looks nothing up."

While the Tenant's `adviceNeedsDisclosure` is `true` and the version is 0: "Your firm gives advice only after its disclosure. No advice record can be given to a customer of <name> until a statement is written."

### The form of a new version

`/advisers/:id/statement/new`. It reads the current version and starts with its content.

| Field | Sends | Notes |
| --- | --- | --- |
| "Is <name> a financial adviser who gives advice on behalf of your firm?" Yes or No | `financialAdviser` | Required. For version 0 neither is chosen to start |
| "Reliability events" | `reliability` | At most 2,000 characters; empty sends `null`. The hint: "Each reliability event that happened to this person, with enough detail to identify it and its date. Leave it empty when your firm states none." Under it: "This is information about a person. Every customer who is given this statement reads it." |
| "Does this version change the statement materially?" Yes or No | `material` | Required, and neither is chosen to start. The hint: "Yes: a customer who was given the earlier statement then reads as changed, until they are given this one. No: nothing is asked of anyone. An event that leaves the text only because its 5 years have passed is one case for No." For the first version the question is not asked, "A first statement always counts as a change." is shown, and `true` is sent |

Under "Save": "A version is never changed or removed. A correction is another version."

"Save" sends `PUT A/adviser-statement` with `replaces`, the number of the version the form was read from, and opens the page of the Adviser, which says "Version <n> is now the statement about <name>." A 400 is shown at its field. A 409 says "Someone wrote a new version while this form was open. Open the adviser's page and make your change again." with a link, and what was typed stays on the screen until the person leaves. "Cancel" returns to the page of the Adviser and sends nothing.

### The page of a version

`/advisers/:id/statement/versions/:number`: the rows of the section for that version, with the heading "Version <n> of the statement about <name>" and, when it is not the current one, "This version is no longer the current one. The disclosure lines that name it still read by it." No action.

### On Profile

`/profile`, for an Adviser, a section **What your firm states about you**, from `GET /users/me/adviser-statement`: the sentence of `financialAdviser` with "You are" in the place of the name ("You are a financial adviser and give advice on behalf of your firm.", "Your firm states that you are not a financial adviser who gives advice on its behalf."), "Reliability events" with the text or "Your firm states no reliability event for you.", and "Version <n>, written <instant>". For version 0: "Your firm has written no statement about you." Under it: "A TenantAdmin of your firm writes this, and your customers read it when you give it to them. Tell a TenantAdmin when it is wrong." The page shows no earlier version and no action. A TenantAdmin and a ComplianceOfficer see no such section, and the page sends no such call for them.

---

## The disclosure of a Customer

### The section Disclosure

On the tab Advice, fourth, under Advice records. From `GET C/disclosures`.

| Shows | From | Notes |
| --- | --- | --- |
| "When the nature and scope of the advice is known: all given." Or "…: not all given." with what is not, as a list: "Not given: <names>." "Changed since it was given: <names>." "The statement about <adviser>: <state in words>." | `natureAndScope`, `sections`, `adviser` | Each part of the list only when it applies. The statement about the Adviser is named for every state but `Given` |
| "With the advice: all given." Or "…: not all given." with the same list for its two sections | `advice`, `sections` | |
| "Your firm has no disclosure statement, so there is nothing to give yet." | `statementVersion` 0 | In the place of the two rows above when the Adviser has no statement either |
| "<n> disclosure lines. The latest was given on <day>." or "Nothing is recorded as given." | `lines` that are in force | |
| "Your firm gives advice only after the disclosure of the first stage." | The Tenant's `adviceNeedsDisclosure` | Only while it is `true` |
| A link "Open the disclosure" to the page, and for a person who may write the button "Record a disclosure" | | |

Under the section, always: "This counts what people of your firm recorded as given. It does not say that the customer was given it in time, or that the texts hold what the regulations ask for." (advice-disclosure R27, R41).

### The page of a Customer's disclosure

`/customers/:id/advice/disclosure`. From `GET C/disclosures`. Top to bottom:

| Block | Shows | Notes |
| --- | --- | --- |
| Summary | The rows and the sentences of the section, without its link | |
| Your firm's statement, version <n> | A table with one row for each entry of `sections`, under the two headings of their stages: Section, State, Given, Changed since | Below. The heading links to `/disclosure-statement` |
| The statement about the customer's adviser | Below | `adviser` |
| Disclosure lines | A table of `lines`, the latest `givenOn` first: Given on, How, What, Acknowledged, Recorded, Status | Below |
| "Record a disclosure" | | For a person who may write |

The table of the statement:

- **State**: the words of the state.
- **Given**: "<day>, version <m>" as a link to the page of that line, from `given`; "—" for `NotGiven`.
- **Changed since**: for each entry of `changes`, "Version <k>, written <instant>: <changeNote>", or "Version <k>, written <instant>. No note." With none: "—".
- On the row of "Fees", when `feeScheduleChangedOn` is not `null`: "A new advisory fee schedule took effect on <day>, after the customer was given this section. The state does not change by it: your firm writes a new version when it holds that the change is material." (advice-disclosure R28).
- Under the table, when the current version has a section with no text: "Not listed, because your firm's statement has no text for them: <names>."
- With `statementVersion` 0 the table is left out, and the block says "Your firm has no disclosure statement yet."

The statement about the Adviser:

- "<name>" with the state in words, and for `Given` and `Changed` "Given on <day>, version <m>" as a link to the line.
- The sentence of `financialAdviser`, and "Reliability events" with the text or the sentence of `null`; "Version <n>, last changed materially in version <c>".
- For `NoStatement`: "Your firm has written no statement about <name>." and, for a TenantAdmin, a link "Write it" to `/advisers/<id>`; for an Adviser "A TenantAdmin of your firm writes it."
- Under it: "This is the adviser the customer is assigned to now. A line that names another adviser does not count here." (advice-disclosure R26).

The table of the lines:

- **How**: the channel in words, and "in writing" or "not in writing".
- **What**: "<names of the sections> (version <m>)", and on a line of its own "The statement about <name>, version <v>" when the line names one.
- **Acknowledged**: the day, or "—".
- **Recorded**: the instant and the name.
- **Status**: "Withdrawn" for a withdrawn line, and nothing else. A withdrawn line is in muted text.
- A row opens the page of the line. With no line: "No disclosure line yet."

### The form of a disclosure line

`/customers/:id/advice/disclosure/new`. It reads `GET C/disclosures` and `GET T/disclosure-statement`.

Over the form: "Record what the customer was really given, on the day they were given it. The platform sends nothing: recording a line gives the customer nothing."

| Field | Sends | Notes |
| --- | --- | --- |
| "Given to the customer on" | `givenOn` | A date, today to start |
| "How" | `channel` | A select of the channels, with nothing chosen to start |
| "Was it given in writing?" Yes or No | `inWriting` | Neither chosen to start. The hint: "On paper, in an email or as a file." |
| "Was the customer told that it is available in writing on request?" Yes or No | `writtenOffered` | Shown, and required, only with No above; else `null` is sent. Under the two questions: "The platform refuses nothing because of either answer. It keeps what you state." |
| "Version of your firm's statement" | `statementVersion` | A select of `versions`, each as "Version <n>, written <instant>", the current one to start. Shown only when there is more than one version. The hint: "Choose the version the customer was given." Sent only with a ticked section, else `null` |
| A checkbox for each section that has a text in the chosen version, under the two headings of their stages | `sections` | Below. None is ticked to start |
| "The statement about <adviser>" (a checkbox) | `adviserId`, `adviserVersion` | Below. Not ticked to start. Both are sent only when it is ticked, else `null` |
| "Note" | `note` | At most 1,000 characters; empty sends `null`. The hint: "For example that a change was explained in words. The customer does not read this note." |

The sections:

- Beside each section, while the current version is chosen: the state of the Customer in words, with the day for `Given` ("Given on <day>"). With an earlier version chosen no state is shown, and the page reads `GET T/disclosure-statement/versions/{number}` for the sections that have a text in it.
- Each section has "Read the text", folded shut to start, which shows the text of the chosen version, and for "Fees" the sentence "The customer is shown the advisory fee rates of the day you enter."
- With `statementVersion` 0: "Your firm has no disclosure statement yet." and no checkbox.

The statement about the Adviser:

- It is the statement of the Adviser the Customer is assigned to, from `adviser` of the read, at its current version, with its state in words beside it and "Read it", folded shut, with the two sentences of the statement.
- "Another version", folded shut, offers the earlier versions as a select. It reads `GET A/adviser-statement` for a TenantAdmin and `GET /users/me/adviser-statement` for an Adviser, who is that Adviser.
- For `NoStatement` there is no checkbox, and the sentence of the page says who writes the statement.

Under the fields: "A line cannot be changed after it is recorded: a wrong one is withdrawn and recorded again. The customer reads the line in their portal, with the texts of the version you name."

The page checks that there is a day, a channel and an answer to each question that is shown, and that a section or the statement about the Adviser is ticked: "Tick what the customer was given." Every other check is the server's. A 400 is shown at its field by its key: `errors.GivenOn` at the day, `errors.Sections` over the sections, `errors.StatementVersion` and `errors.AdviserVersion` at their selects, `errors.AdviserId` at the checkbox of the statement.

"Record" sends `POST C/disclosures` and opens the page of the Customer's disclosure, where the state is read from the server. The form works out no state. The button is disabled while its request is on its way: the route takes no `Idempotency-Key`, and a second equal request makes a second line (advice-disclosure R18). "Cancel" returns to that page and sends nothing.

### The page of one line

`/customers/:id/advice/disclosure/:disclosureId`. From `GET C/disclosures/{disclosureId}`.

| Block | Shows | From |
| --- | --- | --- |
| Heading | "Disclosure of <day>", and "Withdrawn" for a withdrawn line | `givenOn`, `withdrawn` |
| How | "Given on <day>, <channel>." and the words of `inWriting` and `writtenOffered` | |
| The statement of <firm>, version <n> | Each section the line names, in the order of the statement, with its name and its text as that version has it | `firm`, `statement`. Left out when `statement` is `null` |
| Advisory fee rates on <day> | One block per currency with its first day and its bands | `advisoryFeeSchedules`. Only when the line names "Fees"; an empty list shows "Your firm had no advisory fee schedule on that day." |
| The statement about <name>, version <n> | The sentence of `financialAdviser`, and "Reliability events" with the text or the sentence of `null` | `adviser`. The name is the one the line kept. Left out when `adviser` is `null` |
| Note | The text | Left out when `null` |
| Recorded | "Recorded <instant> by <name>" | `recordedBy`, `recordedAt` |
| Acknowledgement | "The customer acknowledged it on <day>, <channel>." with the note, and "Recorded <instant> by <name>"; or "No acknowledgement recorded." | `acknowledgement` |
| Withdrawn | "Withdrawn <instant> by <name>: <note>" | `withdrawn` |

Under the blocks, for a line in force: "The customer reads this line in their portal, with these texts, without the notes and without who recorded it." For a withdrawn line: "The customer no longer reads this line, and it counts for nothing."

Actions, for a person who may write and a line in force:

| Action | When | What it does |
| --- | --- | --- |
| "Record the acknowledgement" | The line has none | A dialog: "The customer said so on" (a date, today to start, not before the day of the line), "How" (a select of the channels) and a note with the hint "The customer does not read this note." The sentences: "Record that the customer told your firm they received this. It is recorded once and cannot be changed: if it is wrong, the line is withdrawn and recorded again. The platform asks for no acknowledgement." Sends the acknowledgement and reads the line again |
| "Withdraw" | Always | A dialog with a required note and the sentences: "Withdraw a line that was recorded by mistake: under the wrong customer, twice, or with the wrong version. It then counts for nothing, and the customer no longer reads it. It stays on the file. An advice record that was given while it counted is not changed. A withdrawal cannot be taken back." Sends the withdrawal and reads the line again |

Neither route takes a `rowVersion`, and neither answers 409 (advice-disclosure, "Found while building"). A 400 keeps the dialog open with the server's sentence and reads the line again, since a colleague may have acknowledged or withdrawn it. Every other failure keeps the dialog open with what was typed and says "The request failed." A dialog closes when its request succeeded, and not before.

---

## Disclosure on an advice record

The page of a record and the list are those of [adviser-portal-advice-records.md](adviser-portal-advice-records.md). This section says what they gain.

**The line Disclosure**, on the page of a record, under "What it rests on":

- For a record in preparation, from `disclosure` of the item: "Disclosure of the first stage: all given." or "…: not all given.", then "As it is now. The give looks at the day of the advice.", and a link "Disclosure" to the page of the Customer's disclosure. While the Tenant's `adviceNeedsDisclosure` is `true`: "Your firm gives advice only after it."
- For a record that is given or withdrawn: "On the day of the advice the disclosure of the first stage was all given." or "…was not all given.", from what the give kept. For `null`: "Whether the disclosure was given was not kept: this record was given before the platform kept it." The link "Disclosure" is shown here too.
- The line has no tone, with the setting on too.

**What a record still needs.** The list "Before this record can be given" shows the name `Disclosure` in the words of "Words", last, as a link to the page of the Customer's disclosure. The server sends the name only while the firm's setting is on (advice-disclosure R32).

**"Give" and the name `Disclosure`.** "Give" stays disabled while anything else is missing. When `Disclosure` is the only name, "Give" is enabled, and under the list the page says: "You can give this record if the customer was given all of the first stage on or before the day of the advice. The platform looks at that day, and not at today." The sentence "Nothing is missing. You can give this record." is shown only with no name at all.

**The dialog "Give"** gains, over its three sentences:

- While the setting is on: "Your firm gives advice only after its disclosure. The platform looks at the disclosure as it was on the day you enter."
- While the setting is off and `disclosure` of the item reads `Incomplete`: "The disclosure of the first stage is not all given now. Your firm does not ask for it before a give. The record keeps whether it was all given on the day you enter."
- A 400 `disclosure_required` shows the title and the detail of the problem in the dialog, with the link "Disclosure", keeps the dialog open with what was typed, and reads the record again (AR7).
- The statement that counts is that of the Adviser who gave the advice. A TenantAdmin chooses that person in the dialog, and an Adviser is told that the record keeps them ([adviser-portal-advice-records.md](adviser-portal-advice-records.md) AR41; accepted and landed 2026-12-24).

**The list of the firm's records**, `/advice-records`, gains a fourth filter, Disclosure (All, All given, Not all given), kept in the address and sent as `disclosure=Complete` or `disclosure=Incomplete`. While it is set, under the filters: "Given and withdrawn records by what they kept on the day of the advice; records in preparation by how it is now." The table gains no column. The section Advice records of the tab does not change.

A ComplianceOfficer sees the line, the entry of the list and the filter, and no action.

---

## Server part

One change, to the Feature Spec that owns the rule.

### S1. The rich seed

[rich-demo-seed.md](../features/rich-demo-seed.md) gains a rule: on a full run, after the review of advice of its R41, the firm of the seed gets a disclosure statement, its Advisers adviser statements, and the first three Customers of the Custodial accounts of its R19 disclosure lines, each written through the commands of the feature by the person who writes it in the product, with invented texts (roadmap P10; advice-disclosure point 22). The order is the order below.

1. The SystemAdmin of rich-demo-seed R30 writes version 1 of the disclosure statement of tenant `demo`, with a text in `Products`, `Limits`, `Fees`, `Conflicts`, `Complaints` and `Duties`, and none in `Reliability`. Every text starts with "Sample text of a made-up firm."
2. The demo TenantAdmin writes version 1 of the adviser statement of every Adviser of the firm: `financialAdviser` `true`, `reliability` `null`.
3. The Adviser of the second Customer records two lines for that Customer, both of the run day, by `Email` and in writing: one with `Products`, `Limits`, `Fees` and `Conflicts` of version 1 and their own adviser statement, and one with `Complaints` and `Duties`. They record an acknowledgement of the first.
4. The Adviser of the first Customer records one line with `Products` of version 1 and withdraws it, with the note `Sample data: recorded under the wrong customer.`
5. The same SystemAdmin writes version 2 with another text of `Fees`, `materialChanges` `["Fees"]` and the change note `Sample data: an invented change of the fee text.`
6. The Adviser of the third Customer records one line of the run day, `InPerson`, not in writing and with `writtenOffered` `true`, with every section of version 2 that has a text and their own adviser statement, and the note `Sample data: an invented meeting.`

So the first Customer has a withdrawn line and reads `NotGiven` everywhere; the second reads `Changed` for `Fees`, with the first stage `Incomplete` and the second `Complete`; the third reads both stages `Complete`; and every other Customer has no line. Every seeded Tenant keeps the setting off.

The step is `RichSeedDisclosure`. A top-up run writes none of it (rich-demo-seed R4). `TestSeed` and the demo seed do not change.

Every line of the seed is of the run day, which here is the day in New Zealand at the moment the line is recorded, since a line cannot name a version before the day it was written (advice-disclosure R18, R29). The advice records of rich-demo-seed R40 were given on earlier days, so each of them keeps `Incomplete`.

Test, in `RichSeed/RichSeedWholeRunTests`: a whole run leaves the three Customers in their states, two versions of the statement and a statement for each Adviser, and a second run changes nothing.

---

## Acceptance (DS)

| ID | Behaviour |
| --- | --- |
| DS1 | The nav shows the item Disclosure statement in the group Firm setup to a TenantAdmin, an Adviser and a ComplianceOfficer, with no count. A ComplianceOfficer sees the group Firm setup with this one item. |
| DS2 | `/disclosure-statement` shows the version with when it was written and its change note, the seven sections in their order under the two headings of their stages, each with its name in the words of "Words", its text and `changedIn` in words, and the table of versions. A section with no text shows its sentence. |
| DS3 | For version 0 the page shows its sentence and nothing else. The page has no action for any role, and says who writes a new version. |
| DS4 | Under "Fees" the page shows the advisory fee schedules of the read, the sentence for an empty list and the sentence about the day. The link "Advisory fees" is shown to a TenantAdmin and an Adviser, and not to a ComplianceOfficer. |
| DS5 | The page of a version shows that version with "Changed materially in this version" on each section whose `changedIn` is its number, says that it is no longer current when it is not, and shows no fee schedule. A number that is no version shows "Not found". |
| DS6 | The page of an Adviser shows the section Adviser statement: the version with who wrote it and when, the sentence of `financialAdviser`, the reliability events or the sentence for none, `changedIn`, the links to the versions and the button. For version 0 it shows its sentence and "Write a statement". |
| DS7 | While the Tenant's `adviceNeedsDisclosure` is `true` and the Adviser has version 0, the section shows the sentence of the firm's setting; else it does not. |
| DS8 | The form of an adviser statement starts with the current version. Neither answer of the question about a material change is chosen to start, and "Save" is disabled until both questions have an answer. For the first version that question is not asked, its sentence is shown, and `material` `true` is sent. |
| DS9 | "Save" sends `replaces`, `financialAdviser`, `reliability` (`null` when empty) and `material`, and opens the page of the Adviser with its sentence. A 400 is shown at its field. A 409 shows its sentence and the link, and what was typed stays. |
| DS10 | The page of a version of an adviser statement shows that version with no action, and says when it is no longer the current one. An Adviser is shown `/forbidden` on the routes under `/advisers`. |
| DS11 | Profile shows the section "What your firm states about you" to an Adviser, from `GET /users/me/adviser-statement`, with the sentence for version 0 and with no action. For a TenantAdmin and a ComplianceOfficer the section is not shown and the call is not sent. |
| DS12 | The tab Advice shows the section Disclosure fourth, under Advice records, from one call to `GET C/disclosures`: each stage with "all given" or "not all given", and with what is not given, what changed and the state of the statement about the Adviser, each only when it applies. |
| DS13 | The section shows the number of lines in force with the day of the latest, or its sentence for none; the sentence of the firm's setting only while it is on; the sentence that says what the count does not mean; the link to the page; and "Record a disclosure" only for a person who may write. |
| DS14 | The page of a Customer's disclosure shows the table of the statement: a row for each section of the read under the heading of its stage, with its state in words, the line it was given by as a link with the day and the version, and each change since with its version, its instant and its note or "No note." |
| DS15 | The row of "Fees" shows the sentence of a new fee schedule when `feeScheduleChangedOn` is set, and not otherwise. The sections with no text are named under the table. With version 0 the table is left out and the block says so. |
| DS16 | The block of the Adviser shows the name, the state in words, the line it was given by, the two sentences of the statement and its sentence about the Adviser of today. For `NoStatement` it shows its sentence, with the link "Write it" for a TenantAdmin only. |
| DS17 | The table of the lines lists every line of the read, withdrawn ones too, with the columns as written, "Withdrawn" in the column Status and muted text for a withdrawn line. A row opens the page of the line. With none: "No disclosure line yet." |
| DS18 | The form of a line starts with today's date, no channel, no answer to the question about writing, the current version, and no section and no adviser statement ticked. The second question is shown only with "No" to the first. |
| DS19 | The form offers a checkbox for each section that has a text in the chosen version, with the state of the Customer beside it while the current version is chosen, and "Read the text" with the text of that version. Choosing an earlier version reads that version, offers its sections, shows no state and keeps no tick of a section that has no text in it. |
| DS20 | The form offers the statement about the Adviser the Customer is assigned to, at its current version, with its state. "Another version" reads the versions with the call of the role and offers them. For `NoStatement` it offers no checkbox. With version 0 of the firm's statement it offers no section. |
| DS21 | "Record" is not sent while a day, a channel or an answer is missing, or while nothing is ticked, and the form says which. It sends `statementVersion` only with a section, `adviserId` and `adviserVersion` only with the tick, and `writtenOffered` only with "No". It is disabled while its request is on its way. |
| DS22 | After a 201 the form opens the page of the Customer's disclosure. A 400 is shown at its field by its key. "Cancel" sends nothing. |
| DS23 | The page of a line shows how it was given, the sections it names with the texts as its version has them, the fee rates of its day only when it names "Fees", the statement about the Adviser with the name the line kept, the note, who recorded it, the acknowledgement or its sentence for none, and the withdrawal. It says what the Customer reads of it. |
| DS24 | "Record the acknowledgement" is shown for a line in force that has none, to a person who may write. Its dialog sends `acknowledgedOn`, `channel` and `note`, shows its sentences, and reads the line again after a 204 and after a 400. |
| DS25 | "Withdraw" is shown for a line in force, to a person who may write. Its dialog has a required note and its sentences, sends the withdrawal and reads the line again. A withdrawn line shows no action. A request that failed keeps the dialog and what was typed, and says so. |
| DS26 | The page of a record in preparation shows the line Disclosure from `disclosure` of the item, with its sentence about the day and the link, and the sentence of the firm's setting only while it is on. The page of a record that is given or withdrawn shows what the give kept, and the sentence for `null`. |
| DS27 | "Before this record can be given" shows `Disclosure` in its words, last, as a link. With `Disclosure` as the only name "Give" is enabled and the page shows its sentence about the day; with any other name "Give" is disabled, as before. |
| DS28 | The dialog "Give" shows the sentence of the setting while it is on, and the sentence of an incomplete first stage while it is off and the item reads `Incomplete`. A 400 `disclosure_required` shows the title and the detail of the problem with the link, keeps the dialog and what was typed, and reads the record again. |
| DS29 | `/advice-records` has the filter Disclosure with its three choices, kept in the address and sent as `disclosure`, and shows its sentence while it is set. The table has the columns it had. |
| DS30 | A ComplianceOfficer sees the statement, the section, the page of a Customer's disclosure, the page of a line, the line on a record and the filter, with no action anywhere, and the form route shows the sentence for the role and sends no call. The role is sent no call under `/users/advisers`. |
| DS31 | No page of this cut holds the words "complete", "incomplete", "compliant", "valid" or "in time", but in the one sentence under the section Disclosure that says what the count does not mean, and no state is drawn in a tone. No page ticks a section for the person. |
| DS32 | DB1, DB3, DB4 and DB5 of [adviser-portal-due-diligence.md](adviser-portal-due-diligence.md) hold for the reliability events of an Adviser and for the note of a line, of an acknowledgement and of a withdrawal: nothing of them is in storage, in an address, in the console or in the title of the browser tab. |
| DS33 | The server part: the rich seed (S1), by its test. |

---

## Tests

The portal tests of `src/AdviserPortal` are the executable form of the rows. Their fixtures, the three Customers of advice-disclosure §1.1 among them, are in `src/test/disclosure.tsx`.

| Rows | Where |
| --- | --- |
| DS1 | `layouts/ShellLayout.test.tsx`; `app/complianceOfficer.test.tsx` |
| DS2–DS5 | `features/disclosure/DisclosureStatementPage.test.tsx` |
| DS6–DS10 | `features/disclosure/AdviserStatement.test.tsx`; `app/router.test.tsx`, for DS10 |
| DS11 | `features/profile/ProfilePage.test.tsx` |
| DS12, DS13 | `features/disclosure/DisclosureSection.test.tsx` |
| DS14–DS17 | `features/disclosure/CustomerDisclosurePage.test.tsx` |
| DS18–DS22 | `features/disclosure/DisclosureLineFormPage.test.tsx` |
| DS23–DS25 | `features/disclosure/DisclosureLinePage.test.tsx` |
| DS26–DS28 | `features/advice/AdviceRecordDisclosure.test.tsx`, with both values of the setting of the Tenant |
| DS29 | `features/advice/AdviceRecordsPage.test.tsx` |
| DS30 | `app/complianceOfficer.test.tsx`; `features/advice/AdviceRecordDisclosure.test.tsx` |
| DS31 | `features/disclosure/disclosureWords.test.ts`, which reads the sources of `features/disclosure` for the words, the tones and a tick the page sets |
| DS32 | `features/disclosure/DisclosureBrowser.test.tsx` |
| DS33 | `RichSeed/RichSeedDisclosureChecks.cs` of `tests/Application.FunctionalTests`, called by `RichSeedWholeRunTests` |

What the server decides is not proved here: the state of a section and of a stage, which version a line may name, the gate of the setting, who may read a Customer.

The pages were looked at in a browser before the cut landed, at 1280, 800 and 390 pixels, in both themes, with the calls answered from fixtures: the three Customers of advice-disclosure §1.1 at three of its days, a firm with version 0, and an Adviser with no statement.

### Settled while building

- **A stage of the firm's statement none of whose sections has a text** says "Your firm's statement has no text for it." under its heading, on the page of a Customer's disclosure.
- **The form of a line has nothing to offer only when the firm has version 0 and the Adviser has no statement.** With one of the two it stands, and offers that one.
- **"Another version" of the statement about the Adviser is offered only with more than one version.** It lists every version. With an earlier one chosen the page shows "Version <n>" in the place of the state, and no "Read it".
- **Yes to "Was it given in writing?" clears the second answer**, and a tick of a section that has no text in the chosen version is dropped and does not come back (DS18, DS19).
- **What the form of a line asks for**: "Enter the day.", "Choose how it was given.", "Answer Yes or No." and "Tick what the customer was given.", each at its field.
- **The sentence about the advisory fee schedule stands in the cell "Changed since"**, under "—" when no version changed the section.
- **"A TenantAdmin of your firm writes it." is shown to a ComplianceOfficer too**, and not only to an Adviser (DS16).
- **The amounts and the rates of a fee schedule are written without the places of the currency**, such as `500,000` and `0.75%`. No page of this cut reads the currencies.
- **The title of the dialog is "Withdraw this line"**, since the page of an advice record has a "Withdraw" of its own.

---

## Points confirmed

Each point states the recommendation, which the sections above are written by, and the alternative. All sixteen were confirmed on 2026-12-24, as recommended.

1. **The firm's statement is a nav item in Firm setup, read only.** Recommended: the platform sends nothing, so an Adviser needs the texts to give them, and a ComplianceOfficer reads what the firm states. It is the firm's document, beside Fees and Advisers. Alternative: no nav item, and the texts only where a line is recorded, behind "Read the text".
2. **The adviser statement is a section of the page of an Adviser, with a form and a page of a version.** Recommended: a TenantAdmin writes every other field of an Adviser there (advisers R1). Alternative: a tab on the Advisers page with the statements of all Advisers in one table, which needs a read per Adviser.
3. **An Adviser reads their own statement on Profile.** Recommended: the Feature Spec gives the Adviser a read of their own (its story 4), and Profile is the page about the person. Alternative: on the page of the firm's statement, under the sections.
4. **A section on the tab Advice, fourth, and a page for the rest.** Recommended: the tab says in two rows whether anything is not given, and the page holds the table, the lines and what a person does, as the review of advice has a line and a page. Fourth, so that no section that exists moves. Alternative A: the section third, before Advice records, since the first stage comes before advice. Alternative B: everything on the tab, with no page.
5. **"All given" and "Not all given", not "Complete" and "Incomplete".** Recommended: the words say what is counted and make no claim (advice-disclosure R41), with one sentence under the section that says what the count does not mean. Alternative: the server's two words.
6. **No tone for a state.** Recommended: `Changed` and `NotGiven` say what the lines hold, and whether a give is stopped is the firm's setting. The one tone is that of "Before this record can be given", which exists. Alternative: the tone `attention` on "not all given" while the setting is on.
7. **The form of a line ticks nothing for the person.** Recommended: a line is a statement of what was given, and a tick the page sets would be recorded by a person who did not look. The state stands beside each section. Alternative: the sections that read `NotGiven` or `Changed` are ticked to start.
8. **The form offers the earlier versions of both statements.** Recommended: a line of last week names the version of last week, and the server refuses a day before the version was written (advice-disclosure R18, its point 10). The selects start at the current version and are out of the way: the first is shown only with more than one version, the second is folded. Alternative: the current versions only, and an earlier one over the API.
9. **The form offers the statement of the Customer's Adviser, and of no other.** Recommended: only that statement counts for the state (advice-disclosure R26), and an Adviser may name no other. Alternative: a TenantAdmin chooses any Adviser of the firm, as the server allows.
10. **The acknowledgement and the withdrawal are dialogs on the page of a line; the line is recorded on a form page.** Recommended: as the decision and the withdrawal of an advice record. Alternative: the acknowledgement as fields of the form, which the server does not take in one request.
11. **A page per line, with the texts as they were given.** Recommended: the firm shows years later which words a Customer was given (advice-disclosure story 14), and a person who withdraws a line reads it first. Alternative: a row that opens in place.
12. **"Give" stays enabled when `Disclosure` is the only thing missing.** Recommended: `missing` says how it is today, and the server looks at the day of the advice (advice-disclosure, "Found while building"). Advice that was given yesterday, before the firm changed a section this morning, can be recorded only if the button works; the dialog says which day counts, and the server refuses when the day does not hold. Alternative: disabled, as for every other name, which is one rule for the button and leaves such a record to the API.
13. **The dialog "Give" says that the first stage is not all given, also with the setting off.** Recommended: a mark before a stop (roadmap P5). The record keeps the state for good, so the person should read it before the give. Alternative: nothing in the dialog while the setting is off.
14. **A filter on the list of the firm's records, and no column.** Recommended: a TenantAdmin and a ComplianceOfficer find the records that were given with the first stage not all given (advice-disclosure R31, its story 11), and the table has seven columns. Alternative: a column Disclosure too.
15. **No list of Customers by the state of their disclosure, and no count.** Recommended: no read gives it, and after a material change every Customer of the firm is on it at once. The Feature Spec and the review of advice both leave it open (advice-disclosure point 21; advice-review point 14). Alternative: a server change, `GET /disclosures` with the Customers whose first stage is not complete, and a list in the nav. It would be a Feature Spec change of its own.
16. **The rich seed gets a statement, adviser statements and lines in this cut.** Recommended: as the pages of AD6 (adviser-portal-advice point 11). Every text says that it is a sample. Alternative: fixtures only.

### Found while writing

- **Before this cut the firm's setting cannot be used in the portal.** `Disclosure` in `missing` has no words, and "Give" stays disabled (advice-disclosure §9). This cut is what makes the setting usable.
- **`missing` and the give look at two days.** The name `Disclosure` is worked out for the moment of the read, and the give for its `givenOn` (advice-disclosure R32). Point 12 follows from it. The other way round holds too: a record whose list is empty is refused when the disclosure was given after the day a person enters, and the dialog shows the detail.
- **A version is compared by the New Zealand day of its write**, since 2026-12-24 (advice-disclosure R29). It was the UTC day when this file was written ([known-issues/resolved/disclosure-compared-by-utc-day.md](../known-issues/resolved/disclosure-compared-by-utc-day.md)). The pages show the instant in local time, so for a reader in New Zealand the day on the page is the day that counts.
- **Advice of a former Adviser is measured against that person's statement when the give names them**, since 2026-12-24 ([known-issues/resolved/late-advice-of-former-adviser.md](../known-issues/resolved/late-advice-of-former-adviser.md)). It was measured against the statement of the new Adviser when this file was written. The block of the Adviser on the page of a Customer's disclosure still says that it is the Adviser of today, and the form of a line offers that statement and no other (point 9).
- **A ComplianceOfficer reads the reliability events of an Adviser on a Customer's page, and has no page of an Adviser.** The role holds `advice.read` and not `advisers.manage` (advice-disclosure R1).
- **An Adviser reads the reliability events of a colleague only on a line that an earlier Adviser of their Customer recorded** (advice-disclosure, "Found while writing").
- **An Adviser cannot read the versions of another Adviser's statement.** The form reads the versions of the Customer's Adviser with the call of the role: for an Adviser that person is the caller.
- **The read of a Customer's disclosure lists only the sections that have a text.** The page works out the names of the others from the list of seven, to say why they are not in the table.
- **The firm's statement page is the first page a ComplianceOfficer has in Firm setup.** The group is shown to the role with one item.
- **The tab Advice now sends five reads.** The fact find, the risk profile, the advice records, the review of advice and the disclosure.
- **Every seeded advice record keeps `Incomplete`.** They were given on days before the seeded statement was written. A kept `Complete` is looked at with fixtures.

---

## Still open

- A list of the firm's Customers by the state of their disclosure, and a count (point 15).
- A mark on the Advisers list for an Adviser with no statement, and on the Customers list.
- A print of the statement, or a file that an Adviser sends.
- A file with a line (advice-disclosure §2).
- A line that names another Adviser than the Customer's (point 9).
- An adviser statement for a TenantAdmin (advice-disclosure point 9), and who may advise (AD15).

---

## Changes to other docs

Made on 2026-12-24, when this file was accepted. The parts marked "with the code" were made when it landed.

| Doc | Change |
| --- | --- |
| [adviser-portal-advice.md](adviser-portal-advice.md) | "The tab Advice": a fourth section, Disclosure, drawn by this file. AV1 and "Calls": the tab sends the read of the disclosure too. History row |
| [adviser-portal-advice-records.md](adviser-portal-advice-records.md) | "Backend prerequisites": the page has words for `Disclosure`. "Words": the entry of `missing`. "The page of a record": the line Disclosure. "Actions" and AR7: "Give" is enabled when `Disclosure` is the only name, and the dialog shows `disclosure_required`. AR4: the entry is a link. "The records of the firm" and AR16: the fourth filter. "Out" and "Still open": disclosure has its spec. History row |
| [adviser-portal-nav-groups.md](adviser-portal-nav-groups.md) | "Groups": the item Disclosure statement in Firm setup, after Advisers, for the three roles, with no count; the numbers of items of each role, and the group Firm setup for a ComplianceOfficer. NG1, NG2. History row |
| [adviser-portal-page-structure.md](adviser-portal-page-structure.md) | Routes: the seven routes. The page of an Adviser has the section Adviser statement. History row |
| [adviser-portal.md](adviser-portal.md) | Routes: the seven routes. Profile shows an Adviser their statement |
| [adviser-portal-page-pass.md](adviser-portal-page-pass.md) | "Tones": no state of disclosure has a tone |
| [README.md](README.md) | The row of this file: accepted |
| [features/advice-disclosure.md](../features/advice-disclosure.md) | §9: the Adviser Portal pages are this file, and the setting can be used in the portal. §9.1: the rich seed. "Still open": the pages have their specs. History row |
| [features/advice-records.md](../features/advice-records.md) | §9: the page of a record shows `disclosure` and has words for `Disclosure`. History row |
| [features/advisers.md](../features/advisers.md) | R19: the pages that read and write the adviser statement |
| [features/customers.md](../features/customers.md) | "What belongs to a Customer besides the person": the disclosure lines have their pages |
| [features/rich-demo-seed.md](../features/rich-demo-seed.md) | A new rule for the disclosure (S1), and its row in §9. History row |
| [features/compliance-role.md](../features/compliance-role.md) | R23: `/disclosure-statement`, the page of a Customer's disclosure and the page of a line for the role. History row |
| [features/bff-adviser-portal.md](../features/bff-adviser-portal.md) | §8.3: the pages of this file call the routes of the disclosure statement, the adviser statement and the disclosure lines. The allow-list does not change. History row |
| [known-issues/resolved/disclosure-compared-by-utc-day.md](../known-issues/resolved/disclosure-compared-by-utc-day.md), [known-issues/resolved/late-advice-of-former-adviser.md](../known-issues/resolved/late-advice-of-former-adviser.md) | What the pages show in each case |
| [advice-roadmap.md](../roadmaps/advice-roadmap.md) | AD7 and §9 row 7: the three portal specs and their state. With the code: §1.1 and §3, a firm records its disclosure on pages |
| [docs/README.md](../README.md), [function-plan.md](../function-plan.md) | "Current work" names this file as open |

---

## History

What changed in this file after it was written. The text of each change is in git.

| Date | Change |
| --- | --- |
| 2026-12-24 | Written, for review. Sixteen points wait for confirmation |
| 2026-12-24 | Accepted. The sixteen points confirmed, as recommended; "Changes to other docs" made. Not landed |
| 2026-12-24 | Landed. "Tests" says where the tests are, the suggested cuts are gone, and "Settled while building" is new. DS31 and "Words": the words "in time" may stand in the one sentence that says what the count does not mean. No other row changed |
| 2026-12-24 | "Found while writing" and S1: a version is compared by the New Zealand day of its write, and a line of the seed is of that day (advice-disclosure R18, R29). No row changed |
| 2026-12-24 | The dialog "Give": the statement that counts is that of the Adviser who gave the advice ([adviser-portal-advice-records.md](adviser-portal-advice-records.md) AR41). No row changed. Accepted and landed |
