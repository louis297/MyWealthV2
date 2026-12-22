---
title: Advice roadmap
status: note
language: en
created: 2026-12-22
updated: 2026-12-22
related:
  - ../function-plan.md
  - ../future-plans.md
  - kyc-roadmap.md
  - custodial-roadmap.md
  - reports-roadmap.md
  - performance-roadmap.md
  - advisory-fee-roadmap.md
  - ../features/fact-finds.md
  - ../features/portfolios.md
  - ../features/rebalances.md
  - ../features/orders.md
  - ../features/customers.md
  - ../features/due-diligence-records.md
  - ../features/due-diligence-review.md
  - ../features/due-diligence-decision.md
  - ../features/compliance-role.md
  - ../features/net-worth.md
  - ../features/customer-performance.md
  - ../features/advisory-fee-accrual.md
  - ../features/reports.md
  - ../features/trade-confirmation.md
  - ../features/customer-statement.md
  - ../features/instruments.md
  - ../customer-portal/customer-portal.md
  - ../adviser-portal/adviser-portal.md
  - ../adviser-portal/adviser-portal-portfolios.md
  - ../adviser-portal/adviser-portal-dashboard-work-first.md
  - ../adr/0013-roles-authorization-single-user-table.md
---

# Advice roadmap

This document plans what the platform keeps so that a firm can show what it advised a Customer to do and why the advice suited that Customer. It opens the row "Advice documents / SoA" of [function-plan.md](../function-plan.md) §7 and the direction of [future-plans.md](../future-plans.md) §14. Nothing of it is built.

Today an Adviser assigns a model portfolio to a Custodial account, and the platform trades the account towards it. Nothing says what the Customer wants the money for, how much risk the Customer can bear, why this portfolio and not another, or what the Customer was told. A firm that gives financial advice must be able to show all of that later, for each Customer. This plan adds the record of what the firm learned about a Customer for its advice, the risk profile, the advice itself with its reasons, what the Customer was given, and the look at the advice again while the Customer stays.

How to use this document:

- It is a `note`, not a build contract. Each item in §6 needs its own discussion and Feature Spec before any work starts. Do not create tables, routes, permissions or handlers from this file.
- Names in this file are working names. They become glossary terms only when a spec adopts them. Three need care. The law and the code of conduct say "client" for the person who is advised; that person is the platform's **Customer**, and the glossary uses "client" only in *client money account*, the firm's trust account, so this plan says Customer. A **risk rating** is already the anti-money laundering rating of a due diligence record, which a Customer is never told; the advice side says **risk profile**, and the two are never mixed (P3). "Statement of advice" is not a term of anything read for this plan (§2); this plan says **advice record** for what the platform stores and **advice document** for the PDF a Customer is given.
- The rules in §2 are a summary for planning, read on 2026-12-22 from the sources in §11. **The Financial Markets Conduct Act 2013 was not read**: the platform holds no copy and the legislation site refuses a fetch (§11.1). Every section number of that Act in this file is taken from the code of conduct, the regulations or the regulator's guidance, and is marked so. Each spec reads its rules again from the primary source. This file settles no rule, and nothing built from this plan claims that a firm which uses it meets the law.
- The answers in §8 were **confirmed** on 2026-12-22, every one as recommended. They are what the items in §6 assume. AD1 has written Q4, Q10, Q11, Q13, Q15 and Q16 as rules, as far as they concern a fact find (§8, last column). The first spec that needs one writes it as a rule and may refine it. The smaller points under "Also decide" in §6 are not part of that confirmation; each spec settles its own.
- The order in §9 is a recommendation. When an item gets a spec, or lands, update its row in §9.

---

## 1. Assessment

### 1.1 What the platform knows for advice, and what is missing

| The platform holds | Where | What it is for, and what it lacks for advice |
| --- | --- | --- |
| A Customer with one Adviser | customers | Who is advised and by whom today. No history of which Adviser a Customer had (valuation-history R4) |
| A due diligence record: who the Customer is, the purpose of the relationship, the source of funds, the expected deposits and activity, at the enhanced level the source of wealth | due-diligence-records §4.4, R12 | Kept for the anti-money laundering law. It holds no occupation, income, assets, debts, goals, investment experience or risk tolerance. A Customer does not read the relationship part (R24) |
| A tax profile: tax residency, whether the firm holds the IRD number, the RWT rate | interest-run R2–R8 | Withholding. It holds no income and no prescribed investor rate |
| Net worth now, with External accounts, per currency and folded | net-worth R3, R5, R10 | What the Customer has on and off the platform, as far as accounts were entered. Liabilities are always empty: `Property` and `Credit` accounts cannot be opened (function-plan §5.1) |
| The value of the Custodial accounts of a Customer over time, and their return | valuation-history R3; customer-performance R2 | The past. Nothing looks forward: no expected return, no inflation, no projection |
| Model portfolios: a name, a base currency, target weights and rebalance settings | portfolios §5, §6 | What can be recommended. A portfolio has no description, objective or level of risk, and an Instrument has no asset category (reports-roadmap F5 lacks the same) |
| An assignment of a portfolio to a Custodial account: who assigned and when, `Active` or `Removed` | portfolios R4, R5 | That it was done. No reason, no note, no link to any advice; a removed row has no day and no person, and no read gives the history |
| "Assigning a portfolio is the mandate": the service is discretionary, and no consent of the Customer is recorded per rebalance | rebalances §11 point 3 | An accepted decision. No record that a Customer gave the mandate, of its limits, or of what the Customer was told before. A non-discretionary assignment "can be added later" (custodial-roadmap O3) |
| An order with an optional memo that a Customer does not read | orders R6, R15 | An internal note. Nothing marks an order as advised or as the Customer's own instruction |
| The advisory fee: one schedule per Tenant and currency, shown to the Customer on the account page | advisory-fee-accrual R2, R4; customer-portal-advisory-fees | The fee of the service. No record that a Customer was told the fee before the advice, and no document says it |
| The lines a document prints about the firm | glossary "Firm details" | A name, an address, a contact and one free line. Nothing about a licence, a dispute resolution scheme or a complaints process |

### 1.2 Is the project ready

**Yes. Most of what the plan needs exists as a pattern. Three things are new: figures that look forward, a questionnaire with a score, and a record about a Customer that the Customer reads in full.** Checked on 2026-12-22 in the docs:

| Need | State | Where |
| --- | --- | --- |
| Who may write for a Customer | Exists: the Customer's Adviser, a TenantAdmin; another Adviser's Customer is 404 | customers R1, R17 |
| A record that is kept as it was when it was used | Exists as a pattern: a decided submission of a due diligence record is a snapshot | due-diligence-decision R20 |
| A look at a record again, with reasons and a list | Exists: review reasons raised once per fact by a daily job or by hand, closed by a new approval or a no-update decision, with a list and a count | due-diligence-review R4–R29, R39 |
| A setting of the firm with a starting value | Exists twice: the list of risk ratings, written by a SystemAdmin with the Tenant; and the advisory fee schedule, written by a TenantAdmin, dated, never changed once in effect | due-diligence-decision R23, R24; advisory-fee-accrual R5–R7 |
| A PDF for a Customer, stored for good and read in the Customer Portal | Exists: the report pipeline, with a document made once by an event | reports §6.3; trade-confirmation R5–R8, R14, R33 |
| A place for work that waits | Exists: a list with a count in the nav and a line of the Dashboard panel "Waiting for someone". An Adviser has one line today | adviser-portal-dashboard-work-first WF6–WF8 |
| A write by the Customer | Does not exist. The Customer Portal is read-only by a decision (custodial-roadmap D6); the first write of a Customer is candidate KY12 of the KYC roadmap | customer-portal C7–C9 |
| A second person for advice | Not needed by anything read (Q5). The four-eyes rule exists if a firm wants it | glossary "Four-eyes rule" |
| An outside party | None. No item of the order needs a port or a simulator party | — |

### 1.3 One feature or several

**Several.** Ten items in an order and eight candidates. Reasons:

1. **What the firm learned, what it advised and what it gave are three records with three lives.** A fact find is corrected often. An advice record is written once and kept. A disclosure is given once and again only when it changes.
2. **One item changes an accepted flow.** Linking an assignment to its advice touches portfolios and its tests, as the gate of the KYC roadmap touched the opening of an account. It is accepted by itself.
3. **The projection is the algorithm of the plan.** It is worked out by hand first, as function-plan §8 asks, and it depends on nothing but the fact find.
4. **A firm can use the first four items without the rest.** A fact find, a risk profile and a written recommendation are what an adviser keeps in a client file today.

### 1.4 Does it need tables or a run

**Tables, yes. A run, one.**

- Tables: the fact find of a Customer and its goals, the questionnaires of a Tenant and the answers of a Customer, the advice records with their recommendations, what was disclosed and when, the review reasons. Each is locked in the spec of its item, not here.
- A run: a daily look for a reason to review advice (AD10), on the `worker`.
- No port and no outside party.

No item of this plan posts to the ledger or changes a figure. One item may refuse an assignment (AD5), and only when the firm turns that on.

---

## 2. The rules in short

A planning summary. The last column names the source in §11. "The Act" is the Financial Markets Conduct Act 2013, which was **not read** (§11.1); where a row names a section of the Act, the source in the last column is where the number comes from. "The Code" is the Code of Professional Conduct for Financial Advice Services, version 2, in force 1 November 2025. "The Regulations" are the Financial Markets Conduct Regulations 2014 as at 1 July 2026.

The model first. A Tenant is one firm. It gives advice through its Advisers, and for Custodial accounts it also decides the trades of an assigned account and holds the assets. Three licensed services may be in play: a financial advice service, a discretionary investment management service (DIMS) and a client money or property service. Whether a real firm needs which licence is a legal question this plan does not answer (Q2).

| Rule | What it says | Source |
| --- | --- | --- |
| Who the rules protect | The duties of the Act and the Code are about regulated financial advice given to a retail client. Advice to a wholesale client is outside them; what makes a client wholesale is in the Act | S1 introduction; S2 r 229B. The definition: not read |
| What advice is | A recommendation or an opinion about acquiring or disposing of a financial advice product, and also **designing an investment plan**: advice based on the client's overall current and future financial situation and investment goals, with at least one recommendation on how to reach them. A recommendation to keep what the client has is advice too. Shares, managed funds and "DIMS facilities" are financial advice products | S6 (citing the Act ss 6, 7, 431C(1)(c)); S5 p. 8 |
| Nature and scope first | A person must not give advice unless they took reasonable steps to ensure that the client understands the nature and scope of the advice, with its limits. The regulator found files where it was discussed only after the advice | The Act s 431J, as S1 standard 4 and S5 pp. 9–10 give it |
| Suitable advice | Advice must be suitable for the client, having regard to its nature and scope. That includes reasonable grounds: for the strategy, the assumptions, the product, and "the client's circumstances that are relevant to the financial advice, such as their financial situation, needs, goals, and risk tolerance". By the nature and scope a detailed analysis may be needed, or assumptions from the client's characteristics may do. A comparison of products rests on an assessment of each | S1 standard 3 |
| The client understands | Reasonable steps so that the client understands the content, the risks and the consequences of the advice and the nature of any ongoing service, enough to decide whether to follow it, whether its assumptions about them are right, and whether the fees and costs of following it, "such as those of any financial advice product or platform", are acceptable | S1 standard 4 |
| Client information | Everything held about a client, the advice included. Used only to give the advice, for a directly related purpose, as the law requires or as the client agreed; kept only as long as one of those needs it; protected so that only authorised people of the firm read it | S1 standard 5 |
| Who may advise | General competence for any advice; the investment strand of the Level 5 certificate, or an equal, for designing an investment plan and for product advice on investments; learning planned and done each year | S1 standards 6 to 9 |
| The duties a disclosure must name | To meet the Code's standards of competence (s 431I), to give priority to the client's interests (s 431K), to exercise care, diligence and skill (s 431L), and to meet the Code's standards of conduct and client care (s 431M). A provider takes all reasonable steps so that the people it engages comply (s 431Q) | S2 Sch 21A cl 4(1)(l), cl 6(1)(h); S1 standard 3. The sections themselves: not read |
| Disclosure when the nature and scope is known | Given then, or as soon as practicable: the types of products the advice will be about; whether only the products of particular providers, and which; material limits of the advice; a reliability event of the provider or the adviser in the last 5 years; that the adviser is a financial adviser, on whose behalf, and the adviser's name; the fees for the advice, when they are payable and their amount or how it is worked out; conflicts of interest and how they are managed; each commission or incentive | S2 r 229D, Sch 21A cl 5 |
| Disclosure when the advice is given | Before or with the advice: the fees not yet stated; a statement that acting on the advice will or may cost fees; conflicts and commissions not yet stated; how to complain, the firm's complaints process and its dispute resolution scheme; the duties above. An earlier item that changed materially is given again or the change is explained | S2 r 229E, Sch 21A cl 6 |
| Not twice | Information a client already has, and that has not changed materially, need not be given again; the client may ask for it. A change is material if a reasonable client would expect it to influence the decision to seek the advice or to act on it | S2 rr 229B(3), 229G |
| Form | Clear, concise and effective; prominent among other information; free of charge. If not given in writing, the client is told that it is available in writing, and gets it on request | S2 rr 229H, 229I |
| Public information | A provider with an Internet site shows there its licence, the products it advises on, its limits, its fees, its conflicts, how to complain and its duties | S2 r 229C, Sch 21A cl 4 |
| A complaint | Within 2 working days of a complaint the provider gives an overview of its complaints process and the details of its dispute resolution scheme. A licence condition asks for a process and a record of every complaint with the dates of each action | S2 r 229F; S3 condition 2 |
| Records | A licence condition: adequate records, made in good time, in a form that keeps their integrity; among them "a record of all regulated financial advice given to retail clients"; produced within 10 working days; kept **at least 7 years from the latest of** the day the record was made, the day the advice was given, the day a later record relies on it, and the end of the life of the product advised on. The clients must have consented to the regulator reading the records | S3 condition 1 |
| What a client file shows | The nature and scope of the advice; the information received from the client and the recommendations made; the basis of the recommendations; the benefits and risks of following them; that the client understood; any ongoing reviews; the disclosures and the complaints information given; how the duties were met, for example priority to the client's interests | S4 |
| What the regulator found | Of more than 500 files: advisers who made no risk tolerance assessment before investment advice; recommendations outside a client's risk tolerance with no rationale; growth funds for people close to retirement without the risks explained; missing records of the grounds of advice, of disclosure, of the talk about risks and of the steps to check that the client understood. In a review it asks for "client 'fact finds' and written explanations of the advice" | S5 pp. 11–12, 15, 22–23, and its information sheet |
| Nothing says "statement of advice" | Nothing read prescribes a document of advice or its content. The disclosure has prescribed content; the advice has a duty to be suitable, to be understood and to be recorded | S1, S2, S3 |
| A discretionary service | A firm that decides the trades of a client's portfolio under an authority is a DIMS provider and needs a DIMS licence. Its **investment authority** says which investments it may make and how much of each type; a break of a limit is reported. Before a retail investor grants the authority, the provider makes available an **investment proposal**: the authority and the strategy with its objectives and target mix; for a strategy based on a model portfolio, a pie graph by asset category and its 10 largest assets; the past return of the strategy; fees and costs; risks. The client agreement says how the authority may change and gives a right to end it without penalty | S7; S2 rr 206, 225, 226, Sch 21 cl 25–32 |
| Advice to enter a discretionary service | "Any financial advice to enter a DIMS must be provided by a financial adviser or financial advice provider." A DIMS licensee may give its existing clients incidental advice, such as on the scope of an authority, with procedures that give a like protection | S7 condition 2 |
| A projection with published assumptions | For the yearly statement of a KiwiSaver member the Regulations fix a formula and its assumptions: inflation 2%; a return by the type of fund of 1.5% (defensive), 2.5% (conservative), 3.5% (balanced), 4.5% (growth) and 5.5% (aggressive); wage growth of 3.5% on the contributions; to age 65; then a weekly amount to age 90 at 2.5%; every figure in today's dollars, the lump sum rounded to $1,000 and the weekly amount to $10. It binds KiwiSaver schemes only. Here it is a published method whose numbers can be checked | S2 r 71AA, Sch 7A |
| No rule for a questionnaire | Nothing read says how risk tolerance is asked or scored. One public example: the Sorted investor profiler asks 7 questions, gives each answer a score, and reads a sum of 5 to 45 as defensive, 46 to 61 as conservative, 62 to 75 as balanced, 76 to 90 as growth and 91 to 100 as aggressive, the five names the Regulations use for a type of fund | S8 |

---

## 3. Where we start (2026-12-22)

- An Adviser or a TenantAdmin creates a model portfolio with a name, a base currency and target weights. An Adviser assigns it to an Open Custodial account of a Customer assigned to them.
- Assigning proposes a rebalance at once. A person of the firm confirms it, and the platform trades. A change of the weights proposes a rebalance for every assigned account.
- The assignment keeps who assigned and when. It keeps no reason.
- The Customer reads the account, its holdings, its orders, its fees and its return in the Customer Portal, and reads nothing about why the account is invested as it is.
- No goal, income, debt, experience or risk tolerance of a Customer is stored anywhere.
- No document of the platform says what the firm advised. Two documents say that they are not advice (trade-confirmation R22; performance-report §4).

---

## 4. Target

- A firm records what it learned about a Customer for its advice: the financial situation, the needs and the goals, and when the Customer said so.
- A Customer has a risk profile that rests on answers to the firm's own questions, with a score the platform works out and a person's reason when they depart from it.
- A model portfolio says what it is for and which risk profiles it suits.
- Each piece of advice is a record: its nature and scope, what it rested on, what was recommended and why, the risks, and what the Customer decided. It is kept as it was given.
- The platform marks advice that does not match the Customer's risk profile, and an assignment that follows no advice. The firm chooses whether the mark stops anything.
- A Customer is given the firm's disclosure once and again when it changes, and the platform shows when.
- A Customer reads the advice as a document in the Customer Portal, with a projection of what it may lead to and the assumptions behind it.
- Advice is looked at again when there is a reason, and an Adviser reads one list of what is due.

---

## 5. Principles

Working rules the plan assumes. Each is open to change in the spec that first needs it.

| # | Principle | Why |
| --- | --- | --- |
| P1 | **A person advises; the platform records, works out and marks.** The platform adds up a score, compares a profile with a portfolio and projects a balance. It never chooses a portfolio for a Customer and never says that advice is suitable. | The duty is on the person who gives the advice (§2). A platform that recommends is giving advice itself, which is candidate AD17 and a different product. kyc-roadmap P1 says the same of due diligence. |
| P2 | **What was given is kept as it was.** An advice record, once given, is a snapshot: the fact find, the answers, the profile, the weights of the portfolio, the fees, the names of the people and the time. A later change is a new record beside it. | The firm must show later what it advised and on what grounds (§2, records). The fact find and the portfolio both change afterwards. |
| P3 | **Advice is not due diligence.** The fact find is its own record beside the due diligence record. A risk profile is never called a rating, and the anti-money laundering rating appears in no advice record, document or page of this plan. | Two laws and two purposes; the Code limits client information to the purpose it was collected for (§2). The KYC roadmap drew the same line from its side (kyc-roadmap §7, Q1). |
| P4 | **The Customer reads their advice.** The fact find, the answers, the risk profile and the advice document are all shown to the Customer. | The advice is for the Customer, and the Customer must understand it (§2). This is the opposite of kyc-roadmap P8, which hides what the firm suspects; the two records are separate so that both rules can hold. |
| P5 | **A mark before a stop, and the firm chooses.** A mismatch and an assignment without advice are marked. A Tenant setting may turn a mark into a stop. Which questions are asked, which profiles exist, what a portfolio suits and how often advice is reviewed are settings with a starting value. | Nothing read fixes them (§2). A constant would read as a rule of law (kyc-roadmap P10). Customers who were there before must not lose a flow on the day an item lands. |
| P6 | **No claim.** No page or document says that advice "is suitable" or "meets the Code". A status says what a person of the firm did. | The plan is a summary for planning (§2, §11). reports-roadmap P5 and kyc-roadmap P9 make no claim either. |
| P7 | **A figure that looks forward shows its assumptions.** A projection prints the return, the inflation and the contributions it assumed, says that it is an estimate, and is in today's dollars. | The Code names "any assumptions underlying the financial advice" as a ground of the advice, and the form of the Regulations for a projection does all three (§2). |
| P8 | **Figures the platform has are read, not typed.** The value of the accounts, the holdings, the fee schedule and the return come from their reads at the time, and the advice record keeps what they said. | One figure, one source. A typed copy of a balance would disagree with the ledger on the next day. |
| P9 | **The Customer Portal stays read-only.** Every item of the order is written by a person of the firm on the Customer's behalf. A Customer who answers for themselves is a candidate (AD11). | custodial-roadmap D6 is an accepted decision; its reversal is a decision of its own, as kyc-roadmap Q20 says. |
| P10 | **The seeds follow, with invented people only.** `TestSeed` and the rich seed hold a Customer at each stage, from made-up facts. | rich-demo-seed; the showcase is public. |

### 5.1 Worked example (illustration, not a contract)

One Customer, a single person aged 40, from the first meeting to the first review. Statuses and words are working names. The numbers are worked out here once and again in the spec of their item.

| Day | Who | What happens | What the platform holds |
| --- | --- | --- | --- |
| 1 | Adviser | Meets the Customer. Records the nature and scope: "an investment plan for retirement savings held on the platform; no advice on insurance, debt or property". Marks the disclosure of r 229D as given, by email | An advice record in preparation; a disclosure line with its day and channel |
| 1 | Adviser | Writes the fact find: income, spending, a mortgage, savings of $50,000 to bring to the platform, one goal "retire at 65", able to add $6,000 a year | Fact find, version 1 |
| 1 | Adviser | Enters the Customer's answers to the firm's 7 questions. The platform adds the scores: 15 + 0 + 40 + 15 + 5 + 7 + 4 = 86, which the firm's ranges read as "Growth" | Answers, the questionnaire version, the score 86, the profile "Growth" |
| 3 | Adviser | Recommends the portfolio "Growth 80/20" for a new Custodial account, with the reasons, the risks, and one alternative considered. The portfolio suits "Growth", so there is no mark | A recommendation line |
| 3 | Platform | Projects the goal with the starting assumptions of the firm (return 4.5%, contributions growing 3.5%, inflation 2%): $535,585 at 65, which is $326,000 in today's dollars, or about $270 a week to age 90 | A projection with its assumptions |
| 3 | Adviser | Gives the advice. The platform makes the advice document; the Customer reads it in the Customer Portal | The advice record, given; a stored PDF |
| 5 | Adviser | Records that the Customer accepts, by phone. Opens the account and assigns the portfolio, naming the advice record | The decision; an assignment that follows the advice |
| 370 | `worker` | The firm's review interval of 12 months has passed. A review reason is raised | "Advice due for review" on the Adviser's list |
| 372 | Adviser | Talks to the Customer. Nothing changed. Records that no new advice is needed, with a note | The reason, closed |

---

## 6. Items

AD1 to AD10 have an order (§9). AD11 to AD18 are candidates: each is worth doing, and none is needed by an item of the order.

### AD1. The fact find

- **What:** one fact find per Customer: the financial situation (income, spending, assets and debts off the platform, as lines with an amount and a currency), the needs in words, investment experience, and goals, each with a name, an amount, a day and how much it matters. Written a part at a time by the Customer's Adviser or a TenantAdmin, with the day the Customer said it. The read shows the net worth of the platform beside it (P8) and says what is still missing. The Customer reads their own.
- **Why first:** every later item rests on it, and it is what the regulator asks for first (§2).
- **Changes:** a sub-resource of a Customer, as the due diligence record is; new tables; nothing else.
- **Depends on:** nothing.
- **Also decide:** Q10 (its own record, not a part of the due diligence record); how a change is kept (recommended: versions, each kept once an advice record used it, P2); which facts are fields and which are text (recommended: few fields, since the nature and scope of advice differs, §2); whether a company or a trust has one (Q16); which currency a line is in, and whether the lines are folded as net worth is.
- **Amends:** customers, api-design, domain-model, database-design, glossary; function-plan §7.
- **Spec:** [fact-finds.md](../features/fact-finds.md) (`accepted`, 2026-12-22; not landed). What it decides: one fact find per Customer with four parts, the financial situation (lines of the kind `Income`, `Spending`, `Asset` or `Debt` with a name, an amount and a currency, what the Customer can put aside in a year, and a note), the needs and the investment experience as texts, and 1 to 20 goals with a name, an importance and, when given, an amount in today's money and a target date; each part with the day the Customer said it. A fact find has versions: one working version in this slice, which every write replaces, and AD4 keeps the version an advice record rests on. A goal has an id that stays. The reads work out which parts are missing, the sums of the lines per currency, not folded, and show the net worth of the Customer beside it. The Customer's Adviser and a TenantAdmin write with the Customer permissions of today, a ComplianceOfficer reads with `due-diligence.manage`, and the Customer reads all of their own. Nothing is copied from or to the due diligence record. Three routes, one script with five tables; no permission, event, job, page or seed. Its twenty points were confirmed as recommended on 2026-12-22. **It was written without the Act** (§11.1): its point 1, confirmed with the rest, accepts it on what the Code and the regulator's guidance say, since no rule of it rests on a section of the Act. It answers the item's "Also decide": versions kept by use (its R5), few fields (R9 to R15), the same fact find for a company or a trust (R4), a line in any enabled currency and no fold (R9, R21).

### AD2. The risk profile

- **What:** the questionnaires of a Tenant: questions, answers with a score, and the ranges of the sum that give each risk profile of the Tenant's list. The answers of a Customer to one version, the score the platform works out, and the profile it gives. A person may set another profile than the score gives, with a reason. A profile has a day and a version, and an older one is kept.
- **Why its own item:** it is the first score the platform works out about a person, and the firm's own instrument: its questions belong to the firm (P5).
- **Changes:** two settings of a Tenant, the list of risk profiles and the questionnaire; a sub-resource of a Customer.
- **Depends on:** nothing. It can run beside AD1.
- **Also decide:** Q6 (who writes a questionnaire, and that a version in use never changes); Q7 (the list of profiles and its starting names); whether the starting questionnaire is the public example of §2 or an invented one (recommended: invented, with the same shape; the example is another publisher's text); whether time horizon and capacity for loss are questions or separate facts that cap the profile; how long a profile is good for (AD10).
- **Reads before the spec:** S8; a published method if one is wanted (§11.1).

### AD3. What a portfolio is for

- **What:** a model portfolio gets a description, an investment objective, and the risk profiles of the Tenant's list that it suits. An Instrument gets an asset category from a fixed list.
- **Why its own item:** it changes portfolios and the instrument catalog, which are accepted. And two other plans wait for the same fields: the investment proposal of a discretionary service (§2; AD12) and the yearly DIMS report (reports-roadmap F5).
- **Changes:** fields on a portfolio and on a catalog Instrument; the portfolio form; the Back Office instrument page.
- **Depends on:** AD2 for the list of profiles.
- **Also decide:** the list of asset categories (Schedule 21 clause 1(2) of the Regulations has one; it was not read); whether the platform works a level of risk out from the weights and the categories, or a person states what a portfolio suits (recommended: a person states it, P1; the growth share is shown beside it); whether a portfolio in use may change what it suits, and what that does to advice already given (recommended: it may, and AD10 raises a review reason).
- **Amends:** portfolios, instruments, adviser-portal-portfolios, back-office-instruments.

### AD4. The advice record

- **What:** an advice record of a Customer: the nature and scope with its limits; the fact find version and the risk profile it rests on; one or more recommendations, each naming an account or "a new account" and what to do (assign this portfolio, keep the one it has, change it, remove it), with the reasons, the benefits, the risks and the alternatives considered; and a free part for advice the platform cannot act on. The platform marks a recommendation whose portfolio does not suit the Customer's profile, and the record cannot be given until a reason for the departure is written. The Adviser gives the record: from then it is a snapshot (P2) with the day and the way it was given. Then the Customer's decision, as the Adviser records it: accepted, declined or accepted in part, with the day and the channel, and what the Adviser did to check that the Customer understood.
- **Why here:** it is the centre of the plan and needs the three items before it.
- **Changes:** a resource of a Customer with a status of its own; new tables; a list of the firm's advice records.
- **Depends on:** AD1, AD2, AD3.
- **Also decide:** Q1 (the platform recommends nothing); Q3 (advice belongs to a Customer, a recommendation to an account); Q5 (no second person unless the firm asks for one); Q17 (the names of the people are kept); whether a record can be withdrawn after it was given, and what that means (recommended: it is replaced by a later record and never deleted); whether an advice record can be given with no fact find or no profile, for advice of a narrow scope (recommended: yes, with the nature and scope saying so; §2 lets the scope decide the depth).
- **Amends:** customers, api-design, domain-model, database-design, glossary; function-plan §7.

### AD5. An assignment that follows advice

- **What:** an assignment names the advice record it follows, or says in words why it follows none. The platform marks an assignment with no advice and one whose advice recommended another portfolio. A Tenant setting turns the first mark into a refusal. A removed assignment keeps its day and its person, and a read gives the history of an account's assignments.
- **Why its own item:** it changes an accepted flow and its tests. It is the one place where this plan can stop something.
- **Changes:** the assign route and the assignment; a read; the assign dialog.
- **Depends on:** AD4.
- **Also decide:** Q8 (a mark first; what the setting asks for; Customers who were there before keep their assignments); Q19 (whether an order on an unassigned account may name an advice record); what a change of weights by the firm means for accounts that followed advice (recommended: nothing is stopped; AD10 raises a reason).
- **Amends:** portfolios, rebalances §11, adviser-portal-portfolios. The history of assignments is also what the return of a model portfolio waits for (future-plans §16).

### AD6. Pages for the first five items

- **What:** in the Adviser Portal, a tab Advice on the customer page with the fact find, the risk profile and the advice records; the forms of each; what a portfolio is for on its form; the advice named in the assign dialog; a list of the firm's advice records. In the Customer Portal, a page where the Customer reads their fact find, their answers, their profile and their advice. In the Back Office, the settings of a Tenant for advice.
- **Changes:** portal specs only; small server changes go in their "Server part".
- **Depends on:** AD1 to AD5. It may be split as the KYC pages were, one portal spec per item.

### AD7. Disclosure

- **What:** the disclosure texts of a firm, in the groups of the Regulations: the products it advises on and the providers, its limits, its fees for advice, its conflicts and incentives, how to complain and its dispute resolution scheme, its duties. Each group has versions with a day. For an Adviser: that they are a financial adviser, and any reliability event. For a Customer: a line each time a disclosure was given, with the day, the channel and the versions. The platform says what a Customer has not been given, and what changed since. An advice record cannot be given while the disclosure of r 229D is missing, by a Tenant setting.
- **Why its own item:** it is the one part of the plan with prescribed content (§2), and it is about the firm, not about a Customer.
- **Changes:** settings of a Tenant; a field or two on an Adviser; a sub-resource of a Customer.
- **Depends on:** AD4 for the stop. The texts can be written without it.
- **Also decide:** whether a change of a text is material is a person's judgement, stated when the version is saved (recommended, P1); whether the fees of the advice are typed or read from the advisory fee schedule (recommended: read, with a text beside it, P8); who writes the texts (Q6 names the pattern); that the firm's public page of r 229C is the firm's own site and out (§7).
- **Reads before the spec:** S2 rr 229A–229J and Schedule 21A in full again; the Act ss 431K and 431O (§11.1).

### AD8. The advice document

- **What:** a PDF made when an advice record is given: the firm and the Adviser, the nature and scope, the facts and the risk profile the advice rests on, each recommendation with its reasons and risks, the fees, the disclosure of r 229E or where it is, and the projection when there is one. It is made once by an event, stored, and read by the Customer in the Customer Portal and by the firm on the advice record.
- **Why its own item:** it is a catalog report with a generator, a grant and a place in two portals, as the trade confirmation is.
- **Changes:** a catalog report made by an event; a row on the Customer Portal reports page or a page of its own.
- **Depends on:** AD4. AD7 and AD9 each add a section when they land.
- **Also decide:** Q18 (stored, not made on request); whether it is off for a Customer until a TenantAdmin turns it on, as other event documents are (recommended: no; a document of advice goes with every advice record given); the sentence of no claim (P6); what it prints for a recommendation the platform marked.
- **Amends:** reports, bff-customer-portal, customer-portal; glossary.

### AD9. The projection of a goal

- **What:** for a goal of the fact find: what the money may be worth on the goal's day, from the value now, the contributions and an assumed return, in today's dollars, and whether it reaches the amount of the goal. The assumptions are a setting of the Tenant with dated versions: a return for each risk profile, inflation, and the growth of contributions. An advice record keeps the projection it showed, with its assumptions (P2, P7).
- **Why its own item:** it is the algorithm of the plan. It is worked out in a spreadsheet first, and the worked numbers become its tests (function-plan §8).
- **Changes:** a read of a Customer; a setting of a Tenant; a section of the advice document and of both portals.
- **Depends on:** AD1 and AD2. It can run at any point after them.
- **Also decide:** Q9 (the method and the starting values of Schedule 7A, one figure and not a range); whether a second line shows a poor outcome (recommended: later, with a method that is published; a range of outcomes from simulated returns is §7); fees (recommended: the assumed return is after fees and the document says so, as the Regulations' form does); tax; whether the value now is the Custodial accounts only or includes lines of the fact find.
- **Reads before the spec:** S2 Schedule 7A again; the sources of §11.1 for a retirement income.

### AD10. Review of advice

- **What:** reasons to look at a Customer's advice again, raised once per fact by a daily job or by a person: the firm's interval since the last advice has passed; the fact find or the risk profile changed after the advice; the profile is older than the firm allows; the portfolio of an assigned account changed its weights or what it suits; an account is assigned without advice. A reason is closed by a new advice record or by a person's decision that no new advice is needed, with a note. A list of the firm's reasons, a count in the nav and a line of the Dashboard panel, for an Adviser too.
- **Why last:** it needs every record before it, and the pattern exists (§1.2).
- **Changes:** a job on the `worker`; a sub-resource of a Customer; a list; settings of a Tenant.
- **Depends on:** AD4 and AD5.
- **Also decide:** whether these are the review reasons of due-diligence-review with new kinds, or a list of their own (recommended: their own, P3; the same shape); whether a review that changes nothing is itself advice (§2: a recommendation to keep a product is advice, so the "no new advice" decision may need to be an advice record of a small scope); the starting interval.
- **Reads before the spec:** S5 on ongoing suitability; the missing guidance on record keeping (§11.1).

### Candidates

| Candidate | What | Needs first |
| --- | --- | --- |
| AD11. The Customer answers | The Customer fills in the fact find and the questionnaire, and says that they read and accept the advice, in the Customer Portal | The reversal of custodial-roadmap D6, as a decision of its own; kyc-roadmap KY12 asks for the same. A person of the firm still takes the answers over (P1) |
| AD12. The mandate of a discretionary service | The investment authority of an assigned account as a record: its limits, the day the Customer granted it, and the investment proposal of the Regulations as a document. A break of a limit | Q2; the Act ss 432–440 and the rest of Schedule 21 (§11.1). It gives "assigning a portfolio is the mandate" (rebalances §11 point 3) something to point at |
| AD13. An assignment that is not discretionary | A rebalance is confirmed only with the consent of the Customer that the Adviser recorded | custodial-roadmap O3; rebalances §11 "Still open". With AD11 the Customer could consent themselves |
| AD14. A complaints register | A complaint of a Customer with its dates and each action, and the information of r 229F given within 2 working days | Nothing. It is small, and wider than advice |
| AD15. Who may advise | For each Adviser: what they are competent to advise on, how that is shown, and the learning of each year. A check that the person who gives an advice record may give that kind | S1 standards 6 to 9; the Act on financial advisers and nominated representatives (§11.1) |
| AD16. Wholesale clients | A mark that a Customer is a wholesale client, with the ground, and what the plan then does not ask for | The Act's definition (§11.1) |
| AD17. Advice by the platform | The platform recommends a portfolio from the answers, with no person | A reversal of P1. The firm would give advice through a tool, and its duties for that were not read |
| AD18. An investment plan beyond the platform | Recommendations about External accounts, property and debt as structured lines, not text | future-plans §13 for property and loans; households and joint accounts (function-plan §7) |

---

## 7. What this plan leaves out

| Item | Where it goes |
| --- | --- |
| The firm's licence, its advice process, its oversight of advisers, its compliance assurance, its regulatory returns, its business continuity plan | The firm's. The platform holds records that help show them (S3 conditions 3 to 7) |
| The firm's public disclosure page (r 229C) | The firm's own Internet site. AD7 holds the texts and can print them |
| Advice on insurance, on loans and on KiwiSaver funds | Not planned. The platform has no such product. The free part of an advice record (AD4) can say what an Adviser said |
| A range of outcomes from simulated returns, and an optimiser that builds a portfolio | Not planned. No published method was read, and a judgement of that kind is what future-plans §2 was set aside for |
| A benchmark, attribution and risk figures of a portfolio | future-plans §16 |
| The yearly DIMS report and the reports of regulations 210 to 212 | reports-roadmap F5 |
| Telling a Customer by email that a document waits, and their agreement to read documents in the portal | reports-roadmap F1; the email port sends nothing today |
| A Customer's own tax position in a projection | Not planned, as in performance-roadmap §7 |
| Removing records after their time | kyc-roadmap KY16. The plan keeps everything; the 7 years of §2 is a minimum, and the Code asks that client information is not kept longer than it is needed (Q14) |
| Advice to two people together | Households and joint accounts are not built (function-plan §7) |

---

## 8. Questions and recommendations

Every answer was **confirmed** on 2026-12-22 as recommended. The spec named in the last column writes it as a rule and may refine it. Two of them rest on rules that were read second hand, Q2 and Q14; if the Act says otherwise when it is read (§11.1), the spec that finds it says so and the row changes.

| # | Question | Recommendation | Decided in |
| --- | --- | --- | --- |
| Q1 | Does the platform record advice a person gave, or does it also recommend? | It records. It works out a score, a mark and a projection, and a person recommends (P1). Advice by the platform is AD17 | AD4 |
| Q2 | Is the firm of a Tenant a financial advice provider, a DIMS provider or both, and which duties does the plan serve? | The plan serves the duties of advice. Whatever the licence, advice to enter a discretionary service comes from an adviser (§2), so a recommendation of a portfolio is advice in both cases. The documents of the discretionary service itself are AD12. The legal question stays the firm's, as rebalances §11 says of the licence | AD4; AD12 |
| Q3 | Does advice belong to a Customer or to an account? | To a Customer. A recommendation inside it names an account, or a new one. A goal may be served by several accounts | AD4 |
| Q4 | Who writes and who reads? | The Customer's Adviser and a TenantAdmin write, with the scope of the Customer routes. A ComplianceOfficer reads, since they read every Customer of the firm. The Customer reads their own (P4). No new role | AD1 (fact-finds R1, R2, R27: no new permission either) |
| Q5 | Does advice need a second person? | No. The duty is on the person who advises, and nothing read asks for a second. A Tenant setting may ask that a TenantAdmin looks at an advice record the platform marked before it is given, as part of the firm's oversight | AD4 |
| Q6 | Who writes a questionnaire and the other settings, and how does a version work? | A SystemAdmin with the Tenant, in the Back Office, as the due diligence settings are. A questionnaire and a set of assumptions have dated versions that never change once used, as a fee schedule has. Moving the writing to a TenantAdmin is a later choice | AD2 |
| Q7 | Which risk profiles exist? | An ordered list of the Tenant, 2 to 10 names, starting with Defensive, Conservative, Balanced, Growth and Aggressive, and said to be only a start. A name that leaves the list stays on the records that used it | AD2 |
| Q8 | Is an assignment without advice refused? | Marked. A Tenant setting, off to start, refuses an assignment that names no advice record given to that Customer for that account and portfolio within so many months. An assignment made before the setting was on stays | AD5 |
| Q9 | Which method and assumptions does a projection use? | One figure by the formulas of Schedule 7A of the Regulations, in today's dollars. The assumptions are the Tenant's, dated, starting with that Schedule's values per profile. The document says they are assumptions and whose | AD9 |
| Q10 | Is the fact find a part of the due diligence record? | No. Its own record, with its own readers and versions (P3). A page may show both to a person who may read both; nothing is copied from one to the other | AD1 (fact-finds R4, R8) |
| Q11 | What does a Customer read? | Their fact find, answers, profile, advice records and documents, and the disclosure lines. Not the internal notes of an Adviser, if a spec adds any | AD1 (fact-finds R27: all of the fact find, and no internal note is added); AD6 |
| Q12 | How is the Customer's decision recorded? | By the Adviser: accepted, declined or in part, with the day, the channel and a note (P9). The Customer's own tick is AD11 | AD4 |
| Q13 | What about External accounts? | They count in the financial situation through the net worth read. A recommendation the platform can act on names a Custodial account. Advice about what is held elsewhere is text in the free part | AD1 (fact-finds R10, R22); AD4 |
| Q14 | How long are the records kept? | Nothing is removed. A spec states the 7 years of §2 as the minimum and shows no keep-until day until KY16 decides what a removal is | AD4 |
| Q15 | Which words? | Customer, not client. Risk profile for advice; risk rating stays the anti-money laundering word. Advice record and advice document; "statement of advice" is not used | AD1 (fact-finds §11, "Found while writing"; its four glossary terms); glossary |
| Q16 | Does a company or a trust get advice? | The order is built for a Customer who is one person. A company or a trust may have a fact find in text and an advice record; a risk profile of an entity is decided when a spec needs it | AD1 (fact-finds R4); AD2 |
| Q17 | Who is the person who advised, later? | The advice record keeps the id and the name of the Adviser at that moment, as a due diligence decision does (due-diligence-decision R20). The platform keeps no history of a Customer's Advisers | AD4 |
| Q18 | Is the advice document stored? | Yes, once, for good, by the report pipeline. It is what the Customer was given, and the snapshot of the advice record is what it was made from | AD8 |
| Q19 | May an order on an unassigned account name an advice record? | An optional link, with no mark and no stop, in AD5. Whether an order was the Customer's own instruction is not asked | AD5 |

---

## 9. Recommended order and tracking

Each step depends only on earlier steps.

| Step | Item | Closes | Spec | Status |
| --- | --- | --- | --- | --- |
| 1 | AD1 the fact find | — | [features/fact-finds.md](../features/fact-finds.md) | accepted (2026-12-22); not landed. Its twenty points confirmed as recommended. Accepted without the Act (its point 1) |
| 2 | AD2 the risk profile | — | — | not started |
| 3 | AD3 what a portfolio is for | The asset category that reports-roadmap F5 lacks | — | not started |
| 4 | AD4 the advice record | "Advice documents / SoA" of function-plan §7, as a record | — | not started |
| 5 | AD5 an assignment that follows advice | The history of assignments that future-plans §16 waits for | — | not started |
| 6 | AD6 pages for the first five items | — | — | not started |
| 7 | AD7 disclosure | — | — | not started |
| 8 | AD8 the advice document | "Advice documents / SoA" of function-plan §7, as a document | — | not started |
| 9 | AD9 the projection of a goal | — | — | not started |
| 10 | AD10 review of advice | future-plans §14 | — | not started |

AD2 can run beside AD1. AD9 can run at any point after AD2. AD7 can change places with AD8. The candidates get a step when one is chosen.

Where the plan stands (2026-12-22): the answers of §8 are confirmed. AD1 is accepted and not landed, [features/fact-finds.md](../features/fact-finds.md); it is the one item that may be built, and no other item has a spec. This plan asked that the Act is read before that spec (§11.1), since §2 rests on other people's account of it. The Act is still not held, and the spec was written and accepted without it: it reads the Code and the regulator's guidance again and names what it would take from the Act (its §11, point 1). The Act is read before the spec of AD4 at the latest.

---

## 10. Existing documents each item touches

| Item | Documents |
| --- | --- |
| AD1 | customers, api-design, domain-model, database-design, glossary, function-plan §7, bff-adviser-portal, bff-customer-portal |
| AD2 | tenants (two settings), api-design, glossary |
| AD3 | portfolios, instruments, adviser-portal-portfolios, back-office-instruments, glossary |
| AD4 | customers, api-design (permissions), domain-model, database-design, glossary, function-plan §7 |
| AD5 | portfolios, rebalances §11, orders, adviser-portal-portfolios, performance-roadmap §7 |
| AD6 | adviser-portal, customer-portal, back-office, adviser-portal-nav-groups |
| AD7 | tenants, advisers, glossary "Firm details", back-office |
| AD8 | reports, trade-confirmation (the event pattern), customer-portal, function-plan §6 |
| AD9 | tenants, net-worth, glossary |
| AD10 | due-diligence-review (the pattern), adviser-portal-dashboard-work-first WF6–WF8, adviser-portal-nav-groups |

---

## 11. Sources

Found and read on 2026-12-22. Local copies are in the folder `laws/` at the root of the working copy; the folder is not in the repository, and its `INDEX.md` lists each file with its version and where it came from.

| # | Source | Read |
| --- | --- | --- |
| S1 | Code Committee, "Code of Professional Conduct for Financial Advice Services", version 2, in force 1 November 2025 | In full, from the local copy |
| S2 | Financial Markets Conduct Regulations 2014, as at 1 July 2026 | From the local copy: rr 71AA, 183, 194, 205, 206, 225, 226 and 229A–229M; Schedule 7A in full; Schedule 21 clauses 25 to 31, and clause 32 to subclause (2)(b); Schedules 21A and 21B in full. Schedule 21 clause 1 (the asset categories) and clauses 33 to 42 not read. Amendments since 1 July 2026 not checked |
| S3 | Financial Markets Authority (FMA), "Standard Conditions for full financial advice provider licences", November 2020 | Part A, conditions 1 to 7. Parts B and C not read |
| S4 | FMA, "Self-assessment tool: Record keeping" | In full |
| S5 | FMA, "Financial Advice Provider Monitoring Insights", 30 May 2024; and the information sheet "Monitoring of licensed Financial Advice Providers", updated February 2024 | Of the report: the sections on regulated financial advice, the nature and scope of advice, suitability, the investments part of client understanding, and record keeping. Of the sheet: pages 1 and 2 |
| S6 | FMA pages "Investment planning and financial advice" (updated 7 April 2025) and "What to expect from your financial adviser" (updated 24 May 2021) | In full. The page "Financial advice provider" of the KYC roadmap (its S10) was not read again |
| S7 | FMA, "Standard Conditions for discretionary investment management service (DIMS) licences", June 2025; and the page "Discretionary Investment Management Service (DIMS)", updated 2 June 2026 | Condition 2 of the conditions. Of the page: obligations, investor reporting and notifying the FMA |
| S8 | Sorted (Te Ara Ahunga Ora Retirement Commission), "Investor profiler", as saved on 2026-12-22 | The 7 questions, the score of each answer and the ranges of the five investor types, which the page holds as data. The assumptions of its example graphs are not on the page. An example of a questionnaire, not a rule |
| S9 | Financial Markets Conduct Act 2013 | **Not read.** §11.1 |

### 11.1 What could not be read

Each row is in the "Missing" list of `laws/INDEX.md` with a suggested file name. The first one was asked for before any spec. AD1 was accepted without it on 2026-12-22 (fact-finds §11, point 1), and it is read before the spec of AD4 at the latest. The others matter for the item named.

| What | Why it is needed | State |
| --- | --- | --- |
| **Financial Markets Conduct Act 2013**, consolidated: ss 6 and 7; subpart 5A of Part 6 (s 431C and the duties from s 431I on, s 431Q, s 431T); Schedule 5; for a discretionary service ss 392, 426A, 430, 432–440 and Schedule 1 clause 6 | §2 has every duty of the Act second hand. Wholesale and retail (AD16), what advice is (Q1, AD10), who a financial adviser and a nominated representative are (AD7, AD15), the investment authority (AD12) | The legislation site refuses a fetch. A person downloads it |
| FMA guidance on record keeping for financial advice providers | What a record of advice holds, beyond the licence condition and the self-assessment tool (AD4, AD10). S5 points to it | No link found on the pages saved |
| FMA guidance on reasonable grounds for financial advice about financial products | What a recommendation of listed shares rests on (AD4). S5 footnote 10 points to it | No link found; a guessed address gave 404 |
| FMA DIMS licensing guide Part B, and the introductory guide to the requirements of a full financial advice provider licence | What each licence asks of the advice process and the investment authority (Q2, AD12) | Not attempted. The site answers a download |
| The rates of New Zealand Superannuation, and the assumptions of the Sorted retirement calculators | A retirement goal as an income, beyond the lump sum of Schedule 7A (AD9) | Not attempted |
| A published method for a risk tolerance questionnaire | AD2, if the starting questionnaire should rest on more than one example | Not attempted |
