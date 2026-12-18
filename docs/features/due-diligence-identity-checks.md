---
title: "Electronic identity checks"
status: accepted
language: en
owner: ""
created: 2026-12-16
last_updated: 2026-12-18
related:
  - account-monitoring.md
  - ../roadmaps/kyc-roadmap.md
  - ../roadmaps/custodial-roadmap.md
  - ../function-plan.md
  - due-diligence-records.md
  - due-diligence-evidence.md
  - due-diligence-decision.md
  - due-diligence-enhanced.md
  - due-diligence-screening.md
  - due-diligence-review.md
  - due-diligence-entities.md
  - customers.md
  - tenants.md
  - simulator.md
  - deposit-matching.md
  - identity-auth.md
  - demo-tenant-seed.md
  - rich-demo-seed.md
  - rich-seed-outside-development.md
  - bff-adviser-portal.md
  - bff-customer-portal.md
  - ../adviser-portal/adviser-portal-due-diligence.md
  - ../customer-portal/customer-portal-due-diligence.md
  - ../adr/0013-roles-authorization-single-user-table.md
  - ../adr/0017-background-worker.md
  - ../adr/0021-outside-parties-behind-ports.md
  - ../architecture.md
  - ../deployment.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../glossary.md
  - ../known-issues/request-log-prints-record-requests.md
  - due-diligence-file-and-register.md
  - compliance-role.md
  - due-diligence-reliance.md
---

# Electronic identity checks

Item **KY9** of [kyc-roadmap.md](../roadmaps/kyc-roadmap.md), step 9 of its §9: "electronic identity verification". It answers the five points of the item's "Also decide".

Since KY2 a person of the firm can record a verification with the method `Electronic`: an electronic source or an identity service answered ([due-diligence-evidence.md](due-diligence-evidence.md) R24). That record is typed. The firm ran the check on a provider's own site, and the person copies the name of the source and its reference into the platform. The platform calls no provider, and what links the answer to the person who gave the name is a line in a note.

This slice adds four things:

- **An identity check provider.** A new outside party role behind a port, with a simulator party that plays one. Its operator fills sources with records of invented people.
- **An identity check.** One question about one person of a record: do electronic sources hold this name, this date of birth and this document? A person of the firm asks for it. The `worker` sends it and stores the answer.
- **The answer as evidence.** A verification may rest on identity checks, as it rests on documents. A person still records the verification, and the platform reads no result for them.
- **The link.** An electronic verification says what binds the person the firm deals with to the identity that was checked, and whether that has happened yet. A first payment from a bank account in the Customer's name can be that link, completed after the approval.

It has no page; the pages are a portal spec that follows (§9).

New: the port `IIdentityChecks` with the adapter `SimulatorIdentityChecks`; identity check connections in configuration and `identityChecks` on the Tenant; three routes under `/users/customers/{customerId}/due-diligence` and `GET /identity-check-connections`; `identityChecks`, `link` and `linkOpen` on the evidence read and `linkOpen` on the staff read of the record; the recurring job `identity-check-sync:{connection}` on the queue `identity-checks`; one platform script and one simulator script; the simulator's identity check provider; four glossary terms. No permission, no problem code, no domain event and no outbox event. No change to a BFF allow-list, a report or a flow.

**Status is `accepted` (2026-12-16), landed 2026-12-16.** It is a build contract. Where the code and its tests are: §14. The twenty-five points of §11 were confirmed as recommended on 2026-12-16. The docs listed in §13 were changed with the acceptance, and the rows marked "with the code" when it landed. What building it found is in §11, "Found while building".

Nothing in this spec claims that a firm which checks a person here has verified an identity as the law asks, or follows the Identity Verification Code of Practice 2026 (roadmap P9). §11 names what was read for it.

---

## 1. Summary

| | Today | After this slice |
| --- | --- | --- |
| An electronic check of a person | Made outside the platform, typed in as a source and a reference | An **identity check**: a person asks, the `worker` sends, and the answer is stored (R9 to R22) |
| An outside party for it | None | An **identity check provider** behind the port `IIdentityChecks`, reached through an identity check connection the Tenant names; the simulator plays one (R4 to R7, R36 to R44) |
| What is sent | Nothing leaves the platform | The name, the date of birth and, when the person names one, the type, the country, the number and the expiry date of one identity document (R18) |
| The person's consent | Not held | Stated by the person who asks, with the day and how it was given, and kept on the check (R12) |
| What comes back | — | For each source the provider asked: whether the name, the date of birth and the document matched. No verdict and no score (R20) |
| Who says the identity is verified | A person, in a verification | Unchanged. A verification may rest on identity checks, and the platform reads no result (R23 to R25) |
| What binds the person to the identity | A line in a note | A **link** on an electronic verification: `Biometric`, `FirstPayment`, `InPersonVisit` or `Other`, open or complete (R27, R28) |
| The first deposit as that link | Nobody records it | A person completes the link and names the receipt; the platform copies its value date, payer name and masked payer account (R29) |
| A record whose link is open | — | Is submitted and approved as any other. The reads say `linkOpen` (R30) |
| When a check is made | — | When a person asks. Never by the platform itself (R16) |
| What the Customer reads | Their particulars, what is unverified, the type and the day of each document | Unchanged (R34) |

The rule that distinguishes this slice: the platform asks and stores, and a person decides. The provider says "matched" or "not matched" for each source; the platform never says that a check passed, never records a verification by itself, and compares no name with a payer (roadmap P1, P6).

### 1.1 Worked example

The firm of [due-diligence-decision.md](due-diligence-decision.md) §1.1 has two TenantAdmins, Taylor and Riley, and Adviser A. Its Tenant names the identity check connection `simulator`. Every person, number and source is invented.

Casey Ngata lives in another town and will not come to the office. The record holds: first name "Casey", no middle names, family name "Ngata", date of birth 1992-11-03.

1. Casey reads the passport number to A on the phone and signs the firm's application form, which says that the firm checks identity details against electronic sources. A records the passport as fields, as in KY2: type `Passport`, country `NZ`, number `LN112233`, expiry 2031-06-30 → 201 `{ "id": "5d2e…" }`.

2. A asks for a check: `POST /users/customers/{customerId}/due-diligence/parties/{partyId}/identity-checks`

   ```json
   {
     "document": "5d2e…",
     "consent": { "givenOn": "2026-12-16", "how": "Signed application form, section 4." },
     "rowVersion": "<the row version of the record>"
   }
   ```

   → 201 `{ "id": "c41a…" }`. The check is `Pending`. It keeps the name and the date of birth the record holds, the document, the consent, A's name and the time.

3. Within a minute the job `identity-check-sync:simulator` sends it:

   ```json
   {
     "checkId": "c41a…",
     "firstName": "Casey", "middleNames": null, "familyName": "Ngata", "dateOfBirth": "1992-11-03",
     "document": { "type": "Passport", "issuingCountry": "NZ", "number": "LN112233", "expiryDate": "2031-06-30" }
   }
   ```

   The provider answers:

   ```json
   {
     "reference": "…-IC7",
     "results": [
       { "source": "Sample credit file", "name": "Matched", "dateOfBirth": "Matched", "document": "NotChecked", "detail": null },
       { "source": "Sample passport register", "name": "Matched", "dateOfBirth": "Matched", "document": "Matched", "detail": null }
     ]
   }
   ```

   The check is `Answered`, with the two results as they came.

4. A reads the check on the evidence read and records the verification: `POST …/due-diligence/parties/{partyId}/verifications`

   ```json
   {
     "verifies": ["Name", "DateOfBirth"],
     "method": "Electronic",
     "documents": ["5d2e…"],
     "identityChecks": ["c41a…"],
     "link": { "mechanism": "FirstPayment", "note": "Casey was told that the first deposit must come from a bank account in their own name.", "completedOn": null },
     "verifiedOn": "2026-12-16",
     "rowVersion": "<the row version of the record>"
   }
   ```

   → 201. The party's `unverified` is empty, and the party reads `"linkOpen": true`.

5. A submits. Taylor reads the evidence: the check, its two results, and a link by first payment that is open. Taylor approves with the rating `Low`. Nothing asked Taylor to wait for the link, and nothing hid it.

6. A opens a Custodial account for Casey. On 21 December a receipt with the account's deposit reference arrives and is posted as a deposit, as every receipt is. Its bank receipt detail says: payer "NGATA C", payer account `****7788`, value date 2026-12-21.

7. A looks at the deposit and completes the link: `POST …/due-diligence/verifications/{verificationId}/link/complete`

   ```json
   { "completedOn": "2026-12-21", "receipt": "<the deposit's transaction id>", "note": null }
   ```

   → 204. The verification now reads `"link": { "mechanism": "FirstPayment", …, "completed": { "on": "2026-12-21", "by": { … }, "receipt": { "transaction": "…", "valueDate": "2026-12-21", "payerName": "NGATA C", "payerAccount": "****7788" } } }`, and the party `"linkOpen": false`.

**A date that does not match.** A typed the date of birth of another Customer as 1979-02-08, and the record should say 1979-08-02. The answer says `"dateOfBirth": "NotMatched"` for both sources. A asks the Customer, corrects the date with the `PUT` of KY1 and asks for a second check. The first check stays on the record with `"matchesParticulars": false`; a verification cannot name it (R23).

**The provider is down.** The simulator operator sets the provider to `Unavailable`. A check stays `Pending` with `"lastFailure": "Unavailable"`, and the next run sends it again with the same id. Nothing waits for it: the Customer comes to the office after all, A records a verification with the method `InPerson` from the passport, and cancels the check.

**The first payment comes from someone else.** The deposit of step 6 names the payer "RIVERS S". A does not complete the link. What the firm does next is its own decision. On the platform a person can withdraw the verification with a reason, which makes the approved record due for review with the reason `EvidenceWithdrawn` ([due-diligence-review.md](due-diligence-review.md) R14), and a TenantAdmin can restrict the Customer ([due-diligence-decision.md](due-diligence-decision.md) R30). The platform does neither by itself.

What the example shows:

- **A check is asked for by a person, with the person's consent stated.** Nothing is sent because a record was saved or submitted.
- **The answer is facts per source.** Nobody is told "passed".
- **The verification is still a person's statement.** It rests on the check as it rests on the passport.
- **The link is named, and it may come after the approval.** The approver reads that it is open.
- **The receipt is copied, not judged.** The platform does not compare "NGATA C" with "Casey Ngata".

---

## 2. Scope

**In**

- Domain: `DueDiligenceIdentityCheck` with its results; the link of an `IdentityVerification`; the identity check setting of a `Tenant`.
- Application: the ports `IIdentityChecks` and `IIdentityCheckConnections`; the service of the job; the commands and queries of §7.
- Infrastructure: the adapter `SimulatorIdentityChecks` (HTTP, `X-Api-Key`); the recurring job `identity-check-sync:{connection}`; the mappings.
- Database: one script.
- HTTP: the routes of §8.
- Simulator: the identity check provider (§4.8), one script.
- Configuration: named identity check connections; AppHost and deploy entries (§9.1).
- Seeds: `TestSeed`, the demo tenant and the rich seed (§9.1).
- Tests: §10, with the cross-tenant 404 and the 404 of another Adviser's Customer on every route.

**Out**

- A page. The Adviser Portal gets the checks of a party, "Ask for a check", the link and its completion from a portal spec of its own, and the Back Office gets the setting of a Tenant from another (§9).
- A real provider. Only the simulator's adapter is built (roadmap §7; future-plans §12).
- Anything that needs the person's own device or sign-in: a verified RealMe identity, a credential of a service accredited under the Digital Identity Services Trust Framework, the chip of an e-passport, and a comparison of a face with a photo with a liveness test (the code, 1.2 and 1.3.4(a) and (d), 1.3.6(a)). The Customer Portal is read-only (custodial-roadmap D6), and a Customer who sends something is KY12. A firm whose provider does one of these outside the platform records it as today, and names it as the link (R27).
- A copy of a document sent to a provider, and a document read by machine (roadmap §7). The `worker` does not read the document store (due-diligence-evidence R37).
- A check of an address. At the enhanced level the address is verified from a supporting document, as today (due-diligence-enhanced R23; point 3).
- A check of an entity against a register of companies. Only a party of the kind `Person` is checked (point 25).
- A check that the platform starts: on a save, on a submit, or again after a time (R16).
- A verification that the platform records from an answer, and a rule that reads a result (R25).
- A hold of the first receipt until a person has looked at its payer, a comparison of a payer name with a legal name, and an alert when the two differ. The first is point 13; the last is the first rule of account monitoring (KY10; roadmap Q17).
- A review reason, a list or a notice for a link that stays open (point 14).
- A limit on what a Customer may do while a link is open. The platform has no transaction limit to offer (§11, "Found while writing").
- A count of the checks of a Tenant, a price and a bill (R16, point 17).
- A permission of its own for asking, and a compliance role: KY15. Its spec: [compliance-role.md](compliance-role.md) (accepted 2026-12-17, landed 2026-12-17). The role asks with `due-diligence.manage`; asking has no permission of its own (its point 12).
- A check of a pathway of the code. A person records the method and the link, and the platform checks neither (due-diligence-evidence R6).
- The Customer's own tick of a consent in the Customer Portal: KY12.
- The end of retention: KY16 (R47).

---

## 3. Stories

1. As an Adviser I ask for an electronic check of my Customer from the record, and I do not copy a name and a passport number into a provider's site.
2. As an Adviser I say on what day and how my Customer agreed to the check, and the platform keeps it with the check.
3. As an Adviser I read what each source said about the name, the date of birth and the document.
4. As an Adviser I record a verification that rests on the check, and I say what links my Customer to the identity that was checked.
5. As a TenantAdmin who decides on a record, I read the check, its results and whether the link is open, before I approve.
6. As an Adviser I complete a link by naming the first deposit, and the platform keeps who paid it as the bank said.
7. As an Adviser I cancel a check that I asked for by mistake, or that waits for a provider that is down.
8. As an Adviser I see that a check was of a name that has changed since, and I cannot rest a verification on it.
9. As a firm that verifies face to face, I corroborate a driver licence with a check, and record the verification as `InPerson`.
10. As a firm with no provider I record an electronic check as I do today, with a source I type.
11. As a SystemAdmin I say which provider a firm uses, and I read where that provider holds what it is sent.
12. As the firm I know that a check is sent only when one of us asked for it, and that a second one of the same details is not sent while the first waits.
13. As a Customer I read nothing new, and nothing of what a source said about me.
14. As the simulator operator I add a person to a source, take one off and make the provider unavailable, so that each case can be shown.
15. As the firm I read, years later, what was sent on which day, to which provider and in which country, with whose consent, and what came back.
16. As the author of the next items I find the payer of a first deposit beside the verification it links (KY10), and a check that is written for a party (KY12).

---

## 4. Rules

### 4.1 Access

| ID | Rule |
| --- | --- |
| R1 | **Access.** No new permission. Every route of this spec under `/users/customers/{customerId}/due-diligence` takes `customers.manage` (TenantAdmin) or `customers.manage-own` (Adviser), with the scope of every `/users/customers` route (customers R17), as the routes of the evidence do (due-diligence-evidence R1). `GET /identity-check-connections` takes `tenants.manage`. Missing or dead Bearer → 401, never 302. A SystemAdmin and a Customer → 403 on the routes under a Customer. A disabled current Tenant → 403 (identity-auth §4.5). Every id in a path or a body is a PublicId. A Customer of another Tenant, a Customer who is not assigned to the calling Adviser, an id that is not a Customer, an unknown id, and a party, an identity check or a verification that does not belong to the Customer in the path → 404, not 403. The staff routes of this spec that take the two names also take a third, `due-diligence.manage`, which a ComplianceOfficer holds, with every Customer of the Tenant in scope ([compliance-role.md](compliance-role.md) R10, R11; accepted 2026-12-17, landed 2026-12-17). |
| R2 | **Who does what.** The Adviser of the Customer or a TenantAdmin asks for a check, cancels one, reads the answer and completes a link: the people who record evidence (due-diligence-evidence R2). The `worker` sends a check and stores the answer. A SystemAdmin gives a Tenant its connection. A Customer writes nothing and reads nothing of this spec (R34). A ComplianceOfficer asks, cancels, reads and completes too, for any Customer of the Tenant ([compliance-role.md](compliance-role.md) R10; accepted 2026-12-17, landed 2026-12-17). |
| R3 | **A Disabled Customer, and a Customer with no record.** The checks of a Disabled Customer are asked for, read and cancelled as those of an Active one (due-diligence-evidence R3). A Customer with no record has no party, so there is nothing to check. |

### 4.2 The provider and its connection

| ID | Rule |
| --- | --- |
| R4 | **Identity check provider.** A new outside party role ([ADR 0021](../adr/0021-outside-parties-behind-ports.md) rule 1): a party that compares a name, a date of birth and the details of a document with electronic sources, and says for each source what matched. The platform reaches it through the port `IIdentityChecks`, from the `worker` only (ADR 0021 rules 4, 12). The simulator is one adapter (rule 2). It is a sixth role, beside the screening provider; a firm that buys both services from one company has two connections. |
| R5 | **Configured, not stored.** An **identity check connection** is a named entry in configuration, like a screening connection (due-diligence-screening R5): `IdentityCheckConnections:{name}:Adapter` (only `Simulator` in this slice) and `IdentityCheckConnections:{name}:Country` on `webapi` and `worker`; on `worker` also `BaseUrl`, `ApiKey`, optional `TimeoutSeconds` (integer 1 to 60, default 10) and optional `PollMinutes` (one of 1, 2, 3, 4, 5, 6, 10, 12, 15, 20, 30, 60; default 1). A name is 1 to 50 characters, a lower-case letter followed by lower-case letters, digits and hyphens. `Country` is a code of `Countries`: where the provider holds what it is sent. The secret is only on `worker` (ADR 0021 rule 17). A host whose configuration has a bad name, an unknown adapter, no `Country` or an unknown one, or (on `worker`) a missing `BaseUrl` or `ApiKey` or a `TimeoutSeconds` or `PollMinutes` outside its values fails at start-up, before it listens. The rule reads the configuration, not the environment name (ADR 0021 rule 3). No connection configured is valid: no check can be asked for. |
| R6 | **The identity check setting of a Tenant.** Every Tenant has `identityChecks`: `{ "connection" }`, the name of an identity check connection configured on `webapi`, or `null` when the firm uses no provider on the platform. A SystemAdmin writes it with the Tenant (`tenants.manage`), as the screening settings are written (tenants R26): `identityChecks` is optional on `POST /tenants` (omitted or `null`: no connection) and on `PUT /tenants/{id}` (omitted or `null`: unchanged; present: the object replaces the setting, and `connection` must be in it, as a name or as `null`). An unknown connection → 400 `errors.IdentityChecks`, `Unknown identity check connection.` Any other wrong shape → 400 `errors.IdentityChecks`, `IdentityChecks must give a connection or null.` The script gives every Tenant that exists `simulator` (custodial-roadmap D19, as script `0086` did for the screening). Whether a firm uses a provider is its own choice (roadmap P10); a firm with none records an electronic check as a source it types, as before (R24). |
| R7 | **Connection list.** `GET /identity-check-connections` (`tenants.manage`) → the list envelope of `{ name, adapter, country, countryName, checks }`, sorted by name, every entry on page 1. `checks` is `{ lastSucceededAt, lastFailedAt, lastFailure }`, `null` until the first check was tried (R22). No URL, key or timeout. A TenantAdmin, an Adviser and a Customer → 403. |
| R8 | **What the port stands for, and what the platform does not judge.** The port carries one kind of question: a comparison of data with electronic sources. In the words of the Identity Verification Code of Practice 2026 that is the information assurance of its subpart 1.3: a source "against which the customer's full name and date of birth is verified". It carries no binding assurance: nothing in a check shows that the person the firm deals with is the holder of the identity, which the code asks for separately for most sources (1.3.5) and which this spec calls the **link** (§4.6). The platform does not say which sources a provider asks, whether a source is "reliable and independent" (the Act, section 13), or whether an answer is enough: a result names its source, and which sources a firm needs is in the firm's contract with its provider and in its own programme (roadmap P1). |

### 4.3 An identity check

| ID | Rule |
| --- | --- |
| R9 | **Identity check.** One question to the Tenant's identity check provider about one party of a due diligence record. It belongs to a party, as evidence does (due-diligence-evidence R5), and it is part of the *evidence of identity* of that party. Its status is `Pending` (asked for and not answered), `Answered` or `Cancelled` (R14). An answered check is never changed, and no check is ever deleted. Only a party of the kind `Person` is checked. |
| R10 | **Asking.** `POST …/due-diligence/parties/{partyId}/identity-checks` with `{ "document", "consent", "rowVersion" }` → 201 `{ "id" }`: one `Pending` check on the Tenant's connection. `document` is `null` or the id of one document (R11). `consent` is R12. `rowVersion` is the row version of the record that the staff read returned, so that the check is of the particulars the person read (due-diligence-evidence R23); missing → 400 `errors.RowVersion`, stale → 409 `stale_row_version`. The check keeps: the first name, the middle names, the family name and the date of birth of the party in the current submission (due-diligence-decision R4), and the number of that submission; the document; the consent; the connection and the `Country` its configuration gives on that day; who asked, with the name as it was then, and when. A check may be asked for while the record is in any status, also `Submitted`: it changes no evidence that a submission rests on. A body with any field this rule does not name → 400. |
| R11 | **The document of a check.** A check names no document or one. The document must be one of the same party that is not removed, has the group `Identity` and holds a number (due-diligence-evidence R8 to R10); else 400 `errors.Document`, `Document must be an identity document of this party that holds a number.` A second document is a second check. The check keeps the id of the document and not its number: the number stays in one place. The platform does not check that a provider can check a document of that type; a source that cannot says `NotChecked` (R20). |
| R12 | **Consent.** `consent` is required: `{ "givenOn", "how" }`. `givenOn`: the day the person who is checked agreed that their details are compared with electronic sources, as `yyyy-MM-dd`, from 1900-01-01 to the day after the current UTC day (due-diligence-evidence R25). `how`: how they agreed, in words, trimmed, 1 to 500 characters ("Signed application form, section 4"). Either missing or wrong → 400 `errors.Consent`, `Consent must give the day it was given and how.` It is the statement of the person who asks, as a verification is; the platform does not check that a consent was given, holds no form and asks the Customer nothing. A check is not sent without it. One consent may be stated on several checks. What a firm must tell a person about a check, and whether a source asks for a consent in a form of its own, are the firm's and its provider's (§11). |
| R13 | **When a check is not asked for.** A party of the kind `Entity` → 400 `errors.Party`, `Only a person has an identity check.` A party that is not in the current submission → 400 `errors.Party`, `The party is not in the current submission.` (due-diligence-entities R43). A party with no family name or no date of birth → 400 `errors.Party`, `The party has no name and date of birth to check.` The Tenant has no connection, or names one that is not configured on `webapi` → 400 `errors.IdentityCheck`, `The firm has no identity check provider.` The party has a `Pending` check of the same name, the same date of birth and the same document, or the same lack of one → 400 `errors.IdentityCheck`, `An identity check of this party with these details is already waiting for its answer.` The party holds 20 checks that are not cancelled → 400 `errors.IdentityCheck`, `A party holds at most 20 identity checks.` A party need not be under due diligence: a firm may check any person of a record whose name and date of birth it holds. |
| R14 | **Cancel.** `POST …/due-diligence/identity-checks/{checkId}/cancel` with an empty object → 204, while the check is `Pending`; else 400 `errors.Status`, `The identity check is <status> and cannot be cancelled.` It keeps who cancelled, with the name as it was then, and when. A cancelled check is sent no more, and an answer that arrives for it is dropped (R21). When an attempt was made before the cancel, the provider may have the details and may have answered them: the check keeps its attempts, so a reader can tell. A cancelled check stays on the record. |
| R15 | **Of the particulars.** A check is **of the particulars** of its party while the three name fields and the date of birth it kept equal the party's in the current submission, character for character, a missing field equal to a missing one (the rule of due-diligence-evidence R28). The read says so as `matchesParticulars`. It is worked out at the read and is not stored. A change of the name or of the date of birth ends it: the person who was checked is no longer the person on the record. |
| R16 | **Only when a person asks.** The platform asks for no check by itself: not when a record is saved or submitted, not on a schedule, not when a name changes. A check sends a document number to an outside party and may cost the firm money at a real provider, so each one has a person who asked and a consent that person stated. The platform counts no check as money and bills nothing: what a check costs is in the firm's contract with its provider. What keeps the number down is this rule, the refusal of a second check of the same details while one waits, and the 20 of R13. |

### 4.4 Sending a check and storing its answer

| ID | Rule |
| --- | --- |
| R17 | **One recurring job per connection.** `worker` registers `identity-check-sync:{connection}` for each configured identity check connection, on the new queue `identity-checks`, every `PollMinutes` of that connection (UTC; cron as deposit-matching R6). No automatic Hangfire retries; the schedule is the retry (ADR 0021 rule 15). A run that starts while another run of the same connection is still going ends at once. A recurring job of a connection that is no longer configured is removed when the `worker` starts. |
| R18 | **The send step.** A run sends every `Pending` check of the connection, oldest first, at most 200 in a run. Per check: record the attempt (attempts + 1, the time) and commit, then call the port with a timeout (ADR 0021 rules 12, 13). The call carries the check's PublicId as the **check id**; the first name, the middle names, the family name and the date of birth the check kept; and, when the check names a document, the type, the issuing country, the number and the expiry date of that document as the record holds them. Nothing else: no Tenant, no Customer, no party id, no address, no email address, no consent text, no other document and no copy of one. A check of a disabled Tenant gets no first attempt; one that already has an attempt is sent again, because the provider may have it (withdrawals R32). |
| R19 | **The outcome of a send.** `Answered` with a reference and results → R21. A failure of the call (`Unreachable`, `Timeout`, `Unauthorized`, `Unavailable`, `BadResponse`) or an answer the platform cannot store (`InvalidAnswer`, R20) → the check stays `Pending` with `lastFailure` set, and the next run sends it again with the same check id and the same content; the platform never sends a second id for the same check, and the provider must treat a repeat as the same check. `lastFailure` never carries a message of the provider. One check's failure never stops the others, with one exception that spares a provider that is down: after three sends in a row that fail as `Unreachable`, `Timeout` or `Unavailable`, the run sends no more and leaves the rest for the next run. A run in which any send failed is reported to Hangfire as failed after every check was tried, and logged with the connection, the check's PublicId and the failure. |
| R20 | **An answer the platform can store.** A reference of 1 to 100 characters. From 0 to 10 **results**, one for each source the provider asked, each with: a source name, trimmed and cut to 200 characters, not empty and used once in the answer; `name`, `dateOfBirth` and `document`, each one of `Matched` (the source holds it as it was sent), `NotMatched` (the source was asked and does not) and `NotChecked` (the source was not asked about it, or cannot say); and optionally a detail, cut to 500 characters: what the source says in words. `document` is `NotChecked` in every result of a check that sent no document. An answer with anything outside this is stored in no part, and the failure is `InvalidAnswer`. An answer with no result is a valid answer: no source had anything to say. The platform stores no verdict of the provider, no score and no data of a source beyond these: a source says whether what it was sent is consistent with what it holds, and returns none of what it holds. |
| R21 | **Stored before it is used.** The answer is written in one database transaction (ADR 0021 rule 7): the check becomes `Answered` with the time and the reference, and each result is written with its content as the provider gave it, in the order of the answer. The check's `RowVersion` guards it; a conflict leaves it for the next run. An answer for a check that is already `Answered` or `Cancelled` is dropped. The response of the call is the answer: a check is a question, and nothing is posted from it. ADR 0021 rule 14, which waits for a confirmation in a feed, speaks of a Transaction and does not apply, as for a screening (due-diligence-screening R21). |
| R22 | **The failure is visible** (ADR 0021 rule 16). Each `Pending` check carries `attempts`, `lastAttemptAt` and `lastFailure` on its item (R32). Each connection keeps `lastSucceededAt`, `lastFailedAt` and `lastFailure` of its last send, shown by R7. |

### 4.5 The answer as evidence

| ID | Rule |
| --- | --- |
| R23 | **A verification may rest on identity checks.** Changes due-diligence-evidence R24. The body of `POST …/parties/{partyId}/verifications` takes `identityChecks`: a list of 0 to 5 ids of identity checks, without a repeat; left out means none. Each must be a check of the same party that is `Answered` and of the particulars (R15); and `verifies` must name `Name` or `DateOfBirth`, which are all that a check is about. Else 400 `errors.IdentityChecks`: `IdentityChecks names a check that is not an answered check of this party's name and date of birth.`, or `An identity check supports a verification of the name or the date of birth.` A verification of any method may name checks: a firm that sees a driver licence face to face and confirms it with a register records the method `InPerson` (the code, 1.1.1(c)(i)). A verification **rests on** the checks it names, as it rests on its documents, and a decided submission keeps them with the verification (due-diligence-decision R9, R20). A check on which a verification rests reads `"inEvidence": true`. |
| R24 | **The source of an electronic verification.** Changes due-diligence-evidence R24. A verification with the method `Electronic` names at least one identity check, or a `source`; with neither → 400 `errors.Source`, `An electronic verification names an identity check or a source.` With a check, `source` and `sourceReference` are optional: the results name their sources, and the check has its reference. With none, `source` is required as before: a check that was made outside the platform is recorded as today. For the other three methods `source` and `sourceReference` are refused as before. |
| R25 | **The platform reads no result.** A verification may rest on a check whatever its results say: no rule refuses a verification of the name because a source said `NotMatched`, and no rule asks for a number of sources. A person of the firm reads the results and says what they verified, and the person who decides reads the same results beside that statement (roadmap P1; due-diligence-evidence R6). The platform never writes a verification from an answer, and an answered check with every result `Matched` changes nothing in `unverified` until a person records a verification. |
| R26 | **A check and its document.** Changes due-diligence-evidence R14. A document that a `Pending` check names is not removed → 409 `document_in_evidence`: the check is sent with the number, and a repeat must carry the same content (R19). A person cancels the check first. Once the check is answered or cancelled, the document is removed as before, while no verification rests on it; the check then reads its document with `"removed": true` and the type alone. The removal of a copy is not held by a check: no copy is sent. |

### 4.6 The link

| ID | Rule |
| --- | --- |
| R27 | **Link.** Changes due-diligence-evidence R24. A verification with the method `Electronic` may say what binds the person the firm deals with to the identity that was verified: `link`, `null` or `{ "mechanism", "note", "completedOn" }`. `mechanism` is one of four. `Biometric`: the person's face was compared with the photograph of their document, with a test that a live person was present, by a provider or a tool outside the platform. `FirstPayment`: the first payment into the Customer's account comes from a bank account in the person's name. `InPersonVisit`: the person visits the firm and shows the original document. `Other`: anything else the firm's programme names. `note`: trimmed, 1 to 1,000 characters; required for `Other`, optional for the rest. `completedOn`: `null`, or the day the link was made, from 1900-01-01 to the day after the current UTC day; for `FirstPayment` it is `null` at the write, since that link is completed with R28. A wrong shape → 400 `errors.Link`. `link` on a verification of another method → 400 `errors.Link`, `Only an electronic verification takes a link.`: a document seen face to face is compared with the person there and then (the code, 1.1.4). `link` is optional: a single source may give both assurances (the code, 1.3.3(a)), and the platform checks no pathway. A verification from before this slice reads `"link": null`. A verification by reliance takes no link either ([due-diligence-reliance.md](due-diligence-reliance.md) R13; accepted and landed 2026-12-17). |
| R28 | **Open, and complete.** A link with no `completedOn` is **open**: the firm says how the person will be bound to the identity, and that it has not happened yet. `POST …/due-diligence/verifications/{verificationId}/link/complete` with `{ "completedOn", "note", "receipt" }` → 204. `completedOn` is required, a day in the range of R27. `note` is optional, 1 to 1,000 characters. `receipt` is R29. The verification must be in force and have an open link; else 400 `errors.Link`, `The verification has no open link.` The link keeps who completed it, with the name as it was then, when, the day and the note; a link that was complete at the write keeps the verifier and the time of the write. A completion is not undone and not changed: a person who completed the wrong link withdraws the verification and records another (due-diligence-evidence R27). A link may be completed while the record is in any status, also `Submitted`: it adds a fact and changes no cover (R30). It does not change the row version of the record. |
| R29 | **The first payment.** For a link with the mechanism `FirstPayment`, the completion takes `receipt`: the id of a Transaction, or `null`. The Transaction must be on a Custodial account of the Customer in the path, have a *bank receipt detail* (deposit-matching R11: it was posted from a line of a bank statement), be no Reversal and not be reversed; else 400 `errors.Receipt`, `Receipt must be a deposit of this Customer that came from a bank statement line and is not reversed.`, also for an id the caller cannot read. The link then keeps the id of the Transaction and a copy of its value date, its payer name and its masked payer account, as the bank receipt detail holds them on that day (roadmap P4). With no `receipt`, `note` is required → 400 `errors.Note`: the person says how they know. `receipt` with another mechanism → 400 `errors.Receipt`. The platform does not check that the receipt is the first one of the Customer, that the payer name is the person's, or that the paying account is at a New Zealand registered bank: a person looks at what the bank said and decides (R31). |
| R30 | **An open link changes no cover.** A verification with an open link is in force and covers what it verified as any other (due-diligence-evidence R28): `unverified`, ready, the submit, the approval and the gate on a Custodial account read it as before (due-diligence-decision R7, R9, R26). So a record is approved, and an account opens, while a link by first payment is open; it cannot be otherwise, since no payment arrives before an account exists. What the platform adds is that nobody decides without seeing it: each party entry of the staff read and of the evidence read carries `linkOpen`, `true` when a verification in force of the party that covers something has an open link. A decided submission keeps the verifications it rests on, and a link keeps the time of its completion, so a reader can tell whether a link was open at a decision. Nothing else follows from an open link: no flow reads it, no review reason is raised, and nothing is restricted. From KY10 a first deposit whose payer name does not hold the Customer's name raises an alert of the rule `PayerName`, whose detail says `firstPaymentLinkOpen`; it holds nothing either ([account-monitoring.md](account-monitoring.md) R10; accepted 2026-12-16, landed 2026-12-16). |
| R31 | **What a link is not.** It is the statement of a person of the firm. `Biometric` does not mean that the platform compared a face, and a completed `FirstPayment` does not mean that the platform matched a payer with a Customer. The masked payer account holds the last four characters of an account number (deposit-matching R11), so the platform cannot tell at which bank the account is; the payer name is the one the paying bank sent. Whether that is "an account/facility held in the customer's name at a New Zealand registered bank" (the code, 1.3.6(b)) is for the person who completes the link, under the firm's programme. A firm that approves a record with an open link by an in-person visit uses the delayed verification of the Act (section 16(3); the code, footnote 16), and the conditions of that section are the firm's to meet. |

### 4.7 The reads

| ID | Rule |
| --- | --- |
| R32 | **The evidence read.** Changes due-diligence-evidence R31. `GET …/due-diligence/evidence` gains `identityCheckProvider`: `null`, or `{ connection, country, countryName }` of the Tenant's connection when `webapi` knows it; and on each party entry `identityChecks`, every check of the party, oldest first, and `linkOpen` (R30). A check item is in §8.1: its status, what it checked, `matchesParticulars`, its document, its consent, the connection and the country, who asked and when, the attempts and the last failure, the time and the reference of the answer, the results, the cancellation and `inEvidence`. A verification item gains `identityChecks`, the ids of the checks it rests on, and `link`, with `open` and what its completion kept (§8.1), wherever a verification is returned. A former party is returned with its checks (due-diligence-entities R43). This read is still not recorded: it holds no full number and no copy. |
| R33 | **The staff read of the record.** `GET /users/customers/{customerId}/due-diligence` gains `linkOpen` on each party entry (R30). Nothing else of this spec is on it: the checks are on the evidence read. The Customer item and the Customer list carry nothing of this spec. |
| R34 | **A Customer reads nothing new.** `GET /users/me/due-diligence` returns what it returns today (due-diligence-evidence R35; due-diligence-entities R44): no check, no result, no consent text, no link and no `linkOpen`. A verification that a person records from a check takes a name out of `unverified`, as any verification does. What a source said about a person is not shown to them by a page; a formal request to read what is held is handled by the firm (roadmap §7). |
| R35 | **The tenant item** carries `identityChecks` with `connection` and, read only, `country` and `countryName` of the connection (`null` when the Tenant has none or the name is not configured on `webapi`), on every read of it. A TenantAdmin and an Adviser read it on their own firm's item (`tenants.read`): the firm sees which provider it is on and where that provider holds what it is sent. |

### 4.8 The simulator's identity check provider

The sixth party of [simulator.md](simulator.md) §4.6. Every party route follows its R27 (outage), R30 (key) and R33 (no platform knowledge). Its routes say `identity-checks` and never `identity` alone, which is the name of the platform's sign-in host.

| ID | Rule |
| --- | --- |
| R36 | **Sources the operator fills.** The provider holds **identity records**, each in a **source**: `source` (the name of the source, required, 1 to 200 characters), `familyName` (required), `firstName` (optional), `dateOfBirth` (required), and optionally a document as `documentType`, `issuingCountry` and `documentNumber`, all three or none, and a `detail` (1 to 500 characters). `POST /control/identity-checks/records` → 201 `{ id }`; `GET /control/identity-checks/records` lists them, the removed ones marked; `POST /control/identity-checks/records/{id}/remove` takes one off, and later checks no longer read it. A record is not changed: the operator removes it and adds another, which has another id. A source exists while a record that is not removed names it. |
| R37 | **Standing records.** Configuration `Simulator:IdentityChecks:StandingRecords` lists records that are added when the world is created and again after every reset; a bad entry stops the host before it listens. |
| R38 | **A check.** Party route `POST /party/identity-checks/checks` with `{ checkId, firstName, middleNames, familyName, dateOfBirth, document }`, where `document` is `null` or `{ type, issuingCountry, number, expiryDate }` → 200 `{ reference, results }`: one result for each source, sorted by the source's name, at most 10. Each result is `{ source, name, dateOfBirth, document, detail }`. |
| R39 | **How a source answers.** Names are compared without regard to case, after trimming and with runs of spaces read as one; a record with no first name fits any first name; middle names and the expiry date are not compared. A document number is compared by its letters and digits in upper case. `document`: `NotChecked` when the check has no document, or the source has no record with a document of that type and issuing country; otherwise `Matched` when one of those records has the number, and `NotMatched` when none has. The **candidate** of the source: the record with that document when `document` is `Matched`; otherwise its record whose family name and first name fit the check's, the one with the check's date of birth first, then the one that was added first. `name`: `Matched` when there is a candidate and its names fit the check's; else `NotMatched`. `dateOfBirth`: `NotChecked` when there is no candidate; else `Matched` when the two days are equal, and `NotMatched` when they are not. `detail`: that of the candidate, or `null`. |
| R40 | **Idempotent.** The provider stores each check with its answer. A second call with the same `checkId` and the same body returns the stored answer, also when the records have changed since. The same `checkId` with another body → 409. It keeps a hash of the body for that comparison and, to show its operator what was asked, the names, the date of birth, the type and the country of the document and the number masked to its last four characters; it does not keep the number. |
| R41 | **Mode.** `POST /control/identity-checks/mode` with `{ "mode": "Answer" | "Unavailable" }`. While `Unavailable`, the party route answers 503 after the credential check, and stores nothing. The outage switch of the world does the same for every party. `GET /control/identity-checks` returns the mode and the counts of records, of sources and of checks; `GET /control/identity-checks/checks` lists the checks it answered, newest first. |
| R42 | **Ids.** A record id is `{WorldId:N}-IR{n}` and a reference `{WorldId:N}-IC{n}` (simulator R25). |
| R43 | **Reset.** A reset empties the records and the checks, adds the standing records and sets the mode to `Answer`. The platform's checks of the old world stay as they are. Log actions: `IdentityRecordAdded`, `IdentityRecordRemoved`, `IdentityCheckModeChanged`. A check received on the party port is not a control action. |
| R44 | **Invented people only.** Every standing record and every record a seed adds is an invented person in a source whose name says it is a sample (roadmap P12). The provider is a test tool: it is not a register of real people, it is connected to no real source, and the answer of a check says nothing about a real person or a real document. |

### 4.9 What never leaves, and what stays

| ID | Rule |
| --- | --- |
| R45 | **Nowhere else.** A check, its results, a consent and a link are returned by the routes of §8 and by nothing else: no report, no export, no item of another resource. No domain event and no outbox event is raised. What leaves the platform is the call of R18, to the provider of the Tenant's connection, and nothing more. It is the second thing that leaves, beside the check of a screening (due-diligence-screening R56), and the first that carries a document number. One document prints them since, the due diligence file of a Customer, for a holder of `due-diligence.file`: every check with its consent and its results, and every link. The register prints nothing of them ([due-diligence-file-and-register.md](due-diligence-file-and-register.md) R53; accepted 2026-12-16, landed 2026-12-17). A second document prints something of them since, the reliance file: for each identity check that a printed verification rests on, the time of the answer, the reference and each result by source, and of a link its mechanism and whether it is complete, with no consent, no note and no payer ([due-diligence-reliance.md](due-diligence-reliance.md) R25, R26; accepted and landed 2026-12-17). |
| R46 | **Not in a log.** No log line, validation message or problem detail carries a name or a date of birth that was checked, a document number, a result, a detail of a source, a consent text, a note, or the payer of a receipt. The adapter logs no body of a request or of a response, and a failure is logged by its kind. The request log names the command, the caller, the Customer and the ids of the path; each command of this spec that carries a text is a class whose `ToString()` prints that and nothing else ([known issue](../known-issues/request-log-prints-record-requests.md)). A test proves it for writes that succeed, writes that fail and a run of the job. |
| R47 | **What stays.** A check, its results and a link are never deleted. They are records of how an identity was verified, which the Act asks a firm to keep for at least 5 years after the business relationship ends (section 50; due-diligence-evidence R39); this slice deletes nothing by a date, and the end of that time is KY16. A check keeps no document number, so the removal of a document still clears the number everywhere on the platform (due-diligence-evidence R14). Since then the day through which the records of a Customer who has left are kept is shown, as the keep-until day; nothing is removed on it, and the removal is still KY16 ([due-diligence-file-and-register.md](due-diligence-file-and-register.md) R9, R56; accepted 2026-12-16, landed 2026-12-17). |

Policies: none added.

---

## 5. Domain

| Type | Kind | Notes |
| --- | --- | --- |
| `DueDiligenceIdentityCheck` | aggregate (new) | Tenant, record, party, `PublicId`, `Status`, the kept name and date of birth, the number of the submission they were read from, the document, the consent, `Connection`, `ProviderCountry`, who asked, the attempts and the last failure, the answer (time, reference), its results, the cancellation, `RowVersion`. `Ask(…)` holds R10 to R13; `RecordAttempt`, `Fail(kind)`, `Answer(reference, results, at)` hold R18 to R21; `Cancel(by, at)` holds R14; `IsOf(particulars)` is R15 |
| `IdentityCheckResult` | entity (new), child of a check | `Position`, `Source`, `Name`, `DateOfBirth`, `Document`, `Detail`. Written once |
| `IdentityCheckStatus` | enum (new) | `Pending`, `Answered`, `Cancelled` |
| `IdentityCheckOutcome` | enum (new) | `Matched`, `NotMatched`, `NotChecked` |
| `IdentityCheckFailure` | enum (new) | `Unreachable`, `Timeout`, `Unauthorized`, `Unavailable`, `BadResponse`, `InvalidAnswer` |
| `IdentityCheckConsent` | value object (new) | `GivenOn`, `How`. Holds R12 |
| `VerificationLink` | value object (new) | `Mechanism`, `Note`, and the completion: the day, who with the kept name, when, the note, and the receipt (`TransactionId`, `ValueDate`, `PayerName`, `PayerAccount`). Holds R27 to R29 |
| `LinkMechanism` | enum (new) | `Biometric`, `FirstPayment`, `InPersonVisit`, `Other` |
| `IdentityVerification` | aggregate (changed) | Gains the identity checks it rests on and `Link`. `Record(…)` takes both and holds R23, R24 and R27; `CompleteLink(…)` holds R28 and R29; whether a named check is answered and of the particulars, and what a receipt holds, are given to it by the handler |
| `IdentityDocument` | aggregate (changed) | `Remove(…)` is also told whether a pending check names it (R26) |
| `Tenant` | aggregate (changed) | Gains `IdentityCheckConnection`. `Tenant.Create` gives none; `SetIdentityCheckConnection(name)` |
| `DueDiligenceRecord`, `DueDiligenceSubmission`, `DueDiligenceParty`, `DueDiligenceScreening` | — | Unchanged. No write of this spec changes the row version of the record |

Invariants:

- A check keeps a family name and a date of birth, a consent with a day and a text, a connection and a country.
- A `Pending` check has no answer and no cancellation. An `Answered` one has a time and a reference. A `Cancelled` one has who and when, and no result.
- A result names a source once in its check. Every result of a check with no document says `NotChecked` for the document.
- A verification rests only on checks of its own party, and only when it verifies `Name` or `DateOfBirth`.
- Only a verification with the method `Electronic` has a link. A link with the mechanism `Other` has a note.
- A completed link has a day, who and when. Only a link with the mechanism `FirstPayment` has a receipt.
- The actions depend on the aggregate, the caller and the time they are given, and on nothing else: no clock, no store.

Domain events:

- None.

Update [domain-model.md](../domain-model.md) in the same change.

---

## 6. Database

### 6.1 Platform (`MyWealthDbV2`)

| Table | Change | Index / FK |
| --- | --- | --- |
| `DueDiligenceIdentityChecks` | add. `Id`, `PublicId`, `TenantId`, `RecordId`, `PartyId`, `SubmissionId`, `Status int`, `FirstName nvarchar(100) NULL`, `MiddleNames nvarchar(100) NULL`, `FamilyName nvarchar(100)`, `DateOfBirth date`, `DocumentId NULL`, `ConsentGivenOn date`, `ConsentHow nvarchar(500)`, `Connection nvarchar(50)`, `ProviderCountry char(2)`, `RequestedByUserId`, `RequestedByName nvarchar(200)`, `RequestedAt`, `Attempts int`, `LastAttemptAt NULL`, `LastFailure int NULL`, `AnsweredAt NULL`, `Reference nvarchar(100) NULL`, `CancelledByUserId NULL`, `CancelledByName nvarchar(200) NULL`, `CancelledAt NULL`. RowVersion + audit | `PublicId` unique. Unique `(TenantId, Id)`. FK `(TenantId, RecordId)` → `DueDiligenceRecords`; `(TenantId, PartyId)` → `DueDiligenceParties`; `(TenantId, SubmissionId)` → `DueDiligenceSubmissions`; `(TenantId, DocumentId)` → `DueDiligenceDocuments`; the two user columns → `Users`. Index `(Connection, Status, RequestedAt)` for the send step; index `(PartyId, RequestedAt)`; index `(DocumentId)` for R26. CHECK `Status` 0 to 2; `LastFailure` null or 0 to 5; `AnsweredAt` and `Reference` set exactly when `Status = 1`; the three cancellation columns set exactly when `Status = 2` |
| `DueDiligenceIdentityCheckResults` | add. `IdentityCheckId`, `Position int`, `TenantId`, `Source nvarchar(200)`, `NameOutcome int`, `DateOfBirthOutcome int`, `DocumentOutcome int`, `Detail nvarchar(500) NULL` | PK `(IdentityCheckId, Position)`. FK `(TenantId, IdentityCheckId)` → `DueDiligenceIdentityChecks`. Unique `(IdentityCheckId, Source)`. CHECK the three outcomes 0 to 2; `Position` 0 to 9 |
| `DueDiligenceVerificationIdentityChecks` | add. `VerificationId`, `IdentityCheckId`, `TenantId` | PK `(VerificationId, IdentityCheckId)`. FK `(TenantId, VerificationId)` → `DueDiligenceVerifications`; `(TenantId, IdentityCheckId)` → `DueDiligenceIdentityChecks`. Index `(IdentityCheckId)`, for `inEvidence` |
| `DueDiligenceVerifications` | alter. Add `LinkMechanism int NULL`, `LinkNote nvarchar(1000) NULL`, `LinkCompletedOn date NULL`, `LinkCompletedByUserId NULL`, `LinkCompletedByName nvarchar(200) NULL`, `LinkCompletedAt NULL`, `LinkCompletionNote nvarchar(1000) NULL`, `LinkReceiptTransactionId NULL`, `LinkReceiptValueDate date NULL`, and `LinkReceiptPayerName` and `LinkReceiptPayerAccount` with the types of `TransactionBankReceiptDetails`. The CHECK that says `Source` is set exactly when `Method = 2` is replaced by one that says `Source` is set only when `Method = 2` (R24) | FK `(TenantId, LinkCompletedByUserId)` → `Users`; `(TenantId, LinkReceiptTransactionId)` → `Transactions`. CHECK `LinkMechanism` null or 0 to 3, and null unless `Method = 2`; every other link column null when `LinkMechanism` is null; `LinkNote` set when `LinkMechanism = 3`; the four completion columns of who, when and the day all set or all null; `LinkCompletionNote` and the receipt columns only on a completed link; the receipt columns only when `LinkMechanism = 1`, and the value date set when the Transaction is |
| `IdentityCheckConnectionStates` | add. `Connection nvarchar(50)`, `LastSucceededAt NULL`, `LastFailedAt NULL`, `LastFailure int NULL` | PK `(Connection)`. Not tenant-scoped: a connection serves every Tenant that names it, as a screening connection does |
| `Tenants` | alter. Add `IdentityCheckConnection nvarchar(50) NULL`. Every row that exists gets `simulator` | — |
| `DueDiligenceDocuments`, `DueDiligenceSubmissions`, `DueDiligenceRecords`, `DueDiligenceParties`, the tables of the screening and of the review | none | — |

Every FK is RESTRICT. No Customer gets a check from the script, and every verification that exists has no link. That a verification names only checks of its own party is held by the domain and the handler; the tables do not hold it.

A check row holds a name and a date of birth as plain columns, as a verification and a screening do, and no document number.

Script: `database/schema/0089_due_diligence_identity_checks.sql`.

### 6.2 Simulator (`MyWealthSimulatorDb`)

| Script | Content |
| --- | --- |
| `0016_identity_checks.sql` | `IdentityRecords` (`Id bigint` identity PK, `RecordId nvarchar(100)` unique, `Source nvarchar(200)`, `FirstName nvarchar(100) NULL`, `FamilyName nvarchar(100)`, `DateOfBirth date`, `DocumentType nvarchar(50) NULL`, `IssuingCountry char(2) NULL`, `DocumentNumber nvarchar(50) NULL`, `Detail nvarchar(500) NULL`, `AddedAt`, `RemovedAt NULL`); `IdentityChecks` (`Id bigint` identity PK, `CheckId nvarchar(100)` unique, `BodyHash binary(32)`, `FirstName`, `MiddleNames`, `FamilyName`, `DateOfBirth`, `DocumentType NULL`, `IssuingCountry NULL`, `DocumentNumberMasked nvarchar(10) NULL`, `Reference nvarchar(100)` unique, `Answer nvarchar(max)`, `ReceivedAt`, `SimulatorAt`); `IdentityCheckSettings` (one row: `Mode int`) |

Update [database-design.md](../database-design.md) in the same change. Do not add EF migrations.

---

## 7. Application use cases

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Port | `IIdentityChecks` (new) | `CheckAsync(connection, check)` → `Answered(reference, results)` or a failure kind | R18 to R20 |
| Port | `IIdentityCheckConnections` (new) | The configured names, adapters and countries | R5, R6, R7 |
| Service | `SendIdentityChecks(connection)` (new) | — | R18 to R22 |
| Command | `AskIdentityCheck` (new) | id | R1, R10 to R13 |
| Command | `CancelIdentityCheck` (new) | none | R1, R14 |
| Command | `CompleteVerificationLink` (new) | none | R1, R28, R29 |
| Query | `GetIdentityCheckConnections` (new) | envelope | R7 |
| Command | `RecordIdentityVerification` (changed) | id | R23, R24, R27 |
| Command | `RemoveIdentityDocument` (changed) | none | R26 |
| Query | `GetCustomerEvidence`, `GetCustomerDueDiligence`, and each read that returns a verification (changed) | their items with the new fields | R15, R30, R32, R33 |
| Query | `GetMyDueDiligence`, `GetCustomers`, `GetCustomerById` | — | Unchanged (R33, R34) |
| Command | `CreateTenant`, `UpdateTenant`; the tenant reads (changed) | as today | R6, R35 |

The use cases are in `src/Application/DueDiligence/`, with the tenant ones in `src/Application/Tenants/`; the feature partitions are `DueDiligence` and `Tenants`. The adapter and the job are in `src/Infrastructure/IdentityChecks/`.

Where each rule lives:

| Rule | Where |
| --- | --- |
| What a check keeps, its statuses, of the particulars (R10, R14, R15) | `DueDiligenceIdentityCheck` in Domain |
| The document of a check, the pending one of the same details, the 20 (R11, R13) | The handler asks the database and tells the aggregate |
| The answer that can be stored (R20) | The service, before anything is written, with one checker beside `StorableAnswer` of the screening; the adapter maps the wire shape and reports `BadResponse` for what it cannot read |
| The checks a verification rests on, the source of an electronic one, the link (R23, R24, R27, R28) | `IdentityVerification` in Domain; the validator reports what the domain refuses, as in KY2 |
| The receipt of a first payment (R29) | The handler reads the Transaction in the scope of the Customer and gives the aggregate its three values |
| `linkOpen` (R30) | One function of the evidence reader, given the verifications in force and what each covers. The staff read and the evidence read call it |
| No value in a log (R46) | The adapter and the service log ids and failure kinds; the commands are classes whose `ToString()` prints no value |

---

## 8. API

Under `/users/customers/{customerId}/due-diligence`; the table leaves that prefix out.

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| POST | `/parties/{partyId}/identity-checks` | `customers.manage` or `customers.manage-own` | 201 `{ id }` (R10) | 400 / 401 / 403 / 404 / 409 |
| POST | `/identity-checks/{checkId}/cancel` | the same | 204 (R14) | 400 / 401 / 403 / 404 |
| POST | `/verifications/{verificationId}/link/complete` | the same | 204 (R28) | 400 / 401 / 403 / 404 |

Elsewhere:

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| GET | `/identity-check-connections` | `tenants.manage` | 200 envelope (R7) | 401 / 403 |

Changed:

| Method | Route | Change |
| --- | --- | --- |
| GET | `/users/customers/{customerId}/due-diligence/evidence` | `identityCheckProvider`; `identityChecks` and `linkOpen` on each party; `identityChecks` and `link` on each verification (R32) |
| POST | `…/due-diligence/parties/{partyId}/verifications` | Takes `identityChecks` and `link`; an electronic verification names a check or a source (R23, R24, R27) |
| DELETE | `…/due-diligence/documents/{documentId}` | 409 `document_in_evidence` also while a pending check names the document (R26) |
| GET | `/users/customers/{customerId}/due-diligence` | `linkOpen` on each party (R33) |
| GET | `…/due-diligence/submissions`, `…/submissions/{number}` | `identityChecks` and `link` on each verification a submission rests on (R32) |
| POST, PUT, GET | `/tenants`, `/tenants/{id}`, `/tenants/by-code/{code}` | `identityChecks` (R6, R35) |
| GET | `/users/me/due-diligence`, `/users/customers`, `/users/customers/{id}` | None (R33, R34) |

List envelope: `{ items, page, pageSize, totalCount }`; page default 1, pageSize default 20, max 100.

Both BFFs proxy the prefix `/users` already, so the routes under a Customer need no allow-list change; `webapi` answers 403 to a Customer. `/identity-check-connections` is called by the Back Office, which calls `webapi` itself.

Simulator, control port: `GET /control/identity-checks`, `GET|POST /control/identity-checks/records`, `POST /control/identity-checks/records/{id}/remove`, `GET /control/identity-checks/checks`, `POST /control/identity-checks/mode`. Party port: `POST /party/identity-checks/checks` (§4.8).

### 8.1 Bodies

Asking for a check, `POST …/parties/{partyId}/identity-checks`:

```json
{
  "document": "5d2e…",
  "consent": { "givenOn": "2026-12-16", "how": "Signed application form, section 4." },
  "rowVersion": "<base64 of the record>"
}
```

A check item, on the party entry of the evidence read, after step 4 of §1.1:

```json
{
  "id": "c41a…",
  "status": "Answered",
  "checked": { "firstName": "Casey", "middleNames": null, "familyName": "Ngata", "dateOfBirth": "1992-11-03" },
  "submission": 1,
  "matchesParticulars": true,
  "document": { "id": "5d2e…", "type": "Passport", "issuingCountry": "NZ", "removed": false },
  "consent": { "givenOn": "2026-12-16", "how": "Signed application form, section 4." },
  "connection": "simulator",
  "country": "NZ",
  "countryName": "New Zealand",
  "requestedBy": { "id": "<user publicId>", "name": "Alex Adviser" },
  "requestedAt": "2026-12-16T02:10:00Z",
  "attempts": 1,
  "lastAttemptAt": "2026-12-16T02:10:40Z",
  "lastFailure": null,
  "answeredAt": "2026-12-16T02:10:41Z",
  "reference": "5f0c…-IC7",
  "results": [
    { "source": "Sample credit file", "name": "Matched", "dateOfBirth": "Matched", "document": "NotChecked", "detail": null },
    { "source": "Sample passport register", "name": "Matched", "dateOfBirth": "Matched", "document": "Matched", "detail": null }
  ],
  "cancelled": null,
  "inEvidence": true
}
```

`document` is `null` for a check that named none. `country` is the one the check kept (R10). `results` is empty while the check is `Pending` or `Cancelled`. `cancelled` is `null` or `{ by, at }`.

The evidence read also gains, beside `parties` and `upload`:

```json
{ "identityCheckProvider": { "connection": "simulator", "country": "NZ", "countryName": "New Zealand" } }
```

A verification item gains two fields; here after step 7 of §1.1:

```json
{
  "identityChecks": ["c41a…"],
  "link": {
    "mechanism": "FirstPayment",
    "note": "Casey was told that the first deposit must come from a bank account in their own name.",
    "open": false,
    "completed": {
      "on": "2026-12-21",
      "by": { "id": "<user publicId>", "name": "Alex Adviser" },
      "at": "2026-12-22T00:15:00Z",
      "note": null,
      "receipt": { "transaction": "<transaction publicId>", "valueDate": "2026-12-21", "payerName": "NGATA C", "payerAccount": "****7788" }
    }
  }
}
```

Before step 7 the link reads `"open": true, "completed": null`. `receipt` is `null` for a link that was completed without one and for every other mechanism.

Completing a link, `POST …/verifications/{verificationId}/link/complete`:

```json
{ "completedOn": "2026-12-21", "receipt": "<transaction publicId>", "note": null }
```

A cancel: `{}`.

The tenant item gains:

```json
{ "identityChecks": { "connection": "simulator", "country": "NZ", "countryName": "New Zealand" } }
```

A tenant write sends `{ "identityChecks": { "connection": "simulator" } }`, or `{ "connection": null }` for none.

The wire shape of a check is in R38 and §1.1.

### 8.2 Errors

| Case | Answer |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| A SystemAdmin or a Customer on a route under a Customer; anyone but a SystemAdmin on `GET /identity-check-connections` | 403 |
| A caller of a disabled Tenant | 403 |
| A Customer of another Tenant; a Customer not assigned to the calling Adviser; an id that is not a Customer; an unknown id; a party, a check or a verification of another Customer | 404, not 403 |
| A check for an entity, for a party that is not in the current submission, or for a party with no family name or no date of birth | 400 `errors.Party` |
| `document` that is not an identity document of the party with a number | 400 `errors.Document` |
| `consent` missing, without its day or its text, or with a day out of its range | 400 `errors.Consent` |
| A check while the Tenant has no connection that `webapi` knows; while one of the same details waits; the twenty-first of a party | 400 `errors.IdentityCheck` |
| `rowVersion` missing on a check | 400 `errors.RowVersion` |
| A stale `rowVersion` on a check | 409 `stale_row_version` |
| Cancelling a check that is not `Pending` | 400 `errors.Status` |
| `identityChecks` with a repeat, a sixth entry, a check of another party, one that is not answered or one of other particulars; on a verification that verifies neither the name nor the date of birth | 400 `errors.IdentityChecks` |
| An electronic verification with no identity check and no `source` | 400 `errors.Source` |
| `link` on a verification that is not electronic; an unknown mechanism; `Other` without a note; a day out of its range; `FirstPayment` with a day at the write | 400 `errors.Link` |
| Completing a link of a verification that is withdrawn, has no link or has a complete one; without `completedOn` | 400 `errors.Link` |
| `receipt` that is not a deposit of the Customer from a bank statement line, or is reversed; `receipt` with another mechanism | 400 `errors.Receipt` |
| A link by first payment completed with no receipt and no note; a note longer than 1,000 characters | 400 `errors.Note` |
| Removing a document that a pending check names | 409 `document_in_evidence` |
| `identityChecks` of a wrong shape, or with an unknown connection, on a tenant write | 400 `errors.IdentityChecks` |
| Any field a rule does not name | 400 |

No message repeats a value that was sent (R46). No problem code is new. The meaning of `document_in_evidence` in the registry of [api-design.md](../api-design.md) §4.2 gains a clause: a verification rests on the document, or an identity check of it waits for its answer.

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these rules.

---

## 9. UI

None in this slice. The pages are a portal spec in `adviser-portal/`, which this spec does not write, and a Back Office spec for the setting of a Tenant and the list of connections, [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) (accepted and landed 2026-12-18). The staff pages are [adviser-portal-due-diligence-identity-checks.md](../adviser-portal/adviser-portal-due-diligence-identity-checks.md) (accepted 2026-12-18, landed 2026-12-18). What the first has to cover: the checks of a party on the tab Due diligence, with what was sent, to which provider and in which country, and what each source said; "Ask for a check" with the choice of a document and the consent; "Cancel"; a check that is no longer of the particulars; the choice of checks and the link on the verification form; "Complete the link" with the choice of a deposit; `linkOpen` beside the party and on the decision card; and words that say what a result is and is not (R25, R31). The Customer Portal has no change (R34).

Since the staff pages landed (2026-12-18), the evidence of each person has a table of its identity checks with what each source said, "Ask for a check" as a form with the choice of a document and the consent, and "Cancel"; the form of a verification lists the checks it may rest on and has a section for the link; "Complete the link" is a form with the choice of a deposit for a link by first payment; an open link is said beside the party, on the status card and on the decision card; and the page of a document says that a check that waits holds its removal.

### 9.1 Seeds, fixtures and hosting

- **The script** runs with the schema applicator on the next start of `webapi` or `worker`. Every Tenant gets the connection `simulator`. No check is written and no verification gets a link.
- **AppHost.** `webapi` gets `IdentityCheckConnections__simulator__Adapter=Simulator` and `IdentityCheckConnections__simulator__Country=NZ`; `worker` gets the same plus `BaseUrl`, the simulator's `party` endpoint, and `ApiKey`, the parameter `simulator-party-api-key`; the resource `seed-rich` gets what `webapi` gets. `worker` does not wait for `simulator` (ADR 0021 rule 15). The simulator gets two standing records as environment variables, both invented: one person in a sample passport register and in a sample credit file, with a family name that no seeded Customer has.
- **TestAppHost.** No connection is configured; functional tests replace `IIdentityChecks` and `IIdentityCheckConnections` with in-memory fakes (ADR 0021 rule 19), and `tests/Simulator.Tests` uses the simulator's test database.
- **VPS** ([deployment.md](../deployment.md) §5): `.env` keys `IdentityCheckConnections__simulator__Adapter` and `IdentityCheckConnections__simulator__Country` for `webapi` and `worker`; `IdentityCheckConnections__simulator__BaseUrl=http://simulator:8082`, `IdentityCheckConnections__simulator__ApiKey` (the party key) and optional `IdentityCheckConnections__simulator__PollMinutes` for `worker`. With the simulator's compose profile off, the `worker` reports its sends as failed and every check waits, which holds nothing.
- **`TestSeed` and the demo tenant.** Each demo firm and the demo tenant get the connection `simulator` when `webapi` has it configured, as they get their screening connection. No check and no link is seeded there.
- **The rich seed.** No `worker` answers during a seed, so `webapi --seed-rich` writes its answered checks straight through the Domain types, each with the reference `SAMPLE` and a number, sources whose names say they are samples, and the consent text `Sample data: an invented consent.` Among the active Customers without a Custodial account, after the nine states of rich-demo-seed R32 and as far as the scale has such Customers: one in preparation with an answered check whose two results match and no verification yet; one with a check whose date of birth did not match, and a second check that is still `Pending`; and one ready record whose Customer party is verified by an electronic verification that rests on a check, with a link `Biometric` that is complete. Among the Customers with a Custodial account, one is verified by an electronic verification that rests on a check, with a link `FirstPayment` that is open: the history of a seeded account is rows with the source `Seed` (rich-demo-seed R20), which have no bank receipt detail, so the seed completes no link by a receipt. `simulator --seed-rich` adds identity records for three rich-seed Customers in two sample sources, one of them with another date of birth, so that a check asked for by hand on a seeded host gets an answer to read. Every person, number and source is invented (roadmap P12).
- **A database the rich seed has already run on.** The top-up run (rich-demo-seed R4) writes the checks and the verifications above once: it writes nothing when any rich-seed Customer has an identity check.
- **Functional fixtures.** One helper, `DueDiligenceFixture.AnswerIdentityCheckAsync`, gives a party an answered check with the results a test names, straight in the database through the Domain types. No helper of an earlier spec changes: no approval waits for a check or for a link.
- **The showcase.** The upload of copies is off there (due-diligence-evidence R18), and a check needs no copy, so a check can be asked for on the showcase. It goes to the simulator, which holds invented people only. A person who is signed in there can type a real document number into a record, as before (due-diligence-evidence §9.1); a check would then send it to the simulator, which keeps its last four characters until a reset (R40). Only the owner signs in there.
- No new AppHost resource and no new secret: the party key is the simulator's.

---

## 10. Tests

Suggested layout; the tests are the executable form of §4. The feature partitions are `DueDiligence` and `Tenants`.

| Project | Where | Assert |
| --- | --- | --- |
| Domain.UnitTests | `DueDiligence/DueDiligenceIdentityCheckTests` | R9 to R15, R18 to R21: a check keeps the name, the date of birth, the document, the consent, the connection and the country; one without a family name or a date of birth refused; a consent without its day or its text, and a day at each bound; an attempt, a failure and an answer; an answer twice; a cancel from each status; an answer after a cancel dropped; `IsOf` when one name field differs, when the date differs, and when a middle name is missing on both sides |
| Domain.UnitTests | `DueDiligence/IdentityVerificationTests` (extended), `VerificationLinkTests` | R23, R24, R27 to R29: an electronic verification with a check and no source, with a source and no check, with neither; a check on each of the four methods; a check on a verification of the address alone refused; a link on each method; each mechanism with and without a note and a day; `FirstPayment` with a day at the write refused; complete once and twice; complete on a withdrawn verification; a receipt on each mechanism; `FirstPayment` completed with neither a receipt nor a note |
| Domain.UnitTests | `Entities/TenantIdentityCheckSettingTests` | R6: the starting value; set and clear |
| Application.UnitTests | `DueDiligence/AskIdentityCheckValidatorTests`, `CompleteVerificationLinkValidatorTests`, `RecordIdentityVerificationValidatorTests` (extended), `StorableIdentityAnswerTests`, `LinkOpenTests` | Each 400 of §8.2 at its field with its message; no message holds a text that was sent. R20: each thing outside the shape gives `InvalidAnswer`; 10 and 11 results; a source named twice; `document` other than `NotChecked` for a check with no document; a text that is cut; no result. R30: `linkOpen` with no verification, with an open link that covers, with one that covers nothing, with a withdrawn one, and after a completion |
| Application.FunctionalTests | `DueDiligence/IdentityCheckRequestTests` | R1, R10 to R14, R16: a check with and without a document; each refusal of R13 and of R11; a stale row version → 409; a check while the record is submitted; a cancel, and a second one → 400; a submit and a save of the record write no check; a TenantAdmin and the assigned Adviser → success; another Adviser → 404; a SystemAdmin and a Customer → 403; no Bearer → 401 not 302; the two-tenant fixture → 404 and nothing written |
| Application.FunctionalTests | `DueDiligence/IdentityCheckSendTests` (the port replaced by a fake) | R18 to R22: what the fake was sent, field for field, with and without a document, and nothing else; an answer with two results in their order, and with none; each failure leaves the check `Pending` with its kind and sends the same check id and content next time; an answer that cannot be stored stores nothing; a disabled Tenant's first send is not made; a cancelled check is not sent, and an answer for one is dropped; one failure does not stop the next check; the state of the connection after a success and a failure |
| Application.FunctionalTests | `DueDiligence/IdentityCheckEvidenceTests` | R15, R23 to R26, R32: a verification that rests on a check, and `inEvidence`; one on a pending check, on a cancelled one and on a check of another party → 400; after a change of the family name the check reads `matchesParticulars` `false` and cannot be named; a check with `NotMatched` results can be named, and `unverified` changes only with the verification; an answered check alone changes nothing in `unverified`; removing a document that a pending check names → 409, and after a cancel → 204 with the check reading `removed`; the decided submission keeps the checks of its verifications |
| Application.FunctionalTests | `DueDiligence/VerificationLinkTests` | R27 to R31, R33: a link stated open and complete; `linkOpen` on the staff read and on the evidence read; a record with an open link is submitted and approved, and a Custodial account opens; a completion with a receipt copies the value date, the payer name and the masked account, and a later reversal of the deposit leaves the copy; a Transaction of another Customer, one with no bank receipt detail, a Reversal and a reversed one → 400; a completion while the record is submitted; the record's row version is unchanged; another Adviser → 404; the two-tenant fixture → 404 |
| Application.FunctionalTests | `DueDiligence/GetMyDueDiligenceTests` (extended), `DueDiligencePrivacyTests` (extended) | R34, R45, R46: the Customer's item and the Customer item hold nothing of this spec for a record with a check, a result and a link; after each write that succeeds, one of each that fails and a run of the send, no captured log line holds a checked name, a date of birth, a document number, a source, a detail, a consent text, a note or a payer name; no outbox row was written |
| Application.FunctionalTests | `Tenants/TenantIdentityCheckSettingTests` | R6, R7, R35: create without the field; create and update with it; update without it; clear it; each wrong shape; an unknown connection; the item with the country; `GET /identity-check-connections` for a SystemAdmin, 403 for the others |
| Application.FunctionalTests | `RichSeed/` (extended), `ShowcaseSeed/` (the full run only) | §9.1: the checks and the verifications of the rich seed in their states; the top-up run writes them once |
| Infrastructure.IntegrationTests | All of it (the change touches `database/schema/`); `AppliedSchema/DueDiligenceIdentityCheckSchemaTests`, `IdentityChecks/SimulatorIdentityChecksTests`, `IdentityChecks/IdentityCheckConnectionsConfigurationTests`, `AppliedSchema/IdentityCheckSyncJobTests` | The new tables, keys and CHECKs; the tenant composite keys; an answered row with no reference refused; a link on a verification that is not electronic refused; a receipt on another mechanism refused; an electronic verification with no source accepted; the value the script gave the Tenants it met. The adapter against canned responses of the wire shape of R38: the request it sends, each failure kind by status and by timeout, a body it cannot read. Each bad configuration stops the host. One job per connection on the queue `identity-checks`, the lock of a run, and the removal of a job whose connection is gone |
| Simulator.Tests | `IdentityChecks/` | R36 to R44: add, list and remove a record; each branch of R39, with case and spaces, with and without a first name, with a document of another type, of another number and of another country; the order and the limit of 10; the same check twice after the records changed; the same id with another body → 409; the stored check holds no number; the mode; 401 without the key before the mode; a reset; the standing records; the log actions |

No portal test: no page changes. The new functional fixtures are `[Parallelizable]`.

---

## 11. Locked in this spec

No new ADR. [ADR 0021](../adr/0021-outside-parties-behind-ports.md) applies as written, as it did for the screening provider: rule 1 (the port `IIdentityChecks`), 2 and 3 (the simulator is an adapter, chosen by the Tenant's connection), 4 (no call to the provider in a request), 7 (the answer is stored before it is used), 12 and 13 (the check is sent by the `worker`, idempotent on the check's PublicId), 15 and 16 (a missing provider is a normal state, and the failure is stored), 17 and 18 (the connection's own key, on the internal network), 19 (fakes in the tests). Rules 5, 6, 8 to 11 and 14 speak of a feed and of Transactions; a check has neither (R21). Its Amendments gain one dated line that names the port, as for the screening's. [ADR 0013](../adr/0013-roles-authorization-single-user-table.md) is not touched: no permission is new.

| Item | Lock |
| --- | --- |
| Party role | Identity check provider; port `IIdentityChecks`, one check per call; adapter `SimulatorIdentityChecks` |
| Connection | `IdentityCheckConnections:{name}` with an adapter and a country; the secret on `worker` only; a Tenant names one or none |
| What the port stands for | A comparison of data with electronic sources: information assurance, and no link |
| What is sent | A check id, the three name fields, the date of birth and, of at most one document, the type, the country, the number and the expiry date |
| A check | Of a party of the kind `Person`; `Pending`, `Answered` or `Cancelled`; it keeps what it checked, the consent, the connection and its country, and no document number |
| When | When a person asks, with a stated consent. Never by the platform |
| The answer | 0 to 10 results, one per source: `Matched`, `NotMatched` or `NotChecked` for the name, the date of birth and the document. No verdict, no score |
| Evidence | A verification of any method may rest on answered checks of the same particulars. The platform reads no result and records no verification |
| An electronic verification | Names a check or a typed source |
| The link | On an electronic verification: `Biometric`, `FirstPayment`, `InPersonVisit`, `Other`; open or complete; a completion is kept and not undone |
| The first payment | Completed by a person who names a receipt; the platform copies the value date, the payer name and the masked account, and compares nothing |
| An open link | Changes no cover and holds nothing; `linkOpen` on the staff read and the evidence read |
| Readers and writers | The Customer permissions of today. The Customer: nothing new |
| Tenant setting | `identityChecks.connection`; written by a SystemAdmin |
| Job | `identity-check-sync:{connection}`, queue `identity-checks` |
| Scripts | `0089_due_diligence_identity_checks.sql`; simulator `0016_identity_checks.sql` |
| Permissions, problem codes, events, pages | None |

### What was read for this spec

Read on 2026-12-15 from local copies (roadmap §11, S2, S17 and S18): the Identity Verification Code of Practice 2026 in full, with the Department's fact sheet on it; of the Anti-Money Laundering and Countering Financing of Terrorism Act 2009 as at 1 July 2026, sections 13, 16, 34, 35 and 50; of the Privacy Act 2020 as at 8 October 2026, section 11 and information privacy principles 2, 3, 10, 11 and 12. The platform records; the firm decides what its own programme needs (roadmap P1).

| What this spec does | What was read |
| --- | --- |
| A check against electronic sources as a basis of a verification (R4, R23) | Section 13(a): verification is done on "the basis of documents, data, or information issued by a reliable and independent source". The code, 1.3.2: "An electronic source is the underlying database or record where authenticated core identity information is held, and against which the customer's full name and date of birth is verified. The electronic source must be reliable and independent." |
| The port carries information assurance, and the link is apart (R8, R27) | The code, IV: binding assurance "is the robustness of the process to bind the person being dealt with to that identity, sometimes referred to as the 'linking mechanism'". 1.3.3: a name and a date of birth may be verified from "(a) a single electronic source that provides both information assurance and binding assurance; or (b) an electronic source that provides information assurance in combination with a separate linking mechanism that provides binding assurance". 1.3.5: options (b) to (e) "must be combined with a separate linking mechanism" |
| A document in a check, and several sources in one answer (R11, R20) | The code, 1.3.4: the options are a verified RealMe identity, "the DIA Confirmation Service", "a reliable non-New Zealand electronic source maintained by an overseas government body", "an embedded e-passport microchip", and "the NZ Transport Agency Waka Kotahi Driver Check", with which "the customer's name must be verified from a second reliable and independent electronic source", for example a credit bureau or the Companies Office. The fact sheet: the first three after RealMe "may all be used as a single reliable and independent source" |
| No RealMe, no accredited digital identity service, no chip and no comparison of a face (§2, out) | The code, 1.2.2: a credential "issued by a digital identity service accredited by the DISTF"; 1.3.4(a) and (d); 1.3.6(a): "robust facial recognition software (including a liveness test) to bind the person being dealt with to the image on the identity document". Each needs the person's own sign-in, credential, passport or camera. Footnote 15: a video call in which the customer holds up a document does not satisfy 1.3.6(a) |
| The mechanisms of a link (R27) | The code, 1.3.6: "Examples of separate linking mechanisms that provide binding assurance include: (a) use of EIV technology … (b) first payment … (c) in person visit". They are examples, so `Other` is open |
| A first payment that completes the link after the approval (R29, R30) | The code, 1.3.6(b): "requiring the first credit into the customer's account or facility to be received from an account/facility held in the customer's name at a New Zealand registered bank". The mechanism is a condition on the first credit, so the account exists before it is met |
| An in-person visit after the approval is delayed verification (R31) | The code, 1.3.6(c) and footnote 16: "This may utilise the delayed verification provisions of the Act, including transaction limits, account monitoring (or other appropriate risk management procedures) until such time as the in-person verification has occurred." Section 16(3): verification may be completed after the relationship is established if "it is essential not to interrupt normal business practice", the risks are "effectively managed through procedures of transaction limitations and account monitoring", and it is completed "as soon as is practicable" |
| A check that corroborates a document seen face to face (R23) | The code, 1.1.1(c)(i) and (ii): a New Zealand driver licence with "confirmation that the information presented on the driver licence is consistent with records held in the NZ Driver Licence Register", or with the records of "a reliable and independent source"; its footnote 8: "use of an API or intermediary" |
| The platform checks no pathway and reads no result (R8, R25) | The code, V: following it is "not mandatory"; a firm that does not must verify "by some other equally effective means". Its 3.4 to 3.7: exception handling. due-diligence-evidence R6, which this spec does not change |
| The answer is consistent or not, and holds no data of a source (R20) | The code, 1.1.1(c)(i) and (ii): "consistent with records held". A search result of 2026-12-15, not a read of the Act, says that the service under the Identity Information Confirmation Act 2012 answers "consistent" or "not consistent" and supplies no recorded information |
| A consent stated with each check (R12) | Privacy Act, principle 3(1): a person from whom information is collected is made aware of "the purpose for which the information is being collected" and "the intended recipients of the information". Principle 11(1): a disclosure is one of the purposes the information was obtained for, or directly related to one, or "authorised by the individual concerned". The search result above says that a check under the Identity Information Confirmation Act 2012 needs the consent of the person, for one check or for a series; that Act was not read. The platform keeps the statement and decides none of this |
| What is sent, and the country of the connection (R5, R10, R18, R35) | Privacy Act, principle 12(1): personal information is disclosed to a foreign person or entity only on one of six grounds, among them that the receiver is subject to comparable safeguards or bound by an agreement to them. Section 11: information that a provider holds "for or on behalf of" the firm, for "processing", is treated as held by the firm, and sending it is then not a disclosure, unless the provider uses it for its own purposes. Which of the two holds is in the firm's contract; the platform shows where the provider is, and each check keeps it |
| A provider is not an agent that conducts due diligence (R4) | Sections 34 and 35 let a firm authorise an agent "to conduct the customer due diligence procedures". A provider that answers a question conducts none: the firm takes the steps of section 16 and decides |
| A check, its results and a link are kept (R47) | Section 50(1): the records "reasonably necessary to enable the nature of the evidence used" to be "readily identified at any time". Section 50(3)(a): at least 5 years after the end of the business relationship |
| Parties behind an entity are checked as any person (R13) | The code, Part 2: a beneficial owner or a person acting on behalf is verified through a pathway of Part 1, or by reduced steps the firm's programme sets. The platform checks neither (due-diligence-entities R31) |
| The same identity under another Customer (not changed) | The code, 3.1: "a process in place to check that no other person has presented the same identity information." The platform shows the same document number within a Tenant (due-diligence-evidence R30); a check adds nothing to it |

Not read for this spec: the Identity Information Confirmation Act 2012; the terms of the DIA Confirmation Service and of the NZ Transport Agency's Driver Check; the Credit Reporting Privacy Code; the Digital Identity Services Trust Framework Act 2023 and its rules; the regulations; the supervisor's guidance beyond the fact sheet; principles 1, 5, 9 and 13 of the Privacy Act again. Not checked: whether a rule made under section 156B prescribes another basis for verification (section 13(b)) or a condition on agents (section 34); whether the code has been amended since its notice of 28 May 2026; where the bill of the roadmap's S21 stands. The legislation site refuses a fetch, so these need a person.

### Points confirmed

Each point states the recommendation, written into the rules above, and the alternative. All twenty-five were confirmed as recommended on 2026-12-16.

1. **A check is one call, and its response is the answer** (R18 to R21; the roadmap's "the `worker` sends the particulars, and the stored answer becomes a piece of evidence"). Recommended, as for a screening. It needs no feed and no change of ADR 0021. Alternative: the provider takes a check and answers later, and the platform asks for the answer with the reference; it is what a provider needs when a person has to do something on its site, and it is a second operation of the port when a real adapter needs it.
2. **The port stands for a comparison of data, and for nothing that needs the person's own device** (R8, §2; the item's "Also decide": which electronic pathway). Recommended: the information assurance of subpart 1.3 of the code, for the sources that are asked with a name, a date of birth and a document. RealMe, an accredited digital identity service, the chip of a passport and a comparison of a face each need the Customer to sign in, present a credential or use a camera, and a Customer does nothing on the platform but read (custodial-roadmap D6). A firm whose provider does one of them outside the platform names it as the link. Alternative: the platform gives the Customer a link to the provider's site and waits for the answer, which is KY12 and point 1 together.
3. **What is sent is the name, the date of birth and one document, and no address and no copy** (R11, R18; roadmap P5). Recommended. The document is what the sources the code names are asked with. Alternatives: the address too, so that a check can support a verification of the address at the enhanced level; several documents in one check; a copy of the document, which the `worker` cannot read by a rule of KY2.
4. **A check is made only when a person asks** (R16; the item's "What": "a person asks for a check of a party"). Recommended: each check sends a document number out and may cost money, so each has a person and a consent. Alternative: the platform asks when a record with something unverified is submitted, as it asks for a screening.
5. **The people who record evidence ask for a check and read its answer, with no new permission** (R1, R2; roadmap Q9). Recommended: an answer is evidence of identity, which the Adviser of the Customer and a TenantAdmin read and write today, and it holds nothing of what the firm thinks of the Customer. Alternative: a TenantAdmin only, under a permission of its own, for a firm that wants one person to watch what its checks cost.
6. **The consent is stated by the person who asks, with each check, and is required** (R12; the item's "Also decide": the Customer's consent and where it is recorded). Recommended: the day and how, kept on the check, as a statement of the same kind as a verification. A check without it is refused, because the platform cannot tell which source asks for a consent and a stated one costs a line. Alternatives: optional; once on the party, for every later check; the Customer's own tick in the Customer Portal, which is KY12.
7. **The answer is three outcomes per source, with no verdict and no score** (R20). Recommended: a source says whether what it was sent is consistent with what it holds. An overall "pass" of a provider is the provider's reading of its own sources, and a page would print it as the platform's (roadmap P9). Alternative: the provider's verdict is stored and shown as the provider's.
8. **A check is evidence, and a person records the verification** (R23, R25; the item's "A person still decides whether it is enough"; roadmap P1). Recommended. Alternative: the `worker` records a verification when every source matched, which makes the platform say that an identity is verified.
9. **The platform reads no result when a verification rests on a check** (R25). Recommended: the rules of the evidence are of shape only (due-diligence-evidence R6), and what counts as enough, a second source or a partial match of a name, is in the firm's programme. The second person reads the results before they approve. Alternative: a verification of a particular is refused when no result of its checks says `Matched` for it.
10. **A verification of any method may rest on a check, and an electronic one names a check or a typed source** (R23, R24). Recommended: the code lets a check corroborate a driver licence seen face to face, and a firm with no provider on the platform goes on as today. Alternative: only an electronic verification names checks; or an electronic verification must name one once the Tenant has a connection.
11. **The link is a part of an electronic verification: four mechanisms, open or complete** (R27, R28; the item's "Also decide": what links the answer to the person; due-diligence-evidence, "A linking mechanism has no field"). Recommended: the three examples of the code and `Other`, with a completion that is kept and not undone. Alternatives: a note, as today; or a mechanism with no completion, where a link that comes later is a second verification.
12. **An open link changes no cover and holds nothing** (R30; roadmap Q4). Recommended: the approver sees `linkOpen` and decides. Alternative: a record with an open link is not ready, which rules out the first payment as a link, since no account opens before the approval; or a setting of the Tenant.
13. **The first deposit can be the link, as a statement that a person completes after the approval, with the receipt copied and nothing compared or held** (R29 to R31; the item's "Also decide": whether the first deposit can be that link; roadmap §2, "the platform already stores the fact behind one linking mechanism"). Recommended. The gate of KY3 stays: the code's mechanism is a condition on the first credit, so the account comes first. A masked account and a name are enough for a person to look at, and not enough for the platform to say anything: the mask drops the bank, and the name is the one the paying bank sent. Alternatives: the first receipt of a Customer with an open link by first payment waits in suspense until a person completes the link or marks the receipt for return, which makes "requiring" a rule of the platform and changes deposit matching; or the platform compares the payer name with the legal name and completes the link itself.
14. **Nothing chases an open link** (R30, §2). Recommended in this slice: the two reads say `linkOpen`, and the next item to read it is account monitoring. Alternative: a review reason of a new kind when a link of an approved record has been open for a number of days that the Tenant sets.
15. **A connection says the country of its provider, and each check keeps it** (R5, R10, R35; the item's "Also decide": what leaves New Zealand). Recommended, as for a screening connection, with one thing more: the check keeps the country, because a document number left with it. Alternative: the country on the tenant item alone.
16. **The setting is written by a SystemAdmin with the Tenant, and every Tenant that exists gets `simulator`** (R6, §9.1; custodial-roadmap D19). Recommended: no route, no page and no permission, as for the screening settings. Nothing waits for a check, so a Tenant with no connection loses nothing but the route. Alternative: a TenantAdmin writes it; or the Tenants that exist start with none.
17. **The platform counts no check as money** (R16; the item's "Also decide": who pays). Recommended: the firm pays its provider under its own contract. The platform keeps the number down by three rules and shows each check with who asked. Alternatives: a count of the checks of a Tenant per month on a read, to hold against an invoice; a limit per month that a SystemAdmin sets.
18. **A check that waits can be cancelled** (R14). Recommended, unlike a screening (due-diligence-screening point 25): a person asked for it and may have named the wrong document, and a pending check holds the removal of its document. Alternative: no cancel, and a document that a pending check names is removed when the provider is back.
19. **A check keeps the id of its document and not the number** (R11, R26, R47). Recommended: the number stays in one place, and a removal still clears it. The cost: a document cannot be removed while a check of it waits. Alternative: the check keeps the number it sent, masked or in full.
20. **A Customer reads nothing new** (R34; roadmap P8, Q13). Recommended: a Customer reads no verification today, and a result is what a source said about them. Alternative: that a check was made on a day, since they agreed to it.
21. **The simulator's provider: records in sources, an exact comparison, a mode, and no stored number** (R36 to R44). Recommended: enough to show a match, a date that does not match, a document that a register does not know, a person no source knows, and a provider that is down. Alternative: a provider that also answers after a delay, for point 1's alternative.
22. **The seeds and the fixtures** (§9.1; roadmap P12). Recommended: the rich seed shows a check in each state and a link that is open and one that is complete, written through the Domain types; no helper of an earlier spec changes. Alternative: no seeded check, and the data is made by hand with the simulator.
23. **No page in this slice, and a portal spec next** (§9). Recommended, as every server slice before. Its cost is in §9: until the pages land a check is asked for over the API only, and the decision card does not show an open link.
24. **The names** (§5, §8). Recommended: `identity check`, `identityChecks`, `identityCheckProvider`, `consent`, `results`, `Matched`, `NotMatched`, `NotChecked`, `link`, `linkOpen`, `FirstPayment`, `receipt`; the routes `…/parties/{partyId}/identity-checks`, `…/identity-checks/{checkId}/cancel`, `…/verifications/{verificationId}/link/complete` and `/identity-check-connections`; the file `due-diligence-identity-checks.md` beside its seven siblings. The simulator says `identity-checks` and never `identity`, the name of the sign-in host.
25. **Only a person is checked** (R9, R13, §2). Recommended: the item is about the name and the date of birth of a person. Alternative: a check of a company's legal name and registration number against a register, which is a second kind of question on the same port.

Four glossary terms are new, in [glossary.md](../glossary.md): **Identity check**, **Identity check provider**, **Identity check connection** and **Link (of an electronic verification)**.

### Found while writing

- **The roadmap named three documents for this item, and the spec changes more.** Its §10 listed simulator, deployment and glossary. The evidence spec, tenants, architecture, ADR 0021 and the reference docs change too (§13), and the row of §10 names them since the acceptance.
- **The link has a field now.** due-diligence-evidence found that "a linking mechanism has no field" and left it to this item. An electronic verification from before this slice has `link` `null`, and its note says what it says.
- **The first payment is why an open link cannot hold an approval.** KY3 decided that no account opens while a name or a date of birth is unverified (due-diligence-decision R7). A verification with an open link is a person's statement that the name was verified from a source and that the link will follow. The platform takes that statement as it takes every verification, and shows that the link is open.
- **The platform has no transaction limit.** Section 16(3) lets verification follow under "procedures of transaction limitations and account monitoring". A restriction stops everything that comes in (due-diligence-decision R33), which also stops the first payment. A firm that approves with an open link by an in-person visit has nothing on the platform between "everything" and "nothing" until account monitoring (KY10).
- **The `worker` reads a document number for the first time.** It reads the column, sends it and keeps it nowhere. It still does not read the store of copies (due-diligence-evidence R37).
- **A check is not a recorded read of a number.** The reads of a document list the people who opened a full number or a copy (due-diligence-evidence R33). A check that sends the number is on the evidence read with who asked; it is not in that list.
- **A New Zealand driver licence has a version number, and the document has no field for it.** KY2 stores no card version (due-diligence-evidence point 6). The Driver Check of the code's 1.3.4(e) is, as far as is known and not read, asked with it. A real adapter for that source needs the field, in the document or in the request.
- **The rich seed can show no link completed by a receipt.** Its account history is rows with the source `Seed`, which have no bank receipt detail. On a seeded host such a link is completed by hand, after a receipt from the simulator's bank.
- **A second check of the same details costs twice at a real provider.** Nothing refuses it once the first is answered. The simulator answers a new check id anew.
- **A check supports a name and a date of birth, and no address.** A record at the enhanced level verifies its address from a supporting document, as before.
- **The word "check" has two uses.** A screening is sent as a check with a check id (due-diligence-screening R18). Here the aggregate itself is an identity check. The glossary keeps them apart.
- **`document_in_evidence` says more than its name.** It is also the answer while a check of the document waits. A code of its own would be a second code for the same thing a page does: say why the document cannot be removed.
- **A person who is not under due diligence can be checked.** The record asks no verification of a settlor who is no beneficial owner. A firm that wants one may ask, when it holds the date of birth.
- **A consent can be taken back, and the platform has no place for that.** A person who withdraws a consent before a check is sent is served by a cancel. After the answer nothing changes on the platform.
- **The showcase can send a typed number to the simulator.** §9.1 says what the simulator keeps of it.

### Found while building

- **The order of the refusals of asking for a check:** the validator (`errors.Consent`, `errors.RowVersion`, a field no rule names), the Customer and the party in scope (404), the row version (409), then R13 in the order it names: an entity, a party not in the current submission, no family name or date of birth (`errors.Party`); then no provider (`errors.IdentityCheck`); then the document (`errors.Document`, also for an id that is not a document of the party); then a check of the same details that waits, then the twentieth (`errors.IdentityCheck`).
- **Messages the rules do not spell out:** on a link, `Link must give a mechanism of Biometric, FirstPayment, InPersonVisit or Other, a note of at most 1,000 characters, and completedOn as null or a date from 1900-01-01 to the day after the current UTC day.`, `A link by Other needs a note.` and `A link by FirstPayment is completed once the payment has arrived, so completedOn must be null.`; on a completion, `CompletedOn is required and must be a date from 1900-01-01 to the day after the current UTC day.` (`errors.Link`), `Note must be 1 to 1,000 characters.` and `Note is required when a link by FirstPayment is completed without a receipt.` (`errors.Note`), and `Receipt is taken by a link by FirstPayment only.` (`errors.Receipt`); a source of an electronic verification that is too long, `Source must be at most 200 characters.`. A completion that is refused on more than one ground names the first: no open link, the day, the note, the receipt.
- **A check is evidence of its party** (R9) also where the records spec asks whether a party has evidence: a save or a discard that takes a party with a check out keeps it as a former party, and the kind of holder of a record whose Customer party has a check is fixed as it is for one with a document. Without that, the save tried to delete a party a check names and failed on the key.
- **The submissions read** returns the ids of the verifications a submission rests on, not their items, so the `identityChecks` and the `link` of §8 are read on the evidence read; the submissions read did not change.
- **What a check keeps** is the type `ScreenedParticulars` that a screening keeps, the name and the date of birth with the rule of R15. The aggregate refuses an answer outside R20 as well as the service, which reads the answer first and stores none of it when it fails.
- **An answer for a check cancelled meanwhile** is dropped by the check's `RowVersion`, as R21 says; the send counts as answered for the run and for the state of the connection, since the provider answered. The send step logs a failed send as a warning with the check's PublicId, the connection and the failure kind, and a dropped answer as information with the PublicId (R46). The adapter keeps the standard resilience handler of `ServiceDefaults`, as the other adapters do.
- **The simulator** compares the type of a document without regard to case and its issuing country as two upper-case letters, and hashes the body as it read it after trimming, with SHA-256. Its standing records are AppHost environment variables, as the standing data of the other parties are.
- **The seeds:** the Customer of the open link by first payment is the first Customer of the Custodial accounts that is neither the change that waits nor the review answer that waits, so that a top-up run can record its verification. The three states of a check come after the nine states of the Customers without a Custodial account, which scale 1 has ten of: the full scale reaches the first, an answered check, and the whole-run test at the scale 0.125 reaches none; the plan test proves the order. The simulator side's records share names and dates of birth with the platform's plan, as the screening's entry of Siobhán O'Connor shares a name (rich-demo-seed R29, R33): the dates are those `RichSeedDueDiligence.DateOfBirthOf` gives at the default seed, and a unit test of the plan holds them.
- **The commits differ from §12 in one place:** the mapping of each table landed with the behaviour that first reads it, not with the script.
- **Earlier tests that changed with the rules they test:** the schema test of script `0083` no longer says that an electronic verification needs a source; the rich seed's plan test says that scale 1 reaches the nine states and then the checks as far as its Customers go; the helper that removes the rich seed's records removes their checks first; the simulator's host test lists script `0016`.
- **The privacy tests of R45 and R46 passed from the start:** the new commands print the ids only, and the send step logs ids and failure kinds. They were seen to fail once with a command that printed its consent.
- **The functional host keeps the real clock**, so a completion's day in a test is the current day, not the 21 December of §1.1.

Still open, not this slice:

- The setting of a Tenant and the list of connections in the Back Office: [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) (accepted and landed 2026-12-18)
- A real provider, and with it: an answer that comes later, a verdict of the provider, a version number of a driver licence, and the cost of a check
- A check that the Customer takes part in: a sign-in at RealMe, a credential, a comparison of a face (KY12)
- A check of an address, and a check of an entity against a register
- A hold of the first receipt until its payer was looked at (point 13)
- An alert when the payer of a deposit is not the Customer, and a limit on an account while a link is open (KY10). KY10 has its spec: the alert is the rule `PayerName`, and a limit while a link is open is not taken up ([account-monitoring.md](account-monitoring.md) R10, §2; accepted 2026-12-16, landed 2026-12-16)
- A review reason for a link that stays open (point 14)
- A count of the checks of a Tenant (point 17)
- The checks and the links of a file, in the file and the register (KY11). The file prints them; the register does not. Its spec: [due-diligence-file-and-register.md](due-diligence-file-and-register.md) (accepted 2026-12-16, landed 2026-12-17).
- A permission of its own, held by a compliance role (KY15). The role is specified: [compliance-role.md](compliance-role.md) (accepted 2026-12-17, landed 2026-12-17); asking still has no permission of its own
- The end of retention (KY16). The keep-until day is shown since [due-diligence-file-and-register.md](due-diligence-file-and-register.md) (accepted 2026-12-16, landed 2026-12-17)
- The setting of a Tenant written by a TenantAdmin (point 16)

---

## 12. Suggested commits

The repository should build after each commit. Agents split each line into red then green.

1. The script `0089_due_diligence_identity_checks.sql` and the mapping of its tables and columns.
2. Identity check connections in configuration, with the start-up checks; `identityChecks` on the Tenant: the tenant writes and reads, and `GET /identity-check-connections`.
3. An identity check: ask for one with its document and its consent, the refusals, cancel; the checks on the evidence read, with `matchesParticulars`.
4. The port `IIdentityChecks`, the adapter `SimulatorIdentityChecks` and the job `identity-check-sync:{connection}`: the send, the answer that can be stored, the failures, the state of a connection.
5. A verification that rests on identity checks; an electronic verification with a check or a source; `inEvidence`; a document that a pending check names is not removed.
6. The link: stated at the write, open or complete; the completion; `linkOpen` on the evidence read and on the staff read.
7. The first payment: a completion with a receipt, and what it copies.
8. The Customer's reads, unchanged; nothing of a check, a result, a consent or a link in a log, an event or another item.
9. The simulator's identity check provider: the script `0016_identity_checks.sql`, the records, the check, the mode, the reset.
10. The AppHost entries, `TestSeed`, the demo tenant and the rich seed, with the top-up run. Then the landing: the docs of §13.

---

## 13. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-12-16), and the rows marked "with the code" when it landed (2026-12-16). Each changed rule says that it is accepted and landed.

| Doc | Change |
| --- | --- |
| [kyc-roadmap.md](../roadmaps/kyc-roadmap.md) | §9 row 9 and KY9: its spec and what it decided. §8: Q9 gains the rule ids for an identity check. §10: the documents the item touches. §11: what was read again. With the code: §1.1, §1.2 and §3, what the platform holds and does; the last bullet of §2, on the first deposit |
| [due-diligence-evidence.md](due-diligence-evidence.md) | R14: a document that a pending check names is not removed. R24: `identityChecks` on a verification, an electronic one with a check or a source, and `link`. R31: the new fields of the read. R37: one more thing leaves the platform, and the `worker` reads a number. §2 "Out", "Found while writing" and "Still open": the provider and the link have their spec. History row |
| [due-diligence-records.md](due-diligence-records.md) | R20: `linkOpen` on the party entry of the staff read. R27: one more thing leaves the platform, the check of an identity. History row |
| [due-diligence-decision.md](due-diligence-decision.md) | R7, R9: a verification with an open link covers as any other, and the checks a verification rests on are kept with it. No rule changes. History row |
| [due-diligence-entities.md](due-diligence-entities.md) | R31: a check may be asked for any person of a record whose name and date of birth it holds. No rule changes. A new section, History |
| [due-diligence-screening.md](due-diligence-screening.md), [due-diligence-enhanced.md](due-diligence-enhanced.md), [due-diligence-review.md](due-diligence-review.md) | None. Checked at acceptance (2026-12-16): a check is no screening, supports no verification of an address or of a source, and raises no review reason |
| [customers.md](customers.md) | "What belongs to a Customer besides the person": the identity checks under the evidence of identity. History row |
| [tenants.md](tenants.md) | A new rule, R28, for `identityChecks`, and the item of §8.1. History row |
| [deposit-matching.md](deposit-matching.md) | R11: a note that a link by first payment may copy the payer name and the masked payer account of a deposit. No rule changes. History row |
| [simulator.md](simulator.md) | §4.6: a sixth party, the identity check provider, with its routes, ids, reset and log actions. §9.2: the standing records. §12: a history row |
| [adr/0021-outside-parties-behind-ports.md](../adr/0021-outside-parties-behind-ports.md) | Amendments: a dated line that names `IIdentityChecks` and its adapter, the job per connection, and that the answer of a check is its response. No rule changes |
| [architecture.md](../architecture.md) | §6: the ports `IIdentityChecks` and `IIdentityCheckConnections`. §10: the queue `identity-checks` and its job. Change log |
| [deployment.md](../deployment.md) | §5: the keys of the connection for `webapi` and `worker`. With the code |
| [api-design.md](../api-design.md) | §4.2: the meaning of `document_in_evidence`. §6: the Customers and Tenants rows, and the new resource. §7.3, §7.4: the routes, the items, the cases. Change log |
| [domain-model.md](../domain-model.md) | A new section §8.38: the identity check, its results, the link of a verification, the setting of a Tenant. §8.32 points to it. §4.1: the setting. §7: the line on KYC. Change log |
| [database-design.md](../database-design.md) | §9: the script, not written yet. A new section §11.33 for the tables and columns. §15: the simulator's script. Change log |
| [glossary.md](../glossary.md) | The four terms: accepted. "Outside party": an identity check provider is one. "Evidence of identity": the identity checks of a party. "Verification (of identity)": it may rest on identity checks, and an electronic one has a link. "Screening provider": the other provider has its spec. "Bank receipt detail": a link may copy it |
| [known-issues/request-log-prints-record-requests.md](../known-issues/request-log-prints-record-requests.md) | "Why it matters now": the commands of this slice, and the adapter that sends a document number |
| [adviser-portal-due-diligence.md](../adviser-portal/adviser-portal-due-diligence.md) | "Still open": the pages of the identity checks are a portal spec of their own. No rule changes: the verification form works as it is (§9) |
| [customer-portal-due-diligence.md](../customer-portal/customer-portal-due-diligence.md) | None. Checked at acceptance (2026-12-16): the Customer's read does not change (R34), so no word of its page does |
| [bff-adviser-portal.md](bff-adviser-portal.md), [bff-customer-portal.md](bff-customer-portal.md) | The route tables: the new routes under the prefix `/users`, with "no page calls it yet"; for the Customer Portal, that `webapi` answers 403. No allow-list change |
| [rich-demo-seed.md](rich-demo-seed.md), [demo-tenant-seed.md](demo-tenant-seed.md), [rich-seed-outside-development.md](rich-seed-outside-development.md) | With the code. rich-demo-seed: R32 for the checks and the links, R4 for the top-up run, §4.7 for the simulator's records, §9 for the coverage. demo-tenant-seed: the connection. The third: one line |
| [smoke-test.md](../smoke-test.md) | None: the smoke account is External, and no check is asked for it |
| [adr/0013-roles-authorization-single-user-table.md](../adr/0013-roles-authorization-single-user-table.md), [adr/0017-background-worker.md](../adr/0017-background-worker.md) | None: no permission, and the queue is in architecture |
| [function-plan.md](../function-plan.md) | §7, the row "KYC / AML": the spec is accepted and not built. With the code: §3 and §7, what is built |
| [features/README.md](README.md), [README.md](../README.md), [index.md](../index.md) | Status: KY9 accepted. "Current work" of the README names this spec as open |

---

## 14. Where the code and its tests are

| Part | Code | Tests |
| --- | --- | --- |
| Tables and mapping (§6.1) | `database/schema/0089_due_diligence_identity_checks.sql`; `src/Infrastructure/Data/Configurations/DueDiligenceIdentityCheckConfiguration.cs`, `DueDiligenceEvidenceConfiguration.cs`, `TenantConfiguration.cs` | integration `AppliedSchema/DueDiligenceIdentityCheckSchemaTests.cs`, `AppliedSchema/TenantCompositeKeysSchemaTests.cs` |
| Identity check connections and the setting of a Tenant (R5 to R7, R35) | `src/Infrastructure/IdentityChecks/IdentityCheckConnectionsConfiguration.cs`; `src/Application/DueDiligence/IIdentityCheckConnections.cs`, `GetIdentityCheckConnections.cs`; `src/Domain/Entities/Tenant.cs`, `IdentityCheckConnectionState.cs`; `src/Application/Tenants/IdentityChecksRule.cs`, `TenantDto.cs`, `CreateTenant.cs`, `UpdateTenant.cs`; `src/Web/Endpoints/IdentityCheckConnections.cs` | integration `IdentityChecks/IdentityCheckConnectionsConfigurationTests.cs`; unit `tests/Domain.UnitTests/Entities/TenantIdentityCheckSettingTests.cs`; functional `Tenants/TenantIdentityCheckSettingTests.cs` |
| An identity check, asking, cancelling and the evidence read (R9 to R16, R32) | `src/Domain/Entities/DueDiligenceIdentityCheck.cs`; `src/Domain/DueDiligence/IdentityCheckConsent.cs`; `src/Application/DueDiligence/AskIdentityCheck.cs`, `CancelIdentityCheck.cs`, `EvidenceReader.cs`, `EvidenceDto.cs`, `GetCustomerEvidence.cs`, `DueDiligenceActions.cs`; `src/Web/Endpoints/DueDiligenceEvidence.cs` | unit `DueDiligence/DueDiligenceIdentityCheckTests.cs`, `AskIdentityCheckValidatorTests.cs`; functional `DueDiligence/IdentityCheckRequestTests.cs` (with `IdentityCheckHttp.cs`) |
| The port, the adapter and the send (R4, R17 to R22) | `src/Application/DueDiligence/IIdentityChecks.cs`, `StorableIdentityAnswer.cs`, `SendIdentityChecks.cs`; `src/Infrastructure/IdentityChecks/SimulatorIdentityChecks.cs`, `IdentityCheckSyncJob.cs`; `src/Infrastructure/DependencyInjection.cs`; `src/Worker/Program.cs` | unit `StorableIdentityAnswerTests.cs`; integration `IdentityChecks/SimulatorIdentityChecksTests.cs`, `AppliedSchema/IdentityCheckSyncJobTests.cs`; functional `DueDiligence/IdentityCheckSendTests.cs` (with `InMemoryIdentityChecks.cs`, `FakeIdentityCheckConnections.cs`) |
| A verification that rests on checks, and a document a pending check names (R23 to R26) | `src/Domain/Entities/IdentityVerification.cs`; `src/Application/DueDiligence/RecordIdentityVerification.cs`, `RemoveIdentityDocument.cs` | unit `DueDiligence/IdentityVerificationTests.cs`, `RecordIdentityVerificationValidatorTests.cs`; functional `DueDiligence/IdentityCheckEvidenceTests.cs`; the helper `DueDiligenceFixture.AnswerIdentityCheckAsync` |
| The link, its completion and `linkOpen` (R27, R28, R30, R33) | `src/Domain/Enums/LinkMechanism.cs`; `src/Domain/DueDiligence/VerificationLink.cs`; `src/Domain/Entities/IdentityVerification.cs`; `src/Application/DueDiligence/CompleteVerificationLink.cs`, `VerificationLinks.cs`, `DueDiligenceReader.cs`, `DueDiligenceDto.cs` | unit `DueDiligence/VerificationLinkTests.cs`, `CompleteVerificationLinkValidatorTests.cs`, `LinkOpenTests.cs`; functional `DueDiligence/VerificationLinkTests.cs` |
| The first payment (R29, R31) | `src/Application/DueDiligence/CompleteVerificationLink.cs` | functional `DueDiligence/FirstPaymentLinkTests.cs` |
| The Customer's reads and privacy (R34, R45, R46) | the `ToString()` of the command classes | functional `DueDiligence/GetMyDueDiligenceTests.cs`, `DueDiligencePrivacyTests.cs` |
| The simulator's provider (R36 to R44) | `database/simulator/0016_identity_checks.sql`; `src/Simulator/IdentityChecks/`; `src/Simulator/Data/SimulatorDbContext.cs`, `Control/ControlEndpoints.cs`, `Party/PartyEndpoints.cs`, `Worlds/ControlLogEntry.cs`, `Program.cs` | simulator `IdentityChecks/IdentityCheckTests.cs`, `IdentityCheckStandingRecordsTests.cs` (with `IdentityCheckHttp.cs`) |
| Seeds and hosting (§9.1) | `src/Infrastructure/Data/DemoTenantSeed.cs`, `RichSeeding/RichSeedDueDiligence.cs`, `RichSeeding/RichSeedDueDiligence.IdentityChecks.cs`; `src/Infrastructure/Identity/DevelopmentIdentitySeeder.cs`; `src/Simulator/Seeding/SimulatorRichSeed.cs`; `src/AppHost/Program.cs`; `deploy/compose.yml` | integration `AppliedSchema/DemoTenantSeedTests.cs`; functional `RichSeed/RichSeedDueDiligenceChecks.cs` in `RichSeedWholeRunTests.cs`; unit `RichSeeding/RichSeedDueDiligencePlanTests.cs`; simulator `Seeding/SimulatorRichSeedTests.cs` |

---

## 15. History

What changed in this file after it landed. The text of each change is in git (`git log -p -- docs/features/due-diligence-identity-checks.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-12-16 | [account-monitoring.md](account-monitoring.md) | R30: a first deposit from another payer raises an alert that says the link is open. "Still open": the alert has its spec, and a limit while a link is open is not taken up. No rule changed. Accepted, not landed |
| 2026-12-16 | [account-monitoring.md](account-monitoring.md) | R30: landed as written. No rule changed |
| 2026-12-16 | [due-diligence-file-and-register.md](due-diligence-file-and-register.md) | R45: the due diligence file prints the checks and the links. R47 and "Still open": the keep-until day. No rule changed. Accepted, not landed |
| 2026-12-17 | [due-diligence-file-and-register.md](due-diligence-file-and-register.md) | The rows of 2026-12-16 above landed as written. No rule changed |
| 2026-12-17 | [compliance-role.md](compliance-role.md) | R1, R2: `due-diligence.manage` as a third name, and a ComplianceOfficer among the people who ask. §2 "Out" and "Still open": the compliance role has its spec. No rule of a check changed. Accepted, not landed |
| 2026-12-17 | [compliance-role.md](compliance-role.md) | The row above landed as written. No rule changed |
| 2026-12-17 | [due-diligence-reliance.md](due-diligence-reliance.md) | R27: a verification by reliance takes no link. R45: what a reliance file prints of a check and of a link. Accepted, not landed |
| 2026-12-17 | [due-diligence-reliance.md](due-diligence-reliance.md) | The row above landed as written. No rule changed |
| 2026-12-18 | [adviser-portal-due-diligence-identity-checks.md](../adviser-portal/adviser-portal-due-diligence-identity-checks.md) | §9: the staff pages are that file. Accepted, not landed |
| 2026-12-18 | [adviser-portal-due-diligence-identity-checks.md](../adviser-portal/adviser-portal-due-diligence-identity-checks.md) | The staff pages landed. §9: the bullets of the pages until then are a paragraph of what the pages do now. No rule changed |
| 2026-12-18 | [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) | §9 and "Still open": the setting of a Tenant and the list of connections in the Back Office are that file. No rule changed. Accepted, not landed |
| 2026-12-18 | [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) | The row above landed as written. No rule changed |
