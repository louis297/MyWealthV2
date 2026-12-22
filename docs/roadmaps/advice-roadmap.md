---
title: Advice roadmap
status: note
language: en
created: 2026-12-22
updated: 2026-12-23
related:
  - ../function-plan.md
  - ../future-plans.md
  - kyc-roadmap.md
  - custodial-roadmap.md
  - reports-roadmap.md
  - performance-roadmap.md
  - advisory-fee-roadmap.md
  - ../features/fact-finds.md
  - ../features/risk-profiles.md
  - ../features/portfolio-purpose.md
  - ../features/advice-records.md
  - ../features/advice-assignments.md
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
  - ../customer-portal/customer-portal-advice.md
  - ../adviser-portal/adviser-portal-advice.md
  - ../adviser-portal/adviser-portal-advice-records.md
  - ../backoffice/back-office-advice.md
  - ../adviser-portal/adviser-portal.md
  - ../adviser-portal/adviser-portal-portfolios.md
  - ../adviser-portal/adviser-portal-dashboard-work-first.md
  - ../adr/0013-roles-authorization-single-user-table.md
---

# Advice roadmap

This document plans what the platform keeps so that a firm can show what it advised a Customer to do and why the advice suited that Customer. It opens the row "Advice documents / SoA" of [function-plan.md](../function-plan.md) §7 and the direction of [future-plans.md](../future-plans.md) §14. Its first three items, the fact find (AD1), the risk profile (AD2) and what a portfolio is for (AD3), are built; nothing else of it is. Its fourth, the advice record (AD4), has an accepted spec and is not built. Its fifth, an assignment that follows advice (AD5), has an accepted spec too, and is built after it. Its sixth, the pages (AD6), has four portal specs in `review`.

Today an Adviser assigns a model portfolio to a Custodial account, and the platform trades the account towards it. Nothing says what the Customer wants the money for, how much risk the Customer can bear, why this portfolio and not another, or what the Customer was told. A firm that gives financial advice must be able to show all of that later, for each Customer. This plan adds the record of what the firm learned about a Customer for its advice, the risk profile, the advice itself with its reasons, what the Customer was given, and the look at the advice again while the Customer stays.

How to use this document:

- It is a `note`, not a build contract. Each item in §6 needs its own discussion and Feature Spec before any work starts. Do not create tables, routes, permissions or handlers from this file.
- Names in this file are working names. They become glossary terms only when a spec adopts them. Three need care. The law and the code of conduct say "client" for the person who is advised; that person is the platform's **Customer**, and the glossary uses "client" only in *client money account*, the firm's trust account, so this plan says Customer. A **risk rating** is already the anti-money laundering rating of a due diligence record, which a Customer is never told; the advice side says **risk profile**, and the two are never mixed (P3). "Statement of advice" is not a term of anything read for this plan (§2); this plan says **advice record** for what the platform stores and **advice document** for the PDF a Customer is given.
- The rules in §2 are a summary for planning, read on 2026-12-22 from the sources in §11. The first version of §2 was written without the Financial Markets Conduct Act 2013. The Act was obtained and the parts that matter here were read later on the same day, with four documents of the regulator that were missing too (§11.1), and §2, §6 and §8.1 were changed for what they say. Each spec reads its rules again from the primary source. This file settles no rule, and nothing built from this plan claims that a firm which uses it meets the law.
- The answers in §8 were **confirmed** on 2026-12-22, every one as recommended. They are what the items in §6 assume. AD1 has written Q4, Q10, Q11, Q13, Q15 and Q16 as rules, as far as they concern a fact find (§8, last column). AD2 has written Q6 and Q7 as rules, with one refinement each, the rest of Q16, and Q4, Q11 and Q15 as far as they concern a risk profile. AD3 writes none of them: no answer is about a portfolio. AD4 has written Q1, Q2, Q3, Q5, Q12, Q14 and Q17 as rules, the rest of Q13, and Q4, Q11 and Q15 as far as they concern an advice record; it refines Q4 and Q5, and P2 and P8. AD5 has written Q8 and Q19 as rules; it refines Q8. The first spec that needs one writes it as a rule and may refine it. The smaller points under "Also decide" in §6 are not part of that confirmation; each spec settles its own.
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
| Model portfolios: a name, a base currency, target weights and rebalance settings; since 2026-12-23 (AD3) a description, an investment objective, the risk profiles the firm says it suits, and the asset mix and the growth share from the asset categories of its Instruments | portfolios §5, §6; portfolio-purpose R4 to R28 | What can be recommended, and what the firm says it is for. A portfolio has no level of risk of its own. Nothing compares it with the risk profile of a Customer (AD4) and no assignment asks for a purpose (AD5) |
| An assignment of a portfolio to a Custodial account: who assigned and when, `Active` or `Removed` | portfolios R4, R5 | That it was done. No reason, no note, no link to any advice; a removed row has no day and no person, and no read gives the history |
| "Assigning a portfolio is the mandate": the service is discretionary, and no consent of the Customer is recorded per rebalance | rebalances §11 point 3 | An accepted decision. No record that a Customer gave the mandate, of its limits, or of what the Customer was told before. A non-discretionary assignment "can be added later" (custodial-roadmap O3) |
| An order with an optional memo that a Customer does not read | orders R6, R15 | An internal note. Nothing marks an order as advised or as the Customer's own instruction |
| The advisory fee: one schedule per Tenant and currency, shown to the Customer on the account page | advisory-fee-accrual R2, R4; customer-portal-advisory-fees | The fee of the service. No record that a Customer was told the fee before the advice, and no document says it |
| A fact find, since 2026-12-22 (AD1): the financial situation, the needs, the investment experience and the goals, each part with the day the Customer said it | fact-finds R4 to R17 | What advice rests on, as the Customer said it. One working version; no advice keeps one yet (AD4). It holds no risk tolerance (AD2) and has no page (AD6) |
| A risk profile, since 2026-12-22 (AD2): the firm's risk questionnaire with its list of risk profiles, and the assessments of a Customer with the answers, the score, the ceiling, the worked-out profile and the profile a person set | risk-profiles R5 to R31 | How much investment risk fits the Customer, by the firm's own table. A portfolio may say which profiles it suits (AD3), and nothing compares the two. No advice names an assessment (AD4), nothing says when one is too old (AD10), and it has no page (AD6) |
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

- Tables: the fact find of a Customer and its goals, the questionnaires of a Tenant and the answers of a Customer, the advice records with their recommendations, what was disclosed and when, the review reasons. Each is locked in the spec of its item, not here. The tables of the fact find (AD1, script `0094`) and of the questionnaire and the answers (AD2, script `0095`) exist.
- A run: a daily look for a reason to review advice (AD10), on the `worker`.
- No port and no outside party.

No item of this plan posts to the ledger or changes a figure. One item may refuse an assignment (AD5), and only when the firm turns that on.

---

## 2. The rules in short

A planning summary. The last column names the source in §11. "The Act" is the Financial Markets Conduct Act 2013 as at 2 November 2026 (S9). "The Code" is the Code of Professional Conduct for Financial Advice Services, version 2, in force 1 November 2025. "The Regulations" are the Financial Markets Conduct Regulations 2014 as at 1 July 2026.

The model first. A Tenant is one firm. It gives advice through its Advisers, and for Custodial accounts it also decides the trades of an assigned account and holds the assets. Three licensed services may be in play: a financial advice service, a discretionary investment management service (DIMS) and a client money or property service. Whether a real firm needs which licence is a legal question this plan does not answer (Q2).

| Rule | What it says | Source |
| --- | --- | --- |
| Who the rules protect | Regulated financial advice: advice given in the ordinary course of a business and not excluded by Schedule 5 (s 431C(3)). Some duties are owed to a retail client only: competence (s 431I), nature and scope (s 431J), the Code's conduct and client care (s 431M); the disclosure of the Regulations is for retail clients too. **The others are owed to every client, a wholesale one too**: priority to the client's interests (s 431K), care, diligence and skill (s 431L), no advice to take an offer that contravenes the Act (s 431N), nothing false or misleading (s 431P) | S9; S2 r 229B |
| Who is a wholesale client | Decided for advice by Schedule 5 clause 4, immediately before the service is supplied: an investment business; a person who meets the investment activity criteria (owns, or owned in the last 2 years, specified financial products of at least $1 million, or acquired as much in that time, or worked in an investment business for 2 of the last 10 years with a material part in its decisions); a large person (net assets or turnover above $5 million in each of the last 2 financial years); a government agency; an eligible investor, who certifies their own experience in writing with the grounds, confirmed by a financial adviser, an accountant or a lawyer, for 2 years at most. An entity such a person controls is one too. A wholesale client other than an eligible investor may opt out by a signed notice and is then retail. For a discretionary service the test is another one (Schedule 1 clauses 35 and 36) | S9 |
| What advice is | A recommendation or an opinion about acquiring or disposing of a financial advice product, or not doing so; about switching funds within a managed investment scheme; and **designing an investment plan** that purports to rest on an analysis of the person's current and future overall financial situation and on their investment goals, with at least one recommendation on how to reach them. Financial products, so shares and managed funds, and "DIMS facilities" are financial advice products | S9 ss 6, 431C(1); S6; S5 p. 8 |
| What is not advice | Among others: giving factual information; carrying out an instruction to acquire or dispose; a recommendation about a kind of product in general; a recommendation to get advice; passing on another person's advice | S9 Sch 5 cl 7 |
| Nature and scope first | A person must not give advice unless they took reasonable steps to ensure that the client understands the nature and scope of the advice, with its limits. The regulator found files where it was discussed only after the advice | S9 s 431J; S1 standard 4; S5 pp. 9–10 |
| Suitable advice | Advice must be suitable for the client, having regard to its nature and scope. That includes reasonable grounds: for the strategy, the assumptions, the product, and "the client's circumstances that are relevant to the financial advice, such as their financial situation, needs, goals, and risk tolerance". By the nature and scope a detailed analysis may be needed, or assumptions from the client's characteristics may do. A comparison of products rests on an assessment of each | S1 standard 3 |
| The client understands | Reasonable steps so that the client understands the content, the risks and the consequences of the advice and the nature of any ongoing service, enough to decide whether to follow it, whether its assumptions about them are right, and whether the fees and costs of following it, "such as those of any financial advice product or platform", are acceptable | S1 standard 4 |
| Reasonable grounds | What is reasonable depends on the nature and scope of the advice. The regulator expects the client's circumstances to be considered, the portfolio they have, their needs, goals and risk tolerance among them; for a listed share the material announcements of the issuer; for an initial offer its disclosure document and register entry. An assessment by someone else may be relied on when the adviser can show that this is reasonable. The client is told of a limit: little time, little information, reliance on another, one product only. The record says why the advice is suitable, and more so when the information was limited | S10 |
| Client information | Everything held about a client, the advice included. Used only to give the advice, for a directly related purpose, as the law requires or as the client agreed; kept only as long as one of those needs it; protected so that only authorised people of the firm read it | S1 standard 5 |
| Who may advise | On behalf of a provider, to a retail client: a **financial adviser**, a person registered as one under the Financial Service Providers (Registration and Dispute Resolution) Act 2008, or a **nominated representative** of the provider, whose advice the provider limits and watches by its own processes (ss 431F, 431R, 431T). General competence for any advice; the investment strand of the Level 5 certificate, or an equal, for designing an investment plan and for product advice on investments; learning planned and done each year | S9; S1 standards 6 to 9 |
| The duties a disclosure must name | To meet the Code's standards of competence (s 431I), to give priority to the client's interests (s 431K), to exercise care, diligence and skill (s 431L), and to meet the Code's standards of conduct and client care (s 431M). A provider takes all reasonable steps so that the people it engages comply (s 431Q), and the civil liability for a breach is the provider's, while a financial adviser may be disciplined or deregistered (s 431H) | S2 Sch 21A cl 4(1)(l), cl 6(1)(h); S9 |
| Disclosure when the nature and scope is known | Given then, or as soon as practicable: the types of products the advice will be about; whether only the products of particular providers, and which; material limits of the advice; a reliability event of the provider or the adviser in the last 5 years; that the adviser is a financial adviser, on whose behalf, and the adviser's name; the fees for the advice, when they are payable and their amount or how it is worked out; conflicts of interest and how they are managed; each commission or incentive | S2 r 229D, Sch 21A cl 5 |
| Disclosure when the advice is given | Before or with the advice: the fees not yet stated; a statement that acting on the advice will or may cost fees; conflicts and commissions not yet stated; how to complain, the firm's complaints process and its dispute resolution scheme; the duties above. An earlier item that changed materially is given again or the change is explained | S2 r 229E, Sch 21A cl 6 |
| Not twice | Information a client already has, and that has not changed materially, need not be given again; the client may ask for it. A change is material if a reasonable client would expect it to influence the decision to seek the advice or to act on it | S2 rr 229B(3), 229G |
| Form | Clear, concise and effective; prominent among other information; free of charge. If not given in writing, the client is told that it is available in writing, and gets it on request | S2 rr 229H, 229I |
| Public information | A provider with an Internet site shows there its licence, the products it advises on, its limits, its fees, its conflicts, how to complain and its duties | S2 r 229C, Sch 21A cl 4 |
| A complaint | Within 2 working days of a complaint the provider gives an overview of its complaints process and the details of its dispute resolution scheme. A licence condition asks for a process and a record of every complaint with the dates of each action | S2 r 229F; S3 condition 2 |
| Records | A licence condition: adequate records, made in good time, in a form that keeps their integrity; among them "a record of all regulated financial advice given to retail clients"; produced within 10 working days; kept **at least 7 years from the latest of** the day the record was made, the day the advice was given, the day a later record relies on it, and the end of the life of the product advised on. The clients must have consented to the regulator reading the records | S3 condition 1 |
| What a client file shows | The nature and scope of the advice; the information received from the client and the recommendations made; the basis of the recommendations; the benefits and risks of following them; that the client understood; any ongoing reviews; the disclosures and the complaints information given; how the duties were met, for example priority to the client's interests | S4 |
| What a record of advice holds | The list of S4 in more detail. It adds: the steps taken so that the client understands, with the extra steps for a vulnerable client; **the client's acknowledgement that the disclosure was received**; for ongoing advice that materially changes the first advice, how the effect was explained and that the client understood and agreed; for a product that is replaced or cancelled, the risks, the benefits and any conflict; for digital advice, details of the algorithm. Memory is not a record. A tool that asks for the information at each stage is named as one way to do it | S11 |
| What the regulator found | Of more than 500 files: advisers who made no risk tolerance assessment before investment advice; recommendations outside a client's risk tolerance with no rationale; growth funds for people close to retirement without the risks explained; missing records of the grounds of advice, of disclosure, of the talk about risks and of the steps to check that the client understood. In a review it asks for "client 'fact finds' and written explanations of the advice" | S5 pp. 11–12, 15, 22–23, and its information sheet |
| Nothing says "statement of advice" | Nothing read prescribes a document of advice or its content. The disclosure has prescribed content; the advice has a duty to be suitable, to be understood and to be recorded. Nothing in subpart 5A of Part 6 of the Act names a document or a time to keep records | S1, S2, S3, S9 ss 431A–431U |
| A discretionary service | A firm that decides which financial products to acquire or dispose of for an investor, under an authority to manage some or all of the investor's holdings, provides a DIMS (s 432A(1)) and needs a licence for it (s 388). **It does not matter whether the investor has the right to be consulted on the decisions or to countermand them** (s 432A(2)). The provider acts in the investor's best interests (s 433). The **investment authority** is in writing, granted by the investor, and says: the nature or type of investments and any limits; any limits on the proportion of each type of asset; how the strategy is made and changed and how performance is measured. Where there is no limit, or a matter can change without the investor's prior written consent, it says so clearly (s 437). A material break of a limit is reported to the regulator (s 438). Before a retail investor grants the authority, the provider makes available an **investment proposal**: the authority and the strategy with its objectives and target mix; for a strategy based on a model portfolio, a pie graph by asset category and its 10 largest assets; the past return of the strategy; fees and costs; risks. The client agreement says how the authority may change and gives a right to end it without penalty | S9; S7; S2 rr 206, 225, 226, Sch 21 cl 25–32 |
| The assets of a model portfolio | The Regulations have nine categories of assets: cash and cash equivalents, New Zealand fixed interest, international fixed interest, Australasian equities, international equities, listed property, unlisted property, commodities, other. The country that decides between "New Zealand", "Australasian" and "international" is, for a listed asset, the country of the market that has primary jurisdiction for the listing, then the country of incorporation, then where the issuer or the asset is. A pie graph by category rests on "the information that the provider judges to be the most appropriate", and the example splits a fund between two categories. A fund with no one most appropriate type is "an interest in a diversified fund" in the list of the largest assets. When "other" is used, a note explains each product in it. A managed fund's update uses the same nine and adds "unknown" | S2 Sch 21 cl 1(2), 1(3), 27(3), 27(4), 28; r 211(1)(l), (2)(ea), (2)(eb); Sch 4 cl 1(4), 68 |
| No rule for a growth asset | Nothing in the Regulations says what a growth asset is. One public grouping: Sorted counts shares, commercial property and derivatives as growth assets, and groups KiwiSaver funds by the proportion in them: Defensive 0–9.9%, Conservative 10–34.9%, Balanced 35–62.9%, Growth 63–89.9%, Aggressive 90–100%. Commodities are "alternatives" there, outside the standard asset classes | S17 |
| Advice to enter a discretionary service, and advice inside it | "Any financial advice to enter a DIMS must be provided by a financial adviser or financial advice provider." Advice given **as part of** a licensed DIMS is not regulated financial advice (Schedule 5 clause 16(1)); the Act's example of advice incidental to the service is the scope of the authority (s 432A(1)(b)). The regulator draws the line at the person: a review of whether the service suits the investor's own circumstances is financial advice, and the DIMS licence does not cover it | S7 condition 2; S9; S12 |
| Looking at a discretionary service again | For a service made for one investor the regulator expects a review of the investor's circumstances and of the allocation at least once a year. For a service to a class of investors it expects the provider to encourage the investor to get updated advice when their situation changes, or every two to three years | S12 |
| A projection with published assumptions | For the yearly statement of a KiwiSaver member the Regulations fix a formula and its assumptions: inflation 2%; a return by the type of fund of 1.5% (defensive), 2.5% (conservative), 3.5% (balanced), 4.5% (growth) and 5.5% (aggressive); wage growth of 3.5% on the contributions; to age 65; then a weekly amount to age 90 at 2.5%; every figure in today's dollars, the lump sum rounded to $1,000 and the weekly amount to $10. It binds KiwiSaver schemes only. Here it is a published method whose numbers can be checked | S2 r 71AA, Sch 7A |
| A retirement income | New Zealand Superannuation from 1 April 2026, a fortnight after tax at the code M: $1,110.30 for a person living alone, $1,024.90 for a single person who shares, $854.08 each for a couple who both qualify. The rates change each 1 April. The retirement calculator of Sorted counts it from 65, rising with inflation of 2%, spends the savings to the end of the span, by default to age 90, and shows today's dollars after fees and tax. Its retirement navigator shows a range of outcomes: returns with a mean and a standard deviation (3.5% and 6.0 conservative, 4.5% and 9.5 balanced, 5.5% and 14.0 growth) | S15; S16 |
| No rule for a questionnaire | Nothing read says how risk tolerance is asked or scored. One public example: the Sorted investor profiler asks 7 questions, gives each answer a score, and reads a sum of 5 to 45 as defensive, 46 to 61 as conservative, 62 to 75 as balanced, 76 to 90 as growth and 91 to 100 as aggressive, the five names the Regulations use for a type of fund. One published method: the guide of the CFA Institute keeps three things apart, the return the goals need, the **ability** to take risk (time, need for cash, capacity for loss) and the **tolerance** of loss, and calls a single score for all of them likely flawed. In it the ability is an upper bound that no recommendation passes, a need above the ability means the goals are looked at again, and a low tolerance is never ignored | S8; S14 |

---

## 3. Where we start (2026-12-22)

- An Adviser or a TenantAdmin creates a model portfolio with a name, a base currency and target weights. Since 2026-12-23 (AD3) they may also say what it is for, and the platform shows its asset mix. An Adviser assigns it to an Open Custodial account of a Customer assigned to them.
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
| P2 | **What was given is kept as it was.** An advice record, once given, is a snapshot: the fact find, the answers, the profile, the weights of the portfolio, the fees, the names of the people and the time. A later change is a new record beside it. | The firm must show later what it advised and on what grounds (§2, records). The fact find and the portfolio both change afterwards. AD4 refines it (advice-records R27, R30, its point 13): the fact find version and the assessment are kept by reference, since neither changes; each portfolio and the net worth are copied; the fees are not copied, since a schedule in effect never changes and the one of the given day can be read later. |
| P3 | **Advice is not due diligence.** The fact find is its own record beside the due diligence record. A risk profile is never called a rating, and the anti-money laundering rating appears in no advice record, document or page of this plan. | Two laws and two purposes; the Code limits client information to the purpose it was collected for (§2). The KYC roadmap drew the same line from its side (kyc-roadmap §7, Q1). |
| P4 | **The Customer reads their advice.** The fact find, the answers, the risk profile and the advice document are all shown to the Customer. | The advice is for the Customer, and the Customer must understand it (§2). This is the opposite of kyc-roadmap P8, which hides what the firm suspects; the two records are separate so that both rules can hold. |
| P5 | **A mark before a stop, and the firm chooses.** A mismatch and an assignment without advice are marked. A Tenant setting may turn a mark into a stop. Which questions are asked, which profiles exist, what a portfolio suits and how often advice is reviewed are settings with a starting value. | Nothing read fixes them (§2). A constant would read as a rule of law (kyc-roadmap P10). Customers who were there before must not lose a flow on the day an item lands. |
| P6 | **No claim.** No page or document says that advice "is suitable" or "meets the Code". A status says what a person of the firm did. | The plan is a summary for planning (§2, §11). reports-roadmap P5 and kyc-roadmap P9 make no claim either. |
| P7 | **A figure that looks forward shows its assumptions.** A projection prints the return, the inflation and the contributions it assumed, says that it is an estimate, and is in today's dollars. | The Code names "any assumptions underlying the financial advice" as a ground of the advice, and the form of the Regulations for a projection does all three (§2). |
| P8 | **Figures the platform has are read, not typed.** The value of the accounts, the holdings, the fee schedule and the return come from their reads at the time, and the advice record keeps what they said. | One figure, one source. A typed copy of a balance would disagree with the ledger on the next day. AD4 refines what a record keeps (advice-records R27, R30): the net worth, and not the holdings, the fee schedule or the return, which a read of the given day gives. |
| P9 | **The Customer Portal stays read-only.** Every item of the order is written by a person of the firm on the Customer's behalf. A Customer who answers for themselves is a candidate (AD11). | custodial-roadmap D6 is an accepted decision; its reversal is a decision of its own, as kyc-roadmap Q20 says. |
| P10 | **The seeds follow, with invented people only.** `TestSeed` and the rich seed hold a Customer at each stage, from made-up facts. | rich-demo-seed; the showcase is public. |

### 5.1 Worked example (illustration, not a contract)

One Customer, a single person aged 40, from the first meeting to the first review. Statuses and words are working names. The numbers are worked out here once and again in the spec of their item.

| Day | Who | What happens | What the platform holds |
| --- | --- | --- | --- |
| 1 | Adviser | Meets the Customer. Records the nature and scope: "an investment plan for retirement savings held on the platform; no advice on insurance, debt or property". Marks the disclosure of r 229D as given, by email | An advice record in preparation; a disclosure line with its day and channel |
| 1 | Adviser | Writes the fact find: income, spending, a mortgage, savings of $50,000 to bring to the platform, one goal "retire at 65", able to add $6,000 a year | Fact find, version 1 |
| 1 | Adviser | Enters the Customer's answers to the ten questions of the starting questionnaire (risk-profiles §4.3). The platform adds the scores of the seven tolerance answers: 3 + 3 + 3 + 4 + 1 + 3 + 2 = 19, which the ranges read as "Growth". None of the three capacity answers sets a ceiling. The Adviser sets that profile | A risk profile assessment: the answers, the questionnaire version, the score 19, the profile "Growth" |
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
- **Spec:** [fact-finds.md](../features/fact-finds.md) (`accepted`, 2026-12-22; landed 2026-12-22). What it decides: one fact find per Customer with four parts, the financial situation (lines of the kind `Income`, `Spending`, `Asset` or `Debt` with a name, an amount and a currency, what the Customer can put aside in a year, and a note), the needs and the investment experience as texts, and 1 to 20 goals with a name, an importance and, when given, an amount in today's money and a target date; each part with the day the Customer said it. A fact find has versions: one working version in this slice, which every write replaces, and AD4 keeps the version an advice record rests on. A goal has an id that stays. The reads work out which parts are missing, the sums of the lines per currency, not folded, and show the net worth of the Customer beside it. The Customer's Adviser and a TenantAdmin write with the Customer permissions of today, a ComplianceOfficer reads with `due-diligence.manage`, and the Customer reads all of their own. Nothing is copied from or to the due diligence record. Three routes, one script with five tables; no permission, event, job, page or seed. Its twenty points were confirmed as recommended on 2026-12-22. **It was written without the Act** (§11.1): its point 1, confirmed with the rest, accepts it on what the Code and the regulator's guidance say, since no rule of it rests on a section of the Act. It answers the item's "Also decide": versions kept by use (its R5), few fields (R9 to R15), the same fact find for a company or a trust (R4), a line in any enabled currency and no fold (R9, R21).

### AD2. The risk profile

- **What:** the questionnaires of a Tenant: questions, answers with a score, and the ranges of the sum that give each risk profile of the Tenant's list. The answers of a Customer to one version, the score the platform works out, and the profile it gives. A person may set another profile than the score gives, with a reason. A profile has a day and a version, and an older one is kept.
- **Why its own item:** it is the first score the platform works out about a person, and the firm's own instrument: its questions belong to the firm (P5).
- **Changes:** two settings of a Tenant, the list of risk profiles and the questionnaire; a sub-resource of a Customer.
- **Depends on:** nothing. It can run beside AD1.
- **Also decide:** Q6 (who writes a questionnaire, and that a version in use never changes); Q7 (the list of profiles and its starting names); whether the starting questionnaire is the public example of §2 or an invented one (recommended: invented, with the same shape; the example is another publisher's text); whether time horizon and capacity for loss are questions or separate facts that cap the profile (recommended since the guide of §2 was read: separate facts that cap it, since one sum lets a high tolerance hide a low capacity); how long a profile is good for (AD10).
- **Reads before the spec:** S8; S14, of which the scoring table and the decision rules were read and the rest was not. Its questions are copyright: the starting questionnaire is not made from them.
- **Spec:** [risk-profiles.md](../features/risk-profiles.md) (`accepted`, 2026-12-22; landed 2026-12-22). What it decides: one versioned risk questionnaire per Tenant, which holds the firm's list of 2 to 10 risk profiles from the least risk to the most and 1 to 40 questions: tolerance questions, whose answers have a score that is added up, and capacity questions, whose answers may set a ceiling, the highest profile the answer allows. Every write is a new version and a version never changes; a Tenant that has written none has an invented starting questionnaire as version 1. A risk profile assessment of a Customer keeps one answer to each question of one version with the day the Customer gave them, the score, the profile of the score, the ceiling and the worked-out profile, which is the lower of the two, and the profile a person set: the worked-out one, or another with a reason. It is recorded whole, never changed, kept for good and withdrawn with a note when it was wrong; the risk profile of a Customer is that of the assessment in force with the latest stated day. A preview works out what answers give and stores nothing. A SystemAdmin writes the questionnaire on a sub-resource of the Tenant; the Customer's Adviser and a TenantAdmin record and withdraw with the Customer permissions of today; a ComplianceOfficer reads with `due-diligence.manage`; the Customer reads their own assessments. Nothing compares a profile with a portfolio, nothing expires, and a profile above the ceiling is marked and not refused. Ten routes, one script with six tables; no permission, event, job, page or seed. S14 was read in full for it and S8 again. It answers the item's "Also decide": an invented starting questionnaire (its point 4), and time horizon and capacity for loss as capacity questions that cap the profile (its point 6); how long a profile is good for stays with AD10. It refines Q6 and Q7 in two places, confirmed as its points 1 and 2: the list of profiles is part of a version of the questionnaire and not a setting of its own, and a version takes effect when it is written and has no date. Its twenty-two points were confirmed as recommended on 2026-12-22.

### AD3. What a portfolio is for

- **What:** a model portfolio gets a description, an investment objective, and the risk profiles of the Tenant's list that it suits. An Instrument gets an asset category from a fixed list.
- **Why its own item:** it changes portfolios and the instrument catalog, which are accepted. And two other plans wait for the same fields: the investment proposal of a discretionary service (§2; AD12) and the yearly DIMS report (reports-roadmap F5).
- **Changes:** fields on a portfolio and on a catalog Instrument; the portfolio form; the Back Office instrument page.
- **Depends on:** AD2 for the list of profiles.
- **Also decide:** the list of asset categories (recommended: the nine of Schedule 21 clause 1(2) of the Regulations, which the investment proposal of AD12 needs anyway: cash and cash equivalents, New Zealand fixed interest, international fixed interest, Australasian equities, international equities, listed property, unlisted property, commodities, other); whether the category follows from the market of the listing, as clause 1(3) decides the country, or a person sets it; whether the platform works a level of risk out from the weights and the categories, or a person states what a portfolio suits (recommended: a person states it, P1; the growth share is shown beside it); whether a portfolio in use may change what it suits, and what that does to advice already given (recommended: it may, and AD10 raises a review reason).
- **Amends:** portfolios, instruments, adviser-portal-portfolios, back-office-instruments.
- **Spec:** [portfolio-purpose.md](../features/portfolio-purpose.md) (`accepted` and landed, 2026-12-23). What it decides: an Instrument has asset categories, rows of one of the nine categories of Schedule 21 clause 1(2) of the Regulations with a whole percentage that add up to 100, one row for a share and several for a fund that holds more than one kind of asset, stated by a person with `instruments.manage` on a route of its own and worked out by nothing. A portfolio has a purpose: a description, an investment objective and the suited profiles, which are names of the firm's current list of risk profiles and stay as names when the list changes. It is written on a route of its own, proposes no rebalance and changes no assignment, and an Adviser cannot state it for a Shared portfolio. The portfolio item gives the asset mix, the share of the target weights in each category with the share that is not categorised, and the growth share, the part in equities and property, which is not given while a part is not categorised. The platform compares the mix with nothing and works out no level of risk; AD4 asks one question, `Portfolio.MatchFor`, with three answers. The Back Office instrument page and the Adviser Portal portfolio pages are in the slice, and the seeds categorise the demo catalog. Two routes, one script with two tables and four columns; no permission, event or job. It answers the item's "Also decide": the nine categories (its point 3); a person states the category, since clause 1(3) decides the country by the market of the listing, which the platform does not hold (its point 4); a person states what a portfolio suits and the growth share is shown beside it (its point 9); a portfolio in use may change what it suits, and nothing follows before AD10 (its point 12). It refines the item in two places, confirmed as its points 1 and 2: the pages are in the slice, so AD6 no longer has "what a portfolio is for on its form", and an Instrument is split over categories and does not have one. The Regulations name no growth asset; two pages of Sorted were found and saved for the growth share (S17). It writes no answer of §8 as a rule. Its twenty points were confirmed as recommended on 2026-12-23.

### AD4. The advice record

- **What:** an advice record of a Customer: the nature and scope with its limits; the fact find version and the risk profile it rests on; one or more recommendations, each naming an account or "a new account" and what to do (assign this portfolio, keep the one it has, change it, remove it), with the reasons, the benefits, the risks and the alternatives considered; and a free part for advice the platform cannot act on. The platform marks a recommendation whose portfolio does not suit the Customer's profile, and the record cannot be given until a reason for the departure is written. The Adviser gives the record: from then it is a snapshot (P2) with the day and the way it was given. Then the Customer's decision, as the Adviser records it: accepted, declined or accepted in part, with the day and the channel, and what the Adviser did to check that the Customer understood.
- **Why here:** it is the centre of the plan and needs the three items before it.
- **Changes:** a resource of a Customer with a status of its own; new tables; a list of the firm's advice records.
- **Depends on:** AD1, AD2, AD3.
- **Also decide:** Q1 (the platform recommends nothing); Q3 (advice belongs to a Customer, a recommendation to an account); Q5 (no second person unless the firm asks for one); Q17 (the names of the people are kept); whether a record can be withdrawn after it was given, and what that means (recommended: it is replaced by a later record and never deleted); whether an advice record can be given with no fact find or no profile, for advice of a narrow scope (recommended: yes, with the nature and scope saying so; §2 lets the scope decide the depth); whether the record has a place for the limits the Customer was told (little information, reliance on another person's assessment), for extra steps taken for a vulnerable Customer, and for the conflicts and how the Customer's interests came first (§2, "Reasonable grounds" and "What a record of advice holds"; recommended: a text for each, asked for by no rule of the platform); that a recommendation which changes earlier advice, or replaces what the Customer has, says what that changes for them; Q2 with §8.1, for advice inside a discretionary service.
- **Reads before the spec:** S9 ss 431C, 431I–431P and Schedule 5 clauses 7 and 16 again; S10 and S11 in full again; S13 on the advice process.
- **Amends:** customers, api-design, domain-model, database-design, glossary; function-plan §7.
- **Spec:** [advice-records.md](../features/advice-records.md) (`accepted`, 2026-12-23; not landed). What it decides: an advice record of a Customer with a title, the nature and scope with its limits and the day they were explained, 0 to 20 recommendations and a free part for advice the platform cannot act on. A recommendation names one Custodial account of the Customer or a new one, says `Assign`, `Keep`, `Change` or `Remove`, names a portfolio of the firm, and holds the reasons, the benefits, the risks and the alternatives, and the goals of the fact find it serves. While a record is in preparation the platform works out the profile match of each recommendation, `Named`, `NotNamed`, `NotStated` or `NoProfile`, from `Portfolio.MatchFor` and the Customer's current assessment. `NotNamed` is a departure, and the record is given only with a reason for it; nothing else follows from a match. A person gives the record with a day and a channel. From then it keeps its content, the fact find version, the assessment with the profile, the net worth, each portfolio as it was and the names of the person and of the Adviser, and nothing changes it. The fact find version an advice record rests on is kept, and the next write of the fact find starts a new version. After the give a person of the firm records the Customer's decision, `Accepted`, `Declined` or `AcceptedInPart`, as lines that are added; a later record may replace an earlier one; a record given by mistake is withdrawn with a note. The Customer's Adviser and a TenantAdmin write and give with a new permission `advice.manage`; they and a ComplianceOfficer read with `advice.read`; the routes of the fact find and the risk profile take the two names too, and no role gains or loses a route. The Customer reads the given records of their own, without the firm's notes about its conduct. It links no assignment to advice, makes no document and has no page. Thirteen routes, one script with four tables and one column, two permissions; no problem code, event, setting, job or seed. The reads named above were made again for it, and the FMA information sheet on customer vulnerability, which was not held, was obtained and read (S18). It answers the item's "Also decide": a record is replaced by a later one and also withdrawn when it was given by mistake (its point 19); a record may be given with no fact find and no risk profile, and says so (its point 11); a text for the limits, which the Customer reads, and for the extra care and the conflicts, which the Customer does not (its R10, R15 and point 18); what a change of earlier advice and of the present portfolio means (its R12, R16 and point 7); one record for advice of every kind, with no field that says which (its point 4, the point §8.1 left to it). It refines the plan in three places: two permissions for advice in the place of the Customer names (its point 1, Q4), no copy of the fees and the holdings (its point 13, P2 and P8), and no setting for a second person in this slice (its point 16, Q5). Its twenty-six points were confirmed as recommended on 2026-12-23.

### AD5. An assignment that follows advice

- **What:** an assignment names the advice record it follows, or says in words why it follows none. The platform marks an assignment with no advice and one whose advice recommended another portfolio. A Tenant setting turns the first mark into a refusal. A removed assignment keeps its day and its person, and a read gives the history of an account's assignments.
- **Why its own item:** it changes an accepted flow and its tests. It is the one place where this plan can stop something.
- **Changes:** the assign route and the assignment; a read; the assign dialog.
- **Depends on:** AD4.
- **Also decide:** Q8 (a mark first; what the setting asks for; Customers who were there before keep their assignments); Q19 (whether an order on an unassigned account may name an advice record); what a change of weights by the firm means for accounts that followed advice (recommended: nothing is stopped; AD10 raises a reason).
- **Amends:** portfolios, rebalances §11, adviser-portal-portfolios. The history of assignments is also what the return of a model portfolio waits for (future-plans §16).
- **Finds in AD4:** a recommendation with an id that stays, for an assignment to name; it holds the account or "a new account", the action and the portfolio, and counts while its record is in force. The decision of the Customer is on the record (advice-records R43).
- **Spec:** [advice-assignments.md](../features/advice-assignments.md) (`accepted`, 2026-12-23; not landed). What it decides: an assignment has an advice link, lines that a person adds and nobody changes, each a recommendation of an advice record, a note or both. A person names it at the assign, `POST /accounts/{id}/portfolio` with `recommendationId` and `adviceNote`, or later for the Active assignment on `POST /accounts/{id}/portfolio/advice`, which trades nothing. The recommendation must be of a record in force of the account's Customer, for that account or for a new one, and a recommendation for a new account serves one account. The platform works out the status of a link at each read: `Follows`, `Differs` (another portfolio, or `Remove`), `NotInForce` (the record was replaced or withdrawn) or `NoAdvice`. With the Tenant's setting off, which is how it starts, an assign with no advice is taken as today. The setting is `advice` on the tenant item, `assignmentNeedsAdvice` and `adviceMonths` (12 to start), written by a SystemAdmin: while it is on, an assign needs a recommendation for the account and the portfolio, of a record in force, given within `adviceMonths` and accepted by the Customer, else 400 `advice_required`. It is on the assign only: no assignment that exists, no rebalance and no weight change is touched. A removed assignment keeps its time, its caller and its kind (`Unassigned`, `Replaced`, `PortfolioDisabled`), and `GET /accounts/{id}/portfolio/assignments` gives the history of an account's assignments with the link of each, for `portfolios.read` or `advice.read`. An order on an account that follows no portfolio may name a given advice record, with no mark and no stop. Naming advice takes `advice.manage`; a Customer reads nothing new. Two routes, one script with one table and six columns, one problem code; no permission, event, job, page or seed. It answers the item's "Also decide": a mark first, and what the setting asks for (its R13, Q8); an order may name an advice record, and the Customer's own instruction is still not asked (its R21, R23, Q19 with §8.1); a change of the weights changes no link and stops nothing (its R11). It refines the plan in three places: an assignment names a recommendation and not a record (its point 2), the gate also asks that the Customer accepted (its point 9, Q8), and the assign dialog is left to AD6 (its point 1). It is built after AD4 has landed. Its twenty points were confirmed as recommended on 2026-12-23.

### AD6. Pages for the first five items

- **What:** in the Adviser Portal, a tab Advice on the customer page with the fact find, the risk profile and the advice records; the forms of each; the advice named in the assign dialog; a list of the firm's advice records. In the Customer Portal, a page where the Customer reads their fact find, their answers, their profile and their advice. In the Back Office, the settings of a Tenant for advice.
- **Changes:** portal specs only; small server changes go in their "Server part".
- **Depends on:** AD1 to AD5. It may be split as the KYC pages were, one portal spec per item. AD5 left it the assign dialog with the choice of a recommendation, the advice link and the history on the account page, the advice record on the order form, and the two advice settings of a Tenant in the Back Office ([advice-assignments.md](../features/advice-assignments.md) §9, its point 1); AD4 left it the prefix `/advice-records` on the Adviser Portal BFF (advice-records §8).
- **Specs:** four portal specs, all in `review` (2026-12-23) and none a build contract: [adviser-portal-advice.md](../adviser-portal/adviser-portal-advice.md), the tab Advice with the fact find and the risk profile, which can be built now; [adviser-portal-advice-records.md](../adviser-portal/adviser-portal-advice-records.md), the advice records, their list, the advice in the Assign control with the history of assignments, and the advice record of an order, built after AD4 and AD5; [customer-portal-advice.md](../customer-portal/customer-portal-advice.md), a nav item Advice where the Customer reads what they told the firm, their risk profile and the advice they were given; [back-office-advice.md](../backoffice/back-office-advice.md), the page Advice of a Tenant with the risk questionnaire and the two advice settings. Three server changes are in their "Server part": the prefix `/advice-records` on the Adviser Portal BFF, and two steps of the rich seed, which gives its Customers fact finds, assessments, advice records and advice links (P10). They propose to decide what the earlier specs left to the pages: a seventh tab on the customer page; no filter and no order of the portfolios by a risk profile in the form of a recommendation (advice-records point 3); the Customer reads the profile match as a sentence and no score beside an answer; the Back Office names the portfolios whose suited profile a new version of the questionnaire drops (portfolio-purpose "Still open"). Two points that were first left open were decided on 2026-12-23: a ComplianceOfficer reads the assignments of an account in a read-only block on its tab Holdings, and the page of a Customer's account names the portfolio and the advice it follows, only while it follows one, for which advice-assignments R20 was changed. Forty-three points wait for confirmation in all. What a portfolio is for has its pages with AD3 ([portfolio-purpose.md](../features/portfolio-purpose.md) §9, its point 1), so they are no part of this item.

### AD7. Disclosure

- **What:** the disclosure texts of a firm, in the groups of the Regulations: the products it advises on and the providers, its limits, its fees for advice, its conflicts and incentives, how to complain and its dispute resolution scheme, its duties. Each group has versions with a day. For an Adviser: that they are a financial adviser, and any reliability event. For a Customer: a line each time a disclosure was given, with the day, the channel and the versions. The platform says what a Customer has not been given, and what changed since. An advice record cannot be given while the disclosure of r 229D is missing, by a Tenant setting.
- **Why its own item:** it is the one part of the plan with prescribed content (§2), and it is about the firm, not about a Customer.
- **Changes:** settings of a Tenant; a field or two on an Adviser; a sub-resource of a Customer.
- **Depends on:** AD4 for the stop. The texts can be written without it.
- **Also decide:** whether a change of a text is material is a person's judgement, stated when the version is saved (recommended, P1); whether the fees of the advice are typed or read from the advisory fee schedule (recommended: read, with a text beside it, P8); who writes the texts (Q6 names the pattern); that the firm's public page of r 229C is the firm's own site and out (§7).
- **Reads before the spec:** S2 rr 229A–229J and Schedule 21A in full again; S9 ss 431K and 431O again. S11 asks for the Customer's acknowledgement that the disclosure was received, so a disclosure line needs a place for it, beside the day and the channel.

### AD8. The advice document

- **What:** a PDF made when an advice record is given: the firm and the Adviser, the nature and scope, the facts and the risk profile the advice rests on, each recommendation with its reasons and risks, the fees, the disclosure of r 229E or where it is, and the projection when there is one. It is made once by an event, stored, and read by the Customer in the Customer Portal and by the firm on the advice record.
- **Why its own item:** it is a catalog report with a generator, a grant and a place in two portals, as the trade confirmation is.
- **Changes:** a catalog report made by an event; a row on the Customer Portal reports page or a page of its own.
- **Depends on:** AD4. AD7 and AD9 each add a section when they land.
- **Also decide:** Q18 (stored, not made on request); whether it is off for a Customer until a TenantAdmin turns it on, as other event documents are (recommended: no; a document of advice goes with every advice record given); the sentence of no claim (P6); what it prints for a recommendation the platform marked.
- **Amends:** reports, bff-customer-portal, customer-portal; glossary.
- **Finds in AD4:** the item of a given record holds everything the document prints but the firm details and the fees, which are read by the given day; AD4 raises no event, so this item adds the event of a give with its subscriber, and decides what the records given before it get (advice-records R30, R44, R47).

### AD9. The projection of a goal

- **What:** for a goal of the fact find: what the money may be worth on the goal's day, from the value now, the contributions and an assumed return, in today's dollars, and whether it reaches the amount of the goal. The assumptions are a setting of the Tenant with dated versions: a return for each risk profile, inflation, and the growth of contributions. An advice record keeps the projection it showed, with its assumptions (P2, P7).
- **Why its own item:** it is the algorithm of the plan. It is worked out in a spreadsheet first, and the worked numbers become its tests (function-plan §8).
- **Changes:** a read of a Customer; a setting of a Tenant; a section of the advice document and of both portals.
- **Depends on:** AD1 and AD2. It can run at any point after them.
- **Also decide:** Q9 (the method and the starting values of Schedule 7A, one figure and not a range); whether a second line shows a poor outcome (recommended: later, with a method that is published; the Sorted navigator is one, with its means and standard deviations in §2; a range of outcomes from simulated returns is §7); fees (recommended: the assumed return is after fees and the document says so, as the Regulations' form does); tax; whether the value now is the Custodial accounts only or includes lines of the fact find; whether a goal that is an income counts New Zealand Superannuation (recommended: as a setting with a day, since the rates change each 1 April, and never counted without saying so).
- **Reads before the spec:** S2 Schedule 7A again; S15 for the rates of the day; S16 in full.

### AD10. Review of advice

- **What:** reasons to look at a Customer's advice again, raised once per fact by a daily job or by a person: the firm's interval since the last advice has passed; the fact find or the risk profile changed after the advice; the profile is older than the firm allows; the portfolio of an assigned account changed its weights or what it suits; an account is assigned without advice. A reason is closed by a new advice record or by a person's decision that no new advice is needed, with a note. A list of the firm's reasons, a count in the nav and a line of the Dashboard panel, for an Adviser too.
- **Why last:** it needs every record before it, and the pattern exists (§1.2).
- **Changes:** a job on the `worker`; a sub-resource of a Customer; a list; settings of a Tenant.
- **Depends on:** AD4 and AD5.
- **Also decide:** whether these are the review reasons of due-diligence-review with new kinds, or a list of their own (recommended: their own, P3; the same shape); whether a review that changes nothing is itself advice (§2: a recommendation to keep a product is advice, so the "no new advice" decision may need to be an advice record of a small scope); the starting interval (recommended: 12 months, which is what the regulator expects at least of a discretionary service made for one investor, §2; nothing read fixes one for advice alone).
- **Reads before the spec:** S5 on ongoing suitability; S11 on ongoing advice; S12 on monitoring and reviews.
- **Finds in AD4:** what a record in force keeps, to compare with what is there now: the number of the fact find version, the assessment, which may be withdrawn since, each portfolio with its suited profiles, and the given day. A new record that names the old one in `replaces` is how a review ends in new advice (advice-records R29, R34, R44). **Finds in AD5:** the status of the advice link of each Active assignment; `NoAdvice` and `NotInForce` are the reason "assigned without advice", and for a link that reads `Follows` this item compares the portfolio of today with the one the record keeps (advice-assignments R10, R11, R27).

### Candidates

| Candidate | What | Needs first |
| --- | --- | --- |
| AD11. The Customer answers | The Customer fills in the fact find and the questionnaire, and says that they read and accept the advice, in the Customer Portal | The reversal of custodial-roadmap D6, as a decision of its own; kyc-roadmap KY12 asks for the same. A person of the firm still takes the answers over (P1) |
| AD12. The mandate of a discretionary service | The investment authority of an assigned account as a record: its limits, the day the Customer granted it, and the investment proposal of the Regulations as a document. A break of a limit | Q2; S9 ss 432A–442 again, S12 in full and the rest of Schedule 21. The contents of the authority are in §2. It gives "assigning a portfolio is the mandate" (rebalances §11 point 3) something to point at |
| AD13. An assignment that is not discretionary | A rebalance is confirmed only with the consent of the Customer that the Adviser recorded | custodial-roadmap O3; rebalances §11 "Still open". With AD11 the Customer could consent themselves. The name needs care: under s 432A(2) a right to be consulted, or to countermand, does not take a service out of the discretionary kind (§2, §8.1) |
| AD14. A complaints register | A complaint of a Customer with its dates and each action, and the information of r 229F given within 2 working days | Nothing. It is small, and wider than advice |
| AD15. Who may advise | For each Adviser: what they are competent to advise on, how that is shown, and the learning of each year. A check that the person who gives an advice record may give that kind | S1 standards 6 to 9; S9 ss 431F, 431G, 431R–431T; S13 on nominated representatives. A financial adviser has a registration that can be recorded and looked up |
| AD16. Wholesale clients | A mark that a Customer is a wholesale client, with the ground, and what the plan then does not ask for. Only a part of the duties falls away (§2, "Who the rules protect"). The ground, its day and its evidence are kept, since the test is made before each service, a certificate lasts 2 years and the Customer may opt out | S9 Schedule 5 clauses 4 to 6 and Schedule 1 clauses 35 to 46 again. The answer may differ between advice and a discretionary service |
| AD17. Advice by the platform | The platform recommends a portfolio from the answers, with no person | A reversal of P1. The firm would give advice through a tool, and S11 asks it to keep details of the algorithm, S13 to filter out people the tool does not suit. The rest of its duties for that were not read |
| AD18. An investment plan beyond the platform | Recommendations about External accounts, property and debt as structured lines, not text | future-plans §13 for property and loans; households and joint accounts (function-plan §7) |

---

## 7. What this plan leaves out

| Item | Where it goes |
| --- | --- |
| The firm's licence, its advice process, its oversight of advisers, its compliance assurance, its regulatory returns, its business continuity plan | The firm's. The platform holds records that help show them (S3 conditions 3 to 7) |
| The firm's public disclosure page (r 229C) | The firm's own Internet site. AD7 holds the texts and can print them |
| Advice on insurance, on loans and on KiwiSaver funds | Not planned. The platform has no such product. The free part of an advice record (AD4) can say what an Adviser said |
| A range of outcomes from simulated returns, and an optimiser that builds a portfolio | Not planned. One published method was read since, the Sorted navigator (§2). It does not change the answer: a judgement of that kind is what future-plans §2 was set aside for |
| A benchmark, attribution and risk figures of a portfolio | future-plans §16 |
| The yearly DIMS report and the reports of regulations 210 to 212 | reports-roadmap F5 |
| Telling a Customer by email that a document waits, and their agreement to read documents in the portal | reports-roadmap F1; the email port sends nothing today |
| A Customer's own tax position in a projection | Not planned, as in performance-roadmap §7 |
| Removing records after their time | kyc-roadmap KY16. The plan keeps everything; the 7 years of §2 is a minimum, and the Code asks that client information is not kept longer than it is needed (Q14) |
| Advice to two people together | Households and joint accounts are not built (function-plan §7) |

---

## 8. Questions and recommendations

Every answer was **confirmed** on 2026-12-22 as recommended. The spec named in the last column writes it as a rule and may refine it. Two of them rested on rules that were read second hand, Q2 and Q14. The Act was read after the confirmation; §8.1 says what it adds. No answer was changed.

| # | Question | Recommendation | Decided in |
| --- | --- | --- | --- |
| Q1 | Does the platform record advice a person gave, or does it also recommend? | It records. It works out a score, a mark and a projection, and a person recommends (P1). Advice by the platform is AD17 | AD4 (advice-records R5) |
| Q2 | Is the firm of a Tenant a financial advice provider, a DIMS provider or both, and which duties does the plan serve? | The plan serves the duties of advice. Whatever the licence, advice to enter a discretionary service comes from an adviser (§2), so a recommendation of a portfolio is advice in both cases. The documents of the discretionary service itself are AD12. The legal question stays the firm's, as rebalances §11 says of the licence | AD4 (advice-records R8: one record for every kind of advice, and no field that says which; §8.1); AD12 |
| Q3 | Does advice belong to a Customer or to an account? | To a Customer. A recommendation inside it names an account, or a new one. A goal may be served by several accounts | AD4 (advice-records R6, R11) |
| Q4 | Who writes and who reads? | The Customer's Adviser and a TenantAdmin write, with the scope of the Customer routes. A ComplianceOfficer reads, since they read every Customer of the firm. The Customer reads their own (P4). No new role | AD1 (fact-finds R1, R2, R27: no new permission either); AD2 (risk-profiles R1 to R3: no new permission); AD4 (advice-records R1 to R3. Refined: two permissions, `advice.read` and `advice.manage`, for the three records of advice, held by the same roles; still no new role) |
| Q5 | Does advice need a second person? | No. The duty is on the person who advises, and nothing read asks for a second. A Tenant setting may ask that a TenantAdmin looks at an advice record the platform marked before it is given, as part of the firm's oversight | AD4 (advice-records R3: one person gives. Refined: the setting is not built in that slice; the firm finds the records with a departure in the list, its R39) |
| Q6 | Who writes a questionnaire and the other settings, and how does a version work? | A SystemAdmin with the Tenant, in the Back Office, as the due diligence settings are. A questionnaire and a set of assumptions have dated versions that never change once used, as a fee schedule has. Moving the writing to a TenantAdmin is a later choice | AD2 (risk-profiles R1, R3, R6, R12: a SystemAdmin writes the questionnaire on a sub-resource of the Tenant. Refined: every write is a new version with a number, in effect at once and with no date) |
| Q7 | Which risk profiles exist? | An ordered list of the Tenant, 2 to 10 names, starting with Defensive, Conservative, Balanced, Growth and Aggressive, and said to be only a start. A name that leaves the list stays on the records that used it | AD2 (risk-profiles R5, R9, R13. Refined: the list is part of a version of the questionnaire, and each profile has a description) |
| Q8 | Is an assignment without advice refused? | Marked. A Tenant setting, off to start, refuses an assignment that names no advice record given to that Customer for that account and portfolio within so many months. An assignment made before the setting was on stays | AD5 (advice-assignments R2, R12 to R15. Refined: the assignment names a recommendation, and under the setting the Customer must have accepted the advice) |
| Q9 | Which method and assumptions does a projection use? | One figure by the formulas of Schedule 7A of the Regulations, in today's dollars. The assumptions are the Tenant's, dated, starting with that Schedule's values per profile. The document says they are assumptions and whose | AD9 |
| Q10 | Is the fact find a part of the due diligence record? | No. Its own record, with its own readers and versions (P3). A page may show both to a person who may read both; nothing is copied from one to the other | AD1 (fact-finds R4, R8) |
| Q11 | What does a Customer read? | Their fact find, answers, profile, advice records and documents, and the disclosure lines. Not the internal notes of an Adviser, if a spec adds any | AD1 (fact-finds R27: all of the fact find, and no internal note is added); AD2 (risk-profiles R31: all of an assessment but who recorded it; no withdrawn one, and not the questionnaire); AD4 (advice-records R40: the given records, and not the firm's part, which is the first internal note); AD6 |
| Q12 | How is the Customer's decision recorded? | By the Adviser: accepted, declined or in part, with the day, the channel and a note (P9). The Customer's own tick is AD11 | AD4 (advice-records R32, R33: lines that are added, with what the person did to check that the Customer understood) |
| Q13 | What about External accounts? | They count in the financial situation through the net worth read. A recommendation the platform can act on names a Custodial account. Advice about what is held elsewhere is text in the free part | AD1 (fact-finds R10, R22); AD4 (advice-records R11, R14) |
| Q14 | How long are the records kept? | Nothing is removed. A spec states the 7 years of §2 as the minimum and shows no keep-until day until KY16 decides what a removal is | AD4 (advice-records R36; a record in preparation that is discarded is removed, its R20) |
| Q15 | Which words? | Customer, not client. Risk profile for advice; risk rating stays the anti-money laundering word. Advice record and advice document; "statement of advice" is not used | AD1 (fact-finds §11, "Found while writing"; its four glossary terms); AD2 (risk-profiles R5, R20, R33; its four glossary terms); AD4 (advice-records §11, point 26; its four glossary terms); glossary |
| Q16 | Does a company or a trust get advice? | The order is built for a Customer who is one person. A company or a trust may have a fact find in text and an advice record; a risk profile of an entity is decided when a spec needs it | AD1 (fact-finds R4); AD2 (risk-profiles R4: the same assessment for a company or a trust, with a note that says who answered) |
| Q17 | Who is the person who advised, later? | The advice record keeps the id and the name of the Adviser at that moment, as a due diligence decision does (due-diligence-decision R20). The platform keeps no history of a Customer's Advisers | AD4 (advice-records R27: the person who gave the record and the Adviser of the Customer at that moment, each with the name) |
| Q18 | Is the advice document stored? | Yes, once, for good, by the report pipeline. It is what the Customer was given, and the snapshot of the advice record is what it was made from | AD8 |
| Q19 | May an order on an unassigned account name an advice record? | An optional link, with no mark and no stop, in AD5. Whether an order was the Customer's own instruction is not asked | AD5 (advice-assignments R21 to R23) |

### 8.1 What the Act adds to these answers

Written on 2026-12-22, after the answers were confirmed. The answers above are as they were confirmed. A row marked "to settle" goes to the person who decides, with the spec named.

| Answer | What was read | What follows |
| --- | --- | --- |
| Q2 | Advice to enter a discretionary service is advice, as the answer says. But advice given as part of a licensed one is not regulated financial advice (Schedule 5 clause 16(1)), while a review of whether the service suits the person is (S12) | **Settled in AD4** (advice-records R8, its point 4; accepted 2026-12-23), as recommended here. The first recommendation of a portfolio is advice in both cases. For a later change inside the service, "advice in both cases" is wider than the Act. The platform keeps one record for both and does not say which it was; the firm decides whether a change needs one, and no flow waits for a record |
| Q5 | The provider answers for the advice (s 431H) and takes all reasonable steps so that its people comply (s 431Q). Nothing read asks for a second person | Stands. The setting serves s 431Q |
| Q12 | The regulator's sheet asks for evidence that the client understood, and for an acknowledgement that the disclosure was received (S11) | Stands for the decision. AD7 adds the acknowledgement |
| Q14 | Nothing in ss 431A–431U gives a time. The 7 years are a licence condition | Stands |
| Q19 | Carrying out an instruction to acquire or dispose is not advice (Schedule 5 clause 7) | Stands: an order with no advice record is an ordinary case. "Whether an order was the Customer's own instruction is not asked" was looked at again in AD5, since the difference has a meaning in the Act, and stays: a flag with no record of the instruction behind it would read as more than it is (advice-assignments R23, its point 17) |
| AD13 (a candidate, no answer of §8) | A right to be consulted or to countermand does not matter (s 432A(2)) | **To settle when AD13 is chosen.** Whether a consent before every rebalance leaves the firm deciding is a legal question for the firm. The platform records the consent and does not call the service non-discretionary |

---

## 9. Recommended order and tracking

Each step depends only on earlier steps.

| Step | Item | Closes | Spec | Status |
| --- | --- | --- | --- | --- |
| 1 | AD1 the fact find | — | [features/fact-finds.md](../features/fact-finds.md) | accepted (2026-12-22); landed (2026-12-22). Its twenty points confirmed as recommended. Accepted without the Act (its point 1), which was read later the same day and changes no rule of it |
| 2 | AD2 the risk profile | — | [features/risk-profiles.md](../features/risk-profiles.md) | accepted (2026-12-22); landed (2026-12-22). Its twenty-two points confirmed as recommended. It refines Q6 and Q7 (its points 1 and 2) |
| 3 | AD3 what a portfolio is for | The asset category that reports-roadmap F5 lacks | [features/portfolio-purpose.md](../features/portfolio-purpose.md) | accepted (2026-12-23); landed 2026-12-23. Its twenty points confirmed as recommended. It refines the item in two places (its points 1 and 2) |
| 4 | AD4 the advice record | "Advice documents / SoA" of function-plan §7, as a record | [features/advice-records.md](../features/advice-records.md) | accepted (2026-12-23); not landed. Its twenty-six points confirmed as recommended. It refines Q4, Q5, P2 and P8 (its points 1, 16 and 13) |
| 5 | AD5 an assignment that follows advice | The history of assignments that future-plans §16 waits for | [features/advice-assignments.md](../features/advice-assignments.md) | accepted (2026-12-23); not landed. Its twenty points confirmed as recommended. It refines Q8 (its point 9) and leaves the dialog to AD6 (its point 1). Built after AD4 |
| 6 | AD6 pages for the first five items | — | [adviser-portal-advice.md](../adviser-portal/adviser-portal-advice.md), [adviser-portal-advice-records.md](../adviser-portal/adviser-portal-advice-records.md), [customer-portal-advice.md](../customer-portal/customer-portal-advice.md), [back-office-advice.md](../backoffice/back-office-advice.md) | four portal specs in review (2026-12-23). The first, and parts of the third and the fourth, can be built before AD4 lands |
| 7 | AD7 disclosure | — | — | not started |
| 8 | AD8 the advice document | "Advice documents / SoA" of function-plan §7, as a document | — | not started |
| 9 | AD9 the projection of a goal | — | — | not started |
| 10 | AD10 review of advice | future-plans §14 | — | not started |

AD2 can run beside AD1. AD9 can run at any point after AD2. AD7 can change places with AD8. The candidates get a step when one is chosen.

Where the plan stands (2026-12-23): the answers of §8 are confirmed. AD1 is accepted and landed, [features/fact-finds.md](../features/fact-finds.md). AD2 is accepted and landed, [features/risk-profiles.md](../features/risk-profiles.md). AD3 is accepted and landed, [features/portfolio-purpose.md](../features/portfolio-purpose.md). AD4 is accepted and not landed, [features/advice-records.md](../features/advice-records.md): it is the open work. AD5 is accepted and not landed too, [features/advice-assignments.md](../features/advice-assignments.md), and is built after AD4. AD6 has four portal specs in `review`, which are not build contracts. No other item has a spec, so nothing else may be built. This plan asked that the Act is read before the spec of AD1. It was not held then, and the spec was accepted without it (its §11, point 1). The Act was obtained and read later on the same day: §2 and §6 follow it, no rule of AD1 changes, and §8.1 named two points to settle: the one in AD4 is settled by its spec, and the one in AD13 waits until that candidate is chosen. What AD4 waited for in §11.1 is held.

---

## 10. Existing documents each item touches

| Item | Documents |
| --- | --- |
| AD1 | customers, api-design, domain-model, database-design, glossary, function-plan §7, bff-adviser-portal, bff-customer-portal |
| AD2 | tenants (one sub-resource), customers, compliance-role, fact-finds, api-design, domain-model, database-design, glossary, bff-adviser-portal, bff-customer-portal |
| AD3 | portfolios, instruments, instrument-tax-attributes, risk-profiles, demo-tenant-seed, rich-demo-seed, rich-seed-outside-development, adviser-portal-portfolios, adviser-portal-page-structure, back-office-instruments, back-office, bff-adviser-portal, api-design, domain-model, database-design, ADR 0010, glossary, reports-roadmap F5 |
| AD4 | customers, fact-finds, risk-profiles, portfolio-purpose, compliance-role, tenants, net-worth, bff-adviser-portal, bff-customer-portal, api-design (permissions), domain-model, database-design, glossary, function-plan §7, the known issue of the request log |
| AD5 | advice-records, portfolios, rebalances, orders, tenants, compliance-role, adviser-portal-portfolios, bff-adviser-portal, bff-customer-portal, api-design, domain-model, database-design, glossary, performance-roadmap §7, future-plans §16 |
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
| S1 | Code Committee, "Code of Professional Conduct for Financial Advice Services", version 2, in force 1 November 2025 | In full, from the local copy. Standards 1 to 5 again on 2026-12-23, for the spec of AD4 |
| S2 | Financial Markets Conduct Regulations 2014, as at 1 July 2026 | From the local copy: rr 71AA, 183, 194, 205, 206, 225, 226 and 229A–229M; Schedule 7A in full; Schedule 21 clauses 25 to 31, and clause 32 to subclause (2)(b); Schedules 21A and 21B in full. Schedule 21 clause 1(1) to (3A). For the spec of AD3, on 2026-12-22: Schedule 21 clause 1 in full and clauses 25 to 28 again, regulation 211(1)(l) with (2)(ea) and (2)(eb), Schedule 4 clause 1(4) and clauses 67 to 69. Schedule 21 clauses 2 to 24 and 33 to 44 not read. On 2026-12-22 this was the latest version on the legislation site |
| S3 | Financial Markets Authority (FMA), "Standard Conditions for full financial advice provider licences", November 2020 | Part A, conditions 1 to 7. Parts B and C not read |
| S4 | FMA, "Self-assessment tool: Record keeping" | In full |
| S5 | FMA, "Financial Advice Provider Monitoring Insights", 30 May 2024; and the information sheet "Monitoring of licensed Financial Advice Providers", updated February 2024 | Of the report: the sections on regulated financial advice, the nature and scope of advice, suitability, the investments part of client understanding, and record keeping. Of the sheet: pages 1 and 2. The sections on the nature and scope of advice and on suitability again on 2026-12-23, for the spec of AD4 |
| S6 | FMA pages "Investment planning and financial advice" (updated 7 April 2025) and "What to expect from your financial adviser" (updated 24 May 2021) | In full. The page "Financial advice provider" of the KYC roadmap (its S10) was not read again |
| S7 | FMA, "Standard Conditions for discretionary investment management service (DIMS) licences", June 2025; and the page "Discretionary Investment Management Service (DIMS)", updated 2 June 2026 | Condition 2 of the conditions. Of the page: obligations, investor reporting and notifying the FMA |
| S8 | Sorted (Te Ara Ahunga Ora Retirement Commission), "Investor profiler", as saved on 2026-12-22 | The 7 questions, the score of each answer and the ranges of the five investor types, which the page holds as data. The assumptions of its example graphs are not on the page. An example of a questionnaire, not a rule |
| S9 | Financial Markets Conduct Act 2013, as at 2 November 2026 | From the local copy, after the first version of this plan: the definitions of s 6(1) on advice and discretionary services, s 7, s 388, ss 426A–431, ss 431A–431U in full, ss 432A–441; Schedule 1 clauses 35 to 46; Schedule 5 clauses 1 to 7 and 16 to 18. Schedule 5 clauses 8 to 15, the other exclusions, not read. The amendments not yet in force that the site lists were looked at and none changes these sections; the Financial Markets Conduct Amendment Bill (Bill 135 of 2025) would, and would rename "financial advice product" to "FMC product" (`laws/INDEX.md`, "Things to check by hand"). Sections 431C and 431I to 431Q and Schedule 5 clauses 7 and 16 again on 2026-12-23, for the spec of AD4 |
| S10 | FMA, guidance on reasonable grounds for financial advice about financial products, February 2023 | In full. Again in full on 2026-12-23, for the spec of AD4 |
| S11 | FMA, information sheet "Record keeping for financial advice providers", May 2022 | In full. Again in full on 2026-12-23, for the spec of AD4 |
| S12 | FMA, DIMS licensing guide, Part B4, version 5, December 2024 | Pages 16 to 20: new investors, the investment authority, selecting investments, monitoring and reviews |
| S13 | FMA, guide to the requirements of a full financial advice provider licence, version 11, December 2026 | The parts on nominated representatives, the advice process, conflicts and record keeping. The parts on conflicts, the advice process, complaints and record keeping again on 2026-12-23, for the spec of AD4 |
| S14 | CFA Institute, "Investment Risk Profiling: A Guide for Financial Advisors", 2020 | The executive summary, the introduction, the scoring table and the decision rules. Copyright of the CFA Institute; a method, not a rule |
| S15 | Work and Income, "How much you can get for NZ Super", as saved on 2026-12-22 | The rates from 1 April 2026 |
| S16 | Sorted, "How our calculators and tools work" and "How the retirement navigator works", as saved on 2026-12-22 | The assumptions of the retirement calculator and of the navigator; those of the KiwiSaver calculator in part |
| S17 | Sorted, "KiwiSaver: which fund suits?" (page modified 28 April 2026) and "Types of investments" (page modified 21 October 2026), as saved on 2026-12-22 | Found for the spec of AD3. Of the first: what Sorted counts as growth assets, and its five groups of funds. Of the second: the kinds of investment to the part on alternatives. A publisher's grouping, not a rule |
| S18 | FMA, information sheet "Customer vulnerability – our expectations for providers", first published June 2020, updated September 2021 | In full, on 2026-12-23. Obtained for the spec of AD4: the record keeping sheet (S11) points to it for the extra steps taken with a vulnerable client. It is about a firm's policies, staff, service and communications, and names nothing that a record of one piece of advice must hold |

### 11.1 What could not be read at first

The first version of this plan was written on 2026-12-22 without the documents below, and AD1 was accepted without them (fact-finds §11, point 1). All of them were obtained later on the same day and are in `laws/`. The legislation site, which refused earlier fetches, answers a plain download since then.

| What | State |
| --- | --- |
| Financial Markets Conduct Act 2013 | Held and read in the parts S9 names. The definition of a discretionary service, looked for in s 392, is in s 432A: s 392 was repealed on 15 March 2021 |
| FMA guidance on record keeping, and on reasonable grounds | Held and read: S11, S10 |
| FMA DIMS licensing guide Part B4, and the guide to the financial advice provider licence | Held and read in part: S12, S13 |
| The rates of New Zealand Superannuation, and the assumptions of the Sorted calculators | Held and read: S15, S16 |
| A published method for a risk tolerance questionnaire | Held and read in part: S14 |
