---
title: Documentation
status: draft
language: en
created: 2026-09-05
updated: 2026-12-25
---

# MyWealthV2 documentation

This folder is the design source of truth for MyWealthV2.

To find a doc, start at [index.md](index.md): every doc, newest first, with its status and folder.

Write English only. Use the terms in [glossary.md](glossary.md). If a new word appears in a spec, add it to the glossary in the same change. Do not add a parallel Chinese draft tree or `v2draft/` pointers.

Coding and commit rules for agents belong in the repository-root `CLAUDE.md`, not here.

---

## Current work

**Open** (2026-12-24): none. No Feature Spec and no portal spec is accepted and not landed.

The work that is open at any time is the set of `accepted` specs that have not landed. This section names them and nothing else: a spec that lands leaves it in the same change. What is built is in [function-plan.md](function-plan.md) §3 and [features/README.md](features/README.md), and when each item landed is in the roadmap that planned it.

**Planned, not open**: the items and the candidates of the roadmaps (`note`) that have no spec. None may be built.

- Advice: AD11 to AD18 of [roadmaps/advice-roadmap.md](roadmaps/advice-roadmap.md).
- Customer due diligence: KY12, KY13 and KY16 of [roadmaps/kyc-roadmap.md](roadmaps/kyc-roadmap.md).
- A managed fund of the firm: the items MF1 to MF12 and the candidates MF13 to MF21 of [roadmaps/managed-fund-roadmap.md](roadmaps/managed-fund-roadmap.md). The answers of its §8 are not confirmed. Its first item, MF1, the fund and its accounts, has a spec in review (2026-12-25): [features/managed-funds.md](features/managed-funds.md), with [ADR 0023](adr/0023-accounts-of-a-managed-fund.md) (`proposed`). No other item has a spec.
- Large directions with no plan yet: [future-plans.md](future-plans.md) (`note`).

Phase numbers are no longer used ([function-plan.md](function-plan.md) §1). "Phase 1", "Phase 2" and "Phase 3" in older docs are names of past periods; their contracts stay accepted. Do not reopen them.

Write Feature Specs one slice at a time. Do not lock columns outside the spec that owns them.

### Working mode

1. **Discuss features** (high aspect first). Do not implement from a chat summary.
2. **Write docs** here: a section of `docs/future-plans.md` or a roadmap under `docs/roadmaps/` for a direction, then Feature Specs / ADR expansions. `draft` / `review` are not build contracts. `accepted` is.
3. **CLI writes tests** in the implementation repo from the accepted spec (red).
4. **Human writes most production code.** An agent implements a slice only when asked.

Table and port shape is locked in that slice’s Feature Spec, not in an ADR alone. An ADR is direction; reopen and expand it when the spec is written.

---

## Once, not twice

MyWealthV2 is a learning platform that should still look like the later product.

**Build the final infrastructure now** when both are true: a later function will use it, **and** keeping today’s design would force a change when that function opens. One caller, or no product UI yet, is not a reason to ship a throwaway.

**Wait** when later use is not decided, or the later shape is still open. Do not invent hosts, tables, or ports to look complete.

Examples from the platform foundation (2026-09). Shipped early (certain use + the alternative would have been rewritten):

- OpenIddict + hosted login on Aspire `identity` — a private `/auth/login`, or OpenIddict inside `webapi`, would be moved or deleted later
- Customer as a login principal — a person-without-identity model would be rewritten
- Full `UserStatus` plus `UserTokens` / `IEmailSender` — a boolean `IsEnabled` would be rewritten for invite
- `Money` in Domain with no balance column yet — the ledger must not invent a second amount type

Waited (use or shape was not locked then; each was built later from its own spec, or is still open):

- A second OIDC client and Customer Portal — the server shape is already final; registering the client is that slice
- A separate identity SQL database — a database split is not decided
- Account / cash / holdings / posting table shape — ports `IMarketData` / `IFxRate` are locked with instruments; other ledger tables wait for their spec
- Empty Journal / CashLedger / Accounts tables before that spec is `accepted`

Behaviour ships only from an accepted spec.

---

## Read in this order

1. This file — how docs work and what “current” means
2. [Glossary](glossary.md) — shared words
3. [Function plan](function-plan.md) — what is built, who uses it, what is locked, what is not built
4. The Feature Spec **or** portal spec for the slice being built
5. Then only if needed: architecture, domain model, database design, API design, ADRs

Implement **accepted** specs only. `draft`, `review` and `note` are not build contracts.

---

## What each kind of doc owns

| Doc | Owns | Does not own |
| --- | --- | --- |
| [function-plan.md](function-plan.md) | What is built, roles, locked decisions, what is not built, how work is planned | Field-level contracts |
| [deployment.md](deployment.md) | VPS topology, CD pipeline, secrets placement, rebuild runbook | Feature behaviour; build contracts for the code changes it lists |
| [smoke-test.md](smoke-test.md) | Smoke test cases, smoke tenant data, test project, smoke secrets | Business rules the functional tests prove |
| [future-plans.md](future-plans.md) | Reminder list of large future directions that are not built (`note`). A direction that lands leaves it | Any build contract, priority or backlog |
| [custodial-roadmap.md](roadmaps/custodial-roadmap.md) | Plan for making Custodial accounts flow-driven, and the simulator of outside parties (`note`) | Any build contract; field-level shapes |
| [valuation-roadmap.md](roadmaps/valuation-roadmap.md) | Plan for historical valuation, step 3 of the business roadmap in function-plan §8 (`note`) | Any build contract; field-level shapes |
| [fif-roadmap.md](roadmaps/fif-roadmap.md) | Plan for the FIF tax report, step 6 of the business roadmap in function-plan §8 (`note`) | Any build contract; field-level shapes; any tax rate or threshold |
| [advisory-fee-roadmap.md](roadmaps/advisory-fee-roadmap.md) | Plan for the advisory fee, step 4 of the business roadmap in function-plan §8 (`note`). Its first item, AF1, has landed (2026-12-01): [features/advisory-fee-accrual.md](features/advisory-fee-accrual.md). Its second item, AF2, has landed (2026-12-02): [features/advisory-fee-collection.md](features/advisory-fee-collection.md). Its third item, AF3, has landed (2026-12-02): [features/advisory-fee-at-closure.md](features/advisory-fee-at-closure.md). Its fourth item, AF4, the pages, has three portal specs: [adviser-portal/adviser-portal-advisory-fees.md](adviser-portal/adviser-portal-advisory-fees.md), [customer-portal/customer-portal-advisory-fees.md](customer-portal/customer-portal-advisory-fees.md) and [backoffice/back-office-advisory-fees.md](backoffice/back-office-advisory-fees.md), all accepted and landed (2026-12-02) | Any build contract; field-level shapes; any tax rate |
| [performance-roadmap.md](roadmaps/performance-roadmap.md) | Plan for the performance report, step 5 of the business roadmap in function-plan §8: the time-weighted and the money-weighted return of an account and of a Customer, gross and net of the advisory fee, and the report (`note`). Four items. Its answers were confirmed on 2026-12-05. Its first item, PF1, is accepted and landed (2026-12-05): [features/account-performance.md](features/account-performance.md). Its second item, PF2, is accepted and landed (2026-12-05): [features/customer-performance.md](features/customer-performance.md). Its third item, PF3, is accepted and landed (2026-12-06): [features/performance-report.md](features/performance-report.md). Its fourth item, PF4, the pages, has two portal specs, both accepted and landed (2026-12-06): [adviser-portal/adviser-portal-performance.md](adviser-portal/adviser-portal-performance.md) and [customer-portal/customer-portal-performance.md](customer-portal/customer-portal-performance.md) | Any build contract; field-level shapes; any method as a rule |
| [ledger-replay-roadmap.md](roadmaps/ledger-replay-roadmap.md) | Plan for ledger replay, backdated entries, reverse in any order, period close and the past of Custodial accounts (`note`). Its first item, LR1, has landed: [features/ledger-check.md](features/ledger-check.md). Its second, LR2, has landed: [features/ledger-replay.md](features/ledger-replay.md), with [ADR 0022](adr/0022-derived-cost-restated-in-place.md). Its third, LR3, has landed: [features/backdated-entries.md](features/backdated-entries.md). Its fourth, LR4, has landed: [features/reverse-in-any-order.md](features/reverse-in-any-order.md). Its fifth, LR5, has landed: [features/cost-on-a-past-day.md](features/cost-on-a-past-day.md). Its sixth, LR6, has landed: [features/period-close.md](features/period-close.md). Its seventh, LR7, has landed for its first half, a flow that books on its outside date: [features/outside-date-booking.md](features/outside-date-booking.md). Its §10 lists what is left after LR7: the follow-ups on the server and the portal pages. Step 1 of its §10.3, the Adviser Portal pages of period close, has landed: [adviser-portal/adviser-portal-period-close.md](adviser-portal/adviser-portal-period-close.md). Step 2, the Back Office pages of the ledger check and the ledger repair, has landed: [backoffice/back-office-ledger.md](backoffice/back-office-ledger.md). Step 3, the valuation of a day with its cost in the Adviser Portal and the Customer Portal, has landed: [adviser-portal/adviser-portal-valuation-of-a-day.md](adviser-portal/adviser-portal-valuation-of-a-day.md). Step 4, a Transaction booked on its outside date and interest through the last final day in the Adviser Portal and the Customer Portal, has landed: [adviser-portal/adviser-portal-outside-date.md](adviser-portal/adviser-portal-outside-date.md). Step 5, the two follow-ups that period close was opened for, has two specs: [features/closed-day-valuations.md](features/closed-day-valuations.md) (stored valuations of External accounts for closed days, with a floor on a reopening), accepted and landed (2026-11-30), and [features/closed-tax-year.md](features/closed-tax-year.md) (a closed tax year marked on the tax year read and on the two tax reports), accepted and landed (2026-11-30). Step 6, the ledger check and the ledger replay records for a TenantAdmin, has two specs: [features/tenant-admin-ledger-reads.md](features/tenant-admin-ledger-reads.md) for the reads, accepted and landed (2026-12-01), and [adviser-portal/adviser-portal-ledger-check.md](adviser-portal/adviser-portal-ledger-check.md) for the pages, accepted and landed (2026-12-01). Step 7, the two follow-ups of period close that were left, has two specs: [features/closed-day-market-data.md](features/closed-day-market-data.md) (a closed day reads the prices and the rates it was closed with) and [features/broken-trade-retry.md](features/broken-trade-retry.md) (a TenantAdmin has a broken trade that was held for a closed period tried again after a reopening), both accepted and landed (2026-12-01). Step 8, the page work that the two specs of step 5 left, has two portal specs: [adviser-portal/adviser-portal-closed-day-valuations.md](adviser-portal/adviser-portal-closed-day-valuations.md) (the chart and the stored day of an External account, and the stored-through date on the Period close page), accepted and landed (2026-12-01), and [adviser-portal/adviser-portal-closed-tax-year.md](adviser-portal/adviser-portal-closed-tax-year.md) (a closed tax year marked in the report forms), accepted and landed (2026-12-01). Nothing else in §10 is opened | Any build contract; field-level shapes |
| [adviser-portal-interface-roadmap.md](roadmaps/adviser-portal-interface-roadmap.md) | Plan for the redesign of the Adviser Portal interface: the visual language, the nav in groups, the Dashboard, the accounts list and Place order, with the fold of the net-worth breakdowns as its one server item (`note`). Its first item, UI1, is accepted and landed (2026-12-03): [adviser-portal/adviser-portal-visual-language.md](adviser-portal/adviser-portal-visual-language.md). UI2 is accepted and landed (2026-12-03): [adviser-portal/adviser-portal-nav-groups.md](adviser-portal/adviser-portal-nav-groups.md). UI3 is accepted and landed (2026-12-03): [adviser-portal/adviser-portal-dashboard-work-first.md](adviser-portal/adviser-portal-dashboard-work-first.md). UI4, the one server item, is accepted and landed (2026-12-03): [features/net-worth-breakdown-fold.md](features/net-worth-breakdown-fold.md). UI5 is accepted and landed (2026-12-03): [adviser-portal/adviser-portal-dashboard-net-worth-parts.md](adviser-portal/adviser-portal-dashboard-net-worth-parts.md). UI6 has two specs, both accepted and landed (2026-12-03): the server part, [features/accounts-list-filters.md](features/accounts-list-filters.md), and the page, [adviser-portal/adviser-portal-accounts-list.md](adviser-portal/adviser-portal-accounts-list.md). UI7 is accepted and landed (2026-12-03): [adviser-portal/adviser-portal-place-order.md](adviser-portal/adviser-portal-place-order.md). UI8, the page pass, is accepted and landed (2026-12-03): [adviser-portal/adviser-portal-page-pass.md](adviser-portal/adviser-portal-page-pass.md). UI10, the control widths, an item added on 2026-12-04, is accepted and landed (2026-12-04): [adviser-portal/adviser-portal-control-widths.md](adviser-portal/adviser-portal-control-widths.md). UI11, the page structure, a second item added on 2026-12-04, is accepted and landed (2026-12-04): [adviser-portal/adviser-portal-page-structure.md](adviser-portal/adviser-portal-page-structure.md), with rule R18 of [features/reports.md](features/reports.md) as its one server change. UI9, the look of the Customer Portal, is accepted and landed (2026-12-05): [customer-portal/customer-portal-look.md](customer-portal/customer-portal-look.md). Its §10 holds values and layouts from the mockups, to be checked and then moved into the specs. UI12, the chart look, an item added on 2026-12-05, is accepted and landed (2026-12-05): [adviser-portal/adviser-portal-chart-look.md](adviser-portal/adviser-portal-chart-look.md) | Any build contract; field-level shapes; any colour or measure as a rule |
| [transaction-create-routes-roadmap.md](roadmaps/transaction-create-routes-roadmap.md) | Plan for the type-specific create routes (function-plan §5 item 12; it was item 4 of future-plans): moving the 13 types of `POST /transactions` to their own create routes, in seven items, with an estimate of the size of each (`note`). Every point of its §7 was confirmed on 2026-12-06. Its Feature Spec is [features/transaction-create-routes.md](features/transaction-create-routes.md), accepted and landed (2026-12-06): every item has landed and `POST /transactions` is removed | Any build contract; field-level shapes; any route name as a rule |
| [reports-roadmap.md](roadmaps/reports-roadmap.md) | Plan for the next reports of the catalog (future-plans §10, "content-type reports"): the Customer statement, the trade confirmation, the reports of the firm (funds under management and their movement, fee income, the custodian reconciliation), and the three changes to the report pipeline they need: a period in a schedule, one instruction for every Customer, the event trigger (`note`). Seven items in an order and five candidates. Its first item, RP1, a period in a report schedule, landed 2026-12-08: [features/report-schedule-period.md](features/report-schedule-period.md), which confirmed Q1 of its §8. Its second item, RP2, the Customer statement, landed 2026-12-08: [features/customer-statement.md](features/customer-statement.md), which confirmed Q2 to Q5. Its third item, RP3, a statement for every Customer, landed on 2026-12-09: [features/report-batches.md](features/report-batches.md), which confirmed Q6 and wrote its principle P11 as rules. Its fourth item, RP4, the trade confirmation, landed on 2026-12-09: [features/trade-confirmation.md](features/trade-confirmation.md), which confirmed Q8 and Q9. Its fifth item, RP5, funds under management and their movement, was accepted and landed on 2026-12-10: [features/funds-under-management-report.md](features/funds-under-management-report.md), which confirmed Q10 and Q11. Its sixth item, RP6, fee income, was accepted and landed on 2026-12-10: [features/fee-income-report.md](features/fee-income-report.md), which confirmed Q10 and Q11 for its report. Its seventh item, RP7, the Custodian Reconciliation Report, was accepted and landed on 2026-12-11: [features/custodian-reconciliation-report.md](features/custodian-reconciliation-report.md); it answers the two points of RP7 and no question of §8. No other answer of §8 is confirmed. Every item of the order has landed; what is left is the discussion of the follow-ups F1 to F6, the candidates RP8 to RP12 and the open questions of §8 | Any build contract; field-level shapes; any rule of a regulation |
| [kyc-roadmap.md](roadmaps/kyc-roadmap.md) | Plan for customer due diligence, the row "KYC / AML" of function-plan §7: the due diligence record of a Customer and its particulars, the evidence of identity, the decision of a second person with a risk rating and the gate on Custodial accounts, enhanced due diligence, screening, ongoing review, companies and trusts, electronic identity verification, account monitoring, and the file and the register (`note`). Eleven items in an order and five candidates. Its summary of the law was checked against the Act and its regulations on 2026-12-12, and the answers of its §8 were confirmed on 2026-12-12, every one as recommended. Its first item, KY1, the due diligence record and a person's particulars, was accepted and landed on 2026-12-12: [features/due-diligence-records.md](features/due-diligence-records.md), which writes Q2, Q3 and Q15 of its §8 as rules. Its second item, KY2, evidence of identity, was accepted on 2026-12-13 and landed on 2026-12-14: [features/due-diligence-evidence.md](features/due-diligence-evidence.md), which writes Q7, Q8 and Q16 of its §8 as rules, and Q9 for a document. Its third item, KY3, the decision and the gate, was accepted and landed on 2026-12-14: [features/due-diligence-decision.md](features/due-diligence-decision.md), which writes Q4, Q5, Q6 and Q11 of its §8 as rules and refines Q4. Its fourth item, KY4, the pages, has two portal specs: [adviser-portal/adviser-portal-due-diligence.md](adviser-portal/adviser-portal-due-diligence.md), accepted and landed on 2026-12-14, with three small server changes in its "Server part", which writes Q13 as rules for the staff; and [customer-portal/customer-portal-due-diligence.md](customer-portal/customer-portal-due-diligence.md), accepted and landed on 2026-12-14, with none, which writes Q13 as rules for the Customer. Its fifth item, KY5, enhanced due diligence, was accepted and landed on 2026-12-14: [features/due-diligence-enhanced.md](features/due-diligence-enhanced.md), which writes Q6 as rules for the senior person. Its sixth item, KY6, screening for politically exposed persons and sanctions, was accepted on 2026-12-14 and landed on 2026-12-15: [features/due-diligence-screening.md](features/due-diligence-screening.md), which writes Q10 as rules, and Q9 for a hit. Its seventh item, KY7, ongoing due diligence, was accepted and landed on 2026-12-15: [features/due-diligence-review.md](features/due-diligence-review.md), which writes Q12 as rules. Its eighth item, KY8, companies, trusts and the people behind them, was accepted and landed on 2026-12-15: [features/due-diligence-entities.md](features/due-diligence-entities.md), which writes the rest of Q3 as rules. Its ninth item, KY9, electronic identity verification, was accepted and landed on 2026-12-16: [features/due-diligence-identity-checks.md](features/due-diligence-identity-checks.md), which answers the five points of the item and writes Q9 as rules for an identity check. KY10, account monitoring, was accepted and landed on 2026-12-16: [features/account-monitoring.md](features/account-monitoring.md); its twenty-six points were confirmed as recommended. It writes Q17 as rules and Q9 for an alert and a suspicion record. KY11, the file and the register, was accepted on 2026-12-16 and landed on 2026-12-17: [features/due-diligence-file-and-register.md](features/due-diligence-file-and-register.md); its twenty-four points were confirmed as recommended. It writes Q14 as rules, as far as a day is shown and nothing is removed, and Q9 for a file and the register. Every item of the order has a spec. Candidate KY15, a compliance role, was accepted and landed on 2026-12-17: [features/compliance-role.md](features/compliance-role.md); nineteen of its twenty points were confirmed as recommended and point 17 was decided otherwise. It confirms Q23 and Q24 of its §8.1 and writes Q6 and Q9 as rules for the role. Candidate KY14, due diligence done by someone else, was accepted and landed on 2026-12-17: [features/due-diligence-reliance.md](features/due-diligence-reliance.md); its twenty-three points were confirmed as recommended. It confirms Q22 of its §8.1 and writes Q9 as rules for a reliance file. The candidates KY12, KY13 and KY16 have none. Its §9.2 lists the nine Adviser Portal specs for the pages of KY5 to KY11, KY14 and KY15, all accepted and landed by 2026-12-18; the Back Office pages of the settings landed on 2026-12-18 too ([backoffice/back-office-due-diligence.md](backoffice/back-office-due-diligence.md)) | Any build contract; field-level shapes; any rule of the law |
| [advice-roadmap.md](roadmaps/advice-roadmap.md) | Plan for advice, the row "Advice documents / SoA" of function-plan §7: the fact find of a Customer, the risk profile from the firm's questionnaire, what a model portfolio is for, the advice record with its recommendations and the mark of a mismatch, an assignment that follows advice, disclosure, the advice document, the projection of a goal and the review of advice (`note`). Ten items in an order and eight candidates. Its summary of the rules was read on 2026-12-22 from the code of conduct, the regulations, the regulator's guidance and, after its first version, the Financial Markets Conduct Act 2013. The answers of its §8 were confirmed on 2026-12-22, every one as recommended. Its first item, AD1, the fact find, was accepted and landed on 2026-12-22: [features/fact-finds.md](features/fact-finds.md), which writes Q4, Q10, Q11, Q13, Q15 and Q16 of its §8 as rules for a fact find, and was accepted without the Act (its point 1). Its second item, AD2, the risk profile, was accepted and landed on 2026-12-22: [features/risk-profiles.md](features/risk-profiles.md), which writes Q6 and Q7 of its §8 as rules, each with one refinement, the rest of Q16, and Q4, Q11 and Q15 for a risk profile. Its third item, AD3, what a portfolio is for, was accepted and landed on 2026-12-23: [features/portfolio-purpose.md](features/portfolio-purpose.md), which answers the four points of the item, refines it in two places and writes no answer of its §8. Its fourth item, AD4, the advice record, was accepted and landed on 2026-12-23: [features/advice-records.md](features/advice-records.md), which writes Q1, Q2, Q3, Q5, Q12, Q14 and Q17 of its §8 as rules, the rest of Q13, and Q4, Q11 and Q15 for an advice record, settles the point of its §8.1 that was left to it, and refines Q4, Q5, P2 and P8. Its fifth item, AD5, an assignment that follows advice, was accepted and landed on 2026-12-23: [features/advice-assignments.md](features/advice-assignments.md), which writes Q8 and Q19 of its §8 as rules and refines Q8. Its sixth item, AD6, the pages, has four portal specs, accepted and landed on 2026-12-23, two for the Adviser Portal, one for the Customer Portal and one for the Back Office. Its seventh item, AD7, disclosure, was accepted and landed on 2026-12-23: [features/advice-disclosure.md](features/advice-disclosure.md), which writes Q4, Q6 and Q11 of its §8 as rules for disclosure, adds the acknowledgement that its §8.1 names, and refines the item in four places. Its eighth item, AD8, the advice document, was accepted and landed on 2026-12-23: [features/advice-document.md](features/advice-document.md), which writes Q18 of its §8 as rules and refines the plan in three places. Its ninth item, AD9, the projection of a goal, was accepted and landed on 2026-12-23: [features/goal-projections.md](features/goal-projections.md), which writes Q9 of its §8 and its principle P7 as rules and refines the plan in three places. Its tenth and last item, AD10, the review of advice, was accepted and landed on 2026-12-24: [features/advice-review.md](features/advice-review.md), which answers the three points of the item, writes Q5 of its §8 as a rule for a no-new-advice decision and refines the item in three places. Every item of the order is built; the candidates have no spec. The pages of AD7 have three portal specs in `review` (2026-12-24), for the Back Office, the Adviser Portal and the Customer Portal | Any build contract; field-level shapes; any rule of law |
| [managed-fund-roadmap.md](roadmaps/managed-fund-roadmap.md) | Plan for a managed fund of the firm, the row of that name of function-plan §7 and future-plans §15: a fund that owns accounts of its own, the net asset value of a day, the unit with its register and its price, applications and redemptions at a price not yet known, the management fee inside the price, pricing errors and their compensation, the income of the fund by the day, the tax of each unit holder at that person's rate, the statement of a tax year, the fund update and the limits of a fund (`note`). Twelve items in an order and nine candidates. Its summary of the rules was read on 2026-12-25 from the Income Tax Act 2007, the Tax Administration Act 1994, the Financial Markets Conduct Act 2013 and its Regulations, and guidance of Inland Revenue and the regulator, each in part; its §11.1 lists what was not read. The answers of its §8 are not confirmed. Its first item, MF1, the fund and its accounts, has a spec in review (2026-12-25): [features/managed-funds.md](features/managed-funds.md), with [ADR 0023](adr/0023-accounts-of-a-managed-fund.md) (`proposed`). No other item has a spec | Any build contract; field-level shapes; any rule of law, rate or threshold |
| [glossary.md](glossary.md) | Names | Design arguments |
| [architecture.md](architecture.md) | Host, layers, ports, cross-cutting | Per-slice commands |
| [domain-model.md](domain-model.md) | Accepted aggregates and invariants | Unlocked future shapes |
| [database-design.md](database-design.md) | Accepted tables | Scripts themselves (`database/schema/`) |
| [api-design.md](api-design.md) | HTTP conventions and the resource catalog | Full request/response per action |
| [features/](features/README.md) | One vertical slice: commands, rules, endpoints, tests | Other slices’ APIs |
| [adr/](adr/README.md) | A decision that must not be re-litigated in place | Feature scope |
| [adviser-portal/](adviser-portal/) | Adviser Portal scope, UI conventions, page construction notes | Backend handlers |
| [customer-portal/](customer-portal/) | Customer Portal scope and page contract (accepted) | Backend handlers |
| [backoffice/](backoffice/README.md) | Back Office host, routes and page contracts for SystemAdmin | Backend handlers |

Schema truth is the versioned SQL under `database/schema/`, applied by the schema applicator. Do not treat `EnsureCreated` / `EnsureDeleted` as the normal boot path.

---

## Status values

Use the same `status` on every doc front matter:

| Status | Meaning |
| --- | --- |
| `draft` | In progress. Not implementable. |
| `review` | Ready for feedback. |
| `accepted` | Agreed. Implementation follows this. |
| `deprecated` | Superseded. Leave in place and link to the replacement. |
| `note` | Discussion only. Not a slice contract. |

---

## Current design, not history

A doc states the design as it is today. A reader must not have to merge a body with later sections to know what a rule is. History lives in git.

- **Edit in place.** When a slice changes a rule that another doc owns, change that doc's body, in the change that sets the slice's spec to `accepted`. Do not append an "Amendment" section.
- **Ids stay.** Rule ids (`R12`, `D17`) and section numbers do not move, because other docs cite them. An id is not reused. A rule that is gone keeps its row: `Removed 2026-11-25 (adjustment-review R15).`
- **The slice names what it changed.** A Feature Spec that changes other docs lists them with the rules it touched ("Changes to other docs"). While the spec is `draft` or `review` that list is the plan; the other docs change when it is accepted. A reviewer reads the git diff.
- **History table.** A doc that other slices change ends with a `History` section: one row per change, with the date, the spec that caused it and the rules touched. The row does not repeat the rule.
- **When a slice lands.** Its spec loses the suggested commits. Its test section shrinks to where the tests live; the tests are the executable form of the rules. "Locked in this spec" keeps the decisions still in force and what is still open. The root `README.md` is not part of a landing: it is a short summary, and it changes only when the user asks for it.
- **ADRs are the exception.** An ADR records a decision at a date. A later decision that changes it is a dated amendment at the end of that ADR, or a new ADR; the body is not rewritten.
- **Folding.** Every other doc was folded on 2026-11-26. Folding is a docs refactor: it changes no rule, and a disagreement with the code found on the way is reported, not fixed. The tag `docs-pre-consolidation` is the last commit of the amendment form.

Examples: [features/custody-modes.md](features/custody-modes.md) for a Feature Spec, [adviser-portal/adviser-portal-dashboard.md](adviser-portal/adviser-portal-dashboard.md) for a page contract, where each change is a section named after its topic.

---

## Conventions

- Prefer one concrete decision over a list of options. Rejected options go in an ADR.
- Keep a mermaid diagram in the one doc that owns the concept. Do not copy the same ER diagram across files.
- When code and an accepted doc disagree, change the code or the doc in the same change.
- Feature Spec **In** scope is only what that slice ships. Words of a later function may appear as out-of-scope names, not as tables to create.
- `api-design.md` is conventions plus a resource catalog. Field rules live in the Feature Spec.
- File names are kebab-case. Specs: `features/<name>.md`. ADRs: `adr/NNNN-short-title.md`. Adviser Portal specs: `adviser-portal/<name>.md`. Customer Portal specs: `customer-portal/<name>.md`. Back Office specs: `backoffice/<name>.md`.
- Host codes live in [glossary.md](glossary.md). Resource specs stay unprefixed (`accounts.md`). A BFF spec is `features/bff-<portal>.md` (`bff-adviser-portal.md`). Do not rename an accepted spec to add a prefix.
- Do not create empty spec files for work that has not opened.
- [index.md](index.md) is generated from the front matter. When a docs change adds a doc, removes one, or changes a `title`, `status` or `updated` / `last_updated`, run `node docs/_tools/build-index.mjs` and commit `index.md` in the same change. Do not edit it by hand.
- Do not use the word "phase" for work, and do not number work by phase. Name work by its roadmap, its item and its Feature Spec. "Phase 1" to "Phase 3" stay in older docs only as names of past periods ([function-plan.md](function-plan.md) §1).
