---
title: Reports roadmap
status: note
language: en
created: 2026-12-08
updated: 2026-12-25
related:
  - ../future-plans.md
  - ../function-plan.md
  - performance-roadmap.md
  - advisory-fee-roadmap.md
  - valuation-roadmap.md
  - fif-roadmap.md
  - custodial-roadmap.md
  - ../features/reports.md
  - ../features/report-schedule-period.md
  - ../features/customer-statement.md
  - ../features/report-batches.md
  - ../features/trade-confirmation.md
  - ../features/funds-under-management-report.md
  - ../features/fee-income-report.md
  - ../features/custodian-reconciliation-report.md
  - ../features/performance-report.md
  - ../features/customer-performance.md
  - ../features/account-performance.md
  - ../features/valuation-history.md
  - ../features/valuation-run.md
  - ../features/closed-day-valuations.md
  - ../features/cost-on-a-past-day.md
  - ../features/custody-mode-grouping.md
  - ../features/bank-reconciliation.md
  - ../features/in-kind-transfers.md
  - ../features/orders.md
  - ../features/trade-fees.md
  - ../features/advisory-fee-accrual.md
  - ../features/advisory-fee-collection.md
  - ../features/interest-run.md
  - ../features/dividends.md
  - ../features/income-summary.md
  - ../features/fif-report.md
  - ../features/transaction-source.md
  - ../features/period-close.md
  - ../features/adjustment-review.md
  - ../features/rebalances.md
  - ../features/outbox.md
  - ../features/demo-tenant-seed.md
  - ../features/rich-demo-seed.md
  - ../adviser-portal/adviser-portal-reports.md
  - ../adviser-portal/adviser-portal-chart-look.md
  - ../customer-portal/customer-portal.md
  - ../adr/0017-background-worker.md
  - ../adr/0018-transactional-outbox.md
  - ../features/due-diligence-reliance.md
  - ../features/fund-units.md
---

# Reports roadmap

This document plans the next reports of the catalog: the documents a wealth firm sends to its Customers, and the reports the firm reads about itself. It opens the direction that [future-plans.md](../future-plans.md) §10 names "content-type reports" and that the business roadmap left for later ([function-plan.md](../function-plan.md) §8).

The six reports of 2026-12-08, when this plan was written, are a list of Transactions, a list of balances, a bank reconciliation and three calculations (FIF income, the income of a tax year, returns). None of them is the document a Customer of a custodian expects by post or in a portal after every period, and none tells the firm how its business moved. This plan adds both kinds, and the three changes to the report pipeline they need.

How to use this document:

- It is a `note`, not a build contract. Each item in §6 needs its own discussion and Feature Spec before any work starts. Do not create tables, routes, catalog rows or handlers from this file.
- Names in this file are working names. They become glossary terms only when a spec adopts them. Two need care: "statement" already means a bank statement in the glossary (Bank statement line, Statement balance), so this plan always says **Customer statement**; "contract note" already means the broker's reference on a fill (Execution detail), so the platform's own document is a **trade confirmation**.
- The rules in §2 are a summary for planning, read on 2026-12-08 from the guidance in §11 and, for the rows of regulations 229Q to 229V and 210 to 212, from the regulations themselves (S2, read for RP2). Each spec reads its rules again from the primary source and cites it. This file settles no rule, and no report of this plan claims to meet a regulation until its spec has read it.
- The answers in §8 are recommendations. Ten are confirmed: Q1, by the spec of RP1, Q2 to Q5, by the spec of RP2, and Q6, by the spec of RP3 (all 2026-12-08), and Q8 and Q9, by the spec of RP4 (2026-12-09), and Q10 and Q11, by the spec of RP5 (2026-12-10). The spec of RP6 confirmed Q10 and Q11 for its report too (2026-12-10). The first spec that needs another writes it as a rule and may refine it.
- The order in §9 is a recommendation. When an item gets a spec, or lands, update its row in §9.
- Every item of the order has landed; RP7 was the last, on 2026-12-11. The catalog now has eleven reports. What is left of this plan: the discussion of the follow-ups F1 to F6 (§6), which comes next; the candidates RP8 to RP12; and the questions Q7 and Q12 to Q15 (§8). What the specs found in the report pipeline and did not fix is in [known-issues](../known-issues/README.md): a report job that runs twice, the lists that page in memory, a dead-lettered event, a fill with no FX detail, and failures nobody is told of.

---

## 1. Assessment

### 1.1 What the six reports are, and what is missing

| Report | What it is | Who reads it |
| --- | --- | --- |
| Customer Transactions Report | A table of the Transactions of a period, one row per leg account | A Customer, an Adviser |
| Adviser Balances Report | A table of cash and holding lines of an Adviser's Customers, of now or of a past day, per currency | An Adviser, a TenantAdmin |
| Bank Reconciliation Report | The print of one stored bank reconciliation | A TenantAdmin |
| FIF Report | FIF income of one tax year under both methods | A Customer, for a tax return |
| Tax Year Income Summary | Dividends and interest of one tax year with the tax taken | A Customer, for a tax return |
| Performance Report | The returns of a period, with charts | A Customer, an Adviser |

What a firm that holds its Customers' assets produces, and the catalog does not have:

| Missing | Why it matters |
| --- | --- |
| A document that joins the parts for a Customer: what the firm held for them at the end of a period, every entry of the period, the fees in dollars, and how the value moved | It is the report a custodian owes each client for every period (§2). Today a Customer needs three reports and still has no list of holdings at a date. Closed by the spec of RP2, the Customer Statement ([features/customer-statement.md](../features/customer-statement.md), landed 2026-12-08). What it still lacks for the regulations is F1 to F6 |
| A document per trade | A Customer who bought through the firm has the broker's reference on a portal row and nothing to keep. Closed by the spec of RP4, the trade confirmation ([features/trade-confirmation.md](../features/trade-confirmation.md), accepted 2026-12-09, landed 2026-12-09) |
| Any report about the firm itself | Funds under management are a chart on the Dashboard. Fee income has no read across the Tenant. A TenantAdmin cannot hand a period's figures to a board or an auditor. Closed by the specs of RP5, the Funds Under Management Report ([features/funds-under-management-report.md](../features/funds-under-management-report.md)), and RP6, the Fee Income Report ([features/fee-income-report.md](../features/fee-income-report.md)), both accepted and landed 2026-12-10 |
| The reconciliation of securities on paper | The bank reconciliation has a report; the custodian reconciliation, its twin for client property, has pages only. Closed by the spec of RP7, the Custodian Reconciliation Report ([features/custodian-reconciliation-report.md](../features/custodian-reconciliation-report.md), accepted 2026-12-11, landed 2026-12-11) |
| A report that arrives without a person asking | Three of the six are manual only, because a schedule cannot name a period (§1.2). Closed on the platform's side: a schedule names a period (RP1), one instruction makes a report for every Customer it is turned on for (RP3), and a trade confirmation is made by an event (RP4). The FIF Report and the Tax Year Income Summary stay manual by decision. A report is still not sent to anyone (Q7, F1) |

### 1.2 Is the project ready

**Yes for every item, with three changes to the pipeline first or on the way.** What was checked on 2026-12-08, in the docs and in the code:

| Need | State | Where |
| --- | --- | --- |
| A place for a new report | Exists. The catalog, the grant, the request pipeline, the worker job and six generators. A new report is a generator, a binder, a registry entry and a catalog row | reports §7.1; `src/Application/Reports/` |
| The three scopes | Exist: `Customer`, `Book`, `Tenant`, each with its policy pair. A Tenant-scoped report is a TenantAdmin's | reports R4–R8; bank-reconciliation R22 |
| What a Customer's Custodial accounts were worth at the start and the end of a period, and what moved between | Exists as one read: `startValue`, `endValue` and the amounts `moneyIn`, `moneyOut`, `withholdingTax`, `advisoryFees`, `tradeFees`, `income`, `foreignTax`, `gain`, `gainBeforeAdvisoryFees`, in the reporting currency | customer-performance R8, R17, R20 |
| The holdings of a past day with price, value, cost and unrealised gain | Exist. A stored valuation per Custodial account and final day, with one line per holding | valuation-run R8–R11; cost-on-a-past-day |
| Every cash entry with where it came from | Exists. A Transaction has a source kind and a source id; a deposit has its bank receipt detail, a payout its payment detail, a fill its execution detail | transaction-source; glossary "Bank receipt detail", "Execution detail" |
| A fee that can be told by kind, with what it was worked out on | Exists. A fee detail per `Fee` leg, kind `Brokerage` or `Advisory`; an advisory fee charge keeps its period, what was collected and what was waived | trade-fees; advisory-fee-collection |
| Tax taken, by kind | Exists. A tax detail per `Tax` leg: `Rwt`, `Nrwt`, `ForeignWithholding`, with rate and basis | interest-run R25; dividends R38 |
| Funds under management for every past day, per currency and folded | Exists as a read | valuation-history R1–R13 |
| A stored custodian reconciliation with its lines | Exists, daily and on request | in-kind-transfers R50–R59 |
| A chart in a PDF | Exists. `ReportChart`, with the tick rules and the measures of a page | performance-report R29–R36 |
| Something to look at in Development | Exists. The rich seed holds a year of history, with fees, interest and items in each workflow status | rich-demo-seed |

What the plan has to add or work around. Each has a question in §8:

| Gap | Effect | Question |
| --- | --- | --- |
| A schedule stores fixed parameters. A period ("the last quarter") cannot be named, so a scheduled report can only be a report of now | No Customer statement, performance report or fee report can run by itself. Closed by the spec of RP1, [features/report-schedule-period.md](../features/report-schedule-period.md) (landed 2026-12-08) | RP1, Q1 |
| A schedule names one Customer | A firm with 500 Customers would keep 500 schedules to send statements. Closed by the spec of RP3, the report batch ([features/report-batches.md](../features/report-batches.md), accepted 2026-12-08, landed 2026-12-09) | RP3, Q6 |
| No code makes an execution from an event. The catalog accepts the trigger `event` and reports §2 lists an "event enqueue hook" in scope, but an execution is created in two places only, the request (`Manual`) and the recurring job (`Scheduled`) | A trade confirmation needs the hook built. reports.md and the code disagree on this point; it is reported here and not fixed. Closed by the spec of RP4: a domain event of a posted fill goes through the outbox to a handler that stores the execution ([features/trade-confirmation.md](../features/trade-confirmation.md) R4–R9, accepted 2026-12-09, landed 2026-12-09) | RP4, Q8 |
| A Tenant has a name and nothing else a letterhead needs | A document for a Customer cannot say who the firm is, where it is or whom to ask. Closed by the spec of RP2: the firm details of a Tenant ([features/customer-statement.md](../features/customer-statement.md) R29–R32, landed 2026-12-08) | Q4 |
| Output is PDF only | A report of the firm with hundreds of rows is read in a spreadsheet. Still open: RP5, RP6 and RP7 ship a PDF only | Q13 |
| No delivery. `IEmailSender` is a no-op and a Customer is not told that a report exists | A statement is on the Reports page of the Customer Portal for a Customer who looks | Q7 |
| The past of an External account is stored for closed days only | A Customer statement can speak for External accounts on a closed day or not at all. Answered by the spec of RP2: a statement prints no figure of an External account, and a sentence names how many there are (customer-statement R16, R27) | Q3 |
| A stored day is two days old, and a period of days is cut in UTC | A statement of a quarter can be made from the third day after it; its days are UTC days, not New Zealand days. Answered by the specs of RP1 and RP2: the days are UTC days and the page says so, a schedule runs on a day from the 3rd on, and a scheduled run before its period can be read is a `Failed` execution with its reason (report-schedule-period R21, R24, R26; customer-statement R7). A cut in New Zealand time stays open | Q2, Q1 |
| No read of the firm's external flows, of fee income across the Tenant, or of tax withheld across the Tenant | RP5, RP6 and RP10 each start with a read. The first is written by the spec of RP5: the movement of funds under management, `GET /net-worth/funds-under-management/movement` ([features/funds-under-management-report.md](../features/funds-under-management-report.md) R1–R21, accepted 2026-12-10, landed 2026-12-10). The second is written by the spec of RP6: fee income, `GET /fees/income` ([features/fee-income-report.md](../features/fee-income-report.md) R1–R21, accepted 2026-12-10, landed 2026-12-10) | P1 |
| Realised gain is "not a read" (glossary "Unrealised gain") | RP8 starts with a read, and with the question of what a restated cost does to a figure already reported | Q12 |
| The platform keeps no history of which Adviser a Customer was assigned to | A figure "by Adviser" is by the Adviser of now. Written as a rule by the spec of RP5, which prints the day the assignments were read ([features/funds-under-management-report.md](../features/funds-under-management-report.md) R16, R33, accepted 2026-12-10, landed 2026-12-10), and by the spec of RP6 ([features/fee-income-report.md](../features/fee-income-report.md) R14, R33, accepted 2026-12-10, landed 2026-12-10) | Q10 |
| The portal forms are hard-coded per report | Each new report adds a form to one or both portals | Q14 |

### 1.3 One feature or several

**Several.** Seven items in an order, and five more that have no order yet. Reasons:

1. **Three items change the pipeline and not a report**: the period of a schedule, a schedule for every Customer, and the event trigger. Each is small, and each is used by more than one report, so it is accepted by itself.
2. **Each report has its own reader and its own rules.** The Customer statement is a question of content and of what a regulation asks. The reports of the firm are questions of what is added up and for whom.
3. **An accepted spec is a build contract.** One spec for all of them would fix the pages of the last report before the first has been looked at on a page.
4. **Most reports need a read first** (P1), and a read is reviewed against a worksheet, not against a page.

### 1.4 Does it need tables or a run

**Almost none.** A report is a read and a PDF, and the record of what was produced is the report execution with its file (reports §6.3). What the items may add, each with what its spec added:

- RP1: nothing, or a field in the stored parameters of a schedule. The spec added no table or column: `period` is a field of the stored parameters, and a script lets `customer-performance` be scheduled (`0074`).
- RP3: a record of one run over every Customer, if the firm must be able to show that a period's statements were all made (Q6). The spec added three tables, `ReportBatches`, `ReportBatchItems` and `CustomerAutomaticReports`, and two columns, `ReportSchedules.EveryCustomer` and `ReportExecutions.FailureKind` (`0077`). The third table holds the choice of P11, which the plan had not foreseen.
- RP4: nothing in the ledger. The link from a Transaction to its confirmation was planned as the execution's stored parameters; the spec made it an event key, a column on the execution, so that the database keeps one document per event ([features/trade-confirmation.md](../features/trade-confirmation.md) R7).
- Q4: the firm's details on a Customer document, on the Tenant or in a table of its own. The spec of RP2 put them on the Tenant, four nullable columns (`0075`).
- RP2, RP5, RP6 and RP7: a catalog row each (`0076`, `0079` to `0081`), and nothing else.

No report of this plan posts to the ledger, and none stores a figure.

---

## 2. The rules in short

A planning summary. The last column names the source in §11. "Not read" means the plan has only the words of a guide about it.

The model first: a Tenant with Custodial accounts holds Customers' cash in a client money account and their securities in a safekeeping account in the firm's or its nominee's name ([custodial-roadmap.md](custodial-roadmap.md)). In New Zealand that is a custodial service, a kind of client money or property service, and the firm is a custodian. Whether a real firm is one is a legal question this plan does not answer.

| Topic | What the guide says | Source |
| --- | --- | --- |
| Reporting period | Each period of 6 months, or any shorter period determined by the custodian, while the person is a client; when the person stops being a client within it, the shorter period ending on that day (regulation 229Q(3)). The regulator encourages a quarter | S2; S1 p. 8 |
| What a client report holds | Regulation 229Q(1): (a) every transaction in financial products of the period, with its date, the issuer's name, the number and class of the products and the balance of that class held after it; (b) every entry of the period in a ledger of client money, with a date and references that identify its source or destination and let it be traced backward or forward; (c) what is held now, with the issuer, the number and the class, and the name of the custodian or sub-custodian if known; (d) the fees, if any, the custodian charged for the money or property held; (e) a statement that the client may ask for the latest assurance report. The regulator expects the fees in dollars with a total, and calls the report "a definitive and independent record of their holdings" | S2; S1 pp. 14, 15, 17 |
| A point in time | Prepared as at the last day of the reporting period (regulation 229Q(2)(a)), unless the client has the electronic facility of regulation 229R | S2; S1 p. 14 |
| When and to whom | Not later than 20 working days after the last day of the reporting period, given or sent to the client's address (regulation 229Q(2)(b)); an address is the one the client specified, which may be electronic, or else the actual or last known one (regulation 5). The regulator reads it as the client's own address: not the adviser or anyone in the chain of the transactions. On a written request, within 10 working days (regulation 229S) | S2; S1 pp. 14–15 |
| A portal in place of a sent report | In place of regulation 229Q(2) and (3): the information is on an electronic facility on a substantially continuous basis, the client agreed to that, and has been given access (regulation 229R(1)). It states the date it was prepared, and covers the period from the start of the client relationship to not earlier than 48 hours before it is made available (regulation 229R(2), (3)). The regulator wants the agreement as a positive answer, and a platform that is not the custodian's own to have controls so that no one involved in the transactions can change a report. In 2026 it found reports sent to advisers before investors, and few records of how an investor chose to receive them | S2; S1 p. 16; S8 |
| Reconciliation | A custodian reconciles its records of client money and of client property and puts right every difference promptly and in full (regulation 229T). Records of client money are reconciled daily. Against the records of banks and other custodians: regular, preferably daily for a larger provider | S1 pp. 7, 17 |
| Assurance | Within four months after the custodian's balance date, or a date it notifies, a qualified FMC auditor reports whether the custodian's controls were designed to meet the control objectives and worked through the period (regulation 229U). The objectives are in regulation 229V(2); one of them is that reports to the client are complete and accurate and on time. A copy goes to the regulator within 20 working days, and to a client who asks within 10 | S2; S1 pp. 12, 14 |
| Records | Of client money, trust account records that show the position of the money clearly; of client property, records that identify it, the day it was received and, once disposed of, when and to whom. Kept so that they can be audited or inspected (section 431ZE of the Act). The regulator expects at least 7 years | S3; S1 p. 7 |
| A report of a discretionary investment management service | To a retail investor, each quarter of the disclosure year or a shorter agreed period (regulation 210): each transaction with issuer, number and class, price, total and date; the holdings and the cash at the end; income, percentage-based charges, other charges, individual action fees, and corporate actions. When someone else, for example a custodian, makes it available for the licensee, a statement says so with that person's name and role (regulation 210(5)). On request within 5 working days, the value of each product with its basis and date (regulation 210(6)). Each disclosure year (regulation 211): the strategy and its changes, the return before tax and after fees for the year and for 5 years, a bar graph of the yearly returns, the holdings with their values, the value at the start and the end, the cash, the total income, the percentage-based charges as a percentage, the other charges, the individual action fees, a pie graph of the asset categories, and a reminder. Both within 20 working days, or on an electronic facility the investor agreed to (regulation 212). Brokerage is a trading expense, outside "other charges" (Schedule 21 clause 37) | S2; S7 |
| Tax withheld from interest | A payer sends Inland Revenue a report for each month it paid interest and withheld tax, by the 20th of the next month, and pays the tax by the same day; a payer that withholds less than $500 a month files and pays twice a year, by 20 April and 20 October. For each person: name, contact details, the amount and type of income, the tax withheld and its date, and, when held, the IRD number, the date of birth and the rate. No certificate is owed to a person who gave their IRD number; one is owed to a person who did not | S4 |
| Tax withheld from dividends | A report by the 20th of the month after the payment, with the imputation credits, and the tax paid by the same day | S5 |

What this means for the plan:

- The Customer statement is not a nicer performance report. Its core is a list: every entry of client money with where it came from or went, what is held at the end, and the fees in dollars. The platform stores each of these.
- A quarter is the natural period, and the last final day (two days) fits inside 20 working days with room.
- The reconciliations that the regulation asks for exist as stored runs. A report of them is a print, as the Bank Reconciliation Report is.
- An auditor tests client reports against the records. A statement must therefore be repeatable: the same parameters give the same figures (P7).
- The platform does not store an IRD number or a date of birth ([function-plan.md](../function-plan.md) §7), so it cannot write the file a payer uploads. It can give the totals the firm files and pays from.

---

## 3. Where we start (2026-12-08)

- Six catalog reports, all PDF, all built in code with QuestPDF. Three allow a schedule; a schedule runs with the parameters it was stored with.
- A Customer requests their own Customer-scoped reports on the Reports page of the Customer Portal and downloads them there. An Adviser or TenantAdmin requests them on the Customer page, and Book-scoped and Tenant-scoped ones on `/reports`.
- Executions and their files are kept; nothing purges them.
- The portals hard-code one form per shape of parameters: three shapes on the Customer page, one per report on `/reports`.
- No report is sent to anyone.

---

## 4. Target

- A Customer gets a statement for every period without asking: what the firm holds for them, every entry, the fees, the movement of the value, in one document they can keep.
- A Customer has a document for each trade the firm made for them.
- A TenantAdmin can read how the funds under management moved over a period and what the firm earned in fees, for the firm and by Adviser.
- A TenantAdmin can print both reconciliations.
- A period's reports can be made by a schedule, for one Customer or for all.

---

## 5. Principles

Working rules the plan assumes. Each is open to change in the spec that first needs it.

| # | Principle | Why |
| --- | --- | --- |
| P1 | **A report prints reads.** A generator works out no figure of its own. A figure that no read has goes into a read first, with its own tests. | performance-roadmap M9. A PDF and a page that disagree cannot both be explained. |
| P2 | **The past comes from stored valuations and the ledger.** Nothing is valued again. | valuation-roadmap H1, H6. The statement, the return and the fee of one day rest on one figure. |
| P3 | **No invented number.** An incomplete day, a currency with no rate and a holding with no price are printed as what they are, and left out of a total that says so. | valuation-roadmap H5; performance-roadmap M4. |
| P4 | **A document that speaks for the firm as custodian speaks of Custodial accounts.** An External account is named apart, with the words of the custody mode grouping. | The firm holds nothing of an External account and has checked none of its figures (custody-mode-grouping R10–R16). |
| P5 | **A document says what it is and what it is not.** It claims to meet no regulation its spec has not read, and it is not tax advice. | The FIF report and the performance report do the same. |
| P6 | **One report is one catalog row, one binder, one generator.** The pipeline changes only in RP1, RP3 and RP4. Two items changed what other reports print: RP5 added a font for Chinese and Japanese characters to every report PDF, and RP7 widened the middle of the footer of the layout the reports of the firm share. | reports §7.1. |
| P7 | **Repeatable.** The same parameters give the same figures for Custodial accounts, and the execution with its file is the record of what was produced. | A stored day does not change (valuation-run R10; outside-date-booking R27). An auditor tests reports against records (§2). |
| P8 | **One cut of time per report, named on the page.** A period of days is UTC days, as the valuations are; a tax year is cut in New Zealand time. | account-valuation R2; tax-year-events R3. A value and an entry cut differently do not add up. |
| P9 | **Looked at on a page first.** Each PDF is drawn with seeded data before its measures and words are written as rules. | The method of PF3 ([performance-report.md](../features/performance-report.md)). |
| P10 | **The seeds follow.** Each new report is granted to the demo tenant by `--seed-demo` and `TestSeed`, and the rich seed holds what it needs to show. | demo-tenant-seed; rich-demo-seed. |
| P11 | **A report nobody asked for is off until it is turned on.** A report that the platform makes for a Customer in numbers, without a person asking for that Customer by name (a batch over the Customers of a firm, a document per event), is made only for a Customer it was turned on for. It is off by default, per Customer and report, until a firm uses the platform in production. Decided by the user on 2026-12-08; written as rules by the spec of RP3 ([features/report-batches.md](../features/report-batches.md) R31–R35, accepted 2026-12-08), and for a report made by an event by the spec of RP4 ([features/trade-confirmation.md](../features/trade-confirmation.md) R28, R29, accepted 2026-12-09). The advice document of the advice roadmap is made by an event and is not of this kind: it is made once for each advice record that a person gave to one Customer, not in numbers, so it reads no choice ([features/advice-document.md](../features/advice-document.md) R8; accepted and landed 2026-12-23). | A schedule over every Customer, or a confirmation per fill, makes files for as long as it runs. A platform that is not in production needs one Customer to show the function, not all of them. |

### 5.1 Worked example (illustration, not a contract)

The movement of the value on a Customer statement, with the figures of the worked example of [performance-roadmap.md](performance-roadmap.md) §5.1: one Custodial account in NZD over four days.

| Line | Amount | From |
| --- | --- | --- |
| Value at the start | 100,000.00 | `startValue` |
| Paid in | + 50,000.00 | `amounts.moneyIn` |
| Paid out | − 20,000.00 | `amounts.moneyOut` |
| Investment result before advisory fees | + 4,002.20 | `amounts.gainBeforeAdvisoryFees` |
| Advisory fees | − 120.00 | `amounts.advisoryFees` |
| Value at the end | 133,882.20 | `endValue` |

- The lines add up: 100,000.00 + 50,000.00 − 20,000.00 + 4,002.20 − 120.00 = 133,882.20. The generator checks this and prints the read; it does not form the result as a remainder (P1).
- Every figure is a field of `GET /users/customers/{id}/performance` today. The statement needs no new calculation for this table.
- What the statement adds beside it: the holdings of the last day from the stored valuations, every Transaction of the period with its source, and each fee with what it was worked out on.

---

## 6. Items

RP1 to RP7 have an order (§9). RP8 to RP12 are candidates: each is worth a report, and none is needed by another item.

### RP1. A period in a report schedule

- **What:** a schedule may name a period relative to the day it runs (working values: the last month, the last quarter, the last half year, the last year, each a calendar period in UTC) in place of two dates. When the recurring job fires, the period becomes two dates in the stored parameters of the execution, so an execution is the same kind of record as one asked for by hand.
- **Why first:** the Customer statement, the fee report and the report of funds under management are reports of a period. Without it each is manual only, as three reports are today.
- **Changes:** how a binder binds a schedule (the three modes of valuation-history R16 already tell a request from a schedule from a stored snapshot); the snapshot of a schedule and of its executions; `customer-performance` and `customer-transactions` take the period, so that the change is proved on reports that exist; the schedule forms of both portals' specs.
- **Depends on:** nothing.
- **Also decide:** Q1; what a schedule does when it fires before its period can be read (the last final day is two days back: recommended, the execution fails with the reason, and the form proposes a day of the month from the 3rd on); whether `adviser-balances` takes "the last day of the last month" as its `date` (valuation-history "Still open"); whether a tax year is a relative period for the two tax reports (recommended: no, they stay manual).
- **Amends:** reports (R13, §7.1, §8.1), valuation-history (R20, "Still open"), performance-report (R8), adviser-portal-reports, customer-portal.
- **Spec:** [features/report-schedule-period.md](../features/report-schedule-period.md), landed 2026-12-08. What it decided beyond the lines above: the period is the latest whole calendar period before the day the job runs, not before the last final day; `period` is a parameter of a schedule only; `adviser-balances` takes it as the end of the period's last day; the two tax reports stay manual; a run that comes before its period can be read is a `Failed` execution, and a refusal at the job stores its own message; `to` of the Customer Transactions Report becomes its last day. The Customer Portal has no schedule form, so only the Adviser Portal changes.

### RP2. The Customer statement

- **What:** a catalog report of scope `Customer` (working code `customer-statement`): what the firm held for one Customer at the end of a period and everything that happened in it. Working sections: who the firm and the Customer are; the value at the start and the end and the movement between (§5.1); the holdings and the cash of each Custodial account on the last day, with price, value, cost and unrealised gain; every Transaction of the period with its date, type, amounts and source; the income of the period with the tax taken; the fees of the period by kind, in dollars, with a total; the returns of the period in one line, with a pointer to the Performance Report; what the document is and is not.
- **Why its own item:** it is the report a custodian owes (§2), and the largest question of content in this plan.
- **Changes:** the catalog row and its script; the binder (`customerId` and a period, by hand or from RP1); the generator, which prints the performance read, the stored valuations of the last day and the Transactions of the period (P1); the forms in both portals; the seeds (P10).
- **Depends on:** nothing for a manual request. RP1 for a schedule.
- **Also decide:** Q2 (the period and its cut), Q3 (External accounts), Q4 (the firm's details), Q5 (overlap with the Customer Transactions Report and the Performance Report); whether a statement is refused or made with a mark when its last day is incomplete (recommended: made, as the performance report is, with the reason on the first page); the entries of an account closed in the period; what "source" prints for each source kind, so that a deposit can be traced to its bank line and a payout to its payment; whether accrued and unpaid advisory fees are listed as information (they are not in a value: account-performance R12); paper size and whether a chart belongs on the first page.
- **Reads before the spec:** regulation 229Q in full, and regulations 210 and 211 (§11). Done on 2026-12-08, after the spec was accepted, from a copy a person fetched by hand (S2): the legislation site refuses an automated fetch.
- **Worked example:** the statement of one Customer of the rich seed for one quarter, drawn on a page (P9), with every total checked against the performance read by hand.
- **Spec:** [features/customer-statement.md](../features/customer-statement.md), landed 2026-12-08. What it decided beyond the lines above: a request names two dates, both required, and a schedule a schedule period; the generator prints three things as they are, the performance read, the stored valuations of the opening and the closing day of each account and the legs of the Transactions, and forms no figure, so the two performance reads gain `amounts.fees`; the entries are one line per cash leg between two stored balances and one line per security leg, each with a reference of 8 characters and a text from its detail; an execution whose figures do not add up is `Failed`; a statement whose last day is incomplete is made, with the status `Incomplete`; accrued and unpaid advisory fees are not listed, because they are figures of now; the firm details are four optional texts on the Tenant, and a statement is made when none is set; A4 landscape, no chart. The regulations were read after the acceptance; the spec then gained the quantity held after each security entry, the custodian of the securities, a sentence about the assurance report and the source or destination of fee, tax and interest entries, and its §4.8 sets each paragraph against its rules. What it still lacks is F1 to F6 below, and until then it claims to be no report under them. The page was drawn before the slice landed, with the statement of a rich-seed Customer whose totals are those of the performance read.

### RP3. A statement for every Customer

- **What:** one instruction of a TenantAdmin that makes a Customer-scoped report for every Customer it applies to, by hand or on a schedule. It creates one execution per Customer, each the same record as a single request, so the Customer sees their own on their Reports page and nothing else changes for them.
- **Why its own item:** a schedule names one Customer today (reports R8, R18). It changes who may create a schedule for whom, and it is the first place the platform makes hundreds of files at once.
- **Depends on:** RP1 and RP2.
- **Also decide:** Q6; which Customers are in a run (recommended: every Customer with a Custodial account that was open on a day of the period); how the worker spreads the jobs; what a TenantAdmin sees of a run (how many were made, which failed, a retry of the failed ones); whether the same instruction serves the Performance Report and the two tax reports (recommended: yes, the instruction names the report).
- **Amends:** reports (R3, R8, schedules), adviser-portal-reports.
- **Spec:** [features/report-batches.md](../features/report-batches.md), accepted 2026-12-08, landed 2026-12-09. What it decided beyond the lines above: the instruction is a **report batch**, a record with one item per Customer that names the execution made for them; a TenantAdmin only, by the Tenant policies; a batch names two dates and a schedule for every Customer a schedule period (`everyCustomer` on the schedule); a report is made only for a Customer it is turned on for, off by default (P11), and of those for the ones with a Custodial account expected on a day of the period; the start checks no Customer, so a report that cannot be made is a failed execution with its reason, and a batch by hand is refused when the Tenant is not valued through its last day; the `worker` does not spread the jobs: one job per batch makes its reports one after another; a retry by a person makes a new execution for each failed one; an execution stores a failure kind, and the message of a refusal is shown on a batch item. It narrows one line: the Customer Statement and the Performance Report take a batch, and the two tax reports do not yet, because who should get one is a tax question.

### RP4. The trade confirmation

- **What:** a catalog report of scope `Customer` (working code `customer-trade-confirmation`), made by the platform when a fill of an order is posted on a Custodial account: the Instrument, the side, the quantity and price, the trade date and the settlement date, the gross amount, the brokerage, the net amount, the broker's reference, and the account. It is the first report with the trigger `event`.
- **Why its own item:** it builds the event path the reports spec named and the code does not have (§1.2), and it is a different kind of document: one page, many of them, never asked for.
- **Changes:** the path from a posted fill to an execution (the outbox carries a domain event to the `worker`: ADR 0018); the trigger kind `Event` on an execution, and who it was triggered by; the generator; where a Customer and an Adviser find it (recommended: a link on the fill's row and on the transaction page, where the broker's reference is shown today, not in the report history).
- **Depends on:** nothing. It can run beside RP2.
- **Also decide:** that a confirmation is made only for a Customer the report is turned on for (P11; the automatic reports of the spec of RP3); Q8 (one per fill or one per order and trade date), Q9 (the lists of executions); what a broken trade does to a confirmation already made (recommended: a second document that says the trade was cancelled, never a changed file); whether a trade entered by hand on an External account ever has one (recommended: no, the firm did not make that trade); whether a dividend, an interest payment or a withdrawal later gets an advice of its own on the same path.
- **Amends:** reports (§2 "event enqueue hook", R10, §7), orders, customer-portal (C34), adviser-portal-dashboard (D74).
- **Spec:** [features/trade-confirmation.md](../features/trade-confirmation.md), accepted 2026-12-09, landed 2026-12-09. What it decided beyond the lines above: the unit is a fill, and the brokerage a confirmation prints is the `Fee` leg of that fill, with a sentence that an order filled in several trades shows a part on each; two new domain events with values only, `OrderFillPosted` and `OrderFillBroken`, raised by the order, because `TransactionPosted` carries an entity the outbox cannot give back whole; an execution made for an event has an **event key**, unique among those that are not `Failed`, in place of a link through the stored parameters; the trigger is `event` only, so a trade made while the report was off has no confirmation; the choice of P11 is read when the event is handled; a fill of a rebalance order is confirmed like any; a broken trade gets a second document, the trade cancellation notice, whatever the outcome of the break, when the trade had a confirmation, and whether or not the report is still on; one catalog row for both documents; `documents` on the fill item and on `execution` of the transaction item, and the lists of executions leave these executions off unless `triggerKind` asks for them; a TenantAdmin has a failed document made again; A4 portrait, one page; a confirmation does not say whether the trade has settled. No rule about a document per trade was read, so it claims none. An advice for a dividend, an interest payment or a withdrawal is left for later, on the same path.

### RP5. Funds under management and their movement

- **What:** a catalog report of scope `Tenant` (working code `funds-under-management`): for a period, the funds under management at the start and the end, what Customers paid in and took out, the advisory fees taken, and the investment result, folded into the reporting currency and per currency; the same by Adviser; the number of Customers and accounts at each end; the largest movements; a chart of the series.
- **Why its own item:** it needs a read that does not exist, the external flows of every Custodial account of a scope over a period, which is the firm's side of what the performance read does for one Customer.
- **Changes:** the read first (P1), as a route beside `GET /net-worth/funds-under-management` or as fields of it; the catalog row, the binder (a period, by hand or from RP1) and the generator; a form on `/reports`.
- **Depends on:** RP1 for a schedule.
- **Also decide:** Q10 (by Adviser), Q11 (Book scope); whether money moved between two Customers, or between two accounts of one, is a flow of the firm (recommended: neither is; only money that crossed the trust account or the safekeeping account); how long a period may be and what the read costs on a Tenant with many accounts; the days that are incomplete (valuation-history R7).
- **Amends:** reports, report-schedule-period (R16), valuation-history, account-performance (R7, §7), customer-performance (R11, §7), adviser-portal-reports.
- **Spec:** [features/funds-under-management-report.md](../features/funds-under-management-report.md), accepted 2026-12-10, landed 2026-12-10. What it decided beyond the lines above: the read is a route of its own beside the series, `GET /net-worth/funds-under-management/movement`, with the scope of the series, so an Adviser reads it for their own Customers and a Customer for themselves, and the report stays the firm's; the period is two required dates of at most 366 days, kept as asked; a leg has the effect and the value it has in the performance of its Customer, and a transfer or a conversion between two accounts of the scope is internal, so the firm's figures are sums of the Customers' own; the read gives amounts and no return; the total of a start or an end that is not complete is given with its mark, and no investment result is made from it; per currency a row adds up with what was exchanged from or into the currency; per Adviser by the Adviser of now, with the day the assignments were read on the page; the largest movements are single payments, ten each way; every day carries its contributed value, the reference line of the one chart; a request and a run are refused while the Tenant is not valued through the last day; the legs of a set of accounts are read at once, in place of one account at a time; A4 landscape, seven sections; "Last month" first on the form and on the schedule; no file of rows in this slice (Q13). The page is looked at, and the cost of the read measured, before the slice lands.

### RP6. Fee income

- **What:** a catalog report of scope `Tenant` (working code `fee-income`): for a period, the advisory fee accrued, billed, collected, waived and still unpaid, and the brokerage charged, per currency and folded, by Adviser and by Customer; the collected fees that are still in the trust account, which the bank reconciliation lists as known differences ([advisory-fee-roadmap.md](advisory-fee-roadmap.md) D9).
- **Why its own item:** it is the firm's income, and the first read of fees across a Tenant. Charges and accruals are read per Account today.
- **Changes:** the read first (P1); the catalog row, the binder and the generator; a form on `/reports`.
- **Depends on:** RP1 for a schedule.
- **Also decide:** whether a period is cut by the day a fee was collected or by the billing period of its charge (recommended: both columns, since a charge of March is collected in April); whether brokerage is the firm's income or an amount passed to the broker, which the trade fee spec does not say; Q10; GST, which stays out until it has its own item (future-plans §10).
- **Amends:** reports, report-schedule-period (R16), funds-under-management-report (R10, R23), advisory-fee-accrual (R16), advisory-fee-collection (R5, R31), trade-fees (R23), trade-settlement (R25), bank-reconciliation (R10, R22), valuation-history (§7), account-performance (R23), customer-performance (R12), adviser-portal-reports.
- **Spec:** [features/fee-income-report.md](../features/fee-income-report.md), accepted 2026-12-10, landed 2026-12-10. What it decided beyond the lines above: the read is a route under the fee namespace, `GET /fees/income`, with `fees.read`, so an Adviser reads it for their own Customers and a Customer does not, and the report stays the firm's; the period is two required dates of at most 366 days; a period is cut by the day each record says, an accrual on the day it is the fee of, a charge on the day it was written, a collection and a trade fee on the day of their Transaction and a waiver on the day it was made, so the figures of a past period are fixed, and the charges of the period are also shown by the month they are for, as they are when read; the unpaid fee at each end is worked out from the times of the charges, their collections and their waivers, and per currency the unpaid fee at the start, plus what was billed, less what was collected and waived, is the unpaid fee at the end; each amount is valued at the rate of its own day, so a collection and a trade fee have the value they have in the movement of funds under management, and the lines of the firm in the reporting currency need not add up; a trade fee is fee income of the firm as charged, and what a broker charged the firm is not on the platform; per Adviser by the Adviser of now, and per Customer with no limit; the report prints the fees taken from the first day through the last day of the period and not what is still in the trust account, because the platform keeps no record of what the firm moved out; a request and a run are refused while the advisory fee is not accrued through the last day; every amount is before GST; A4 landscape, seven sections, no chart; "Last month" first on the form and on the schedule; no file of rows in this slice (Q13). The page is looked at, and the cost of the read measured, before the slice lands.

### RP7. The Custodian Reconciliation Report

- **What:** a catalog report of scope `Tenant` (working code `custodian-reconciliation`): the print of one stored custodian reconciliation of one safekeeping account, the given run or the newest. The twin of the Bank Reconciliation Report (bank-reconciliation R22–R25).
- **Why its own item:** it is small and waits for nothing. With it a TenantAdmin can file both reconciliations of a day (§2).
- **Changes:** the catalog row, the binder (`safekeepingAccountId` and an optional run), the generator, a form on `/reports`.
- **Depends on:** nothing. It can run at any point of the order.
- **Also decide:** whether one report prints both reconciliations of a day together; whether a schedule a few minutes after the daily run is the way to file it every day, as for the bank side.
- **Amends:** reports, in-kind-transfers (§2, R59, §11 point 20), bank-reconciliation (R22), report-schedule-period (R16), adviser-portal-reports, adviser-portal-dashboard (D92).
- **Spec:** [features/custodian-reconciliation-report.md](../features/custodian-reconciliation-report.md), accepted 2026-12-11, landed 2026-12-11. What it decided beyond the lines above: one report per reconciliation, and no report of both, because a bank reconciliation is of a client money account and a custodian reconciliation of a safekeeping account, and a firm may have one without the other; a schedule after the daily run of 17:10 UTC is the way to file a run each day, and a report whose run is not of the day it is generated on says so; a request may name a run and a schedule may not; the newest run is chosen when the PDF is made; an account with no run is refused at the request and is a refusal at the job; an inactive safekeeping account can be printed; the generator prints the run item of `GET /custodian-reconciliations/{id}` and forms no figure, and an execution succeeds whatever the status of the run; every line is printed, the agreed ones too; A4 landscape, five sections, no chart; the form offers the newest run or one of the last 20, and the run page gets no PDF button. It differs from its twin in four places, which the twin keeps. Regulation 229T was not read again for it, so it claims to meet none. The page is looked at before the slice lands.

### Candidates

Not in the order. Each needs its own discussion before it gets a number in §9.

| Item | What | Scope | What it needs first |
| --- | --- | --- | --- |
| RP8. Realised gains | Each sale and each transfer out of a period with its proceeds, the cost it released and the gain, by Instrument and in total | `Customer` | A read (realised gain is "not a read" today), and Q12: the cost of a releasing leg is restated in place on an External account (ADR 0022), so a figure already printed can change. New Zealand has no general tax on capital gains, so the report must say what it is for |
| RP9. Work that waits | One page each morning of what waits for a person or has gone wrong: statement lines and custody movements in suspense, breaks of both reconciliations with their age, settlements that failed or are disputed, withdrawals and transfers waiting for approval, bank accounts waiting to be verified, rebalances that ended `Incomplete`, a ledger check that is not clean | `Tenant`, scheduled | Nothing but the lists that exist. It is a report of now, so it needs no RP1. To decide: whether a page of the Dashboard ("Waiting for someone") already answers it |
| RP10. Tax withheld | The RWT and NRWT the platform took in a month from interest and dividends on Custodial accounts, by kind and rate, with a line per Customer: the totals the firm files and pays from (§2) | `Tenant` | A read across the Tenant. The platform cannot write the upload file: it stores no IRD number and no date of birth. To read first: S4, S5 and the payer's guides of S6, and who the payer of a dividend is when the firm passes it on |
| RP11. Accounts against their portfolio | Each assigned account with the weight of each Instrument now, its target and the distance, and the date and result of its last rebalance | `Book` | A read of the weights of now for many accounts; a rebalance proposal works them out for one (rebalances R9). It stays a report: a rebalance triggered by drift is future-plans §2 |
| RP12. Corrections by hand | The adjustments, the Reversals of hand entries, the backdated entries, the changes of the close date and the waived fees of a period, each with who asked and who approved | `Tenant` | Nothing but the records that exist. To decide: whether it is a report or a page |

### Follow-ups from the regulations

Found on 2026-12-08 when the spec of RP2 read regulations 229Q to 229S and 210 to 212 (S2): what the Customer statement still lacks to be the report a custodian or a DIMS provider owes. [customer-statement.md](../features/customer-statement.md) §4.8 sets each paragraph against its rules and points here. They are not in the order of §9. They are to be taken together, after RP2 lands, in one discussion that splits them into items or specs. RP2 landed on 2026-12-08, and RP3, which F1 waits for, on 2026-12-09; that discussion has not been held, and it is the next step of this plan. Each line is a recommendation, not a decision.

| # | Gap | Regulation | What it needs | Recommendation |
| --- | --- | --- | --- | --- |
| F1 | **Delivery and the client's agreement.** A statement waits on the Reports page. Nothing sends it, records that the Customer agreed to read it in the portal, records a written request, or tells anyone that a scheduled run failed (a failed run is not tried again: report-schedule-period R19) | 229Q(2)(b): within 20 working days, to the client's address; 229R: the portal in place of that, with the agreement, access and a date; 229S: on a written request within 10 working days; 212 for a DIMS. S8: a record of how each investor chose to receive reports, and not to the adviser first | A record per Customer of how they receive reports (portal by a positive answer, or email to an address they specified); a notice when a statement is ready; a list of statements due and not made, with the date each is due. This is Q7 and §7's "delivery", now with dates. For 229R, the longest period of a request (3,660 days) may need to cover the whole relationship | Its own direction, before any firm uses the statement as its custodian report. RP3 first, because delivery runs over every Customer. The report batch of RP3 is the first part: what was made and what failed for one period ([features/report-batches.md](../features/report-batches.md)). The address of a Customer exists since KYC item KY1 ([features/due-diligence-records.md](../features/due-diligence-records.md), landed 2026-12-12): lines and a country on the due diligence record, where the person lives; whether that is where their post goes is a question for F1 |
| F2 | **The last period.** When a Customer stops being a client within a period, a report of the shorter period ending on that day is owed | 229Q(3)(b) | A trigger when the last Custodial account of a Customer completes its closure (account-closure), and a definition of when a Customer stops being a client | A statement from the first day of the current period to the day of the last closure, made by the platform. With RP3, or with an offboarding item. With RP3 a Customer who leaves is in the batch of the period they left in, made after it has ended; the statement on the day itself stays open. The definition exists since KYC item KY11: the end of the business relationship, a day a TenantAdmin states once every account is closed ([features/due-diligence-file-and-register.md](../features/due-diligence-file-and-register.md) R4 to R6; accepted 2026-12-16, landed 2026-12-17). The platform still states none when the last account closes, and makes no statement of the shorter period |
| F3 | **Issuer and class.** An Instrument has a symbol, a name and an issuer country. The regulations ask for the issuer's name and the class of the products (for example ordinary shares, units of a fund) | 229Q(1)(a)(ii), (c)(i); 210(2)(a), (3)(a) | Two fields on the catalog Instrument, filled by the market data connection or by hand, and printed in sections 3 and 5 | A catalog item first. Until then the name of an Instrument stands for its issuer, which is wrong for a fund. For the unit of a managed fund of the firm both facts are known: the fund is the issuer of its unit, and "units of a managed fund" is its class ([fund-units.md](../features/fund-units.md) R5; accepted 2026-12-25, landed 2026-12-26). No report changes with it, and the two fields stay open for every other Instrument |
| F4 | **An interest margin as a fee.** The firm sets the Customer's interest rate, and keeps what the bank pays above it (interest-run point 6; custodial-roadmap D12). The regulator counts a margin taken from client money as a fee, which needs the client's informed consent and must be disclosed as one | 229Q(1)(d), as the regulator reads it (S1 "Deducting margins from client money") | A decision first: whether a firm may keep a margin and how the Customer agrees. Then a figure: the margin per Customer, which the platform cannot work out today (it knows the bank's interest per client money account, not per Customer) | Decide with D12, before a real launch. Until then statement 6 or a new one says how the interest rate is set |
| F5 | **DIMS reports.** A statement covers most of regulation 210. Missing: the statement of regulation 210(5) when the custodian and the DIMS licensee are two firms; a price for a trade without an execution detail; the information on request of 210(6). Regulation 211 asks for an annual report the platform does not make (strategy, returns of the year and of 5 years by Schedule 21 clause 34, a bar graph, charges as a percentage, a pie graph by asset category) | 210(2), (5), (6); 211; 212 | Whether the firm of a Tenant is the DIMS licensee, the custodian or both (a Tenant setting or the firm details); a new Customer report for the disclosure year, which needs the Customer's disclosure year, the strategy of their portfolio and asset categories of Instruments | A candidate report, "Annual DIMS information", of its own. It answers "Regulations 210 and 211 were not read" of [performance-report.md](../features/performance-report.md) §11: its returns are a calculation of the performance read Candidate KY14 of the KYC roadmap was written for one firm that relies on a firm outside the platform, and does not need this answer ([features/due-diligence-reliance.md](../features/due-diligence-reliance.md); accepted and landed 2026-12-17) The asset category of an Instrument and the objective of a portfolio, which this report needs, are item AD3 of [advice-roadmap.md](advice-roadmap.md) (`note`, 2026-12-22), which has a spec: [features/portfolio-purpose.md](../features/portfolio-purpose.md) (accepted and landed 2026-12-23). An Instrument has rows of the nine asset categories of Schedule 21 clause 1(2) with a percentage, and a portfolio an investment objective. The pie graph of what an investor holds stays this follow-up's; the investment authority and the investment proposal of a DIMS are its candidate AD12 |
| F6 | **The claim.** The statement says it is no report under a regulation (customer-statement R27; P5) | All of the above | F1, F3 and F4 done, and a person who advises firms reading §4.8 | Then a sentence on the statement that names what it is, and §7's row "A claim" closes |

---

## 7. What this plan leaves out

| Item | Where it goes |
| --- | --- |
| Sending a report by email or post, and telling a Customer that one is ready | Not planned here (Q7). `IEmailSender` stays a no-op (function-plan §7: invitation and in-app notifications are not built) |
| A record that a Customer agreed to read reports in the portal in place of receiving them | With delivery. §2 says the agreement must be a positive answer |
| The assurance engagement, and any report written for an auditor | Not planned. P7 keeps the client reports testable |
| A claim that a report meets regulation 229Q, 210 or 211 | Only in a spec that has read the regulation (P5). For the Customer statement, after F1, F3 and F4 (F6) |
| The file a payer uploads to Inland Revenue, a withholding certificate, paying the tax | Out, as in interest-run and income-summary. RP10 gives totals only |
| A purge of old files, a retention period | Later. Nothing is purged today, which is on the safe side of "at least 7 years" |
| A statement in the Customer's own currency or language | Not planned. Figures are in the Account's currency and the reporting currency |
| A benchmark, risk figures, the return of an Adviser's Customers together | Left out by performance-roadmap §7; unchanged |
| An External account's entries on a custodian's document | See Q3 |
| A report builder, a report a Tenant defines for itself | Not planned. A report is code (reports §2) |
| Households and joint accounts on one statement | Not built (function-plan §7) |

---

## 8. Questions and recommendations

Q1 to Q6 and Q8 to Q11 are confirmed. No other is.

| # | Question | Recommendation | Decided in |
| --- | --- | --- | --- |
| Q1 | How does a schedule name a period? Confirmed 2026-12-08 ([features/report-schedule-period.md](../features/report-schedule-period.md) R3–R7, R17) | A named period in the parameters (`period`: `LastMonth`, `LastQuarter`, `LastHalfYear`, `LastYear`), calendar periods in UTC, turned into `from` and `to` when the job fires. The execution keeps the two dates, so its figures do not depend on when it is read again. Not a second cron, and not an offset in days | RP1 |
| Q2 | What period does a Customer statement cover, and how is it cut? Confirmed 2026-12-08 ([features/customer-statement.md](../features/customer-statement.md) R4, R7, R33) | Any period of days up to the last day the Customer is valued for, as the performance read takes it. The schedule offers a quarter first and a half year. Days are UTC days and the page says so (P8). A cut in New Zealand time would need valuations cut the same way | RP2 |
| Q3 | Do External accounts appear on a Customer statement? Confirmed 2026-12-08 (customer-statement R16, R27) | Not in its figures. A sentence names how many accounts are held elsewhere and that they are not part of the statement. A later version may list their stored valuation when the last day is a closed day | RP2 |
| Q4 | Where do the firm's details on a Customer document come from? Confirmed 2026-12-08 (customer-statement R29–R32) | A small set on the Tenant, written by a SystemAdmin with the tenant configuration: the name to print, an address, a contact line and one free line (for a registration number). Built with RP2 and read by every Customer document after it ("Once, not twice"). No logo in the first version | RP2 |
| Q5 | Does the statement replace the Customer Transactions Report or the Performance Report? Confirmed 2026-12-08 (customer-statement §2 Out, R27) | No. The statement lists the entries and prints the returns in one line. The Transactions Report stays the free-range list, with External accounts. The Performance Report stays the detail of the returns. The three share their reads | RP2 |
| Q6 | How does one instruction reach every Customer? Confirmed 2026-12-08 ([features/report-batches.md](../features/report-batches.md) R3, R7–R11, R31) | A Tenant-scoped instruction that names a Customer-scoped report and a period, and creates one ordinary execution per Customer. A record of the run keeps how many were made and which failed. Not one schedule per Customer made by the platform, which would leave hundreds of rows to edit | RP3 |
| Q7 | Is a report delivered? | Not in this plan. A report is ready on the Customer's Reports page, and the document claims no more. Delivery is a direction of its own, with email and the Customer's agreement | — |
| Q8 | One trade confirmation per fill or per order? Confirmed 2026-12-09 ([features/trade-confirmation.md](../features/trade-confirmation.md) R10, R21) | Per fill: a fill is one Transaction with one execution detail, and the Customer Portal already shows one row per fill. To check in the spec: the brokerage is charged once on the order's total gross (orders), so the spec must say what a fill's confirmation prints for it | RP4 |
| Q9 | Do event-made executions fill the report history? Confirmed 2026-12-09 ([features/trade-confirmation.md](../features/trade-confirmation.md) R25, R26) | They are kept out of the default lists of executions and found from their Transaction. The lists take a filter for the trigger | RP4 |
| Q10 | What does "by Adviser" mean for a past period? Confirmed 2026-12-10 ([features/funds-under-management-report.md](../features/funds-under-management-report.md) R15, R16, R33), and for RP6 ([features/fee-income-report.md](../features/fee-income-report.md) R13, R14, R33; accepted 2026-12-10) | The Adviser a Customer is assigned to when the report is made, said on the page, as the funds under management series does (valuation-history R4). A history of assignments is a later item | RP5, RP6 |
| Q11 | Do RP5 and RP6 have a Book-scoped form for an Adviser? Confirmed 2026-12-10 for RP5 ([features/funds-under-management-report.md](../features/funds-under-management-report.md) R1, R23): the report is the whole Tenant's, and the read answers an Adviser for their own Customers. Confirmed 2026-12-10 for RP6 too ([features/fee-income-report.md](../features/fee-income-report.md) R1, R23) | Not in the first version. A report has one scope. An Adviser has the Dashboard chart and the Adviser Balances Report; a second catalog row can follow | RP5, RP6 |
| Q12 | May a realised gain already printed change? | On a Custodial account it cannot once the day is not open. On an External account it can, after a backdated entry and a replay. The report prints when the ledger was read, as the FIF report does, and a closed period stops the change | RP8 |
| Q13 | Does a report of the firm also come as a file of rows? | Yes, later, as a second format of the same execution (CSV first), decided when RP5 or RP6 is looked at on a page. A Customer document stays PDF only. The spec of RP5 ships a PDF only: its rows are the answer of its route, and its page was looked at when it landed (2026-12-10) without deciding the question, which stays open for RP6 or a later item ([features/funds-under-management-report.md](../features/funds-under-management-report.md) §11 point 15). The spec of RP6 ships a PDF only too (2026-12-10): its rows are the answer of its route, its table by Customer is the first place a spreadsheet is the better reader, and its page was looked at when it landed (2026-12-10) without deciding the question, which stays open for a later item ([features/fee-income-report.md](../features/fee-income-report.md) §11 point 15). The spec of RP7 ships a PDF only too (2026-12-11) | — |
| Q14 | Do the portals keep one hard-coded form per report? | Yes for the items in the order: each adds at most one new shape (a period on `/reports`). A parameter schema on the catalog is worth it when the candidates open. RP1 to RP7 kept to it: each added at most one form, hard-coded. Not confirmed; to decide when a candidate opens | — |
| Q15 | One spec per item? | Yes, and a portal spec only where a page changes beyond a form. RP1 and RP3 may share a spec if RP3 is written right after RP1. RP1 to RP7 each had one Feature Spec and no portal spec, and RP3 did not share one with RP1. Not confirmed | — |

---

## 9. Recommended order and tracking

Each step depends only on earlier steps.

| Step | Item | Closes | Spec | Status |
| --- | --- | --- | --- | --- |
| 1 | RP1 a period in a report schedule | "A relative date in a report schedule" (valuation-history "Still open"); "A scheduled performance report" (performance-roadmap §7) | [features/report-schedule-period.md](../features/report-schedule-period.md) | landed 2026-12-08 |
| 2 | RP2 the Customer statement | "Content-type reports: what a client statement must contain" (future-plans §10); "Regulations 210 and 211 were not read" (performance-report §11): read for its spec, and the annual report they ask for is F5 | [features/customer-statement.md](../features/customer-statement.md) | landed 2026-12-08. Regulations 229Q, 210 and 211 read after the acceptance; the gaps are F1 to F6 |
| 3 | RP3 a statement for every Customer | — | [features/report-batches.md](../features/report-batches.md) | accepted 2026-12-08, landed 2026-12-09. It narrows one line of RP3: the two tax reports take no batch yet. By P11 a batch reaches only the Customers the report is turned on for |
| 4 | RP4 the trade confirmation | "Event-triggered executions" (adviser-portal-reports "Still open"); "Concrete event bindings" (reports §2 Out) | [features/trade-confirmation.md](../features/trade-confirmation.md) | accepted 2026-12-09, landed 2026-12-09. It refines two lines of RP4: the link from a trade to its document is an event key on the execution, not the stored parameters (§1.4), and a failed document can be made again by a TenantAdmin. By P11 a confirmation is made only for a Customer the report is turned on for |
| 5 | RP5 funds under management and their movement | — | [features/funds-under-management-report.md](../features/funds-under-management-report.md) | accepted 2026-12-10, landed 2026-12-10. It refines one line of RP5: the read is a route of its own beside the series, `GET /net-worth/funds-under-management/movement`, and it gives amounts and no return. Its page was looked at with the rich seed at the landing; Q13 is still open |
| 6 | RP6 fee income | — | [features/fee-income-report.md](../features/fee-income-report.md) | accepted 2026-12-10, landed 2026-12-10. It refines two lines of RP6: a period is cut by the day each record says, with the charges also shown by the month they are for, and the report prints the fees taken to date and not what is still in the trust account, which the platform does not know. The read is a route under the fee namespace, `GET /fees/income`. Its page was looked at with the rich seed at the landing; Q13 is still open |
| 7 | RP7 the Custodian Reconciliation Report | "A PDF report" (in-kind-transfers "Still open") | [features/custodian-reconciliation-report.md](../features/custodian-reconciliation-report.md) | accepted 2026-12-11, landed 2026-12-11. It answers the two points of RP7: one report per reconciliation, not one of both. It prints the named run or the newest, and a schedule after the daily run of 17:10 UTC files a run each day; a report whose run is not of its day says so. Every line is printed, the agreed ones too. Regulation 229T was not read again, so it claims none |

RP4 can run beside steps 2 and 3. RP7 can run at any point. RP5 and RP6 can change places. Every item of this roadmap's order has landed. The candidates RP8 to RP12 get a step when one is chosen, and the follow-ups F1 to F6 when their discussion splits them.

---

## 10. Existing documents each item touches

The documents each item's spec changed. The section "Changes to other docs" of the spec says what changed in each.

| Item | Documents |
| --- | --- |
| RP1 | reports, valuation-history, performance-report, customer-performance (a reader), adviser-portal-reports, customer-portal, api-design, architecture, domain-model, database-design, function-plan, future-plans, glossary |
| RP2 | reports, report-schedule-period, customer-performance (a reader), account-performance, performance-report, valuation-run (a reader), cost-on-a-past-day, custody-mode-grouping, tenants (Q4), back-office, demo-tenant-seed, rich-demo-seed, adviser-portal-reports, customer-portal, custodial-roadmap, api-design, domain-model, database-design, deployment, function-plan §6, future-plans, glossary |
| RP3 | reports, report-schedule-period, customer-statement, customer-performance, performance-report, valuation-run, customers, rich-demo-seed, adviser-portal-reports, adviser-portal-page-structure, customer-portal, api-design, architecture, domain-model, database-design, function-plan, future-plans, glossary |
| RP4 | reports, report-batches, orders, trade-settlement, broken-trade-retry, outbox, customer-statement, demo-tenant-seed, rich-demo-seed, adviser-portal-reports, adviser-portal-dashboard, customer-portal, api-design, domain-model, database-design, architecture, glossary, function-plan, future-plans |
| RP5 | reports, report-schedule-period, valuation-history, account-performance (the table of external flows, the legs of a set of accounts), customer-performance, performance-report, net-worth, bank-reconciliation, customer-statement, demo-tenant-seed, rich-demo-seed, adviser-portal-reports, bff-adviser-portal, bff-customer-portal, api-design, domain-model, database-design, function-plan §6, glossary, architecture, deployment, future-plans |
| RP6 | reports, report-schedule-period, funds-under-management-report, advisory-fee-accrual, advisory-fee-collection, trade-fees, trade-settlement, bank-reconciliation (the known differences), valuation-history, account-performance, customer-performance, customer-statement, demo-tenant-seed, rich-demo-seed, adviser-portal-reports, bff-adviser-portal, advisory-fee-roadmap, api-design, domain-model, database-design, function-plan §6, glossary, architecture, deployment, future-plans |
| RP7 | reports, in-kind-transfers, bank-reconciliation, report-schedule-period, demo-tenant-seed, rich-demo-seed, adviser-portal-reports, adviser-portal-dashboard, bff-adviser-portal, custodial-roadmap, api-design, domain-model, database-design, function-plan §6, glossary, architecture, deployment, future-plans |

---

## 11. Sources

Found on 2026-12-08. S2 and S3 are the primary sources. The legislation site refuses an automated fetch, so a person supplies the text when a spec needs it: S2 was supplied and read for RP2; S3 was not read. The summary in §2 comes from S1, S2, S4, S5 and S8. S3 was read on 2026-12-22, when the site answered a plain download, and nothing in §2 had to be corrected for it.

| # | Source | Read |
| --- | --- | --- |
| S1 | Financial Markets Authority, "Guide for providers of client money or property services", July 2024: <https://www.fma.govt.nz/assets/Guidance/Guide-for-providers-of-client-money-or-property-services.pdf> | Yes, the text of the PDF: "Bank account and custody reconciliations" (p. 7), "Reporting to clients" (p. 8) and the pages on custodians (pp. 12–17) |
| S2 | Financial Markets Conduct Regulations 2014 (LI 2014/326), version as at 1 July 2026: <https://www.legislation.govt.nz/secondary-legislation/pco-drafted/2014/326/en/latest/> | Yes, on 2026-12-08, from a PDF of the official version fetched by hand: regulation 5 ("address", "disclosure year"), regulations 210 to 212, regulations 229N to 229W, Schedule 21 clauses 34 and 37. Amendments after 1 July 2026 not checked |
| S3 | Financial Markets Conduct Act 2013, sections 431W and 431ZC to 431ZH | Yes, on 2026-12-22, after the reports of this plan landed: sections 431V to 431ZJ as at 2 November 2026, from a local copy. Client money and property are held on trust and apart from the provider's own (431ZC), accounted for (431ZD), recorded (431ZE), reported on in the prescribed way (431ZF) and used only as the client directs (431ZG). These duties are owed to a retail client and to every investor under a retail discretionary service; to another wholesale client only where the regulations say so (431Z(2)) |
| S4 | Inland Revenue, "Payers of interest - reporting requirements" (last updated 28 May 2024): <https://www.ird.govt.nz/income-tax/withholding-taxes/resident-withholding-tax-rwt/payers/investment-income-reporting/reporting-requirements/payers-of-interest> | Yes |
| S5 | Inland Revenue, "Payers of dividends - reporting requirements" (last updated 1 October 2026): <https://www.ird.govt.nz/income-tax/withholding-taxes/resident-withholding-tax-rwt/payers/investment-income-reporting/reporting-requirements/payers-of-dividends---reporting-requirements> | Yes |
| S6 | Inland Revenue, the payer's guides IR283 (RWT on interest), IR284 (RWT on dividends) and IR291 (NRWT), and the "Investment Income Reporting File Upload Specification" | No. Found only |
| S7 | Financial Markets Authority, "Discretionary investment management services": <https://www.fma.govt.nz/business/services/dims/> | Not again. It is S4 of [performance-roadmap.md](performance-roadmap.md) |
| S8 | Financial Markets Authority, "Effective Protection of Client Assets", September 2026: <https://www.fma.govt.nz/assets/Reports/Effective-Protection-of-Client-Assets.pdf> | Yes, the text of the PDF, "Custody reports" (pp. 10–11) and the fees (p. 15): reports sent to advisers before investors, portals that investors could not reach, no record of how an investor chose to receive reports, and custody fees described in different ways |
