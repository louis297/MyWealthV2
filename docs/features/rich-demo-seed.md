---
title: Rich demo seed
status: accepted
language: en
owner: ""
created: 2026-12-02
last_updated: 2027-01-02
related:
  - compliance-role.md
  - due-diligence-file-and-register.md
  - account-monitoring.md
  - trade-confirmation.md
  - ../glossary.md
  - ../future-plans.md
  - demo-tenant-seed.md
  - rich-seed-outside-development.md
  - simulator.md
  - backdated-entries.md
  - outside-date-booking.md
  - valuation-run.md
  - closed-day-valuations.md
  - period-close.md
  - tenants.md
  - ../adr/0021-outside-parties-behind-ports.md
  - transaction-create-routes.md
  - market-data-on-demand.md
  - portfolio-purpose.md
  - rich-seed-fund-tax.md
---

# Rich demo seed

A developer runs two one-shot commands against the local Development databases to fill the demo tenant with a year of realistic data: `simulator --seed-rich` writes the outside parties' side, `webapi --seed-rich` writes the platform side. Both are explicit. The full run happens once per database; a later run of the platform side is a top-up run, which only continues the prices and rates the seed invented ([market-data-on-demand.md](market-data-on-demand.md)). They add no script, no route and no policy. The operator runs the same two commands on the VPS; what the seed needs there, and how it treats real prices, is [rich-seed-outside-development.md](rich-seed-outside-development.md).

**Status is `accepted` (2026-12-02), landed 2026-12-03.** The rules that [rich-seed-outside-development.md](rich-seed-outside-development.md) changed on 2026-12-04 (§12) landed the same day. The top-up run of R4, which [market-data-on-demand.md](market-data-on-demand.md) added on 2026-12-07, landed the same day. The test databases are never touched: functional and integration tests keep building their own data (tenants R17).

---

## 1. Summary

The demo tenant today holds one Customer, five Accounts and twelve Transactions (`TestSeed`). That is enough for the functional tests' needs, but not for designing the portals: most list pages are empty, no list has a second page, every status shows one value, and the funds under management chart is flat because the seeded prices and rates stop on 2026-03-31.

The **rich seed** adds about 24 Customers, 3 Advisers, 60 Accounts and a year of history to tenant `demo`, and leaves every workflow page with rows in more than one status. It goes through the application commands wherever a command accepts the data, so the entry check, the ledger replay and every validation run as they do for a person. Where no command can write the past (the history of a Custodial account, a fee schedule with a past first day, prices and rates), it writes rows as `TestSeed` does, and the run ends with a ledger check that must report nothing.

The rule that distinguishes this slice: the rich seed produces data only through paths the platform already has. It adds no shortcut that a person could not take, apart from the rows `TestSeed` already writes by the same method.

---

## 2. Scope

**In**

- `webapi --seed-rich`: the platform side (§4.2–§4.6)
- `simulator --seed-rich`: the outside parties' side in the simulator's own database (§4.7)
- Two AppHost resources with explicit start, `seed-rich` and `simulator-seed-rich`, so a developer starts each from the Aspire dashboard or with `aspire resource <name> start` (§8.1)
- A deterministic generator: the same seed number and the same run day give the same rows (R6)
- The coverage list of §9: the pages each part of the data is for
- Tests: Application.UnitTests for the argument checks, Application.FunctionalTests for the platform side, Simulator.Tests for the simulator side

**Out**

- What the seed needs outside Development: [rich-seed-outside-development.md](rich-seed-outside-development.md). Logins for visitors are [future-plans.md](../future-plans.md) §6 and stay open (§11)
- The test databases and TestAppHost. The functional tests do not rely on the rich seed
- Changing `TestSeed`, `DevelopmentIdentitySeeder` or the demo seed. The rich seed adds to what they wrote and changes none of it
- Tenant `demo2`. It stays sparse, so the empty states can still be seen
- Customers in `PendingActivation`: no command creates one, because invitation is not built
- A reset or a delete of seeded data. To seed again, a developer recreates the local database (R4)
- Hand-matching a statement line, and any step that waits for the worker
- An HTTP route, a Back Office page, a schema script or a new permission

---

## 3. Stories

1. As a developer designing the portals, I start one resource and then another, and every list page of the Adviser Portal and the Customer Portal has rows, more than one page where a list pages, and each status of its workflow.
2. As a developer, the funds under management chart and each account's value chart show a year of movement in both the Adviser Portal and the Customer Portal.
3. As a developer, I see what the pages do with long names, names with diacritics or CJK characters, amounts in the billions, a balance of 0 and an amount in JPY.
4. As a developer, two screenshots taken on two fresh databases on the same day show the same data, so a before-and-after comparison shows only the design change.
5. As a developer, I start the seed twice by mistake and the second run adds no person, Account or Transaction. On the same day it writes nothing at all; on a later day it writes only the prices and rates of the days since (R4).

---

## 4. Rules

### 4.1 Running

| ID | Rule |
| --- | --- |
| R1 | **Commands.** `webapi` runs the platform side only when its first argument is exactly `--seed-rich`; `simulator` runs the outside parties' side only when its first argument is exactly `--seed-rich`. Each builds its host services, runs its schema applicator as start-up does, checks what it needs before its first write (rich-seed-outside-development R3, R19), runs the seed, then exits with code 0 on success and 1 on failure. Neither listens on a port. |
| R2 | Removed 2026-12-04 (rich-seed-outside-development R1): the commands run in any environment. |
| R3 | **Nothing runs it automatically.** Not host start-up, not the AppHost on start, not a script or workflow. The two AppHost resources start only when a person starts them. |
| R4 | **Once per database.** Each command first looks for its marker: on the platform the Adviser `rich-adviser-1@localhost` in tenant `demo`, in the simulator the marker of §4.7. When the simulator side finds its marker it logs `Rich seed: already seeded` and exits with code 0, writing nothing. When the platform side finds its marker, nothing of the seed runs again. It runs the **top-up run** instead: it continues every seed-fed price and rate series through the run day in one transaction, writes nothing else, logs `Rich seed: already seeded. Top-up: …` with its counts and exits with code 0 ([market-data-on-demand.md](market-data-on-demand.md) R1–R7). On a database seeded before due diligence records existed, the top-up run also writes the records of R32, once: it writes none when any Customer of the rich seed has a record, or when a Customer of the plan is not on the database ([due-diligence-decision.md](due-diligence-decision.md) §9.1). On a database seeded before the enhanced level existed, the top-up run gives the Customer whose approval carries a rating of the band `High` a submission at the enhanced level, approved, once: a submission that waits is returned first, and it writes nothing when a Customer of the rich seed has an approval at the enhanced level ([due-diligence-enhanced.md](due-diligence-enhanced.md) §9.1). On a database seeded before screening existed, the top-up run gives each Customer of the rich seed whose record is approved an own search by the demo TenantAdmin with no hit, once, before the enhanced top-up: it writes nothing when a Customer of the rich seed has a screening ([due-diligence-screening.md](due-diligence-screening.md) §9.1). After both, it writes the review reasons of R34 once: nothing when a record of a Customer of the rich seed has a reason ([due-diligence-review.md](due-diligence-review.md) §9.1). Last, it writes the company and the trusts of R35 once, as it does after the records when it writes those: nothing when a record of a Customer of the rich seed has a kind of holder other than `Individual`; a Customer of R35 that is missing is created with a password nobody knows, as the top-up run reads none ([due-diligence-entities.md](due-diligence-entities.md) §9.1). Before those, it writes the identity checks of R32 once, with the verifications that rest on them: nothing when a Customer of the rich seed has an identity check; a Customer of those states with no record gets one written first, and the Customer of the first payment gets nothing while a submission of it waits for a decision ([due-diligence-identity-checks.md](due-diligence-identity-checks.md) §9.1). It writes the alerts and the suspicion record of R37 once: nothing when a Customer of the rich seed has an alert ([account-monitoring.md](account-monitoring.md) §9.1). It states the two ends of a business relationship of R38 once: nothing when a Customer of the rich seed has an end ([due-diligence-file-and-register.md](due-diligence-file-and-register.md) §9.1). The first run on a database is the **full run**. The platform side of the full run writes through many commands, each in its own transaction, so a failed run can leave part of its data; the log then says so and names the step, and a developer recreates the local database before running it again. Outside Development the operator restores the backup taken before the run (rich-seed-outside-development R20). The top-up run states no purpose of a portfolio and writes no asset category: a database seeded before [portfolio-purpose.md](portfolio-purpose.md) (accepted and landed 2026-12-23) keeps its two portfolios with no purpose stated until a person states one (portfolio-purpose R32). The top-up run writes none of R44, on a database that has no fund and on one whose fund has no tax settings ([rich-seed-fund-tax.md](rich-seed-fund-tax.md) R25; accepted and landed 2027-01-02). |
| R5 | **Order.** The simulator side runs first, then the platform side. Neither reads the other's database (ADR 0021 rules 2, 21, 22). The platform side does not wait for the worker: orders, payments and pulls reach their later statuses when the worker next runs, usually within minutes (§9). The valuation, interest and advisory fee runs do not wait for the worker either: the seed starts them itself (R30). |

### 4.2 Determinism and time

| ID | Rule |
| --- | --- |
| R6 | **Generator.** Every choice the seed makes (names, amounts, dates, which status) comes from a generator built from a fixed seed number (`RichSeed:Seed`, default `2026`), a purpose name and a sequence number, as the simulator's generators are (simulator R26). No `Random.Shared`. Two runs with the same seed number on the same run day, against databases in the same state, write the same rows except for generated ids and the instants the server stamps. |
| R7 | **Window.** The **run day** `D` is today in UTC when the platform side starts. The history covers the **seed window**, `D − 365` to `D − 1`. Every date the seed chooses is placed relative to `D`, so a run on another day shifts every date by the same number of days. |
| R8 | **Scale.** `RichSeed:Scale` (default `1`) multiplies the number of Customers, Accounts and Transactions; the integration tests use a small value. Every workflow status of §9 is written at any scale. |

### 4.3 People

| ID | Rule |
| --- | --- |
| R9 | **Advisers.** Three Advisers, `rich-adviser-1@localhost` to `rich-adviser-3@localhost`, created with `CreateAdviser` by the demo TenantAdmin. With the seeded `Demo Adviser`, the firm has four. |
| R10 | **Customers.** 24 Customers at scale 1, `rich-customer-01@localhost` onward, created with `CreateCustomer` by the demo TenantAdmin and spread over the four Advisers unevenly (one Adviser has more than 20 Customers with the seeded one, so the Adviser filter and the Customers list both page). Every password, of a Customer and of an Adviser of R9, is the one of rich-seed-outside-development R2: in Development the Development password of `DevelopmentIdentitySeeder`, outside it the operator's. The fund of R43 has twenty Customers more at every scale, `rich-investor-01@localhost` to `rich-investor-20@localhost`, who are in no other part of the seed (R44; [rich-seed-fund-tax.md](rich-seed-fund-tax.md) R4; accepted and landed 2027-01-02). |
| R11 | **Names.** Names come from a fixed list in the seed that includes: one name longer than 60 characters, names with macrons and apostrophes (for example `Tāne Ngāwhika`, `Siobhán O'Connor`), a CJK name, and a hyphenated surname. |
| R12 | **Statuses.** Two Customers and one rich-seed Adviser are disabled with the disable commands right after the people are created: the two Customers belong to that Adviser, because an Adviser with a Customer who is not disabled cannot be disabled, and they get no Accounts, because a Customer with an active Account cannot be disabled. The second rich-seed Adviser gets no Customers. Every other seeded person is Active. |
| R13 | **Tax details.** Two thirds of the Customers get a tax profile, with each RWT rate the profile allows; the rest stay not provided. |

### 4.4 External accounts and their history

| ID | Rule |
| --- | --- |
| R14 | **Accounts.** Each Customer gets one to four Accounts with `CreateAccount`, created by their Adviser: every account type a person can open (`Bank`, `Cash`, `Brokerage`, `Other`; accounts R8 still refuses `Property` and `Credit`), every currency of the demo catalog (NZD, AUD, USD, EUR, GBP, JPY), and one closed Account per five Customers, closed with `CloseAccount` after its cash is moved out. Every active Customer has an NZD bank account. Most are External. |
| R15 | **History through the commands.** Every Transaction of an External account is created with the create command of its family ([transaction-create-routes.md](transaction-create-routes.md) §7, R25: `CreateCashEntry`, `CreateTrade`, `CreateStockMovement`, `CreateShareChange`, `CreateOpeningHoldings`), `CreateDividend`, `CreateInternalTransfer` or `CreateFxConversion` by the Account's Adviser, with a `bookedAt` in the seed window. They pass the entry check and end with the ledger replay as any hand entry does ([backdated-entries.md](backdated-entries.md)). |
| R16 | **Shape of the history.** A brokerage account starts with a `TransferIn` and `OpeningHoldings` near the start of the window, then buys and sells monthly, receives dividends, and has one `Split` or `Bonus` in the year. A bank account has monthly income and spending, and moves money into the Customer's NZD brokerage and converts some into the Customer's USD account (the seeded rates are to and from USD). No balance goes below 0: the entry check refuses it, and no account type that may be negative can be opened yet. About 1,500 Transactions at scale 1, so the Transactions list pages and an Account's activity is long. A trade is priced at the instrument's stored price on or before its day (rich-seed-outside-development R17). |
| R17 | **Edge amounts.** At least one Account above 1,000,000,000 in its currency (a JPY brokerage), one above 10,000,000 in USD, one with a balance of exactly 0, and amounts with cents that do not round to whole units. |
| R18 | **Out of order.** Up to three `StockIn`s are created after every other entry, each dated two days before the first `Sell` of a holding with no split or bonus, so each causes a ledger replay with the cause `Entry`; and three transfers out of bank accounts are reversed with `ReverseTransaction`. The Ledger replay records page and reversed rows then have content. |

### 4.5 Custodial accounts and their history

| ID | Rule |
| --- | --- |
| R19 | **Accounts.** About twelve Custodial brokerage accounts in USD and NZD, the currencies with a client money account in the demo tenant, spread over the active Customers, and at least three at any scale (R8): the first holds the requests of R24 and the orders placed by hand, and no portfolio, because an open transfer of securities or an open order keeps a portfolio off an account; the others are given a portfolio, and an account holds one open rebalance at a time. Each is opened with `CreateAccount` by the Customer's Adviser, so it gets its deposit reference as any new one does; then its opening day (`Created`) is moved back to a day in the first half of the window, as TestSeed does for its Custodial demo account. Before the first of them is opened, each Customer the seed opens a Custodial account for has an approved due diligence record (R32), since a Custodial account opens only for such a Customer ([due-diligence-decision.md](due-diligence-decision.md) R26). |
| R20 | **History as rows.** The past of a Custodial account cannot be written through a flow: a flow books on an open day only, and no open day is before the day the Account was created ([outside-date-booking.md](outside-date-booking.md)). The seed therefore writes its initial funding, quarterly top-ups, monthly buys and a sale every four months as Transactions with source `Seed`, at the stored price of each day, and then its `Holdings` rows, by the method TestSeed uses for its Custodial demo account. A dividend on a Custodial account comes from a corporate action, so none is written here. |
| R21 | **Schedules in the past.** One interest rate schedule per currency from the first day of the window, and the advisory fee schedules of the seed base (rich-seed-outside-development R7), which `TestSeed` writes in Development, so the interest and advisory fee runs of R30 accrue the past days of these accounts. A schedule with a past first day is written as a row, as `TestSeed` writes its advisory fee schedule, because the commands refuse it. |
| R22 | Removed 2026-12-04 (rich-seed-outside-development R11–R18, which own the prices and rates of the seed window). |
| R23 | **Ledger check.** After the rows of R19–R20 are written, the platform side runs the ledger check of the demo tenant. Any holding that differs or any cash balance below 0 makes the run fail with code 1. |

### 4.6 Work in progress

| ID | Rule |
| --- | --- |
| R24 | **Through the commands.** Every item of this section is created and moved with the command a person uses, by the person the flow names: the Adviser to request, the TenantAdmin to approve, and the second demo TenantAdmin (`tenant-admin-b@localhost`) where a rule asks for a second person. The ComplianceOfficer of the seed base (rich-seed-outside-development R6) does nothing in the seed: no seeded Tenant reserves compliance, so each decision is the demo TenantAdmin's as before ([compliance-role.md](compliance-role.md) R28; accepted 2026-12-17, landed 2026-12-17). |
| R25 | **Coverage.** Each workflow of §9 gets at least one item in each status a person can reach without waiting for the worker. The statuses that only the worker or an outside party sets (a filled order, a paid withdrawal, a completed settlement, a stored run) come from the flows of the items the seed starts. |
| R26 | **Period close.** After the items of R24–R25, the platform side closes the period through the last 31 March that is at least two days before `D`, with the note `Rich seed`. A closed tax year is then marked on the tax reports. The close does not hold back the runs of R30: the valuation run checks the close date only for External accounts, where a closed day is what it stores ([closed-day-valuations.md](closed-day-valuations.md)); the interest run and the advisory fee run do not read it, and both book what they pay or collect at the time of the run, outside the closed period. With the fund of R43 the close comes after the first valuation run of R30, because a period cannot be closed over a day whose unit price is not settled (fund-units R39; accepted and landed 2026-12-27). |
| R30 | **Runs.** The last steps of the platform side start, as the SystemAdmin of rich-seed-outside-development R10 (in Development the Development SystemAdmin) and with the commands a SystemAdmin uses, a valuation run of tenant `demo` through the last final day, then an interest run as of `D − 1`, then an advisory fee run through the last final day. Each runs at once, in that order, after the close of R26, so the past days of every Custodial account and the closed days of every External account are stored before the command exits. The worker's daily runs carry on from there. With the fund of R43 the order is: the valuation run; while the price of the fund is held, its release and the run again, at most ten times; the close of R26; a second valuation run, which stores the closed days of the External accounts; the interest run; the advisory fee run (accepted and landed 2026-12-27). With R44 the first valuation run is one run through each quarter end of the fund that is before the last final day, in order, and then one through the last final day; after each, a held price is settled and the run started again, and a held fund tax quarter is released ([rich-seed-fund-tax.md](rich-seed-fund-tax.md) R12, R14; accepted and landed 2027-01-02). |

### 4.7 The simulator side

| ID | Rule |
| --- | --- |
| R27 | **What it writes.** In the simulator's own database only, through the control routes' own handlers as the actor `Rich seed`: on each demo trust account (`SIM-DEMO-USD`, `SIM-DEMO-NZD`) four receipts with references that match no Account (they become unmatched statement lines), one of them delivered twice, a fifth that is recalled, a bank charge and the bank's interest; on each demo safekeeping account two movements in from a counterparty that no transfer names (they stay unmatched custody movements); and on the simulated instruments two corporate actions announced and one cancelled. Value dates fall in the last 30 days of the simulator clock. An ex-date must be after the simulator day, so the first announcement has tomorrow's ex-date and becomes effective on the next simulator day. The four standing accounts of the fund of R43 stay empty: nothing is written on them (accepted and landed 2026-12-27). |
| R28 | **Marker.** The simulator side records its run in the control log, action `RichSeed`, with the world id as its detail. A run in a world whose log already has that entry writes nothing (R4). A reset starts a new world, and the control log is kept, so the seed can run again after one. |
| R29 | **No platform data.** The simulator side knows only the simulator's own standing accounts and instruments. It never uses an Account's deposit reference or any other platform value. |
| R33 | **Screening entries.** Accepted 2026-12-14, landed 2026-12-15 ([due-diligence-screening.md](due-diligence-screening.md) §9.1). The simulator side adds three invented entries to the screening provider's lists: two of the kind `PoliticallyExposedPerson` and one of the kind `Sanctions`, each on a list whose name starts with `Sample`. One has the legal name of a Customer of the rich seed, Siobhán O'Connor of the edge names of R11, with another date of birth, so that the provider's first answer for that Customer carries a hit to dismiss. It is the one name the simulator side shares with the platform's plan (R29), and the person is invented. |
| R34 | **Review reasons.** Accepted and landed 2026-12-15 ([due-diligence-review.md](due-diligence-review.md) §9.1). After the restrictions of R32, four approved Customers of the Custodial accounts that are neither a change, nor restricted, nor the match as a politically exposed person are made due for review through the commands, as far as the scale has them: the Customer's Adviser raises a reason by hand with the note `Sample data: an invented reason.`; the Adviser saves the tax profile of a Customer who is not `Overseas` with `Overseas` and has the record checked, which raises `TaxResidencyChanged`; the Adviser raises a reason, starts a new submission and submits it, so that it answers the reason and waits; and the Adviser raises a reason that the demo TenantAdmin closes with a no-update decision. The demo TenantAdmin then has the record of the Customer with the match on a sanctions list checked, which raises `ScreeningMatch`. No record has a `ScheduledReview`: the seed approves on the day it runs. On a top-up run, a change that waits already answers nothing of its reason |
| R35 | **Companies and trusts.** Accepted and landed 2026-12-15 ([due-diligence-entities.md](due-diligence-entities.md) §9.1). After the review reasons of R34 the seed adds three Customers of the demo Adviser through the commands, each with an invented name that says it is an example (`rich-entity-1@localhost` to `rich-entity-3@localhost`): **Example Harper Family Trust**, a trust approved at the enhanced level with the circumstance `PersonalAssetVehicle` and the statement of R27 there, whose two trustees are its settlors and beneficial owners, one of whom acts for it and holds the login, with a trustee company and a described class of beneficiaries, and one Custodial account in NZD with no history; **Example Joinery Limited**, a company approved at the standard level, whose one director owns it, acts for it and holds the login, with a tax profile that chose no RWT rate; and **Example Ngata Family Trust**, a trust in preparation whose beneficial owner lacks a date of birth and that names nobody who holds the login. Each entity has a sample trust deed or register extract, each person a sample passport, and each is verified as the record asks; the demo TenantAdmin records an own search of each person under due diligence before an approval. It writes nothing when a record of a Customer of the rich seed has a kind other than `Individual` |
| R36 | **Identity records.** Accepted and landed 2026-12-16 ([due-diligence-identity-checks.md](due-diligence-identity-checks.md) §9.1). The simulator side adds invented identity records of three Customers of the edge names of R11 to the identity check provider, in two sources whose names start with `Sample`: Tāne Ngāwhika in a sample passport register with a passport and in a sample credit file, Siobhán O'Connor and Hannah Lee-Whitaker in the credit file. Each has the date of birth the platform's seed gives that Customer at the default seed, except Siobhán O'Connor's, which differs, so that a check asked for by hand on a seeded host gets an answer to read. A unit test of the platform's plan holds the three dates. The people are invented. |
| R37 | **Alerts and a suspicion record.** Accepted and landed 2026-12-16 ([account-monitoring.md](account-monitoring.md) §9.1). The history of a seeded account has no bank receipt detail, so no monitoring rule finds anything in it. As the last step of the platform side, on approved Customers of the Custodial accounts that the review does not make due and that are not the restricted one, those with no other part of the seed first and as far as the scale has them: an alert by hand raised by the Customer's Adviser with the note `Sample data: an invented observation.` and closed by the demo TenantAdmin as `Unexplained`, which makes the record due with a reason of the kind `MonitoringAlert`, with a suspicion record of that Customer opened by the demo TenantAdmin with the grounds `Sample data: an invented suspicion.`, naming that alert and decided as `Reported` with the reference `SAMPLE-0001`; a second alert by hand left open; and a third closed as `Explained`. An alert of the rule `NewPayee` is written through the Domain type for the first seeded withdrawal whose bank account was verified, with the days of that withdrawal, and left open. The seed then sets the `checkedThrough` of the demo Tenant to the time it ends, so that the first run of the job raises nothing for what the seed wrote. Every note and reference says that it is invented (roadmap P12). |
| R38 | **Ends of a business relationship.** Accepted 2026-12-16, landed 2026-12-17 ([due-diligence-file-and-register.md](due-diligence-file-and-register.md) §9.1). After the companies and the trusts, the demo TenantAdmin states through the command the end of the business relationship of the first Customer of the rich seed, by email, who holds no open account, with the seed's day and the note `Sample data: an invented end of a relationship.`, and the end of the second, which the demo TenantAdmin withdraws with the note `Sample data: an invented withdrawal.`. Every active Customer of the seed holds an External account, so at every scale the two are the Disabled Customers of R12. The seed makes no due diligence file. |
| R39 | **Fact finds and risk profile assessments.** Accepted and landed 2026-12-23 ([adviser-portal-advice.md](../adviser-portal/adviser-portal-advice.md), S1). As a step of the platform side on a full run, the Customers of the Custodial accounts of R19 get a fact find and a risk profile assessment, written by their Adviser through the commands of the two features, from invented facts. Every such Customer but two has a complete fact find with three to six lines in NZD, savings per year and one to three goals; one has a fact find with the goals missing, and one has none. Every such Customer but three has one assessment on the starting questionnaire with the worked-out profile set; one has two assessments, the later one set lower with a reason; one has an assessment that sets a profile above its ceiling with a reason; and one has an assessment that is withdrawn and no other. A top-up run writes none of it (R4). `TestSeed` and the demo seed do not change. |
| R40 | **Advice records and advice links.** Accepted and landed 2026-12-23 ([adviser-portal-advice-records.md](../adviser-portal/adviser-portal-advice-records.md), S2). After the step of R39, on a full run, some of those Customers get advice records, written and given by their Adviser through the commands of the feature, with invented texts: one record that was given and accepted, whose recommendation has the profile match `Named` and is for the account that follows that portfolio, with the assignment of that account linked to it, so that it reads `Follows`; one record in preparation with a departure and no reason yet; one that was given with a departure and its reason, with no decision; one that was given and is replaced by a later given record that says `Keep`; one that was given and withdrawn; and one assignment with a note and no recommendation. Every other seeded assignment has no advice link, and every seeded Tenant has the advice setting off. A top-up run writes none of it (R4). `TestSeed` and the demo seed do not change. Since [advice-document.md](advice-document.md) (R39; accepted and landed 2026-12-23) each give of the seed stores its event, so on a new demo database the `worker` makes an advice document for each given record when it first runs; the seed itself writes no document, and a database it has already run on is not touched. With [goal-projections.md](goal-projections.md) (R40; accepted and landed 2026-12-23) two of these records carry a goal projection: the one given with a departure and its reason, and the one in preparation. Both are of the second Customer of R39, whose fact find names goals at every scale. |
| R41 | **A review of advice.** Accepted and landed 2026-12-24 ([advice-review.md](advice-review.md) R49). After the step of R40, on a full run, the two Customers of that step who have a given record in force get a review state, written by their Adviser through the commands of the feature. The second Customer of the Custodial accounts, whose record was given with a departure: the Adviser saves the fact find again with one line more, which starts version 2, and has the Customer checked, which raises `FactFindChanged` about that record; the reason stays open. The third Customer, whose first record is replaced by one that says `Keep`: the Adviser raises a reason by hand, with the note `Sample data: an invented reason.`, and closes it with a no-new-advice decision, with the note `Sample data: an invented review.`; it keeps no fact find, since that Customer has none. The first Customer, whose one record was withdrawn, gets nothing. A top-up run writes none of it (R4). `TestSeed` and the demo seed do not change; every seeded Tenant has the starting settings of the script. |
| R42 | **Disclosure.** Accepted and landed 2026-12-24 ([adviser-portal-disclosure.md](../adviser-portal/adviser-portal-disclosure.md), S1). After the step of R41, on a full run, the firm of the seed gets its disclosure, written through the commands of the feature by the person who writes it in the product, with invented texts that say so. The SystemAdmin of R30 writes version 1 of the disclosure statement of tenant `demo`, with a text in every section but `Reliability`. The demo TenantAdmin writes version 1 of the adviser statement of every Adviser of the firm. The Adviser of the second Customer of the Custodial accounts of R19 records two lines, one with the first stage and their own statement, which the Customer acknowledged, and one with the second stage. The Adviser of the first Customer records a line and withdraws it, with the note `Sample data: recorded under the wrong customer.` The SystemAdmin writes version 2, which changes `Fees` materially. The Adviser of the third Customer records one line with every section of version 2 that has a text and their own statement. So the first Customer reads `NotGiven`, the second `Changed` for `Fees`, and the third `Complete` for both stages. Every line is of the run day, by the day in New Zealand (advice-disclosure R18, R29), so the advice records of R40, which were given before it, keep `Incomplete`. Every seeded Tenant keeps the disclosure setting off. A top-up run writes none of it (R4). `TestSeed` and the demo seed do not change. |
| R43 | **A managed fund.** Accepted and landed 2026-12-27 ([adviser-portal-managed-funds.md](../adviser-portal/adviser-portal-managed-funds.md), S2, which owns the detail). On a full run, after the step of R42, the firm of the seed gets `Example Balanced Fund` in NZD, started on the first weekday on or after `D − 120`: its bank accounts and its accounts at the custodian in NZD and USD, a firm bank account, its fund accounts with a history of a conversion and trades, its unit `EXBF`, a management fee rate of 1.00%, and twenty-six Custodial accounts of its own, twenty-five of which hold units by a dealt application and one of which holds none (six and five until R44). The runs of R30 value and price it for every day. After them the commands write the work in progress: a pending settings row and a pending rate, two expenses, and four instructions. No price is left held. A top-up run writes none of it. |
| R44 | **The tax, a pricing error, the fund update and the limits of that fund.** Accepted and landed 2027-01-02 ([rich-seed-fund-tax.md](rich-seed-fund-tax.md), which owns the detail). On a full run the fund of R43 gets twenty unit holders more, each a Customer of its own with an approved due diligence record; fund tax settings in effect from its start day, its IRD number, and the tax details and investor rate notices of its unit holders; and a target investment mix with ranges. The runs of R30 then store its fund incomes, attributions, limit checks and measured breaches, and work out and apply at least one fund tax quarter, whose payment is left due. After the work in progress of R43 the commands write its fund update settings, one Inland Revenue file, the assessment of a breach, a recorded breach, a pricing error that two people approve, and the request of four reports. No price and no quarter is left held. A top-up run writes none of it. |
| R31 | **One automatic report and one schedule.** Accepted 2026-12-08, landed 2026-12-09 ([report-batches.md](report-batches.md) R36). After the Custodial accounts of R19 exist, the seed turns `customer-statement` on as an automatic report for the Customer of the first of them, and stores one schedule of the Customer Statement for every Customer, with `LastQuarter`, on the 3rd at 09:00 UTC, active, both as the demo TenantAdmin through the commands. No other Customer has a report turned on, so each quarter makes one statement. A database the seed has already run on gets neither. The seed also turns `customer-trade-confirmation` on for that Customer, so the orders it places by hand on that account (R19) are confirmed when the worker fills them ([trade-confirmation.md](trade-confirmation.md) R35; accepted 2026-12-09, landed 2026-12-09). |
| R32 | **Due diligence records.** Accepted and landed 2026-12-14 ([due-diligence-decision.md](due-diligence-decision.md) §9.1). Before the Custodial accounts of R19 and the firm work, the Customer of each of those accounts gets a record through the commands: the Customer's Adviser writes it with invented particulars, records an invented passport and a verification of it, and submits; the demo TenantAdmin approves it with a rating, mostly `Low`, some `Medium`, one `High`. The Customer rated `High` is prepared and approved at the enhanced level ([due-diligence-enhanced.md](due-diligence-enhanced.md) §9.1; landed 2026-12-14): the circumstance `AssessedRisk` with an invented reason, the source of wealth and the source of funds stated and both examined, a sale agreement and a bank statement, a verification of the address and one of both sources, and the approval at `Enhanced`. Two of them then have a change: one in preparation, one submitted; the submitted one is the Customer rated `High`, whose change keeps the enhanced part, moves the address and verifies the new one from a bill. The active Customers without a Custodial account get, in this order and as far as the scale has such Customers, no record, a record in preparation with the purpose missing, a ready one, a submitted one, a declined one, and one at the enhanced level whose address is verified and whose sources are not, so that it is not ready. After the work in progress of R24 and R25, the second demo TenantAdmin restricts one approved Customer and restricts and lifts another. On a host whose upload of copies is on, each document gets one copy, a picture that says it is a sample. Screening ([due-diligence-screening.md](due-diligence-screening.md) §9.1; accepted 2026-12-14, landed 2026-12-15): no worker answers during a seed, so before each approval the demo TenantAdmin records an own search of the Customer party with the text `Sample data: an invented search of invented lists.` and no hit. The fourth Customer of the Custodial accounts gets an own search that finds an invented namesake as a politically exposed person, which the demo TenantAdmin marks as a match; the Customer's Adviser then prepares a change at the enhanced level with the circumstance `PoliticallyExposedPerson`, and the demo TenantAdmin approves it with the rating `Medium`. The restriction of the first Customer is set by a match on a sanctions list: the demo TenantAdmin records an own search that finds an invented namesake on a sample sanctions list, and the second demo TenantAdmin marks it as a match. The active Customers without a Custodial account get, after the six states above and as far as the scale has such Customers, three submitted records whose own search found an invented namesake: one hit left `Open`, one proposed as not a match by the demo TenantAdmin, and one that the two demo TenantAdmins made `NotAMatch`, approved after it. Every person, list and entry is invented. Identity checks ([due-diligence-identity-checks.md](due-diligence-identity-checks.md) §9.1; accepted 2026-12-16, landed 2026-12-16): no worker answers during a seed, so the seed writes its answered checks straight through the Domain types, each asked for by the Customer's Adviser, with the reference `SAMPLE-` and a number, sources whose names start with `Sample` and the consent `Sample data: an invented consent.`. The first Customer of the Custodial accounts that is neither a change nor a review answer that waits is verified by an electronic verification that rests on an answered check, with a link by `FirstPayment` that is open: the history of a seeded account has no bank receipt detail, so nothing completes it. After the hits, as far as the scale has such Customers, three records the Customer's Adviser wrote complete: one in preparation with an answered check whose two results match and no verification; one with a check whose date of birth did not match and a second that waits; and one ready, verified by an electronic verification that rests on a check, with a link by `Biometric` that is complete. The scale 1 reaches the first of the three. |

---

## 5. Domain

No new types. The seed uses the existing commands and factories.

---

## 6. Database

| Table | Change | Index / FK |
| --- | --- | --- |
| — | none | Relies on the existing unique indexes the commands and `TestSeed` already rely on |

Script: **none**. The seed is not a schema script.

---

## 7. Application use cases

None new. The platform side is Infrastructure code called from the `webapi` entry point, like the demo seed. It sends existing commands through the application pipeline with a current user set to the person each step names (R24). The simulator side is code in the simulator host that writes through the same code paths as its control routes.

---

## 8. API

None. No route, no policy.

### 8.1 Running it

From the Aspire dashboard: start `simulator-seed-rich`, wait for it to finish, then start `seed-rich`. Or from a shell, with the AppHost running:

```bash
aspire resource simulator-seed-rich start
aspire resource seed-rich start
```

Starting `seed-rich` again on a later day is the top-up run (R4): it brings the invented prices up to date, so that an order is accepted again ([market-data-on-demand.md](market-data-on-demand.md) §1.2).

Each resource is the host's own project with the argument `--seed-rich`, the same references and connection strings as the running host, and explicit start. Because each starts after the running hosts have applied their schema scripts, it does not race them.

---

## 9. Coverage

What the data is for: the page each part fills. Pages not listed are forms, which need only the people and Accounts.

| Page (Adviser Portal unless named) | Data |
| --- | --- |
| Dashboard; Customer Portal Dashboard | A year of stored valuations for Custodial accounts and the closed days of External accounts (R19–R22, R26, R30); External totals in six currencies |
| Customers, Advisers | 25 Customers, and twenty more who hold units of the seeded fund, each with an approved record (R44); 4 Advisers, two pages of Customers, disabled people (R9–R12); the state of each Customer's due diligence record, one approved at the enhanced level and one at that level not ready yet, and a restricted Customer (R32); the screening of each approved record, a match as a politically exposed person approved again at the enhanced level, the match on a sanctions list that restricts a Customer, and, at the full scale, hits left `Open`, proposed and decided (R32, R33); four Customers due for review, one with a reason a waiting submission answers and one with a reason closed by a no-update decision, and the match after the approval (R34); a trust approved at the enhanced level with its people and a Custodial account, a company approved with no RWT rate chosen, and a trust in preparation (R35); a verification from an identity check with a link by first payment that is open, and, as far as the scale has the Customers, an answered check, one that did not match with one that waits, and a link by Biometric that is complete (R32, R36); an alert by hand closed as not explained with its review reason and a suspicion record reported, one left open, one closed as explained, and an alert of the rule `NewPayee` (R37); an end of a business relationship in force with its keep-until day, and one withdrawn (R38) |
| Accounts, Account, Value on a day | Every account type and currency, a closed Account, edge amounts (R14, R17) |
| Transactions, Transaction | About 1,500 rows, reversals (R16, R18) |
| Portfolios, Rebalances, Orders, Trade settlements | Two portfolios that hold every Custodial account but the first, "Global equities" and "NZ income", each created with the description, the investment objective and the suited profiles of [portfolio-purpose.md](portfolio-purpose.md) §5.1 (accepted and landed 2026-12-23), where a suited profile that the firm's current list does not have is left out; rebalances left `Proposed`, one cancelled, one confirmed (its orders go to the simulated broker); on the first account an order placed by hand and one cancelled |
| Transfers (in-kind) | Requested, approved (sent by the worker), rejected, cancelled |
| Withdrawals | Requested, approved (paid or returned by the simulated bank), rejected, cancelled |
| Adjustments | Requested, approved by the second TenantAdmin, rejected, cancelled |
| Bank account checks | Pending, verified, rejected, removed |
| Migration batches | Draft, submitted, cancelled. The submitted batch fills a new, empty Custodial account with holdings only: a batch fills empty accounts only, and its cash would need matching bank receipts first |
| Corporate actions | Manual: announced, cancelled. From the simulator: announced, effective, cancelled (R27) |
| Bank receipts, Bank reconciliation | Unmatched lines, a duplicate, a recall, charges and interest (R27); one reconciliation run per client money account |
| Custody movements, Custodian reconciliation | Unmatched movements (R27); one reconciliation run per safekeeping account. The Custodian Reconciliation Report of a demo safekeeping account, asked for by a TenantAdmin, prints its newest run; a run made after the unmatched movements were read has their quantities in suspense, under "Breaks". The seed stores no schedule of it ([custodian-reconciliation-report.md](custodian-reconciliation-report.md) R20, §9.1; accepted 2026-12-11, landed 2026-12-11) |
| Interest rates, Interest runs; Fees, Advisory fee runs | Past schedules (R21); one manual run of each kind that stores the past days (R30), then the worker's daily runs |
| Account closure | A new, empty Custodial account closed with `RequestAccountClosure`, so a closure run exists; the other Custodial accounts hold open requests and rebalances |
| Period close, Ledger check, Ledger replay records | A closed period (R26), a clean ledger check (R23), replay records (R18) |
| Funds, the page of a fund, Unit dealing; Customer Portal, the page of an account with units; Back Office, the page of a fund | A fund with about four months of valuations and prices, twenty-five accounts that hold units (five until R44), a paid-out history, a fee and its accruals, two expenses, instructions dealt, waiting and cancelled, and one completed dealing settlement (R43; accepted and landed 2026-12-27) |
| Fund tax, Fund updates, Fund limits and the pricing errors of a fund; Customer Portal, the page of an account with units, as `rich-customer-02@localhost` | What each page reads is in [rich-seed-fund-tax.md](rich-seed-fund-tax.md) §9: twenty-five unit holders with their rates, an applied quarter with a payment that is due, a target mix with ranges, measured breaches and a recorded one, an approved pricing error, and no released fund update (R44; accepted and landed 2027-01-02) |
| Reports | Three reports requested, one schedule; one execution of each of four reports of a managed fund (R44); the Customer Statement turned on for the Customer of the first Custodial account, with one schedule of it for every Customer (R31), which makes one statement after each quarter; the Trade Confirmation turned on for the same Customer, which confirms each fill of the orders placed by hand there. The Funds Under Management Report, asked for by a TenantAdmin, shows the firm of the seed: a fold of its NZD accounts into USD, a row for each Adviser whose Customers have a Custodial account, and the days of the period; the seed stores no schedule of it ([funds-under-management-report.md](funds-under-management-report.md) R45; accepted 2026-12-10, landed 2026-12-10). The Fee Income Report shows the fee each stored day accrued, a fold, and a row for each Adviser and each Customer with a Custodial account. The seed bills and collects its whole year in the one advisory fee run of R30, on the day it is seeded, so a report of an earlier period shows nothing billed or collected in it; the worker's daily runs give later months their own charges. The seed stores no schedule of it ([fee-income-report.md](fee-income-report.md) R44, §9.1; accepted 2026-12-10, landed 2026-12-10) |
| Reports, Batches | The batches of that schedule, one per quarter once the worker runs it; none on the day of the seed |
| Customer, Reports tab | "Automatic reports": the Customer Statement on for the Customer of the first Custodial account, off for the others |
| Customer, Advice tab | Fact finds complete, with the goals missing and absent; risk profiles with a departure, above the ceiling and withdrawn (R39); advice records in preparation, given, accepted, replaced and withdrawn, and an account whose assignment follows advice (R40); an open advice review reason after a changed fact find, and a closed one with its no-new-advice decision (R41). Accepted and landed 2026-12-23, and R41 on 2026-12-24. Disclosure: a Customer with a withdrawn line only, one with a section that changed since, and one who was given everything (R42; accepted and landed 2026-12-24) |
| Customer Portal Accounts, Account, Reports, Profile | The same data, seen as `rich-customer-01@localhost` |

Tenant `demo2` keeps its sparse data for the empty states.

---

## 10. Tests

| Where | What |
| --- | --- |
| `tests/Application.UnitTests/Hosting/RichSeedArgumentTests.cs` | R1 for `webapi` |
| `tests/Application.UnitTests/RichSeeding/` | R6–R8 (generator, window, settings), R9–R13 (people plan), R14–R18 (External plan, with an independent walk of its balances), the price and rate walk, R26 (close date) |
| `tests/Application.FunctionalTests/RichSeed/RichSeedRunTests.cs` | R4: nothing of the seed runs when the marker exists |
| `tests/Application.FunctionalTests/RichSeed/RichSeedWholeRunTests.cs` | One run at a small scale, then the checks of the `*Checks` classes of the folder for R4–R31, and a second run that writes nothing; R31 is checked again after it |
| `tests/Simulator.Tests/Seeding/SimulatorRichSeedTests.cs` | R1, R27–R29 |
| [rich-seed-outside-development.md](rich-seed-outside-development.md) §10 | The rules that spec owns, and the whole run on a production-shaped database |
| [market-data-on-demand.md](market-data-on-demand.md) §10 | The top-up run of R4 and the row of the run day |

The platform side is tested in Application.FunctionalTests, not in Infrastructure.IntegrationTests: it sends the application commands through the full pipeline (validation, authorization, the current user, Identity), which only the functional host builds. Each test seeds the demo firm and `TestSeed` itself before the run, as webapi does on a Development start; no other functional test relies on that data (tenants R17). A whole run takes minutes, so the checks share one run.

---

## 11. Locked in this spec

No new ADR.

| Item | Lock |
| --- | --- |
| Callers | A developer, through `webapi --seed-rich` and `simulator --seed-rich`, from two explicit-start AppHost resources; the operator, with the same two commands on the VPS |
| Environment | Any (rich-seed-outside-development R1) |
| Tenant | `demo`; `demo2` untouched |
| Method | Commands wherever a command accepts the data; rows as `TestSeed` writes them for the past of Custodial accounts, past schedules, prices and rates |
| Determinism | Seed number and run day decide every choice |
| Once per database | The full run. A later run of the platform side is a top-up run: prices and rates only |
| Scripts / policy | None |

Still open, not this slice:

- Using the rich seed for the visitors' demo ([future-plans.md](../future-plans.md) §6): logins that may be published, and how it fits a nightly reset
- Hand-matched statement lines, which need the worker to have pulled the lines first
- A test that compares two runs on two fresh databases (R6). The determinism of the plans is tested; the rows of two whole runs are not compared
### Changes to other docs (made when this spec was accepted, 2026-12-02)

- [glossary.md](../glossary.md): the *Rich seed* and *Seed window* rows
- [features/README.md](README.md): the index row
- [future-plans.md](../future-plans.md) §6: the rich seed as a candidate data set for visitors
- [demo-tenant-seed.md](demo-tenant-seed.md) §2 Out: a pointer to this spec for people and ledger data in Development

---

## 12. History

What changed in this file after it was accepted. The text of each change is in git (`git log -p -- docs/features/rich-demo-seed.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-12-04 | [rich-seed-outside-development.md](rich-seed-outside-development.md) | Intro, §2 Out, §10, §11: the seed runs in any environment. R1: the checks. R2: removed. R4: the restore outside Development. R10: the password. R16: the price of a planned trade. R21: the schedules of the seed base. R22: removed. R30: the SystemAdmin of the runs |
| 2026-12-06 | [transaction-create-routes.md](transaction-create-routes.md) | R15: the entries of External accounts go through the create command of their family; the seeded rows do not change |
| 2026-12-07 | [market-data-on-demand.md](market-data-on-demand.md) | Intro, story 5, R4, §8.1, §10, §11: a run of the platform side on a seeded database is a top-up run |
| 2026-12-08 | [report-batches.md](report-batches.md) | R31: one automatic report and one schedule for every Customer. Accepted, not landed; §9 and §10 change with the code |
| 2026-12-09 | [trade-confirmation.md](trade-confirmation.md) | R31: a second automatic report, `customer-trade-confirmation`, for the same Customer. Accepted, not landed; §9 and §10 change with the code |
| 2026-12-10 | [funds-under-management-report.md](funds-under-management-report.md) | §9: what the Funds Under Management Report shows of the seed; no seed change and no schedule. Accepted, not landed |
| 2026-12-10 | [fee-income-report.md](fee-income-report.md) | §9: what the Fee Income Report shows of the seed; no seed change and no schedule. Accepted, not landed |
| 2026-12-11 | [custodian-reconciliation-report.md](custodian-reconciliation-report.md) | §9: what the Custodian Reconciliation Report shows of the seed; no seed change and no schedule. Accepted, not landed |
| 2026-12-14 | [due-diligence-decision.md](due-diligence-decision.md) | R4: the top-up run writes the due diligence records once. R19: the records come before the Custodial accounts. R32: the records, the changes and the restrictions. §9: the Customers page shows their state. With the code |
| 2026-12-14 | [due-diligence-enhanced.md](due-diligence-enhanced.md) | R4: the top-up run gives the Customer rated `High` an approval at the enhanced level, once. R32: that Customer is prepared and approved at the enhanced level, its submitted change keeps the level, and one more record at that level is not ready; each seeded document gets a copy. §9: the coverage. Landed |
| 2026-12-15 | [due-diligence-screening.md](due-diligence-screening.md) | R4: the top-up run gives each approved Customer of the seed an own search, once. R32: the own search before each approval, the match as a politically exposed person and its approval at the enhanced level, the match on a sanctions list that sets the restriction, and the three hits of the Customers without a Custodial account. R33: the simulator side's three invented entries. §9: what they show. Landed with the code |
| 2026-12-15 | [due-diligence-review.md](due-diligence-review.md) | R4: the top-up run writes the review reasons once. R34: four Customers due for review and the match. §9: what they show. Landed with the code |
| 2026-12-15 | [due-diligence-entities.md](due-diligence-entities.md) | R4: the top-up run writes the company and the trusts once. R35: a trust, a company and a trust in preparation. §9: what they show. Landed with the code |
| 2026-12-16 | [due-diligence-identity-checks.md](due-diligence-identity-checks.md) | R4: the top-up run writes the identity checks once. R32: the open link by first payment of a Customer with a Custodial account, and the three states of a check after the hits. R36: the simulator side's identity records. §9: what they show. Landed with the code |
| 2026-12-16 | [account-monitoring.md](account-monitoring.md) | R4: the top-up run writes the alerts and the suspicion record once. R37: the alerts by hand in their states, the alert of the rule `NewPayee`, the suspicion record and `checkedThrough`. §9: what they show. Landed with the code |
| 2026-12-17 | [due-diligence-file-and-register.md](due-diligence-file-and-register.md) | R4: the top-up run states the two ends of a business relationship once. R38: an end in force and one withdrawn, on the Customers with no open account, on the seed's day. §9: the coverage. Landed with the code |
| 2026-12-17 | [compliance-role.md](compliance-role.md) | R24: the ComplianceOfficer of the seed base does nothing in the seed, and each decision is the demo TenantAdmin's. Landed with the code |
| 2026-12-23 | [portfolio-purpose.md](portfolio-purpose.md) | R4: the top-up run states no purpose and writes no asset category. §9: the two portfolios are created with a purpose. Accepted, not landed |
| 2026-12-23 | [portfolio-purpose.md](portfolio-purpose.md) | The row above landed as written. No rule changed |
| 2026-12-23 | [adviser-portal-advice.md](../adviser-portal/adviser-portal-advice.md), [adviser-portal-advice-records.md](../adviser-portal/adviser-portal-advice-records.md) | New rules R39 and R40: fact finds and assessments, then advice records and advice links, on a full run. §9: the row of the tab Advice. Accepted, not landed |
| 2026-12-23 | [adviser-portal-advice.md](../adviser-portal/adviser-portal-advice.md) | R39 landed. No rule changed |
| 2026-12-23 | [adviser-portal-advice-records.md](../adviser-portal/adviser-portal-advice-records.md) | R40 landed, as a step after the portfolios are assigned (R25). R39: the later of the two assessments is set two steps lower. No rule changed |
| 2026-12-23 | [advice-document.md](advice-document.md) | R40: the given records of the seed get an advice document from the `worker` on a new database. No rule changed. Accepted, not landed |
| 2026-12-23 | [advice-document.md](advice-document.md) | Landed as written. No rule changed |
| 2026-12-23 | [goal-projections.md](goal-projections.md) | R40: two of its records carry a goal projection, and the record in preparation is of the second Customer, who has goals, and no longer of the third, who has no fact find. The records and their states are as they were. Accepted, not landed |
| 2026-12-23 | [goal-projections.md](goal-projections.md) | R40 landed. A projection is left out when the firm assumes no return for its risk profile, which only a Tenant with assumptions of its own can cause |
| 2026-12-24 | [advice-review.md](advice-review.md) | New rule R41: the review state of two Customers, on a full run. R39 stands for version 1 of a fact find: the second Customer has a version 2 with one line more. §9: the row of the tab Advice. Landed with the code |
| 2026-12-24 | [adviser-portal-disclosure.md](../adviser-portal/adviser-portal-disclosure.md) | New rule R42: the disclosure statement of the firm, the adviser statements and the disclosure lines of three Customers, on a full run. §9: the row of the tab Advice. Accepted, not landed |
| 2026-12-24 | [adviser-portal-disclosure.md](../adviser-portal/adviser-portal-disclosure.md) | R42 landed as written, and the row of §9 with it |
| 2026-12-24 | [advice-disclosure.md](advice-disclosure.md) | R42: the day of a disclosure line is the day in New Zealand, as the day of a version is |
| 2026-12-27 | [adviser-portal-managed-funds.md](../adviser-portal/adviser-portal-managed-funds.md) | New rule R43: a managed fund, on a full run. R26, R27, R30: the order of the runs and the close, and four standing accounts that stay empty. §9: its row. Accepted, landed 2026-12-27 |
| 2027-01-02 | [rich-seed-fund-tax.md](rich-seed-fund-tax.md) | New rule R44: the tax, a pricing error, the fund update and the limits of the seeded fund. R4: a top-up run writes none of it. R10 and R43: twenty Customers and twenty accounts more. R30: a valuation run for each quarter end of the fund. §9: the row of its pages, and the reports. Accepted and landed 2027-01-02 |
