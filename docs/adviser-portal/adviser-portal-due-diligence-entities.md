---
title: Adviser Portal — Company and trust pages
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
  - adviser-portal-page-structure.md
  - adviser-portal-dashboard.md
  - ../customer-portal/customer-portal-due-diligence.md
  - ../roadmaps/kyc-roadmap.md
  - ../features/due-diligence-entities.md
  - ../features/due-diligence-records.md
  - ../features/due-diligence-evidence.md
  - ../features/due-diligence-enhanced.md
  - ../features/due-diligence-file-and-register.md
  - ../features/interest-run.md
  - ../features/fif-report.md
  - ../glossary.md
---

# Adviser Portal — Company and trust pages

Portal cut for a Customer that is a company or a trust, and for the people and the entities behind any Customer. It is the fourth of the nine portal specs of [kyc-roadmap.md](../roadmaps/kyc-roadmap.md) §9.2, and it draws roadmap item **KY8**. It consumes [features/due-diligence-entities.md](../features/due-diligence-entities.md), accepted and landed (2026-12-15). Backend contracts live in that Feature Spec. This file owns the page scope, the field bindings, the words and the acceptance rows `EN` in the Adviser Portal. It needs [adviser-portal-due-diligence-enhanced.md](adviser-portal-due-diligence-enhanced.md) landed: a trust is prepared at the enhanced level.

Since KY8 a record may be of a `Company` or a `Trust` and may name up to 29 related parties. The pages were built for one party that is a person. A record of a company or a trust is written over the API only, and what the tab shows for one is not specified.

It needs **one server change**, in "Server part": a name on a former party of the evidence read. No route, table, permission or problem code.

**Status is `accepted`** (2026-12-18), and it landed on 2026-12-18. The eleven points of "Points confirmed" were confirmed as recommended on 2026-12-18, and the changes of "Changes to other docs" were made when it was accepted. No mockup was drawn for it: the pages are looked at in a browser before the cut lands ("Tests").

No page of this cut works out who is a beneficial owner, marks a trustee as one, or says that every person behind a Customer was found (due-diligence-entities R22; roadmap P1). A page shows what a person of the firm stated, and asks for what the record lacks.

Backend prerequisites (landed):

- `holderKind` `Company` and `Trust`, `parties` with 1 to 30 entries, `entity`, the fields of a related party and `riskMitigated` on the write and the staff read (due-diligence-entities R4 to R27, R40, R41).
- `missing` on the record and on each related party; `unverified` and `underDueDiligence` on each party (R21, R23, R24, R30).
- Five entity document types and the group `Entity`; `Structure` and `Authority` in `verifies`; a verification on an entity (R28, R29).
- Every party of the record on the evidence read, with `former` (R43).
- The parties of a submission on its read (R42).
- `rwtRates` on the tax profile read (R37, R38).

Session stays the BFF cookie. All calls go through `/api`.

---

## Current slice

**In**

- On the form of the record: the kind of holder, the particulars of an entity, the two circumstances of a company or a trust, and the statement of a trust.
- A form as a page for one related party, to add it and to change it; and the action that takes a party out of the record.
- On the tab Due diligence: the Customer party as a person or as an entity, a table of the related parties, what each party lacks, and the former parties.
- A page for one related party, with what it is to the Customer, its particulars and its evidence.
- On the form of a document: the five entity types. On the form of a verification: an entity, `Structure` and `Authority`. Both forms take the party they are for.
- On the page of a submission: its parties as they were.
- On the tax profile form: the rates this Customer may choose.
- The guard of [adviser-portal-due-diligence-enhanced.md](adviser-portal-due-diligence-enhanced.md) on the form of the record goes.
- The server part.

**Out**

- Putting a former party back into a record. The server takes a former party named again by its id (R9); this cut adds a party as a new one ("Still open").
- A link between two records that hold the same person. The platform does not link them (R11).
- A tree of ownership, a share as a number, a chart. The record is flat (R12).
- The kind of holder on the Customers list. The Customer item carries none (R45).
- Anything on the report forms for a FIF report of a company or a trust. The form shows the server's sentence (R39).
- The Customer Portal: "Your details" for a company and a trust (R44). A portal spec of its own in `customer-portal/`.

---

## Routes

Routes in **bold** are new.

| Path | Who | Notes |
| --- | --- | --- |
| **`/customers/:id/due-diligence/parties/new`** | as `/customers/:id/due-diligence` | Add a related party. `?kind=person` or `?kind=entity` |
| **`/customers/:id/due-diligence/parties/:partyId`** | the same | One related party, in the current submission or former |
| **`/customers/:id/due-diligence/parties/:partyId/edit`** | the same | Change a related party |
| `/customers/:id/due-diligence` | as today | The Customer party, the related parties, the former parties |
| `/customers/:id/due-diligence/edit` | as today | The kind of holder and an entity |
| `/customers/:id/due-diligence/documents/new`, `…/verifications/new` | as today | `?party=<partyId>`; with none, the Customer party |
| `/customers/:id/due-diligence/submissions/:number` | as today | The parties of the submission |
| `/customers/:id/tax` | as today | The rates of the kind of holder |

- The three new routes show the header of the Customer and the tabs with Due diligence current (PS34).
- The id of the Customer party on the route of a party opens the tab: the Customer party is drawn there.
- A party id the record does not have shows "Not found" under the header of the Customer.
- A ComplianceOfficer opens the three routes; they join the routes of compliance-role R23.

---

## Calls

No new call. `C` stands for `/users/customers/{customerId}`.

| Call | Change |
| --- | --- |
| `GET C/due-diligence` | The pages read every party, `holderKind`, `enhanced.riskMitigated` and the two lists of what is missing |
| `PUT C/due-diligence` | Every form of the record sends the whole document: "One write" below |
| `GET C/due-diligence/evidence` | One entry for each party of the record; `former`; `name` on a former party ("Server part") |
| `POST C/due-diligence/parties/{partyId}/documents`, `…/verifications` | The party of the address |
| `GET C/due-diligence/submissions/{number}` | `parties` of the content |
| `GET` and `PUT C/tax-profile` | `rwtRates` |

### One write

The server has one write of a record, which replaces everything: a related party that the body does not carry leaves the submission (R40). Three pages send it: the form of the record, the form of a party, and "Take out of the record".

- One function builds the body from the staff read: `holderKind`, each party with its `id`, `role` and `person` or `entity`, the fields of a related party, `relationship`, `enhanced` and `rowVersion`. It leaves out what only a read has (`kind`, `countryName`, `underDueDiligence`, `unverified`, `missing`).
- Each page changes its own part of that body and nothing else. The form of the record changes the kind, the Customer entry, the relationship and the enhanced part, and sends every related party as it read it. The form of a party changes or adds one related entry. "Take out of the record" leaves one out.
- A test sends a record of a trust with four parties through each page with nothing changed and asserts that the body equals the read, field for field.
- The `rowVersion` of the read guards it: a 409 means a colleague wrote in between, and the page shows the conflict notice, keeps what was typed and sends nothing again.

---

## Words

These join the functions of `dueDiligenceLabels.ts`. A name a function does not know is printed as it is.

| Value | Word |
| --- | --- |
| `holderKind` `Individual`, `Company`, `Trust` | Individual; Company; Trust |
| A party `Person`, `Entity` | Person; Entity |
| `positions` | Trustee; Settlor; Protector; Beneficiary; Director; Shareholder; Nominee director; Nominee shareholder |
| `beneficialOwner` `Ownership` | Beneficial owner, by ownership of more than 25 % |
| `beneficialOwner` `Control` | Beneficial owner, by effective control |
| `actsOnBehalf` `true` | Acts on behalf of the customer |
| `holdsLogin` `true` | Holds the customer's login |
| `underDueDiligence` `true` / `false` | Under due diligence / Named only |
| `circumstances` `PersonalAssetVehicle` | A trust or another vehicle for holding personal assets |
| `circumstances` `NomineeArrangement` | A company with a nominee shareholder, shares in bearer form, or a nominee director |
| `missing` of the record | `LegalName` Legal name; `LegalForm` Legal form; `Country` Country; `RegistrationNumber` Registration number; `Structure` Ownership and control structure; `Trustee` A trustee; `BeneficialOwner` A beneficial owner; `Beneficiaries` The beneficiaries, named or by class; `LoginHolder` The person who holds the login; `Circumstance` The circumstance that the kind of holder asks for; `RelatedParty` Something of a related party |
| `missing` of a related party | `FamilyName` Family name; `LegalName` Legal name; `DateOfBirth` Date of birth; `Address` Address; `Authority` Authority to act |
| `unverified` `Structure`, `Authority` | Structure; Authority to act |
| `type` of the group `Entity` | `TrustDeed` Trust deed; `RegisterExtract` Register extract; `Constitution` Constitution; `OwnershipDocument` Ownership document; `AuthorityDocument` Authority document |

- **The name of a party**: the legal name of a person as today; `legalName` of an entity; "Not named yet" when neither holds anything.
- "Named only" is a party the law asks a firm to name and not to conduct due diligence on: a settlor with no control, a nominee, a trustee company (R21). It has no tone.
- What a party lacks reads with its name first: "Robin Harper: date of birth is missing." "Harper Family Trust: structure is not verified."

---

## The form of the record

`/customers/:id/due-diligence/edit`. The guard for a record of a company or a trust goes: the form now writes every kind.

### The kind of holder

A select "Kind of holder": Individual, Company, Trust. It replaces the fixed text.

- It can be changed while the record has no submission that is `Approved` or `Declined`. After that it is text, with: "The kind cannot change once the record has a decision. A different holder is a different customer." (R6).
- The server also refuses a change while the Customer party has a document, a verification or a screening, and when the tax profile has a rate the new kind cannot choose (R6, R38). The page does not know all of that; a 400 `errors.HolderKind` is shown under the select.
- Changing the kind changes the fields under it at once and sends nothing. The Customer entry keeps its `id` and carries `person` for Individual and `entity` for the other two (R8). The positions of the related parties are of the old kind: the form says "The related parties keep their positions. Change them before you save, or the save is refused." when the record has a related party with a position.

### The entity

For Company and Trust, in the place of the name and the date of birth:

| Field | Control | Sent as |
| --- | --- | --- |
| Legal name | An input of the width `long`, at most 200 characters | `entity.legalName` |
| Legal form | An input, at most 200 characters. "What it is in law: New Zealand limited company, discretionary family trust." | `legalForm` |
| Formed under the law of | A select from `GET /countries` | `country` |
| Registration number | An input, at most 50 characters. "A company number or a New Zealand Business Number." Shown for a Trust too, and asked for a Company only | `registrationNumber` |
| Formed on | A date input. "The day it was incorporated, or the day its deed was signed." | `formedOn` |
| Registered office or address | The four lines and the country of today | `address` |
| Ownership and control structure | A text area, at most 2,000 characters. "Who owns it, who controls it, and the powers that bind it." | `structure` |
| Classes of beneficiaries | A text area, at most 2,000 characters. Trust only. "A description of each class or type of beneficiary." | `beneficiaryClasses` |
| Charitable objects | A text area, at most 2,000 characters. Trust only | `charitableObjects` |

- Nothing is required by the form, as today. A 400 is shown at its field (`errors.LegalName`, `errors.LegalForm`, `errors.Country`, `errors.RegistrationNumber`, `errors.FormedOn`, `errors.Lines`, `errors.Structure`, `errors.BeneficiaryClasses`, `errors.CharitableObjects`).
- Under "Classes of beneficiaries": "A beneficiary your firm names is added as a related party with the position Beneficiary. The record takes named beneficiaries, classes, or both." (R14).
- Over the fields, when a verification in force verified the name or the structure: "Changing the legal name, the registration number, the legal form, the country, the day it was formed or the structure means it has to be verified again." (R29).

### The level

The section "Level of due diligence" of [adviser-portal-due-diligence-enhanced.md](adviser-portal-due-diligence-enhanced.md), with these changes.

- **The circumstances follow the kind.** A Trust has five checkboxes: the four, and "A trust or another vehicle for holding personal assets". A Company has six: those five and "A company with a nominee shareholder, shares in bearer form, or a nominee director". An Individual has the four.
- **What the kind asks for.** For a Trust, over the radio buttons: "A trust is prepared at the enhanced level, with the circumstance of a trust or another vehicle for holding personal assets. Until then the record cannot be submitted." For a Company with a related party in the position Nominee director or Nominee shareholder: the same with "A company with a nominee" and its circumstance. The form ticks nothing by itself: a person states a circumstance (R26).
- **The statement of a trust.** A text area "Why your firm is satisfied without verifying the address and the source", at most 1,000 characters, sent as `enhanced.riskMitigated`, `null` when empty. It is shown only for a Trust while "A trust or another vehicle for holding personal assets" is the one circumstance ticked. Under it: "Leave this empty when your firm verifies the address and the source. With a text here, the record asks for no such verification. The sources are still stated." (R27). When a second circumstance is ticked the field goes, and what it held is not sent.
- A 400 `errors.Circumstances` and `errors.RiskMitigated` are shown at their fields.

---

## The form of a party

`/customers/:id/due-diligence/parties/new` and `…/parties/:partyId/edit`. It reads the record. It is reached from the table of related parties and from the page of a party, and returns there. While the current submission is not in preparation it shows the sentence of the form of the record and no form.

The kind of a new party is in the address, and the title says it: "Add a person" or "Add an entity". A party keeps its kind (R8), so the edit form has no control for it.

**The particulars.** For a person: the three name fields, the date of birth and the address, as on the form of the record. For an entity: Legal name, Legal form, Formed under the law of, Registration number, Formed on, Registered office or address, and Ownership and control structure. No field of beneficiaries.

**What this party is to the customer.**

| Field | Control | Notes |
| --- | --- | --- |
| Positions | A checkbox for each of the four positions of the kind of holder | Not shown for an Individual, which has none (R16) |
| Beneficial owner | Two checkboxes: "Owns more than 25 %, directly or through others" and "Has effective control, directly or through others" | A person only. Sent as `beneficialOwner`, `null` with neither |
| Acts on behalf of the customer | A checkbox. "Gives instructions, signs, or uses the customer's login." | `actsOnBehalf` |
| On what authority | An input of the width `long`, at most 500 characters. "Trustee under the deed. Enduring power of attorney of 3 March 2028." | Shown while the checkbox is ticked. `authority` |
| Holds the customer's login | A checkbox | A person, while "Acts on behalf" is ticked. `holdsLogin` |
| Note | A text area, at most 1,000 characters. "The share held, the layers between, why a trustee has no control." | `note` |

- Over the section: "Your firm says what this party is. The platform works out no ownership and marks no one as a beneficial owner." (R22).
- Under "Beneficial owner": "A beneficial owner and a party that acts on behalf are under due diligence: the record asks for a date of birth and an address, a verification and, for a person, a screening. Any other party is named only." (R21, R24).
- Under Note: "Everyone who reads this record reads the note. Do not write a suspicion here." (R20).
- **One login holder.** When another party holds the login and the box is ticked here: "<name> holds the login now. Saving moves it to this person." The body then carries `holdsLogin` `false` on that party (R19).
- **At least one thing.** With no position, no beneficial ownership and "Acts on behalf" unticked, a sentence over the buttons says: "A related party needs a position, a beneficial ownership or an authority to act." and "Save" is disabled (R20).
- **The limit.** A record with 30 parties shows no "Add" button, and the route of a new party shows "A record holds at most 30 parties." (R10).
- A 400 is shown at its field (`errors.Positions`, `errors.BeneficialOwner`, `errors.Authority`, `errors.HoldsLogin`, `errors.Note`, the fields of the particulars); `errors.Parties` as a sentence over the form.
- "Save" sends the write of "One write" and returns: a new party to the tab, a changed one to its page.

**Take out of the record.** A button on the page of a party, while the current submission is in preparation. It asks for confirmation: "<name> leaves this record. Its documents, verifications, screenings and identity checks stay, under Former parties. A party with none of them is removed." (R9). Then it sends the write without the entry and returns to the tab.

---

## The tab Due diligence

### What is still to do

The lines of the status card, from `missing` of the record, then for each party its `missing` and its `unverified`, with the words of "Words". `RelatedParty` is not printed as a line: the lines of the related parties say what it stands for.

### Particulars

The block shows "Kind of holder" and the Customer party.

- A person: as today.
- An entity: Legal name, Legal form, Formed under the law of, Registration number, Formed on, Registered office or address, Ownership and control structure, and for a Trust the classes of beneficiaries and the charitable objects. A `null` reads "Not provided".
- Beside Legal name: the verification line of `Name`. Beside "Ownership and control structure": that of `Structure`. Beside the address: that of `Address`. Each by the rule of [adviser-portal-due-diligence-enhanced.md](adviser-portal-due-diligence-enhanced.md), "Relationship": "Not verified" when `unverified` names it, otherwise the newest verification in force that kept what the record holds now.

### Related parties

A section after Particulars, from the related entries of `parties`, in the order of the read.

| Column | From | Notes |
| --- | --- | --- |
| Name | `person` or `entity` | A link to the page of the party. "Person" or "Entity" under it |
| What it is | `positions`, `beneficialOwner`, `actsOnBehalf`, `holdsLogin` | The words of each, one a line |
| Due diligence | `underDueDiligence` | "Under due diligence" or "Named only" |
| Still to do | `missing`, `unverified` | "<n> missing, <m> not verified", in the tone `attention`; empty when both are empty |

- Over the table, while the current submission is in preparation or there is no record: "Add a person" and "Add an entity". With no record they are disabled, with "Record the particulars first."
- With no related party: for a Company and a Trust, "No related party yet. Add the trustees, the directors, the people who own or control the customer, and the person who acts for it."; for an Individual, "No related party. Add one when someone else acts for this customer, or owns or controls what the customer holds."
- The table has no evidence. The evidence of a related party is on its page.

### Level of due diligence

The block of [adviser-portal-due-diligence-enhanced.md](adviser-portal-due-diligence-enhanced.md) gains a row "Satisfied without verification", from `enhanced.riskMitigated`, shown when it is not `null`, with the text and: "The record asks for no verification of an address or of a source while this stands."

### Evidence

The section shows the evidence of the **Customer party**, as today, with a third table when the party has one: "Entity and authority documents", the documents of the group `Entity`, with the columns of the supporting table. An entity shows the entity table first, and the identity table only when it holds a document of that group.

Each button opens its form for the Customer party.

### Former parties

A section after Evidence, from the entries of the evidence read whose `former` is `true`. It is not shown when there is none.

| Column | From |
| --- | --- |
| Name | `name` ("Server part"); "Former party" when it is `null`. A link to the page of the party |
| Kind | `kind` |
| Documents, Verifications | The number of each |

Over it: "These parties were in an earlier submission. Their evidence stays on the record."

---

## The page of a party

`/customers/:id/due-diligence/parties/:partyId`. It reads the record and the evidence. Top to bottom: what the party is, its particulars, what it lacks, its evidence.

- **The title** is the name of the party, with "Person" or "Entity", and "Under due diligence" or "Named only".
- **What it is to the customer**: the positions, the beneficial ownership, "Acts on behalf of the customer" with the authority, "Holds the customer's login", and the note.
- **Particulars**: those of a person or of an entity, with the verification line beside the name, the date of birth, the address, the structure and the authority.
- **Still to do**: the lines of `missing` and `unverified` of the party, or "Nothing is missing for this party."
- **Evidence**: the three tables of documents, with their buttons, and the verifications table with "Record a verification", as the tab draws them for the Customer party. Each button opens its form with `?party=` of this party.
- **Actions**, while the current submission is in preparation: "Edit" and "Take out of the record".
- The Screening page of the party is reached from here by a link, for a caller who may open it. The identity checks of a person are a table of its evidence on this page ([adviser-portal-due-diligence-identity-checks.md](adviser-portal-due-diligence-identity-checks.md) IC1; accepted 2026-12-18).

**A former party.** The page shows the name of the evidence read, "Former party", the documents with their copies and "Remove", and the verifications as they are. It shows no particulars, which the reads of today do not hold for a party outside the current submission, no "Record a verification" (R43), and no action on the party.

---

## The forms of a document and of a verification

Both take `?party=<partyId>` and return to the page they were opened from: the tab for the Customer party, the page of the party otherwise. The title names the party: "Record a verification for Robin Harper".

**A document.** A third group, `?group=entity`, with the five types and their sentences, from R28:

| Type | Sentence |
| --- | --- |
| Trust deed | A trust deed, or a deed of appointment, retirement or variation. |
| Register extract | A certificate or an extract of a register of companies or of another public register. |
| Constitution | The constitution of a company, a shareholders' agreement or the like. |
| Ownership document | A share register, a structure chart, or a written statement about the owners, the controllers or the nominees. |
| Authority document | A power of attorney, a resolution, an authority to act form or a court order. |

The fields are those of a supporting document: Description is marked required, there is no Number ("An entity document takes no number."), and the country, the dates and the certification are optional.

**A verification.** "What you verified" lists what this party can have verified (R29):

| Party | Checkboxes |
| --- | --- |
| A person | Name; Date of birth; Address; "Authority to act" when the party acts on behalf |
| An entity | "Legal name and registration number"; "Structure"; Address; "Authority to act" when the party acts on behalf |
| The Customer party, of either kind | Also Source of wealth and Source of funds |

- One that the record does not hold is disabled, as today.
- The note is marked required when Structure is ticked: "Say what the documents showed about who owns and controls the entity."
- The statement names what the server will copy: "the legal name Harper Family Trust and its registration number"; "the structure: Discretionary family trust, New Zealand, formed on 2015-06-02, and the text of the structure"; "the authority "Trustee under the deed"".
- For a former party the form is not shown: "This party is not in the current submission." (R43).

---

## One submission

The page of a submission shows the kind of holder, the Customer party as a person or an entity, and a table "Related parties" of the parties that were in it, with the columns Name and What it is, and the note of each. A name is a link to the page of the party when the party is still on the record. A discarded submission shows its sentence and no party.

---

## The tax profile form

`/customers/:id/tax`. The select of the RWT rate lists `rwtRates` of the read, lowest first, and "No rate chosen". For a company: 28, 33 and 39, and under the select: "With no rate chosen and the IRD number held, 28 % applies to a company." (R37). The five rates of today are no longer a list in the page. A 400 `errors.RwtRatePercent` is shown at the field, as today.

---

## Server part

One change, to the Feature Spec that owns the rule, made in place when this file was accepted.

### S1. The name of a former party

Rule R43 of [due-diligence-entities.md](../features/due-diligence-entities.md) gains:

> An entry of a former party also carries `name`: the name of the party in the latest submission that holds it, the first, middle and family names of a person with one space between them or the legal name of an entity, as the due diligence file prints a former party (due-diligence-file-and-register R25). It is left out when no submission holds the party, or when it has no name there, and a page reads it as `null`. An entry of a party in the current submission carries no `name`: the staff read has its particulars.

**Why it is needed.** The evidence read returns a former party by its id, with its documents, so that they can be read and removed. The staff read returns the parties of the current submission only. So a page has documents and verifications of a party it cannot name, unless it reads every earlier submission to find one that held it. The due diligence file already prints the name by this rule.

Tests, written first, in `Application.FunctionalTests`, `DueDiligence/EntityEvidenceTests`: a party that was in an approved submission and is left out of the next reads with the name it had there; a party added and taken out in one submission in preparation, with a document, reads with no `name`; a party in the current submission has no `name`; another Tenant's record is 404.

---

## Acceptance (EN)

| ID | Behaviour |
| --- | --- |
| EN1 | The form of the record has the select "Kind of holder" while the record has no decided submission, and the kind as text with its sentence after. Choosing Company or Trust shows the fields of an entity in the place of the name and the date of birth, and for a Trust the two fields of beneficiaries. A 400 `errors.HolderKind` is under the select. |
| EN2 | The form sends `holderKind`, the Customer entry with the `id` of the read and `person` or `entity` by the kind, and every related party of the read as it was read. A record of a trust with related parties that is saved with nothing changed is sent as it was read. |
| EN3 | The circumstances offered are four for an Individual, five for a Trust and six for a Company. For a Trust, and for a Company with a nominee, the sentence of what the kind asks for is shown, and the form ticks nothing by itself. |
| EN4 | The text area of the statement of a trust is shown only for a Trust whose one ticked circumstance is `PersonalAssetVehicle`, and is sent as `enhanced.riskMitigated`. With a second circumstance it is not shown and not sent. |
| EN5 | The form of a party opens for a person or an entity by the address, with the particulars of its kind and the section of what it is to the customer: the four positions of the kind of holder, none for an Individual; the two checkboxes of a beneficial owner for a person only; the authority while "Acts on behalf" is ticked; the login for a person who acts on behalf. |
| EN6 | A save of the form of a party sends the whole document with that entry added, without an `id`, or changed, with its `id`, and every other party as it was read. Ticking the login while another party holds it shows the sentence and sends `holdsLogin` `false` on that party. |
| EN7 | With nothing that the party is to the customer, "Save" is disabled and the sentence is shown. A record with 30 parties has no "Add" button. A 400 is at its field, and `errors.Parties` over the form. A 409 keeps what was typed. |
| EN8 | "Take out of the record" asks for confirmation and sends the whole document without the entry. It is shown only while the current submission is in preparation. |
| EN9 | The status card lists the names of `missing` of the record but `RelatedParty`, and for each party its `missing` and `unverified`, each with the name of the party first. |
| EN10 | Particulars shows the kind of holder and the Customer party, an entity with the fields of its section, and the verification lines of the name, the structure and the address. |
| EN11 | The table of related parties lists each related party with what it is, "Under due diligence" or "Named only", and how much is still to do; each name opens the page of the party. The sentence of an empty table is that of the kind of holder. |
| EN12 | The page of a party shows what it is to the customer, its particulars with the verification lines, what it lacks, and its documents and verifications with their buttons, which open the forms with `?party=`. |
| EN13 | The forms of a document and of a verification opened with `?party=` write for that party and return to its page; with none, for the Customer party, and return to the tab. |
| EN14 | The form of a document opened with `?group=entity` lists the five types with their sentences, marks Description required and shows no Number. |
| EN15 | The form of a verification offers the checkboxes of "A verification" for the party: no date of birth for an entity, no structure for a person, the authority only for a party that acts on behalf, the sources only on the Customer party. The note is marked required with Structure. The statement names what is copied. |
| EN16 | Former parties are listed after the evidence, each by the `name` of the evidence read. The page of a former party shows its documents and verifications, no particulars, no "Record a verification" and no action on the party. |
| EN17 | The page of a submission shows the kind, the Customer party and the related parties as they were, with what each was and its note. |
| EN18 | The block "Level of due diligence" shows "Satisfied without verification" with its text and sentence when `riskMitigated` is not `null`. |
| EN19 | The tax profile form lists the rates of `rwtRates` and no other, with the sentence of a company for a list of 28, 33 and 39. |
| EN20 | A record of an Individual with no related party shows the tab, the form and the page of a submission as they were before this cut, with the select of the kind and the empty table of related parties added. |
| EN21 | No page marks a party as a beneficial owner that the read does not, and none says that the parties are complete. |
| EN22 | DB1 to DB5 of [adviser-portal-due-diligence.md](adviser-portal-due-diligence.md) hold for the particulars, the note and the authority of a party. An address holds the id of a party and nothing of it. |
| EN23 | The server part: `name` on a former party (S1), by its tests. |

---

## Tests

The portal tests of `src/AdviserPortal` will be the executable form of the rows. Suggested places:

| Rows | Where |
| --- | --- |
| EN1–EN4, EN20 | `features/dueDiligence/DueDiligenceRecordForm.test.tsx`, with the staff item of due-diligence-entities §8.1 as a fixture |
| EN2, EN6, EN8 | `features/dueDiligence/recordWrite.test.ts`: the body built from the read, for an individual, a company and a trust with four parties |
| EN5–EN7 | `features/dueDiligence/PartyForm.test.tsx` |
| EN9–EN11, EN16, EN18 | `features/dueDiligence/DueDiligenceTab.test.tsx` |
| EN8, EN12, EN16 | `features/dueDiligence/PartyPage.test.tsx` |
| EN13–EN15 | `features/dueDiligence/IdentityDocumentPages.test.tsx` and `VerificationForm.test.tsx` |
| EN17 | `features/dueDiligence/SubmissionPage.test.tsx` |
| EN19 | The tests of the tax profile form |
| EN21, EN22 | `dueDiligenceWords.test.ts` and `DueDiligenceBrowser.test.tsx` |
| EN23 | Functional tests: "Server part" |

Do not re-prove here what the server decides: who is under due diligence, what a kind of holder asks for, what a level asks of each party, when the kind may change, which party a save keeps or deletes.

The pages are looked at in a browser before the cut lands, at a wide and a narrow window, in both themes, on the rich seed, which holds an approved family trust with a trustee company, an approved company with one director, and a trust in preparation with a beneficial owner who lacks a date of birth and no login holder (due-diligence-entities §9.1): the tab of each; the form of the record for each kind; the form of a person and of an entity; the page of a party with evidence; a party taken out, and the former party it leaves.

### Suggested cuts

Each a failing-tests commit and then its code. Each depends only on those before it.

| Cut | What | Rows |
| --- | --- | --- |
| 1 | The server part | EN23 |
| 2 | The words; the body built from the read; the form of the record sends every party as read, and the guard goes | EN2, EN20 |
| 3 | The tab, read only: the Customer party as an entity, the table of related parties, what is still to do, the former parties; the page of a submission | EN9–EN11, EN16, EN17 |
| 4 | The kind of holder and the entity on the form of the record; the circumstances and the statement of a trust | EN1, EN3, EN4, EN18 |
| 5 | The form of a party, and "Take out of the record" | EN5–EN8 |
| 6 | The page of a party; the forms of a document and of a verification for a party; the entity types; Structure and Authority | EN12–EN15 |
| 7 | The tax profile form; the words, what stays in the browser | EN19, EN21, EN22 |

Cut 2 is the one that makes a save safe for a record with related parties. Until cut 4 the form still shows the guard for a kind it cannot draw.

---

## Messages

| Situation | Message |
| --- | --- |
| The kind is fixed | The kind cannot change once the record has a decision. A different holder is a different customer. |
| A change of kind with positions | The related parties keep their positions. Change them before you save, or the save is refused. |
| A covered entity, on the form | Changing the legal name, the registration number, the legal form, the country, the day it was formed or the structure means it has to be verified again. |
| Under the classes of beneficiaries | A beneficiary your firm names is added as a related party with the position Beneficiary. The record takes named beneficiaries, classes, or both. |
| A trust, over the level | A trust is prepared at the enhanced level, with the circumstance of a trust or another vehicle for holding personal assets. Until then the record cannot be submitted. |
| Under the statement of a trust | Leave this empty when your firm verifies the address and the source. With a text here, the record asks for no such verification. The sources are still stated. |
| Over "What this party is" | Your firm says what this party is. The platform works out no ownership and marks no one as a beneficial owner. |
| Under "Beneficial owner" | A beneficial owner and a party that acts on behalf are under due diligence: the record asks for a date of birth and an address, a verification and, for a person, a screening. Any other party is named only. |
| The login moves | Robin Harper holds the login now. Saving moves it to this person. |
| Nothing that the party is | A related party needs a position, a beneficial ownership or an authority to act. |
| The limit | A record holds at most 30 parties. |
| Confirm "Take out of the record" | Robin Harper leaves this record. Its documents, verifications, screenings and identity checks stay, under Former parties. A party with none of them is removed. |
| No related party, a company or a trust | No related party yet. Add the trustees, the directors, the people who own or control the customer, and the person who acts for it. |
| No related party, an individual | No related party. Add one when someone else acts for this customer, or owns or controls what the customer holds. |
| Over the former parties | These parties were in an earlier submission. Their evidence stays on the record. |
| A verification for a former party | This party is not in the current submission. |
| Satisfied without verification | The record asks for no verification of an address or of a source while this stands. |
| The rate of a company | With no rate chosen and the IRD number held, 28 % applies to a company. |

---

## Points confirmed

Each point states the recommendation, which the sections above are written by, and the alternative. All eleven were confirmed as recommended on 2026-12-18.

1. **A related party has a form and a page of its own; the tab lists the parties in a table.** Recommended: a record may hold 30 parties, each with particulars, three tables of documents and its verifications. On one tab that is a scroll of a hundred blocks, and on one form a save of everything at once. The tab keeps what is about the Customer itself, and a party is one link away, as a document is. Alternative: every party as a block of the tab and a section of the form of the record, which is what the tab was written for ("a second party is a second block") and holds for two or three parties only.
2. **Every form sends the whole document, built from the read by one function.** Recommended: the server has one write that replaces everything (R40), so a form that sent only its part would take the other parties out. One function and one test keep the three pages from differing. Alternative: a server change that adds a write for one party; it would be a second way to change a record, with its own rules for what a party in a submission is.
3. **The kind of holder is a select on the form of the record, open until the first decision.** Recommended: it is the first thing a person says about a new Customer, and the form's fields follow it. The server's other reasons for a refusal are shown under the select. Alternative: the kind chosen when the Customer is created, which would put a due diligence field on the form of a login.
4. **The form ticks no circumstance for a trust and says what the kind asks for.** Recommended: a person states a circumstance and the platform writes none (R26, roadmap P1); the record lists `Circumstance` as missing, and the sentence says how to end that. Alternative: the form chooses the enhanced level and ticks the circumstance when the kind becomes Trust, which saves two clicks on every trust and writes the firm's statement for it.
5. **"Under due diligence" and "Named only" are the two words for a party.** Recommended: the difference decides what the record asks of a party, and a person who sees "Named only" beside a settlor knows why no date of birth is asked. Alternative: no word, and only the list of what is missing.
6. **A former party is listed by a name the evidence read gives** (S1). Recommended: without it a page shows documents of "a former party" and cannot say whose. The rule is the one the due diligence file prints by. Alternative: no server change, and the name taken from what a verification of the party kept, which a party with documents only does not have.
7. **A former party is not put back by a page.** Recommended: it is rare, and the particulars of a former party are in an earlier submission, which the form would have to find and copy. A person adds the party as a new one. Alternative: "Add a former party", which keeps the id and the evidence, with the particulars read from the latest submission that held it.
8. **The forms of a document and of a verification take the party in the address.** Recommended: the two routes exist, and an address holds ids already (DB1). With no party they write for the Customer party, so every link of today works. Alternative: routes under the party, `…/parties/:partyId/documents/new`.
9. **The tax profile form lists the rates the read gives.** Recommended: the read says which rates this Customer may choose (R38), so the page holds no list of rates and no rule of a kind of holder. Alternative: the five rates as today, with the server's refusal at the field.
10. **Nothing on the report forms for a FIF report of a company or a trust.** Recommended: the server refuses with a sentence that says why (R39), and the Reports tab does not read the record. Alternative: the report left out of the list for such a Customer, which needs the kind of holder on the Customer item.
11. **No glossary term.** Recommended: related party, position, acting on behalf, under due diligence, entity particulars and entity document are terms since KY8. "Named only" is a word of a page for a party that is not under due diligence.

### Found while writing

- **The evidence read names no party.** It returns `id`, `kind`, `role` and `former`. For a party of the current submission the page takes the name from the staff read; for a former one nothing has it (S1).
- **The page cannot tell whether the kind may still change.** R6 also asks that the Customer party has no document, removed or not, and no screening. The page knows the decided submissions and shows the server's sentence for the rest.
- **A change of kind leaves the positions of the related parties.** They are positions of the old kind, and the save is refused at `errors.Positions`. The form says so before the save.
- **A related entity that acts on behalf is under due diligence, and an entity is never a beneficial owner** (R17, R21). The form of an entity has no checkbox of a beneficial owner.
- **The Screening page lists the parties of the current submission** (due-diligence-screening R42). A hit of a former party is on the list of the firm's hits and on no page of its Customer.
- **A record of an Individual may have related parties**: a person who acts under a power of attorney, or a beneficial owner who is not the Customer (R17). The table is on every record.
- **The page of a submission links a party to its page of today**, which shows the party as it is now, or as a former party. What it was in the submission is on the page of the submission.
- **`holdsLogin` moves by two entries of one body.** The server refuses two parties that hold it (R19), so the form unticks the other.

### Found while building

- **The name of a former party is left out when it has none**, as the other fields of the evidence read that may be null are, and not sent as `null`. S1 and due-diligence-entities R43 say so; a page reads a missing name as `null` and prints "Former party".
- **"Take out of the record" landed with the page of a party**, in the cut of EN12, since its button is on that page; the cut of the form of a party wired the route of the page to a stub, so that a save of a changed party could return to it.
- **The lines of "What is still to do" have the name of the party first for every record but an individual with no related party**, the Customer party's lines too ("Example Harper Family Trust: structure is not verified."), so that the lines of an individual's record read as before (EN20). A label after the name starts with a small letter.
- **The kind of holder is text once the record has an approval, or its status is `Approved` or `Declined`.** The page cannot see a declined submission behind a change otherwise; the server's 400 `errors.HolderKind` covers the rest, as "Found while writing" says.
- **The statement of a trust is sent only for a trust**: `riskMitigated` is in the enhanced part of a trust, `null` when it is not shown, and is left out of the enhanced part of an individual and of a company, whose body is the one of today.
- **`errors.Country` of an entity is shown under "Formed under the law of".** The server names the country of the entity and the country of an address with the same key; the form of a person shows it under the country of the address, as before.
- **The page of a submission reads the kind of holder from the staff read**: an item of a submission carries none, and every decided submission has the kind of the record (due-diligence-entities R6).
- **The form of a document for a party returns to the page of the party after a 201** (EN13); with no party it opens the page of the new document, as DD15 says. Its copies are added from that page.
- **The statement of a verification of an entity with no registration number** reads "the legal name Harper Family Trust, with no registration number".
- **The evidence of one party is a component of its own**, `PartyEvidence.tsx`, which the tab draws for the Customer party and the page of a party for that party; the small parts of the forms of the record and of a party are in `formFields.tsx`. A former party has no button of a document either.
- **The verifications table shows what a verification of an entity or of an authority kept**: the legal name and the registration number, the legal form, the country and the day formed with the text of the structure under them, and the authority.
- **A test of the form of a verification** opened it for a related party with no `?party=`; under EN13 that is the Customer party, and the test names the party in the address now.
- **The guard tests of EN21 and EN22 held from the start.** The words test allows "marks no one as a beneficial owner", the sentence of the form of a party.
- **In the browser**, at 1400 and 420 px in both themes with the calls answered from fixtures and not by the backend: the sentence under "Satisfied without verification" broke inside a word, the column "What it is" shrank to a word a line at a narrow window, and the link to the Screening page of a party read as a heading. The sentence wraps between words, the two tables of related parties have a least width and scroll as the other tables do, and the link is in a sentence.

---

## Where the code and its tests are

The paths are under `src/AdviserPortal/src/`. The fixtures are `test/dueDiligence.tsx`, with the staff item of due-diligence-entities §8.1. The server part is `src/Application/DueDiligence/GetCustomerEvidence.cs` and `EvidenceDto.cs`, tested in `tests/Application.FunctionalTests/DueDiligence/EntityEvidenceTests.cs`.

| Part | Code | Tests |
| --- | --- | --- |
| The reads, the write and the words | `features/dueDiligence/dueDiligenceApi.ts`, `recordWrite.ts`, `dueDiligenceLabels.ts` | `recordWrite.test.ts` |
| The form of the record (EN1 to EN4, EN20) | `features/dueDiligence/DueDiligenceRecordForm.tsx`, `formFields.tsx` | `DueDiligenceRecordForm.test.tsx` |
| The tab (EN9 to EN11, EN16, EN18) | `features/dueDiligence/DueDiligenceTab.tsx`, `PartyEvidence.tsx`, `dueDiligenceParts.tsx` | `DueDiligenceTab.test.tsx` |
| The form of a party (EN5 to EN7) | `features/dueDiligence/PartyForm.tsx`; `features/customers/customerPageRoutes.tsx` | `PartyForm.test.tsx`, `app/complianceOfficer.test.tsx` |
| The page of a party (EN8, EN12, EN16) | `features/dueDiligence/PartyPage.tsx` | `PartyPage.test.tsx` |
| The forms of a document and of a verification (EN13 to EN15) | `features/dueDiligence/IdentityDocumentForm.tsx`, `VerificationForm.tsx` | `IdentityDocumentPages.test.tsx`, `VerificationForm.test.tsx` |
| The page of a submission (EN17) | `features/dueDiligence/SubmissionPage.tsx` | `SubmissionPage.test.tsx` |
| The tax profile form (EN19) | `features/interest/TaxDetailsSection.tsx`, `interestApi.ts` | `features/interest/InterestPortal.test.tsx` |
| The words, what stays in the browser (EN21, EN22) | — | `dueDiligenceWords.test.ts`, `DueDiligenceBrowser.test.tsx` |

---

## Still open

- Putting a former party back into a record.
- The hits of a former party on a page of its Customer.
- The kind of holder on the Customers list, and in the header of the customer page.
- "Your details" for a company and a trust in the Customer Portal (R44).
- A chart of who is behind a Customer.
- The tax of a company or a trust beyond the two rules of KY8.

---

## Changes to other docs

Made on 2026-12-18, when this file was accepted. The rows of the landing are made with the code.

| Doc | Change |
| --- | --- |
| [adviser-portal-due-diligence.md](adviser-portal-due-diligence.md) | DD4, DD10, DD11, DD13, DD15, DD20, DD21: a clause each that points here. "Still open": the pages of a company and a trust leave it. History row |
| [adviser-portal-due-diligence-enhanced.md](adviser-portal-due-diligence-enhanced.md) | The guard and ED5 go. "Words": the two circumstances. "Out" and "Still open": a company and a trust leave them |
| [adviser-portal-page-structure.md](adviser-portal-page-structure.md) | Routes: the three routes. History row |
| [adviser-portal-dashboard.md](adviser-portal-dashboard.md) | The tax profile form: the rates of the read. History row |
| [README.md](README.md) | The row of this file |
| [features/due-diligence-entities.md](../features/due-diligence-entities.md) | R43: `name` on a former party (S1). §8.1: the field. §9: the staff pages are this file. History row |
| [features/due-diligence-evidence.md](../features/due-diligence-evidence.md) | R31: a clause that points to R43 |
| [features/compliance-role.md](../features/compliance-role.md) | R23: the three routes for the role. History row |
| [api-design.md](../api-design.md) | The evidence read: the field |
| [kyc-roadmap.md](../roadmaps/kyc-roadmap.md) | §9 step 8 and §9.2: accepted. With the code: §3, a page writes the record of a company or a trust |
| [docs/README.md](../README.md), [function-plan.md](../function-plan.md) | "Current work" names this file as open |

---

## History

What changed in this file after it was written. The text of each change is in git.

| Date | Change |
| --- | --- |
| 2026-12-18 | Accepted. The eleven points confirmed as recommended; "Changes to other docs" made. Not landed |
| 2026-12-18 | "The page of a party": the identity checks of a person are a table of its evidence on the page, by [adviser-portal-due-diligence-identity-checks.md](adviser-portal-due-diligence-identity-checks.md), accepted and landed 2026-12-18. No rule changed |
| 2026-12-18 | Landed as written, in seven cuts, "Take out of the record" with the page of a party. "Found while building" and "Where the code and its tests are" added. S1 and R43: a missing name is left out. The pages were looked at in a browser at 1400 and 420 px in both themes, with the calls answered from fixtures and not by the backend |
