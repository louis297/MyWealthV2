---
title: "Enhanced due diligence"
status: accepted
language: en
owner: ""
created: 2026-12-14
last_updated: 2026-12-18
related:
  - ../roadmaps/kyc-roadmap.md
  - ../function-plan.md
  - due-diligence-records.md
  - due-diligence-evidence.md
  - due-diligence-decision.md
  - customers.md
  - tenants.md
  - interest-run.md
  - identity-auth.md
  - rich-demo-seed.md
  - demo-tenant-seed.md
  - bff-adviser-portal.md
  - bff-customer-portal.md
  - ../adviser-portal/adviser-portal-due-diligence.md
  - ../customer-portal/customer-portal-due-diligence.md
  - ../adr/0013-roles-authorization-single-user-table.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../glossary.md
  - ../known-issues/four-eyes-rule-separates-accounts.md
  - ../known-issues/request-log-prints-record-requests.md
  - due-diligence-file-and-register.md
  - compliance-role.md
  - due-diligence-reliance.md
---

# Enhanced due diligence

Item **KY5** of [kyc-roadmap.md](../roadmaps/kyc-roadmap.md), step 5 of its §9: "enhanced due diligence". It answers the four points of the item's "Also decide", and says who the senior person of the roadmap's **Q6** is while every approver is a TenantAdmin.

Since KY3 a due diligence record is approved at one level, `Standard` ([due-diligence-decision.md](due-diligence-decision.md) R18). That is the whole file of most people: a name and a date of birth that were verified, an address that was written down, why the Customer is here, and a risk rating. For some Customers the law asks for more: where their wealth or their money comes from, with evidence, and a verified address. The platform has no place for either. `Enhanced` is a reserved name of the level, `Address` is a reserved name of what a verification verifies, and the source of funds of KY1 is a sentence that nobody checks.

This slice adds four things:

- **The enhanced level.** A submission is prepared at the level `Standard` or `Enhanced`. A person of the firm says that the enhanced level applies, names the circumstance and writes why. The approval is then at that level.
- **What the enhanced level holds.** The source of the Customer's wealth beside the source of funds; **supporting documents** with copies; and a verification of the address and of each source the firm examines. A record at the enhanced level is ready only when it has them.
- **Indicators.** The facts the platform already holds that a firm looks at when it chooses the level: an address abroad, an overseas tax residency, an earlier rating in the band `High`. They inform, and each decision keeps what was shown.
- **An approval that is reserved.** An approval at the enhanced level takes a permission of its own. And a risk rating can say that it needs the enhanced level.

It changes no flow: the gate of KY3 reads "approved" and not the level. It has no page; the pages are a portal spec that follows (§9).

New: the fields `enhanced` and `relationship.sourceOfWealth` on the write of the record, and `level`, `enhanced` and `indicators` on its reads; seven document types; three names of what a verification verifies; the level `Enhanced` on an approval; `requiresEnhanced` on each risk rating of a Tenant; the permission `due-diligence.approve-enhanced`; one script; six glossary terms. No route, table, problem code, domain event, outbox event, job, port, setting of a host or AppHost resource. No change to a BFF allow-list, a report or the simulator.

**Status is `accepted` (2026-12-14), landed 2026-12-14.** It is a build contract. Where the code and its tests are: §14. The twenty-two points of §11 were confirmed as recommended on 2026-12-14. The docs listed in §13 were changed with the acceptance, and the rows marked "with the code" when it landed. What building it found is in §11, "Found while building".

Nothing in this spec claims that a firm which approves a record at the enhanced level here has conducted enhanced customer due diligence as the law asks (roadmap P9). §11 names what was read for it.

---

## 1. Summary

| | Today | After this slice |
| --- | --- | --- |
| The level of a record | `Standard` on every approval | `Standard` or `Enhanced`, said when the record is prepared and kept on the approval (R4, R5) |
| Why the enhanced level applies | No place | One or more named circumstances and a reason in words, written by a person (R6 to R8) |
| Where the wealth comes from | Not held | `sourceOfWealth`, a text beside `sourceOfFunds` (R10) |
| Which source the firm examines | — | The source of wealth, the source of funds, or both, said on the record (R9) |
| Evidence of a source or of an address | None. The document types are those of identity | Seven more types of document, with copies in the same store (R20 to R22) |
| A verification of the address or of a source | Refused: `Address` is reserved | A verification names `Address`, `SourceOfWealth` or `SourceOfFunds`, keeps what it verified, and says in a note what was found (R23 to R26) |
| When a record is ready | Nothing missing, name and date of birth verified | At the enhanced level also: each examined source stated and verified, and the address verified (R16 to R18) |
| Facts that speak for the enhanced level | Nobody is shown any | `indicators` on the staff read, kept on each decision (R13 to R15) |
| Who approves at the enhanced level | — | A TenantAdmin other than the submitter who holds `due-diligence.approve-enhanced` (R1, R27) |
| A rating that needs the enhanced level | — | Each rating of the Tenant's list says so; the starting value is the band `High` (R28, R33) |
| The Customer | Reads `Approved` or `InProgress` | Unchanged. Nothing of this slice reaches a Customer (R37) |
| A Custodial account | Opens for an approved Customer | Unchanged, whatever the level (R31) |

The rule that distinguishes this slice: the platform does not decide that a Customer needs the enhanced level. A person says so and writes why. The platform then holds the door of "ready" shut until the record has what that level asks for, and keeps what the person had in front of them (roadmap P1, P4).

### 1.1 Worked example

Morgan Tan is a Customer of the firm of [due-diligence-decision.md](due-diligence-decision.md) §1.1. Morgan lives in Sydney, sold a business in 2026 and wants to invest about NZD 1,500,000 of the proceeds. The record is complete, and Adviser A has recorded Morgan's passport and a verification of the name and the date of birth. The tax profile says `Overseas`. Taylor is a TenantAdmin. Every name and number is invented.

1. A reads the record: `GET /users/customers/{customerId}/due-diligence` → `"level": "Standard"`, `"indicators": ["AddressOverseas", "TaxResidencyOverseas"]`, `"ready": true`. Nothing is refused: the indicators are facts.

2. The firm's programme treats a non-resident who pays in the proceeds of a sale as a higher risk. A writes the record again with the `PUT` of KY1. The relationship gains `sourceOfWealth`, and the body gains:

   ```json
   "enhanced": {
     "circumstances": ["AssessedRisk"],
     "reason": "Non-resident, and a first deposit of about NZD 1.5 million from the sale of a business. Our programme asks for enhanced due diligence above NZD 500,000 from abroad.",
     "examines": ["SourceOfWealth", "SourceOfFunds"]
   }
   ```

   → 204. The record now reads `"level": "Enhanced"`, `"ready": false`, and on the Customer party `"unverified": ["Address", "SourceOfWealth", "SourceOfFunds"]`.

3. A records three documents with the route of KY2 and uploads a copy of each: a `SaleAgreement` ("Agreement for the sale of the shares of Tan Freight Pty Ltd, 3 March 2026", with a certification by a solicitor), a `BankDocument` ("Statement of April 2026 showing the proceeds of the sale") and a `UtilityDocument` ("Electricity bill of November 2026").

4. A records two verifications with the route of KY2:

   ```json
   { "verifies": ["Address"], "method": "Other", "documents": ["<the bill>"], "verifiedOn": "2026-12-16",
     "note": "Bill received by email from the Customer. The address agrees with the bank statement.", "rowVersion": "…" }
   ```

   ```json
   { "verifies": ["SourceOfWealth", "SourceOfFunds"], "method": "CertifiedCopy",
     "documents": ["<the agreement>", "<the statement>"], "verifiedOn": "2026-12-16",
     "note": "The agreement shows a sale to an unrelated buyer for AUD 2.1 million. The statement shows the proceeds arriving on 2 April 2026 in an account in the Customer's name. Both agree with what the Customer told us.",
     "rowVersion": "…" }
   ```

   Each keeps what it verified: the address as the record holds it, and the two texts. `unverified` is empty and `ready` is `true`.

5. A submits: `POST …/due-diligence/submit` → 204.

| Who | Call | Answer |
| --- | --- | --- |
| Taylor | `POST …/due-diligence/approve` with `"level": "Standard"` | 400 `errors.Level`: the record was prepared at the level `Enhanced` |
| Taylor | The same with `"level": "Enhanced"`, `"riskRating": "High"` and a reason | 204. Submission 1 is approved at `Enhanced`, and keeps the two indicators that were shown |
| A TenantAdmin of a later item who holds `due-diligence.approve` and not `due-diligence.approve-enhanced` | The same | 403. No such person exists today: the TenantAdmin holds both (R3) |
| Adviser A | `GET …/due-diligence` | `"status": "Approved"`, the decision with `"level": "Enhanced"` and `"indicators": ["AddressOverseas", "TaxResidencyOverseas"]`. No rating |
| Adviser A | `POST /accounts`, Custodial | 201, as for any approved Customer |
| Morgan | `GET /users/me/due-diligence` | `"status": "Approved"`, the particulars, and the passport as the one document. No level, no source, no sale agreement |

Jordan Lee, the Customer of the earlier specs, is prepared at the level `Standard`. If Taylor approves Jordan with `"riskRating": "High"`, the answer is 400 `errors.Level`: the firm's list says that the rating `High` needs the enhanced level. Taylor returns the record with a note, A prepares it at the enhanced level, and it comes back.

On 2027-05-01 Morgan moves to another street. A starts a new submission, which is a copy of the approved one, enhanced part included, and saves the new address. The verification of the address no longer covers it: `"unverified": ["Address"]`. The two sources did not change and stay covered. A records a new verification of the address and submits; Taylor approves at `Enhanced` again.

What the example shows:

- **A person chose the level.** The platform showed two facts and refused nothing.
- **The level asks for things.** Once A said "enhanced", the record was not ready until the address and both sources were verified.
- **A verification of a source is a statement with a note.** The platform keeps what was verified and what the person concluded. It does not judge whether a sale agreement is enough.
- **The two fields of an approval agree.** A rating that the firm's list marks is not given at the standard level.

---

## 2. Scope

**In**

- Domain: the enhanced part of a submission; `DueDiligenceLevel.Enhanced`; the circumstances, the examined sources and the indicators; seven document types; three more names of what a verification verifies, with what it keeps and covers; `RequiresEnhanced` on a risk rating.
- Application: the commands and queries of KY1 to KY3 that this slice changes (§7); no new one.
- Database: one script that alters five tables.
- HTTP: no new route. The bodies and the items of §8.
- Security: the permission `due-diligence.approve-enhanced`.
- Seeds: the rich seed (§9.1).
- Tests: §10.

**Out**

- A page. The Adviser Portal gets the enhanced part, the new documents and verifications, the indicators and the level on the decision card from a portal spec of its own (§9). Until it lands, the pages of KY4 go on working for a record at the standard level.
- Deciding that the enhanced level applies, or that a circumstance is present. A person does (R11; roadmap P1).
- A list of countries with insufficient systems, of the Financial Action Task Force or of the firm. `HighRiskCountry` is a circumstance a person states (R7); the platform shows only that an address is abroad.
- Screening, a hit, and a hit that leads to the enhanced level: KY6. This slice lets a person state the circumstance `PoliticallyExposedPerson` from the firm's own search (R7). KY6 has its spec ([due-diligence-screening.md](due-diligence-screening.md); accepted 2026-12-14, landed 2026-12-15).
- A trust, a company, their people, and the two exceptions the law has for a trust (the Act, sections 23(2) and 24(4)): KY8. The circumstances `Trust` and `NomineeArrangement` are reserved names. KY8 has its spec: `PersonalAssetVehicle` in place of `Trust`, `NomineeArrangement`, the beneficiaries of a trust and `riskMitigated` ([due-diligence-entities.md](due-diligence-entities.md) R14, R25 to R27; accepted 2026-12-15, landed 2026-12-15).
- Simplified due diligence. `Simplified` stays a reserved name of the level (point 15).
- A record of the additional measures of regulation 12AB (further information on a transaction, examining its purpose, enhanced monitoring, senior management approval of a transaction) as fields. The reason of the level, the reason of the rating and the note of the approval say what the firm decided. KY7 and KY10 give "enhanced monitoring" something to do.
- Anything that follows from the level after the approval: a review date, a stricter rule, a line on a list (KY7, KY10, KY11). The review date has its spec ([due-diligence-review.md](due-diligence-review.md) R10; accepted 2026-12-15, landed 2026-12-15).
- A mark of a senior manager on a person, and a compliance role: KY15 (R3). The role has its spec, [compliance-role.md](compliance-role.md) (accepted 2026-12-17, landed 2026-12-17); it adds no mark of a senior manager (its point 14).
- Structured facts of a source: an amount of wealth, a category of income, an employer. The source is a text and its evidence is documents with a note (point 7).
- A fifth method of verification. Documents that the firm received without a certification are recorded with the method `Other` and a note, as today (point 10).
- A waiver: a record at the enhanced level that is ready while its address or an examined source is not verified (R18).
- A level, a circumstance or a source on any read a Customer can call (R37).
- The level on the Customer item and list, and a filter by it (point 19). The register is KY11. Its spec: [due-diligence-file-and-register.md](due-diligence-file-and-register.md) (accepted 2026-12-16, landed 2026-12-17).
- A suspicion record. No circumstance names a suspicious activity report, and no text of this slice is the place for one (R8; KY10).
- A rename of the domain type `IdentityDocument`, which from this slice also holds a sale agreement (§11, "Found while writing").
- A change of the limits of KY2: 20 documents for a party, 10 copies for a document, 5 documents for a verification.

---

## 3. Stories

1. As an Adviser I see on the record which facts the platform holds that speak for the enhanced level, before I submit.
2. As an Adviser I say that my Customer is prepared at the enhanced level, which circumstance applies and why.
3. As an Adviser I write where my Customer's wealth comes from, and say whether the firm examines the wealth, the funds or both.
4. As an Adviser I record a sale agreement, a bank statement or a payslip, upload a copy, and say what I verified from it and what I found.
5. As an Adviser I record that I verified my Customer's address, and from what.
6. As an Adviser I am told what a record at the enhanced level still lacks, and I cannot submit it before it has it.
7. As a TenantAdmin I approve a record at the level it was prepared at, and I send back one that I judge to need the other level.
8. As a TenantAdmin I cannot give a rating that my firm's list marks as needing the enhanced level to a record that was prepared at the standard level.
9. As the firm I read, years later, which facts the platform showed the person who decided, and what each verification of a source rested on.
10. As a SystemAdmin I say for each risk rating of a firm whether it needs the enhanced level.
11. As a Customer I read what I read before. Nothing tells me that the firm looked at me more closely.
12. As the author of the next items I find a level on each approval, a circumstance a hit can set (KY6), and the place where a trust's exceptions go (KY8).

---

## 4. Rules

### 4.1 Access

| ID | Rule |
| --- | --- |
| R1 | **Access.** One new permission, `due-diligence.approve-enhanced`, held by the TenantAdmin only. No new route; every route keeps the policy it has. `POST …/due-diligence/approve` with `level` `Enhanced` needs `due-diligence.approve` and `due-diligence.approve-enhanced`: a caller who holds the first and not the second → 403, decided from the caller and the body before a Customer is loaded. Everything else is as in the three specs before: 401 and never 302 without a Bearer, 403 for a SystemAdmin and a Customer, 403 for a disabled current Tenant, and 404, not 403, for a Customer of another Tenant, a Customer who is not assigned to the calling Adviser, and an id of the path that does not belong to the Customer. The permission is one of the eight compliance permissions: a ComplianceOfficer holds it with `due-diligence.approve`, and a TenantAdmin holds both unless the Tenant reserves compliance ([compliance-role.md](compliance-role.md) R8, R15; accepted 2026-12-17, landed 2026-12-17). |
| R2 | **Who does what.** The Adviser of the Customer or a TenantAdmin writes the enhanced part, records the documents and the verifications, and submits. A TenantAdmin other than the submitter who holds `due-diligence.approve-enhanced` approves at the enhanced level. A decline and a return take what they take today (due-diligence-decision R10, R16). A Customer writes nothing and reads nothing of this spec (R37). A ComplianceOfficer writes the enhanced part and submits too, and approves at the enhanced level what another person submitted ([compliance-role.md](compliance-role.md) R10, R19; accepted 2026-12-17, landed 2026-12-17). |
| R3 | **The senior person.** The roadmap asks that the approval at the enhanced level is one the firm reserves for a senior person. The platform holds no mark of a senior manager on a person and no fifth role. What it has is the permission of R1: while the TenantAdmin is the only role that decides, every TenantAdmin holds it, and a firm gives the role TenantAdmin to the people it lets approve at this level. The platform cannot tell a senior manager of the firm from another TenantAdmin, and an approval here does not say that one approved. A compliance role or a narrower grant is KY15, and the permission is what it will move. The compliance role is specified: every holder of the compliance permissions approves at both levels, the platform still tells no senior manager from another holder, and it adds no mark for one; in a Tenant that reserves compliance a director who is a TenantAdmin approves nothing ([compliance-role.md](compliance-role.md) R21; accepted 2026-12-17, landed 2026-12-17). |

### 4.2 The level and the enhanced part

| ID | Rule |
| --- | --- |
| R4 | **Level of a submission.** A submission is prepared at the level `Standard` or `Enhanced`. It is `Enhanced` when it has an **enhanced part** (R6) and `Standard` when it has none. The reads return it as `level`. Every submission that exists when this slice lands is `Standard`. |
| R5 | **Level of an approval.** Changes due-diligence-decision R18. `level` on approve is `Standard` or `Enhanced`, and it must be the level the submission was prepared at; else 400 `errors.Level`, `Level must be <Standard / Enhanced>, the level the record was prepared at.` `Simplified` stays a reserved name: a write that sends it → 400 `errors.Level`, `Level must be Standard or Enhanced.` A person who decides and judges that the other level applies does not approve: they return the submission with a note (due-diligence-decision R10), and it is prepared again. |
| R6 | **The enhanced part.** `enhanced` on the write of the record (due-diligence-records R22) is `null` or `{ "circumstances", "reason", "examines" }`, all three required when it is not `null`. A field that is left out is read as `null`, as every field of that write: a body without `enhanced` prepares the submission at the standard level. The enhanced part belongs to the submission, with the relationship, and is copied into a new submission (due-diligence-decision R11) and cleared by a discard (R12 there). For a trust it also takes `riskMitigated`: why the firm is satisfied without verifying the address and the source ([due-diligence-entities.md](due-diligence-entities.md) R27; accepted 2026-12-15, landed 2026-12-15). |
| R7 | **Circumstances.** `circumstances` is a list of one to four names, without a repeat: which circumstance of the law the person says is present. `HighRiskCountry`: a non-resident Customer from a country that has insufficient anti-money laundering systems or measures in place (the Act, section 22(1)(a)(ii); regulation 15). `PoliticallyExposedPerson`: the firm has determined that the Customer is a politically exposed person (section 22(2)). `UnusualTransactions`: the Customer seeks a complex or unusually large transaction, or an unusual pattern of transactions with no apparent economic or lawful purpose (section 22(1)(c)). `AssessedRisk`: the firm considers that the level of risk is such that enhanced due diligence should apply (section 22(1)(d)). `Trust` and `NomineeArrangement` are reserved names (KY8): a write that sends one → 400 `errors.Circumstances`, `Circumstances must name one or more of HighRiskCountry, PoliticallyExposedPerson, UnusualTransactions and AssessedRisk, without a repeat.` Any other value, no value or a repeat → the same. From screening on, a record with a party that has a screening hit marked as a match as a politically exposed person is approved only when its enhanced part names `PoliticallyExposedPerson` ([due-diligence-screening.md](due-diligence-screening.md) R35; accepted 2026-12-14, landed 2026-12-15). The two reserved names are open, and the list has one to six names. `PersonalAssetVehicle`, which replaces the reserved name `Trust`: the Customer is a trust or another vehicle for holding personal assets (section 22(1)(a)(i)); taken for a `Trust` and a `Company`. `NomineeArrangement`: the Customer is a company with a nominee shareholder, with shares in bearer form or with a nominee director (section 22(1)(a)(iii); regulation 12); taken for a `Company`. A circumstance that the kind of holder cannot have → 400 `errors.Circumstances`, and no name is reserved. For a Customer that is an entity, `PoliticallyExposedPerson` says that the firm has determined that a beneficial owner is one ([due-diligence-entities.md](due-diligence-entities.md) R25; accepted 2026-12-15, landed 2026-12-15). |
| R8 | **Reason.** `reason`: why the enhanced level applies to this Customer, in words. Trimmed, 1 to 1,000 characters, else 400 `errors.Reason`. It is read by everyone who reads the record, the Adviser of the Customer among them, and never by the Customer. It is not the place for a suspicion or for a report to the Police: a firm discloses those to few people (the Act, section 46), and the platform's place for them is KY10. |
| R9 | **What the firm examines.** `examines` is a list of one or two of `SourceOfWealth` and `SourceOfFunds`, without a repeat; else 400 `errors.Examines`, `Examines must name SourceOfWealth, SourceOfFunds or both.` It says which of the two the firm obtains and verifies for this Customer. The Act asks for information on "the source of the funds or the wealth" (section 23(1)(a)), and a firm's programme says when it takes one, the other or both (regulation 15H). The platform does not choose for the firm and holds no rule for it. |
| R10 | **Source of wealth.** `relationship.sourceOfWealth`: where the whole of the Customer's wealth comes from, and how it was acquired, in words. Trimmed, 1 to 1,000 characters, else 400 `errors.SourceOfWealth`. It may be written at either level and is `null` until someone does. `sourceOfFunds` (due-diligence-records R15) is unchanged: where the money the Customer will pay in comes from. Both are statements. From this slice a verification can say that a person verified one (R23). |
| R11 | **What the platform does not judge.** It does not decide that the enhanced level applies, and it does not check a circumstance against anything: `HighRiskCountry` is accepted for an address in New Zealand, and no address makes it required. It holds no list of countries. It does not judge that a source is plausible, that a document is enough for it, or that the wealth matches the deposits the record expects. The checks of this spec are of shape, and of whether a record at a level holds what that level asks for (R16 to R18). |
| R12 | **Back to the standard level.** A write with `enhanced` `null` removes the enhanced part, and the submission is prepared at the standard level again. `sourceOfWealth` and every document and verification stay. A later submission may be at another level than the approved one, in either direction: a person decides it, and a second person approves it. |

### 4.3 Indicators

| ID | Rule |
| --- | --- |
| R13 | **Indicator.** A fact the platform holds about a Customer that a firm looks at when it chooses the level. The staff read returns `indicators`, a list of names in this order. `AddressOverseas`: the address of the Customer party in the current submission has a country other than `NZ`. `TaxResidencyOverseas`: the Customer's tax profile says `Overseas` (interest-run R2); a Customer with no tax profile has no such indicator. `HighRiskRating`: the approved submission of the record carries a risk rating of the band `High`. The list is worked out at the read and is not stored. A Customer with no record has an empty list, or `TaxResidencyOverseas` alone. Later items add names: the kind of holder (KY8), a hit (KY6). Screening adds two names, after these three: `PoliticallyExposedPersonMatch` and `SanctionsMatch`, each when a party of the current submission has a hit of that kind marked as a match ([due-diligence-screening.md](due-diligence-screening.md) R38; accepted 2026-12-14, landed 2026-12-15). KY8 added no indicator for the kind of holder: what a trust and a company with a nominee require is asked for by `missing`. For an entity, `AddressOverseas` reads its registered office ([due-diligence-entities.md](due-diligence-entities.md) R26, R36; accepted 2026-12-15, landed 2026-12-15). |
| R14 | **An indicator informs.** No write is refused because of an indicator, none asks for a field, and a record with indicators is submitted and approved at the standard level as any other. An indicator is not a circumstance: an address abroad is a fact, and whether the country is one of section 22(1)(a)(ii) is the firm's judgment. What requires the enhanced level is one thing, the rating of R28. A second thing requires it since: a match as a politically exposed person ([due-diligence-screening.md](due-diligence-screening.md) R35; accepted 2026-12-14, landed 2026-12-15). A third and a fourth thing require it: a `Trust`, and a `Company` with a nominee. The record of each lacks `Circumstance` until its enhanced part names `PersonalAssetVehicle` or `NomineeArrangement`, so it is not submitted at the standard level ([due-diligence-entities.md](due-diligence-entities.md) R26; accepted 2026-12-15, landed 2026-12-15). |
| R15 | **Who reads which.** `AddressOverseas` and `TaxResidencyOverseas` are read by everyone who reads the record. `HighRiskRating` is returned only to a caller who holds `due-diligence.approve`, because an Adviser does not read a rating (due-diligence-decision R40). The two indicators of screening are returned only to a caller who holds `due-diligence.screen` ([due-diligence-screening.md](due-diligence-screening.md) R38; accepted 2026-12-14, landed 2026-12-15). |

### 4.4 What the enhanced level asks for

| ID | Rule |
| --- | --- |
| R16 | **Missing.** Changes due-diligence-records R18 for a submission at the enhanced level. `missing` lists, after the four names of that rule: `SourceOfWealth` when `examines` names it and `sourceOfWealth` is `null`; then `SourceOfFunds` in the same way. A submission at the standard level never lists either. |
| R17 | **Unverified.** Changes due-diligence-evidence R28. `unverified` on a party lists, in the order `Name`, `DateOfBirth`, `Address`, `SourceOfWealth`, `SourceOfFunds`, what the level of the current submission **asks for** and no verification covers (R25). Every level asks for `Name` and `DateOfBirth`. The enhanced level also asks for `Address` on each party of the kind `Person`, and, on the party of the role `Customer`, for each source that `examines` names. At the standard level a verification of an address or of a source may exist (R26); `unverified` does not name what the level does not ask for. With entities and related parties, what the level asks of each party is the table of [due-diligence-entities.md](due-diligence-entities.md) R30: an entity is asked for `Name` and `Structure`, a party that acts on behalf for `Authority`, and at the enhanced level each party under due diligence for `Address`; a related party that is not under due diligence is asked for nothing (accepted 2026-12-15, landed 2026-12-15). |
| R18 | **Ready.** The words of due-diligence-decision R7 stand: a record is ready when nothing is missing and nothing is unverified. So a record at the enhanced level is submitted only when each examined source is stated and covered and the address is covered. No setting and no field waives one. The law asks for "reasonable steps" to verify them "according to the level of risk involved" (section 24(1)(b)): how far a step goes is the firm's, and a verification with the method `Other` and a note is a step. That a step was taken is what the platform asks. The exception the law has for a trust (section 24(4)) is KY8. KY8 writes that exception: `riskMitigated` on the enhanced part of a trust whose only circumstance is `PersonalAssetVehicle`. While it is set, the level asks for no verification of an address or of a source ([due-diligence-entities.md](due-diligence-entities.md) R27; accepted 2026-12-15, landed 2026-12-15). |
| R19 | **What a submission rests on.** Changes due-diligence-decision R9. On submit a submission keeps, for each party, the verifications in force that cover something its level asks for at that moment. At the enhanced level those include the verifications of the address and of the examined sources. |

### 4.5 Supporting documents

| ID | Rule |
| --- | --- |
| R20 | **Seven more types.** Changes due-diligence-evidence R8. A document of a party may also be of one of these types: `InvestmentStatement` (a statement of an investment, a superannuation or a KiwiSaver account); `IncomeDocument` (a payslip, a confirmation of a salary, a statement of earnings of a tax authority); `FinancialAccounts` (the financial statements of a business); `SaleAgreement` (an agreement for the sale of a property, a business or shares, or its settlement statement); `EstateDocument` (a grant of probate, letters of administration, a will); `ProfessionalLetter` (a letter of a lawyer, an accountant or another agent of the person); `UtilityDocument` (a bill or a letter of a utility, a council or a landlord). A document of one of the seven is a **supporting document**; the eleven types of KY2 are the identity documents. A document item carries `group`, `Identity` or `Supporting`. The list names what a document is, and does not say which document is enough for what (due-diligence-evidence R6). |
| R21 | **Fields of a supporting document.** Changes due-diligence-evidence R9. `description` is required: what the document is, who issued it and what period it covers. `number` is refused, as for a `BankDocument`: 400 `errors.Number`, `A supporting document takes no number.` The number of an account, of a tax file or of a contract is not stored as a field. `issuingCountry` may be `null`. `issueDate`, `expiryDate` and `certification` are optional. Every other rule of a document holds as it is: it is written once, it has copies in the document store, a party holds at most 20 documents of both groups together, it is removed only while no verification rests on it, and each download of a copy is recorded (due-diligence-evidence R7, R13 to R20, R34). |
| R22 | **Any document under any verification.** A verification rests on documents of its party, of either group: an address may be verified from a `BankDocument` or a `GovernmentDocument`, a source from a passport stamp if the firm thinks so. The platform does not check that a document fits what is verified (R11). |

### 4.6 A verification of an address or of a source

| ID | Rule |
| --- | --- |
| R23 | **What a verification verifies.** Changes due-diligence-evidence R23. `verifies` is a list of one to five of `Name`, `DateOfBirth`, `Address`, `SourceOfWealth` and `SourceOfFunds`, without a repeat; else 400 `errors.Verifies`. For `Address` the platform copies the lines and the country of the party's address in the current submission. For `SourceOfWealth` and `SourceOfFunds` it copies the text of the relationship of the current submission; these two are taken only on the party of the role `Customer`, else 400 `errors.Verifies`, `SourceOfWealth and SourceOfFunds are verified on the customer party.` Something that is not filled in (an address that is `null`, a source that is `null`) → 400 `errors.Verifies`, `Verifies names something the record does not hold.` The body carries no address and no text, as it carries no name: a verification is of what the record held when the person read it, and `rowVersion` proves that they read it (due-diligence-evidence R23). |
| R24 | **Method and note.** The four methods and their rules are unchanged (due-diligence-evidence R24). One rule is added: `note` is required when `verifies` names `SourceOfWealth` or `SourceOfFunds`; else 400 `errors.Note`, `Note is required when a source of wealth or of funds is verified.` The note says what the documents showed and what the person concluded. Documents the firm received without the person present and without a certification are the method `Other`, whose note is required already. A fifth method, `Reliance`, takes the same rule: an address or a source may be verified by reliance on another firm, with the note for a source ([due-diligence-reliance.md](due-diligence-reliance.md) R13, R14; accepted and landed 2026-12-17). |
| R25 | **Covers.** Extends due-diligence-evidence R28. A verification covers `Address` when it is in force, verified `Address`, and the lines and the country it kept equal the party's now, line for line and character for character. It covers `SourceOfWealth` when it is in force, verified it, and the text it kept equals the text of the current submission, character for character; `SourceOfFunds` in the same way. `matchesParticulars` is `true` when everything the verification verified equals what the record holds now. A change of a source text, also of one letter, ends the cover: the statement that was verified is no longer the statement on the record. |
| R26 | **At either level.** A verification of an address or of a source may be recorded for a record at the standard level; a firm may verify more than the level asks for. While the record is submitted, none is recorded or withdrawn (due-diligence-decision R8). A verification is withdrawn and never changed, as before. |

### 4.7 The approval

| ID | Rule |
| --- | --- |
| R27 | **Approve at the enhanced level.** `POST …/due-diligence/approve` with `"level": "Enhanced"`, for a submission prepared at that level (R5), by a caller of R1. The four-eyes rule, the risk rating with its reason, the note and the row version are as in due-diligence-decision R13 to R19. The level may be higher than a rating asks for: a rating of any band is accepted at the enhanced level. |
| R28 | **A rating that needs the enhanced level.** Each risk rating of a Tenant says whether it needs the enhanced level (R33). An approval with such a rating and `"level": "Standard"` → 400 `errors.Level`, `This risk rating needs the level Enhanced. Return the record so that it is prepared at that level.` The message names no rating. This is the one thing that requires the level: the person who approves cannot say in one decision that a Customer has a rating the firm's own list reserves for enhanced due diligence, and that standard due diligence was applied. It was the one thing; a match as a politically exposed person is the second, and it also asks for the circumstance ([due-diligence-screening.md](due-diligence-screening.md) R35; accepted 2026-12-14, landed 2026-12-15). A trust and a company with a nominee are the third and the fourth; they are asked for by `missing` while the record is prepared, and not at the approval ([due-diligence-entities.md](due-diligence-entities.md) R26; accepted 2026-12-15, landed 2026-12-15). |
| R29 | **What a decision keeps.** Extends due-diligence-decision R20. A decided submission keeps its enhanced part and `sourceOfWealth` with the rest of its content, and the level. It also keeps the indicators the platform held at the moment of the decision, an approval and a decline alike, `HighRiskRating` among them whoever decided; a read returns them under R15. A decision from before this slice has no kept indicators and reads `"indicators": null`. None of it is changed by a later write. A decision also keeps `screened` and the two indicators of screening ([due-diligence-screening.md](due-diligence-screening.md) R39; accepted 2026-12-14, landed 2026-12-15). |
| R30 | **What an approval at the enhanced level is not.** It is the statement of one person of the firm that they approved a record at that level on a day. It does not say that the firm conducted enhanced customer due diligence as the law asks, that a source is true, or that senior management approved in the meaning of the Act (R3; roadmap P9). |
| R31 | **Nothing follows from the level.** No flow reads it. The gate of KY3 opens for an approved record at either level and for no other (due-diligence-decision R26 to R28). Nothing is monitored more closely, reviewed sooner or listed because of the level; KY7, KY10 and KY11 read it. A review date reads it since: a record approved at the enhanced level is due for review again after `enhancedReviewMonths` of the Tenant, or sooner by its rating, and being due stops nothing ([due-diligence-review.md](due-diligence-review.md) R8, R10, R30; accepted 2026-12-15, landed 2026-12-15). The register prints the level of each approved record and counts the approved records by level and band; it reads the circumstances `PoliticallyExposedPerson` and `PersonalAssetVehicle` for two marks ([due-diligence-file-and-register.md](due-diligence-file-and-register.md) R37, R38, R41; accepted 2026-12-16, landed 2026-12-17). |
| R32 | **Records from before.** Nothing is back-filled. Every approval that exists is at the level `Standard` and stays as it is, also one that carries a rating the Tenant's list now marks (R25 of due-diligence-decision: a change of the list changes no decision). A firm that judges an approved Customer to need the enhanced level starts a new submission, prepares it at that level and has it approved; until then the approved submission stands and no flow stops. What stops a Customer is a restriction (due-diligence-decision R30). |

### 4.8 The risk ratings of a Tenant

| ID | Rule |
| --- | --- |
| R33 | **`requiresEnhanced`.** Changes due-diligence-decision R23 and R24. Each entry of `riskRatings` is `{ "name", "band", "requiresEnhanced" }`. `requiresEnhanced` is `true` or `false`; on a write it may be left out, and is then `true` for the band `High` and `false` for the others. The starting list is `Low` / `Low` / `false`, `Medium` / `Medium` / `false`, `High` / `High` / `true`. The script gives every rating that exists the value its band gives. It is a starting value and not a rule of law: which rating asks for what is the firm's programme (roadmap P10). A wrong value → 400 `errors.RiskRatings`. Only approve reads it, and an approval keeps the level, not the flag. Each entry also has `reviewMonths`, which follows the band when it is left out, as this flag does ([due-diligence-review.md](due-diligence-review.md) R31; accepted 2026-12-15, landed 2026-12-15). |

### 4.9 The reads

| ID | Rule |
| --- | --- |
| R34 | **The staff read.** `GET /users/customers/{customerId}/due-diligence` gains `level` (R4), `enhanced` (`null` or the object of R6), `indicators` (R13, R15) and `relationship.sourceOfWealth`. `missing` and `unverified` take the names of R16 and R17. Each decision object gains `indicators` (R29). For a Customer with no record: `"level": "Standard"`, `"enhanced": null`, and the indicators of R13. |
| R35 | **The submissions.** Each line of `GET …/due-diligence/submissions` gains `level`. `GET …/due-diligence/submissions/{number}` returns `enhanced` and `relationship.sourceOfWealth` with the content; a discarded submission has neither. |
| R36 | **The evidence read.** Each document gains `group` (R20). `verifies` and `unverified` take the names of R23 and R17. `verified` on a verification gains `address` (`lines`, `country`, `countryName`), `sourceOfWealth` and `sourceOfFunds`: what it kept, `null` for what it did not verify. |
| R37 | **The Customer's own read does not change.** `GET /users/me/due-diligence` returns what it returns today. `missing` lists only the four names of due-diligence-records R18, and `unverified` only `Name` and `DateOfBirth`, also for a record at the enhanced level. `documents` lists only the documents of the group `Identity`. It carries no level, no enhanced part, no source, no indicator and no supporting document. `status` is `Approved` or `InProgress` as before. That a firm applied the enhanced level is what the firm thinks of a Customer (roadmap P8). |
| R38 | **The Customer item and list do not change.** `dueDiligence` on a Customer item stays `{ status, change, since }`. They still carry no level: the Due Diligence Register prints it ([due-diligence-file-and-register.md](due-diligence-file-and-register.md) R37; accepted 2026-12-16, landed 2026-12-17). |
| R39 | **The tenant item** carries `requiresEnhanced` on each rating (R33). |

### 4.10 What never leaves, and what stays

| ID | Rule |
| --- | --- |
| R40 | **Nowhere else, and not in a log.** The reason of the enhanced part, a source text, what a verification kept of an address or of a source, and its note are returned by the routes of §8 and by nothing else, and no log line, validation message or problem detail carries one (due-diligence-records R27, R28; due-diligence-evidence R37, R38; due-diligence-decision R45, R46). No domain event and no outbox event is raised. A test proves it for the new fields. Two documents print them since: the due diligence file of a Customer, for a holder of `due-diligence.file`, and the Due Diligence Register, which prints the level and reads two circumstances for its marks and nothing else of the enhanced part ([due-diligence-file-and-register.md](due-diligence-file-and-register.md) R38, R53; accepted 2026-12-16, landed 2026-12-17). A third document since, the reliance file, prints the level of the approval and each source that the firm examined at the enhanced level, and nothing else of the enhanced part: no circumstance and no reason ([due-diligence-reliance.md](due-diligence-reliance.md) R25, R26; accepted and landed 2026-12-17). |
| R41 | **What stays.** Nothing of this slice is deleted by a date. The records a firm used to verify an identity, and under the Act a source of wealth or funds is identity information (the heading of section 23), are kept for at least 5 years after the business relationship ends (section 50(3)); the end of that time is KY16. Since then the day through which the records of a Customer who has left are kept is shown, as the keep-until day; nothing is removed on it, and the removal is still KY16 ([due-diligence-file-and-register.md](due-diligence-file-and-register.md) R9, R56; accepted 2026-12-16, landed 2026-12-17). |

Policies added: `due-diligence.approve-enhanced`.

---

## 5. Domain

| Type | Kind | Notes |
| --- | --- | --- |
| `DueDiligenceSubmission` | entity (changed) | Gains `SourceOfWealth`, `Enhanced` (`EnhancedDueDiligence?`) and, on a decision, the indicators that were shown. `Level` of an approval may be `Enhanced` |
| `EnhancedDueDiligence` | value object (new) | `Circumstances`, `Reason`, `Examines`. Holds R6 to R9 |
| `EnhancedCircumstance` | enum (new) | `HighRiskCountry`, `PoliticallyExposedPerson`, `UnusualTransactions`, `AssessedRisk`. Reserved names, accepted by no write: `Trust`, `NomineeArrangement` |
| `ExaminedSource` | enum (new) | `SourceOfWealth`, `SourceOfFunds` |
| `DueDiligenceIndicator` | enum (new) | `AddressOverseas`, `TaxResidencyOverseas`, `HighRiskRating` |
| `DueDiligenceLevel` | enum (changed) | Add `Enhanced = 1`. `Simplified` stays a reserved name |
| `DueDiligenceItem` | enum (changed) | Add `SourceOfWealth` and `SourceOfFunds`, after `Purpose` |
| `DueDiligenceRecord` | aggregate (changed) | `Prepare` takes the enhanced part and the source of wealth. `Missing()` is R16. `LevelOfCurrentSubmission`. `AsksFor(party)` is R17: what the level asks to be verified. `IsReady(unverified)` is unchanged. `Approve(…)` takes the level, refuses one that is not the level of the submission (R5), and takes the indicators it is given (R29); `Decline(…)` takes them too. `StartSubmission` copies the enhanced part; `Discard` clears it |
| `IdentityDocument` | aggregate (changed) | Takes the seven types of R20. `Group` is worked out from the type. `Record(…)` holds R21 |
| `IdentityDocumentType` | enum (changed) | Add the seven names of R20, values 11 to 17 |
| `IdentityVerification` | aggregate (changed) | May verify `Address`, `SourceOfWealth` and `SourceOfFunds`, keeps an `Address?` and the two texts, and holds R23 to R25. `Covers(what, particulars, relationship)` |
| `VerifiedParticular` | enum (changed) | Add `Address = 2`, `SourceOfWealth = 3`, `SourceOfFunds = 4` |
| `RiskRating` | value object (changed) | Gains `RequiresEnhanced`. `Tenant.Create` and `SetRiskRatings` hold R33 |
| `CustomerTaxProfile` | — | Unchanged. The indicator of R13 reads it |

Invariants:

- A submission has an enhanced part with at least one circumstance, a reason and at least one examined source, or it has none.
- An approved submission has the level `Enhanced` exactly when it has an enhanced part.
- A verification keeps an address exactly when it verifies `Address`, and each source text exactly when it verifies that source. One that verifies a source has a note.
- A supporting document has a description and no number, unless it is removed.
- Which indicators a decision keeps depends on what the handler gives the aggregate, and on nothing else: no clock, no store.

Domain events:

- None.

Update [domain-model.md](../domain-model.md) in the same change.

---

## 6. Database

| Table | Change | Index / FK |
| --- | --- | --- |
| `DueDiligenceSubmissions` | alter. Add `SourceOfWealth nvarchar(1000) NULL`; `EnhancedReason nvarchar(1000) NULL`; `CircumstanceHighRiskCountry`, `CircumstancePoliticallyExposedPerson`, `CircumstanceUnusualTransactions`, `CircumstanceAssessedRisk`, `ExaminesSourceOfWealth`, `ExaminesSourceOfFunds`, each `bit NOT NULL` with the default 0; `ShownAddressOverseas bit NULL`, `ShownTaxResidencyOverseas bit NULL`, `ShownHighRiskRating bit NULL` | Replace `CK_DueDiligenceSubmissions_Level` by CHECK `Level` 0 or 1. CHECK the enhanced part: `EnhancedReason` set with at least one circumstance bit and at least one examines bit, or `EnhancedReason` null with all six bits 0. CHECK `Level = 1` only with `EnhancedReason` set, and `Level = 0` only with it null. CHECK the three `Shown` columns all set or all null, and null unless `Status` is 2 or 3 |
| `DueDiligenceVerifications` | alter. Add `VerifiesAddress`, `VerifiesSourceOfWealth`, `VerifiesSourceOfFunds`, each `bit NOT NULL` with the default 0; `AddressLine1` to `AddressLine4 nvarchar(100) NULL`, `AddressCountry char(2) NULL`; `SourceOfWealth nvarchar(1000) NULL`, `SourceOfFunds nvarchar(1000) NULL` | Replace `CK_DueDiligenceVerifications_Verifies` by CHECK at least one of the five bits. CHECK `AddressLine1` and `AddressCountry` set exactly when `VerifiesAddress = 1`, and a later line only when the line before it is set. CHECK each source text set exactly when its bit is 1. CHECK `Note` set when a source bit is 1 |
| `DueDiligenceDocuments` | alter | Replace `CK_DueDiligenceDocuments_Type` by CHECK `Type` 0 to 17. CHECK a row of the types 11 to 17 has no `Number`, and has a `Description` unless it is removed |
| `TenantRiskRatings` | alter. Add `RequiresEnhanced bit NOT NULL`: 1 for every row that exists with `Band = 2`, 0 for the others | — |
| `DueDiligenceRecords`, `DueDiligenceParties`, `DueDiligencePersonParticulars`, `DueDiligenceDocumentFiles`, `DueDiligenceDocumentReads`, `DueDiligenceSubmissionVerifications` | none | — |

No new table and no back-fill of a record: every submission that exists has no enhanced part, and every decision that exists keeps no indicator (R29). A discarded submission has `SourceOfWealth` and the enhanced columns cleared.

A set of names is stored as one `bit` column per name, as `VerifiesName` and `VerifiesDateOfBirth` are. An item that opens a reserved name adds a column.

Script: `database/schema/0085_due_diligence_enhanced.sql`.

Update [database-design.md](../database-design.md) in the same change. Do not add EF migrations.

---

## 7. Application use cases

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Command | `SaveCustomerDueDiligence` (changed) | none | R6 to R10, R12 |
| Command | `RecordIdentityDocument` (changed) | id | R20, R21 |
| Command | `RecordIdentityVerification` (changed) | id | R23, R24, R26 |
| Command | `SubmitDueDiligence` (changed) | none | R16 to R19 |
| Command | `ApproveDueDiligence` (changed) | none | R1, R5, R27 to R29 |
| Command | `DeclineDueDiligence` (changed) | none | R29 |
| Command | `StartDueDiligenceSubmission`, `DiscardDueDiligenceSubmission` (changed) | as today | R6 |
| Command | `CreateTenant`, `UpdateTenant`; the tenant reads (changed) | as today | R33, R39 |
| Query | `GetCustomerDueDiligence`, `GetDueDiligenceSubmissions`, `GetDueDiligenceSubmission`, `GetCustomerEvidence`, `GetIdentityDocument` (changed) | their items with the new fields | R13 to R17, R34 to R36 |
| Query | `GetMyDueDiligence` (changed in what it leaves out) | the item of today | R37 |
| Query | `GetCustomers`, `GetCustomerById` | — | Unchanged (R38) |

Everything is in `src/Application/DueDiligence/` and `src/Application/Tenants/`; the feature partitions are `DueDiligence` and `Tenants`.

Where each rule lives:

| Rule | Where |
| --- | --- |
| The shape of the enhanced part (R6 to R9) | `EnhancedDueDiligence` in Domain; the validator reports what the domain refuses, as in KY1 |
| Missing, what a level asks for, ready (R16 to R18) | `DueDiligenceRecord` in Domain. The handler works out what is covered with the reader of KY2 and gives it to the aggregate |
| The indicators (R13) | One reader, `DueDiligenceIndicators`, which is given the current submission, the tax profile and the approved submission. The staff read and the two decision handlers call it |
| Who reads `HighRiskRating` (R15) | The readers ask the current user for `due-diligence.approve`, as for a rating |
| The permission of an approval at the enhanced level (R1) | The approve handler, from the caller and the body, before the Customer is loaded |
| The level is the level of the submission; the rating's flag (R5, R28) | The approve handler, after the rating was found on the Tenant's list and before the status and the four-eyes rule (the order of due-diligence-decision §11, "Found while building") |
| What a verification copies and covers (R23, R25) | `IdentityVerification` in Domain |
| What the Customer's own read leaves out (R37) | `GetMyDueDiligence` filters `missing`, `unverified` and `documents`; it does not read the level |
| Nothing of a text in the request log (R40) | The commands are the classes of KY1 to KY3, whose `ToString()` prints no value |

No port and no job.

---

## 8. API

No new route. Changed:

| Method | Route | Change |
| --- | --- | --- |
| PUT | `/users/customers/{customerId}/due-diligence` | Takes `enhanced` and `relationship.sourceOfWealth` (R6 to R10) |
| GET | `/users/customers/{customerId}/due-diligence` | `level`, `enhanced`, `indicators`, `relationship.sourceOfWealth`; more names in `missing` and `unverified`; `indicators` on a decision (R34) |
| GET | `…/due-diligence/submissions`, `…/submissions/{number}` | `level`; the content with the enhanced part (R35) |
| POST | `…/due-diligence/parties/{partyId}/documents` | Seven more values of `type` (R20, R21) |
| POST | `…/due-diligence/parties/{partyId}/verifications` | Three more names in `verifies`; a note for a source (R23, R24) |
| GET | `…/due-diligence/evidence`, `…/documents/{documentId}` | `group` on a document; `address`, `sourceOfWealth` and `sourceOfFunds` in `verified` (R36) |
| POST | `…/due-diligence/submit` | Not ready at the enhanced level → 400 `due_diligence_not_ready`, as today (R18) |
| POST | `…/due-diligence/approve` | `level` may be `Enhanced`; 403 without `due-diligence.approve-enhanced`; two more cases of `errors.Level` (R1, R5, R28) |
| POST, PUT, GET | `/tenants`, `/tenants/{id}`, `/tenants/by-code/{code}` | `requiresEnhanced` on each rating (R33) |
| GET | `/users/me/due-diligence` | None (R37) |

Both BFFs proxy these routes already. No allow-list changes.

### 8.1 Bodies

The write of the record, with the fields of KY1 cut short:

```json
{
  "holderKind": "Individual",
  "parties": [ { "id": "…", "role": "Customer", "person": { "…": "…" } } ],
  "relationship": {
    "purpose": "Investing the proceeds of a business sale for the long term.",
    "sourceOfFunds": "Proceeds of the sale of Tan Freight Pty Ltd in March 2026, held in the Customer's own bank account.",
    "sourceOfWealth": "Founded and ran a freight business for twenty years and sold it in 2026. Owns a home in Sydney.",
    "expectedDeposits": { "amount": 1500000, "currency": "NZD" },
    "expectedActivity": "One large deposit, then little."
  },
  "enhanced": {
    "circumstances": ["AssessedRisk"],
    "reason": "Non-resident, and a first deposit of about NZD 1.5 million from the sale of a business.",
    "examines": ["SourceOfWealth", "SourceOfFunds"]
  },
  "rowVersion": "<base64>"
}
```

The new fields of the staff item, after §1.1 step 2:

```json
{
  "parties": [ { "id": "…", "kind": "Person", "role": "Customer", "person": { "…": "…" }, "unverified": ["Address", "SourceOfWealth", "SourceOfFunds"] } ],
  "relationship": { "…": "…", "sourceOfWealth": "Founded and ran a freight business for twenty years and sold it in 2026. Owns a home in Sydney." },
  "missing": [],
  "level": "Enhanced",
  "enhanced": {
    "circumstances": ["AssessedRisk"],
    "reason": "Non-resident, and a first deposit of about NZD 1.5 million from the sale of a business.",
    "examines": ["SourceOfWealth", "SourceOfFunds"]
  },
  "indicators": ["AddressOverseas", "TaxResidencyOverseas"],
  "ready": false
}
```

A supporting document, `POST …/parties/{partyId}/documents`:

```json
{
  "type": "SaleAgreement",
  "description": "Agreement for the sale of the shares of Tan Freight Pty Ltd, 3 March 2026",
  "issuingCountry": "AU",
  "issueDate": "2026-03-03",
  "certification": { "certifierName": "Alex Referee", "capacity": "Solicitor", "certifiedOn": "2026-12-10" }
}
```

The two verifications are in §1.1 step 4. A verification on the evidence read, for the second of them:

```json
{
  "id": "…",
  "method": "CertifiedCopy",
  "verifies": ["SourceOfWealth", "SourceOfFunds"],
  "verified": {
    "firstName": null, "middleNames": null, "familyName": null, "dateOfBirth": null,
    "address": null,
    "sourceOfWealth": "Founded and ran a freight business for twenty years and sold it in 2026. Owns a home in Sydney.",
    "sourceOfFunds": "Proceeds of the sale of Tan Freight Pty Ltd in March 2026, held in the Customer's own bank account."
  },
  "matchesParticulars": true,
  "documents": ["…", "…"],
  "verifiedOn": "2026-12-16",
  "note": "The agreement shows a sale to an unrelated buyer for AUD 2.1 million. …",
  "verifiedBy": { "id": "<user publicId>", "name": "Alex Adviser" },
  "recordedAt": "2026-12-16T02:10:00Z",
  "withdrawn": null
}
```

Approve at the enhanced level:

```json
{
  "level": "Enhanced",
  "riskRating": "High",
  "riskRatingReason": "Non-resident and a large single deposit. The source is a documented sale to an unrelated buyer.",
  "note": null,
  "rowVersion": "<base64>"
}
```

The decision that results, read by a TenantAdmin, with the fields of KY3 cut short:

```json
{
  "outcome": "Approved",
  "level": "Enhanced",
  "indicators": ["AddressOverseas", "TaxResidencyOverseas"],
  "riskRating": { "name": "High", "band": "High" },
  "riskRatingReason": "…"
}
```

The tenant item:

```json
{
  "riskRatings": [
    { "name": "Low", "band": "Low", "requiresEnhanced": false },
    { "name": "Medium", "band": "Medium", "requiresEnhanced": false },
    { "name": "High", "band": "High", "requiresEnhanced": true }
  ]
}
```

### 8.2 Errors

| Case | Answer |
| --- | --- |
| `enhanced` with a field missing; `circumstances` empty, with a repeat, with a reserved or an unknown name | 400 `errors.Circumstances`, `errors.Reason` or `errors.Examines` |
| `examines` empty, with a repeat or with an unknown name | 400 `errors.Examines` |
| `reason` or `sourceOfWealth` longer than 1,000 characters | 400 `errors.Reason` / `errors.SourceOfWealth` |
| A supporting document without a description, or with a number | 400 `errors.Description` / `errors.Number` |
| `verifies` with an unknown name or a repeat; `Address` or a source that the record does not hold; a source on a party that is not the Customer | 400 `errors.Verifies` |
| A verification of a source without a note | 400 `errors.Note` |
| Submit of a record at the enhanced level with a source not stated, or with the address or a source not covered | 400 `due_diligence_not_ready` |
| Approve with `level` `Enhanced` by a caller without `due-diligence.approve-enhanced` | 403 |
| Approve with a level that is not the level the submission was prepared at | 400 `errors.Level` |
| Approve with `level` `Simplified` or an unknown level | 400 `errors.Level` |
| Approve at `Standard` with a rating whose `requiresEnhanced` is `true` | 400 `errors.Level` |
| `requiresEnhanced` that is not `true` or `false` on a tenant write | 400 `errors.RiskRatings` |
| Any field a rule does not name | 400 |

No problem code is new. The registry of [api-design.md](../api-design.md) §4.2 does not change; its §3.1 gains the permission.

---

## 9. UI

None in this slice. The pages are a portal spec in `adviser-portal/`, which this spec does not write: [adviser-portal-due-diligence-enhanced.md](../adviser-portal/adviser-portal-due-diligence-enhanced.md) (accepted 2026-12-17, landed 2026-12-17). What it covers: the enhanced part and the source of wealth on the form of the record; the indicators on the tab Due diligence; the seven types on the form of a document, with supporting documents apart from identity documents; `Address` and the two sources on the form of a verification, with the note; what is unverified beside the address and each source; the level on the decision card, where `level` is the level of the submission and is no longer the fixed text "Standard"; the message of R28. The Customer Portal has no change: its read does not change (R37). The Back Office form for the risk ratings, with `requiresEnhanced`, is [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) (accepted and landed 2026-12-18).

Since that spec landed, the form of the record sends `enhanced` and `sourceOfWealth` in every body, so a save no longer clears an enhanced part, and the decision card sends the level of the record, so a record at the enhanced level is approved on a page.

### 9.1 Seeds, fixtures and hosting

- **The script** runs with the schema applicator on the next start of `webapi` or `worker`. Every submission stays at the standard level, and every rating of the band `High` gets `requiresEnhanced` `true`. From then on an approval at the standard level with such a rating is refused.
- **`TestSeed`.** No change: its Customers are approved at the standard level with the rating `Low`.
- **The rich seed.** The Customer whose record is approved with the rating `High` (rich-demo-seed R32) is prepared and approved at the enhanced level, through the commands and by the people the flow names: the circumstance `AssessedRisk` with an invented reason, both sources stated and examined, a `SaleAgreement` and a `BankDocument` as fields, a verification of the address and one of the two sources, and an approval by the demo TenantAdmin. Among the Customers without a Custodial account, as far as the scale has such Customers, one more: a record prepared at the enhanced level with a source that is not verified yet, so that "not ready" shows. On a host whose upload is on, each seeded supporting document gets a generated placeholder image that says it is a sample; on the showcase it has no copy. Every person, business and amount is invented (roadmap P12).
- **A database the rich seed has already run on.** The top-up run (rich-demo-seed R4) gives the Customer who is rated `High` a second submission at the enhanced level, approved, once: it writes nothing when a rich-seed Customer has an approval at the enhanced level.
- **Functional fixtures.** `DueDiligenceFixture.ApproveAsync` is unchanged: it approves at the standard level with `Low`.
- **`webapi --seed-demo` and the smoke data.** No change.
- No setting of a host, no AppHost resource, no secret. The document store, its folder and its switch are those of KY2: a supporting document's copy is a file of the same three types and the same limit, and is taken only where the upload is on.

---

## 10. Tests

Suggested layout; the tests are the executable form of §4. The feature partitions are `DueDiligence` and `Tenants`.

| Project | Where | Assert |
| --- | --- | --- |
| Domain.UnitTests | `DueDiligence/EnhancedDueDiligenceTests` | R6 to R9: each field required; one and four circumstances; a repeat, a reserved name; one and two examined sources; a reason of 1,000 and 1,001 characters |
| Domain.UnitTests | `DueDiligence/DueDiligenceLevelTests` | R4, R5, R12, R16 to R19: the level with and without an enhanced part; `missing` with each examined source stated and not; what each level asks for on the Customer party; ready at each level; an approval at the other level refused in both directions; start copies the enhanced part and discard clears it; a write with `enhanced` `null` returns to the standard level; a decision keeps the indicators it is given |
| Domain.UnitTests | `DueDiligence/IdentityVerificationTests` (extended), `IdentityDocumentTests` (extended) | R23 to R25: what is copied for `Address` and for each source; one that is not filled in; a source without a note; `Covers` when a line differs, when the country differs, when a text differs by one character, and when the verification is withdrawn. R20, R21: each of the seven types with and without a description, and with a number; `Group` of each of the eighteen types |
| Domain.UnitTests | `Entities/TenantRiskRatingsTests` (extended) | R33: the starting list; the flag left out for each band; the flag stated against the band |
| Application.UnitTests | `DueDiligence/SaveCustomerDueDiligenceValidatorTests`, `RecordIdentityVerificationValidatorTests`, `DecisionValidatorTests` (extended); `DueDiligence/DueDiligenceIndicatorsTests` | Each 400 of §8.2 at its field with its message; no message holds a text that was sent. R13: each indicator present and absent; no tax profile; no approved submission |
| Application.UnitTests | `Common/Security/RolePermissionsTests` (extended); `DueDiligence/ApproveEnhancedPermissionTests` | R1: the TenantAdmin holds `due-diligence.approve-enhanced` and no other role does. The check of the approve handler, given a caller who holds `due-diligence.approve` and not the new permission: refused for `Enhanced`, passed for `Standard`. No role is such a caller today, so this is proved below HTTP |
| Application.FunctionalTests | `DueDiligence/EnhancedDueDiligenceTests` | R4 to R12, R34: write the enhanced part and read it back with `level`; write `null` and read `Standard`; the first write of a Customer with an enhanced part; a stale row version → 409; another Adviser → 404; a SystemAdmin and a Customer → 403; no Bearer → 401 not 302; the two-tenant fixture → 404 and nothing changed |
| Application.FunctionalTests | `DueDiligence/EnhancedEvidenceTests` | R20 to R26, R36: record each kind of supporting document and upload a copy; a verification of the address and of each source; `unverified` on both staff reads before and after, after a change of one address line, after a change of a source text, and after a withdrawal; a verification of the address at the standard level leaves `unverified` as it was; refused while submitted; the two-tenant fixture → 404 |
| Application.FunctionalTests | `DueDiligence/EnhancedDecisionTests` | R1, R5, R16 to R19, R27 to R32, R35: submit refused with a source missing and with one not covered, and accepted when all are; `restsOn` holds the verifications of the address and of the sources; approve at `Standard` → 400 and at `Enhanced` → 204; approve of a standard submission at `Enhanced` → 400; a rating with `requiresEnhanced` at `Standard` → 400, and the same rating after the Tenant's list clears the flag → 204; an Adviser → 403; the four-eyes rule holds; the decision keeps the indicators, and a later change of the address does not change them; a Custodial account opens after an approval at either level; an approval from before the script reads `"indicators": null` |
| Application.FunctionalTests | `DueDiligence/DueDiligenceIndicatorsTests` | R13 to R15: each indicator on the staff read; an Adviser reads no `HighRiskRating` and a TenantAdmin does; a Customer with no record |
| Application.FunctionalTests | `DueDiligence/GetMyDueDiligenceTests` (extended) | R37: for a record at the enhanced level with a source missing and the address not covered, the Customer's item has the four names in `missing` at most, `Name` and `DateOfBirth` in `unverified` at most, only identity documents, and no field of this spec |
| Application.FunctionalTests | `DueDiligence/DueDiligencePrivacyTests` (extended) | R40: after each write of this spec that succeeds and one of each that fails, no captured log line holds a reason, a source text or a note; no outbox row was written; the Customer item and list hold none of them (R38) |
| Application.FunctionalTests | `Tenants/TenantRiskRatingsTests` (extended) | R33, R39: create and update with and without the flag; a wrong value; the item carries it |
| Application.FunctionalTests | `RichSeed/` (extended), `ShowcaseSeed/` (the full run only) | §9.1: the Customer rated `High` is approved at the enhanced level with its documents and verifications; the top-up run adds that approval once |
| Infrastructure.IntegrationTests | All of it (the change touches `database/schema/`); `AppliedSchema/DueDiligenceEnhancedSchemaTests` | The new columns and CHECKs: an enhanced reason without a circumstance refused; a level 1 without an enhanced part refused, and a level 0 with one; a verification with a source bit and no text refused, and one without a note; a supporting type with a number refused; `RequiresEnhanced` on the ratings the script met, by band |

No Simulator.Tests: the simulator does not change. No portal test: no page changes. The new functional fixtures are `[Parallelizable]`.

---

## 11. Locked in this spec

No new ADR. [ADR 0013](../adr/0013-roles-authorization-single-user-table.md) keeps its decision; the permission is a row of the role permission table in [api-design.md](../api-design.md) §3.1.

| Item | Lock |
| --- | --- |
| Level | On a submission: `Standard`, or `Enhanced` when it has an enhanced part. On an approval: the same; `Simplified` reserved |
| The enhanced part | Circumstances, a reason, what the firm examines |
| Circumstances | `HighRiskCountry`, `PoliticallyExposedPerson`, `UnusualTransactions`, `AssessedRisk`; `Trust` and `NomineeArrangement` were reserved, and KY8 opens `PersonalAssetVehicle` in place of the first and `NomineeArrangement` ([due-diligence-entities.md](due-diligence-entities.md) R25; accepted 2026-12-15, landed 2026-12-15) |
| Sources | Two texts, `sourceOfFunds` and `sourceOfWealth`; the firm names one or both to examine |
| Indicators | `AddressOverseas`, `TaxResidencyOverseas`, `HighRiskRating`; they inform; kept on each decision |
| What requires the level | A rating whose `requiresEnhanced` is `true`; nothing else |
| Supporting documents | Seven types of the document of KY2; a description, no number |
| A verification | The one of KY2 with three more names; it keeps what it verified; a note for a source |
| Ready at the enhanced level | Each examined source stated and covered, the address covered; no waiver |
| The approval | The level of the submission; `due-diligence.approve-enhanced`, held by the TenantAdmin |
| The Customer | Reads nothing new |
| What follows from the level | Nothing in this slice |
| Script | One; no new table |
| Routes, problem codes, events, jobs, ports, settings of a host, pages | None |

### What was read for this spec

Read on 2026-12-14 from local copies (roadmap §11, S3, S18, S21): the Department of Internal Affairs' "Guidance: Enhanced Customer Due Diligence", version 2.0, in full, all 160 paragraphs (the roadmap had read three ranges of it; its version history dates it July 2026); of the Anti-Money Laundering and Countering Financing of Terrorism Act 2009 as at 1 July 2026, the definition of senior manager in section 5(1), and sections 11 to 18, 22 to 26, 30, 31 and 37; of the AML/CFT (Requirements and Compliance) Regulations 2011 as at 19 May 2026, regulations 12, 12AA, 12AB, 12AC, 15, 15H, 15J and 15K; clauses 8 to 18 and 21 of the bill of the roadmap's S21. The platform records; the firm decides what its own programme needs (roadmap P1).

| What this spec does | What was read |
| --- | --- |
| A person says that the enhanced level applies (R4, R11) | Section 17(b): at the standard level a firm obtains "sufficient information to determine whether the customer should be subject to enhanced customer due diligence". Section 12: the level of risk is established from the firm's own programme and risk assessment. The guidance, paragraph 5: the programme "must outline how your business will determine when enhanced CDD is required" |
| The four circumstances (R7) | Section 22(1)(a)(ii), (c) and (d), and section 22(2). Regulation 15: a country the Financial Action Task Force has a call for action on is always one with insufficient systems. The guidance, paragraph 28, lists them |
| No circumstance for a suspicious activity report (R7, R8) | Section 22A applies to an activity by an "existing customer", which in the Act is a customer from before the Act applied to the firm, or by a customer in an occasional transaction; regulation 12AA to the customers of simplified due diligence. Neither is a new Customer of a Tenant. Section 46 limits who is told of a report. The guidance, paragraphs 146 to 152 |
| The source of wealth beside the source of funds, and `examines` (R9, R10) | Section 23(1)(a): "information relating to the source of the funds or the wealth of the customer". Regulation 15H: the programme must "differentiate" between when a firm obtains and verifies the source of the funds or of the wealth, and both. The guidance, paragraphs 19, 20 and 118 to 122: wealth is "the origin of their entire body of assets", funds "the origin of the funds used for the transactions"; the firm is "not able to simply 'choose' the option that is the easiest to fulfil" |
| A verification of each examined source and of the address before a submit (R17, R18) | Section 24(1)(b): "according to the level of risk involved, take reasonable steps to verify the information obtained under" section 15(d), the address, and section 23(1)(a). Section 24(2): before the relationship is established. The guidance, paragraph 39: "'Reasonable steps' does not mean 'no steps'" |
| No waiver (R18) | Section 24(4) lets a firm leave the two verifications out for a trust only, when it is satisfied that the other steps have dealt with the risk. Section 24(3) lets verification follow under "transaction limitations and account monitoring", which the platform does not have (due-diligence-decision R7) |
| A note on a verification of a source (R24) | The guidance, paragraph 40: "You must keep appropriate records to document the reasons and conclusions for your decisions"; paragraphs 63 and 64: notes "that justify the level of verification you undertook", clear enough that "another party reading the notes can understand the risk-based decision" |
| The seven types (R20) | The guidance, paragraph 131: government documents, bank and investment statements, a payslip, a statement of earnings, a grant of probate, audited accounts, a letter from an agent, a will, sale and purchase agreements. Paragraph 133: certified copies or originals for a higher risk, a copy received by email in others |
| The platform judges no source and no document (R11, R22) | The guidance, paragraphs 126 to 128: a firm need not account for every part of the wealth, and "must be satisfied that the nature and size of your customer's wealth matches what you know about them". That is a person's judgment |
| A rating can need the enhanced level, and the starting value is `High` (R28, R33) | The guidance, paragraph 28: enhanced due diligence is required for "any other customer or circumstances that you assess … to be of high ML/TF risk". The Act's words are the firm's own: "when a reporting entity considers that the level of risk involved is such that enhanced due diligence should apply" (section 22(1)(d)). Regulation 12AC: a new customer is rated when due diligence is conducted under sections 14 and 22, so a rating is set at the enhanced level too |
| A permission of its own for the approval (R1, R3) | The Act asks for senior management approval in two places: "for continuing the business relationship" with a politically exposed person (section 26(2)(a)), and as one of the additional measures a firm takes when the sources do not manage the risk (regulation 12AB(3)(d)). It does not ask for it at every enhanced level; the roadmap does. A senior manager is a director, a person in a comparable position, or one whose position "allows that person to exercise an influence over the management or administration" of the firm (section 5(1)) |
| No record of additional measures (§2) | Regulation 12AB(2) and (3): further information on a transaction, examining its purpose, enhanced monitoring, senior management approval. The guidance, paragraph 141: the list is not exhaustive. Three of the four are about transactions and monitoring, which are KY7 and KY10 |
| Nothing is asked again of what was verified (R25, R32) | Section 11(4). The guidance, paragraph 29 |
| A record from before is not stopped (R32) | Section 37(1)(b): a firm that does not conduct due diligence "must terminate any existing business relationship". The guidance, paragraphs 53 to 56: as soon as practicable, and until then restrictions such as "allowing withdrawals to close the account, but not deposits or transfers", which is the restriction of KY3 |
| The Customer reads nothing of it (R37) | Section 37(1)(e) and section 46. The guidance, paragraphs 149 to 151: asking a customer for a source in good faith is not a disclosure of a report. A page that says "enhanced" is not such a question |
| Simplified due diligence is not offered (§2) | Section 18(2) lists the customers it is for: listed issuers, government bodies, registered banks, licensed insurers and the like. No person is among them |

Not read for this spec: the Department's "Countries Assessment Guidance", which the guidance names for section 22(1)(a)(ii) and which is not held locally; the judgment the guidance cites for the return of funds; sections 27 to 29, on wire transfers and correspondent banking; the guidance on trusts, companies and beneficial ownership (KY8). Sections 46 and 50 are cited as the earlier specs read them, and were not read again. Not checked: whether a rule made under section 156B adds a circumstance to section 22(1)(e) or information to section 23(1)(b); whether a later version of the Act, of the regulations or of the guidance exists; where the bill stands. The legislation site refuses a fetch, so these need a person.

The bill, if it passes as introduced, changes four things this spec rests on. Section 23(1) would ask for "any information as is necessary to mitigate the risk" in place of the source of wealth or funds by name, so `examines` could then be empty and R18 would follow the firm. Section 22(1)(a)(ii) would name the countries of a call for action of the Financial Action Task Force only. Section 22A would be repealed. And a new section 18(1)(d) would let a firm apply simplified due diligence where its own risk assessment finds low risk, which reopens point 15. The spec is read again then.

### Points confirmed

Each point states the recommendation, written into the rules above, and the alternative. All twenty-two were confirmed as recommended on 2026-12-14.

1. **The level is said when a record is prepared, and the approval is at that level** (R4 to R6, R12). Recommended. The person who prepares must know the level, because it decides what they collect; the read then says what is still missing for it. The person who approves confirms it by sending the same level, or sends the record back. Alternative: only the approver names the level, at the approval; a record that turns out to need the enhanced level is then returned without the platform having said what it lacks.
2. **Circumstances are a short list of names with a reason in words** (R7, R8). Recommended. The names are the law's own cases, so a page can ask the right question and the register of KY11 can count them; the reason is where the firm's judgment is written. Alternative: a reason in words only.
3. **`PoliticallyExposedPerson` is open now, as a statement of a person** (R7). Recommended. A firm finds such a person by its own search today, and the law does not ask for a provider (roadmap Q10). A platform that could not record the circumstance would have it written as `AssessedRisk`, and the annual report asks how many there are. KY6 adds the screening and the hit that leads here. Alternative: reserved until KY6.
4. **Indicators inform, and each decision keeps them** (R13 to R15, R29; the item's "Also decide"). Recommended. Three facts the platform holds; none refuses anything and none asks for a field, so the pages of today keep working. What was shown is kept with the decision, so the firm can show later what the person had in front of them. Alternatives: a required reason on an approval at the standard level while an indicator is shown; or a list of higher-risk countries on the Tenant, so that an address is compared with the firm's list and not only with "abroad".
5. **One thing requires the enhanced level: a rating the Tenant's list marks** (R28, R33; the item's "Also decide"; roadmap P10). Recommended. The rating and the level are set in one decision, and the supervisor reads a customer assessed as high risk as one who needs enhanced due diligence. Which rating that is belongs to the firm's programme, so it is a flag on each rating with the band `High` as its starting value. It refuses an approval, never a Customer. Alternatives: nothing requires, and a rating `High` at the standard level is the firm's to explain; or the band `High` itself requires, with no flag.
6. **Two source texts, and the firm says which it examines** (R9, R10). Recommended: it is the choice regulation 15H asks a firm to make, written on the record. The source of funds of KY1 stays what the Customer told the firm, and needs evidence only when the firm examines it. Alternative: both are always asked for at the enhanced level; or one text, "source of wealth or funds".
7. **Evidence of a source is documents with a note, not fields** (R20 to R24; the item's "Also decide"). Recommended: a document as KY2 records one, with a description and copies, and a verification whose note says what was found. A source is a story, and the guidance asks for the reasoning to be kept. Alternative: fields such as a category of source, an amount and an employer, which a rule of KY10 could compare with deposits; they can be added when a rule needs them.
8. **A supporting document is a document of KY2 with seven more types** (R20, R21). Recommended. The copies, the store, the limits, the recorded reads and the removal rule are the same, and a verification rests on documents of both groups. Alternative: an aggregate, a table and eight routes of its own.
9. **A verification of an address or of a source is the verification of KY2** (R23, R25). Recommended: KY2 reserved `Address` for this. It keeps what it verified, so a later change of the address or of a text is seen at once and must be verified again. The cost: correcting a spelling in a source text ends the cover. Alternative: a verification of a source that keeps no text and covers whatever the record says later.
10. **Four methods, unchanged** (R24). Recommended. A bank statement that arrives by email is the method `Other` with a note, which that method asks for already. Alternative: a fifth method, "documents received", which would also be offered for a name and a date of birth, where the code of practice has no such pathway.
11. **No waiver at the enhanced level** (R18). Recommended. For a person the law asks for reasonable steps on the address and on the source, and leaves their depth to the firm; the platform asks that a step was recorded. The one exception of the law is for a trust, and KY8 writes it. Alternative: a field that says why a verification was left out, for every Customer.
12. **The approval at the enhanced level takes a permission of its own, which the TenantAdmin holds** (R1, R3; roadmap Q6). Recommended. Today it changes nothing a firm can see: one role decides. It makes the reservation a fact of the model, and it is what a compliance role (KY15) moves. The spec says plainly that the platform cannot tell a senior manager from another TenantAdmin. Alternatives: no permission until KY15; a mark "senior manager" on a person, which changes the user routes; or a typed field that names the senior manager who agreed, which nobody can check.
13. **A decline and a return take no more than today** (R2). Recommended: saying no, and sending back, is not what is reserved. Alternative: every decision on a record at the enhanced level takes the new permission.
14. **The additional measures of regulation 12AB are not fields** (§2). Recommended: nothing reads them yet, and three of the four are about transactions. Alternative: a list of measures on the approval now, for KY7 and KY10 to read.
15. **Simplified due diligence is not offered** (§2; the item's "Also decide"). Recommended, as the roadmap: no person is among those the law allows it for. Read again if the bill passes, and with KY8, where a listed company could be a Customer.
16. **Nothing follows from the level, and the gate does not change** (R31). Recommended: one door, as in KY3. Alternative: a Custodial account that does not open while a change at the enhanced level waits.
17. **Nothing is back-filled, and the script marks the band `High`** (R32, R33, §9.1). Recommended. An approval that exists stays, also one with a marked rating at the standard level; from the script on, a new one is refused. Alternative: every rating starts unmarked, and a SystemAdmin turns the flag on for a firm.
18. **A Customer reads nothing new** (R37; roadmap P8, Q13). Recommended. The Customer's read is filtered so that it does not change. That the firm asked for a source is known to the Customer, who was asked; that the platform calls it "enhanced" is the firm's view of them. Alternative: the Customer reads that a document of their address or of their source is still needed, without the word.
19. **The Customer item and list carry no level** (R38). Recommended: the Customers page needs no column for it, and the register is KY11. Alternative: `dueDiligence.level` and a filter, for a TenantAdmin who wants the list of Customers at the enhanced level now.
20. **The seeds** (§9.1; roadmap P12). Recommended: the rich seed's Customer rated `High` is approved at the enhanced level, and one more record shows "not ready"; `TestSeed` and the fixtures do not change. Alternative: no seed until the pages exist.
21. **No page in this slice, and a portal spec next** (§9). Recommended, as every server slice before. The pages of KY4 go on working at the standard level, and a save of the record form would clear an enhanced part, so the two land close together. Alternative: one spec for the server and the pages.
22. **The names** (§5, §8). Recommended: `enhanced`, `circumstances`, `examines`, `indicators`, `requiresEnhanced`, `group`; the permission `due-diligence.approve-enhanced`; the file `due-diligence-enhanced.md` beside its three siblings.

Six glossary terms are new, in [glossary.md](../glossary.md): **Enhanced due diligence**, **Circumstance (of enhanced due diligence)**, **Indicator (of a due diligence record)**, **Source of wealth**, **Source of funds** and **Supporting document**.

### Found while writing

- **The Act files a source under identity.** Section 23 is headed "identity requirements" and section 24 "verification of identity requirements", and both hold the source of wealth or funds. So the glossary's *evidence of identity* and *verification (of identity)* can hold a source without a second vocabulary; their rows were widened when this spec was accepted (§13).
- **The domain type `IdentityDocument` holds a will from this slice on.** The table is `DueDiligenceDocuments` and the routes say `documents`, so nothing on the wire or in the schema is wrong. A rename of the type, of `IdentityDocumentType` and of `IIdentityDocumentStore` is a refactor of its own and is not asked for here.
- **Senior management approval is not a rule of every enhanced level.** The Act asks for it for a politically exposed person and offers it as an additional measure. The roadmap reserves every approval at this level; the spec follows the roadmap and says so (R3). KY6 can rest on it.
- **Section 22A is narrower than the roadmap's §2 says.** The row "Enhanced: when" lists "an activity the firm must report as suspicious". The section applies to a customer from before the Act and to an occasional transaction. The row was corrected when this spec was accepted (§13).
- **"Non-resident" is not a fact the platform holds.** It holds the country of an address and a tax residency. Neither is the residence the Act means in section 22(1)(a)(ii), and no list says which countries have insufficient systems. Both indicators are named for what they are.
- **The level tells an Adviser something about the rating.** With the flag of R33 on, a record that came back to be prepared at the enhanced level was probably rated high. The level cannot be hidden from the person who prepares at it. The rating and its reason stay with the people who decide.
- **A copy of a bank statement is the most sensitive file so far.** It shows account numbers, balances and other people's names. The field `number` refuses them; the file does not. Its readers and its recorded reads are those of KY2, and its store is not encrypted by the application (due-diligence-evidence §7.1). That question, left to deployment.md by the roadmap's Q7, is more pressing with this slice.
- **A verification of a source is strict about its text.** A firm that corrects a comma verifies again. The alternative would let a text change under a verification without anyone seeing it (point 9).
- **`HighRiskRating` matters mostly for records from before.** After the script, a rating of the band `High` is given at the enhanced level unless the firm cleared the flag. The indicator shows the approvals at the standard level that carry one.
- **A Customer may be approved at the standard level after an approval at the enhanced level.** The platform allows it (R12), the earlier submission is kept, and the level of each decision is on the list of submissions.
- **A circumstance does not decide the examined source.** For a politically exposed person the Act asks for "the source of wealth or funds" (section 26(2)(b)), the same choice as section 23(1)(a).
- **A firm with one TenantAdmin** can approve at the enhanced level what an Adviser submitted, and nothing that the TenantAdmin submitted, as today (due-diligence-decision R17).

### Found while building

- **The order of the checks of an approval:** the validator (`level` is `Standard` or `Enhanced`, else `Level must be Standard or Enhanced.`), the permission of R1 (403), the Customer in scope (404), the row version (409), the rating on the Tenant's list (`errors.RiskRating`), the level of the submission (R5), the rating's flag (R28), then the status and the four-eyes rule (`errors.Status`). So an approval at the wrong level of a record that is still in preparation reads `errors.Level`, not `errors.Status`.
- **Messages the rules do not spell out:** `Reason is required and must be at most 1000 characters.` (R8); `Verifies must name one or more of Name, DateOfBirth, Address, SourceOfWealth and SourceOfFunds, without a repeat.` (R23); `Description is required for a supporting document.` (R21). The message of a verification of something the record does not hold is R23's, `Verifies names something the record does not hold.`, for every name, the name and the date of birth of KY2 included. When a source is verified by the method `Other` without a note, the message is R24's.
- **`requiresEnhanced` `null` is read as left out**, as every field of the tenant writes; a text or a number → 400 `errors.RiskRatings`. The flag is the value of the band whenever it is not stated, so a rating an approval kept reads it from its band; nothing reads it there (R33).
- **Domain types as built:** `DocumentGroup` is an enum of its own; `PreparedLevel`, `AsksFor(party)` and `ShownIndicators` are on `DueDiligenceSubmission`, and `DueDiligenceRecord.AsksFor` and `LevelOfCurrentSubmission` read the current one. A verification of a source is given the relationship of the current submission only for the Customer party, so another party is refused at `errors.Verifies` (R23); no such party exists yet. `DueDiligenceIndicators.Of` takes the record and the tax residency (R13), and `ApproveEnhancedPermission` holds R1 for the handler and its test.
- **The script:** the rule on `Level` is one CHECK under the old name `CK_DueDiligenceSubmissions_Level`, and `TenantRiskRatings.RequiresEnhanced` keeps the default 0 that adds the column; [database-design.md](../database-design.md) §11.29 names every CHECK. The earlier schema tests of a twelfth document type and of the level 1 moved to the tests of script 0085.
- **Earlier tests that changed with the rules they test:** KY2's validator cases that refused `Address` (R23), and its functional case of a particular the record does not hold, which now leaves out the address too; KY3's cases of the level, which read the messages of R5, and its domain case of an unknown level, now the value 2.
- **The decision items** carry `indicators` in all three shapes of KY3: `null` for a decision from before the slice and for one the test fixture writes, which keeps none (§9.1).
- **The rich seed:** the Customer rated `High` is also the one whose change is submitted, so the change keeps the enhanced part, moves the address and verifies the new one from a bill. The bank statement of the seed is a `BankDocument`, an identity document, so the Customer's own read lists it. The record at the enhanced level that is not ready is the sixth state of the Customers without a Custodial account, which only the scale 1 reaches: the plan test proves it there, and the whole-run tests, at the scale 0.125, do not see it. The top-up run finds the Customer by the band `High` of an approval, returns a submission that waits or starts one, and then prepares, verifies, submits and approves it at the enhanced level.
- **The commits differ from §12 in two places.** The mapping of each column of the script landed with the behaviour that reads it, not with the script. And the rich seed's Customer rated `High` moved to the enhanced level with the approval (commit 8), because R28 refuses its approval at the standard level from then on; the rest of §9.1 came with commit 11.
- **The privacy tests of R40 passed from the start:** the commands print no value since KY1. A change that made the record write print the reason was seen to fail them.

Still open, not this slice:

- The pages (a portal spec in `adviser-portal/`)
- A hit that sets the circumstance `PoliticallyExposedPerson`, and who reads it (KY6: [due-diligence-screening.md](due-diligence-screening.md), accepted 2026-12-14, landed 2026-12-15. A match does not write the circumstance; an approval asks for it)
- A stricter rule for a record at the enhanced level (KY10). The review date and the line on a list have their spec (KY7: [due-diligence-review.md](due-diligence-review.md), accepted 2026-12-15, landed 2026-12-15)
- A review interval for a circumstance, in place of one for the level: every trust is at the enhanced level. The circumstances, the beneficiaries of a trust and the exception of section 24(4) have their spec (KY8: [due-diligence-entities.md](due-diligence-entities.md) R14, R25 to R27, accepted 2026-12-15, landed 2026-12-15)
- The level, the circumstances and the counts of the annual report on the register (KY11). Its spec: [due-diligence-file-and-register.md](due-diligence-file-and-register.md) (accepted 2026-12-16, landed 2026-12-17).
- A compliance role that holds, or does not hold, `due-diligence.approve-enhanced` (KY15). Specified: [compliance-role.md](compliance-role.md) (accepted 2026-12-17, landed 2026-12-17), where every holder of the compliance permissions holds it. A mark of a senior manager is still open
- A list of higher-risk countries on the Tenant (point 4)
- The level on the Customer item and list (point 19)
- A record of the additional measures of regulation 12AB (point 14)
- A rename of `IdentityDocument`
- Encryption of the copies at rest, with deployment.md (roadmap Q7)
- The Back Office form for the risk ratings, which now also has a flag: [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) (accepted and landed 2026-12-18)

---

## 12. Suggested commits

The repository should build after each commit. Agents split each line into red then green.

1. The script `0085_due_diligence_enhanced.sql` and the mapping of its columns.
2. `requiresEnhanced` on the risk ratings of a Tenant: the starting list, the tenant writes and reads.
3. The enhanced part and the source of wealth on the write and the reads of the record; `level`.
4. The seven types of a supporting document, and `group`.
5. A verification of `Address`, `SourceOfWealth` and `SourceOfFunds`: what it copies, the note, what it covers.
6. What the enhanced level asks for: `missing`, `unverified`, ready, the refusal of a submit, and what a submission rests on.
7. The indicators on the staff read.
8. The approval at the enhanced level: the level of the submission, the permission `due-diligence.approve-enhanced`, the rating that needs the level, the indicators a decision keeps.
9. The Customer's own read, unchanged for a record at the enhanced level.
10. Nothing of a reason, a source or a note in a log, an event or another item.
11. The rich seed, with the top-up run. Then the landing: the docs of §13.

---

## 13. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-12-14), except the rows marked "with the code", which change when it lands. Each changed rule says that it is accepted and not landed.

| Doc | Change |
| --- | --- |
| [kyc-roadmap.md](../roadmaps/kyc-roadmap.md) | §9 row 5 and KY5: its spec and what it decided. §8: Q6 gains the rule ids of the senior person. §2, row "Enhanced: when": section 22A is for a customer from before the Act and for an occasional transaction. §11: S3 was read in full. With the code: §1.1 and §3, what the platform holds |
| [due-diligence-records.md](due-diligence-records.md) | R15: a verification can cover the source of funds. A new rule, R31, in §4.4: `sourceOfWealth` and the enhanced part, which point here. R18: two more names at the enhanced level. R20, R22: the new fields. R24: what the Customer's read leaves out. §8.1: a note. "Still open": KY5 has its spec. History row |
| [due-diligence-evidence.md](due-diligence-evidence.md) | R8, R9: the seven types and their fields. R23, R24: three more names, and the note. R28: what a level asks for, and the cover of an address and of a source. R31, R35: `group`, `verified`, and the Customer's documents of the group `Identity` only. §2 "Out" and "Still open": the verification of an address and of a source has its spec. History row |
| [due-diligence-decision.md](due-diligence-decision.md) | R1: the third permission. R7, R9: ready and "rests on" at the enhanced level. R18: `Enhanced` is open. R20: the enhanced part and the indicators. R23, R24: `requiresEnhanced`. R39, R41: the new fields. "Still open": KY5 has its spec. History row |
| [customers.md](customers.md) | "What belongs to a Customer besides the person": the level, the sources and the supporting documents under the due diligence record. History row |
| [tenants.md](tenants.md) | R25 and §8.1: `requiresEnhanced`. History row |
| [interest-run.md](interest-run.md) | None. Checked at acceptance (2026-12-14): the indicator reads the tax profile and changes nothing of it |
| [api-design.md](../api-design.md) | §3.1: the permission. §7.3: `requiresEnhanced`. §7.4: the fields and the cases. Change log. §4.2: none |
| [domain-model.md](../domain-model.md) | A new section §8.34: the enhanced part, the circumstances, the indicators, the level. §8.32 and §8.33 point to it. §7: the line on KYC. Change log |
| [database-design.md](../database-design.md) | §9: the script, not written yet. A new section §11.29 for the columns. Change log |
| [glossary.md](../glossary.md) | The six terms: accepted. "Level of due diligence": `Enhanced` is open. "Evidence of identity", "Identity document", "Copy", "Verification (of identity)", "Document store", "Risk rating", "Due diligence record": one clause each |
| [known-issues/four-eyes-rule-separates-accounts.md](../known-issues/four-eyes-rule-separates-accounts.md) | "Problem": the approval at the enhanced level is the same rule with the same gap, and the permission does not close it |
| [known-issues/request-log-prints-record-requests.md](../known-issues/request-log-prints-record-requests.md) | None: this slice adds no command, and the commands it changes print no value already |
| [adviser-portal-due-diligence.md](../adviser-portal/adviser-portal-due-diligence.md) | "Still open": the pages of the enhanced level are a portal spec of their own. No rule changes: its pages keep working at the standard level (§9) |
| [customer-portal-due-diligence.md](../customer-portal/customer-portal-due-diligence.md) | None. Checked at acceptance (2026-12-14): the Customer's read does not change (R37), so no word of its page does |
| [bff-adviser-portal.md](bff-adviser-portal.md), [bff-customer-portal.md](bff-customer-portal.md) | None: no new route |
| [rich-demo-seed.md](rich-demo-seed.md) | With the code. R32: the record at the enhanced level and the one that is not ready. R4: the top-up run. §9: the coverage |
| [demo-tenant-seed.md](demo-tenant-seed.md), [smoke-test.md](../smoke-test.md) | None |
| [adr/0013-roles-authorization-single-user-table.md](../adr/0013-roles-authorization-single-user-table.md) | None: the table of permissions is in api-design |
| [function-plan.md](../function-plan.md) | §7, the row "KYC / AML": the spec is accepted and not built. With the code: §3 and §7, what is built |
| [features/README.md](README.md), [README.md](../README.md), [index.md](../index.md) | Status: KY5 accepted. "Current work" of the README names this spec as open |

---

## 14. Where the code and its tests are

| Part | Code | Tests |
| --- | --- | --- |
| Tables and mapping (§6) | `database/schema/0085_due_diligence_enhanced.sql`; `src/Infrastructure/Data/Configurations/DueDiligenceRecordConfiguration.cs`, `DueDiligenceEvidenceConfiguration.cs` | integration `AppliedSchema/DueDiligenceEnhancedSchemaTests.cs` |
| `requiresEnhanced` (R33, R39) | `src/Domain/DueDiligence/RiskRating.cs`; `src/Domain/Entities/TenantRiskRating.cs`; `src/Application/Tenants/RiskRatingsRule.cs` | unit `tests/Domain.UnitTests/Entities/TenantRiskRatingsTests.cs`; functional `Tenants/TenantRiskRatingsTests.cs` |
| The enhanced part, the source of wealth and the level (R4 to R12, R34, R35) | `src/Domain/DueDiligence/EnhancedDueDiligence.cs`, `DueDiligenceRelationship.cs`; `src/Domain/Enums/EnhancedCircumstance.cs`, `ExaminedSource.cs`, `DueDiligenceLevel.cs`; `src/Domain/Entities/DueDiligenceSubmission.cs`, `DueDiligenceRecord.cs`; `src/Application/DueDiligence/SaveCustomerDueDiligence.cs`, `DueDiligenceReader.cs`, `SubmissionView.cs`, `GetDueDiligenceSubmissions.cs`, `DueDiligenceDto.cs` | unit `tests/Domain.UnitTests/DueDiligence/EnhancedDueDiligenceTests.cs`, `DueDiligenceLevelTests.cs`; `tests/Application.UnitTests/DueDiligence/SaveCustomerDueDiligenceValidatorTests.cs`; functional `DueDiligence/EnhancedDueDiligenceTests.cs` (with `EnhancedHttp.cs`) |
| Supporting documents (R20 to R22) | `src/Domain/Enums/IdentityDocumentType.cs`, `DocumentGroup.cs`; `src/Domain/Entities/IdentityDocument.cs`; `src/Application/DueDiligence/EvidenceReader.cs`, `EvidenceDto.cs` | unit `IdentityDocumentTests.cs`, `RecordIdentityDocumentValidatorTests.cs`; functional `DueDiligence/EnhancedEvidenceTests.cs` |
| A verification of an address or of a source (R23 to R26, R36) | `src/Domain/Enums/VerifiedParticular.cs`; `src/Domain/Entities/IdentityVerification.cs`; `src/Application/DueDiligence/RecordIdentityVerification.cs`, `GetCustomerEvidence.cs` | unit `IdentityVerificationTests.cs`, `RecordIdentityVerificationValidatorTests.cs`; functional `EnhancedEvidenceTests.cs`, `IdentityVerificationTests.cs` |
| What a level asks for (R16 to R19) | `src/Domain/Enums/DueDiligenceItem.cs`; `DueDiligenceSubmission.AsksFor`, `DueDiligenceRecord.Missing`; `src/Application/DueDiligence/DueDiligenceActions.cs`, `EvidenceReader.cs`, `SubmitDueDiligence.cs` | unit `DueDiligenceLevelTests.cs`; functional `DueDiligence/EnhancedDecisionTests.cs`, `EnhancedEvidenceTests.cs` |
| The indicators (R13 to R15) | `src/Domain/Enums/DueDiligenceIndicator.cs`; `src/Application/DueDiligence/DueDiligenceIndicators.cs`, `DueDiligenceReader.cs` | unit `tests/Application.UnitTests/DueDiligence/DueDiligenceIndicatorsTests.cs`; functional `DueDiligence/DueDiligenceIndicatorsTests.cs` |
| The approval at the enhanced level and `due-diligence.approve-enhanced` (R1, R5, R27 to R32) | `src/Application/DueDiligence/DecideDueDiligence.cs`, `ApproveEnhancedPermission.cs`, `SubmissionView.cs`; `src/Application/Common/Security/Policies.cs`, `RolePermissions.cs`; `src/Web/DependencyInjection.cs`; `DueDiligenceRecord.Approve`, `Decline` | unit `ApproveEnhancedPermissionTests.cs`, `DecisionValidatorTests.cs`, `Common/Security/RolePermissionsTests.cs`, `DueDiligenceLevelTests.cs`; functional `EnhancedDecisionTests.cs`, `DueDiligenceDecisionTests.cs` |
| The Customer's own read (R37) | `src/Application/DueDiligence/GetMyDueDiligence.cs` | functional `DueDiligence/GetMyDueDiligenceTests.cs` |
| Nothing in a log, an event or another item (R38, R40) | the `ToString()` of the command classes | functional `DueDiligence/DueDiligencePrivacyTests.cs` |
| Seeds (§9.1) | `src/Infrastructure/Data/RichSeeding/RichSeedDueDiligence.cs` | unit `tests/Application.UnitTests/RichSeeding/RichSeedDueDiligencePlanTests.cs`; functional `RichSeed/RichSeedDueDiligenceChecks.cs` in `RichSeedWholeRunTests.cs` |

---

## 15. History

What changed in this file after it landed. The text of each change is in git (`git log -p -- docs/features/due-diligence-enhanced.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-12-17 | [adviser-portal-due-diligence-enhanced.md](../adviser-portal/adviser-portal-due-diligence-enhanced.md) | §9: the pages are that portal spec, accepted and not landed. The three bullets of "Until that spec lands" go when it lands. No rule changed |
| 2026-12-17 | [adviser-portal-due-diligence-enhanced.md](../adviser-portal/adviser-portal-due-diligence-enhanced.md) | §9: the portal spec landed, and the three bullets of "Until that spec lands" are one sentence of what the pages do now. No rule changed |
| 2026-12-15 | [due-diligence-entities.md](due-diligence-entities.md) | R6: `riskMitigated`. R7: six circumstances, `PersonalAssetVehicle` in place of the reserved `Trust`, and what `PoliticallyExposedPerson` means for an entity. R13: no indicator for the kind. R14, R28: a third and a fourth thing require the level. R17: what the level asks of each party. R18: the exception for a trust. §2 "Out" and "Still open": the circumstances have their spec. Accepted, not landed |
| 2026-12-15 | [due-diligence-entities.md](due-diligence-entities.md) | Landed with the code: the rules named in the row above hold as written. No rule changed |
| 2026-12-14 | [due-diligence-screening.md](due-diligence-screening.md) | R7: a match as a politically exposed person needs the circumstance. R13, R15: two more indicators and who reads them. R14, R28: a second thing requires the level. R29: what a decision keeps. §2 "Out" and "Still open": screening has its spec. Accepted, not landed |
| 2026-12-15 | [due-diligence-screening.md](due-diligence-screening.md) | Landed: R7, R13 to R15, R28 and R29 as the screening spec says them. The match as a politically exposed person is checked after the rating's flag and before the status; the two indicators follow the three on every shape of a decision. No rule changed |
| 2026-12-15 | [due-diligence-review.md](due-diligence-review.md) | R31: a review date reads the level. R33: `reviewMonths` on each risk rating. §2 "Out" and "Still open": the review date has its spec. Accepted, not landed |
| 2026-12-15 | [due-diligence-review.md](due-diligence-review.md) | Landed with the code: the rules named in the row above hold as written. No rule changed |
| 2026-12-16 | [due-diligence-file-and-register.md](due-diligence-file-and-register.md) | R40: the due diligence file and the register. R31, R38: the register prints the level and reads two circumstances; the Customer item still carries no level. R41: the keep-until day. §2 "Out" and "Still open": the register has its spec. No rule changed. Accepted, not landed |
| 2026-12-17 | [due-diligence-file-and-register.md](due-diligence-file-and-register.md) | The rows of 2026-12-16 above landed as written. No rule changed |
| 2026-12-17 | [compliance-role.md](compliance-role.md) | R1 to R3: the permission is one of the compliance permissions, and a ComplianceOfficer holds it; no mark of a senior manager. §2 "Out" and "Still open". No rule of the enhanced level changed. Accepted, not landed |
| 2026-12-17 | [compliance-role.md](compliance-role.md) | The row above landed as written. No rule changed |
| 2026-12-17 | [due-diligence-reliance.md](due-diligence-reliance.md) | R24: an address and a source may be verified by reliance. R40: a reliance file prints the level and the examined sources, and nothing else of the enhanced part. Accepted, not landed |
| 2026-12-17 | [due-diligence-reliance.md](due-diligence-reliance.md) | The row above landed as written. No rule changed |
| 2026-12-18 | [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) | §9 and "Still open": the Back Office form of the risk ratings, with the flag, is that file. No rule changed. Accepted, not landed |
| 2026-12-18 | [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) | The row above landed as written. No rule changed |
