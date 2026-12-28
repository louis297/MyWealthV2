---
title: "Evidence of identity"
status: accepted
language: en
owner: ""
created: 2026-12-13
last_updated: 2026-12-28
related:
  - ../customer-portal/customer-portal-due-diligence.md
  - ../adviser-portal/adviser-portal-due-diligence.md
  - ../roadmaps/kyc-roadmap.md
  - ../function-plan.md
  - ../future-plans.md
  - ../deployment.md
  - ../architecture.md
  - due-diligence-records.md
  - due-diligence-decision.md
  - customers.md
  - identity-auth.md
  - reports.md
  - withdrawals.md
  - deposit-matching.md
  - instrument-tax-attributes.md
  - production-hosting.md
  - rich-seed-outside-development.md
  - bff-adviser-portal.md
  - bff-customer-portal.md
  - ../customer-portal/customer-portal.md
  - ../adviser-portal/adviser-portal.md
  - ../adr/0013-roles-authorization-single-user-table.md
  - ../adr/0021-outside-parties-behind-ports.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../glossary.md
  - ../known-issues/request-log-prints-record-requests.md
  - ../known-issues/four-eyes-rule-separates-accounts.md
  - due-diligence-file-and-register.md
  - compliance-role.md
  - due-diligence-reliance.md
  - fund-tax-statements.md
---

# Evidence of identity

Item **KY2** of [kyc-roadmap.md](../roadmaps/kyc-roadmap.md), step 2 of its §9: "evidence of identity". It writes the roadmap's **Q7**, **Q8** and **Q16** as rules, and **Q9** as far as it concerns a document, and answers the points of the item's "Also decide".

Since KY1 a Customer has a due diligence record: a legal name, a date of birth, an address and why they are with the firm, as a person of the firm was told ([due-diligence-records.md](due-diligence-records.md)). Nothing says how the firm knows that the name and the date of birth are true. No copy of a document about a Customer is stored anywhere.

This slice adds the **evidence of identity** of a party of a record. Three things: an **identity document**, recorded as fields (its type, the country that issued it, its number, its dates, and who certified a copy); a **copy** of it, a file a person of the firm uploads; and a **verification**, the statement of a person of the firm that they verified the name or the date of birth of the party, by which method and from which documents. It is the first file a person sends to the platform, and the first store of documents that identify someone.

It records, and decides nothing. The platform does not judge whether a document is enough or genuine, nobody approves the evidence (KY3), no flow is stopped by a missing verification (KY3), and it has no page (KY4).

New: the tables `DueDiligenceDocuments`, `DueDiligenceDocumentFiles`, `DueDiligenceVerifications`, `DueDiligenceVerificationDocuments` and `DueDiligenceDocumentReads` (one script); ten routes under `/users/customers/{customerId}/due-diligence`; the field `unverified` on the two reads of KY1 and `documents` on the Customer's own read; the port `IIdentityDocumentStore` with a file store of its own; three host settings; three problem codes; five glossary terms. No permission, domain event, outbox event, job or AppHost resource. No change to a portal, a BFF allow-list, a report, a seed or the simulator.

**Status is `accepted` (2026-12-13), landed 2026-12-14.** It is a build contract. Where the code and its tests are: §14. The twenty-one points of §11 were confirmed as recommended on 2026-12-13. The docs listed in §13 were changed with the acceptance, and the rows marked "with the code" when it landed. What building it found is in §11, "Found while building".

Nothing in this spec claims that a firm which records evidence here has verified an identity as the law asks (roadmap P9). §11 names what was read for it.

---

## 1. Summary

| | Today | After this slice |
| --- | --- | --- |
| How the firm knew who a party is | Not held | A verification: which particulars, by which method, from which documents, who and on which day (R22 to R27) |
| The document it saw | Not held | An identity document as fields: type, issuing country, number, issue and expiry date, and who certified a copy (R7 to R12) |
| A copy of the document | Stored nowhere | A file of at most 10 MiB, a JPEG, a PNG or a PDF, in a store of its own (R15 to R21) |
| The number of a document | Not held | Stored. Masked on every read but one, and that read is recorded (R10, R31, R32) |
| Who opened a copy | — | Each read of a copy or of a full number is a row: who, when, what (R33, R34) |
| Whether a name is verified | Nothing says | `unverified` on each party: the particulars no verification in force covers (R28) |
| The same document under two Customers | Nobody would know | Shown on the document, within the Tenant (R30) |
| What the Customer sees | Their particulars | Also: which particulars are not verified yet, and that a document of a type was recorded on a day. Never a copy or a number (R35) |
| A host that must hold no real document | — | The upload is off unless the host turns it on. The showcase leaves it off (R18) |
| A Custodial account | Opens for any Customer | Unchanged. The gate is KY3 |

The rule that distinguishes this slice: a verification is what a person of the firm says they did, kept as they said it. The platform keeps the statement, the fields of the document and the copy, and holds the copy for as few readers as the work needs. It never says that an identity "is verified" by itself.

### 1.1 Worked example

Jordan Lee is the Customer of [due-diligence-records.md](due-diligence-records.md) §1.1. The record is complete since 2026-12-15: first name "Jordan", middle names "Mere", family name "Lee", date of birth 1984-03-17. The Customer party has the id `0b9f…8d90`. The host runs with the upload on.

On 2026-12-16 Adviser A meets Jordan, who brings a passport. All the numbers below are invented.

1. A records the document: `POST /users/customers/{customerId}/due-diligence/parties/0b9f…8d90/documents`

   ```json
   {
     "type": "Passport",
     "issuingCountry": "NZ",
     "number": "LM654321",
     "issueDate": "2022-05-04",
     "expiryDate": "2032-05-04"
   }
   ```

   → 201 `{ "id": "7c1d…" }`.

2. A uploads a photo of the passport's photo page: `POST …/due-diligence/documents/7c1d…/files` with `Content-Type: image/jpeg` and the bytes of the file as the body → 201 `{ "id": "e4a2…" }`. The platform keeps the bytes, their size and their SHA-256. It keeps no file name.

3. A records the verification: `POST …/due-diligence/parties/0b9f…8d90/verifications`

   ```json
   {
     "verifies": ["Name", "DateOfBirth"],
     "method": "InPerson",
     "documents": ["7c1d…"],
     "verifiedOn": "2026-12-16",
     "rowVersion": "<the row version of the record>"
   }
   ```

   → 201 `{ "id": "a90b…" }`. The body carries no name and no date of birth: the platform copies the ones the record holds into the verification, with A's name and the time.

| Who asks | Route | Answer |
| --- | --- | --- |
| Adviser A | `GET …/due-diligence/evidence` | 200: the party with `"unverified": []`, the passport with `"number": "****4321"`, one copy, and the verification |
| Adviser A | `GET …/due-diligence/documents/7c1d…` | 200: the passport with `"number": "LM654321"`. A row is written: A read the number |
| A TenantAdmin | `GET …/documents/7c1d…/files/e4a2…/content` | 200: the bytes, `Cache-Control: no-store`. A row is written: the TenantAdmin read the copy |
| A TenantAdmin | `GET …/documents/7c1d…/reads` | 200: the two reads, newest first |
| Adviser A | the same route | 403 |
| Adviser B, who is not Jordan's Adviser | any route above | 404 |
| Jordan | `GET /users/me/due-diligence` | 200: the particulars as before, and on the party `"unverified": []` and `"documents": [{ "type": "Passport", "recordedAt": "2026-12-16T01:30:00Z" }]`. No number, no copy, no verification |
| Jordan | any route under `/users/customers/…` | 403 |
| A TenantAdmin of another Tenant | any route above | 404 |

On 2027-02-01 Jordan marries and takes the family name "Lee-Tane". A saves the new name with the `PUT` of KY1. The verification of 2026-12-16 is kept as it was, with the name "Jordan Mere Lee" it verified. It no longer covers the name the record holds now:

- the evidence read returns the verification with `"matchesParticulars": false`, and the party with `"unverified": ["Name"]`;
- the date of birth did not change, so it is still covered;
- A sees the new passport, records it as a second document and records a second verification of `Name`. `unverified` is empty again. Both verifications are on the record.

What the example shows:

- **The document, its copy and the verification are three records.** A firm that keeps no copy records the first and the third; the Act asks for a record that lets the evidence be identified, and a copy is one way (§11).
- **A verification keeps what it verified.** A later change of the particulars does not change it, and it does not go on covering what it never saw.
- **The number is in front of a person only when they ask for it, and the asking is kept.**
- **Nothing else changed.** A Custodial account opens for Jordan on any of these days, as today.

---

## 2. Scope

**In**

- Domain: `IdentityDocument` with its `IdentityDocumentFile`s, `IdentityVerification`, `DocumentRead`; the enums `IdentityDocumentType`, `VerificationMethod`, `VerifiedParticular` and `DocumentReadKind`; what a verification covers.
- Application: six commands and four queries under `src/Application/DueDiligence/`, the port `IIdentityDocumentStore`, and the two reads of KY1 with their new fields.
- Infrastructure: the adapter of the port on a folder of its own, and its three settings.
- Database: one script for the five tables.
- HTTP: the ten routes of §8.
- Tests: §10, with the cross-tenant 404 and the 404 of another Adviser's Customer on every route.

**Out**

- The status of a record, the approval of a second person, the risk rating and the gate on Custodial accounts: KY3. Whether a record with something unverified can be submitted is decided there.
- A page: KY4. That item also decides how a copy is shown so that it does not stay in a browser. The staff pages are [adviser-portal-due-diligence.md](../adviser-portal/adviser-portal-due-diligence.md) (accepted 2026-12-14, landed 2026-12-14).
- A check that the evidence adds up to a pathway of the identity verification code of practice (R6). The pathways may become a help text in KY4 and a check later.
- A call to a provider of electronic identity checks: KY9. This slice lets a person record a check that was made outside the platform (R24). KY9 has its spec: an identity check that the `worker` sends, a verification that rests on it, and the link of an electronic verification ([due-diligence-identity-checks.md](due-diligence-identity-checks.md); accepted 2026-12-16, landed 2026-12-16).
- A verification of an address or of a source of funds: KY5. `Address` is a reserved name of what a verification verifies (R23). It has its spec: [due-diligence-enhanced.md](due-diligence-enhanced.md) (accepted 2026-12-14, landed 2026-12-14).
- A document of a company or a trust, and the evidence of a second person on a record: KY8. The evidence hangs on a party, so a further party gets it without a change of shape. KY8 has its spec: five entity document types, a verification on an entity, and a verification of a structure and of an authority ([due-diligence-entities.md](due-diligence-entities.md) R28 to R31; accepted 2026-12-15, landed 2026-12-15).
- Reading a document by machine, comparing a face with a photo, a liveness test (roadmap §7).
- A scan of an uploaded file for malware (R21, point 15).
- A search for the same name and date of birth under another Customer (R30, point 12).
- A file sent by the Customer: KY12.
- A notice to anyone. A list of the Customers with something unverified: KY3 and KY4.
- A line on a list for a document that has expired: KY7. This slice stores the expiry date and says whether it has passed (R11). KY7 has its spec: the review read of a record lists such a document, and nothing is raised by it ([due-diligence-review.md](due-diligence-review.md) R18; accepted 2026-12-15, landed 2026-12-15).
- The end of retention and a purge: KY16 (R39).
- Encryption of a copy or of a document number by the application. How the volume is protected is decided with [deployment.md](../deployment.md) before a real firm uses the platform (roadmap Q7; point 13).
- A backup of the folder of copies. The platform has no scheduled backup at all ([deployment.md](../deployment.md) §7).
- A seed. No seeded person gets evidence in this slice (point 19).
- A rule for the whole request log ([known issue](../known-issues/request-log-prints-record-requests.md)). The commands of this slice print no value (R38).

---

## 3. Stories

1. As an Adviser I record the passport my Customer showed me, upload a photo of it and say that I verified their name and date of birth from it, so that the firm can show later how it knew.
2. As an Adviser I record a verification from a certified copy, with who certified it and when.
3. As an Adviser whose firm uses an electronic check outside the platform, I record that check and its reference as the evidence.
4. As a TenantAdmin I open the copy of a document before I decide on a file, and the platform keeps that I did.
5. As a TenantAdmin I read who opened a copy or a full document number, and when.
6. As an Adviser I see at once that the name I verified last week was changed since, and what is not verified now.
7. As an Adviser who uploaded the wrong file, I remove it while nothing rests on it, and it is gone from the store.
8. As an Adviser I am told that another Customer of the firm has shown the same passport, without learning who when that Customer is not mine.
9. As a Customer I read that my passport was recorded and whether anything still has to be verified. I never see a copy, a number or what the firm wrote.
10. As the operator of the showcase I know that no file can be uploaded there.
11. As the firm I know that no document number, no copy and no note is in a log, a report or an event.
12. As the author of the next item I find, for each party, the verifications in force and what they cover.

---

## 4. Rules

### 4.1 Access

| ID | Rule |
| --- | --- |
| R1 | **Access.** No new permission. Every route of this spec is under `/users/customers/{customerId}/due-diligence` and takes `customers.manage` (TenantAdmin) or `customers.manage-own` (Adviser), with the scope of every `/users/customers` route (customers R17), except the list of reads (R33), which takes `customers.manage` only. Missing or dead Bearer → 401, never 302. A SystemAdmin and a Customer → 403. A disabled current Tenant → 403 (identity-auth §4.5). Every id in a path or a body is a PublicId. A Customer of another Tenant, a Customer who is not assigned to the calling Adviser, an id that is not a Customer, and an unknown id → 404, not 403. A party, a document, a copy or a verification that does not belong to the Customer in the path → 404. The staff routes of this spec that take the two names also take a third, `due-diligence.manage`, which a ComplianceOfficer holds, with every Customer of the Tenant in scope ; the list of reads (R33) takes `customers.manage` or `due-diligence.manage` ([compliance-role.md](compliance-role.md) R10, R11; accepted 2026-12-17, landed 2026-12-17). |
| R2 | **Who writes.** The Adviser of the Customer or a TenantAdmin. One person is enough: recording evidence is not the decision, and the second person comes with the decision in KY3 (roadmap P7, Q6). A Customer writes nothing and sends no file (roadmap Q13; custodial-roadmap D6). A ComplianceOfficer records evidence too, for any Customer of the Tenant ([compliance-role.md](compliance-role.md) R10; accepted 2026-12-17, landed 2026-12-17). |
| R3 | **A Disabled Customer.** Their evidence is read and written as that of an Active one (due-diligence-records R3). |
| R4 | **A record first.** Evidence hangs on a party, and a party exists once the record was written (due-diligence-records R7, R22). For a Customer with no record the evidence read returns no party (R31), and nothing can be added: there is no party id to add it to. |

### 4.2 Evidence, and what the platform does not judge

| ID | Rule |
| --- | --- |
| R5 | **Evidence of identity.** What a firm keeps to show how it knew that a party is who the particulars say: the identity documents of the party (§4.3), their copies (§4.4) and the verifications (§4.5). It belongs to a **party**, not to a submission: a passport that was seen once goes on supporting the record when an address changes later, and the Act does not ask a firm to verify again what it verified before (section 11(4)). A verification names the submission whose particulars it read and keeps the values it verified (R23), so what a later approval rests on can always be told (roadmap P4). |
| R6 | **The platform records the method and checks no pathway.** It does not check that the documents of a verification add up to a pathway of the Identity Verification Code of Practice 2026, that a document is of a kind the code lists, that it is valid, or that a certification is recent enough. A person of the firm judges that, under the firm's own programme (roadmap P1). The checks of this spec are of shape only: a field that must be there, a date that is a day, a method that names no document. A firm may follow the code, or verify "by some other equally effective means" (the Act, section 67(1)(b)); the record fits both. |

### 4.3 The identity document

| ID | Rule |
| --- | --- |
| R7 | **Identity document.** A record of one document about a party, as fields. It is created by `POST …/due-diligence/parties/{partyId}/documents` → 201 `{ id }` and is **written once**: no route changes its fields. A mistake is removed (R14) and recorded again. It keeps who recorded it and when. |
| R8 | **Type.** `type` is required, one of: `Passport`; `TravelDocument` (a certificate of identity, a refugee travel document, an emergency travel document); `NationalIdentityCard`; `DriverLicence`; `FirearmsLicence`; `BirthCertificate`; `CitizenshipCertificate`; `PhotoCard` (a card with a photo that is none of the above, such as a Kiwi Access Card); `BankDocument` (a card or a statement of a bank); `GovernmentDocument` (a document or a statement of a government agency); `Other`. Any other value → 400 `errors.Type`. The list names what a document is. It does not say which document is enough for what (R6). Seven more types are the **supporting documents**: `InvestmentStatement`, `IncomeDocument`, `FinancialAccounts`, `SaleAgreement`, `EstateDocument`, `ProfessionalLetter` and `UtilityDocument`. A document item carries `group`: `Identity` for the eleven above and `Supporting` for the seven ([due-diligence-enhanced.md](due-diligence-enhanced.md) R20; accepted 2026-12-14, landed 2026-12-14). Five more types are the **entity documents**: `TrustDeed`, `RegisterExtract`, `Constitution`, `OwnershipDocument` and `AuthorityDocument`, with the `group` `Entity` ([due-diligence-entities.md](due-diligence-entities.md) R28; accepted 2026-12-15, landed 2026-12-15). |
| R9 | **Fields by type.** `description`: trimmed, 1 to 200 characters, what the document is in words; required for `Other`, optional for the rest. `issuingCountry`: a code of `Countries` (instrument-tax-attributes R5, R6), stored upper case; required for every type but `Other`, where it may be `null` (a travel document of the United Nations has no country). `number` (R10): required for `Passport`, `TravelDocument`, `NationalIdentityCard`, `DriverLicence` and `FirearmsLicence`; refused for `BankDocument`; optional for the rest. `expiryDate` (R11): required for `Passport`, `TravelDocument`, `DriverLicence` and `FirearmsLicence`; optional for the rest. `issueDate` (R11) and `certification` (R12): optional for every type. A required field that is missing → 400 at its field (`errors.Description`, `errors.IssuingCountry`, `errors.Number`, `errors.ExpiryDate`). A body with any field this section does not name → 400. For a supporting document `description` is required, `number` is refused (400 `errors.Number`, `A supporting document takes no number.`), `issuingCountry` may be `null`, and the dates and the certification are optional ([due-diligence-enhanced.md](due-diligence-enhanced.md) R21; accepted 2026-12-14, landed 2026-12-14). An entity document takes the fields of a supporting document: `description` is required and `number` is refused, with the message `An entity document takes no number.` ([due-diligence-entities.md](due-diligence-entities.md) R28; accepted 2026-12-15, landed 2026-12-15). |
| R10 | **Number.** `number` is the number the document itself carries. Trimmed, 1 to 50 characters, stored as typed. The platform also stores a **normalised** form, the letters and digits of it in upper case, for R30 only; it is never returned. A `BankDocument` with a `number` → 400 `errors.Number`, `A bank document takes no number.`: the number of a card or of an account is not stored (the payer account of a deposit is masked on store for the same reason, deposit-matching R11). The number is returned in full by one read (R32) and masked by every other: its last four letters or digits as `****4321`, and `****` when it has fewer than five (the shape of deposit-matching R11). The IRD number is no number of a document: it is stored on the tax profile, masked by every read ([fund-tax-statements.md](fund-tax-statements.md) R4, R6; accepted 2026-12-28, landed 2026-12-28). |
| R11 | **Dates.** `issueDate` and `expiryDate` are days as `yyyy-MM-dd`. `issueDate` is from 1900-01-01 to the day after the current UTC day; `expiryDate` is from 1900-01-01 to 2200-12-31 and, when both are sent, not before `issueDate`; else 400 `errors.IssueDate` or `errors.ExpiryDate`. A read returns `expired`: `true` when `expiryDate` is before the current UTC day, `false` when it is not, `null` when there is no expiry date. An expired document is recorded as any other, and a verification may rest on it: whether to accept it is the firm's exception to decide (the code, paragraph 1.1.2 and its footnote). A document that expires later changes nothing: no verification is withdrawn, nothing is reopened (roadmap §2, "Ongoing"). An expired document on which a verification rests that the approved submission rests on is listed on the review read of the record, and raises no review reason ([due-diligence-review.md](due-diligence-review.md) R18; accepted 2026-12-15, landed 2026-12-15). |
| R12 | **Certification.** `certification` is `null` or `{ "certifierName", "capacity", "certifiedOn" }`: what the firm holds is a copy that a person certified as a true copy. `certifierName`: trimmed, 1 to 200 characters. `capacity`: trimmed, 1 to 100 characters, the capacity in which the person certified, in words ("Justice of the peace"); the platform holds no list of trusted referees. `certifiedOn`: a day from 1900-01-01 to the day after the current UTC day. All three are required when it is not `null`; else 400 `errors.CertifierName`, `errors.Capacity` or `errors.CertifiedOn`. |
| R13 | **How many.** A party holds at most 20 documents that are not removed. The twenty-first → 400 `errors.Documents`, `A party holds at most 20 documents.` |
| R14 | **Removal.** `DELETE …/due-diligence/documents/{documentId}` → 204, while no verification rests on the document; a withdrawn verification still rests on it. Otherwise → 409 `document_in_evidence`. A removal deletes the bytes of every copy from the store, then clears the number, its normalised form, the description, the dates and the certification of the row, and marks the document and its copies removed, with who and when. The row stays: that a document of that type was recorded and removed, with the reads of it (R34). A removed document is returned by no read but the list of its reads (R33), and every other route answers 404 for it. A second removal → 404. A document that a `Pending` identity check names is not removed either → 409 `document_in_evidence`; a person cancels the check first ([due-diligence-identity-checks.md](due-diligence-identity-checks.md) R26; accepted 2026-12-16, landed 2026-12-16). A document that came with the verification records of a verification by reliance is a document that verification rests on from then on, so it is not removed either ([due-diligence-reliance.md](due-diligence-reliance.md) R19; accepted and landed 2026-12-17). |

### 4.4 Copies

| ID | Rule |
| --- | --- |
| R15 | **Copy.** A file that shows an identity document: a photo, a scan or a PDF. It belongs to one document. A document needs none: a firm that keeps no copy still has the record (the Act, section 50(2)). A document holds at most 10 copies that are not removed; the eleventh → 400 `errors.Files`, `A document holds at most 10 copies.` |
| R16 | **Upload.** `POST …/due-diligence/documents/{documentId}/files` → 201 `{ id }`. The body is the bytes of one file and nothing else; it is not a form. `Content-Type` is `image/jpeg`, `image/png` or `application/pdf`; any other, or none → 415. The body is at most `DueDiligence:Documents:MaxFileBytes` bytes (R18); a longer one → 413, and the platform stops reading at the limit. An empty body → 400 `errors.Content`. The first bytes must be those of the declared type (`FF D8 FF`; `89 50 4E 47 0D 0A 1A 0A`; `%PDF-`), else 400 `errors.Content`, `The file is not of the declared type.` A file that is refused is stored nowhere. |
| R17 | **What is kept of a file.** The bytes, in the document store (§7.1); and in the database its PublicId, its content type, its size in bytes, the SHA-256 of the bytes, who uploaded it and when. No file name is kept or read: a file name often holds a person's name. The platform does not open, resize or convert the file. |
| R18 | **The upload can be off.** Three host settings of `webapi`: `DueDiligence:Documents:UploadEnabled` (`true` or `false`; unset means `false`), `DueDiligence:Documents:StorageRoot` (the folder of the store) and `DueDiligence:Documents:MaxFileBytes` (unset means 10,485,760; from 1 to 26,214,400). With the upload off, R16 → 409 `document_upload_off` and stores nothing; every other route works, so a host with the upload off still records documents as fields and verifications. With the upload on and no `StorageRoot`, or with a `MaxFileBytes` out of range, `webapi` stops at start-up and says which key. The evidence read tells a page the state (R31). The showcase runs with the upload off (roadmap Q16). A fourth setting, `DueDiligence:Documents:MaxArchiveBytes` (default 209,715,200; from 1,048,576 to 1,073,741,824), is the most that the copies of one archive of a due diligence file may add up to; a value outside its range stops `webapi` at start-up ([due-diligence-file-and-register.md](due-diligence-file-and-register.md) R16; accepted 2026-12-16, landed 2026-12-17). |
| R19 | **Adding and removing a copy.** A copy can be added to a document at any time, also after a verification rests on it; each copy keeps its own time. `DELETE …/due-diligence/documents/{documentId}/files/{fileId}` → 204 while no verification rests on the document, else 409 `document_in_evidence`. The bytes are deleted from the store first, then the copy is marked removed with who and when. A removed copy is returned by no read, and its routes answer 404. The same holds for a copy of a document that came with the verification records of a verification by reliance ([due-diligence-reliance.md](due-diligence-reliance.md) R19; accepted and landed 2026-12-17). |
| R20 | **Download.** `GET …/due-diligence/documents/{documentId}/files/{fileId}/content` → 200 with the bytes, the stored `Content-Type`, `Content-Disposition: attachment` with a file name made of the copy's id and the extension of its type, `Cache-Control: no-store` and `X-Content-Type-Options: nosniff`. The read is recorded first (R34). The platform compares the SHA-256 of what it read with the stored one; bytes that are missing from the store or that do not match → 409 `document_copy_unavailable`, and no byte is returned. Downloads work with the upload off. |
| R21 | **Not scanned.** The platform does not scan a file for malware in this slice. What limits the harm: only the people of R2 upload; three content types, checked by their first bytes; a size limit; the server never opens a file; a download is an attachment with `nosniff` and is never rendered by a page of `webapi`. A firm treats a copy as it treats an attachment of an email. A scan becomes necessary when a Customer can send a file (KY12). |

### 4.5 The verification

| ID | Rule |
| --- | --- |
| R22 | **Verification.** The statement of a person of the firm that they verified particulars of a party: which particulars (R23), by which method and from which documents (R24), on which day (R25), who says so (R26). It is created by `POST …/due-diligence/parties/{partyId}/verifications` → 201 `{ id }`. A party of the kind `Person` only. While the record is submitted, no verification is recorded: 400 `errors.Status` ([due-diligence-decision.md](due-diligence-decision.md) R8; accepted 2026-12-14, landed 2026-12-14). A verification may also be recorded on a party of the kind `Entity`, and only on a party that is in the current submission: for a former party → 400 `errors.Party` ([due-diligence-entities.md](due-diligence-entities.md) R29, R43; accepted 2026-12-15, landed 2026-12-15). |
| R23 | **What it verifies.** `verifies` is a list of one or two of `Name` and `DateOfBirth`, without a repeat; anything else → 400 `errors.Verifies`. `Address`, `SourceOfWealth` and `SourceOfFunds` are three more names, so the list has one to five: for `Address` the platform copies the lines and the country of the party's address, and for a source the text of the relationship, which is verified on the party of the role `Customer` only ([due-diligence-enhanced.md](due-diligence-enhanced.md) R23; accepted 2026-12-14, landed 2026-12-14; before it, `Address` was a reserved name). The body carries no name and no date of birth. The platform copies them from the party's particulars in the current submission of the record ([due-diligence-decision.md](due-diligence-decision.md) R4, R8; accepted 2026-12-14, landed 2026-12-14; before it, the submission in preparation was the only one): for `Name` the first name, the middle names and the family name as stored; for `DateOfBirth` the day. A particular that is not filled in (`Name` with no family name; `DateOfBirth` with none) → 400 `errors.Verifies`, `Verifies names a particular the record does not hold.` The body carries `rowVersion`, the row version of the record that the staff read of KY1 returned; a stale one → 409 `stale_row_version`. So a verification is of the particulars the person had in front of them. Writing a verification does not change the row version of the record, and neither does any other write of this spec. Two more names are `Structure`, on an entity, and `Authority`, on a party that acts on behalf, so the list has one to seven. `Name` on an entity copies the legal name and the registration number, and `DateOfBirth` is not taken on an entity; `note` is also required with `Structure` ([due-diligence-entities.md](due-diligence-entities.md) R29; accepted 2026-12-15, landed 2026-12-15). |
| R24 | **Method.** `method` is required, one of four. `InPerson`: the documents were seen with the person present. `CertifiedCopy`: the firm received a certified copy of the documents. `Electronic`: an electronic source or an identity service answered. `Other`: anything else, such as an exception the firm's programme allows. `documents` is a list of 0 to 5 ids of documents of the same party that are not removed, without a repeat; else 400 `errors.Documents`. `InPerson` and `CertifiedCopy` need at least one document, and `CertifiedCopy` at least one that has a `certification`; else 400 `errors.Documents`. `source`: trimmed, 1 to 200 characters, the source or the service that answered; required for `Electronic`, refused for the others; `sourceReference`: trimmed, 1 to 100 characters, the reference that service gave for the check; optional for `Electronic`, refused for the others; else 400 `errors.Source` or `errors.SourceReference`. `note`: trimmed, 1 to 1,000 characters; required for `Other` (it says what was done), optional for the rest; else 400 `errors.Note`. An `Electronic` verification of this slice is a record a person types. The platform calls no provider (KY9). `note` is also required when `verifies` names `SourceOfWealth` or `SourceOfFunds`: it says what the documents showed and what the person concluded ([due-diligence-enhanced.md](due-diligence-enhanced.md) R24; accepted 2026-12-14, landed 2026-12-14). From identity checks on, a verification of any method may also name `identityChecks`: 0 to 5 answered identity checks of the same party and of the same name and date of birth, when it verifies `Name` or `DateOfBirth`. An `Electronic` verification then names at least one identity check or a `source`, and with a check `source` is optional. An `Electronic` verification may also carry `link`, what binds the person to the identity that was verified: a mechanism (`Biometric`, `FirstPayment`, `InPersonVisit` or `Other`), a note, and the day it was made, or none while the link is open ([due-diligence-identity-checks.md](due-diligence-identity-checks.md) R23, R24, R27; accepted 2026-12-16, landed 2026-12-16). A fifth method is `Reliance`: another firm did the due diligence, and the firm relies on it. Such a verification names `relianceArrangement`, an inward reliance arrangement of the Tenant that is in force; it needs no document and may carry `sourceReference`, the reference the other firm uses; `source` and `link` are refused for it, and `relianceArrangement` for every other method ([due-diligence-reliance.md](due-diligence-reliance.md) R13, R14; accepted and landed 2026-12-17). |
| R25 | **The day.** `verifiedOn` is required: the day the person verified, as `yyyy-MM-dd`, from 1900-01-01 to the day after the current UTC day; else 400 `errors.VerifiedOn`. It may be earlier than the day of the write: a meeting is often recorded later. The day after the UTC day is allowed, here and in R11 and R12, because a day begins in New Zealand twelve or thirteen hours before it begins in UTC, and a Tenant has no time zone. |
| R26 | **Who.** The person who verified is the caller. The verification keeps their id and their name as it was at the write, and the time of the write. No field names another person. With the method `Reliance` the caller says that another firm verified and that the firm relies on it. The caller is still the person who says so, and the verification also keeps the name of the other firm as it was at the write ([due-diligence-reliance.md](due-diligence-reliance.md) R14, R15; accepted and landed 2026-12-17). |
| R27 | **Kept as written.** No route changes or deletes a verification. `POST …/due-diligence/verifications/{verificationId}/withdraw` with `{ "reason" }` (trimmed, 1 to 1,000 characters, else 400 `errors.Reason`) → 204: the verification is **withdrawn**, with who, when and why. It stays on the record and on the evidence read. Anyone of R2 may withdraw, not only the person who recorded it. A second withdrawal → 400 `errors.Verification`, `The verification is already withdrawn.` A withdrawal is not undone; the person records a new verification. While the record is submitted, no verification is withdrawn: 400 `errors.Status` ([due-diligence-decision.md](due-diligence-decision.md) R8; accepted 2026-12-14, landed 2026-12-14). The withdrawal of a verification that the approved submission rests on raises a review reason, `EvidenceWithdrawn` ([due-diligence-review.md](due-diligence-review.md) R14; accepted 2026-12-15, landed 2026-12-15). |
| R28 | **In force, covers, unverified.** A verification is **in force** while it is not withdrawn. It **covers** `Name` when it is in force, verified `Name`, and the three name fields it kept equal the party's now, character for character, a missing field equal to a missing one. It covers `DateOfBirth` in the same way. `matchesParticulars` on a verification is `true` when every particular it verified equals the party's now. `unverified` on a party is the list, in the order `Name`, `DateOfBirth`, of those no verification covers. A party with no particulars, and a Customer with no record, have both. It is worked out at the read and is not stored. "Now" is the current submission of the record ([due-diligence-decision.md](due-diligence-decision.md) R4, R8; accepted 2026-12-14, landed 2026-12-14). From enhanced due diligence on, `unverified` lists what the level of the current submission asks for and nothing covers, in the order `Name`, `DateOfBirth`, `Address`, `SourceOfWealth`, `SourceOfFunds`: every level asks for the first two, and the enhanced level also for the address and for each source the firm examines. A verification covers `Address` while the lines and the country it kept equal the party's now, and a source while the text it kept equals the record's, character for character ([due-diligence-enhanced.md](due-diligence-enhanced.md) R17, R25; accepted 2026-12-14, landed 2026-12-14). With entities and related parties, what a level asks of each party is the table of [due-diligence-entities.md](due-diligence-entities.md) R30: of the Customer party and of each related party under due diligence, and nothing of any other party; a trust whose enhanced part says that the firm is satisfied without verification is asked for no address and no source (R27 there; accepted 2026-12-15, landed 2026-12-15). |
| R29 | **Nothing follows from it.** No flow reads `unverified` in this slice: nothing is refused, opened or stopped by it, and `missing` of KY1 does not change (due-diligence-records R18, R19). An empty `unverified` means that a person of the firm said they verified. It does not mean that the identity is verified as the law asks, or that the file is approved (roadmap P1, P9). One rule reads it since: a record with something unverified is not submitted ([due-diligence-decision.md](due-diligence-decision.md) R7, R9; accepted 2026-12-14, landed 2026-12-14). |

### 4.6 The same document under another Customer

| ID | Rule |
| --- | --- |
| R30 | **Same number.** Every document item carries `sameNumber`: `{ "customers": [...], "elsewhere": true | false }`. Another document matches when it is not removed, belongs to a party of another record of the same Tenant, and has the same `type`, the same `issuingCountry` and the same normalised number (R10). A document with no number matches nothing. `customers` holds `{ id, name }` of each Customer with a match whom the caller can read: for a TenantAdmin all of them, for an Adviser their own. `elsewhere` is `true` when a match belongs to a Customer the caller cannot read; it is always `false` for a TenantAdmin. A match refuses nothing: it is a fact for a person to look at (roadmap P1), and one person may rightly be a party of two records later (KY8). Nothing is compared across Tenants. The platform does not look for the same name and date of birth. |

### 4.7 The reads

| ID | Rule |
| --- | --- |
| R31 | **The evidence read.** `GET …/due-diligence/evidence` → 200 with the item of §8.1: `parties`, one entry per party of the record with `id`, `kind`, `role`, `unverified`, `documents` and `verifications`; and `upload`, `{ "enabled", "maxFileBytes", "contentTypes" }` (R18, R16). A document: `id`, `type`, `description`, `issuingCountry`, `issuingCountryName`, `number` masked (R10), `issueDate`, `expiryDate`, `expired`, `certification`, `inEvidence` (`true` when a verification rests on it), `sameNumber`, `copies` (each `id`, `contentType`, `sizeBytes`, `sha256` as 64 hexadecimal characters, `uploadedBy`, `uploadedAt`), `recordedBy`, `recordedAt`. A verification: `id`, `method`, `verifies`, `verified` (`firstName`, `middleNames`, `familyName`, `dateOfBirth`: what it kept), `matchesParticulars`, `documents` (ids), `verifiedOn`, `source`, `sourceReference`, `note`, `verifiedBy`, `recordedAt`, `withdrawn` (`null`, or `{ by, at, reason }`). Documents and verifications are ordered oldest first. Removed documents and removed copies are not returned. A person is `{ id, name }`; `verifiedBy.name` is the name the verification kept. For a Customer with no record: `parties` empty. This read is not recorded: it holds no full number and no copy. Each document also carries `group`, and `verified` on a verification also `address`, `sourceOfWealth` and `sourceOfFunds` ([due-diligence-enhanced.md](due-diligence-enhanced.md) R36; accepted 2026-12-14, landed 2026-12-14). It returns one entry for each party of the record, the former ones too, with `former` and, for a party in the current submission, `underDueDiligence`; `verified` also carries what a verification kept of an entity, of a structure and of an authority, and a document of an entity type has the group `Entity` ([due-diligence-entities.md](due-diligence-entities.md) R43; accepted 2026-12-15, landed 2026-12-15). It also returns `identityCheckProvider`; on each party `identityChecks` and `linkOpen`; and on each verification `identityChecks` and `link` ([due-diligence-identity-checks.md](due-diligence-identity-checks.md) R32; accepted 2026-12-16, landed 2026-12-16). A verification item also carries `reliance`: `null`, or the reliance arrangement with the firm name the verification kept and the state of its verification records; and each party entry `reliedOn` and `relianceRecordsAwaited` ([due-diligence-reliance.md](due-diligence-reliance.md) R32; accepted and landed 2026-12-17). An entry of a former party carries `name`, the name it had in the latest submission that held it ([due-diligence-entities.md](due-diligence-entities.md) R43, by [adviser-portal-due-diligence-entities.md](../adviser-portal/adviser-portal-due-diligence-entities.md) S1; accepted 2026-12-18). |
| R32 | **One document, in full.** `GET …/due-diligence/documents/{documentId}` → 200 with the document item of R31 and `number` in full. It is the only response that holds a full document number, and every call of it is recorded (R34). |
| R33 | **The reads of a document.** `GET …/due-diligence/documents/{documentId}/reads` → 200 for a TenantAdmin (`customers.manage`); an Adviser → 403. An envelope of `{ kind, fileId, readBy, readAt }`, newest first, paged as every list. `kind` is `Number` or `Copy`; `fileId` is the copy, `null` for `Number`. It also answers for a removed document. A ComplianceOfficer reads it too, with `due-diligence.manage` ([compliance-role.md](compliance-role.md) R10; accepted 2026-12-17, landed 2026-12-17). |
| R34 | **A read is recorded before anything is returned.** The read of R32 and the download of R20 each write one row: the document, the copy if any, the kind, the caller and the time. The row is committed before the response is produced; when it cannot be written, nothing is returned. A recorded read is never changed or deleted. Not recorded: the evidence read, an upload, and the write of a document, whose response holds no number. An archive of a due diligence file writes one such row of the kind `Copy`, by the person who made the file, for each copy it holds, before its first byte is sent ([due-diligence-file-and-register.md](due-diligence-file-and-register.md) R16, R17; accepted 2026-12-16, landed 2026-12-17). |
| R35 | **The Customer's own read.** `GET /users/me/due-diligence` (due-diligence-records R24) gains two fields on its party entry: `unverified` (R28) and `documents`, a list of `{ type, recordedAt }` for each document of the party that is not removed, oldest first. Nothing else of the evidence reaches a Customer: no number, masked or not, no description, no copy, no verification, no name of who recorded what, no reason of a withdrawal (roadmap P8, Q13). With no record: `parties` is empty as today. No route gives a Customer a copy. `documents` lists identity documents only and `unverified` only `Name` and `DateOfBirth`, also for a record at the enhanced level: a Customer reads no supporting document ([due-diligence-enhanced.md](due-diligence-enhanced.md) R37; accepted 2026-12-14, landed 2026-12-14). For a `Company`, a `Trust` and a record with related parties, each party entry lists the documents of the groups `Identity` and `Entity`, and `unverified` takes the names `Name`, `DateOfBirth`, `Structure` and `Authority` ([due-diligence-entities.md](due-diligence-entities.md) R44; accepted 2026-12-15, landed 2026-12-15). |
| R36 | **The staff read of KY1.** `GET /users/customers/{customerId}/due-diligence` gains `unverified` on its party entry. The write of KY1 does not take the field: a body that carries it → 400, as any field it does not name (due-diligence-records R22). |

### 4.8 What never leaves, and what stays

| ID | Rule |
| --- | --- |
| R37 | **Nowhere else.** A document, its number, a copy, a verification and a recorded read are returned by the routes of this spec and by nothing else: no list of Customers, no report, no export, no other item. No domain event and no outbox event is raised by a write of this spec, so nothing carries them to another process. The `worker` and the simulator do not read the document store, and it is not mounted into them. From identity checks on, the `worker` reads the number of a document that an identity check names and sends it, with the type, the issuing country and the expiry date, to the identity check provider of the Tenant's connection; it keeps the number nowhere, and it still does not read the document store ([due-diligence-identity-checks.md](due-diligence-identity-checks.md) R18, R45; accepted 2026-12-16, landed 2026-12-16). One document prints the evidence since, the due diligence file of a Customer, for a holder of `due-diligence.file`: every document with its number masked, every verification, and in an archive the copies; it holds no full number. The register prints nothing of the evidence ([due-diligence-file-and-register.md](due-diligence-file-and-register.md) R53; accepted 2026-12-16, landed 2026-12-17). A third document prints evidence since, the reliance file, for a holder of `due-diligence.file`: the verifications that the approved submission rests on and their documents, with masked numbers, and in an archive their copies, each a recorded read ([due-diligence-reliance.md](due-diligence-reliance.md) R25 to R27; accepted and landed 2026-12-17). |
| R38 | **Not in a log.** No log line, validation message or problem detail carries a document number, a description, a certifier's name, a source, a note, a reason, a verified name or date of birth, or a byte of a file. A validation message names the field and the rule, never the value. The request log names the command, the caller, the Customer and the ids of the path, and none of the values of the body; the commands of this slice are classes whose `ToString()` prints that and nothing else ([known issue](../known-issues/request-log-prints-record-requests.md)). The store logs a key, never a path that names a person: no key does (§7.1). A test proves it for writes that succeed and writes that fail. |
| R39 | **What stays.** Evidence is kept: a verification for ever, withdrawn or not; a document and its copies while a verification rests on it. The only removals are R14 and R19, of what no verification rests on. The records of how an identity was verified are kept for at least 5 years after the end of the business relationship, and destroyed after that unless there is a lawful reason to keep them (the Act, sections 50(3) and 54); this slice deletes nothing by a date, and the removal after that time is KY16. Since then the day through which the records of a Customer who has left are kept is shown, as the keep-until day; nothing is removed on it, and the removal is still KY16 ([due-diligence-file-and-register.md](due-diligence-file-and-register.md) R9, R56; accepted 2026-12-16, landed 2026-12-17). |

Policies: none added.

---

## 5. Domain

| Type | Kind | Notes |
| --- | --- | --- |
| `IdentityDocument` | aggregate (new) | Tenant, the party, `Type`, `Description`, `IssuingCountry`, `Number` and its normalised form, `IssueDate`, `ExpiryDate`, `DocumentCertification?`, its files, who recorded it and when, who removed it and when. `Record(…)` holds R8 to R12. `AddFile(…)` holds R15. `Remove(by, at)` and `RemoveFile(…)` hold the clearing of R14 and R19; whether a verification rests on it is given to them by the handler. `MaskedNumber()` is R10. `IsExpired(today)` is R11 |
| `IdentityDocumentFile` | entity (new), child | `PublicId`, `ContentType`, `SizeBytes`, `Sha256`, `StorageKey`, who uploaded it and when, who removed it and when |
| `DocumentCertification` | value object (new) | `CertifierName`, `Capacity`, `CertifiedOn`. Holds R12 |
| `IdentityVerification` | aggregate (new) | Tenant, the party, the submission it read, `Method`, what it verifies, the name and the date of birth it kept, the documents it rests on, `VerifiedOn`, `Source`, `SourceReference`, `Note`, the verifier's id and name, the time, and the withdrawal. `Record(…)` holds R23 to R26. `Withdraw(by, at, reason)` holds R27. `Covers(particular, PersonParticulars)` is R28 |
| `DocumentRead` | entity (new), written once | The document, the copy if any, `Kind`, who, when |
| `IdentityDocumentType` | enum (new) | The eleven names of R8 |
| `VerificationMethod` | enum (new) | `InPerson`, `CertifiedCopy`, `Electronic`, `Other` |
| `VerifiedParticular` | enum (new) | `Name`, `DateOfBirth`. Reserved name, accepted by no write: `Address` |
| `DocumentReadKind` | enum (new) | `Number`, `Copy` |
| `DueDiligenceRecord`, `DueDiligenceParty`, `PersonParticulars` | — | Unchanged. The evidence refers to a party and reads the particulars; it is not a child of the record, and its writes do not change the record's row version (R23) |

Invariants:

- A document, a verification and the party they name are of one Tenant and of one record.
- A document that is removed has no number, no description, no date and no certification, and each of its copies is removed.
- A document on which a verification rests is not removed and loses no copy.
- A verification verifies at least one particular, and keeps a family name when it verifies `Name` and a day when it verifies `DateOfBirth`.
- A verification rests only on documents of its own party.
- A withdrawn verification has who, when and why, all three.
- `Covers` depends on the verification and the particulars it is given, and on nothing else: no clock, no store.

Domain events:

- None.

Update [domain-model.md](../domain-model.md) in the same change.

---

## 6. Database

| Table | Change | Index / FK |
| --- | --- | --- |
| `DueDiligenceDocuments` | add. `Id`, `PublicId`, `TenantId`, `PartyId`, `Type int`, `Description nvarchar(200) NULL`, `IssuingCountry char(2) NULL`, `Number nvarchar(50) NULL`, `NumberNormalized nvarchar(50) NULL`, `IssueDate date NULL`, `ExpiryDate date NULL`, `CertifierName nvarchar(200) NULL`, `CertifierCapacity nvarchar(100) NULL`, `CertifiedOn date NULL`, `RecordedByUserId`, `RecordedAt`, `RemovedByUserId NULL`, `RemovedAt NULL`. RowVersion + audit | `PublicId` unique. Unique `(TenantId, Id)`. FK `(TenantId, PartyId)` → `DueDiligenceParties`; `(TenantId, RecordedByUserId)` and `(TenantId, RemovedByUserId)` → `Users`. Index `(PartyId)`. Filtered index `(TenantId, Type, IssuingCountry, NumberNormalized) WHERE NumberNormalized IS NOT NULL`, for R30. CHECK `Type` 0 to 10; CHECK `Number` and `NumberNormalized` both set or both null; CHECK the three certification columns all set or all null; CHECK `RemovedByUserId` and `RemovedAt` both set or both null; CHECK a removed row has no `Number`, `Description`, `IssueDate`, `ExpiryDate` and no certification; CHECK `ExpiryDate >= IssueDate` when both are set |
| `DueDiligenceDocumentFiles` | add. `Id`, `PublicId`, `TenantId`, `DocumentId`, `ContentType varchar(20)`, `SizeBytes int`, `Sha256 binary(32)`, `StorageKey varchar(80)`, `UploadedByUserId`, `UploadedAt`, `RemovedByUserId NULL`, `RemovedAt NULL`. Audit | `PublicId` unique. `StorageKey` unique. Unique `(TenantId, Id)`. FK `(TenantId, DocumentId)` → `DueDiligenceDocuments`; the two user columns → `Users`. Index `(DocumentId)`. CHECK `ContentType` one of the three; CHECK `SizeBytes > 0`; CHECK the removal pair |
| `DueDiligenceVerifications` | add. `Id`, `PublicId`, `TenantId`, `PartyId`, `SubmissionId`, `Method int`, `VerifiesName bit`, `VerifiesDateOfBirth bit`, `FirstName nvarchar(100) NULL`, `MiddleNames nvarchar(100) NULL`, `FamilyName nvarchar(100) NULL`, `DateOfBirth date NULL`, `VerifiedOn date`, `Source nvarchar(200) NULL`, `SourceReference nvarchar(100) NULL`, `Note nvarchar(1000) NULL`, `VerifiedByUserId`, `VerifiedByName nvarchar(200)`, `RecordedAt`, `WithdrawnByUserId NULL`, `WithdrawnAt NULL`, `WithdrawalReason nvarchar(1000) NULL`. RowVersion + audit | `PublicId` unique. Unique `(TenantId, Id)`. FK `(TenantId, PartyId)` → `DueDiligenceParties`; `(SubmissionId, PartyId)` → `DueDiligencePersonParticulars`; the two user columns → `Users`. Index `(PartyId)`. CHECK `Method` 0 to 3; CHECK `VerifiesName = 1 OR VerifiesDateOfBirth = 1`; CHECK `FamilyName` set when `VerifiesName = 1`, and the three name columns null when it is 0; CHECK `DateOfBirth` set iff `VerifiesDateOfBirth = 1`; CHECK `Source` set iff `Method = 2`; CHECK `SourceReference` only when `Method = 2`; CHECK `Note` set when `Method = 3`; CHECK the three withdrawal columns all set or all null |
| `DueDiligenceVerificationDocuments` | add. `VerificationId`, `DocumentId`, `TenantId` | PK `(VerificationId, DocumentId)`. FK `(TenantId, VerificationId)` → `DueDiligenceVerifications`; `(TenantId, DocumentId)` → `DueDiligenceDocuments`. Index `(DocumentId)`, for "a verification rests on it" |
| `DueDiligenceDocumentReads` | add. `Id`, `TenantId`, `DocumentId`, `FileId NULL`, `Kind int`, `ReadByUserId`, `ReadAt` | Unique `(TenantId, Id)`. FK `(TenantId, DocumentId)` → `DueDiligenceDocuments`; `(TenantId, FileId)` → `DueDiligenceDocumentFiles`; `(TenantId, ReadByUserId)` → `Users`. Index `(DocumentId, ReadAt)`. CHECK `Kind` 0 or 1; CHECK `FileId` set iff `Kind = 1` |

Every FK is RESTRICT. No back-fill: no party has evidence. That a verification names only documents of its own party is held by the domain and the handler; the tables do not hold it.

The number of a document and the verified name are plain columns, as the number of a nominated bank account is. Nothing encrypts them in the application (point 13).

The country is not a foreign key: `Countries` is a constant list in Domain (instrument-tax-attributes R6).

Script: `database/schema/0083_due_diligence_evidence.sql`.

Update [database-design.md](../database-design.md) in the same change. Do not add EF migrations.

---

## 7. Application use cases

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Command | `RecordIdentityDocument` (new) | id | R1 to R4, R7 to R13 |
| Command | `RemoveIdentityDocument` (new) | none | R1, R14 |
| Command | `UploadIdentityDocumentFile` (new) | id | R1, R15 to R18 |
| Command | `RemoveIdentityDocumentFile` (new) | none | R1, R19 |
| Command | `RecordIdentityVerification` (new) | id | R1 to R4, R22 to R26 |
| Command | `WithdrawIdentityVerification` (new) | none | R1, R27 |
| Query | `GetCustomerEvidence` (new) | the item of R31 | R1, R28, R30, R31 |
| Query | `GetIdentityDocument` (new) | the item of R32 | R1, R32, R34. It writes a `DocumentRead` |
| Query | `DownloadIdentityDocumentFile` (new) | the bytes and their type | R1, R20, R34. It writes a `DocumentRead` |
| Query | `GetIdentityDocumentReads` (new) | envelope | R1, R33 |
| Query | `GetCustomerDueDiligence`, `GetMyDueDiligence` (changed) | their items with the new fields | R35, R36 |

The feature folder is `src/Application/DueDiligence/`, that of KY1; the feature partition stays `DueDiligence`. Every use case loads the Customer with the scope of the Customer routes, through the load KY1 uses, and gets the same 404.

Two queries write a row. They are queries because what they return is what the caller asked for; the row is the platform's own record of the asking (R34).

Where each rule lives:

| Rule | Where |
| --- | --- |
| The shape of a document and of a certification (R8 to R12) | `IdentityDocument` and `DocumentCertification` in Domain; the validator reports what the domain refuses, as in KY1 |
| The mask (R10) | `IdentityDocument.MaskedNumber()`, with the mask of deposit-matching R11 if one helper serves both |
| The content type, the first bytes, the size (R16) | The upload handler, before the store is called |
| Whether a verification rests on a document (R14, R19) | The handler asks the database and tells the aggregate |
| What a verification copies and covers (R23, R28) | `IdentityVerification` in Domain |
| The same number (R30) | The evidence query, one lookup on the filtered index for the documents of the page |
| Who may, and the 404s (R1) | Every command and query |
| Nothing of a value in the request log (R38) | Each command is a class whose `ToString()` names the command and the ids of the path |

### 7.1 The document store

A port of its own, beside `IReportFileStore` and sharing nothing with it (roadmap Q7):

```text
IIdentityDocumentStore
  SaveAsync(key, content, cancellationToken)
  OpenReadAsync(key, cancellationToken)   → the bytes, or nothing when the key holds none
  DeleteIfExistsAsync(key, cancellationToken)
```

| | |
| --- | --- |
| Key | `{tenantPublicId}/{filePublicId}`: two ids in the `D` format, no extension. The adapter refuses any other shape. A key names no person, no Customer, no document type and no file name |
| Adapter | `IdentityDocumentFileStore` in Infrastructure: files in the folder `DueDiligence:Documents:StorageRoot` |
| Where | A folder that is not under the report store's root. `webapi` only: it is the one host that reads or writes a copy |
| Order of a save | The bytes are saved under the key, then the row is inserted. When the insert fails the bytes are deleted. A row never names bytes that were not saved; bytes without a row may be left by a crash and name nobody |
| Order of a removal | The bytes are deleted, then the row is marked. A crash between the two leaves a copy that answers `document_copy_unavailable`, never a removed copy whose bytes can still be read |
| Protection | The folder is read by the process of `webapi` and by whoever administers the host. The application does not encrypt the files (point 13) |

The report store cannot hold a copy by mistake: its adapter refuses every key that is not `{tenant}/{execution}.pdf`.

---

## 8. API

Every route is under `/users/customers/{customerId}/due-diligence`; the table leaves that prefix out.

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| GET | `/evidence` | `customers.manage` or `customers.manage-own` | 200 item (R31) | 401 / 403 / 404 |
| POST | `/parties/{partyId}/documents` | the same | 201 `{ id }` (R7) | 400 / 401 / 403 / 404 |
| GET | `/documents/{documentId}` | the same | 200 item, the number in full; recorded (R32) | 401 / 403 / 404 |
| DELETE | `/documents/{documentId}` | the same | 204 (R14) | 401 / 403 / 404 / 409 |
| GET | `/documents/{documentId}/reads` | `customers.manage` | 200 envelope (R33) | 401 / 403 / 404 |
| POST | `/documents/{documentId}/files` | `customers.manage` or `customers.manage-own` | 201 `{ id }` (R16) | 400 / 401 / 403 / 404 / 409 / 413 / 415 |
| GET | `/documents/{documentId}/files/{fileId}/content` | the same | 200 bytes; recorded (R20) | 401 / 403 / 404 / 409 |
| DELETE | `/documents/{documentId}/files/{fileId}` | the same | 204 (R19) | 401 / 403 / 404 / 409 |
| POST | `/parties/{partyId}/verifications` | the same | 201 `{ id }` (R22) | 400 / 401 / 403 / 404 / 409 |
| POST | `/verifications/{verificationId}/withdraw` | the same | 204 (R27) | 400 / 401 / 403 / 404 |

Changed: `GET /users/customers/{customerId}/due-diligence` (R36) and `GET /users/me/due-diligence` (R35).

Both BFFs proxy the prefix `/users` already (bff-adviser-portal R20, bff-customer-portal R20), so no allow-list changes. The Customer Portal's BFF forwards the routes above too, and `webapi` answers 403 to a Customer. No portal calls a route of this slice.

### 8.1 Bodies

A document, `POST …/parties/{partyId}/documents`, here a certified copy of a driver licence:

```json
{
  "type": "DriverLicence",
  "description": null,
  "issuingCountry": "NZ",
  "number": "DX123456",
  "issueDate": "2021-09-10",
  "expiryDate": "2031-09-10",
  "certification": {
    "certifierName": "Alex Referee",
    "capacity": "Justice of the peace",
    "certifiedOn": "2026-11-28"
  }
}
```

A verification, `POST …/parties/{partyId}/verifications`, of a check a provider made outside the platform:

```json
{
  "verifies": ["Name", "DateOfBirth"],
  "method": "Electronic",
  "documents": [],
  "verifiedOn": "2026-12-16",
  "source": "Example Identity Service",
  "sourceReference": "CHK-0000123",
  "note": "Linked by a first payment from a bank account in the Customer's name.",
  "rowVersion": "<base64>"
}
```

A withdrawal, `POST …/verifications/{verificationId}/withdraw`:

```json
{ "reason": "The passport was recorded for the wrong Customer." }
```

The evidence item, `GET …/evidence`, after §1.1 step 3:

```json
{
  "parties": [
    {
      "id": "0b9f3c52-7d1e-4a86-9c15-2e6a4f7b8d90",
      "kind": "Person",
      "role": "Customer",
      "unverified": [],
      "documents": [
        {
          "id": "7c1d…",
          "type": "Passport",
          "description": null,
          "issuingCountry": "NZ",
          "issuingCountryName": "New Zealand",
          "number": "****4321",
          "issueDate": "2022-05-04",
          "expiryDate": "2032-05-04",
          "expired": false,
          "certification": null,
          "inEvidence": true,
          "sameNumber": { "customers": [], "elsewhere": false },
          "copies": [
            {
              "id": "e4a2…",
              "contentType": "image/jpeg",
              "sizeBytes": 2483112,
              "sha256": "<64 hexadecimal characters>",
              "uploadedBy": { "id": "<user publicId>", "name": "Alex Adviser" },
              "uploadedAt": "2026-12-16T01:31:00Z"
            }
          ],
          "recordedBy": { "id": "<user publicId>", "name": "Alex Adviser" },
          "recordedAt": "2026-12-16T01:30:00Z"
        }
      ],
      "verifications": [
        {
          "id": "a90b…",
          "method": "InPerson",
          "verifies": ["Name", "DateOfBirth"],
          "verified": {
            "firstName": "Jordan",
            "middleNames": "Mere",
            "familyName": "Lee",
            "dateOfBirth": "1984-03-17"
          },
          "matchesParticulars": true,
          "documents": ["7c1d…"],
          "verifiedOn": "2026-12-16",
          "source": null,
          "sourceReference": null,
          "note": null,
          "verifiedBy": { "id": "<user publicId>", "name": "Alex Adviser" },
          "recordedAt": "2026-12-16T01:33:00Z",
          "withdrawn": null
        }
      ]
    }
  ],
  "upload": {
    "enabled": true,
    "maxFileBytes": 10485760,
    "contentTypes": ["image/jpeg", "image/png", "application/pdf"]
  }
}
```

A verification that verified only `DateOfBirth` has `null` for the three name fields of `verified`, and one that verified only `Name` has `null` for `dateOfBirth`.

One document in full, `GET …/documents/{documentId}`: the document object above with `"number": "LM654321"`.

A read, in the envelope of `GET …/documents/{documentId}/reads`:

```json
{
  "kind": "Copy",
  "fileId": "e4a2…",
  "readBy": { "id": "<user publicId>", "name": "Taylor Admin" },
  "readAt": "2026-12-17T03:05:00Z"
}
```

The party entry of the Customer's own item, `GET /users/me/due-diligence`, with its two new fields:

```json
{
  "kind": "Person",
  "role": "Customer",
  "person": { "firstName": "Jordan", "middleNames": "Mere", "familyName": "Lee", "dateOfBirth": "1984-03-17", "address": { "lines": ["12 Example Street", "Kelburn", "Wellington 6012"], "country": "NZ", "countryName": "New Zealand" } },
  "unverified": [],
  "documents": [
    { "type": "Passport", "recordedAt": "2026-12-16T01:30:00Z" }
  ]
}
```

### 8.2 Errors

| Case | Answer |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| A SystemAdmin or a Customer on any route of §8; an Adviser on the reads of a document | 403 |
| A caller of a disabled Tenant | 403 |
| A Customer of another Tenant; a Customer not assigned to the calling Adviser; an id that is not a Customer; an unknown id; a party, document, copy or verification of another Customer; a removed document or copy (but R33) | 404, not 403 |
| A document with an unknown `type`; a required field of R9 missing; a country that is not in `Countries` | 400 at its field |
| A `BankDocument` with a number; a number longer than 50 characters | 400 `errors.Number` |
| A date that is no day or is out of its range; an expiry date before the issue date | 400 at its field |
| A certification with one of its three fields missing | 400 at that field |
| The twenty-first document of a party | 400 `errors.Documents` |
| The eleventh copy of a document | 400 `errors.Files` |
| An upload with no `Content-Type`, or one that is not of the three | 415 |
| An upload longer than the limit | 413 |
| An empty upload; bytes that are not of the declared type | 400 `errors.Content` |
| An upload while the host has the upload off | 409 `document_upload_off` |
| Removing a document, or a copy of one, on which a verification rests | 409 `document_in_evidence` |
| A copy whose bytes are missing from the store or do not match their hash | 409 `document_copy_unavailable` |
| `verifies` empty, with a repeat, with `Address` or an unknown name, or naming a particular the record does not hold | 400 `errors.Verifies` |
| An unknown `method` | 400 `errors.Method` |
| `documents` with a repeat, a sixth entry, a removed document or a document of another party; none for `InPerson` or `CertifiedCopy`; no certified one for `CertifiedCopy` | 400 `errors.Documents` |
| `source` missing for `Electronic` or sent for another method; `sourceReference` sent for another method | 400 `errors.Source` / `errors.SourceReference` |
| `note` missing for `Other`; a text longer than its limit | 400 at its field |
| `verifiedOn` missing, no day, or out of its range | 400 `errors.VerifiedOn` |
| `rowVersion` not in the body of a verification | 400 `errors.RowVersion` |
| A stale `rowVersion` on a verification | 409 `stale_row_version` |
| Withdrawing without a reason | 400 `errors.Reason` |
| Withdrawing a withdrawn verification | 400 `errors.Verification` |
| Any field a rule does not name | 400 |

No message repeats a value that was sent (R38). 413 and 415 carry no problem `code`: the status is the meaning.

Three problem codes are new in the registry of [api-design.md](../api-design.md) §4.2:

| `code` | Status | Meaning | Extra fields |
| --- | --- | --- | --- |
| `document_upload_off` | 409 | This host does not take copies of documents. | — |
| `document_in_evidence` | 409 | A verification rests on the document, so it and its copies cannot be removed. | — |
| `document_copy_unavailable` | 409 | The copy is recorded, and its bytes are missing from the store or are not the bytes that were uploaded. | — |

No page calls these routes yet. A client that does not know a code shows its `detail` (api-design C7). KY4 handles `document_upload_off` by reading `upload.enabled` before it offers the control.

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these rules.

---

## 9. UI

None in this slice. The evidence in the section "Due diligence" of the Customer page of the Adviser Portal, with the upload and the view of a copy, and the Customer's own lines on the Profile page of the Customer Portal, are KY4. That item decides whether a copy is shown in the page or only downloaded; the server sends `no-store` either way (R20). The staff pages are [adviser-portal-due-diligence.md](../adviser-portal/adviser-portal-due-diligence.md) (accepted 2026-12-14, landed 2026-12-14): the documents and the verifications on the tab Due diligence, a page for one document with the upload, and a copy that is shown in the page from memory and is not downloaded. The full number and a copy are fetched only when a person asks, since each call is recorded (R34). The Customer's page is [customer-portal-due-diligence.md](../customer-portal/customer-portal-due-diligence.md) (accepted 2026-12-14, landed 2026-12-14): the type and the day of each document, and what is not verified as a document the adviser still needs to see.

### 9.1 Seeds and hosting

- No change to `webapi --seed-demo`, `TestSeed`, the Development smoke seed or the rich seed. No seeded person gets a document or a verification (point 19). When KY3 gives seeded people approved files, their copies are generated placeholder images of invented people (roadmap P12).
- The script of §6 runs with the schema applicator on the next start of `webapi` or `worker`.
- **Development.** The AppHost gives `webapi` `DueDiligence__Documents__UploadEnabled=true` and a `DueDiligence__Documents__StorageRoot` beside the folder of the reports and not inside it. Not a new resource.
- **The VPS.** `deploy/compose.yml` gives `webapi` `DueDiligence__Documents__UploadEnabled` from `DUE_DILIGENCE_UPLOAD_ENABLED` (empty: `false`), `DueDiligence__Documents__StorageRoot=/due-diligence-documents` and a bind mount of `data/due-diligence-documents/` there, owned by UID 1654 as `data/reports/` is. `worker` and `simulator` get neither. The showcase leaves `DUE_DILIGENCE_UPLOAD_ENABLED` empty, so it holds no file.
- **If the folder is lost,** the copies are gone and cannot be made again; the records of the documents and the verifications stay in the database, and each lost copy answers `document_copy_unavailable`. Unlike a report, a copy has no source to rebuild it from. A host that holds real copies needs a backup of the folder with the database; the platform has none today ([deployment.md](../deployment.md) §7).
- **Request size.** The largest file is at most 25 MiB (R18), below the default limit of Kestrel for a request body on `webapi` and on the BFF, so no host limit changes. To check when building: that the BFF forwards a body of that size as a stream.
- No secret. The simulator does not change.
- Nothing stops a person who is signed in on the showcase from typing a real document number into a record, as nothing stops them from typing real particulars today (due-diligence-records §9.1). Only the owner signs in there. The upload, which is what Q16 is about, is off.

---

## 10. Tests

Suggested layout; the tests are the executable form of §4. The feature partition is `DueDiligence`.

| Project | Where | Assert |
| --- | --- | --- |
| Domain.UnitTests | `DueDiligence/IdentityDocumentTests`, `DocumentCertificationTests` | R8 to R12: each type with its required, optional and refused fields; a number of 50 and 51 characters; the normalised form; the mask for 4, 5 and 12 characters and for a number with spaces; dates at each bound; `expired` before, on and after the day; a certification with two of three fields. R14, R15, R19: a removal clears every value and removes each copy; no removal while a verification rests; the eleventh copy |
| Domain.UnitTests | `DueDiligence/IdentityVerificationTests` | R23 to R28: what it copies for `Name`, for `DateOfBirth` and for both; a particular that is not filled in; each method with what it needs and refuses; `verifiedOn` at each bound; withdraw once and twice; `Covers` when the name is equal, differs in one field, differs in case, and when the verification is withdrawn; a one-name person |
| Application.UnitTests | `DueDiligence/RecordIdentityDocumentValidatorTests`, `RecordIdentityVerificationValidatorTests` | Each 400 of §8.2 at its field with its message; no message holds the value sent |
| Application.UnitTests | `DueDiligence/FileSignatureTests` | R16: the three signatures; a PNG declared as a JPEG; a text file declared as a PDF; an empty body |
| Application.FunctionalTests | `DueDiligence/IdentityDocumentTests` | R1, R4, R7, R13, R14, R31, R32: record, then the evidence read returns it masked and the full read returns the number; a Customer with no record; the twenty-first document; removal clears the row and the read no longer returns it; removal refused after a verification; a TenantAdmin and the assigned Adviser → success; another Adviser → 404; a SystemAdmin and a Customer → 403; no Bearer → 401 not 302; the two-tenant fixture: another Tenant's Customer, party and document ids → 404 and nothing stored |
| Application.FunctionalTests | `DueDiligence/IdentityDocumentFileTests` | R15 to R20: upload and download return the same bytes with the headers of R20; 413 at the limit plus one byte; 415; the wrong first bytes; the upload off → 409 and no file in the store; a copy added after a verification; a copy removed before one, and its bytes gone from the store; removal refused after one; bytes changed on disk → 409 `document_copy_unavailable`; bytes deleted on disk → the same; a document id of another Customer of the same Tenant → 404; the two-tenant fixture → 404 |
| Application.FunctionalTests | `DueDiligence/IdentityVerificationTests` | R22 to R29, R36: record with each method; a stale row version → 409; the record's row version is unchanged after a verification; `unverified` on the evidence read and on the staff read of KY1 before, after, after a change of the family name with `PUT`, and after a withdrawal; a document of another party → 400; `missing` of KY1 unchanged; a Custodial account still opens; another Adviser → 404; the two-tenant fixture → 404 |
| Application.FunctionalTests | `DueDiligence/DocumentReadTests` | R33, R34: the full read and the download each add one row with the caller; the evidence read and an upload add none; the list for a TenantAdmin, newest first; an Adviser → 403; the list of a removed document; the two-tenant fixture → 404 |
| Application.FunctionalTests | `DueDiligence/SameDocumentNumberTests` | R30: two Customers of one Tenant with the same passport: a TenantAdmin sees the other by name; the Adviser of both sees the other; an Adviser of one sees `elsewhere` and no name; another type, another country, a removed document and another Tenant match nothing; a number that differs in case and spaces matches |
| Application.FunctionalTests | `DueDiligence/GetMyDueDiligenceTests` (extended) | R35: a Customer reads `unverified` and the type and time of each document; the item holds no number, description, copy id, verification or name of staff; every route of §8 → 403 for a Customer |
| Application.FunctionalTests | `DueDiligence/DueDiligencePrivacyTests` (extended) | R37, R38: after a document, an upload, a verification and a withdrawal that succeed and one of each that fails, no captured log line holds the number, the description, the certifier's name, the source, the note, the reason or the verified name; no outbox row was written; `GET /users/customers` and `GET /users/customers/{id}` hold none of them |
| Infrastructure.IntegrationTests | All of it (the change touches `database/schema/`); `AppliedSchema/DueDiligenceEvidenceSchemaTests` | The five tables with their keys and CHECKs; the tenant composite keys; a removed row with a number refused; a verification with no particular refused; a `Copy` read without a file refused |
| Infrastructure.IntegrationTests | `DueDiligence/IdentityDocumentFileStoreTests` | §7.1: save, read, delete under a temporary root; a key of another shape, a key with `..` and a rooted key refused; a missing key reads as nothing; an unset root |

No Simulator.Tests: the simulator does not change. No portal test: no page changes. The functional host gets a document store root of its own per test host, in a temporary folder, so the new fixtures are `[Parallelizable]`; if that proves awkward they leave the attribute off (`tests/Application.FunctionalTests/Parallelism.cs`).

---

## 11. Locked in this spec

No new ADR. [ADR 0021](../adr/0021-outside-parties-behind-ports.md) is not touched: the document store is a port to the platform's own disk, not to an outside party.

| Item | Lock |
| --- | --- |
| Evidence | Belongs to a party: identity documents, their copies, verifications |
| A document | Fields, written once; eleven types; the number stored, masked on every read but one |
| A copy | One file per upload, as the body; JPEG, PNG or PDF by its first bytes; at most 10 MiB unless the host says otherwise; no file name kept; SHA-256 kept |
| The store | A port and a folder of its own; keys `{tenant}/{file}`; `webapi` only |
| The upload | Off unless the host turns it on |
| A verification | The caller's statement: what, method, documents, day. It keeps the values it verified. Withdrawn, never deleted |
| Methods | `InPerson`, `CertifiedCopy`, `Electronic` (typed by a person), `Other` |
| The platform's judgment | None: no pathway, no validity, no pass |
| `unverified` | Per party, read and not stored; nothing depends on it yet |
| Removal | Only of a document, or a copy of one, on which no verification rests; the bytes go and the values are cleared |
| Readers | The Customer permissions of today; each read of a full number or of a copy recorded; a TenantAdmin reads the reads |
| The Customer | The type and the time of each document, and `unverified` |
| Same number | Within the Tenant, shown and not refused |
| Script | One: five tables |
| Problem codes | `document_upload_off`, `document_in_evidence`, `document_copy_unavailable` |
| Permissions, events, jobs, pages, seeds | None |

### What was read for this spec

Read on 2026-12-13 from local copies (roadmap §11, S2, S17 and S18): the Identity Verification Code of Practice 2026 in full, with the Department's fact sheet on it; of the Anti-Money Laundering and Countering Financing of Terrorism Act 2009 as at 1 July 2026, sections 13, 16, 50 to 54, 64, 65 and 67 again; of the Privacy Act 2020 as at 8 October 2026, principles 5, 9 and 13 again. The platform records; the firm decides what its own programme needs (roadmap P1).

| What this spec does | What was read |
| --- | --- |
| A verification of the name and the date of birth, and of nothing else (R23) | Section 16(1)(a): reasonable steps to be satisfied that what section 15 asks for is correct, "other than the information obtained under section 15(d)", the address. The code covers "full name and date of birth identity verification" only |
| A document, a certified copy or an electronic source as the basis (R24) | Section 13(a): verification is done on "the basis of documents, data, or information issued by a reliable and independent source". The code, Part 1: four pathways, face to face with physical documents (1.1), an accredited digital identity service (1.2), other electronic sources (1.3), certified copies (1.4) |
| The method `Other`, and no check of a pathway (R6, R24) | Section 67(1): a firm complies by following the code "or" by "some other equally effective means"; the second is a defence only after written notice to the supervisor that it has opted out (section 67(2)). The code, 3.4 to 3.7: a firm must have exception handling procedures for a person who cannot meet Parts 1 or 2 |
| The types of R8 | The code, 1.1.1: the documents it lists, grouped. The list of secondary photo documents there "is not exhaustive" (its footnote 6), so `PhotoCard` and `Other` are open |
| No number of a bank document (R10) | The code, 1.1.1(c)(iii) accepts a card of a registered bank as a document that "contains the person's name"; its footnote 9 points to the card industry's security standard for those who handle card data. The platform does not become one of them |
| An expired document is recorded and refused nowhere (R11) | The code, 1.1.2: "All documents must be valid", with footnote 11: "as part of exception handling procedures under the code, an expired document could be accepted". Roadmap §2, "Ongoing": the expiry of a document does not by itself ask for an update |
| The three fields of a certification (R12) | The code, 1.4.6(b): a certification includes the trusted referee's name and signature, their capacity, the date, and a statement that it is a true copy. 1.4.6(c): carried out in the twelve months before the copy is presented. The platform stores the first three and checks none of it. Paragraphs 1.4.3 to 1.4.5, on a certified copy received by post or electronically, commence on 1 July 2027 |
| No record that a face was compared with the photo (R24) | The code, 1.1.4 asks for the comparison; its footnote 12: "This does not introduce an obligation to record that the visual comparison has been made" |
| The same number under another Customer (R30) | The code, 3.1: "A reporting entity must have a process in place to check that no other person has presented the same identity information." The platform shows a match of a document number; the process is the firm's |
| A record with or without a copy (R15) | Section 50(1): the records "reasonably necessary to enable the nature of the evidence used" to be "readily identified at any time". Section 50(2): they may be "a copy of the evidence so used", or, where keeping it is not practicable, what is needed "to enable that evidence to be obtained" |
| Nothing is deleted by a date (R39) | Section 50(3)(a): at least 5 years after the end of the business relationship. Section 54: destroyed as soon as practicable after that, unless there is a lawful reason to keep it. The end is KY16 |
| English (R9, R24) | Section 52(1)(a): records are in English or readily convertible to it. The code, 1.1.3: a document in a language the verifier does not understand comes with an English translation. A translation is uploaded as a further copy; the platform checks no language |
| Few readers, recorded reads, a store of its own, no log (R1, R34, R37, R38, §7.1) | Privacy Act, principle 5: safeguards "reasonable in the circumstances" against loss and against access the agency did not authorise |
| The masked number (R10) | Privacy Act, principle 13(4)(b): the risk of misuse of a unique identifier is minimised, "for example, by showing truncated account numbers" |
| Removal of what no verification rests on (R14, R19) | Privacy Act, principle 9: information is not kept longer than its lawful purposes need. A copy that was uploaded by mistake has none |

Not read for this spec: the regulations; the supervisor's guidance beyond the fact sheet; Part 2 of the code is read and not used, since reduced steps are for the people behind a company or a trust (KY8). Not checked: whether a rule made under section 156B of the Act prescribes how records are kept (section 52(1)(b)) or another basis for verification (section 13(b)); whether the code has been amended since its notice of 28 May 2026; how the Act as amended on 1 July 2026, when section 64 was replaced, carries over a code approved before that day; where the bill of the roadmap's S21 stands. The legislation site refuses a fetch, so these need a person.

### Points confirmed

Each point states the recommendation, written into the rules above, and the alternative. All twenty-one were confirmed as recommended on 2026-12-13.

1. **Evidence belongs to a party, and a verification keeps what it verified** (R5, R23, R28; roadmap P4, P11). Recommended. A passport seen once supports every later submission (section 11(4)), so the evidence is not a child of a submission. A verification copies the name and the date of birth it verified and names the submission it read; a later change of the particulars leaves it as it was and it stops covering them. KY1's write stays as free as it is. The cost: the name and the date of birth are stored once more, in each verification. Alternative: the evidence in the submission, copied forward into each new one; or a verification with no values, and a KY1 write that refuses to change a verified name.
2. **`unverified` beside `missing`, not inside it** (R28, R29, R35, R36). Recommended: `missing` of KY1 stays "four things are filled in", and each party gains `unverified`. The two say different things, and KY8 needs it per party. Alternative: two more names in `missing`, which changes what "complete" means in an accepted spec.
3. **Four methods, with `Electronic` open now as a record a person types** (R24). Recommended. The roadmap names three methods for this item. Firms run electronic checks on a provider's own site today, and a platform that could not record one would push them to mislabel it. KY9 adds the port and links a stored answer to a verification of this method. `Other` is there because the code itself asks for exception handling, and because a firm may opt out of the code. Alternative: `Electronic` reserved until KY9, and no `Other`.
4. **The platform checks no pathway** (R6; roadmap KY2 "Also decide", P1). Recommended, as the roadmap. Alternative: refuse a verification whose documents do not fit a pathway of the code; then the code's lists are constants of the platform, and every exception needs a way around them.
5. **A list of eleven types** (R8). Recommended: a type is what KY7 reads for an expiry, what the same-number match compares, and the one thing the Customer is shown. The list groups the documents of the code's 1.1.1 and ends in `Other`. Alternative: free text only, which fits everything and compares nothing.
6. **The fields of a document** (R9 to R12; roadmap Q8). Recommended: type, description, issuing country, number, issue date, expiry date, certification. Not stored: the name as the document prints it, a place of birth, a card version, the number of a bank card or account. Which fields a type requires is a rule of shape, so that a record without a copy is still enough to find the document again. Alternative: every field optional, as the particulars of KY1 are.
7. **The number is masked on every read but one, and that one is recorded** (R10, R31, R32; roadmap Q8, Q9). Recommended. The person who typed a number checks it with the full read, which records them as a reader. Alternative: the full number on the evidence read for the people of R2, and a record of every evidence read.
8. **A document is written once, and removed only while no verification rests on it** (R7, R14, R19). Recommended: no edit route, so there is no question of what a verification saw. A typing error costs a removal and a new record, with the copies uploaded again. A removal clears the values and deletes the bytes, and the row stays for the reads of it. A copy that was uploaded to the wrong Customer must be removable (Privacy Act, principle 9). Alternative: an edit while no verification rests on it; or nothing removable at all until KY16.
9. **A verification is the caller's own statement, one person, withdrawn and never deleted** (R26, R27; roadmap P7). Recommended. Alternative: a field for the name of another person who verified, for an agent of the firm (the Act, section 34) or a colleague with no login; it adds a free-text name nobody can check.
10. **`verifiedOn` is typed, and may be the day after the UTC day** (R25). Recommended: New Zealand is twelve or thirteen hours ahead of UTC, so a verification recorded on the morning it was made would be refused otherwise. KY1 accepted that edge for a date of birth, where it is rare; here it would be every morning. Alternative: no typed day, only the time of the write.
11. **An expired document is stored, marked and refused nowhere** (R11; roadmap KY2 "Also decide"). Recommended. `expired` is worked out at the read. A line on a list is KY7.
12. **The same number is looked for within the Tenant, shown, and never refused** (R30; roadmap KY2 "Also decide"). Recommended, as the roadmap. An Adviser learns from `elsewhere` that some Customer they cannot read has shown the same document, and not who. That is one fact more than the 404 rule of the Customer routes gives today, and it is the fact the code's check exists for; a TenantAdmin sees the names. No match on a name and a date of birth: two people may share both, and an electronic check leaves no number. Alternative: `elsewhere` for a TenantAdmin only, so that an Adviser learns nothing about Customers who are not theirs; or a refusal of the second document.
13. **A store of its own, on a folder, not encrypted by the application** (§7.1; roadmap Q7). Recommended, as Q7: another root than the reports, keys that name no person, `webapi` only. Encryption at rest, by the application or by the volume, is decided with deployment.md before a real firm uses the platform, with a backup of the folder. Alternative: the bytes in SQL, which backs them up with the database and makes the database the largest thing on the host; or encryption by the application now, with a key the same host holds.
14. **One file per request, as the body** (R16, R17). Recommended: no form to parse, no file name that arrives, no antiforgery question on a Bearer API, and the limit is counted on one stream. Three types, checked by their first bytes. 10 MiB fits a phone photo and a scanned page. Not taken: HEIC, which browsers do not show. Alternative: `multipart/form-data`, the form a browser sends by itself; several files in one request.
15. **No scan for malware in this slice** (R21; roadmap KY2 "Also decide"). Recommended. Only staff upload, the server never opens a file, and a download is an attachment. A scanner is one more container on a small host whose upload is off, and a port whose shape is not known yet. It is decided before KY12, where a Customer sends files, or before a real firm uses the platform. Alternative: a scanner behind a port now, a copy that cannot be opened until it is scanned, and a status on each copy.
16. **The upload is off unless the host turns it on** (R18; roadmap Q16). Recommended: a host that forgot the key stores no identity document. Development turns it on in the AppHost. Alternative: on by default, off on the showcase.
17. **No new permission, and the reads recorded** (R1, R33, R34; roadmap Q9). Recommended. Q9 gives the copies and the full numbers to the Adviser of the Customer and a TenantAdmin, who are the people who read a Customer today. A permission of its own would be held by the same two roles; it is worth adding with a compliance role (KY15). The list of reads is for a TenantAdmin. Alternative: `due-diligence.evidence.read` now.
18. **The Customer sees the type and the time of each document, and `unverified`** (R35; roadmap KY2 "Also decide", Q13, P8). Recommended, as the roadmap: that a document of a type was received, not the copy. Not the number, even masked, and not the description, which a person of the firm typed. Alternative: the masked number too, so that a Customer with two passports knows which one the firm holds.
19. **No seed gets evidence** (§9.1; roadmap P12). Recommended: the seeded people get whole approved files in KY3, with generated placeholder images. Evidence without a page shows nothing in Development. Alternative: the rich seed records documents as fields now, without copies.
20. **Twenty documents for a party, ten copies for a document, five documents for a verification** (R13, R15, R24). Recommended: far above what one person's file holds, and a bound on what a mistake or a script can store. They are constants, not settings; they are limits of the platform, not choices of a firm's programme.
21. **The routes hang on the Customer's due diligence record** (§8). Recommended: `/users/customers/{customerId}/due-diligence/…`, so that every route loads the Customer first and answers the same 404. Both BFFs proxy the prefix. Alternative: a namespace `/due-diligence`, which the lists of KY3 and KY4 may open.

Five glossary terms are new, in [glossary.md](../glossary.md): **Evidence of identity**, **Identity document**, **Copy (of an identity document)**, **Verification (of identity)** and **Document store**.

### Found while writing

- **"Verified" is taken.** It is the status of a nominated bank account (withdrawals). This spec says that a person "verified" particulars, names the record a **verification**, and gives no thing the status `Verified`.
- **The code does not cover record keeping.** It says so in its introduction. What to keep comes from section 50 of the Act; the fields of R9 and R12 are this spec's reading of "reasonably necessary to enable the nature of the evidence used … to be readily identified".
- **The code asks a firm to map its risk ratings to low, medium and high.** That is KY3. Nothing in this slice depends on a rating: Part 1 of the code is the same for every rating of a natural person who is the customer.
- **A linking mechanism has no field.** For most electronic sources the code asks for a separate link between the person and the identity (1.3.5, 1.3.6). A person writes it in the `note` until KY9 decides what the platform stores for it. KY9 decided it: an electronic verification has a `link` ([due-diligence-identity-checks.md](due-diligence-identity-checks.md) R27 to R31; accepted 2026-12-16, landed 2026-12-16).
- **A Tenant has no time zone.** Every typed day is checked against the UTC day. R25 allows one day more for that reason. A setting per Tenant would be a change to tenants, not to this slice.
- **The evidence read is a fourth response that holds particulars.** due-diligence-records R27 says that three routes return them and nothing else. A verification returns the name and the date of birth it verified, to the same readers. R27 is reworded when this spec is accepted (§13).
- **A copy cannot be rebuilt.** Every other file the platform stores is a report, made again from the ledger. [deployment.md](../deployment.md) says that every piece of state can be rebuilt from an empty VPS; with the upload on, that is no longer true of this folder.
- **The request log.** Six commands of this slice carry values that must not be logged. Each is a class with its own `ToString()`, as KY1's command is. The [known issue](../known-issues/request-log-prints-record-requests.md) is still open; a rule for every request would make these six overrides unnecessary.
- **The four-eyes rule is not used here.** One person records and may withdraw. The [known issue](../known-issues/four-eyes-rule-separates-accounts.md) of that rule matters from KY3.


### Found while building

- **Two of the six commands are records.** The removal of a document and the removal of a copy carry the ids of the path and nothing else, so a record prints only what R38 allows. The other four, which carry a body or the bytes of a file, are classes whose `ToString()` names the command, the Customer and the other ids of the path. The tests of R38 passed when they were written; a command that printed the number and the description made two of them fail.
- **The order of the checks of an upload:** the Customer and the document (404), the upload off (409 `document_upload_off`), the `Content-Type` (415), the length (413, read up to the limit and one byte more), an empty body or the wrong first bytes (400 `errors.Content`), the eleventh copy (400 `errors.Files`). So a host with the upload off answers 409 whatever is sent, and nothing is read past the limit. A `Content-Type` with parameters (`application/pdf; charset=binary`) is taken by its media type.
- **The validator answers before the scope of the Customer**, as in KY1: a body that fails validation is 400 on any Customer, also one the caller cannot read. A valid body on such a Customer is 404.
- **A document of another Tenant named by a verification is 400 `errors.Documents`**, as an unknown id is: the lookup runs under the tenant filter, so it finds nothing, and the answer does not tell that it exists.
- **A verification takes no `rowVersion` of `null`.** A party exists only with a record, so `null` can never be the record's row version; it is refused at `errors.RowVersion` with a body that leaves the field out.
- **A verification's 201 points at the evidence read** in its `Location`: no route reads one verification.
- **The list of reads is paged** with `page` (from 1) and `pageSize` (1 to 100, default 20), as the other lists.
- **The mask is the one of deposit-matching R11** (`AccountNumberMask`), shared, not copied.
- **Two domain types more than §5 names:** `IdentityVerificationDocument`, the row of the fourth table, and `EvidenceDays`, the bounds of a typed day of R11, R12 and R25.
- **The functional host has a document store of its own** in a temporary folder, with the upload on, deleted with the host. The folder outlives the reset of the database between tests, so a test counts files under the folder of the Tenant it made. The test of the upload off starts a second `webapi` on the same database, identity and folder.
- **The BFFs buffer a request body for a retry.** Both `ApiProxy`s call `EnableBuffering()` so that a request can be sent again after a refresh of the token, and ASP.NET keeps a buffered body above 30 KiB in a temporary file of the BFF host for the length of the request. A copy uploaded through a BFF would be on that disk for that time. No page uploads before KY4; the BFFs were not changed. KY4 decides whether an upload skips the buffer, for instance by not retrying a request with a body of a file. The body itself is forwarded as a stream, and 25 MiB is below the limit of Kestrel on both hosts.

Still open, not this slice:

- The status, the decision, the risk rating and the gate (KY3: [due-diligence-decision.md](due-diligence-decision.md), accepted 2026-12-14, landed 2026-12-14; something unverified stops a submit)
- A help text on the pathways. The staff pages landed with their spec, [adviser-portal-due-diligence.md](../adviser-portal/adviser-portal-due-diligence.md) (accepted 2026-12-14, landed 2026-12-14); it shows a copy in the page and leaves the help text out (its point 13)
- The verification of an address and of a source of funds (KY5: [due-diligence-enhanced.md](due-diligence-enhanced.md), accepted 2026-12-14, landed 2026-12-14)
- A review reason for an expired document, which a firm could turn on. The review read lists such a document (KY7: [due-diligence-review.md](due-diligence-review.md) R18 and point 4, accepted 2026-12-15, landed 2026-12-15)
- Reduced verification steps as a rule of the platform, and the pathways of the code as a check. The evidence of the people behind a company or a trust has its spec (KY8: [due-diligence-entities.md](due-diligence-entities.md) R28 to R31, accepted 2026-12-15, landed 2026-12-15), which checks no reduced step
- A provider of electronic identity checks, and the linking mechanism (KY9: [due-diligence-identity-checks.md](due-diligence-identity-checks.md), accepted 2026-12-16, landed 2026-12-16)
- A file sent by a Customer (KY12)
- The end of retention (KY16). The keep-until day is shown since [due-diligence-file-and-register.md](due-diligence-file-and-register.md) (accepted 2026-12-16, landed 2026-12-17)
- A scan of uploaded files for malware
- Encryption of the copies and the numbers at rest, and a backup of the folder (with deployment.md, roadmap Q7)
- The Customer Portal BFF still buffers a request body. On the Adviser Portal BFF, which is the one that uploads, a file is forwarded without the buffer ([bff-adviser-portal.md](bff-adviser-portal.md) R25; accepted 2026-12-14, landed 2026-12-14)
- A match on the same name and date of birth
- Removing a copy from a document on which a verification rests, for a copy that should never have been stored
- A time zone of a Tenant
- A rule for the whole request log

---

## 12. Suggested commits

The repository should build after each commit. Agents split each line into red then green.

1. The script `0083_due_diligence_evidence.sql` and the mapping of the five tables.
2. The document store: the port, the adapter on a folder, the three settings and the check at start-up.
3. An identity document: record it, read it masked on the evidence read, remove it.
4. One document in full, the recorded read, and the list of reads for a TenantAdmin.
5. A copy: upload with its checks, download with its headers and its hash check, removal; the upload off.
6. A verification: record it with what it copies, withdraw it; `unverified` on the evidence read and on the staff read of KY1.
7. The same number under another Customer.
8. The Customer's own read: `unverified` and the documents.
9. Nothing of the evidence in a log, an event or another item.
10. The AppHost and `deploy/compose.yml`: the keys and the folder. Then the landing: the docs of §13.

---

## 13. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-12-13), except the rows marked "with the code", which changed when it landed (2026-12-14). Each changed rule says that it is accepted and landed.

| Doc | Change |
| --- | --- |
| [kyc-roadmap.md](../roadmaps/kyc-roadmap.md) | §9 row 2 and KY2: its spec and what it decided. §8: Q7, Q8, Q9 and Q16 are written as rules, with the rule ids. With the code: §1.1 and §3, what the platform holds; §1.2, the rows on files and on readers |
| [due-diligence-records.md](due-diligence-records.md) | R20 and R24: `unverified` on the party entry, and `documents` on the Customer's own. R23: a write of the evidence does not change the row version of the record. R27: the evidence read returns the name and the date of birth a verification kept. §8.1: a note on the new fields. "Still open": KY2 has its spec. A new section, History. With the code: the two items of §8.1 with the fields; KY2 leaves "Still open" |
| [customers.md](customers.md) | "What belongs to a Customer besides the person": the evidence of identity under the due diligence record, with who reads a copy. §8: the sub-resource. History row |
| [reports.md](reports.md) | §6.3: one line, the report store holds reports only; copies of identity documents are in a store of their own. History row |
| [withdrawals.md](withdrawals.md), [deposit-matching.md](deposit-matching.md) | None. Checked at acceptance (2026-12-13): the mask of R10 is the shape of deposit-matching R11, which withdrawals R25 uses too |
| [bff-adviser-portal.md](bff-adviser-portal.md), [bff-customer-portal.md](bff-customer-portal.md) | The route tables: the new routes under the prefix `/users`, with "no page calls it yet"; for the Customer Portal, that `webapi` answers 403 |
| [customer-portal.md](../customer-portal/customer-portal.md), [adviser-portal.md](../adviser-portal/adviser-portal.md) | None. Checked at acceptance (2026-12-13): no page reads or writes evidence before KY4 |
| [api-design.md](../api-design.md) | §4: the rows for 413 and for 415 on an upload. §4.2: the three codes. §6: the Customers row gains the sub-resource. §7.4: the ten routes, the items, the cases. Change log |
| [architecture.md](../architecture.md) | §6: the port `IIdentityDocumentStore`, and that it is not an outside party port; the row also names `IReportFileStore`, which the table did not list. §5: a row on the two file stores, with what must never be logged from them. Changelog |
| [domain-model.md](../domain-model.md) | A new section §8.32: `IdentityDocument`, its files, `IdentityVerification`, `DocumentRead`, the enums. Change log |
| [database-design.md](../database-design.md) | §9: the script. A new section §11.27 for the five tables. Change log |
| [deployment.md](../deployment.md) | With the code, because it describes the hosts as they run: §5: the three keys of `webapi` and the `.env` key. §7: the folder `data/due-diligence-documents/`, its owner, and that it cannot be rebuilt. §11: the copies and the numbers are not encrypted at rest. §12: the folder in the runbook. §14: encryption and a backup before a real firm uses the platform |
| [production-hosting.md](production-hosting.md), [rich-seed-outside-development.md](rich-seed-outside-development.md) | With the code: one line each, the showcase runs with the upload off. History row |
| [glossary.md](../glossary.md) | The five terms: accepted, not landed. "Due diligence record", "Party" and "Particulars": evidence of identity has its spec. "Four-eyes rule": unchanged; a verification is not under it |
| [function-plan.md](../function-plan.md) §7 | The row "KYC / AML": the spec of the evidence is accepted and not built. With the code: §3, what is built |
| [features/README.md](README.md), [README.md](../README.md), [index.md](../index.md) | Status: KY2 accepted. "Current work" of the README names this spec |
| [known-issues/request-log-prints-record-requests.md](../known-issues/request-log-prints-record-requests.md) | "Why it matters now": the six commands of this slice |
| [adr/0013-roles-authorization-single-user-table.md](../adr/0013-roles-authorization-single-user-table.md), [adr/0021-outside-parties-behind-ports.md](../adr/0021-outside-parties-behind-ports.md) | None: no permission, and no outside party |

---

## 14. Where the code and its tests are

| Part | Code | Tests |
| --- | --- | --- |
| Document, copy, certification (R8 to R15, R19) | `src/Domain/Entities/IdentityDocument.cs` (with `IdentityDocumentFile`); `src/Domain/DueDiligence/DocumentCertification.cs` (with `EvidenceDays`); `src/Domain/Enums/IdentityDocumentType.cs` | unit `tests/Domain.UnitTests/DueDiligence/IdentityDocumentTests.cs`, `DocumentCertificationTests.cs` |
| Verification, what it covers, a read (R23 to R28, R34) | `src/Domain/Entities/IdentityVerification.cs` (with `IdentityVerificationDocument`, `DocumentRead`); `src/Domain/Enums/VerificationMethod.cs`, `VerifiedParticular.cs`, `DocumentReadKind.cs` | unit `IdentityVerificationTests.cs` |
| Tables and mapping (§6) | `database/schema/0083_due_diligence_evidence.sql`; `src/Infrastructure/Data/Configurations/DueDiligenceEvidenceConfiguration.cs` | integration `AppliedSchema/DueDiligenceEvidenceSchemaTests.cs`, `TenantCompositeKeysSchemaTests.cs`; `Data/TenantQueryFilterTests.cs` |
| Document store and its settings (§7.1, R18) | `src/Application/Common/Interfaces/IIdentityDocumentStore.cs`; `src/Application/DueDiligence/IdentityDocumentStorageOptions.cs`; `src/Infrastructure/DueDiligence/IdentityDocumentFileStore.cs`; `AddIdentityDocumentStore` in `src/Infrastructure/DependencyInjection.cs`; the check in `src/Web/Program.cs` | integration `DueDiligence/IdentityDocumentFileStoreTests.cs`; functional `DueDiligence/DocumentStoreHostingTests.cs` |
| Record, read and remove a document (R1, R4, R7 to R14, R31) | `src/Application/DueDiligence/RecordIdentityDocument.cs`, `RemoveIdentityDocument.cs`, `GetCustomerEvidence.cs`, `EvidenceReader.cs`, `EvidenceDto.cs`; `src/Web/Endpoints/DueDiligenceEvidence.cs` | unit `tests/Application.UnitTests/DueDiligence/RecordIdentityDocumentValidatorTests.cs`; functional `IdentityDocumentTests.cs` (with `EvidenceHttp.cs`) |
| One document in full and the reads (R32 to R34) | `GetIdentityDocument.cs`, `GetIdentityDocumentReads.cs` | functional `DocumentReadTests.cs` |
| Copies (R15 to R21) | `UploadIdentityDocumentFile.cs`, `DownloadIdentityDocumentFile.cs`, `RemoveIdentityDocumentFile.cs`, `FileSignature.cs`; the three codes in `src/Application/Common/Exceptions/`; 413 and 415 in `src/Web/Infrastructure/ProblemDetailsExceptionHandler.cs` | unit `FileSignatureTests.cs`; functional `IdentityDocumentFileTests.cs` |
| Verifications and `unverified` (R22 to R29, R36) | `RecordIdentityVerification.cs`, `WithdrawIdentityVerification.cs`; `DueDiligenceReader.cs`, `DueDiligenceDto.cs` | unit `RecordIdentityVerificationValidatorTests.cs`; functional `IdentityVerificationTests.cs` |
| The same number (R30) | `EvidenceReader.SameNumberAsync` | functional `SameDocumentNumberTests.cs` |
| The Customer's own read (R35) | `GetMyDueDiligence.cs` | functional `GetMyDueDiligenceTests.cs` |
| Nothing in a log, an event or another item (R37, R38) | the `ToString()` of the four command classes | functional `DueDiligencePrivacyTests.cs` |
| Hosting (§9.1) | `src/AppHost/Program.cs`; `deploy/compose.yml`; the functional host's folder in `tests/Application.FunctionalTests/Infrastructure/WebApiFactory.cs` | — |

---

## 15. History

What changed in this file after it was accepted. The text of each change is in git (`git log -p -- docs/features/due-diligence-evidence.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-12-15 | [due-diligence-entities.md](due-diligence-entities.md) | R8, R9: five entity document types and the group `Entity`. R22, R23: a verification on an entity, and of `Structure` and `Authority`. R28: what a level asks of each party. R31: former parties and what a verification kept. R35: the Customer's read. §2 "Out" and "Still open": the evidence of an entity has its spec. Accepted, not landed |
| 2026-12-15 | [due-diligence-entities.md](due-diligence-entities.md) | Landed with the code: the rules named in the row above hold as written. No rule changed |
| 2026-12-14 | [due-diligence-decision.md](due-diligence-decision.md) | R23, R28: the current submission, in place of the submission in preparation. R22, R27: no verification is recorded or withdrawn while the record is submitted. R29: something unverified stops a submit. "Still open": KY3 has its spec. Accepted, not landed |
| 2026-12-14 | [adviser-portal-due-diligence.md](../adviser-portal/adviser-portal-due-diligence.md) | §2, §9: the staff pages, and how a copy is shown. "Still open": the pages and the buffer of the Adviser Portal BFF leave it; the help text stays. No rule changed. Accepted, not landed |
| 2026-12-14 | [customer-portal-due-diligence.md](../customer-portal/customer-portal-due-diligence.md) | §9: the Customer's page. No rule changed. Accepted, not landed |
| 2026-12-14 | [adviser-portal-due-diligence.md](../adviser-portal/adviser-portal-due-diligence.md), [customer-portal-due-diligence.md](../customer-portal/customer-portal-due-diligence.md) | Landed: the staff pages, the upload without the buffer of the Adviser Portal BFF (R25) and the Customer's page as built; §2, §9 and "Still open" say so. No rule changed |
| 2026-12-14 | [due-diligence-enhanced.md](due-diligence-enhanced.md) | R8, R9: seven more types, the supporting documents, and `group`. R23, R24: `Address`, `SourceOfWealth` and `SourceOfFunds`, and a note for a source. R28: what a level asks for, and the cover of an address and of a source. R31, R35: the new fields, and what the Customer's read leaves out. §2 and "Still open": KY5 has its spec. Accepted, not landed |
| 2026-12-14 | [due-diligence-enhanced.md](due-diligence-enhanced.md) | Landed: the seven types and `group`, the verification of an address and of a source with its note, what a level asks for, and the Customer's documents of the group `Identity`, as built. No rule changed |
| 2026-12-15 | [due-diligence-review.md](due-diligence-review.md) | R11: an expired document is listed on the review read and raises nothing. R27: a withdrawn verification that an approval rests on raises a review reason. §2 "Out" and "Still open": the line for an expired document has its spec. Accepted, not landed |
| 2026-12-15 | [due-diligence-review.md](due-diligence-review.md) | Landed with the code: the rules named in the row above hold as written. No rule changed |
| 2026-12-16 | [due-diligence-identity-checks.md](due-diligence-identity-checks.md) | R14: a document that a pending identity check names is not removed. R24: a verification may rest on identity checks, an electronic one names a check or a source, and it may carry a link. R31: the new fields of the read. R37: the `worker` sends a document number in a check. §2 "Out", "Found while writing" and "Still open": the provider and the link have their spec. Accepted, not landed |
| 2026-12-16 | [due-diligence-identity-checks.md](due-diligence-identity-checks.md) | R14, R24, R31, R37: landed as written. An electronic verification with no source and no check is refused with `An electronic verification names an identity check or a source.`; a source that is too long reads `Source must be at most 200 characters.`. The removal of a copy is not held by a pending check |
| 2026-12-16 | [due-diligence-file-and-register.md](due-diligence-file-and-register.md) | R37: the due diligence file prints the evidence, with masked numbers, and an archive holds the copies. R34: each copy in an archive is a recorded read. R18: the setting `MaxArchiveBytes`. R39 and "Still open": the keep-until day is shown. No rule of the evidence changed. Accepted, not landed |
| 2026-12-17 | [due-diligence-file-and-register.md](due-diligence-file-and-register.md) | R18, R34: landed as written; an archive reads each copy through the store and checks its hash as a download does. No rule changed |
| 2026-12-17 | [compliance-role.md](compliance-role.md) | R1, R2, R33: `due-diligence.manage` as a third name, and on the reads of a document; a ComplianceOfficer among the people who record. No permission of its own for the evidence (its point 12). No rule of the evidence changed. Accepted, not landed |
| 2026-12-17 | [compliance-role.md](compliance-role.md) | The row above landed as written. No rule changed |
| 2026-12-17 | [due-diligence-reliance.md](due-diligence-reliance.md) | R24: a fifth method, `Reliance`, with `relianceArrangement`. R26: the caller says that another firm verified. R14, R19: a document that came with verification records is in evidence. R31: `reliance` on a verification, `reliedOn` and `relianceRecordsAwaited` on a party. R37: the reliance file prints evidence. Accepted, not landed |
| 2026-12-17 | [due-diligence-reliance.md](due-diligence-reliance.md) | The row above landed as written. No rule changed |
| 2026-12-18 | [adviser-portal-due-diligence-entities.md](../adviser-portal/adviser-portal-due-diligence-entities.md) | R31: a clause that points to due-diligence-entities R43, the `name` of a former party. Accepted, not landed |
| 2026-12-18 | [adviser-portal-due-diligence-entities.md](../adviser-portal/adviser-portal-due-diligence-entities.md) | The clause of R31 landed; a missing name of a former party is left out (due-diligence-entities R43). No other rule changed |
| 2026-12-28 | [fund-tax-statements.md](fund-tax-statements.md) | R10: the IRD number is stored on the tax profile, and still not with a document. No rule changed. Accepted 2026-12-28, landed 2026-12-28 |
