---
title: KYC roadmap
status: note
language: en
created: 2026-12-11
updated: 2026-12-11
related:
  - ../function-plan.md
  - ../future-plans.md
  - custodial-roadmap.md
  - reports-roadmap.md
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
  - ../known-issues/four-eyes-rule-separates-accounts.md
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
- The rules in §2 are a summary for planning, read on 2026-12-11 from the guidance in §11, not from the Act. Each spec reads its rules again from the primary source and cites it. This file settles no rule, and nothing built from this plan claims that a firm which uses it meets the law. The law changed four times between June 2025 and July 2026 and a further bill is before Parliament (§2), so a rule read for one spec is read again for the next.
- The answers in §8 are recommendations. None is confirmed. The first spec that needs one writes it as a rule and may refine it.
- The order in §9 is a recommendation. When an item gets a spec, or lands, update its row in §9.

---

## 1. Assessment

### 1.1 What the platform knows about a Customer, and what is missing

| The platform holds | Where | What it is for |
| --- | --- | --- |
| A name of 1 to 200 characters, an email address, a status, one Adviser | customers R3, R4, R15 | The login and the Adviser's book. The name is what a person typed; nothing says it is a legal name |
| A tax profile: tax residency (`NewZealand` or `Overseas`), whether the firm holds the IRD number, the chosen RWT rate | interest-run R2; customers §4 | Withholding tax on interest and dividends. The IRD number itself is not stored, and the spec says it is "not a KYC module" |
| Nominated bank accounts: bank name, account name, full number, checked by a second TenantAdmin | withdrawals R1 to R8 | Where a withdrawal may be paid. The check is of a bank account, not of a person |
| On a deposit, the payer's name and the masked payer account as the bank gave them | deposit-matching R11; glossary "Bank receipt detail" | Tracing. Nothing compares the payer with the Customer |
| On an in-kind transfer, the counterparty's holder name and whether the beneficial owner changes | in-kind-transfers R21 | Tracing and the tax year read. Nothing is decided from it |

What a firm that takes on a Customer knows and records, and the platform does not have:

| Missing | Why it matters |
| --- | --- |
| The date of birth and the address of a Customer | They are part of who a person is (§2). The address is also what a Customer statement is sent to ([reports-roadmap.md](reports-roadmap.md) F1) |
| How the firm knows that the person is who they say: which document was seen, by whom, when, or which electronic source answered | The firm must be able to show it for years after the Customer has left (§2) |
| Why the Customer is here: the purpose of the relationship and the activity the firm expects | Without an expectation nothing can be called unusual later |
| What kind of holder a Customer is: one person, a company, a trust | ADR 0020 left it to "a later KYC domain". A trust or a company has people behind it, and they are the ones to know |
| Whether a Customer is a politically exposed person or is on a sanctions list | It changes what the firm must do before it accepts the Customer (§2) |
| How risky the firm judges the Customer to be, and why | Every new customer is to be rated (§2). The depth of the checks and how often they are repeated follow from it |
| A decision: this Customer may be taken on, made by someone other than the person who prepared the file | Today the person who creates a Customer can open a Custodial account for them in the next minute |
| Anything that stops money arriving before that decision | A Custodial account gets its deposit reference when it is opened (client-money-accounts) |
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
| No file comes into the platform from a person. The only file store holds PDFs the `worker` wrote (`IReportFileStore`, the key `{tenantPublicId}/{executionPublicId}.pdf` on a shared volume) | A copy of a passport needs an upload route with limits, and a store whose files are not reports | Q7 |
| Every operator who can read a Customer reads all of that Customer. Nothing records who read what | A copy of an identity document and a screening result need a narrower reader than a name and a balance | Q8, Q9 |
| A Customer is one login and one name. There is no company, no trust, no second person on a Customer | The people behind a trust have nowhere to be recorded, and a company has no date of birth | Q3 |
| The Customer Portal is read-only by decision ([custodial-roadmap.md](custodial-roadmap.md) D6) | A Customer cannot type their own details or send a document. An Adviser enters everything | Q13 |
| A Customer is created with a password and is `Active` at once; invitation is not built (function-plan §7) | A person who is still being checked already has a login. The due diligence status must not be the `UserStatus` | P2 |
| The four roles do not include a compliance officer; operations work goes to the TenantAdmin (custodial-roadmap D5) | The approver, the reader of screening results and the reader of alerts are all the TenantAdmin | Q6 |
| The four-eyes rule compares two person ids, not two people (known issue) | An approval by "another TenantAdmin" is as strong as the firm's care with logins | Q6 |
| No notice reaches anyone. `IEmailSender` is a no-op and there are no in-app notifications | A file that is due is a row in a list for a person who looks | Q12 |
| Nothing is purged, and nothing has a retention period (function-plan §7) | The safe side for the years a record must be kept. The wrong side after them: the law asks that a record is then destroyed (§2) | Q14 |
| The showcase is a public host with seeded people | It must never hold a real person's identity document | Q16 |
| Every functional test and both seeds open Custodial accounts for Customers that have no record | The gate (KY3) changes the fixtures of every Custodial flow | Q5 |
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

A planning summary. The last column names the source in §11. Section and regulation numbers are those the guidance cites; the Act and its regulations were not read (S18).

The model first. A Tenant advises Customers and, for Custodial accounts, holds their money and securities. The supervisor lists financial advice providers, providers of a discretionary investment management service and providers of client money or property services among the businesses with duties under the Anti-Money Laundering and Countering Financing of Terrorism Act 2009 (S10). Such a business is a "reporting entity". Whether a real firm is one is a legal question this plan does not answer.

The law moved in the year before this plan, and is still moving:

| Change | Since | Source |
| --- | --- | --- |
| The Department of Internal Affairs supervises every reporting entity. The Financial Markets Authority no longer publishes guidance on this law | 1 July 2026 | S10 |
| The address of a customer, a beneficial owner or a person acting on behalf is no longer verified in standard due diligence. It is still obtained, and still verified in enhanced due diligence | The Statutes Amendment Act 2025, passed 26 November 2025 | S8; S1 para 64 |
| The check for a politically exposed person, and the verification of a trust's source of wealth or funds, follow the level of risk | An amendment act passed 18 May 2026 | S9; S3 para 143 |
| A new code of practice for verifying identity replaces the one of 2013 | 1 July 2026 | S2 |
| Every new customer gets a risk rating | 1 June 2025 (regulation 12AC) | S1 para 68; S19 |
| A further bill is before Parliament. Law firms say it proposes a simpler path for low-risk customers and rules for sanctions screening set by the supervisor | Not law | S10; S20, secondary only |

| Topic | What the guidance says | Source |
| --- | --- | --- |
| Whom | Due diligence is done on the customer, on any beneficial owner and on any person acting on behalf of the customer (section 11) | S1 para 67 |
| When | Before a business relationship is established. Verification may follow only where it is "essential not to interrupt normal business practice", as soon as practicable, with the risk managed; the supervisor calls it an "exception rather than part of your regular business activity" (sections 16(3), 24(3)) | S1 fn 44; S3 paras 58–59 |
| Standard: obtain | The full name; the date of birth; the relationship to the customer, if the person is not the customer; the address or registered office; a company identifier or registration number (section 15) | S7 Q9 |
| Standard: verify | "Obtain and verify the full name of the customer and their date of birth… You must also obtain the customer's address or registered office, but this does not have to be verified." | S1 para 64 |
| The relationship | Information on the nature and purpose of the proposed business relationship, and enough to decide whether enhanced due diligence applies (sections 17, 21, 25) | S1 para 68 |
| Risk rating | "There is also a requirement to risk-rate any new customer when you conduct standard or enhanced CDD." The firm chooses the scale, and may use "an automated solution" or "a qualitative assessment made by your employee that onboards the customer" | S1 paras 68, 70 |
| Verifying identity | The Identity Verification Code of Practice 2026 is a safe harbour for name and date of birth, not the only way. Four pathways: face to face (one primary photo document such as a passport; or a non-photo primary document with a secondary photo document; or a New Zealand driver licence with one corroborating source); an accredited digital identity service; other electronic sources, most of which also need a "linking mechanism" (a biometric comparison with a liveness test, a first payment from a New Zealand bank account in the customer's name, or a later visit in person); a copy certified by a trusted referee in the twelve months before it is presented. It also asks for a check that the identity is not already in use by another customer | S2 parts 1 and 3 |
| A beneficial owner | A person who has effective control of the customer or owns more than 25 % of it, through any chain. A customer who is one person is treated as their own beneficial owner unless there are grounds to suspect that they act for someone else (section 11(2)) | S4 paras 12–21 |
| A company | The legal name, the registered address, the registration number; its legal form and proof that it exists; its ownership and control structure (regulation 11) | S6 paras 19, 24 |
| A trust | The trust is the customer, not its trustees. Its name and address, its legal form, its control structure, the deed, its settlors and protectors; the name and date of birth of each beneficiary, or a description of each class of beneficiaries for a discretionary or charitable trust or one with more than ten beneficiaries | S5 paras 12–24 |
| Simplified | Only for the kinds of customer the Act lists, such as government bodies and listed companies (section 18). Not for a person or a family trust | S1 para 64 |
| Enhanced: when | Among others: the customer is a trust or another vehicle for holding personal assets; a non-resident from a country with insufficient systems; a company with nominee shareholders or directors; a politically exposed person; a transaction that is complex or unusually large, or a pattern with no apparent purpose; anything the firm itself assesses as high risk (section 22) | S1 para 75; S3 para 28 |
| Enhanced: what | The source of the customer's wealth or of the funds, or both, obtained and verified; the address verified; further measures where that is not enough, senior management approval among them (sections 23, 24; regulation 12AB). For a trust the verification of the source may be left out when the other steps have dealt with the risk, with the reasoning recorded | S3 paras 136–137, 143 |
| Politically exposed person | "A person who in the last 12 months has held a prominent overseas function", with relatives and close associates. Foreign functions only. The check is made "as soon as practicable after establishing a business relationship", by "reasonable steps according to the level of risk involved"; for a lower-risk customer "a simple open-source internet search may be enough". For one who is found: enhanced due diligence and senior management approval to continue (section 26) | S3 para 153; S7 Q20 |
| Sanctions | The guidance read names no duty to screen customers against a list. Under the Russia Sanctions Act 2022 a reporting entity is a "duty holder": beside the asset freeze and the prohibition on dealings, it reports to the Financial Intelligence Unit the assets and services it suspects are those of a designated person; a terrorist designation freezes property and makes dealing with it an offence | S12 |
| If due diligence cannot be completed | The firm must not establish the relationship or carry out a transaction, must end an existing relationship, and considers a report (section 37). When a relationship ends, the High Court has held that the funds go back to the customer, even when a third party paid them in | S1 paras 126–129 |
| Ongoing | Due diligence information and account activity are reviewed "according to the level of risk" (section 31). The supervisor sees no need for a review without a risk-based reason or a trigger: "The expiry of an identity document does not in itself trigger a requirement to update a customer's CDD information." When information is updated, the risk rating is reviewed too. A material change is, in the supervisor's working words, one that could change the customer's level of risk | S1 paras 101–120 |
| Suspicious activity | A report to the Police Financial Intelligence Unit through goAML, as soon as practicable and no later than three working days after there are reasonable grounds for the suspicion. Nobody may disclose a report or that it exists (section 46). Enhanced due diligence done in good faith is not such a disclosure | S1 paras 136–137; S11 |
| Prescribed transactions | A report of a cash transaction of NZD 10,000 or more, or of an international wire transfer of NZD 1,000 or more where the firm is the ordering or the beneficiary institution, within twenty working days | S1 paras 144–145 |
| Records | Identity and verification records, with a copy of the evidence used, for at least 5 years from the end of the business relationship; the records of the relationship and the risk ratings for the same time; transaction records for 5 years. Once the time has passed, the firm must take all practicable steps to destroy a record, unless there is a lawful reason to keep it. Where the two disagree, this law prevails over the Privacy Act | S1 paras 151, 158–163 |
| Reliance | A firm may rely on another reporting entity, on a member of its designated business group or on an agent, under conditions. The firm stays responsible and liable in every case. The class exemptions for customers that are managing intermediaries run to the end of 2027 and are called "no longer considered fit for purpose" | S1 paras 164–182; S16 |
| The firm's programme | A written risk assessment and a written programme based on it; a compliance officer who is an employee and is, or reports to, a senior manager; an independent audit every three years unless the supervisor allows four; an annual report for the year to 30 June | S1 paras 199–201, 221; S15 |
| Personal information | Collected only when needed for a lawful purpose (principle 1); protected by safeguards that are reasonable in the circumstances against loss and against access the agency did not authorise (principle 5); not kept longer than the purposes need (principle 9); the risk of misuse of an identifier is kept small, "for example, by showing truncated account numbers" (principle 13) | S17 |
| Tax self-certification | A financial institution obtains a valid self-certification when a new account is opened, or declines to open it, and takes no deposit before it holds one: name, address, the countries of tax residence, the tax number in each, the date of birth. Read from guidance of 2017 only | S13 |
| Not due diligence: suitability | Financial advice must be "suitable for the client, having regard to the nature and scope of the financial advice", which may ask for the client's financial situation, needs, goals and risk tolerance (standard 3 of the code of conduct for financial advice) | S14 |

What this means for the plan:

- The smallest file that is complete is small: a name and a date of birth that were verified, an address that was written down, why the Customer is here, and a risk rating. KY1 to KY3 hold exactly that.
- The risk rating is part of the first decision, not a later refinement. It belongs to KY3.
- Nothing in the guidance asks for a review on a calendar. What it asks for is a reason: a trigger, or the level of risk. KY7 is therefore a list of reasons for a person, and a decision not to update is a record too.
- A trust is not a later detail. It takes the enhanced level by law, it is the customer itself, and its beneficiaries are named or described. KY8 comes after the enhanced level (KY5), not before.
- The check for a politically exposed person may follow the start of the relationship, and no list screening is named as a duty. KY6 is still worth building, as the way a firm takes "reasonable steps", but the gate of KY3 cannot wait for it by a rule of law.
- A Customer whose due diligence cannot be completed gets their money back. A stop that also stops the way out would be the wrong stop (Q4).
- Records have an end as well as a minimum. "Nothing is purged" is the platform's habit, and here it is not the safe side for ever (Q14, KY16).
- The platform already stores the fact behind one linking mechanism of the code: the payer's name and account on the first deposit. Whether a masked account and a name are enough for it is a question for KY9.

---

## 3. Where we start (2026-12-11)

- A TenantAdmin or an Adviser creates a Customer with a name, an email address and a password. The Customer is `Active` and can sign in.
- The same person can open a Custodial account for that Customer at once, when the Tenant allows the custody mode and has a client money account in the currency. The account has a deposit reference from that moment, and a payment that quotes it is posted as a deposit.
- A withdrawal is paid only to a nominated bank account that a second TenantAdmin verified. That is the one check of a Customer's details the platform has.
- A Customer reads their own tax profile and nominated bank accounts in the Customer Portal and writes nothing but a report request.
- No copy of a document about a Customer is stored anywhere.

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
| P9 | **No claim.** No page, document or message says that a Customer "is compliant" or "passed AML". A status says what a person of the firm did. | The plan read guidance, not the Act (§11). The reports of the platform make no claim either ([reports-roadmap.md](reports-roadmap.md) P5). |
| P10 | **What the firm chooses is a setting, not a constant.** How often a file is reviewed, which risk ratings exist and what each asks for come from the firm's own programme. The platform ships a starting value and says that it is only that. | §2: the law asks for a programme built on the firm's own risk assessment and names few numbers; the firm chooses even the scale of its risk rating. A constant would read as a rule of law. |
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
- **Also decide:** Q3 (the kinds of holder, and which are reserved names, as the account types `Property` and `Credit` are); Q15 (how a change is kept); whether the legal name replaces `Users.Name` or stands beside it (recommended: beside; `Name` stays the name the portals show); the shape of an address (recommended: lines and a country from the constant list, since the Customer statement prints lines); whether a phone number belongs here; whether tax residency moves from the tax profile into the particulars (recommended: no, it stays where the interest run reads it).
- **Amends:** customers, domain-model, database-design, api-design, glossary; function-plan §7.

### KY2. Evidence of identity

- **What:** for each party, a record of each verification: which particulars it verified, by which method (a document seen with the person present, a certified copy, an electronic source), the documents it rests on (type, issuing country, number, expiry, and for a certified copy who certified it and when), who did it and when. And the files: a copy of a document, uploaded through `webapi` and kept in a store of its own.
- **Why its own item:** it is the first file a person sends to the platform and the first store of documents that identify someone. Its rules are about limits and readers (P5), not about due diligence.
- **Changes:** an upload route with a size limit and a short list of file types; a document store port beside `IReportFileStore`, with its own root and keys; a download route for the people of P5 that records each read; masked document numbers on every other read.
- **Depends on:** KY1.
- **Also decide:** Q7 (where the files live and whether they are encrypted at rest), Q8 (what of a document is stored as fields), Q9 (who reads a copy); whether the platform checks that the evidence adds up to one of the pathways of the identity verification code of practice (§2), or records the method a person chose (recommended: records, P1; the pathways become a help text first and a check later); the check that an identity is not already another Customer's, which the code asks for, and across what it looks (recommended: the Tenant); what an expired document means, since §2 says it reopens nothing by itself; whether a file is scanned for malware before anyone can open it, and by what; what the Customer sees of it (recommended: that a document of a type was received on a date, not the copy).
- **Reads before the spec:** S2 in full.

### KY3. The decision and the gate

- **What:** the status of a due diligence record (working values: in preparation, submitted, approved, declined) and the two actions that move it: the person who prepared the file submits it; a TenantAdmin other than that person approves or declines it, with a note, the level of due diligence that was applied and a risk rating with its reason, which §2 asks for every new Customer. The rating is one of a short list the Tenant holds (P10). An approved file is a snapshot (P4). Then the gate: a Custodial account is opened only for a Customer whose record is approved. And a **restriction**: a mark a TenantAdmin sets on a Customer, with a reason, that stops what Q4 lists until a TenantAdmin lifts it.
- **Why its own item:** it is the first time this plan changes what a flow does. Everything before it can land without touching a Custodial test.
- **Changes:** a third check in the open of a Custodial account (custody-modes R4), with a refusal a portal can explain; a reason on a statement line for a restricted Customer, beside `CustomerDisabled`; the refusals of Q4 on the instructions; a new permission for the approval; `TestSeed`, the rich seed and the fixtures of every Custodial flow (Q5).
- **Depends on:** KY1 and KY2.
- **Also decide:** Q4 (what is stopped, and what is never stopped), Q5 (the Customers and accounts that exist on the day the gate lands), Q6 (who approves), Q11 (a person's rating or a computed one); the list of risk ratings, its starting values and who writes it (a SystemAdmin with the tenant configuration, or a TenantAdmin); whether an account may open before verification is complete, which §2 allows as an exception (recommended: no); whether a declined file can be prepared again; whether a Customer with a declined file can be disabled while an External account is open; what a refused open says without saying too much (P8); whether reopening a closed Custodial account asks for the gate again.
- **Amends:** custody-modes, accounts, deposit-matching, withdrawals, orders, in-kind-transfers, migration-batches, customers; ADR 0013 for the permission.

### KY4. Pages for the first three items

- **What:** in the Adviser Portal, a section "Due diligence" on the Customer page (the particulars, the evidence with upload and view, the status and its history, submit, approve, decline, restrict) and a list for a TenantAdmin of what waits: files to approve, files in preparation for longer than a number of days, restricted Customers. In the Customer Portal, the Customer's own particulars and status on the Profile page, with what is still needed. On the accounts pages, a reason beside a Custodial account that cannot be opened yet.
- **Why its own item:** the project writes the server first and the pages from a portal spec; and the first three items are not usable by a firm without a page.
- **Depends on:** KY1 to KY3.
- **Also decide:** Q13 (what a Customer sees); whether the list is a page of its own or a card on the Dashboard beside "Waiting for someone"; how a copy of a document is shown (in the page, or as a download only) so that it does not stay in a browser cache.
- **Specs:** one in `adviser-portal/` and one in `customer-portal/`.

### KY5. Enhanced due diligence

- **What:** the second level of a file. The platform puts in front of the approver the facts it holds that §2 names as reasons: the country of the address, an overseas tax residency, the kind of holder, a hit of the screening (KY6), a risk rating the firm calls high. A person decides that the enhanced level applies and writes why. The file then also holds where the Customer's wealth and the money for this account came from, as statements with evidence of their own, and a verification of the address; and the approval is one the firm's programme reserves for a senior person.
- **Why its own item:** KY3 approves at the standard level, which is the whole file of most people. The enhanced level is where the law leaves most to the firm's judgment, and it is what a trust needs (KY8).
- **Depends on:** KY3. It is better after KY6, whose hits are among its facts, but does not wait for it.
- **Also decide:** which facts only inform and which require the enhanced level before approval; what evidence of a source of wealth is, as fields or as a document with a note; who the senior person is while every approver is a TenantAdmin (Q6); whether simplified due diligence is offered at all (recommended: no; §2 says whom it is for, and a person or a family trust is not among them).
- **Reads before the spec:** S3 in full.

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
- **Depends on:** KY1 to KY3, and KY5: a trust takes the enhanced level (§2). KY6 screens the new parties without change if it was written for parties.
- **Also decide:** Q3 (the Customer stays one row and one login; whose login it is); which parties the law asks for and to what depth for each kind of entity (§2: a trust is itself the customer, a beneficial owner is found by control or by more than 25 %, and beneficiaries are named or described by class); a chain of entities; whether one person who is a party of several Customers is entered once or once per record; the tax profile of a company or a trust, whose RWT rates are not those of an individual (interest-run §11); joint holders, which stay out (function-plan §7).
- **Reads before the spec:** S4, S5 and S6 in full, and the guidance on a person acting on behalf (S19).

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

- **What:** two things a firm hands to someone outside. The **file** of one Customer: every snapshot with its particulars, the list of evidence, the decisions, the screening answers and the reviews, as one document, with the copies beside it. And a **register**, a catalog report of scope `Tenant`: every Customer with the status of the file, the level, the risk rating, the date of the last approval and of the next review, and what is overdue, with the counts by kind and by rating that a firm's annual report for the year to 30 June may ask for (§2; the form was not read). Each record also shows the date until which it must be kept, and after which it must go.
- **Why last:** it prints what the other items store. It can come earlier with fewer columns.
- **Depends on:** KY3 for a first version; KY5 to KY8 for the full columns.
- **Also decide:** Q14 (retention, and what happens after it); whether the file is a catalog report or a download of its own (a report execution is kept for ever today); who may make it; whether the register's counts are exactly the figures of the annual report, which the spec reads first.

### Candidates

Not in the order. Each needs its own discussion before it gets a number in §9.

| Item | What | What it needs first |
| --- | --- | --- |
| KY12. A Customer prepares their own file | The Customer types their particulars and sends their documents in the Customer Portal, and an Adviser checks them | A reversal of custodial-roadmap D6, which keeps the Customer Portal read-only. It is how most firms onboard today, and it is the first write of a Customer beyond a report request |
| KY13. Tax self-certification | The countries a Customer is tax resident in and the tax number in each, with the date the Customer certified it, for the exchange of information between tax authorities. §2: it is owed when an account is opened, so it would be a second condition of the gate | The decision of interest-run that the IRD number is not stored. A foreign tax number is the same kind of fact. The current guidance of Inland Revenue, which was not read. Reporting to Inland Revenue stays out |
| KY14. Due diligence done by someone else | A file that rests on another firm's checks: a Customer who arrives in a migration batch from a previous provider, or whose adviser firm and custodian are two firms | §2 on reliance: the firm that relies stays liable, and the exemptions for intermediaries are being replaced. And reports-roadmap F5, which asks the same question for reports: whether the firm of a Tenant is the adviser, the custodian or both |
| KY15. A compliance role | A fifth tenant role, or a permission set a TenantAdmin gives to one person: reads hits and alerts, approves the enhanced level | An amendment of ADR 0013; custodial-roadmap D5 says when a separate operations role is worth it. §2: the compliance officer of a firm is an employee who is, or reports to, a senior manager |
| KY16. The end of retention | Removing the copies of documents, then the particulars, of a Customer who left long enough ago | Q14; a definition of when a Customer stops being one (reports-roadmap F2); what a report execution that names the Customer keeps. It is the one candidate the law asks for (§2). No record reaches its date before five years after the first Customer has left |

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
| Households and joint accounts | Not built (function-plan §7). KY8 names joint holders and leaves them out |
| Invitation, multi-factor sign-in, a Customer who registers themself | function-plan §7. KY12 would need the first |
| A request by a person to read or correct what is held about them | The Customer reads their particulars from KY1. A formal request under the Privacy Act is handled by the firm |
| Telling a privacy regulator about a breach | The firm's and the operator's. Not planned |
| A purge | KY16, a candidate |

---

## 8. Questions and recommendations

None is confirmed.

| # | Question | Recommendation | Decided in |
| --- | --- | --- | --- |
| Q1 | Is this plan customer due diligence under the anti-money laundering law only, or everything a firm must know about a Customer? | The first only. Tax self-certification is a candidate (KY13). Suitability is another direction (§7). One domain, "due diligence", with one status | — |
| Q2 | Whose duty does the platform serve: the adviser's, the custodian's, or both? | A Tenant is one firm that advises and holds the assets, and it does its own due diligence on each Customer. The gate is on Custodial accounts (P3); the record is there for every Customer, so a firm that advises on External accounts can use it without the gate. Two firms sharing one file is KY14 | KY1, KY3 |
| Q3 | Is a company or a trust a new kind of user? | No. A Customer stays one `User` with one login (function-plan §0). The kind of holder is on the due diligence record, with `Individual` open and the others reserved until KY8. For an entity the login belongs to a person acting on its behalf, who is a party of the record. This answers what ADR 0020 left to "a later KYC domain" | KY1, KY8 |
| Q4 | What does a Customer without an approved file lose? | One thing by rule: a Custodial account cannot be opened. With no account there is no deposit reference, so no later flow needs a check of its own. After that, nothing stops by itself: a file that is due for review is on a list. What stops an existing Customer is the restriction a TenantAdmin sets. It refuses new deposits (the line stays in suspense), orders, transfers in and a new Custodial account. It does not refuse a withdrawal to a verified nominated bank account or an account closure by itself, because §2 says that a relationship which ends gives the funds back to the customer, and whether that is right in a given case is the firm's decision | KY3 |
| Q5 | What happens to the Customers and Custodial accounts that exist when the gate lands? | Every existing Customer has no record and keeps the accounts they have; the gate is on opening. They appear on the list as "no file". The seeds give their people approved files. Test fixtures get one helper that creates a Customer with an approved file | KY3 |
| Q6 | Who approves? | A TenantAdmin other than the person who submitted, with a new permission, as nominated bank accounts are verified. No new role in the first version (custodial-roadmap D5). The known issue of the four-eyes rule applies and is named in the spec. A compliance role is KY15 | KY3 |
| Q7 | Where does a copy of a document live? | In a file store of its own behind a port of its own, not in SQL and not in the report store: another root, keys that name no person, and a host setting for the largest file. Whether the files are encrypted at rest by the application or by the volume is decided with deployment.md before a real firm uses it | KY2 |
| Q8 | Is the number of an identity document stored? | Yes, with its type, country and expiry, because the record of a verification is what the firm must keep (§2). It is returned in full only on the read that the verifier and the approver use, and masked on every other. The IRD number stays not stored | KY2 |
| Q9 | Who reads what? | Three levels. The particulars: whoever can read the Customer today. The copies of documents and the full document numbers: the Adviser of the Customer and a TenantAdmin, each read recorded. Risk rating, hits, alerts and suspicion records: a TenantAdmin only, never the Customer (P8), and never a report of another kind | KY2, KY6, KY10 |
| Q10 | Does screening need a provider? | Not by law, as far as §2 was read: for a lower-risk customer a search by a person may be enough, and no list is named as a duty. The port and a simulator party are built all the same, because a provider is how a firm with many Customers takes its reasonable steps, and a bill may make screening a rule. A firm without a provider records the search a person made, as a hit or as none | KY6 |
| Q11 | Is the risk rating computed? | No. A person sets it and writes why. §2 allows either, and the scale is the firm's. The platform shows the facts it holds and, later, may propose a rating. A computed rating is the firm's risk assessment written in code (P1, P10) | KY3 |
| Q12 | How often is a file reviewed? | When there is a reason. §2 gives no number, and the supervisor sees no need for a review without a risk-based reason or a trigger. The reasons are Tenant settings; a date per risk rating is one of them, and starts empty for the lowest rating | KY7 |
| Q13 | What does a Customer see, and may they write? | They read their own particulars, the status in plain words and what is still needed. They write nothing: custodial-roadmap D6 stands, and an Adviser enters everything. Writing is KY12 | KY4 |
| Q14 | How long is a file kept, and what then? | At least 5 years from the end of the relationship, and then it is destroyed unless there is a lawful reason to keep it (§2). Nothing is deleted in the items of the order, which is right for the first five years of any Customer. Each record shows its date, which starts when the Customer stops being one. The removal is KY16 | KY11 |
| Q15 | How is a change of particulars kept? | Each approved submission is a whole snapshot. A change after approval is a new submission; the approved one stands until the new one is approved (§5.1). Not an edit with an audit column | KY1, KY3 |
| Q16 | May the showcase hold due diligence files? | Only seeded ones of invented people. A host setting turns the upload of documents off, and the showcase runs with it off. The pages say so in place of the upload control | KY2 |
| Q17 | How much account monitoring belongs to the platform? | Rules over facts the platform already stores, an alert, a person's decision and a record of it. No scoring, no model, no report sent. The first rule is the payer's name on a deposit, because the fact is there today and nobody reads it | KY10 |
| Q18 | One spec per item? | Yes, and KY4 as two portal specs. KY1 and KY2 may share a spec if the document store is small; KY3 does not share one, because it changes other specs | — |

---

## 9. Recommended order and tracking

Each step depends only on earlier steps.

| Step | Item | Closes | Spec | Status |
| --- | --- | --- | --- | --- |
| 1 | KY1 the due diligence record and a person's particulars | The address that reports-roadmap F1 waits for | — | not started |
| 2 | KY2 evidence of identity | — | — | not started |
| 3 | KY3 the decision and the gate | "KYC / AML" of function-plan §7, for one person | — | not started |
| 4 | KY4 pages for the first three items | — | — | not started |
| 5 | KY5 enhanced due diligence | — | — | not started |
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

Found and read on 2026-12-11. The Act and its regulations are the primary sources and were not read: the legislation site refuses a fetch, so a person supplies the text when a spec needs it. The summary in §2 comes from the supervisor's guidance, which cites the sections. The guidance of the Department of Internal Affairs is linked from its page for financial institutions, <https://www.dia.govt.nz/AML-CFT-Financial-Institutions-and-Casinos>.

| # | Source | Read |
| --- | --- | --- |
| S1 | Department of Internal Affairs, "AML/CFT Programme Guidance", July 2026 | Paragraphs 1–182, 199–201 and 219–222 of 63 pages |
| S2 | "Identity Verification Code of Practice 2026" (Gazette, 28 May 2026; in force 1 July 2026), and the Department's fact sheet on it | Yes |
| S3 | Department of Internal Affairs, "Enhanced Customer Due Diligence Guidance", updated June 2026 | Paragraphs 19–64, 75–93 and 115–160 |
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
| S16 | Ministry of Justice, "Renewal of the AML/CFT (Class Exemptions) Notice 2018" | The table. What parts 5 and 6 of the notice exempt was not read |
| S17 | Privacy Act 2020, version as at 8 October 2026, a local copy | Section 22, principles 1, 5, 9 and 13. Part 6, on privacy breaches, was not read |
| S18 | Anti-Money Laundering and Countering Financing of Terrorism Act 2009, with the amendments of 2025 and 2026; the AML/CFT (Requirements and Compliance) Regulations 2011; the AML/CFT (Definitions) Regulations 2011 | No |
| S19 | Department of Internal Affairs: "Customer Risk-Rating" (May 2025), "Acting on Behalf of Others", "Reliance on Another Reporting Entity", "Outsourcing to a Third-Party Agent" and the audit guidance (July 2026); a guidance on identifying a politically exposed person, which S4 cites | Searched by keyword only; the last was not found |
| S20 | Summaries by two law and consulting firms of the amendment bill introduced in 2026 | Second hand, and they disagree on its date. Not a source for any rule |

To read before the specs: S18 for every item; S2 in full for KY2 and KY9; S3 for KY5; S4, S5 and S6 for KY8; the wire transfer and prescribed transaction guidance, which the supervisor's page marked as due in November 2026, for KY10; the current guidance of Inland Revenue for KY13.
