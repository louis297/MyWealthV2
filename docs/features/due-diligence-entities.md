---
title: "Companies, trusts and related parties"
status: accepted
language: en
owner: ""
created: 2026-12-15
last_updated: 2026-12-29
related:
  - ../roadmaps/kyc-roadmap.md
  - ../roadmaps/fif-roadmap.md
  - ../function-plan.md
  - due-diligence-records.md
  - due-diligence-evidence.md
  - due-diligence-decision.md
  - due-diligence-enhanced.md
  - due-diligence-screening.md
  - due-diligence-review.md
  - customers.md
  - identity-auth.md
  - interest-run.md
  - dividends.md
  - fif-report.md
  - income-summary.md
  - tax-cost-threshold.md
  - fif-income.md
  - withdrawals.md
  - accounts.md
  - custody-modes.md
  - instrument-tax-attributes.md
  - demo-tenant-seed.md
  - rich-demo-seed.md
  - rich-seed-outside-development.md
  - bff-adviser-portal.md
  - bff-customer-portal.md
  - ../adviser-portal/adviser-portal-due-diligence.md
  - ../customer-portal/customer-portal-due-diligence.md
  - ../adr/0013-roles-authorization-single-user-table.md
  - ../adr/0020-account-custody-mode.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../glossary.md
  - ../known-issues/four-eyes-rule-separates-accounts.md
  - ../known-issues/request-log-prints-record-requests.md
  - due-diligence-file-and-register.md
  - due-diligence-reliance.md
  - fund-limits.md
---

# Companies, trusts and related parties

Item **KY8** of [kyc-roadmap.md](../roadmaps/kyc-roadmap.md), step 8 of its §9: "companies, trusts and the people behind them". It writes the rest of the roadmap's **Q3** as rules and answers the points of the item's "Also decide".

Since KY1 a due diligence record has a kind of holder and parties, and only one of each can be chosen: the kind `Individual`, and one party, the Customer, who is a person. A family trust or a company cannot be a Customer whose record says what it is. The people behind it, its trustees, its directors, the people who own or control it, have nowhere to be recorded. And a person who acts for a Customer under a power of attorney has no place either.

This slice opens what the six specs before it reserved:

- **Two more kinds of holder**, `Company` and `Trust`. The Customer party of such a record is an **entity**, with **entity particulars**: a legal name, a legal form, a country, a registration number, an address and its ownership and control structure.
- **Related parties.** A record may name further people and entities, each with its **positions** (a trustee, a settlor, a director, a shareholder and four more), whether the firm says the person is a **beneficial owner**, and whether the party **acts on behalf** of the Customer and on what authority. An individual Customer may have them too.
- **What is asked of whom.** The law asks for due diligence on the customer, on any beneficial owner and on any person acting on behalf. The record asks for particulars, verifications and a screening of exactly those parties, and of the others only what the law names.
- **Two circumstances of enhanced due diligence**, which KY5 reserved, and the exception the law has for a trust.
- **The RWT rates of a company** on the tax profile, and a refusal of the FIF report for a holder that is not one person.

It adds no route. Every new thing travels on the routes of the six specs before it, because they were written for parties.

New: two tables and columns or constraints in seven more (one script); the kinds `Company` and `Trust`; the party kind `Entity` and the party role `Related`; five document types; two things a verification verifies; two circumstances; `rwtRates` on the tax profile; six glossary terms. No route, permission, problem code, domain event, outbox event, port, job, setting or AppHost resource. No change to a BFF allow-list or the simulator. No page: the pages are a portal spec that follows (§9).

**Status is `accepted` (2026-12-15), landed 2026-12-15.** It is a build contract. The twenty-seven points of §11 were confirmed as recommended on 2026-12-15. The docs listed in §13 were changed with the acceptance, and the rows marked "with the code" when it landed. What building it found is in §11, "Found while building"; where the code and its tests are is §14.

Nothing in this spec claims that a firm which fills in such a record has found the beneficial owners of a customer or has met the law (roadmap P9). §11 names what was read for it.

---

## 1. Summary

| | Today | After this slice |
| --- | --- | --- |
| What a Customer may be | `Individual` only; `Company` and `Trust` are reserved | `Individual`, `Company` or `Trust` (R4) |
| The Customer party | A person | A person for `Individual`; an **entity** for `Company` and `Trust`, with entity particulars (R8, R13) |
| Other parties of a record | None | Up to 29 **related parties**, each a person or an entity (R8 to R10) |
| What a related party is to the Customer | — | Its **positions**, whether it is a **beneficial owner** and on what basis, whether it **acts on behalf** and on what authority, and a note (R16 to R20) |
| Whose login the Customer's login is | The Customer's own | For an entity, a person acting on its behalf, who is a party of the record (R5, R19) |
| What the record asks for | Of the Customer: a name, a date of birth, an address, a purpose | Of each party **under due diligence** what section 15 names; of a named beneficiary a name and a date of birth; of the others a name (R21, R23, R24) |
| What must be verified before a submit | The Customer's name and date of birth; at the enhanced level the address and the examined sources | The same of each person under due diligence; of an entity its name and its **structure**; of a party acting on behalf its **authority** (R30) |
| A trust | Cannot be recorded | Prepared at the enhanced level with the circumstance `PersonalAssetVehicle`; its beneficiaries are named or described; the firm may state that it is satisfied without verifying the address and the source (R25 to R27) |
| A company with a nominee | Cannot be recorded | Prepared at the enhanced level with the circumstance `NomineeArrangement` (R26) |
| Screening | The Customer | Each person under due diligence, on submit and on the repeat; any other person when a TenantAdmin asks (R32) |
| The RWT rate of a company | One of an individual's five, 33 % when none is chosen | 28, 33 or 39 %; 28 % when none is chosen (R37) |
| A FIF report | For any Customer whose tax residency is New Zealand | Not for a `Company` or a `Trust` (R39) |
| What the Customer reads | Their own particulars | The Customer party, the names and positions of the related parties, and in full only the particulars of the party that holds the login (R44) |
| A Custodial account | Opens for an approved Customer | Unchanged, for every kind (R36) |

The rule that distinguishes this slice: the firm says who is behind a Customer, and the platform holds each of them to what the law asks of that kind of person. The platform works out no ownership, follows no chain and finds no beneficial owner (roadmap P1). Nor does the daily check of a managed fund read a beneficial owner to find investors who are associated with each other ([fund-limits.md](fund-limits.md) R7; accepted 2026-12-29, landed 2026-12-29).

### 1.1 Worked example

The firm of [due-diligence-screening.md](due-diligence-screening.md) §1.1 has two TenantAdmins, Taylor and Riley, and Adviser A. Every person and every entity below is invented.

**A family trust.** Robin and Jamie Harper settled the Harper Family Trust in 2015. They are two of its three trustees; the third is a trustee company of their lawyers. The trust is discretionary: the trustees choose among the children and grandchildren. Adviser A creates a Customer with the name "Harper Family Trust" and Robin's email address, and sends `PUT /users/customers/{customerId}/due-diligence`:

```json
{
  "holderKind": "Trust",
  "parties": [
    {
      "role": "Customer",
      "entity": {
        "legalName": "Harper Family Trust",
        "legalForm": "Discretionary family trust",
        "country": "NZ",
        "registrationNumber": null,
        "formedOn": "2015-06-02",
        "address": { "lines": ["18 Example Road", "Karori", "Wellington 6012"], "country": "NZ" },
        "structure": "Three trustees, who decide together. Robin and Jamie Harper may appoint and remove trustees. No protector.",
        "beneficiaryClasses": "The children and grandchildren of Robin and Jamie Harper.",
        "charitableObjects": null
      }
    },
    {
      "role": "Related",
      "person": { "firstName": "Robin", "middleNames": null, "familyName": "Harper", "dateOfBirth": "1971-09-04", "address": { "lines": ["18 Example Road", "Karori", "Wellington 6012"], "country": "NZ" } },
      "positions": ["Trustee", "Settlor"],
      "beneficialOwner": ["Control"],
      "actsOnBehalf": true,
      "authority": "Trustee under the deed. Gives instructions for the trust with one other trustee.",
      "holdsLogin": true,
      "note": null
    },
    {
      "role": "Related",
      "person": { "firstName": "Jamie", "middleNames": null, "familyName": "Harper", "dateOfBirth": null, "address": null },
      "positions": ["Trustee", "Settlor"],
      "beneficialOwner": ["Control"],
      "actsOnBehalf": false,
      "authority": null,
      "holdsLogin": false,
      "note": null
    },
    {
      "role": "Related",
      "entity": { "legalName": "Example Trustees (2015) Limited" },
      "positions": ["Trustee"],
      "beneficialOwner": null,
      "actsOnBehalf": false,
      "authority": null,
      "holdsLogin": false,
      "note": "Independent trustee, a company of the trust's lawyers. Acts on the direction of the other two."
    }
  ],
  "relationship": {
    "purpose": "Long-term investment of the trust fund in a managed portfolio.",
    "sourceOfFunds": "Sale of a rental property the trust owned.",
    "sourceOfWealth": "Settled by Robin and Jamie Harper from the sale of their business in 2014.",
    "expectedDeposits": { "amount": 400000, "currency": "NZD" },
    "expectedActivity": "One deposit, then little."
  },
  "enhanced": null,
  "rowVersion": null
}
```

→ 204. The read returns each party with its `id`, and:

- the record's `"missing": ["Circumstance", "RelatedParty"]`: a trust needs the enhanced part with `PersonalAssetVehicle` (R26), and a related party lacks something;
- on Jamie's entry `"missing": ["DateOfBirth", "Address"]`, because Jamie is a beneficial owner (R24);
- on the trustee company's entry `"missing": []` and `"underDueDiligence": false`: it is no beneficial owner and does not act for the trust with the firm, so the record asks for its name and nothing more.

A adds Jamie's date of birth and address, and the enhanced part:

```json
"enhanced": {
  "circumstances": ["PersonalAssetVehicle"],
  "reason": "The customer is a trust.",
  "examines": ["SourceOfWealth"],
  "riskMitigated": "A family trust of two New Zealand residents with one asset sold through a law firm. The deed, the settlement statement and the identity of both settlors were seen. No verification of the address or of the source is needed for this risk."
}
```

`missing` is now empty. What is `unverified`:

| Party | `unverified` | Why |
| --- | --- | --- |
| The trust | `Name`, `Structure` | An entity under due diligence (R30) |
| Robin | `Name`, `DateOfBirth`, `Authority` | A beneficial owner who also acts on behalf |
| Jamie | `Name`, `DateOfBirth` | A beneficial owner |
| The trustee company | nothing | Not under due diligence |

Nobody's `Address` and no source is listed: the firm stated that it is satisfied without them, which the law lets it do for a trust (R27).

A records the deed as a document of the type `TrustDeed` on the trust's party, uploads a copy, and records a verification of `Name` and `Structure` from it, with a note. A records each passport and a verification of each name and date of birth, and a verification of Robin's `Authority` from the deed. The record is ready. A submits.

| When | Who | What happens |
| --- | --- | --- |
| On submit | The platform | Writes a `Pending` screening for Robin and for Jamie. None for the trust, which is no person, and none for the trustee company (R32) |
| Later | The `worker` | Stores both answers: no hit |
| Next day | Taylor | Reads the parties, the deed and the passports, and approves at the level `Enhanced` with the rating `Medium` and a reason |
| After | Adviser A | Opens a Custodial account for the Customer. The gate reads "approved" and not the kind (R36) |

Robin signs in to the Customer Portal with the Customer's login. `GET /users/me/due-diligence` returns the trust's particulars, Robin's own particulars in full, and for Jamie and the trustee company the name and the positions only (R44).

**A trustee retires.** Two years later the trustee company retires and Kai Harper, a daughter, is appointed. A starts a new submission, which copies the four parties, leaves the trustee company out of the body, adds Kai with the position `Trustee` and `"beneficialOwner": ["Control"]`, and changes `structure`. The verification of `Structure` no longer covers the trust, because the text changed, and Kai is unverified. A records the deed of appointment, a new verification of `Structure`, Kai's passport and its verification, and submits. Kai is screened on that submit. Riley approves. The submission approved two years ago still holds the three parties it was approved with. The trustee company is now a former party: the earlier submission still holds it, the evidence read lists it as former, and the record asks nothing of it.

**A company with a nominee.** Example Joinery Limited has one director, Lee Carter, who holds 60 % of the shares. The other 40 % are held by Morgan Reid, who holds them for Lee's brother, Drew Carter.

| Party | Positions | Beneficial owner | Under due diligence |
| --- | --- | --- | --- |
| Example Joinery Limited | — (the Customer) | — | Yes |
| Lee Carter | `Director`, `Shareholder` | `Ownership`, `Control` | Yes; also acts on behalf and holds the login |
| Morgan Reid | `NomineeShareholder` | — | No: a name is asked for |
| Drew Carter | none | `Ownership`, with the note "40 % through Morgan Reid, who holds for him" | Yes |

The record lists `Circumstance` under `missing` until its enhanced part names `NomineeArrangement` (R26). The tax profile of this Customer takes the rate 28, 33 or 39, and with none chosen the interest run withholds 28 % (R37).

**A person with an attorney.** Jordan Lee, the individual Customer of [due-diligence-records.md](due-diligence-records.md) §1.1, gives their daughter an enduring power of attorney. A starts a new submission and adds the daughter as a related party with `"actsOnBehalf": true` and the authority "Enduring power of attorney of 3 March 2028, in effect". Her name, date of birth and authority are verified, and she is screened on submit. The kind stays `Individual`, and the login stays Jordan's unless the record says that she holds it.

What the example shows:

- **The trust is the Customer.** Not its trustees: they are parties of its record (regulation 5E of the Definitions Regulations).
- **A person is a party once, with everything they are.** Robin is trustee, settlor, beneficial owner and the one who acts. One set of particulars and one passport serve all four.
- **Not everyone is asked for the same.** The trustee company and the nominee give a name. A beneficial owner gives what the Customer of KY1 gives.
- **A change of the people is a new submission**, which a second person approves, as a change of address is since KY3.

---

## 2. Scope

**In**

- Domain: the kinds `Company` and `Trust`; a party of the kind `Entity` and of the role `Related`; `EntityParticulars`; the positions, the beneficial ownership and the authority of a related party; the parties of a submission; what is missing by kind and by party; the two circumstances and the statement of R27; a verification of `Structure` and of `Authority`; five document types; the RWT rates by kind of holder.
- Application: the write and the reads of the record, the evidence commands, the submit, the screening requests, the review check, the tax profile and the FIF report request, changed. No new use case.
- Database: one script.
- HTTP: no new route. The routes of §8 change in what they take and return.
- Tests: §10, with the cross-tenant 404 on a party of another Tenant's record.

**Out**

- A page in the Adviser Portal or the Customer Portal. A portal spec follows (§9).
- Any other kind of holder: a partnership, a limited partnership, an incorporated society, a co-operative, a charity that is no trust, an estate, a government body. None has a kind, and the write refuses every other name (R4).
- Joint holders, and a household: [function-plan.md](../function-plan.md) §7. Two people who hold together are not a kind here (R4).
- Simplified due diligence, for a listed company or a public body among others. `Simplified` stays a reserved name (R7).
- Working out who the beneficial owners are: a share of ownership as a number, a sum over layers, a tree of entities, a check against a register (R12, R22).
- A person or an entity that is entered once for several Customers (R11).
- A register of companies or of trusts behind a port. The platform looks nothing up.
- Reduced verification steps of the Identity Verification Code of Practice as a rule of the platform. The platform checks no pathway (R31).
- The tax of a holder that is not one person, beyond two rules: the RWT rates of a company (R37) and the refusal of the FIF report (R39). Out: a trustee's or a company's income tax, the FIF rules as they apply to a company or a trust, RWT-exempt status, a Māori authority, a testamentary trust told apart from another trust, and the words of the Income Summary Report for a holder that is not one person.
- Tax self-certification of an entity and of its controlling persons: KY13.
- A new kind of review reason. A change of the people behind a Customer comes in a new submission (R35).
- An indicator for the kind of holder or for a beneficial owner abroad (R36).
- The kind of holder on the Customer item and list, and a filter by it (R45).
- A login of its own for a related party, and a second login for a Customer: [function-plan.md](../function-plan.md) §0. A party has no login.
- A notice to a related person that the firm holds their particulars (Privacy Act 2020, principle 3A). It is the firm's (§11, "Found while writing").
- A write by the Customer: KY12.
- The end of retention: KY16.

---

## 3. Stories

1. As an Adviser I record a family trust as a Customer: what it is, its trustees, its settlors, its beneficiaries and who controls it.
2. As an Adviser I record a company as a Customer: its number, its directors, who owns it and who acts for it.
3. As an Adviser I record once a person who is trustee, settlor and beneficial owner, with one passport.
4. As an Adviser I see for each party what the record still needs of that party, and why a trustee company needs only a name.
5. As an Adviser I record the daughter who acts for an elderly Customer, and the document that lets her.
6. As a TenantAdmin I approve a trust knowing that each beneficial owner was verified and screened, and that the firm said why it is a trust it need not look at more closely.
7. As a TenantAdmin I cannot approve a trust or a company with a nominee at the standard level.
8. As a TenantAdmin I read, years later, which people were behind a Customer on the day it was approved.
9. As the person who holds the login of a trust I read what the firm holds about the trust and about me, and the names of the others.
10. As an Adviser I choose the RWT rate of a company from the rates a company may choose.
11. As the firm I know that the platform found no beneficial owner by itself and says of nobody that they are one.
12. As the author of the next items I find parties to print in the file and the register (KY11), and a count of trusts.

---

## 4. Rules

### 4.1 Access

| ID | Rule |
| --- | --- |
| R1 | **Access.** No new permission and no new route. Every route keeps the policy it has: the record, its evidence and its submissions take `customers.manage` (TenantAdmin) or `customers.manage-own` (Adviser), with the scope of every `/users/customers` route (customers R17); a decision takes `due-diligence.approve`, at the enhanced level also `due-diligence.approve-enhanced`; a screening and a hit take `due-diligence.screen`. Missing or dead Bearer → 401, never 302. A Customer of another Tenant, a Customer who is not assigned to the calling Adviser, and a party, a document or a verification that does not belong to the Customer in the path → 404, not 403. The particulars of a related party are read by whoever reads the Customer today (roadmap Q9, first level). |
| R2 | **Who does what.** The Adviser of the Customer or a TenantAdmin writes the kind of holder, the parties and what each is to the Customer, records their evidence and submits. A TenantAdmin other than the submitter decides. A related party writes nothing and reads nothing: it has no login (R5). The Customer reads R44. |
| R3 | **Records from before.** Nothing is back-filled. Every record that exists is `Individual` with one party, and reads and is written as before: a body with one party of the role `Customer` and a `person` is the body of today. A Customer with no record reads as the empty item of due-diligence-records R21. A Disabled Customer's record is written as an Active one's. |

### 4.2 The kind of holder

| ID | Rule |
| --- | --- |
| R4 | **Three kinds.** Changes due-diligence-records R5. `holderKind` is `Individual`, `Company` or `Trust`. `Individual`: one person. `Company`: a company, incorporated in New Zealand or elsewhere. `Trust`: an express trust; the trust is the Customer, and not its trustees (Definitions Regulations, regulation 5E). Any other value → 400 `errors.HolderKind`, `HolderKind must be Individual, Company or Trust.` No name is reserved. A partnership, a limited partnership, a society, an estate and two people who hold together have no kind: the platform does not take them as Customers until a spec opens one. A firm does not enter one under another kind's name; the platform cannot tell. |
| R5 | **Still one login.** A Customer of any kind is one `User` with one login (roadmap Q3; [function-plan.md](../function-plan.md) §0; customers R3). `Users.Name` stays the name the portals show and is not the legal name (due-diligence-records R26); for an entity a firm gives it the name it calls the Customer by. The email address and the login of an entity are those of one person who acts on its behalf, and the record says which party that is (R19). |
| R6 | **When the kind may change.** The write may send another `holderKind` than the stored one only while the record has no submission that is `Approved` or `Declined`, and its Customer party has no document, removed or not, no verification and no screening. Otherwise → 400 `errors.HolderKind`, `HolderKind cannot change once the record has a decision, or its customer party has evidence or a screening. A different holder is a different customer.` When it changes, the Customer party keeps its id and takes the kind the new value gives it (R8), and the body must be valid for the new kind. So every decided submission of a record has the kind the record has, and no submission keeps a kind of its own. |
| R7 | **No simplified level.** `Simplified` stays a reserved name of the level (due-diligence-enhanced R5). A company that the Act lists for simplified due diligence, such as a listed issuer or a State enterprise (section 18(2)), is recorded as any company and prepared at the standard level. |

### 4.3 Parties

| ID | Rule |
| --- | --- |
| R8 | **Party.** Changes due-diligence-records R7. A party is a person or an entity that a record is about. Its `kind` is `Person` or `Entity`. Its `role` is `Customer` or `Related`. Every record has exactly one party of the role `Customer`: of the kind `Person` for `Individual`, and of the kind `Entity` for `Company` and `Trust`. Every other party is a **related party**: a person or an entity behind the Customer or acting for it. A party keeps its role and, the Customer party under R6 apart, its kind for as long as it exists. A person has the particulars of due-diligence-records §4.3; an entity has those of §4.4. |
| R9 | **The parties of a submission.** A party is **in** a submission when the submission holds it: the Customer party is in every one, and a related party in those whose content names it. The write (R40) says which: an entry with the `id` of a related party of the record keeps that party in; an entry without an `id` adds a new party, which gets a PublicId; a related party that the body leaves out is in the submission no longer. A discarded submission holds the Customer party alone. A party of the record that is not in the current submission is a **former party**: it keeps its evidence, the submissions that held it still hold it (R34), and it may be named again by its id. A party that is left in no submission at all, and has no document, removed or not, no verification and no screening, is deleted by that write: it was a line of a working paper (due-diligence-records R30). Where the specs before this one say "each party of the record" or "of the submission", they mean the parties in that submission. |
| R10 | **How many.** A submission holds at most 30 parties, the Customer party among them. The thirty-first → 400 `errors.Parties`, `A record holds at most 30 parties.` A customer with more people behind it than that is described in `structure` (R13), and its beneficiaries by class (R14). |
| R11 | **Once per record.** A party belongs to one record. A person who is a Customer and also a trustee of a trust that is a Customer is two parties of two records, each with its own particulars and its own evidence. The platform does not link them. Where the same document number is recorded under two Customers, the evidence read says so (due-diligence-evidence R30). The Act does not ask a firm to verify again what it verified before (section 11(4)): a firm that relies on its earlier verification records one here with the method `Other` and a note that says so. |
| R12 | **Flat.** Every party of a record is related to the Customer of that record, and to no other party. A company that owns the Customer is a related party of the kind `Entity`; a person who owns that company is a related party of the kind `Person`, with `beneficialOwner` and a note that says how (R17, R20). The platform holds no tree and no share of ownership, and adds nothing up. |

### 4.4 Entity particulars

Each may be `null`, which means "not provided yet". A string that is empty after trimming is stored as `null`.

| ID | Rule |
| --- | --- |
| R13 | **Entity particulars.** `entity` on a party of the kind `Entity`: `legalName`, the full legal name, trimmed, 1 to 200 characters, stored as typed. `legalForm`: what the entity is in law, in words ("New Zealand limited company", "Discretionary family trust"), 1 to 200 characters. `country`: the country whose law it was formed under, a code of `Countries`, stored upper case. `registrationNumber`: its number in the register of that country, such as a company number or a New Zealand Business Number, 1 to 50 characters; it is no personal information and is never masked. `formedOn`: the day it was incorporated or its deed was signed, as `yyyy-MM-dd`, from 1600-01-01 to the day after the current UTC day. `address`: its registered office or, when it has none, its address, in the shape of due-diligence-records R11. `structure`: its ownership and control structure and the powers that bind and regulate it, in words, 1 to 2,000 characters. A wrong value → 400 at its field (`errors.LegalName`, `errors.LegalForm`, `errors.Country`, `errors.RegistrationNumber`, `errors.FormedOn`, `errors.Lines`, `errors.Structure`). A read also returns `countryName`. |
| R14 | **A trust's beneficiaries and objects.** On the Customer party of a `Trust` the `entity` also takes `beneficiaryClasses`: a description of each class or type of beneficiary, in words, 1 to 2,000 characters; and `charitableObjects`: the objects of a charitable trust, 1 to 2,000 characters. On any other party → 400 `errors.BeneficiaryClasses` or `errors.CharitableObjects`. A beneficiary the firm names is a related party with the position `Beneficiary` (R16). The Act asks for the name and the date of birth of each beneficiary, or, for a discretionary trust, a charitable trust and a trust with more than 10 beneficiaries, for a description of each class, and for a charitable trust its objects (section 23(2)). Which of the two a trust needs is the firm's reading of the deed: the record takes either or both (R23). |
| R15 | **Nothing else.** The record holds no tax number of an entity, no share of ownership as a number, no list of assets and no annual figure. A firm whose programme asks for more writes it in `structure` or in the texts of the relationship. |

### 4.5 What a related party is to the Customer

These fields are on an entry of the role `Related` and belong to the party in a submission: they may differ from one submission to the next. On the Customer entry each → 400 `errors.Parties`.

| ID | Rule |
| --- | --- |
| R16 | **Positions.** `positions` is a list of none to four names, without a repeat: what the party is in or to the Customer. For a `Trust`: `Trustee`, `Settlor`, `Protector`, `Beneficiary`. For a `Company`: `Director`, `Shareholder`, `NomineeDirector`, `NomineeShareholder`. For an `Individual`: none. A name of another kind, an unknown name or a repeat → 400 `errors.Positions`, `Positions must name positions of this kind of holder, without a repeat.` `NomineeDirector` and `NomineeShareholder` say that the party carries out that role on the directions or instructions of another person (Requirements and Compliance Regulations, regulation 3); the regulations ask for the existence and the name of each (regulation 11(2)(d)). The person whose directions a nominee follows is a related party of their own, with `beneficialOwner`. |
| R17 | **Beneficial owner.** `beneficialOwner` is `null` or a list of one or two of `Ownership` and `Control`, without a repeat: the firm says that this person is a beneficial owner of the Customer, and on which basis. `Ownership`: the person owns more than 25 % of the Customer, directly or through others (the Act, section 5(1); Definitions Regulations, regulation 5). `Control`: the person has effective control of it, directly or through others. On a party of the kind `Entity` → 400 `errors.BeneficialOwner`, `A beneficial owner is a person.` Anything else → 400 `errors.BeneficialOwner`. On an `Individual` record it says that the Customer is not their own beneficial owner in the meaning of section 11(2), and who is. |
| R18 | **Acting on behalf.** `actsOnBehalf` is `true` or `false` (left out: `false`): the party is authorised, or says it is, to deal with the firm for the Customer: to give instructions, to sign, or to use the Customer's login. `authority`: on what authority, in words ("Trustee under the deed", "Enduring power of attorney of 3 March 2028", "Resolution of the directors of 1 May 2027"), trimmed, 1 to 500 characters, else 400 `errors.Authority`; with `actsOnBehalf` `false` → 400 `errors.Authority`, `Authority is given for a party that acts on behalf.` A party of either kind may act on behalf. When an entity acts for the Customer, the person who represents that entity is a related party of their own (the supervisor's guidance on acting on behalf, paragraph 9). |
| R19 | **Who holds the login.** `holdsLogin` is `true` or `false` (left out: `false`): the Customer's login is this person's. It is taken only on a party of the kind `Person` with `actsOnBehalf` `true`, and on at most one party of the body; else 400 `errors.HoldsLogin`, `HoldsLogin names one person who acts on behalf.` For a `Company` and a `Trust` the record lacks `LoginHolder` until a party has it (R23). For an `Individual`, the login is the Customer's own while no party has it. The platform cannot tell who types the password. The mark is the firm's statement, and it decides whose particulars the Customer's own read returns in full (R44). This is the roadmap's Q3. |
| R20 | **Note, and at least one thing.** `note`: what the party is to the Customer, in words: the share held, the layers between, why a trustee has no control. Trimmed, 1 to 1,000 characters, else 400 `errors.Note`. It is read by everyone who reads the record and never by the Customer; it is not the place for a suspicion (due-diligence-enhanced R8). A related party must be something to the Customer: an entry with no position, no `beneficialOwner` and `actsOnBehalf` `false` → 400 `errors.Parties`, `A related party needs a position, a beneficial ownership or an authority to act.` |
| R21 | **Under due diligence.** A party is **under due diligence** when it is the Customer party, a beneficial owner, or a party that acts on behalf. These are the persons the Act asks a firm to conduct due diligence on (section 11(1)). Every other related party is named because the law asks for its name or because it shows the structure: a settlor or a protector with no control, a director or a shareholder who is no beneficial owner, a nominee, a named beneficiary, a trustee company. The reads return `underDueDiligence` on each party. What the record asks of a party follows from this (R23, R24, R30, R32). |
| R22 | **What the platform does not work out.** It does not decide who is a beneficial owner, and it derives none from a position: a trustee is not marked by the platform, though the supervisor says that any trustee with a control element is one. It does not check that the positions fit a deed or a register, that every director or trustee was named, that a share is above 25 %, or that an authority is valid. It reads no document. A person of the firm judges that, under the firm's own programme (roadmap P1). The checks of this spec are of shape, and of whether the record holds what the law asks of the kind of holder and of each party. |

### 4.6 What is missing

| ID | Rule |
| --- | --- |
| R23 | **The record's list.** Changes due-diligence-records R18 and due-diligence-enhanced R16. `missing` lists what the current submission lacks, in this order; each name is listed for the kinds of holder shown. |

| Name | For | Listed when |
| --- | --- | --- |
| `FamilyName` | `Individual` | The Customer party has no family name |
| `DateOfBirth` | `Individual` | It has no date of birth |
| `LegalName` | `Company`, `Trust` | The Customer party has no `legalName` |
| `LegalForm` | `Company`, `Trust` | It has no `legalForm` |
| `Country` | `Company`, `Trust` | It has no `country` |
| `RegistrationNumber` | `Company` | It has no `registrationNumber` |
| `Address` | every kind | The Customer party has no address |
| `Structure` | `Company`, `Trust` | It has no `structure` |
| `Purpose` | every kind | The relationship has no purpose |
| `SourceOfWealth`, `SourceOfFunds` | every kind, at the enhanced level | The firm examines that source and its text is `null` (due-diligence-enhanced R16) |
| `Trustee` | `Trust` | No party has the position `Trustee` |
| `BeneficialOwner` | `Company`, `Trust` | No party is a beneficial owner |
| `Beneficiaries` | `Trust` | No party has the position `Beneficiary`, and `beneficiaryClasses` is `null` |
| `LoginHolder` | `Company`, `Trust` | No party holds the login (R19) |
| `Circumstance` | `Company`, `Trust` | R26 |
| `RelatedParty` | every kind | A related party has something missing (R24) |

| ID | Rule |
| --- | --- |
| R24 | **A related party's list.** Each entry of the role `Related` carries `missing`, in this order. `FamilyName`: a person with no family name. `LegalName`: an entity with no `legalName`. `DateOfBirth`: a person with no date of birth who is under due diligence or has the position `Beneficiary`. `Address`: a party under due diligence with no address. `Authority`: a party that acts on behalf with no `authority`. So a party that is not under due diligence is asked for its name, and a named beneficiary for a name and a date of birth, which is what section 23(2)(a) asks. A date of birth and an address may be written for any person; the record asks for them only here. The supervisor does not consider the date of birth of a settlor or a protector necessary when that person is no beneficial owner. |

For an `Individual` with no related party the list is the one of today. A Customer with no record lacks `FamilyName`, `DateOfBirth`, `Address` and `Purpose`, as today. A record is **complete** when the list is empty, and only a ready record is submitted (due-diligence-decision R7, R9). Complete does not mean that every person behind the Customer was found (R22).

### 4.7 The enhanced level of a company or a trust

| ID | Rule |
| --- | --- |
| R25 | **Two circumstances open.** Changes due-diligence-enhanced R7. `circumstances` is a list of one to six names. `PersonalAssetVehicle`: the Customer is a trust or another vehicle for holding personal assets (the Act, section 22(1)(a)(i)); taken for a `Trust` and a `Company`. `NomineeArrangement`: the Customer is a company with a nominee shareholder, with shares in bearer form, or with a nominee director (section 22(1)(a)(iii); regulation 12); taken for a `Company`. For another kind of holder → 400 `errors.Circumstances`, `Circumstances names a circumstance this kind of holder cannot have.` The reserved name `Trust` of that rule is replaced by `PersonalAssetVehicle`, because the law's words cover a company too; `NomineeArrangement` keeps its name. No name is reserved after this. |
| R26 | **What the kind and the parties require.** Extends due-diligence-enhanced R14 and R28: a third and a fourth thing require the enhanced level. A `Trust` lacks `Circumstance` until its enhanced part names `PersonalAssetVehicle`. A `Company` with a party in the position `NomineeDirector` or `NomineeShareholder` lacks `Circumstance` until its enhanced part names `NomineeArrangement`. So neither is ready, submitted or approved at the standard level. The platform does not look for shares in bearer form, and does not judge that a company is a vehicle for holding personal assets: a person states those circumstances. The first of the two is a rule of law of today, not a setting: the Act asks for enhanced due diligence on every trust. The bill of the roadmap's S21 would end that; this rule is read again if it passes (§11). |
| R27 | **Satisfied without verification.** `enhanced` takes one more field, `riskMitigated`: `null`, or why the firm is satisfied that the risks are mitigated by the standard due diligence and by the information of the enhanced level, without verifying the address and the source. Trimmed, 1 to 1,000 characters. It is taken only when `holderKind` is `Trust` and `circumstances` names `PersonalAssetVehicle` and nothing else; else 400 `errors.RiskMitigated`, `RiskMitigated is taken for a trust whose only circumstance is PersonalAssetVehicle.` While it is set, the enhanced level asks for no verification of an address and of no source, on any party (R30). The source texts are still stated: `missing` lists them as before, and `examines` is still required. This is the exception of section 24(4) of the Act, in force since 19 May 2026. The supervisor reads it as not open to a trust with a further circumstance, and asks that the reasoning is recorded; the text is that record. It is read by everyone who reads the record and never by the Customer, is copied into a new submission and is kept with a decision. |

### 4.8 Evidence of an entity and of a related party

| ID | Rule |
| --- | --- |
| R28 | **Five more document types.** Changes due-diligence-evidence R8 and R9. A document of a party may also be of one of these types, the **entity documents**: `TrustDeed` (a trust deed, or a deed of appointment, retirement or variation); `RegisterExtract` (a certificate or an extract of a register of companies or of another public register); `Constitution` (the constitution of a company, a shareholders' agreement or the like); `OwnershipDocument` (a share register, a structure chart, or a written statement of the entity or of a professional who acts for it about its owners, its controllers or its nominees); `AuthorityDocument` (a power of attorney, a resolution, an authority to act form or a court order that shows a person's authority). A document item of one of them carries `"group": "Entity"`. Its fields are those of a supporting document: `description` is required, `number` is refused (400 `errors.Number`, `An entity document takes no number.`), `issuingCountry` may be `null`, and the dates and the certification are optional. A document may be recorded on a party of either kind, in or not in the current submission, and every other rule of a document holds as it is: written once, at most 20 for a party, copies in the document store, removed only while no verification rests on it, each download recorded (due-diligence-evidence R7, R13 to R20, R34). The platform does not check that a document fits the party it is recorded on. |
| R29 | **A verification of an entity, and of an authority.** Changes due-diligence-evidence R22 and R23. A verification may be recorded on a party of either kind that is in the current submission. `verifies` gains two names, so the list has one to seven. `Structure`: on a party of the kind `Entity` only; the platform copies `legalForm`, `country`, `formedOn` and `structure`, and `structure` must be filled. `Authority`: on a party that acts on behalf; the platform copies `authority`, which must be filled. `Name` on an entity copies `legalName` and `registrationNumber`, and `legalName` must be filled. `DateOfBirth` on an entity, `Structure` on a person, `Authority` on a party that does not act on behalf, and a name of something that is not filled → 400 `errors.Verifies`, with the messages of that rule. `SourceOfWealth` and `SourceOfFunds` stay on the Customer party, of either kind. `note` is also required when `verifies` names `Structure`: it says what the documents showed about who owns and controls the entity. The four methods and their rules do not change. A verification **covers** `Structure` or `Authority` while it is in force and what it kept equals what the party holds now, character for character, a missing field equal to a missing one (due-diligence-evidence R28): a change of `structure`, also of one letter, ends the cover. A fifth method, `Reliance`, takes the same rules: a name, a structure and an authority may be verified by reliance on another firm, with the note for a structure ([due-diligence-reliance.md](due-diligence-reliance.md) R13, R14; accepted and landed 2026-12-17). |
| R30 | **What a level asks to be verified.** Changes due-diligence-enhanced R17. `unverified` on a party lists, in the order `Name`, `DateOfBirth`, `Address`, `SourceOfWealth`, `SourceOfFunds`, `Structure`, `Authority`, what the level of the current submission asks of that party and no verification covers: |

| Party | Every level | The enhanced level also |
| --- | --- | --- |
| The Customer, a person | `Name`, `DateOfBirth` | `Address`; each examined source |
| The Customer, an entity | `Name`, `Structure` | `Address`; each examined source |
| A related person under due diligence | `Name`, `DateOfBirth`; `Authority` when the person acts on behalf | `Address` |
| A related entity that acts on behalf | `Name`, `Authority` | `Address` |
| Any other related party | nothing | nothing |

While `riskMitigated` is set (R27), the right-hand column is empty for every party. A verification of something the level does not ask for may still be recorded (due-diligence-enhanced R26). A former party has an empty list.

| ID | Rule |
| --- | --- |
| R31 | **How far a step goes is the firm's.** The Act asks for reasonable steps "according to the level of risk involved" for a beneficial owner and for a person acting on behalf (section 16(1)(b) and (c)), and the regulations for the legal form, the structure and the powers of an entity (regulations 11(3) and 11A(3)). The Identity Verification Code of Practice 2026 lets a firm take reduced steps for such a person when the customer is rated low or medium and has two or more beneficial owners (its Part 2). The platform asks that a step was recorded for each thing of R30, and checks no pathway and no reduced step (due-diligence-evidence R6): a reduced step is a verification with the method the person names and, for `Other`, a note. An identity check may be asked for of any party of the kind `Person` in the current submission whose family name and date of birth the record holds, under due diligence or not; an entity is not checked ([due-diligence-identity-checks.md](due-diligence-identity-checks.md) R9, R13; accepted 2026-12-16, landed 2026-12-16). |

### 4.9 Screening, the decision, the review and the gate

| ID | Rule |
| --- | --- |
| R32 | **Who is screened.** Changes due-diligence-screening R11, R13, R16, R34 and R41. On submit and on the repeat, a screening is asked for of each party of the kind `Person` that is **under due diligence** in the submission, and of no other. A record is **screened** when each of those is. So an approval waits for the answers of the Customer, when a person, of each beneficial owner and of each person who acts on behalf: the Act asks whether "the customer or any beneficial owner" is a politically exposed person (section 26(1)). `screening.state` on the staff read is worked out over the same parties. A TenantAdmin may ask for a screening of any party of the kind `Person` that is in the current submission and has a family name and a date of birth, and may record an own search for it, as today (R12 and R15 there). The screening read lists the parties of the kind `Person` that are in the current submission, each with `underDueDiligence` (R42 there). An entity is not screened (R9 there). A former party is not screened; its screenings and its hits stay. |
| R33 | **A hit on any party.** The rules of a hit hold for every party as they are written. A hit that is not decided holds the approval while its party is in the current submission, whether or not the party is under due diligence (due-diligence-screening R33). A match as a politically exposed person on a party in the current submission asks for the enhanced level with that circumstance (R35 there). A match on a sanctions list sets a restriction on the Customer (R36 there). A hit of a former party holds nothing and asks for nothing; it stays on the list of hits. |
| R34 | **What a decision keeps.** Extends due-diligence-decision R9, R11, R12 and R20. A submit keeps, for each party in the submission, the verifications in force that cover something R30 asks of it. A decided submission keeps its parties as they were: who was in it, the particulars of each, and the positions, the beneficial ownership, the authority, the mark of the login and the note of each. A new submission copies them all. A discard clears them: the related parties leave the discarded submission, and R9 decides whether each stays on the record. The kind of holder is the record's (R6). |
| R35 | **The review.** No kind of review reason is added: a new party, a party that leaves and a party that becomes something else each come in a new submission, which a second person approves (due-diligence-review R17). A person who learns of such a change raises a reason by hand (R16 there). One rule changes, due-diligence-review R12: for a Customer whose approved submission is of a `Company` or a `Trust`, the name that a nominated bank account's `accountName` must hold is the `legalName` of the Customer party; for a `Trust` the family name of a party with the position `Trustee` in that submission will do as well, because the bank account of a trust is often in its trustees' names. `ScreeningMatch` and `EvidenceWithdrawn` read every party of the approved submission, as they are written. |
| R36 | **The gate, the restriction and the indicators do not change.** A Custodial account is opened or reopened for a Customer whose record is `Approved`, whatever its kind (due-diligence-decision R26, R27). A restriction is set on the Customer. The indicator `AddressOverseas` reads the address of the Customer party, which for an entity is its registered office. No indicator is added: the kind of holder is on the record, and R26 asks for what it requires. |

### 4.10 The tax profile

| ID | Rule |
| --- | --- |
| R37 | **The RWT rates of a company.** Changes interest-run R2, R3 and R4. The rates a Customer may choose, and the rate when none is chosen, follow the kind of holder of the Customer's due diligence record. `Company`: `28`, `33` or `39`; with none chosen and the IRD number held, 28 %. `Individual`, `Trust` and a Customer with no record: the five rates and the 33 % of today. Without the IRD number: 45 % for every kind. NRWT for an `Overseas` Customer does not change, and neither does the RWT on a dividend, which is one rate for everyone (dividends R33). The rates are constants in Domain (`WithholdingRates`). Source, read 2026-12-15: Inland Revenue, "Using the right resident withholding tax rate" (`ird.govt.nz/rwt-rate`, last updated 23 Sep 2026): a company that has given its IRD number and its company status "may use either the 28%, 33% or 39% rate. If you do not choose a RWT rate, tax will be deducted at a rate of 28%"; trustees "may use the 17.5%, 30%, 33% or 39% rate", and the trustee of a testamentary trust also 10.5 %. The platform cannot tell a testamentary trust from another, so a `Trust` may choose any of the five, and whether 10.5 % is right is the firm's. |
| R38 | **The two writes agree.** `PUT /users/customers/{customerId}/tax-profile` with a rate that the Customer's kind of holder cannot choose → 400 `errors.RwtRatePercent`, `RwtRatePercent must be 28, 33 or 39 for a company.` or the message of today. A write of the record that sets a `holderKind` whose rates do not hold the stored `rwtRatePercent` → 400 `errors.HolderKind`, `The tax profile has an RWT rate this kind of holder cannot choose. Change the tax profile first.` So the stored rate is always one of the kind's, and the interest run reads the kind only for the rate when none is chosen. The two tax profile reads gain `rwtRates`: the rates this Customer may choose, lowest first. The kind changes only before a decision (R6), so the second refusal is met while a record is first prepared. |
| R39 | **No FIF report for a company or a trust.** Changes fif-report R8. After its check of the tax residency, the request of the report `customer-fif` reads the kind of holder of the Customer's due diligence record. `Company` or `Trust` → 400 `errors.customerId`, `A FIF report is made for a customer who is one person.` The generator reads it again; then the execution is `Failed` and no file is written. A Customer with no record is reported as today. The report's threshold test and its choice between two methods are the rules of a natural person (fif-roadmap §2), and most of them do not hold for a company or for most trusts. The tax year read behind it answers as before, as it does for an `Overseas` Customer (tax-cost-threshold R2, fif-income R2), and the Income Summary Report is made as before: it lists what was paid and what was taken, which does not depend on the kind. |

### 4.11 The write and the reads

| ID | Rule |
| --- | --- |
| R40 | **The write.** Changes due-diligence-records R22. `PUT /users/customers/{customerId}/due-diligence` takes `parties` with 1 to 30 entries. Exactly one has `"role": "Customer"`; every other has `"role": "Related"`. Each entry carries exactly one of `person` and `entity`: the Customer entry `person` for `Individual` and `entity` for the other kinds. An entry may carry `id`: on the Customer entry the stored id of the Customer party; on a related entry the id of a related party of this record, in a submission or former, of the kind its object gives. An id that is none of these, or one that two entries carry → 400 `errors.Parties`. A related entry takes the fields of §4.5, and the Customer entry of a `Trust` those of R14. `enhanced` takes `riskMitigated` (R27). A field that is left out is read as `null`, `false` or an empty list, so the write still replaces everything: a related party that the body does not carry leaves the submission (R9). Any other shape → 400 `errors.Parties`, `Parties must hold the customer once, and each party as a person or an entity.` The row version, the refusal outside preparation and the unknown fields are as today. The write changes no evidence: a document, a verification and a screening stay with their party. |
| R41 | **The staff read.** Changes due-diligence-records R20. `GET /users/customers/{customerId}/due-diligence` returns every party in the current submission, the Customer party first and then the related parties in the order they were added to the record. Each entry has `id`, `kind`, `role`, `person` or `entity`, `underDueDiligence` and `unverified`; a related entry also has `positions`, `beneficialOwner`, `actsOnBehalf`, `authority`, `holdsLogin`, `note` and `missing`. `enhanced` carries `riskMitigated`. `missing` takes the names of R23. Everything else of the read is as today. |
| R42 | **The submissions.** `GET …/due-diligence/submissions/{number}` returns the parties that were in that submission, each as R41 gives it without `unverified`, `missing` and `underDueDiligence`. A discarded submission returns the Customer party alone, with empty particulars. |
| R43 | **The evidence read.** Changes due-diligence-evidence R31. `GET …/due-diligence/evidence` returns one entry for each party of the record, the former ones too, each with `former` (`true` or `false`) and, for a party that is in the current submission, `underDueDiligence`. A former party is returned so that its documents can be read and removed; its `unverified` is empty, and no verification is recorded on it (400 `errors.Party`, `The party is not in the current submission.`). `verified` on a verification gains `legalName`, `registrationNumber`, `legalForm`, `country`, `countryName`, `formedOn`, `structure` and `authority`: what it kept, `null` for what it did not verify. `verifies` and `unverified` take the names of R29 and R30, and a document its `group`. An entry of a former party also carries `name`: the name of the party in the latest submission that holds it, the first, middle and family names of a person with one space between them or the legal name of an entity, as the due diligence file prints a former party (due-diligence-file-and-register R25). It is left out when no submission holds the party, or when it has no name there, and a page reads it as `null`. An entry of a party in the current submission carries no `name`: the staff read has its particulars ([adviser-portal-due-diligence-entities.md](../adviser-portal/adviser-portal-due-diligence-entities.md) S1; accepted 2026-12-18). |
| R44 | **The Customer's own read.** Changes due-diligence-records R24 and due-diligence-evidence R35. `GET /users/me/due-diligence` returns `holderKind`, `status`, `missing`, `updatedAt` and `parties`. The Customer party: `kind`, `role`, and `person` or `entity`; `entity` without `structure`, which is written by the firm. A related party: `kind`, `role`, `positions`, `beneficialOwner`, `actsOnBehalf`, `holdsLogin`, and of its particulars the names alone: `firstName`, `middleNames` and `familyName` of a person, `legalName` of an entity. The related party that holds the login is returned with its `person` in full. Each party entry has `unverified`, with only the names `Name`, `DateOfBirth`, `Structure` and `Authority`, and `documents`, the type and the time of each document of the groups `Identity` and `Entity`; a related entry has `missing`. The record's `missing` leaves out `SourceOfWealth`, `SourceOfFunds` and `Circumstance`. Nothing else reaches the Customer: no `note`, no `authority` text, no `structure`, no date of birth and no address of another person, no level, no `riskMitigated`, no supporting document, no screening and no review. A record of the kind `Individual` with no related party reads exactly as today. The person who holds the login of a trust reads who the firm says is behind it, and the private particulars of nobody but themself (roadmap P5, P8). |
| R45 | **The Customer item and list do not change.** `dueDiligence` on a Customer item stays as it is, and carries no kind of holder. |

### 4.12 What never leaves, and what stays

| ID | Rule |
| --- | --- |
| R46 | **Nowhere else, and not in a log.** The particulars of a related party, the entity particulars, a position, a note, an authority and the text of R27 are returned by the routes of §8 and by nothing else: no list, no report, no export, no item of another resource. No domain event and no outbox event is raised. What leaves the platform is the call of a screening, with the name and the date of birth of a person and nothing else (due-diligence-screening R18). No log line, validation message or problem detail carries a value of this spec; the commands are the classes of the earlier slices, whose `ToString()` prints no value ([known issue](../known-issues/request-log-prints-record-requests.md)). A test proves it for the new fields. Two documents print them since: the due diligence file of a Customer, for a holder of `due-diligence.file`, with every party of every submission; and the Due Diligence Register, with the kind of holder, the legal name and the country of the address of the Customer party, and a mark for a trust ([due-diligence-file-and-register.md](due-diligence-file-and-register.md) R38, R53; accepted 2026-12-16, landed 2026-12-17). A third document since, the reliance file, prints the parties of the approved submission with their particulars, their positions, their beneficial ownership and their authority, and no note ([due-diligence-reliance.md](due-diligence-reliance.md) R25, R26; accepted and landed 2026-12-17). |
| R47 | **What stays.** A decided submission keeps its parties for ever. A former party and its evidence are never deleted by a date. The records of how a firm identified a customer, its beneficial owners and the people who act for it are kept for at least 5 years after the business relationship ends (the Act, sections 50 and 51, as the earlier specs read them); this slice deletes nothing by a date, and the end of that time is KY16. The one deletion of this spec is R9: a party that was typed and taken out again before anything was recorded for it. Since then the day through which the records of a Customer who has left are kept is shown, as the keep-until day; nothing is removed on it, and the removal is still KY16 ([due-diligence-file-and-register.md](due-diligence-file-and-register.md) R9, R56; accepted 2026-12-16, landed 2026-12-17). |

Policies added: none.

---

## 5. Domain

| Type | Kind | Notes |
| --- | --- | --- |
| `HolderKind` | enum (changed) | Add `Company = 1`, `Trust = 2`. No reserved name |
| `PartyKind` | enum (changed) | Add `Entity = 1` |
| `PartyRole` | enum (changed) | Add `Related = 1` |
| `PartyPosition` | enum (new) | `Trustee`, `Settlor`, `Protector`, `Beneficiary`, `Director`, `Shareholder`, `NomineeDirector`, `NomineeShareholder`. `Of(HolderKind)` gives the four of a kind (R16) |
| `BeneficialOwnershipBasis` | enum (new) | `Ownership`, `Control` |
| `EntityParticulars` | value object (new) | `LegalName`, `LegalForm`, `Country`, `RegistrationNumber`, `FormedOn` (`DateOnly?`), `Address?`, `Structure`, `BeneficiaryClasses`, `CharitableObjects`. Holds R13 and R14 |
| `PartyStanding` | value object (new) | What a related party is to the Customer: `Positions`, `BeneficialOwner`, `ActsOnBehalf`, `Authority`, `HoldsLogin`, `Note`. Holds R16 to R20. `UnderDueDiligence` is R21 |
| `DueDiligenceSubmissionParty` | entity (new), child of a submission | The party, its `PartyStanding`. One per party in the submission, the Customer party included, whose standing is empty |
| `DueDiligenceEntityParticulars` | entity (new), child of a submission | The `EntityParticulars` of a party of the kind `Entity` in a submission, as `DueDiligencePersonParticulars` holds a person's |
| `DueDiligenceRecord` | aggregate (changed) | `Prepare` takes the kind and every party of the body, adds, keeps and drops related parties (R9), and refuses a change of kind that R6 does not allow; whether the Customer party has evidence or a screening is given to it by the handler. `Missing()` is R23; `MissingOf(party)` is R24. `AsksFor(party)` is R30. `PartiesIn(submission)`, `FormerParties`. `StartSubmission` copies the parties and their standing; `Discard` clears them |
| `DueDiligenceItem` | enum (changed) | Add `LegalName`, `LegalForm`, `Country`, `RegistrationNumber`, `Structure`, `Trustee`, `BeneficialOwner`, `Beneficiaries`, `LoginHolder`, `Circumstance`, `RelatedParty`, `Authority`. The order of a read is that of R23 and R24, not that of the values |
| `EnhancedCircumstance` | enum (changed) | Add `PersonalAssetVehicle = 4`, `NomineeArrangement = 5`. `AllowedFor(HolderKind)` is R25 |
| `EnhancedDueDiligence` | value object (changed) | Gains `RiskMitigated`. Holds R27 |
| `IdentityDocumentType` | enum (changed) | Add the five names of R28, values 18 to 22. `Group` gives `Entity` for them |
| `VerifiedParticular` | enum (changed) | Add `Structure = 5`, `Authority = 6` |
| `IdentityVerification` | aggregate (changed) | May be of a party of the kind `Entity`; keeps a legal name and a registration number for `Name` on an entity, the four values of `Structure`, and the text of `Authority`. `Covers(…)` is R29 |
| `WithholdingRates` | constants (changed) | The rates and the default of a `Company` (R37). `RatesFor(HolderKind?)` |
| `DueDiligenceScreening`, `DueDiligenceReviewReason`, `CustomerRestriction` | — | Unchanged. The handlers that write them read the parties under due diligence (R32) and the legal name (R35) |

Invariants:

- A record has exactly one party of the role `Customer`, of the kind its kind of holder gives.
- A submission holds the Customer party and at most 29 related parties, each once.
- A related party in a submission has a position, a beneficial ownership or an authority to act. Its positions are of the record's kind of holder.
- A beneficial owner and the holder of the login are of the kind `Person`. At most one party of a submission holds the login, and it acts on behalf.
- An authority text is held only by a party that acts on behalf.
- `RiskMitigated` is held only by the enhanced part of a `Trust` whose one circumstance is `PersonalAssetVehicle`.
- A verification keeps a family name or a legal name when it verifies `Name`, never both; the four values of the structure exactly when it verifies `Structure`; an authority exactly when it verifies `Authority`.
- `Missing()`, `MissingOf` and `AsksFor` depend on the current submission and on nothing else: no clock, no store.

Domain events:

- None.

Update [domain-model.md](../domain-model.md) in the same change.

---

## 6. Database

| Table | Change | Index / FK |
| --- | --- | --- |
| `DueDiligenceRecords` | alter | Replace the CHECK on `HolderKind` by `HolderKind` 0 to 2 |
| `DueDiligenceParties` | alter | Replace the CHECKs by `Kind` 0 or 1 and `Role` 0 or 1. The unique filtered index `(RecordId) WHERE Role = 0` stays. Index `(RecordId)` |
| `DueDiligenceSubmissionParties` | add. `SubmissionId`, `PartyId`, `TenantId`; `PositionTrustee`, `PositionSettlor`, `PositionProtector`, `PositionBeneficiary`, `PositionDirector`, `PositionShareholder`, `PositionNomineeDirector`, `PositionNomineeShareholder`, `OwnerByOwnership`, `OwnerByControl`, `ActsOnBehalf`, `HoldsLogin`, each `bit NOT NULL` with the default 0; `Authority nvarchar(500) NULL`; `Note nvarchar(1000) NULL`. One row for each row of `DueDiligencePersonParticulars` that exists, with every bit 0 | PK `(SubmissionId, PartyId)`. FK `(TenantId, SubmissionId)` → `DueDiligenceSubmissions`; `(TenantId, PartyId)` → `DueDiligenceParties`. Index `(PartyId)`. Unique filtered `(SubmissionId) WHERE HoldsLogin = 1`. CHECK `Authority` only when `ActsOnBehalf = 1`; CHECK `HoldsLogin = 1` only when `ActsOnBehalf = 1` |
| `DueDiligenceEntityParticulars` | add. `SubmissionId`, `PartyId`, `TenantId`, `LegalName nvarchar(200) NULL`, `LegalForm nvarchar(200) NULL`, `Country char(2) NULL`, `RegistrationNumber nvarchar(50) NULL`, `FormedOn date NULL`, `AddressLine1` to `AddressLine4 nvarchar(100) NULL`, `AddressCountry char(2) NULL`, `Structure nvarchar(2000) NULL`, `BeneficiaryClasses nvarchar(2000) NULL`, `CharitableObjects nvarchar(2000) NULL` | PK `(SubmissionId, PartyId)`. FK `(TenantId, SubmissionId)` → `DueDiligenceSubmissions`; `(TenantId, PartyId)` → `DueDiligenceParties`; `(SubmissionId, PartyId)` → `DueDiligenceSubmissionParties`. Index `(PartyId)`. CHECK `FormedOn >= '1600-01-01'`; CHECK `AddressCountry` and `AddressLine1` both set or both null; CHECK a later address line only when the line before it is set |
| `DueDiligencePersonParticulars` | alter | Add FK `(SubmissionId, PartyId)` → `DueDiligenceSubmissionParties` |
| `DueDiligenceSubmissions` | alter. Add `CircumstancePersonalAssetVehicle` and `CircumstanceNomineeArrangement`, each `bit NOT NULL` with the default 0; `RiskMitigated nvarchar(1000) NULL` | Replace the CHECK of the enhanced part: `EnhancedReason` set with at least one of the six circumstance bits and at least one examines bit, or null with all bits 0. CHECK `RiskMitigated` only when `CircumstancePersonalAssetVehicle = 1` and the other five circumstance bits are 0 |
| `DueDiligenceVerifications` | alter. Add `VerifiesStructure` and `VerifiesAuthority`, each `bit NOT NULL` with the default 0; `LegalName nvarchar(200) NULL`, `RegistrationNumber nvarchar(50) NULL`, `LegalForm nvarchar(200) NULL`, `Country char(2) NULL`, `FormedOn date NULL`, `Structure nvarchar(2000) NULL`, `Authority nvarchar(500) NULL` | Replace the FK `(SubmissionId, PartyId)` → `DueDiligencePersonParticulars` by one → `DueDiligenceSubmissionParties`. Replace the CHECK of what is verified by at least one of the seven bits. Replace the CHECK of the name: with `VerifiesName = 1` exactly one of `FamilyName` and `LegalName` is set, and with 0 the three name columns, `LegalName` and `RegistrationNumber` are null. CHECK `Structure` set exactly when `VerifiesStructure = 1`, and `LegalForm`, `Country` and `FormedOn` null when it is 0. CHECK `Authority` set exactly when `VerifiesAuthority = 1`. CHECK `Note` set when `VerifiesStructure = 1` |
| `DueDiligenceDocuments` | alter | Replace the CHECK on `Type` by `Type` 0 to 22. Replace the CHECK of a supporting document by one for the types 11 to 22: no `Number`, and a `Description` unless the row is removed |
| `CustomerTaxProfiles` | alter | Replace `CK_CustomerTaxProfiles_RwtRatePercent` by a CHECK that also allows 28 |
| `DueDiligenceScreenings`, `DueDiligenceScreeningHits`, the review tables, `CustomerRestrictions`, `TenantRiskRatings` | none | — |

Every FK is RESTRICT. No record gets a kind, a party or a circumstance from the script: every record that exists stays `Individual` with one party (R3). A discarded submission keeps its row of the Customer party in `DueDiligenceSubmissionParties` and loses the rows of its related parties. A row that a verification names stays, with every value cleared, because the verification refers to it; such a row does not put the party in the submission (R9).

A set of names is one `bit` column per name, as in script `0085`.

That a party's positions are of the record's kind of holder, that a beneficial owner is a person, and that the Customer party has the kind its record gives are held by the domain and the handler; the tables do not hold them. Which rates a kind of holder may choose is checked by the validator and the handler; the table allows the six values for every row.

Script: `database/schema/0088_due_diligence_entities.sql`.

Update [database-design.md](../database-design.md) in the same change. Do not add EF migrations.

---

## 7. Application use cases

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Command | `SaveCustomerDueDiligence` (changed) | none | R4, R6, R8 to R10, R13 to R20, R25, R27, R38, R40 |
| Query | `GetCustomerDueDiligence`, `GetDueDiligenceSubmission` (changed) | their items with the new fields | R21, R23, R24, R30, R41, R42 |
| Query | `GetMyDueDiligence` (changed) | the item of R44 | R44 |
| Query | `GetCustomerEvidence`, `GetIdentityDocument` (changed) | their items with the new fields | R28, R43 |
| Command | `RecordIdentityDocument` (changed) | id | R28 |
| Command | `RecordIdentityVerification` (changed) | id | R29, R43 |
| Command | `SubmitDueDiligence`, `StartDueDiligenceSubmission`, `DiscardDueDiligenceSubmission` (changed) | as today | R23, R30, R32, R34 |
| Command | `ApproveDueDiligence`, `DeclineDueDiligence` | as today | Unchanged: what R26 requires is in `missing`, so a record that lacks it is never submitted |
| Command | `RequestPartyScreening`, `RecordOwnSearch`, `RequestRepeatScreenings`; the screening reads (changed) | as today | R32, R33 |
| Service | `ReviewChecks` (changed) | — | R35 |
| Command | `SetCustomerTaxProfile`; `GetCustomerTaxProfile`, `GetMyTaxProfile` (changed) | as today, with `rwtRates` | R37, R38 |
| Service | The interest posting (changed) | — | R37: the rate when none is chosen |
| Command | `RequestReport` for the report `customer-fif`, and its generator (changed) | as today | R39 |
| Query | `GetCustomers`, `GetCustomerById` | — | Unchanged (R45) |

Everything of the record is in `src/Application/DueDiligence/`. The feature partitions are `DueDiligence`, `Interest`, `Reports` and `TaxYears`.

Where each rule lives:

| Rule | Where |
| --- | --- |
| The shape of entity particulars and of a standing (R13 to R20) | `EntityParticulars` and `PartyStanding` in Domain; the validator reports what the domain refuses, as in KY1 |
| Which parties are in a submission, and what happens to one that leaves (R9) | `DueDiligenceRecord.Prepare`; the handler tells it which parties have a document, a verification or a screening |
| When the kind may change (R6) | The same, with the same facts for the Customer party |
| Missing, under due diligence, what a level asks for (R21, R23, R24, R30) | `DueDiligenceRecord` in Domain. The handler works out what is covered with the reader of KY2 |
| Who is screened (R32) | `ScreeningRequests`, which takes the parties under due diligence from the aggregate |
| The rates of a kind (R37, R38) | `WithholdingRates` in Domain; the tax profile validator and the record handler read the other aggregate |
| What the Customer's own read leaves out (R44) | `GetMyDueDiligence` |

No port and no job.

---

## 8. API

No new route. Changed:

| Method | Route | Change |
| --- | --- | --- |
| GET, PUT | `/users/customers/{customerId}/due-diligence` | The kinds `Company` and `Trust`; several parties; `entity`; the fields of a related party; `riskMitigated`; the names of `missing` and `unverified` (R40, R41) |
| GET | `/users/me/due-diligence` | The item of R44 |
| GET | `…/due-diligence/submissions/{number}` | The parties of that submission (R42) |
| GET | `…/due-diligence/evidence`, `…/due-diligence/documents/{documentId}` | Every party of the record, `former`, the group `Entity`, what a verification kept (R43) |
| POST | `…/due-diligence/parties/{partyId}/documents` | Five more types (R28) |
| POST | `…/due-diligence/parties/{partyId}/verifications` | A party of the kind `Entity`; `Structure` and `Authority` (R29) |
| POST | `…/due-diligence/submit` | Ready by R23 and R30; screenings by R32 |
| POST | `…/due-diligence/parties/{partyId}/screenings`, `…/screenings/request` | A party in the current submission (R32) |
| GET | `…/due-diligence/screening` | `parties` lists the parties in the current submission of the kind `Person`, each with `underDueDiligence` |
| GET, PUT | `/users/customers/{customerId}/tax-profile`; GET `/users/me/tax-profile` | `rwtRates`; the rates of a company (R37, R38) |
| POST | `/reports/request` for the report `customer-fif` | Refused for a `Company` and a `Trust` (R39) |

Both BFFs proxy the prefixes already; no allow-list changes. No page calls a new field in this slice.

### 8.1 Bodies

The write for a trust is the first block of §1.1, with the `enhanced` block after it.

The staff item, `GET /users/customers/{customerId}/due-diligence`, after those two writes and before any evidence. The fields of the earlier specs that do not change are left out (`status`, `submission`, `approved`, `indicators`, `screening`, `review`, `updatedBy`, `updatedAt`, `rowVersion`):

```json
{
  "holderKind": "Trust",
  "level": "Enhanced",
  "parties": [
    {
      "id": "5d0c1f6e-2a47-4e0b-9b1f-6f3a8c2d7e10",
      "kind": "Entity",
      "role": "Customer",
      "entity": {
        "legalName": "Harper Family Trust",
        "legalForm": "Discretionary family trust",
        "country": "NZ",
        "countryName": "New Zealand",
        "registrationNumber": null,
        "formedOn": "2015-06-02",
        "address": { "lines": ["18 Example Road", "Karori", "Wellington 6012"], "country": "NZ", "countryName": "New Zealand" },
        "structure": "Three trustees, who decide together. Robin and Jamie Harper may appoint and remove trustees. No protector.",
        "beneficiaryClasses": "The children and grandchildren of Robin and Jamie Harper.",
        "charitableObjects": null
      },
      "underDueDiligence": true,
      "unverified": ["Name", "Structure"]
    },
    {
      "id": "a1e4b7c9-3f52-4d68-8c0a-9e2b5d7f1a34",
      "kind": "Person",
      "role": "Related",
      "person": {
        "firstName": "Robin",
        "middleNames": null,
        "familyName": "Harper",
        "dateOfBirth": "1971-09-04",
        "address": { "lines": ["18 Example Road", "Karori", "Wellington 6012"], "country": "NZ", "countryName": "New Zealand" }
      },
      "positions": ["Trustee", "Settlor"],
      "beneficialOwner": ["Control"],
      "actsOnBehalf": true,
      "authority": "Trustee under the deed. Gives instructions for the trust with one other trustee.",
      "holdsLogin": true,
      "note": null,
      "underDueDiligence": true,
      "missing": [],
      "unverified": ["Name", "DateOfBirth", "Authority"]
    },
    {
      "id": "c7f2a9d1-6b38-4c5e-a4d2-1b8e6f3c9d57",
      "kind": "Entity",
      "role": "Related",
      "entity": {
        "legalName": "Example Trustees (2015) Limited",
        "legalForm": null,
        "country": null,
        "countryName": null,
        "registrationNumber": null,
        "formedOn": null,
        "address": null,
        "structure": null
      },
      "positions": ["Trustee"],
      "beneficialOwner": null,
      "actsOnBehalf": false,
      "authority": null,
      "holdsLogin": false,
      "note": "Independent trustee, a company of the trust's lawyers. Acts on the direction of the other two.",
      "underDueDiligence": false,
      "missing": [],
      "unverified": []
    }
  ],
  "relationship": {
    "purpose": "Long-term investment of the trust fund in a managed portfolio.",
    "sourceOfFunds": "Sale of a rental property the trust owned.",
    "sourceOfWealth": "Settled by Robin and Jamie Harper from the sale of their business in 2014.",
    "expectedDeposits": { "amount": 400000, "currency": "NZD" },
    "expectedActivity": "One deposit, then little."
  },
  "enhanced": {
    "circumstances": ["PersonalAssetVehicle"],
    "reason": "The customer is a trust.",
    "examines": ["SourceOfWealth"],
    "riskMitigated": "A family trust of two New Zealand residents with one asset sold through a law firm. The deed, the settlement statement and the identity of both settlors were seen. No verification of the address or of the source is needed for this risk."
  },
  "missing": [],
  "ready": false
}
```

Jamie's entry is left out of the block; it is as Robin's, with two positions, `"actsOnBehalf": false` and `"unverified": ["Name", "DateOfBirth"]`.

The Customer's own item, `GET /users/me/due-diligence`, for Robin, who holds the login, once the record is approved:

```json
{
  "holderKind": "Trust",
  "status": "Approved",
  "parties": [
    {
      "kind": "Entity",
      "role": "Customer",
      "entity": {
        "legalName": "Harper Family Trust",
        "legalForm": "Discretionary family trust",
        "country": "NZ",
        "countryName": "New Zealand",
        "registrationNumber": null,
        "formedOn": "2015-06-02",
        "address": { "lines": ["18 Example Road", "Karori", "Wellington 6012"], "country": "NZ", "countryName": "New Zealand" },
        "beneficiaryClasses": "The children and grandchildren of Robin and Jamie Harper.",
        "charitableObjects": null
      },
      "unverified": [],
      "documents": [{ "type": "TrustDeed", "recordedAt": "2027-02-01T21:40:00Z" }]
    },
    {
      "kind": "Person",
      "role": "Related",
      "person": {
        "firstName": "Robin",
        "middleNames": null,
        "familyName": "Harper",
        "dateOfBirth": "1971-09-04",
        "address": { "lines": ["18 Example Road", "Karori", "Wellington 6012"], "country": "NZ", "countryName": "New Zealand" }
      },
      "positions": ["Trustee", "Settlor"],
      "beneficialOwner": ["Control"],
      "actsOnBehalf": true,
      "holdsLogin": true,
      "missing": [],
      "unverified": [],
      "documents": [{ "type": "Passport", "recordedAt": "2027-02-01T21:44:00Z" }]
    },
    {
      "kind": "Person",
      "role": "Related",
      "person": { "firstName": "Jamie", "middleNames": null, "familyName": "Harper" },
      "positions": ["Trustee", "Settlor"],
      "beneficialOwner": ["Control"],
      "actsOnBehalf": false,
      "holdsLogin": false,
      "missing": [],
      "unverified": [],
      "documents": [{ "type": "Passport", "recordedAt": "2027-02-01T21:47:00Z" }]
    },
    {
      "kind": "Entity",
      "role": "Related",
      "entity": { "legalName": "Example Trustees (2015) Limited" },
      "positions": ["Trustee"],
      "beneficialOwner": null,
      "actsOnBehalf": false,
      "holdsLogin": false,
      "missing": [],
      "unverified": [],
      "documents": []
    }
  ],
  "missing": [],
  "updatedAt": "2027-02-01T21:50:00Z"
}
```

An entry of the evidence read, `GET …/due-diligence/evidence`, for a related party that was in an approved submission and was left out of the next (R43), with its documents and verifications left out:

```json
{
  "id": "c7f2a9d1-6b38-4c5e-a4d2-1b8e6f3c9d57",
  "kind": "Entity",
  "role": "Related",
  "former": true,
  "name": "Example Trustees (2015) Limited",
  "unverified": []
}
```

A tax profile read for a company, `GET /users/customers/{customerId}/tax-profile`, with nothing chosen:

```json
{
  "taxResidency": "NewZealand",
  "irdNumberHeld": true,
  "rwtRatePercent": null,
  "rwtRates": [28, 33, 39],
  "rowVersion": "<base64>"
}
```

### 8.2 Errors

All refusals are ordinary validation (400 with `errors`), the stale row version apart. No `code` or `target` of [api-design.md](../api-design.md) §4.1 is added.

| Case | Answer |
| --- | --- |
| `holderKind` missing or not one of the three | 400 `errors.HolderKind` |
| Another `holderKind` than the stored one after a decision, or while the Customer party has evidence or a screening | 400 `errors.HolderKind` (R6) |
| A `holderKind` whose rates do not hold the stored RWT rate | 400 `errors.HolderKind` (R38) |
| No Customer entry, two of them, an entry with both or neither of `person` and `entity`, a Customer entry of the wrong object for the kind, an unknown role, an `id` that is no party of this record or is of another kind or role, an `id` twice | 400 `errors.Parties` |
| More than 30 entries | 400 `errors.Parties` |
| A field of §4.5 on the Customer entry; a related entry that is nothing to the Customer | 400 `errors.Parties` |
| A position of another kind of holder, an unknown one, a repeat | 400 `errors.Positions` |
| `beneficialOwner` on an entity, or with another name than the two | 400 `errors.BeneficialOwner` |
| `authority` with `actsOnBehalf` `false`, or longer than 500 characters | 400 `errors.Authority` |
| `holdsLogin` on an entity, on a party that does not act on behalf, or on two parties | 400 `errors.HoldsLogin` |
| A wrong value of an entity particular | 400 at its field (R13) |
| `beneficiaryClasses` or `charitableObjects` on a party that is not the Customer party of a `Trust` | 400 at its field (R14) |
| A circumstance the kind of holder cannot have | 400 `errors.Circumstances` (R25) |
| `riskMitigated` for another kind than `Trust`, or with another circumstance than `PersonalAssetVehicle` alone | 400 `errors.RiskMitigated` (R27) |
| A document of an entity type with a `number`, or without a `description` | 400 `errors.Number` / `errors.Description` (R28) |
| `verifies` with `DateOfBirth` on an entity, `Structure` on a person, `Authority` on a party that does not act on behalf, or something that is not filled | 400 `errors.Verifies` (R29) |
| `verifies` names `Structure` and there is no `note` | 400 `errors.Note` |
| A verification, a screening request or an own search for a former party | 400 `errors.Party` (R43) |
| A submit of a record that lacks something of R23 or R24, or has something of R30 unverified | 400 `due_diligence_not_ready`, as today |
| A tax profile with a rate the kind of holder cannot choose | 400 `errors.RwtRatePercent` (R38) |
| A FIF report for a `Company` or a `Trust` | 400 `errors.customerId` (R39) |
| A party, a document or a verification of another Customer; a Customer of another Tenant | 404, not 403 |

No message repeats a value that was sent (R46).

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these rules.

---

## 9. UI

None in this slice. The pages are a portal spec in `adviser-portal/` and one in `customer-portal/`, which this spec does not write. The staff pages are [adviser-portal-due-diligence-entities.md](../adviser-portal/adviser-portal-due-diligence-entities.md) (accepted 2026-12-18, landed 2026-12-18). What the first has to cover: the kind of holder on the form of the record, with the fields of an entity; a block for each party, with what it is to the Customer, what is missing and what is unverified; adding a party, taking one out and the former parties with their documents; the entity documents and the verification of a structure and of an authority; the circumstance and the statement of R27 on the form of the enhanced part, whose page is [adviser-portal-due-diligence-enhanced.md](../adviser-portal/adviser-portal-due-diligence-enhanced.md) (accepted 2026-12-17, not landed): until this spec's pages land, that page shows a guard in the place of the form of the record for a record of a company or a trust, and writes no such record; the screening of each person under due diligence; and the rates of a company on the tax profile form. The second: "Your details" for a trust and a company (R44).

Since the staff pages landed (2026-12-18), the form of the record writes every kind of holder, with the fields of an entity, the circumstances of a company and a trust and the statement of R27, and sends every related party as it was read; a related party has a form and a page of its own, with its evidence and "Take out of the record"; the tab shows the Customer party as a person or an entity, a table of the related parties and the former parties; the forms of a document and of a verification write for a party, with the entity documents and a verification of a structure and of an authority; and the tax profile form lists the rates of the read.

Until the Customer Portal spec lands, the Customer's Profile page was built for one party that is a person: it is not a contract for a record with an entity or with related parties, and what it shows for one is not specified.

### 9.1 Seeds, fixtures and hosting

- **The script** runs with the schema applicator on the next start of `webapi` or `worker`. Every record keeps its kind and its one party, and each submission gets one row for its Customer party.
- **`TestSeed` and the demo tenant.** No change: their Customers are people.
- **The rich seed.** After the records of its people, the seed adds three Customers through the commands, as far as the scale has room. A family trust, approved at the enhanced level with the statement of R27: two trustees who are settlors and beneficial owners, a trustee company, a described class of beneficiaries, one Custodial account. A company, approved at the standard level: one director who owns it and acts for it, a tax profile with no rate chosen. A second trust in preparation, with one beneficial owner who lacks a date of birth and no login holder. Every person and every entity is invented, each name says that it is an example, and each document is a generated placeholder (roadmap P12).
- **A database the rich seed has already run on.** The top-up run (rich-demo-seed R4) adds the same once: it writes nothing when any rich-seed record has a kind other than `Individual`.
- **Functional fixtures.** The helper that gives a Customer an approved record does not change. A second helper gives a Customer an approved record of a trust, for the tests of this slice.
- **Hosting.** No setting, no AppHost resource, no secret. The simulator does not change: its screening provider answers for whatever name it is asked about.

---

## 10. Tests

Suggested layout; the tests are the executable form of §4. The feature partitions are `DueDiligence`, `Interest`, `Reports` and `TaxYears`.

| Project | Where | Assert |
| --- | --- | --- |
| Domain.UnitTests | `DueDiligence/EntityParticularsTests`, `PartyStandingTests` | R13, R14, R16 to R20: each limit at and over its length; a country in and out of `Countries`; `formedOn` at its two ends; the positions of each kind, of the other kind, a repeat; a beneficial owner with one basis, two, a repeat; an authority without acting; a login holder who does not act; a party that is nothing; `UnderDueDiligence` for each mix |
| Domain.UnitTests | `DueDiligence/DueDiligenceRecordPartiesTests` | R6, R8 to R10, R34: the Customer party of each kind; a related party added, kept by its id, left out with and without evidence, named again; an id of another role or kind refused; the thirty-first party; the kind changed before and after a decision, and with evidence on the Customer party; a new submission copies the parties; a discard clears them |
| Domain.UnitTests | `DueDiligence/DueDiligenceMissingTests`, `DueDiligenceAsksForTests` | R23, R24, R26, R27, R30: each name of the record's list alone and in order, for each kind; an individual with no related party as today; each name of a party's list; a trust with and without the circumstance; a company with and without a nominee; every row of the table of R30 at both levels, and with `riskMitigated` |
| Domain.UnitTests | `DueDiligence/EnhancedDueDiligenceTests`, `IdentityVerificationTests`, `IdentityDocumentTests` (extended) | R25, R27 to R29: a circumstance for a kind that cannot have it; `riskMitigated` with a second circumstance and for a company; the five types with and without a number; a verification of each new name on each kind of party, what it keeps and when it stops covering |
| Domain.UnitTests | `Interest/WithholdingRatesTests` (extended) | R37: the rates and the default of each kind, and of no record |
| Application.UnitTests | `DueDiligence/SaveCustomerDueDiligenceValidatorTests` (extended) | Each 400 of §8.2 at its field with its message; no message holds a value that was sent |
| Application.FunctionalTests | `DueDiligence/SaveEntityDueDiligenceTests` | R3, R4, R6, R8 to R20, R40, R41: a trust and a company written and read back, with the ids of the new parties; a second write keeps them by id; a party left out is gone, and one with a document is former; a record of an individual written with the body of today; each refusal over HTTP for one case per field; another Adviser → 404; the two-tenant fixture: a party id of another Tenant's record → 400 `errors.Parties` and nothing stored, and that Customer → 404 |
| Application.FunctionalTests | `DueDiligence/EntityEvidenceTests` | R28, R29, R43: an entity document on each kind of party; a verification of `Name` and `Structure` on a trust and of `Authority` on a person, with what each kept; a change of `structure` ends the cover; a verification on a former party → 400; the evidence read lists a former party with its documents; a party of another Customer → 404 |
| Application.FunctionalTests | `DueDiligence/EntityDecisionTests` | R23, R26, R27, R30, R34: a trust without the circumstance is not ready and its submit → 400; with it and everything verified it is submitted and approved at `Enhanced`; with `riskMitigated` no address and no source is asked; a company with a nominee needs `NomineeArrangement`; a submission keeps its parties after a later one changed them; `restsOn` holds the verifications of every party under due diligence |
| Application.FunctionalTests | `DueDiligence/EntityScreeningTests` | R32, R33: a submit writes a screening for each person under due diligence and for no other; the record is screened without an answer for a settlor who is no beneficial owner; a request for that settlor is taken; an undecided hit of any party in the submission holds the approval; a hit of a former party holds nothing; a sanctions match on a trustee restricts the Customer |
| Application.FunctionalTests | `DueDiligence/GetMyDueDiligenceTests` (extended), `DueDiligencePrivacyTests` (extended) | R44, R46: the login holder reads their own particulars in full and of the others the names alone; no `note`, `authority`, `structure` or `riskMitigated`; an individual's item is byte for byte the item of today; after each new write that succeeds and one that fails, no captured log line holds a legal name, a note, an authority or a structure; no outbox row was written |
| Application.FunctionalTests | `DueDiligence/ReviewCheckTests` (extended) | R35: a bank account in the trust's name, in a trustee's name and in neither |
| Application.FunctionalTests | `Interest/TaxProfileTests`, `Interest/InterestRunTests` (extended) | R37, R38: `rwtRates` for each kind and for no record; 28 taken for a company and refused for a person; 17.5 refused for a company; a kind set over a rate it cannot hold → 400; an interest posting for a company with no rate chosen withholds 28 %, with one chosen that rate, without the IRD number 45 % |
| Application.FunctionalTests | The request tests of the report `customer-fif` under `Reports/` (extended), `TaxYears/GetCustomerTaxYearTests` (extended) | R39: a request for a trust and for a company → 400; the check comes after the scope check; the generator fails an execution whose Customer became a company; the tax year read answers as before |
| Application.FunctionalTests | `DueDiligence/EntityGateTests` | R36: a Custodial account opens for an approved trust and for an approved company, and not for one in preparation |
| Application.FunctionalTests | `RichSeed/` (extended), `ShowcaseSeed/` (the full run only) | §9.1: the three Customers; the top-up run adds them once |
| Infrastructure.IntegrationTests | All of it (the change touches `database/schema/`); `AppliedSchema/DueDiligenceEntitiesSchemaTests` | The two tables with their keys and CHECKs; the tenant composite keys; the row the script gave each submission; two login holders in one submission refused; an authority without acting refused; `RiskMitigated` with a second circumstance refused; a verification of a name with both a family name and a legal name refused; a type 23 refused |

No Simulator.Tests: the simulator does not change. No portal test: no page changes. The new functional fixtures are `[Parallelizable]`.

---

## 11. Locked in this spec

No new ADR. [ADR 0020](../adr/0020-account-custody-mode.md) left "the legal structure of the holder" to a later KYC domain; due-diligence-records R5 put it on the record, and this spec opens its values. The ADR got a dated line with the acceptance.

| Item | Lock |
| --- | --- |
| Kinds of holder | `Individual`, `Company`, `Trust`. Fixed after a decision |
| The Customer | One `User`, one login, for every kind; the trust is the Customer, not its trustees |
| Parties | One Customer party and up to 29 related parties in a submission; a person or an entity; once per record; flat |
| A related party | Positions of the kind of holder; beneficial owner by `Ownership`, `Control` or both; acts on behalf with an authority; may hold the login; a note |
| Under due diligence | The Customer party, a beneficial owner, a party that acts on behalf |
| Asked | R23 and R24 for what is missing; R30 for what is verified; R32 for who is screened |
| A trust | Enhanced, with `PersonalAssetVehicle`; beneficiaries named or described; `riskMitigated` in place of the verification of an address and of a source |
| A company with a nominee | Enhanced, with `NomineeArrangement` |
| Evidence | Five entity document types; a verification of `Structure` and of `Authority`; a verification on an entity |
| Tax | A company's RWT rates and its 28 %; no FIF report for a company or a trust |
| The Customer's read | The entity, the names and positions of the others, the login holder's own particulars |
| Script | `0088_due_diligence_entities.sql` |
| Routes, permissions, problem codes, events, ports, jobs, settings, pages | None |

### What was read for this spec

Read on 2026-12-15. From local copies (roadmap §11, S2, S17, S18, S21): of the Anti-Money Laundering and Countering Financing of Terrorism Act 2009 as at 1 July 2026, in section 5(1) the definitions of beneficial owner and of legal arrangement, and sections 11, 15 to 25; of the AML/CFT (Requirements and Compliance) Regulations 2011 as at 19 May 2026, the definitions of a nominee director, a nominee general partner and a nominee shareholder in regulation 3, and regulations 11, 11A, 12, 12AA and 12AB; of the AML/CFT (Definitions) Regulations 2011 as at 19 May 2026, regulations 5, 5AA and 5E; of the Privacy Act 2020 as at 8 October 2026, principle 3A in full; of the Identity Verification Code of Practice 2026, Part 2; of the Omnibus Amendment Bill 342—1, clauses 9, 10, 15, 17 and 18, with the notes on clauses 15 to 18; and section 26 of the Act again. Fetched on the same day from the Department of Internal Affairs' page for financial institutions, and read in full (the roadmap's S4, S5, S6 and S19; none is held locally): "Guidance: Beneficial Ownership", whose version history ends with 2.0, July 2026 (the file is named v1.0, August 2026); "Guidance: Customer Due Diligence: Trusts", 2.0, July 2026; "Guidance: Customer Due Diligence: Companies", 2.0, July 2026; "Guidance: Acting on Behalf of a Customer", 2.0, July 2026. And Inland Revenue, "Using the right resident withholding tax rate", last updated 23 September 2026. The platform records; the firm decides what its own programme needs (roadmap P1).

| What this spec does | What was read |
| --- | --- |
| Parties under due diligence: the Customer, a beneficial owner, a party acting on behalf (R21) | Section 11(1): a firm must conduct due diligence on "(a) a customer: (b) any beneficial owner of a customer: (c) any person acting on behalf of a customer" |
| The trust is the Customer (R4) | Definitions Regulations, regulation 5E: a customer, in relation to a facility provided to a trust, "(a) means the trust: (b) excludes trustees of the trust" |
| Name, registration number and address of an entity (R13, R23) | Section 15: "the person's full name", "the person's address or registered office", "the person's company identifier or registration number" |
| Legal form, structure and powers (R13, R23, R29) | Regulations 11(2) and 11A(2): a firm must obtain information relating to "the customer's legal form and proof of existence", "the customer's ownership and control structure" and "any powers that bind and regulate the customer", and (11(3), 11A(3)) "take reasonable steps to verify" it "according to the level of risk involved". The companies guidance, paragraph 25: the requirements "can be read in combination with each other" |
| Settlors, protectors and nominees are named (R16, R24) | Regulation 11A(2)(d): "the settlor (or settlors) of the trust" and "any protector (or protectors)". Regulation 11(2)(d): "the existence and name of" any nominee director and any nominee shareholder. The trusts guidance, footnote 11: the Department "does not consider it necessary to obtain the date of birth of a settlor or protector that is not a beneficial owner" |
| A beneficial owner is a person, by ownership or control, also through others (R17, R12) | Section 5(1), as replaced on 19 May 2026: "the individual who (i) has effective control of a customer … or (ii) owns a prescribed threshold of the customer", and "includes an individual … with ultimate ownership or control of the customer, whether directly or indirectly". Definitions Regulations, regulation 5: "more than 25%". The beneficial ownership guidance, paragraph 16: "A beneficial owner is always an individual" |
| The firm says who is a beneficial owner, and the platform derives none (R17, R22) | The beneficial ownership guidance, paragraph 44: "Any trustee that has a control element over the trust is a beneficial owner"; its footnote 18: a professional trustee that "acts solely in a fiduciary capacity" does not exercise effective control. Paragraph 13: "'Effective control' is not defined in the Act" |
| What is obtained of a beneficial owner and what is verified (R24, R30) | Section 15(c) and the guidance, paragraph 24: full name, date of birth, address and relationship to the customer. Section 16(1)(b): "according to the level of risk involved, take reasonable steps to verify any beneficial owner's identity". Section 16(1A): no step is required for the address |
| Acting on behalf, with an authority that is verified (R18, R30) | Section 16(1)(c): "take reasonable steps to verify the person's identity and authority to act on behalf of the customer". The acting on behalf guidance, paragraph 8: a person "is authorised, or purports to be authorised, to deal with a reporting entity for or on behalf of" the customer; paragraph 9(d): "a person who is authorised to use a password (or similar) to log in to an account or facility held by the customer" |
| An individual with a beneficial owner who is someone else (R17) | Section 11(2): an individual is treated as the beneficial owner "unless the reporting entity has reasonable grounds to suspect that that customer is not the beneficial owner" |
| A trust takes the enhanced level (R26) | Section 22(1)(a)(i): a firm must conduct enhanced due diligence if it establishes a business relationship with a customer that is "a trust or another vehicle for holding personal assets". The trusts guidance, paragraph 30: "You must always conduct a set of enhanced CDD measures" |
| A company with a nominee takes it (R25, R26) | Section 22(1)(a)(iii): "a company with nominee shareholders or shares in bearer form". Regulation 12: "a company with 1 or more nominee directors" |
| Beneficiaries named or described (R14, R23) | Section 23(2): "the name and the date of birth of each beneficiary of the trust", or for "a discretionary trust or a charitable trust or a trust that has more than 10 beneficiaries, a description of (i) each class or type of beneficiary: (ii) if the trust is a charitable trust, the objects of the trust" |
| Satisfied without verification (R27) | Section 24(4): a firm "is not required to comply with subsection (1)(b) if the customer or person is a trust described in section 22(1)(a)(i) or (b)(i) and the reporting entity is satisfied that any risks have been mitigated by conducting (a) standard customer due diligence under sections 15 and 16; and (b) enhanced customer due diligence under sections 23 and 25". The trusts guidance, paragraph 31: with a further circumstance "the minimum set of enhanced CDD measures is not sufficient"; paragraph 40: "you should keep records to document your reasoning" |
| The source is still stated (R27) | The trusts guidance, paragraph 37: "you must always obtain information on the SoW and/or SoF and address/registered office of a trust" |
| Reduced steps are the firm's (R31) | The code, paragraphs 2.2 and 2.4: a beneficial owner or a person acting on behalf of a legal person or arrangement "rated as Low or Medium risk" with "two or more beneficial owners" may be verified by "appropriate reduced verification steps established in its AML/CFT programme" |
| Who is screened (R32) | Section 26(1): whether "the customer or any beneficial owner is a politically exposed person". The trusts guidance, paragraph 52, and the companies guidance, paragraph 43: for each beneficial owner |
| No simplified level (R7) | Section 18(2): the customers a firm "may" apply it to; section 18(4): no beneficial owner is identified for them |
| The RWT rates of a company (R37) | Inland Revenue's page, as R37 quotes it |
| Who reads the particulars of another person (R44) | Privacy Act, principle 5, as the roadmap reads it; principle 3A(1): where information is collected "other than from the individual concerned", the agency takes reasonable steps so that the person is aware of it |

Not read for this spec: the Department's guidance on limited partnerships, on sole traders and partnerships, on clubs and societies and on co-operatives, whose kinds this spec does not open; its guidance on identifying a politically exposed person, which the two guidance documents name and which was not found on the page on 2026-12-11; the class exemption for a person who acts by electronic means (Part 19 of the notice of 2018), which the guidance names; Inland Revenue on the income tax and on the FIF rules of a company or a trust; the Trusts Act 2019 and the Companies Act 1993. Not checked: whether a rule made under section 156B adds to sections 15, 22 or 23 or to regulations 11 and 11A; whether a later version of the Act, of the regulations or of the four guidance documents exists; where the bill stands. The legislation site refuses a fetch, so these need a person.

### Points confirmed

Each point states the recommendation, written into the rules above, and the alternative. All twenty-seven were confirmed as recommended on 2026-12-15.

1. **Two kinds open, and no other** (R4; the item's "and others the spec names"). Recommended: `Company` and `Trust`. Each further kind has rules of its own in the regulations (a nominee general partner, the partners of a partnership), and none is as common among the Customers of an adviser. Alternative: a kind `Other` with a description, which would take anything and ask for nothing in particular.
2. **The kind is fixed after a decision** (R6; due-diligence-decision, "Found while building": "KY8 decides whether a record can change its kind"). Recommended: a person and their trust are two holders with two sets of assets, so a different kind is a different Customer; before a decision and before any evidence, a wrong choice is corrected. The kind then needs no place in a submission. Alternative: the kind in each submission, changed by a new one, which asks what becomes of the Customer party and of its evidence.
3. **A party has the role `Customer` or `Related`, and what a related party is goes in fields of its own** (R8, R16 to R18). Recommended: `role` keeps the value the pages of KY4 read, and a person who is trustee, settlor and beneficial owner is one party. Alternative: one role per party from a longer list, as the glossary row "Party" foresaw, which enters such a person three times with three sets of evidence.
4. **What a related party is belongs to the submission; the party and its evidence to the record** (R9, R34). Recommended: a trustee who retires and stays a beneficiary is the same party with the same passport, and the submission approved before still says what they were then. Alternative: the positions on the party, which a change would overwrite.
5. **A party that leaves stays as a former party when it has evidence, and is deleted when it has none** (R9, R47). Recommended: evidence is never deleted, and a typing error leaves no trace. Alternative: no party is ever deleted, and every record collects empty parties.
6. **Positions by kind of holder, and beneficial ownership as a statement with a basis** (R16, R17, R22). Recommended: the positions are facts of a deed or a register; who is a beneficial owner is a judgment, which the firm states, with ownership, control or both as the supervisor asks. The platform derives none. Alternative: the platform marks every trustee and every shareholder above a share as a beneficial owner, which is the firm's test written in code, and wrong for a professional trustee.
7. **No share of ownership as a number, and no chain** (R12, R15; the item's "a chain of entities"). Recommended: the parties are a flat list, and the note says how ownership runs. A number would invite a sum, and a sum over layers is the test of R22. Alternative: a percentage on a shareholder, and a parent on a party.
8. **A person is entered once per record** (R11; the item's "entered once or once per record"). Recommended: a party of one record is read by whoever reads that Customer, which is the rule of every route today. A person shared by two Customers of two Advisers would be read by both or by neither. The same document number under two Customers is shown already. Alternative: a register of people per Tenant, with its own readers.
9. **Due diligence is asked of three kinds of party, and a name of the rest** (R21, R23, R24, R30). Recommended, as section 11(1) and the guidance. A settlor with no control, a nominee, a trustee company and a director who owns nothing give a name; a named beneficiary also a date of birth. Alternative: every person on a record gives a date of birth and an address and is verified, which collects more than the law asks (Privacy Act, principle 1).
10. **An entity is verified in two things, its name and its structure** (R29, R30). Recommended: `Name` is what section 16(1)(a) asks; `Structure` stands for the three things of regulations 11 and 11A, which the supervisor reads together and which one deed or one register extract usually shows. Alternative: three names, for the legal form, the structure and the powers.
11. **The authority of a party that acts on behalf is a text, and it is verified** (R18, R29, R30). Recommended: section 16(1)(c) asks for both the identity and the authority, and the text says which document or deed gives it. Alternative: the authority is a document and no field.
12. **The login of an entity belongs to one party, which the record names** (R5, R19; roadmap Q3). Recommended: the answer to Q3 is that the login belongs to a person acting on behalf who is a party of the record, and a person who may use a login is a person acting on behalf in the supervisor's words. An entity record without one is not complete. Alternative: no mark, and the firm keeps to itself whose email address it typed.
13. **A trust is prepared at the enhanced level, and the record lacks something until it is** (R26). Recommended: the Act asks for it for every trust, so it is a rule of today's law and not a setting, and a record that cannot be approved should say so while it is prepared. It is the first requirement of the level that sits in `missing`; the two before it are checked at the approval, because a rating and a match arrive then. Alternatives: a check at the approval, as for the other two; a Tenant setting that starts as "required", for the day the bill passes; an indicator only, as due-diligence-enhanced R13 foresaw.
14. **A company with a nominee is prepared at the enhanced level too** (R26). Recommended: the record itself names the nominee, and an approval at the standard level would contradict it, as a rating that needs the level does. Shares in bearer form and "another vehicle for holding personal assets" are stated by a person and looked for by nothing.
15. **The circumstance is `PersonalAssetVehicle`, not `Trust`** (R25). Recommended: the law's words are "a trust or another vehicle for holding personal assets", and a company may be one. `Trust` was a reserved name that no write accepted. Alternative: `Trust`, also on a company.
16. **The exception for a trust is a statement of the firm on the record** (R27; due-diligence-enhanced R18, point 11 there). Recommended: one text that says why, taken only for a trust with no further circumstance, as the supervisor reads the section. With it nothing asks for a verified address or source. Alternative: no field; a firm records a verification with the method `Other` and a note that says none was made, which is a verification that verifies nothing.
17. **Beneficiaries are parties or a described class, and the platform takes either** (R14, R23). Recommended: which of the two the Act asks for depends on the deed, and the platform holds no kind of trust. Alternative: a kind of trust as a field (`Discretionary`, `Fixed`, `Charitable`), and the record asks for the one it gives.
18. **Each person under due diligence is screened, and no other unless a person asks** (R32). Recommended: section 26 names the customer and the beneficial owners, and a person who acts for the Customer deals with the firm. A screening needs a date of birth, which the record does not ask of a settlor or a nominee; and their names would go to a provider for no duty of the firm. Alternative: every person on a record, as due-diligence-screening was written, which makes a date of birth necessary for all.
19. **A hit of any party in the submission holds the approval, and a match of any party asks for what a match asks** (R33). Recommended: the rules of KY6 stand as written. A match as a politically exposed person on a beneficiary who is no beneficial owner then asks for the enhanced level, which is more than section 26 says; a trust is at that level already. Alternative: only the parties under due diligence count.
20. **No new review reason, and the bank account name of an entity** (R35; due-diligence-review R17 names "a change of the people behind an entity" as a kind this item may add). Recommended: none. The platform learns of a new trustee only when a person writes one, and that is a new submission. The comparison of R12 there reads the legal name, and for a trust a trustee's family name. Alternative: a kind that a person picks from a list in place of a note.
21. **The RWT rates of a company are in this slice** (R37, R38; the item's "the tax profile of a company or a trust"; roadmap §1.2 gives the row to KY8). Recommended: without it the first approved company has interest withheld at 33 % where the default of a company is 28 %, and may be given 10.5 %. It is two constants, two refusals and one field. A trust keeps the rates of today. Alternative: a slice of its own, and until it lands a company's tax profile takes the rates of a person.
22. **No FIF report for a company or a trust, and nothing else of the tax-year features changes** (R39; §2). Recommended: the report states a threshold and a choice of method that are rules of a natural person; a report that is known not to hold for its reader is not made, as none is made for an `Overseas` Customer. The read behind it and the Income Summary Report list what happened and stay. What the tax rules of a company or a trust are is a tax item, not this one. Alternatives: no change, and a line in the known issues; or a refusal of the tax year read as well.
23. **The Customer reads the entity, the names and positions of the others, and their own particulars** (R44; roadmap Q13, P5, P8). Recommended: the person with the login gave the firm most of this, and reads what the firm made of it; the date of birth and the address of another person are not theirs to read. Alternative: the Customer party alone, and nothing of the people.
24. **No new permission, and the particulars of a related party are read by whoever reads the Customer** (R1; roadmap Q9). Recommended, as Q9's first level.
25. **The seeds** (§9.1; roadmap P12). Recommended: the rich seed shows an approved trust, an approved company and a trust in preparation; `TestSeed` does not change. Alternative: a company with a nominee as a fourth.
26. **No page in this slice, and an entity record over the API until the portal spec lands** (§9). Recommended, as every server slice before. Its cost is larger here than before: the pages of KY4 do not show such a record. Alternative: one spec for the server and the pages; or the write refuses the two kinds until a host setting turns them on.
27. **The names** (§5, §8). Recommended: `Company`, `Trust`; `Entity`, `Related`; `entity`, `legalName`, `legalForm`, `structure`, `beneficiaryClasses`, `charitableObjects`; `positions` with the eight names; `beneficialOwner` with `Ownership` and `Control`; `actsOnBehalf`, `authority`, `holdsLogin`; `underDueDiligence`; `riskMitigated`; `PersonalAssetVehicle`, `NomineeArrangement`; `Structure`, `Authority`; the document types of R28 and the group `Entity`; `rwtRates`; the file `due-diligence-entities.md` beside its six siblings. "Related party" is also a term of financial reporting, where it means something else; the glossary says "of a due diligence record".

Six glossary terms are new, in [glossary.md](../glossary.md): **Related party**, **Entity particulars**, **Position (of a related party)**, **Beneficial owner (of a Customer)**, **Acting on behalf (of a Customer)** and **Under due diligence**.

### Found while writing

- **Every tax-year feature is written for one person.** The tax cost threshold, FIF income, the FIF report and the income summary say "an individual" in their sources ([fif-roadmap.md](../roadmaps/fif-roadmap.md) §3: "A Customer is one person. There is no joint holder, trust or company"). The KYC roadmap gave KY8 the interest rates and did not name these. R39 refuses the one report that states rules. The Income Summary Report still prints sentences about "Inland Revenue's individual return" for a trust; its figures do not depend on the kind. The tax of a company or a trust is a direction of its own, and the roadmap's §9 closes "trusts" of function-plan §7 "for due diligence only".
- **Inland Revenue's page names no rate for a trustee who chooses none.** It gives the rates a trustee may use and, for "all others", 33 % when none is chosen. R37 keeps 33 % for a trust.
- **The roadmap's row on enhanced due diligence puts three things under regulation 12.** A nominee shareholder and shares in bearer form are section 22(1)(a)(iii) of the Act; regulation 12 adds a nominee director, and a nominee general partner of a limited partnership.
- **The supervisor reads section 24(4) more narrowly than its words.** The section speaks of a customer that is a trust; the guidance says that the minimum is "not sufficient" when a further circumstance is present. R27 follows the guidance.
- **A trust at the enhanced level always takes `due-diligence.approve-enhanced`**, which every TenantAdmin holds (due-diligence-enhanced R3). The Act asks for senior management approval for a politically exposed person and, as a further measure, where the risk is not managed (section 26(2); regulation 12AB); it does not ask for it for every trust.
- **A record at the enhanced level is due for review after `enhancedReviewMonths`**, 12 to start (due-diligence-review R10). Every trust is at that level, so with the starting values every trust comes up each year, also one rated low. The supervisor expects no ongoing review of a customer that is clearly low risk. A firm sets the number, or `null`; a number for the circumstance alone is not built.
- **The bill would change three rules here.** As introduced it repeals section 22(1)(a)(i), so a trust would no longer take the enhanced level for being one (R26); it moves the beneficiaries of a trust to the standard level, obtained and not verified (R14, R23, which ask for them of every trust already); and it repeals section 24(4), with a general rule in its place (R27). It is not law, and it would come into force a year after assent.
- **The supervisor's file names and its version tables disagree.** The beneficial ownership guidance is served as "v1.0 August 2026" and its history ends with version 2.0 of July 2026; the roadmap's S4 cites the second.
- **A person acting on behalf who is added to a Customer the firm already has may be identified by less** (the Act, sections 18(3) and 19: a name, a date of birth and the relationship, with no address). The record asks such a person for an address as it asks every party under due diligence; the simplified level is not offered (R7).
- **An entity that acts on behalf is asked for a name and an address.** Section 15(e) also names a registration number. The field is there; `missing` does not list it for a related entity.
- **A notice to a related person is the firm's.** Their particulars come from the Customer or from a document, not from them, and principle 3A of the Privacy Act asks the firm to take reasonable steps to make them aware, with exceptions. The platform has no such text and no mark that a notice was given. The Customer's own read shows the person with the login whom the record names.
- **`AddressOverseas` does not see a beneficial owner abroad.** It reads the Customer party. The supervisor names cross-border connections of the underlying persons among the things a firm weighs for a trust. A person who decides reads each party's address on the record.
- **A match as a politically exposed person on any party asks for the circumstance `PoliticallyExposedPerson`**, whose rule says "the Customer is a politically exposed person" (due-diligence-enhanced R7). For an entity the firm reads it as "a beneficial owner is one". The wording of that rule is changed with this spec.
- **A new party of an approved record is screened when the new submission is submitted**, not when it is typed. Until then a TenantAdmin can ask.
- **A repeat screens the parties of the approved submission**, so a trustee who left in a later approved submission is no longer screened, and one who is only in a submission that waits is not screened by the repeat.
- **The Customer party of a company has no date of birth, and nothing looks for one.** The screening and the name comparison of the review read a person's fields and skip an entity.
- **The first party a page shows is no longer a person.** The pages of KY4 draw a block per party and read `person`; for an entity there is none (§9).

### Found while building

- **The messages the rules do not spell out.** An entity particular over its length: `{Field} must be at most {n} characters.` (`LegalName`, `LegalForm` 200, `RegistrationNumber` 50, `Structure`, `BeneficiaryClasses`, `CharitableObjects` 2,000); an entity's country: the message of an address's country; `FormedOn must be a date from 1600-01-01 to the day after the current UTC day.`; `BeneficiaryClasses is taken on the customer party of a trust.` and the same of `CharitableObjects`; `BeneficialOwner must name Ownership, Control or both, without a repeat.`; `Authority must be at most 500 characters.`; `Note must be at most 1000 characters.`; `RiskMitigated must be at most 1000 characters.`; `Description is required for an entity document.`; `Note is required when a structure is verified.`; and the list of circumstances names the six. `DateOfBirth` on an entity, `Structure` on a person, `Authority` on a party that does not act, and a name that is not filled are refused with the message `Verifies names something the record does not hold.`
- **A field of §4.5 on the Customer entry** is refused when it is sent with any value; `null` reads as left out. A name of a position or of a basis that is unknown is refused at its list, and `beneficialOwner` sent as an empty list is refused. When the kind of holder is none of the three, the objects of the entries are not checked against it.
- **A party that leaves the current submission** keeps its row there, with nothing set, whenever it has any evidence, not only a verification of that submission; its particulars go. It is deleted when it has none and no other submission holds it. The same holds for the related parties of a discarded submission. In EF the record's parties, and a party's rows, are mapped with a client-side cascade so that such a party is deleted with its rows; the database keeps RESTRICT (database-design §11.32).
- **The order of the parties** is the Customer party, then the related parties by stored id, which is the order they were added. The evidence read gives the parties of the current submission first and then the former ones.
- **The validator of the tax profile** takes a rate some kind of holder may choose; the handler refuses it for the Customer's kind with the message of R38. The interest posting reads the kind of holder of each posting's Customer; the tax profile item carries `rwtRates` between `rwtRatePercent` and `withholding`, and `withholding` with the default of the kind.
- **The FIF report** reads the kind after the residency in the request and again in the generator, which fails the execution with `A FIF report is made for a customer who is one person.`
- **The Customer's own read** keeps the order of its fields: `status`, `holderKind`, `parties`, `missing`, `updatedAt`. A related entity carries `legalName` alone, and a related person who does not hold the login the three names alone.
- **The screening read** carries `underDueDiligence` first on each party. A request and an own search of a former party are refused at `Party` with the message of R43.
- **The rich seed** adds its company and its trusts as three new Customers of the demo Adviser, `rich-entity-1@localhost` to `rich-entity-3@localhost`, and does not take them from its plan: at the scales the tests use, no active Customer of the plan is free. It writes them as a step of their own after the review reasons, so the trust's Custodial account opens with no history. A top-up run creates a missing one with a password nobody knows, as it reads none (rich-seed-outside-development R3).
- **How the commits differ from §12.** Step 1 also gave the SQL of the earlier schema tests a row of `DueDiligenceSubmissionParties` before the particulars of a person, and the tests of the reserved kinds, roles and the nineteenth document type the values that are now out of range. Step 13 also gave the test helper that removes the rich seed's records the two new tables. Tests that passed from the start, as rules that change nothing: the gate for a trust and a company (R36), the privacy of the new fields (R46) and the shape of an individual's own read (R44). Earlier tests that changed with the rules they pinned: the refusal of `Company` and `Trust` at `HolderKind`, the message of `parties`, the reserved circumstances, the four circumstances and five verified particulars, the eighteen document types, the document type 18, and a write of `Company` with a person that now answers at `Parties`.

Still open, not this slice:

- The pages (a portal spec in `adviser-portal/` and one in `customer-portal/`)
- Other kinds of holder: a partnership, a limited partnership, a society, an estate; joint holders
- The tax of a company or a trust: its income tax, the FIF rules, RWT-exempt status, a testamentary trust
- The kind of holder on the Customer item and list, with a filter
- An indicator for a beneficial owner abroad
- A register of people per Tenant, and a party shared by two records (point 8)
- A share of ownership as a number, and a tree of entities (point 7)
- A kind of trust as a field (point 17)
- A review interval for a circumstance, in place of one for the level
- A registry lookup behind a port
- Reduced verification steps as a rule, and the pathways of the code as a check
- The simplified level, for a listed company
- A count of trusts and of non-resident Customers in the register (KY11). Its spec: [due-diligence-file-and-register.md](due-diligence-file-and-register.md) (accepted 2026-12-16, landed 2026-12-17). It counts a trust or the circumstance `PersonalAssetVehicle`, and the country of the address of the Customer party; the principal place of business of an entity and an address abroad of a beneficial owner are still not read
- A notice to a related person, and a mark that it was given
- What the Income Summary Report says to a holder that is not one person

---

## 12. Suggested commits

The repository should build after each commit. Agents split each line into red then green.

1. The script `0088_due_diligence_entities.sql` and the mapping of its tables and columns.
2. The kinds `Company` and `Trust`, the Customer party as an entity, and entity particulars: the write, the staff read, and when the kind may change.
3. Related parties: a person and an entity, kept by id, left out, former; positions, beneficial ownership, authority, the login holder, the note.
4. Under due diligence, and what is missing: the record's list by kind and each party's list.
5. The two circumstances, what the kind and a nominee require, and `riskMitigated`.
6. Entity documents; a verification on an entity, of `Structure` and of `Authority`; what a level asks of each party; the evidence read with former parties.
7. Submit, start and discard with parties; what a decided submission keeps; the submission read.
8. Who is screened, and a hit of any party.
9. The review check for an entity's bank account name.
10. The RWT rates of a company: the tax profile writes and reads, the record write, the interest posting.
11. No FIF report for a company or a trust.
12. The Customer's own read; nothing of the new fields in a log, an event or another item.
13. The rich seed, with the top-up run. Then the landing: the docs of §13.

---

## 13. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-12-15), except the rows marked "with the code", which changed when it landed (2026-12-15). Each changed rule says that it is accepted and landed.

| Doc | Change |
| --- | --- |
| [kyc-roadmap.md](../roadmaps/kyc-roadmap.md) | §9 row 8 and KY8: its spec and what it decided. §8: Q3 is written as rules, with the rule ids. §2: the row on enhanced due diligence says which of the three is regulation 12. §10: the documents the item touches, the FIF report among them. §11: what was read of S2, S4, S5, S6, S17, S18, S19 and S21. With the code: §1.1, §1.2 and §3, what the platform holds and does |
| [due-diligence-records.md](due-diligence-records.md) | R5: three kinds, none reserved, and when the kind may change. R7: a party of the kind `Entity` and of the role `Related`; the parties of a submission. R18: the names of `missing` by kind. R20, R22, R24: the new fields of the reads and the write. §2 "Out" and "Still open": companies and trusts have their spec. History row |
| [due-diligence-evidence.md](due-diligence-evidence.md) | R8, R9: five entity document types and the group `Entity`. R22, R23: a verification on an entity, `Structure` and `Authority`. R28: what a level asks of each party. R31: former parties and what a verification kept. R35: the Customer's read. §2 "Out" and "Still open". History row |
| [due-diligence-decision.md](due-diligence-decision.md) | R7, R9: ready and "rests on" over every party of the submission. R11, R12: a new submission copies the parties, a discard clears them. R20: a decided submission keeps its parties. "Found while building" and "Still open": the kind of holder is fixed after a decision, so no snapshot keeps it. History row |
| [due-diligence-enhanced.md](due-diligence-enhanced.md) | R6: `riskMitigated`. R7: six circumstances, `PersonalAssetVehicle` in place of the reserved `Trust`, and what `PoliticallyExposedPerson` means for an entity. R13: no indicator is added for the kind. R14, R28: a third and a fourth thing require the level. R17: the table of this spec's R30. R18: the exception for a trust is `riskMitigated`. §2 "Out" and "Still open". History row |
| [due-diligence-screening.md](due-diligence-screening.md) | R11, R13, R16, R34, R41: a screening is asked of each person under due diligence. R12, R15: a party in the current submission. R33: a hit of a former party holds nothing. R42: the parties of the screening read. "Found while writing": the line on KY8. §2 "Out" and "Still open". History row |
| [due-diligence-review.md](due-diligence-review.md) | R12: the name of an entity, and a trustee's family name. R17: no kind is added for a change of the people. §2 "Out" and "Still open": that kind is not taken up. A new section, History |
| [customers.md](customers.md) | "What belongs to a Customer besides the person": a Customer may be a company or a trust, with one login that a party of its record holds. R3: `Name` for an entity. History row |
| [interest-run.md](interest-run.md) | R2, R3: the rates by kind of holder, and `rwtRates`. R4: the rates and the 28 % of a company, with the source. §2 "Out" and "Still open": companies leave the list; trustees stay with a note. History row |
| [dividends.md](dividends.md) | R33: unchanged for every kind of holder; one clause. History row |
| [fif-report.md](fif-report.md) | R8: not for a `Company` or a `Trust`. History row |
| [tax-cost-threshold.md](tax-cost-threshold.md), [fif-income.md](fif-income.md), [income-summary.md](income-summary.md) | R2 of the first two and R19 of the third: the read and the summary answer for every kind of holder, and the rules they state are those of one person. History row |
| [fif-roadmap.md](../roadmaps/fif-roadmap.md) | §3, "Whose tax it is": a Customer may now be a company or a trust, and the tax-year features are still those of one person |
| [accounts.md](accounts.md), [custody-modes.md](custody-modes.md), [withdrawals.md](withdrawals.md) | None. Checked at acceptance: an account opens for an approved record of any kind, and a nominated bank account does not read the kind |
| [tenants.md](tenants.md), [simulator.md](simulator.md), [architecture.md](../architecture.md) | None: no setting, no party, no port, no job |
| [api-design.md](../api-design.md) | §6: the Customers row. §7.4: the fields and the cases of the changed routes. Change log. No route, permission or code |
| [domain-model.md](../domain-model.md) | A new section §8.37: the kinds, a party's kind and role, `EntityParticulars`, `PartyStanding`, the parties of a submission. §8.31 points to it. §7: the line on KYC. Change log |
| [database-design.md](../database-design.md) | §9: the script, not written yet. A new section §11.32 for the two tables and the columns. Change log |
| [adr/0020-account-custody-mode.md](../adr/0020-account-custody-mode.md) | A line under "Links": the kinds `Company` and `Trust` are open. The body is not rewritten |
| [glossary.md](../glossary.md) | The six terms: accepted. "Party (of a due diligence record)", "Kind of holder", "Particulars", "Due diligence record", "Circumstance (of enhanced due diligence)", "Enhanced due diligence", "Customer", "Tax profile", "Verification (of identity)", "Identity document", "Screening": one clause each |
| [known-issues/request-log-prints-record-requests.md](../known-issues/request-log-prints-record-requests.md) | "Why it matters now": the write of the record now carries the particulars of several people |
| [known-issues/four-eyes-rule-separates-accounts.md](../known-issues/four-eyes-rule-separates-accounts.md) | None: no decision is added |
| [adviser-portal-due-diligence.md](../adviser-portal/adviser-portal-due-diligence.md), [customer-portal-due-diligence.md](../customer-portal/customer-portal-due-diligence.md) | "Still open": the pages of a company and a trust are a portal spec of their own; until it lands the pages are a contract for an individual's record only. No rule changes |
| [bff-adviser-portal.md](bff-adviser-portal.md), [bff-customer-portal.md](bff-customer-portal.md) | None: no route and no allow-list change |
| [rich-demo-seed.md](rich-demo-seed.md), [rich-seed-outside-development.md](rich-seed-outside-development.md) | With the code. rich-demo-seed: a rule for the three Customers, R4 for the top-up run, §9 for the coverage. The other: one line |
| [demo-tenant-seed.md](demo-tenant-seed.md), [smoke-test.md](../smoke-test.md) | None |
| [function-plan.md](../function-plan.md) | §7: the row "KYC / AML", and "Households, joint accounts, trusts": a trust or a company can be a Customer for due diligence; its tax and joint accounts stay out. Change log. With the code: §3 and §4, what is built |
| [features/README.md](README.md), [README.md](../README.md), [index.md](../index.md) | Status: KY8 accepted. "Current work" of the README names this spec as open |

---

## 14. Where the code and its tests are

| Part | Code | Tests |
| --- | --- | --- |
| Tables and mapping (§6) | `database/schema/0088_due_diligence_entities.sql`; `src/Domain/Entities/DueDiligenceSubmissionParty.cs`, `DueDiligenceEntityParticulars.cs`; `src/Infrastructure/Data/Configurations/DueDiligenceRecordConfiguration.cs`, `DueDiligenceEvidenceConfiguration.cs` | integration `AppliedSchema/DueDiligenceEntitiesSchemaTests.cs`, `TenantCompositeKeysSchemaTests.cs` |
| The kinds, the entity and when the kind may change (R4 to R8, R13, R14) | `src/Domain/Enums/HolderKind.cs`, `PartyKind.cs`; `src/Domain/DueDiligence/EntityParticulars.cs`, `DueDiligencePartyEntry.cs`; `src/Domain/Entities/DueDiligenceRecord.cs`, `DueDiligenceSubmission.cs`, `DueDiligenceParty.cs`; `src/Application/DueDiligence/SaveCustomerDueDiligence.cs`, `DueDiligenceReader.cs`, `DueDiligenceDto.cs` | unit `DueDiligence/EntityParticularsTests.cs`, `DueDiligenceRecordPartiesTests.cs`, `SaveCustomerDueDiligenceValidatorTests.cs`; functional `DueDiligence/SaveEntityDueDiligenceTests.cs` |
| Related parties (R8 to R12, R16 to R20, R40, R41) | `src/Domain/Enums/PartyRole.cs`, `PartyPosition.cs`, `BeneficialOwnershipBasis.cs`; `src/Domain/DueDiligence/PartyStanding.cs`; the same record, submission and handler | unit `DueDiligence/PartyStandingTests.cs`, `DueDiligenceRecordPartiesTests.cs`; functional `DueDiligence/SaveEntityDueDiligenceTests.cs` |
| Under due diligence and what is missing (R21, R23, R24) | `src/Domain/Enums/DueDiligenceItem.cs`; `DueDiligenceRecord.Missing`, `MissingOf`, `UnderDueDiligence` | unit `DueDiligence/DueDiligenceMissingTests.cs`; functional `SaveEntityDueDiligenceTests.cs` |
| The two circumstances and the statement of R27 (R25 to R27) | `src/Domain/Enums/EnhancedCircumstance.cs`; `src/Domain/DueDiligence/EnhancedDueDiligence.cs` | unit `DueDiligence/EnhancedDueDiligenceTests.cs`, `DueDiligenceMissingTests.cs`; functional `DueDiligence/EntityDecisionTests.cs` |
| Evidence of an entity and of an authority, and what a level asks (R28 to R31, R43) | `src/Domain/Enums/IdentityDocumentType.cs`, `DocumentGroup.cs`, `VerifiedParticular.cs`; `src/Domain/DueDiligence/PartyParticulars.cs`; `src/Domain/Entities/IdentityDocument.cs`, `IdentityVerification.cs`, `DueDiligenceSubmission.AsksFor`; `src/Application/DueDiligence/RecordIdentityVerification.cs`, `GetCustomerEvidence.cs`, `EvidenceReader.cs`, `EvidenceDto.cs` | unit `DueDiligence/EntityVerificationTests.cs`, `DueDiligenceAsksForTests.cs`; functional `DueDiligence/EntityEvidenceTests.cs` |
| Submit, start, discard and the submission read (R34, R42) | `src/Application/DueDiligence/DueDiligenceActions.cs`, `StartAndDiscardSubmission.cs`, `GetDueDiligenceSubmissions.cs` | functional `DueDiligence/EntityDecisionTests.cs` |
| Screening (R32, R33) | `src/Application/DueDiligence/ScreeningRequests.cs`, `RequestRepeatScreenings.cs`, `ScreeningReader.cs`, `RequestPartyScreening.cs`, `RecordOwnSearch.cs`, `GetCustomerScreening.cs`, `ScreeningDto.cs` | functional `DueDiligence/EntityScreeningTests.cs` |
| The review (R35) | `DueDiligenceRecord.AccountNamesOf`; `src/Domain/DueDiligence/AccountNameComparison.cs`; `src/Application/DueDiligence/ReviewChecks.cs` | unit `DueDiligence/DueDiligenceMissingTests.cs`; functional `DueDiligence/ReviewCheckChangesTests.cs` |
| The gate (R36) | unchanged | functional `DueDiligence/EntityGateTests.cs` |
| The RWT rates of a company (R37, R38) | `src/Domain/Interest/WithholdingRates.cs`; `src/Domain/Entities/CustomerTaxProfile.cs`; `src/Application/DueDiligence/HolderKinds.cs`; `src/Application/Interest/TaxProfiles/SetCustomerTaxProfile.cs`, `TaxProfileDto.cs`, `TaxProfileReader.cs`; `src/Application/Interest/Accruals/AccountInterest.cs` | unit `Interest/WithholdingRatesTests.cs`; functional `Interest/TaxProfileTests.cs`, `Interest/AccountInterestTests.cs` |
| No FIF report for a company or a trust (R39) | `src/Application/Reports/Tax/CustomerFif/CustomerFifBinder.cs`, `CustomerFifReportRequests.cs`, `CustomerFifReportGenerator.cs` | functional `Reports/Tax/CustomerFif/RequestCustomerFifTests.cs`, `GenerateCustomerFifTests.cs` |
| The Customer's own read and privacy (R44, R46) | `src/Application/DueDiligence/GetMyDueDiligence.cs`, `DueDiligenceDto.cs`; the `ToString()` of the command classes | functional `DueDiligence/GetMyDueDiligenceTests.cs`, `DueDiligencePrivacyTests.cs` |
| Seeds and fixtures (§9.1) | `src/Infrastructure/Data/RichSeeding/RichSeedEntities.cs`, `RichSeedDueDiligence.cs`, `RichSeed.cs` | functional `RichSeed/RichSeedWholeRunTests.cs`, `RichSeedDueDiligenceChecks.cs`; the helpers `DueDiligence/EntityHttp.cs` (`ApprovedTrustAsync`, `ApprovedCompanyAsync`) and `DueDiligenceFixture.SetHolderKindAsync` |

---

## 15. History

What changed in this file after it landed. The text of each change is in git (`git log -p -- docs/features/due-diligence-entities.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-12-16 | [due-diligence-identity-checks.md](due-diligence-identity-checks.md) | R31: an identity check may be asked for of any person of a record whose name and date of birth it holds. No rule changed. Accepted, not landed |
| 2026-12-16 | [due-diligence-identity-checks.md](due-diligence-identity-checks.md) | R31: landed as written. A party that has an identity check is kept as a former party when a save or a discard takes it out, as one with other evidence is |
| 2026-12-16 | [due-diligence-file-and-register.md](due-diligence-file-and-register.md) | R46: the due diligence file and the register. R47: the keep-until day. "Still open": the counts of trusts and of addresses abroad have their spec. No rule changed. Accepted, not landed |
| 2026-12-17 | [due-diligence-file-and-register.md](due-diligence-file-and-register.md) | The rows of 2026-12-16 above landed as written. No rule changed |
| 2026-12-17 | [due-diligence-reliance.md](due-diligence-reliance.md) | R29: a structure and an authority may be verified by reliance. R46: a reliance file prints the parties of the approved submission. Accepted, not landed |
| 2026-12-17 | [due-diligence-reliance.md](due-diligence-reliance.md) | The row above landed as written. No rule changed |
| 2026-12-17 | [adviser-portal-due-diligence-enhanced.md](../adviser-portal/adviser-portal-due-diligence-enhanced.md) | §9: the form of the record shows a guard for a record of a company or a trust until the pages of this spec land. No rule changed |
| 2026-12-18 | [adviser-portal-due-diligence-entities.md](../adviser-portal/adviser-portal-due-diligence-entities.md) | R43: `name` on the entry of a former party of the evidence read (S1 there). §8.1: an entry of a former party. §9: the staff pages are that file. Accepted, not landed |
| 2026-12-18 | [adviser-portal-due-diligence-entities.md](../adviser-portal/adviser-portal-due-diligence-entities.md) | The staff pages landed. §9: the bullets of the pages until then are a paragraph of what the pages do now, and a sentence on the Customer's Profile page stays. R43: a missing name of a former party is left out. No other rule changed |
| 2026-12-29 | [fund-limits.md](fund-limits.md) | §1: a pointer, the beneficial owners of a record are not read for associated investors. No rule changed. Accepted 2026-12-29, landed 2026-12-29 |
