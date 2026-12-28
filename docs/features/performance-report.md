---
title: Performance report
status: accepted
language: en
owner: ""
created: 2026-12-05
last_updated: 2026-12-29
related:
  - ../roadmaps/performance-roadmap.md
  - ../future-plans.md
  - account-performance.md
  - customer-performance.md
  - report-schedule-period.md
  - reports.md
  - fif-report.md
  - income-summary.md
  - valuation-history.md
  - valuation-run.md
  - custody-mode-grouping.md
  - demo-tenant-seed.md
  - rich-demo-seed.md
  - bff-adviser-portal.md
  - bff-customer-portal.md
  - ../adviser-portal/adviser-portal-chart-look.md
  - ../adviser-portal/adviser-portal-reports.md
  - ../customer-portal/customer-portal.md
  - ../deployment.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../architecture.md
  - ../glossary.md
  - fund-tax.md
  - fund-update.md
---

# Performance report

Step 3 of [performance-roadmap.md](../roadmaps/performance-roadmap.md) §9. It covers roadmap item **PF3** and writes the decisions **Q17**, **Q18** and **Q19** as rules. It builds on [customer-performance.md](customer-performance.md) (PF2) and [account-performance.md](account-performance.md) (PF1), and it adds no method: what a return is, how it is worked out and when it has no figure are theirs, unchanged. Where a rule says "customer-performance R15", that rule holds here as written.

The **performance report** is a sixth entry in the reports catalog ([reports.md](reports.md)), scope `Customer`: a PDF of the returns of one Customer over a period of days. It prints the performance of the Customer: the four returns of the Custodial accounts together, the amounts they come from, the return of each month, the return of each account, every external flow, the fees, and every day. It is the first report that draws a chart, so this spec also sets what [adviser-portal-chart-look.md](../adviser-portal/adviser-portal-chart-look.md) left to it: the builder of a chart on the server, `ReportChart`, the measures of a chart on a page, and which charts the report draws.

It has three parts. The two performance reads gain the **return of each month** and, on each day, the **contributed value**, so that the PDF prints the read and works out no figure of its own (roadmap M9). The catalog gains the report, with its parameters, its generator and the chart builder. Each portal gains a form.

New: fields `months` and, on each day, `contributed` on `GET /accounts/{id}/performance` and `GET /users/customers/{id}/performance`; Domain value `ReturnMonth` and function `ReturnMonths.Of`; catalog report `customer-performance` (script `0073_performance_report.sql`, one row); Application types `CustomerPerformanceBinder`, `CustomerPerformanceReport`, `CustomerPerformancePdf`, `CustomerPerformanceReportGenerator`, `ReportChart` and `ReportChartTicks`; a period check on `CustomerPerformance` that the request calls; a branch in `RequestReport`; the sixth grant of the demo seed and of `TestSeed`; a form in each portal. No route, table, permission, problem code, domain event, `TransactionType`, port, job or setting. No write to the ledger. No simulator change.

**Status is `accepted` (2026-12-06), landed 2026-12-06.** It is a build contract. Where the code and its tests are: §13. The twenty-four points of §11 were confirmed as recommended on 2026-12-06 and are written into the rules. The changes to the docs listed in §12 were made when it was accepted. Regulations 210 and 211 were not read when it was accepted. They were read on 2026-12-08 for the Customer statement, and the annual report they ask for is reports roadmap F5 (§11). This report does not change.

The measures of §4.6 were looked at on a page before they were written (roadmap PF3, "Worked example"): a throwaway program drew the first page of §1.1, and the same page for a made-up year, with QuestPDF 2026.9.1, in both orientations. What it showed is in §11, "Found on the page". The program is not in the repository.

The sentences the report prints about itself are the platform's own. Regulations 210 and 211 of the Financial Markets Conduct Regulations 2014, which roadmap §11 asked this step to read, could not be read on 2026-12-05: the legislation site and its mirror refused the fetch. Only the summary of the Financial Markets Authority was read (§14, S4). The report claims to be no report under those regulations, and that stays open (§11).

---

## 1. Summary

| | After PF2 | After this slice |
| --- | --- | --- |
| The returns of a Customer | JSON, from `GET /users/customers/{id}/performance` | Also a PDF, stored as a report execution, that a person can keep and pass on |
| Who asks for it | A developer with a token | An Adviser or a TenantAdmin on the Customer page, the Customer on their Reports page |
| The return of a month | Worked out by the reader from two indexes | A field of both reads, `months`, and a table and a chart of the report (R1–R3) |
| What was paid in beside the value | Summed by the reader | A field of each day, `contributed`, and the reference line of the value chart (R4) |
| A chart in a report | None. `ReportChart` is named and not written | One builder, with the tick rules of the chart look and its worked cases as tests (R29–R36) |
| The record of what was reported | Nothing stored | The PDF. It prints the period, the currency, every rate it used and every day (R15, R26, R28) |

The rule that distinguishes this slice: the report prints one read. Every number on a page and every point of a chart is a field of the performance of the Customer as read once, at the time the PDF names.

### 1.1 Worked example

The Customer of [customer-performance.md](customer-performance.md) §1.1, unchanged: reporting currency NZD, account **N1** "Everyday" in NZD and **U1** "US shares" in USD, valued through Sunday 5 July 2026, with the ledger T1 to T8 and the rate rows of that example. The Customer also has an External account, "Old broker". The names of the accounts are made up here; the figures are those of that example, and the tests use them as written.

On 8 July 2026 an Adviser asks for the report with the choice "Since the first day": the request sends `{ customerId }` and no date. The worker reads the performance of the Customer at 01:15 UTC. The period of the read is 15 June to 5 July 2026, 21 days.

**The two new figures of the read.**

The contributed value of each day (R4) is the value at the start, 0.00, plus the money in less the money out up to the day:

| Days | Money in | Money out | Contributed |
| --- | --- | --- | --- |
| 15 to 21 June | 60,000.00 on 15 June | | 60,000.00 |
| 22 to 28 June | 3,460.00 on 22 June | | 63,460.00 |
| 29 June to 5 July | | 5,000.00 on 29 June | 58,460.00 |

On 5 July the value is 59,961.58 and the contributed value 58,460.00. The difference, 1,501.58, is the gain of the period.

The months (R1–R3). The net index is 1.0104925541 on 28 June, the last day of June that has one, and 1.0247031241 on 5 July; the gross index is 1.0104925541 and 1.0251359179.

| Month | Days | Through | Value at the end | Money in | Money out | Advisory fees | Net | Gross | Net to date | Approximate |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 2026-06 | 15 to 30 June, 16 days | 28 June | none: 30 June is incomplete | 63,460.00 | 5,000.00 | 0.00 | 1.0493 % | 1.0493 % | 1.0493 % | yes |
| 2026-07 | 1 to 5 July, 5 days | 5 July | 59,961.58 | 0.00 | 0.00 | 25.11 | 1.4063 % | 1.4491 % | 2.4703 % | yes |

June ends on two days with no index, so its return is that of 15 to 28 June, the 1.0493 % that customer-performance §1.1 gives for that period. July takes the rest: 1.0247031241 / 1.0104925541 − 1 = 1.4063 %. It holds the bridged sub-period from 28 June to 1 July, so both months are approximate. The two link to the return of the period: 1.010492554 × 1.014063… = 1.0247031241.

**The PDF.** A4 landscape. Its first page:

| Part | Shows |
| --- | --- |
| Header | "Performance Report"; "Tenant: {name}"; "Customer: {name}"; "Period reported: 2026-06-15 to 2026-07-05 (21 days)"; "Period asked for: the first valued day to the last valued day"; "Generated: 2026-07-08 01:15 UTC. Figures read at: 2026-07-08 01:15 UTC"; "All amounts are in NZD, the reporting currency of {tenant}, unless a currency code is written beside them. A day is a UTC date."; "Status: Approximate. 2 days could not be used. See section 8." |
| Returns | Time-weighted return: 2.4703 % after advisory fees, 2.5136 % before. Money-weighted return: 2.4664 % and 2.5078 %. No annualised row: the period is under a year |
| Amounts | Value at the start 0.00; money in 63,460.00; money out 5,000.00; gain 1,501.58; value at the end 59,961.58; advisory fees 25.11; gain before advisory fees 1,526.69 |
| Chart "Value" | The line of the 21 values, dashed from 28 June to 1 July, with hollow markers on 29 and 30 June on the lowest grid line: their totals, 38,470.00 and 38,670.00, are below the axis. The reference line in steps at 60,000.00, 63,460.00 and 58,460.00. Value axis 58K, 60K, 62K, 64K, 66K. Time axis "22 Jun 2026", "29 Jun": the label of Monday 15 June would cross the left edge. End labels "59,961.58" with "Value", and "58,460.00" with "Start value plus net money in". Legend: the hollow marker with "Incomplete day" |
| Chart "Return since 2026-06-15, after advisory fees" | The line of the net index less 1, from 0.00 % on 15 June to 2.4703 % on 5 July, dashed from 28 June to 1 July. Value axis -1%, 0%, +1%, +2%, +3%. End label "+2.47%" |
| Chart "Return of each month, after advisory fees" | Two bars, "+1.05%" and "+1.41%", labelled "Jun 2026" and "Jul". Value axis 0.0%, +0.5%, +1.0%, +1.5%, +2.0%: the step to +2.0% is added so that the value of the July bar stays under the top (chart look, "Bars") |
| Footer | The Customer's name; "Performance Report, 2026-06-15 to 2026-07-05"; "Page 1 of {m}"; "Approximate" |

The later sections: the statements of R20, among them that "Old broker" is held elsewhere and is not in the report, and that money moved between the Customer's own accounts is no money in or out for the total; the two months; N1 with 2.0505 % and 2.0975 % in NZD and U1 with 2.3919 % and 2.4280 % in USD; the seven legs of customer-performance §8.1, the two of the conversion as "Moved between your accounts"; advisory fees 25.11 and trade fees 47.25; the nine USD to NZD rows that a day or a leg used, from 1.7150 of 17 June to 1.7380 of 3 July; "2026-06-29 to 2026-06-30 (2 days): the exchange rate for USD was too old (row of 2026-06-24)."; and the 21 days.

What the example shows:

- **The report prints the read.** Every figure above is a field of `GET /users/customers/{id}/performance` as R1–R4 widen it. The one number the generator forms is the return to date of a day, the index less 1 (R14).
- **A month that ends on a day with no value still has a return**, up to its last day that has one, and says so (R2). The alternative leaves June and July both without a figure while the period has one.
- **The reference line is the value less the gain.** Where the value is above it, the Customer has gained since the start.
- **An incomplete day is drawn as the chart look draws it**, and is in no figure.
- **One landscape page holds the header, the figures and three charts** (§11, "Found on the page").

---

## 2. Scope

**In**

- Domain: `ReturnMonth`, `ReturnMonths.Of`; `AccountReturn` gains `Months`; `ReturnDayResult` gains `Contributed`
- Application: the two performance queries map the new fields; `CustomerPerformance.PeriodAsync`; `CustomerPerformanceBinder`, a branch in `RequestReport`, `CustomerPerformanceReport`, `CustomerPerformancePdf`, `CustomerPerformanceReportGenerator`; `ReportChart` and `ReportChartTicks`
- Database: script `0073_performance_report.sql`, one row in `Reports`
- Infrastructure: the demo seed and `TestSeed` grant the report
- Adviser Portal and Customer Portal: the period form of the report
- Tests listed in §10

**Out**

- The returns on a page of a portal, and the flows on the account chart: roadmap PF4, [adviser-portal-performance.md](../adviser-portal/adviser-portal-performance.md) for the Adviser Portal and [customer-portal-performance.md](../customer-portal/customer-portal-performance.md) for the Customer Portal
- A report of one account. The report is of a Customer, with each account beside the total (R22)
- An event trigger (R8). A schedule is [report-schedule-period.md](report-schedule-period.md) (landed 2026-12-08)
- A period a request names. A request takes two dates (R9); the names are the form's (R37). A schedule names a schedule period ([report-schedule-period.md](report-schedule-period.md))
- A chart of an account, of a holding or of a currency, a second series on a chart, and a benchmark (roadmap §7)
- A money-weighted return of a month (R2)
- External accounts, the return of an Adviser's book, a return after the Customer's own tax, risk figures (roadmap §7)
- A data file beside the PDF, and a stored copy of the read
- A chart service, a picture of a chart, and a chart drawn by a generator of its own (chart look, point 10)
- A change to a chart of a portal. `--chart-3` and `--chart-ref` are not added to `index.css`: no portal chart draws them yet (chart look, point 9)
- A change to any rule of account-performance or customer-performance other than the fields of R1–R4
- A claim of compliance with a standard or a regulation (R28)

---

## 3. Stories

1. As an Adviser I make, for one of my Customers and a period I choose, a PDF with their returns, and hand it to them.
2. As a Customer I make the same PDF for myself on my Reports page.
3. As a reader I see on the first page what I earned, after and before the fee I pay for advice, and how the value moved beside what I paid in.
4. As a reader I see the return of each month and of each account, and every payment in and out that the returns count.
5. As a reader I am told in plain words what the two returns mean, what is not counted, which accounts are left out, and that a past return is no promise.
6. As a reader I see on the first page whether a figure is approximate or missing, and further on which days could not be used and why.
7. As a reader I can check a figure from the PDF alone: each day, each payment and each exchange rate is listed.
8. As a developer I read the months as JSON from the same read the PDF prints.
9. As an Adviser I cannot make the report for another Adviser's Customer, and a firm cannot make it for another firm's (404).

---

## 4. Rules

### 4.1 The figures the two reads gain

| ID | Rule |
| --- | --- |
| R1 | **Months.** `GET /accounts/{id}/performance` and `GET /users/customers/{id}/performance` gain `months`: one item per calendar month, by UTC date, that holds a day of the period, oldest first. An item is `{ month, from, to, dayCount, through, endValue, moneyIn, moneyOut, advisoryFees, approximate, net, gross }`. `month` is `yyyy-MM`. `from` and `to` are the first and the last day of the period in the month, so the first and the last month may be part of a calendar month. `net` and `gross` are each `{ returnPercent, toDatePercent }`. With a `status` other than `Ok` on the answer, `months` is empty. |
| R2 | **The return of a month.** The **standing index** on a day is the index (account-performance R16) of the latest day of the period on or before it that has one, and 1 when there is none. `returnPercent` is `Round((standing index on the month's to / standing index on the day before the month's from − 1) × 100, 4, AwayFromZero)`: the return between two days of a period, as account-performance R16 defines it. `toDatePercent` is `Round((standing index on the month's to − 1) × 100, 4, AwayFromZero)`: the return from the start of the period to the end of the month. `through` is the latest day of the month that has an index. In a month whose last day is complete it is `to`. When it is earlier, the return of the month stops there, and the next month that has an index takes the days after it. When no day of the month has an index, `through` is `null` and both figures of `net` and of `gross` are `null`. `approximate` is `true` when a day with the status `Incomplete` lies after the last day before the month that has an index, up to the month's `to`. When the time-weighted return of the period has no figure, no day has an index and every month has `null` figures. A month has no money-weighted return. |
| R3 | **The amounts of a month.** `dayCount` is the number of days from `from` to `to`. `endValue` is the value of the month's `to` when that day is complete, else `null`. `moneyIn`, `moneyOut` and `advisoryFees` are the sums of `moneyIn`, `moneyOut` and `advisoryFee` of the days of the month, each `null` when a day it holds has `null`. For a Customer they are in the reporting currency, as the days are. |
| R4 | **Contributed value.** Each item of `days` gains `contributed`: `startValue` plus the `moneyIn` less the `moneyOut` of every day from `from` through the day. It is `null` when `startValue` is `null`, and from the first day whose `moneyIn` or `moneyOut` is `null`. Money out holds RWT and NRWT paid for the Customer (account-performance R23), so the contributed value falls with them. It does not move with an advisory fee: it has one form, not a net and a gross one. On a complete day the value less the contributed value is the gain since the start of the period, and on `to` it is `amounts.gain`. |
| R5 | **Nothing else changes.** Both fields are worked out by `AccountReturn.Compute`, which works out the return of an account and of a Customer, so both reads gain both. An entry of `accounts` on the Customer's read (customer-performance R18) carries neither, as it carries no `days`. No other field, status, refusal or rounding of the two reads changes. |

### 4.2 The report in the catalog

| ID | Rule |
| --- | --- |
| R6 | **Catalog row.** Report `customer-performance` (PublicId `2c8f5a36-9e1d-4b74-8a63-1f5d9c2e7b66`), name "Performance Report", function "The returns of one customer over a period of days: the time-weighted and the money-weighted return of the accounts held on the platform, together and one by one, after and before the advisory fee, with charts.", scope `Customer`, allowed triggers `["manual"]`, active. Script `0073` inserts it when no row has the code. A SystemAdmin grants it per Tenant like any report (reports R3); a new Tenant is not granted it. |
| R7 | **Access** (roadmap Q14). No new permission. As fif-report R2 and R3: `reports.customer.create` to request and `reports.customer.read` to list and download; a TenantAdmin for any Customer of the Tenant, an Adviser for an assigned Customer, a Customer for themselves; any other `customerId`, a Customer of another Tenant, a missing one, a report that is not granted or not active → 404; missing / dead Bearer → 401, never 302; a SystemAdmin → 403. An execution is seen as every Customer-scoped execution is (reports §8.1). The Customer gets the same PDF as staff, with the figures before the advisory fee too. |
| R8 | **Manual and scheduled, one Customer per request or schedule** (roadmap Q17; [report-schedule-period.md](report-schedule-period.md) R13, R14, landed 2026-12-08). No event trigger, and no run over every Customer of a Tenant or of an Adviser. A schedule names a schedule period, `{ customerId, period }`, and no date: a schedule with two fixed dates would make the same report again. Each run of it is an execution with two dates, the same record as a request. Until that spec lands the report is manual only and a schedule that names it → 404. The report takes a report batch, with two required dates, for the Customers it is turned on for ([report-batches.md](report-batches.md) R4, R5; accepted 2026-12-08, landed 2026-12-09). |

### 4.3 Parameters and the period

| ID | Rule |
| --- | --- |
| R9 | **Parameters.** `{ "customerId": "uuid", "from": "2026-01-01", "to": "2026-03-31" }`. `customerId` is required (400 `errors.customerId`, `customerId is required.`). `from` and `to` are optional days, `yyyy-MM-dd`, inclusive, with the meaning of customer-performance R5. A value that is not a date, or of another type → 400 `errors.parameters`, `parameters are not valid.` Any other field → 400 `errors.parameters`, `unknown field.` (reports §6.2). The stored snapshot is `{ customerId }` with `from` and `to` each only when it was sent. A request names no period: `period` → 400 `errors.period`, `period is for a schedule.` A schedule takes `customerId` and `period` and no date ([report-schedule-period.md](report-schedule-period.md) R8, R14; landed 2026-12-08). |
| R10 | **Checked with the clock.** At the request, with the platform's clock: the **last final day** is today less two days, UTC (valuation-run R4). `to` after it → 400 `errors.to`, `to must be on or before {day}, the last day whose prices are final.` `from` after it → 400 `errors.from`, `from must be on or before {day}, the last day whose prices are final.` `from` after `to` → 400 `errors.from`, `from must be on or before to.` Both sent and more than 3,660 days → 400 `errors.from`, `A period covers at most 3,660 days.` |
| R11 | **Checked against the Customer.** After the scope check of R7, so that a caller who may not read the Customer gets 404 and learns nothing, the request checks the period as the read would (customer-performance R2, R4, R5), from the Customer's accounts and the first and the last stored day of each, and reads no day. A Customer with no Custodial account → 400 `errors.customerId`, `A performance report is made for a customer with an account held on the platform.` A Customer whose Custodial accounts are not valued yet → 400 `errors.customerId`, `The accounts of this customer have not been valued yet.` `to` after the Customer's `valuedThrough`, or before the first day; `from` after `to` or after `valuedThrough`; a period of more than 3,660 days → 400 on `errors.to` or `errors.from` with the message of customer-performance R5. A `from` before the first day is not refused: the read takes it as the first day. A refusal here is a message at the form; the same refusal in the worker would be a `Failed` execution, and the list shows no error text (reports §8.1). |
| R12 | **The period of the report.** The generator reads the performance of the Customer with the `from` and the `to` of the snapshot. A date that was not sent has the default of the read at that time: the first day, and the Customer's `valuedThrough` when the worker runs. The period of the PDF is the `from` and the `to` of the read, which can start later than the `from` asked for (customer-performance R5). The PDF prints both (R18). When the read refuses the period after all, or the Customer has no performance to read, the execution is `Failed` and no file is written. That is also what a scheduled run that comes before its period can be read ends in, and the execution's `ErrorMessage` then holds the message of the refusal ([report-schedule-period.md](report-schedule-period.md) R21, R24; landed 2026-12-08). |

### 4.4 Generation

| ID | Rule |
| --- | --- |
| R13 | **What is read.** The generator calls `CustomerPerformance.ForPeriodAsync` once and takes the platform time just before the call as `readAt`. It also reads the Tenant's name, the Customer's name, the name and the custody mode of each Account of the Customer, the symbol of the Instrument of each security flow, and the decimal places of the currencies. It reads no stored valuation, no rate and no Transaction of its own. |
| R14 | **The report prints the read** (roadmap M9). Every figure the PDF prints, and every point a chart draws, is a field of that one read as customer-performance R20 and R1–R4 here give it. The generator forms one kind of number: the return to date of a day, `Round((index − 1) × 100, 4, AwayFromZero)`, from the `index` and the `grossIndex` of the day (account-performance R16). It adds nothing up and counts nothing. The place of a mark in a chart is drawing, not a figure. |
| R15 | **A read, and one stored copy.** As fif-report R10 and R11: generation writes the result file and the status of its execution and nothing else; the PDF is the only stored copy and prints what it used; the execution has no `asOf`. A later request for the same period is a new execution. It differs only as customer-performance R23 says: when the reporting currency was changed, when a rate was stored later for a day that is not closed, or when the price of a security flow with no stored line was. This is the record customer-performance R9 points to. |
| R16 | **Status of the report.** `Incomplete` when one of the four returns of the total has no figure (customer-performance R15). Otherwise `Approximate` when the time-weighted return is `approximate`. Otherwise `Complete`. The report is made in each case and its execution is `Succeeded`: a return that cannot be given is a finding, not a failure (roadmap M4). The header and the footer of every page say which. A return of an account that has no figure does not change the status; section 4 shows it. |
| R17 | **Times and figures.** An instant is printed in UTC as `yyyy-MM-dd HH:mm UTC`. A day is printed as it is, `yyyy-MM-dd`: every day of this report is a UTC date (account-performance R6), so no time of New Zealand is printed. An amount in the reporting currency has that currency's decimal places, a comma between thousands and no currency code; an amount in another currency has its own decimal places and its code after it. An amount below 0 has a minus sign. A return is printed with four decimals and " %", as the read gives it: "2.4703 %", "-0.4100 %". A quantity and a rate are printed as the read gives them, with up to 8 decimal places and no trailing zeros. A figure the read gives as `null` is printed as "not available", never as 0 and never as an empty cell. |

### 4.5 What the PDF prints

The PDF is built in code with QuestPDF, A4 landscape with margins of 30 points, as the other Customer reports. It has a header, nine numbered sections in the order below, and a footer on every page with the Customer's name, "Performance Report, {from} to {to}", "Page {n} of {m}" and, by R16, "Approximate" or "Incomplete". The words of each sentence and label are those of this section and of §4.8.

| ID | Rule |
| --- | --- |
| R18 | **Header.** The report name; "Tenant: {name}"; "Customer: {name}"; "Period reported: {from} to {to} ({dayCount} days)"; "Period asked for: {from asked for} to {to asked for}", with "the first valued day" and "the last valued day" for a date that was not sent; "Generated: {time}. Figures read at: {time}"; "All amounts are in {currency}, the reporting currency of {tenant}, unless a currency code is written beside them. A day is a UTC date."; and "Status: Complete", "Status: Approximate. {bridgedDays} day(s) could not be used. See section 8." or "Status: Incomplete. See section 8." |
| R19 | **Section 1, "Summary".** A table of the returns: the rows "Time-weighted return" and "Money-weighted return", the columns "After advisory fees" and "Before advisory fees", with the net and the gross `returnPercent`. When the period is above 365 days, a second row under each, "a year", with `annualisedPercent`. A return with no figure prints "not available", and under the table the sentence of its status (§4.8), once for each status. A table of the amounts, in this order: "Value at the start ({opening day})", or "Value at the start" when the period starts at the first day; "Money in"; "Money out"; "Gain"; "Value at the end ({to})"; then "Advisory fees" and "Gain before advisory fees". Under it, when `unlinkedGain` is not 0: "{unlinkedGain} was earned on days on which nothing was invested. It is in the gain and in no time-weighted return." Then the three charts of R32–R34. |
| R20 | **Section 2, "About this report".** The statements of the table below, each printed as written. They are the statements the report makes about itself (roadmap PF3). |
| R21 | **Section 3, "Each month".** One row per item of `months`: the month as "{month name} {year}"; "{from} to {to}"; the value at the end; money in; money out; advisory fees; "Return after advisory fees" and "Return before advisory fees" (`returnPercent`); "Return to date after advisory fees" (`net.toDatePercent`); and a note: "Up to {through}." when `through` is before `to`; "Approximate." when `approximate`; "No day of this month could be used." when `through` is `null`. Under the table: "A return of a month is time-weighted. The returns of the months, linked, give the return of the period." These are the figures of the third chart. |
| R22 | **Section 4, "Each account".** One row per entry of `accounts`, in their order: the Account's name; its currency; "{from} to {to}"; the value at the start and at the end, money in and money out, each in the Account's currency with its code; and the four returns, a return with no figure as "not available ({label of its status})". Under the table: "Each account is in its own currency and over its own days. Money moved between your accounts is money out of one and money in to the other. The figures of the accounts do not add up to the total." Then, when the Customer has an External account: "Not in this report:" and one line per External account, "{name}: held elsewhere." |
| R23 | **Section 5, "Money in and out".** One row per item of `flows`, in their order: the date; the Account's name; the type of the Transaction; what it is, by its effect and its sign (§4.8); the amount in the Account's currency with its code; the value in the reporting currency; and, for a security flow, the symbol and the quantity. A security flow whose `valuedFrom` is `PriceOfTheDay` has "valued at the price of the day" after its amount. A leg with no value prints "not available", and the row is the one the sentence of `FlowNotValued` points to. With no item: "No money came in or went out in this period." |
| R24 | **Section 6, "Fees, income and tax".** The sums of `amounts`, as information: "Advisory fees collected" (`advisoryFees`); "Costs of buying and selling" (`tradeFees`); "Income received, before tax" (`income`); "Tax withheld for you (RWT, NRWT and the tax of a managed fund)" (`withholdingTax`; the words of the last part: [fund-tax.md](fund-tax.md) R32, accepted 2026-12-28, landed 2026-12-28); "Tax kept by other countries" (`foreignTax`). Under it: "Advisory fees are listed one by one in section 5. The costs of buying and selling and the tax kept by other countries have lowered both returns. Tax withheld for you is counted as money out." This answers roadmap PF3 "whether the report lists the trade fees and the tax of the period": it does, as sums. |
| R25 | **Section 7, "Exchange rates used".** Every rate row that the fold of a day of the period used (`days[].currencies[].fx` of a line that is `Folded`), once each, grouped by pair: the pair as "{currency} to {reporting currency}", the date of the row, the rate and the source. A leg is folded with the row of its day (customer-performance R12), so these are the rows of the flows too. When no currency other than the reporting currency is in the period: "None. Every value and every payment was in {currency}." Then "Figures read at {time}". |
| R26 | **Section 8, "What to know about these figures".** First "Days that could not be used", when the period has an incomplete day: one line per run of incomplete days next to each other that have the same reasons, "{first} to {last} ({n} days): {reasons}." or "{day}: {reasons}." for one day, with the reasons of §4.8. Then "Why a figure is missing": the sentence of each status that is not `Ok`, once each. Then, when `noCapitalDays` is above 0: "On {noCapitalDays} day(s) nothing was invested. They are in no return." With none of them: "Nothing to report." |
| R27 | **Section 9, "Each day".** One row per item of `days`, oldest first: the date; the value; a note, "Incomplete" for a day that is not complete, "Across {n} days" for the day that closes a bridged sub-period of `n` days, "Nothing invested" for a day with the status `NoCapital`; money in; money out; advisory fee; "Start value plus net money in" (`contributed`); and the return to date after and before advisory fees (R14), "not available" on a day with no index. These are the figures of the first and the second chart (chart look, "Figures"). The section is always printed: a period of a year is about eight pages of it. The value of an incomplete day is printed as stored, and its note says what it is. |
| R28 | **What the report does not print.** No benchmark, no risk figure, no return of a holding and no forecast (roadmap §7). No money-weighted return of a month or of a day. No total per currency of a day and no price: a stored valuation never changes and can be read again, and the rates, which can change for a day that is not closed, are printed (R25). No cost of a holding: a return reads none. No tax the Customer owes. No name of a standard and no claim to meet one: the methods are those of account-performance, which takes them from the GIPS standards and claims no compliance. No statement that the report is the report a regulation asks for. |

Statements of R20, in this order:

| # | Statement | When |
| --- | --- | --- |
| 1 | "This report shows how the accounts held on this platform for you did from {from} to {to}. It is not advice and it is not a tax statement." | Always |
| 2 | "Past returns are no guarantee of future returns." | Always |
| 3 | "The time-weighted return is the return of the investments, whatever was paid in or taken out. Use it to compare with a market, with another period or with another portfolio." | Always |
| 4 | "The money-weighted return is the return your own money earned. It counts when each amount was paid in or taken out, so a large payment before a good month raises it." | Always |
| 5 | "After advisory fees: the return after the advisory fees collected from your accounts in the period. Before advisory fees: the same return with those fees added back. Both are after the costs of buying and selling, and before your own tax." | Always |
| 6 | "A return for a period of a year or less is not turned into a yearly rate." | The period is 365 days or fewer |
| 7 | "Not counted: interest earned and not yet paid, a dividend announced and not yet paid, an advisory fee earned by your adviser and not yet collected, and an advisory fee that is owed and unpaid. A return is a little lower before a payment of income and a little higher before a fee is collected." | Always |
| 8 | "Tax withheld for you from interest and dividends (RWT and NRWT), and units cancelled for the tax of a managed fund, are counted as money taken out, not as a loss. Tax kept by another country lowers the return." ([fund-tax.md](fund-tax.md) R32; accepted 2026-12-28, landed 2026-12-28) | Always |
| 9 | "This report covers the accounts held on the platform. An account held elsewhere, which your adviser records from outside statements, is not in it." | Always |
| 10 | "Money moved between your own accounts on the platform is neither money in nor money out for the total. What an exchange of one currency for another gained or lost against the rate of its day is part of the return." | `flows` has a leg with the effect `Internal` |
| 11 | "A value or a payment in another currency is converted to {currency} at the exchange rate of its own day. Section 7 lists every rate used. A change of an exchange rate is part of the return of the total; the return of each account in section 4 is in the account's own currency." | A currency other than the reporting currency is in the period |
| 12 | "A day is a UTC date. A return ends on {valuedThrough} at the latest, the last day your accounts are valued for: the prices of the two days before today can still change." | Always |
| 13 | "A day on which a holding had no price, or a currency had no exchange rate, is not used as a value. The return across such days is worked out in one step and is approximate. Section 8 lists these days." | The period, or its opening day, has an incomplete day |
| 14 | "The values of the days in this report do not change. A report made later for the same period can differ only when the reporting currency of the firm was changed, or when a price or an exchange rate was added for a day the firm has not closed." | Always |

Sources for the statements: account-performance R13–R16 for 3, R19 for 4, R10 for 5, R22 for 6, R12 for 7, R11 for 8, R2 for 9; customer-performance R11 for 10, R12 and R16 for 11, R23 for 14; valuation-run R4 for 12; account-performance R17 for 13. Statement 2 is the platform's own wording of a common warning; S5 words it "past performance is not a guarantee of future returns". No sentence is a quotation.

### 4.6 The charts

The rules of [adviser-portal-chart-look.md](../adviser-portal/adviser-portal-chart-look.md), "Charts in a report PDF", hold. This section sets what that file left to the first report that draws a chart: the measures (its point 13), the builder's place and what it is given, and the charts of this report (roadmap Q18). A measure is in PDF points.

| ID | Rule |
| --- | --- |
| R29 | **One builder.** `ReportChart` draws every chart of every report: `Line` for a line chart and `Bars` for a bar chart, each from a plain record of what to draw, each returning an SVG document as a string whose user unit is one point. `ReportChartTicks` holds the rules of chart look "Ticks". Both are in `src/Application/Reports/Charts` and read no clock, no store and no font file. `CustomerPerformanceReport.Build` chooses what each chart draws; `CustomerPerformancePdf` calls the builder and places the SVG with QuestPDF's `Svg`, in a box of the chart's width and height. A generator draws no chart of its own. A chart is never split across two pages, and its title stays with it. The builder draws two more things for the Fund Update of a managed fund, `Pie` and `RiskScale`, with the measures of R31 and the light values of the chart look ([fund-update.md](fund-update.md) R39; accepted 2026-12-29, landed 2026-12-29). |
| R30 | **The ticks.** `ReportChartTicks` gives the ticks and the labels of chart look "The value axis" and "The time axis". Its functions take the width of a character and the least gap between two labels as arguments, because the rules are written in pixels for the portal. Called with 7 and 8, they give every worked case of the two tables of chart look "Ticks": that is the unit test the chart look asks for. A report calls them with the measures of R31. |
| R31 | **Measures.** Those of the table below, for every chart of a report. The text is drawn by the SVG with the family name `Lato`, the face QuestPDF carries and the other text of the report is in; the builder reads no font. The width of a label is reckoned at 0.6 of the text size a character, so that the rules need no layout. The chart of the Funds Under Management Report is drawn with these measures and the rules of chart 1 ([funds-under-management-report.md](funds-under-management-report.md) R35; accepted 2026-12-10, landed 2026-12-10). |
| R32 | **Chart 1, "Value".** A line chart as wide as the page's content, 782 points, and 150 points high. The series is the `value` of each day of `days`, an incomplete day drawn as chart look "Incomplete days" says: the stretch to it and from it dashed, a hollow marker, the first and the last only in a run of three or more. The reference line is `contributed` of each day, drawn as steps. The value axis is of money and is fitted to the values of the complete days and of the reference line together. End labels: the value of the last day with "Value" under it, and the last contributed value with "Start value plus net money in" under it. When `contributed` is `null` on a day, the reference line is not drawn, and the chart has the value only as its end label. Legend, when a day is incomplete: the hollow marker on a short dashed line and "Incomplete day". |
| R33 | **Chart 2, "Return since {from}, after advisory fees".** A line chart 381 points wide and 130 points high, at the left under chart 1, with 20 points between it and chart 3. The series is the return to date of each day that has an index, after advisory fees (R14). Its value axis is of a return and includes 0. A stretch that joins two days with a day between them that has no index is dashed: it is a bridged sub-period. A day with no index has no marker: it has no value to mark. End label: the last value. Legend, when a stretch is dashed: a short dashed line and "Across days that could not be used". |
| R34 | **Chart 3, "Return of each month, after advisory fees".** A bar chart of the same size, at the right of chart 2. One slot per item of `months`, with a bar of `net.returnPercent`; a month with no return has a slot and no bar. A slot is labelled with the short name of its month, "Jun", with the year on the first slot and on each January, "Jan 2027". A label that would be less than 5 points from the one drawn before it, or would cross the right edge, is not drawn. The value of a bar is written at its end with a sign and two decimals, "+1.05%", when the widest of them fits its slot with 2 points to spare; otherwise no value is written, and section 3 has them. A value that is written stands on a box of the ground colour, drawn over the grid lines and under the text, so that no grid line runs through a figure: the line stops at the box and goes on after it. The box is never over a bar or the axis line. The value axis takes one more step when a value would cross the top of the plot or the labels of the slots (chart look, "Bars"). Legend, when a month is approximate: "Section 3 says which months are approximate." |
| R35 | **When a chart is not drawn.** When the time-weighted return of the period has no figure, no day has an index: charts 2 and 3 are not drawn, and in their place one line says "No return is charted: {sentence of the status}". Chart 1 is drawn whenever the period has a day. A period of one day draws the marker of that day and no line (chart look, "Marks"), and one bar. |
| R36 | **End labels.** As chart look "End labels in place of reading a day", with two things set here. An end label of money writes the amount in full, as the tables of the report do ("59,961.58"), and not in the format of the axis, which would round it to "60K": the last value is the figure a reader takes from the chart. An end label of a return has a sign and two decimals ("+2.47%"); the tables have four. The value is in the text colour, weight 700, and the name under it in the muted colour. Two end labels that would overlap are moved apart, each by half of what is needed, in the order of their values. |

Measures of R31:

| Part | Measure |
| --- | --- |
| Text | 7.5 points, tabular figures as the face has them; labels of both axes, names and the legend in `#5B6472`, a value in `#111827` |
| Value axis | At the left, as wide as its longest label, reckoned, plus 4 points |
| Time axis | Under the plot, 15.5 points high: a tick mark of 2.5 points, then the label |
| Room | 5 points above the highest grid line. At the right, 6 points, the widest end label, reckoned, and 2 points more; a bar chart has 6 points |
| Least gap between two labels of the time axis | 5 points |
| Line | 1.25 points, round joins and ends, `#0B5F7A` |
| Dashed stretch | 3 points drawn and 2 not, flat ends |
| Reference line | 1 point, `#7B8594` |
| Grid line, axis line | 0.5 points, `#E3E6EA` and `#A9B1BC`. The lowest tick, and 0 on a chart that includes it, has the axis line |
| Marker | Radius 2.5 points with a ring of 1.25 points: hollow on an incomplete day (ring in the series colour, filled `#FFFFFF`), filled on the last day (ring `#FFFFFF`) |
| Bar | At most 16 points wide, and 60% of its slot when that is less; a radius of 2.5 points at the end away from 0; `#0B5F7A`; its value 2.5 points from its end |
| Box behind the value of a bar | `#FFFFFF`, as wide as the value, reckoned, plus 3 points, and as high as the text plus 1.5 points; it ends 1 point before the end of the bar |
| Legend | One line under the time axis, inside the SVG, 4 points below the labels |
| Ground | `#FFFFFF`. The colours are the light values of chart look "Colours" |

### 4.7 Entry points and seeds

| ID | Rule |
| --- | --- |
| R37 | **Adviser Portal.** On the Customer page, Reports tab, "Run" of the report shows the period form: a select "Period" and, under it, a line with the dates the choice sends. The choices, with `D` the last final day (today less two days, UTC): "Last 12 months" (selected; `from` is the day after `D` less 12 months, no `to`); "This year so far" (`from` is 1 January of the year of `D`, no `to`); "Last month" (the latest calendar month whose last day is on or before `D`: its first and its last day); "Last quarter" (the latest calendar quarter likewise); "Since the first day" (no date); "Choose dates" (two date inputs, "From" and "To", both required, none after `D`). The line reads "{from} to {to}", "{from} to the last valued day" or "The first valued day to the last valued day". `customerId` is the page's Customer. There is no schedule form. History shows the period as the parameters summary: "{from} to {to}", "From {from}", or "Since the first day". A 400 is shown at the form with the server's message. The page contract is [adviser-portal-reports.md](../adviser-portal/adviser-portal-reports.md), a new row D116 (§12). |
| R38 | **Customer Portal.** On the Reports page, the same form with `customerId` set to the Customer themselves. The page contract is [customer-portal.md](../customer-portal/customer-portal.md), a new row C88 (§12). |
| R39 | **Grants.** `webapi --seed-demo` and `TestSeed` grant `customer-performance` to the demo tenant, with the five reports they grant today (demo-tenant-seed R8, income-summary R36): six grants. The rule is unchanged: idempotent on `(TenantId, ReportId)`, so a run on a demo tenant that has five grants adds the sixth; a platform-inactive report is not granted; a missing catalog code is an error. The log line of demo-tenant-seed R12 then reads `reports 6 granted, 0 existing` on a new tenant. Other tenants are not auto-granted. |

Policies: none added.

### 4.8 Labels and sentences

What a leg is (R23), by its `effect` and the sign of its amount:

| Effect | Label |
| --- | --- |
| `Flow`, above 0 | Money in |
| `Flow`, below 0 | Money out |
| `WithholdingTax` | Tax withheld for you |
| `AdvisoryFee` | Advisory fee |
| `Internal` | Moved between your accounts |

The Reversal of a leg has the label of its own sign: the Reversal of a deposit is "Money out". The type column says "Reversal".

The sentence of a status (R19, R26, R35) and its label (R22):

| Status | Label | Sentence |
| --- | --- | --- |
| `OpeningIncomplete` | No value at the start | "No return is given: the value of {opening day}, the day before the period, is incomplete." |
| `ClosingIncomplete` | No value at the end | "No return is given: the value of {to}, the last day of the period, is incomplete." |
| `FlowNotValued` | A payment has no value | "No return is given: a payment in or out could not be valued. Section 5 shows it as not available." |
| `NoCapital` | Nothing invested | "No return is given: nothing was invested in this period." |
| `NoSolution` | No rate fits | "No money-weighted return is given: no rate fits the payments of this period." |

The reasons of an incomplete day (R26), from the fields of the day, joined by "; ":

| Field of the day | Reason |
| --- | --- |
| `missingAccounts` above 0 | "{n} account(s) had no valuation" |
| `incompleteAccounts` above 0 | "{n} account(s) held something that could not be valued" |
| A currency line with the status `NoRate` | "no exchange rate for {currency}" |
| A currency line with the status `StaleRate` | "the exchange rate for {currency} was too old (row of {date})" |

---

## 5. Domain

| Type | Kind | Change |
| --- | --- | --- |
| `ReturnMonth` | Value (new, `src/Domain/Performance`) | A month of a period: the month, its days in the period, `Through`, the value at its end, the three sums, `Approximate`, and the return and the return to date, net and gross (R1–R3) |
| `ReturnMonths` | Static (new) | `Of(days)` → the months of the days of a result, from their dates, their statuses and their indexes (R1–R3). No I/O, no clock. It reads no flow: every amount it needs is on a day |
| `ReturnDayResult` | Value (existing) | Gains `Contributed` (R4) |
| `AccountReturn` | Value (existing) | Gains `Months`. `Compute` fills `Contributed` on each day as it walks them and calls `ReturnMonths.Of` on the result. No formula of account-performance changes |
| `ReturnStatus`, `ReturnDayStatus`, `MoneyWeightedRate`, `LegEffects`, `FxFold` | Existing | No change |
| `Report`, `TenantReport`, `ReportExecution` | Existing | No change. The catalog gains a row, not a type |

```text
standing index on d   = the index of the latest day <= d that has one; 1 with none        (R2)
return of month m     = standing(to of m) / standing(day before from of m) − 1
return to date of m   = standing(to of m) − 1
through of m          = the latest day of m that has an index; none -> no figure
contributed on d      = start value + sum over from..d of (money in − money out)           (R4)
```

Invariants:

- The standing index on the last day of the last month is the index at `to`: the months, linked, give the return of the period.
- The `toDatePercent` of the last month equals the `returnPercent` of the period, net with net and gross with gross.
- Every day of the period is in exactly one month, and the `dayCount` of the months add up to that of the period.
- The `moneyIn`, the `moneyOut` and the `advisoryFees` of the months add up to those of `amounts` when none is `null`.
- A period inside one calendar month has one month, with the return of the period.
- On `to`, `value − contributed = amounts.gain` when both are given.

Domain events: none. Nothing is an entity and nothing is stored.

[domain-model.md](../domain-model.md) §8.30 lists these types.

---

## 6. Database

| Table | Change | Index / FK |
| --- | --- | --- |
| `Reports` | One row, `customer-performance` (R6) | None |

Script: `database/schema/0073_performance_report.sql`. It inserts the row when no row has the code, as `0063` does for `customer-income-summary`. No table, column, constraint or index.

The generator reads what `CustomerPerformance` reads (customer-performance §6), once, and the names of R13. The request reads the Customer's Custodial accounts and the first and the last stored day of each (R11), by `UQ_StoredValuations_AccountId_ValuationDate`. Nothing new is stored.

[database-design.md](../database-design.md) §9 and §14 list the script and the row. Do not add EF migrations.

---

## 7. Application use cases

| Kind | Name | Change |
| --- | --- | --- |
| Query | `GetAccountPerformance`, `GetCustomerPerformance` (existing) | Map `months` and, on each day, `contributed` (R1–R5). Nothing else of either answer changes |
| Service | `CustomerPerformance` (existing) | New `PeriodAsync(customer, from, to)`: the status of customer-performance R2, the first day, `valuedThrough` and the period of R5, or its refusal, from the accounts and the bounds of their stored valuations. It is the first part of `ForPeriodAsync`, which now calls it, so the request and the read check a period with one piece of code (R11). `ForPeriodAsync` answers as before |
| Static | `CustomerPerformanceBinder` (new) | `Code` `customer-performance`. `Bind(parameters, today)` → `{ CustomerId, From, To, SnapshotJson }`, with the checks of R9 and R10 |
| Command | `RequestReport` (existing) | A branch for the code: bind, the Customer scope check the Customer Transactions Report uses, then `CustomerPerformance.PeriodAsync` with the refusals of R11. No `asOf` |
| Static | `ReportChartTicks` (new, `src/Application/Reports/Charts`) | The value axis, the labels of money and of a return, and the time axis of chart look "Ticks", with the character width and the least gap as arguments (R30). The C# form of `src/AdviserPortal/src/shared/chart/ticks.ts` |
| Static | `ReportChart` (new, same folder) | `Line(chart)` and `Bars(chart)` → an SVG string (R29, R31, R36). A line chart is given its width and height, the series as days with a value and whether each is incomplete, an optional reference line with its name, whether the axis is of money (with the decimal places) or of a return, and the name of the series when the legend needs one. A bar chart is given its size and its slots: a label and a value or none |
| Static | `CustomerPerformanceReport` (new) | `Build(read, names, snapshot, generatedAt, readAt)` → the content of the PDF as plain records: the header, the nine sections, the three charts as what `ReportChart` is given, and the sentences and labels of §4.5 and §4.8. No I/O. The one place the words of the report are chosen and the one place the return to date of a day is formed (R14) |
| Static | `CustomerPerformancePdf` (new) | `Render(content)` → the PDF bytes, with QuestPDF and `ReportChart`. Layout only |
| Service | `CustomerPerformanceReportGenerator` (new) | `IReportGenerator` for the code: R12 and R13, then `Build` and `Render`. Registered beside the other generators |
| Command | `CreateReportSchedule`, `UpdateReportSchedule`; job `ReportJob.RunScheduled` | No change in this slice: the report had no schedule side, so a schedule that named it was a 404 (R8). [report-schedule-period.md](report-schedule-period.md) §7 gives it one (landed 2026-12-08) |
| Seed | `DemoCatalog.ReportCodes` | Gains `customer-performance` (R39) |

Where each rule lives:

| Rule | Where |
| --- | --- |
| The months and the contributed value (R1–R4) | `ReturnMonths.Of` and `AccountReturn.Compute` |
| The form of the parameters and the checks by the clock (R9, R10) | `CustomerPerformanceBinder` |
| Scope and the checks against the Customer (R7, R11) | `RequestReport`, with `CustomerPerformance.PeriodAsync` |
| The status of the report, every sentence and label, what each chart draws (R16–R28, R32–R35) | `CustomerPerformanceReport.Build` |
| Ticks, marks, end labels, measures (R29–R31, R36) | `ReportChartTicks`, `ReportChart` |
| Pages, tables, footer, the place of each chart (§4.5) | `CustomerPerformancePdf` |

---

## 8. API

No new route.

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| GET | `/accounts/{id}/performance` | `accounts.read` | 200, the item with `months` and `days[].contributed` | as account-performance §8 |
| GET | `/users/customers/{id}/performance` | `accounts.read` | 200, the item with `months` and `days[].contributed` | as customer-performance §8 |
| POST | `/reports/request` | `reports.customer.create` | 202 `{ "id" }` | 400 / 401 / 403 / 404 |
| POST | `/reports/schedules` | `reports.customer.create` | 201 `{ "id" }` with `{ customerId, period }` ([report-schedule-period.md](report-schedule-period.md) R14; landed 2026-12-08) | 400 / 403 / 404 |
| GET | `/reports/executions`, `/reports/executions/{id}` | `reports.customer.read` | 200, `parameters` `{ customerId, from?, to? }`, no `asOf` | as reports §8 |
| GET | `/reports/executions/{id}/download` | `reports.customer.read` | 200 `application/pdf` | 403 / 404 / 409 |

### 8.1 Bodies

`POST /reports/request`, for the first quarter of a year:

```json
{
  "reportId": "2c8f5a36-9e1d-4b74-8a63-1f5d9c2e7b66",
  "parameters": {
    "customerId": "<customer publicId>",
    "from": "2026-01-01",
    "to": "2026-03-31"
  }
}
```

"Since the first day" sends `{ "customerId": "<customer publicId>" }` alone, and the snapshot is the same.

The new fields of `GET /users/customers/{id}/performance` for §1.1: `months`, and `contributed` on one of its 21 days, with most of the other fields of that day left out:

```json
{
  "months": [
    {
      "month": "2026-06", "from": "2026-06-15", "to": "2026-06-30", "dayCount": 16, "through": "2026-06-28",
      "endValue": null, "moneyIn": 63460.00, "moneyOut": 5000.00, "advisoryFees": 0.00, "approximate": true,
      "net": { "returnPercent": 1.0493, "toDatePercent": 1.0493 },
      "gross": { "returnPercent": 1.0493, "toDatePercent": 1.0493 }
    },
    {
      "month": "2026-07", "from": "2026-07-01", "to": "2026-07-05", "dayCount": 5, "through": "2026-07-05",
      "endValue": 59961.58, "moneyIn": 0.00, "moneyOut": 0.00, "advisoryFees": 25.11, "approximate": true,
      "net": { "returnPercent": 1.4063, "toDatePercent": 2.4703 },
      "gross": { "returnPercent": 1.4491, "toDatePercent": 2.5136 }
    }
  ],
  "days": [
    { "date": "2026-06-29", "value": 38470.00, "complete": false, "moneyIn": 0.00, "moneyOut": 5000.00, "contributed": 58460.00, "status": "Incomplete", "index": null }
  ]
}
```

A return of a month has 4 decimal places of a percent, as every return of the two reads. `contributed` has the decimal places of the amounts of the day.

### 8.2 Errors

All refusals are ordinary validation (400 with `errors`, no problem `code`).

| Case | Response |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| A SystemAdmin | 403 |
| A Customer of another Tenant, an unassigned Customer or another Customer; a missing id; the report not granted or not active | 404 |
| No `customerId` | 400 `errors.customerId` |
| `from` or `to` not a date; an unknown field | 400 `errors.parameters` |
| `to` or `from` after the last final day; `from` after `to`; more than 3,660 days | 400 `errors.to` / `errors.from` (R10) |
| A Customer with no Custodial account, or not valued yet | 400 `errors.customerId` (R11) |
| `to` after the Customer's `valuedThrough` or before the first day; `from` after `valuedThrough` | 400 `errors.to` / `errors.from` (R11) |
| A schedule that names the report | 404 until [report-schedule-period.md](report-schedule-period.md) lands; then its §8.2 |

A period that starts or ends on an incomplete day, a flow with no value and a rate with no solution are not errors: the request is accepted and the report says so (R16).

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these rules.

---

## 9. UI

| Portal | Page | Change |
| --- | --- | --- |
| Adviser Portal | Customer page, Reports tab | The period form for the report's code (R37); the History summary of a period. Contract: adviser-portal-reports D116 |
| Customer Portal | Reports page | The same form (R38). Contract: customer-portal C88 |

Neither BFF changes: both already proxy `/reports`, and the form reads nothing new. The portals show no return on a page in this slice; that is roadmap PF4. The pages of the Adviser Portal are [adviser-portal-performance.md](../adviser-portal/adviser-portal-performance.md) (accepted 2026-12-06): they use the words of R19, the sentences of §4.8 and the return to date of R14. Those of the Customer Portal are [customer-portal-performance.md](../customer-portal/customer-portal-performance.md) (accepted 2026-12-06): they use the words of R19, with one sentence for each return taken from statements 3 and 4 of R20, and statement 2.

### 9.1 Seeds and hosting

- `0073` runs with the schema applicator on the next start of `webapi` or `worker`. The row is active and granted to nobody.
- The demo tenant on the VPS gets the grant when an operator runs `webapi --seed-demo` again ([deployment.md](../deployment.md) §12). `TestSeed` grants it in Development on the next start.
- No change to AppHost, `compose.yml` or any setting. QuestPDF is the package in use (2026.9.1); its `Svg` element needs no other package.

What a report can show in Development, which the report does not check:

- The rich seed stores a year of valuations for its Custodial accounts and runs the interest and the advisory fee over it (rich-demo-seed R21, R30), so a report of a rich-seed Customer has days, flows and fees.
- A day is complete only when every holding has a price that is not too old. The demo Custodial account of `TestSeed` is incomplete from 2026-04-05 unless the price job has stored real bars (valuation-run §9.1), and an account that holds an NZX or Tokyo instrument is incomplete on every day ([known issue](../known-issues/eodhd-nz-jp-coverage.md)). A report of such a Customer is `Incomplete`, draws the value chart with a dashed line, and says why.

The functional tests write their own stored valuations, Transactions and rate rows and depend on none of this.

---

## 10. Tests

Suggested layout; the tests are the executable form of §4.

| Project | Where | Assert |
| --- | --- | --- |
| Domain.UnitTests | `Performance/ReturnMonthsTests` | R1–R3: the two months of §1.1 as written, net and gross; the months of account-performance §1.1, from its table of days; a period inside one month; a first and a last month that are part of a calendar month; a month whose last days have no index (`through`, the next month takes the rest, both approximate); a month with no index at all, between two that have one; a `NoCapital` day keeps the index standing; a return with no figure gives months with `null` figures and their amounts; a `null` money of a day makes the sums of its month `null`; each invariant of §5 |
| Domain.UnitTests | `Performance/ContributedTests` | R4: the three steps of §1.1; a period with an opening value; RWT lowers it and an advisory fee does not; `null` from the first day with a `null` money, and with a `null` start value; on `to`, the value less the contributed value is `amounts.gain` |
| Application.UnitTests | `Reports/Charts/ReportChartTicksTests` | R30: every worked case of chart look "The value axis" and "The time axis", with a character width of 7 and a gap of 8 |
| Application.UnitTests | `Reports/Charts/ReportChartTests` | R29, R31–R36, on the SVG read as XML: one stretch per pair of days, dashed where it starts or ends on an incomplete day; the hollow markers of a run of one, two and five; a marker on the edge for a value outside the axis; the filled marker of the last day; the reference line as steps; the axis fitted to the complete days and the reference line; the end labels in full and with their names, and moved apart when they would overlap; a dashed stretch across days with no index and no marker on them; the legend only when it has something to say; one day only; the bars, their slots and their labels, a slot with no bar, one more step for a value at the top, no values when they do not fit, a box of the ground colour behind each value, after the grid lines and before the text, that touches no bar; every size of R31; the worked charts of §1.1 with their labels |
| Application.UnitTests | `Reports/CustomerPerformance/CustomerPerformanceBinderTests` | R9, R10: each field and each 400 with its message; the snapshot with the dates that were sent and no other; the last final day by the clock |
| Application.UnitTests | `Reports/CustomerPerformance/CustomerPerformanceReportTests` | R16–R28, on the content, with §1.1 as the fixture: the header lines; each statement and its condition; the rows of each section; each status of the report; each sentence and label of §4.8; the return to date of a day; the runs of incomplete days; a period above 365 days with its yearly rows; what each chart is given, and no chart of a return when there is none (R35) |
| Application.UnitTests | `Reports/CustomerPerformance/CustomerPerformancePdfTests` | The PDF of §1.1 read with PdfPig: the header, the section titles in order, the footer of each page with its status, the end labels and the axis labels of the three charts as text of the first page |
| Application.FunctionalTests | `Performance/GetAccountPerformanceTests`, `Performance/GetCustomerPerformanceTests` (existing fixtures) | R1–R5: `months` and `days[].contributed` of the two worked examples on the two routes; empty `months` with a `status` other than `Ok`; the field lists of both items |
| Application.FunctionalTests | `Reports/CustomerPerformance/RequestCustomerPerformanceTests` | R7–R11: 202 and the snapshot for no date, one date and two; each 400 of §8.2 with its message; a Customer with External accounts only and one not valued yet; `to` after `valuedThrough` with the run a day behind; a `from` before the first day accepted; a schedule → 404, also with `"scheduled"` on the catalog row; the report not granted → 404 |
| Application.FunctionalTests | `Reports/CustomerPerformance/GenerateCustomerPerformanceTests` | R12–R15, with the world of customer-performance §1.1: the execution succeeds and the PDF holds the figures of §1.1; no `to` reads through the `valuedThrough` of the time of the job; a period that ends on an incomplete day is `Succeeded` and `Incomplete`; a period the read refuses at the job is `Failed` with no file; the generation writes nothing but its file and its status |
| Application.FunctionalTests | `Reports/CustomerPerformance/RequestCustomerPerformanceAccessTests` | R7: no Bearer → 401 not 302; a TenantAdmin, the assigned Adviser and the Customer → 202, and each sees the execution and downloads it; an unassigned Adviser, another Customer and an unknown id → 404; a SystemAdmin → 403; the two-tenant fixture: another Tenant's Customer → 404, and its execution is not seen |
| Infrastructure.IntegrationTests | `AppliedSchema/ReportsSchemaTests`, `TestSeedReportsTests` | The catalog row of R6 after the scripts; six grants of the demo tenant, and a second run adds none (R39) |
| Adviser Portal | Customer page tests | R37: each choice of "Period" sends its dates, with a fixed clock; the line under the select; "Choose dates" refuses a date after the last final day; the History summary of each form of the snapshot; a 400 at the form |
| Customer Portal | Reports page tests | R38: the same form sends `customerId` of the Customer |

No Simulator.Tests: the simulator does not change. The new functional fixtures are `[Parallelizable]`.

Not asserted by a test: how a chart looks on a page. Before the slice lands, the PDF of §1.1 and the PDF of a rich-seed Customer over a year are looked at, printed and on a screen.

---

## 11. Locked in this spec

No new ADR. The report follows [ADR 0017](../adr/0017-background-worker.md) as every report does.

| Item | Lock |
| --- | --- |
| The report | Catalog code `customer-performance`, scope `Customer`, manual only, one Customer per request. Since [report-schedule-period.md](report-schedule-period.md) landed (2026-12-08) also scheduled, by a schedule period, one Customer per schedule |
| Parameters | `customerId`, and two optional days with the meaning of the read; no named period on the server |
| Refusals | At the request, by the clock and against the Customer's accounts; a return with no figure is not a refusal |
| What is printed | The performance of the Customer as read once; the one number formed is the return to date of a day |
| New figures | `months` and `days[].contributed` on both performance reads, worked out in Domain |
| The return of a month | From the standing index: up to the last day of the month that has one, the rest in the next month |
| The PDF | A4 landscape; a header, nine sections, three charts on the first page; every day, every flow and every rate used |
| Charts | Value with the contributed value as a reference line; the return to date; the return of each month. Of the total, after advisory fees |
| Builder | `ReportChart` and `ReportChartTicks` in `src/Application/Reports/Charts`; SVG placed by QuestPDF; the measures of R31 |
| Tables, permissions, problem codes, events, ports, jobs, routes | None |

### Points confirmed

Each point was confirmed as recommended on 2026-12-06. The alternatives are kept for the record.

1. **One spec for the report and `ReportChart`** (roadmap Q19). Recommended: the measures of a chart can only be judged on a page of a report, and the builder has no other reader. Alternative: two specs, the builder first.
2. **The two reads gain `months` and `contributed`** (R1–R5; roadmap M9). Recommended: the report then prints the read and works out no figure, a page of PF4 reads the same months, and a person checks the PDF against the JSON. It follows income-summary, where the tax year read gained the fields its report prints. It changes two landed reads by two fields. Alternative: a Domain function the generator alone calls, with the reads as they are; the PDF then holds figures no route gives.
3. **The return of a month runs to its last day that has an index, and the next month takes the rest** (R2). Recommended: the months always link to the return of the period, and one stale price on the last day of a month does not cost two months their figure, which is the reason roadmap Q11 gave for the bridge. Each such month says "Up to {day}" and is marked approximate. Alternative: a month whose first or last day has no index has no figure; in §1.1 neither June nor July would have one.
4. **A month has no money-weighted return** (R2). Recommended: it would need the rate solved once per month, and the question a month answers is how the investments did. Alternative: both returns per month.
5. **The contributed value counts RWT and NRWT as money out, and has no gross form** (R4). Recommended: it is then the value less the gain of account-performance R23, on every day, and one line on the chart. Alternative: deposits less withdrawals only, which differs from the gain of the summary by the tax.
6. **Two optional dates, and no named period on the server** (R9; roadmap PF3 "Also decide"). Recommended: the read already takes two optional dates, and "last month" is a matter of the clock of the person who asks. The form offers the names (R37). Alternative: a `period` parameter, which is the relative date a schedule needs and belongs with it (roadmap §7).
7. **A date that was not sent is resolved when the worker runs, and the PDF prints both periods** (R12, R18). Recommended: "to the last valued day" then cannot be refused for a run that is a day behind, and the snapshot stays what was sent. Alternative: the request writes the two resolved dates into the snapshot.
8. **The request checks the period against the Customer** (R11). Recommended: a refusal at the form has a message, and a `Failed` execution has none on the list. It costs one read of the accounts and their first and last stored day. Alternative: the request checks the form only, as the Customer Transactions Report does.
9. **A report with no return is still made** (R16). Recommended: as the FIF report: what is missing is a finding. The value chart, the flows and the days are still worth having, and the report says why there is no return. Alternative: refuse at the request when the period starts or ends on an incomplete day, which needs the days read at the request.
10. **Three statuses: Complete, Approximate, Incomplete** (R16). Recommended: a reader must tell a figure that is approximate from one that is missing. Alternative: Complete and Incomplete only.
11. **A4 landscape, with the three charts on the first page** (§4.5, R32–R34). Recommended: the other Customer reports are landscape, the tables of the accounts and of the days need the width, and the page held everything when it was looked at. Alternative: A4 portrait with three charts of the full width, which was looked at too and holds them, with narrower tables.
12. **The three charts of the mockup, of the total, after advisory fees** (R32–R34; roadmap Q18). Recommended: the roadmap's answer. The gross line would lie on the net line: in §1.1 they end 0.04 of a percent apart. The figures before the fee are in the tables. Alternatives: the net and the gross return as two series; a chart per account.
13. **An end label of money writes the amount in full** (R36). Recommended: the chart look says "in the axis format", which gives "60K" for 59,961.58, and the last value is the figure a reader takes from a chart on paper. This changed one sentence of the chart look. Alternative: the axis format, as it was written there.
14. **The values of the bars are written only when all of them fit** (R34). Recommended: twelve months fit; ten years of months do not, and a chart with some values written reads as if the others were missing. Alternative: bars of a quarter or a year for a long period, which is a second rule for what a bar is.
15. **The measures of R31, and the font named in the SVG** (R31). Recommended: they were looked at on a page at these values. The text is real text in the PDF, in the face of the report. Alternative: none was drawn.
16. **The tick functions take the character width and the gap as arguments** (R30). Recommended: the worked cases of the chart look are in pixels, and one unit test then covers the portal's numbers and the report's. Alternative: a second table of worked cases in points in the chart look.
17. **Every day is printed** (R27). Recommended: the chart look asks for every figure of a chart in a table, and roadmap §4 for a figure that can be worked out again by hand. A year is about eight pages. Alternative: the days only for a period of 366 days or fewer, and the month ends above that.
18. **The rates are printed, and the totals per currency are not** (R25, R28). Recommended: the PDF is the record of what can change, and a stored valuation cannot. Alternative: one more column per currency in section 9.
19. **Amounts are grouped by thousands** (R17). Recommended: the report is read by a Customer, its values have six and seven digits, and the labels of a chart are grouped by the chart look. The other reports print no separator (fif-report R14). Alternative: no separator, as the other reports.
20. **Instants in UTC, and no New Zealand time** (R17). Recommended: every day of a return is a UTC date, and the tax reports print New Zealand time because a tax year is cut there. A report that printed both would have two calendars. Alternative: the generation time in New Zealand time as well.
21. **"After advisory fees" and "Before advisory fees"** (R19). Recommended: a Customer reads "net" and "gross" as words about tax. Statement 5 says what each holds. Alternative: "Net" and "Gross", the terms of the glossary. Roadmap PF4 chooses the words of the pages and can take these.
22. **Trade fees, income and tax as sums, for information** (R24). Recommended: the read gives the sums and not each leg, and the Customer Transactions Report lists each Transaction. Alternative: leave the section out.
23. **The External accounts are named as not in the report** (R22; roadmap Q1). Recommended: a Customer who holds most of their money elsewhere must not read the return as that of everything. Alternative: statement 9 alone.
24. **The form's choices, with "Last 12 months" selected** (R37). Recommended: it works for any Customer, because a `from` before the first day is read as the first day, and it is the period most reports of this kind show. Alternative: "Since the first day" selected, or two date inputs only.

### Found on the page

Looked at on 2026-12-05, in a throwaway program outside the repository: the first page of §1.1 and of a made-up year of 365 days with monthly deposits, a withdrawal and three incomplete days, in landscape and in portrait.

- **QuestPDF draws the text of an SVG**, in Lato, the face of the report, and embeds it as text. With a family name it does not know it draws Lato too. So the builder can return one SVG with its labels, as the chart look says, and needs no font file.
- **A landscape page holds the header, the two tables and the three charts**, with chart 1 at 150 points and charts 2 and 3 at 130. With the two yearly rows of a long period it is close to full; a chart that does not fit moves to the next page whole (R29).
- **Text of 7.5 points beside page text of 8.5 reads well**, and a line of 1.25 points is the weight of the portal's 2 px line at this size.
- **The reference line must count for the value axis.** Fitted to the values alone, a reference line below them was cut. R32 fits the axis to both.
- **The label of the first Monday is often dropped**, because a centred label of 11 characters crosses the left edge. The chart look's rule gives that, and the first tick that is drawn carries the year.
- **Hair lines of 0.5 points look uneven in a picture of the page at a low resolution**, where some are drawn dark and some faint. At the resolution of a printer they are even. The page is judged printed or zoomed, not from a thumbnail.
- **A grid line ran through the value of a bar** wherever a value came to rest near a tick: in the made-up year through four of the twelve. A box of the ground colour behind each value cuts the line there (R34), and the figures read cleanly. A white outline around the text was tried first and is not drawn by QuestPDF's SVG renderer. An end label of a line chart is at the right of the plot, where no grid line runs, and needs no box.
- **Two bars in a chart 381 points wide look thin** (§1.1 has two months). A bar is at most 16 points wide by R31; a short period is not the common case.

### Found while writing, not changed here

- **Regulations 210 and 211 of the Financial Markets Conduct Regulations 2014 were not read.** The Financial Markets Authority's summary (S4) says a provider of a discretionary investment management service reports the return of a portfolio for a year and for five years, before tax and after fees, with a bar graph of a bar per year, the value at the start and the end, and the fees. This report gives a return after fees and before the Customer's own tax for any period, and names no method the summary names. It was not written from the regulations and does not say it meets them. The regulations were read on 2026-12-08 for the Customer statement ([reports-roadmap.md](../roadmaps/reports-roadmap.md) §2): regulation 211 asks for an annual report of its own, with the return over the disclosure year and over 5 years as defined in Schedule 21 clause 34, and that report is roadmap F5. This report does not change.
- **The fold of the opening day is not in the read.** `days` starts at `from`, so the rate that folded the value at the start, and the reasons of an incomplete opening day, are in no field. Section 7 lists the rates of the days of the period, and an incomplete opening day has the sentence of its status and no reasons. Adding the opening day to the read is a change to customer-performance that this spec does not make.
- **The time-weighted return of the summary is the return after the advisory fee collected**, not after the fee earned (account-performance R12). Statement 7 says so.
- **A Customer with one account in the reporting currency** gets a report whose total and whose one account have the same figures. Section 4 is still printed.
- **A Customer's return covers less than their net worth** (customer-performance, "Found while writing"). Statement 9 and the list of R22 are what the report says about it.
- **The month of a chart is a calendar month by UTC date.** A deposit made on the morning of 1 July in New Zealand is booked on 30 June UTC and is in June.
- **`AccountReturn.Compute` now gives months for each account of a Customer too**, which no answer carries (R5). They cost a walk of the days.
- **The colours of the report's chart are written in C#** as the light values of chart look "Colours", because the builder cannot read `index.css` (chart look, point 9). `--chart-ref` is not yet a token of the portal.
- **The portal's tick rules and the builder's are two pieces of code**, kept in step by one table of worked cases. A change of a rule in the chart look changes both and both tests.

### Found while building, not changed here

- **The download of a Customer report read every snapshot as the Customer Transactions Report's.** For an Adviser or a Customer, `GET /reports/executions/{id}/download` bound the snapshot with that report's binder, which refuses a snapshot with no `to`, so it answered 404 for this report, and for the FIF report and the income summary too. It now reads `customerId` from the snapshot as the reads of an execution do (R7). The download by a TenantAdmin did not read the snapshot and was not affected.
- **The read refuses a period on `From` or `To`, the request on `from` or `to`** (R11, customer-performance §8.2). `CustomerPerformance.PeriodAsync` gives the refusal as data, the field and the message, and each caller raises it on its own key.
- **The nine rate rows of §1.1 fold a Saturday and a Sunday with the row of the Friday before.** The unit fixture of the report folds so. The functional world of customer-performance §1.1 stores a row for every day, so the PDF made from it lists thirteen rows, the rows of the four days of the weekends among them.
- **The first page holds the header, the two tables and the three charts only when the header is in two columns and the two tables are side by side.** With the tables of section 1 across the page, charts 2 and 3 moved to the second page whole. The layout is the PDF's; the content does not change.
- **The sentence of R35 starts with the sentence of a status**, so it reads "No return is charted: No return is given: …". It is printed as written.
- **A value axis of money that starts at 0 labels its lowest tick "0K"** when the other labels are in thousands, as the portal's rule does for the same values (chart look "The value axis").
- **The label of a month with its year can be the one that is not drawn** (R34): in a year from December, "Jan 2026" is too close to "Dec 2025" and no slot carries 2026. Section 3 names every month with its year.
- **A cash leg has an empty cell for the instrument and the quantity in section 5.** R17's "never an empty cell" is about a figure the read gives as `null`; a cash leg has no instrument at all.
- **The Customer Portal showed no parameters in its History.** C88 adds the period of a Performance Report run there; the other reports are shown as before.
- **The PDF was looked at for §1.1 and for a made-up year** of monthly deposits, a withdrawal and three incomplete days, built from the unit fixture, printed to images at 70, 110 and 220 dots per inch. A rich-seed Customer was not looked at: that needs a running AppHost.

Still open, not this slice:

- The annual report of regulation 211 (reports roadmap F5); this report is not it
- The words of the statements, read by a person who advises clients
- The pages, and the words for net and gross there (roadmap PF4): closed by [adviser-portal-performance.md](../adviser-portal/adviser-portal-performance.md) and [customer-portal-performance.md](../customer-portal/customer-portal-performance.md) (accepted 2026-12-06), which take the words of this report
- A schedule, with a relative date (roadmap §7): closed by [report-schedule-period.md](report-schedule-period.md) (landed 2026-12-08)
- A period by tax year, as a choice of the form
- A second series or a chart per account, a benchmark, risk figures (roadmap §7)
- A data file beside the PDF

---

## 12. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-12-06).

| Doc | Change |
| --- | --- |
| [account-performance.md](account-performance.md) | R25, R26 and §8.1: `months`, and `contributed` on each day (R1–R4 here). §5: `ReturnMonth`, `ReturnMonths`, what `AccountReturn` and `ReturnDayResult` gain. "Still open": the report and the return of each month are this spec. History row |
| [customer-performance.md](customer-performance.md) | R20, R21 and §8.1: the two fields. R9: the record of what was reported is the PDF of this spec. §7: `CustomerPerformance.PeriodAsync`, and the report generator as a caller. §2 Out and "Still open": the report is this spec. A History section |
| [reports.md](reports.md) | Intro: a sixth report. §6 and §6.1: script `0073`, the seeded code and PublicId, triggers `manual` only, six demo grants. §7.1: the parameters `{ customerId, from?, to? }`. A new §9.2d "Performance Report" that points here. §9.3: a report draws a chart; the builder and the measures are here. §10: the period form. §12 "First reports" and "Triggers in phase". History row |
| [adviser-portal-chart-look.md](../adviser-portal/adviser-portal-chart-look.md) | "Charts in a report PDF": the measures, the builder's place and the charts of the performance report are set here; an end label of money writes the amount in full (R36); the reference line counts for the value axis (R32); the value of a bar stands on a box of the ground colour and is written only when all fit (R34); the tick functions take the character width and the gap (R30). "Tests": the worked cases are the test of `ReportChartTicks`, called with 7 and 8. "Still open": the row of the performance report is closed. History row |
| [adviser-portal-reports.md](../adviser-portal/adviser-portal-reports.md) | Backend prerequisites: six seeded reports and the new PublicId. A new section "Performance Report" with D116: the period form of R37, no schedule form, the History summary, the 400 at the form, and its tests. History row |
| [customer-portal.md](../customer-portal/customer-portal.md) | A new section "Performance Report" with C88: the form of D116 with `customerId` of the Customer. "Reports page (field bindings)": the period form. History row |
| [demo-tenant-seed.md](demo-tenant-seed.md) | §1, R8, R12 and §10: six report grants, `customer-performance` among them. History row |
| [deployment.md](../deployment.md) | §12: the demo seed writes six report grants |
| [valuation-history.md](valuation-history.md) | "Found while writing": the record of the currency a performance figure used is the PDF of this report, which prints the currency and every rate it used (R15, R18, R25). History row. [valuation-run.md](valuation-run.md) does not change: the report reads the stored rows through `CustomerPerformance` and adds no reader |
| [api-design.md](../api-design.md) | The two performance reads: the two fields. The reports catalog: `customer-performance`, its parameters and its 400 cases; manual only. Change log |
| [domain-model.md](../domain-model.md) | §8.30: `ReturnMonth`, `ReturnMonths`, the two fields and the invariants of §5. §11: a sixth catalog row is data, not a type. Change log |
| [database-design.md](../database-design.md) | §9: `0073_performance_report.sql`. §14: the catalog row, and six demo grants. Change log |
| [architecture.md](../architecture.md) | `ReportChart` in `Application`, and the generator on `worker` |
| [function-plan.md](../function-plan.md) | §6: the Performance Report beside the tax reports |
| [glossary.md](../glossary.md) | New terms: Performance report, Return of a month, Standing index, Contributed value, ReportChart. "Chart look": the builder exists and its measures are in this spec. "Demo seed": six report grants. "Performance (of an Account)" and "Performance (of a Customer)": the months |
| [performance-roadmap.md](../roadmaps/performance-roadmap.md) | PF3 and §9 step 3: accepted. §8: Q17 to Q19 name the rules that write them |
| [features/README.md](README.md), [../README.md](../README.md), [future-plans.md](../future-plans.md) §1 step 5 | The status |

---

## 13. Where it lives

The slice landed in fifteen behaviours, in the order of the suggested commits it replaces: each a failing-tests commit and then its code, except the ninth, the move of the period onto `PeriodAsync`, a refactor in one commit. The access tests found the download of R7 broken, and its fix is a commit of its own.

| Part | Code | Tests |
| --- | --- | --- |
| The months and the contributed value (R1–R4) | `src/Domain/Performance/ReturnMonth.cs` (`ReturnMonths.Of`), `AccountReturn.cs` (`Months`, `ReturnDayResult.Contributed`) | `tests/Domain.UnitTests/Performance/ReturnMonthsTests.cs`, `ContributedTests.cs` |
| The two reads (R5) | `src/Application/Performance/PerformanceDtos.cs` (`Months`), `AccountPerformanceDto.cs` (`ReturnMonthDto`), `CustomerPerformanceDto.cs` | `GetAccountPerformanceTests`, `GetCustomerPerformanceTests`, with `PerformanceMonths` |
| The ticks (R30) | `src/Application/Reports/Charts/ReportChartTicks.cs` | `tests/Application.UnitTests/Reports/Charts/ReportChartTicksTests.cs` |
| The charts (R29, R31–R36) | `src/Application/Reports/Charts/ReportChart.cs`, `ReportChartInputs.cs` | `ReportChartLineTests`, `ReportChartBarsTests`, reading the SVG with `ChartSvg` |
| The catalog row and the grants (R6, R39) | `database/schema/0073_performance_report.sql`; `DemoCatalog.ReportCodes` | `ReportsSchemaTests`, `TestSeedReportsTests`, `DemoTenantSeedTests`; the catalog lists of the functional tests |
| The parameters (R9, R10) | `src/Application/Reports/CustomerPerformance/CustomerPerformanceBinder.cs` | `CustomerPerformanceBinderTests` |
| The period against the Customer (R11) | `CustomerPerformance.PeriodAsync`, which `ForPeriodAsync` starts from; `CustomerPerformanceBinder.EnsurePeriod` | The performance tests, unchanged, and `RequestCustomerPerformanceTests` |
| The request (R7, R8, R11) | The branch of `RequestReport`; the schedules unchanged | `RequestCustomerPerformanceTests` |
| The content (R14, R16–R28, R32–R35) | `src/Application/Reports/CustomerPerformance/CustomerPerformanceReport.cs`, `CustomerPerformanceContent.cs` | `CustomerPerformanceReportTests`, with §1.1 in `PerformanceReportFixture` from `CustomerExample` |
| The PDF and the generation (R12–R15, R29) | `CustomerPerformancePdf.cs`, `CustomerPerformanceReportGenerator.cs`, registered in `src/Infrastructure/DependencyInjection.cs` | `CustomerPerformancePdfTests`, `GenerateCustomerPerformanceTests` |
| Access (R7) | The scope check of every Customer report; `DownloadReportResult` reads `customerId` from the snapshot | `RequestCustomerPerformanceAccessTests` |
| Adviser Portal (R37, D116) | `src/AdviserPortal/src/features/reports/CustomerPerformanceGenerate.tsx`, `performancePeriod.ts`, `reportLabels.ts` (`parametersSummary`); `shared/time/days.ts` (`addMonths`, `lastOfMonth`) | `performancePeriod.test.ts`, `reportLabels.test.ts`, `CustomerDetailPage.test.tsx` (D116) |
| Customer Portal (R38, C88) | `src/CustomerPortal/src/features/reports/ReportsPage.tsx`, `performancePeriod.ts`; `shared/time/days.ts` | `performancePeriod.test.ts`, `portal.test.tsx` (C88) |

The access tests of the roles, the 404s and the 403 passed on their first run, through the scope check every Customer report uses; the download by an assigned Adviser failed, and is the red of the fix.

---

## 14. Sources

The codes S1, S2 and S4 are those of roadmap §11. S1 and S2 are cited through account-performance, which read them on 2026-12-05 and names the provisions; this spec adds no rule of a method. S4 and S5 were read for this spec on 2026-12-05, each as a page of its site, and are summaries, not law.

| Code | Source |
| --- | --- |
| S1 | CFA Institute, *Global Investment Performance Standards (GIPS) for Firms*, 2020: <https://www.gipsstandards.org/wp-content/uploads/2021/03/2020_gips_standards_firms.pdf> |
| S2 | CFA Institute, *GIPS Standards Handbook for Firms*: <https://www.gipsstandards.org/wp-content/uploads/2021/04/gips-standards-handbook-firms.pdf> |
| S4 | Financial Markets Authority, "Discretionary investment management services" (page last updated 2 June 2026), which names regulations 210 and 211 of the Financial Markets Conduct Regulations 2014: <https://www.fma.govt.nz/business/services/dims/>. The regulations themselves were not read: <https://www.legislation.govt.nz/regulation/public/2014/0326/latest/whole.html> and the copy of the New Zealand Legal Information Institute refused the fetch |
| S5 | Financial Markets Authority, "Misleading advertising of investment products" (page last updated 13 October 2021), guidance for consumers: <https://www.fma.govt.nz/consumer/investing/investing-basics/misleading-advertising-of-investment-products/> |

---

## 15. History

What changed in this file after it was accepted. The text of each change is in git (`git log -p -- docs/features/performance-report.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-12-06 | [adviser-portal-performance.md](../adviser-portal/adviser-portal-performance.md), [customer-portal-performance.md](../customer-portal/customer-portal-performance.md) | §2 Out, §9 and "Still open": the pages of the two portals |
| 2026-12-08 | [report-schedule-period.md](report-schedule-period.md) | R8: manual and scheduled, a schedule by a schedule period. R9: `period` refused on a request. R12: a scheduled run that cannot be read, and the stored reason. §2 Out, §7, §8, §8.2 and "Still open": the schedule. Accepted, not landed |
| 2026-12-08 | [customer-statement.md](customer-statement.md), [reports-roadmap.md](../roadmaps/reports-roadmap.md) | §11: regulations 210 and 211 read; the annual report of regulation 211 is reports roadmap F5. No rule changes |
| 2026-12-08 | [report-batches.md](report-batches.md) | R8: the report takes a report batch. Accepted, not landed |
| 2026-12-10 | [funds-under-management-report.md](funds-under-management-report.md) | R31: a second report draws a chart with these measures. Accepted, not landed |
| 2026-12-11 | — | The status note: regulations 210 and 211 were read on 2026-12-08, as §11 says. No rule changed |
| 2026-12-28 | [fund-tax.md](fund-tax.md) | R24, statement 8: the words beside the tax withheld name the tax of a managed fund. No figure changes. Accepted 2026-12-28, landed 2026-12-28 |
| 2026-12-29 | [fund-update.md](fund-update.md) | R29: two more drawings of the builder, a pie and a risk scale. No chart of this report changes. Accepted 2026-12-29, landed 2026-12-29 |
