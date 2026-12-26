---
title: Adviser Portal — Enhanced due diligence pages
status: accepted
language: en
created: 2026-12-17
updated: 2026-12-18
related:
  - README.md
  - frontend-conventions.md
  - adviser-portal-due-diligence.md
  - adviser-portal-page-structure.md
  - adviser-portal-page-pass.md
  - adviser-portal-control-widths.md
  - ../roadmaps/kyc-roadmap.md
  - ../features/due-diligence-enhanced.md
  - ../features/due-diligence-records.md
  - ../features/due-diligence-evidence.md
  - ../features/due-diligence-decision.md
  - ../features/compliance-role.md
  - ../features/tenants.md
  - ../glossary.md
---

# Adviser Portal — Enhanced due diligence pages

Portal cut for the enhanced level of a due diligence record. It is the first of the nine portal specs that [kyc-roadmap.md](../roadmaps/kyc-roadmap.md) §9.2 lists for the pages the order still owes, and it draws roadmap item **KY5**. It consumes [features/due-diligence-enhanced.md](../features/due-diligence-enhanced.md), accepted and landed (2026-12-14). Backend contracts live in that Feature Spec. This file owns the page scope, the field bindings, the words and the acceptance rows `ED` in the Adviser Portal. It changes pages that [adviser-portal-due-diligence.md](adviser-portal-due-diligence.md) owns; that file stays the contract of everything this one does not name.

Since KY5 a record is prepared at the level `Standard` or `Enhanced`, and no page shows the level or writes the enhanced part. Two things are wrong today, not only missing:

- **A save of the form of the record clears an enhanced part.** The form sends the whole document without `enhanced` and without `sourceOfWealth`, and the server reads a field that is left out as `null` (due-diligence-enhanced R6, §9).
- **The decision card sends `"level": "Standard"`** for every record. A record prepared at the enhanced level cannot be approved on a page: the server answers 400 `errors.Level` (due-diligence-enhanced R5).

**No server change.** No route, prefix, table, permission or problem code.

**Status is `accepted`** (2026-12-17), and it landed on 2026-12-17. The eleven points of "Points confirmed" were confirmed as recommended on 2026-12-17, and the changes of "Changes to other docs" were made when it was accepted. No mockup was drawn for it: the pages are looked at in a browser before the cut lands ("Tests").

Nothing on a page of this cut says that enhanced due diligence "was conducted" or that a source "is true" (due-diligence-enhanced R30; roadmap P9). A page says which level a person of the firm prepared and approved the record at, and what a person stated and verified.

Backend prerequisites (landed):

- `level`, `enhanced`, `indicators` and `relationship.sourceOfWealth` on the staff read; `enhanced` and `relationship.sourceOfWealth` on the write (due-diligence-enhanced R4 to R15, R34).
- `SourceOfWealth` and `SourceOfFunds` in `missing`; `Address`, `SourceOfWealth` and `SourceOfFunds` in `unverified` (R16, R17).
- Seven more values of a document's `type`, and `group` on each document (R20, R21, R36).
- `Address`, `SourceOfWealth` and `SourceOfFunds` in `verifies`, with `address`, `sourceOfWealth` and `sourceOfFunds` in `verified` (R23 to R26, R36).
- `level` `Enhanced` on approve, `level` and `indicators` on a decision, `level` on each line of the submissions (R5, R27 to R29, R35).
- `requiresEnhanced` on each rating of the tenant item (R33, R39).

Session stays the BFF cookie. All calls go through `/api`.

---

## Current slice

**In**

- On the form of the record: the source of wealth, and the level with the enhanced part.
- On the tab Due diligence: the level and the indicators, a block for the enhanced part, the source of wealth, what is missing and unverified at the enhanced level, the supporting documents apart from the identity documents, and a verification of an address or of a source.
- On the form of a document: the seven supporting types.
- On the form of a verification: `Address`, `SourceOfWealth` and `SourceOfFunds`, with the note.
- On the decision card: the level of the submission, and a rating that needs the enhanced level said before the form is sent.
- On the page of a submission and in the submissions table: the level, the enhanced part and the indicators a decision kept.
- A guard on the form of the record for a record that is not of an `Individual`. It goes with [adviser-portal-due-diligence-entities.md](adviser-portal-due-diligence-entities.md) (accepted 2026-12-18), which writes every kind.

**Out**

- The message of a match as a politically exposed person on the decision card. [adviser-portal-due-diligence-screening.md](adviser-portal-due-diligence-screening.md) (accepted 2026-12-17), which also gives the two indicators of screening the words in "Words".
- A help text on which document is enough for a source. The form says what each type is (point 6).
- A form for `requiresEnhanced` of a rating. A SystemAdmin writes the list with the Tenant; the Back Office form is [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) (accepted and landed 2026-12-18).
- The level on the Customers list. The Customer item carries none (due-diligence-enhanced R38).
- The Customer Portal. Its read does not change (R37).

---

## Routes

No new route. Pages that change:

| Path | Who | Change |
| --- | --- | --- |
| `/customers/:id/due-diligence` | as today | The level, the indicators, the enhanced part, the source of wealth, two tables of documents, the verifications, the decision card |
| `/customers/:id/due-diligence/edit` | as today | The source of wealth, the level and the enhanced part; the guard |
| `/customers/:id/due-diligence/documents/new` | as today | The group, and the seven types |
| `/customers/:id/due-diligence/documents/:documentId` | as today | A supporting document |
| `/customers/:id/due-diligence/verifications/new` | as today | Three more things to verify |
| `/customers/:id/due-diligence/submissions/:number` | as today | The level, the enhanced part, the indicators of the decision |

---

## Session

Unchanged. A gate that this file names asks `compliancePermissions` of the current user, not the role (compliance-role R24). Every holder of the compliance permissions holds `due-diligence.approve-enhanced` with `due-diligence.approve` (compliance-role R8), so the decision card has no gate of its own for the enhanced level.

---

## Calls

No new call. `C` stands for `/users/customers/{customerId}`.

| Call | Change |
| --- | --- |
| `GET C/due-diligence` | The pages read `level`, `enhanced`, `indicators`, `relationship.sourceOfWealth`, and `indicators` and `level` on a decision |
| `PUT C/due-diligence` | The form sends `enhanced` and `relationship.sourceOfWealth` in every body |
| `GET C/due-diligence/evidence` | The pages read `group` on a document and the three new fields of `verified` |
| `POST C/due-diligence/parties/{partyId}/documents` | `type` may be one of the seven |
| `POST C/due-diligence/parties/{partyId}/verifications` | `verifies` may name `Address`, `SourceOfWealth` and `SourceOfFunds` |
| `POST C/due-diligence/approve` | `level` is the `level` of the record read |
| `GET C/due-diligence/submissions`, `…/submissions/{number}` | The pages read `level`, and `enhanced` and `relationship.sourceOfWealth` of the content |
| `GET /tenants/by-code/{code}` | The decision card reads `requiresEnhanced` of each rating |

---

## Words

These join the functions of `dueDiligenceLabels.ts` ([adviser-portal-due-diligence.md](adviser-portal-due-diligence.md), "Words and tones"). A name a function does not know is printed as it is, as today.

| Value | Word |
| --- | --- |
| `level` `Standard` | Standard due diligence |
| `level` `Enhanced` | Enhanced due diligence |
| `circumstances` `HighRiskCountry` | A non-resident from a country with insufficient anti-money laundering measures |
| `circumstances` `PoliticallyExposedPerson` | A politically exposed person |
| `circumstances` `UnusualTransactions` | A complex or unusually large transaction, or an unusual pattern of transactions |
| `circumstances` `AssessedRisk` | The level of risk, as your firm assessed it |
| `circumstances` `PersonalAssetVehicle` | A trust or another vehicle for holding personal assets ([adviser-portal-due-diligence-entities.md](adviser-portal-due-diligence-entities.md) "Words") |
| `circumstances` `NomineeArrangement` | A company with a nominee shareholder, shares in bearer form, or a nominee director (the same) |
| `examines` `SourceOfWealth`; `missing` and `unverified` `SourceOfWealth` | Source of wealth |
| `examines` `SourceOfFunds`; `missing` and `unverified` `SourceOfFunds` | Source of funds |
| `unverified` `Address` | Address |
| `indicators` `AddressOverseas` | The address is outside New Zealand |
| `indicators` `TaxResidencyOverseas` | The tax profile says tax residency overseas |
| `indicators` `HighRiskRating` | The approved record has a risk rating of the band High |
| `indicators` `PoliticallyExposedPersonMatch` | A hit as a politically exposed person is marked as a match ([adviser-portal-due-diligence-screening.md](adviser-portal-due-diligence-screening.md); accepted 2026-12-17) |
| `indicators` `SanctionsMatch` | A hit on a sanctions list is marked as a match (the same) |
| `type` `InvestmentStatement` | Investment statement |
| `type` `IncomeDocument` | Income document |
| `type` `FinancialAccounts` | Financial accounts |
| `type` `SaleAgreement` | Sale agreement |
| `type` `EstateDocument` | Estate document |
| `type` `ProfessionalLetter` | Professional letter |
| `type` `UtilityDocument` | Utility document |

- The words of a circumstance are those of due-diligence-enhanced R7, cut short and with no section number (point 5).
- The level has no badge and no tone. It is a line of text: a level is not a state that waits for someone.
- An address that a verification kept is shown as the address of the record is: each line, then the name of the country.

---

## The form of the record

`/customers/:id/due-diligence/edit`. Two additions and a guard. Everything else is as [adviser-portal-due-diligence.md](adviser-portal-due-diligence.md) has it.

**The source of wealth.** A text area "Source of wealth" after "Source of funds", sent as `relationship.sourceOfWealth`, `null` when empty. It is shown at either level (due-diligence-enhanced R10). Under the two: "Source of funds: where the money the customer will pay in comes from. Source of wealth: where the whole of the customer's wealth comes from, and how it was acquired."

**The level.** A section "Level of due diligence" after the relationship.

| Field | Control | Sent as |
| --- | --- | --- |
| Level | Two radio buttons, "Standard due diligence" and "Enhanced due diligence". The one of the `level` read is chosen when the form opens | `enhanced` `null` for the first; the object below for the second |
| Circumstances | A checkbox for each of the four circumstances, with the words of "Words" | `enhanced.circumstances`, in the order of the table |
| Why the enhanced level applies | A text area, at most 1,000 characters | `enhanced.reason` |
| What your firm examines | Two checkboxes, "Source of wealth" and "Source of funds" | `enhanced.examines` |

- The three fields under Level are shown only while "Enhanced due diligence" is chosen. They are marked required. The server decides: a 400 is shown at its field (`errors.Circumstances`, `errors.Reason`, `errors.Examines`, `errors.SourceOfWealth`).
- **What the platform holds.** Over the radio buttons, when `indicators` is not empty: "The platform holds:" and one line for each indicator, then "These are facts, not a decision. Your firm decides which level applies." With an empty list nothing is shown (due-diligence-enhanced R13, R14).
- Under the checkboxes of "What your firm examines": "Each one you tick has to be stated above and verified before the record can be submitted. The address has to be verified too." (R16 to R18).
- Under "Why the enhanced level applies": "Everyone who reads this record reads the reason. Do not write a suspicion here." (R8).
- **From Enhanced to Standard.** When the form opened with an enhanced part and "Standard due diligence" is chosen, a line under the radio buttons says: "The enhanced part is removed when you save. The source of wealth, the documents and the verifications stay." (R12). The three fields keep what was typed until the form is left, so that choosing "Enhanced due diligence" again shows them.
- **Every body carries both fields.** `enhanced` is `null` or the object, and `relationship.sourceOfWealth` is the text or `null`. The form never leaves either out.
- A change of the text of a source that a verification in force covers ends the cover (R25). Over the two text areas, when a verification in force verified either: "Changing the text of a source means it has to be verified again."

**The guard.** Gone since [adviser-portal-due-diligence-entities.md](adviser-portal-due-diligence-entities.md) (accepted 2026-12-18): the form writes every kind of holder and every party. Until then: when the record read has a `holderKind` other than `Individual`, the form is not shown. In its place: "This is the record of a company or a trust. This page cannot change it yet." and a link to the tab. The form of today sends `Individual` and one party for every record; for a record of an entity that is another document than the one it read. The guard goes when [adviser-portal-due-diligence-entities.md](adviser-portal-due-diligence-entities.md) lands (point 8).

---

## The tab Due diligence

### The status card

| Shows | From | Notes |
| --- | --- | --- |
| "Level: <level>" | `level` | Under the badges. Shown for every record, and not for a Customer with no record |
| What is still to do | `missing`, `unverified` | The lines of DD4 with the new names: "Source of wealth is missing.", "Address is not verified.", "Source of funds is not verified." |
| The decision | `submission.decision.level`, `indicators` | The level of the decision in the place of the fixed "Standard due diligence". "What the platform held at the decision:" and one line for each indicator; "Nothing." for an empty list; no row when `indicators` is `null`, which is a decision from before KY5 (R29) |

### Level of due diligence

A block after Relationship, read only, from the staff read. It is the content of the current submission, as the two blocks before it are.

| Row | From | Notes |
| --- | --- | --- |
| Level | `level` | |
| Circumstances | `enhanced.circumstances` | One line each. Not shown at the standard level |
| Why it applies | `enhanced.reason` | Not shown at the standard level |
| The firm examines | `enhanced.examines` | "Source of wealth", "Source of funds" or both |
| The platform holds | `indicators` | One line each, then "These are facts, not a decision." With an empty list: "Nothing that the platform looks at." |

- With no record the block shows the last row only, when the list is not empty: a Customer with no record may have `TaxResidencyOverseas` (R13).
- `HighRiskRating` is in the list only for a caller the server returns it to (R15). The page draws what the read holds and has no gate for it.

### Relationship

- A row "Source of wealth" after "Source of funds", from `relationship.sourceOfWealth`; "Not provided" for `null`.
- Beside "Source of funds" and "Source of wealth", and beside the address in Particulars, a line about its verification, by this rule. When `unverified` of the Customer party names it: "Not verified", in the tone `attention`. Otherwise, when a verification in force verified it and what that verification kept equals what the record holds now, character for character (for an address line for line and the country): "verified by <name> on <verifiedOn>", for the newest such verification. Otherwise no line: the level does not ask for it and nothing covers it.
- The page compares what a verification kept with the record because `unverified` names only what the level asks for (R17), so at the standard level it does not say whether an address is covered.

### Evidence

- **Two tables of documents**, by `group`. "Identity documents" is the table of DD11, with the documents of the group `Identity`. "Supporting documents" is under it, with the documents of the group `Supporting`: Document (the type as a link, the description under it), Issued by, Issued (`issueDate`), Copies, In evidence. It has no column Number, Expires or Same number: a supporting document takes no number (R21).
- Each table has its button: "Record an identity document" and "Record a supporting document". The limit of 20 is of both groups together, and its sentence is in the place of both buttons.
- A party with no supporting document shows the title, the button and "No supporting document."
- **The verifications table.** The column Verified lists what each verification kept, each on its line: "Name: …", "Date of birth: …", "Address: …", "Source of wealth: …", "Source of funds: …". The text of a source is shown whole and wraps. The other columns are as DD11.

---

## The form of a document

`/customers/:id/due-diligence/documents/new`. The button of each table opens it with the group in the address: `?group=identity`, which is also what an address with no group opens, or `?group=supporting`.

- The select "Type" lists the types of the group: the eleven of today, or the seven.
- The title is "Record an identity document" or "Record a supporting document".

For a supporting document:

| Field | Control | Notes |
| --- | --- | --- |
| Type | A select of the seven types | Required. Under it, one sentence for the type chosen, below |
| Description | An input | Marked required. "What the document is, who issued it and what period it covers." |
| Issued by | A select from `GET /countries` | Optional |
| Issue date, Expiry date | Date inputs | Optional |
| "This is a certified copy" | The checkbox and its three fields, as today | |

- No field Number. In its place: "The number of an account, of a tax file or of a contract is not recorded." (R21).
- The sentence of each type, from R20:

| Type | Sentence |
| --- | --- |
| Investment statement | A statement of an investment, a superannuation or a KiwiSaver account. |
| Income document | A payslip, a confirmation of a salary, or a statement of earnings of a tax authority. |
| Financial accounts | The financial statements of a business. |
| Sale agreement | An agreement for the sale of a property, a business or shares, or its settlement statement. |
| Estate document | A grant of probate, letters of administration, or a will. |
| Professional letter | A letter of a lawyer, an accountant or another agent of the person. |
| Utility document | A bill or a letter of a utility, a council or a landlord. |

- A 400 is shown at its field (`errors.Description`, `errors.Number`). A 201 opens the page of the document, as today.
- **The page of a supporting document** is the page of DD16 to DD19 with no row Number, no "Show number" and no sentence of `sameNumber`. Its copies, the upload, the view, the removal and "Who read this" are as they are for an identity document.

---

## The form of a verification

`/customers/:id/due-diligence/verifications/new`.

| Field | Change |
| --- | --- |
| What you verified | Five checkboxes: "Name", "Date of birth", "Address", "Source of wealth", "Source of funds". The two sources are shown only when the party is the Customer party (R23). One that the record does not hold is disabled, with "Not on the record yet." |
| Documents | The checkboxes list the documents of both groups, the identity documents first. A supporting document shows its type and its description |
| Note | Marked required when a source is ticked, as it is for "Other": "Say what the documents showed and what you concluded." (R24) |

- The checkboxes are offered at either level: a firm may verify more than the level asks for (R26).
- **The statement** names what is ticked with the values of the record read: "the address 12 Example Street, Sydney NSW 2000, Australia"; "the source of wealth "<text>""; "the source of funds "<text>"". The address is its lines and the name of its country, with a comma between them.
- The body is as today. It carries no address and no text: the server copies them (R23).
- A 409 `stale_row_version` shows the sentence of today with "the particulars" in the place of "the name and the date of birth", reads the record again, keeps the choices and shows the statement with the new values. A particular that the record no longer holds is unticked and disabled.
- `errors.Verifies` and `errors.Note` are shown at their fields.

---

## The decision card

- **The level is the level of the submission.** "Level: <level>" as text, from `level` of the record read, and "Approve" sends that value as `level`. The card has no control for the level: a person who judges that the other level applies returns the record with a note (R5). Under the text, at the enhanced level: "The record was prepared at this level. To decide at another level, return it to preparation."
- **A rating that needs the enhanced level.** Each option of the select "Risk rating" whose `requiresEnhanced` is `true` reads its name and "— needs enhanced due diligence". At the standard level, when such a rating is chosen, a sentence under the select says: "This rating needs enhanced due diligence. Return the record so that it is prepared at that level, or choose another rating.", and "Approve" is disabled. At the enhanced level every rating can be chosen (R27, R28).
- The sentence names no rating of the Customer and is shown only to the person who chose it.
- A 400 `errors.Level` that still comes is shown under the level.
- Over the card, the indicators of the read: the last row of "Level of due diligence" is in view above it, and the card repeats nothing.

---

## One submission, and the submissions table

- **The table** gains a column Level, after Status, from `level` of each line.
- **The page of a submission** shows "Level: <level>" under its status badge; the row "Source of wealth" in Relationship; the block "Level of due diligence" with the circumstances, the reason and what the firm examines, from `enhanced` of the content, and without the row "The platform holds"; and on the decision the level and the indicators it kept, as the status card shows them.
- "It rests on" lists the verifications of `restsOn`, which at the enhanced level include those of the address and of the sources (R19). They are drawn as the rows of the verifications table.

---

## Acceptance (ED)

| ID | Behaviour |
| --- | --- |
| ED1 | The form of the record has the text area "Source of wealth" and the section "Level of due diligence". It opens with the level of the read chosen. With "Enhanced due diligence" chosen it shows the four circumstances, the reason and the two checkboxes of what the firm examines; with "Standard due diligence" it shows none of them. |
| ED2 | Every `PUT` of the form carries `enhanced`, `null` at the standard level and `{ circumstances, reason, examines }` at the enhanced level, and `relationship.sourceOfWealth`, the text or `null`. A record read with an enhanced part and saved with nothing changed is sent with the same enhanced part and the same source of wealth. |
| ED3 | With indicators on the read, the form lists them over the level with the sentence that they are facts. With none it shows nothing there. Choosing "Standard due diligence" on a record read with an enhanced part shows the sentence of what is removed and what stays. |
| ED4 | A 400 of the write is at its field: `errors.Circumstances`, `errors.Reason`, `errors.Examines`, `errors.SourceOfWealth`. |
| ED5 | Withdrawn by [adviser-portal-due-diligence-entities.md](adviser-portal-due-diligence-entities.md) (accepted 2026-12-18): the form of the record writes a company and a trust (EN1, EN2). Before it: a record whose `holderKind` is not `Individual` showed the sentence of the guard and no form, and the page sent no `PUT`. |
| ED6 | The status card shows "Level: Standard due diligence" or "Level: Enhanced due diligence". What is still to do lists `SourceOfWealth` and `SourceOfFunds` of `missing` and `Address`, `SourceOfWealth` and `SourceOfFunds` of `unverified` with their words. |
| ED7 | The block "Level of due diligence" shows the level, and at the enhanced level the circumstances, the reason and what the firm examines; then the indicators of the read, or "Nothing that the platform looks at." An indicator the page does not know is printed by its name. |
| ED8 | Relationship shows "Source of wealth". Beside the address and each source: "Not verified" when `unverified` names it; "verified by <name> on <day>" for the newest verification in force that verified it and kept what the record holds now; nothing otherwise. A verification that kept another text shows no such line. |
| ED9 | The documents are in two tables by `group`, each with its button; the supporting table has no Number, Expires or Same number. The verifications table lists an address and a source that a verification kept. |
| ED10 | The form of a document opened with `?group=supporting` lists the seven types, marks Description required, shows no Number and the sentence in its place, and shows the sentence of the type chosen. With `?group=identity` or no group it is the form of today. |
| ED11 | The page of a supporting document has no "Show number" and sends no call of the full read. Its copies, upload, view and removal are as DD17 to DD19. |
| ED12 | The form of a verification offers the five checkboxes, the two sources only on the Customer party; one that the record does not hold is disabled. The note is marked required when a source is ticked. The statement names the address and the text of each source ticked. The body carries no address and no text. |
| ED13 | The decision card shows the level of the record and "Approve" sends it. At the enhanced level it sends `"level": "Enhanced"`. |
| ED14 | An option of the select whose `requiresEnhanced` is `true` says so. At the standard level, choosing one shows the sentence and disables "Approve"; at the enhanced level it does neither. |
| ED15 | A decision shows its own level, and "What the platform held at the decision" with one line for each indicator, "Nothing." for an empty list and no row for `null`. |
| ED16 | The submissions table has the column Level. The page of a submission shows the level, the source of wealth, the enhanced part of the content and the level and indicators of its decision. |
| ED17 | DB1 to DB5 of [adviser-portal-due-diligence.md](adviser-portal-due-diligence.md) hold for the reason of the enhanced part and the text of a source: neither is in an address, a store of the browser or the console. |
| ED18 | No page says "enhanced due diligence was conducted", "source verified" without a name and a day, "compliant", "passed" or "cleared". |

---

## Tests

The portal tests of `src/AdviserPortal` will be the executable form of the rows. Suggested places:

| Rows | Where |
| --- | --- |
| ED1–ED5 | `features/dueDiligence/DueDiligenceRecordForm.test.tsx` |
| ED6–ED9, ED15 | `features/dueDiligence/DueDiligenceTab.test.tsx`, with the bodies of due-diligence-enhanced §8.1 as fixtures: a record at the standard level with indicators; at the enhanced level, not ready; at the enhanced level, ready; approved at the enhanced level, read by a holder of the compliance permissions and by an Adviser |
| ED10, ED11 | `features/dueDiligence/IdentityDocumentPages.test.tsx` |
| ED12 | `features/dueDiligence/VerificationForm.test.tsx` |
| ED13, ED14 | `features/dueDiligence/DecisionCard.test.tsx` |
| ED16 | `features/dueDiligence/SubmissionPage.test.tsx` |
| ED17 | `features/dueDiligence/DueDiligenceBrowser.test.tsx`, with a reason and a source text of the fixtures |
| ED18 | `features/dueDiligence/dueDiligenceWords.test.ts` |

Do not re-prove here what the server decides: what a level asks for, what a verification covers, which rating needs the level, who may approve at it.

The pages are looked at in a browser before the cut lands, at a wide and a narrow window, in both themes, with the calls answered from fixtures or on the rich seed, which holds a Customer approved at the enhanced level and one prepared at it with a source that is not verified (due-diligence-enhanced §9.1): the form of the record at each level, the tab at the enhanced level as a holder of the compliance permissions and as an Adviser, the form of a supporting document, the form of a verification of a source with a long text, the decision card at each level.

### Suggested cuts

Each a failing-tests commit and then its code. Each depends only on those before it.

| Cut | What | Rows |
| --- | --- | --- |
| 1 | The words; the source of wealth and the level on the form of the record, and the guard | ED1–ED5 |
| 2 | The tab: the level, the block, the source of wealth, what is still to do | ED6, ED7 |
| 3 | The two tables of documents, the form and the page of a supporting document | ED9–ED11 |
| 4 | The form of a verification, the verification lines beside the address and the sources, the verifications table | ED8, ED9, ED12 |
| 5 | The decision card, the decision lines, the submissions table and the page of a submission | ED13–ED16 |
| 6 | What stays in the browser, the words | ED17, ED18 |

Cut 1 ends the clearing of an enhanced part. Cut 5 lets a record at the enhanced level be approved on a page. Between them a record can be prepared at the enhanced level and not decided in the portal, which is the state of today for a record written over the API.

---

## Messages

| Situation | Message |
| --- | --- |
| Under the two sources, on the form | Source of funds: where the money the customer will pay in comes from. Source of wealth: where the whole of the customer's wealth comes from, and how it was acquired. |
| The indicators, on the form and on the tab | The platform holds: … These are facts, not a decision. Your firm decides which level applies. |
| No indicator, on the tab | Nothing that the platform looks at. |
| Under "What your firm examines" | Each one you tick has to be stated above and verified before the record can be submitted. The address has to be verified too. |
| Under the reason | Everyone who reads this record reads the reason. Do not write a suspicion here. |
| From Enhanced to Standard | The enhanced part is removed when you save. The source of wealth, the documents and the verifications stay. |
| A covered source, on the form | Changing the text of a source means it has to be verified again. |
| The guard | This is the record of a company or a trust. This page cannot change it yet. |
| No number, on the form of a supporting document | The number of an account, of a tax file or of a contract is not recorded. |
| Under Description | What the document is, who issued it and what period it covers. |
| No supporting document | No supporting document. |
| The note of a source | Say what the documents showed and what you concluded. |
| A stale record, on the form of a verification | The record changed. Check the particulars below, then save again. |
| The level, on the decision card | The record was prepared at this level. To decide at another level, return it to preparation. |
| A rating that needs the level | This rating needs enhanced due diligence. Return the record so that it is prepared at that level, or choose another rating. |
| The indicators of a decision | What the platform held at the decision: |

---

## Points confirmed

Each point states the recommendation, which the sections above are written by, and the alternative. All eleven were confirmed as recommended on 2026-12-17.

1. **One portal spec for each server item, and one for the account pages of a compliance officer: nine in all. The ids here are `ED`.** Recommended: each server spec says that its pages are "a portal spec of its own", each lands alone, and this one ends a fault of today. The order is the order of the roadmap, so that each depends only on those before it ([kyc-roadmap.md](../roadmaps/kyc-roadmap.md) §9.2). Alternative: one spec for the pages of KY5 to KY15, which is one build contract of about forty pages and sections, and holds the form of a trust back until the last list is drawn.
2. **The level is chosen on the form of the record, with the enhanced part under it.** Recommended: the enhanced part is a part of the same write, and the person who chooses the level is the one who reads the indicators and writes the relationship. Alternative: a page of its own, `…/due-diligence/level`, which would send the whole document as the form does and so needs everything the form read.
3. **The indicators are shown where the level is chosen and where it is read, as lines of text with one sentence.** Recommended: an indicator informs and requires nothing (R14), so it gets no badge, no tone and no count. Alternative: a notice in the tone `attention` on the status card, which reads as something to act on.
4. **Supporting documents are a second table, and the form opens for one group.** Recommended: an identity document has a number, an expiry and the mark of the same number, and a supporting document has a description; one table would have columns that are empty for half its rows, and one select of eighteen types would mix a passport with a payslip. Alternative: one table with a column Group, and one select with two groups.
5. **The words of a circumstance are those of the rule, cut short, with no section of the Act.** Recommended: the person has to know which circumstance they tick, and the four are the firm's statement, which the platform does not check (R11). A section number on a page reads as the platform's view of the law and has to be kept current (adviser-portal-due-diligence point 13). Alternative: the names of the API, or the words with the section in brackets.
6. **No help text on which document is enough for a source.** Recommended: the form says what each type is, in the words of R20, and the platform does not judge what is enough (R11, R22). Alternative: examples per source, written from the enhanced due diligence guidance and dated.
7. **A rating that needs the enhanced level is said in the select, and "Approve" is disabled at the standard level.** Recommended: the person learns it before they write the reason, and the tenant item already carries the flag. The server still decides. Alternative: the card as today, with the server's sentence at the level after it is sent.
8. **The form of the record is not shown for a record of a company or a trust, until the pages of KY8 land.** Recommended: the form sends `Individual` and one party, and for such a record that write is refused or takes parties out. A sentence is better than a form that cannot save. Alternative: leave the form, and let the server refuse.
9. **Whether an address or a source is covered is worked out by the page from what a verification kept.** Recommended: `unverified` names only what the level asks for, so at the standard level the read does not say whether a verification of an address still fits. The comparison is the server's own rule (R25) on fields the read returns. Alternative: no line beside the address and the sources at the standard level; the verifications table says "for particulars that were changed since".
10. **The level is a line of text, with no badge, and is not on the Customers list.** Recommended: the Customer item carries no level (R38), and a list that reads each record for it sends one call a row. The register prints the level. Alternative: a server change that puts `level` on the item.
11. **No glossary term.** Recommended: level of due diligence, enhanced part, circumstance, indicator, source of wealth and supporting document are terms since KY5.

### Found while writing

- **The verification line of DD10 does not compare.** The line beside the name and the date of birth shows the newest verification in force that verified it, also when the particular changed since; `unverified` then names it and "Not verified" is shown first, so the line is right for those two. For an address and a source at the standard level nothing names it, so this cut compares (point 9).
- **A decision from before KY5 has `"indicators": null`.** The page draws no row for it, which is different from an empty list.
- **`HighRiskRating` reaches only a holder of `due-diligence.approve`** (R15), so an Adviser's block may read "Nothing that the platform looks at." for a Customer whose approved rating is of the band `High`. That is what the rule asks: an Adviser does not read a rating.
- **A firm with one rating that needs the level and a record at the standard level** has a decision card on which that rating cannot be approved. The person returns the record; the card says so.
- **The select of types had one list.** `documentTypes` of `dueDiligenceLabels.ts` becomes two lists; `documentTypeLabel` knows all eighteen.
- **The page of a document finds its document among the parties of the evidence read**, so a supporting document needs no call of its own.

### Found while building

- **DetailItem breaks a text anywhere** (`break-all`), for ids and numbers. A source of wealth, a reason or a circumstance broke in the middle of a word in the browser, so the blocks Relationship and Level of due diligence wrap their texts between words. The source of funds and the purpose of KY4 had the same fault; they wrap between words too.
- **The form of the record reads the evidence** of the record, to say "Changing the text of a source means it has to be verified again." when a verification in force names a source. It is a read of "Calls" of [adviser-portal-due-diligence.md](adviser-portal-due-diligence.md), and a Customer with no record does not send it.
- **The rating of the fixtures with the band High needs the enhanced level**, as in the starting list (due-diligence-enhanced R33). The test of DD6 that approved a record at the standard level with that rating now chooses another one.
- **The words test of DD28** lets "has to be stated above and verified" through, as what is still to do; ED18 adds "conducted" and a source said to be verified without "by".
- **The portal suite has a flaky unhandled error** after the teardown of a test file, `Cannot read properties of null (reading '_location')`, in about half of the full runs; every test passes. It is on `master` before this cut too, from files of other features, and is not changed here. Fixed on 2026-12-26: a timer of RTK Query outlived the test file, and `src/test/timers.ts` now ends the timers of a file with it.

---

## Still open

- A help text on evidence of a source.
- The Back Office form for the risk ratings of a firm, with `requiresEnhanced`: [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) (accepted and landed 2026-12-18).
- The level on the Customers list.

---

## Changes to other docs

Made on 2026-12-17, when this file was accepted. The rows of the landing are made with the code.

| Doc | Change |
| --- | --- |
| [adviser-portal-due-diligence.md](adviser-portal-due-diligence.md) | "Words and tones": the level, the new names of `missing` and `unverified`, the seven types. DD3, DD4, DD6, DD8, DD10, DD11, DD13, DD15, DD20, DD21: a clause each that points here. "Still open": the pages of the enhanced level leave it. History row |
| [README.md](README.md) | The row of this file |
| [features/due-diligence-enhanced.md](../features/due-diligence-enhanced.md) | §9: the pages are this file; the three bullets of "Until that spec lands" go when it lands. History row |
| [features/due-diligence-entities.md](../features/due-diligence-entities.md) | §9: the form of the record shows the guard for a record of a company or a trust |
| [kyc-roadmap.md](../roadmaps/kyc-roadmap.md) | §9 step 5 and §9.2: accepted. With the code: §3, a page shows the enhanced level |
| [docs/README.md](../README.md), [function-plan.md](../function-plan.md) | "Current work" names this file as open |

---

## Where the code and its tests are

The paths are under `src/AdviserPortal/src/`. The fixtures are `test/dueDiligence.tsx`, with the bodies of due-diligence-enhanced §8.1.

| Part | Code | Tests |
| --- | --- | --- |
| The types of the reads and the words | `features/dueDiligence/dueDiligenceApi.ts`, `dueDiligenceLabels.ts`; `shared/types/tenant.ts` (`requiresEnhanced`) | the files below |
| The form of the record (ED1 to ED5) | `features/dueDiligence/DueDiligenceRecordForm.tsx` | `DueDiligenceRecordForm.test.tsx` |
| The tab: the level, the block, the documents by group, the lines beside the address and the sources, the verifications, the submissions (ED6 to ED9, ED15, ED16) | `DueDiligenceTab.tsx`, `dueDiligenceParts.tsx` (`LevelBlock`, `ComparedNote`, `DecisionLines`) | `DueDiligenceTab.test.tsx` |
| A supporting document (ED10, ED11) | `IdentityDocumentForm.tsx`, `IdentityDocumentPage.tsx` | `IdentityDocumentPages.test.tsx` |
| A verification (ED12) | `VerificationForm.tsx` | `VerificationForm.test.tsx` |
| The decision card (ED13, ED14) | `DecisionCard.tsx` | `DecisionCard.test.tsx` |
| One submission (ED16) | `SubmissionPage.tsx` | `SubmissionPage.test.tsx` |
| What stays in the browser, the words (ED17, ED18) | — | `DueDiligenceBrowser.test.tsx`, `dueDiligenceWords.test.ts` |

---

## History

What changed in this file after it was written. The text of each change is in git.

| Date | Change |
| --- | --- |
| 2026-12-17 | Accepted. The eleven points confirmed as recommended; "Changes to other docs" made. Not landed |
| 2026-12-17 | Landed as written, in six cuts. "Found while building" and "Where the code and its tests are" added. The pages were looked at in a browser at 1400 and 420 px in both themes, with the calls answered from fixtures and not by the backend |
| 2026-12-17 | With [adviser-portal-due-diligence-screening.md](adviser-portal-due-diligence-screening.md), accepted: "Words" gains the two indicators of screening; "Out" and "Still open" no longer hold them |
| 2026-12-18 | With [adviser-portal-due-diligence-entities.md](adviser-portal-due-diligence-entities.md), accepted: the guard and ED5 go; "Words" gains the two circumstances of a company and a trust; "Out" and "Still open" no longer hold them |
| 2026-12-18 | With [adviser-portal-due-diligence-entities.md](adviser-portal-due-diligence-entities.md), landed: the form of the record has no guard and writes every kind. No rule changed |
| 2026-12-18 | "Out" and "Still open": the Back Office form is [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) (accepted 2026-12-18, not landed). No rule changed |
| 2026-12-18 | The Back Office pages of [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) landed as written. No rule changed |
