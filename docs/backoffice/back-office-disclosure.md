---
title: Back Office — Disclosure statement and the disclosure setting
status: accepted
language: en
created: 2026-12-24
updated: 2026-12-24
related:
  - README.md
  - back-office.md
  - back-office-advice.md
  - back-office-due-diligence.md
  - ../roadmaps/advice-roadmap.md
  - ../features/advice-disclosure.md
  - ../features/advice-records.md
  - ../features/advice-document.md
  - ../features/advisory-fee-accrual.md
  - ../features/tenants.md
  - ../adviser-portal/adviser-portal-disclosure.md
  - ../customer-portal/customer-portal-disclosure.md
  - ../glossary.md
---

# Back Office — Disclosure statement and the disclosure setting

Back Office cut for what a SystemAdmin writes with a firm for its disclosure: the firm's disclosure statement, and the disclosure setting of a Tenant. It is the first of the three portal specs for the pages of item **AD7** of [advice-roadmap.md](../roadmaps/advice-roadmap.md); the second is [adviser-portal-disclosure.md](../adviser-portal/adviser-portal-disclosure.md) and the third [customer-portal-disclosure.md](../customer-portal/customer-portal-disclosure.md). It consumes [features/advice-disclosure.md](../features/advice-disclosure.md), accepted and landed (2026-12-23), whose point 1 left the pages to portal specs. Backend contracts live in that Feature Spec. This file owns the page scope, the field bindings, the words and the acceptance rows `BO-DS` in the Back Office.

Before this cut a disclosure statement was written over the API only, and the setting had no form.

This cut adds a group **Disclosure** to the page Advice of a Tenant ([back-office-advice.md](back-office-advice.md)), with the statement as it is and the setting; a form that writes a new version and asks which sections it changes materially; and a page of one version.

It needs **no server change**. The Back Office calls `webapi` with the Bearer of the SystemAdmin, and every route exists.

**Status is `accepted`** (2026-12-24), and it landed on 2026-12-24. The ten points of "Points confirmed" were confirmed on 2026-12-24, as recommended, and the changes of "Changes to other docs" were made when it was accepted. No mockup was drawn for it: the pages were looked at in a browser before the cut landed ("Tests").

Nothing on a page of this cut says that a text holds what the regulations ask for, that a statement is finished, or that a firm which turns the setting on meets a rule (advice-disclosure R11, R41). The page checks the length of what is typed and says what the platform does with it. The words are the firm's own: the platform writes none, and a Tenant starts with none (advice-disclosure R3).

Backend prerequisites (landed):

- `GET /tenants/{tenantId}/disclosure-statement`, `GET …/disclosure-statement/versions/{number}` and `PUT …/disclosure-statement` with `replaces` (advice-disclosure R8, R9, R35).
- `advisoryFeeSchedules` beside the section `Fees` on the first read (advice-disclosure R12).
- `disclosure` on `GET /tenants/{id}` and on `PUT /tenants/{id}` (advice-disclosure R30).

---

## Current slice

**In**

- On the page **Advice** of a Tenant, `/tenants/{id}/advice`: the group **Disclosure**, last on the page, with the current version of the disclosure statement, read only, the list of its versions, and the setting with its Save.
- A form that writes a new version, `/tenants/{id}/advice/disclosure-statement/new`, filled in from the current version: a text for each of the seven sections, a checkbox on each that says the version changes it materially, and a note of what the version changes; with a step that says what the write does before it is sent.
- A page of one version, `/tenants/{id}/advice/disclosure-statement/versions/{number}`.

**Out**

- A draft of a statement, a copy from another Tenant, an import from a file, a starting text (advice-disclosure R3, its point 5).
- A print or a PDF of the statement, and the firm's public page (advice-disclosure §2).
- A TenantAdmin who writes the statement or the setting (roadmap Q6). The Adviser Portal reads both: [adviser-portal-disclosure.md](../adviser-portal/adviser-portal-disclosure.md).
- The adviser statements of a firm. A SystemAdmin holds no permission for them (advice-disclosure R1): a TenantAdmin writes them in the Adviser Portal.
- The disclosure lines of a Customer, and any count of the Customers that a new version touches. A SystemAdmin holds no advice permission (advice-records R2), and no read gives such a count (point 9).
- An effective date of a version, and a version that waits (advice-disclosure point 4).
- A change to the tenant detail and to the new tenant form. The tenant form sends no `disclosure`, which leaves the setting as it is (advice-disclosure R30).
- Any check of whether a text is a good one (advice-disclosure R11).

---

## Routes

Routes in **bold** are new.

| Path | Who | Notes |
| --- | --- | --- |
| **`/tenants/{id}/advice/disclosure-statement/new`** | SystemAdmin | The form of a new version |
| **`/tenants/{id}/advice/disclosure-statement/versions/{number}`** | SystemAdmin | One version, read only |
| `/tenants/{id}/advice` | SystemAdmin | Gains the group Disclosure |

Another role that reaches a new page is shown `/forbidden`, as for every Back Office page (BO3).

---

## Words

| Value | Shown as |
| --- | --- |
| Section `Products`, `Limits`, `Reliability`, `Fees`, `Conflicts`, `Complaints`, `Duties` | "Products and providers", "Limits of the advice", "Reliability events of the firm", "Fees", "Conflicts of interest and incentives", "Complaints and dispute resolution", "Duties" |
| Stage `NatureAndScope` | "Given when the nature and scope of the advice is known" |
| Stage `Advice` | "Given with the advice" |
| A section with no text | "No text. The firm states nothing here." |
| `changedIn` of a section | "Last changed materially in version <n>" |

The Adviser Portal uses the same names for the sections ([adviser-portal-disclosure.md](../adviser-portal/adviser-portal-disclosure.md), "Words"). The headings a Customer reads are those of the advice document (advice-document R27).

---

## The group Disclosure

On the page Advice, under "Projection assumptions". The page reads `GET /tenants/{id}/disclosure-statement` with its other reads. The group holds the statement first and the setting under it.

### The statement

Read only on this page.

- "Version <n>, written <instant>", and "What this version changed: <text>" when `changeNote` holds something.
- For version 0: "This firm has no disclosure statement. The platform writes none: the words are the firm's own. Until a version is written, the people of the firm have nothing to record as given." Nothing else of the statement is shown but the button.
- The seven sections in their order, under the two headings of their stages: five under the first and two under the second. Each shows its name, its text as paragraphs or the sentence of a section with no text, and `changedIn` in words when it has a text.
- Under the text of "Fees", from `advisoryFeeSchedules`: "Advisory fee schedules today", one block per currency, "<currency>, from <effectiveFrom>", with its bands as a table (From, Rate a year). With an empty list: "The firm has no advisory fee schedule today." Under it: "The rates are read from the firm's fee schedules and are never typed here. Every read of this section shows the rates of its day beside it."
- "Versions": a table of `versions`, the latest first: Version (a link to its page), Written, Changed materially (the names of `materialChanges`, or "Nothing"), What it changed (`changeNote`, or "—"). With version 0 the table is left out.
- The button "Write a new version".

### The setting

Under the statement, with a Save of its own. The rules S2 to S5 of [back-office-due-diligence.md](back-office-due-diligence.md) hold for it: its Save sends `PUT /tenants/{id}` with `name`, `rowVersion` and `disclosure`, whole, and no other setting of the Tenant; after a 204 the page reads the item again and says "Saved."; a 400 `errors.Disclosure` is shown at the setting, and a 409 above the groups.

| Field | Member | Notes |
| --- | --- | --- |
| "Give advice only after disclosure" (a checkbox) | `adviceNeedsDisclosure` | Under it: "While this is on, an advice record is given only when the customer was given, on or before the day of the advice, every section of the first stage that has a text and the statement about their adviser, and none of them has changed materially since. Advice records that were given are not touched. Nothing else is stopped: not an assignment, a rebalance or an order. The sections given with the advice and an acknowledgement are not asked for." |

Turning the checkbox on and pressing Save first asks: "Turn this on for <tenant>? From then the people of the firm can give an advice record only after the firm's disclosure. Check with the firm that it records its disclosure on the platform, and that each of its advisers has an adviser statement: a TenantAdmin of the firm writes those in the Adviser Portal, and the Back Office does not read them."

When no section of the first stage has a text in the current version, the question also says: "This firm has no text in any section of the first stage. With this on, no advice record of the firm can be given until a version has one." The step does not stop the Save.

Turning it off asks nothing.

### The page of a version

`…/disclosure-statement/versions/{number}`, read from `GET …/versions/{number}`, with `GET /tenants/{id}` for the name and `GET /tenants/{id}/disclosure-statement` for the number of the current one. The heading is "Version <n> of the disclosure statement of <tenant>". It shows when the version was written, its change note, and the seven sections as the group shows them; a section whose `changedIn` is this version also says "Changed materially in this version". When it is not the current one: "This version is no longer the current one. The disclosure lines that name it still read by it." The page shows no fee schedule: the rates are read for a day and are no part of a version. No action. A number that is no version shows the failure, as the page of a questionnaire version does.

---

## The form of a new version

`/tenants/{id}/advice/disclosure-statement/new`. It reads the current version and starts with its texts, so a small change is a small edit. It holds one document and sends it whole (advice-disclosure R8).

Over the form: "These are the firm's own words, and a customer reads them as they are written here. The platform does not check what a text says. The line under each section says what the section is for, as the platform reads the regulations. It is no advice about what a firm must write."

The seven sections, in their order, under the two headings of their stages. Each has:

- Its name, and one line that says what it is for:

  | Section | The line |
  | --- | --- |
  | Products and providers | "The types of financial advice products the firm gives advice about. When it advises on the products of particular providers only: that it does, and who they are." |
  | Limits of the advice | "The material limits or restrictions on the nature and scope of the advice." |
  | Reliability events of the firm | "Each reliability event that happened to the firm, with its date. Leave it empty when the firm states none." |
  | Fees | "The fees, expenses and other amounts a customer will or may pay for the advice: when, how much or how it is worked out, the terms of payment, and that acting on the advice will or may cost fees. Do not type the advisory fee rates: they are read from the fee schedules." |
  | Conflicts of interest and incentives | "Each conflict of interest and the steps taken to manage it. Each commission or other incentive: when it is given, by whom and to whom, its amount or value, and the steps taken." |
  | Complaints and dispute resolution | "How to complain, an overview of the firm's complaints process, and its dispute resolution scheme with its name, its contact details and that it is free and independent." |
  | Duties | "The duties that bind the firm and the people who advise for it." |

- A text of at most 4,000 characters, with the number that is left. An empty text is a section with no text.
- A checkbox "This version changes this section materially", not ticked to start.
  - A section with no text has the checkbox disabled and not ticked.
  - A section that has no text in the current version and has one in the form has it ticked and disabled, with "A first text always counts as a change." (advice-disclosure R9).
  - Any other section may be ticked or not, whether its text was changed or not. Under the first checkbox of the form: "Tick a section when a customer who was given it before should be given it again. A correction of a spelling needs no tick. A section may be ticked although its text is the same, when what the text points at has changed, such as the fee schedule."

Under the sections: "What this version changes" (`changeNote`, at most 1,000 characters), with the hint "In words that a person of the firm could say to a customer. An adviser sees it beside each section that reads as changed."

The page checks the two lengths, and it does not send while the texts equal those of the current version and no checkbox is ticked: "Nothing is changed." Every other check is the server's, and a 400 at `errors.Sections`, `errors.MaterialChanges` or `errors.ChangeNote` is shown at its part with the server's sentence.

**Check and save.** "Save" does not send at once. It shows a step in the place of the form, which says what the write does:

- "Version <n> becomes the firm's disclosure statement at once. A version is never changed or removed: a correction is another version."
- "Changed materially: <names>. A customer who was given one of these before then reads as changed, until a person of the firm gives it again or explains the change." Or, with none ticked: "No section is named as changed materially. Nothing is asked of anyone: a customer who was given a section before still reads as given, also where its text is another now."
- "The text is another and the section is not ticked: <names>." Left out with none. The page compares the texts only to show this line; the person decides (advice-disclosure R9).
- "No text any more: <names>. A section with no text is asked of nobody." Left out with none.
- When no section of the first stage has a text: "No section of the first stage has a text. Every customer then reads as not given all of it."
- While the Tenant's `adviceNeedsDisclosure` is `true`, and a section of the first stage is ticked or none of them has a text: "This firm gives advice only after its disclosure. An advice record for a customer who reads as changed or not given is refused until the customer is given it."
- "Nothing is sent to a customer, and no disclosure line and no advice record is changed."

"Save this version" sends `PUT …/disclosure-statement` with `replaces`, the number of the version the form was read from; `sections`, each section that has a text; `materialChanges`, the sections whose checkbox is ticked; and `changeNote`, or `null`. "Back to the form" shows the form as it was.

- After a 204 the page opens `/tenants/{id}/advice` and says "Version <n> is now the firm's disclosure statement. No disclosure line is changed."
- A 409 brings the form back with what was typed and says "Someone wrote a new version while this form was open. Open the new version and make your change again." with a link to the page Advice.
- A 400 brings the form back with the sentence at its part.

---

## Acceptance (BO-DS)

| ID | Behaviour |
| --- | --- |
| BO-DS1 | The page Advice reads `GET /tenants/{id}/disclosure-statement` and shows the group Disclosure under "Projection assumptions", with the statement first and the setting under it. |
| BO-DS2 | The statement shows the version with when it was written and its change note, and the seven sections in their order under the two headings of their stages, each with its name in the words of "Words", its text as paragraphs and `changedIn` in words. A section with no text shows its sentence and no `changedIn`. |
| BO-DS3 | For version 0 the group shows its sentence, the button "Write a new version" and the setting, and no section and no table of versions. |
| BO-DS4 | Under "Fees" the group shows the advisory fee schedules of the read, one block per currency with its first day and its bands, the sentence for an empty list, and the sentence that says the rates are read. |
| BO-DS5 | "Versions" lists every version, the latest first, with a link to its page, when it was written, the sections it changed materially in words or "Nothing", and its change note or "—". |
| BO-DS6 | The setting shows the checkbox from `disclosure` with its sentence. Its Save sends `PUT /tenants/{id}` with `name`, `rowVersion` and `disclosure`, and with every other setting of the Tenant left out or `null`. After the 204 the page reads the item again and says "Saved.". |
| BO-DS7 | Turning the checkbox on asks its question before the Save is sent, with the sentence about the first stage when no section of it has a text. Turning it off asks nothing. |
| BO-DS8 | A 400 `errors.Disclosure` is shown at the setting with the server's sentence, and a 409 above the groups as "This tenant changed. Reload the page.". The Save of every other group of the page, and the tenant form, send no `disclosure`. |
| BO-DS9 | The page of a version shows that version read only, with "Changed materially in this version" on each section whose `changedIn` is its number, and says that it is no longer current when it is not. It shows no fee schedule and no action. |
| BO-DS10 | The form opens with the texts of the current version, an empty change note and no checkbox ticked. For version 0 it opens empty. Each section shows its name and its line. |
| BO-DS11 | The checkbox of a section with no text is disabled and not ticked. The checkbox of a section that gets its first text is ticked and disabled, with its sentence. Removing the text again restores it as it was. |
| BO-DS12 | The page counts the characters of each text and of the note, and does not send one that is too long. With texts equal to the current version and no checkbox ticked it says "Nothing is changed." and does not send. A changed note alone does not count as a change. |
| BO-DS13 | "Save" shows the step with the sentences that apply: the new number; the sections ticked or the sentence for none; the sections whose text is another and that are not ticked; the sections that lose their text; the sentence of an empty first stage; the sentence of the setting while it is on. "Back to the form" shows the form as it was. |
| BO-DS14 | "Save this version" sends the whole document: `replaces`, each section that has a text, the ticked sections as `materialChanges`, the first texts among them, and the note or `null`. After the 204 the page Advice shows the new version and its sentence. |
| BO-DS15 | A 409 brings the form back with what was typed, its sentence and the link. A 400 of the server is shown at the part of its key. |
| BO-DS16 | A caller who is not a SystemAdmin is shown `/forbidden` on the two new routes. |
| BO-DS17 | No page of this cut holds the words "valid", "compliant", "complete", "approved" or "required by law", and no page shows a text that the platform wrote in the place of a text of the firm. |
| BO-DS18 | The page Advice sends one call more than before, the read of the statement. No page of this cut reads an adviser statement, a disclosure line or an advice record. |

---

## Tests

The Back Office tests of `tests/Application.FunctionalTests/BackOffice` are the executable form of the rows. What a page does over the interactive circuit is tested in plain classes, as the forms of [back-office-advice.md](back-office-advice.md) are.

| Rows | Where |
| --- | --- |
| BO-DS1 to BO-DS6, BO-DS9 to BO-DS11, BO-DS13, BO-DS14, BO-DS18 | `BackOfficeDisclosureTests.cs`, a part of `BackOfficePageTests`: the prerendered pages over the stub, for a Tenant with version 0, for one with a written version and for one with three versions, and the calls the stub received |
| BO-DS1, BO-DS5, BO-DS6, BO-DS8, BO-DS9, BO-DS14 | `BackOfficeApiTests.cs`: the reads, the PUT of the setting with what it leaves out, and the PUT of a version with `replaces` |
| BO-DS6, BO-DS7 | `DisclosureSettingFormTests.cs` |
| BO-DS8 | `BackOfficeValidationErrorsTests.cs` |
| BO-DS10 to BO-DS12 | `DisclosureStatementFormTests.cs` |
| BO-DS13 to BO-DS15 | `DisclosureStatementFormStepTests.cs` |
| BO-DS16 | `BackOfficeForbiddenTests.cs` |
| BO-DS17, BO-DS18 | `BackOfficeDisclosureWordsTests.cs`, which reads the sources of the pages |

The statements they read are in `DisclosureStatementDocuments.cs`: version 0, one written version, and the three versions of advice-disclosure §1.1.

What the server decides is not proved here: the shape of a version, `changedIn`, the stale `replaces`, the gate of the setting.

The pages were looked at in a browser before the cut landed, wide and narrow, and used there, with a stub in the place of the platform API: a first version written, a second with one section ticked, the step read, a refusal of each kind, and the setting turned on and off.

### Settled while building

- **A text that is too long is counted, and not cut off.** Under each text the page says "<n> characters left", or "<n> characters too many" when it is over. The count is of the text without the spaces around it, as the server counts it (BO-DS12).
- **Two texts are the same when they differ only in the spaces around them or in the kind of their line ends.** A browser sends another kind of line end than the server returns, and such a text is no change (BO-DS12, BO-DS13).
- **A section that loses its text is named only under "No text any more"**, and not also among the texts that are another and not ticked (BO-DS13).
- **A refusal of the sections or of the ticks stands under the sections, and one of the note at the note** (BO-DS15).
- **The sentence of a section with no text is grey.** It is no fault of a statement, so it has no colour that reads as one.

---

## Points confirmed

Each point states the recommendation, which the sections above are written by, and the alternative. All ten were confirmed on 2026-12-24, as recommended.

1. **A file of its own, and a group of the page Advice.** Recommended: [back-office-advice.md](back-office-advice.md) names disclosure as a later group of its page, and the Feature Spec asks for portal specs of their own. The page and its routes stay in that file; this file owns the group. Alternative: rows BO-A23 onward in that file, as the review of advice and the projection assumptions were added.
2. **One group "Disclosure", last on the page, with the statement first and the setting under it.** Recommended: the setting means something only for a firm that has a statement, and its question reads the statement. Alternative: the setting as a third settings group under "Review of advice", and the statement as a block at the foot, which keeps the settings together and parts the two.
3. **The statement is read on the page and written on a form of its own, which starts from the current version.** Recommended: as the risk questionnaire (back-office-advice points 2 and 3). The change note starts empty. Alternative: an editor in the group itself.
4. **A checkbox on each section, and a first text is ticked for the person.** Recommended: the person decides at the text they are changing, and the page shows what the server does anyway for a first text (advice-disclosure R9). Alternative: one list "Sections this version changes materially" under the form.
5. **A step before every save.** Recommended: a version is never changed or removed, it takes effect at once for every Customer of the firm, and a forgotten tick is not seen later. The step names the sections whose text is another and that are not ticked. Alternative: a step only when a section is ticked; or none, as the questionnaire form has none without a dropped profile.
6. **The page compares the texts to show a line, and decides nothing.** Recommended: the list "the text is another and the section is not ticked" is a help for the person. The server still takes what is sent (advice-disclosure R9). Alternative: no such line, so that nothing on the page reads as the platform judging a change.
7. **A line under each section that says what it is for.** Recommended: a SystemAdmin fills seven boxes with a firm and needs to know which box is which. The lines repeat advice-disclosure R6 and the form says that they are no advice. Alternative: the names only.
8. **Turning the setting on asks once, and says what the Back Office cannot see.** Recommended: as "Assign a portfolio only on advice". The gate also needs an adviser statement for each Adviser, which a SystemAdmin cannot read, so the question says who writes them. Alternative: no question.
9. **No count of the Customers a version touches.** Recommended: no read gives it, and a SystemAdmin reads no disclosure line. A list of the firm's Customers by the state of their disclosure is left open by the Feature Spec (its point 21). Alternative: a server change for a count, shown in the step.
10. **No seed in this cut.** Recommended: the rich seed gets a statement, adviser statements and lines with the Adviser Portal spec ([adviser-portal-disclosure.md](../adviser-portal/adviser-portal-disclosure.md), "Server part"), where the lines are drawn. The pages of this cut are looked at with a stub. Alternative: the seed writes the statement here.

### Found while writing

- **This cut can land before the Adviser Portal has words for the gate.** With the setting on, the page of an advice record gets the name `Disclosure` in `missing`, for which it has no words, and "Give" stays disabled (advice-disclosure §9). So the setting stays off for a firm that works in the portal until [adviser-portal-disclosure.md](../adviser-portal/adviser-portal-disclosure.md) has landed. No page rule holds that: the two cuts are built one after the other.
- **A version can be written that changes nothing.** The server takes a document equal to the current one (advice-disclosure R8). The page does not send it, and still sends equal texts with a ticked section, which is how a firm says that its fee schedule changed.
- **The read of one version carries no `versions` and no fee schedules.** So the page of a version reads the current statement too, for the number of the current one, and shows no rates.
- **`materialChanges` of the list of versions is worked out from `changedIn`.** A first text is in it although nobody ticked it, which is why the form shows that tick.
- **A SystemAdmin reads the advisory fee schedules here and nowhere else in the Back Office.** The section "Advisory fee runs" names the currencies only ([back-office-advisory-fees.md](back-office-advisory-fees.md)).
- **The time of a write is shown in UTC**, as every time of this host (back-office BO18). The platform compares a version by the New Zealand day of its write since 2026-12-24 (advice-disclosure R29; [known-issues/resolved/disclosure-compared-by-utc-day.md](../known-issues/resolved/disclosure-compared-by-utc-day.md)). So for a version written before 12:00 or 13:00 in New Zealand, the day on the page is the day before the one that counts. The page says nothing of it.

---

## Still open

- A TenantAdmin who writes the statement (roadmap Q6).
- A draft, an effective date and a version that waits (advice-disclosure point 4).
- How many disclosure lines name each version, on the page of a version, and how many Customers a new version touches (point 9).
- A print of the statement, and the firm's public page.

---

## Changes to other docs

Made on 2026-12-24, when this file was accepted. The parts marked "with the code" were made when it landed.

| Doc | Change |
| --- | --- |
| [back-office-advice.md](back-office-advice.md) | "Routes": the two routes. "The page Advice": the group Disclosure is the last group, drawn by this file. "Out" and "Still open": disclosure has its spec. History row |
| [back-office.md](back-office.md) | Routes: the two routes |
| [README.md](README.md) | The row of this file: accepted |
| [features/advice-disclosure.md](../features/advice-disclosure.md) | §9: the Back Office pages are this file, and the setting has a form. "Still open": the pages have their specs. History row |
| [features/tenants.md](../features/tenants.md) | R34, R35: the pages that write them |
| [advice-roadmap.md](../roadmaps/advice-roadmap.md) | AD7 and §9 row 7: the three portal specs and their state. With the code: §1.1, a SystemAdmin writes the statement on a page |
| [docs/README.md](../README.md), [function-plan.md](../function-plan.md) | "Current work" names this file as open |

---

## History

What changed in this file after it was written. The text of each change is in git.

| Date | Change |
| --- | --- |
| 2026-12-24 | Written, for review. Ten points wait for confirmation |
| 2026-12-24 | Accepted. The ten points confirmed, as recommended; "Changes to other docs" made. Not landed |
| 2026-12-24 | Landed. "Tests" says where the tests are, the suggested cuts are gone, and "Settled while building" is new. "Found while writing": the time of a write is shown in UTC, not in local time. No row changed |
| 2026-12-24 | "Found while writing": the platform compares a version by the New Zealand day of its write, and the page shows the time in UTC. No row changed |
