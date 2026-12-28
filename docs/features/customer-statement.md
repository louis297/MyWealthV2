---
title: "Customer statement"
status: accepted
language: en
owner: ""
created: 2026-12-08
last_updated: 2026-12-28
related:
  - trade-confirmation.md
  - ../roadmaps/reports-roadmap.md
  - ../roadmaps/performance-roadmap.md
  - ../roadmaps/custodial-roadmap.md
  - ../future-plans.md
  - reports.md
  - report-schedule-period.md
  - report-batches.md
  - performance-report.md
  - customer-performance.md
  - account-performance.md
  - valuation-run.md
  - valuation-history.md
  - cost-on-a-past-day.md
  - account-valuation.md
  - transaction-source.md
  - deposit-matching.md
  - withdrawals.md
  - orders.md
  - trade-fees.md
  - advisory-fee-collection.md
  - interest-run.md
  - dividends.md
  - account-closure.md
  - custody-mode-grouping.md
  - tenants.md
  - demo-tenant-seed.md
  - rich-demo-seed.md
  - ../adviser-portal/adviser-portal-reports.md
  - ../customer-portal/customer-portal.md
  - ../backoffice/back-office.md
  - ../adr/0017-background-worker.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../glossary.md
  - fund-units.md
  - fund-dealing.md
  - fund-pricing-errors.md
  - fund-tax.md
---

# Customer statement

Item **RP2** of [reports-roadmap.md](../roadmaps/reports-roadmap.md), step 2 of its §9. It writes the roadmap's **Q2**, **Q3**, **Q4** and **Q5** as rules, and it opens the direction that [future-plans.md](../future-plans.md) §10 names "content-type reports: what a client statement must contain".

The **Customer statement** is a seventh entry in the reports catalog ([reports.md](reports.md)), scope `Customer`: a PDF of what the firm held for one Customer on the platform at the end of a period, and of everything that happened in that period. It prints the value at the start and at the end with the movement between, the holdings and the cash of each Custodial account on the last day, every cash entry and every security entry with where it came from or went, the income with the tax taken, and the fees in money with a total. It is the document a Customer keeps for a period. The Customer Transactions Report and the Performance Report stay as they are (Q5).

It has four parts. The catalog gains the report, with its parameters, its schedule side and its generator. A Tenant gains **firm details**, the lines a document for a Customer prints about the firm. The two performance reads gain one amount, the total of the fees, so that the PDF prints reads and works out no figure of its own (roadmap P1). Each portal gains a form, and the Back Office a group of fields.

New: catalog report `customer-statement` (one row, one script); four columns on `Tenants` (one script), `firmDetails` on the tenant item and on `POST /tenants` and `PUT /tenants/{id}`; the field `amounts.fees` on `GET /accounts/{id}/performance` and `GET /users/customers/{id}/performance`; the Application types of §7; the seventh grant and the firm details of the demo tenant; a form in each portal and a group on the tenant page of the Back Office. No route, table, permission, problem code, domain event, `TransactionType`, port, job or setting. No write to the ledger. No simulator change.

**Status is `accepted` (2026-12-08), landed 2026-12-08.** It is a build contract. Where the code and its tests are: §13. The twenty-two points of §11 were confirmed as recommended on 2026-12-08, and points 23 to 26, added when the regulations were read, were confirmed the same day. The docs listed in §12 were changed with the acceptance.

Two things the roadmap asks for before this spec were not done when it was accepted (point 1). Both were done before it landed:

- **Regulations 229Q, 210 and 211 of the Financial Markets Conduct Regulations 2014 were read after the acceptance**, on 2026-12-08, in the version as at 1 July 2026 (§14, S2). Four rules were then changed to meet regulation 229Q(1): the quantity held after each security entry (R11, R19), the custodian of the securities held (R17), a sentence about the assurance report (R16, statement 11), and the source or destination in the text of a fee, a tax and an interest entry (R22). §4.8 sets each paragraph of regulations 229Q to 229S and 210 to 212 against the rules. What the statement still lacks is listed in the reports roadmap, "Follow-ups from the regulations" (F1 to F6). Until those are done the statement prints no claim to be the report a regulation asks for (R27), and a firm must not use it as one.
- **The statement was looked at on a page** (roadmap P9) before it landed: the PDF of §1.1 and the statement of a rich-seed Customer for one quarter (§11, "Found on the page"). The sections and the words of §4.4 are rules. The widths of the columns and the page breaks are the PDF's.

---

## 1. Summary

| | Today | After this slice |
| --- | --- | --- |
| What the firm held for a Customer at the end of a period | Read per account from `GET /accounts/{id}/valuations/{date}`; on no document | Section 3 of a PDF: each Custodial account with its cash and each holding, with price, value, cost and unrealised gain (R17) |
| The entries of a period | The Customer Transactions Report: one row per Transaction and account, both custody modes, no balance | Also sections 4 and 5: one line per cash leg between an opening and a closing balance, one line per security leg, each with where it came from or went (R18–R22) |
| The fees a Customer paid, in money | The Fee column of the Customer Transactions Report; two sums of the performance read | Section 7: each fee with what it was worked out on, a total per kind and one total (R21, R28) |
| How the value moved | The Performance Report | Section 1: six lines that add up, and the return in one line (R15) |
| Who the firm is, on a document | "Tenant: {name}" | The firm details of the Tenant: a name to print, an address, a contact line and a free line (R29–R32) |
| A document for every period without asking | — | A schedule with a schedule period, one Customer per schedule (R8). One instruction for every Customer is roadmap RP3 |
| External accounts | In the Customer Transactions Report, marked | Named as not in the statement (R16, statement 3) |

The rule that distinguishes this slice: the statement prints three things that already exist, each as it is stored or read, and forms no figure but one: the quantity held after each security entry, which regulation 229Q(1)(a)(iii) asks for. The value figures are the performance of the Customer as read once. The holdings and the balances are stored valuations. The entries are the legs of the Transactions. The generator adds nothing else up; it checks that what it prints adds up (R11).

### 1.1 Worked example

The Customer of [customer-performance.md](customer-performance.md) §1.1, unchanged: reporting currency NZD, account **N1** "Everyday" in NZD and **U1** "US shares" in USD, both Custodial, valued through Sunday 5 July 2026, with the ledger T1 to T8 of that example. The Customer also has an External account, "Old broker". The names of the accounts, the bank and broker details and the firm details are made up here; the figures are those of that example.

On 8 July 2026 an Adviser asks for the statement of 15 June to 5 July 2026: the request sends `{ customerId, from: "2026-06-15", to: "2026-07-05" }`. The worker reads at 01:15 UTC.

**Section 1, the movement of the value**, each line a field of the performance read:

| Line | Amount (NZD) | Field |
| --- | --- | --- |
| Value at the start | 0.00 | `startValue` |
| Paid in | 63,460.00 | `amounts.moneyIn` |
| Paid out | −5,000.00 | `amounts.moneyOut` |
| Investment result before advisory fees | 1,526.69 | `amounts.gainBeforeAdvisoryFees` |
| Advisory fees | −25.11 | `amounts.advisoryFees` |
| Value at the end (2026-07-05) | 59,961.58 | `endValue` |

The lines add up: 0.00 + 63,460.00 − 5,000.00 + 1,526.69 − 25.11 = 59,961.58. Under the table: "Nothing was held for you before 2026-06-15."; the value by currency, NZD 38,852.25 and USD 12,145.76 at 1.7380 (row of 2026-07-03), 21,109.33; and "Return of the period, time-weighted, after advisory fees: 2.4703 %. Approximate: 2 day(s) could not be used. The Performance Report has the returns in detail."

**Section 3, what is held at the end of 5 July**, from the stored valuations of that day:

| Account | Line | Quantity | Price | Market value | Value | Cost | Unrealised gain |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Everyday (NZD) | Cash | | | | 17,952.25 | | |
| | `AAA` | 10,000 | 2.09 NZD (2026-07-03) | 20,900.00 NZD | 20,900.00 | 20,030.00 NZD | 870.00 NZD |
| | Total | | | | 38,852.25 | | |
| US shares (USD) | Cash | | | | 4,345.76 USD | | |
| | `BBB` | 50 | 156.00 USD (2026-07-03) | 7,800.00 USD | 7,800.00 USD | 7,510.00 USD | 290.00 USD |
| | Total | | | | 12,145.76 USD | | |

The cost of `AAA` holds the brokerage of its purchase, 20,000.00 + 30.00 (trade-fees R16). Under the blocks, from the Tenant's safekeeping accounts: "Securities quoted in NZD are held at Example Custody Limited." and "Securities quoted in USD are held at Example Custody Limited." (R17).

**Section 5, the security entries**: the purchase of `AAA` on "Everyday" is one line, +10,000 `AAA`, held after it 10,000, which is the quantity of section 3; the purchase of `BBB` on "US shares" is one line, +50 `BBB`, held after it 50 (R19).

**Section 4, the cash entries of "Everyday"**, one line per cash leg:

| Date | Ref | Entry | What | Amount (NZD) |
| --- | --- | --- | --- | --- |
| | | Opening balance | Opened 2026-06-15 | 0.00 |
| 2026-06-15 | 3f9a12c4 | Deposit | From J Smith, account ••••4821, reference "SMITH J 10482", value date 2026-06-15 | 60,000.00 |
| 2026-06-16 | 77b0e2d1 | Buy | 10,000 `AAA` at 2.00, trade date 2026-06-16, settlement date 2026-06-18, broker reference CN-55012 | −20,000.00 |
| 2026-06-16 | 77b0e2d1 | Brokerage | Charged by Demo Wealth Limited, worked out on 20,000.00 NZD | −30.00 |
| 2026-06-18 | a41c9e07 | Currency exchange | To US shares: 9,860.00 USD at 0.5800 USD per NZD | −17,000.00 |
| 2026-06-29 | c2d85b3e | Payment | To J Smith, account ••••4821, reference "WD-20481", value date 2026-06-29 | −5,000.00 |
| 2026-07-02 | e90f3a66 | Advisory fee | Charged by Demo Wealth Limited for 2026-06-15 to 2026-06-30 (16 days), worked out on an average value of 45,865.63 NZD | −17.75 |
| | | Closing balance (2026-07-05) | | 17,952.25 |

The opening balance, the six legs and the closing balance add up, and the closing balance is the `cash` of the stored valuation of 5 July, the first line of section 3. "US shares" has five legs, T3 to T5 and T8, between 0.00 and 4,345.76 USD.

**Section 7, the fees**: the two lines of brokerage (30.00 NZD and 10.00 USD) and the two advisory fees (17.75 NZD and 4.24 USD), then, in NZD: advisory fees 25.11, brokerage 47.25, total fees 72.36. The total is the new field `amounts.fees` (R28).

What the example shows:

- **The statement prints reads.** Every amount above is a field of the performance read, of a stored valuation or of a Transaction item. The 72.36 is not added up by the generator: the read gains it. The one count, the quantity held after a security entry, ends on the quantity of section 3.
- **Two views of one ledger agree.** The closing balance of section 4 is the cash of section 3, and the total of section 3, folded, is the value at the end of section 1. The generator checks both and makes no statement that fails the check (R11).
- **An entry can be traced.** The deposit names the payer and the bank's reference, the payment the payee and the reference sent, the trade the broker's reference (R22).
- **The account held elsewhere is named and left out.** "Old broker" is in statement 3 of section 2 and in no figure.
- **The statement is complete, and its return is approximate.** 29 and 30 June have no usable exchange rate, which touches the return and neither the start nor the end.

---

## 2. Scope

**In**

- Domain: firm details on `Tenant`; `Fees` on the amounts of a return
- Application: the binder, the request and schedule side, the content, the PDF and the generator of the report; `firmDetails` on the tenant commands and items; the two performance queries map `amounts.fees`
- Database: one script for the four columns of `Tenants`, one for the row in `Reports`
- Infrastructure: the demo seed and `TestSeed` grant the report and set the firm details of the demo tenant
- Adviser Portal and Customer Portal: the statement form; Adviser Portal: the schedule form. Back Office: the firm details on the tenant page
- Tests listed in §10

**Out**

- One instruction that makes a statement for every Customer: roadmap RP3, the report batch of [report-batches.md](report-batches.md) (accepted 2026-12-08, landed 2026-12-09). A schedule of this spec names one Customer (R3)
- Sending a statement by email or post, telling a Customer that one is ready, and a record that a Customer agreed to read statements in the portal: roadmap Q7, §7
- A claim that the statement is the report regulation 229Q, 210 or 211 asks for (R27). What it still lacks for one is in §4.8 and in reports roadmap F1 to F6
- The figures of External accounts (R16, R27; roadmap Q3)
- A logo, and any other field of the firm than the four of R29
- A chart, the value of each day, the return of each month and of each account: the Performance Report has them
- Interest and advisory fee accrued and not posted, the unpaid advisory fee, reserved cash and unsettled cash (R27)
- A statement of one account, and a statement per currency
- A data file beside the PDF, and a stored copy of the reads
- A period cut in New Zealand time (roadmap P8)
- A change to the Customer Transactions Report or the Performance Report (roadmap Q5)
- A change to any rule of account-performance or customer-performance other than the field of R28

---

## 3. Stories

1. As a Customer I find, after each quarter, a statement on my Reports page: what the firm holds for me, every entry, and what I paid in fees.
2. As a Customer I make the same statement for a period I choose.
3. As an Adviser or a TenantAdmin I make the statement of one of my Customers for a period, and I schedule it for each quarter.
4. As a reader I see on the first page who the firm is, which period the statement covers, what my accounts were worth at the start and at the end, and why the two differ.
5. As a reader I can trace an entry: a deposit to the payer and the bank's reference, a payment to the payee, a trade to the broker's reference.
6. As a reader I see each fee in money with what it was worked out on, and one total.
7. As a reader I am told which of my accounts are not in the statement, and what is not in a value.
8. As an auditor I make the statement of a past period again and get the same figures, and the file kept with the execution is what the Customer was given.
9. As a SystemAdmin I set the name, the address and the contact line a firm's documents print.
10. As an Adviser I cannot make the statement of another Adviser's Customer, and a firm cannot make it for another firm's (404).

---

## 4. Rules

### 4.1 The report in the catalog

| ID | Rule |
| --- | --- |
| R1 | **Catalog row.** Report `customer-statement` (PublicId `9a3d7e15-5c2b-4f80-b6e4-3d1f8a0c2e77`), name "Customer Statement", function "What the firm held for one customer on the platform at the end of a period and everything that happened in it: the value at the start and the end, the holdings and the cash, every entry with its source, the income, the tax and the fees.", scope `Customer`, allowed triggers `["manual","scheduled"]`, active. The script of §6 inserts it when no row has the code. A SystemAdmin grants it per Tenant like any report (reports R3); a new Tenant is not granted it. |
| R2 | **Access.** No new permission. As performance-report R7: `reports.customer.create` to request and to schedule, `reports.customer.read` to list and download; a TenantAdmin for any Customer of the Tenant, an Adviser for an assigned Customer, a Customer for themselves by request only (reports R5); any other `customerId`, a Customer of another Tenant, a missing one, a report that is not granted or not active → 404, not 403; missing / dead Bearer → 401, never 302; a SystemAdmin → 403. Ids are PublicId. An execution is seen as every Customer-scoped execution is (reports §8.1). The Customer gets the same PDF as staff. |
| R3 | **Manual and scheduled, one Customer per request or schedule.** No event trigger, and no run over every Customer of a Tenant or of an Adviser (roadmap RP3). A request by hand names two dates (R4). A schedule names a schedule period (R8). Each run of a schedule is an execution with two dates, the same record as a request ([report-schedule-period.md](report-schedule-period.md) R17, R18). One instruction for the Customers the statement is turned on for is a report batch, which makes one such execution per Customer ([report-batches.md](report-batches.md); accepted 2026-12-08, landed 2026-12-09). |

### 4.2 Parameters and the period

| ID | Rule |
| --- | --- |
| R4 | **Parameters of a request.** `{ "customerId": "uuid", "from": "2026-04-01", "to": "2026-06-30" }`, all three required: 400 `errors.customerId`, `customerId is required.`; 400 `errors.from`, `from is required.`; 400 `errors.to`, `to is required.` `from` and `to` are days, `yyyy-MM-dd`, both in the period. A value that is not a date, or of another type → 400 `errors.parameters`, `parameters are not valid.` Any other field → 400 `errors.parameters`, `unknown field.` (reports §6.2). `period` on a request → 400 `errors.period`, `period is for a schedule.` (report-schedule-period R8). The stored snapshot is `{ customerId, from, to }`. No `asOf`. |
| R5 | **Checked with the clock.** At the request, with the platform's clock, as performance-report R10 with its messages: `to` after the last final day (today less two days, UTC; valuation-run R4) → 400 `errors.to`; `from` after it → 400 `errors.from`; `from` after `to` → 400 `errors.from`, `from must be on or before to.`; more than 3,660 days → 400 `errors.from`, `A period covers at most 3,660 days.` |
| R6 | **Checked against the Customer.** After the scope check of R2, so that a caller who may not read the Customer gets 404 and learns nothing, the request checks the period with `CustomerPerformance.PeriodAsync`, as the Performance Report does (performance-report R11), and reads no day. A Customer with no Custodial account → 400 `errors.customerId`, `A statement is made for a customer with an account held on the platform.` A Customer whose Custodial accounts are not valued yet → 400 `errors.customerId`, `The accounts of this customer have not been valued yet.` `to` after the Customer's `valuedThrough`, or before the first day → 400 `errors.to` with the message of customer-performance R5. A `from` before the first day is not refused (R7). An Account that holds units of a managed fund is not valued past a day whose unit price is held, so a period that ends after that day is refused by the same check until the price is settled ([fund-units.md](fund-units.md) R36; accepted 2026-12-25, landed 2026-12-26). |
| R7 | **The period of the statement** (roadmap Q2) is the days `from` to `to` as they were asked for, UTC days. An entry is in the period when the UTC date of its Transaction's `bookedAt` is on or after `from` and on or before `to`, as the Customer Transactions Report counts (reports §9.1). The value figures are those of the performance of the Customer read with the same two dates. That read starts later than `from` when nothing was held before (customer-performance R5: a `from` before the first day, or an opening value of 0 with no money in on `from`). The statement then keeps the period asked for, prints the value at the start as the read gives it, 0.00, and says from which day something was held (R15). The entries are those of the period asked for in every case. |
| R8 | **The schedule.** A schedule takes `customerId` and `period`, both required, with the rules of report-schedule-period R3–R10: no `period` → 400 `errors.period`, `period is required.`; `from` or `to` on a schedule → 400 `errors.period`, `A schedule of this report takes period, not from and to.`; a Customer with no Custodial account → 400 `errors.customerId` with the message of R6, after the scope check. A Customer not valued yet is accepted. When the recurring job fires, the schedule side gives the job the snapshot `{ customerId, from, to }` with the first and the last day of the period (report-schedule-period R4, R17). The job checks nothing about the period: a run that comes before its period can be read ends as R9 says. |
| R9 | **A period that cannot be read at the job.** The generator binds the snapshot with the clock of its moment (R5) and reads the period. When the read refuses it, or the Customer has no performance to read, the execution is `Failed`, no file is written, and `ErrorMessage` holds the message of the refusal (report-schedule-period R21, R24). A failed run is not tried again (report-schedule-period R19). |

### 4.3 Generation

| ID | Rule |
| --- | --- |
| R10 | **What is read.** The generator takes the platform time as `readAt` and reads, in this order: (a) the performance of the Customer, `CustomerPerformance.ForPeriodAsync` with `from` and `to`, once; (b) the **accounts of the statement**, which are the entries of `accounts` of that read: the Custodial accounts expected on at least one day of the period (customer-performance R3, R18); (c) for each of them, the stored valuation with its lines of its **closing day** and the stored valuation of its **opening day**, as `GET /accounts/{id}/valuations/{date}` gives them (valuation-run R18, cost-on-a-past-day R24); (d) every Transaction booked in the period (R7) that has a leg on one of them, with its legs and details as the transaction item gives them (`TransactionLegReader`); (e) the Tenant's name, firm details and reporting currency, the Customer's name, the name and the custody mode of each Account of the Customer, the day each closed account was closed, the decimal places of the currencies, the symbol and the name of each Instrument, and, for each quote currency of a line of section 3, the custodian name of the Tenant's active safekeeping account in that currency (in-kind-transfers; a holding belongs to the safekeeping account of its Instrument's quote currency). It reads no price, no rate and no accrual of its own. |
| R11 | **The statement prints reads** (roadmap P1). Every amount, quantity, price, rate and date the PDF prints is a field of (a), (c) or (d). The generator adds nothing up, converts nothing and counts nothing, with one exception: the quantity held after each security entry (R19), which regulation 229Q(1)(a)(iii) asks for and no read gives. It carries that quantity from the stored valuation of the opening day, and the third check below proves it against the stored valuation of the closing day. It makes three checks before it writes a file, each only when every figure it needs is given: the six lines of R15 add up to the value at the end; for each account of the statement, the opening balance plus the cash legs listed equals the closing balance (R18); and, for each account of the statement and each Instrument of section 5, the quantity of the opening day plus the security legs listed equals the quantity of the closing day (R19), a missing line being a quantity of 0. When a check fails, the execution is `Failed` with `The figures of this statement do not add up: {which}.` and no file is written: a statement that does not add up is a fault of the ledger or of a read, and is not given to a Customer. |
| R12 | **Opening day and closing day of an account.** The closing day is `to`, or, for an account whose closure completed before `to`, the day its closure completed (valuation-history R6). The opening day is the day before `from`. An account whose first day is on or after `from` has no opening day: its opening balance is 0.00, and the line says "Opened {first day}". A stored valuation that is expected and missing is printed as "not available" and is left out of the check of R11. |
| R13 | **A read, and one stored copy.** As performance-report R15: generation writes the result file and the status of its execution and nothing else; the PDF is the only stored copy; the execution has no `asOf`. A later request for the same period is a new execution. For a period of stored days the stored valuations and the Transactions do not change (valuation-run R10, account-performance R28), so a later statement differs only as customer-performance R23 says for the figures in the reporting currency, and in the names, the firm details and the custodian names, which are those of the time it is made (roadmap P7). |
| R14 | **Status of the statement.** `Incomplete` when the status of the time-weighted return of the read is `OpeningIncomplete`, `ClosingIncomplete` or `FlowNotValued` (customer-performance R15): the value at the start, the value at the end or a payment has no figure. Otherwise `Complete`. The statement is made in each case and its execution is `Succeeded` (roadmap P3). The header and the footer of every page say which, and section 1 says why. A return that is approximate, has no solution or has no capital does not change the status: the line of R15 says it. Times and figures are printed as performance-report R17 says: an instant in UTC as `yyyy-MM-dd HH:mm UTC`, a day as `yyyy-MM-dd`, an amount with its currency's decimal places and a comma between thousands, an amount in the reporting currency without a code and any other with its code, a minus sign below 0, a quantity, a price and a rate with up to 8 decimal places and no trailing zeros, and a figure a read gives as `null` as "not available". |

### 4.4 What the PDF prints

The PDF is built in code with QuestPDF, A4 landscape with margins of 30 points, as the other Customer reports. It has a header, seven numbered sections in the order below, and a footer on every page with the Customer's name, "Customer Statement, {from} to {to}", "Page {n} of {m}" and, when the status is `Incomplete`, "Incomplete". The words of each sentence and label are those of this section.

| ID | Rule |
| --- | --- |
| R15 | **Header and section 1, "Summary".** The header: the firm block of R31; "Customer Statement"; "Customer: {name}"; "Period: {from} to {to}"; "Generated: {time}. Figures read at: {time}"; "All amounts are in {currency}, the reporting currency of {firm}, unless a currency code is written beside them. A day is a UTC date."; and "Status: Complete" or "Status: Incomplete. See section 1." Section 1 is a table of six lines, each a field of the read, in this order: "Value at the start ({opening day})" (`startValue`), or "Value at the start" when the read starts at the first day of the Customer and has no opening day (customer-performance R8); "Paid in" (`amounts.moneyIn`); "Paid out" (`amounts.moneyOut`, with a minus sign); "Investment result before advisory fees" (`amounts.gainBeforeAdvisoryFees`); "Advisory fees" (`amounts.advisoryFees`, with a minus sign); "Value at the end ({to})" (`endValue`). Under "Paid out", when `amounts.withholdingTax` is above 0: "of which tax withheld for you: {withholdingTax}". Under the table: "Nothing was held for you before {from of the read}." when the read starts at the first day of the Customer or after `from`; when the status is `Incomplete`, the sentence of its cause from the table "Incomplete" below; when the last day has a currency other than the reporting currency, one line per currency line of that day (`days[last].currencies`): the currency, its total, the rate with the date of its row, and the value in the reporting currency. Then the return, one line: "Return of the period, time-weighted, after advisory fees: {net returnPercent}." and, when it is approximate, "Approximate: {bridgedDays} day(s) could not be used."; or "Return of the period: not available." when it has no figure. Then "The Performance Report has the returns in detail." |
| R16 | **Section 2, "About this statement".** The statements of the table below, each printed as written, with `{firm}` the first line of the firm block. Statement 3 answers roadmap Q3: an External account is named and is in no figure. |
| R17 | **Section 3, "What we hold for you at the end of {to}".** One block per account of the statement whose closing day is `to`, in the order of `accounts` of the read, headed "{account name} ({currency})", from the stored valuation of `to`: a line "Cash" with `cash`; one line per stored line with the symbol and the name of the Instrument, the quantity, the price with its currency and the date of its row, the market value in the quote currency, the value in the Account's currency, the cost with its currency and the unrealised gain in the quote currency; then "Holdings" (`holdingsValue`) and "Total" (`total`). A line whose status is not `Valued` prints its value as "not available" with the label of its status below, and the block says "This account could not be valued in full." A line whose `costStatus` is not `Known` prints "not available" for the cost and the gain. There is no total of cost and none of gain (cost-on-a-past-day R17). Under the blocks: "The cost of a holding and its unrealised gain are in the currency the instrument is quoted in. The cost of a purchase holds its brokerage." Then one line per quote currency of the lines printed, in the order of the codes: "Securities quoted in {currency} are held at {custodian name}." with the name of R10 (e), or "The custodian of securities quoted in {currency} is not recorded." when the Tenant has no active safekeeping account in that currency (regulation 229Q(1)(c)(ii)). Then, for each account of the statement that was closed in the period: "{account name}: closed on {day}. Its entries are in sections 4 and 5." |
| R18 | **Section 4, "Cash entries".** One block per account of the statement, in the same order, headed as in R17. First "Opening balance ({opening day})", the `cash` of the stored valuation of the opening day, or the line of R12. Then one line per cash leg on the account of a Transaction of the period, ordered by `bookedAt`, then by Transaction, then by role (`Principal`, `Reinvestment`, `Fee`, `Tax`): the date; the reference of R23; the entry label of R22; what it is, by R22; and the signed amount in the Account's currency. Last "Closing balance ({closing day})", the `cash` of the stored valuation of the closing day. An account with no leg in the period prints "No entries in this period." between the two balances. A Reversal is a line on its own day, in its place by `bookedAt`: the balance is a ledger's, so an entry and its Reversal are both listed. A `UnitIssue` and a `UnitCancellation` each have their line, as a `Buy` and a `Sell` ([fund-dealing.md](fund-dealing.md) R21; accepted 2026-12-26, landed 2026-12-26). A `UnitCompensation` has its line too ([fund-pricing-errors.md](fund-pricing-errors.md) R30; accepted 2026-12-27, landed 2026-12-27). A `UnitCancellation` or a `UnitIssue` for the tax of a managed fund has no cash leg and no line here ([fund-tax.md](fund-tax.md) R32; accepted 2026-12-28, landed 2026-12-28). |
| R19 | **Section 5, "Security entries".** One line per security leg on an account of the statement of a Transaction of the period, in the order of R18: the date; the reference; the Account's name; the entry label; the symbol and the name of the Instrument; the signed quantity; "Held after", the quantity of that Instrument on that Account once the entry is made; and what it is, by R22. "Held after" is carried per Account and Instrument, in the order of the lines, from the quantity of the Instrument's line in the stored valuation of the opening day, or from 0 when the account has no opening day or that valuation has no line for it (regulation 229Q(1)(a)(iii); R11). When the stored valuation of the opening day is expected and not available, "Held after" is "not available" on every line of that account. With none: "No securities came in or went out in this period." There is no line for the opening or the closing quantity: section 3 has what is held at the end. The units issued and redeemed are listed here with the symbol of the unit ([fund-dealing.md](fund-dealing.md) R21; accepted 2026-12-26, landed 2026-12-26). And the units issued for a pricing error, at a cost of 0 ([fund-pricing-errors.md](fund-pricing-errors.md) R27; accepted 2026-12-27, landed 2026-12-27). And the units cancelled for tax or issued for a tax credit ([fund-tax.md](fund-tax.md) R32; accepted 2026-12-28, landed 2026-12-28). |
| R20 | **Section 6, "Income and tax".** One row per Transaction of type `Interest` or `Dividend`, and per Reversal of one, of the period on an account of the statement: the date; the Account's name; what it is ("Interest for {periodFrom} to {periodTo} ({days} days)", or "Dividend {symbol}: {quantity} at {amountPerShare} {currency} per share", without the amount per share when it is not given); the income before tax (the `Principal` leg); one cell per `Tax` leg with the label of its kind, its rate and its amount; the imputation credit of a dividend when above 0; and, for a reinvested dividend, the amount taken in shares and the quantity. Each amount is in the Account's currency. Then three sums of the read, in the reporting currency: "Income received, before tax" (`amounts.income`); "Tax withheld for you (RWT, NRWT and the tax of a managed fund)" (`amounts.withholdingTax`; the words of the last part: [fund-tax.md](fund-tax.md) R32, accepted 2026-12-28, landed 2026-12-28); "Tax kept by other countries" (`amounts.foreignTax`). With no row: "No income was paid in this period." Under it: "This is not a tax statement. The Tax Year Income Summary has the income of a tax year." |
| R21 | **Section 7, "Fees".** One row per `Fee` cash leg of the period on an account of the statement, and per Reversal of one: the date; the Account's name; the fee ("Advisory fee" for the kind `Advisory`, "Brokerage" for `Brokerage`); what it was charged on ("{Buy or Sell} {quantity} {symbol}" for brokerage; "{periodFrom} to {periodTo} ({days} days)" of the charge for an advisory fee); "Worked out on", the `basisAmount` of the fee detail with its currency and that currency's decimal places, which is the gross amount of the trade or the average value of the charge; and the fee, the amount of the leg in the Account's currency. Then three sums of the read, in the reporting currency: "Advisory fees" (`amounts.advisoryFees`), "Brokerage" (`amounts.tradeFees`) and "Total fees" (`amounts.fees`, R28). With no row: "No fee was charged in this period." Under it: "A fee in another currency is counted in the totals at the exchange rate of its day. An advisory fee is charged for a calendar month after it has ended." |
| R22 | **What an entry is** (roadmap RP2, "what source prints"). The label and the text of a leg come from its role, the type of its Transaction and the detail the Transaction carries, by the table "Entries" below. A part whose field is `null` is left out with its words. Where the table has no row for a combination, the label is the type and the text is the memo. |
| R23 | **The reference of an entry** is the first 8 characters of the PublicId of its Transaction, as written. Every leg of one Transaction has the same reference, in sections 4 to 7. A Reversal names the reference of its original. It is what a person at the firm searches a Transaction by. The trade confirmation of a fill prints the same reference ([trade-confirmation.md](trade-confirmation.md) R19; accepted 2026-12-09, landed 2026-12-09). |
| R24 | **Reversals.** A Reversal has the label "Reversal" and the text "Of {reference of the original}, {date of the original}: {text of the original leg}". Its legs have the opposite signs (account-performance R8). In sections 6 and 7 it is a row with negative amounts. A reversed entry is not marked: its Reversal is the mark, in the period it was booked in. |
| R25 | **A transfer and a currency exchange between two accounts of the statement** are a line in each account (R18), each naming the other account. They are in no line of section 1: the read counts them as internal (customer-performance R11). Statement 9 says so. |
| R26 | **An empty period.** A Customer with no entry in the period gets the statement: sections 1 to 3 as always, and the sentences of R18 to R21 for no rows. |
| R27 | **What the statement does not print.** No figure of an External account. No chart, no value of a day, no return of a month or of an account, no money-weighted return and no return before the advisory fee: the Performance Report has them. No interest and no advisory fee accrued and not posted, no unpaid advisory fee, no reserved cash and no unsettled cash: they are figures of now and not of the last day of a period, and statement 6 says what is not in a value. No list of the exchange rates of the days: the rates of the last day are in section 1, and the Performance Report of the same period lists every rate. No tax the Customer owes. No statement that it is the report a regulation asks for, and no name of a regulation (roadmap P5): §4.8 lists what it still lacks for one. |

Statements of R16, in this order:

| # | Statement | When |
| --- | --- | --- |
| 1 | "This statement shows what {firm} held for you on the platform at the end of {to}, and every entry in your accounts from {from} to {to}. It is not advice and it is not a tax statement." | Always |
| 2 | "Check it against your own records. If a holding or an entry is not what you expect, tell {firm}." and, when the firm details have a contact line, that line after it | Always |
| 3 | "This statement covers the accounts held on the platform. Not in this statement:" and one line per External account of the Customer, "{name}: held elsewhere. Your adviser records it from outside statements. The platform has not checked its figures." | The Customer has an External account |
| 4 | "A day is a UTC date. An entry is listed on the day it was booked. The values are those of the end of each day." | Always |
| 5 | "A holding is valued at the latest price on or before the day. Section 3 shows the price and its date. A value in another currency is converted to {currency} at the exchange rate of its own day." | Always; the last sentence only when a currency other than the reporting currency is in the period |
| 6 | "Not in any value: interest earned and not yet paid, a dividend announced and not yet paid, an advisory fee earned by your adviser and not yet collected, and an advisory fee that is owed and unpaid." | Always |
| 7 | "Investment result before advisory fees is what your holdings and your cash earned or lost: changes of prices and of exchange rates, and income, less brokerage and tax kept by other countries." | Always |
| 8 | "Tax withheld for you from interest and dividends (RWT and NRWT), and units cancelled for the tax of a managed fund, are part of Paid out: they were taken for Inland Revenue." ([fund-tax.md](fund-tax.md) R32; accepted 2026-12-28, landed 2026-12-28) | `amounts.withholdingTax` is above 0 |
| 9 | "Money moved between your own accounts on the platform is listed in each account in section 4. It is neither paid in nor paid out in section 1." | `flows` of the read has a leg with the effect `Internal` |
| 10 | "The stored values of the days in this statement do not change. A statement made later for the same period can differ only when the reporting currency of the firm was changed, or when an exchange rate was added for a day the firm has not closed." | Always |
| 11 | "You may ask {firm} for a copy of its latest assurance report: the report of an independent auditor on how {firm} holds and records the money and investments of its clients." | Always |

Sources for the statements: account-valuation and valuation-run R8 for 5; account-performance R12 for 6, R23 for 7, R11 for 8; customer-performance R11 for 9, R23 for 10; custody-mode-grouping R15 for the words of 3; regulation 229Q(1)(e), with regulations 229U and 229V, for 11. No sentence is a quotation.

Entries of R22. `{…}` is a field of the transaction item, and `{firm}` the first line of the firm block; a deposit is a `TransferIn` with a bank receipt detail, a payout a `TransferOut` with a payment detail. Each text names where the money came from or went, as regulation 229Q(1)(b)(ii) asks: a payer or payee, a broker's reference, the other account, the firm for a fee and for interest, Inland Revenue or the paying country for a tax.

| Leg | Label | Text |
| --- | --- | --- |
| `Principal`, a deposit (`bankReceipt`) | Deposit | "From {payerName}, account {payerAccount}, reference "{reference}", value date {valueDate}" |
| `Principal`, a payout (`payment`) | Payment | "To {payeeName}, account {payeeAccount}, reference "{reference}", value date {valueDate}" |
| `Principal` or security leg, a `Buy` or `Sell` with `execution` | Buy / Sell | "{quantity} {symbol} at {price}, trade date {tradeDate}, settlement date {settlementDate}, broker reference {brokerReference}" |
| `Principal` or security leg, a `Buy` or `Sell` without `execution` | Buy / Sell | "{quantity} {symbol}" and the memo |
| `Principal` or security leg, a `UnitIssue` or a `UnitCancellation` (`unitDealing`) | Units issued / Units redeemed | "{units} units of {managedFundName} ({symbol}) at {unitPrice}, pricing day {pricingDay}" ([fund-dealing.md](fund-dealing.md) R21; accepted 2026-12-26, landed 2026-12-26) |
| Security leg of a `UnitIssue` with `pricingErrorCompensation` | Units issued for a pricing error | "{units} units of {managedFundName} ({symbol}), at no cost" ([fund-pricing-errors.md](fund-pricing-errors.md) R27; accepted 2026-12-27, landed 2026-12-27) |
| Security leg of a `UnitCancellation` or a `UnitIssue` with `fundTax` | Units cancelled for tax / Units issued for a tax credit | "{units} units of {managedFundName} ({symbol}) at {unitPrice}, quarter to {to}" ([fund-tax.md](fund-tax.md) R32; accepted 2026-12-28, landed 2026-12-28) |
| `Principal`, a `UnitCompensation` with `pricingErrorCompensation` | Compensation for a pricing error | "{managedFundName}" ([fund-pricing-errors.md](fund-pricing-errors.md) R28; accepted 2026-12-27, landed 2026-12-27) |
| `Fee`, kind `Brokerage` | Brokerage | "Charged by {firm}, worked out on {basisAmount} {currency}" |
| `Fee`, kind `Advisory` | Advisory fee | "Charged by {firm} for {periodFrom} to {periodTo} ({days} days), worked out on an average value of {basisAmount} {currency}" |
| `Principal`, an `Interest` | Interest | "Paid by {firm} for {periodFrom} to {periodTo} ({days} days)" |
| `Principal`, a `Dividend` | Dividend | "{symbol}: {quantity} at {amountPerShare} {currency} per share, paid {paymentDate}" |
| `Reinvestment` and the security leg of a `Dividend` | Dividend reinvested | "{reinvestedQuantity} {symbol} at {reinvestmentPrice}" |
| `Tax`, kind `Rwt` or `Nrwt` | RWT / NRWT | "Withheld for Inland Revenue: {ratePercent} % on {basisAmount} {currency}" |
| `Tax`, kind `ForeignWithholding` | Foreign tax | "Withheld by the paying country: {ratePercent} % on {basisAmount} {currency}" |
| Cash leg of an `InternalTransfer` | Transfer | "To {other account}" or "From {other account}" |
| Cash leg of an `FxConversion` | Currency exchange | "To {other account}: {amount of the other leg} {its currency} at {rate} {quoteCurrency} per {baseCurrency}", or "From {other account}: …" |
| Security leg of a `Split`, `Bonus` or `Scrip` (`corporateAction`) | Split / Bonus issue / Scrip issue | "{ratioNew} for {ratioHeld}, ex-date {exDate}" |
| Security leg of a `StockIn` or `StockOut` with `inKindTransfer` | Transfer in / Transfer out | "{From or To} {counterpartyName}, account {counterpartyAccount}, settled {settlementDate}, custodian reference {custodianReference}" |
| A leg of an `Opening` or `OpeningHoldings` with `migration` | Opening balance | "From {previousProvider}, as at {asOfDate}" |
| `Principal` of a `CloseOut` | Account closure | "Remainder written off when the account was closed" |
| A leg of an `Adjustment` | Adjustment | "{reason label}: {memo}", with the labels of adjustments R23 |

Incomplete (R15), by the status of the time-weighted return of the read:

| Status | Sentence |
| --- | --- |
| `OpeningIncomplete` | "The value at the start is incomplete: on {opening day} a holding had no price, or a currency had no exchange rate." |
| `ClosingIncomplete` | "The value at the end is incomplete: on {to} a holding had no price, or a currency had no exchange rate. Section 3 shows what could not be valued." |
| `FlowNotValued` | "A payment in or out could not be converted to {currency}, so not every amount of this table is available." |

Labels of the status of a stored line (R17): `NoPrice` "No price"; `StalePrice` "The price was too old"; `NoRate` "No exchange rate"; `StaleRate` "The exchange rate was too old"; `PriceBeforeCorporateAction` "The price is from before a share change"; `NegativeQuantity` "The quantity is below 0".

### 4.5 The total of the fees

| ID | Rule |
| --- | --- |
| R28 | **`amounts.fees`.** The amounts of the period of `GET /accounts/{id}/performance` and of `GET /users/customers/{id}/performance` (account-performance R23, customer-performance R17) gain `fees`: `advisoryFees + tradeFees`, in the currency of the other amounts, `null` when either is `null`. An entry of `accounts` on the Customer's read has it too, as it has the other amounts. Nothing else of the two reads changes: no return, status, refusal or rounding. It is worked out where the other amounts are, in `AccountReturn.Compute`. |

### 4.6 Firm details

| ID | Rule |
| --- | --- |
| R29 | **Firm details** (roadmap Q4). A Tenant has four optional texts, the lines a document for a Customer prints about the firm: `name`, the name to print, at most 200 characters; `address`, at most 400 characters in at most 4 lines; `contact`, one line, at most 200 characters; `note`, one free line, at most 200 characters, for example a registration number. Each is stored trimmed, and a text that is empty after trimming is stored as none. A Tenant that was created before this slice has none of them. The name a document prints for the Tenant is also read for a disclosure line, as `firm` ([advice-disclosure.md](advice-disclosure.md) R37; accepted and landed 2026-12-23). |
| R30 | **Written with the Tenant.** `POST /tenants` and `PUT /tenants/{id}` (`tenants.manage`, a SystemAdmin) take an optional `firmDetails`: `{ name, address, contact, note }`. Omitted or `null` on PUT leaves the four as they are. When it is sent, it replaces all four: a member that is omitted, `null` or blank clears that text. Too long, more than 4 lines in `address`, or a line break in another member → 400 `errors.FirmDetails`. The tenant item carries `firmDetails` with the four members, each a string or `null`, on `GET /tenants`, `GET /tenants/{id}` and `GET /tenants/by-code/{code}` with their access as it is (tenants R1), so a TenantAdmin and an Adviser read their firm's details and do not write them. PUT takes `rowVersion` as today (tenants R13). No domain event. |
| R31 | **The firm block.** A document that prints it prints, in this order: `firmDetails.name`, or the Tenant's `Name` when it is not set; each line of `address`; `contact`; `note`. A text that is not set is left out. A document is made whatever is set: with nothing set the block is the Tenant's name. |
| R32 | **Who prints it.** The Customer Statement, in its header (R15), and every later document that speaks for the firm to a Customer, by its own spec ("Once, not twice"). The Trade Confirmation is the second ([trade-confirmation.md](trade-confirmation.md) R19; accepted 2026-12-09, landed 2026-12-09). The six reports of today do not change: they print "Tenant: {name}". The Funds Under Management Report prints "Tenant: {name}" too: it is the firm's own paper and no document for a Customer ([funds-under-management-report.md](funds-under-management-report.md) R32; accepted 2026-12-10, landed 2026-12-10). So does the Fee Income Report ([fee-income-report.md](fee-income-report.md) R32; accepted 2026-12-10, landed 2026-12-10). |

### 4.7 Entry points and seeds

| ID | Rule |
| --- | --- |
| R33 | **Adviser Portal, the statement form.** On the Customer page, Reports tab, "Run" of the report shows a select "Period" and, under it, a line with the dates the choice sends. With `D` the last final day (today less two days, UTC), the choices are "Last quarter" (selected), "Last half year", "Last month" and "Last year", each the latest whole calendar period whose last day is on or before `D`, with its first and its last day; and "Choose dates", which shows two date inputs, "From" and "To", both required, with no date after `D` offered. The line reads "{from} to {to}". Generate sends `{ reportId, parameters: { customerId: <page customer>, from, to } }`, always with both dates. A 400 is shown at the form with the server's message. History shows "{from} to {to}" as the parameters summary, as it does for any snapshot with two dates. The page contract is [adviser-portal-reports.md](../adviser-portal/adviser-portal-reports.md), a new row D120 (§12). |
| R34 | **Adviser Portal, the schedule form.** "New schedule" offers the report by the rule of today. Its schedule form is the period form of adviser-portal-reports D119, with one difference: "Last quarter" is selected when the form opens for this report. "Run on day", the cron and the cells of the table of schedules are those of D119. |
| R35 | **Customer Portal.** On the Reports page, the form of R33 with `customerId` set to the Customer themselves. No schedule controls. A scheduled statement is in the Customer's History with its two dates, like any execution. The page contract is [customer-portal.md](../customer-portal/customer-portal.md), a new row C99 (§12). |
| R36 | **Back Office.** The tenant page `/tenants/{id}` shows the firm details and its edit form gains a group "Firm details" with four fields: "Name on documents", "Address" (a text area of 4 lines), "Contact line" and "Other line". Every `PUT /tenants/{id}` of the page carries `firmDetails` with the four values. Under the group: "Printed on documents for customers. Leave the name empty to print the name of the tenant." `/tenants/new` has the same group, empty. A 400 on `errors.FirmDetails` is shown at the group. The page contract is [back-office.md](../backoffice/back-office.md), a new row BO36 (§12). |
| R37 | **Grants and the demo firm.** `webapi --seed-demo` and `TestSeed` grant `customer-statement` to the demo tenant with the six reports they grant today (demo-tenant-seed R8): seven grants, by the same rule, so a run on a demo tenant that has six adds the seventh. They also set the firm details of the demo tenant when none of the four is set: address "1 Example Street", "Wellington 6011", "New Zealand"; contact "Questions about this document: statements@demo.example"; note "Demo firm. Not a real provider."; no name, so the Tenant's name is printed. A demo tenant whose firm details a SystemAdmin has set is left as it is. Other tenants are not auto-granted. |

Policies: none added.

### 4.8 Against the regulations

Regulations 229Q to 229S (a custodian's information to a client) and 210 to 212 (a DIMS that is a retail service), read on 2026-12-08 in the version as at 1 July 2026 (§14, S2), set against the rules of this spec. "F" points to "Follow-ups from the regulations" in the [reports roadmap](../roadmaps/reports-roadmap.md), where each gap waits. The table is a reading for design, not legal advice; whether a firm is a custodian or a DIMS provider is its own question (roadmap §2).

| Regulation | What it asks | Here | Gap |
| --- | --- | --- | --- |
| 229Q(1)(a) | Each transaction in financial products of the period: its date, the issuer's name, the number and the class of the products, and the balance of that class held for the client after it | Section 5: date, symbol and name of the Instrument, signed quantity, "Held after" (R19) | An Instrument has a symbol and a name, and no issuer or class of its own (F3) |
| 229Q(1)(b) | Every entry of the period in a ledger of client money, each with a date and references that identify its source or destination and let it be traced | Section 4, one line per cash leg (R18), with the reference of R23 and the text of R22 | None found |
| 229Q(1)(c) | What is held now: the issuer, the number and the class of the products, and the name of the custodian or sub-custodian that holds them, if known | Section 3 (R17) with the custodian line | Issuer and class (F3) |
| 229Q(1)(d) | The fees, if any, the custodian charged for client money or client property held for the client | Section 7 lists every fee the platform charges (R21). The platform charges no fee for holding | An interest margin the firm keeps is not shown (F4) |
| 229Q(1)(e) | A statement that the client may ask for the latest assurance report | Statement 11 (R16) | None |
| 229Q(2)(a) | Prepared as at the last day of the period | R7, R12, R13 | None |
| 229Q(2)(b) | Given or sent to the client's address within 20 working days after the period | Not in this slice: a statement is on the Customer's Reports page (§2 Out) | Delivery (F1) |
| 229Q(3) | A period of 6 months or shorter, as the custodian decides, while the person is a client; a shorter one ending on the day the person stops being one | Any period by hand (R4); a schedule of a quarter or a half year (R8, R34) | The last period, ending on the day a Customer stops being a client, is not made by itself (F2) |
| 229R | In place of 229Q(2) and (3): the information on an electronic facility on a substantially continuous basis, with the client's agreement and access, stating the date it was prepared, for a period from the start of the client relationship to not earlier than 48 hours before | The Customer Portal makes a statement for any period up to the last final day (R35), and its header says when it was made and read (R15) | No record of the client's agreement, and the longest period is 3,660 days (F1) |
| 229S | Information of 229Q(1) on a written request, within 10 working days | A person makes the statement by hand (R2) | No record of the request or of the time taken (F1) |
| 210(2) | Each transaction of a DIMS for the investor: issuer, number and class, price per product, total amount, date | Section 5 and the text of R22 (price from the execution detail); the amount in section 4 | Issuer and class (F3); a trade without an execution detail has no price (F5) |
| 210(3) | The holdings and the cash at the end of the period | Section 3 (R17) | Issuer and class (F3) |
| 210(4) | Income; percentage-based charges; other charges; individual action fees; corporate actions | Section 6 (R20); the advisory fee in section 7 (R21); a split, a bonus or a scrip issue in section 5 (R22). The platform charges no other charge and no individual action fee. Brokerage is a trading expense (Schedule 21 clause 37), not required, and listed | None found |
| 210(5) | When someone else makes the information available for the licensee, for example a custodian, a statement saying so with that person's name and role | The firm block names the Tenant (R31) | When the custodian and the DIMS licensee are two firms (F5) |
| 210(6), 210(7) | On request, within 5 working days: the value of each product with its basis and date, and the total | Section 3 has price, date and value; statement 5 says the basis | Not offered as its own request (F5) |
| 211 | The annual information of a DIMS: strategy, returns of the year and of 5 years, a bar graph, holdings and values, cash, income, charges as a percentage, a pie graph, a reminder | Not this report | A report of its own (F5) |
| 212 | 210 by an electronic facility with agreement, or sent within 20 working days of each quarter; 211 within 20 working days of the disclosure year | As 229Q(2)(b) and 229R | Delivery (F1) |

---

## 5. Domain

| Type | Kind | Change |
| --- | --- | --- |
| `FirmDetails` | Value (new) | `Name`, `Address`, `Contact`, `Note`, each a text or none, with the limits of R29. `FirmDetails.Create` trims, turns an empty text into none and refuses a text that is too long, an address of more than 4 lines and a line break outside the address |
| `Tenant` | Entity (existing) | Gains `FirmDetails` and `SetFirmDetails(details)`. `Create` leaves the four empty. No event |
| The amounts of `AccountReturn` | Value (existing) | Gain `Fees` (R28). No formula of account-performance changes |
| `Report`, `TenantReport`, `ReportSchedule`, `ReportExecution` | Existing | No change. The catalog gains a row, not a type |

Invariants:

- A firm detail is never an empty text: it is set or it is none.
- `Fees` is `AdvisoryFees + TradeFees`, and none when either is none.
- A statement prints no figure of an External account.
- For an account of the statement whose stored valuations of the opening and the closing day are given: opening `cash` + the cash legs of the period = closing `cash`, and, for each Instrument, the opening quantity + the security legs of the period = the closing quantity.
- `startValue + moneyIn − moneyOut + gainBeforeAdvisoryFees − advisoryFees = endValue`, when each is given (account-performance R23).

Domain events: none.

Update [domain-model.md](../domain-model.md) in the same change.

---

## 6. Database

| Table | Change | Index / FK |
| --- | --- | --- |
| `Tenants` | Add `FirmName nvarchar(200) NULL`, `FirmAddress nvarchar(400) NULL`, `FirmContact nvarchar(200) NULL`, `FirmNote nvarchar(200) NULL`. Existing rows get `NULL` | None |
| `Reports` | One row, `customer-statement` (R1), inserted when no row has the code | None |
| `ReportSchedules`, `ReportExecutions` | none. `ParametersJson` holds `{ customerId, period }` on a schedule and `{ customerId, from, to }` on an execution | — |

Scripts: `database/schema/0075_firm_details.sql` and `database/schema/0076_customer_statement.sql`, or the next free numbers when they are built.

The generator reads what `CustomerPerformance` reads (customer-performance §6), `StoredValuations` and `StoredValuationLines` by `UQ_StoredValuations_AccountId_ValuationDate` for at most two days per account, the Transactions of the period with their legs and details, `AccountClosures`, `Tenants`, the active `SafekeepingAccounts` of the Tenant in the quote currencies of section 3, and the names of R10. Nothing is stored but the file and the status of the execution.

Update [database-design.md](../database-design.md) in the same change. Do not add EF migrations.

---

## 7. Application use cases

| Kind | Name | Change |
| --- | --- | --- |
| Command | `CreateTenant`, `UpdateTenant` (existing) | Take `firmDetails` (R30). |
| Query | `GetTenants`, `GetTenantById`, `GetTenantByCode` (existing) | The item carries `firmDetails` (R30) |
| Query | `GetAccountPerformance`, `GetCustomerPerformance` (existing) | Map `amounts.fees` (R28) |
| Static | `CustomerStatementBinder` (new, `src/Application/Reports/CustomerStatement`) | `Code` `customer-statement`. A request, a schedule or a stored snapshot → the binding and the snapshot, with the checks of R4, R5 and R8 |
| Service | `CustomerStatementReportRequests` (new) | `IScheduledReportRequests` for the code: binds a request and a schedule, makes the Customer scope check every Customer report makes, calls `CustomerPerformance.PeriodAsync` for R6, keeps a schedule inside the caller's scope and visible by its `customerId`, and prepares the run of R8 with `SchedulePeriods.Resolve` |
| Service | `CustomerStatementSourceReader` (new) | Reads (b) to (e) of R10 for a performance read into the record `CustomerStatementSources`: the stored valuations of the opening and the closing day of each account, the Transactions of the period through `TransactionLegReader`, the names, and the custodian name of each quote currency. No figure is formed here |
| Static | `CustomerStatementReport` (new) | `Build(read, sources, snapshot, generatedAt, readAt)` → the content of the PDF as plain records: the header with the firm block, the seven sections, the quantity held after each security entry, and every sentence and label of §4.4. It makes the three checks of R11 and returns the failure as data. No I/O. The one place the words of the statement are chosen |
| Static | `CustomerStatementPdf` (new) | `Render(content)` → the PDF bytes, with QuestPDF. Layout only |
| Service | `CustomerStatementReportGenerator` (new) | `IReportGenerator` for the code: R9, R10, then `Build` and `Render`; a failed check of R11 ends as a refusal with its message. Registered in `AddReports` |
| Command | `RequestReport`, `CreateReportSchedule`, `UpdateReportSchedule`, `DisableReportSchedule`; job `ReportJob` | No change. Each resolves the report's request side or generator by its code (reports §7.1) |
| Seed | `DemoCatalog.ReportCodes`, `DemoTenantSeed` | Gain `customer-statement` and the firm details of R37 |

Where each rule lives:

| Rule | Where |
| --- | --- |
| The form of the parameters and the checks by the clock (R4, R5, R8) | `CustomerStatementBinder` |
| Scope and the checks against the Customer (R2, R6) | `CustomerStatementReportRequests`, with `CustomerPerformance.PeriodAsync` |
| Which accounts, days and Transactions (R7, R10, R12) | `CustomerStatementSourceReader` |
| The status, every sentence and label, the lines of each section, the quantity held after each security entry, the three checks (R11, R14–R27) | `CustomerStatementReport.Build` |
| Pages, tables, footer | `CustomerStatementPdf` |
| The total of the fees (R28) | `AccountReturn.Compute` |
| The limits of the firm details (R29) | `FirmDetails.Create` |

---

## 8. API

No new route.

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| POST | `/reports/request` | `reports.customer.create` | 202 `{ "id" }` | 400 / 401 / 403 / 404 |
| POST | `/reports/schedules` | `reports.customer.create` | 201 `{ "id" }` with `{ customerId, period }` | 400 / 403 / 404 |
| PUT | `/reports/schedules/{id}` | `reports.customer.create` | 204 | 400 / 403 / 404 / 409 |
| GET | `/reports/executions`, `/reports/executions/{id}` | `reports.customer.read` | 200, `parameters` `{ customerId, from, to }`, no `asOf` | as reports §8 |
| GET | `/reports/executions/{id}/download` | `reports.customer.read` | 200 `application/pdf` | 403 / 404 / 409 |
| GET | `/accounts/{id}/performance`, `/users/customers/{id}/performance` | `accounts.read` | 200, the item with `amounts.fees` | unchanged |
| POST | `/tenants` | `tenants.manage` | 201 `{ "id" }`; optional `firmDetails` | 400 `errors.FirmDetails` added |
| PUT | `/tenants/{id}` | `tenants.manage` | 204; optional `firmDetails` | 400 `errors.FirmDetails` added |
| GET | `/tenants`, `/tenants/{id}`, `/tenants/by-code/{code}` | unchanged | 200, the item with `firmDetails` | unchanged |

### 8.1 Bodies

`POST /reports/request`, for the second quarter of a year:

```json
{
  "reportId": "9a3d7e15-5c2b-4f80-b6e4-3d1f8a0c2e77",
  "parameters": {
    "customerId": "<customer publicId>",
    "from": "2026-04-01",
    "to": "2026-06-30"
  }
}
```

`POST /reports/schedules`, a statement of each quarter on the 3rd day after it:

```json
{
  "reportId": "9a3d7e15-5c2b-4f80-b6e4-3d1f8a0c2e77",
  "parameters": {
    "customerId": "<customer publicId>",
    "period": "LastQuarter"
  },
  "cron": "0 9 3 1,4,7,10 *",
  "isActive": true
}
```

`firmDetails` on `PUT /tenants/{id}`, beside the fields of today, and on the tenant item:

```json
{
  "firmDetails": {
    "name": "Demo Wealth Limited",
    "address": "1 Example Street\nWellington 6011\nNew Zealand",
    "contact": "Questions about this document: statements@demo.example",
    "note": null
  }
}
```

The amounts of §1.1 on `GET /users/customers/{id}/performance`, with the new field last:

```json
{
  "amounts": {
    "moneyIn": 63460.00, "moneyOut": 5000.00, "withholdingTax": 0.00,
    "advisoryFees": 25.11, "tradeFees": 47.25, "income": 0.00, "foreignTax": 0.00,
    "gain": 1501.58, "gainBeforeAdvisoryFees": 1526.69,
    "fees": 72.36
  }
}
```

### 8.2 Errors

All refusals are ordinary validation (400 with `errors`, no problem `code`).

| Case | Response |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| A SystemAdmin on a report route; a Customer on a schedule verb | 403 |
| A Customer of another Tenant, an unassigned Customer or another Customer; a missing id; the report not granted or not active | 404, not 403 |
| No `customerId`, `from` or `to` on a request | 400 `errors.customerId` / `errors.from` / `errors.to` (R4) |
| `from` or `to` not a date; an unknown field | 400 `errors.parameters` |
| `period` on a request | 400 `errors.period`, `period is for a schedule.` |
| `to` or `from` after the last final day; `from` after `to`; more than 3,660 days | 400 `errors.to` / `errors.from` (R5) |
| A Customer with no Custodial account | 400 `errors.customerId`, `A statement is made for a customer with an account held on the platform.` |
| A Customer not valued yet, on a request | 400 `errors.customerId`, `The accounts of this customer have not been valued yet.` |
| `to` after the Customer's `valuedThrough`, or before the first day | 400 `errors.to` (R6) |
| A schedule with no `period`; with `from` or `to`; with a wrong name | 400 `errors.period` (R8, report-schedule-period R9) |
| A firm detail too long, an address of more than 4 lines, a line break outside the address | 400 `errors.FirmDetails` |

A period that ends on an incomplete day and a payment with no value are not errors: the request is accepted and the statement says so (R14). A check of R11 that fails, and a period that cannot be read at the job, are `Failed` executions with a stored message; no route returns the message (reports §8.1).

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these rules.

---

## 9. UI

| Portal | Page | Change |
| --- | --- | --- |
| Adviser Portal | Customer page, Reports tab | The statement form (R33) and its schedule form (R34). Contract: adviser-portal-reports D120 |
| Customer Portal | Reports page | The statement form (R35). Contract: customer-portal C99 |
| Back Office | `/tenants/{id}`, `/tenants/new` | The group "Firm details" (R36). Contract: back-office BO36 |

Neither BFF changes: both proxy `/reports`, and the form reads nothing new. No page of a portal shows a statement; the document is the PDF.

### 9.1 Seeds and hosting

- The two scripts run with the schema applicator on the next start of `webapi` or `worker`. The report is active and granted to nobody; every Tenant has no firm details.
- The demo tenant on the VPS gets the grant and its firm details when an operator runs `webapi --seed-demo` again ([deployment.md](../deployment.md) §12). `TestSeed` does both in Development on the next start.
- The rich seed does not change (rich-demo-seed): its Custodial accounts have a year of stored days, funding, trades, interest and advisory fees (rich-demo-seed R19–R21, R30), which is what a statement shows. It gets no schedule of the statement, as it got none with a period (report-schedule-period, point 17).
- A stored line stored before [cost-on-a-past-day.md](cost-on-a-past-day.md) landed has no cost (`NotRecorded`), so a statement that ends on such a day prints "not available" for the cost.
- An account that holds an NZX or Tokyo instrument is incomplete on every day in Development ([known issue](../known-issues/eodhd-nz-jp-coverage.md)), so a statement of such a Customer is `Incomplete` and says why.
- No change to AppHost, `compose.yml` or any setting.

---

## 10. Tests

Suggested layout; the tests are the executable form of §4.

| Project | Where | Assert |
| --- | --- | --- |
| Domain.UnitTests | `Entities/TenantFirmDetailsTests` | R29: each limit; trimming; an empty text is none; 4 lines and 5 lines; a line break in a one-line text; `SetFirmDetails` replaces all four |
| Domain.UnitTests | `Performance/` (the existing tests of the amounts) | R28: `Fees` of the two worked examples (72.36 for customer-performance §1.1); none when a part is none; a reversed fee lowers it |
| Application.UnitTests | `Reports/CustomerStatement/CustomerStatementBinderTests` | R4, R5, R8: each field and each 400 with its message; the snapshot of a request, of a schedule and of a run; `period` refused on a request and dates refused on a schedule |
| Application.UnitTests | `Reports/CustomerStatement/CustomerStatementReportTests` | R11–R27, on the content, with §1.1 as the fixture: the header with each form of the firm block (R31); the six lines and each line under them; each statement and its condition, statement 11 always; the blocks of section 3 with a line that is not valued and a line with no cost; the custodian line of each quote currency, and the line for a currency with no active safekeeping account; the lines of section 4 between the two balances, in order, for both accounts; "Held after" of section 5, from the opening day, from 0 for an account opened in the period, and "not available" when the opening valuation is missing; an account opened in the period, one closed in the period, one with no entry; every row of the table "Entries", with a field that is `null` left out; a Reversal in each section; the rows and the sums of sections 6 and 7; an empty period; each status; each of the three checks of R11 failing |
| Application.UnitTests | `Reports/CustomerStatement/CustomerStatementPdfTests` | The PDF of §1.1 read with PdfPig: the firm block, the section titles in order, the six lines, the two balances of each account, the three fee sums, the footer of each page |
| Application.FunctionalTests | `Performance/GetAccountPerformanceTests`, `GetCustomerPerformanceTests` (existing fixtures) | R28: `amounts.fees` on the two routes and on an entry of `accounts`; the field lists |
| Application.FunctionalTests | `Tenants/` | R30: `firmDetails` on create and update, on the three reads; omitted leaves it, sent replaces all four, blank clears; each 400; a TenantAdmin reads it by code and cannot write it (403) |
| Application.FunctionalTests | `Reports/CustomerStatement/RequestCustomerStatementTests` | R2–R6: 202 and the snapshot; each 400 of §8.2 with its message; a Customer with External accounts only and one not valued yet; `to` after `valuedThrough`; a `from` before the first day accepted; the report not granted → 404 |
| Application.FunctionalTests | `Reports/CustomerStatement/ScheduleCustomerStatementTests` | R8, R9: 201 with `period` and the item of the list; each 400; with a fixed clock, a run on the 3rd has the dates of the quarter, `Scheduled`, and succeeds; a run on the 1st is `Failed` with its message and no file; a request by hand with the dates of a scheduled execution gives the same snapshot |
| Application.FunctionalTests | `Reports/CustomerStatement/GenerateCustomerStatementTests` | R10–R14, with the world of customer-performance §1.1 and an External account with entries: the execution succeeds and the PDF holds the figures of §1.1; no figure and no entry of the External account is in it; a period that ends on an incomplete day is `Succeeded` and `Incomplete`; an account closed in the period; a second run of the same period gives the same content; the generation writes nothing but its file and its status |
| Application.FunctionalTests | `Reports/CustomerStatement/RequestCustomerStatementAccessTests` | R2: no Bearer → 401 not 302; a TenantAdmin, the assigned Adviser and the Customer → 202, and each sees the execution and downloads it; an unassigned Adviser, another Customer and an unknown id → 404; a SystemAdmin → 403; a Customer on a schedule verb → 403; the two-tenant fixture: another Tenant's Customer → 404 on a request and on a schedule, and its execution is not seen |
| Infrastructure.IntegrationTests | All of it (the change touches `database/schema/`); `AppliedSchema/ReportsSchemaTests`, `TestSeedReportsTests`, the tenants schema tests | The four columns; the catalog row of R1; seven grants of the demo tenant and a second run adds none; the firm details of the demo tenant set once and left when set (R37) |
| Adviser Portal | Customer page tests | R33, R34: each choice of "Period" sends its two dates, with a fixed clock; "Choose dates" refuses a date after the last final day; a 400 at the form; the schedule form opens with "Last quarter" |
| Customer Portal | Reports page tests | R35: the same form sends `customerId` of the Customer |
| Application.FunctionalTests | `BackOffice/` | R36 (BO36): the group shows the item's values; Save sends `firmDetails` with the other fields; the group on `/tenants/new`; a 400 at the group |

No Simulator.Tests: the simulator does not change. The new functional fixtures are `[Parallelizable]`.

Not asserted by a test: how the statement looks on a page. Before the slice landed, the PDF of §1.1 and the statement of a rich-seed Customer for one quarter were looked at as page images, and every total of the second was checked against `GET /users/customers/{id}/performance` for the same period (roadmap RP2, "Worked example"; P9). What was found is in §11, "Found on the page".

---

## 11. Locked in this spec

No new ADR. The report follows [ADR 0017](../adr/0017-background-worker.md) as every report does.

| Item | Lock |
| --- | --- |
| The report | Catalog code `customer-statement`, scope `Customer`, manual and scheduled, one Customer per request or schedule |
| Parameters | `customerId`, `from` and `to`, all required on a request; `customerId` and `period` on a schedule |
| What is printed | The performance of the Customer as read once, the stored valuations of the opening and the closing day of each account, and the legs of the Transactions of the period. No figure is formed but the one count below |
| Accounts | The Custodial accounts expected on a day of the period. An External account is named and is in no figure |
| The checks | The six lines add up; each account's cash entries add up to its closing balance; each account's security entries add up to its closing quantity of each Instrument. A failed check is a `Failed` execution |
| The one count | The quantity held after each security entry, carried from the stored valuation of the opening day and proved by the third check (regulation 229Q(1)(a)(iii)) |
| New figure | `amounts.fees` on both performance reads |
| Firm details | Four optional texts on the Tenant, written by a SystemAdmin, printed by the statement |
| The PDF | A4 landscape; a header with the firm block, seven sections; no chart |
| Tables, permissions, problem codes, events, ports, jobs, routes | None |

### Points confirmed

Each point states the recommendation, written into the rules above, and the alternative. All twenty-two were confirmed as recommended on 2026-12-08.

1. **The statement is made without the regulations read, and claims nothing** (R27; roadmap RP2 "Reads before the spec", P5). Recommended: accept the spec as the platform's own statement, with regulation 229Q, 210 and 211 open, as the performance report was. The content follows the guide: the transactions of the period, every entry of client money with a reference to its source or destination, the fees in money with a total, a point in time (§14, S1). Alternative: hold this spec in `review` until a person supplies the text of regulation 229Q, and check §4.4 against it first. That is the safer order if a firm is to use the statement as its custodian report. Later the same day the text was supplied and read; points 23 to 26 and §4.8 are the result, and the statement still claims nothing.
2. **Any two dates on a request, both required** (R4, R7; roadmap Q2). Recommended: a statement names its period, so its snapshot always has two dates and the same request gives the same statement (roadmap P7). The Performance Report lets a date be left out and resolves it when the worker runs; a statement "to the last valued day" would be a different document each day. Alternative: optional dates with the meaning of the read.
3. **At most 3,660 days, as the read** (R5). Recommended: one limit for the read and for its reports. A statement of ten years is long and still correct. Alternative: at most 366 days, since the guide speaks of periods of six months or shorter.
4. **The period asked for is kept when nothing was held at its start** (R7). Recommended: a statement of a quarter says it covers the quarter, and a line says from which day something was held. Alternative: print the period of the read, as the Performance Report does in "Period reported".
5. **External accounts are named and left out** (R16, R27; roadmap Q3). Recommended: the firm holds nothing of them and has checked none of their figures (roadmap P4), and a document that speaks for the firm as a holder of assets must not carry them. The Customer Transactions Report lists their entries. Alternative: a last section with the stored valuation of each External account when `to` is a closed day, marked as recorded from outside statements.
6. **Three reads, no statement read, and one new field** (R10, R11, R28; roadmap P1). Recommended: the roadmap gives RP2 no read of its own. The value figures, the stored valuations and the transaction items each have a route a person can check the PDF against. Only the total of the fees is on no read, and the two performance reads gain it, as they gained `months` for the Performance Report. Alternative: a new read `GET /users/customers/{id}/statement` that returns the whole content as JSON, which is the three reads again under one name; or the generator adds the two fee sums, which breaks P1 for one number.
7. **One line per cash leg, between two stored balances** (R18). Recommended: the guide asks for "all entries made in a ledger of client money", and a leg is an entry. The brokerage of a trade and the tax of an interest payment are then lines of their own, and nothing is summed per row. The two balances are stored valuations, so the generator checks the legs against them and forms no balance. Alternative: one row per Transaction and account with Fee and Tax columns, as the Customer Transactions Report; or a running balance on each line, which is a figure no read has.
8. **A failed check is a `Failed` execution** (R11; roadmap §5.1). Recommended: by the rules of the ledger the checks cannot fail for a Custodial account, because a stored day takes no later entry (outside-date-booking R27). A failure means a fault, and a statement that does not add up must not reach a Customer. Alternative: make the statement with a mark on its first page.
9. **A statement is made when its last day is incomplete** (R14; roadmap RP2 "Also decide"). Recommended: as the performance report: what is missing is a finding. The holdings, the cash and the entries are still what was held and what happened, and the first page says what has no value. Alternative: refuse at the request, which needs the day read there, and leaves a Customer with one stale price without a statement.
10. **Two statuses, and the return in one line** (R14, R15). Recommended: the status speaks about the value at the start and the end. An approximate return is said on its own line and does not make a statement of holdings "approximate". Alternative: the three statuses of the Performance Report.
11. **The firm details: four texts on the Tenant, written by a SystemAdmin** (R29, R30; roadmap Q4). Recommended: as the roadmap. They are built once here and read by every later document. Columns on `Tenants`, because they are four values of one row that are read with it. Alternative: a table of their own, for a history of the details; or written by the TenantAdmin of the firm in the Adviser Portal, which needs a page and a rule for who may change what a Customer document says.
12. **A statement is made when no firm detail is set** (R31). Recommended: the block is then the Tenant's name, and a firm that has not been set up yet can still look at a statement. Alternative: refuse a request until an address and a contact line are set.
13. **The other six reports keep "Tenant: {name}"** (R32). Recommended: this slice changes no report that exists (roadmap Q5). Alternative: every Customer-scoped report prints the firm block from now on.
14. **The demo tenant gets made-up firm details** (R37). Recommended: a statement of the demo firm then shows the block, and the note says it is not a real provider (roadmap P10). Alternative: no seeded details.
15. **The reference of an entry is the first 8 characters of the Transaction's PublicId** (R23). Recommended: a statement line then points at one Transaction, which an auditor needs to test a statement against the records (roadmap P7), and a full id does not fit a column. Alternative: no reference; or a short number of its own on each Transaction, which is a new column.
16. **What an entry prints, by its detail** (R22). Recommended: the table "Entries": the bank's reference and the masked account for money, the broker's reference for a trade, the period for interest and for an advisory fee, the counterparty for a transfer in kind. The source kind is not printed as a word: `BankFeed` says nothing to a Customer. Alternative: also a column with the source kind.
17. **Accrued and unpaid advisory fees are not listed** (R27; roadmap RP2 "Also decide"). Recommended: `accruedAdvisoryFee` and `unpaidAdvisoryFee` are figures of now, and a statement is of its last day and must come out the same when it is made again. Statement 6 says they are in no value. Alternative: a line "At the time this statement was made" with the two amounts, marked as not of the period.
18. **Fees: each fee in its account's currency, three sums in the reporting currency** (R21). Recommended: the guide expects the fees "in dollar value" with a total. The fee that was taken is in the account's currency, and one total across currencies needs the fold of the read. Alternative: totals per currency only, which needs a new sum per currency.
19. **Brokerage is listed as a fee, though it is also in the cost of a purchase** (R17, R21). Recommended: it is money the Customer paid, and the sentence under section 3 says the cost holds it. Alternative: only the advisory fee in section 7, and brokerage in the entries alone.
20. **No chart, A4 landscape** (§4.4; roadmap RP2 "Also decide"). Recommended: the statement is a list, and the Performance Report of the same period has the three charts. Landscape because the entry lines need the width and the other Customer reports have it. Alternative: the value chart of the Performance Report on the first page; or A4 portrait, the usual form of a statement, decided when it is looked at on a page.
21. **The form offers a quarter first, then a half year, a month, a year and two dates; the schedule form opens with "Last quarter"** (R33, R34; roadmap Q2). Recommended: a quarter is what the regulator encourages and a half year the longest period the guide names. The named choices are whole calendar periods up to the last final day, as the "Last quarter" of the Performance Report form. Alternative: "Last month" first, as the schedule form of the other reports.
22. **One spec for the statement and the firm details** (roadmap Q4, Q15). Recommended: the firm details have no reader but the statement yet, and are judged on its first page. Alternative: the firm details in a spec of their own, built first.

### Points added when the regulations were read

Added on 2026-12-08, after the acceptance, when the text of regulations 229Q, 210 and 211 was read (S2). The user asked for what belongs to this slice to be written into it and the rest into the roadmap. Each states the decision and the alternative. The user confirmed all four on 2026-12-08.

23. **The quantity held after each security entry, carried by the generator and checked** (R11, R19; regulation 229Q(1)(a)(iii)). Decided: the regulation asks for the balance of a class of products after each transaction, and no read gives it. The generator starts from the stored quantity of the opening day and adds the legs in order, and a third check proves the result against the stored quantity of the closing day, as the cash entries are checked against the closing balance. It is the one figure the generator forms, and it is a count of legs it already prints. Alternative: a new read of holdings after each Transaction (roadmap P1 in full), which is a route and its tests for one column; or no column, and no 229Q report.
24. **The custodian of the securities from the Tenant's safekeeping accounts** (R10, R17; regulation 229Q(1)(c)(ii)). Decided: a holding belongs to the safekeeping account of its Instrument's quote currency, which names the custodian, so one line per currency says who holds the securities. The name is the one of the active account when the statement is made, as the firm details are (R13). Alternative: the name per holding line, which repeats it; or a custodian name per Tenant, which a firm with two custodians cannot use.
25. **A sentence about the assurance report, always** (R16, statement 11; regulation 229Q(1)(e)). Decided: a firm that holds Customers' money and investments on the platform is a custodian, and the sentence costs nothing when it is not. Alternative: a Tenant setting that turns it on.
26. **The text of an entry names where the money came from or went** (R22; regulation 229Q(1)(b)(ii)). Decided: a fee says the firm charged it, interest that the firm paid it, a tax that it was withheld for Inland Revenue or by the paying country. The other rows already name a payer, a payee, the other account or a broker's reference. Alternative: rely on the reference of R23 alone, which a person at the firm can trace and the Customer cannot.

Two glossary terms are new: **Customer statement** and **Firm details**, in [glossary.md](../glossary.md). A third, **Assurance report**, came with point 25.

### Found while writing

- **The regulations were read after the acceptance.** Roadmap RP2 asks for regulation 229Q, and regulations 210 and 211, before this spec. The spec was written from the guide (S1) and accepted; the text of the regulations was supplied later the same day (S2). Regulation 229Q(1) has five paragraphs, and the guide quotes two. The other three asked for the quantity held after each transaction, the name of the custodian, and a sentence about the assurance report; points 23 to 25 add them. §4.8 sets every paragraph against the rules.
- **Regulation 229Q(1)(d) is about fees for holding.** The platform charges none: the advisory fee is for advice and brokerage is a trading expense. Section 7 lists both because the guide expects the fees in dollars with a total. An interest margin the firm keeps (interest-run, point 6) is the one charge that touches client money and is not on the statement (roadmap F4).
- **Brokerage is not required for a DIMS** (Schedule 21 clause 37 makes it a trading expense, outside "other charges"), and is listed. The Financial Markets Authority expects it, so that the cash can be followed.
- **The guide asks for more than a document.** A report is given to the client's own address not later than 20 working days after the period, and a portal counts only when the client agreed by a positive answer (S1 pp. 14–16). The platform sends nothing and records no agreement (roadmap Q7). A statement is on the Customer's Reports page for a Customer who looks.
- **A Customer has a name and an email and no postal address.** The statement prints the name. An address of the Customer belongs with delivery.
- **Staff can make a statement and a Customer cannot change one.** The guide wants a report that no party in the chain can alter. A result file is written once by the `worker`, and no route changes or deletes it (reports §6.3). An Adviser can make a new statement of the same period; each is an execution with its own time.
- **"Paid out" holds the tax withheld.** `moneyOut` counts RWT and NRWT (account-performance R23). The six lines only add up with it, so the statement prints the read's figure and names the part (R15, statement 8).
- **The reads had no total of the fees.** `advisoryFees` and `tradeFees` are two amounts; R28 adds the third.
- **The brokerage of a purchase is in two places**: a `Fee` leg, and the cost of the holding (trade-fees R16). The unrealised gain of section 3 is therefore after the brokerage of the purchase.
- **A cost has no total and is in the quote currency** (cost-on-a-past-day R15, R17). Section 3 cannot print "your total gain", and does not.
- **The value at the end and the totals of section 3 meet only through the fold.** Each account's total is in its own currency; the value at the end is their fold. Section 1 prints the lines of the fold of the last day so that a reader can follow it.
- **A fee or a tax in another currency does not add up to the sums below it** on the page: the rows are in the Account's currency, the sums in the reporting currency at the rate of each day. The sentence of R21 says so.
- **An entry on a Custodial account is booked at the platform's time** (custody-modes R10), so the date of a deposit on the statement is the day the platform booked it. The bank's value date is in its text.
- **A Reversal and its original can lie in two periods.** Each statement lists the one booked in its period, and the Reversal names the reference and the date of the original (R24).
- **The cron of a quarterly schedule is in UTC and the quarter is cut in UTC** (roadmap P8). A deposit made on the morning of 1 July in New Zealand is booked on 30 June UTC and is in the second quarter.
- **reports §8.1 names two scopes for the `scope` filter of the lists**, and R4 there names three. Found by report-schedule-period; not changed here.
- **The page was not drawn when the spec was written.** It was drawn before the slice landed ("Found on the page" below). This spec fixes sections, lines and words, and leaves widths and page breaks to the PDF.

### Found on the page

Looked at on 2026-12-08, before the landing, as page images: the PDF of §1.1 from the generation tests (three pages), and the statement of the rich-seed Customer with the most entries, from 2026-09-07 to 2026-12-06 (two pages), made by a test that was not kept.

- **Every total of the rich-seed statement is the performance read's.** Value at the start 281,106.50, paid in 19,021.67, investment result 3,564.18, value at the end 303,692.35, a return of 1.3387 % and fees of 0.00, as `GET /users/customers/{id}/performance` gives them for the same two days. Its three checks held (R11), and each quantity held after an entry ends on the quantity of section 3.
- **A section title was left alone at the foot of a page.** The change made for it before the landing had no effect, which was found on 2026-12-23. A title, and the heading of an account, is now one item with the start of what follows it, and both move to the next page when they do not fit.
- **Short columns of figures touched the next column** ("Held after" ran into "What"). A column is now at least 8 characters wide and each cell keeps 8 points to its right.
- **The entries of the rich seed's Custodial accounts carry no detail.** The seed enters them by hand on External accounts and then makes the accounts Custodial (rich-demo-seed), so a deposit is "TransferIn" with its memo and a trade has no broker's reference or brokerage. The table "Entries" prints the type and the memo, as R22 says for a combination with no row. A statement of an account the platform runs end to end prints the texts of the table.
- **The tenants of the tests have no safekeeping account**, so their statements say "The custodian of securities quoted in NZD is not recorded."; the rich seed's says "Securities quoted in NZD are held at Simulator Custody."
- **Amounts are set at the left of their columns**, as in the Performance Report. Left as it is.

Still open, not this slice:

- What the statement lacks for regulations 229Q and 210, and the reports of regulation 211: reports roadmap F1 to F6 (§4.8), before a firm uses the statement as the report they ask for
- The words of the statements, read by a person who advises clients
- Delivery, an address of a Customer, and the record that a Customer agreed to read statements in the portal (roadmap Q7)
- External accounts on a statement for a closed day (roadmap Q3)
- A logo and a history of the firm details
- Accrued income and fees at the end of a period, as figures of a day
- A statement cut in New Zealand time
- The firm block on the other Customer reports

---

## 12. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-12-08), except the rows marked "with the code", which changed at the landing (2026-12-08). Each changed rule now says that it landed.

| Doc | Change |
| --- | --- |
| [reports-roadmap.md](../roadmaps/reports-roadmap.md) | §9 row 2: accepted. §8: Q2 to Q5 confirmed, with the rule ids. RP2: its spec and what it decided beyond its lines. §1.2: the row of the firm's details |
| [reports.md](reports.md) | Intro: a seventh report. §6 and §6.1: the script, the seeded code and PublicId, triggers `manual` and `scheduled`, seven demo grants. §7.1: the parameters `{ customerId, from, to }` and, on a schedule, `{ customerId, period }`. A new §9.2e "Customer Statement" that points here. §10: the statement form. §12 "First reports" and "Triggers in phase". History row |
| [report-schedule-period.md](report-schedule-period.md) | R16 and §2 Out: the Customer statement takes `period` by this spec. History row |
| [account-performance.md](account-performance.md) | R23 and §8.1: `amounts.fees`. History row |
| [customer-performance.md](customer-performance.md) | R17 and §8.1: `amounts.fees`. §7: the statement as a caller of `PeriodAsync` and of `ForPeriodAsync`. History row |
| [performance-report.md](performance-report.md) | None. Checked at acceptance: it prints `advisoryFees` and `tradeFees` as today and no total of the two |
| [tenants.md](tenants.md) | A new rule R24, firm details, that points here, with the Domain member, the four columns and the bodies. §8.1: `firmDetails` on the item. History row |
| [valuation-run.md](valuation-run.md), [cost-on-a-past-day.md](cost-on-a-past-day.md) | valuation-run R25 and cost-on-a-past-day R27: the Customer statement as a reader of a stored valuation and its lines. History row |
| [custody-mode-grouping.md](custody-mode-grouping.md) | R15: the statement names an External account, with the words of the note, and prints none of its figures (R16 here). History row |
| [adviser-portal-reports.md](../adviser-portal/adviser-portal-reports.md) | Backend prerequisites: seven seeded reports and the new PublicId. A new section "Customer Statement" with D120: the form of R33, the schedule form of R34, and its tests. D119: "Last quarter" selected for `customer-statement`. History row |
| [customer-portal.md](../customer-portal/customer-portal.md) | A new section "Customer Statement" with C99. "Reports page (field bindings)": the statement form, `from` and `to` required. History row |
| [back-office.md](../backoffice/back-office.md) | A new section "Firm details" with BO36 (R36). History row |
| [demo-tenant-seed.md](demo-tenant-seed.md) | R8: a seventh grant and the firm details of the demo tenant (R37). History row. With the code: §1, R12, §10 and §11, the counts and the log line |
| [rich-demo-seed.md](rich-demo-seed.md) | None. Checked at acceptance: §9 lists workflow statuses, and the seed gets no schedule of the statement (§9.1 here) |
| [deployment.md](../deployment.md) | With the code: the demo seed step writes seven report grants and the firm details |
| [api-design.md](../api-design.md) | The reports catalog: `customer-statement`, its parameters and its 400 cases. The two performance reads: `amounts.fees`. Tenants: `firmDetails`. Change log |
| [domain-model.md](../domain-model.md) | `FirmDetails` on `Tenant`; `Fees` on the amounts of a return; a seventh catalog row is data, not a type. Change log |
| [database-design.md](../database-design.md) | The two scripts; the four columns of `Tenants`; the catalog row and seven demo grants. Change log |
| [function-plan.md](../function-plan.md) §6 | With the code: the Customer Statement beside the Performance Report |
| [future-plans.md](../future-plans.md) | §10: "what a client statement must contain" is this spec; delivery and the regulations stay |
| [glossary.md](../glossary.md) | "Customer statement" and "Firm details": accepted. "Statement balance" and "Bank statement line": not a Customer statement. "Performance report": "a statement of account" points to the new term. "Demo seed": the seventh grant and the firm details. "Tenant / Firm / Client": not the firm details |
| [features/README.md](README.md), [../README.md](../README.md) | The status. "Current work" of the README names this spec |

Changed again on 2026-12-08, when the regulations were read (points 23 to 26):

| Doc | Change |
| --- | --- |
| [reports-roadmap.md](../roadmaps/reports-roadmap.md) | §2 from the text of the regulations; RP2 "Reads before the spec" done; a new list "Follow-ups from the regulations", F1 to F6; §7, §9 and §11 (S2 read, S8 added) |
| [glossary.md](../glossary.md) | "Assurance report", new. "Customer statement": what it prints now |
| [performance-report.md](performance-report.md) | §11: regulations 210 and 211 read; the annual DIMS report is roadmap F5 |
| [custodial-roadmap.md](../roadmaps/custodial-roadmap.md) | D12: the interest margin on a Customer document is roadmap F4 |
| [features/README.md](README.md), [../README.md](../README.md) | The regulations read; what stays open |

---

## 13. Where the code and its tests are

| Part | Code | Tests |
| --- | --- | --- |
| `amounts.fees` (R28) | `src/Domain/Performance/AccountReturn.cs` (`ReturnAmounts.Fees`), `src/Application/Performance/PerformanceDtos.cs` | `tests/Domain.UnitTests/Performance/AccountReturnTests.cs`, `CustomerReturnTests.cs`, `AccountReturnNoValueTests.cs`; `tests/Application.FunctionalTests/Performance/GetAccountPerformanceTests.cs`, `GetCustomerPerformanceTests.cs` |
| Firm details (R29–R31) | `src/Domain/ValueObjects/FirmDetails.cs`, `src/Domain/Entities/Tenant.cs`, `src/Application/Tenants/FirmDetailsRule.cs`, the two tenant commands and `TenantDto`; `database/schema/0075_firm_details.sql` | `tests/Domain.UnitTests/Entities/TenantFirmDetailsTests.cs`, `tests/Application.FunctionalTests/Tenants/TenantFirmDetailsTests.cs`, `tests/Infrastructure.IntegrationTests/AppliedSchema/TenantsFirmDetailsSchemaTests.cs` |
| Catalog row, grants, demo firm (R1, R37) | `database/schema/0076_customer_statement.sql`, `src/Infrastructure/Data/DemoCatalog.cs`, `DemoTenantSeed.cs`, `TestSeed.cs` | `AppliedSchema/ReportsSchemaTests.cs`, `TestSeedReportsTests.cs`, `DemoTenantSeedTests.cs`; the catalog lists of `Reports/` |
| Parameters, request and schedule (R2–R9) | `src/Application/Reports/CustomerStatement/CustomerStatementBinder.cs`, `CustomerStatementReportRequests.cs` | `tests/Application.UnitTests/Reports/CustomerStatement/CustomerStatementBinderTests.cs`; `tests/Application.FunctionalTests/Reports/CustomerStatement/RequestCustomerStatementTests.cs`, `RequestCustomerStatementAccessTests.cs`, `ScheduleCustomerStatementTests.cs`, `RunScheduledCustomerStatementTests.cs` |
| Sources, content, checks, PDF, generation (R10–R27) | `CustomerStatementSourceReader.cs`, `CustomerStatementContent.cs`, `CustomerStatementReport.cs`, `CustomerStatementPdf.cs`, `CustomerStatementReportGenerator.cs` in the same folder | `CustomerStatementSummaryTests.cs`, `CustomerStatementEntriesTests.cs`, `CustomerStatementIncomeAndFeesTests.cs`, `CustomerStatementChecksTests.cs`, `CustomerStatementPdfTests.cs` (fixture `StatementFixture.cs`); functional `GenerateCustomerStatementTests.cs` (world `StatementWorld.cs`) |
| Back Office (R36) | `src/BackOffice/Components/Pages/TenantDetail.razor`, `TenantNew.razor`, `PlatformApi.cs`, `PlatformModels.cs` | `tests/Application.FunctionalTests/BackOffice/BackOfficePageTests.cs`, `BackOfficeApiTests.cs` |
| Adviser Portal (R33, R34) | `src/AdviserPortal/src/features/reports/CustomerStatementGenerate.tsx`, `statementPeriod.ts`, `ReportSchedules.tsx`, `CustomerReportsSection.tsx` | `statementPeriod.test.ts`; `src/AdviserPortal/src/features/customers/CustomerDetailPage.test.tsx` ("Customer Statement (D120)") |
| Customer Portal (R35) | `src/CustomerPortal/src/features/reports/ReportsPage.tsx`, `statementPeriod.ts` | `src/CustomerPortal/src/portal.test.tsx` (C99) |

---

## 14. Sources

S1 and S2 are the codes of roadmap §11. S1 was read again for this spec on 2026-12-08, as the text of the PDF; it is guidance, not law. S2 was read on 2026-12-08, after the acceptance, from a PDF of the official version that a person fetched by hand.

| Code | Source | Read |
| --- | --- | --- |
| S1 | Financial Markets Authority, "Guide for providers of client money or property services", July 2024: <https://www.fma.govt.nz/assets/Guidance/Guide-for-providers-of-client-money-or-property-services.pdf> | "Reporting to clients" (p. 8): a reporting period is "each period of 6 months, or any shorter period determined by the custodian", and the regulator encourages a quarter. "Reporting" and "Client's address" (pp. 14–15): a report details the "transactions relating to the client's money and property during the reporting period", is "based on a point in time", and is given to the client's own address not later than 20 working days after the period. "Client's electronic address" (p. 16): a portal, when the client agrees by a positive answer and has access. "Ledger entries" (p. 17): regulation 229Q(1)(b)(ii), "all entries made in a ledger of client money during the reporting period, which for each entry must, at a minimum, include references that identify the source or destination of client money and that enable it to be traced backward or forward". "Fees" (p. 17): regulation 229Q(1)(d), with "what the dollar value of the fees is, and what the total fees are" |
| S2 | Financial Markets Conduct Regulations 2014 (LI 2014/326), version as at 1 July 2026: <https://www.legislation.govt.nz/secondary-legislation/pco-drafted/2014/326/en/latest/> | Yes: regulation 5 ("address", "disclosure year"); regulations 210 to 212 (DIMS ongoing reporting, annual information, how it is made available); regulations 229N to 229W (custodians: information to clients, the electronic alternative, a client's request, reconciliation, assurance), inserted on 15 March 2021 and not changed since; Schedule 21 clauses 34 (return) and 37 (fee terms). Amendments made after 1 July 2026 were not checked |

---

## 15. History

What changed in this file after it landed. The text of each change is in git (`git log -p -- docs/features/customer-statement.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-12-08 | [report-batches.md](report-batches.md) | R3, §2 Out, "Still open": a statement for the Customers it is turned on for is a report batch. Accepted, not landed |
| 2026-12-09 | [trade-confirmation.md](trade-confirmation.md) | R23: the reference of an entry is the reference on its trade confirmation. R32: the Trade Confirmation prints the firm block. Accepted, not landed |
| 2026-12-10 | [funds-under-management-report.md](funds-under-management-report.md) | R32: the Funds Under Management Report prints "Tenant: {name}" and no firm details. Accepted, not landed |
| 2026-12-10 | [fee-income-report.md](fee-income-report.md) | R32: the Fee Income Report prints "Tenant: {name}" and no firm details. Accepted, not landed |
| 2026-12-23 | [advice-disclosure.md](advice-disclosure.md) | R29: the name a document prints is also read for a disclosure line. No rule changed. Accepted, not landed |
| 2026-12-23 | [advice-disclosure.md](advice-disclosure.md) | Landed as written. No rule changed |
| 2026-12-23 | A bug fix | §11, "Found on the page": a title or the heading of an account is no longer left alone at the foot of a page. No rule changed |
| 2026-12-25 | [fund-units.md](fund-units.md) | R6: a note that an Account that holds units is not valued past a held unit price. No rule changed. Accepted, landed 2026-12-26 |
| 2026-12-26 | [fund-dealing.md](fund-dealing.md) | R18, R19, R22: the entries "Units issued" and "Units redeemed". Accepted, landed 2026-12-26 |
| 2026-12-27 | [fund-pricing-errors.md](fund-pricing-errors.md) | R18, R19, R22: the entries "Units issued for a pricing error" and "Compensation for a pricing error". Accepted, landed 2026-12-27 |
| 2026-12-28 | [fund-tax.md](fund-tax.md) | R18, R19, R22: the entries "Units cancelled for tax" and "Units issued for a tax credit". R20, statement 8: the words beside the tax withheld name the tax of a managed fund. No figure changes. Accepted 2026-12-28, landed 2026-12-28 |
