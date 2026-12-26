---
title: Managed fund roadmap
status: note
language: en
created: 2026-12-25
updated: 2026-12-26
related:
  - ../function-plan.md
  - ../future-plans.md
  - valuation-roadmap.md
  - advisory-fee-roadmap.md
  - performance-roadmap.md
  - fif-roadmap.md
  - custodial-roadmap.md
  - ledger-replay-roadmap.md
  - reports-roadmap.md
  - advice-roadmap.md
  - kyc-roadmap.md
  - ../features/instruments.md
  - ../features/instrument-prices.md
  - ../features/market-data-history.md
  - ../features/simulated-instruments.md
  - ../features/instrument-tax-attributes.md
  - ../features/portfolio-purpose.md
  - ../features/accounts.md
  - ../features/custody-modes.md
  - ../features/client-money-accounts.md
  - ../features/in-kind-transfers.md
  - ../features/bank-reconciliation.md
  - ../features/valuation-run.md
  - ../features/account-valuation.md
  - ../features/valuation-history.md
  - ../features/advisory-fee-accrual.md
  - ../features/advisory-fee-collection.md
  - ../features/orders.md
  - ../features/trade-settlement.md
  - ../features/portfolios.md
  - ../features/rebalances.md
  - ../features/internal-transfers.md
  - ../features/withdrawals.md
  - ../features/deposit-matching.md
  - ../features/interest-run.md
  - ../features/dividends.md
  - ../features/corporate-actions.md
  - ../features/income-summary.md
  - ../features/fif-income.md
  - ../features/account-performance.md
  - ../features/period-close.md
  - ../features/outside-date-booking.md
  - ../features/ledger-check.md
  - ../features/reports.md
  - ../features/trade-confirmation.md
  - ../features/customer-statement.md
  - ../features/fee-income-report.md
  - ../features/funds-under-management-report.md
  - ../features/net-worth.md
  - ../features/due-diligence-decision.md
  - ../features/advice-records.md
  - ../features/advice-disclosure.md
  - ../features/managed-funds.md
  - ../features/fund-valuation.md
  - ../features/fund-units.md
  - ../features/fund-dealing.md
  - ../features/fund-charges.md
  - ../adr/0010-instrument-catalog.md
  - ../adr/0013-roles-authorization-single-user-table.md
  - ../adr/0020-account-custody-mode.md
  - ../adr/0021-outside-parties-behind-ports.md
  - ../adr/0022-derived-cost-restated-in-place.md
  - ../adr/0023-accounts-of-a-managed-fund.md
  - ../known-issues/eodhd-nz-jp-coverage.md
---

# Managed fund roadmap

This document plans what the platform does so that a firm can run a fund of its own: a fund with assets, units that Customers hold, a unit price that the platform works out for each pricing day, applications and redemptions at that price, a management fee inside the price, the tax of the fund attributed to each unit holder, and the documents of a fund. It opens the row "A managed fund of the firm" of [function-plan.md](../function-plan.md) §7 and the direction of [future-plans.md](../future-plans.md) §15. Its first four items, MF1 to MF4, are built (MF1 to MF3 accepted 2026-12-25; MF1 landed on that day, MF2 and MF3 on 2026-12-26; MF4 accepted 2026-12-26, landed 2026-12-26); nothing else of it is. Its fifth, MF5, has an accepted spec (2026-12-26) and is not built.

Today the platform holds and trades the Instruments of a catalog for a Customer, in the Customer's own account. Every price comes from a market data connection; the platform works out none. A fund is a second kind of product: many people own one pool of assets together, and each owns a share of it that only the fund's own arithmetic can price. This plan adds the pool, the share, the price, and the two things that follow from a pool: what happens when the price was wrong, and whose tax the fund's income is.

How to use this document:

- It is a `note`, not a build contract. Each item in §6 needs its own discussion and Feature Spec before any work starts. Do not create tables, routes, permissions or handlers from this file.
- Names in this file are working names. They become glossary terms only when a spec adopts them. Five need care. **Fund**: the glossary has *funds under management*, where "funds" means money; this plan says **managed fund** for the new product, and never "fund" for money. **Custodian**: the platform's custodian holds the securities of Customers in a *safekeeping account*; the custodian of a managed fund holds the fund's assets and is another role, which the law keeps apart from the firm (§2). **Unit holder**: the Income Tax Act says "investor" and the Financial Markets Conduct Act says "scheme participant" for the person who holds units; on the platform that person is a **Customer**, and this plan says unit holder for a Customer who holds units. **Application**: an application for units is not an *order*, which is an instruction to the Tenant's broker. **Pricing day**: a day on which a fund is priced; the glossary has *valuation day* for the UTC date of any valuation, and a fund valuation exists for every one, so this plan says pricing day since the spec of MF3 (fund-units R12).
- The rules in §2 are a summary for planning, read on 2026-12-25 from the sources in §11. Each spec reads its rules again from the primary source. This file settles no rule, no rate and no threshold, and nothing built from this plan claims that a firm which uses it meets the law.
- The answers in §8 are recommendations. Q2, Q3, Q20 and Q25 were confirmed on 2026-12-25, as recommended, with the spec of MF1, and Q4 and Q24 as far as MF1 needs them. Q6 was confirmed on the same day with the spec of MF2, and Q7 as that spec refines it. Q1, Q8 and Q10 were confirmed on the same day with the spec of MF3, with Q12 for a price and the setting of Q7. Q5 and Q9 were confirmed on 2026-12-26 with the spec of MF4. Q13 and Q14 were confirmed on the same day with the spec of MF5. **No other answer is confirmed.**
- The order in §9 is a recommendation. When an item gets a spec, or lands, update its row in §9.

---

## 1. Assessment

### 1.1 What the platform holds for a fund, and what is missing

| The platform holds | Where | What it is for, and what it lacks for a managed fund |
| --- | --- | --- |
| A catalog of Instruments per Tenant. An Instrument has a symbol, a name, a quote currency, an issuer country, a FIF treatment per tax year and asset categories. It has no kind | instruments R5, §6.1; instrument-tax-attributes R4, R7; portfolio-purpose R4 | A fund that another manager runs is an Instrument like any other, and an Instrument with several asset category rows is read as a fund. Nothing says that an Instrument is a unit of a fund of the firm, and no attribute says that an Instrument is a PIE. MF3 links an Instrument to its fund as its unit (fund-units R3, R5; accepted 2026-12-25, landed 2026-12-26) |
| Prices from a market data connection only: a daily job, no write route, "Per-tenant price overrides" out of scope. A missing price is empty, never 0. A row is final after two days and is then never changed | instrument-prices R6, R7, §2; market-data-history R4, R5; simulated-instruments R4 | The platform works out no price. The shape fits all the same: a connection serves the Instruments whose symbol ends in its suffix, and a final row never changes, which is what a price that people traded at needs. MF3 writes the unit price of a fund as a price row of the platform's own, final when it is written (fund-units R7, R24; accepted 2026-12-25, landed 2026-12-26) |
| An Account belongs to one Customer. A Custodial account is held and traded by the platform. The client money account and the safekeeping account hold Customers' cash and securities only, "never the firm's own" | accounts R5; glossary "Custodial account"; client-money-accounts R4; in-kind-transfers R3 | Nobody but a Customer owns assets on the platform. A fund has nowhere to hold its cash and its holdings. MF1 gives it one (managed-funds R10, R11, R17, R18; accepted and landed 2026-12-25): an Account belongs to a Customer or to a managed fund, and a fund has a bank account and an account at a custodian of its own |
| The flows of a Custodial account: deposits from the bank feed, orders by quantity at the broker, fills, settlement, corporate actions, dividends with an entitlement from the ex-date, interest | orders R5, R6; dividends R13, R14; corporate-actions R3; interest-run | Everything a fund needs to buy, hold and be paid on its assets. No flow issues or cancels a holding against cash, and an order cannot be placed by amount (orders R6) |
| Cash moves between two Custodial accounts of one Customer only. A withdrawal goes to the Customer's own bank account | internal-transfers R8; custodial-roadmap D14; withdrawals R40, R41 | A Customer's cash reaches the broker's settlement, the Customer's bank account and the firm's fees, and nothing else. It cannot reach a fund |
| A stored valuation per Account and day, with a line per holding, written on the second day after and never changed. It leaves out what is earned and not yet posted: a dividend between its ex-date and its payment, an accrual | valuation-run R4, R8, R10; account-valuation R6, R15, R16; valuation-roadmap Q8 | The value of a fund's assets on a day, as a fact. What it leaves out is "a known understatement" that does no harm in a report. In a price it does: people come in and go out at it. MF2 counts a dividend that has gone ex as a line of the fund's own valuation (fund-valuation R10, R11; accepted 2026-12-25, landed 2026-12-26) |
| The advisory fee: a daily accrual of `bands.Apply(total) / 365` to 8 decimals on the stored total, one row per Account and day that never changes, collected each month. The accrued amount is in no valuation | advisory-fee-accrual R13, R14, R16, R31 | The pattern of a fee by the day. A management fee differs in one point: accrued and unpaid, it is a debt of the fund, so it is part of the price. It is that in MF5: a liability line of the fund valuation ([fund-charges.md](../features/fund-charges.md) R19; accepted 2026-12-26, landed 2026-12-26) |
| The time-weighted return of an account: daily factors linked into an index that is 1 on the opening day. Tax withheld for a Customer is a flow out | account-performance R11, R13–R16 | A unit price is this index with a dollar sign. The return of a fund is the change of its price (§2). No return of a fund exists, and none after tax |
| A tax profile per Customer: tax residency, whether the firm holds the IRD number, the RWT rate. "The platform never stores the IRD number" | interest-run R2, R4 | Withholding on a payment. It holds no prescribed investor rate, and no tax is worked out for a person by the day |
| Withholding on a dividend at one rate for everyone, the imputation credit on the entitlement. RWT-exempt status and listed PIE dividends are out of scope | dividends R14, R33, §2 | A dividend paid to a fund would be taxed as a person's dividend is. The tax of a fund is not built anywhere |
| The FIF income of a Customer for a tax year, and the FIF treatment of each Instrument. "The periodic FDR method of unit valuers" is out of scope | fif-income §2; instrument-tax-attributes R7, R12 | The treatment rows say which holdings of a fund are New Zealand shares, exempt Australian shares or attributing interests. The method a fund must use (§2) is not built. A unit of a New Zealand fund is `NotForeign` for its holder |
| A ledger replay restates a derived cost in place. "A stored valuation, an interest accrual, an entitlement and a stored report execution stay as written". No Transaction is booked in a closed period | ADR 0022 rule 14; period-close R13 | The line this plan needs is already drawn: a unit price belongs with what stays as written |
| The report pipeline: a catalog, three scopes, a request by hand, by a schedule or by an event, a batch per Customer | reports R3, R4; trade-confirmation R5; report-batches | The way to make every document of a fund. No report is about a fund. reports-roadmap F3 notes that the name of an Instrument stands for its issuer, "which is wrong for a fund" |
| Funds under management, the base of the advisory fee and the platform side of the bank reconciliation are each a sum over every Custodial account of a Tenant | valuation-history R4, R5; advisory-fee-accrual R13; bank-reconciliation R8 | If a fund's assets sat on a Custodial account and its units on the Customers' accounts, each of the three would count the same money twice. MF1 keeps a fund account out of each (managed-funds R32, R35; accepted and landed 2026-12-25) |
| A model portfolio with target weights of Instruments; a rebalance through orders at a reference price | portfolios R7; rebalances R10–R17 | A unit could be a target like any Instrument. But a rebalance buys a quantity at a known price, and a unit is bought by amount at a price nobody knows yet (§2, forward pricing) |
| The outside parties behind ports: bank, broker, custodian, issuer and data vendor, two providers of checks; the simulator drives them | ADR 0021 | No supervisor, no custodian of a fund, no Inland Revenue |
| A Custodial account opens only for a Customer whose due diligence record is approved | accounts R6; due-diligence-decision R26, R33 | Every unit holder of this plan is already such a Customer. The plan adds no due diligence |
| An advice record recommends a portfolio for an account. The disclosure statement of a firm states its fees and its conflicts of interest | advice-records; advice-disclosure | Advice to invest in the firm's own fund is a conflict the statement can state today. A recommendation cannot name a fund |

### 1.2 Is the project ready

**Yes for the books, the price and the documents of a fund. Four things are new: an owner of an Account that is not a Customer, a flow that issues and cancels a holding, a tax worked out per person per day, and a correction that is not a restatement.** Checked on 2026-12-25 in the docs:

| Need | State | Where |
| --- | --- | --- |
| The value of a pool of assets on a day, as a fact | Exists: the stored valuation. For a fund as a whole, in its base currency: the fund valuation, accepted 2026-12-25, landed 2026-12-26 | valuation-run R8, R10; fund-valuation R2, R3 |
| A fee by the day, with a rate that is dated and never changed once in effect | Exists as a pattern | advisory-fee-accrual R2–R6, R14 |
| Price rows from a source other than the data vendor | Exists as a pattern: a market data connection serves the symbols with its suffix. A price row that the platform works out itself: accepted 2026-12-25, landed 2026-12-26. The unit is marked by a link to its fund and not by a suffix | simulated-instruments R4, R7–R10; fund-units R5, R24 |
| An owner of an Account that is not a Customer | Accepted 2026-12-25, not landed: a managed fund owns fund accounts. It is the largest change of the plan to an accepted model, and the first item | managed-funds R10; ADR 0023 |
| A flow that issues and cancels a holding against cash | Does not exist. A `Bonus` adds quantity for every holder by a ratio; nothing adds quantity for one holder against a payment | corporate-actions R3 |
| A payment from the client money account to a bank account that is not the Customer's own | Does not exist. A withdrawal pays the Customer's nominated account, checked by a second person, and is posted when the bank's line arrives; the pattern can carry a new payee | withdrawals R20, R40 |
| A tax worked out per person per day at the person's own rate | Does not exist. Every tax of the platform is withheld from one payment | interest-run R4; dividends R33 |
| A correction that pays compensation | Does not exist. A correction today is a reversal posting or a restated cost | function-plan §5.2; ADR 0022 |
| A document for a Customer made by an event, and a report of the firm about itself | Exists | trade-confirmation R5; fee-income-report |
| A list of working days | Does not exist: the platform "holds no settlement cycle, trading calendar or holiday list". The dates of the Regulations are counted in working days (§2) | orders R42 |
| Prices of New Zealand shares on the showcase | Missing: the data vendor lists no NZX price. A fund that holds NZX shares has no price there. Development has the simulated instruments | known-issues/eodhd-nz-jp-coverage.md; simulated-instruments R20 |
| An outside party | None is needed. The bank and the custodian of a fund are reached through the ports that exist, with records of their own. The supervisor and Inland Revenue get documents | ADR 0021 |

### 1.3 One feature or several

**Several.** Twelve items in an order and nine candidates. Reasons:

1. **The books, the price, the dealing and the tax have four different sources of rules.** The fund's own governing document, the regulator's principles for valuation, the Regulations, and the Income Tax Act (§2). Each is read for its own spec.
2. **The first item changes who can own an Account.** It touches accounts, the custody modes and every sum over "the Custodial accounts of a Tenant". It is accepted by itself, with an ADR.
3. **The price and the tax are the algorithms of the plan.** Each is worked out by hand first, as function-plan §8 asks, and the worked numbers become its tests. The tax guide of Inland Revenue has worked examples (§11, S5).
4. **A fund is usable without its tax items.** The first six items make a fund that is priced and dealt in. The tax of the fund is paid by cancelling units of each unit holder, not out of the price (§2), so the price of the first items does not change when the tax items land.

### 1.4 Does it need tables or a run

**Tables, yes. Runs, four.**

- Tables: the fund and its settings, the valuation of a fund for a day, the price of a day, the lines of the unit register, applications and redemptions, the fee accruals, pricing errors and their compensation, the taxable income of a day, the attribution and the tax of each unit holder, limit checks. Each is locked in the spec of its item, not here.
- Runs on the `worker`: the daily valuation and price of each fund, with the dealing that waits for that price (MF3, MF4); the daily fee accrual (MF5); the daily attribution and the tax of a quarter (MF9); the daily check of the limits (MF12).
- No port and no outside party of a new kind.

Most items post to the ledger: on a fund's own accounts, and on the accounts of unit holders when units are issued or cancelled. No item changes a figure of an account that holds no unit.

---

## 2. The rules in short

A planning summary. The last column names the source in §11. "The Act" is the Financial Markets Conduct Act 2013 as at 2 November 2026. "The Regulations" are the Financial Markets Conduct Regulations 2014 as at 1 July 2026. "ITA" is the Income Tax Act 2007 as at 4 September 2026, and "TAA" the Tax Administration Act 1994 as at 1 October 2026.

The model first. A Tenant is one firm. In this plan it is the **manager** of a managed fund: it offers and issues the units, manages the investments and administers the fund. For its other Customers' accounts it stays what it is today, a firm that gives advice, decides the trades of an assigned account and holds client money and property. Whether a real firm may be both, and under which licences, is a legal question this plan does not answer (Q4).

| Rule | What it says | Source |
| --- | --- | --- |
| What a managed investment scheme is | A scheme in which people contribute money to acquire interests, the interests are rights to financial benefits "produced principally by the efforts of another person", and the holders have no day-to-day control. **A discretionary investment management service is not one**: what the platform does today with an assigned account stays outside these rules | S3 s 9(1), (2)(b) |
| What a managed fund is | A scheme whose products are "continuously offered and redeemed on a basis calculated wholly or mainly on the value of the scheme property" | S4 r 5(1) |
| A registered scheme | A regulated offer of a managed investment product needs a registered scheme. A registered scheme has a licensed manager and a licensed supervisor, who are not the same or associated persons, and a governing document | S3 ss 125, 127(1) |
| Who holds the assets | The supervisor holds the scheme property, or contracts it to a custodian who is not the manager and not associated with the manager. The custodian holds it on trust, separate from its own property and from that of any related party of the scheme, keeps records of it and reconciles them | S3 ss 156, 157, 158; S4 r 86 |
| When no registration is needed | An offer of financial products "through a DIMS licensee" that "decides whether to acquire the financial products on behalf of" the person, in the course of a discretionary service, needs no disclosure. An offer to wholesale investors only is the other way out; that clause was not read | S3 Schedule 1 cl 7; cl 3 not read |
| The governing document | It must provide for how interests are redeemed and "the method of calculating the price at which interests are to be redeemed", for "the methodology ... applying to valuations of assets of the scheme and pricing of interests", and for the fees that can be paid out of scheme property | S3 s 135(1)(a), (d), (f) |
| The manager's duties | To act in the best interests of the scheme participants and to "treat the scheme participants equitably"; a professional standard of care. The manager may contract out its functions and stays liable for them | S3 ss 142–146 |
| Application money | Money paid to acquire a product is held on trust for the payer until the product is issued or the money is repaid | S3 s 87 |
| Limits | A statement of investment policy and objectives (SIPO) states the types of investment and any limits on the proportion of each type of asset. A material break of a limit that is not corrected within 5 working days is reported to the supervisor, and every quarter the manager reports whether there were any. The report has fixed content. "There is no definitive test of materiality"; the regulator lists factors and leaves the judgement to the manager | S3 ss 164, 167; S4 rr 94–96; S10 |
| A pricing error | When the manager makes an error in the price at which units are issued or redeemed, or does not follow its pricing method, and the error is material, the manager must correct it, report it to the supervisor and take the prescribed steps | S3 s 168 |
| The prescribed steps | Every disadvantaged current unit holder is reimbursed and every disadvantaged former unit holder compensated, "so as to restore that person as near as possible to the position the person would be in ... had the pricing error or non-compliance not occurred". Each is told. The manager and its associates keep no benefit. A current holder may be reimbursed by issuing more units or adjusting the holding; a former holder is paid. No payment is needed below a minimum set in the governing document. The report states the size of the error as a percentage of the price or of the net asset value, the number of people affected, and the steps taken | S4 rr 97–99 |
| No number for "material" | The Act leaves materiality to frameworks of the regulator "if any". None was found. A news article, not dated, reports draft guidance of an industry working group of administrators, managers and supervisors, in line with one fund administrator's policy: an error of 0.30% of the price or more is material, and of 0.05% or more for a cash fund. It also reports that the regulator wanted such guidance to come from the supervisors | S3 s 168(3); S11; §11.1 |
| How a fund is valued and priced | Nothing in the Act or the Regulations says how. The regulator reviewed managers against the eleven principles of the International Organization of Securities Commissions and says "Compliance with the principles is not a legal requirement in New Zealand". Among them: written valuation policies per type of asset, a policy for stale prices, policies to "detect, prevent, and correct pricing errors", a review each year by someone outside the day's work, a portfolio "valued on any day that CIS units are purchased or redeemed", and **forward pricing**: purchase and redemption "generally should not be effected at historic NAV" | S6 |
| The register | The issuer keeps a register of the products with, for each, the name and address of the holder, the date of issue or transfer, the nature and the amount of the product. No notice of a trust is entered. It is audited every year within 4 months of the balance date | S3 ss 215–218; S4 rr 108, 109 |
| Confirmation | When a unit is issued, transferred or redeemed for a person who is not a wholesale investor, the issuer gives confirmation information: a description of the transaction and the parties, the product, the price per unit, the number of units, the fees deducted, the total paid and the date. It may be given through an electronic facility the holder agreed to, or sent within 5 working days | S3 s 100; S4 rr 65–68 |
| The fund update | For every fund of a registered managed fund, each quarter, made public within 20 working days of the quarter's last day. Its sections and their order are fixed: purpose, description with the net asset value, the risk indicator, how the fund performed, the fees, an example for an investor with $10,000, what the fund invests in (the actual mix and the target mix by asset category, and the 10 largest assets with their country, their category and their share of the net asset value), key personnel. Figures are rounded to 2 decimal places | S4 rr 56–59; Schedule 4 cl 55–74 |
| What "return" means | "The percentage change in the value of an investment in the fund over the period", for one investment made at the start with all distributions reinvested, "a time-weighted return"; a period over a year is an average annual compound return. Shown after fund charges and tax at the highest prescribed investor rate, and again at a 0% rate; beside both, the return of a market index, which a fund may leave out only on conditions that were not read | S4 Schedule 4 cl 59–62; Part 7 not read |
| The fees of a fund update | The total fund charges of the last scheme year as a percentage of the average net asset value, split into the manager's basic fee, other management and administration charges, and performance-based fees. Trading expenses are not fund charges | S4 Schedule 4 cl 2, 63–65 |
| The risk indicator | A whole number from 1 to 7, from the annualised standard deviation of the fund's weekly returns over 5 years, by a table of seven bands (under 0.5% is 1; 25% or more is 7). A fund younger than 5 years fills the gap with the returns of the market index | S4 Schedule 4 cl 5–8; S7 |
| The asset categories | The same nine categories that the platform put on an Instrument for a discretionary service, with "unknown" added for a fund update | S4 Schedule 4 cl 1(4), 68; portfolio-purpose R4 |
| The annual report | Within 4 months of the balance date, sent to every unit holder or made available. For a managed fund it names the manager and the supervisor, the units on issue at the start and the end of the period, and the material changes of the period. It points to audited financial statements | S4 rr 62, 63; Schedule 4 cl 76–79 |
| What a PIE is | A company or fund that makes investments on behalf of investors, meets the requirements and chooses to be one by telling the Commissioner. A unit trust is a company for this purpose. Most are **multi-rate PIEs**, which pay tax on the income of each investor at that investor's rate | S1 ss HM 2, HM 9, YA 1 "company"; S5 p. 2 |
| Who may be a PIE | Resident in New Zealand. 90% or more of its assets by value are land, financial arrangements, shares and rights to them. 90% or more of its income is dividends, interest, FIF income and the like. It holds no more than 20% of a company, with an allowance of 10% of its assets. **Each investor class has 20 or more investors, and no investor holds more than 20% of it**; a public unit trust is excepted. Every unit gives the same rights to every kind of proceeds | S1 ss HM 8, HM 11–HM 17, HM 22 |
| Losing the status | The investment and investor tests are looked at on the last day of a quarter. A failure that is not put right by the last day of the next quarter ends the status. The first 6 months do not count | S1 s HM 25 |
| The income of the fund, by the day | The attribution period is a day unless the fund chooses otherwise. Income and deductions belong to a period "as reflected in the PIE's valuation of investor interests", which is the unit price | S1 ss HM 34, HM 35(8) |
| What is income and what is not | A gain on the sale of a share in a New Zealand company, or in an Australian company on the ASX list that keeps a franking account, is excluded income of a PIE. For a holding that is a FIF interest, a fund that values its investors' interests for each period **must use the fair dividend rate periodic method**: `0.05 × opening value × days in the period ÷ days in the year`, for each period; nothing else from that holding is income while the method is used | S1 ss CX 55, CX 57B, EX 52A(2), EX 53 |
| What is attributed to a unit holder | For each day: the unit holder's percentage of the class × the taxable income or loss of the class for the period ÷ the days in the period, less the fees for management charged to that holder's own account | S1 s HM 36 |
| The tax | `rate × amount` for each unit holder, each class and each day. The rate is the one the unit holder notified. A unit holder who notified none is taxed at 28% | S1 ss HM 47, HM 60(1), (6) |
| The rates | For a person resident in New Zealand: 10.5%, 17.5% or 28%, by the taxable income of either of the two income years before ($15,600 and $53,500 with attributed PIE income; $53,500 and $78,100). A company, a charity, another PIE and most trustees are at 0% and return the income themselves. The Commissioner may give the fund a rate for a person, which the fund then uses | S1 Schedule 6 table 1; ss HM 57, HM 60B |
| When the tax is paid | By default each quarter, within 1 month of its end. A unit holder who leaves in the quarter is then taxed at 0% for it and returns the income themselves. The other options are tax at each exit and at the year's end, and provisional tax | S1 ss HM 41–HM 44, HM 61 |
| How the tax reaches the unit holder | The fund adjusts "the investor interest of the investor", which is done by cancelling units, or adjusts a distribution, or asks for a payment; for the quarterly option within 2 months of the quarter's end. A negative result is a tax credit of the fund that goes to the unit holder the same way | S1 ss HM 47(5), HM 48(1)–(3) |
| An error in the tax | The fund may put it right by a payment required from the investor within 1 month of finding it: without limit in the tax year of the error, and in the next year up to the greater of $2,000 and 5% of the fund's tax of the year of the error, with notice to the Commissioner | S1 s HM 48(5)–(8) |
| The IRD number | A unit holder must give the fund their tax file number within 6 weeks of becoming one. If they do not, the account is treated as closed: the fund pays out the balance and pays the tax of the period | TAA s 28B; S1 ss HM 4(2), HM 62(2)–(3) |
| What the unit holder does | Nothing, when the rate was right: the attributed income is excluded income, and so is a distribution of the fund. Inland Revenue checks the rate when it works out the person's income tax for the year, and charges or refunds the difference. A fee the fund counted is not deductible again | S1 ss CX 56, CX 56B, HM 36B, DB 54 |
| What the fund tells the unit holder and Inland Revenue | A statement for each tax year by 31 May. At least once a year the fund asks each unit holder for their rate, and for the IRD number while it has none. A return for each quarter by the end of the next month, and the investment income information of the year by 15 May: the name, the IRD number "if held by the payer", the address, the date of birth if held, the income, the tax and the rate of each unit holder | S2 ss 25J, 31C, 57B; Schedule 6 table 1 |
| Someone in between | An entity that holds units for an investor may become a **proxy**: it then attributes, pays the tax and reports for that investor as if it were the PIE. A unit holder named on the fund's own register needs none | S1 s HM 33 |

---

## 3. Where we start (2026-12-25)

- A Customer holds cash and Instruments in a Custodial account. The firm places orders at its broker, by hand or through a rebalance, and the fills are the facts.
- Every price is the close of a market data connection, stored once a day. Nobody on the platform can write a price.
- The value of an account on a day is stored two days later and never changed. The advisory fee and the return of an account both read it.
- An Account belongs to a Customer. The firm itself owns nothing on the platform: its client money account and its safekeeping account are records of where Customers' assets are held. With MF1 (accepted and landed 2026-12-25) an Account may belong to a managed fund, whose cash and securities are in a fund bank account and a fund safekeeping account.
- A fund that a Customer holds is an Instrument with a published price. The platform knows nothing of what is inside it.
- Tax is withheld from a payment of interest or of a dividend. The FIF income of a Customer is worked out once a year, for a report.
- No document of the platform is about a product of the firm.

---

## 4. Target

- A firm opens a managed fund. The fund owns its cash and its holdings in accounts of its own, which are no Customer's, and trades through the flows that exist.
- The platform works out the net asset value of a fund for each valuation day, from the stored value of its assets, what the fund is owed and what it owes.
- A fund has units and a unit price for each pricing day. A price, once published, is never changed.
- A Customer applies for units and redeems them at the price of a day that was not known when the firm entered the instruction. The units are a holding in the Customer's account, valued, reported and charged as any holding is. The register says who holds how many.
- The management fee accrues inside the price every day and is paid to the firm.
- A wrong price is recorded, measured against the firm's threshold, and put right by units or by money, with a report.
- The fund's income is worked out by the day, attributed to each unit holder, and taxed at that unit holder's rate by cancelling units each quarter. Each unit holder gets a statement for the tax year.
- The firm makes the fund update of a quarter, and sees every day whether the fund is inside its limits.

---

## 5. Principles

Working rules the plan assumes. Each is open to change in the spec that first needs it.

| # | Principle | Why |
| --- | --- | --- |
| P1 | **The firm manages; the platform administers.** The platform keeps the books, works out the value, the price, the fee and the tax, and makes the documents. It chooses no investment. Where the law asks whether something is material, a person of the firm says so; the platform measures against a number the firm set. | The duties are the manager's (§2). The regulator gives no test of materiality and "the obligation ... remains with the manager" (S10). kyc-roadmap P1 and advice-roadmap P1 say the same of their records. |
| P2 | **A published price is a fact.** It is never changed, by a late price row, a late booking, a ledger replay or a person. What is learned later lands in a later price, or in a pricing error with compensation. | People were issued and paid at it. The Regulations ask for compensation, not for a new history (§2). ADR 0022 rule 14 keeps a stored result of the past as written, and market-data-history R4 keeps a final price row. |
| P3 | **Forward pricing.** An application or a redemption gets the price of a pricing day whose price was not known when the instruction was entered. | The regulator's principle 9 (§2). A known price lets one person gain at the cost of the others, which the duty to treat unit holders equitably forbids. |
| P4 | **A unit is a holding of an Instrument.** A Customer's units are a holding in a Custodial account, and the unit price is a price row that every reader finds where prices are. | Holdings, valuation, net worth, the statement, the return of an account and the weights of a model portfolio then need no second path (Q1). |
| P5 | **The fund's assets are not Customers' assets, and are counted once.** A fund's accounts are outside funds under management, the advisory fee, the client money account and the safekeeping account. A unit counts, in the account of the Customer who holds it. | The law keeps scheme property apart from the manager's world (§2). The three sums of §1.1 would otherwise count the money twice. |
| P6 | **One figure, one source.** The net asset value reads the stored valuations. The price is worked out from the net asset value and read back from the price rows. The return of a fund reads the prices. The tax reads the same days. | A second valuation of the same assets would disagree with the first on some day. HM 35(8) ties the tax to the unit price for the same reason. |
| P7 | **The rules of the governing document are settings of the fund.** The pricing days, the cut-off, the rounding, the rate of the fee, the threshold of a material error and the smallest compensation are dated settings with a starting value, never changed once in effect. | The Act leaves them to the governing document (§2). A constant would read as a rule of law (kyc-roadmap P10). The advisory fee schedule is the pattern. |
| P8 | **The law's own defaults first.** A multi-rate PIE, an attribution period of a day, the quarterly option, tax by cancelling units, one investor class. Each other choice is a candidate. | They are what the Act gives a fund that chooses nothing (ss HM 34, HM 41(2)), so the first version cites one path through it. |
| P9 | **No claim.** No page or document says that a fund is registered, that the firm is licensed, that the fund is a PIE, or that a document meets the Regulations. A status says what the platform worked out and what a person did. | The plan is a summary for planning (§11). reports-roadmap F6 and advice-roadmap P6 make no claim either. |
| P10 | **The Customer Portal stays read-only.** A person of the firm enters an application or a redemption for a Customer. The Customer reads the units, the confirmations, the tax and the documents. | custodial-roadmap D6 is an accepted decision. |
| P11 | **Worked by hand first.** The net asset value, the price, the dealing, the fee, the tax of a day and of a quarter, a compensation and the risk indicator are each worked out in a spreadsheet before the spec, and the numbers become the tests. | function-plan §8. The examples of Inland Revenue's guide are tests as they stand (S5). |
| P12 | **The seeds follow, with an invented fund and invented people.** `TestSeed` and the rich seed hold a fund with enough unit holders to meet the investor tests, and one of each thing that can happen to it. | rich-demo-seed; the showcase is public. |

### 5.1 Worked example (illustration, not a contract)

One fund in New Zealand dollars with a launch price of $1.0000, a fee of 1.00% a year, prices to 4 decimals and units to 4 decimals. Names and statuses are working names. The numbers are worked out here once and again in the spec of their item. A day's price is worked out two days later, when the stored valuation of that day exists (Q6).

| Day | Who | What happens | What the platform holds |
| --- | --- | --- | --- |
| 0 | TenantAdmin, SystemAdmin | The TenantAdmin opens the fund. A SystemAdmin records its bank accounts and its accounts at the custodian in NZD and in USD. The TenantAdmin then opens a fund account in NZD and one in USD (managed-funds R5, R12, R17, R18). An Adviser enters applications of $40,000 for each of 25 Customers at the launch price | The fund, its bank accounts and its fund accounts; 1,000,000.0000 units on the register, 40,000 with each |
| 0 | TenantAdmin | Places orders for the fund: New Zealand shares for $500,000, and after a conversion, United States shares worth $400,000. $100,000 stays as cash | Holdings on the fund's accounts, from fills |
| 3 | `worker` | The stored valuations of day 1 exist. Assets $1,008,000, of which $1,800 is a dividend that went ex and is not yet paid. Fee of the day: 1,008,000 × 1% ÷ 365 = $27.62. Net asset value $1,007,972.38. Divided by 1,000,000 units: 1.00797238 | The valuation of the fund for day 1; a price of **$1.0080** |
| 1, then 3 | Adviser, then `worker` | Before the cut-off of day 1 the Adviser enters an application of $10,000 for another Customer. It waits. On day 3 it is dealt at the price of day 1: 10,000 ÷ 1.0080 = 9,920.6349 units, rounded down | The application, dealt; 9,920.6349 units issued; a confirmation for the Customer |
| 3 | `worker` | The income of the fund for day 1. On the United States shares, by the periodic method: 400,000 × 5% ÷ 365 = $54.79. Interest on the cash: $13.70. Less the fee: $27.62. Taxable income $40.87. The New Zealand shares rose by $6,000: not income. A holder of 40,000 units, 4% of the fund, is attributed $1.63 | The income of the day by kind; an attribution row per unit holder |
| 91 | `worker` | The quarter ends. If each day was like day 1, the same holder was attributed $148.77. At a rate of 28% the tax is $41.66; at 17.5% it is $26.03. Units are cancelled at the price of the day, say $1.0350: 40.2512 units, or 25.1498. The fund owes Inland Revenue the sum for every unit holder within a month | The tax of each unit holder; register lines for the cancelled units |
| 100 | TenantAdmin | Finds that the price of day 60 was $1.0500 and should have been $1.0450: a consolidation of a holding was applied late. That is 0.48% too high, above the fund's threshold of 0.30%. A Customer applied for $20,000 that day and got 19,047.6190 units; at the right price it would be 19,138.7559. The Customer is issued 91.1369 units and told | A pricing error with the two prices, the people affected, the units issued, and the report for the supervisor |
| 110 | TenantAdmin | Asks for the fund update of the quarter | A stored PDF: the net asset value, the return from the prices, the fees, the mix, the 10 largest assets |

---

## 6. Items

MF1 to MF12 have an order (§9). MF13 to MF21 are candidates: each is worth doing, and none is needed by an item of the order.

### MF1. The fund and its accounts

- **What:** a managed fund of a Tenant: a name, a base currency, a start day, the names of its supervisor and its custodian as text. A fund owns accounts, one per currency, as a Customer does. A fund's account takes the flows of a Custodial account: cash in from the bank feed, orders, fills, settlement, corporate actions, dividends, interest, and a conversion between two accounts of the fund. The fund has a bank account and a safekeeping account of its own, each reconciled by itself. A fund's account is in no Customer's net worth, not in funds under management, not in the advisory fee, not in the bank reconciliation of the client money account.
- **Why first:** every later item needs a pool of assets with a value.
- **Changes:** who may own an Account; every read and run that sums over the Custodial accounts of a Tenant; two records beside the client money account and the safekeeping account.
- **Depends on:** nothing.
- **Also decide:** Q2 (a fund is a record of its own, not a Customer); Q3 (its own bank and safekeeping records); Q4 (which fund the plan is written for); Q20 (who works on a fund); Q25 (several funds per Tenant, one class each); what tax is withheld from a dividend or interest paid to a fund before MF8 (recommended: none, and the spec reads the rules on RWT-exempt status, §11.1); whether a fund's account has a custody mode of its own or is `Custodial` with another owner (recommended: `Custodial`, since the flows are the same and ADR 0020 names what the platform holds and trades).
- **Amends:** accounts, custody-modes, client-money-accounts, in-kind-transfers, bank-reconciliation, valuation-run, valuation-history, advisory-fee-accrual, net-worth, api-design, domain-model, database-design, glossary; function-plan §7; ADR 0020, or a new ADR.
- **Spec:** [managed-funds.md](../features/managed-funds.md) (`accepted`, 2026-12-25; landed 2026-12-25), with [ADR 0023](../adr/0023-accounts-of-a-managed-fund.md) (`accepted`). What it decides: a fund as a record of a Tenant with a name, a base currency, a start day and two names as text; an Account that belongs to a Customer or to a fund; a fund account as a `Custodial` account, one per fund and currency; the Custodial accounts of a Tenant in custody pools, the Customers' pool and one per fund, each with its own bank account and its own account at a custodian per currency, which for a fund are stored beside the client money accounts and the safekeeping accounts; no New Zealand tax withheld on a fund account and no trade fee on a fund's order; a fund's dividend with a receipt of its own; a fund account in no figure about Customers. It amends more than this item lists: deposit-matching, orders, trade-settlement, corporate-actions, dividends, interest-run, fx-conversions and the ledger reads among them (its §12). Cash cannot leave a fund in it, and no seed gets a fund. Its twenty-six points were confirmed as recommended on 2026-12-25; they write Q2, Q3, Q20 and Q25 as rules, and Q4 and Q24 for this item. What it leaves to later items: MF2 has no source for "interest accrued" but the bank's own line (its R23); MF4 says what a deposit by reference is once a fund has units, what an Adviser reads of a fund, and adds the first payment out of a fund.

### MF2. The net asset value of a day

- **What:** for each valuation day of a fund, one stored valuation of the fund: the stored valuations of its accounts on that day, folded into the base currency at the day's rates; plus what the fund is owed and a stored valuation leaves out (a dividend entitlement between its ex-date and its payment, interest accrued, and from MF4 the money of applications dealt and not yet paid in); less what the fund owes (from MF4 redemptions dealt and not yet paid, from MF5 the fee, from MF9 the tax to pay). It is stored once and never changed, with its lines, and it says when it is not complete.
- **Why its own item:** it is the first algorithm, and it turns "a known understatement" of a valuation (valuation-roadmap Q8) into lines that a price can rest on.
- **Changes:** a run on the `worker` after the valuation run; a read of a fund.
- **Depends on:** MF1.
- **Also decide:** Q6 (it reads the stored valuations, two days after the day); Q7 (which days are pricing days, with no list of holidays); what an incomplete valuation of an account does (recommended: no net asset value is final without a person, Q10); whether a trade that is filled and not yet settled needs a line (the ledger books on the trade date, so recommended: no).
- **Reads before the spec:** the principles the regulator's sheet summarises, in full (§11.1). Read on 2026-12-25 for the spec, with the minimum standards of the regulator's licensing guide (§11, S12 and S13).
- **Spec:** [fund-valuation.md](../features/fund-valuation.md) (`accepted`, 2026-12-25; landed 2026-12-26). What it decides: a fund valuation, one stored record per fund and day of the net asset value in the base currency, with its lines, never changed; a line per fund account that reads the stored valuation of the day as stored, and a line per dividend entitlement from its ex day until its `Dividend` is booked, at the gross less the foreign tax; each line folded at the rate row of the day; a liability side with no line yet; an incomplete day stored with its mark and never worked out again, and a fund that waits for a missing stored valuation of an account; a second step of the valuation run and no job of its own; two reads that take `managed-funds.read`, and no write. It writes Q6 as rules. It refines Q7: a fund valuation for every calendar day, and the pricing days as a setting that MF3 adds with the price. It counts no interest that the bank has not paid, since the platform has no source for it. No page and no seed. Its twenty points were confirmed as recommended on 2026-12-25, Q6 and Q7 among them. What it leaves to later items: MF3 adds the pricing days with the price, says what happens to a price that would rest on an incomplete day, and whether a person may state a value for a holding the platform could not value; MF4, MF5 and MF9 each add a kind of line; nothing counts interest that the bank has not paid.

### MF3. The unit, the register and the unit price

- **What:** each fund has one Instrument, its unit, which the platform creates and serves: no vendor is asked for its price. The **unit register** is the list of lines that issue and cancel units, and the units on issue are their sum. The fund starts with a launch price. For each pricing day: `price = net asset value ÷ units on issue`, rounded by the fund's setting, stored as a price row of the unit Instrument. A price that a check holds back waits for a TenantAdmin. The register read gives, per unit holder, what section 217 of the Act asks for. A check proves every day that the units on the register equal the units in the Customers' accounts.
- **Why here:** it is the centre of the plan.
- **Changes:** a new source of price rows; an Instrument the platform owns; a run; reads.
- **Depends on:** MF2.
- **Also decide:** Q1 (a unit is a holding of an Instrument); Q8 (the rounding); Q10 (which checks hold a price back: an incomplete valuation, a move since the last price beyond a setting); that a price row of a unit is written when its day is already final (market-data-history R4), so it is never updated; the order inside the daily run, since a stored valuation never changes (valuation-run R10): the fund's accounts are valued first, then the price of the day is stored, and only then the accounts that hold units, so that a unit holder's stored valuation of a day uses that day's price (recommended); what the unit Instrument says about itself (issuer country `NZ`, FIF treatment `NotForeign`, and asset categories that the platform could now work out from what the fund holds, in place of the hand-stated rows of portfolio-purpose R4). From MF2: the fund is valued in the valuation run, as a second step after the accounts (fund-valuation R22, R29), so the order inside a day is written in that run and not between two jobs; the pricing days are a setting this item adds, since a fund valuation exists for every calendar day (fund-valuation R4); an incomplete fund valuation is stored and never worked out again (fund-valuation R15), so a held price cannot wait for the same day to become complete; and a value that a person states for a holding the platform could not value belongs here, with the release of a price (fund-valuation §11 point 10).
- **Amends:** instruments, instrument-prices, market-data-history, valuation-run, ledger-check, glossary. It closes reports-roadmap F3 for a unit: the issuer and the class of a unit are known.
- **Reads before the spec:** sections 215 to 219 of the Act and regulations 107 to 109 on the register, the principles on pricing and the minimum standards for pricing of the regulator's licensing guide (§11, S3, S4, S12, S13). Read again on 2026-12-25 for the spec.
- **Spec:** [fund-units.md](../features/fund-units.md) (`accepted`, 2026-12-25; landed 2026-12-26). What it decides: a unit as an Instrument of the catalog that is linked to its fund, created when a TenantAdmin sets up the units with a symbol and a launch price, and priced by the platform only; dated pricing settings of a fund, with the weekdays it is priced on, the decimals of a price and of a number of units, and a move limit; a unit register of lines that issue and cancel units for a Custodial account of a Customer, with no writer until MF4; a unit price for each pricing day, the net asset value of the day divided by the units on issue at the end of the day before, or the launch price with no unit on issue, stored as a final price row; four checks that hold a price back, and three ways out for a TenantAdmin: a release as worked out, a stated net asset value that a second TenantAdmin approves, or a day passed over; a fund, and every Account that holds its units, waiting at a held price; a valuation run in three steps, the fund accounts, the funds with their prices, the other Accounts; a period that is not closed past an unsettled price; an age limit of 6 days for a unit price; a register check in the ledger check and as a hold reason. It writes Q1, Q8 and Q10 as rules, Q12 for a price, and the setting of Q7. It says **pricing day** for a day a fund is priced on, because the glossary has *valuation day* for the date of any valuation; this plan was changed to that word with the acceptance. No permission, page or seed; one problem code. Its twenty-nine points were confirmed as recommended on 2026-12-25, Q1, Q8, Q10 and Q12 among them. What it leaves to later items: MF4 is the first writer of a register line, with its reason and its source, deals after a price is published and before the next pricing day is priced, and says what an instruction does when its day is passed over and what a deposit by reference to a fund account is once the fund has a unit; MF5 adds the fee as a liability before the price of the day is worked out; MF6 shows a held price and tells a person of it; MF7 records a wrong price beside the published one and corrects a register line by a line; MF9 cancels units for tax by a line; MF11 reads the return of a fund from its published prices.

### MF4. Applications and redemptions

- **What:** an application for a Customer's Custodial account by amount, and a redemption by units or by amount, entered by an Adviser or a TenantAdmin. Each waits for the price of its pricing day (P3): an instruction entered before the fund's cut-off gets that day's price, a later one the next day's. Dealing issues or cancels the units on the register and in the Customer's account, and moves the cash between the client money account and the fund's bank account through the bank port. The Customer gets the confirmation information of regulation 67 as a document made by the event.
- **Why its own item:** it is the one flow that moves money between a Customer and something that is not the Customer's, and it has the plan's first prescribed document.
- **Changes:** a new resource with a status of its own; two new kinds of posting; a payee of a new kind for a payment out of the client money account; a catalog report made by an event.
- **Depends on:** MF3.
- **Also decide:** Q5 (who may invest); Q9 (the cut-off, and that an instruction can be cancelled until it); the day a dealt instruction takes effect (recommended: its pricing day, as a fill carries its trade date; the register line and the postings carry that day, and from the next day the net asset value counts the units and the money owed, so that nobody shares a price with money that was not yet in the fund); when the cash is reserved, when it leaves, and what is posted when the bank's line arrives, as a withdrawal does (withdrawals R40); the least amount and the units that may stay; whether a redemption that the fund's cash cannot pay waits or is refused (recommended: it waits, a person sees it, and suspension is candidate MF16); whether a second person checks an application, as a withdrawal (recommended: no for an application, since the money stays with the same Customer's holding; yes for the change of a fund's own bank account). From MF3: this item is the first writer of a register line, and adds the reason and the source of a line (fund-units R13, R17); a line is dated on its pricing day and is written only after the price of that day is `Published`, at that price, and before the next pricing day of the fund is priced, since the price of a day divides by the units on issue at the end of the day before (fund-units R21, R48); a line is never dated before the latest pricing day that has a unit price record (fund-units R15); what an instruction does when its pricing day is passed over or its price is held (fund-units R31); what a deposit by reference to a fund account is once the fund has a unit, since money that a deposit put into a fund belongs to no unit holder, and with no unit on issue the price is the launch price whatever the fund holds (fund-units R22, §11 "Found while writing"; managed-funds R22); how a line dated on a day that an Account is already stored for is booked (fund-units R48); the rounding of an application and of a redemption, which Q8 gives and MF3 leaves here (fund-units §11 point 2); and what an Adviser reads of a fund, since the fund's own routes are closed to an Adviser until this item (fund-units R2).
- **Amends:** withdrawals, deposit-matching, bank-reconciliation, trade-confirmation (the event pattern), customer-statement, account-performance, tax-year-events, api-design.
- **Reads before the spec:** sections 87 and 100 of the Act and regulations 65 to 68 on confirmation information (§11, S3, S4). Read on 2026-12-25 for the spec.
- **Spec:** [fund-dealing.md](../features/fund-dealing.md) (`accepted`, 2026-12-26; landed 2026-12-26). What it decides: an application by amount and a redemption by units, by amount or of all the units, entered by an Adviser or a TenantAdmin for an Open Custodial account of a Customer in the fund's base currency, by one person; three dealing fields on the pricing settings of a fund, a cut-off time in UTC, a least application and a least holding; an instruction that gets the price of the first pricing day whose cut-off is after its entry, can be cancelled until that cut-off, and keeps its money or its units reserved while it waits; a dealing step of the valuation run, after the price of a day is published and before the next day of the fund is valued, held by a date `dealtThrough`; an application rounded down in units and a redemption rounded down in money, or up in units when it is by amount; a register line per deal, dated on the pricing day, with its reason and its instruction; two Transaction types, `UnitIssue` and `UnitCancellation`, on the Customer's account; a dealing settlement per fund, pricing day and direction, paid through the bank port between the client money account and the fund bank account, with the fund's own entry made from the bank's line; a redemption that the fund's cash cannot pay dealt at its price, with a settlement that waits for a person; the money of a redemption as unsettled cash until it arrives; two kinds of line in the fund valuation, applications receivable and redemptions payable; a price held when an application waits for a fund that has no unit on issue and holds something; no deposit by reference to a fund that has a unit; a Unit Confirmation made by an event for every dealt instruction; two permissions, and a list of the funds that can be dealt in as what an Adviser reads of a fund. It writes Q5 and Q9 as rules. It refines this item in one place: a deal is booked at the platform time and not on its pricing day, because no day before yesterday is open for a booking on a Custodial account; the register line and the detail of the Transaction carry the pricing day. It changes the simulator: a payment to one of its own bank accounts adds the credit line there. No page and no seed. Its thirty-two points were confirmed as recommended on 2026-12-26, Q5 and Q9 among them.

### MF5. The management fee

- **What:** a dated rate of the fund, in percent a year. For each pricing day: `fee = Round(rate × gross asset value ÷ 365, 8)`, one row per fund and day, never changed. The fee accrued and not yet paid is a line of the net asset value from that day on. Each month the firm is paid from the fund's account. Other costs of a fund (the supervisor, the audit) are entered by a TenantAdmin as amounts for a period and accrue by the day in the same way.
- **Why its own item:** it changes the price, and it is the firm's income.
- **Changes:** a setting of a fund; a run; a posting on the fund's account; lines of the Fee Income Report.
- **Depends on:** MF2. It can land before or after MF4.
- **Also decide:** Q13 (the base and the divisor); Q14 (the advisory fee still counts a unit); whether a row is stored for a day that is not a pricing day (recommended: yes, the fee is by the calendar day, as advisory-fee-accrual R14); GST on the fee (out, §7). From MF2: the fee of a day needs the value of that day before the fee, so the accrual runs inside the fund step of the valuation run, between the assets and the total (fund-valuation R13, and its §11 "Found while writing"); and the word for the base, since `assets` is the field of a fund valuation and "gross asset value" is not one (fund-valuation §11 point 16). From MF3: the fee is a liability of the fund valuation that is added before the price of the day is worked out, in the same database transaction (fund-units R34, R48); until then the liabilities are 0 and the price is the assets per unit, so the worked example of §5.1, which prices day 1 with the fee of day 1 inside, holds only from this item on (fund-units §11 "Found while writing"). From MF4: the fee is a liability line beside `RedemptionsPayable`, and it is paid out of the fund by a payment of its own (fund-dealing R46).
- **Amends:** fee-income-report, advisory-fee-accrual (a pointer), glossary.
- **Reads before the spec:** section 135(1)(f) of the Act on the fees and expenses that can be paid out of scheme property, sections 172 to 175 on related party benefits, the definitions of fund charges in Schedule 4 of the Regulations, and what the principles and the licensing guide say of fees (§11, S3, S4, S12, S13). Read on 2026-12-26 for the spec, with the regulator's guidance on fees (S14).
- **Spec:** [fund-charges.md](../features/fund-charges.md) (`accepted`, 2026-12-26; landed 2026-12-26). What it decides: a management fee as a dated rate in percent a year per fund, in effect from a day after it is written; a fee of a day of `Round(rate ÷ 100 × assets ÷ 365, 8)` on the `assets` of the fund valuation of that day, for every calendar day, worked out in the database transaction of the fund's day, before the price; a fund expense as an amount for a period of at most 366 days, spread evenly, entered by one TenantAdmin and approved by another, stopped and never changed; one accrual row per charge and day, never changed; two kinds of liability line in the fund valuation, the management fee payable and an expense payable, each the running sum to the cent less what was paid by the end of the day; a firm bank account per Tenant and currency, set by a SystemAdmin and not read by the platform, as the one payee; the management fee paid by calendar month by the valuation run, and an expense paid back to the firm when a TenantAdmin asks, up to what it has accrued; a payment that the fund's cash cannot cover waiting for a person, behind the redemptions that are owed; a `Fee` Transaction on the fund account from the bank's debit line, with two new fee kinds; the management fee as a part of fee income and a last section of the Fee Income Report; an advisory fee that still counts a unit. It writes Q13 and Q14 as rules. It adds to this item in three places: the expenses take two people, the firm is paid into a bank account of its own that the platform had no record of, and an expense is paid on request and not each month. No permission, no page and no seed. Its twenty-nine points were confirmed as recommended on 2026-12-26, Q13 and Q14 among them. What it leaves to later items (its R41): MF6 adds the pages and a seeded fund with a rate; MF7 reads the accrual rows when a past day is worked out again and adds the first payment of the firm into a fund; MF8 says how much of a charge is a deduction of the fund; MF11 reads the accrual rows for the fund charges of a fund update.

### MF6. Pages for the first five items

- **What:** in the Adviser Portal, the funds of the firm; a fund's page with its accounts, the net asset value of a day with its lines, the price history, the register, the applications and redemptions, the fee; the forms to open a fund and to enter an application or a redemption; a held price to release. In the Customer Portal, units as a holding with their price, and the confirmations. In the Back Office, what a SystemAdmin sets for a fund. From MF3: a held price must be easy to see and a person is told of it, since the fund and every Account that holds its units wait while it is held, and with them the advisory fee accrual, the performance and the statement of those Accounts (fund-units R36, §11 "Found while writing"); the pages for the pricing settings and for the three ways out of a held price; the Customer reads the price at no cost (fund-units §11, what was read); and a seed with a fund. From MF4: the forms, the estimate of the units or the money before a deal, the BFF allow-lists, `unitDealing` on the transaction page, and a seeded fund with unit holders (fund-dealing R46, §9). From MF5: the rate, the expenses with their approval, the accruals and the payments of a fund, the two liability lines on the page of a fund valuation, `fundCharge` on the transaction page, the firm bank account in the Back Office, and a rate on the seeded fund (fund-charges R41, §9).
- **Changes:** portal specs only; small server changes go in their "Server part".
- **Depends on:** MF1 to MF5. It may be split, one portal spec per item, as the pages of the KYC roadmap were.

### MF7. Pricing errors

- **What:** a pricing error of a fund: the day or days, the published price, the price it should have been, the cause in words, and who found it when. The platform lists every application, redemption and cancellation of units dealt at a wrong price and works out, for each person, the units or the money that put them where they would have been. The size is shown as a percentage of the price beside the fund's threshold; a TenantAdmin says whether it is material (P1). A material error is closed by issuing or cancelling units for current unit holders and by payments to former ones, above the fund's least amount; by a payment of the firm into the fund for what the fund lost; by a notice to each person; and by a report with the content of regulation 98.
- **Why its own item:** it is the answer to the question future-plans §15 asked first, and the Regulations write it out step by step.
- **Changes:** a resource of a fund; postings that issue and cancel units with a reason; a document for a unit holder and a report of the firm.
- **Depends on:** MF3 and MF4.
- **Also decide:** Q11 (never a restated price; the threshold and the least amount are settings); Q12 (a late booking or a replay on a fund's account changes no price, and what tells a person that a past day would now price differently); whether a second person approves the compensation (recommended: yes, a TenantAdmin other than the one who recorded the error, by the four-eyes rule, with its known issue); what an error that is not material leaves behind (recommended: the record, and nothing else). From MF3: a published price and its price row are never changed, so this item records the right price beside the published one and works out a past day again only on a person's request (fund-units R26); a wrong register line is put right by a line of the other kind, never by a change (fund-units R15); and a symbol or a launch price that was typed wrong cannot be changed today (fund-units §11 "Still open"). From MF4: a deal is corrected by a `UnitIssue` or a `UnitCancellation` with a reason of its own, and the instructions name the price each was dealt at (fund-dealing R46). From MF5: an accrual row is never changed, so a charge of a past day that was worked out on a wrong value is read from its row and put right by what this item adds, the first payment of the firm into a fund among it (fund-charges R16, R41).
- **Reads before the spec:** S4 rr 97–99 again; the guidance of §11.1 on pricing errors.

### MF8. The income of the fund

- **What:** the tax settings of a fund: that it is a multi-rate PIE, from which day, with an attribution period of a day and the quarterly option. For each day, the income of the fund by kind, in lines: dividends with their credits, interest, the amount of the fair dividend rate periodic method for each holding that is an attributing interest, and the deductions; and beside them what is not income, with the reason. The total is the taxable income or loss of the day.
- **Why its own item:** it is the second algorithm of the plan, about the fund alone, and it needs no unit holder to be tested.
- **Changes:** settings of a fund; a run; a read.
- **Depends on:** MF2 and MF5.
- **Also decide:** Q15 (the kind of PIE and its options); Q17 (which holdings a fund may have, and that the FIF treatment rows of an Instrument say which rule applies to it); whether the days of a leap year divide by 366 here while the fee divides by 365 (section EX 53(7) says the days in the income year); how much of the fee is a deduction when part of the fund's gains are excluded income (not read); the quick sale adjustment, which is zero for a period of one day (section EX 53(8)). From MF5: the accrual rows of a fund are its deductions by the day, and this item says how much of each is one (fund-charges R41).
- **Reads before the spec:** S1 ss EX 52A to EX 54 and CX 55 again, ss HM 49 to HM 55 on tax credits, subpart LS, and the rules on RWT-exempt status (§11.1); S5 Parts 3 to 5.

### MF9. The tax of each unit holder

- **What:** on the tax profile of a Customer, the prescribed investor rate the Customer notified and when. For each day, the income of MF8 attributed to each unit holder by their share of the units. For each quarter, the tax of each unit holder at their rate, 28% for one who notified none, and the cancellation of units at the price of a day for that amount; a negative amount issues units. The fund's debt to Inland Revenue is a line of the net asset value until the firm marks it paid. A unit holder who redeems everything in a quarter is taxed at 0% for it, and the platform says so.
- **Why its own item:** it is the first tax the platform works out for a person by the day, and it writes to the Customers' accounts.
- **Changes:** two fields of the tax profile; a run; postings that cancel and issue units for tax; a list of the firm.
- **Depends on:** MF3, MF4 and MF8.
- **Also decide:** Q16 (the rate, and that the six-week rule reads whether the firm holds the IRD number); Q18 (a unit holder who leaves); from which day a newly notified rate applies (section HM 60(3) gives two choices and asks for one for all investors); whether the rates of Schedule 6 are constants in Domain, as the withholding rates are (interest-run R4), and whether the platform checks a notified rate against anything (recommended: no, P1); what a return of an account does with units cancelled for tax (recommended: a flow out, as tax withheld is, account-performance R11); an error in the tax (section HM 48(5)). From MF4: units are cancelled for tax by a `UnitCancellation` with a reason of its own; what a waiting redemption of the form `Units` is when the tax takes units first; the redemptions of a quarter for the 0% rate (fund-dealing R46).
- **Reads before the spec:** S1 ss HM 36 to HM 48 and HM 56 to HM 63 again; S5 Parts 4 and 6, whose example on page 31 gives a tax of $2,170 for five investors over two days.
- **Amends:** interest-run (the tax profile), account-performance, customer-statement, income-summary.

### MF10. The statement of a tax year and the figures for Inland Revenue

- **What:** for each unit holder and tax year, a statement of the income attributed, the tax paid, the credits and the rate used, as a document for the Customer, made for everyone after 31 March. The Tax Year Income Summary gets a part for it. For the firm, the figures of each quarter's return and the investment income information of the year, as a report and a file. Once a year the platform lists the unit holders whose rate was last confirmed more than a year ago, and those with no IRD number held.
- **Why its own item:** it is a catalog report with a batch, and it raises the question of the IRD number.
- **Changes:** two catalog reports; a section of an existing report; a list.
- **Depends on:** MF9.
- **Also decide:** Q16 (whether the platform now stores the IRD number, which it never has); that the platform files nothing and pays nothing itself (Inland Revenue is no port); the form of the file (§11.1).
- **Reads before the spec:** S5 Parts 6 and 7; the forms and the file layout of Inland Revenue for a PIE (§11.1).
- **Amends:** income-summary, reports, report-batches, interest-run.

### MF11. The fund update

- **What:** a report of a fund for a quarter, with the sections of Schedule 4 Part 4 in their order: the net asset value and the start day; the return of the last year and of 5 years from the unit prices, after the fees, before tax and after tax at the highest rate; the bar graph of the yearly returns; the fees of the last scheme year as a percentage of the average net asset value; the example of $10,000; the actual mix and the target mix by asset category; the 10 largest assets; the risk indicator from the weekly returns. Text the platform cannot know (the description, the key personnel) is a setting of the fund.
- **Why its own item:** it is the document the Regulations write out most fully, and it reads every figure the earlier items made.
- **Changes:** a catalog report with a scope or a parameter for a fund; settings of a fund; a read of the returns of a fund.
- **Depends on:** MF3, MF5 and MF9. The mix and the largest assets need only MF1.
- **Also decide:** Q21 (the return after tax); Q22 (the market index); Q23 (working days); that a fund younger than a year prints "Not applicable" where the Schedule says so; whether the target mix is a setting of the fund that MF12 also checks against (recommended: yes, one setting); the sentence of no claim (P9), since the form of clause 56 says the manager "prepared this update in accordance with" the Act. From MF5: the fund charges are read from the accrual rows, the management fee as the manager's basic fee and the expenses as the rest (fund-charges R41).
- **Reads before the spec:** S4 Schedule 4 cl 1 to 8 and 55 to 74 again, and Part 7; S7 in full.

### MF12. The limits of a fund

- **What:** two sets of limits, checked each day on the stored valuation and the register. The investor tests of a PIE: at least 20 unit holders, none above 20% of the units, with associates left to a person. The investment tests of a PIE: 90% of the assets in the allowed types, no holding above 20% of a company. The limits of the fund's own investment policy: a range per asset category. A limit outside its range is a line with the day it started. A TenantAdmin says whether it is a material break (P1) and what was done; a list shows what is open and for how long, and a report for a quarter has the content of regulation 96.
- **Why last:** nothing depends on it, and it needs the register and the categories.
- **Changes:** settings of a fund; a run; a list; a report of the firm.
- **Depends on:** MF3. The investor tests matter from MF9.
- **Also decide:** that a break stops nothing (recommended: a mark, as advice-roadmap P5; an order that would break a limit is still placed); the number of shares a company has on issue, which the 20% test needs and the platform does not hold (recommended: the test is left to a person, and the platform shows the holding); the quarter ends that section HM 25 looks at.

### Candidates

| Candidate | What | Needs first |
| --- | --- | --- |
| MF13. A fund in a model portfolio | A unit as a target of a model portfolio: a rebalance proposes an application or a redemption by amount in place of an order by quantity | MF4. It changes rebalances, which buys a quantity at a reference price. It is the case of Schedule 1 clause 7 of the Act (§2) |
| MF14. Distributions | A fund that pays income out to its unit holders, in cash or in new units | MF9; S1 s CX 56B. The order is written for a fund that pays nothing out |
| MF15. Classes, and a fund that holds a fund | More than one investor class with its own fee; a fund of the firm that holds units of another fund of the firm | S1 ss HM 5, HM 6B; the 10 largest assets of a fund look through a related fund (Schedule 4 cl 70(2)) |
| MF16. Spreads and suspension | A spread between the price to come in and the price to go out; a pause of redemptions when the fund cannot pay; a way to release the instructions of a fund whose price stays held (fund-dealing §11) | The regulator's guide on liquidity risk (§11.1) |
| MF17. Unit holders who are not Customers | A person, or another firm as a proxy for its own customers, on the register without an account on the platform | S1 s HM 33; due diligence for a person who is not a Customer |
| MF18. Another manager's PIE in a Customer's account | The firm as the proxy for a Customer who holds a multi-rate PIE of another manager through a Custodial account; the dividends of a listed PIE | dividends §2 leaves listed PIE dividends out; S1 ss HM 33, CX 56C |
| MF19. The annual report and the financial statements | The annual report of Schedule 4 Part 5, and financial statements of a fund | Double entry, which function-plan §8 keeps out of the main line |
| MF20. The supervisor reads | A login for the supervisor of a fund, who reads the prices, the errors, the limits and the transactions with related parties | A role, by an amendment of ADR 0013; S3 ss 172–174 and S4 r 100 on related party benefits |
| MF21. Advice to invest in the fund | A recommendation of an advice record that names a fund, and the advisory fee base without the units of the firm's own fund | advice-records; advisory-fee-accrual R13 |

---

## 7. What this plan leaves out

| Item | Where it goes |
| --- | --- |
| The firm's licences, its governing document, its statement of investment policy as a legal text, its supervisor, its auditor, the product disclosure statement and the register entry of an offer | The firm's. The platform holds settings that mirror them and makes the documents of §2 |
| Filing and paying to Inland Revenue, and registering as a PIE | The firm's, in myIR. MF10 makes the figures |
| KiwiSaver, superannuation and workplace savings schemes | Not planned. They have rules of their own in the Act and the Regulations |
| A listed PIE, a foreign investment PIE, notified foreign investors, the exit option and provisional tax | Not planned (P8). A unit holder who is not resident is taxed at 28% (Schedule 6 table 1 row 2) |
| A performance-based fee | Not planned. The fund update has a row for it that reads zero |
| Bonds, derivatives, property and unlisted shares as assets of a fund, and gains on cash in another currency | Not planned. Each has a valuation method and a tax rule of its own (Q17) |
| GST on the management fee | future-plans §10 has the same question for the advisory fee |
| A benchmark of a fund | future-plans §16. MF11 leaves the market index rows empty until then (Q22) |
| Aggregating the orders of a fund with the orders of Customers | custodial-roadmap O4, parked |
| A Customer who applies or redeems in the Customer Portal | custodial-roadmap D6; advice-roadmap AD11 and kyc-roadmap KY12 ask for the same reversal |
| A fund in a currency other than the Tenant's, sold to Customers with accounts in another currency | Not planned. An application is in the fund's base currency (Q5) |
| Winding up a fund | Not planned. A fund with no units can be closed, as an account with nothing in it can |

---

## 8. Questions and recommendations

Q2, Q3, Q20 and Q25 were confirmed on 2026-12-25, with the spec of MF1, each as recommended; Q4 and Q24 as far as MF1 needs them. Q6 was confirmed on 2026-12-25 with the spec of MF2, as recommended, and Q7 as that spec refines it. Q1, Q8 and Q10 were confirmed on 2026-12-25 with the spec of MF3, Q10 as that spec refines it, with Q12 for a price and the setting of Q7. Q5 and Q9 were confirmed on 2026-12-26 with the spec of MF4, and Q13 and Q14 on the same day with the spec of MF5. No other answer is confirmed. The spec named in the last column writes its answer as a rule and may refine it.

| # | Question | Recommendation | Decided in |
| --- | --- | --- | --- |
| Q1 | Is a unit a holding of an Instrument whose price the platform works out, or a new kind of holding? | A holding of an Instrument (P4). The Instrument is created with the fund and served by the platform, as a market data connection serves the symbols with its suffix. The register is its own list of lines, proved equal to the holdings every day | MF3 (fund-units R3, R13, R18: a unit is an Instrument that is linked to its fund, not marked by a suffix; the register is compared with the holdings on every pricing day and in the ledger check). Confirmed 2026-12-25 |
| Q2 | Who is the fund in the model? | A record of a Tenant that owns accounts, beside a Customer. Not a Customer of the kind `Trust`, which would work today without a change: such a fund would have a login, an Adviser and a due diligence record, would be charged the advisory fee, and would sit in the firm's own custody, which the Act forbids for a manager (§2) | MF1 (managed-funds R3, R10; ADR 0023 decisions 1 and 2). Confirmed 2026-12-25 |
| Q3 | Where are the fund's cash and securities held? | In a bank account and a safekeeping account of the fund's own, reached through the bank and custodian ports that exist, each with its own reconciliation. Not in the client money account or the firm's safekeeping account: section 157 keeps scheme property apart, and the glossary says both hold Customers' assets only | MF1 (managed-funds R16 to R19, R32, R33: a custody pool per fund, with a fund bank account and a fund safekeeping account per currency, set by a SystemAdmin; ADR 0023 decisions 5 and 8). Confirmed 2026-12-25 |
| Q4 | Is the fund a registered scheme offered to retail investors, or a fund only inside the firm's discretionary service or for wholesale investors? | The plan is written for a registered managed fund, because its rules are the written ones: the fund update, pricing errors, confirmation, the register. A fund offered only through the firm's discretionary service needs no disclosure (§2) and could use the same items without MF11. Which one a real firm runs, and under which licences, stays the firm's question, as rebalances §11 says of the licence | MF1 (managed-funds R3: written for a registered scheme; no status of registration and no licence is stored). Confirmed 2026-12-25 for MF1; MF11 |
| Q5 | Who may invest? | A Customer of the fund's Tenant, through an Open Custodial account in the fund's base currency. Every gate then exists already: the approved due diligence record, a restriction, account monitoring. Others are candidate MF17 | MF4 (fund-dealing R8). Confirmed 2026-12-26 |
| Q6 | From what, and when, is the net asset value worked out? | From the stored valuations of the fund's accounts, so two days after the day, plus the lines a stored valuation leaves out. The wait is what makes every input a fact (market-data-history R4). A price on the next day would need a valuation of its own from rows that can still change | MF2 (fund-valuation R3). Confirmed 2026-12-25 |
| Q7 | Which days are pricing days? | A setting of the fund, starting with Monday to Friday, on the platform's UTC day. No list of holidays: on a market holiday the last close stands, inside the age limit of a valuation (account-valuation R11) | MF2 (fund-valuation R4). Refined: a fund valuation is stored for every calendar day, with no setting; the pricing days, the days whose net asset value becomes a price, are a setting that MF3 adds. Confirmed 2026-12-25 as refined. The setting: MF3 (fund-units R9, R12: dated pricing settings with the weekdays a fund is priced on, Monday to Friday at the start, and no list of holidays; the word is "pricing day"). Confirmed 2026-12-25 |
| Q8 | How are a price and units rounded? | Settings of the fund, inside the 8 decimals the platform stores: a price to 4 decimals, units to 4 decimals, an application rounded down in units and a redemption rounded down in money, so that a rounding never costs the other unit holders | MF3 (fund-units R9, R22: `priceDecimals` and `unitDecimals` as dated settings, 4 and 4 at the start; a price is rounded half away from zero). Confirmed 2026-12-25. The rounding of an application and of a redemption: MF4 (fund-dealing R15, R16). Confirmed 2026-12-26 |
| Q9 | What is the cut-off, and what price does an instruction get? | A setting of the fund: a time of day in UTC. An instruction entered before it gets the price of that pricing day, a later one the next. It can be cancelled until the cut-off and not after | MF4 (fund-dealing R4, R5, R11: a cut-off time on the pricing settings, 02:00 UTC at the start). Confirmed 2026-12-26 |
| Q10 | What happens when a price cannot be worked out, or looks wrong? | The price is held, nothing is dealt, and a TenantAdmin either waits for the missing input or releases the price with a reason that is kept. The platform never carries an old price forward by itself; the regulator found stale prices the weak point of managers' policies (S6) | MF3 (fund-units R23 to R31: four hold reasons; a held price writes no price row, and the fund and the Accounts that hold its units wait. Refined: "waits for the missing input" is a day passed over, since an incomplete fund valuation is never worked out again; and a person may state the net asset value of the day, which a second TenantAdmin approves). Confirmed 2026-12-25 |
| Q11 | What happens when a price is found wrong after units were issued or redeemed at it? | The price stays as published (P2). The right price is stored on the error, the platform works out who is owed what, and a person decides whether it is material against the fund's threshold. The threshold starts at 0.30% and is said to be a start: it is the figure of an industry draft that a news article reports, not a rule (§2). The least amount worth paying is a setting too (regulation 99(3)) | MF7 |
| Q12 | What does a late booking or a ledger replay on a fund's account do to a past price? | Nothing. A stored valuation and a price row stay as written, so the booking shows in the next price. Whether the past day would now price differently by more than the threshold is something a person asks for, on the fund's page, and the answer can open a pricing error | MF3 for a price (fund-units R26: a published price and its price row are never changed, and this item works out no past day again). Confirmed 2026-12-25 for a price; MF7 for the question a person asks |
| Q13 | On what is the management fee charged? | A dated rate in percent a year, on the gross asset value of the day before the fee, divided by 365 in every year and kept to 8 decimals, as the advisory fee is (advisory-fee-accrual R14). Paid to the firm each month | MF5: confirmed 2026-12-26 (fund-charges R4, R13, R14, R24: the base is the `assets` of the fund valuation of the day) |
| Q14 | Does the advisory fee still count units of the firm's own fund? | Yes, unchanged: its base is the total of the account. The Customer then pays two fees on the same money, which the firm's disclosure states. Leaving the units out of the base is candidate MF21 | MF5: confirmed 2026-12-26 (fund-charges R34) |
| Q15 | Is the tax of a PIE part of the first item, and which kind of PIE is the fund? | No: the tax is MF8 to MF10. A multi-rate PIE with the Act's defaults (P8). The price of the first items is not changed by it, because the tax is paid by cancelling units | MF8 |
| Q16 | Where do the prescribed investor rate and the IRD number live? | The rate and the day it was notified go on the tax profile of a Customer; no rate means 28%. The six-week rule reads `irdNumberHeld`, which exists. The number itself is not stored until MF10 decides it: the yearly information for Inland Revenue asks for it "if held by the payer", and storing it reverses interest-run R2 | MF9; MF10 |
| Q17 | Which assets may a fund hold, for its tax? | Listed shares and cash in the fund's currencies. The FIF treatment rows of an Instrument say which rule applies: `NotForeign` and `ExemptAsxListed` for the excluded gain, `Attributing` for the periodic method. That these rows mean for a PIE what they mean for a person is to be checked in the Act before the spec | MF8 |
| Q18 | What tax does a unit holder pay who leaves in a quarter? | None through the fund: under the quarterly option the rate of that quarter is 0% and the person returns the income themselves (section HM 61). The confirmation and the statement say so. Tax at exit is the exit option, which is left out (§7) | MF9 |
| Q19 | What does a Customer read? | The units as a holding with the price of each day, each confirmation, the units cancelled for tax with the income and the rate behind them, the statement of a tax year, and the fund update. Not the fund's own accounts | MF6 |
| Q20 | Who works on a fund? | A TenantAdmin opens a fund, places its orders, releases a price, records an error and pays the tax. An Adviser enters applications and redemptions for their own Customers. A ComplianceOfficer reads. No new role; new permissions, mapped in code (ADR 0013) | MF1 (managed-funds R1, R2: `managed-funds.read` and `managed-funds.manage`. Refined: a SystemAdmin reads too and sets where the fund's assets are held; an Adviser does nothing on a fund before MF4; what a ComplianceOfficer reads is the fund, its accounts and their Transactions). Confirmed 2026-12-25. Releasing a price is MF3's (fund-units R2, R28: a TenantAdmin, with `managed-funds.manage`; a stated value takes two; confirmed 2026-12-25). Recording an error and paying the tax are for MF7 and MF9 |
| Q21 | How is the return of a fund worked out, before and after tax? | Before tax: the change of the unit price, since the fund pays nothing out (Schedule 4 cl 60). After tax: the same for one unit holder at 28% who held from the start of the period, with the units the tax would have cancelled. No second method | MF11 |
| Q22 | Which market index does a fund update show? | None until future-plans §16 gives the platform a benchmark. The rows are printed as not available and the document says why; it makes no claim (P9). The conditions on which the Regulations allow a fund to leave the index out were not read | MF11 |
| Q23 | Does the platform count working days? | Not in the first version. It shows the last day of a quarter and the day a document was made. The working days of regulation 56(5) are a written list and could be computed later, with the dates of Matariki | MF11 |
| Q24 | Which words? | Managed fund, never "fund" alone for money. Unit, unit price, unit register, unit holder. Application and redemption, never order. Net asset value. Management fee beside advisory fee. The custodian of a fund is named in full | MF1 (managed-funds R3, R11, R16 to R18: managed fund, fund account, custody pool, Customers' pool, fund bank account, fund safekeeping account; "custody pool" is a word the spec added). Confirmed 2026-12-25 for those words, with MF2 for net asset value and fund valuation (fund-valuation R2), and with MF3 for unit, unit register, unit price, unit holder, pricing day and launch price (fund-units R3, R12; "pricing day" is a word the spec added); the others with the spec that first uses them; glossary |
| Q25 | May a Tenant have several funds? | Yes, each with its own accounts, unit Instrument and settings. Each has one investor class. A fund that holds another fund is candidate MF15 | MF1 (managed-funds R9). Confirmed 2026-12-25 |

---

## 9. Recommended order and tracking

Each step depends only on earlier steps.

| Step | Item | Closes | Spec | Status |
| --- | --- | --- | --- | --- |
| 1 | MF1 the fund and its accounts | — | [features/managed-funds.md](../features/managed-funds.md), [ADR 0023](../adr/0023-accounts-of-a-managed-fund.md) | accepted and landed (2026-12-25). Its twenty-six points confirmed as recommended. It opens a fund in three steps, not one: the fund, its bank accounts by a SystemAdmin, its accounts |
| 2 | MF2 the net asset value of a day | The understatement of valuation-roadmap Q8, for a fund, for a dividend that has gone ex | [features/fund-valuation.md](../features/fund-valuation.md) | accepted (2026-12-25); landed 2026-12-26. Its twenty points confirmed as recommended. It refines Q7: a net asset value for every calendar day, and the pricing days with MF3 |
| 3 | MF3 the unit, the register and the unit price | "unit pricing, a register of units" of function-plan §7; reports-roadmap F3 for a unit | [features/fund-units.md](../features/fund-units.md) | accepted (2026-12-25); landed 2026-12-26. Its twenty-nine points confirmed as recommended. It says "pricing day" for a day a fund is priced on, and leaves the first line of a register to MF4 |
| 4 | MF4 applications and redemptions | — | [features/fund-dealing.md](../features/fund-dealing.md) | accepted (2026-12-26); landed 2026-12-26. Its thirty-two points confirmed as recommended. It books a deal at the platform time, with the pricing day on the register line, and moves the money by one payment per fund, pricing day and direction |
| 5 | MF5 the management fee | — | [features/fund-charges.md](../features/fund-charges.md) | accepted 2026-12-26, landed 2026-12-26. It charges the fee on the `assets` of the day, adds the expenses of a fund with a second person, and pays both to a bank account of the firm's own |
| 6 | MF6 pages for the first five items | — | — | not started |
| 7 | MF7 pricing errors | The pricing question of future-plans §15 | — | not started |
| 8 | MF8 the income of the fund | "The periodic FDR method of unit valuers" that fif-income §2 leaves out | — | not started |
| 9 | MF9 the tax of each unit holder | "the tax of a PIE" of function-plan §7 | — | not started |
| 10 | MF10 the statement of a tax year and the figures for Inland Revenue | — | — | not started |
| 11 | MF11 the fund update | — | — | not started |
| 12 | MF12 the limits of a fund | future-plans §15 | — | not started |

MF5 can change places with MF4. MF7 can run at any point after MF4. MF12 can run at any point after MF3. The pages of MF7 to MF12 are portal specs of their own, written with each item. The candidates get a step when one is chosen.

Before step 1: the answers of §8 are confirmed. Q2, Q3 and Q4 decide the shape of MF1 and were confirmed with it (2026-12-25). Q6 decides the shape of everything after MF1 and was confirmed with MF2 (2026-12-25). Q1 does too, and was confirmed with MF3 (2026-12-25).

---

## 10. Existing documents each item touches

| Item | Documents |
| --- | --- |
| MF1 | accounts, custody-modes, ADR 0020, client-money-accounts, in-kind-transfers, bank-reconciliation, valuation-run, valuation-history, funds-under-management-report, advisory-fee-accrual, net-worth, dividends, interest-run, api-design (permissions), domain-model, database-design, glossary, function-plan §7 |
| MF2 | valuation-run, account-valuation, valuation-roadmap Q8, dividends (the entitlement) |
| MF3 | instruments, ADR 0010, instrument-prices, market-data-history, valuation-run, simulated-instruments (the pattern), instrument-tax-attributes, portfolio-purpose, ledger-check, glossary. Its spec changes more (fund-units §12): managed-funds, fund-valuation, account-valuation, market-data-on-demand, period-close, closed-day-market-data, compliance-role, the flows that name an Instrument (orders, buy-sell, holdings, transaction-create-routes, adjustments, adjustment-review, in-kind-transfers, migration-batches, portfolios, corporate-actions), api-design, domain-model, database-design, and notes in advisory-fee-accrual, account-performance, customer-statement, valuation-history and reports-roadmap |
| MF4 | withdrawals, deposit-matching, bank-reconciliation, outside-date-booking, period-close, trade-confirmation (the pattern), customer-statement, account-performance, orders (a pointer) |
| MF5 | advisory-fee-accrual (the pattern), fee-income-report. Its spec changed more (fund-charges §12): fund-valuation, fund-units, fund-dealing, managed-funds, valuation-run, withdrawals, bank-reconciliation, advisory-fee-collection, client-money-accounts, account-performance, api-design, domain-model, database-design, glossary |
| MF6 | adviser-portal, customer-portal, back-office, adviser-portal-nav-groups |
| MF7 | ADR 0022 (a pointer), period-close, ledger-replay, glossary "Four-eyes rule" |
| MF8 | fif-income, fif-roadmap §7, instrument-tax-attributes, dividends, interest-run |
| MF9 | interest-run (the tax profile), account-performance, customer-statement, back-office |
| MF10 | income-summary, reports, report-batches, interest-run R2 |
| MF11 | reports, portfolio-purpose, account-performance (the pattern), performance-roadmap §7 |
| MF12 | portfolio-purpose, due-diligence-entities (associates), adviser-portal-dashboard-work-first |

---

## 11. Sources

Read on 2026-12-25. Local copies are in the folder `laws/` at the root of the working copy; the folder is not in the repository, and its `INDEX.md` lists each file with its version and where it came from.

| # | Source | Read |
| --- | --- | --- |
| S1 | Income Tax Act 2007, as at 4 September 2026 | From the local copy: ss CB 26, CP 1, CX 55, CX 55B, CX 56, CX 56B, CX 56C, CX 57, CX 57B, DB 53, DB 54, EX 52A to subsection (3), EX 53, HM 1 to HM 17, HM 21 to HM 25, HM 31 to HM 36B, HM 41 to HM 43, HM 46 to HM 48, HM 56, HM 57, HM 60 to HM 63, LS 1; the definition of "company" in s YA 1, to its paragraph (b); Schedule 6 tables 1 and 1B. Sections HM 37 to HM 40, HM 44 to HM 45, HM 49 to HM 55H and HM 64 to HM 76 by their headings only. Amendments not yet in the copy were not checked for these sections |
| S2 | Tax Administration Act 1994, as at 1 October 2026 | From the local copy: ss 25J, 28B, 31B, 31C, 57B; Schedule 6 table 1 |
| S3 | Financial Markets Conduct Act 2013, as at 2 November 2026 | From the local copy: ss 9, 87, 125 to 128, 135, 142 to 146, 152, 156 to 159, 164 to 168, 172, 173, 215 to 219; Schedule 1 clauses 6 and 7. Section 100 by its heading. Sections 87 and 100 in full on 2026-12-25, for the spec of MF4. Section 135(1)(f) again and sections 172 to 175 in full on 2026-12-26, for the spec of MF5. Sections 96 and 97, which the Regulations on the fund update and the annual report serve, not read |
| S4 | Financial Markets Conduct Regulations 2014, as at 1 July 2026 | From the local copy: r 5 for "managed fund", "net asset value" and "disclosure year"; rr 56 to 59, 62, 63, 65 to 68, 83 to 86, 94 to 99, 107 to 110; Schedule 4 clauses 2, 3, 5 to 8AA, 55 to 74 and 76 to 79. Schedule 4 clauses 9 to 54 (the product disclosure statement) and Part 7 not read. Regulations 65 to 68 again on 2026-12-25, for the spec of MF4. Schedule 4 clause 1(1) for "manager's basic fee", clause 2(1) and clause 63 again on 2026-12-26, for the spec of MF5. Amendments since 1 July 2026 not checked |
| S5 | Inland Revenue, "Portfolio investment entity: a guide for PIEs", IR860, April 2025 | The contents, the introduction, Part 3, the start of Part 4 with its example, and the page on investor statements. Its notes say that its examples use the rates of the 2020–21 income year |
| S6 | Financial Markets Authority (FMA), information sheet "MIS manager valuation and pricing practices", December 2018 | In full |
| S7 | FMA, "Guidance note on risk indicators and description of managed funds", November 2015 | To its paragraph 8 |
| S8 | FMA, "Standard Conditions for managed investment scheme manager licences", April 2024 | The headings of the standard conditions only |
| S9 | FMA page "Managed investment scheme manager", updated 1 July 2026 | The start: what a scheme is, who must comply, the overall obligations |
| S10 | FMA, information sheet "Reporting SIPO limit breaks", February 2015 | To the section on immediate reporting |
| S11 | Investment News NZ, "Industry scans unit price check thresholds", as saved on 2026-12-25; the page gives no date | In full. A news article that quotes the newsletter of a fund administrator; not an official source |
| S12 | International Organization of Securities Commissions, "Principles for the Valuation of Collective Investment Schemes", final report, May 2013 | Added on 2026-12-25, after this plan was written, for the spec of MF2: chapters 1 to 4 and appendices A to C. The feedback statement not read. §2 still gives the principles as S6 words them. Principles 4, 5 and 9 to 11 again on 2026-12-25, for the spec of MF3. Chapter 3, the text under principles 3 and 5 and appendix A again on 2026-12-26, for the spec of MF5: what they say of fees |
| S13 | FMA, "Licensing Application Guide, Part B3: Managed investment scheme (MIS) manager", version 5, March 2024 | Added on 2026-12-25 for the spec of MF2: pages 25 and 26, the minimum standards for asset valuations and for pricing. Page 26 again on 2026-12-25, for the spec of MF3. Page 27 on 2026-12-26, for the spec of MF5: the minimum standard for fees and expenses |
| S14 | FMA, guidance "Managed fund fees and value for money", April 2021 | Added on 2026-12-26 for the spec of MF5: to its page 5, the purpose, the duties and the regular review of fees. The four principles and the annex not read |

### 11.1 What was not read

Each row is in the "Missing" list of `laws/INDEX.md` or in its list of things to check by hand, or is a part of a file that is held.

| What | Why it is needed | State |
| --- | --- | --- |
| International Organization of Securities Commissions, "Principles for the Valuation of Collective Investment Schemes", May 2013 | S6 gives the eleven principles in one line each. MF2 and MF3 rest on them, and MF7 on principle 5 | Held since 2026-12-25 (S12). Read for the spec of MF2: chapters 1 to 4 and appendices A to C. Read again for the spec of MF3: principles 4, 5 and 9 to 11. MF7 reads principle 5 again |
| FMA licensing guide for managers of managed investment schemes: the minimum standards for asset valuation, pricing and outsourcing | S6 says the principles "are reflected in our MIS licensing criteria". The standards are the nearest thing to a rule for MF2 and MF3 | Held since 2026-12-25 (S13). Read for the spec of MF2: pages 25 and 26, the minimum standards for asset valuations and for pricing. The pages on custody, scheme administration and outsourcing not read |
| Any framework or methodology notice of the FMA under subpart 4 of Part 9 of the Act, for pricing errors, limit breaks, the fund update or the risk indicator | The Act and the Regulations defer to one "if any" in six places read. Whether one exists decides whether the threshold of Q11 is a setting or a rule | Not looked for. S10 said in 2015 that none was needed for limit breaks |
| Guidance on what makes a pricing error material, from supervisors or the industry: the draft that S11 reports, or what became of it | Q11 rests its 0.30% on a news article about a draft | A web search on 2026-12-25 found the article only |
| The FMA's guidance notes on governance under Part 4 of the Act and on statements of investment policy and objectives, and its guide on liquidity risk management | MF12; candidate MF16. S10 names the first two | Not attempted |
| The Act's rules on related party benefits beyond s 173, and regulation 100 | The firm is a related party of its own fund: every fee beyond the governing document, and every trade between the fund and the firm, is caught. Candidate MF20 | Sections 172 to 175 read on 2026-12-26 for the spec of MF5: fees and expenses "paid or reimbursed to the manager in accordance with this Act or the governing document" are no related party benefit (s 172(1)(c)). Regulation 100 and the prescribed form of a certificate: held, not read |
| Schedule 1 clause 3 of the Act and Schedule 4 Part 7 and clauses 9 to 54 of the Regulations | Q4, Q22 | Held, not read |
| Income Tax Act 2007: ss HM 49 to HM 55 and the rest of subpart LS (how a fund uses imputation and foreign tax credits for each unit holder), the rules on RWT-exempt status, and how a deduction is split when part of the income is excluded | MF1, MF8, MF9 | Held, not read |
| Inland Revenue's forms and file layout for a PIE: the periodic return, the reconciliation, the investor statement | MF10. S5 Part 7 describes them and was not read | Not attempted; S5 is held |
| The Financial Markets Supervisors Act 2011, and the Act's Part 7 on the financial statements of a scheme | Candidates MF19 and MF20 | The first is not held. The second is held and was not read |
