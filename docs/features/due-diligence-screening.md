---
title: "Screening for politically exposed persons and sanctions"
status: accepted
language: en
owner: ""
created: 2026-12-14
last_updated: 2026-12-18
related:
  - ../roadmaps/kyc-roadmap.md
  - ../roadmaps/custodial-roadmap.md
  - ../function-plan.md
  - due-diligence-records.md
  - due-diligence-evidence.md
  - due-diligence-decision.md
  - due-diligence-enhanced.md
  - customers.md
  - tenants.md
  - simulator.md
  - deposit-matching.md
  - orders.md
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
  - ../known-issues/four-eyes-rule-separates-accounts.md
  - ../known-issues/request-log-prints-record-requests.md
  - due-diligence-file-and-register.md
  - compliance-role.md
---

# Screening for politically exposed persons and sanctions

Item **KY6** of [kyc-roadmap.md](../roadmaps/kyc-roadmap.md), step 6 of its §9: "screening". It writes the roadmap's **Q10** as rules, writes **Q9** as far as it concerns a hit, and answers the five points of the item's "Also decide".

Since KY3 a second person approves the due diligence record of a Customer, and since KY5 a person can say that the Customer is a politically exposed person, as a circumstance of the enhanced level ([due-diligence-enhanced.md](due-diligence-enhanced.md) R7). How the firm came to know that is not on the platform. Nobody compares a Customer's name with a list, when the record is prepared or afterwards.

This slice adds five things:

- **A screening provider.** A new outside party role behind a port, with a simulator party that plays one. Its operator puts names on two lists.
- **A screening.** One check of one party of a record against lists of politically exposed persons and of sanctions. The `worker` asks the provider when a record is submitted, again on a schedule while the Customer stays, and when a person asks. A firm without a provider records the search a person made.
- **A hit.** A possible match that an answer carried. A person decides it: a match, or not a match with a note. Not a match takes two people.
- **What a hit holds back.** A hit that nobody has decided holds the approval of the record. Whether a missing answer holds it too is a setting of the Tenant, which starts as "approval waits".
- **What a match leads to.** A match as a politically exposed person needs an approval at the enhanced level. A match on a sanctions list sets a restriction on the Customer.

It has no page; the pages are a portal spec that follows (§9).

New: the port `IScreeningChecks` with the adapter `SimulatorScreeningChecks`; screening connections in configuration and `screening` on the Tenant; four routes under `/users/customers/{customerId}/due-diligence` for screenings and four actions on a hit, `GET /screening-hits` and `GET /screening-connections`; `screening` on the staff read of the record; two indicators; the permission `due-diligence.screen`; the problem code `due_diligence_not_screened`; the recurring jobs `screening-sync:{connection}` and `screening-repeat` on the queue `screening`; one platform script and one simulator script; the simulator's screening provider; five glossary terms. No domain event and no outbox event. No change to a BFF allow-list or a report.

**Status is `accepted` (2026-12-14), landed 2026-12-15.** It is a build contract. Where the code and its tests are: §14. The twenty-five points of §11 were confirmed as recommended on 2026-12-14. The docs listed in §13 were changed with the acceptance, and the rows marked "with the code" when it landed. What building it found is in §11, "Found while building".

Nothing in this spec claims that a firm which screens a Customer here has taken the reasonable steps the law asks for, or has met a duty under a sanctions law (roadmap P9). §11 names what was read for it.

---

## 1. Summary

| | Today | After this slice |
| --- | --- | --- |
| Whether a party was compared with a list | Not held | A **screening** per party: what was screened, by which provider or by which person, when, and what came back (R9 to R16) |
| An outside party for it | None | A **screening provider** behind the port `IScreeningChecks`, reached through a screening connection the Tenant names; the simulator plays one (R4 to R7, R48 to R55) |
| When a party is screened | Never | When its record is submitted, every so many days while its record is approved, and when a person asks (R11 to R13) |
| A firm with no provider | — | A person records their **own search**, with what was searched and what was found (R15) |
| A possible match | Not held | A **hit** of the party: `PoliticallyExposedPerson` or `Sanctions`, with what the list says (R24) |
| Who decides a hit | — | One person says "match". "Not a match" is proposed by one person and confirmed by another (R26 to R29) |
| An approval while a hit is not decided | Goes through | Refused: 400 `due_diligence_not_screened` (R33) |
| An approval while no answer is there | Goes through | Refused while the Tenant's setting says "approval waits", which is its starting value (R34) |
| A politically exposed person | A circumstance a person may state | A match needs an approval at the level `Enhanced` with the circumstance `PoliticallyExposedPerson` (R35) |
| A match on a sanctions list | — | Sets a restriction on the Customer at once (R36). Nothing else: the platform freezes nothing and reports nothing |
| Who reads a hit | — | A TenantAdmin, with `due-diligence.screen`. An Adviser reads whether an answer is there. A Customer reads nothing (R1, R41, R45) |
| A Custodial account | Opens for an approved Customer | Unchanged. The gate reads "approved" (R37) |

The rule that distinguishes this slice: the platform asks and stores, and a person decides. The provider says "possible match"; the platform never says that a Customer is a politically exposed person or is sanctioned, sets no threshold on a score, and holds no list of its own (roadmap P1, P6).

### 1.1 Worked example

The firm of [due-diligence-decision.md](due-diligence-decision.md) §1.1 has two TenantAdmins, Taylor and Riley, and Adviser A. Its Tenant names the screening connection `simulator`, and its setting is "approval waits". Every person, list and entry is invented.

**No hit.** On 16 December A submits the record of Jordan Lee. In the same transaction the platform writes a screening for the Customer party: `Pending`, with the name and the date of birth the record holds. Within a minute the job `screening-sync:simulator` sends it:

```json
{ "checkId": "<the screening's id>", "firstName": "Jordan", "middleNames": "Mere", "familyName": "Lee", "dateOfBirth": "1984-03-17" }
```

The provider answers `{ "reference": "…-SC12", "hits": [], "more": false }`. The screening is `Answered`. A reads `"screening": { "state": "Answered", "approvalWaits": true }` on the record. On 17 December Taylor approves, as in KY3.

**A hit that is not a match.** A submits the record of Sam Rivers, born 1990-08-12. The answer carries one hit:

```json
{ "id": "…-SE3", "kind": "PoliticallyExposedPerson", "name": "Sam Rivers", "dateOfBirth": "1961-05-02",
  "country": null, "listName": "Sample list of prominent public functions", "detail": "Sample entry: a former deputy minister.", "score": 40 }
```

| Who | Call | Answer |
| --- | --- | --- |
| Adviser A | `GET …/due-diligence` | `"screening": { "state": "Answered", "approvalWaits": true }`. No hit, no count |
| Adviser A | `GET …/due-diligence/screening` | 403 |
| Taylor | `GET …/due-diligence/screening` | The screening and the hit, `"status": "Open"`, `"screened": false` |
| Taylor | `POST …/due-diligence/approve` | 400 `due_diligence_not_screened`. Nothing is written |
| Taylor | `POST …/due-diligence/hits/{hitId}/dismiss` with `{ "note": "Born 1961, our customer 1990. The passport we saw agrees with 1990.", "rowVersion": "…" }` | 204. The hit is `NotAMatchProposed` |
| Taylor | `POST …/hits/{hitId}/confirm` | 400 `errors.Status`: the person who proposed does not confirm |
| Riley | `POST …/hits/{hitId}/confirm` | 204. The hit is `NotAMatch`; the party is screened |
| Taylor | `POST …/due-diligence/approve` | 204 |

Thirty days later the repeat asks again. The provider returns the same entry for the same name and date of birth. The hit stays `NotAMatch`, and nobody is asked again.

**A match as a politically exposed person.** Morgan Tan of [due-diligence-enhanced.md](due-diligence-enhanced.md) §1.1 is approved at the enhanced level with the circumstance `AssessedRisk`. On 15 January 2027 a repeat returns a hit of the kind `PoliticallyExposedPerson` with the score 100. Riley reads it, looks into it, and sends `POST …/hits/{hitId}/match` with a note → 204.

- Nothing stops: Morgan's accounts work as before (R37).
- A TenantAdmin reads `"indicators": ["AddressOverseas", "TaxResidencyOverseas", "PoliticallyExposedPersonMatch"]` on the record. A does not read the third.
- The firm decides to go on with the relationship. A starts a new submission, adds the circumstance `PoliticallyExposedPerson` with a reason, and submits. An approval of a submission without that circumstance → 400 `errors.Level` (R35). Taylor approves at `Enhanced`, which takes `due-diligence.approve-enhanced`.

**A match on a sanctions list.** A repeat returns a hit of the kind `Sanctions` for another Customer. Riley marks it as a match. In the same transaction the Customer is restricted (R36): from that moment a receipt waits in suspense and no buy order is placed, as in KY3. A withdrawal still needs the approval of a second person, as every withdrawal does; the platform refuses none. What the firm owes under a sanctions law, a freeze and a report among them, is the firm's.

**The provider is down.** The simulator operator sets the provider to `Unavailable`. A screening stays `Pending` with `"lastFailure": "Unavailable"`, and the next run sends it again with the same id. Taylor's approval → 400 `due_diligence_not_screened`. Taylor makes a search by hand and records it: `POST …/due-diligence/parties/{partyId}/screenings` with what was searched and no hit → 201. The party is screened, and the approval goes through. The pending screening is answered when the provider is back.

What the example shows:

- **The answer comes after the request.** A submit is never slower, or refused, because of a provider.
- **A hit is decided once.** A repeat that returns what a person already decided asks nobody again.
- **Not a match takes two people; a match takes one.** The cautious decision is the quick one.
- **A match leads somewhere.** To the enhanced level, or to a restriction. The platform does nothing beyond that.

---

## 2. Scope

**In**

- Domain: `DueDiligenceScreening`, `ScreeningHit` with its results and its actions; the screening settings of a `Tenant`; two indicators; what a decision keeps of the screening.
- Application: the port `IScreeningChecks` and `IScreeningConnections`; the services of the two jobs; the commands and queries of §7; the checks of an approval.
- Infrastructure: the adapter `SimulatorScreeningChecks` (HTTP, `X-Api-Key`); the recurring jobs `screening-sync:{connection}` and `screening-repeat`; the mappings.
- Database: one script.
- HTTP: the routes of §8.
- Security: the permission `due-diligence.screen`.
- Simulator: the screening provider (§4.8), one script.
- Configuration: named screening connections; AppHost and deploy entries (§9.1).
- Seeds: `TestSeed`, the demo tenant and the rich seed (§9.1).
- Tests: §10, with the cross-tenant 404 on every route.

**Out**

- A page. The Adviser Portal gets the screening of a record, the hits with their decisions and the list of the hits that wait from a portal spec of its own, and the Back Office gets the settings of a Tenant from another (§9).
- A real provider. Only the simulator's adapter is built (roadmap §7; future-plans §12).
- A list on the platform, and a search by the platform itself. The platform holds no list of persons and no list of countries.
- A third kind of hit: adverse media, a watch list of a regulator, a domestic politically exposed person as a kind of its own (R24, point 9).
- Monitoring at the provider: a party registered once, with changes that the provider sends or the platform pulls with a cursor. A repeat is a new check (point 1).
- Screening a name other than the legal name of the record: a former name, an alias, a name in another script. The record holds one name (due-diligence-records R12).
- Screening a company, a trust and the people behind it: KY8. This slice screens every party of the kind `Person`, and a record has one. KY8 has its spec: each person under due diligence is screened, and any other person of a record when a TenantAdmin asks ([due-diligence-entities.md](due-diligence-entities.md) R32, R33; accepted 2026-12-15, landed 2026-12-15).
- Screening the payer of a deposit, the payee of a withdrawal or the counterparty of an in-kind transfer: account monitoring, KY10.
- A freeze of a Customer's assets, a refusal of a withdrawal, and a report to the Commissioner of Police. The restriction of KY3 stops what comes in and never the way out (R36, point 14).
- A reason on the list of what is due, and a review that follows a hit: KY7. A hit of a repeated screening is on the list of R44 until KY7 has a list. KY7 has its spec: a match after an approval raises a review reason, and a hit that is not decided stays on the list of R44 alone ([due-diligence-review.md](due-diligence-review.md) R13, R17; accepted 2026-12-15, landed 2026-12-15).
- A compliance role: KY15. The new permission goes to the TenantAdmin. Its spec: [compliance-role.md](compliance-role.md) (accepted 2026-12-17, landed 2026-12-17).
- A notice to anyone. A person finds a hit on the list of R44.
- A record of each read of a hit, as KY2 keeps for a copy of a document (point 16).
- Cancelling a screening that waits, and giving one up after a number of attempts (point 25).
- Consent of the Customer to the screening, and the notice of the Privacy Act about who receives their name. Both are the firm's (R18).
- The counts of the annual report: KY11. Its spec: [due-diligence-file-and-register.md](due-diligence-file-and-register.md) (accepted 2026-12-16, landed 2026-12-17).

---

## 3. Stories

1. As an Adviser I submit a record and the screening is asked for without my doing anything. I see whether its answer is there.
2. As a TenantAdmin I read what the provider returned for a party: the list, the name, the date of birth and what the entry says.
3. As a TenantAdmin I mark a hit as a match, or I propose that it is not a match and write why.
4. As a TenantAdmin I confirm a colleague's "not a match", and I cannot confirm my own.
5. As a TenantAdmin I cannot approve a record while a hit of it waits for a decision.
6. As a TenantAdmin of a firm that waits for the screening, I cannot approve a record before an answer is there; when the provider is down, I record the search I made myself.
7. As a TenantAdmin of a firm without a provider, I record my own search for each party, with what I searched and what I found.
8. As a TenantAdmin I ask for a new screening of a Customer today, without waiting for the schedule.
9. As a TenantAdmin I read one list of the hits that wait, across the Customers of my firm.
10. As the firm I am not asked again every month about a hit that two of us decided is not a match, unless the list entry or the Customer's name changed.
11. As a TenantAdmin I cannot approve at the standard level a Customer whom we marked as a politically exposed person.
12. As a TenantAdmin who marks a match on a sanctions list, I know that nothing more comes in for that Customer from that moment.
13. As an Adviser I read no hit and no decision on one. As a Customer I read nothing of it.
14. As a SystemAdmin I say which provider a firm uses, whether its approvals wait for an answer, and how often a screening is repeated.
15. As the simulator operator I put a name on a list, take it off, and make the provider unavailable, so that each case can be shown.
16. As the firm I read, years later, what was screened on which day, what came back, who decided each hit and why.
17. As the author of the next items I find a hit to raise a reason on (KY7), a screening that is written for parties (KY8), and a count of matches (KY11).

---

## 4. Rules

### 4.1 Access

| ID | Rule |
| --- | --- |
| R1 | **Access.** One new permission, `due-diligence.screen`, held by the TenantAdmin only. It is needed for every route of this spec under `/users/customers/{customerId}/due-diligence` and for `GET /screening-hits`. `POST …/hits/{hitId}/match` for a hit of the kind `Sanctions` also needs `customers.restrict`: a caller who holds the first and not the second → 403. `GET /screening-connections` takes `tenants.manage`. Missing or dead Bearer → 401, never 302. A SystemAdmin, an Adviser and a Customer → 403 on every route that takes `due-diligence.screen`. A disabled current Tenant → 403 (identity-auth §4.5). Every id in a path or a body is a PublicId. A Customer of another Tenant, an id that is not a Customer, an unknown id, and a party, a screening or a hit that does not belong to the Customer in the path → 404, not 403. The permission is one of the eight compliance permissions: a ComplianceOfficer holds it, with `customers.restrict`, and a TenantAdmin holds it unless the Tenant reserves compliance, in which case a TenantAdmin → 403 on every route that takes it ([compliance-role.md](compliance-role.md) R8, R15; accepted 2026-12-17, landed 2026-12-17). |
| R2 | **Who does what.** The `worker` asks the provider and stores the answer. A TenantAdmin reads screenings and hits, asks for a screening, records an own search and decides a hit. An Adviser reads on the record whether an answer is there, and nothing else (R41). A Customer writes nothing and reads nothing of this spec (R45). This is the roadmap's Q9 for a hit: a TenantAdmin only. Where this spec says "a TenantAdmin" for a screening or a hit, it means a holder of `due-diligence.screen`, a ComplianceOfficer among them ([compliance-role.md](compliance-role.md) R20; accepted 2026-12-17, landed 2026-12-17). |
| R3 | **A Disabled Customer, and a Customer with no record.** The screenings and the hits of a Disabled Customer are read, asked for and decided as those of an Active one; the repeat leaves them out (R13). A Customer with no record has no party, so nothing is screened and the reads return no party. |

### 4.2 The provider and its connection

| ID | Rule |
| --- | --- |
| R4 | **Screening provider.** A new outside party role ([ADR 0021](../adr/0021-outside-parties-behind-ports.md) rule 1): a party that holds lists of politically exposed persons and of sanctions and says which of their entries may be a person it is asked about. The platform reaches it through the port `IScreeningChecks`, from the `worker` only (ADR 0021 rules 4, 12). The simulator is one adapter (rule 2). |
| R5 | **Configured, not stored.** A **screening connection** is a named entry in configuration, like a broker connection (orders R2): `ScreeningConnections:{name}:Adapter` (only `Simulator` in this slice) and `ScreeningConnections:{name}:Country` on `webapi` and `worker`; on `worker` also `BaseUrl`, `ApiKey`, optional `TimeoutSeconds` (integer 1 to 60, default 10) and optional `PollMinutes` (one of 1, 2, 3, 4, 5, 6, 10, 12, 15, 20, 30, 60; default 1). A name is 1 to 50 characters, a lower-case letter followed by lower-case letters, digits and hyphens. `Country` is a code of `Countries`: where the provider holds what it is sent. The secret is only on `worker` (ADR 0021 rule 17). A host whose configuration has a bad name, an unknown adapter, no `Country` or an unknown one, or (on `worker`) a missing `BaseUrl` or `ApiKey` or a `TimeoutSeconds` or `PollMinutes` outside its values fails at start-up, before it listens. The rule reads the configuration, not the environment name (ADR 0021 rule 3). No connection configured is valid: no provider is asked. |
| R6 | **The screening settings of a Tenant.** Every Tenant has `screening`: `{ "connection", "approvalWaits", "repeatDays" }`. `connection`: the name of a screening connection configured on `webapi`, or `null` when the firm uses no provider. `approvalWaits`: `true` or `false` (R34). `repeatDays`: `null`, or an integer from 1 to 366 (R13). A SystemAdmin writes it with the Tenant (`tenants.manage`), as the risk ratings are written: `screening` is optional on `POST /tenants` (omitted or `null`: no connection, `true`, 30) and on `PUT /tenants/{id}` (omitted or `null`: unchanged; present: the object replaces all three, and all three must be in it). An unknown connection → 400 `errors.Screening`, `Unknown screening connection.` Any other wrong shape → 400 `errors.Screening`, `Screening must give a connection or null, approvalWaits as true or false, and repeatDays as null or a number from 1 to 366.` The script gives every Tenant that exists `simulator`, `true` and 30 (custodial-roadmap D19, as scripts `0040` and `0051` did for the bank and the broker). The three values are starting values and not rules of law: whether a firm uses a provider, whether it waits and how often it asks again come from its own programme (roadmap P10). |
| R7 | **Connection list.** `GET /screening-connections` (`tenants.manage`) → the list envelope of `{ name, adapter, country, countryName, checks }`, sorted by name, every entry on page 1. `checks` is `{ lastSucceededAt, lastFailedAt, lastFailure }`, `null` until the first check was tried (R23). No URL, key or timeout. A TenantAdmin, an Adviser and a Customer → 403. |
| R8 | **What the platform does not hold and does not judge.** It holds no list of persons. It does not apply the Act's definition of a politically exposed person to a hit, does not compare a date of birth, sets no threshold on a score, and hides no hit because its score is low. It does not say which lists a provider screens: a hit names its list, and which lists a firm needs is in the firm's contract with its provider. A person of the firm decides what a hit means (roadmap P1). |

### 4.3 A screening

| ID | Rule |
| --- | --- |
| R9 | **Screening.** One check of one party of a due diligence record against lists of politically exposed persons and of sanctions. It belongs to a party, as evidence does (due-diligence-evidence R5). Its `kind` is `Provider` (the `worker` asks the Tenant's provider) or `OwnSearch` (a person of the firm searched, R15). Its status is `Pending` (asked for and not answered) or `Answered`; an own search is `Answered` from the start. A screening is never changed after its answer and never deleted. Only a party of the kind `Person` is screened. |
| R10 | **What a screening keeps.** The first name, the middle names, the family name and the date of birth of the party, copied from a submission of the record when the screening is written, and the number of that submission. A party with no family name or no date of birth is not screened → 400 `errors.Party`, `The party has no name and date of birth to screen.` A provider screening also keeps its `trigger` (`Submission`, `Repeat` or `Request`), the connection, who asked (for `Request`), when it was asked for, the attempts with the time and the failure of the last one, and, once answered, the time, the provider's reference and whether the provider had more hits than it returned. An own search keeps who searched, with the name as it was then, what was searched and on which day. |
| R11 | **Asked for on submit.** `POST …/due-diligence/submit` (due-diligence-decision R9) also writes, in its transaction, one `Pending` provider screening with the trigger `Submission` for each party of the kind `Person` of the submission, on the Tenant's connection. It writes none for a party that a screening already **covers** (R16) or that has a `Pending` screening of the same name and date of birth, and none when the Tenant has no connection or names one that is not configured on `webapi`. A submit is never refused and never waits because of a screening. A return to preparation leaves a `Pending` screening as it is. With related parties, a submit screens the parties of the kind `Person` that are under due diligence: the Customer party when it is a person, each beneficial owner and each person who acts on behalf; a settlor, a nominee or a named beneficiary who is none of these is not screened by a submit ([due-diligence-entities.md](due-diligence-entities.md) R32; accepted 2026-12-15, landed 2026-12-15). |
| R12 | **Asked for by a person.** `POST …/due-diligence/parties/{partyId}/screenings/request` with `{ "rowVersion" }`, the row version of the record that the staff read returned → 201 `{ "id" }`: one `Pending` provider screening with the trigger `Request`, of the party's particulars in the current submission. It is written also when an answered screening covers the party: the person wants a new answer. The Tenant has no connection, or names one that is not configured on `webapi` → 400 `errors.Screening`, `The firm has no screening provider.` The party has a `Pending` screening of the same name and date of birth → 400 `errors.Screening`, `A screening of this party is already waiting for its answer.` A stale row version → 409 `stale_row_version`. The party must be in the current submission, under due diligence or not; for a former party → 400 `errors.Party` ([due-diligence-entities.md](due-diligence-entities.md) R32, R43; accepted 2026-12-15, landed 2026-12-15). |
| R13 | **Asked for again: the repeat.** While a record is approved, each party of its **approved submission** (due-diligence-decision R5) is screened again every `repeatDays` days of the Tenant's setting, with the trigger `Repeat` and the particulars of the approved submission. A party is due when no provider screening of that name and date of birth was asked for in the last `repeatDays` days; one that was never screened by a provider is due at once. The repeat leaves out: a Tenant whose `repeatDays` is `null`, that has no connection, whose connection is not configured on `worker`, or that is disabled; a Customer who is `Disabled`; and a record with no approved submission. The Act says "regularly" and names no interval (section 31(4)(b)); 30 is a starting value. The job is R22. With related parties, the repeat screens the parties of the approved submission that are under due diligence ([due-diligence-entities.md](due-diligence-entities.md) R32; accepted 2026-12-15, landed 2026-12-15). |
| R14 | **The current submission and the approved one.** A submit and a request screen the particulars of the current submission (due-diligence-decision R4). The repeat screens those of the approved submission, because that is the Customer the firm took on. A change that waits beside an approval is screened when it is submitted. |
| R15 | **Own search.** `POST …/due-diligence/parties/{partyId}/screenings` → 201 `{ "id" }`: the statement of a person of the firm that they searched for the party themselves. `searched`: what was searched, in words (the sources and the terms), trimmed, 1 to 1,000 characters, else 400 `errors.Searched`. `searchedOn`: the day, as `yyyy-MM-dd`, from 1900-01-01 to the day after the current UTC day (due-diligence-evidence R25), else 400 `errors.SearchedOn`. `hits`: a list of 0 to 20 entries, each `{ "kind", "name", "listName", "detail", "dateOfBirth", "country" }`: `kind` is `PoliticallyExposedPerson` or `Sanctions`; `name` (1 to 200 characters), `listName` (1 to 200: the list or the source the person found it in) and `detail` (1 to 1,000: what it says) are required; `dateOfBirth` and `country` (a code of `Countries`) are optional; else 400 `errors.Hits`. `rowVersion`: the row version of the record, so that the search is of the particulars the person read (due-diligence-evidence R23); a stale one → 409. The screening is `Answered` at once and keeps the party's name and date of birth of the current submission. Each entry becomes a hit of the party with the status `Open` (R25): a person who found something decides it with the actions of §4.5, as a hit of a provider. An own search may be recorded for any Tenant, with or without a connection, and while the record is in any status. It is a statement of one person, as a verification is; the platform does not check that a search was made. The party must be in the current submission; for a former party → 400 `errors.Party` ([due-diligence-entities.md](due-diligence-entities.md) R32, R43; accepted 2026-12-15, landed 2026-12-15). |
| R16 | **Covers, and screened.** A screening **covers** a party when it is `Answered` and the three name fields and the date of birth it kept equal the party's in the current submission, character for character, a missing field equal to a missing one (the rule of due-diligence-evidence R28). A party is **screened** when a screening covers it and no hit of the party is `Open` or `NotAMatchProposed` (R25). A record is **screened** when every party of the kind `Person` of its current submission is. All three are worked out at the read and are not stored. A change of the name or of the date of birth ends the cover: the person who was screened is no longer the person on the record. A change of the address does not. With related parties, a record is screened when every party of the kind `Person` that is under due diligence in its current submission is ([due-diligence-entities.md](due-diligence-entities.md) R32; accepted 2026-12-15, landed 2026-12-15). |

### 4.4 Sending a check and storing its answer

| ID | Rule |
| --- | --- |
| R17 | **One recurring job per connection.** `worker` registers `screening-sync:{connection}` for each configured screening connection, on the new queue `screening`, every `PollMinutes` of that connection (UTC; cron as deposit-matching R6). No automatic Hangfire retries; the schedule is the retry (ADR 0021 rule 15). A run that starts while another run of the same connection is still going ends at once. A recurring job of a connection that is no longer configured is removed when the `worker` starts. |
| R18 | **The send step.** A run sends every `Pending` screening of the connection, oldest first, at most 200 in a run. Per screening: record the attempt (attempts + 1, the time) and commit, then call the port with a timeout (ADR 0021 rules 12, 13). The call carries the screening's PublicId as the **check id**, the first name, the middle names, the family name and the date of birth the screening kept, and nothing else: no Tenant, no Customer, no party id, no address, no email address and no document. A screening of a disabled Tenant gets no first attempt; one that already has an attempt is sent again, because the provider may have it (withdrawals R32). |
| R19 | **The outcome of a send.** `Answered` with a reference and hits → R21. A failure of the call (`Unreachable`, `Timeout`, `Unauthorized`, `Unavailable`, `BadResponse`) or an answer the platform cannot store (`InvalidAnswer`, R20) → the screening stays `Pending` with `lastFailure` set, and the next run sends it again with the same check id; the platform never sends a second id for the same screening, and the provider must treat a repeat as the same check. `lastFailure` never carries a message of the provider. One screening's failure never stops the others, with one exception that spares a provider that is down: after three sends in a row that fail as `Unreachable`, `Timeout` or `Unavailable`, the run sends no more and leaves the rest for the next run. A run in which any send failed is reported to Hangfire as failed after every screening was tried, and logged with the connection, the screening's PublicId and the failure. |
| R20 | **An answer the platform can store.** A reference of 1 to 100 characters. At most 50 hits, each with: an outside id of 1 to 100 characters, used once in the answer; a kind that is `PoliticallyExposedPerson` or `Sanctions`; a name and a list name, each trimmed and cut to 200 characters and not empty; optionally a detail (cut to 1,000), a date of birth that is a day of the calendar, a country that is a code of `Countries`, and a score that is an integer from 0 to 100. The answer may say `more`: the provider had more hits than the 50 it returned. An answer with anything outside this is stored in no part, and the failure is `InvalidAnswer`. The outside id names the entry of the provider's list and is the same in every answer that returns that entry; the adapter must guarantee that it is unique for that connection, for ever (ADR 0021 rule 7). |
| R21 | **Stored before it is used.** The answer is written in one database transaction (ADR 0021 rule 7): the screening becomes `Answered` with the time, the reference and `more`; each hit of the answer is written as a **result** of the screening, with its content as the provider gave it; and each result is tied to a hit of the party (R24, R31). The screening's `RowVersion` guards it; a conflict leaves it for the next run. An answer for a screening that is already `Answered` is dropped. The response of the call is the answer: a check is a question, and nothing is posted from it. ADR 0021 rule 14, which waits for a confirmation in a feed, speaks of a Transaction and does not apply. |
| R22 | **The repeat job.** One recurring job `screening-repeat` on the queue `screening`, daily at 15:00 UTC, with no automatic retries. It reads local tables only and calls no provider: for each Tenant of R13, one after another, it writes the `Pending` screenings that are due, each record in a transaction of its own; the job of R17 sends them. A second run on the same day writes nothing. A failure for one Tenant is logged with the Tenant's PublicId and does not stop the next, and the run is then reported to Hangfire as failed. |
| R23 | **The failure is visible** (ADR 0021 rule 16). Each `Pending` screening carries `attempts`, `lastAttemptAt` and `lastFailure` on its item (R42). Each connection keeps `lastSucceededAt`, `lastFailedAt` and `lastFailure` of its last send, shown by R7. |

### 4.5 A hit

| ID | Rule |
| --- | --- |
| R24 | **Hit.** A possible match between a party and an entry of a list, as an answer carried it or as a person entered it in an own search. It belongs to the party. Its `kind` is `PoliticallyExposedPerson` (the entry says that a person holds or held a prominent public function, or is a family member or a close associate of one) or `Sanctions` (the entry says that a person is designated under a sanctions regime or as a terrorist entity). Its content is that of its latest result: `name`, `dateOfBirth`, `country`, `listName`, `detail` and `score`, each as the provider gave it; an own search gives no score. A hit of a provider is one per party, connection and outside id; a hit of an own search is one per entry. A hit is never deleted. |
| R25 | **Status.** One of four. `Open`: nobody has decided it. `NotAMatchProposed`: one person says that the entry is not the party, and a second person has not confirmed it. `NotAMatch`: two people say so. `Match`: a person says that the entry is the party. A hit is **decided** when it is `NotAMatch` or `Match`. A new hit is `Open`. |

Every action is a `POST` under `/users/customers/{customerId}/due-diligence/hits/{hitId}`.

| Action | Route | From | To |
| --- | --- | --- | --- |
| Match | `/match` | `Open`, `NotAMatchProposed` | `Match` |
| Dismiss | `/dismiss` | `Open` | `NotAMatchProposed` |
| Confirm | `/confirm` | `NotAMatchProposed` | `NotAMatch` |
| Reopen | `/reopen` | `NotAMatchProposed`, `NotAMatch`, `Match` | `Open` |

| ID | Rule |
| --- | --- |
| R26 | **Match.** `POST …/match` with `{ "note", "rowVersion" }` → 204. `note` is required (trimmed, 1 to 1,000 characters, else 400 `errors.Note`): what the person found. One person is enough: a match asks more of the firm, never less, and what follows it must not wait for a colleague (R35, R36). |
| R27 | **Dismiss.** `POST …/dismiss` with `{ "note", "rowVersion" }` → 204. `note` is required: why the entry is not the party. The hit is `NotAMatchProposed`, and it still holds an approval (R33). |
| R28 | **Confirm: four eyes.** `POST …/confirm` with `{ "note", "rowVersion" }` → 204; `note` is optional. The caller must not be the person who dismissed → 400 `errors.Status`, `A hit must be confirmed as not a match by someone other than the person who proposed it.` This holds for every Tenant, also one with a single TenantAdmin: such a firm marks a hit as a match, or gets a second TenantAdmin. The rule compares two person ids, not two humans ([known issue](../known-issues/four-eyes-rule-separates-accounts.md)). This is the roadmap's P7. The two are two holders of `due-diligence.screen`. In a Tenant that reserves compliance they are two compliance officers: a firm with one marks a hit as a match or gets a second, and its hits wait until then ([compliance-role.md](compliance-role.md) R16, R19; accepted 2026-12-17, landed 2026-12-17). |
| R29 | **Reopen.** `POST …/reopen` with `{ "note", "rowVersion" }` → 204; `note` is required. The hit is `Open` again and holds an approval again. One person is enough, since a reopening lets nothing through: a match is taken back only by a reopening, a dismissal and a second person's confirmation. A reopening of a `Sanctions` match lifts no restriction (R36). |
| R30 | **Every action.** The body carries `rowVersion`, the row version of the hit that a read returned; missing → 400 `errors.RowVersion`, stale → 409 `stale_row_version`. A hit that is not in a "From" status of the table → 400 `errors.Status`, `The hit is <status> and cannot be <matched / dismissed / confirmed / reopened>.` A body with any field its rule does not name → 400. Each action is kept: what was done, who did it with the name as it was then, when, and the note. The **actions** of a hit are returned oldest first and are never changed. A hit may be decided while the record is in any status, also `Submitted`: the freeze of due-diligence-decision R8 is for the evidence, and an approval reads the hits at its own moment (R33). No action changes the row version of the record. |
| R31 | **A hit that an answer returns again.** When an answer carries an outside id that a hit of the same party and connection already has, no second hit is written: the hit gets the new result. It keeps its status when two things hold: the content (kind, name, date of birth, country, list name, detail) equals that of its result before, and the name and the date of birth the screening kept equal those of the screening before. Otherwise it becomes `Open`, with an action `Reopened` that names no person and has the note `The list entry changed.` or `The screened name or date of birth changed.` A score that changed reopens nothing. So a repeat asks a person again only when there is something new to look at. A hit that later answers no longer return stays as it is, with the time it was last seen: a person reads that the entry is gone, and decides. |
| R32 | **What a match is not.** It is the statement of one person of the firm, on a day, that an entry of a list is the party. It is not the firm's determination under the Act that a Customer is a politically exposed person, and it is not a finding that a person is designated (roadmap P9). `NotAMatch` is the statement of two people; it does not say that the Customer is on no list. |

### 4.6 What a hit holds back, and what a match leads to

| ID | Rule |
| --- | --- |
| R33 | **A hit that is not decided holds the approval.** `POST …/due-diligence/approve` is refused while a party of the kind `Person` of the current submission has a hit that is `Open` or `NotAMatchProposed` → 400 `due_diligence_not_screened`, title `Due diligence is not screened`, detail `The record waits for its screening: an answer is missing or a hit is not decided.` The detail names no hit. No setting turns this off: the firm has a possible match in hand, and a person looks at it before the firm takes the Customer on. A hit holds the approval while its party is in the current submission, under due diligence or not; a hit of a former party holds nothing ([due-diligence-entities.md](due-diligence-entities.md) R33; accepted 2026-12-15, landed 2026-12-15). |
| R34 | **A missing answer holds the approval when the Tenant says so.** While the Tenant's `approvalWaits` is `true`, approve is also refused, with the same problem, when a party of the kind `Person` of the current submission has no screening that covers it (R16). So with `true` an approval needs a **screened** record. With `false` an approval may come before the answer: the Act lets the check follow the start of the relationship (section 26(1)), and the decision keeps that no answer was there (R39). A provider that cannot be reached is a normal state (ADR 0021 rule 15): the screening waits, and a person may record an own search (R15), which covers the party. Decline and return are never held. The parties counted are those under due diligence ([due-diligence-entities.md](due-diligence-entities.md) R32; accepted 2026-12-15, landed 2026-12-15). |
| R35 | **A match as a politically exposed person needs the enhanced level.** While a party of the kind `Person` of the current submission has a hit of the kind `PoliticallyExposedPerson` with the status `Match`, an approval must be at the level `Enhanced`, and the enhanced part of the submission must name the circumstance `PoliticallyExposedPerson` (due-diligence-enhanced R7); else 400 `errors.Level`, `A match as a politically exposed person needs the level Enhanced with the circumstance PoliticallyExposedPerson. Return the record so that it is prepared so.` This is the second thing that requires the level, beside the rating of due-diligence-enhanced R28. The approval then takes `due-diligence.approve-enhanced`, which is what the platform has for the senior management approval the Act asks for (section 26(2)(a); due-diligence-enhanced R3), and the level asks for a source that is stated and verified (section 26(2)(b); due-diligence-enhanced R18). The platform does not write the circumstance itself: a person prepares the record. |
| R36 | **A match on a sanctions list sets a restriction.** When a hit of the kind `Sanctions` becomes `Match`, the platform sets a restriction on the Customer in the same transaction (due-diligence-decision R30), unless one is in force: set by the person who marked the match, with the reason `A screening hit on a sanctions list was marked as a match.` The hit keeps which restriction it set. From then on the refusals of due-diligence-decision R33 hold. A TenantAdmin lifts the restriction with the route of today (R31 there); reopening or dismissing the hit lifts nothing. The restriction is all the platform does. It freezes nothing: a withdrawal, a sell order, a transfer out and an account closure are not refused (due-diligence-decision R34), and a withdrawal is paid only when a second person approves it, as every withdrawal is. It reports nothing. Whether a payment may leave, what must be frozen and what is reported to the Commissioner of Police are the firm's duties (roadmap §2, "Sanctions"; §7). |
| R37 | **Nothing else follows.** No flow reads a screening or a hit. The gate of KY3 opens for an approved record and for no other, whatever was screened since. A hit or a match that a repeat brings for an approved Customer stops nothing by itself, a `Sanctions` match apart (R36): the approved submission stands, the hit is on the list of R44, and a person decides what follows (roadmap Q4). A match as a politically exposed person for an approved Customer shows as an indicator (R38); the firm prepares a new submission at the enhanced level and has it approved, and until then no flow stops. A review that a hit makes due is KY7. From KY7 on, a hit that is marked as a match after the approval also makes the record due for review, with a review reason that one person does not close while the hit is a match; a hit that is not decided raises none ([due-diligence-review.md](due-diligence-review.md) R13, R17, R27; accepted 2026-12-15, landed 2026-12-15). |
| R38 | **Two more indicators.** Extends due-diligence-enhanced R13. `PoliticallyExposedPersonMatch`: a party of the current submission has a hit of that kind with the status `Match`. `SanctionsMatch`: the same for the kind `Sanctions`. They come after the three names of that rule, in this order. Both are returned only to a caller who holds `due-diligence.screen` (the rule of due-diligence-enhanced R15 for `HighRiskRating`). `PoliticallyExposedPersonMatch` is not an indicator that only informs: R35 reads the same fact. |
| R39 | **What a decision keeps.** Extends due-diligence-decision R20 and due-diligence-enhanced R29. A decided submission keeps, an approval and a decline alike: `screened`, whether the record was screened (R16) at the moment of the decision; and the two indicators of R38 with the others. A read returns `screened` to everyone who reads the decision and the two indicators under R38. A decision from before this slice reads `"screened": null`. None of it is changed by a later screening or a later action on a hit. |
| R40 | **The order of the checks of an approval.** After those of due-diligence-enhanced §11, "Found while building": the validator, the permission of an approval at the enhanced level (403), the Customer in scope (404), the row version (409), the rating on the Tenant's list, the level of the submission, the rating's flag, then R35 (`errors.Level`), then the status and the four-eyes rule (`errors.Status`), and last R33 and R34 (`due_diligence_not_screened`). So a record that is not submitted says so before it says that it is not screened. |

### 4.7 The reads

| ID | Rule |
| --- | --- |
| R41 | **The staff read.** `GET /users/customers/{customerId}/due-diligence` gains `screening`. For every caller: `state`, one of `NotAsked`, `Waiting` and `Answered`, and `approvalWaits`. `Answered`: a screening covers every party of the kind `Person` of the current submission. `Waiting`: not so, and a party has a `Pending` screening. `NotAsked`: neither. For a caller who holds `due-diligence.screen` also: `screened` (R16), `hitsToDecide` (the number of hits of those parties that are `Open` or `NotAMatchProposed`) and `matches` (the kinds with a hit that is `Match`, in the order `PoliticallyExposedPerson`, `Sanctions`). For any other caller the three are left out, as a rating is (due-diligence-decision R40): an Adviser reads that an answer is there, and not what it says. `indicators` takes the names of R38, and each decision `screened` (R39). For a Customer with no record: `"state": "NotAsked"`. `state` is worked out over the parties of the kind `Person` that are under due diligence ([due-diligence-entities.md](due-diligence-entities.md) R32; accepted 2026-12-15, landed 2026-12-15). |
| R42 | **The screening read.** `GET …/due-diligence/screening` (`due-diligence.screen`) → `provider` (`null`, or `{ connection, country, countryName }` of the Tenant's connection), `approvalWaits`, `repeatDays`, `screened`, and `parties`: for each party of the record `id`, `screened`, `covering` (the latest screening that covers it, or `null`), `pending` (its oldest `Pending` screening, or `null`) and `hits` (every hit of the party, those that are not decided first, then the newest first). A screening item and a hit item are in §8.1. For a Customer with no record `parties` is empty. `parties` lists the parties of the kind `Person` that are in the current submission, each with `underDueDiligence` ([due-diligence-entities.md](due-diligence-entities.md) R32; accepted 2026-12-15, landed 2026-12-15). |
| R43 | **The screenings of a record.** `GET …/due-diligence/screenings` (`due-diligence.screen`) → every screening of the record's parties in the list envelope, newest first, with the outside content of its results: what each answer carried, as it was. |
| R44 | **The hits of the firm.** `GET /screening-hits` (`due-diligence.screen`) → the hits of the caller's Tenant in the list envelope, the one seen first at the top, each with `customer` (`{ id, name }`) and `party`. Optional filters: `status`, one or more names of R25, comma-separated; `kind`, one or more of the two kinds; an unknown name → 400 `errors.Status` or `errors.Kind`. This is the list of what waits: `status=Open,NotAMatchProposed`. A hit item of the list carries no actions. |
| R45 | **A Customer reads nothing, and the Customer item does not change.** `GET /users/me/due-diligence` returns what it returns today: no screening, no hit, no indicator. The Customer item and list carry nothing of this spec (due-diligence-enhanced R38). That a firm compared a Customer with a list, and what it found, is what the firm thinks of them (roadmap P8). |
| R46 | **The tenant item** carries `screening` with the three values of R6 and, read only, `country` and `countryName` of the connection (`null` when the Tenant has none or the name is not configured on `webapi`), on every read of it. A TenantAdmin and an Adviser read it on their own firm's item (`tenants.read`): the firm sees which provider it is on and where that provider holds what it is sent. |

### 4.8 The simulator's screening provider

The fifth party of [simulator.md](simulator.md) §4.6. Every party route follows its R27 (outage), R30 (key) and R33 (no platform knowledge).

| ID | Rule |
| --- | --- |
| R47 | **Lists the operator fills.** The provider holds **list entries**: `kind` (`PoliticallyExposedPerson` or `Sanctions`), `familyName` (required), `firstName`, `dateOfBirth`, `country` (optional), `listName` (required) and `detail` (optional). `POST /control/screening/entries` → 201 `{ id }`; `GET /control/screening/entries` lists them, the removed ones marked; `POST /control/screening/entries/{id}/remove` takes one off, and later checks no longer return it. An entry is not changed: the operator removes it and adds another, which has another id. |
| R48 | **Standing entries.** Configuration `Simulator:Screening:StandingEntries` lists entries that are added when the world is created and again after every reset; a bad entry stops the host before it listens. |
| R49 | **A check.** Party route `POST /party/screening/checks` with `{ checkId, firstName, middleNames, familyName, dateOfBirth }` → 200 `{ reference, hits, more }`. An entry that is not removed matches when its family name equals the check's, and it has no first name or its first name equals the check's; names are compared without regard to case, after trimming and with runs of spaces read as one. Middle names are not compared. `score` is 100 when the two dates of birth are equal, 70 when the entry has none, and 40 when they differ. The hits are sorted by score, highest first, then by the entry's number; at most 50 are returned, and `more` says that there were more. Each hit is `{ id, kind, name, dateOfBirth, country, listName, detail, score }`, with the entry's id as `id`. |
| R50 | **Idempotent.** The provider stores each check with its answer. A second call with the same `checkId` and the same body returns the stored answer, also when the lists have changed since. The same `checkId` with another body → 409. |
| R51 | **Mode.** `POST /control/screening/mode` with `{ "mode": "Answer" | "Unavailable" }`. While `Unavailable`, the party route answers 503 after the credential check, and stores nothing. The outage switch of the world does the same for every party. `GET /control/screening` returns the mode and the counts of entries and of checks; `GET /control/screening/checks` lists the checks it answered, newest first. |
| R52 | **Ids.** An entry id is `{WorldId:N}-SE{n}` and a reference `{WorldId:N}-SC{n}` (simulator R25). |
| R53 | **Reset.** A reset empties the entries and the checks, adds the standing entries and sets the mode to `Answer`. The platform's hits of the old world stay as they are, with the time they were last seen (R31). |
| R54 | **Log actions.** `ScreeningEntryAdded`, `ScreeningEntryRemoved`, `ScreeningModeChanged`. A check received on the party port is not a control action. |
| R55 | **Invented people only.** Every standing entry and every entry a seed adds is an invented person on a list with a name that says it is a sample (roadmap P12). The provider is a test tool: it is not a list of real people, and the answer of a check says nothing about a real person. It keeps the names it was asked about, as a real provider would; a reset removes them. |

### 4.9 What never leaves, and what stays

| ID | Rule |
| --- | --- |
| R56 | **Nowhere else.** A screening, a hit, the content of a result and a note of an action are returned by the routes of §8 and by nothing else: no report, no export, no item of another resource. No domain event and no outbox event is raised. What leaves the platform is the call of R18, to the provider of the Tenant's connection, and nothing more. Two documents print them since: the due diligence file of a Customer, for a holder of `due-diligence.file`, with every screening, result, hit and action; and the Due Diligence Register, with whether each approved record is screened, how many hits wait, and a mark where a hit of the kind `PoliticallyExposedPerson` is a match, with no content of a hit. Neither leaves the platform but by a download of a TenantAdmin ([due-diligence-file-and-register.md](due-diligence-file-and-register.md) R53; accepted 2026-12-16, landed 2026-12-17). |
| R57 | **Not in a log.** No log line, validation message or problem detail carries a name or a date of birth that was screened, the content of a hit, what an own search says, or a note. The adapter logs no body of a request or of a response, and a failure is logged by its kind. The request log names the command, the caller, the Customer and the ids of the path; each command of this spec that carries a text is a class whose `ToString()` prints that and nothing else ([known issue](../known-issues/request-log-prints-record-requests.md)). A test proves it for writes that succeed, writes that fail and a run of the job. |
| R58 | **What stays.** A screening, its results, a hit and its actions are never deleted. They are records of how the firm conducted due diligence on a customer, which the Act asks a firm to keep for at least 5 years after the business relationship ends (sections 50 and 51; regulation 15N(2), as the earlier specs read them); this slice deletes nothing by a date, and the end of that time is KY16. Since then the day through which the records of a Customer who has left are kept is shown, as the keep-until day; nothing is removed on it, and the removal is still KY16 ([due-diligence-file-and-register.md](due-diligence-file-and-register.md) R9, R56; accepted 2026-12-16, landed 2026-12-17). |

Policies added: `due-diligence.screen`.

---

## 5. Domain

| Type | Kind | Notes |
| --- | --- | --- |
| `DueDiligenceScreening` | aggregate (new) | Tenant, record, party, `Kind`, `Status`, the kept name and date of birth, the number of the submission they were read from, `Trigger`, `Connection`, who asked, the attempts and the last failure, the answer (time, reference, `MoreHits`), and for an own search who searched, what and on which day. `RequestOf(…)` holds R10 to R13; `OwnSearch(…)` holds R15; `RecordAttempt`, `Fail(kind)`, `Answer(reference, more, at)` hold R18 to R21; `Covers(particulars)` is R16 |
| `ScreeningKind` | enum (new) | `Provider`, `OwnSearch` |
| `ScreeningStatus` | enum (new) | `Pending`, `Answered` |
| `ScreeningTrigger` | enum (new) | `Submission`, `Repeat`, `Request` |
| `ScreeningFailure` | enum (new) | `Unreachable`, `Timeout`, `Unauthorized`, `Unavailable`, `BadResponse`, `InvalidAnswer` |
| `ScreeningHit` | aggregate (new) | Tenant, record, party, `PublicId`, `Kind`, the connection and the outside id (`null` for an own search), `Status`, its results, its actions, the restriction it set, `RowVersion`. `Match`, `Dismiss`, `Confirm`, `Reopen` hold R25 to R30; `SeenAgain(result, screening)` holds R31 |
| `ScreeningResult` | entity (new), child of a hit | The screening that carried it, and the content as it was given: outside id, kind, name, date of birth, country, list name, detail, score. Written once |
| `ScreeningHitAction` | entity (new), child of a hit | `Action`, who with the kept name (or nobody, R31), when, the note |
| `ScreeningHitKind` | enum (new) | `PoliticallyExposedPerson`, `Sanctions` |
| `ScreeningHitStatus` | enum (new) | `Open`, `NotAMatchProposed`, `NotAMatch`, `Match` |
| `ScreeningHitActionKind` | enum (new) | `Matched`, `Dismissed`, `Confirmed`, `Reopened` |
| `ScreeningSettings` | value object (new) | `Connection`, `ApprovalWaits`, `RepeatDays`. Holds the shape of R6 |
| `Tenant` | aggregate (changed) | Gains `Screening`. `Tenant.Create` gives no connection, `true` and 30; `SetScreening(settings)` |
| `DueDiligenceIndicator` | enum (changed) | Add `PoliticallyExposedPersonMatch` and `SanctionsMatch` |
| `DueDiligenceSubmission`, `DueDiligenceRecord` | changed | A decision takes and keeps `screened` and the two indicators (R39). `Approve(…)` is given whether the record is held (R33, R34) and whether R35 is met; the handler works both out and the aggregate refuses |
| `CustomerRestriction` | — | Unchanged. R36 sets one with `Set(…)` |
| `DueDiligenceParty`, `IdentityVerification` | — | Unchanged |

Invariants:

- A screening keeps a family name and a date of birth. A `Pending` one is of the kind `Provider` and has no answer; an `Answered` provider screening has a time and a reference.
- An own search is `Answered`, has who searched, what and a day, and has no connection and no attempt.
- A party has at most one hit per connection and outside id.
- A hit that is `NotAMatch` has a `Dismissed` action and a later `Confirmed` action by another person.
- A hit has at least one result. Its content is that of the result with the latest screening.
- Only a hit of the kind `Sanctions` names a restriction.
- A Tenant's `RepeatDays` is `null` or 1 to 366.
- The actions depend on the hit, the caller and the time they are given, and on nothing else: no clock, no store.

Domain events:

- None.

Update [domain-model.md](../domain-model.md) in the same change.

---

## 6. Database

### 6.1 Platform (`MyWealthDbV2`)

| Table | Change | Index / FK |
| --- | --- | --- |
| `DueDiligenceScreenings` | add. `Id`, `PublicId`, `TenantId`, `RecordId`, `PartyId`, `Kind int`, `Status int`, `FirstName nvarchar(100) NULL`, `MiddleNames nvarchar(100) NULL`, `FamilyName nvarchar(100)`, `DateOfBirth date`, `SubmissionId`, `Trigger int NULL`, `Connection nvarchar(50) NULL`, `RequestedAt`, `RequestedByUserId NULL`, `RequestedByName nvarchar(200) NULL`, `Attempts int`, `LastAttemptAt NULL`, `LastFailure int NULL`, `AnsweredAt NULL`, `Reference nvarchar(100) NULL`, `MoreHits bit`, `Searched nvarchar(1000) NULL`, `SearchedOn date NULL`. RowVersion + audit | `PublicId` unique. Unique `(TenantId, Id)`. FK `(TenantId, RecordId)` → `DueDiligenceRecords`; `(TenantId, PartyId)` → `DueDiligenceParties`; `(TenantId, SubmissionId)` → `DueDiligenceSubmissions`; `(TenantId, RequestedByUserId)` → `Users`. Index `(Connection, Status, RequestedAt)` for the send step; index `(PartyId, RequestedAt)`. CHECK `Kind` 0 to 1; `Status` 0 to 1; `Trigger` null or 0 to 2; `LastFailure` null or 0 to 5. CHECK a provider row has a connection and a trigger, and no `Searched`; an own search has `Searched`, `SearchedOn` and who, is `Answered`, and has no connection, trigger or attempt. CHECK `AnsweredAt` set exactly when `Status = 1`; `Reference` only when answered |
| `DueDiligenceScreeningHits` | add. `Id`, `PublicId`, `TenantId`, `RecordId`, `PartyId`, `Kind int`, `Connection nvarchar(50) NULL`, `OutsideId nvarchar(100) NULL`, `Status int`, `FirstSeenAt`, `LastSeenAt`, `LatestScreeningId`, `RestrictionId NULL`. RowVersion + audit | `PublicId` unique. Unique `(TenantId, Id)`. Unique filtered `(PartyId, Connection, OutsideId) WHERE OutsideId IS NOT NULL`. FK `(TenantId, RecordId)` → `DueDiligenceRecords`; `(TenantId, PartyId)` → `DueDiligenceParties`; `(TenantId, LatestScreeningId)` → `DueDiligenceScreenings`; `(TenantId, RestrictionId)` → `CustomerRestrictions`. Index `(TenantId, Status, FirstSeenAt)` for the list of R44. CHECK `Kind` 0 to 1; `Status` 0 to 3; `Connection` and `OutsideId` both set or both null; `RestrictionId` only when `Kind = 1` |
| `DueDiligenceScreeningResults` | add. `ScreeningId`, `HitId`, `TenantId`, `OutsideId nvarchar(100) NULL`, `Kind int`, `Name nvarchar(200)`, `DateOfBirth date NULL`, `Country char(2) NULL`, `ListName nvarchar(200)`, `Detail nvarchar(1000) NULL`, `Score int NULL` | PK `(ScreeningId, HitId)`. FK `(TenantId, ScreeningId)` → `DueDiligenceScreenings`; `(TenantId, HitId)` → `DueDiligenceScreeningHits`. Index `(HitId)`. CHECK `Kind` 0 to 1; `Score` null or 0 to 100 |
| `DueDiligenceScreeningHitActions` | add. `Id`, `TenantId`, `HitId`, `Action int`, `ByUserId NULL`, `ByName nvarchar(200) NULL`, `At`, `Note nvarchar(1000) NULL` | FK `(TenantId, HitId)` → `DueDiligenceScreeningHits`; `(TenantId, ByUserId)` → `Users`. Index `(HitId, Id)`. CHECK `Action` 0 to 3; who and the name both set or both null; a row with nobody is a `Reopened` one with a note |
| `ScreeningConnectionStates` | add. `Connection nvarchar(50)`, `LastSucceededAt NULL`, `LastFailedAt NULL`, `LastFailure int NULL` | PK `(Connection)`. Not tenant-scoped: a connection serves every Tenant that names it, as a broker connection does |
| `Tenants` | alter. Add `ScreeningConnection nvarchar(50) NULL`, `ScreeningApprovalWaits bit NOT NULL` with the default 1, `ScreeningRepeatDays int NULL`. Every row that exists gets `simulator`, 1 and 30 | CHECK `ScreeningRepeatDays` null or 1 to 366 |
| `DueDiligenceSubmissions` | alter. Add `ShownScreened bit NULL`, `ShownPoliticallyExposedPersonMatch bit NULL`, `ShownSanctionsMatch bit NULL` | CHECK the three all set or all null, and null unless `Status` is 2 or 3. A decision from before this slice has them null beside the three `Shown` columns of script `0085`, so the two groups are checked apart |
| `DueDiligenceRecords`, `DueDiligenceParties`, `CustomerRestrictions`, the tables of the evidence | none | — |

Every FK is RESTRICT. No Customer gets a screening from the script. A set of names is stored as one `bit` column per name, as in script `0085`.

Script: `database/schema/0086_due_diligence_screening.sql`.

### 6.2 Simulator (`MyWealthSimulatorDb`)

| Script | Content |
| --- | --- |
| `0015_screening.sql` | `ScreeningEntries` (`Id bigint` identity PK, `EntryId nvarchar(100)` unique, `Kind int`, `FirstName nvarchar(100) NULL`, `FamilyName nvarchar(100)`, `DateOfBirth date NULL`, `Country char(2) NULL`, `ListName nvarchar(200)`, `Detail nvarchar(1000) NULL`, `AddedAt`, `RemovedAt NULL`); `ScreeningChecks` (`Id bigint` identity PK, `CheckId nvarchar(100)` unique, `FirstName`, `MiddleNames`, `FamilyName`, `DateOfBirth`, `Reference nvarchar(100)` unique, `Answer nvarchar(max)`, `ReceivedAt`, `SimulatorAt`); `ScreeningSettings` (one row: `Mode int`) |

Update [database-design.md](../database-design.md) in the same change. Do not add EF migrations.

---

## 7. Application use cases

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Port | `IScreeningChecks` (new) | `ScreenAsync(connection, check)` → `Answered(reference, hits, more)` or a failure kind | R18 to R20 |
| Port | `IScreeningConnections` (new) | The configured names, adapters and countries | R5, R6, R7 |
| Service | `SendScreenings(connection)` (new) | — | R18 to R21, R23, R31 |
| Service | `RequestRepeatScreenings` (new) | — | R13, R22 |
| Command | `RequestPartyScreening` (new) | id | R1, R10, R12 |
| Command | `RecordOwnSearch` (new) | id | R1, R10, R15 |
| Command | `MatchScreeningHit`, `DismissScreeningHit`, `ConfirmScreeningHit`, `ReopenScreeningHit` (new) | none | R1, R26 to R30, R36 |
| Query | `GetCustomerScreening`, `GetCustomerScreenings` (new) | item; envelope | R1, R42, R43 |
| Query | `GetScreeningHits` (new) | envelope | R1, R44 |
| Query | `GetScreeningConnections` (new) | envelope | R7 |
| Command | `SubmitDueDiligence` (changed) | none | R11 |
| Command | `ApproveDueDiligence`, `DeclineDueDiligence` (changed) | none | R33 to R35, R39, R40 |
| Query | `GetCustomerDueDiligence`, `GetDueDiligenceSubmissions`, `GetDueDiligenceSubmission` (changed) | their items with the new fields | R38, R39, R41 |
| Query | `GetMyDueDiligence`, `GetCustomers`, `GetCustomerById` | — | Unchanged (R45) |
| Command | `CreateTenant`, `UpdateTenant`; the tenant reads (changed) | as today | R6, R46 |

The use cases are in `src/Application/DueDiligence/`, with the tenant ones in `src/Application/Tenants/`; the feature partitions are `DueDiligence` and `Tenants`. The adapter and the jobs are in `src/Infrastructure/Screening/`.

Where each rule lives:

| Rule | Where |
| --- | --- |
| What a screening keeps, covers (R10, R16) | `DueDiligenceScreening` in Domain |
| Screened (R16) | One reader, `ScreeningReader`, given the current submission, the screenings and the hits of its parties. The staff read, the screening read and the two decision handlers call it |
| The statuses and the actions of a hit, the four-eyes rule, a hit seen again (R25 to R31) | `ScreeningHit` in Domain |
| The permission of a match on a sanctions list (R1) | The match handler, from the caller and the kind of the hit, after the hit was found in the caller's scope |
| The restriction of a match (R36) | The match handler, with the service `CustomerRestrictions` of KY3, in the transaction of the action |
| What holds an approval, and R35 (R33 to R35, R40) | The approve handler, with `ScreeningReader`, in the order of R40 |
| Who reads what of `screening` and of the indicators (R38, R41) | The readers ask the current user for `due-diligence.screen` |
| The answer that can be stored (R20) | The service, before anything is written; the adapter maps the wire shape and reports `BadResponse` for what it cannot read |
| No name in a log (R57) | The adapter and the service log ids and failure kinds; the commands are classes whose `ToString()` prints no value |

---

## 8. API

Under `/users/customers/{customerId}/due-diligence`; the table leaves that prefix out.

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| GET | `/screening` | `due-diligence.screen` | 200 item (R42) | 401 / 403 / 404 |
| GET | `/screenings` | the same | 200 envelope (R43) | 401 / 403 / 404 |
| POST | `/parties/{partyId}/screenings` | the same | 201 `{ id }` (R15) | 400 / 401 / 403 / 404 / 409 |
| POST | `/parties/{partyId}/screenings/request` | the same | 201 `{ id }` (R12) | 400 / 401 / 403 / 404 / 409 |
| POST | `/hits/{hitId}/match` | the same; for a `Sanctions` hit also `customers.restrict` | 204 (R26, R36) | 400 / 401 / 403 / 404 / 409 |
| POST | `/hits/{hitId}/dismiss` | `due-diligence.screen` | 204 (R27) | 400 / 401 / 403 / 404 / 409 |
| POST | `/hits/{hitId}/confirm` | the same | 204 (R28) | 400 / 401 / 403 / 404 / 409 |
| POST | `/hits/{hitId}/reopen` | the same | 204 (R29) | 400 / 401 / 403 / 404 / 409 |

Elsewhere:

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| GET | `/screening-hits` | `due-diligence.screen` | 200 envelope (R44) | 400 / 401 / 403 |
| GET | `/screening-connections` | `tenants.manage` | 200 envelope (R7) | 401 / 403 |

Changed:

| Method | Route | Change |
| --- | --- | --- |
| GET | `/users/customers/{customerId}/due-diligence` | `screening`; two more names in `indicators`; `screened` on each decision (R38, R39, R41) |
| GET | `…/due-diligence/submissions`, `…/submissions/{number}` | `screened` and the indicators on each decision (R39) |
| POST | `…/due-diligence/submit` | Also asks for the screenings (R11). The answer does not change |
| POST | `…/due-diligence/approve` | 400 `due_diligence_not_screened` (R33, R34); one more case of `errors.Level` (R35) |
| POST, PUT, GET | `/tenants`, `/tenants/{id}`, `/tenants/by-code/{code}` | `screening` (R6, R46) |
| GET | `/users/me/due-diligence`, `/users/customers`, `/users/customers/{id}` | None (R45) |

List envelope: `{ items, page, pageSize, totalCount }`; page default 1, pageSize default 20, max 100.

Both BFFs proxy the prefix `/users` already, so the routes under a Customer need no allow-list change; `webapi` answers 403 to a Customer and to an Adviser. `/screening-hits` is a new prefix: the Adviser Portal BFF gets it with the portal spec that first calls it (§9), [adviser-portal-due-diligence-screening.md](../adviser-portal/adviser-portal-due-diligence-screening.md) ("Server part" S1; accepted 2026-12-17). `/screening-connections` is called by the Back Office, which calls `webapi` itself.

Simulator, control port: `GET /control/screening`, `GET|POST /control/screening/entries`, `POST /control/screening/entries/{id}/remove`, `GET /control/screening/checks`, `POST /control/screening/mode`. Party port: `POST /party/screening/checks` (§4.8).

### 8.1 Bodies

The `screening` object of the staff read, for a TenantAdmin, after the hit of §1.1 was dismissed and before it is confirmed:

```json
{
  "screening": {
    "state": "Answered",
    "approvalWaits": true,
    "screened": false,
    "hitsToDecide": 1,
    "matches": []
  }
}
```

The same read by Adviser A has `{ "state": "Answered", "approvalWaits": true }`.

The screening read, `GET …/due-diligence/screening`:

```json
{
  "provider": { "connection": "simulator", "country": "NZ", "countryName": "New Zealand" },
  "approvalWaits": true,
  "repeatDays": 30,
  "screened": false,
  "parties": [
    {
      "id": "0b9f…8d90",
      "screened": false,
      "covering": { "…": "a screening item" },
      "pending": null,
      "hits": [ { "…": "a hit item" } ]
    }
  ]
}
```

A screening item:

```json
{
  "id": "<publicId>",
  "party": "0b9f…8d90",
  "kind": "Provider",
  "status": "Answered",
  "trigger": "Submission",
  "screened": { "firstName": "Sam", "middleNames": null, "familyName": "Rivers", "dateOfBirth": "1990-08-12" },
  "submission": 1,
  "coversParticulars": true,
  "connection": "simulator",
  "requestedAt": "2026-12-16T03:00:00Z",
  "requestedBy": null,
  "attempts": 1,
  "lastAttemptAt": "2026-12-16T03:00:40Z",
  "lastFailure": null,
  "answeredAt": "2026-12-16T03:00:41Z",
  "reference": "5f0c…-SC14",
  "moreHits": false,
  "searched": null,
  "searchedOn": null,
  "searchedBy": null,
  "hits": ["<hit publicId>"]
}
```

In the list of R43 `hits` is replaced by `results`, each `{ "hit", "kind", "name", "dateOfBirth", "country", "listName", "detail", "score" }`: what that answer carried.

A hit item:

```json
{
  "id": "<publicId>",
  "party": "0b9f…8d90",
  "kind": "PoliticallyExposedPerson",
  "source": "Provider",
  "name": "Sam Rivers",
  "dateOfBirth": "1961-05-02",
  "country": null,
  "countryName": null,
  "listName": "Sample list of prominent public functions",
  "detail": "Sample entry: a former deputy minister.",
  "score": 40,
  "status": "NotAMatchProposed",
  "firstSeenAt": "2026-12-16T03:00:41Z",
  "lastSeenAt": "2026-12-16T03:00:41Z",
  "inLatestAnswer": true,
  "restriction": null,
  "actions": [
    { "action": "Dismissed", "by": { "id": "<user publicId>", "name": "Taylor Admin" }, "at": "2026-12-17T01:05:00Z",
      "note": "Born 1961, our customer 1990. The passport we saw agrees with 1990." }
  ],
  "rowVersion": "<base64>"
}
```

`source` is `Provider` or `OwnSearch`. `inLatestAnswer` is `false` when the party's latest answered provider screening on the hit's connection did not return it; for a hit of an own search it is `null`. `restriction` is `null` or the id of the restriction the match set.

An own search, `POST …/parties/{partyId}/screenings`:

```json
{
  "searched": "Web search of the full name with \"minister\", \"sanctions\" and \"court\"; the consolidated list of the United Nations Security Council.",
  "searchedOn": "2026-12-17",
  "hits": [],
  "rowVersion": "<base64 of the record>"
}
```

A request: `{ "rowVersion": "<base64 of the record>" }`. A match, a dismissal and a reopening: `{ "note": "…", "rowVersion": "<base64 of the hit>" }`; a confirmation may leave `note` out.

One item of `GET /screening-hits` is a hit item without `actions` and with:

```json
{ "customer": { "id": "<user publicId>", "name": "Sam Rivers" } }
```

The tenant item gains:

```json
{ "screening": { "connection": "simulator", "approvalWaits": true, "repeatDays": 30, "country": "NZ", "countryName": "New Zealand" } }
```

A tenant write sends the first three.

The wire shape of a check is in R49 and §1.1.

### 8.2 Errors

| Case | Answer |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| A SystemAdmin, an Adviser or a Customer on a route that takes `due-diligence.screen`; anyone but a SystemAdmin on `GET /screening-connections` | 403 |
| A match of a `Sanctions` hit by a caller without `customers.restrict` | 403 |
| A caller of a disabled Tenant | 403 |
| A Customer of another Tenant; an id that is not a Customer; an unknown id; a party, a screening or a hit of another Customer | 404, not 403 |
| A request or an own search for a party with no family name or no date of birth | 400 `errors.Party` |
| A request while the Tenant has no connection that `webapi` knows; while a screening of the same particulars waits | 400 `errors.Screening` |
| An own search without `searched`, with a wrong day, or with a wrong entry in `hits` | 400 `errors.Searched` / `errors.SearchedOn` / `errors.Hits` |
| `rowVersion` missing | 400 `errors.RowVersion` |
| A stale `rowVersion`, of the record or of the hit | 409 `stale_row_version` |
| An action on a hit that is not in a "From" status | 400 `errors.Status` |
| A confirmation by the person who dismissed | 400 `errors.Status` |
| A note that is required and missing, or longer than 1,000 characters | 400 `errors.Note` |
| An unknown name in `status` or `kind` of `GET /screening-hits` | 400 `errors.Status` / `errors.Kind` |
| Approve while a hit is not decided, or, with `approvalWaits`, while a party has no screening that covers it | 400 `due_diligence_not_screened` |
| Approve at `Standard`, or at `Enhanced` without the circumstance `PoliticallyExposedPerson`, while a party has a match of that kind | 400 `errors.Level` |
| `screening` of a wrong shape, or with an unknown connection, on a tenant write | 400 `errors.Screening` |
| Any field a rule does not name | 400 |

One problem code is new in the registry of [api-design.md](../api-design.md) §4.2:

| `code` | Status | Meaning | Extra fields |
| --- | --- | --- | --- |
| `due_diligence_not_screened` | 400 | The record cannot be approved yet: a screening answer is missing, or a hit is not decided. The detail names no hit. | — |

Only a caller who decides reaches the route that returns it.

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these rules.

---

## 9. UI

None in this slice. The pages are a portal spec in `adviser-portal/`, which this spec does not write, [adviser-portal-due-diligence-screening.md](../adviser-portal/adviser-portal-due-diligence-screening.md) (accepted and landed 2026-12-17), and a Back Office spec for the setting of a Tenant and the list of connections, [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) (accepted and landed 2026-12-18). What the first has to cover: the state of the screening on the tab Due diligence, for an Adviser and for a TenantAdmin; the screenings and the hits of a party, with what was screened and what came back; the four actions on a hit, with the note and the sentence of the four-eyes rule; the form of an own search; "Ask again"; the list of the hits that wait, with a count beside "Waiting for someone"; the message of `due_diligence_not_screened` and of R35 on the decision card; and the two indicators. It also adds the prefix `/screening-hits` to the Adviser Portal BFF. The Customer Portal has no change (R45).

Since that spec landed (2026-12-17), a holder of the compliance permissions decides a hit on the Screening page of its Customer, asks for a screening again, records an own search, and finds the hits that wait in the list Screening hits and its count; the decision card says what holds an approval before it is sent; and the tab says to everyone whether an answer is there.

### 9.1 Seeds, fixtures and hosting

- **The script** runs with the schema applicator on the next start of `webapi` or `worker`. Every Tenant gets `simulator`, "approval waits" and 30 days. No screening is written. On the next run of `screening-repeat`, every approved record of a Tenant whose connection the `worker` knows is due, and is asked for once.
- **AppHost.** `webapi` gets `ScreeningConnections__simulator__Adapter=Simulator` and `ScreeningConnections__simulator__Country=NZ`; `worker` gets the same plus `BaseUrl`, the simulator's `party` endpoint, and `ApiKey`, the parameter `simulator-party-api-key`; the resource `seed-rich` gets what `webapi` gets. `worker` does not wait for `simulator` (ADR 0021 rule 15). The simulator's Development settings list two standing entries, both invented: one of each kind, with a family name that no seeded Customer has.
- **TestAppHost.** No connection is configured; functional tests replace `IScreeningChecks` and `IScreeningConnections` with in-memory fakes (ADR 0021 rule 19), and `tests/Simulator.Tests` uses the simulator's test database.
- **VPS** ([deployment.md](../deployment.md) §5): `.env` keys `ScreeningConnections__simulator__Adapter` and `ScreeningConnections__simulator__Country` for `webapi` and `worker`; `ScreeningConnections__simulator__BaseUrl=http://simulator:8082`, `ScreeningConnections__simulator__ApiKey` (the party key) and optional `ScreeningConnections__simulator__PollMinutes` for `worker`. With the simulator's compose profile off, the `worker` reports its sends as failed and every screening waits.
- **`TestSeed` and the demo tenant.** Each demo firm and the demo tenant get the connection `simulator` when `webapi` has it configured, as the demo tenant gets its broker connection, with "approval waits" and 30 days. The Customer of each demo firm, whose record `TestSeed` approves, gets one own search by the firm's TenantAdmin with no hit, so that the data reads true. Idempotent on the Customer having a screening.
- **The rich seed.** `webapi --seed-rich` approves through the commands, and no `worker` answers during a seed. So before each approval the demo TenantAdmin records an own search for the Customer party, with the text `Sample data: an invented search of invented lists.` and no hit. Among the Customers without a Custodial account, as far as the scale has such Customers: one whose submitted record has an own search with a hit that is `Open`; one with a hit that is `NotAMatchProposed`; one with a hit that the two demo TenantAdmins made `NotAMatch`, approved after it. Among the approved ones: one with a `PoliticallyExposedPerson` hit marked as a match and a second submission at the enhanced level with that circumstance, approved; and one with a `Sanctions` hit marked as a match, which sets the restriction that due-diligence-decision §9.1 gives to one Customer. `simulator --seed-rich` adds three invented entries; one has the legal name of a rich-seed Customer and another date of birth, so that the first answer of the provider for that Customer carries a hit to dismiss. Every person, list and entry is invented (roadmap P12).
- **A database the rich seed has already run on.** The top-up run (rich-demo-seed R4) gives each rich-seed Customer with an approved record and no screening an own search with no hit, once: it writes nothing when any rich-seed Customer has a screening.
- **Functional fixtures.** One helper, `DueDiligenceFixture.ScreenAsync`, gives each party of a Customer's current submission an answered own search with no hit, straight in the database through the Domain types. The shared helper that approves over HTTP calls it before the approval; `DueDiligenceFixture.ApproveAsync`, which writes an approved record straight in the database, is unchanged. No setting of a host turns R33 or R34 off; a test that wants an approval before the answer sets its Tenant's `approvalWaits` to `false`.
- **`webapi --seed-demo` and the smoke data.** The demo tenant gets its connection as above. The smoke account is External, and no record of it is approved.
- No new AppHost resource and no new secret: the party key is the simulator's.

---

## 10. Tests

Suggested layout; the tests are the executable form of §4. The feature partitions are `DueDiligence` and `Tenants`.

| Project | Where | Assert |
| --- | --- | --- |
| Domain.UnitTests | `DueDiligence/DueDiligenceScreeningTests` | R9, R10, R15, R16: a request and an own search keep the name and the date of birth; one without a family name or a date of birth refused; an attempt, a failure and an answer; an answer twice; `Covers` when one name field differs, when the date differs, when a middle name is missing on both sides, and for a `Pending` screening |
| Domain.UnitTests | `DueDiligence/ScreeningHitTests` | R24 to R31: each action from each status; a confirmation by the person who dismissed refused; the actions kept in order with the names of that moment; a result with the same content and particulars keeps the status from each of the four; one with another detail, another name on the list, or other screened particulars reopens with its note and no person; another score reopens nothing; a second result changes the content the hit shows |
| Domain.UnitTests | `Entities/TenantScreeningSettingsTests` | R6: the starting values; `repeatDays` 0, 1, 366, 367 and `null` |
| Application.UnitTests | `DueDiligence/RecordOwnSearchValidatorTests`, the validators of the four actions, `ScreeningReaderTests`, `StorableAnswerTests` | Each 400 of §8.2 at its field with its message; no message holds a text that was sent. R16: screened with no screening, a `Pending` one, a covering one, a covering one with an `Open` hit, with a proposed one, with a decided one. R20: each thing outside the shape gives `InvalidAnswer`; 50 and 51 hits; a text that is cut |
| Application.UnitTests | `Common/Security/RolePermissionsTests` (extended); `DueDiligence/SanctionsMatchPermissionTests` | R1: the TenantAdmin holds `due-diligence.screen` and no other role does. The check of the match handler, given a caller who holds it and not `customers.restrict`: refused for a `Sanctions` hit, passed for the other kind. No role is such a caller today, so this is proved below HTTP |
| Application.FunctionalTests | `DueDiligence/ScreeningRequestTests` | R11, R12, R14: a submit writes one `Pending` screening for the party, none when one covers, none when one waits, none for a Tenant with no connection; a return leaves it; a request by a TenantAdmin, refused with no connection and while one waits; an Adviser, a SystemAdmin and a Customer → 403; no Bearer → 401 not 302; the two-tenant fixture → 404 and nothing written |
| Application.FunctionalTests | `DueDiligence/ScreeningSendTests` (the port replaced by a fake) | R18 to R21, R23: what the fake was sent, field for field, and nothing else; an answer with no hit, with two; each failure leaves the screening `Pending` with its kind and sends the same check id next time; an answer that cannot be stored stores nothing; a disabled Tenant's first send is not made; one failure does not stop the next screening; the state of the connection after a success and a failure |
| Application.FunctionalTests | `DueDiligence/OwnSearchTests` | R15, R16: with no hit the party is screened; with two entries two `Open` hits; a stale row version → 409; after a change of the family name the party is not screened; the two-tenant fixture → 404 |
| Application.FunctionalTests | `DueDiligence/ScreeningHitDecisionTests` | R26 to R30: match by one person; dismiss, then a confirmation by the same person → 400 and by another → 204; reopen from each status; a stale row version → 409; a hit of another Customer → 404; an action while the record is submitted is accepted and does not change the record's row version |
| Application.FunctionalTests | `DueDiligence/ScreeningRepeatTests` | R13, R22, R31: a party due and not due at the edge of `repeatDays`; never screened; a Tenant with `repeatDays` `null`, with no connection, disabled; a Disabled Customer; a record with no approval; the approved particulars are screened while a change waits; a second run writes nothing; a repeat answer with the same entry keeps `NotAMatch`, and one with another detail reopens the hit |
| Application.FunctionalTests | `DueDiligence/ScreeningApprovalTests` | R33 to R35, R39, R40: approve with an `Open` hit and with a proposed one → 400 `due_diligence_not_screened`, also with `approvalWaits` `false`; with no answer → 400 when it is `true` and 204 when it is `false`, and the decision keeps `screened` `false`; after an own search → 204; a `PoliticallyExposedPerson` match with a standard submission, and with an enhanced one without the circumstance → 400 `errors.Level`; with it → 204; a record in preparation answers `errors.Status` before the hold; decline and return are not held; a later hit leaves the kept values of a decision |
| Application.FunctionalTests | `DueDiligence/SanctionsMatchTests` | R36, R37: a match sets a restriction with its reason and the hit names it; a Customer already restricted gets no second; a receipt goes to suspense and a withdrawal is requested and approved as today; a reopening lifts nothing; a match of the other kind restricts nobody; a Custodial account of an approved Customer with a later `Open` hit still takes a receipt |
| Application.FunctionalTests | `DueDiligence/ScreeningReadsTests`, `GetScreeningHitsTests` | R38, R41 to R44: `state` in its three values; an Adviser reads `state` and `approvalWaits` and none of the rest, and no new indicator; a TenantAdmin reads all; the screening read with a covering and a pending screening; the results of an answer as they were after a later answer; the list of the firm with each filter, oldest first, in the caller's Tenant only |
| Application.FunctionalTests | `DueDiligence/GetMyDueDiligenceTests` (extended), `DueDiligencePrivacyTests` (extended) | R45, R56, R57: the Customer's item and the Customer item hold nothing of this spec for a record with a hit and a match; after each write that succeeds, one of each that fails and a run of the send with a hit, no captured log line holds a screened name, a date of birth, the content of a hit, a search text or a note; no outbox row was written |
| Application.FunctionalTests | `Tenants/TenantScreeningSettingsTests` | R6, R7, R46: create without the field; create and update with it; update without it; each wrong shape; an unknown connection; the item with the country; `GET /screening-connections` for a SystemAdmin, 403 for the others |
| Application.FunctionalTests | `RichSeed/` (extended), `ShowcaseSeed/` (the full run only) | §9.1: every approved rich-seed Customer has a screening that covers; the hits in each status; the top-up run adds the own searches once |
| Infrastructure.IntegrationTests | All of it (the change touches `database/schema/`); `AppliedSchema/DueDiligenceScreeningSchemaTests`, `Screening/SimulatorScreeningChecksTests`, `AppliedSchema/ScreeningSyncJobTests` | The new tables, keys and CHECKs; the tenant composite keys; two hits of one party with one outside id refused; an own search with a connection refused; the values the script gave the Tenants it met. The adapter against canned responses of the wire shape of R49: the request it sends, each failure kind by status and by timeout, a body it cannot read. One job per connection on the queue `screening`, the lock of a run, the removal of a job whose connection is gone, and `screening-repeat` registered once |
| Simulator.Tests | `Screening/` | R47 to R55: add, list and remove an entry; the match rule with case and spaces, with and without a first name; the three scores; the order and the limit of 50 with `more`; the same check twice after the lists changed; the same id with another body → 409; the mode; 401 without the key before the mode; a reset; the standing entries; the log actions |

No portal test: no page changes. The new functional fixtures are `[Parallelizable]`.

The shared helper that approves over HTTP changes by one call (§9.1). The commit that adds R33 and R34 therefore runs the partitions of every fixture that approves; in practice that is the full suite, as for the gate of KY3.

---

## 11. Locked in this spec

No new ADR. [ADR 0021](../adr/0021-outside-parties-behind-ports.md) applies as written: rule 1 (the port `IScreeningChecks`), 2 and 3 (the simulator is an adapter, chosen by the Tenant's connection), 4 (no call to the provider in a request), 7 (the answer is stored before it is used), 12 and 13 (the check is sent by the `worker`, idempotent on the screening's PublicId), 15 and 16 (a missing provider is a normal state, and the failure is stored), 17 and 18 (the connection's own key, on the internal network), 19 (fakes in the tests). Rules 5, 6, 8 to 11 and 14 speak of a feed and of Transactions; a check has neither (R21). Its Amendments gain one dated line that names the port, as for the custodian's. [ADR 0013](../adr/0013-roles-authorization-single-user-table.md) keeps its decision; the permission is a row of the role permission table in [api-design.md](../api-design.md) §3.1.

| Item | Lock |
| --- | --- |
| Party role | Screening provider; port `IScreeningChecks`, one check per call; adapter `SimulatorScreeningChecks` |
| Connection | `ScreeningConnections:{name}` with an adapter and a country; the secret on `worker` only; a Tenant names one or none |
| What is sent | A check id, the three name fields and the date of birth |
| A screening | Of a party; `Provider` or `OwnSearch`; `Pending` or `Answered`; it keeps what it screened |
| When | On submit, on the repeat for approved records, on a person's request |
| Screened | A screening covers the party's name and date of birth, and no hit of it waits for a decision |
| A hit | Of a party; `PoliticallyExposedPerson` or `Sanctions`; one per outside id; decided once, and again only when the entry or the screened particulars changed |
| Deciding | A match by one person; not a match by two; a reopening by one |
| What holds an approval | A hit that is not decided, always; a missing answer, by the Tenant's setting |
| A match | `PoliticallyExposedPerson`: the level `Enhanced` with that circumstance. `Sanctions`: a restriction. Nothing else |
| Readers | The TenantAdmin, with `due-diligence.screen`. An Adviser: whether an answer is there. The Customer: nothing |
| Tenant settings | `connection`, `approvalWaits` (starts `true`), `repeatDays` (starts 30); written by a SystemAdmin |
| Jobs | `screening-sync:{connection}` and `screening-repeat`, queue `screening` |
| Scripts | `0086_due_diligence_screening.sql`; simulator `0015_screening.sql` |
| Problem code | `due_diligence_not_screened` |
| Events, pages, a list on the platform | None |

### What was read for this spec

Read on 2026-12-14 from local copies (roadmap §11, S3, S17, S18, S21, S22, S23): of the Anti-Money Laundering and Countering Financing of Terrorism Act 2009 as at 1 July 2026, the definition of politically exposed person in section 5(1), and sections 22(1) and (2), 25, 26, 31, 34 and 35; of the Department of Internal Affairs' "Guidance: Enhanced Customer Due Diligence", version 2.0, Part 6, paragraphs 153 to 160, again; of the Privacy Act 2020 as at 8 October 2026, section 11 as far as its subsection (5)(a) and information privacy principles 11 and 12; of the Russia Sanctions Act 2022 as at 5 April 2025, section 15 and the first two subsections of section 16; of the user guide of the annual report, question 7.2; of the bill of the roadmap's S21, the general policy statement, the definitions of clause 6 that name sanctions, and the explanatory note on clauses 28 to 30. The platform records; the firm decides what its own programme needs (roadmap P1).

| What this spec does | What was read |
| --- | --- |
| A provider is offered and is not required; a firm without one records its own search (R6, R15) | Section 26(1): "take reasonable steps according to the level of risk involved to determine whether the customer or any beneficial owner is a politically exposed person". The guidance, paragraph 156: where the risk is low "the extent of the required procedures, polices and controls to identify PEPs can be minimal"; for others "internet/media searches and publicly available reports"; with larger businesses "the services of a third-party provider and commercially available databases should be considered" |
| The approval may come before the answer, by a setting (R34) | Section 26(1): the steps are taken "as soon as practicable after establishing a business relationship". The starting value, "approval waits", is stricter than the Act and is the roadmap's recommendation |
| The platform does not say who is a politically exposed person (R8, R32) | Section 5(1): an individual who holds, or held in the preceding 12 months, a prominent public function "in any overseas country"; an immediate family member; and, "having regard to information that is public or readily available", a person known to have joint beneficial ownership or another close relationship. A provider's list is wider: it holds domestic functions and functions held longer ago. Whether an entry is the Act's person is a person's judgment |
| One kind of hit for the person, the family and the associates (R24) | The same definition, paragraphs (a) to (c): all three are a politically exposed person. The guidance, paragraph 153, calls the last two "RCA" |
| A match needs the enhanced level, an approval of its own and a verified source (R35) | Section 22(2)(a): enhanced due diligence "in accordance with section 26" for a customer the firm "has determined is a politically exposed person". Section 26(2): "senior management approval for continuing the business relationship", and information about "the source of wealth or funds" with "reasonable steps to verify" it. The guidance, paragraph 158 |
| Nothing stops for an approved Customer when a later screening brings a match (R37) | Section 26(2)(a) asks for an approval to continue; it does not end the relationship. The guidance, paragraph 159: for a higher risk "ongoing media monitoring or increase transaction monitoring", which are KY7 and KY10 |
| A repeat, with an interval the firm sets (R13) | Section 31(4)(b): the firm must "regularly review any customer information obtained under sections 15, 17, 19, 21, 23, 25, 26, 27, 29, and 30"; section 31(3): having regard to the type of due diligence and the level of risk. The Act names no interval |
| A match on a sanctions list restricts and does no more (R36) | The roadmap's §2, "Sanctions": no duty to screen customers against a list is named in what was read. The Russia Sanctions Act 2022, section 15: a duty holder that suspects on reasonable grounds that assets it holds are those of a designated person reports it to the Commissioner "as soon as practicable … (but no later than 3 working days afterwards)"; section 16 protects the report. The platform sends no report (roadmap §7) |
| What is sent, and the country of the connection (R5, R18, R46) | Privacy Act, principle 12(1): personal information is disclosed to a foreign person or entity only on one of six grounds, among them that the receiver is subject to comparable safeguards or bound by an agreement to them. Section 11: information that a provider holds "for or on behalf of" the firm, for "processing", is treated as held by the firm, and sending it is then not a disclosure, unless the provider uses it for its own purposes. Which of the two holds is in the firm's contract; the platform shows where the provider is |
| A provider is not an agent that conducts due diligence (R4) | Sections 34 and 35 let a firm rely on an agent to conduct due diligence procedures. A provider that answers a question conducts none: the firm takes the steps of section 26 and decides |
| A Customer reads nothing of it (R45) | The roadmap's P8. Section 16 of the Russia Sanctions Act protects a report and what would disclose that one exists, and section 46 of the Act, as the earlier specs read it, limits who is told of one; a page that shows a hit would tell the person it is about |
| The count the annual report asks for (§2, out) | The user guide, question 7.2: "How many customers … are classified as politically exposed persons (PEP)?", with customers "beneficially owned, controlled by, or for the benefit of a PEP" included. KY11 counts it from the matches and the circumstance |

Not read for this spec: the Terrorism Suppression Act 2002 past the headings the roadmap read; the United Nations sanctions regulations that the bill names; the Russia Sanctions Regulations 2022; the supervisor's programme guidance on the screening of customers; the guidance on identifying a politically exposed person that the beneficial ownership guidance cites, which is not held locally; principles 1, 3, 5 and 9 of the Privacy Act again. Not checked: whether a rule made under section 156B adds to section 26 or to section 31(4); whether a later version of the Acts or of the guidance exists; where the bill stands. The legislation site refuses a fetch, so these need a person.

The bill, if it passes as introduced, makes "specified sanctions", the laws that freeze the assets of a person designated under a resolution of the United Nations Security Council or forbid making funds available to one, a part of every firm's risk assessment and programme. Its explanatory note says that the definition of a suspicious activity would then include the case where a firm "has implemented a specified sanction against a person" (clause 28). The word "screening" is not in the bill. The kind `Sanctions`, R36 and point 14 are read again then.

### Points confirmed

Each point states the recommendation, written into the rules above, and the alternative. All twenty-five were confirmed as recommended on 2026-12-14.

1. **A screening is one call, and its response is the answer** (R18 to R21; the roadmap's "an answer that arrives after the request"). Recommended. The `worker` sends a check and stores what comes back; a repeat is a new check. It needs no feed, no cursor and no change of ADR 0021. Alternative: the party is registered once at the provider, and the platform pulls the changes of its lists with a cursor, as it pulls a bank statement; it is what some real providers sell, and it is a second port when a real adapter needs it.
2. **What is sent is the name and the date of birth, and nothing else** (R18; the item's "Also decide"; roadmap P5). Recommended. Alternative: also the country of the address, which lets a provider leave out namesakes of other countries, and tells it where a person lives.
3. **A connection says the country of its provider, and the firm reads it** (R5, R46; the item's "Also decide": Privacy Act principle 12). Recommended: the platform cannot know a provider's contract, so it shows the one fact it can hold, and a SystemAdmin gives a firm a connection knowing it. Alternative: nothing in the model, and the question stays in the firm's contract alone; or a field on the Tenant in which the firm states its ground under principle 12.
4. **A Tenant names its connection or none, and a firm with none records its own search** (R6, R15; roadmap Q10). Recommended, as Q10. An own search is also the way through when a provider is down.
5. **A party is screened on submit, on the repeat and on a person's request** (R11 to R13; the item's "What"). Recommended: the submit is when the firm is about to decide. Alternative: on the first save of a name and a date of birth, which sends the names of people who may never become Customers.
6. **No second check while one covers the party** (R11). Recommended: a record that is returned and submitted again with the same name is not asked about twice; a real provider may charge for each check. Alternative: every submit asks.
7. **The repeat is a setting of the Tenant in days, starts at 30, and is for approved records of Customers who are not Disabled** (R13, R14; the item's "Also decide"; roadmap P10). Recommended. The Act names no interval. The repeat screens the approved particulars. Alternatives: a daily repeat; an interval per risk rating, which KY7's settings may bring; every record, approved or not.
8. **A hit belongs to the party and is decided once** (R24, R31). Recommended. A repeat that returns the same entry for the same name and date of birth does not ask a person again; a changed entry or changed particulars do. Without this a firm with one common name among its Customers confirms the same dismissal every month. Alternative: hits belong to a screening, and every answer is decided anew.
9. **Two kinds of hit** (R24; the item's "What"). Recommended: the two lists the roadmap names. A family member or a close associate is of the kind `PoliticallyExposedPerson`, as in the Act. Alternative: a third kind, `Other`, for adverse media and for the watch lists a real provider also returns; an answer with a kind the platform does not know is refused today (R20).
10. **A match takes one person, and not a match takes two** (R26 to R29; roadmap P7). Recommended. P7 asks for a second person on "not a match", which is the decision that lets a Customer through. A match is the cautious decision and must be quick: on a sanctions list it stops money coming in. A reopening takes one person, because it only holds things again. Alternative: both decisions take two people, as the words of the item can also be read; a sanctions match then restricts nobody until a second TenantAdmin has looked.
11. **A hit that is not decided always holds an approval; a missing answer holds it by the Tenant's setting, which starts as "waits"** (R33, R34; the item's "Also decide"). Recommended: the roadmap's recommendation for the missing answer, and one rule more. The setting is about an answer that is not there. A hit that is there and that nobody looked at is another matter: with it out of the setting, a reopening is safe for one person (point 10). Alternatives: the setting governs both, so a firm that does not wait may approve over an open hit; or no setting, and every approval waits.
12. **An own search is the statement of one person** (R15). Recommended: as a verification is. The four-eyes rule covers the dismissal of a hit that exists; a search that found nothing has no hit to dismiss. Alternative: an own search with no hit counts only once a second person has confirmed it.
13. **A match as a politically exposed person needs the level `Enhanced` and the circumstance** (R35; the item's "What"; due-diligence-enhanced point 3). Recommended: section 22(2) asks for the enhanced level, and the circumstance on the record is what KY11 counts. Alternatives: the level only; or only the indicator, and the firm is left to act on it.
14. **A match on a sanctions list sets a restriction at once, and the platform does no more** (R36; the item's "What"; roadmap Q4). Recommended, as the item says. The restriction keeps the way out open, so a withdrawal for such a Customer is refused by nothing but the second person who must approve it. Alternative: a match also holds every withdrawal, transfer out and sell order of the Customer until a TenantAdmin releases it. That is a freeze, a second kind of restriction, which KY3 left out by decision (due-diligence-decision §2); it is the one alternative here that changes an accepted rule of another spec.
15. **A match on a sanctions list does not refuse the approval of the record** (R33, R36). Recommended: the restriction already keeps a Custodial account shut, and a person decides the rest (roadmap P1). Alternative: an approval is refused while a party has such a match.
16. **Hits are read by the TenantAdmin only, with one new permission, and their reads are not recorded** (R1, R2, R41; roadmap Q9). Recommended, as Q9. An Adviser reads whether an answer is there, so that they know what their submitted record waits for. Its cost: a firm with one TenantAdmin can mark a match and cannot dismiss a hit. Alternatives: the Adviser of the Customer reads the hits and may propose "not a match", which a TenantAdmin confirms; or each read of a hit is recorded, as each read of a copy is.
17. **Nothing stops for an approved Customer when a later screening brings a hit** (R37; roadmap Q4). Recommended, as Q4: the hit is on a list and a person decides. Alternative: a hit that is not decided after a number of days restricts the Customer by itself.
18. **One list of hits for the firm, and the Customer item does not change** (R44, R45). Recommended: the unit of work is the hit, and the second person looks for what a colleague proposed. It is a new prefix on the BFF, which the portal spec adds. Alternative: a count and a filter on the Customer list, as KY3 did for the records that wait.
19. **The settings are written by a SystemAdmin with the Tenant, and every Tenant that exists gets `simulator`, "approval waits" and 30** (R6, §9.1; custodial-roadmap D19). Recommended: no route, no page and no permission, as for the risk ratings. Its cost is in §9: until the pages land, an approval on a host whose provider is down waits for an own search over the API. Alternatives: a TenantAdmin writes them; or the Tenants that exist start with `approvalWaits` `false`, and a firm turns it on when the pages are there.
20. **A decision keeps whether the record was screened, and the two indicators** (R39; roadmap P4). Recommended: with `approvalWaits` `false` it is the record that the firm approved before the answer.
21. **The simulator's provider: lists the operator fills, a match by name, a score by the date of birth, a mode** (R47 to R55). Recommended: enough to show no hit, a namesake to dismiss, a match, and a provider that is down. It holds invented people only. Alternative: a fuzzy match on names, which a test tool does not need.
22. **The seeds and the fixtures** (§9.1; roadmap P12). Recommended: `TestSeed` and the rich seed record own searches, the rich seed shows a hit in each status and both matches, and one helper keeps the approval tests of the earlier specs as they are. Alternative: the seeds leave `approvalWaits` off and show no hit.
23. **No page in this slice, and a portal spec next** (§9). Recommended, as every server slice before. Alternative: one spec for the server and the pages.
24. **The names** (§5, §8). Recommended: `screening`, `screened`, `hit`, `OwnSearch`, `NotAMatchProposed`, `approvalWaits`, `repeatDays`; the routes `…/due-diligence/screening`, `…/screenings`, `…/hits/{hitId}/…` and `/screening-hits`; the permission `due-diligence.screen`; the code `due_diligence_not_screened`; the file `due-diligence-screening.md` beside its four siblings.
25. **A screening that waits is not cancelled and is not given up** (§2, R19). Recommended: it waits for its provider, as an order waits for a broker, and an own search lets the approval through meanwhile. Alternative: a TenantAdmin cancels one, or it fails for good after a number of attempts.

Five glossary terms are new, in [glossary.md](../glossary.md): **Screening**, **Screening provider**, **Screening connection**, **Hit (of a screening)** and **Own search**.

### Found while writing

- **The roadmap says that ADR 0021 needs no change, and no rule changes.** The ADR's rule 14 says that an outcome comes back as a signal and not from the response of the outgoing call. It speaks of the Transaction of an instruction. A check is a question, and its response is its answer (R21). The ADR gains the dated line that names the port, as it did for the custodian's ports (§13).
- **The starting value is stricter than the Act.** The Act lets the check follow the start of the relationship. With "approval waits", a provider that is down holds every approval of a firm until someone records an own search.
- **A provider's list is not the Act's definition.** The Act counts foreign functions held in the last 12 months. Lists hold domestic functions and people who left office years ago. The platform shows what the entry says and applies no definition (R8).
- **The restriction is not a freeze.** For a designated person the law may forbid a payment out. The platform's restriction never stops the way out (due-diligence-decision R34), by a decision that had the end of an ordinary relationship in mind. Point 14 names the alternative.
- **An Adviser learns of a match when the record comes back.** The indicator and the hit are hidden from an Adviser. The note of a return and the circumstance `PoliticallyExposedPerson` are not, and cannot be: the Adviser prepares the enhanced part (due-diligence-enhanced R8). That a Customer is restricted is on the Customer item for the staff already.
- **A firm with one TenantAdmin cannot dismiss a hit.** It can mark a match, record an own search and approve what an Adviser submitted. As it can pay no withdrawal that the TenantAdmin requested (withdrawals R28).
- **The `worker` writes due diligence data for the first time.** An answer and the reopening of a hit have no person. The action then names nobody, and the item says `null` for who.
- **One name is screened.** The record holds a legal name and no former name or alias (due-diligence-records R12). A firm that knows another name records an own search.
- **The simulator keeps the names it was asked about.** On a host whose provider is the simulator they stay in its database until a reset, as they would at a real provider. On the showcase they are the names of invented people.
- **The answer of a check is stored at the provider and is not asked again.** A screening that is sent twice gets the first answer, also when the lists changed in between (R50). The next repeat sees the change.
- **A screening covers by the name and the date of birth, not by its age.** A new submission with the same name is covered by a screening of a year ago. For an approved record the repeat keeps it fresh; a record that was declined and is prepared again a year later is covered by its old screening unless a person asks again (R12).
- **A change that waits beside an approval is screened twice in a way.** Its own name is screened on submit, and the approved name goes on being repeated until the change is approved.
- **Each check may cost money at a real provider.** The repeat in days and the rule of point 6 are what keep the number down; nothing counts the checks.
- **KY8 gets the screening of its parties without a change** if it gives each person a party of the kind `Person`: every rule here is written for a party. The beneficial owners that section 26(1) names are those parties. KY8 narrowed it: a screening is asked of the parties under due diligence, because the record asks no date of birth of a settlor or of a nominee, and a screening needs one ([due-diligence-entities.md](due-diligence-entities.md) R32; accepted 2026-12-15, landed 2026-12-15).
- **The pages of KY4 show `due_diligence_not_screened` by its detail.** A client that meets a code it does not handle shows `detail` and does nothing else ([api-design.md](../api-design.md) C7), and [adviser-portal-due-diligence.md](../adviser-portal/adviser-portal-due-diligence.md) says so for a refusal that comes after the page loaded. Whether the decision card does so in the browser is checked when the code lands.

### Found while building

- **The order of the checks of an approval** is R40's: the validator, the permission of an approval at the enhanced level (403), the Customer in scope (404), the row version (409), the rating on the Tenant's list, the level of the submission, the rating's flag, then R35 (`errors.Level`) in the handler, then the status and the four-eyes rule (`errors.Status`) in the record, and last R33 and R34: the record refuses the approval after its own checks with a `ScreeningHoldException`, which becomes `due_diligence_not_screened`. A caller from before this slice that gives the record no screening, as `DueDiligenceFixture.ApproveAsync` and `TestSeed` do, holds nothing and keeps `screened` `null`.
- **Messages the rules do not spell out:** `Searched is required and must be at most 1,000 characters.`; `SearchedOn is required and must be a date from 1900-01-01 to the day after the current UTC day.`; `Hits must list 0 to 20 entries, each with a kind of PoliticallyExposedPerson or Sanctions, a name and a list name of 1 to 200 characters, a detail of 1 to 1,000 characters, and optionally a date of birth as yyyy-MM-dd and a country code.`, also for a body without `hits`; `Status must name one or more of Open, NotAMatchProposed, NotAMatch and Match, comma-separated.` and `Kind must name one or more of PoliticallyExposedPerson and Sanctions, comma-separated.` on `GET /screening-hits`, names compared with their case. A note reuses the messages of KY3: `Note is required and must be at most 1000 characters.` and, for a confirmation, `Note must be 1 to 1000 characters.`.
- **The tenant writes** read the three members of `screening` without regard to case, as every field of those writes; a fourth member is a wrong shape. A connection that is not configured on `webapi`, also a name that is not a connection name, is `Unknown screening connection.`.
- **The items:** a provider screening's person is in `requestedBy` and an own search's in `searchedBy`; both are kept in one pair of columns, `RequestedByUserId` and `RequestedByName`. The screening read of a Customer with no record says `"screened": false`. `coversParticulars` compares a screening with the current submission whatever its status.
- **A hit seen again** (R31) that is `Open` already stays `Open` and gets no action: a reopening by an answer is written only when it changes the status. Its kind follows its latest result, except for a hit that set a restriction, which stays `Sanctions` (R36, and the CHECK of §6.1).
- **The repeat** writes no screening for a party that has one waiting of the approved particulars, also when it was asked for longer ago than `repeatDays`: two screenings of the same particulars never wait together, as R11 and R12 say for a submit and a request.
- **A match on a sanctions list** writes the restriction and then the hit that names it, in one transaction of two saves.
- **The send step** logs a send that failed as a warning with the screening's PublicId, the connection and the failure kind, and nothing else (R57). The adapter keeps the standard resilience handler that `ServiceDefaults` gives every HTTP client, as the adapters of the other parties do; a repeat of a check is the same check at the provider (R50).
- **The simulator** checks a country as two upper-case letters, since it holds no list of countries, and numbers its entries and checks by counting the rows of the world. Its standing entries are AppHost environment variables, as the standing data of the other parties are; the simulator has no Development settings file.
- **The seeds:** the Customer of the match as a politically exposed person is the fourth Customer of the Custodial accounts; the match on a sanctions list replaces the restriction that due-diligence-decision §9.1 gave the first, set by the second demo TenantAdmin. The three hits of the Customers without a Custodial account are the seventh to ninth states of that list, which only the scale 1 reaches: the plan test proves the order, and the whole-run test, at the scale 0.125, does not see them. The top-up run records the own searches before the enhanced top-up, which records one of its own. The entry of the simulator's seed that has a Customer's legal name uses Siobhán O'Connor of the rich seed's edge names, which every scale seeds. `TestSeed`'s approval keeps `screened` `null`; its own search is a step of its own, so a database it seeded before gets one too.
- **The commits differ from §12 in three places.** The mapping of each table landed with the behaviour that first reads it, not with the script. The rich seed's own search before each approval came with the hold (commit 8), since the rich seed approves through the commands and is refused from then on. And the approval test of a decided hit decides it as not a match since commit 9, as a match of the kind `PoliticallyExposedPerson` needs the enhanced level.
- **Earlier tests that changed with the rules they test:** the shared helper that approves over HTTP, `DecisionHttp.PostAsync`, screens the parties first (§9.1); the rich seed's check of the approval at the enhanced level counts the one with the circumstance `AssessedRisk`, and the helper that removes the rich seed's records removes their screenings first; the plan test of the rich seed's states names the three new ones last; the simulator's host test lists script `0015`.
- **The privacy tests of R56 and R57 passed from the start:** the new commands print the ids only, and the send step logs ids and failure kinds.

Still open, not this slice:

- The setting of a Tenant and the list of connections in the Back Office: [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) (accepted and landed 2026-12-18)
- A reason on the list of what is due for a hit that is not decided. A match has one (KY7: [due-diligence-review.md](due-diligence-review.md) R13, accepted 2026-12-15, landed 2026-12-15)
- An interval of the repeat per risk rating. KY7 did not take it up ([due-diligence-review.md](due-diligence-review.md), point 21)
- The screening of every person of a record, and not only of those under due diligence. The screening of the people behind a company or a trust has its spec (KY8: [due-diligence-entities.md](due-diligence-entities.md) R32, R33, accepted 2026-12-15, landed 2026-12-15)
- A rule of account monitoring that is stricter for a match (KY10)
- The counts of politically exposed persons for the annual report (KY11). Its spec: [due-diligence-file-and-register.md](due-diligence-file-and-register.md) (accepted 2026-12-16, landed 2026-12-17). The register counts the Customers with a match or the circumstance, and says that the count is not the firm's answer (R38, R40, R46)
- A compliance role that holds `due-diligence.screen` (KY15). Specified: [compliance-role.md](compliance-role.md) (accepted 2026-12-17, landed 2026-12-17). A recorded read of a hit is still open (its point 13)
- A real provider, and with it: monitoring at the provider, a third kind of hit, a fuzzy match, and the cost of a check
- A freeze: a restriction that also holds the way out (point 14)
- Cancelling a screening that waits (point 25)
- The settings of a Tenant written by a TenantAdmin (point 19)
- A fix of the four-eyes rule

---

## 12. Suggested commits

The repository should build after each commit. Agents split each line into red then green.

1. The script `0086_due_diligence_screening.sql` and the mapping of its tables and columns.
2. Screening connections in configuration, with the start-up checks; `screening` on the Tenant: the tenant writes and reads, and `GET /screening-connections`.
3. A screening and what it keeps; the own search; the screening read and the list of screenings; covers and screened; the permission `due-diligence.screen`.
4. A hit: the statuses, the four actions, the four-eyes rule, the kept actions; the list of the firm's hits.
5. The port `IScreeningChecks`, the adapter `SimulatorScreeningChecks` and the job `screening-sync:{connection}`: the send, the answer that can be stored, the failures, the state of a connection.
6. A screening on submit and on a person's request.
7. A hit that an answer returns again; the job `screening-repeat`.
8. The test helper `ScreenAsync`, called by the shared helper that approves; then what holds an approval: a hit that is not decided, a missing answer by the Tenant's setting, the code `due_diligence_not_screened`, and what a decision keeps.
9. A match as a politically exposed person: the level and the circumstance on an approval; the two indicators.
10. A match on a sanctions list: the restriction, and the permission it needs.
11. `screening` on the staff read; the Customer's reads, unchanged.
12. Nothing of a name, a hit or a note in a log, an event or another item.
13. The simulator's screening provider: the script `0015_screening.sql`, the entries, the check, the mode, the reset.
14. The AppHost entries, `TestSeed`, the demo tenant and the rich seed, with the top-up run. Then the landing: the docs of §13.

---

## 13. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-12-14), and the rows marked "with the code" when it landed (2026-12-15). Each changed rule says that it is accepted and not landed.

| Doc | Change |
| --- | --- |
| [kyc-roadmap.md](../roadmaps/kyc-roadmap.md) | §9 row 6 and KY6: its spec and what it decided. §8: Q10 is written as rules, and Q9 gains the rule ids for a hit. §10: the documents the item touches. §11: what was read again. With the code: §1.1 and §3, what the platform holds and does |
| [due-diligence-decision.md](due-diligence-decision.md) | R15: an approval is held by a hit that is not decided and, by the Tenant's setting, by a missing answer. R20: a decision keeps `screened` and the two indicators. R30: a match on a sanctions list sets a restriction. R39, R41: the new fields. §2 "Out" and "Still open": screening has its spec. History row |
| [due-diligence-enhanced.md](due-diligence-enhanced.md) | R7: a match needs the circumstance `PoliticallyExposedPerson`. R13, R15: two more indicators and who reads them. R14, R28: a second thing requires the level. R29: what a decision keeps. "Still open": the hit that leads to the level has its spec. History row |
| [due-diligence-records.md](due-diligence-records.md) | R20: `screening` on the staff read. R24: the Customer's read is unchanged. R27: one more thing leaves the platform, the check of a party. §2 "Out": screening has its spec. History row |
| [due-diligence-evidence.md](due-diligence-evidence.md) | None. Checked at acceptance (2026-12-14): a screening is not evidence of identity, rests on no document and changes no rule of the evidence |
| [customers.md](customers.md) | "What belongs to a Customer besides the person": the screenings and the hits under the due diligence record. History row |
| [tenants.md](tenants.md) | A new rule, R26, for `screening`, and the item of §8.1. History row |
| [simulator.md](simulator.md) | §4.6: a fifth party, the screening provider, with its routes, ids, reset and log actions. §9.2: the standing entries. §12: a history row |
| [adr/0021-outside-parties-behind-ports.md](../adr/0021-outside-parties-behind-ports.md) | Amendments: a dated line that names `IScreeningChecks` and its adapter, the job per connection, and that the answer of a check is its response. No rule changes |
| [architecture.md](../architecture.md) | §6: the ports `IScreeningChecks` and `IScreeningConnections`. §10: the queue `screening` and its two jobs. Change log |
| [deployment.md](../deployment.md) | §5: the keys of the connection for `webapi` and `worker`. With the code |
| [api-design.md](../api-design.md) | §3.1: the permission. §4.2: the code. §6: the Customers and Tenants rows, and the two new resources. §7.3, §7.4: the routes, the items, the cases. Change log |
| [domain-model.md](../domain-model.md) | A new section §8.35: the screening, the hit, its results and actions, the settings of a Tenant. §8.33 and §8.34 point to it. §4.1: the settings. §7: the line on KYC. Change log |
| [database-design.md](../database-design.md) | §9: the script, not written yet. A new section §11.30 for the tables and columns. §15: the simulator's script. Change log |
| [glossary.md](../glossary.md) | The five terms: accepted. "Outside party": a screening provider is one. "Indicator (of a due diligence record)": two more names. "Circumstance (of enhanced due diligence)": a match needs it. "Restriction (of a Customer)": a match on a sanctions list sets one. "Four-eyes rule": it applies to "not a match". "Due diligence record": one clause |
| [known-issues/four-eyes-rule-separates-accounts.md](../known-issues/four-eyes-rule-separates-accounts.md) | "Problem": the confirmation of "not a match" is one more rule with the same gap |
| [known-issues/request-log-prints-record-requests.md](../known-issues/request-log-prints-record-requests.md) | "Why it matters now": the commands of this slice |
| [adviser-portal-due-diligence.md](../adviser-portal/adviser-portal-due-diligence.md) | "Still open": the pages of the screening are a portal spec of their own. No rule changes: the decision card shows the new problem by its detail (§9) |
| [customer-portal-due-diligence.md](../customer-portal/customer-portal-due-diligence.md) | None. Checked at acceptance (2026-12-14): the Customer's read does not change (R45), so no word of its page does |
| [bff-adviser-portal.md](bff-adviser-portal.md), [bff-customer-portal.md](bff-customer-portal.md) | The route tables: the new routes under the prefix `/users`, with "no page calls it yet"; for the Customer Portal, that `webapi` answers 403. No allow-list change |
| [rich-demo-seed.md](rich-demo-seed.md), [demo-tenant-seed.md](demo-tenant-seed.md), [rich-seed-outside-development.md](rich-seed-outside-development.md) | With the code. rich-demo-seed: R32 for the own searches and the hits, R4 for the top-up run, §4.7 for the simulator's entries, §9 for the coverage. demo-tenant-seed: the connection. The third: one line |
| [smoke-test.md](../smoke-test.md) | None: the smoke account is External |
| [adr/0013-roles-authorization-single-user-table.md](../adr/0013-roles-authorization-single-user-table.md), [adr/0017-background-worker.md](../adr/0017-background-worker.md) | None: the table of permissions is in api-design, and the queue is in architecture |
| [function-plan.md](../function-plan.md) | §7, the row "KYC / AML": the spec is accepted and not built. With the code: §3 and §7, what is built |
| [features/README.md](README.md), [README.md](../README.md), [index.md](../index.md) | Status: KY6 accepted. "Current work" of the README names this spec as open |

---

## 14. Where the code and its tests are

| Part | Code | Tests |
| --- | --- | --- |
| Tables and mapping (§6.1) | `database/schema/0086_due_diligence_screening.sql`; `src/Infrastructure/Data/Configurations/DueDiligenceScreeningConfiguration.cs`, `TenantConfiguration.cs` | integration `AppliedSchema/DueDiligenceScreeningSchemaTests.cs`, `AppliedSchema/TenantCompositeKeysSchemaTests.cs` |
| Screening connections and the settings of a Tenant (R5 to R7, R46) | `src/Infrastructure/Screening/ScreeningConnectionsConfiguration.cs`; `src/Application/DueDiligence/IScreeningConnections.cs`, `GetScreeningConnections.cs`; `src/Domain/DueDiligence/ScreeningSettings.cs`; `src/Domain/Entities/Tenant.cs`, `ScreeningConnectionState.cs`; `src/Application/Tenants/ScreeningRule.cs`, `TenantDto.cs`, `CreateTenant.cs`, `UpdateTenant.cs`; `src/Web/Endpoints/ScreeningConnections.cs` | integration `Screening/ScreeningConnectionsConfigurationTests.cs`; unit `tests/Domain.UnitTests/Entities/TenantScreeningSettingsTests.cs`; functional `Tenants/TenantScreeningSettingsTests.cs` |
| A screening, the own search and the reads (R9, R10, R15, R16, R41 to R43) | `src/Domain/Entities/DueDiligenceScreening.cs`; `src/Domain/DueDiligence/ScreenedParticulars.cs`, `ScreeningEntry.cs`; `src/Application/DueDiligence/RecordOwnSearch.cs`, `ScreeningReader.cs`, `ScreeningView.cs`, `ScreeningDto.cs`, `GetCustomerScreening.cs`, `DueDiligenceReader.cs`; `src/Web/Endpoints/DueDiligenceScreenings.cs` | unit `DueDiligence/DueDiligenceScreeningTests.cs`, `RecordOwnSearchValidatorTests.cs`, `ScreeningReaderTests.cs`; functional `DueDiligence/OwnSearchTests.cs`, `ScreeningReadsTests.cs` (with `ScreeningHttp.cs`) |
| A hit, its actions and the list of the firm (R24 to R31, R44) | `src/Domain/Entities/ScreeningHit.cs`; `src/Application/DueDiligence/DecideScreeningHit.cs`, `GetScreeningHits.cs`; `src/Web/Endpoints/ScreeningHits.cs` | unit `DueDiligence/ScreeningHitTests.cs`, `ScreeningHitActionValidatorTests.cs`; functional `DueDiligence/ScreeningHitDecisionTests.cs`, `GetScreeningHitsTests.cs` |
| The port, the adapter and the send (R4, R17 to R21, R23) | `src/Application/DueDiligence/IScreeningChecks.cs`, `StorableAnswer.cs`, `SendScreenings.cs`; `src/Infrastructure/Screening/SimulatorScreeningChecks.cs`, `ScreeningSyncJob.cs`; `src/Worker/Program.cs` | unit `StorableAnswerTests.cs`; integration `Screening/SimulatorScreeningChecksTests.cs`, `AppliedSchema/ScreeningSyncJobTests.cs`; functional `DueDiligence/ScreeningSendTests.cs` (with `InMemoryScreeningChecks.cs`, `FakeScreeningConnections.cs`) |
| On submit, on request and the repeat (R11 to R14, R22) | `src/Application/DueDiligence/ScreeningRequests.cs`, `SubmitDueDiligence.cs`, `RequestPartyScreening.cs`, `RequestRepeatScreenings.cs`; `src/Infrastructure/Screening/ScreeningRepeatJob.cs` | functional `DueDiligence/ScreeningRequestTests.cs`, `ScreeningRepeatTests.cs`; integration `AppliedSchema/ScreeningSyncJobTests.cs` |
| What holds an approval and what a decision keeps (R33, R34, R39, R40) | `src/Domain/DueDiligence/ApprovalScreening.cs`; `src/Domain/Entities/DueDiligenceRecord.cs`, `DueDiligenceSubmission.cs`; `src/Application/DueDiligence/DecideDueDiligence.cs`, `DueDiligenceActions.cs`, `SubmissionView.cs`; `src/Application/Common/Exceptions/DueDiligenceNotScreenedException.cs` | functional `DueDiligence/ScreeningApprovalTests.cs` |
| A match as a politically exposed person and the indicators (R35, R38) | `src/Application/DueDiligence/DecideDueDiligence.cs`, `DueDiligenceIndicators.cs`; `src/Domain/Enums/DueDiligenceIndicator.cs` | unit `DueDiligence/DueDiligenceIndicatorsTests.cs`; functional `ScreeningApprovalTests.cs` |
| A match on a sanctions list (R1, R36, R37) | `src/Application/DueDiligence/SanctionsMatchPermission.cs`, `DecideScreeningHit.cs` | unit `SanctionsMatchPermissionTests.cs`; functional `DueDiligence/SanctionsMatchTests.cs` |
| The permission (R1) | `src/Application/Common/Security/Policies.cs`, `RolePermissions.cs`; `src/Web/DependencyInjection.cs` | unit `Common/Security/RolePermissionsTests.cs` |
| The Customer's reads and privacy (R45, R56, R57) | the `ToString()` of the command classes | functional `DueDiligence/GetMyDueDiligenceTests.cs`, `DueDiligencePrivacyTests.cs` |
| The simulator's provider (R47 to R55) | `database/simulator/0015_screening.sql`; `src/Simulator/Screening/`; `src/Simulator/Data/SimulatorDbContext.cs`, `Control/ControlEndpoints.cs`, `Party/PartyEndpoints.cs`, `Program.cs` | simulator `Screening/ScreeningTests.cs`, `ScreeningStandingEntriesTests.cs` |
| Seeds and hosting (§9.1) | `src/Infrastructure/Data/TestSeed.cs`, `DemoTenantSeed.cs`, `RichSeeding/RichSeedDueDiligence.cs`; `src/Infrastructure/Identity/DevelopmentIdentitySeeder.cs`; `src/Simulator/Seeding/SimulatorRichSeed.cs`; `src/AppHost/Program.cs`; `deploy/compose.yml` | integration `AppliedSchema/TestSeedDueDiligenceTests.cs`, `DemoTenantSeedTests.cs`; functional `RichSeed/RichSeedDueDiligenceChecks.cs` in `RichSeedWholeRunTests.cs`; unit `RichSeeding/RichSeedDueDiligencePlanTests.cs`; simulator `Seeding/SimulatorRichSeedTests.cs`; the helper `DueDiligenceFixture.ScreenAsync` |

---

## 15. History

What changed in this file after it landed. The text of each change is in git (`git log -p -- docs/features/due-diligence-screening.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-12-15 | [due-diligence-entities.md](due-diligence-entities.md) | R11, R13, R16, R34, R41: a screening is asked of each person under due diligence. R12, R15: a party in the current submission. R33: a hit of a former party holds nothing. R42: the parties of the screening read. "Found while writing", §2 "Out" and "Still open": the people behind an entity have their spec. Accepted, not landed |
| 2026-12-15 | [due-diligence-entities.md](due-diligence-entities.md) | Landed with the code: the rules named in the row above hold as written. No rule changed |
| 2026-12-15 | [due-diligence-review.md](due-diligence-review.md) | R37: a match after an approval raises a review reason, which one person does not close while the hit is a match. §2 "Out" and "Still open": the reason has its spec, and an interval of the repeat per risk rating is not taken up. Accepted, not landed |
| 2026-12-15 | [due-diligence-review.md](due-diligence-review.md) | Landed with the code: the rules named in the row above hold as written. No rule changed |
| 2026-12-16 | [due-diligence-file-and-register.md](due-diligence-file-and-register.md) | R56: the due diligence file and the register. R58: the keep-until day. §2 "Out" and "Still open": the count of politically exposed persons has its spec. No rule of a screening or a hit changed. Accepted, not landed |
| 2026-12-17 | [due-diligence-file-and-register.md](due-diligence-file-and-register.md) | The rows of 2026-12-16 above landed as written. No rule changed |
| 2026-12-17 | [compliance-role.md](compliance-role.md) | R1, R2, R28: a holder of `due-diligence.screen` where the spec says a TenantAdmin; two holders for "not a match". §2 "Out" and "Still open". No rule of a screening or a hit changed. Accepted, not landed |
| 2026-12-17 | [compliance-role.md](compliance-role.md) | The row above landed as written. No rule changed |
| 2026-12-17 | [adviser-portal-due-diligence-screening.md](../adviser-portal/adviser-portal-due-diligence-screening.md) | §8: the prefix `/screening-hits` is that spec's server part. §9: the pages are that spec. No rule changed. Accepted, not landed |
| 2026-12-17 | [adviser-portal-due-diligence-screening.md](../adviser-portal/adviser-portal-due-diligence-screening.md) | §9: the portal spec landed, and the four bullets of "Until that spec lands" are one sentence of what the pages do now. No rule changed |
| 2026-12-18 | [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) | §9 and "Still open": the setting of a Tenant and the list of connections in the Back Office are that file. No rule changed. Accepted, not landed |
| 2026-12-18 | [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) | The row above landed as written. No rule changed |
