---
title: KYC roadmap
status: note
language: en
created: 2026-12-11
updated: 2026-12-14
related:
  - ../function-plan.md
  - ../future-plans.md
  - custodial-roadmap.md
  - reports-roadmap.md
  - ../features/due-diligence-records.md
  - ../features/due-diligence-evidence.md
  - ../features/due-diligence-decision.md
  - ../features/due-diligence-enhanced.md
  - ../features/customers.md
  - ../features/identity-auth.md
  - ../features/accounts.md
  - ../features/custody-modes.md
  - ../features/client-money-accounts.md
  - ../features/deposit-matching.md
  - ../features/withdrawals.md
  - ../features/in-kind-transfers.md
  - ../features/migration-batches.md
  - ../features/account-closure.md
  - ../features/interest-run.md
  - ../features/dividends.md
  - ../features/instrument-tax-attributes.md
  - ../features/reports.md
  - ../features/customer-statement.md
  - ../features/outbox.md
  - ../features/simulator.md
  - ../features/demo-tenant-seed.md
  - ../features/rich-demo-seed.md
  - ../features/rich-seed-outside-development.md
  - ../customer-portal/customer-portal.md
  - ../adviser-portal/adviser-portal.md
  - ../adviser-portal/adviser-portal-due-diligence.md
  - ../customer-portal/customer-portal-due-diligence.md
  - ../known-issues/four-eyes-rule-separates-accounts.md
  - ../known-issues/request-log-prints-record-requests.md
  - ../adr/0012-user-activation-invite-deferred.md
  - ../adr/0013-roles-authorization-single-user-table.md
  - ../adr/0017-background-worker.md
  - ../adr/0020-account-custody-mode.md
  - ../adr/0021-outside-parties-behind-ports.md
---

# KYC roadmap

This document plans what the platform keeps and does so that a firm knows who its Customers are: customer due diligence, the name the anti-money laundering law gives to "know your customer" (KYC). It opens the row "KYC / AML" of [function-plan.md](../function-plan.md) §7, which is not built.

Today a Customer is a name, an email address and a login. A firm that holds a Customer's money and securities must know more than that before it takes the first dollar, must be able to show later how it knew, and must keep looking while the Customer stays. This plan adds the record of that knowledge, the decision of a second person, the gate on Custodial accounts that the decision opens, and the work that follows for as long as the Customer stays.

How to use this document:

- It is a `note`, not a build contract. Each item in §6 needs its own discussion and Feature Spec before any work starts. Do not create tables, routes, permissions, ports or handlers from this file.
- Names in this file are working names. They become glossary terms only when a spec adopts them. Four need care. The law's "customer" is the platform's **Customer**; the glossary's "Client" is a firm, so this plan never says "client" for a person. **Verified** is already the status of a nominated bank account, so this plan says that an identity is verified and that a due diligence record is **approved**. **Beneficial owner** is already a flag on an in-kind transfer (`changesBeneficialOwner`); here it is a person behind a Customer. A **tax profile** is not a due diligence record, as the glossary says.
- The rules in §2 are a summary for planning. They were read on 2026-12-11 from the guidance in §11 and checked on 2026-12-12 against the Act and its regulations (§11, S18). Each spec reads its rules again from the primary source and cites it. This file settles no rule, and nothing built from this plan claims that a firm which uses it meets the law. The law changed four times between June 2025 and July 2026, a further bill is before Parliament, and since 1 July 2026 the supervisor may make rules where regulations were made before (§2), so a rule read for one spec is read again for the next.
- The answers in §8 were **confirmed** on 2026-12-12, every one as recommended. They are what the items in §6 assume. The first spec that needs one writes it as a rule and may refine it.
- The order in §9 is a recommendation. When an item gets a spec, or lands, update its row in §9.

---

## 1. Assessment

### 1.1 What the platform knows about a Customer, and what is missing

| The platform holds | Where | What it is for |
| --- | --- | --- |
| A name of 1 to 200 characters, an email address, a status, one Adviser | customers R3, R4, R15 | The login and the Adviser's book. The name is what a person typed; nothing says it is a legal name. Since KY1 the legal name stands beside it, on the due diligence record |
| A due diligence record (since KY1, 2026-12-12): the kind of holder, the Customer party with its particulars (first name, middle names, family name, date of birth, an address of lines and a country) and the relationship (purpose, source of funds, expected deposits in a year, expected activity), with what is still missing | [due-diligence-records.md](../features/due-diligence-records.md) | Who a Customer is and why they are with the firm, as a person of the firm was told. Nothing is verified (KY2) or approved (KY3) by the record itself, and since KY4 (2026-12-14) the Adviser Portal shows and writes it on the tab Due diligence of the Customer |
| The evidence of identity of each party (since KY2, 2026-12-14): identity documents as fields written once, with the number masked on every read but one; copies of them in a document store of their own; verifications, each keeping the name and the date of birth it verified; what each party still has unverified | [due-diligence-evidence.md](../features/due-diligence-evidence.md) | How the firm knew who a party is, as a person of the firm stated it. The platform judges no document and checks no pathway; nothing depends on what is unverified (KY3), and since KY4 (2026-12-14) the Adviser Portal shows and writes it on the tab Due diligence of the Customer |
| The decision on a record (since KY3, 2026-12-14): the status of each submission and of the record, with a change that waits beside an approval; who submitted, returned and decided, with the names of that moment; the level, a risk rating of the Tenant's list with its reason, and the verifications an approval rests on. A restriction of a Customer, with its reason and its lift | [due-diligence-decision.md](../features/due-diligence-decision.md) | Who decided that the firm takes the Customer on, on what, and how risky they judged them; what stops money coming in. A Custodial account opens only for an approved Customer |
| The enhanced level (since KY5, 2026-12-14): the level a submission is prepared at, `Standard` or `Enhanced`; at the enhanced level the circumstances of the law a person named, the reason, and which of the source of wealth and the source of funds the firm examines; the source of wealth beside the source of funds; supporting documents; verifications of the address and of a source, each keeping what it verified, a source with a note; the indicators a decision showed; the level of each approval; whether a rating of the Tenant's list needs the enhanced level | [due-diligence-enhanced.md](../features/due-diligence-enhanced.md) | Why the firm looked more closely at a Customer and what that rested on, as a person of the firm stated it. A record at the enhanced level is submitted only when each examined source is stated and verified and the address is verified; a rating the list marks is given only at that level. No flow reads the level, and no page shows it yet |
| A tax profile: tax residency (`NewZealand` or `Overseas`), whether the firm holds the IRD number, the chosen RWT rate | interest-run R2; customers §4 | Withholding tax on interest and dividends. The IRD number itself is not stored, and the spec says it is "not a KYC module" |
| Nominated bank accounts: bank name, account name, full number, checked by a second TenantAdmin | withdrawals R1 to R8 | Where a withdrawal may be paid. The check is of a bank account, not of a person |
| On a deposit, the payer's name and the masked payer account as the bank gave them | deposit-matching R11; glossary "Bank receipt detail" | Tracing. Nothing compares the payer with the Customer |
| On an in-kind transfer, the counterparty's holder name and whether the beneficial owner changes | in-kind-transfers R21 | Tracing and the tax year read. Nothing is decided from it |

What a firm that takes on a Customer knows and records, and the platform does not have. The first row and the purpose and expected activity of the third are held since KY1 landed (2026-12-12), as typed. The second row is held since KY2 landed (2026-12-14), as a person of the firm stated it. The rating, the decision and the stop before it are held since KY3 landed (2026-12-14), as a person of the firm decided them; the enhanced level, the source of wealth and its evidence since KY5 landed (2026-12-14), as a person of the firm stated them; the rest is still missing:

| Missing | Why it matters |
| --- | --- |
| The date of birth and the address of a Customer | They are part of who a person is (§2). The address is also what a Customer statement is sent to ([reports-roadmap.md](reports-roadmap.md) F1) |
| How the firm knows that the person is who they say: which document was seen, by whom, when, or which electronic source answered | The firm must be able to show it for years after the Customer has left (§2) |
| Why the Customer is here: the purpose of the relationship and the activity the firm expects | Without an expectation nothing can be called unusual later |
| What kind of holder a Customer is: one person, a company, a trust | ADR 0020 left it to "a later KYC domain". A trust or a company has people behind it, and they are the ones to know |
| Whether a Customer is a politically exposed person or is on a sanctions list | It changes what the firm must do before it accepts the Customer (§2) |
| How risky the firm judges the Customer to be, and why | Every new customer is to be rated (§2). The depth of the checks and how often they are repeated follow from it. Held since KY3: a rating of the Tenant's list and its reason, on each approval; nothing yet follows from it (KY7, KY10) |
| A decision: this Customer may be taken on, made by someone other than the person who prepared the file | Held since KY3: a TenantAdmin other than the submitter approves or declines; before it, the person who creates a Customer could open a Custodial account for them in the next minute |
| Anything that stops money arriving before that decision | Held since KY3: a Custodial account is opened or reopened only for an approved Customer, and a restriction stops what comes in for a Customer that has accounts |
| A reason to look at a file again, and a list of the files that have one | Due diligence does not end on the first day (§2) |
| A look at what the Customer does with the account | The platform stores every deposit, payout and transfer with its source, and nobody is told when one does not fit |

### 1.2 Is the project ready

**Yes for the first items. Three things are new to the platform and each needs a decision: files uploaded by a person, personal information that not every operator should read, and a Customer that is not one person.** What was checked on 2026-12-11, in the docs and in the code:

| Need | State | Where |
| --- | --- | --- |
| A Customer to attach a record to | Exists. A Customer is a `User` with the role Customer and a login, by a locked decision | function-plan §0; customers |
| Who may write for a Customer | Exists. An Adviser for assigned Customers, a TenantAdmin for the Tenant; another Adviser's Customer is 404 | customers R1, R17 |
| A second person's decision | Exists as a pattern: the four-eyes rule on nominated bank accounts, withdrawals, in-kind transfers, adjustment requests and migration batches | glossary "Four-eyes rule" |
| A place where the gate goes | Exists. A Custodial account is opened by one handler, which already runs two checks that belong to other specs: the Tenant allows the custody mode, and the currency has an active client money account | custody-modes R4 |
| A place where a late stop goes | Exists. A deposit for a Disabled Customer stays in suspense with the reason `CustomerDisabled`; later specs added reasons to the same list | deposit-matching R18 |
| An outside party behind a port, played by the simulator | Exists as a pattern, for a bank, a broker, a custodian and a market. A provider of identity checks or of screening lists is a new party role | ADR 0021 rules 1, 2, 4, 5; simulator |
| A run that looks at every Customer each day | Exists as a pattern: the `worker`, a stored run, a manual trigger | ADR 0017; interest-run |
| A list of countries | Exists as a constant list of ISO 3166-1 alpha-2 codes, used for the issuer country of an Instrument | instrument-tax-attributes |
| Something to look at in Development | Exists. The rich seed holds people, a year of history and items in each workflow status | rich-demo-seed |

What the plan has to add or work around. Each has a question in §8:

| Gap | Effect | Question |
| --- | --- | --- |
| No file comes into the platform from a person. The only file store holds PDFs the `worker` wrote (`IReportFileStore`, the key `{tenantPublicId}/{executionPublicId}.pdf` on a shared volume). Since KY2 (2026-12-14) a person of the firm uploads a copy of an identity document to a store of its own (`IIdentityDocumentStore`, on `webapi` only), off unless the host turns it on | A copy of a passport needs an upload route with limits, and a store whose files are not reports | Q7 |
| Every operator who can read a Customer reads all of that Customer. Nothing records who read what. Since KY2 (2026-12-14) each read of a full document number or of a copy is recorded, and a TenantAdmin reads who read what; the readers are still those of the Customer | A copy of an identity document and a screening result need a narrower reader than a name and a balance | Q8, Q9 |
| A Customer is one login and one name; since KY1 the legal name stands beside it on the due diligence record, whose kind of holder is `Individual` only. There is no company, no trust, no second person on a Customer | The people behind a trust have nowhere to be recorded, and a company has no date of birth | Q3 |
| The Customer Portal is read-only by decision ([custodial-roadmap.md](custodial-roadmap.md) D6) | A Customer cannot type their own details or send a document. An Adviser enters everything | Q13 |
| A Customer is created with a password and is `Active` at once; invitation is not built (function-plan §7) | A person who is still being checked already has a login. The due diligence status must not be the `UserStatus` | P2 |
| The four roles do not include a compliance officer; operations work goes to the TenantAdmin (custodial-roadmap D5) | The approver, the reader of screening results and the reader of alerts are all the TenantAdmin | Q6 |
| The four-eyes rule compares two person ids, not two people (known issue) | An approval by "another TenantAdmin" is as strong as the firm's care with logins | Q6 |
| No notice reaches anyone. `IEmailSender` is a no-op and there are no in-app notifications | A file that is due is a row in a list for a person who looks | Q12 |
| Nothing is purged, and nothing has a retention period (function-plan §7) | The safe side for the years a record must be kept. The wrong side after them: the law asks that a record is then destroyed (§2) | Q14 |
| The showcase is a public host with seeded people | It must never hold a real person's identity document | Q16 |
| The request log prints every value of a request that is declared as a `record` ([known issue](../known-issues/request-log-prints-record-requests.md)) | A date of birth or a document number could be in a log from the first call of a new command | P5 |
| Every functional test and both seeds open Custodial accounts for Customers that have no record | The gate (KY3) changes the fixtures of every Custodial flow. Since KY3 (2026-12-14) one test helper gives a Customer an approved record before a Custodial account is opened, and both seeds give their Customers records | Q5 |
| The tax rates of the interest run are those of individuals (interest-run §11) | A company or a trust as a Customer is also a tax question | KY8 |
| The platform keeps no history of which Adviser a Customer was assigned to | "Who looked after this Customer when the file was approved" is the Adviser of now, unless the record keeps the names itself | P4 |

### 1.3 One feature or several

**Several.** Eleven items in an order, and five more that have no order yet. Reasons:

1. **The record, the evidence and the gate are three different risks.** The record is a form. The evidence is the first personal file the platform stores. The gate changes every Custodial flow and its tests.
2. **Two items add an outside party each**, with a port and a simulator party. Each is accepted by itself, as every party of the custodial roadmap was.
3. **An accepted spec is a build contract.** One spec for all of it would fix how a trust is recorded before a single person's file has been looked at on a page.
4. **A firm can use the first three items without the rest.** A record, a document and an approval are what a small firm keeps in a folder today.

### 1.4 Does it need tables or a run

**Yes to both.** Unlike a report, this is a domain of records that are written once and kept.

- Tables: the due diligence record of a Customer, its parties and their particulars, the evidence and its files, the decisions, and later the screening results, the reviews, the alerts. Each is locked in the spec of its item, not here.
- A run: a daily look at every approved record for a reason to review it (KY7), a repeat of the screening (KY6), and the rules of account monitoring (KY10). All on the `worker`.
- A port: one for screening (KY6) and one for electronic identity checks (KY9), each with a simulator party.

No item of this plan posts to the ledger, and none changes a figure. An item stops a flow or lets it pass.

---

## 2. The rules in short

A planning summary. The last column names the source in §11. Where a row quotes, the words are the supervisor's guidance unless the row names a section. The section and regulation numbers were checked on 2026-12-12 against the Act as at 1 July 2026 and the regulations as at 19 May 2026 (S18). "The Act" in this file is the Anti-Money Laundering and Countering Financing of Terrorism Act 2009.

The model first. A Tenant advises Customers and, for Custodial accounts, holds their money and securities. The supervisor lists financial advice providers, providers of a discretionary investment management service and providers of client money or property services among the businesses with duties under the Act (S10). The Act's definition of a financial institution names, among others, "managing individual or collective portfolios", "safe keeping or administering of cash or liquid securities on behalf of other persons" and "investing, administering, or managing funds or money on behalf of other persons" (section 5(1)), and a regulation declares a financial advice provider a reporting entity so far as it arranges for another reporting entity to provide a service (Definitions Regulations, regulation 16). Such a business is a "reporting entity". Whether a real firm is one is a legal question this plan does not answer.

The law moved in the year before this plan, and is still moving:

| Change | Since | Source |
| --- | --- | --- |
| The Department of Internal Affairs supervises every reporting entity. The Financial Markets Authority no longer publishes guidance on this law | 1 July 2026, by the Supervisor, Levy, and Other Matters Amendment Act 2026 (2026 No 17) | S10; S18 |
| What regulations prescribed for due diligence, records and the annual report is from now on prescribed by rules that the chief executive of the supervisor makes (section 156B). The regulations made before that day stay in force; they can be revoked and no longer amended (Schedule 1, clauses 12 and 13). Whether a rule has been made was not checked | 1 July 2026, by the same Act | S18 |
| The address of a customer is no longer verified in standard due diligence (section 16(1)(a)). It is still obtained. In enhanced due diligence it is verified by reasonable steps according to the level of risk (section 24(1)(b)). The same holds for the address of a beneficial owner and of a person acting on behalf (section 16(1A), from 1 July 2026) | 27 November 2025, by the Statutes Amendment Act 2025 (assent 26 November 2025) | S8; S1 para 64; S18 |
| The check for a politically exposed person is made by reasonable steps "according to the level of risk involved" (section 26(1)). For a trust, the verification of the address and of the source of wealth or funds may be left out when the firm is satisfied that the other steps have dealt with the risk (section 24(4)). The same Act replaced the definition of a beneficial owner, changed "is unable to" conduct due diligence to "does not" in section 37(1), and gave a time for producing records on a notice (section 52(2)) | 19 May 2026, by the Amendment Act 2026 (2026 No 16; assent 18 May 2026) | S9; S3 para 143; S18 |
| A new code of practice for verifying identity replaces the one of 2013. Its paragraphs 1.4.3 to 1.4.5, on a certified copy received by post or electronically, start a year later. The supervisor's page says that a firm's existing procedures keep meeting the code until 30 June 2027 | 1 July 2026; the three paragraphs on 1 July 2027 | S2 |
| Every new customer gets a risk rating | 1 June 2025 (regulation 12AC) | S1 para 68; S18; S19 |
| A further bill is before Parliament: the Anti-Money Laundering and Countering Financing of Terrorism (Omnibus) Amendment Bill, 342—1. It would come into force one year after Royal assent. As introduced it would: let a firm apply simplified due diligence in circumstances its own risk assessment calls low risk (new section 18(1)(d)); stop a trust from taking the enhanced level only because it is a trust (section 22(1)(a)(i) repealed) and move the particulars of a trust's beneficiaries to the standard level, obtained and not verified (new section 15(ea) and (eb)); ask at the enhanced level for "any information as is necessary" in place of the source of wealth or funds by name (section 23(1)); put a customer from a country the Financial Action Task Force has a call for action on at the enhanced level; bring "specified sanctions", those that give effect to United Nations resolutions, into the firm's risk assessment and programme, without naming a screening of customers against a list; replace audits by independent evaluations and designated business groups by reporting groups | Not law. The stage of the bill was not checked | S21 |

| Topic | What the guidance says | Source |
| --- | --- | --- |
| Whom | Due diligence is done on the customer, on any beneficial owner and on any person acting on behalf of the customer (section 11(1)). What was obtained and verified before need not be obtained again, unless there are reasonable grounds to doubt it (section 11(4)) | S1 para 67; S18 |
| When | The standard level applies when a firm "establishes a business relationship with a new customer", and for an "existing customer" when the nature or purpose of the relationship has changed materially and the firm considers its information insufficient (section 14(1)). Verification comes before the relationship is established (section 16(2)). It may follow only where it is "essential not to interrupt normal business practice", with the risk managed through "procedures of transaction limitations and account monitoring", and as soon as practicable (sections 16(3), 24(3)); the supervisor calls it an "exception rather than part of your regular business activity" | S1 fn 44; S3 paras 58–59; S18 |
| An "existing customer" | In the Act these words mean a person who was in a business relationship with the firm immediately before the Act began to apply to that firm (section 5(1)). They do not mean a customer the firm already has | S18 |
| Standard: obtain | The full name; the date of birth; the relationship to the customer, if the person is not the customer; the address or registered office; a company identifier or registration number; anything rules prescribe (section 15) | S7 Q9; S18 |
| Standard: verify | "Obtain and verify the full name of the customer and their date of birth… You must also obtain the customer's address or registered office, but this does not have to be verified." In the Act: reasonable steps to be satisfied that what section 15 asks for, other than the address, is correct; for a beneficial owner and a person acting on behalf, reasonable steps according to the level of risk (section 16(1)). Verification rests on "documents, data, or information issued by a reliable and independent source" (section 13) | S1 para 64; S18 |
| The relationship | Information on the nature and purpose of the proposed business relationship, and enough to decide whether enhanced due diligence applies (section 17; sections 21 and 25 for the other levels) | S1 para 68; S18 |
| Risk rating | "There is also a requirement to risk-rate any new customer when you conduct standard or enhanced CDD." The firm chooses the scale, and may use "an automated solution" or "a qualitative assessment made by your employee that onboards the customer". The regulation: the firm rates a new customer when it conducts due diligence under sections 14 and 22, keeps a record of the rating, and reviews it as appropriate under section 31 (regulation 12AC). The identity verification code words its steps for "low", "medium" and "high" and asks a firm with another scale to map it to those three | S1 paras 68, 70; S18; S2 |
| Verifying identity | The Identity Verification Code of Practice 2026 is a safe harbour for the name and date of birth of a natural person, not the only way: a firm that does not follow it uses an equally effective means and tells the supervisor in writing that it has opted out. Four pathways: face to face (one primary photo document such as a passport; or a non-photo primary document with a secondary photo document; or a New Zealand driver licence with one corroborating source); an accredited digital identity service; other electronic sources, most of which also need a "linking mechanism" (a biometric comparison with a liveness test, a first payment from a New Zealand bank account in the customer's name, or a later visit in person); a copy certified by a trusted referee in the twelve months before it is presented. Its Part 2 allows reduced steps for a beneficial owner or a person acting on behalf of a company or trust rated low or medium. Its Part 3 asks for "a process in place to check that no other person has presented the same identity information" and for exception handling procedures. It does not cover finding who the beneficial owners are, the risk rating or record keeping | S2 |
| A beneficial owner | The individual who has effective control of the customer or owns more than 25 % of it, and an individual with ultimate ownership or control, "whether directly or indirectly" (section 5(1), as replaced on 19 May 2026; Definitions Regulations, regulation 5). A customer who is an individual, and who the firm believes on reasonable grounds does not act on behalf of another person, is treated as their own beneficial owner unless there are reasonable grounds to suspect otherwise (section 11(2)) | S4 paras 12–21; S18 |
| A company | The legal name, the registered address, the registration number (section 15); its legal form and proof that it exists, its ownership and control structure, the powers that bind and regulate it, and the existence and name of any nominee director or nominee shareholder, verified by reasonable steps according to the level of risk (regulation 11) | S6 paras 19, 24; S18 |
| A trust | The trust is the customer, not its trustees. Its name and address; its legal form and proof that it exists, its ownership and control structure, the powers that bind and regulate it, its settlors and protectors (regulation 11A); and, at the enhanced level, the name and date of birth of each beneficiary, or a description of each class of beneficiaries for a discretionary or charitable trust or one with more than ten beneficiaries (section 23(2)) | S5 paras 12–24; S18 |
| Simplified | Only for the kinds of customer the Act lists, such as government bodies, registered banks, licensed insurers and listed companies (section 18(2)), and for a person who acts on behalf of a customer the firm already has (section 18(3)). Not for a person or a family trust | S1 para 64; S18 |
| Enhanced: when | The customer is a trust or another vehicle for holding personal assets; a non-resident from a country with insufficient systems, which includes a country the Financial Action Task Force has a call for action on (regulation 15); a company with nominee shareholders or shares in bearer form, or with a nominee director (regulation 12); a transaction that is complex or unusually large, or an unusual pattern with no apparent purpose; anything the firm itself considers risky enough (section 22(1)). Also: a politically exposed person (section 22(2)); an activity the firm must report as suspicious, when it is by a customer from before the Act applied to the firm or in an occasional transaction (section 22A; read on 2026-12-14 for KY5); a wire transfer; a new technology or product that might favour anonymity | S1 para 75; S3 para 28; S18 |
| Enhanced: what | Information on the source of the customer's funds or wealth is obtained (section 23(1)(a)). It and the address are verified by reasonable steps according to the level of risk (section 24(1)(b)). Where that does not manage the risk, further measures before and during the relationship: more information on a transaction, examining its purpose, enhanced monitoring, or senior management approval (regulation 12AB). For a trust the verification of the address and of the source may be left out when the firm is satisfied that the standard steps and the rest of the enhanced ones have dealt with the risk (section 24(4)); the guidance asks that the reasoning is recorded | S3 paras 136–137, 143; S18 |
| Politically exposed person | "A person who in the last 12 months has held a prominent overseas function", with relatives and close associates. Foreign functions only: the Act lists them, from a head of state to the chief executive of a state enterprise, with a spouse or partner, a child and a child's spouse or partner, a parent, and a person known to own an entity jointly with them or to have another close relationship (section 5(1)). The check covers the customer and any beneficial owner and is made "as soon as practicable after establishing a business relationship", by "reasonable steps according to the level of risk involved" (section 26(1)); for a lower-risk customer "a simple open-source internet search may be enough". For one who is found: senior management approval to continue, and the source of wealth or funds obtained and verified by reasonable steps (section 26(2)) | S3 para 153; S7 Q20; S18 |
| Sanctions | The guidance and the Acts read name no duty to screen customers against a list. Under the Russia Sanctions Act 2022 a reporting entity is a "duty holder" (section 5): beside the asset freeze and the prohibition on dealings, it reports to the Commissioner of Police the assets and services it suspects on reasonable grounds are those of a designated person, as soon as practicable and no later than 3 working days after forming the suspicion (section 15). A terrorist designation freezes property and makes dealing with it an offence, and a suspicion about such property is reported too (Terrorism Suppression Act 2002, sections 9, 10 and 43, read by their headings). The bill above would add sanctions to the firm's programme | S12; S23 |
| If due diligence is not conducted | A firm that "does not conduct customer due diligence in accordance with this subpart" must not establish the relationship or carry out a transaction, must end an existing relationship, and considers a report (section 37(1); the words were "is unable to" before 19 May 2026). When a relationship ends, the High Court has held that the funds go back to the customer, even when a third party paid them in | S1 paras 126–129; S18 |
| Ongoing | A firm must "regularly review" the customer's account activity and the information it holds, having regard to the level of due diligence that was done and to the level of risk, so that what happens stays consistent with what the firm knows of the customer (section 31). The Act names no interval. The supervisor sees no need for a review without a risk-based reason or a trigger: "The expiry of an identity document does not in itself trigger a requirement to update a customer's CDD information." When information is updated, the risk rating is reviewed too (regulation 12AC(2)). A material change is, in the supervisor's working words, one that could change the customer's level of risk | S1 paras 101–120; S18 |
| Suspicious activity | A report to the Commissioner of Police, in practice the Financial Intelligence Unit through goAML, as soon as practicable and no later than 3 working days "after forming its suspicion" (section 40(1)). A suspicious activity is one where the firm has reasonable grounds to suspect that a transaction, a service or an inquiry may be relevant to the investigation of an offence (section 39A). A report, and that it exists, are disclosed to nobody but the Police, the supervisor, the firm's own officers and employees for their duties, and a lawyer (section 46). Enhanced due diligence done in good faith is not such a disclosure | S1 paras 136–137; S11; S18 |
| Prescribed transactions | A report of a domestic cash transaction of NZD 10,000 or more, or of an international wire transfer of NZD 1,000 or more where the firm is the ordering or the beneficiary institution, no later than 20 working days after the transaction (section 48A; Prescribed Transactions Reporting Regulations, regulation 6) | S1 paras 144–145; S18; S24 |
| Records | For each person whose identity was verified, the records "reasonably necessary to enable the nature of the evidence used" to be identified at any time: a copy of the evidence, or, where keeping it is not practicable, what is needed to obtain it again (section 50(1) and (2)). They are kept for at least 5 years after the end of the business relationship (section 50(3)); transaction records for at least 5 years after the transaction (section 49). The firm also keeps the records of how the relationship was established and of its nature, purpose and activities (section 51), and a record of each risk rating (regulation 12AC); a regulation gives the records of how the relationship was established and of its nature, purpose and activities the same 5 years after its end (regulation 15N(2); read on 2026-12-14 for KY3), and the risk-rating guidance asks that a rating is kept with the dates of its reviews (S19, paragraph 27). The Act itself names a time only for the records of the programme. Records are in English or readily converted to it, and are produced within 20 working days of a notice, or sooner when the notice says it is urgent (section 52). Once the time has passed, the firm must take all practicable steps to destroy a record, unless there is a lawful reason to keep it: another enactment, carrying on its business, or the investigation of an offence (section 54). The guidance says that where the two disagree, this law prevails over the Privacy Act | S1 paras 151, 158–163; S18; S19 |
| Reliance | A firm may rely on another reporting entity that has a business relationship with the customer, did the due diligence to the standard of the Act, consents, gives the identity information before the relationship is established and gives a copy of the records it used to verify within 5 working days of a request (section 33(2); regulation 14); on a member of its designated business group (section 32); or on an agent (section 34). The firm stays responsible (sections 32(2), 33(3)). A class exemption lets a firm whose customer is a licensed managing intermediary, a licensed financial advice provider among them, leave out the standard level for that intermediary and for its customers, under conditions; it runs from 31 December 2026 to the close of 31 December 2027, and the supervisor calls the exemptions for intermediaries "no longer considered fit for purpose" | S1 paras 164–182; S16; S18 |
| The firm's programme | A written risk assessment and a written programme based on it (sections 57, 58); a compliance officer who is an employee and is, or reports to, a senior manager (section 56); an independent audit every three years, or every four when the supervisor says so (section 59(2); regulation 13); an annual report in the form and at the time the supervisor appoints (section 60), which the supervisor's page gives as the year to 30 June | S1 paras 199–201, 221; S15; S18 |
| Personal information | Collected only when needed for a lawful purpose (principle 1); collected from the person concerned, with exceptions (principle 2), who is made aware of the purpose, of who receives it, of the law that asks for it and of the rights to read and correct it (principle 3; principle 3A for what is collected from someone else, as the particulars of a beneficial owner are); protected by safeguards that are reasonable in the circumstances against loss and against access the agency did not authorise (principle 5); not kept longer than the purposes need (principle 9); the risk of misuse of an identifier is kept small, "for example, by showing truncated account numbers" (principle 13) | S17 |
| Tax self-certification | A financial institution obtains a valid self-certification when a new account is opened, or declines to open it, and takes no deposit before it holds one: name, address, the countries of tax residence, the tax number in each, the date of birth. Read from guidance of 2017 only | S13 |
| Not due diligence: suitability | Financial advice must be "suitable for the client, having regard to the nature and scope of the financial advice", which may ask for the client's financial situation, needs, goals and risk tolerance (standard 3 of the code of conduct for financial advice) | S14 |

What this means for the plan:

- The smallest file that is complete is small: a name and a date of birth that were verified, an address that was written down, why the Customer is here, and a risk rating. KY1 to KY3 hold exactly that.
- The risk rating is part of the first decision, not a later refinement. It belongs to KY3.
- The Act says "regularly review" and names no interval; nothing in the guidance asks for a review on a calendar. What the guidance asks for is a reason: a trigger, or the level of risk. KY7 is therefore a list of reasons for a person, with a date per risk rating as one of the reasons a firm can set, and a decision not to update is a record too.
- A trust is not a later detail. Today it takes the enhanced level by law, it is the customer itself, and its beneficiaries are named or described. KY8 comes after the enhanced level (KY5), not before. The bill would end the first of these: KY5 and KY8 read the law again when their specs are written.
- The check for a politically exposed person may follow the start of the relationship, and no list screening is named as a duty, in the law or in the bill. KY6 is still worth building, as the way a firm takes "reasonable steps", but the gate of KY3 cannot wait for it by a rule of law.
- A Customer whose due diligence is not conducted gets their money back. A stop that also stops the way out would be the wrong stop (Q4).
- A Customer who is on the platform before the gate of KY3 lands is not an "existing customer" of the Act by that fact. What the firm owes for them is the firm's question; the platform lists them (Q5).
- Records have an end as well as a minimum. "Nothing is purged" is the platform's habit, and here it is not the safe side for ever (Q14, KY16). The Act lets a record stay when there is a lawful reason, and names carrying on the business as one.
- The Act asks for a record that lets the evidence be identified, and a copy is the first way it names, not the only one. KY2 keeps the fields of a document and the copy; a firm that keeps no copy still has a record.
- What the regulations prescribe may be replaced by rules of the supervisor without an Act of Parliament. A spec cites the regulation it read and its version date.
- The platform already stores the fact behind one linking mechanism of the code: the payer's name and account on the first deposit. Whether a masked account and a name are enough for it is a question for KY9.

---

## 3. Where we start (2026-12-11)

- A TenantAdmin or an Adviser creates a Customer with a name, an email address and a password. The Customer is `Active` and can sign in.
- The same person can open a Custodial account for that Customer at once, when the Tenant allows the custody mode and has a client money account in the currency. The account has a deposit reference from that moment, and a payment that quotes it is posted as a deposit.
- A withdrawal is paid only to a nominated bank account that a second TenantAdmin verified. That is the one check of a Customer's details the platform has.
- A Customer reads their own tax profile and nominated bank accounts in the Customer Portal and writes nothing but a report request.
- No copy of a document about a Customer is stored anywhere.
- Since 2026-12-12 (KY1): an Adviser or a TenantAdmin writes a Customer's legal name, date of birth, address and why they are with the firm on a due diligence record, a part at a time, and the Customer reads their own particulars over the API. Both reads say what is missing. Nothing is verified or approved, nothing is stopped, and no page shows it yet.
- Since 2026-12-14 (KY2): for each party of a record, an Adviser or a TenantAdmin records the identity documents the firm saw, uploads copies of them on a host that takes them, and records a verification of the name or the date of birth; each party reads as `unverified` for what no verification covers. A Customer reads which particulars are unverified and the type of each document. Nothing is judged, approved or stopped, and no page shows it yet.
- Since 2026-12-14 (KY4): the Adviser Portal has a tab Due diligence on the customer page, where an Adviser or a TenantAdmin writes the record, records documents and verifications, uploads and opens copies, and submits; a TenantAdmin who did not submit approves or declines there, and restricts a Customer. The Customers list shows the state of each record and filters by it, a TenantAdmin sees the count of what waits for a decision, and the New account form says why a Custodial account cannot be opened. A Customer reads "Approved" or "In progress", their particulars and what the adviser still needs on the Profile page of the Customer Portal.
- Since 2026-12-14 (KY3): the person who prepared a record submits it when nothing is missing and nothing is unverified, and a TenantAdmin other than that person approves it with the level `Standard` and a risk rating of the Tenant's list, or declines it. What was decided on is kept as it was. A Custodial account is opened or reopened only for a Customer whose record is approved; the Customers who were there before keep every account and every flow. A TenantAdmin can restrict a Customer: no new Custodial account, receipt, buy order, rebalance or transfer in, while the way out stays open. A Customer reads `Approved` or `InProgress`.
- Since 2026-12-14 (KY5): a record is prepared at the level `Standard` or `Enhanced`, and its approval is at that level. A person who prepares it at the enhanced level names one or more circumstances of the law, writes why, and says whether the firm examines the source of wealth, the source of funds or both; supporting documents are recorded with copies, and a verification may verify the address or a source, with a note. Such a record is submitted only when each examined source is stated and verified and the address is verified. The staff read shows three indicators, which refuse nothing and are kept on each decision. An approval at the enhanced level takes the permission `due-diligence.approve-enhanced`, held by the TenantAdmin, and a rating that the Tenant's list marks, `High` at the start, is given only at that level. No flow reads the level, a Customer reads nothing of it, and no page shows it yet.

---

## 4. Target

- A firm records who each Customer is, and for a company or a trust who is behind it, and why the Customer is with the firm.
- The firm keeps how it verified that: the documents it saw, or the electronic check it ran, with who did it and when.
- A second person approves each file, with a risk rating and the level of due diligence the firm applied. No Custodial account opens before that.
- The platform screens each person against lists of politically exposed persons and of sanctions, when the file is prepared and again while the Customer stays, and a person decides each hit.
- A file is looked at again when there is a reason. A TenantAdmin reads one list of what is due and why, what waits for approval and what was flagged.
- Unusual activity on a Custodial account is put in front of a person, who records what they decided.
- A firm can hand the whole file of a Customer, and a register of all of them, to an auditor or a supervisor.
- A Customer sees what the firm holds about them and what it still needs from them, and nothing of what the firm thinks of them.

---

## 5. Principles

Working rules the plan assumes. Each is open to change in the spec that first needs it.

| # | Principle | Why |
| --- | --- | --- |
| P1 | **The firm decides; the platform records and enforces.** A person of the firm judges that an identity is verified, that a risk is low, that a hit is not a match. The platform keeps what they saw and decided, and holds the gate shut until they have. It never approves a Customer by itself. | The duty is the firm's (§2), and its own risk assessment says what is enough. A platform that decides would be writing the firm's compliance programme. |
| P2 | **Due diligence is not the login.** The state of a Customer's file is its own status, beside `UserStatus` and never inside it. A Customer whose file is open or overdue can sign in and read. | `UserStatus` gates the session (identity-auth). A Customer who cannot sign in cannot see what is asked of them, and `Disabled` already means something else. |
| P3 | **The gate is on what the firm holds.** A due diligence record exists for every Customer. Only a Custodial account waits for its approval. An External account is a record of assets held elsewhere and opens as today. | The platform takes money only into a Custodial account. Whether advice alone needs the same checks is the firm's question (Q2). |
| P4 | **Evidence is kept as it was.** What was approved is a snapshot: the particulars, the evidence, the names of who prepared and who approved, and the time. A change is a new submission beside the old one, never an edit of it. Nothing is deleted by an ordinary flow. | The firm must show later what it knew then (§2). The ledger is corrected the same way, by a new entry (function-plan §5.2). |
| P5 | **As little personal information as the work needs, read by as few as the work needs.** A document number is masked wherever it is not being checked. A copy of a document is read by the people who verify and approve, and each read is recorded. Nothing of a file appears in a log, a report of the ledger or an error message. | Privacy Act 2020, principles 1 and 5 (§2). The payer account of a deposit is masked on store for the same reason (deposit-matching R11). |
| P6 | **Outside parties stay behind ports.** A provider of screening or of identity checks is a party role with a port and a simulator party. No handler of `webapi` calls it; the `worker` does, and the answer is stored before it is used. | ADR 0021 rules 1 to 8. A check that waits for a provider must not hold a request open. |
| P7 | **Two people for the decision.** The person who prepared a file does not approve it, and the person who entered a hit as "not a match" does not confirm it. | The four-eyes rule of the glossary, with the limit its known issue names. |
| P8 | **A Customer is never told what the firm suspects.** The Customer Portal shows the Customer's own particulars and what is still needed. It shows no risk rating, no screening result, no alert and no review note, and no error message of a refused flow names one. | The law forbids telling a person that they were reported (§2). The safe rule for a page is to show none of it. |
| P9 | **No claim.** No page, document or message says that a Customer "is compliant" or "passed AML". A status says what a person of the firm did. | The plan is a summary for planning, not legal advice (§2, §11). The reports of the platform make no claim either ([reports-roadmap.md](reports-roadmap.md) P5). |
| P10 | **What the firm chooses is a setting, not a constant.** How often a file is reviewed, which risk ratings exist and what each asks for come from the firm's own programme. The platform ships a starting value and says that it is only that. | §2: the law asks for a programme built on the firm's own risk assessment and names few numbers; the firm chooses even the scale of its risk rating, and "according to the level of risk" is in most of the sections read. A constant would read as a rule of law. |
| P11 | **A record has parties from the first day.** The particulars and the evidence belong to a party of a record, and one person's record has one party. A trust later adds parties; it does not change the shape. | "Once, not twice" ([README.md](../README.md)): companies and trusts are certain, and particulars hung on the Customer row would have to move. |
| P12 | **The seeds follow, with invented people only.** `TestSeed` and the rich seed hold a file in each status, built from made-up names and generated placeholder images. No seed and no test holds a real document. | rich-demo-seed; the showcase is public (Q16). |

### 5.1 Worked example (illustration, not a contract)

The file of one Customer, a single person, from the first day to the first review. Statuses and words are working names.

| Day | Who | What happens | State of the file | What the platform allows |
| --- | --- | --- | --- | --- |
| 1 | Adviser A | Creates the Customer (name, email, password) | None yet | Sign-in. An External account. A Custodial account is refused |
| 1 | Adviser A | Enters the legal name, the date of birth, the address, and why the Customer is investing and with how much | In preparation | The same |
| 2 | Adviser A | Sees the passport, records its type, country, number and expiry, uploads a copy, and marks name and date of birth as verified from it | In preparation | The same |
| 2 | Adviser A | Submits the file | Submitted. The screening is asked for | The same |
| 2 | The `worker` | Stores the screening answer: no hit | Submitted, screened | The same |
| 3 | TenantAdmin B | Reads the file and the copy, sets the risk rating to low with a reason, approves with standard due diligence | Approved on day 3 by B, prepared by A, rated low | A Custodial account opens. Deposits, orders and withdrawals work as today |
| 400 | Adviser A | The Customer moved. A enters the new address and submits | Approved (the snapshot of day 3) with a change waiting | Unchanged: the approved file stands until the change is decided |
| 401 | TenantAdmin B | Approves the change | Approved on day 401. Both snapshots are kept | Unchanged |
| 700 | The `worker` | The passport's expiry has passed | Approved. A line on the list says so | Unchanged. An expired document reopens nothing by itself (§2) |
| 900 | The `worker` | The Customer's tax residency was changed to `Overseas` the day before, a change the firm's settings name as a reason | Approved, review due | Unchanged. The file is on the list of what is due, with the reason |
| 902 | Adviser A, then TenantAdmin B | A confirms the particulars and adds the new address abroad. B keeps the rating, writes why, and approves | Approved on day 902 | Unchanged |

- No step changed a ledger row.
- The Customer could read their own name, date of birth and address on every day, and "we still need a copy of your identity document" on day 1. They never saw "low" or "no hit" (P8).
- Whether day 900 stops anything is Q4. The recommendation is that a list tells a person, and a person decides.

---

## 6. Items

KY1 to KY11 have an order (§9). KY12 to KY16 are candidates: each is worth doing, and none is needed by another item.

### KY1. The due diligence record and a person's particulars

- **What:** one due diligence record per Customer, with the kind of holder and its parties (P11). In this item the only kind that can be chosen is one person, and the one party is the Customer. The particulars of a person, in working fields: the full legal name, the date of birth, the residential address with its country, and whatever else §2 asks for. About the relationship: its purpose, where the money comes from in the Customer's words, and the deposits and activity the firm expects. An Adviser or a TenantAdmin writes it, with the scope of the Customer routes; the Customer reads their own particulars.
- **Why first:** every later item hangs on a party and its particulars. It is also the first address of a Customer, which the delivery of a statement waits for (reports-roadmap F1).
- **Changes:** a sub-resource of a Customer, as the tax profile is; new tables; the Customer page of the Adviser Portal and the Profile page of the Customer Portal, in the pages item.
- **Depends on:** nothing.
- **Also decide:** Q3 (the kinds of holder, and which are reserved names, as the account types `Property` and `Credit` are); Q15 (how a change is kept); whether the legal name replaces `Users.Name` or stands beside it (recommended: beside; `Name` stays the name the portals show); the shape of an address (recommended: lines and a country from the constant list, since the Customer statement prints lines); whether a phone number belongs here (answered on 2026-12-12: a phone number is wanted, and it goes on the Customer beside the email address, not on the record: §7); whether tax residency moves from the tax profile into the particulars (recommended: no, it stays where the interest run reads it).
- **Amends:** customers, domain-model, database-design, api-design, glossary; function-plan §7.
- **Spec:** [due-diligence-records.md](../features/due-diligence-records.md) (`accepted`, 2026-12-12; landed 2026-12-12). What it decides: a record with submissions and parties from the start, one submission in preparation and one party in this item; the kind of holder on the record, `Individual` only, with `Company` and `Trust` reserved; the particulars as first name, middle names, family name, date of birth and an address of lines and a country; the relationship as purpose, source of funds, expected deposits in a year and expected activity; a write that may be partial and a read that says what is missing; the Customer permissions of today, and the Customer's own read without the relationship; the legal name beside `Users.Name`; tax residency left in the tax profile; no phone number on the record (§7); no page, no seed and no gate. How it answers the questions it was given: Q2 by R4, Q3 by R5 and R7, Q15 by R6 and R8.

### KY2. Evidence of identity

- **What:** for each party, a record of each verification: which particulars it verified, by which method (a document seen with the person present, a certified copy, an electronic source), the documents it rests on (type, issuing country, number, expiry, and for a certified copy who certified it and when), who did it and when. And the files: a copy of a document, uploaded through `webapi` and kept in a store of its own.
- **Why its own item:** it is the first file a person sends to the platform and the first store of documents that identify someone. Its rules are about limits and readers (P5), not about due diligence.
- **Changes:** an upload route with a size limit and a short list of file types; a document store port beside `IReportFileStore`, with its own root and keys; a download route for the people of P5 that records each read; masked document numbers on every other read.
- **Depends on:** KY1.
- **Also decide:** Q7 (where the files live and whether they are encrypted at rest), Q8 (what of a document is stored as fields), Q9 (who reads a copy); whether the platform checks that the evidence adds up to one of the pathways of the identity verification code of practice (§2), or records the method a person chose (recommended: records, P1; the pathways become a help text first and a check later); the check that an identity is not already another Customer's, which the code asks for, and across what it looks (recommended: the Tenant); what an expired document means, since §2 says it reopens nothing by itself; whether a file is scanned for malware before anyone can open it, and by what; what the Customer sees of it (recommended: that a document of a type was received on a date, not the copy).
- **Reads before the spec:** S2 in full.
- **Spec:** [due-diligence-evidence.md](../features/due-diligence-evidence.md) (`accepted`, 2026-12-13; landed 2026-12-14). What it decides: evidence that belongs to a party, as identity documents recorded in fields and written once, copies of them as files, and verifications; a verification as the statement of the person who made it, which keeps the name and the date of birth it verified and is withdrawn, never deleted; four methods, with an electronic check typed by a person until KY9, and no check of a pathway of the code; `unverified` on each party beside `missing`; a document number masked on every read but one, and each read of a full number or of a copy recorded; a document store of its own behind a port, on `webapi` only; one file per upload, a JPEG, a PNG or a PDF of at most 10 MiB, with the upload off unless the host turns it on; the same document number under another Customer of the Tenant shown and not refused; an expired document stored, marked and refused nowhere; the Customer sees the type and the time of each document; no scan for malware, no new permission, no page, no seed and no gate. S2 was read in full for it on 2026-12-13. Its twenty-one points were confirmed as recommended on that day. How it answers the questions it was given: Q7 by R17, R18 and §7.1, Q8 by R9, R10 and R32, Q9 by R1 and R31 to R35 for the particulars and the copies, Q16 by R18.

### KY3. The decision and the gate

- **What:** the status of a due diligence record (working values: in preparation, submitted, approved, declined) and the two actions that move it: the person who prepared the file submits it; a TenantAdmin other than that person approves or declines it, with a note, the level of due diligence that was applied and a risk rating with its reason, which §2 asks for every new Customer. The rating is one of a short list the Tenant holds (P10). An approved file is a snapshot (P4). Then the gate: a Custodial account is opened only for a Customer whose record is approved. And a **restriction**: a mark a TenantAdmin sets on a Customer, with a reason, that stops what Q4 lists until a TenantAdmin lifts it.
- **Why its own item:** it is the first time this plan changes what a flow does. Everything before it can land without touching a Custodial test.
- **Changes:** a third check in the open of a Custodial account (custody-modes R4), with a refusal a portal can explain; a reason on a statement line for a restricted Customer, beside `CustomerDisabled`; the refusals of Q4 on the instructions; a new permission for the approval; `TestSeed`, the rich seed and the fixtures of every Custodial flow (Q5).
- **Depends on:** KY1 and KY2.
- **Also decide:** Q4 (what is stopped, and what is never stopped), Q5 (the Customers and accounts that exist on the day the gate lands), Q6 (who approves), Q11 (a person's rating or a computed one); the list of risk ratings, its starting values (the identity verification code words its steps for low, medium and high, and a firm with another scale maps it to those three: §2) and who writes it (a SystemAdmin with the tenant configuration, or a TenantAdmin); whether an account may open before verification is complete, which §2 allows as an exception (recommended: no); whether a declined file can be prepared again; whether a Customer with a declined file can be disabled while an External account is open; what a refused open says without saying too much (P8); whether reopening a closed Custodial account asks for the gate again.
- **Amends:** custody-modes, accounts, deposit-matching, withdrawals, orders, in-kind-transfers, migration-batches, customers; ADR 0013 for the permission.
- **Spec:** [due-diligence-decision.md](../features/due-diligence-decision.md) (`accepted`, 2026-12-14; landed 2026-12-14). What it decides: a status on each submission and, worked out from it, on the record, with the state of a change that waits beside an approval; submit, return, approve, decline, and a new submission that a person starts or discards; only a record with nothing missing and nothing unverified is submitted, and the evidence does not move while it waits; a TenantAdmin other than the submitter decides, with the level `Standard` and a risk rating that a person sets with a reason; a decided submission kept as it was, with the names, the Adviser of the day and the verifications it rests on; the risk ratings of a Tenant as 1 to 10 names with a band of low, medium or high, written by a SystemAdmin with the Tenant; the gate on opening and on reopening a Custodial account, and nothing else; Customers from before keep everything; a restriction that a TenantAdmin sets and lifts, which stops a new Custodial account, receipts, buy orders, rebalances and transfers in, and never a withdrawal, a sell order, a transfer out or an account closure; the state of a record and the mark of a restriction on the Customer list; two permissions and three problem codes; no page. The sections of the Act, regulation 12AC and the supervisor's risk-rating guidance were read for it on 2026-12-14. Its twenty-four points were confirmed as recommended on that day. One refines the wording of Q4: a restriction refuses a buy order and not a sell order. How it answers the questions it was given: Q4 by R26 to R36, Q5 by R29 and §9.1, Q6 by R1 and R17, Q11 by R19; and Q2 by R26, Q9 by R38 and R40 for a risk rating and a restriction, Q15 by R11 and R20.

### KY4. Pages for the first three items

- **What:** in the Adviser Portal, a section "Due diligence" on the Customer page (the particulars, the evidence with upload and view, the status and its history, submit, approve, decline, restrict) and a list for a TenantAdmin of what waits: files to approve, files in preparation for longer than a number of days, restricted Customers. In the Customer Portal, the Customer's own particulars and status on the Profile page, with what is still needed. On the accounts pages, a reason beside a Custodial account that cannot be opened yet.
- **Why its own item:** the project writes the server first and the pages from a portal spec; and the first three items are not usable by a firm without a page.
- **Depends on:** KY1 to KY3.
- **Also decide:** Q13 (what a Customer sees); whether the list is a page of its own or a card on the Dashboard beside "Waiting for someone"; how a copy of a document is shown (in the page, or as a download only) so that it does not stay in a browser cache.
- **Specs:** one in `adviser-portal/` and one in `customer-portal/`. The first is [adviser-portal-due-diligence.md](../adviser-portal/adviser-portal-due-diligence.md) (`accepted`, 2026-12-14; landed 2026-12-14). What it decides: a tab Due diligence on the customer page, second of six, with the state of the record and its actions, the particulars, the evidence, the submissions and the restriction; a decision card on the tab for a TenantAdmin who did not submit; forms as pages for the record, a document and a verification; a page for one document, where the full number and a copy are fetched only when asked for; a copy shown in the page from memory and not downloaded; the list of what waits as the Customers list with a filter, a count on the nav item Customers and a line in "Waiting for someone", and no page of its own; no count of records in preparation for longer than a number of days, which waits for the settings of KY7; the reason beside a Custodial account that cannot be opened, before the form is sent; no help text on the pathways of the code of practice. It needs three small server changes: a filter of the Customer list by the current submission, because the filter of KY3 does not list a change that waits beside an approval; the prefix `/countries` on the Adviser Portal BFF; and two rules of that BFF's proxy, so that a copy is forwarded without the retry buffer and `no-store` reaches the browser. Its eighteen points were confirmed as recommended on 2026-12-14. How it answers the question it was given: Q13, for the staff, by "The tab Due diligence" and DD1 to DD28. The second is [customer-portal-due-diligence.md](../customer-portal/customer-portal-due-diligence.md) (`accepted`, 2026-12-14; landed 2026-12-14). What it decides, for Q13: a section "Your details" on the Profile page, read only, with the status as "Approved" or "In progress", the legal name, the date of birth and the address, what the adviser still needs, and the type and the day of each identity document; one line on the Dashboard of a Customer with no account; nothing of what the firm thinks, and no word that a record was declined. No server change. Its eight points were confirmed as recommended on 2026-12-14. How it answers the question it was given: Q13 by C101 to C107.

### KY5. Enhanced due diligence

- **What:** the second level of a file. The platform puts in front of the approver the facts it holds that §2 names as reasons: the country of the address, an overseas tax residency, the kind of holder, a hit of the screening (KY6), a risk rating the firm calls high. A person decides that the enhanced level applies and writes why. The file then also holds where the Customer's wealth and the money for this account came from, as statements with evidence of their own, and a verification of the address; and the approval is one the firm's programme reserves for a senior person.
- **Why its own item:** KY3 approves at the standard level, which is the whole file of most people. The enhanced level is where the law leaves most to the firm's judgment, and it is what a trust needs (KY8).
- **Depends on:** KY3. It is better after KY6, whose hits are among its facts, but does not wait for it.
- **Also decide:** which facts only inform and which require the enhanced level before approval; what evidence of a source of wealth is, as fields or as a document with a note; who the senior person is while every approver is a TenantAdmin (Q6); whether simplified due diligence is offered at all (recommended: no; §2 says whom it is for, and a person or a family trust is not among them. The bill of §2 would let a firm apply it where its own risk assessment finds low risk; read again if it passes).
- **Reads before the spec:** S3 in full.
- **Spec:** [due-diligence-enhanced.md](../features/due-diligence-enhanced.md) (`accepted`, 2026-12-14; landed 2026-12-14). What it decides: a submission is prepared at the level `Standard` or `Enhanced`, and an approval is at the level of its submission; a person says that the enhanced level applies, with one or more circumstances of the law (`HighRiskCountry`, `PoliticallyExposedPerson`, `UnusualTransactions`, `AssessedRisk`) and a reason; the source of wealth as a text beside the source of funds, and the firm says which of the two it examines; seven more types of document, the supporting documents, recorded and stored as the documents of KY2; a verification of the address and of a source, which keeps what it verified and carries a note; a record at the enhanced level is ready only when each examined source is stated and verified and the address is verified, with no waiver; three indicators (an address abroad, an overseas tax residency, an earlier rating of the band `High`) that inform and that each decision keeps; one thing that requires the level, a rating the Tenant's list marks with `requiresEnhanced`, which starts as the band `High`; the approval at the enhanced level under a permission of its own, `due-diligence.approve-enhanced`, held by the TenantAdmin, since the platform cannot tell a senior manager from another TenantAdmin; simplified due diligence not offered; nothing new for a Customer to read; no flow, route, table or page. S3 was read in full for it on 2026-12-14. Its twenty-two points were confirmed as recommended on 2026-12-14. How it answers the question it was given: Q6, for the senior person, by R1 and R3. The pages are a portal spec that follows.

### KY6. Screening for politically exposed persons and sanctions

- **What:** a port for a screening provider (a new party role), and a simulator party that plays one, with names its operator can put on a list. When a file is submitted, and again on a schedule while the Customer stays, the `worker` asks the provider about each party and stores the answer. A possible match is a **hit**: a record that a person decides, as a match or not a match with a note, under the four-eyes rule (P7). A confirmed politically exposed person leads to the enhanced level of KY5; a confirmed match on a sanctions list sets a restriction (KY3) and leaves the rest, the freezing and the reporting of §2, to the firm.
- **Why its own item:** it is a new outside party, built the way ADR 0021 says, with an answer that arrives after the request.
- **Depends on:** KY1 and KY3.
- **Also decide:** Q10 (which lists, and whether a provider is needed for them); what is sent to the provider (a name and a date of birth, and to which country: Privacy Act principle 12); what approval does while the answer is missing or the provider is down (§2 lets the check follow the start of the relationship; recommended: a Tenant setting, which starts as "approval waits", and the approver always sees whether an answer is there; a missing party is a normal state, ADR 0021 rule 15); how often the screening is repeated; who may read a hit (Q9).
- **Amends:** simulator, with a new party; ADR 0021 needs no change.

### KY7. Ongoing due diligence: reasons to look again

- **What:** a daily run on the `worker` that puts an approved record on the list of KY4 with a reason. Working reasons, each a Tenant setting (P10): a change the firm named, such as the tax residency, a new address abroad, a new party, or a nominated bank account in another name; a date the firm set for records of a risk rating; a hit of a repeated screening (KY6); an alert (KY10). An expired document is a line of information, not a reason by itself (§2). A person then does one of two things, and both are records: a review, which is a submission like the first one, with the particulars and the evidence confirmed or changed, the risk rating looked at again and a second person's approval; or a decision that no update is needed, with a note.
- **Why its own item:** it is the first run of this plan, and the item where "due" must be told apart from "stopped" (Q4).
- **Depends on:** KY3.
- **Also decide:** Q12 (the settings and their starting values); which changes reopen a file by themselves and which only put a line on the list; whether a decision that no update is needed takes a second person.

### KY8. Companies, trusts and the people behind them

- **What:** the reserved kinds of holder open: a company, a trust, and others the spec names. The particulars of an entity, in working fields: its legal name, its number in a register, its country, its address; for a trust also its kind and the date of its deed. And its parties, each a person or an entity with a role: director, shareholder, trustee, settlor, beneficiary or class of beneficiaries, a person with effective control, a person acting on behalf of the Customer. Each person among them has particulars and evidence as in KY1 and KY2, and is screened as in KY6. An individual Customer can also have a person acting on their behalf, for example under a power of attorney.
- **Why its own item:** it is the largest question of shape in this plan, and the one the family trusts of New Zealand make common.
- **Depends on:** KY1 to KY3, and KY5: a trust takes the enhanced level today (§2; the bill there would end that, and would ask for a trust's beneficiaries at the standard level). KY6 screens the new parties without change if it was written for parties.
- **Also decide:** Q3 (the Customer stays one row and one login; whose login it is); which parties the law asks for and to what depth for each kind of entity (§2: a trust is itself the customer, a beneficial owner is found by control or by more than 25 %, and beneficiaries are named or described by class); a chain of entities; whether one person who is a party of several Customers is entered once or once per record; the tax profile of a company or a trust, whose RWT rates are not those of an individual (interest-run §11); joint holders, which stay out (function-plan §7).
- **Reads before the spec:** S4, S5 and S6 in full, and the guidance on a person acting on behalf (S19); regulations 11, 11A and 12 and section 23(2) of S18 again; principle 3A of S17, because the particulars of a party are collected from the Customer and not from that person.

### KY9. Electronic identity verification

- **What:** a port for a provider of electronic identity checks (a new party role) and a simulator party. A person asks for a check of a party; the `worker` sends the particulars, and the stored answer becomes a piece of evidence of KY2 with the method "electronic". A person still decides whether it is enough (P1).
- **Why its own item:** the documentary path of KY2 is complete without it. It adds a second outside party and a question of consent.
- **Depends on:** KY2.
- **Also decide:** which electronic pathway of the code of practice the port stands for (§2), and what links the answer to the person; whether the first deposit, whose payer name and masked account the platform stores, can be that link, when the gate of KY3 lets no deposit in before approval; the Customer's consent to the check and where it is recorded; what leaves New Zealand; who pays for a check, if a real provider charges per call.

### KY10. Account monitoring

- **What:** rules that read what the Custodial flows already store and raise an **alert** for a person. Working rules, each to be confirmed against §2: a deposit whose payer name is not the Customer's (the bank receipt detail has it); deposits far beyond the activity the file expects (KY1); money that arrives and leaves within a few days; a withdrawal to a nominated bank account verified days ago; an in-kind transfer that changes the beneficial owner. A TenantAdmin reads an alert and closes it with a note, or opens a record of a suspicion: when it was formed, by whom, what was decided, and, when the firm reports it, the date and the reference the firm types in. The platform sends no report.
- **Why its own item:** it is a different kind of work, about what a Customer does and not who they are, and it has the strictest readers of this plan (P8).
- **Depends on:** KY3, whose risk rating lets a rule be stricter for a higher risk.
- **Also decide:** Q17 (how much of this belongs to a platform); whether a rule runs when the flow posts (an outbox event) or in a daily run; thresholds as Tenant settings (P10); who reads alerts (Q9); whether an alert may set a restriction by itself (recommended: never; P1).

### KY11. The file and the register

- **What:** two things a firm hands to someone outside. The **file** of one Customer: every snapshot with its particulars, the list of evidence, the decisions, the screening answers and the reviews, as one document, with the copies beside it. And a **register**, a catalog report of scope `Tenant`: every Customer with the status of the file, the level, the risk rating, the date of the last approval and of the next review, and what is overdue, with the counts a firm's annual report asks for. The user guide of that report (S22, of 2021, older than the single supervisor) asks how many customers the firm had a business relationship with in the year, how many of them are politically exposed persons, how many are trusts or other vehicles for holding personal assets, how many are non-residents, and the share of each type of customer; it asks for no count by risk rating. Each record also shows the date until which it must be kept, and after which it must go.
- **Why last:** it prints what the other items store. It can come earlier with fewer columns.
- **Depends on:** KY3 for a first version; KY5 to KY8 for the full columns.
- **Also decide:** Q14 (retention, and what happens after it); whether the file is a catalog report or a download of its own (a report execution is kept for ever today); who may make it; whether the register's counts are exactly the figures of the annual report, whose current form the spec reads first (it is filled in online and is not public; S22 is its guide); how fast a file can be made, since records are produced within 20 working days of a notice, or sooner when it is urgent (§2).

### Candidates

Not in the order. Each needs its own discussion before it gets a number in §9.

| Item | What | What it needs first |
| --- | --- | --- |
| KY12. A Customer prepares their own file | The Customer types their particulars and sends their documents in the Customer Portal, and an Adviser checks them | A reversal of custodial-roadmap D6, which keeps the Customer Portal read-only. It is how most firms onboard today, and it is the first write of a Customer beyond a report request |
| KY13. Tax self-certification | The countries a Customer is tax resident in and the tax number in each, with the date the Customer certified it, for the exchange of information between tax authorities. §2: it is owed when an account is opened, so it would be a second condition of the gate | The decision of interest-run that the IRD number is not stored. A foreign tax number is the same kind of fact. The current guidance of Inland Revenue, which was not read. Reporting to Inland Revenue stays out |
| KY14. Due diligence done by someone else | A file that rests on another firm's checks: a Customer who arrives in a migration batch from a previous provider, or whose adviser firm and custodian are two firms | §2 on reliance: the firm that relies stays responsible, the other firm hands over the identity information at once and a copy of its verification records within 5 working days of a request, and the class exemption for the customers of a licensed managing intermediary ends at the close of 31 December 2027. And reports-roadmap F5, which asks the same question for reports: whether the firm of a Tenant is the adviser, the custodian or both |
| KY15. A compliance role | A fifth tenant role, or a permission set a TenantAdmin gives to one person: reads hits and alerts, approves the enhanced level | An amendment of ADR 0013; custodial-roadmap D5 says when a separate operations role is worth it. §2: the compliance officer of a firm is an employee who is, or reports to, a senior manager |
| KY16. The end of retention | Removing the copies of documents, then the particulars, of a Customer who left long enough ago | Q14; a definition of when a Customer stops being one (reports-roadmap F2); what a report execution that names the Customer keeps. It is the one candidate the law asks for (§2), with the exception it names: a record may stay while there is a lawful reason to keep it. No record reaches its date before five years after the first Customer has left |

---

## 7. What this plan leaves out

| Item | Where it goes |
| --- | --- |
| The firm's own risk assessment and compliance programme, its compliance officer, the vetting and training of its staff, its audit | The firm's. The platform holds settings that come from them (P10) and a register that helps an audit (KY11) |
| Sending a suspicious activity report or a prescribed transaction report | Out. KY10 records that the firm reported, with the reference it was given |
| Deciding that a Customer is a politically exposed person, is sanctioned, or is high risk | A person of the firm (P1) |
| A real provider of screening or of identity checks | Behind the ports of KY6 and KY9, as real banks are (future-plans §12). Only the simulator is built |
| Reading a document by machine, comparing a face with a photo, a liveness check | Not planned. A provider behind KY9 may do it; the platform stores the answer |
| Advice-side knowledge of a client: goals, risk tolerance, a fact find, suitability, a statement of advice | Not this plan. It is "adviser conduct duties" of future-plans §10 and "Advice documents / SoA" of function-plan §7. §2 has two lines on it so that the two are not confused |
| Due diligence on a firm before it becomes a Tenant, and on its Advisers | The platform operator's own duty, if it has one. Not planned |
| A phone number of a Customer, and other ways to reach them | Wanted (2026-12-12). It is a contact detail, not a particular of a due diligence record: a new number must not wait for a second person's approval. It goes on the Customer beside the email address, in a change to [customers.md](../features/customers.md) that is a slice of its own. No spec yet |
| Households and joint accounts | Not built (function-plan §7). KY8 names joint holders and leaves them out |
| Invitation, multi-factor sign-in, a Customer who registers themself | function-plan §7. KY12 would need the first |
| A request by a person to read or correct what is held about them | The Customer reads their particulars from KY1. A formal request under the Privacy Act is handled by the firm |
| Telling a privacy regulator about a breach | The firm's and the operator's. Not planned |
| A purge | KY16, a candidate |

---

## 8. Questions and recommendations

Every answer was **confirmed** on 2026-12-12 as recommended. The spec named in the last column writes it as a rule and may refine it. Where the check of the law on 2026-12-12 changed a reason, the row says so; no answer changed. One was refined since: Q4, by KY3 on 2026-12-14, and its row says how.

| # | Question | Recommendation | Decided in |
| --- | --- | --- | --- |
| Q1 | Is this plan customer due diligence under the anti-money laundering law only, or everything a firm must know about a Customer? | The first only. Tax self-certification is a candidate (KY13). Suitability is another direction (§7). One domain, "due diligence", with one status | — |
| Q2 | Whose duty does the platform serve: the adviser's, the custodian's, or both? | A Tenant is one firm that advises and holds the assets, and it does its own due diligence on each Customer. The gate is on Custodial accounts (P3); the record is there for every Customer, so a firm that advises on External accounts can use it without the gate. Two firms sharing one file is KY14 | KY1 (due-diligence-records R4), KY3 (due-diligence-decision R26) |
| Q3 | Is a company or a trust a new kind of user? | No. A Customer stays one `User` with one login (function-plan §0). The kind of holder is on the due diligence record, with `Individual` open and the others reserved until KY8. For an entity the login belongs to a person acting on its behalf, who is a party of the record. This answers what ADR 0020 left to "a later KYC domain" | KY1 (due-diligence-records R5, R7), KY8 |
| Q4 | What does a Customer without an approved file lose? | One thing by rule: a Custodial account cannot be opened. With no account there is no deposit reference, so no later flow needs a check of its own. After that, nothing stops by itself: a file that is due for review is on a list. What stops an existing Customer is the restriction a TenantAdmin sets. It refuses new deposits (the line stays in suspense), buy orders, transfers in and a new Custodial account. Refined by KY3 on 2026-12-14: the answer said "orders", and a sell order is not refused, because a holding leaves as cash only after it is sold and the proceeds stay in the account until a second person approves a withdrawal. It does not refuse a withdrawal to a verified nominated bank account or an account closure by itself, because §2 says that a relationship which ends gives the funds back to the customer, and whether that is right in a given case is the firm's decision | KY3 (due-diligence-decision R26 to R36) |
| Q5 | What happens to the Customers and Custodial accounts that exist when the gate lands? | Every Customer who is there on that day has no record and keeps the accounts they have; the gate is on opening. They appear on the list as "no file". They are not the "existing customers" of the Act (§2), and the platform does not say what the firm owes for them. The seeds give their people approved files. Test fixtures get one helper that creates a Customer with an approved file | KY3 (due-diligence-decision R29, §9.1) |
| Q6 | Who approves? | A TenantAdmin other than the person who submitted, with a new permission, as nominated bank accounts are verified. No new role in the first version (custodial-roadmap D5). The known issue of the four-eyes rule applies and is named in the spec. A compliance role is KY15 | KY3 (due-diligence-decision R1, R17), KY5 (due-diligence-enhanced R1, R3: who approves at the enhanced level) |
| Q7 | Where does a copy of a document live? | In a file store of its own behind a port of its own, not in SQL and not in the report store: another root, keys that name no person, and a host setting for the largest file. Whether the files are encrypted at rest by the application or by the volume is decided with deployment.md before a real firm uses it | KY2 (due-diligence-evidence R17, R18, §7.1) |
| Q8 | Is the number of an identity document stored? | Yes, with its type, country and expiry, because the record of a verification is what the firm must keep (§2). It is returned in full only on the read that the verifier and the approver use, and masked on every other. The IRD number stays not stored | KY2 (due-diligence-evidence R9, R10, R32) |
| Q9 | Who reads what? | Three levels. The particulars: whoever can read the Customer today. The copies of documents and the full document numbers: the Adviser of the Customer and a TenantAdmin, each read recorded. Risk rating, hits, alerts and suspicion records: a TenantAdmin only, never the Customer (P8), and never a report of another kind | KY2 (due-diligence-evidence R1, R31 to R35: the first two levels), KY3 (due-diligence-decision R38, R40: a risk rating and a restriction), KY6, KY10 |
| Q10 | Does screening need a provider? | Not by law, as far as §2 was read: for a lower-risk customer a search by a person may be enough, and no list is named as a duty. The port and a simulator party are built all the same, because a provider is how a firm with many Customers takes its reasonable steps, and the bill of §2 would make sanctions a part of every firm's programme, though it names no screening. A firm without a provider records the search a person made, as a hit or as none | KY6 |
| Q11 | Is the risk rating computed? | No. A person sets it and writes why. §2 allows either, and the scale is the firm's. The platform shows the facts it holds and, later, may propose a rating. A computed rating is the firm's risk assessment written in code (P1, P10) | KY3 (due-diligence-decision R19) |
| Q12 | How often is a file reviewed? | When there is a reason. The Act says "regularly" and gives no number (§2), and the supervisor sees no need for a review without a risk-based reason or a trigger. The reasons are Tenant settings; a date per risk rating is one of them, and starts empty for the lowest rating. A firm that reads "regularly" as a calendar sets a date for every rating | KY7 |
| Q13 | What does a Customer see, and may they write? | They read their own particulars, the status in plain words and what is still needed. They write nothing: custodial-roadmap D6 stands, and an Adviser enters everything. Writing is KY12 | KY4 ([adviser-portal-due-diligence](../adviser-portal/adviser-portal-due-diligence.md) for the staff: the tab Due diligence, DD1 to DD28; [customer-portal-due-diligence](../customer-portal/customer-portal-due-diligence.md) for the Customer: C101 to C107) |
| Q14 | How long is a file kept, and what then? | At least 5 years from the end of the relationship, and then it is destroyed unless there is a lawful reason to keep it; the Act names another enactment, carrying on the business and the investigation of an offence as such reasons (§2). Nothing is deleted in the items of the order, which is right for the first five years of any Customer. Each record shows its date, which starts when the Customer stops being one. The removal is KY16 | KY11 |
| Q15 | How is a change of particulars kept? | Each approved submission is a whole snapshot. A change after approval is a new submission; the approved one stands until the new one is approved (§5.1). Not an edit with an audit column | KY1 (due-diligence-records R6, R8: the tables are built for it), KY3 (due-diligence-decision R11, R20) |
| Q16 | May the showcase hold due diligence files? | Only seeded ones of invented people. A host setting turns the upload of documents off, and the showcase runs with it off. The pages say so in place of the upload control | KY2 (due-diligence-evidence R18) |
| Q17 | How much account monitoring belongs to the platform? | Rules over facts the platform already stores, an alert, a person's decision and a record of it. No scoring, no model, no report sent. The first rule is the payer's name on a deposit, because the fact is there today and nobody reads it | KY10 |
| Q18 | One spec per item? | Yes, and KY4 as two portal specs. KY1 and KY2 may share a spec if the document store is small; KY3 does not share one, because it changes other specs | — |

---

## 9. Recommended order and tracking

Each step depends only on earlier steps.

| Step | Item | Closes | Spec | Status |
| --- | --- | --- | --- | --- |
| 1 | KY1 the due diligence record and a person's particulars | The address that reports-roadmap F1 waits for | [features/due-diligence-records.md](../features/due-diligence-records.md) | accepted (2026-12-12); landed 2026-12-12. It changes one working field of KY1: the legal name is a first name, middle names and a family name, not one field. It holds no phone number (§7) |
| 2 | KY2 evidence of identity | — | [features/due-diligence-evidence.md](../features/due-diligence-evidence.md) | accepted (2026-12-13); landed 2026-12-14 |
| 3 | KY3 the decision and the gate | "KYC / AML" of function-plan §7, for one person | [features/due-diligence-decision.md](../features/due-diligence-decision.md) | accepted (2026-12-14); landed 2026-12-14. It refines Q4: a restriction refuses a buy order and not a sell order |
| 4 | KY4 pages for the first three items | — | [adviser-portal/adviser-portal-due-diligence.md](../adviser-portal/adviser-portal-due-diligence.md), [customer-portal/customer-portal-due-diligence.md](../customer-portal/customer-portal-due-diligence.md) | both accepted (2026-12-14); landed 2026-12-14. The first has three small server changes in its "Server part"; the second has none |
| 5 | KY5 enhanced due diligence | — | [features/due-diligence-enhanced.md](../features/due-diligence-enhanced.md) | accepted (2026-12-14); landed 2026-12-14. The pages need a portal spec of their own |
| 6 | KY6 screening | — | — | not started |
| 7 | KY7 ongoing due diligence | — | — | not started |
| 8 | KY8 companies, trusts and the people behind them | "The legal structure of the holder" (ADR 0020); "trusts" of function-plan §7, for due diligence only | — | not started |
| 9 | KY9 electronic identity verification | — | — | not started |
| 10 | KY10 account monitoring | — | — | not started |
| 11 | KY11 the file and the register | Part of "NZ regulation and record retention" of function-plan §7 | — | not started |

KY5 and KY6 can change places. KY8 can move up to step 6 when trusts matter more than screening; it stays after KY5. KY9 can run at any point after KY2, and KY10 at any point after KY3. The candidates KY12 to KY16 get a step when one is chosen.

---

## 10. Existing documents each item touches

| Item | Documents |
| --- | --- |
| KY1 | customers, domain-model, database-design, api-design, glossary, function-plan §7, bff-adviser-portal, bff-customer-portal |
| KY2 | architecture (a second file store), deployment (a volume, the largest upload), production-hosting, reports (§6.3, a reader), api-design, glossary |
| KY3 | tenants (the list of risk ratings), custody-modes, accounts, deposit-matching, withdrawals, orders, in-kind-transfers, migration-batches, account-closure, customers, ADR 0013 (a permission), demo-tenant-seed, rich-demo-seed, rich-seed-outside-development, smoke-test |
| KY4 | adviser-portal (the Customer page, the Dashboard), customer-portal (the Profile page), bff-adviser-portal, bff-customer-portal |
| KY5 | customers, adviser-portal, glossary |
| KY6 | simulator, ADR 0021 (a reader), deployment (a connection and its secret), glossary |
| KY7 | tenants (settings), withdrawals (a new nominated bank account as a trigger), interest-run (a change of tax residency as a trigger) |
| KY8 | customers, interest-run and dividends (the tax profile of an entity), ADR 0020 (a reader), function-plan §7, glossary |
| KY9 | simulator, deployment, glossary |
| KY10 | deposit-matching, withdrawals, in-kind-transfers, outbox, adviser-portal |
| KY11 | reports, adviser-portal-reports, function-plan §6 and §7 |

---

## 11. Sources

Found and read on 2026-12-11. The Act and its regulations are the primary sources. The legislation site refuses a fetch, so a person supplied them: local copies were put in the folder `laws/` at the root of the working copy on 2026-12-11 (the folder is not in the repository; its `INDEX.md` lists each file with its version and where it came from), and §2 was checked against them on 2026-12-12. The summary in §2 comes from the supervisor's guidance, with the sections as the Act has them. The guidance of the Department of Internal Affairs is linked from its page for financial institutions, <https://www.dia.govt.nz/AML-CFT-Financial-Institutions-and-Casinos>.

| # | Source | Read |
| --- | --- | --- |
| S1 | Department of Internal Affairs, "AML/CFT Programme Guidance", July 2026 | Paragraphs 1–182, 199–201 and 219–222 of 63 pages |
| S2 | "Identity Verification Code of Practice 2026" (Gazette, 28 May 2026; in force 1 July 2026), and the Department's fact sheet on it. Local copies in `laws/` | Yes. On 2026-12-12 the introduction, Part 2 and Part 3 again, from the local copy |
| S3 | Department of Internal Affairs, "Enhanced Customer Due Diligence Guidance", updated June 2026 | Paragraphs 19–64, 75–93 and 115–160. In full on 2026-12-14, for KY5, from the local copy (version 2.0) |
| S4 | Department of Internal Affairs, "Beneficial Ownership Guidance", version 2.0, July 2026 | Paragraphs 8–22, 43–45 and 54–62 |
| S5 | Department of Internal Affairs, "Customer Due Diligence: Trusts", July 2026 | Paragraphs 12–26, 31–40, 52 and 60–61 |
| S6 | Department of Internal Affairs, "Customer Due Diligence: Companies", July 2026 | Paragraphs 16–19 and a search by keyword |
| S7 | Department of Internal Affairs, "Frequently asked questions for DIA reporting entities": <https://www.dia.govt.nz/AML-CFT-Frequently-Asked-Questions-for-DIA-Reporting-Entities> | Questions 9 to 24. Question 21 still says an address must be verified, against S1 and S8; it reads as not yet updated |
| S8 | Department of Internal Affairs, newsletter "Statutes Amendment Bill – and changes to AML/CFT Act", 27 November 2025 | Yes |
| S9 | Department of Internal Affairs, "AML/CFT guidance package: Latest guidance updates", September 2026 | Yes, 20 pages |
| S10 | Department of Internal Affairs, the AML/CFT home page and "AML/CFT Legislation" (<https://www.dia.govt.nz/AML-CFT-Legislation>); Ministry of Justice, "Legislative changes", updated 14 July 2026 (<https://www.justice.govt.nz/justice-sector-policy/key-initiatives/aml-cft/legislate-changes/>); Financial Markets Authority, "Financial advice provider", updated 19 November 2026 | Yes |
| S11 | New Zealand Police, Financial Intelligence Unit: the pages on suspicious activity reports, goAML and prescribed transaction reports | The paragraphs on time limits |
| S12 | Department of Internal Affairs, Financial Markets Authority and Reserve Bank, joint letter on the Russia sanctions, 18 March 2022; Department of Internal Affairs, "Assessing Country Risk", July 2026, paragraphs 56–59; New Zealand Police, "Designated terrorist entities"; Ministry of Foreign Affairs and Trade, "UN sanctions" | The letter in full; the others in part |
| S13 | Inland Revenue, "Guidance on the Common Reporting Standard for Automatic Exchange of Information", June 2017, a copy hosted by the OECD | Sections 3.1.1 and 5.3.3 to 5.4. Inland Revenue's own site was offline on the day. Nothing on FATCA was read |
| S14 | Code Committee, "Code of Professional Conduct for Financial Advice Services", version 2, in force 1 November 2025: <https://financialadvicecode.govt.nz/> | The introduction and standards 3 and 4 |
| S15 | Department of Internal Affairs, "Annual AML/CFT Report": <https://www.dia.govt.nz/AML-CFT-Annual-Report> | The paragraphs on the period and the filing dates |
| S16 | Ministry of Justice, "Renewal of the AML/CFT (Class Exemptions) Notice 2018"; the AML/CFT (Class Exemptions) Amendment Notice 2026 Amendment Notice 2026 (LI 2026/346), a local copy | The table of the first. Of the second, Part 5 (customers that are licensed managing intermediaries) in full and the first clause of Part 6. The first amendment notice of 2026, which reissues the other exemptions, is not held |
| S17 | Privacy Act 2020, version as at 8 October 2026, a local copy | Section 22, principles 1, 2, 3, 5, 9 and 13, and the first lines of 3A. Principles 6 and 7, on reading and correcting, and Part 6, on privacy breaches, were not read |
| S18 | Anti-Money Laundering and Countering Financing of Terrorism Act 2009, version as at 1 July 2026; the AML/CFT Amendment Act 2026 (2026 No 16), as enacted; the AML/CFT (Requirements and Compliance) Regulations 2011 and the AML/CFT (Definitions) Regulations 2011, both as at 19 May 2026. Local copies | On 2026-12-12. The Act: in section 5(1) the definitions of beneficial owner, business relationship, customer, existing customer, financial institution, politically exposed person and senior manager; sections 10 to 26 and 29 to 40; sections 46 and 48A; sections 49 to 61; section 156B; Schedule 1, Part 3. Not read: sections 27 and 28 (wire transfers) past their first lines, the rest of subparts 2 and 2A, Parts 3 and 4. The Amendment Act: Part 1 in full. The first regulations: 11 to 15. The second: 5 and 16. The Statutes Amendment Act 2025 and the Supervisor, Levy, and Other Matters Amendment Act 2026 were read only as the history notes of the Act show them. Whether a later version of any of these exists, or an amendment that is not yet in them, was not checked |
| S19 | Department of Internal Affairs: "Customer Risk-Rating" (May 2025), "Acting on Behalf of Others", "Reliance on Another Reporting Entity", "Outsourcing to a Third-Party Agent" and the audit guidance (July 2026); a guidance on identifying a politically exposed person, which S4 cites | "Guidance: Customer Risk-Rating", version 1.0, May 2025, in full on 2026-12-14, for KY3. The others searched by keyword only; the last was not found |
| S20 | Summaries by two law and consulting firms of the amendment bill introduced in 2026 | Second hand, and they disagree on its date. No longer used: S21 is the bill |
| S21 | Anti-Money Laundering and Countering Financing of Terrorism (Omnibus) Amendment Bill, Government Bill 342—1, as introduced, with its explanatory note. A local copy; it shows no date of introduction | The general policy statement; the clause by clause analysis of clauses 1 to 49; the text of clauses 8 to 21. Not law, and it may change before it passes |
| S22 | Department of Internal Affairs, "User Guide: Annual AML/CFT Report" for financial institutions, version 4, June 2021. A local copy. Written for three supervisors; the latest guide on the Department's page on 2026-12-11 | Questions 7.1 to 7.5, on customers. The form itself is filled in online and is not public |
| S23 | Russia Sanctions Act 2022 and Terrorism Suppression Act 2002, both as at 5 April 2025. Local copies | Of the first, the definition of a duty holder in section 5 and section 15. Of the second, the headings of sections 9, 10 and 43 and the first lines of section 43 |
| S24 | AML/CFT (Prescribed Transactions Reporting) Regulations 2016, as at 1 June 2024. A local copy | Regulation 6 |

To read before the specs: for every item, the sections of S18 it rests on, again, with a look at whether the supervisor has made a rule under section 156B and at where the bill S21 stands; S2 in full for KY2 and KY9; S3 for KY5; S4, S5 and S6 for KY8; the wire transfer and prescribed transaction guidance, which the supervisor's page marked as due in November 2026 and had not published on 2026-12-11, for KY10; the current form of the annual report for KY11; the current guidance of Inland Revenue for KY13.
