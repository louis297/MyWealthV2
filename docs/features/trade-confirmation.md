---
title: "Trade confirmation"
status: accepted
language: en
owner: ""
created: 2026-12-09
last_updated: 2026-12-27
related:
  - managed-funds.md
  - ../roadmaps/reports-roadmap.md
  - ../future-plans.md
  - reports.md
  - report-batches.md
  - customer-statement.md
  - orders.md
  - trade-settlement.md
  - broken-trade-retry.md
  - trade-fees.md
  - cross-currency-trades.md
  - rebalances.md
  - transaction-source.md
  - outbox.md
  - demo-tenant-seed.md
  - rich-demo-seed.md
  - ../adviser-portal/adviser-portal-reports.md
  - ../adviser-portal/adviser-portal-dashboard.md
  - ../customer-portal/customer-portal.md
  - ../adr/0017-background-worker.md
  - ../adr/0018-transactional-outbox.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../architecture.md
  - ../glossary.md
  - fund-dealing.md
  - fund-pricing-errors.md
---

# Trade confirmation

Item **RP4** of [reports-roadmap.md](../roadmaps/reports-roadmap.md), step 4 of its §9: "the trade confirmation". It writes the roadmap's **Q8** and **Q9** as rules, and it follows the roadmap's principle **P11** through the automatic reports of a Customer ([report-batches.md](report-batches.md) R31–R35).

A Customer whose Adviser bought or sold through the firm sees the trade as a row in the portal, with the broker's price, dates and reference ([orders.md](orders.md) R35, R38). They have nothing to keep. This slice adds an eighth catalog report, the **Trade Confirmation**: a PDF of one page that the platform makes by itself when a fill of an order is posted, for a Customer the report is turned on for. When the broker later takes the trade back, the platform makes a second document, the **trade cancellation notice**. The first file is never changed.

It is the first report made by an event. [reports.md](reports.md) has named an "event enqueue hook" since its first version and the code never had one (roadmap §1.2). This slice builds it: a domain event goes through the outbox to the `worker` ([ADR 0018](../adr/0018-transactional-outbox.md)), a handler stores a report execution with the trigger kind `Event`, and the report job makes the file as it makes any other.

New: the catalog row `customer-trade-confirmation`; the domain events `OrderFillPosted` and `OrderFillBroken`; the event side of a report, with an **event key** on an execution (the column `ReportExecutions.EventKey`, one script); `documents` on the fill item and on `execution` of the transaction item; the filter `triggerKind` on `GET /reports/executions`; the route `POST /reports/executions/{id}/retry`; links on the order page and the transaction page of the Adviser Portal and on the activity of the Customer Portal. The seeds grant eight reports, and the rich seed turns the report on for one Customer. No permission, problem code, table, setting, queue or AppHost resource. No change to the Back Office.

**Status is `accepted` (2026-12-09), landed 2026-12-09.** It is a build contract. Where the code and its tests are: §13. The twenty points of §11 were confirmed as recommended on 2026-12-09. The docs listed in §12 were changed with the acceptance, except those that change with the code.

---

## 1. Summary

| | Today | After this slice |
| --- | --- | --- |
| A document for a trade | None. The portal row shows the broker's data | A **trade confirmation**, a PDF of one page per fill (R10, R19–R22) |
| Who gets one | — | A Customer the report is turned on for, when the fill is posted. Off for everyone until turned on (R10, R28) |
| A trade the broker takes back | The Reversal is a row in the portal | A **trade cancellation notice**, a second PDF, when the trade had a confirmation (R12, R23) |
| A report made by an event | Named in reports.md, not built | Built: a domain event, the outbox, a handler, an execution with the trigger kind `Event` (R4–R9) |
| One event, one document | — | An **event key** on the execution; a second delivery of the same event stores nothing (R7) |
| Where it is found | — | On the trade: the fill of the order and its Transaction. Not in the lists of executions, unless asked for (R25, R26) |
| A document that failed | — | A TenantAdmin has it made again (R27) |

The rule that distinguishes this slice: the ledger does not wait for a document. A fill is posted as it is today, and the event that asks for its confirmation is stored in the same database transaction. Everything after that is the `worker`'s, and no failure of it touches the posting.

### 1.1 Worked example

A Tenant has the report granted. A TenantAdmin has turned the Trade Confirmation on for Customer A, on A's Customer page; for Customer B nobody has. Each has a Custodial account in USD. Their Adviser places two orders to buy 10 ACME.SIM, one per account.

| Time (UTC) | What happens |
| --- | --- |
| 2026-12-10 10:00:05 | `broker-sync` reads two `Fill` reports: 10 at 100.12, trade date 2026-12-10, settlement date 2026-12-12, contract note `SIM-CN-0007` and `SIM-CN-0008`. It posts two `Buy` Transactions. Each posting stores an `OrderFillPosted` event in the outbox, in its own database transaction (R4) |
| 10:00:12 | The outbox job delivers the two events. For A's fill the handler stores an execution of `customer-trade-confirmation` with the trigger kind `Event`, the event key `{fillId}:Confirmation` and the snapshot `{ customerId, orderId, fillId, document: "Confirmation" }`, and queues its job (R6, R7, R13). For B's fill it stores nothing: the report is off for B (R10) |
| 10:00:13 | The report job makes A's PDF |

A's confirmation prints (R20, R21):

| Line | Value | From |
| --- | --- | --- |
| We bought for you | 10 ACME.SIM, Acme Corporation | The security leg; the Instrument |
| Price | 100.12 USD | `execution.price` |
| Trade date, settlement date | 2026-12-10, 2026-12-12 | `execution` |
| Broker reference | SIM-CN-0007 | `execution.brokerReference` |
| Gross amount | 1,001.20 USD | The `Principal` cash leg |
| Brokerage | 5.00 USD | The `Fee` cash leg |
| Total paid from your account | 1,006.20 USD | The net cash of the fill |

The lines add up: 1,001.20 + 5.00 = 1,006.20. The generator prints the three stored amounts and checks them; it works none of them out (R17).

A opens their account in the Customer Portal. The row "Bought 10 ACME.SIM at 100.12" has a link "Trade confirmation" (R33). B's row has none. A's History on the Reports page does not list the document (R26).

On 2026-12-11 the broker sends a `Broken` report for A's fill, which has not settled. The flow posts the Reversal of the `Buy` ([trade-settlement.md](trade-settlement.md) R29) and stores an `OrderFillBroken` event. The handler finds A's confirmation and stores a second execution, with the key `{fillId}:Cancellation` (R12). The notice prints the trade as it was confirmed, "The broker cancelled this trade on 2026-12-11.", and "The entries of this trade were reversed on 2026-12-11. 1,006.20 USD was paid back into your account." (R23). A now has two files. The first one is the file of 10 December, unchanged.

If the outbox delivers the event of 10:00:05 a second time, the handler finds an execution with the same event key and stores nothing (R7).

What the example shows:

- **Nothing is asked for.** Nobody requested either document. The event did.
- **Nothing is made for a Customer nobody turned it on for.** B traded the same day and has no file.
- **A cancellation is a second document.** The confirmation is a record of what the firm told the Customer on that day.
- **The figures are the ledger's.** Every amount is a leg of the Transaction or a field of its fill.

---

## 2. Scope

**In**

- Domain: the events `OrderFillPosted` and `OrderFillBroken`, raised by `Order`; `EventKey` on `ReportExecution`, and the trigger kind `Event`.
- Application: the event side of a report (`IEventReportRequests`) and the one service that stores an execution for an event; the two handlers of the trade confirmation; its generator, with both documents; `documents` on the order reads and the transaction reads; the filter `triggerKind`; the retry of a failed execution of an event; the automatic reports of a Customer also list a report made by an event.
- Database: one script, for the column, its CHECK, two indexes and the catalog row.
- HTTP: `POST /reports/executions/{id}/retry`; `triggerKind` on `GET /reports/executions`; `documents` on the fill item of `GET /orders/{id}` and on `execution` of the transaction item.
- Adviser Portal: the documents on the order page and on the transaction page, with "Make again" for a TenantAdmin; the sentence of the report in the section "Automatic reports"; the report lists leave the report off.
- Customer Portal: the two links on the account activity.
- Infrastructure: `webapi --seed-demo` and `TestSeed` grant the report; the rich seed turns it on for one Customer (R34, R35).
- Tests: §10, with the cross-tenant 404 of the retry and a two-tenant test that an event of one Tenant stores no execution in the other.

**Out**

- A confirmation asked for by a person: no request, no schedule, no batch (R1). A trade made while the report was off for its Customer has no confirmation, and nothing makes one later (point 6).
- A confirmation for a trade a person typed on an External account, and for any Transaction that is not a fill (R11).
- One confirmation per order or per trade date (R10, point 2).
- An advice for a dividend, an interest payment, a deposit or a withdrawal. The event path of this slice is built so that such a report is a handler, a generator and a catalog row; none is added (roadmap RP4, "Also decide").
- Sending a document, and telling a Customer, an Adviser or anyone that one was made or that one failed (roadmap F1).
- A second try by the platform when a generation fails. A person asks for it (R27).
- A replay of a dead-lettered outbox message (outbox "Still open"). An event that was never delivered makes no document (R9).
- A document for a break that changes later. A notice says what was true when it was made (R23); a try after a reopening ([broken-trade-retry.md](broken-trade-retry.md)) and a break resolved by hand make no further document.
- A trade broken after it settled. The platform does not process one today (trade-settlement R27).
- The settlement of a trade as a document. Whether a trade has settled is shown in the portals (orders R43).
- A claim that the document is what a regulation or a market rule asks for. None was read for this spec (R24, §14).
- A logo, a language other than English, a file format other than PDF.
- A purge of old files (reports §6.3).
- A change to how a fill is posted, priced, charged or reversed.
- The Back Office.

---

## 3. Stories

1. As a Customer I find, on the row of a trade, a document that says what was bought or sold for me, at what price, on which dates, what it cost and what the firm charged.
2. As a Customer whose trade the broker cancelled I find a second document that says so and what happened to the entries. My first document is still there.
3. As an Adviser I open an order of my Customer and see, per fill, whether its confirmation was made, and I can open it.
4. As a TenantAdmin I turn the Trade Confirmation on for one Customer, so that the firm's trades for that Customer are confirmed and nobody else's are.
5. As a TenantAdmin I see that a confirmation could not be made and have it made again.
6. As an operator of a platform that is not in production I know that a day of trading does not fill the disk with a file per fill, because the report is off until someone turns it on.
7. As the platform I post a fill whether or not a document can be made for it, and I make each document once however often its event is delivered.
8. As an auditor I read, from a fill, the execution of its confirmation with its file, and every execution that failed before one succeeded.

---

## 4. Rules

### 4.1 The report in the catalog

| ID | Rule |
| --- | --- |
| R1 | **Catalog row.** Code `customer-trade-confirmation`, PublicId `6e1b4c83-7a2f-4d96-a5c8-0b3e9f7d1a88`, name "Trade Confirmation", function "A confirmation of each trade the firm makes for a Customer on an account held on the platform, and a notice when the broker cancels a trade.", scope `Customer`, allowed triggers `["event"]`, active. It has no request by hand, no schedule and no batch: `POST /reports/request`, `POST /reports/schedules` and `POST /reports/batches` with its id → 404, because the trigger is not allowed (reports R3) and it has no schedule side and no batch side. `GET /reports` lists it like any granted active report. A Tenant uses it only when it is granted (reports §5). |
| R2 | **Access.** No new permission. An execution of this report is a Customer-scoped execution: it is read and downloaded by `GET /reports/executions/{id}` and `/download` with `reports.customer.read`, by a TenantAdmin of the Tenant, the Adviser of the Customer and the Customer themselves, as today (reports R5, R8, §8.1). `POST /reports/executions/{id}/retry` takes `reports.tenant.create`, so only a TenantAdmin calls it; an Adviser, a Customer and a SystemAdmin → 403. Missing or dead Bearer → 401, never 302. Path `{id}` and every JSON id are PublicId. An execution of another Tenant, and an id that is no execution → 404, not 403. |
| R3 | **What stays.** A fill is posted, charged, settled and broken as today (orders R31–R36, trade-settlement R26–R33). No rule of this slice can refuse or delay a posting: the only thing added to its database transaction is the stored event (R4). A request, a schedule and a batch of every other report are unchanged. |

### 4.2 From an event to an execution

| ID | Rule |
| --- | --- |
| R4 | **Two domain events.** `OrderFillPosted` is raised by the `Order` when one of its fills becomes `Posted` (orders R31). `OrderFillBroken` is raised by the `Order` when a fill that is `Posted` becomes `Broken`, with the outcome `Reversed` or `NotApplied` (trade-settlement R29, R30). A `Pending` fill that is broken (`NotPosted`) raises nothing, and neither does a later try or a resolution by hand. Each event carries four values and no entity: `TenantId`, the PublicId of the order, the PublicId of the fill, and `OccurredAt`, the platform time. Each is stored in the outbox in the database transaction that changed the fill (outbox R1), with its Tenant in the column. |
| R5 | **The event side of a report.** A report that the platform makes from a domain event has an **event side** beside its request side (§7), as a report that takes a batch has a batch side (report-batches R4). In this slice: `customer-trade-confirmation`. The handlers of a report's events are in its folder; the outbox delivers to them on the `worker` (outbox R2). No handler runs on `webapi`. Since [advice-document.md](advice-document.md) (R8; accepted and landed 2026-12-23) the event side also says whether the report reads the choice of a Customer: this report does. A third report has an event side, `customer-unit-confirmation`, and reads no choice ([fund-dealing.md](fund-dealing.md) R37, R38; accepted 2026-12-26, landed 2026-12-26). A fourth: `customer-pricing-error-notice`, made by `PricingErrorApplied`, one per account that got too little ([fund-pricing-errors.md](fund-pricing-errors.md) R37; accepted 2026-12-27, landed 2026-12-27). |
| R6 | **Storing the execution.** A handler works out the Customer, the snapshot and the event key of the document (R10–R13) and hands them to one service, which stores an execution only when all of these hold at that moment: the report is active, is granted to the Tenant of the event and allows the trigger `event`; and, when the handler asks for it, the report is turned on for the Customer as an automatic report (R28). Otherwise it stores nothing and the event is done: nothing records that a document was not made, as nothing records a schedule that did not run for a revoked grant (reports §7.1). The execution has the trigger kind `Event`, no person, no schedule, `CreatedBy` `system`, the snapshot and the event key. Its job is then queued as the job of a request is (`ReportJob.Execute`, reports R10). |
| R7 | **Event key, and once.** An execution made for an event stores an **event key**: a text of at most 100 characters that names the document within its report. For this report it is the PublicId of the fill, a colon and the document: `{fillId}:Confirmation` or `{fillId}:Cancellation`. Among the executions of one Tenant and one report that are not `Failed`, an event key is unique; the database enforces it. When the service of R6 finds an execution with the key that is not `Failed`, it stores nothing; when that execution is still `Queued` it queues its job again, in case the first delivery stopped between the two. So an event that is delivered twice makes one document (outbox R3). A `Failed` execution does not hold the key, which is what lets a person have the document made again (R27). |
| R8 | **The trigger kind `Event`.** An execution has it if and only if it has an event key. The schema has allowed the value since the first script of reports; no execution has had it. The execution item returns it as `triggerKind`. |
| R9 | **A handler that fails.** A handler that throws is the outbox's: the message is tried again on a later run, five times, and is then dead-lettered (outbox §11). A dead-lettered event makes no document. Nothing tells anyone, and nothing replays it (§2 Out). A handler does not throw for a document that is not to be made (R6, R10, R12). |

### 4.3 Which trades

| ID | Rule |
| --- | --- |
| R10 | **A confirmation per fill** (roadmap Q8). When `OrderFillPosted` is handled, the handler reads the fill, its order and the Account of the order. The Customer of the document is the Customer of that Account, whatever their status. The confirmation is made when the report is turned on for that Customer at that moment (R6, R28) and the fill is `Posted`. A fill that is already `Broken` when its event is handled gets no confirmation: the trade no longer stands. Every fill counts alike: of an order a person placed and of a rebalance order (orders R5), a buy and a sell, the first fill of an order and a later one. An order filled in three parts has three confirmations. A fill of a fund account makes no document: the Account has no Customer, the event is skipped, and no failed execution is stored ([managed-funds.md](managed-funds.md) R24; accepted and landed 2026-12-25). |
| R11 | **What has none.** A fill that is `Pending` has none until it is posted. A `Buy` or `Sell` that is not a fill has none: a trade typed on an External account, where the firm made no trade; a trade with the source `Manual`, `Seed`, `Migration` or `Rebalance` from before orders. No other type of Transaction has one. The Reversal of a fill is the subject of R12, not of a confirmation. |
| R12 | **A cancellation notice follows its confirmation.** When `OrderFillBroken` is handled, the notice is made when the fill has an execution with the key `{fillId}:Confirmation` that is not `Failed`. The automatic report of the Customer is not read: a Customer who holds a confirmation is told that the trade was cancelled, also when the report was turned off in between. A fill with no confirmation, or with only failed ones, gets no notice. One fill has at most one notice (R7). |
| R13 | **The snapshot.** `{ "customerId": "uuid", "orderId": "uuid", "fillId": "uuid", "document": "Confirmation" }`, or `"Cancellation"`. `customerId` is there so that the visibility and the `customerId` filter of executions work as for any Customer-scoped report (reports R18, §8.1). No date, no `asOf`. |
| R14 | **Never changed.** An execution that has ended does not change, and neither does its file (report-schedule-period R19). A break makes a second document and leaves the first. A confirmation stays downloadable after its trade was cancelled. |

### 4.4 Generation

| ID | Rule |
| --- | --- |
| R15 | **What is read.** The generator takes the platform time as `readAt` and reads: (a) the fill and its order, as the order item gives them (orders R15), with the `break` of the fill (trade-settlement R34); (b) the Transaction of the fill, with its legs, its execution detail, its fee detail and its FX detail, as the transaction item gives them; for a notice whose break has the outcome `Reversed`, also the Reversal; (c) the Tenant's name and firm details (customer-statement R29–R31), the Customer's name, and the name and the currency of the Account. It reads no price, no rate, no valuation and no balance. |
| R16 | **Refusals.** Each ends the execution `Failed` with the failure kind `Refused` and the message, and writes no file (report-batches R15): the fill or its Transaction is not found in the Tenant, or its Account is not the Customer's → `The trade of this document was not found.`; `document` is `Cancellation` and the fill is not `Broken` → `This trade was not cancelled.` Neither can happen to an execution the handlers made; they are the checks every generator makes again (reports §2 "Generation re-validates scope"). |
| R17 | **No figure is formed.** Every amount the document prints is the amount of a leg or a field of the fill (roadmap P1). The gross amount is the `Principal` cash leg of the Transaction on the Account, the brokerage is its `Fee` cash leg, and the net amount is the net cash stored on the fill when it was posted (orders R31). The generator checks that the gross amount and the brokerage, with their signs, add up to the net amount, to the cent of the Account's currency. When they do not, the execution is `Failed` with the kind `Faulted`: the ledger and the fill disagree, and a document would hide it. A failed check is a `Failed` execution, as on the Customer Statement (customer-statement §11, "The checks"). |
| R18 | **Repeatable.** A confirmation prints only what does not change once the fill is posted: the Transaction, its details, the order's side, quantity and placed day, the names. It does not print whether the trade has settled or was broken, which are facts of the day it is read. So a confirmation that is made again (R27) has the same content, apart from its generation time and a name that was changed in between. A cancellation notice prints the outcome of the break as it is at `readAt`, and says when it was read (R23). |

### 4.5 What the PDF prints

The PDF is built in code with QuestPDF, A4 portrait with margins of 30 points: it is a letter of one page, not a table of a period. The words of each sentence and label are those of this section. The page was drawn with seeded data before the slice landed (roadmap P9; §10), and these are its measures:

- A4 portrait, 595 × 842 points, margins of 30 points. Body text 10 points; the title 18 points, bold, on the left, with the firm block on the right, its first line bold; each heading 12 points, bold.
- The header lines of R19 under the title; a sentence that follows them directly (the break, on a notice) stands 8 points apart.
- Each table of R20 and R21 has two columns: the label, 190 points wide, and the value; a thin grey line under each row.
- The footer, on every page, 8.5 points: the Customer's name on the left, the title with the reference in the middle, "Page {n} of {m}" on the right.
- Headings the rules above do not name, added when the page was drawn: on a confirmation "The trade" over R20, "The amounts" over R21 and "About this document" over R22; on a notice "What happened" over the sentence of the outcome, and "About this document" over its statements, in the order of R23. The tables of a notice stand under one heading, "The trade as it was confirmed".
- Each document drawn took one page with about a third of it free.

| ID | Rule |
| --- | --- |
| R19 | **Header and footer.** The header: the firm block (customer-statement R31); the title, "Trade Confirmation" or "Trade Cancellation Notice"; "Customer: {name}"; "Account: {account name} ({currency})"; "Reference: {reference}", the first 8 characters of the PublicId of the fill's Transaction, which is the reference the Customer Statement prints for the same entry (customer-statement R23); "Generated: {time} (UTC)". The footer on every page: the Customer's name, the title with the reference, and "Page {n} of {m}". |
| R20 | **The trade.** A table of labels and values, in this order. "We bought for you" or "We sold for you": the quantity, the symbol and the name of the Instrument. "Price": the price of the execution detail with the quote currency of the Instrument, "per unit". "Trade date" and "Settlement date": those of the execution detail. "Booked to your account": the UTC date of `bookedAt`. "Broker reference": the `brokerReference`; the line is left out when it is `null`. "Order": "{Buy or Sell} {order quantity} {symbol}, placed {UTC date of placedAt}". Under the table, when the order has a `rebalanceId`: "This trade is part of a rebalance of your portfolio." A quantity and a price are printed with up to 8 decimal places and no trailing zeros. |
| R21 | **The amounts.** A table of three lines in the Account's currency, each amount printed without a sign and with the decimal places of the currency (reports §9.3). "Gross amount". "Brokerage"; with no `Fee` leg the value is "None". Then, for a buy, "Total paid from your account", and for a sell, "Net amount paid into your account". When the Transaction has an FX detail, which only a sell can have (orders R9, R34): "The price is in {base currency}. The amounts were converted to {quote currency} at {rate}, the rate of {rateAsOfDate}." When there is a `Fee` leg (roadmap Q8): "Brokerage is worked out on the whole order. When an order is filled in more than one trade, each confirmation shows the part charged with that trade." |
| R22 | **About this document.** Three statements, each printed as written, with `{firm}` the first line of the firm block. (1) "This confirms a trade {firm} made for you through its broker. It is not advice." (2) "The cash and the securities of this trade are in your account from the day it was booked. Cash from a sale can be withdrawn once the trade has settled." (3) "Check this against your own records. If it is not what you expect, tell {firm}." and, when the firm details have a contact line, that line after it. Under them: "The trade date and the settlement date are the broker's. Every other date is a UTC date." |
| R23 | **The cancellation notice.** The header of R19 with its own title. First "The broker cancelled this trade on {UTC date of the break}." and, when the break has a reason, "Reason given by the broker: {reason}". Then the tables of R20 and R21, headed "The trade as it was confirmed". Then one sentence by the outcome of the break at `readAt`. `Reversed`: "The entries of this trade were reversed on {UTC date of the Reversal's bookedAt}. {net amount} was paid back into your account." for a buy, or "… was taken back from your account." for a sell, with the net cash of the Reversal on the Account, without a sign, and "Reference of the reversal: {reference of the Reversal}". `NotApplied`: "The entries of this trade are still in your account. {firm} is correcting your account." `ResolvedByHand`: "The entries of this trade were not reversed. {firm} has corrected your account with other entries." Then "This is what was known at {readAt} (UTC)." and statement 3 of R22. Its statement 1 reads "This tells you that the broker cancelled a trade {firm} had confirmed to you. It is not advice." |
| R24 | **What neither document prints.** No balance, no holding and no cost: the Customer Statement has them. Whether the trade has settled. The price limit and the reference price of the order, who placed it, its memo. The fee schedule. The broker's name. No tax. No statement that it is the document a regulation or a market rule asks for, and no name of one (roadmap P5; §14). |

### 4.6 Found from the trade

| ID | Rule |
| --- | --- |
| R25 | **`documents` on a fill.** The fill item of `GET /orders/{id}` (orders R15) and `execution` of the transaction item (orders R38), on a fill's Transaction and on its Reversal, gain `documents`: `{ "confirmation": { "executionId", "status" } or null, "cancellation": { "executionId", "status" } or null }`. Each names the newest execution, by `created`, with that event key, and its status: `Queued`, `Running`, `Succeeded` or `Failed`. `null` when there is none. Every caller who reads the order or the Transaction gets it, the Customer included: the same people can read the execution (R2). The file is downloaded with `GET /reports/executions/{executionId}/download`, as any execution (reports R12). `GET /orders` has no fills and does not change. |
| R26 | **Not in the lists, unless asked for** (roadmap Q9). `GET /reports/executions` takes an optional `triggerKind`: one or more of `Manual`, `Scheduled` and `Event`, comma-separated; a value that is none of them → 400 `errors.TriggerKind`. It keeps the executions with one of those trigger kinds, inside what the caller can see and before paging. When it is not sent, the list is the executions whose trigger kind is `Manual` or `Scheduled`: an execution made by an event is left off. So the History of both portals is the one of today, and a Customer with 200 trades a year still finds their statements. `GET /reports/executions/{id}` and the download do not look at the trigger kind. |
| R27 | **Made again.** `POST /reports/executions/{id}/retry` → 202 `{ "id" }`, the id of a new execution with the same snapshot, the same event key, the trigger kind `Event` and the caller as the person who triggered it; its job is queued. The failed execution is not changed. Refusals, each 400 `errors.Status`: the execution has no event key → `Only a report made by an event is made again here.`; it is not `Failed` → `This report did not fail.`; another execution with its key is not `Failed` → `This report was made again already.`; the report is no longer active or granted to the Tenant → `The report is no longer available.`; a confirmation whose fill is now `Broken` → `This trade was cancelled by the broker.` The automatic report of the Customer is not read: a person named the document (report-batches R33). There is no limit on the number of retries. |

### 4.7 The automatic reports of a Customer

| ID | Rule |
| --- | --- |
| R28 | **A report made by an event is an automatic report** (roadmap P11; report-batches R35). The choice of on or off per Customer and report, its default of off, who writes it and who reads it are those of report-batches R31 to R33. What changes: the reports that have a choice are those that take a batch **or have an event side**. So `GET /users/customers/{id}/automatic-reports` also lists `customer-trade-confirmation` when it is active and granted, and `PUT /users/customers/{id}/automatic-reports/{reportId}` takes its id. No field is added. Since [advice-document.md](advice-document.md) (R8; accepted and landed 2026-12-23) this holds for a report whose event side reads the choice. The advice document, the second report made by an event, reads none and has no choice. So the Unit Confirmation is not an automatic report either ([fund-dealing.md](fund-dealing.md) R38; accepted 2026-12-26, landed 2026-12-26). |
| R29 | **When the choice counts.** It is read when the event of a fill is handled, which is seconds after the fill was posted (§9.1), and not again. Turning the report on makes no confirmation for a trade that was posted before; turning it off stops none that is queued, and stops no cancellation notice (R12). |

### 4.8 The portals

The page contracts are [adviser-portal-reports.md](../adviser-portal/adviser-portal-reports.md), new rows D126 to D128, and [customer-portal.md](../customer-portal/customer-portal.md), a new row C100 (§12).

| ID | Rule |
| --- | --- |
| R30 | **Adviser Portal, the order page.** The fills table of `/orders/:id` (adviser-portal-dashboard D72) gains a column "Documents", from `documents` of each fill. For each of the two that is not `null`, with the name "Confirmation" or "Cancellation notice": a link that downloads the file when the status is `Succeeded`; the name with "Being made" when it is `Queued` or `Running`; the name with "Could not be made" when it is `Failed`, and for a TenantAdmin a button "Make again", which calls the retry route and reads the order again; a 400 is shown at the button with the server's message. A fill with neither shows nothing. |
| R31 | **Adviser Portal, the transaction page.** The "Trade" section of `/transactions/:id` (D74), on a fill and on its Reversal, gains a line "Documents" with the same content as R30. |
| R32 | **Adviser Portal, the lists and the switch.** The Reports list of a Customer page, the list "New schedule" and the report select of History leave off a report whose `allowedTriggers` has neither `manual` nor `scheduled`. The section "Automatic reports" (D125) shows the row of this report with the sentence "Made for this customer for each trade the firm makes for them." in place of the sentence of a batch. `/reports` does not change. |
| R33 | **Customer Portal.** On the account activity, the row of a fill (customer-portal C34) gains a link "Trade confirmation" when `documents.confirmation` is `Succeeded`, and the row of the Reversal of a fill (C36) a link "Cancellation notice" when `documents.cancellation` is `Succeeded`. Each downloads the file. Any other status shows nothing. The Reports page leaves the report off its list and its History, by the rules of R26 and R32. A Customer does not turn the report on or off. |

### 4.9 Seeds

| ID | Rule |
| --- | --- |
| R34 | **Grants.** `webapi --seed-demo` and `TestSeed` grant `customer-trade-confirmation` to the demo tenant with the seven reports they grant today (demo-tenant-seed R8): eight grants, by the same rule, so a run on a demo tenant that has seven adds the eighth. Other tenants are not auto-granted. |
| R35 | **The rich seed.** Where it turns `customer-statement` on for the Customer of its first Custodial account (report-batches R36), the rich seed also turns `customer-trade-confirmation` on for that Customer, as the demo TenantAdmin through the command. That account holds the orders the seed places by hand (rich-demo-seed R19), so a new demo database gets a confirmation when the `worker` first fills one, and no more than that Customer's trades. A database the rich seed has already run on is not touched. |

Policies: none added.

---

## 5. Domain

| Type | Kind | Notes |
| --- | --- | --- |
| `OrderFillPosted` | event (new) | `TenantId`, `OrderId` and `FillId` (PublicIds), `OccurredAt`. Raised by `Order` when a fill is posted |
| `OrderFillBroken` | event (new) | The same four values. Raised by `Order` when a `Posted` fill is broken |
| `Order` | aggregate (changed) | Raises the two events. No other change |
| `ReportExecution` | entity (changed) | Gains `EventKey`. `Queue` takes it with the trigger kind `Event` |
| `ReportTriggerKinds` | constants (new) | `Manual`, `Scheduled`, `Event`, in place of the strings written where an execution is made |
| `Report`, `TenantReport`, `CustomerAutomaticReport`, `OrderFill`, `Transaction` | entity | Unchanged |

Invariants:

- An execution has an event key if and only if its trigger kind is `Event`.
- Among the executions of a Tenant and a report that are not `Failed`, an event key is unique.
- An execution made by a handler has no person. One made again by a person has that person.
- A domain event carries values, not an entity.
- A cancellation notice exists only for a fill that has a confirmation.

Domain events:

- `OrderFillPosted`, `OrderFillBroken` (new). The first events of the ledger domain that a handler reads.

Update [domain-model.md](../domain-model.md) in the same change.

---

## 6. Database

| Table | Change | Index / FK |
| --- | --- | --- |
| `ReportExecutions` | alter. Add `EventKey nvarchar(100) NULL`. Existing rows get `NULL` | CHECK an event key if and only if `TriggerKind` is `Event`. Unique `(TenantId, ReportId, EventKey)` where `EventKey` is not null and `Status` is not `Failed`. Index `(TenantId, EventKey)` where `EventKey` is not null, for the read of R25 |
| `Reports` | insert the row of R1, when no row has its code | — |
| `OutboxMessages` | none. The two events are rows like any | — |

Script: `database/schema/0078_trade_confirmation.sql`, or the next free number when it is built.

Update [database-design.md](../database-design.md) in the same change. Do not add EF migrations.

---

## 7. Application use cases

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Port | `IEventReportRequests` (new, beside `IBatchReportRequests`) | — | The event side of a report's request side. It marks the report as made by an event (R5, R28) and has `EnsureCanRetryAsync(execution)`, the report's own check before a retry (R27). With [advice-document.md](advice-document.md) (accepted and landed 2026-12-23) it also says whether the report reads the choice of a Customer, and `ReportEventExecutions.QueueAsync` takes the person for an execution that a person asks for |
| Service | `ReportEventExecutions.QueueAsync(tenantId, reportCode, customerId, snapshot, eventKey, readChoice)` (new) | The execution, or none | R6, R7. The one place an execution is made for an event. It names the Tenant itself, so that a handler can call it |
| Handler | `QueueTradeConfirmation` (new, on `OrderFillPosted`) | — | R10, R13 |
| Handler | `QueueTradeCancellation` (new, on `OrderFillBroken`) | — | R12, R13 |
| Service | `CustomerTradeConfirmationReportRequests` (new) | — | `IReportRequests` and `IEventReportRequests`. Its request by hand is never reached (R1) |
| Service | `CustomerTradeConfirmationReportGenerator` (new), with its content and its PDF | The file | R15–R24. The content is a record built from the reads; the PDF prints the record |
| Service | `TradeDocuments.ForFillsAsync(fillIds)` (new) | The two documents of each fill | R25. One query on the index of §6 |
| Query | The order read of `GET /orders/{id}` (`OrderReader`) and the transaction reads (changed) | — | R25: `documents` |
| Query | `GetReportExecutions` (changed) | — | R26. The trigger kinds are part of the query, so the executions of events are not loaded when they are not asked for |
| Command | `RetryReportExecution` (new) | execution id | R2, R27 |
| Query | `GetCustomerAutomaticReports`; Command `SetCustomerAutomaticReport` (changed) | — | R28: a batch side or an event side |
| Aggregate | `Order.RecordPostedFill`, `Order.BreakFill` (changed) | — | R4 |
| Seed | `--seed-demo`, `TestSeed`, the rich seed (changed) | — | R34, R35 |
| Internal | `ReportJob.Execute`, `PostOrderFills`, `ProcessExecutionReports`, the outbox processor | — | No change |

Where each rule lives:

| Rule | Where |
| --- | --- |
| When an event is raised (R4) | `Order` in Domain |
| Grant, trigger, choice, key, once (R6, R7) | `ReportEventExecutions` |
| Which fill gets which document (R10–R12) | The two handlers |
| What is printed (R15–R24) | The generator's content record |
| Who may retry, and the refusals (R27) | `RetryReportExecution`, with the report's own check through `IEventReportRequests` |

A later report made by an event adds its handlers, its event side and its generator. `ReportEventExecutions`, the event key and the retry do not change.

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| POST | `/reports/executions/{id}/retry` | `reports.tenant.create` | 202 `{ "id" }`, the id of the new execution (R27) | 400 / 401 / 403 / 404 |
| GET | `/reports/executions` | unchanged | 200. Optional `triggerKind`; without it no execution of an event (R26) | 400 / 401 / 403 |
| GET | `/reports/executions/{id}`, `/reports/executions/{id}/download` | unchanged | unchanged. `triggerKind` may be `Event` | unchanged |
| GET | `/orders/{id}` | unchanged | 200. Each fill has `documents` (R25) | unchanged |
| GET | `/transactions`, `/transactions/{id}` and the other reads that return `execution` | unchanged | 200. `execution` has `documents` (R25) | unchanged |
| GET | `/users/customers/{id}/automatic-reports` | unchanged | 200. Also a report made by an event (R28) | unchanged |
| PUT | `/users/customers/{id}/automatic-reports/{reportId}` | unchanged | 204. Also for a report made by an event (R28) | unchanged |
| POST | `/reports/request`, `/reports/schedules`, `/reports/batches` | unchanged | — | 404 for this report (R1) |

Both BFFs proxy the prefixes `/reports`, `/orders` and `/transactions` already. The Customer Portal calls the download only.

### 8.1 Bodies

The execution of A's confirmation in §1.1, as `GET /reports/executions/{id}`:

```json
{
  "id": "uuid",
  "reportId": "6e1b4c83-7a2f-4d96-a5c8-0b3e9f7d1a88",
  "reportName": "Trade Confirmation",
  "status": "Succeeded",
  "triggerKind": "Event",
  "created": "2026-12-10T10:00:12Z",
  "parameters": {
    "customerId": "uuid",
    "orderId": "uuid",
    "fillId": "uuid",
    "document": "Confirmation"
  }
}
```

A's fill after the break, as an item of `fills` of `GET /orders/{id}` (the fields of today left out):

```json
{
  "id": "uuid",
  "status": "Broken",
  "documents": {
    "confirmation": { "executionId": "uuid", "status": "Succeeded" },
    "cancellation": { "executionId": "uuid", "status": "Succeeded" }
  }
}
```

B's fill has `"documents": { "confirmation": null, "cancellation": null }`. `execution.documents` of a transaction item has the same shape.

`POST /reports/executions/{id}/retry` sends no body and answers `{ "id": "uuid" }`.

### 8.2 Errors

All refusals are ordinary validation (400 with `errors`). No `code` or `target` of [api-design.md](../api-design.md) §4.1 is added.

| Case | Answer |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| An Adviser, a Customer or a SystemAdmin on the retry | 403 |
| An execution of another Tenant; an unknown id | 404, not 403 |
| A request, a schedule or a batch of this report | 404 |
| A `triggerKind` that is no trigger kind | 400 `errors.TriggerKind` |
| Retry of an execution with no event key | 400 `errors.Status`, `Only a report made by an event is made again here.` |
| Retry of an execution that is not `Failed` | 400 `errors.Status`, `This report did not fail.` |
| Retry when another execution with the key is not `Failed` | 400 `errors.Status`, `This report was made again already.` |
| Retry when the report is not active or not granted | 400 `errors.Status`, `The report is no longer available.` |
| Retry of a confirmation whose fill is `Broken` | 400 `errors.Status`, `This trade was cancelled by the broker.` |

---

## 9. UI

| Portal | Where | Change |
| --- | --- | --- |
| Adviser Portal | `/orders/:id`, the fills table | The column "Documents", with "Make again" for a TenantAdmin (R30). Contract: adviser-portal-reports D126 |
| Adviser Portal | `/transactions/:id`, the "Trade" section | The line "Documents" (R31). Contract: D127 |
| Adviser Portal | Customer page, Reports tab | The lists leave the report off; its row and sentence in "Automatic reports" (R32). Contract: D128 |
| Customer Portal | Account page, activity | "Trade confirmation" on a fill and "Cancellation notice" on its Reversal (R33). Contract: customer-portal C100 |
| Customer Portal | Reports page | None on the page: the report is in neither its list nor its History (R26, R33) |
| Back Office | — | None. The report is on the catalog page and the tenant configuration like any catalog row |

### 9.1 Seeds and hosting

- The script of §6 runs with the schema applicator on the next start of `webapi` or `worker`. No stored execution has an event key. No Tenant but the demo tenant has the report granted, and no Customer has it turned on, so nothing is made until a person turns it on.
- The demo on the VPS gets the grant on the next `--seed-demo` and nothing else: its rich seed has run (R35). A TenantAdmin turns the report on for a Customer in the portal.
- The outbox job runs every 10 seconds and delivers up to 20 messages a run (outbox §11). A confirmation is on the trade some seconds after the fill was posted, and later when the outbox is behind (§11 "Found while writing").
- One file per fill, for the Customers the report is on for. Nothing purges a file (reports §6.3).
- No setting, no queue and no AppHost resource. The handlers run in the outbox job on the queue `outbox`; the report job runs on the queue `reports`.

---

## 10. Tests

Suggested layout; the tests are the executable form of §4. The feature partitions are `Reports` and `Orders`; the change touches `database/schema/`, so all of `Infrastructure.IntegrationTests` runs.

| Project | Where | Assert |
| --- | --- | --- |
| Domain.UnitTests | `Entities/OrderTests`, `Entities/ReportExecutionTests` | R4: a posted fill raises `OrderFillPosted` with the two PublicIds; a `Posted` fill broken with `Reversed` and with `NotApplied` raises `OrderFillBroken`; a `Pending` fill broken raises nothing; a try and a resolution raise nothing. R8: an event key with `Event` and with no other trigger kind |
| Application.UnitTests | `Reports/CustomerTradeConfirmation/` | R17–R24: the content record of a buy, of a sell, of a sell with an FX detail, of a fill with no `Fee` leg, of a rebalance order, of a fill with no broker reference; each sentence of R23 by outcome; amounts without a sign; figures that do not add up fail; a confirmation built twice is the same |
| Application.FunctionalTests | `Reports/TradeConfirmation/QueueTradeConfirmationTests` | R6, R7, R10, R11: a fill of a Customer the report is on for makes one execution with the snapshot, the key and `Event`; off, not granted, not active, without `event` → none; a second delivery → none; a fill already broken → none; a rebalance fill counts; a hand trade on an External account raises no event. The fill is posted in every case (R3) |
| Application.FunctionalTests | `Reports/TradeConfirmation/QueueTradeCancellationTests` | R12: a notice when a confirmation exists; none when there is no confirmation or only a failed one; made with the report turned off in between; `NotApplied` makes one; a `Pending` fill broken makes none |
| Application.FunctionalTests | `Reports/TradeConfirmation/TradeConfirmationGeneratorTests` | R15, R16: the PDF of the example of §1.1 has its lines; each refusal with its message and kind |
| Application.FunctionalTests | `Reports/TradeConfirmation/TradeDocumentsReadTests` | R25: `documents` on the fill item and on `execution` of the Transaction and of its Reversal, at each status; the newest execution after a retry; a Customer and the assigned Adviser read it and download; an unassigned Adviser → 404 on the execution |
| Application.FunctionalTests | `Reports/TradeConfirmation/RetryReportExecutionTests` | R2, R27: 202 and the new execution; the failed one unchanged; each 400 with its message; no Bearer → 401 not 302; an Adviser, a Customer and a SystemAdmin → 403; the two-tenant fixture: another Tenant's execution → 404, and an event of one Tenant stores no execution in the other |
| Application.FunctionalTests | `Reports/` (the tests of the lists) | R26: no `triggerKind` leaves the executions of events off; each value and a pair; a bad value → 400; `totalCount` counts the filtered set. R1: a request, a schedule and a batch of the report → 404 |
| Application.FunctionalTests | `Reports/Batches/CustomerAutomaticReportsTests` | R28: the read lists the report, off; the PUT turns it on; a report with neither side → 404 as before |
| Infrastructure.IntegrationTests | All of it; `AppliedSchema/TradeConfirmationSchemaTests`, `Outbox/` | The column, the CHECK, the unique index (a second live row with the key is refused, a row beside a `Failed` one is not), the catalog row; each of the two events written to the outbox and read back with its four values; from a posted fill through the outbox processor to a `Succeeded` execution with a file |
| Where the seeds are tested | The seed tests | R34: eight grants, and a second run adds none. R35: one more choice, on, for the Customer of the first Custodial account |
| Adviser Portal | `features/orders/`, `features/transactions/`, `features/reports/` | R30–R32: the column at each status; "Make again" for a TenantAdmin only, and a 400 at the button; the line on the transaction page; the report is in no list; its sentence in "Automatic reports" |
| Customer Portal | `features/accounts/` | R33: each link only when `Succeeded`; nothing for any other status |

No Simulator.Tests: the simulator does not change. The new functional fixtures are `[Parallelizable]`.

Not asserted by a test: how the page looks. Before the slice landed, three documents were drawn with a throwaway test and looked at: the confirmation of a fill of the order the rich seed places by hand (5 AAPL on a USD account, filled through the test broker feed) and its cancellation notice after a break that was reversed; and the confirmation of a sale of an Instrument quoted in NZD from a USD account, in a test world, since the rich seed has no such sale. The measures and the words that changed are in §4.5. The sale printed no sentence about the rate (Found while building).

---

## 11. Locked in this spec

No new ADR. The event path follows [ADR 0018](../adr/0018-transactional-outbox.md) point 8, "the Reports event-enqueue hook becomes a MediatR handler", and [ADR 0017](../adr/0017-background-worker.md): one `worker`.

| Item | Lock |
| --- | --- |
| The report | `customer-trade-confirmation`, scope `Customer`, trigger `event` only |
| The unit | One confirmation per fill |
| The events | `OrderFillPosted` and `OrderFillBroken`, raised by `Order`, values only |
| The execution | Trigger kind `Event`, an event key, no person unless made again |
| Once | An event key is unique among executions that are not `Failed` |
| Who gets one | A Customer the report is turned on for when the event is handled; off by default |
| A cancelled trade | A second document, when the trade had a confirmation; the first is not changed |
| Figures | Legs of the Transaction and fields of the fill; none formed |
| Found | From the fill and its Transaction; left off the lists of executions by default |
| Retry | By a TenantAdmin; a new execution with the same key |
| Script | One: a column, a CHECK, two indexes, a catalog row |
| Permissions, problem codes, tables, settings, queues | None |

### Points confirmed

Each point states the recommendation, written into the rules above, and the alternative. All twenty were confirmed as recommended on 2026-12-09.

1. **The event goes through the outbox to a handler on `worker`** (R4–R6; roadmap RP4 "Changes"). Recommended: as the roadmap and ADR 0018 point 8. The event is stored with the posting, so a crash loses no confirmation, and the posting never waits for a report. Alternative: `PostOrderFills` stores the execution itself, in the posting's transaction. It is simpler, and it puts report code and the grant checks inside the ledger's write.
2. **One confirmation per fill** (R10; roadmap Q8). Recommended: as the roadmap. A fill is one Transaction with one execution detail, and both portals show one row per fill. An order that is filled over a day would otherwise need a rule for when it is "done". Alternative: one per order and trade date, with a table of its fills, made when the order ends.
3. **The brokerage on a confirmation is the `Fee` leg of that fill, with one sentence that says so** (R21; roadmap Q8 "to check"). Recommended: the fee is charged on the order across its fills (orders R33), so the part on one fill is a figure only the ledger has. The document prints that leg and says that an order filled in more than one trade shows a part on each. Alternative: the fee of the whole order so far on each confirmation, which is a figure of the day the document is read.
4. **New events with values only, raised by `Order`; not `TransactionPosted`** (R4). Recommended: a fill is an order's fact, and the handler needs the order and the fill, not a Transaction. `TransactionPosted` carries the entity, which the outbox cannot give back whole (Found while writing). Alternative: a handler of `TransactionPosted` that keeps the Transactions with the source `OrderFill`, and of `TransactionReversed` for a break.
5. **An event key on the execution, unique among those that are not `Failed`** (R7; roadmap §1.4). Recommended: the outbox delivers at least once, so "once" needs something the database enforces. One column gives that, the read from a fill to its documents by an index, and a retry, for this report and for every later report made by an event. The roadmap's line, "the link from a Transaction to its confirmation is the execution's stored parameters", would be a search in JSON with nothing unique. Alternative: a table `TradeConfirmations` with one row per fill and document that names its execution, as a batch item does; it is one more table for one report.
6. **Trigger `event` only: no request by hand** (R1; roadmap RP4 "never asked for"). Recommended: as the roadmap. The document is what the firm sends, not something a Customer builds. A trade made while the report was off has none. Alternative: also `manual`, so that a person in scope asks for the confirmation of a past trade with `POST /reports/request` and `{ customerId, orderId, fillId }`. It would let a firm fill the gap after turning the report on, and it needs a control on the trade's row in both portals.
7. **Off by default, per Customer, by the same switch as a batch** (R28; roadmap P11, report-batches R35). Recommended: as decided on 2026-12-08. The only change to that record is which reports have a choice. Alternative: none; the decision stands.
8. **The choice is read when the event is handled** (R29). Recommended: the platform keeps no history of a choice, and the event is handled seconds after the posting. Alternative: the event carries whether the report was on when the fill was posted, which makes `Order` read a report setting.
9. **A fill of a rebalance order is confirmed like any** (R10). Recommended: the firm made that trade for the Customer, and it is in their statement. The document says it is part of a rebalance. Alternative: no confirmation for a rebalance, or one document per rebalance; a rebalance of twenty Instruments makes twenty files.
10. **A cancelled trade gets a second document, and the first is never changed** (R12, R14; roadmap RP4 "Also decide"). Recommended: as the roadmap. Alternative: a new version of the confirmation marked "Cancelled", which changes what the firm said on the first day.
11. **The notice is made when a posted fill is broken, whatever the outcome of the break** (R12, R23). Recommended: the Customer holds a confirmation of a trade that no longer stands, and is told so on the day, also when the platform could not reverse the entries. The notice says which of the two happened, as known then. Alternative: a notice only when the Reversal is posted, at the break or at a later try, so that a notice is always the document of a Reversal; a break that a TenantAdmin resolves by hand then has no notice at all.
12. **The notice follows its confirmation, not the switch** (R12). Recommended: whoever got the first document gets the second. Alternative: the switch is read again at the break.
13. **One catalog report with two documents** (R1, R13). Recommended: one grant and one switch cover both, and no firm wants a confirmation without its cancellation. It bends "one report is one generator" (roadmap P6) by one parameter. Alternative: a second catalog row `customer-trade-cancellation`, which a firm could grant or turn on apart.
14. **Found from the trade, and left off the lists of executions unless asked for** (R25, R26; roadmap Q9). Recommended: as the roadmap. The default of `GET /reports/executions` changes for a kind of execution that does not exist yet, so no page changes. Alternative: a section "Trade documents" in the History of a Customer.
15. **`documents` on the fill item and on `execution` of the transaction item** (R25). Recommended: both pages that show a trade have the links with no second call, and `execution` already carries what is read from the fill (`settledAt`, `brokenAt`). Alternative: the portal asks `GET /reports/executions` with a filter for the fill, one call per trade row.
16. **A TenantAdmin has a failed document made again; the new execution keeps the trigger kind `Event` and names the person** (R27; roadmap RP4 "who it was triggered by"). Recommended: without it a failed confirmation is a dead end. The route is general, for any report made by an event, and lives with the reports. The trigger kind says what the document is for, so the retried one stays out of the History like the first (R26). Alternative: no retry in this slice; or a retry with the trigger kind `Manual`, as a batch retry has, which then shows in the Customer's History.
17. **A4 portrait, one page, no chart, the firm block in the header** (R19). Recommended: it is a letter about one trade. The other Customer reports are landscape because they are tables. Alternative: landscape, for one look across the catalog.
18. **A confirmation does not say whether the trade has settled** (R18, R22). Recommended: it is made on the trade date, and a document that is made again must read the same. It prints the settlement date and one sentence about cash from a sale. Alternative: a line "Settled on {date}" when it is known, which makes two files of one trade differ.
19. **The portal work is in this spec and in the three page contracts, with no portal spec of its own** (§4.8; roadmap Q15). Recommended: a column, a line and two links. Alternative: a portal spec per portal.
20. **The rich seed turns the report on for the Customer who has the statement on** (R35; roadmap P10). Recommended: a new demo database then shows a confirmation by itself, for one Customer. Alternative: no seed change.

Three glossary terms are new: **Trade confirmation**, **Trade cancellation notice** and **Event key**, in [glossary.md](../glossary.md).

### Found while writing

- **reports.md and the code disagree on the event hook** (roadmap §1.2). reports.md lists "Event enqueue hook" in scope, a story 7 and an internal use case `EnqueueFromEvent`. No code makes an execution from an event: one is made by `RequestReport`, by `ReportJob.RunScheduled` and by the batch runner. The CHECK of `ReportExecutions.TriggerKind` has allowed `Event` since script `0019`. This spec builds the hook; reports.md was changed with the acceptance (§12).
- **`TransactionPosted` and `TransactionReversed` carry the whole Transaction, and no handler reads them.** Every posting writes an outbox row whose payload is the serialised Transaction with its legs, and the outbox job delivers it to nobody. Read in the code, not run: the serialiser writes the entity's values and cannot set them again on delivery, because they have private setters, and the internal `Id` is not assigned yet when the event is captured. A handler would get a Transaction it cannot identify. So the events of this spec carry values (point 4). Not changed here: whether the two events should carry ids, or go, is a change of its own.
- **The outbox is one queue, read 20 messages every 10 seconds.** That is 120 messages a minute for everything, and each posting adds one message nobody reads (above). A rebalance of many accounts, or the rich seed, puts a confirmation behind them. No rule of this spec depends on the delay. Reported, not fixed.
- **A dead-lettered event is silent.** After five failed deliveries a confirmation is never made, no execution records it, and no page shows the outbox. The same holds for the token revocations the outbox carries today (outbox "Still open": manual replay).
- **A stored execution and its queued job are two steps.** A handler that stops between them leaves a `Queued` execution with no job; the next delivery queues it again (R7). The same gap exists for a request by hand, which has no second delivery. And a second job for one execution is the hazard report-batches reported ("Two jobs for one execution can leave a `Succeeded` execution with no file"); R7 queues a second job only while the execution is `Queued`, which narrows it and does not close it.
- **The fee of a fill is not "the fee of the trade".** It is the order's fee so far, less what earlier fills were charged (orders R33). A first fill of a small order can carry the schedule's minimum and a later one nothing. The sentence of R21 is there for the Customer who compares two confirmations of one order.
- **Only a sell can have an FX detail on a fill.** A buy order needs an Instrument quoted in the Account's currency (orders R9). R21 is written for both directions anyway: it prints the detail when there is one.
- **The pages call the broker's reference "Contract note"** (adviser-portal-dashboard D72, D74; customer-portal C34), and the glossary keeps "contract note" for that reference. The document of this spec prints it as "Broker reference", and its own name is "Trade Confirmation", so the two are not mixed up on a page.
- **No rule was read.** The roadmap's §2 has no row for a document per trade. A search on 2026-12-09 found the index pages of the NZX Participant Rules and no text of a rule; the legislation site refuses an automated fetch. Whether the firm of a Tenant owes its Customer a confirmation per trade, by when, and with what content, is not answered here. The document claims nothing (R24; §14).
- **`GET /reports/executions` filters and pages in memory** (report-batches "Found while writing"). A file per fill adds rows faster than a statement per quarter does. §7 asks that the trigger kinds be part of the query, so that the executions of events are not loaded for the default list. Paging the list in SQL stays a change of its own.
- **With the report off for everyone, every fill still writes two things**: the outbox row of its event, and nothing else. The handler reads the grant and the choice and stops.
- **A confirmation says "We bought for you" for every order**, also one a TenantAdmin placed and one of a rebalance. The firm made the trade in each case.

### Found while building

- **The `worker` did not register MediatR.** `OutboxProcessor` publishes each message with `IMediator`, which only `webapi` registered, so on the `worker` every message failed and was dead-lettered after five runs, the token revocations of today included. Outbox R2 puts the handlers on the `worker`, so this slice registers the handlers of domain events there (`AddOutboxEventHandlers`), and no request handler. A test builds the `worker`'s services and resolves the two handlers of this slice and its generator. Messages dead-lettered before stay so.
- **A fill in another currency has no FX detail.** `PostOrderFills` converts the principal and the fee of a sale with the rate of the day, but passes no applied rate to the Transaction, so no FX detail is stored. The sentence of R21 about the rate is therefore never printed today: a confirmation of such a sale shows the price in the Instrument's currency and the amounts in the Account's, with no rate. How a fill is posted is out of this slice (§2); the rule stays as written for when the detail is stored.
- **The ledger stores the cash of a converted fill to four decimal places** (702.8230 USD). The document prints it with the decimal places of the currency, and the check of R17 compares to the cent, as the rule says.
- **The functional tests deliver events with the outbox processor itself.** No functional test ran it before. It also delivers the `TransactionPosted` rows the same tests write, which no handler reads.
- **Test files are where the code put them.** The domain tests of R4 are in `tests/Domain.UnitTests/Orders/OrderFillEventsTests.cs`, not under `Entities/`; the round trip of the two events through the outbox is a functional test of the real posting and break (`Orders/OrderFillEventsOutboxTests.cs`); the path from a posted fill to a file is covered by the functional tests, which run the outbox processor and the report job, and the `worker`'s services by an integration test (§13).

Still open, not this slice:

- The FX detail of a fill in another currency, so that a confirmation prints its rate (R21; Found while building)
- A confirmation of a trade made while the report was off, asked for by a person (point 6)
- Sending a document, and a notice to the Customer that one is ready (roadmap F1)
- A notice to anyone that a document failed, or that an event was dead-lettered
- A replay of a dead-lettered outbox message
- An advice for a dividend, an interest payment, a deposit or a withdrawal, on the same path
- A report turned on by default, and turning a report on for many Customers at once (report-batches "Still open")
- The rules a firm must meet for a trade confirmation, read from a primary source
- `TransactionPosted` and `TransactionReversed`: what they carry, and whether anything should read them
- The guard of `ReportJob.Execute` against a second job for the same execution
- The lists of executions paged in SQL
- A trade broken after it settled

---

## 12. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-12-09), except the rows marked "with the code", which changed at the landing (2026-12-09). Each changed rule now says that it landed. The landing also added a history row to [outbox.md](outbox.md) for the `worker` and MediatR (Found while building).

| Doc | Change |
| --- | --- |
| [reports-roadmap.md](../roadmaps/reports-roadmap.md) | §9 row 4: accepted. §8: Q8 and Q9 confirmed, with the rule ids. RP4: its spec and what it decided beyond its lines: the event key in place of "the stored parameters" (§1.4), the notice for every outcome of a break, the retry. §1.2: the row "No code makes an execution from an event" |
| [reports.md](reports.md) | Intro and §1: an eighth report, made by an event. §2: In "Event enqueue hook" is built by this spec; Out "Concrete event bindings" goes. Story 7. R3, R10: the trigger `event`. A new rule R21, the report made by an event, that points here. §5: the event key; "Domain events". §6, §6.1: the column, the catalog row, eight demo grants. §7, §7.1: `EnqueueFromEvent` becomes the service of §7 here; the event side of the registry. §8, §8.1: the retry route, `triggerKind` on the list and its default. §9.2f: the report. §10: a report with neither `manual` nor `scheduled` is in no list of a Customer page. §12: "Triggers in phase"; "Still open": "Concrete events" goes. History row |
| [report-batches.md](report-batches.md) | R31, R32: the reports that have a choice are those that take a batch or have an event side. R34: the sentence of such a report. §2 Out, R35: the trade confirmation follows the choices by this spec. "Still open". History row |
| [orders.md](orders.md) | R15: `documents` on a fill. R31: the posting raises `OrderFillPosted`. R35, R38: `documents` on `execution`; a fill's Transaction has a confirmation when the report is on for its Customer. §2 Out: "A contract note as a document" and "Notifying the Customer … of a fill" point here. §5 and the intro: `Order` raises `OrderFillPosted`, by this spec. History row |
| [trade-settlement.md](trade-settlement.md) | R28: a `Pending` fill that is broken raises nothing. R29, R30: a posted fill that is broken raises `OrderFillBroken`. R34: `documents`. History row |
| [broken-trade-retry.md](broken-trade-retry.md) | R16: a try raises no event and makes no document. A new History section |
| [outbox.md](outbox.md) | R10 and "Still open": the first concrete binding of a report is this spec. §5: the set of domain events is no longer unchanged. A new History section |
| [customer-statement.md](customer-statement.md) | R23: the reference of an entry is the reference on its confirmation. R32: the Trade Confirmation prints the firm block. History row |
| [adviser-portal-reports.md](../adviser-portal/adviser-portal-reports.md) | Backend prerequisites: an eighth seeded report. API calls: the retry route. Role matrix: "Make again". A new section "Trade documents" with D126 to D128 and its tests. D125: the sentence of a report made by an event. "Current slice" Out and "Still open": "Event-triggered executions" goes. History row |
| [adviser-portal-dashboard.md](../adviser-portal/adviser-portal-dashboard.md) | D72, D74: the documents of a fill, by D126 and D127 |
| [customer-portal.md](../customer-portal/customer-portal.md) | A new section "Trade documents" with C100. C34, C36: the two links, by C100. C7: a report with neither `manual` nor `scheduled` is not on the Reports page. History row |
| [demo-tenant-seed.md](demo-tenant-seed.md) | R8: eight grants. History row |
| [rich-demo-seed.md](rich-demo-seed.md) | The rule of the automatic report: a second report for the same Customer (R35 here). §9. History row |
| [api-design.md](../api-design.md) | §7.8: the retry route, `triggerKind`, the trigger kind `Event`. §7.7, §7.12: `documents` on `execution` and on a fill. Change log |
| [domain-model.md](../domain-model.md) | §6: the two events. §11: `EventKey`, the trigger kinds. Change log |
| [database-design.md](../database-design.md) | The script; the column and its indexes; the catalog row. Change log |
| [architecture.md](../architecture.md) | §9: the event side of a report's folder. §10: the outbox job now makes report executions |
| [glossary.md](../glossary.md) | "Trade confirmation", "Trade cancellation notice" and "Event key": accepted. "Automatic report": by a batch or by an event. "Execution detail", "Fill": a pointer to the confirmation. "Domain event": the two new ones |
| [features/README.md](README.md), [future-plans.md](../future-plans.md) §10, [README.md](../README.md) | Status: RP4 accepted. "Current work" of the README names this spec |
| [function-plan.md](../function-plan.md) §6 | With the code: an eighth report, the first made by an event |

---

## 13. Where the code and its tests are

| Part | Code | Tests |
| --- | --- | --- |
| Script (§6) | `database/schema/0078_trade_confirmation.sql`; EF `ReportExecutionConfiguration.cs` | `tests/Infrastructure.IntegrationTests/AppliedSchema/TradeConfirmationSchemaTests.cs`, `ReportsSchemaTests.cs` |
| Event key, trigger kinds (R7, R8) | `src/Domain/Entities/ReportExecution.cs`, `src/Domain/Reports/ReportTriggerKinds.cs` | `tests/Domain.UnitTests/Entities/ReportExecutionTests.cs` |
| The two events (R3, R4) | `src/Domain/Events/OrderFillPosted.cs`, `OrderFillBroken.cs`; `src/Domain/Entities/Order.cs` (`RecordPostedFill`, `BreakFill`); `src/Application/Broker/PostOrderFills.cs` | `tests/Domain.UnitTests/Orders/OrderFillEventsTests.cs`; functional `Orders/OrderFillEventsOutboxTests.cs` |
| Catalog row and grants (R1, R34) | `src/Infrastructure/Data/DemoCatalog.cs` | functional `Reports/TradeConfirmation/TradeConfirmationCatalogTests.cs`; integration `AppliedSchema/DemoTenantSeedTests.cs`, `TestSeedReportsTests.cs` |
| Event side and the service of R6, R7 (R5, R6, R7) | `src/Application/Reports/IReportRequests.cs` (`IEventReportRequests`, `FindEvent`, `HasAutomaticChoice`), `ReportEventExecutions.cs`, `ReportServices.cs` | functional `Reports/TradeConfirmation/ReportEventExecutionsTests.cs` |
| The `worker`'s handlers | `src/Application/DependencyInjection.cs` (`AddOutboxEventHandlers`), `src/Worker/Program.cs` | integration `Data/WorkerOutboxHandlersTests.cs` |
| Automatic reports (R28, R29) | `Reports/Queries/GetCustomerAutomaticReports`, `Reports/Commands/SetCustomerAutomaticReport` | functional `Reports/Batches/CustomerAutomaticReportsTests.cs` |
| The two handlers (R10–R13) | `src/Application/Reports/CustomerTradeConfirmation/EventHandlers/QueueTradeConfirmation.cs`, `QueueTradeCancellation.cs`, `TradeConfirmationSnapshot.cs` | functional `Reports/TradeConfirmation/QueueTradeConfirmationTests.cs` (with the two-tenant test), `QueueTradeCancellationTests.cs` |
| Generation (R14–R24) | `CustomerTradeConfirmationReportGenerator.cs`, `TradeConfirmationSourceReader.cs`, `TradeConfirmationReport.cs`, `TradeConfirmationContent.cs`, `TradeConfirmationPdf.cs` | `tests/Application.UnitTests/Reports/CustomerTradeConfirmation/` (content, notice, PDF); functional `Reports/TradeConfirmation/TradeConfirmationGeneratorTests.cs` |
| `triggerKind` (R26) | `Reports/Queries/GetReportExecutions`; `src/Web/Endpoints/Reports.cs` | functional `Reports/TradeConfirmation/ExecutionTriggerKindTests.cs` |
| `documents` (R25) | `TradeConfirmationSnapshot.cs` (`TradeDocuments.ForFillsAsync`, `TradeDocumentsDto`); `src/Application/Orders/OrderReader.cs`, `OrderDto.cs`; `src/Application/Transactions/TransactionDto.cs`, `Queries/GetTransactionById`, `Queries/GetTransactions` | functional `Reports/TradeConfirmation/TradeDocumentsReadTests.cs` |
| Retry (R2, R27) | `Reports/Commands/RetryReportExecution`; `CustomerTradeConfirmationReportRequests.cs` (`EnsureCanRetryAsync`); `src/Web/Endpoints/Reports.cs` | functional `Reports/TradeConfirmation/RetryReportExecutionTests.cs` (with the cross-tenant 404) |
| Rich seed (R35) | `src/Infrastructure/Data/RichSeeding/RichSeedFirmWork.cs` | `tests/Application.FunctionalTests/RichSeed/RichSeedFirmWorkChecks.cs` (whole run and ShowcaseSeed) |
| Adviser Portal (R30–R32) | `src/AdviserPortal/src/features/reports/TradeDocuments.tsx`, `reportsApi.ts`, `reportCatalog.ts`, `ReportHistory.tsx`, `CustomerAutomaticReports.tsx`; `features/orders/OrderDetailPage.tsx`, `ordersApi.ts`; `features/transactions/TransactionDetailPage.tsx`, `transactionsApi.ts` | `src/features/orders/Orders.test.tsx` (D126, D127), `src/features/customers/CustomerDetailPage.test.tsx` (D128) |
| Customer Portal (R33) | `src/CustomerPortal/src/features/accounts/AccountDetailPage.tsx`, `accountsApi.ts`; `features/reports/reportDownload.ts`, `ReportsPage.tsx`, `reportsApi.ts` | `src/portal.test.tsx` (C7, C100) |

---

## 14. Sources

None. No regulation and no market rule was read for this spec, so the two documents claim to be nothing under one (R24; roadmap P5). What the roadmap's §2 has from regulation 229Q(1)(a) and regulation 210(2) is about the transactions listed in a report of a period, which is the Customer Statement ([customer-statement.md](customer-statement.md) §4.8), not about a document per trade.

---

## 15. History

What changed in this file after it landed. The text of each change is in git.

| Date | With | Change here |
| --- | --- | --- |
| 2026-12-23 | [advice-document.md](advice-document.md) | R5, R28, §7: the event side of a report says whether it reads the choice of a Customer, and the trade confirmation does; the service that stores an execution for an event takes a person. No rule of a confirmation changed. Accepted, not landed |
| 2026-12-23 | [advice-document.md](advice-document.md) | Landed as written. No rule changed |
| 2026-12-25 | [managed-funds.md](managed-funds.md) | R10: a fill of a fund account makes no document and no failed execution. Accepted and landed |
| 2026-12-26 | [fund-dealing.md](fund-dealing.md) | R5, R28: a third report with an event side, which reads no choice of the Customer. Accepted, landed 2026-12-26 |
| 2026-12-27 | [fund-pricing-errors.md](fund-pricing-errors.md) | R5: a fourth report with an event side, which reads no choice of the Customer. Accepted, landed 2026-12-27 |
