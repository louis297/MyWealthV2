---
title: "Account monitoring: alerts and suspicion records"
status: accepted
language: en
owner: ""
created: 2026-12-16
last_updated: 2026-12-27
related:
  - ../roadmaps/kyc-roadmap.md
  - ../roadmaps/custodial-roadmap.md
  - ../function-plan.md
  - due-diligence-records.md
  - due-diligence-decision.md
  - due-diligence-enhanced.md
  - due-diligence-screening.md
  - due-diligence-review.md
  - due-diligence-entities.md
  - due-diligence-identity-checks.md
  - deposit-matching.md
  - withdrawals.md
  - in-kind-transfers.md
  - account-closure.md
  - valuation-history.md
  - customer-performance.md
  - customers.md
  - tenants.md
  - identity-auth.md
  - outbox.md
  - demo-tenant-seed.md
  - rich-demo-seed.md
  - rich-seed-outside-development.md
  - bff-adviser-portal.md
  - bff-customer-portal.md
  - ../adviser-portal/adviser-portal-due-diligence.md
  - ../adr/0013-roles-authorization-single-user-table.md
  - ../adr/0017-background-worker.md
  - ../architecture.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../glossary.md
  - ../known-issues/four-eyes-rule-separates-accounts.md
  - ../known-issues/request-log-prints-record-requests.md
  - due-diligence-file-and-register.md
  - compliance-role.md
  - due-diligence-reliance.md
  - managed-funds.md
  - fund-dealing.md
  - fund-charges.md
  - fund-pricing-errors.md
---

# Account monitoring: alerts and suspicion records

Item **KY10** of [kyc-roadmap.md](../roadmaps/kyc-roadmap.md), step 10 of its §9: "account monitoring". It writes the roadmap's **Q17** as rules, **Q9** as rules for an alert and a suspicion record, and answers the five points of the item's "Also decide".

Since KY1 a due diligence record says what the firm expects a Customer to do: why they are with the firm, where the money comes from, how much they will pay in over a year. Since the custodial flows the platform stores what the Customer does: every deposit with the payer the bank named, every withdrawal with the bank account it goes to, every transfer of securities with its counterparty. Nothing puts the two side by side. A deposit from a stranger is posted like any other, and nobody is told. The firm must "regularly review the customer's account activity and transaction behaviour" (the Act, section 31(4)(a)), so that what happens stays consistent with what it knows of the Customer, and so that it finds the grounds for a suspicious activity report when there are some.

This slice adds five things:

- **Monitoring rules.** Five comparisons over facts the platform already stores: the payer of a deposit, the deposits of a year against the expectation, money that comes in and goes out within days, a withdrawal to a bank account that was verified days ago, and a transfer of securities that changes the owner.
- **An alert.** A stored line for a person: a rule found something, or a person of the firm saw something and wrote it down.
- **A monitoring check.** The `worker` reads the new facts of each Tenant every 15 minutes and writes the alerts.
- **A decision on each alert.** A TenantAdmin closes it with a note, as explained or as not explained. An alert that is not explained makes the due diligence record due for review.
- **A suspicion record.** The firm's own note that it formed a suspicion, what it decided, and, when it reported, the date and the reference it types in. The platform sends no report.

It has no page; the pages are a portal spec that follows (§9).

New: the resources `/monitoring-alerts` (four routes) and `/suspicion-records` (four routes); `GET /users/customers/{customerId}/account-activity`; two permissions, `monitoring-alerts.manage` and `suspicion-records.manage`, both held by the TenantAdmin; `monitoring` on the Tenant; an eighth kind of review reason, `MonitoringAlert`; the recurring job `account-monitoring` on the queue `due-diligence`; one script; four glossary terms. No problem code, domain event, outbox event, port, setting of a host or AppHost resource. No change to a flow, a report, a BFF allow-list or the simulator.

**Status is `accepted` (2026-12-16), landed 2026-12-16.** It is a build contract. Where the code and its tests are: §14. The twenty-six points of §11 were confirmed as recommended on 2026-12-16. The docs listed in §13 were changed with the acceptance, and the rows marked "with the code" when it landed. What building it found is in §11, "Found while building".

Nothing in this spec claims that a firm which reads its alerts here undertakes account monitoring as the law asks, or that a firm which keeps a suspicion record here has met a duty to report (roadmap P9). §11 names what was read for it.

---

## 1. Summary

| | Today | After this slice |
| --- | --- | --- |
| A deposit whose payer is not the Customer | Posted. The payer is on the Transaction, and nobody is told | Posted as before, and an **alert** of the rule `PayerName` (R10) |
| Deposits beyond what the record expects | `expectedDeposits` is a figure that nothing reads | An alert of the rule `ExpectedDeposits` when the deposits of 365 days pass a share of it (R11) |
| Money that comes in and leaves within days | Not looked at | An alert of the rule `InAndOut` on the withdrawal (R12) |
| A withdrawal to a bank account verified days ago | Approved by a second person, who is told nothing of it | An alert of the rule `NewPayee` on the withdrawal (R13) |
| A transfer of securities that changes the beneficial owner | A flag that is recorded and not acted on | An alert of the rule `OwnerChange` on the transfer (R14) |
| Something a person of the firm notices | A phone call, or a note in the wrong place | An alert that the person raises by hand, an Adviser too (R15) |
| Who finds an alert | Nobody | The `worker`, every 15 minutes, from the facts recorded since its last run (R17, R18) |
| What an alert stops | — | Nothing. No flow reads one, and none sets a restriction (R6) |
| What a person does with an alert | — | A TenantAdmin closes it as `Explained` or `Unexplained`, with a note (R21 to R24) |
| An alert that is not explained | — | A review reason of the kind `MonitoringAlert` on the approved record (R23) |
| A suspicion | Kept outside the platform | A **suspicion record**: when it was formed, the grounds, and the decision to report or not, with the date and the reference of a report (R25 to R29) |
| What the firm sets | — | `monitoring` on the Tenant: which rules run, and their numbers for each band of risk rating (R30 to R32) |
| Who reads what | — | Alerts: a holder of `monitoring-alerts.manage`. Suspicion records: a holder of `suspicion-records.manage`. An Adviser and a Customer read neither (R1, R28, R37) |
| A person who reviews a record | Reads the Transactions by hand | Reads the account activity of 365 days beside the expectation (R35) |

The rule that distinguishes this slice: a rule compares what the platform stores, and a person decides what it means. The platform says of no Customer that their activity is unusual or suspicious, stops nothing because of an alert, and reports nothing to anyone (roadmap P1, P8, Q17).

### 1.1 Worked example

The firm of [due-diligence-identity-checks.md](due-diligence-identity-checks.md) §1.1 has two TenantAdmins, Taylor and Riley, and Adviser A. Its `monitoring` is the starting value of R30. Casey Ngata was approved on 16 December 2026 with the rating `Low`, and the approved submission says `"expectedDeposits": { "amount": 60000, "currency": "NZD" }`. Casey has one Custodial account in NZD, and the first deposit of 20,000.00 arrived on 21 December from "NGATA C". Every person, amount and reference is invented.

**A payer with another name.** On Monday 11 January 2027 a receipt of 5,000.00 NZD with the account's deposit reference is posted as a deposit, as every receipt is. Its bank receipt detail says: payer "RIVERS S", payer account `****4410`.

| When | Who | What happens |
| --- | --- | --- |
| 11 Jan, 02:15 UTC | The `worker` | The monitoring check reads the new deposit. "RIVERS S" does not hold "Ngata". It writes an alert of the rule `PayerName`. The money is in the account, and nothing waits |
| 11 Jan | Taylor | `GET /monitoring-alerts?status=Open` lists it. The item shows the payer, the masked account, the amount, and that no earlier deposit came from this payer |
| 12 Jan | Taylor | Asks A, who asks Casey: Sam Rivers is Casey's partner and paid from their own account. Taylor closes the alert |

```json
{ "alerts": ["<the alert's id>"], "outcome": "Explained", "note": "Payer is the customer's partner, Sam Rivers. Confirmed by the adviser with the customer on 12 January. One payment, in line with the expected deposits." }
```

`POST /monitoring-alerts/close` → 204. Nothing follows. Adviser A never read the alert: A was asked a question.

**More than expected, and out again.** On Tuesday 2 March a deposit of 150,000.00 NZD arrives from "NGATA C". On Thursday 4 March A requests a withdrawal of 140,000.00 NZD to a nominated bank account that Riley verified on 3 March.

| When | The check finds | Alert |
| --- | --- | --- |
| 2 Mar | The deposits of the 365 days to 2 March are 20,000 + 5,000 + 150,000 = 175,000.00 NZD. The limit for the band `Low` is 200 % of 60,000 = 120,000.00 | `ExpectedDeposits` on the deposit |
| 4 Mar | In the 7 days to 4 March, 150,000.00 came in and 140,000.00 is asked out. The smaller is 93 % of the larger, and the line is 50 % | `InAndOut` on the withdrawal |
| 4 Mar | The bank account was verified 1 day before the request, and the line for `Low` is 7 days | `NewPayee` on the withdrawal |

No alert stops the withdrawal: a TenantAdmin other than A approves it or rejects it, as since [withdrawals.md](withdrawals.md) R28.

Taylor reads the three alerts on 5 March. A reports that Casey sold a house and wants the money back for another purchase, and has no papers at hand. Taylor closes the three as `Unexplained`, with a note. The platform raises three review reasons of the kind `MonitoringAlert` on Casey's record, and the record is due for review. A reads `"due": true` and no reason (R23).

**A suspicion.** On Friday 5 March Taylor decides that there are grounds for a suspicion.

```json
{
  "customerId": "<Casey's id>",
  "formedOn": "2027-03-05",
  "grounds": "Deposit of 150,000 NZD on 2 March, two and a half times the expected deposits of a year, with a withdrawal request for 140,000 NZD two days later to a bank account nominated on 3 March. The customer names a house sale and gives no document.",
  "alerts": ["<id>", "<id>", "<id>"]
}
```

`POST /suspicion-records` → 201 `{ "id": "7be0…" }`. The firm files its report in the system of the Financial Intelligence Unit, outside the platform. On Monday 8 March Taylor records it: `POST /suspicion-records/7be0…/decide`

```json
{ "decision": "Reported", "reportedOn": "2027-03-08", "reference": "SAMPLE-2027-0001", "note": null, "rowVersion": "<base64>" }
```

→ 204. Nothing that A or Casey can read has changed, and nothing that a TenantAdmin reads outside `/suspicion-records`: not the Customer item, not the alerts, not the record (R27).

**The review.** A prepares a new submission: expected deposits of 200,000 NZD, the level `Enhanced` with the circumstance `UnusualTransactions`, and a verification of the source of funds from the sale agreement. Riley approves it with the rating `Medium`. The three review reasons are closed by that approval ([due-diligence-review.md](due-diligence-review.md) R24).

**A person says so.** Another Customer asks A on the phone how to pay in cash through a friend's account. A sends `POST /monitoring-alerts` with the Customer and a note → 201. A cannot read the alert afterwards. Taylor finds it on the list, with A's name.

What the example shows:

- **An alert is raised once per rule and fact, after the fact.** The deposit was posted before anyone looked.
- **Nothing stopped.** The withdrawal was a second person's decision, as it is today.
- **Both ways to close are records.** Years later the firm reads who looked, when, and what they decided.
- **An alert that is not explained brings the record up for review.** The expectation is updated where it belongs, in a submission that a second person approves.
- **The suspicion is apart.** It has its own readers, it names the alerts, and nothing else on the platform shows that it exists.

---

## 2. Scope

**In**

- Domain: `MonitoringAlert`, `SuspicionRecord`, the monitoring settings of a `Tenant`, the four rule functions, the kind `MonitoringAlert` of a `DueDiligenceReviewReason`.
- Application: the service of the monitoring check; the commands and queries of §7 under `src/Application/AccountMonitoring/`; the tenant writes and reads.
- Infrastructure: the recurring job `account-monitoring`; the mappings.
- Database: one script.
- HTTP: the routes of §8.
- Seeds: the rich seed (§9.1).
- Tests: §10, with the cross-tenant 404 on every route that takes an id, and the 404 of another Adviser's Customer on the two routes an Adviser may call.

**Out**

- A page. The Adviser Portal gets the list of alerts, an alert, the closing, the suspicion records and the account activity from a portal spec of its own, and the Back Office gets the settings from another (§9).
- Anything that stops because of an alert: a hold on a receipt, on a withdrawal or on a transfer, and a restriction that the platform sets (R6; roadmap P1). A TenantAdmin restricts a Customer by hand (due-diligence-decision R30).
- A limit on what a Customer may do: an amount per day, a limit while a link by first payment is open ([due-diligence-identity-checks.md](due-diligence-identity-checks.md), "Still open"). The platform has no transaction limit, and this slice adds none.
- A score, a model, a rating the platform proposes, and a rule that learns (roadmap Q17, Q11).
- A suspicious activity report: its form, its fields, a copy of it, and sending it. The firm reports in the system of the Financial Intelligence Unit and types the date and the reference here (roadmap §7).
- A prescribed transaction report. The platform takes no cash and makes no wire transfer: the firm's bank moves the money. Whether a payment into or out of the client money account is a transaction the firm must report is the firm's question (§11).
- A deadline for a report. The platform holds no calendar of working days (orders R42), so a suspicion record shows the day the suspicion was formed and counts nothing (R26).
- A rule over an External account. Its Transactions are what a person of the firm typed about assets held elsewhere. An alert by hand may name one (R15).
- More rules: a single large amount, a payer that pays several Customers, an account that wakes after a long time, securities that come in and leave, a sale that is withdrawn at once, the country of a paying bank (the platform keeps four characters of the account). §11, "Still open".
- A list of payers a firm has accepted for a Customer, so that a known payer raises nothing (R10).
- A receipt in suspense. It is posted to no account and may belong to no Customer; a TenantAdmin decides it on the list of [deposit-matching.md](deposit-matching.md).
- A rule that runs inside a flow, before the write is accepted (point 3).
- A check of one Customer on demand, a stored run with its counts, and a check of the facts from before this slice (points 3, 4).
- A second person for closing an alert or for deciding a suspicion record (points 14, 17).
- A record of each read of a suspicion record (point 19).
- A mark on the Customer item that says a Customer has alerts (R37).
- The alerts and the suspicion records in the file of a Customer or in the register: KY11 decides what of them it prints, if anything (R39). It decided: the alerts are printed and counted, and a suspicion record is in neither ([due-diligence-file-and-register.md](due-diligence-file-and-register.md) R19, R29; accepted 2026-12-16, landed 2026-12-17).
- A notice to anyone. A person finds an alert on a list.
- A compliance role: KY15. Monitoring settings written by a TenantAdmin (point 12). The role has its spec, [compliance-role.md](compliance-role.md) (accepted 2026-12-17, landed 2026-12-17); the settings stay with the SystemAdmin (its point 15).
- The end of retention: KY16 (R41).

---

## 3. Stories

1. As a TenantAdmin I read one list of the alerts of my firm, the oldest first, with the rule and the Customer of each.
2. As a TenantAdmin I read what a rule found: the payer and the amount, the deposits against the expectation, the money in and out, the day a bank account was verified.
3. As the firm I am told when a deposit comes from a payer whose name is not the Customer's.
4. As the firm I am told when a Customer pays in far more than their record expects.
5. As the firm I am told when money leaves again within days of arriving, and when it goes to a bank account that was nominated days before.
6. As the firm I am told when securities are transferred with a change of the beneficial owner.
7. As an Adviser I write down what I noticed about a Customer for the people who decide, and I read no alert.
8. As a TenantAdmin I close an alert as explained, with a note that says how.
9. As a TenantAdmin I close an alert as not explained, and the Customer's record is due for review.
10. As a TenantAdmin I close several alerts of one Customer with one note.
11. As a TenantAdmin with the permission I record that the firm formed a suspicion, on which day and on what grounds, and which alerts led to it.
12. As that TenantAdmin I record that the firm reported it, with the date and the reference, or that it did not, with the reason.
13. As the firm I know that only the people with the permission read that a suspicion record exists, and that nothing an Adviser or a Customer reads changes when one is written.
14. As a firm whose Customer has an open alert, I lose no flow: receipts, orders and withdrawals go on.
15. As a person who reviews a due diligence record, I read the deposits and the payouts of the last 365 days beside the expected deposits.
16. As a SystemAdmin I set which rules run for a firm, and the numbers of each rule for each band of risk rating.
17. As a Customer I read nothing of an alert, of a closing or of a suspicion.
18. As the firm I read, years later, what was flagged, who looked at it and what they decided.
19. As the author of the next item I find the alerts and the dates of their closing to count (KY11).

---

## 4. Rules

### 4.1 Access

| ID | Rule |
| --- | --- |
| R1 | **Access.** Two new permissions, both held by the TenantAdmin only. `monitoring-alerts.manage`: `GET /monitoring-alerts`, `GET /monitoring-alerts/{id}` and `POST /monitoring-alerts/close`. `suspicion-records.manage`: every route under `/suspicion-records`. `POST /monitoring-alerts` (an alert by hand, R15) and `GET /users/customers/{customerId}/account-activity` (R35) take `customers.manage` (TenantAdmin) or `customers.manage-own` (Adviser), with the scope of every `/users/customers` route (customers R17). The settings are written with the Tenant (`tenants.manage`). Missing or dead Bearer → 401, never 302. A SystemAdmin and a Customer → 403 on every route of this spec but the tenant routes. An Adviser → 403 on the three routes of `monitoring-alerts.manage` and on every route of a suspicion record, also for their own Customer. A disabled current Tenant → 403 (identity-auth §4.5). Every id in a path or a body is a PublicId. An alert or a suspicion record of another Tenant, an unknown id, a Customer of another Tenant, a Customer who is not assigned to the calling Adviser and an id that is not a Customer → 404, not 403. The two permissions are among the eight compliance permissions: a ComplianceOfficer holds them, and a TenantAdmin holds them unless the Tenant reserves compliance. The alert by hand and the account activity also take a third name, `due-diligence.manage`, which a ComplianceOfficer holds, with every Customer of the Tenant in scope ([compliance-role.md](compliance-role.md) R8, R10, R11, R15; accepted 2026-12-17, landed 2026-12-17). |
| R2 | **Who does what.** The `worker` reads the new facts and writes the alerts. The Adviser of a Customer or a TenantAdmin raises an alert by hand and reads the account activity. A TenantAdmin reads and closes alerts. A TenantAdmin with `suspicion-records.manage` opens, reads and decides suspicion records. A SystemAdmin writes the settings of a Tenant and reads no alert and no record. A Customer writes nothing and reads nothing of this spec (R37). This is the roadmap's Q9 for an alert and a suspicion record: a TenantAdmin only. Where this spec says "a TenantAdmin" for an alert or a suspicion record, it means a holder of the permission, a ComplianceOfficer among them ([compliance-role.md](compliance-role.md) R20; accepted 2026-12-17, landed 2026-12-17). |
| R3 | **A Disabled Customer, and a Customer with no record.** An alert belongs to a Customer, not to a due diligence record. The check reads the facts of every Customer of a Tenant, whatever the Customer's status: a payout is posted for a Disabled Customer too (withdrawals R40), and it is a fact. A Customer with no approved record is checked by three of the five rules (R16). An alert by hand and a suspicion record need no record and no account. The alerts and the records of a Disabled Customer are read, closed and decided as those of an Active one. |

### 4.2 An alert

| ID | Rule |
| --- | --- |
| R4 | **Alert.** A stored line that puts something a Customer did on the platform in front of a person: a monitoring rule compared a fact with what the firm holds and found a difference, or a person of the firm wrote down what they saw. It belongs to a Customer. It has a `rule` (§4.3); the time it was raised; who raised it (a person for `RaisedByPerson`, nobody for an alert the check wrote); its **subject**, the fact it is about (a Transaction, a withdrawal or an in-kind transfer; none for an alert by hand); the Account of the subject; the band of the Customer at that moment (R32); its **detail** (R8); and a status, `Open` or `Closed`. A closed alert keeps how it was closed (R21). An alert is never deleted, and nothing of it changes but its status and what closed it. |
| R5 | **Once per rule and fact.** Each alert the check writes has a **fact key**: the subject, by its rule (§4.3). A Customer has at most one alert of a rule with a fact key, open or closed, for the life of the Customer: the check never raises a second one. So a fact that a person looked at and closed does not come back at the next run. One fact may raise alerts of several rules, one each (the withdrawal of §1.1). An alert by hand has no key and is always written. |
| R6 | **An alert stops nothing.** No flow reads an alert. A deposit is posted, a withdrawal is requested, approved and paid, a transfer is sent, an order is placed and an account is opened or closed as before, whatever alerts the Customer has and however long they have been open. An alert sets no restriction and lifts none, changes no status of a due diligence record, and holds no approval. A firm that wants to stop a Customer sets a restriction, which a TenantAdmin does by hand (due-diligence-decision R30). This is the item's "whether an alert may set a restriction by itself": never (roadmap P1). |
| R7 | **What an alert is not.** It is not a finding about a Customer, and it does not say that anything is wrong, unusual or suspicious: it says that two things the platform holds differ, or that a person wrote a note. A rule compares texts and adds amounts; it knows no person, no bank and no reason (§4.3 names what each rule cannot tell). An alert that was never raised says nothing either: the rules are five, and what a firm must watch comes from its own risk assessment (roadmap P9, P10). |
| R8 | **The detail is kept as it was found.** The check stores what the rule compared, with the numbers of the settings it used: the payer as the bank gave it, the amounts, the days, the percent. A later change of the settings, of the record, or of the subject (a deposit that is undone, a withdrawal that is rejected) changes no alert (roadmap P4). The detail holds a payer name and a masked payer account, as the Transaction does, and no full account number. |
| R9 | **Whose alert, and in which scope.** The Customer of an alert is the Customer of the Account of its subject; an alert by hand names its Customer. An alert is in the Tenant of that Customer. The three routes of `monitoring-alerts.manage` and the routes of a suspicion record read by Tenant: the scope by Adviser of customers R17 has no part in them, since no Adviser can call them. |

### 4.3 The rules

Six rules. The check writes the first five; a person writes the sixth. Words used below:

- A **deposit** is a Transaction of a Custodial account that was posted from a bank statement line and has a bank receipt detail (the glossary's "Deposit"; deposit-matching R11, R32), also one a TenantAdmin matched by hand. A Reversal is none. Where a rule adds deposits up, a deposit that has been reversed is left out.
- **The approved submission** is that of the Customer's due diligence record while the record is `Approved` (due-diligence-decision R5).
- **The Customer's name** is the name a bank account must hold in [due-diligence-review.md](due-diligence-review.md) R12: the family name of the Customer party of the approved submission; for a `Company` or a `Trust` the legal name of the entity, and for a `Trust` the family name of a party with the position `Trustee` will do as well. A text **holds** a name by the comparison of that rule: letters and digits only, without regard to case, diacritics removed, the name a part of the text.
- An amount is **folded** into another currency at the stored rate of its own day, as a flow is in the performance of a Customer (customer-performance R12; valuation-history R10): the row of the directed pair with the latest date on or before that day, and none that is more than 4 days older. An amount that has no such row is left out of a sum, never counted at a rate of 1, and the detail then says `"complete": false`.
- The **numbers of a band** are R32.

| ID | Rule |
| --- | --- |
| R10 | **`PayerName`: the payer of a deposit is not the Customer.** For each deposit of a Customer who has an approved submission: the payer name of its bank receipt detail does not hold the Customer's name. A deposit whose payer name is missing, or has no letter and no digit, raises the alert too: the firm cannot tell who paid. Fact key: the deposit. Detail: `payerName`, `payerAccount` (masked), `amount`, `currency`, `valueDate`, `earlierDeposits` (how many earlier deposits of the Customer, reversed or not, carry the same payer name and the same masked account, compared as above) and `firstPaymentLinkOpen` (`true` when a verification in force of a party of the approved submission has an open link with the mechanism `FirstPayment` at that moment; due-diligence-identity-checks R28). No number of this rule depends on the band. The rule compares two texts. It does not say whose account paid: a payer name that holds the family name may be another person's, and one that does not may be the Customer's own, under a former name or as the bank cuts it. |
| R11 | **`ExpectedDeposits`: more came in than the record expects.** For each deposit of a Customer whose approved submission has `expectedDeposits` (due-diligence-records R16): `received` is the sum of the Customer's deposits, on all their Custodial accounts, whose value date is in the 365 days that end on this deposit's value date, each folded into the currency of the expectation. The alert is raised when `received` is more than the expected amount times `expectedDepositsPercent` of the band, divided by 100. Fact key: the deposit. Detail: `expected` (`amount`, `currency`), `submission` (the number of the approved submission), `percent`, `received`, `deposits` (how many were added), `from`, `to` and `complete`. An expectation of 0 is an expectation: the first deposit passes it. A record with no `expectedDeposits` raises nothing from this rule. Each deposit that leaves the sum above the line raises one alert, until the firm writes a new expectation in a submission that is approved. |
| R12 | **`InAndOut`: money comes in and goes out within days.** For each withdrawal, when the check first reads it: `days` is `inAndOutDays` of the band, and the window is the UTC day of the request and the `days` days before it. `paidIn` is the sum of the Customer's deposits whose value date is in the window. `paidOut` is the amount of this withdrawal plus that of every other withdrawal of the Customer that was requested in the window and is not `Rejected`, `Cancelled`, `Failed` or `Returned`. Both are over all Custodial accounts of the Customer, folded into the currency of this withdrawal. The alert is raised when `paidIn` is above 0 and the smaller of the two is at least `inAndOutPercent` percent of the larger. Fact key: the withdrawal. Detail: `amount`, `currency`, `paidIn`, `paidOut`, `deposits` and `withdrawals` (how many of each were added), `days`, `percent`, `from`, `to` and `complete`. The rule reads amounts and days. It does not know that the money that leaves is the money that came. |
| R13 | **`NewPayee`: a withdrawal to a bank account verified days ago.** For each withdrawal, when the check first reads it: the UTC day of the request minus the UTC day on which its nominated bank account was verified (withdrawals R7, R12) is less than `newPayeeDays` of the band. Fact key: the withdrawal. Detail: `nominatedBankAccount` (its id), `verifiedOn`, `requestedOn` and `days`. The withdrawal of an account closure is a withdrawal (account-closure R8). |
| R14 | **`OwnerChange`: securities change their beneficial owner.** For each in-kind transfer, in either direction, when the check first reads it: `changesBeneficialOwner` is `true` (in-kind-transfers R21). Fact key: the transfer. Detail: `direction`. No number of this rule depends on the band. The flag is what the person who requested the transfer said; the platform works out no owner. |
| R15 | **`RaisedByPerson`.** `POST /monitoring-alerts` with `{ "customerId", "accountId", "note" }` → 201 `{ "id" }`. `customerId` is required: a Customer in the caller's scope, else 404. `accountId` is optional: an Account of that Customer, Custodial or External, else 400 `errors.AccountId`, `AccountId must be an account of this customer.` `note` is required: trimmed, 1 to 2,000 characters, else 400 `errors.Note`. It says what the person saw. The alert keeps the caller, with the name as it is then, and the time. It has no fact key, no subject and no band. An Adviser who raises one gets its id and cannot read it afterwards (R1): the note goes to the people who decide, and the answer does not come back through the platform. This is the place for what [due-diligence-review.md](due-diligence-review.md) R9 keeps out of a review reason. A body with any field this rule does not name → 400. |
| R16 | **What the rules read, and what they leave.** They read the facts of Custodial accounts only, and of those the Custodial accounts of Customers only: a fund account has no Customer and none of its facts is read ([managed-funds.md](managed-funds.md) R35; accepted and landed 2026-12-25). A Customer with no approved submission has no name and no expectation that the firm stands behind, so `PayerName` and `ExpectedDeposits` are not worked out for them; the other three are, with the numbers of the band `High` (R32). No rule reads an order, a fill, a conversion, a transfer between two accounts of the Customer, interest, a dividend, a fee, a migration entry, a hand entry or a receipt in suspense. No rule reads a restriction, a hit or a review reason. A fact that no rule reads raises nothing, and a person who sees something in one raises an alert by hand. No rule reads an application or a redemption: they move nothing into or out of the platform ([fund-dealing.md](fund-dealing.md) R47; accepted 2026-12-26, landed 2026-12-26). No rule reads a fund charge ([fund-charges.md](fund-charges.md) R42; accepted 2026-12-26, landed 2026-12-26). No rule reads a compensation for a pricing error ([fund-pricing-errors.md](fund-pricing-errors.md) R47; accepted 2026-12-27, landed 2026-12-27). |

### 4.4 The monitoring check

| ID | Rule |
| --- | --- |
| R17 | **Monitoring check.** One pass over the new facts of one Tenant. The Tenant has a time, `checkedThrough`. The check reads every deposit that was posted, every withdrawal that was requested and every in-kind transfer that was requested at or after `checkedThrough` minus one hour, each on a Custodial account of a Customer, so a deposit to a fund account is never read ([managed-funds.md](managed-funds.md) R35; accepted and landed 2026-12-25); works out R10 to R14 for each, with the rules the Tenant's settings name and the numbers they give at that moment; and writes each alert that R5 allows. The alerts of one Customer are written in one database transaction. When every Customer was written, `checkedThrough` becomes the time the check started. A failure for one Customer is logged with the Customer's PublicId and does not stop the next; `checkedThrough` then stays, and the next run reads the same facts again, which R5 makes harmless, as it makes the hour of overlap. The check reads local tables only and calls no outside party. It changes no row of another aggregate, and so no row version of a Transaction, a withdrawal, a transfer or a due diligence record. A check closes no alert. |
| R18 | **The job.** `worker` registers one recurring job, `account-monitoring`, on the queue `due-diligence`, every 15 minutes (cron `*/15 * * * *`, UTC), with no automatic Hangfire retries. It runs the check for each Tenant that is not disabled, one after another. A run that starts while another is still going ends at once. A run in which any Customer failed is reported to Hangfire as failed after every Tenant was tried. A disabled Tenant is left out and its `checkedThrough` stays, so the facts that the books took meanwhile (deposit-matching R19) are read by the first run after it is enabled. |
| R19 | **Where it starts.** The script gives every Tenant that exists a `checkedThrough` of the time it runs, and a new Tenant gets the time it is created. No fact from before is read, and no alert is raised for one: the first run looks at what happened since. A firm that wants an old fact looked at raises an alert by hand. |
| R20 | **A change of the settings, and of the record.** The next run reads the settings and the approved submission as they are then. A rule that is taken off the list raises nothing, and a fact that was recorded while it was off is not read later: `checkedThrough` has passed it. A new number re-reads no fact and closes no alert. A new approval, with another expectation or another band, counts from the next fact. No write of the settings starts a check. |

### 4.5 Closing an alert

| ID | Rule |
| --- | --- |
| R21 | **Close.** `POST /monitoring-alerts/close` with `{ "alerts", "outcome", "note" }` → 204. `alerts`: a list of 1 to 50 ids, without a repeat, each of an alert of the caller's Tenant that is `Open`, all of one Customer; else 400 `errors.Alerts`, `Alerts must name open alerts of one customer.` `outcome`: `Explained` or `Unexplained`, else 400 `errors.Outcome`. `note` is required: trimmed, 1 to 2,000 characters, else 400 `errors.Note`. It says what the person looked at and what they found. Each named alert becomes `Closed`, with the outcome, the note, the person with the name as it is then, and the time, in one database transaction: all or none. A body with any field this rule does not name → 400. A closed alert is not opened again and not closed again; a person who finds that a closing was wrong raises an alert by hand, which may say so. |
| R22 | **`Explained`.** The person says that what the firm knows of the Customer accounts for what the alert shows. Nothing follows on the platform. |
| R23 | **`Unexplained`: the record is due for review.** The person says that it does not. For each alert so closed, when the Customer's due diligence record is `Approved` at that moment, the close writes, in its transaction, one review reason of the new kind `MonitoringAlert` (extends [due-diligence-review.md](due-diligence-review.md) R4 and §4.3): its fact key is the alert, its detail is `alert` (the id) and `rule`, it is raised against the approved submission, and it names no person, since the person is on the alert. The record is then due for review, which stops nothing (due-diligence-review R8). Such a reason is read only by a caller who holds `monitoring-alerts.manage`, as a `ScreeningMatch` reason is read with `due-diligence.screen` (extends due-diligence-review R38): an Adviser reads that the record is due, and no reason. It is closed as any reason is: by the approval of a submission that answers it, or by a no-update decision of one holder of `due-diligence.approve`, who must hold `monitoring-alerts.manage` to name it. When the record is not `Approved`, no reason is written and the alert is closed all the same: a record that is not approved has no reason (due-diligence-review R5), and what it lacks is in front of the person who will decide on it. |
| R24 | **One person, and what closing is not.** An alert is closed by one holder of `monitoring-alerts.manage`, who may be the person who raised it by hand. The four-eyes rule does not apply: a closing lets nothing through that was held, because nothing was held (R6). `Explained` is the statement of one person of the firm, on a day; it does not say that a Customer's activity is lawful. `Unexplained` says that the firm has more to ask or to update; it does not say that the firm suspects anything. A suspicion is a record of its own (R25), and no outcome of an alert names one. |

### 4.6 A suspicion record

| ID | Rule |
| --- | --- |
| R25 | **Suspicion record.** The firm's own note that a person of the firm formed a suspicion about what a Customer did or asked for, and of what the firm decided. `POST /suspicion-records` with `{ "customerId", "formedOn", "grounds", "alerts" }` → 201 `{ "id" }`. `customerId` is required: a Customer of the caller's Tenant, else 404. `formedOn` is required: the day the suspicion was formed, as `yyyy-MM-dd`, from 1900-01-01 to the day after the current UTC day, else 400 `errors.FormedOn`. `grounds` is required: trimmed, 1 to 4,000 characters, else 400 `errors.Grounds`: what is suspected and why, in the firm's words. `alerts` is optional: 0 to 50 ids of alerts of that Customer, open or closed, without a repeat, else 400 `errors.Alerts`; left out means none. The record is `Open` and keeps who opened it, with the name as it is then, and when. A suspicion needs no alert: it may come from a conversation, from a document or from a newspaper. Naming an alert does not close it. A Customer may have several records, and a second one may be opened while the first is `Open`. A body with any field this rule does not name → 400. |
| R26 | **Decide.** `POST /suspicion-records/{id}/decide` with `{ "decision", "reportedOn", "reference", "note", "rowVersion" }` → 204, while the record is `Open`; else 400 `errors.Status`, `The suspicion record is <status> and cannot be decided.` `decision` is `Reported` or `NotReported`, else 400 `errors.Decision`. For `Reported`: `reportedOn` is required, a day from `formedOn` to the day after the current UTC day, else 400 `errors.ReportedOn`; `reference` is required, trimmed, 1 to 100 characters, else 400 `errors.Reference`: the reference the receiver of the report gave; `note` is optional. For `NotReported`: `note` is required, and `reportedOn` and `reference` are `null`, else 400. `note` is trimmed, 1 to 4,000 characters, else 400 `errors.Note`. `rowVersion` is that of the record; missing → 400 `errors.RowVersion`, stale → 409 `stale_row_version`. The record becomes `Reported` or `NotReported` and keeps who decided, with the name as it is then, and when. One person decides, who may be the person who opened the record. A decided record is never changed: a further report, or a suspicion that comes back, is a new record. The record shows `formedOn`; the platform counts no working days and names no day by which a report is due (§2). |
| R27 | **Nothing else changes.** Opening and deciding a suspicion record write the record and nothing else. No alert is closed or changed, no review reason is raised, no restriction is set, no flow is held, and nothing on the Customer item, the due diligence record, an alert or any other read changes for a caller who does not hold `suspicion-records.manage`. So nobody without the permission can tell from the platform that a record exists, that the firm formed a suspicion, or that it reported one. A firm that decides to restrict a Customer does so by hand, with a reason that it words itself (due-diligence-decision R30, R38). |
| R28 | **Who reads a record.** Only a caller who holds `suspicion-records.manage`. `GET /suspicion-records` → the records of the caller's Tenant in the list envelope, the newest first, with the optional filters `customerId` and `status` (one or more of `Open`, `Reported` and `NotReported`, comma-separated; an unknown name → 400 `errors.Status`). `GET /suspicion-records/{id}` → the item of §8.1. An alert item carries `suspicionRecords`, the ids of the records that name it, for such a caller, and leaves the field out for any other. Every TenantAdmin holds the permission today; a firm that wants fewer readers needs the role of KY15. A read is not recorded (point 19). That role is specified: a firm that reserves compliance has its compliance officers as the only readers, and no TenantAdmin reads a record, the ones a TenantAdmin opened before among them. Fewer readers than every officer, and a recorded read, are still open ([compliance-role.md](compliance-role.md) R15, R17; accepted 2026-12-17, landed 2026-12-17). |
| R29 | **What a suspicion record is not.** It is not a suspicious activity report, and writing one reports nothing to anyone: the platform sends nothing, holds no copy of a report and has no field of a report but its date and its reference. `Reported` is what a person of the firm typed. `NotReported` is the statement of one person that the firm found no reasonable grounds; it is not a finding that there were none. Whether a firm had grounds, reported in time and kept what it must keep is the firm's to show (roadmap P9). |

### 4.7 The settings

| ID | Rule |
| --- | --- |
| R30 | **The monitoring settings of a Tenant.** Every Tenant has `monitoring`: `{ "rules", "expectedDepositsPercent", "inAndOutDays", "inAndOutPercent", "newPayeeDays" }`. `rules`: a list of none to all five of `PayerName`, `ExpectedDeposits`, `InAndOut`, `NewPayee` and `OwnerChange`, without a repeat: the rules the check works out. `expectedDepositsPercent`, `inAndOutDays` and `newPayeeDays` are each `{ "low", "medium", "high" }`, one whole number per band: a percent from 100 to 1,000, days from 1 to 90, and days from 1 to 90. `inAndOutPercent` is one whole number from 1 to 100. A SystemAdmin writes it with the Tenant (`tenants.manage`), as the review settings are written (tenants R27): `monitoring` is optional on `POST /tenants` (omitted or `null`: the starting value) and on `PUT /tenants/{id}` (omitted or `null`: unchanged; present: the object replaces the setting, and all five members must be in it). A wrong shape → 400 `errors.Monitoring`, `Monitoring must give rules as a list of PayerName, ExpectedDeposits, InAndOut, NewPayee and OwnerChange without a repeat, and its numbers within their limits.` The starting value is all five rules; `expectedDepositsPercent` 200, 150 and 100; `inAndOutDays` 7, 14 and 30; `inAndOutPercent` 50; `newPayeeDays` 7, 14 and 30, each for `low`, `medium` and `high`. The script gives it to every Tenant that exists. |
| R31 | **Starting values, not rules of law.** The Act asks a firm to monitor accounts having regard to "the level of risk involved" and names no rule and no number (section 31(3)). The supervisor asks that a firm's "thresholds and scenarios" rest on its own risk assessment and that it can "justify the rationale behind" its rules (§11). The five rules, and every number above, are where a firm starts. Which rules a firm runs, with what numbers, and what else it watches by hand come from its own programme (roadmap P10). |
| R32 | **The band.** The numbers a rule uses for a Customer are those of the band that the approval of the approved submission kept: `Low`, `Medium` or `High` (due-diligence-decision R20, R23). A Customer with no approved submission gets the numbers of `High`: the firm has given them no rating. The band is read when the check runs, and every alert the check writes keeps it, also one of a rule that has no number per band: it says how closely the firm watches that Customer. This is how a rule is stricter for a higher risk (the item's "Depends on"). |
| R33 | **Who reads the settings.** The tenant item carries `monitoring` for a caller who holds `tenants.manage` or `monitoring-alerts.manage`, on every read of it, and leaves the field out for any other. An Adviser does not read after how many days, or above what share, a rule raises an alert. |

### 4.8 The reads

| ID | Rule |
| --- | --- |
| R34 | **The alerts of the firm, and one alert.** `GET /monitoring-alerts` → the alerts of the caller's Tenant in the list envelope, the one raised first at the top, each as the item of §8.1. Optional filters: `status`, one or more of `Open` and `Closed`, comma-separated; `rule`, one or more names of §4.3; an unknown name → 400 `errors.Status` or `errors.Rule`; `customerId`, where an id that is no Customer of the Tenant gives an empty list. This is the list of what waits: `status=Open`. `GET /monitoring-alerts/{id}` → the item. The item: `id`, `customer` (`{ id, name }`), `accountId`, `rule`, `status`, `raisedAt`, `raisedBy` and `note` (for `RaisedByPerson`, else `null`), `subject` (`null`, or `{ kind, id }` with the kind `Transaction`, `Withdrawal` or `InKindTransfer`), `band`, `detail`, `closed` (`null`, or `{ outcome, by, at, note }`), `reviewReason` (the id of the reason the closing raised, or `null`) and `suspicionRecords` (R28). |
| R35 | **The account activity of a Customer.** `GET /users/customers/{customerId}/account-activity` → what the Customer did on Custodial accounts in the 365 days that end on the current UTC day: `from`, `to`; `expectedDeposits` and `submission`, from the approved submission, both `null` when there is none or it states no expectation; `deposits`: `count`, `byCurrency` (a list of `{ currency, amount }`) and `folded` (`{ currency, amount, complete }` in the currency of the expectation, `null` without one); `payouts`: `count` and `byCurrency`, the payouts that were posted and not returned (withdrawals R41, R42); `inKindTransfers`: how many Transactions of a transfer were posted `in` and `out`, and how many of them with `changingOwner`; `payers`: up to 20 entries of `{ name, account, deposits, lastOn }`, one for each payer name and masked account the deposits carry, the one with the most deposits first; and `checkedThrough`, the time of R17 for the Tenant. A deposit is counted by its value date, and one that has been reversed is left out. A caller who holds `monitoring-alerts.manage` also reads `alerts`: `{ open, closed }`, the numbers of the Customer's alerts; for any other caller the field is left out. Everything else of this read is a sum of what its caller may read already on the Transactions of the Customer and on the record. It is what a person who reviews a record puts beside the expectation (due-diligence-review R25), and it shows a job that has failed for days. |
| R36 | **The review reads.** The staff read of the record and the reads of [due-diligence-review.md](due-diligence-review.md) §4.7 return a reason of the kind `MonitoringAlert` under R23: `review.reasons` names the kind, the list of the firm takes it in its filter `kind`, and its detail is `{ "alert", "rule" }`. |
| R37 | **A Customer and an Adviser read nothing of it.** `GET /users/me/due-diligence` and every other read a Customer can call return what they return today: no alert, no outcome, no suspicion. The Customer item and the Customer list gain no field: an Adviser reads them, and a mark that says "this Customer has alerts" would tell the person who talks to the Customer every day (roadmap P8). The Transaction, the withdrawal and the transfer items gain no field either. That a firm looks at what a Customer does, and what it thinks of it, is what the firm thinks of them. |

### 4.9 What never leaves, and what stays

| ID | Rule |
| --- | --- |
| R38 | **Nowhere else.** An alert, its detail, a note of a closing, a suspicion record, its grounds and its reference are returned by the routes of §8 and by nothing else: no report, no export, no item of another resource. No domain event and no outbox event is raised, and nothing leaves the platform. For an alert there is one more place since: the due diligence file of a Customer, for a holder of `due-diligence.file`, prints the alerts of that Customer with their details and their closings, and the Due Diligence Register counts alerts and prints how many of a Customer are open. A suspicion record is in neither ([due-diligence-file-and-register.md](due-diligence-file-and-register.md) R53; accepted 2026-12-16, landed 2026-12-17). |
| R39 | **Not in a report of another kind.** The file of a Customer and the register (KY11) are made for people outside the firm's small circle. This spec gives them nothing; that item decides what of an alert it prints. A suspicion record is in no document that the platform makes (roadmap Q9). That item decided: a due diligence file prints the alerts of a Customer and their closings, without `suspicionRecords`; the register counts the alerts of a year by outcome and the open alerts of each Customer; and neither holds a suspicion record, a count of them or a word that one exists ([due-diligence-file-and-register.md](due-diligence-file-and-register.md) R19, R29, R37, R40; accepted 2026-12-16, landed 2026-12-17). A third document since, the reliance file, holds no alert, no suspicion record and no word that one exists ([due-diligence-reliance.md](due-diligence-reliance.md) R26; accepted and landed 2026-12-17). |
| R40 | **Not in a log.** No log line, validation message or problem detail carries a note, the grounds or the reference of a suspicion record, a payer name, or an amount of a detail. The job logs the Tenant's PublicId and counts, and a failure with the Customer's PublicId and the type of the exception. The request log names the command, the caller and the ids of the path; each command of this spec that carries a text is a class whose `ToString()` prints that and nothing else ([known issue](../known-issues/request-log-prints-record-requests.md)). A test proves it for writes that succeed, writes that fail and a run of the job. |
| R41 | **What stays.** An alert and a suspicion record are never deleted. With the closings they are the firm's records of its monitoring and of how it handled what it found, which a firm keeps with the other records of a business relationship (the Act, section 51(1)(c), as §11 quotes it); this slice deletes nothing by a date, and the end of that time is KY16. The copy of a report that a firm must keep (section 49A) is not on the platform. Since then the day through which the records of a Customer who has left are kept is shown, as the keep-until day; nothing is removed on it, and the removal is still KY16 ([due-diligence-file-and-register.md](due-diligence-file-and-register.md) R9, R56; accepted 2026-12-16, landed 2026-12-17). |

Policies added: `monitoring-alerts.manage`, `suspicion-records.manage`.

---

## 5. Domain

| Type | Kind | Notes |
| --- | --- | --- |
| `MonitoringAlert` | aggregate (new) | Tenant, Customer, `PublicId`, `Rule`, `FactKey` (`null` for `RaisedByPerson`), the subject (kind and id), the Account, `Band`, the detail, when, who with the kept name (or nobody), `Note`, `Status`, and the closing: outcome, who with the kept name, when, the note. `Raise…(…)` per rule hold R10 to R15; `Close(outcome, note, by, at)` holds R21 |
| `MonitoringRule` | enum (new) | `PayerName`, `ExpectedDeposits`, `InAndOut`, `NewPayee`, `OwnerChange`, `RaisedByPerson` |
| `MonitoringAlertStatus` | enum (new) | `Open`, `Closed` |
| `AlertOutcome` | enum (new) | `Explained`, `Unexplained` |
| `AlertSubjectKind` | enum (new) | `Transaction`, `Withdrawal`, `InKindTransfer` |
| `MonitoringRules` | static functions (new) | `PayerDiffers(payerName, names)`, with `AccountNameComparison` of KY7; `DepositsExceed(received, expected, percent)`; `InAndOut(paidIn, paidOut, percent)`; `NewPayee(requestedOn, verifiedOn, days)`. Each holds the arithmetic of its rule and nothing else: no clock, no store |
| `MonitoringSettings` | value object (new) | `Rules`, `ExpectedDepositsPercent`, `InAndOutDays`, `InAndOutPercent`, `NewPayeeDays`; `BandNumbers` (`Low`, `Medium`, `High`). Holds the shape of R30 and `For(band)` of R32 |
| `SuspicionRecord` | aggregate (new) | Tenant, Customer, `PublicId`, `FormedOn`, `Grounds`, the alerts it names, who opened it with the kept name, when, `Status`, and the decision: who with the kept name, when, `ReportedOn`, `Reference`, `Note`. `Open(…)` holds R25; `Decide(…)` holds R26 |
| `SuspicionStatus` | enum (new) | `Open`, `Reported`, `NotReported` |
| `MonitoringCheckState` | entity (new) | One row per Tenant: `CheckedThrough` (R17, R19) |
| `ReviewReasonKind` | enum (changed) | Gains `MonitoringAlert` |
| `DueDiligenceReviewReason` | aggregate (changed) | `RaiseForAlert(alert, rule, submission, at)` holds R23; the detail gains the alert |
| `Tenant` | aggregate (changed) | Gains `Monitoring`. `Tenant.Create` gives the starting value; `SetMonitoring(settings)` |
| `Transaction`, `Withdrawal`, `InKindTransfer`, `NominatedBankAccount`, `DueDiligenceRecord`, `IdentityVerification`, `CustomerRestriction` | — | Unchanged. The check reads them |

Invariants:

- An alert of a rule other than `RaisedByPerson` has a fact key, a subject and no person; a `RaisedByPerson` alert has a person, a note, and no key and no subject.
- A Customer has at most one alert per rule and fact key.
- A `Closed` alert has an outcome, a note, who and when. An `Open` one has none of them.
- A suspicion record has a day, grounds and who opened it. A `Reported` one has a day of the report, not before `FormedOn`, and a reference; a `NotReported` one has a note and neither of the two; an `Open` one has no decision.
- A suspicion record names only alerts of its own Customer.
- Each percent and each number of days of the settings is within its limits.
- The functions and the actions depend on what they are given, and on nothing else: no clock, no store.

Domain events:

- None.

Update [domain-model.md](../domain-model.md) in the same change.

---

## 6. Database

| Table | Change | Index / FK |
| --- | --- | --- |
| `MonitoringAlerts` | add. `Id`, `PublicId`, `TenantId`, `CustomerId`, `AccountId NULL`, `Rule int`, `FactKey nvarchar(100) NULL`, `SubjectKind int NULL`, `SubjectTransactionId NULL`, `SubjectWithdrawalId NULL`, `SubjectInKindTransferId NULL`, `Band int NULL`, `DetailJson nvarchar(max) NULL`, `RaisedAt`, `RaisedByUserId NULL`, `RaisedByName nvarchar(200) NULL`, `Note nvarchar(2000) NULL`, `Status int`, `Outcome int NULL`, `ClosedAt NULL`, `ClosedByUserId NULL`, `ClosedByName nvarchar(200) NULL`, `ClosingNote nvarchar(2000) NULL`. RowVersion + audit | `PublicId` unique. Unique `(TenantId, Id)`. Unique filtered `(CustomerId, Rule, FactKey) WHERE FactKey IS NOT NULL`. FK `(TenantId, CustomerId)`, `(TenantId, RaisedByUserId)` and `(TenantId, ClosedByUserId)` → `Users`; `(TenantId, AccountId)` → `Accounts`; `(TenantId, SubjectTransactionId)` → `Transactions`; `(TenantId, SubjectWithdrawalId)` → `Withdrawals`; `(TenantId, SubjectInKindTransferId)` → `InKindTransfers`. Index `(TenantId, Status, RaisedAt)` for the list of R34; index `(CustomerId, Status)`. CHECK `Rule` 0 to 5; `Status` 0 to 1; `Outcome` null or 0 to 1; `Band` null or 0 to 2; `SubjectKind` null or 0 to 2, and exactly the subject column of its kind set. CHECK a row of the rule 5 has a person, a name, a note, and no key, subject, band or detail, and any other rule a key, a subject, a detail and no person. CHECK the five closing columns set exactly when `Status = 1` |
| `SuspicionRecords` | add. `Id`, `PublicId`, `TenantId`, `CustomerId`, `FormedOn date`, `Grounds nvarchar(4000)`, `OpenedByUserId`, `OpenedByName nvarchar(200)`, `OpenedAt`, `Status int`, `DecidedByUserId NULL`, `DecidedByName nvarchar(200) NULL`, `DecidedAt NULL`, `ReportedOn date NULL`, `Reference nvarchar(100) NULL`, `DecisionNote nvarchar(4000) NULL`. RowVersion + audit | `PublicId` unique. Unique `(TenantId, Id)`. FK `(TenantId, CustomerId)`, `(TenantId, OpenedByUserId)` and `(TenantId, DecidedByUserId)` → `Users`. Index `(TenantId, OpenedAt)`; index `(CustomerId)`. CHECK `Status` 0 to 2; the three columns of who decided set exactly when `Status` is not 0; `ReportedOn` and `Reference` set exactly when `Status = 1`, and `ReportedOn` not before `FormedOn`; `DecisionNote` set when `Status = 2` |
| `SuspicionRecordAlerts` | add. `SuspicionRecordId`, `AlertId`, `TenantId` | PK `(SuspicionRecordId, AlertId)`. FK `(TenantId, SuspicionRecordId)` → `SuspicionRecords`; `(TenantId, AlertId)` → `MonitoringAlerts`. Index `(AlertId)`, for `suspicionRecords` on an alert |
| `MonitoringCheckStates` | add. `TenantId`, `CheckedThrough` | PK `(TenantId)`. FK → `Tenants`. Every Tenant that exists gets a row with the time of the script |
| `TenantMonitoringSettings` | add. `TenantId`, `RulePayerName`, `RuleExpectedDeposits`, `RuleInAndOut`, `RuleNewPayee`, `RuleOwnerChange`, each `bit NOT NULL`; `ExpectedDepositsPercentLow`, `…Medium`, `…High`, `InAndOutDaysLow`, `…Medium`, `…High`, `InAndOutPercent`, `NewPayeeDaysLow`, `…Medium`, `…High`, each `int NOT NULL` | PK `(TenantId)`. FK → `Tenants`. CHECK each number within the limits of R30. Every Tenant that exists gets a row with the starting value |
| `DueDiligenceReviewReasons` | alter. Add `AlertId NULL`. The CHECK of `Kind` becomes 0 to 7, and the CHECKs of script `0087` take the kind 7 as a kind with a key and no person, whose one detail column is `AlertId` | FK `(TenantId, AlertId)` → `MonitoringAlerts` |
| `Transactions`, `TransactionBankReceiptDetails`, `Withdrawals`, `NominatedBankAccounts`, `InKindTransfers`, `Tenants`, the other tables of due diligence | none | — |

Every FK is RESTRICT. No Customer gets an alert from the script. The detail of an alert is one JSON text, written once and never searched, as the bound parameters of a report execution are (reports §6): the rules differ in what they keep, and the routes read it back whole. A set of names is stored as one `bit` column per name, as in scripts `0085` to `0087`. The settings and the state of the check are in tables of their own, so that a run every 15 minutes does not change the row version of a Tenant.

Script: `database/schema/0090_account_monitoring.sql`.

Update [database-design.md](../database-design.md) in the same change. Do not add EF migrations.

---

## 7. Application use cases

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Service | `MonitoringChecks.CheckAsync(tenant)` (new) | the alerts it wrote | R5, R10 to R14, R16, R17, R19, R20, R32 |
| Service | `RunMonitoringChecks` (new) | — | R18 |
| Command | `RaiseMonitoringAlert` (new) | id | R1, R15 |
| Command | `CloseMonitoringAlerts` (new) | none | R1, R21 to R23 |
| Query | `GetMonitoringAlerts`, `GetMonitoringAlertById` (new) | envelope, item | R1, R28, R34 |
| Command | `OpenSuspicionRecord` (new) | id | R1, R25 |
| Command | `DecideSuspicionRecord` (new) | none | R1, R26 |
| Query | `GetSuspicionRecords`, `GetSuspicionRecordById` (new) | envelope, item | R1, R28 |
| Query | `GetCustomerAccountActivity` (new) | item | R1, R35 |
| Query | `GetCustomerDueDiligence`, `GetDueDiligenceReview`, `GetCustomerReviewReasons`, `GetReviewReasons` (changed) | their items with the new kind | R23, R36 |
| Command | `DecideNoUpdate` (changed) | id | R23: the caller reads a `MonitoringAlert` reason only with `monitoring-alerts.manage` |
| Query | `GetMyDueDiligence`, `GetCustomers`, `GetCustomerById`, the Transaction, withdrawal and transfer reads | — | Unchanged (R37) |
| Command | `CreateTenant`, `UpdateTenant`; the tenant reads (changed) | as today | R30, R33 |
| Command | `RequestWithdrawal`, `RequestInKindTransfer`, the bank statement job, every other flow | — | Unchanged (R6) |

The use cases are in `src/Application/AccountMonitoring/`, with the tenant ones in `src/Application/Tenants/` and the changed review reads in `src/Application/DueDiligence/`; the feature partitions are `AccountMonitoring`, `Tenants` and `DueDiligence`. The job is in `src/Infrastructure/AccountMonitoring/`.

Where each rule lives:

| Rule | Where |
| --- | --- |
| The arithmetic of each rule (R10 to R13) | `MonitoringRules` in Domain, with `AccountNameComparison` for the two texts |
| What each rule reads (R10 to R14, R16) | `MonitoringChecks`, which loads the new facts of a Tenant, and for each Customer among them the approved submission, the deposits and the withdrawals of the windows, and the rates |
| The fold of an amount (§4.3) | The reader of rates that the performance of a Customer uses (`IFxRate.GetRateDetailAsync` with the age limit); one function in `MonitoringChecks` gives it an amount and a day |
| Once per rule and fact (R5) | The unique index, and `MonitoringChecks`, which reads the keys of the Customer before it writes; a conflict of the index leaves the alert to the run that won |
| `checkedThrough` and its hour of overlap (R17, R19) | `MonitoringChecks`, with the clock it is given |
| The review reason of an alert that is not explained (R23) | `CloseMonitoringAlerts` reads the status of the record and asks `DueDiligenceReviewReason.RaiseForAlert`; `ReviewReasonAccess` of KY7 asks the current user for `monitoring-alerts.manage` for the new kind |
| Who reads `suspicionRecords` on an alert, `alerts` on the activity and `monitoring` on the Tenant (R28, R33, R35) | The query handlers ask the current user for the permission and leave the field out |
| No text in a log (R40) | The commands are classes whose `ToString()` prints no value; the job logs ids and counts |

No port: nothing of this slice calls an outside party.

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| GET | `/monitoring-alerts` | `monitoring-alerts.manage` | 200 envelope (R34) | 400 / 401 / 403 |
| GET | `/monitoring-alerts/{id}` | the same | 200 item (R34) | 401 / 403 / 404 |
| POST | `/monitoring-alerts` | `customers.manage` or `customers.manage-own` | 201 `{ id }` (R15) | 400 / 401 / 403 / 404 |
| POST | `/monitoring-alerts/close` | `monitoring-alerts.manage` | 204 (R21) | 400 / 401 / 403 |
| GET | `/suspicion-records` | `suspicion-records.manage` | 200 envelope (R28) | 400 / 401 / 403 |
| GET | `/suspicion-records/{id}` | the same | 200 item (R28) | 401 / 403 / 404 |
| POST | `/suspicion-records` | the same | 201 `{ id }` (R25) | 400 / 401 / 403 / 404 |
| POST | `/suspicion-records/{id}/decide` | the same | 204 (R26) | 400 / 401 / 403 / 404 / 409 |
| GET | `/users/customers/{customerId}/account-activity` | `customers.manage` or `customers.manage-own` | 200 item (R35) | 401 / 403 / 404 |

Changed:

| Method | Route | Change |
| --- | --- | --- |
| GET | `/users/customers/{customerId}/due-diligence`, `…/due-diligence/review`, `…/review/reasons`, `/review-reasons` | The kind `MonitoringAlert`, for a caller who holds `monitoring-alerts.manage` (R23, R36) |
| POST | `…/due-diligence/review/no-update` | Names a `MonitoringAlert` reason only for such a caller (R23) |
| POST, PUT, GET | `/tenants`, `/tenants/{id}`, `/tenants/by-code/{code}` | `monitoring` (R30, R33) |
| GET | `/users/me/due-diligence`, `/users/customers`, `/users/customers/{id}`, `/transactions`, `/withdrawals`, `/in-kind-transfers` | None (R37) |

List envelope: `{ items, page, pageSize, totalCount }`; page default 1, pageSize default 20, max 100.

Both BFFs proxy the prefix `/users` already, so the account activity needs no allow-list change; `webapi` answers 403 to a Customer. `/monitoring-alerts` and `/suspicion-records` are new prefixes: the Adviser Portal BFF gets them with the portal spec that first calls them (§9), [adviser-portal-account-monitoring.md](../adviser-portal/adviser-portal-account-monitoring.md) ("Server part" S1; accepted 2026-12-18). The Customer Portal BFF never gets them.

### 8.1 Bodies

An alert item, the `PayerName` alert of §1.1 after its closing:

```json
{
  "id": "<publicId>",
  "customer": { "id": "<user publicId>", "name": "Casey Ngata" },
  "accountId": "<account publicId>",
  "rule": "PayerName",
  "status": "Closed",
  "raisedAt": "2027-01-11T02:15:03Z",
  "raisedBy": null,
  "note": null,
  "subject": { "kind": "Transaction", "id": "<transaction publicId>" },
  "band": "Low",
  "detail": {
    "payerName": "RIVERS S",
    "payerAccount": "****4410",
    "amount": 5000.00,
    "currency": "NZD",
    "valueDate": "2027-01-11",
    "earlierDeposits": 0,
    "firstPaymentLinkOpen": false
  },
  "closed": {
    "outcome": "Explained",
    "by": { "id": "<user publicId>", "name": "Taylor Admin" },
    "at": "2027-01-12T01:40:00Z",
    "note": "Payer is the customer's partner, Sam Rivers. Confirmed by the adviser with the customer on 12 January. One payment, in line with the expected deposits."
  },
  "reviewReason": null,
  "suspicionRecords": []
}
```

`detail` by rule:

| Rule | `detail` |
| --- | --- |
| `PayerName` | As above. `payerName` is `null` when the bank gave none |
| `ExpectedDeposits` | `{ "expected": { "amount": 60000, "currency": "NZD" }, "submission": 1, "percent": 200, "received": 175000.00, "deposits": 3, "from": "2026-03-03", "to": "2027-03-02", "complete": true }` |
| `InAndOut` | `{ "amount": 140000.00, "currency": "NZD", "paidIn": 150000.00, "paidOut": 140000.00, "deposits": 1, "withdrawals": 1, "days": 7, "percent": 50, "from": "2027-02-25", "to": "2027-03-04", "complete": true }` |
| `NewPayee` | `{ "nominatedBankAccount": "<publicId>", "verifiedOn": "2027-03-03", "requestedOn": "2027-03-04", "days": 7 }` |
| `OwnerChange` | `{ "direction": "In" }` |
| `RaisedByPerson` | `null` |

`band` is the band of the Customer when the alert was raised, also for a rule that has no number per band; it is `null` for `RaisedByPerson`. `suspicionRecords` is left out for a caller who does not hold `suspicion-records.manage`.

An alert by hand, `POST /monitoring-alerts`:

```json
{ "customerId": "<user publicId>", "accountId": null, "note": "Asked on the phone how to pay in cash through a friend's account." }
```

A closing, `POST /monitoring-alerts/close`: the body of §1.1.

A suspicion record item, after the decision of §1.1:

```json
{
  "id": "7be0…",
  "customer": { "id": "<user publicId>", "name": "Casey Ngata" },
  "formedOn": "2027-03-05",
  "grounds": "Deposit of 150,000 NZD on 2 March, …",
  "alerts": ["<alert publicId>", "<alert publicId>", "<alert publicId>"],
  "openedBy": { "id": "<user publicId>", "name": "Taylor Admin" },
  "openedAt": "2027-03-05T03:20:00Z",
  "status": "Reported",
  "decision": {
    "by": { "id": "<user publicId>", "name": "Taylor Admin" },
    "at": "2027-03-08T00:50:00Z",
    "reportedOn": "2027-03-08",
    "reference": "SAMPLE-2027-0001",
    "note": null
  },
  "rowVersion": "<base64>"
}
```

`decision` is `null` while the record is `Open`. For `NotReported`, `reportedOn` and `reference` are `null`. An item of the list is the same item.

The account activity of Casey Ngata on 5 March 2027, for a TenantAdmin:

```json
{
  "from": "2026-03-06",
  "to": "2027-03-05",
  "expectedDeposits": { "amount": 60000, "currency": "NZD" },
  "submission": 1,
  "deposits": {
    "count": 3,
    "byCurrency": [ { "currency": "NZD", "amount": 175000.00 } ],
    "folded": { "currency": "NZD", "amount": 175000.00, "complete": true }
  },
  "payouts": { "count": 0, "byCurrency": [] },
  "inKindTransfers": { "in": 0, "out": 0, "changingOwner": 0 },
  "payers": [
    { "name": "NGATA C", "account": "****7788", "deposits": 2, "lastOn": "2027-03-02" },
    { "name": "RIVERS S", "account": "****4410", "deposits": 1, "lastOn": "2027-01-11" }
  ],
  "checkedThrough": "2027-03-05T03:15:00Z",
  "alerts": { "open": 0, "closed": 4 }
}
```

The same read by Adviser A has no `alerts`.

The tenant item gains, for a SystemAdmin and a TenantAdmin:

```json
{
  "monitoring": {
    "rules": ["PayerName", "ExpectedDeposits", "InAndOut", "NewPayee", "OwnerChange"],
    "expectedDepositsPercent": { "low": 200, "medium": 150, "high": 100 },
    "inAndOutDays": { "low": 7, "medium": 14, "high": 30 },
    "inAndOutPercent": 50,
    "newPayeeDays": { "low": 7, "medium": 14, "high": 30 }
  }
}
```

A reason item of the kind `MonitoringAlert` has `"detail": { "alert": "<alert publicId>", "rule": "InAndOut" }`.

### 8.2 Errors

| Case | Answer |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| A SystemAdmin or a Customer on a route of §8; an Adviser on a read or the closing of an alert, and on every route of a suspicion record | 403 |
| A caller of a disabled Tenant | 403 |
| An alert or a suspicion record of another Tenant; an unknown id; in a body, a Customer of another Tenant, one not assigned to the calling Adviser, or an id that is not a Customer | 404, not 403 |
| An alert by hand without a note, or with one longer than 2,000 characters; the same for a closing | 400 `errors.Note` |
| An alert by hand with an `accountId` that is no account of the Customer | 400 `errors.AccountId` |
| A closing with no alert, more than 50, a repeat, an id that is not an open alert of the caller's Tenant, or alerts of two Customers | 400 `errors.Alerts` |
| A closing with an `outcome` that is not `Explained` or `Unexplained` | 400 `errors.Outcome` |
| An unknown name in `status` or `rule` of `GET /monitoring-alerts`, or in `status` of `GET /suspicion-records` | 400 `errors.Status` / `errors.Rule` |
| A suspicion record without `formedOn`, or with a day out of its range | 400 `errors.FormedOn` |
| A suspicion record without grounds, or with more than 4,000 characters | 400 `errors.Grounds` |
| A suspicion record that names more than 50 alerts, a repeat, or an alert that is not of the Customer | 400 `errors.Alerts` |
| A decision that is not `Reported` or `NotReported` | 400 `errors.Decision` |
| `Reported` without `reportedOn`, with a day before `formedOn` or out of its range; `NotReported` with a day | 400 `errors.ReportedOn` |
| `Reported` without a reference, or with one longer than 100 characters; `NotReported` with a reference | 400 `errors.Reference` |
| `NotReported` without a note; a note longer than 4,000 characters | 400 `errors.Note` |
| Deciding a record that is not `Open` | 400 `errors.Status` |
| `rowVersion` missing on a decision | 400 `errors.RowVersion` |
| A stale `rowVersion` on a decision | 409 `stale_row_version` |
| `monitoring` of a wrong shape on a tenant write | 400 `errors.Monitoring` |
| Any field a rule does not name | 400 |

No message repeats a value that was sent (R40). No problem code is new. A second closing of the same alerts answers 400 `errors.Alerts`, since they are closed; no `Idempotency-Key` is needed. Two alerts by hand with the same note are two alerts.

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these rules.

---

## 9. UI

None in this slice. The pages are a portal spec in `adviser-portal/`, which this spec does not write, and a Back Office spec for the settings of a Tenant, [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) (accepted and landed 2026-12-18). The staff pages are [adviser-portal-account-monitoring.md](../adviser-portal/adviser-portal-account-monitoring.md) (accepted 2026-12-18, landed 2026-12-18). What the first has to cover: the list of alerts for a TenantAdmin, with a count beside "Waiting for someone"; an alert with its detail in words, its subject as a link, and the earlier alerts of the Customer; the closing of one alert and of several, with the two outcomes said plainly (R22 to R24); "Tell the firm" on the customer page for an Adviser, with words that say that no answer comes back; the account activity on the customer page, beside the expectation; the suspicion records for the people with the permission, on pages that no other page links to with a count or a mark; and words that say what a rule can and cannot tell (R7, R29). It also adds the prefixes `/monitoring-alerts` and `/suspicion-records` to the Adviser Portal BFF. The Customer Portal has no change (R37).

Since the staff pages landed (2026-12-18), a holder of the compliance permissions has the items Alerts, with a count of the open alerts that is also a line of "Waiting for someone", and Suspicion records; the list of alerts and the page of one say each alert in the words of its rule, with what the rule cannot tell, and close one alert or several of a Customer; "Tell the firm" in the header of the customer page raises an alert by hand, for an Adviser too; the tab Due diligence shows the account activity; the suspicion records have a list, a form and a page with their decision; and a review reason of the kind `MonitoringAlert` links to its alert. The Back Office tenant form still sends no `monitoring`, so a Tenant made there gets the starting value, and an update leaves it alone.

### 9.1 Seeds, fixtures and hosting

- **The script** runs with the schema applicator on the next start of `webapi` or `worker`. Every Tenant gets the starting settings and a `checkedThrough` of that moment. No alert is written, and none is raised for a fact from before (R19).
- **`TestSeed` and the demo tenant.** No change beyond the starting settings that come with a Tenant.
- **The rich seed.** The history of a seeded account is rows with the source `Seed`, which have no bank receipt detail (rich-demo-seed R20), so no seeded money is a deposit of §4.3, and the rules `PayerName` and `ExpectedDeposits` find nothing in it. After the records and the firm work are written, the seed adds, as far as the scale has such Customers: one alert by hand, raised through the command by the Customer's Adviser with the note `Sample data: an invented observation.`, left open; for one seeded withdrawal, an alert of the rule `NewPayee` written through the Domain type with the days of that withdrawal, left open; a second alert by hand that the demo TenantAdmin closes as `Explained`; a third that the demo TenantAdmin closes as `Unexplained`, for an approved Customer, so that the record is due with a `MonitoringAlert` reason; and one suspicion record for that Customer, opened by the demo TenantAdmin with the grounds `Sample data: an invented suspicion.`, which names that alert and is decided as `Reported` with the reference `SAMPLE-0001`. The seed then sets the `checkedThrough` of the demo Tenant to the time it ends, so that the first run of the job raises nothing for the withdrawals and the transfers the seed wrote. Every person is invented (roadmap P12).
- **A database the rich seed has already run on.** The top-up run (rich-demo-seed R4) adds the same once: it writes nothing when any rich-seed Customer has an alert.
- **On a seeded host**, a receipt that the simulator's bank sends with a deposit reference and another payer name is posted, and an alert of the rule `PayerName` follows within 15 minutes. That is how the first two rules are shown by hand.
- **Functional fixtures.** No helper changes. Nothing reads an alert, so no fixture of another slice meets this one. A test of the check calls the service of R17 with a clock it sets, after it has posted a deposit through the fake bank feed or requested a withdrawal through the command. One new helper, `MonitoringFixture.RaiseAlertAsync`, gives a Customer an alert of a rule straight in the database through the Domain type, for the tests of the reads and the closing.
- **The showcase.** It is seeded, and only the owner signs in there. The suspicion record of the seed says in its text that it is invented.
- **Hosting.** No setting of a host, no AppHost resource, no secret, no queue. The `worker` gets one job on the queue `due-diligence`. The simulator does not change.

---

## 10. Tests

Suggested layout; the tests are the executable form of §4. The feature partitions are `AccountMonitoring`, `Tenants` and `DueDiligence`.

| Project | Where | Assert |
| --- | --- | --- |
| Domain.UnitTests | `AccountMonitoring/MonitoringRulesTests` | R10 to R13: a payer that holds the name in another case, with a hyphen and with a diacritic; one that does not; a missing payer and one of spaces only; an entity's name and a trustee's. A sum at the line, a cent above it and below it; an expectation of 0; 100, 150 and 200 percent. In and out: nothing came in; the smaller at 49, 50 and 100 percent of the larger, in both orders. A bank account verified 0, 6 and 7 days before, for 7 days |
| Domain.UnitTests | `AccountMonitoring/MonitoringAlertTests`, `SuspicionRecordTests` | R4, R15, R21, R25, R26: each rule with its subject and its key; an alert by hand without a note refused; a close with each outcome; a close twice refused; a record without grounds refused; `Reported` without a day or a reference, with a day before `FormedOn`; `NotReported` without a note; a decision twice refused |
| Domain.UnitTests | `Entities/TenantMonitoringSettingsTests`, `DueDiligence/DueDiligenceReviewReasonTests` (extended) | R30, R32: the starting value; each list of rules; each number at its two bounds and outside them; the numbers of each band. R23: a reason of the kind `MonitoringAlert` with its key and its detail, and no person |
| Application.UnitTests | The validators of `RaiseMonitoringAlert`, `CloseMonitoringAlerts`, `OpenSuspicionRecord` and `DecideSuspicionRecord`; `ReviewReasonAccessTests` (extended) | Each 400 of §8.2 at its field with its message; no message holds a text that was sent. R23: a caller with and without `monitoring-alerts.manage` reads and does not read the new kind |
| Application.FunctionalTests | `AccountMonitoring/PayerNameRuleTests`, `ExpectedDepositsRuleTests` | R10, R11, R16: a deposit from another payer raises one alert with its detail, and from the Customer's name none; a missing payer; `earlierDeposits` after a second deposit of the payer; `firstPaymentLinkOpen`; a Customer with no approved record raises none of the two; the deposits of 365 days over two accounts and two currencies, folded at the rate of each day; a currency with no rate left out and `complete` `false`; a deposit of 366 days ago and a reversed one left out; no expectation → none; the percent of each band; a new approval with a higher expectation ends the alerts |
| Application.FunctionalTests | `AccountMonitoring/WithdrawalRulesTests`, `OwnerChangeRuleTests` | R12 to R14, R16, R32: a withdrawal after a deposit of the window, at each side of the percent; a deposit before the window; two withdrawals that together pass the line; a rejected and a cancelled one left out; nothing came in → none; a bank account verified inside and outside the days of each band; a Customer with no approved record gets the numbers of `High`; the withdrawal of an account closure; a transfer with the flag in each direction, and without it |
| Application.FunctionalTests | `AccountMonitoring/MonitoringCheckTests` | R5, R8, R17 to R20: a second run writes nothing; a closed alert is not raised again; one withdrawal raises two alerts of two rules; a fact from before `checkedThrough` raises none; `checkedThrough` moves to the start of the run, and stays when one Customer fails, whose facts the next run reads; a disabled Tenant is left out and read after it is enabled; a rule taken off the list raises nothing, and its facts are not read after it is back; a changed number changes no alert; a deposit that is undone leaves its alert; no row version of a Transaction, a withdrawal, a transfer or a record changed; two Tenants, each with its own alerts |
| Application.FunctionalTests | `AccountMonitoring/RaiseMonitoringAlertTests` | R1, R15: an Adviser and a TenantAdmin raise one; the Adviser's `GET` of it → 403; two with the same note are two alerts; an account of another Customer → 400; another Adviser's Customer → 404; a SystemAdmin and a Customer → 403; no Bearer → 401 not 302; the two-tenant fixture → 404 and nothing written |
| Application.FunctionalTests | `AccountMonitoring/CloseMonitoringAlertsTests` | R21 to R24, R36: one alert and several of one Customer; alerts of two Customers, a closed one, a repeat and an id of another Tenant → 400 and nothing written; `Explained` raises no reason; `Unexplained` raises one reason per alert on an approved record, which makes it due, and none on a record in preparation; an Adviser reads `due` `true` and no reason; a no-update decision closes the reason for a TenantAdmin; the approval of a new submission closes it; the same call twice → 400 |
| Application.FunctionalTests | `AccountMonitoring/MonitoringAlertReadsTests`, `AccountActivityTests` | R28, R33 to R35: the list, oldest first, with each filter, in the caller's Tenant; the item with each detail; an Adviser → 403; `suspicionRecords` for a holder of the permission. The activity: deposits by value date over 365 days, per currency and folded; payouts without a returned one; the transfers; the payers in their order and at most 20; `alerts` for a TenantAdmin and left out for an Adviser; another Adviser → 404; the two-tenant fixture → 404 |
| Application.FunctionalTests | `AccountMonitoring/SuspicionRecordTests` | R1, R25 to R28: open with and without alerts; an alert of another Customer → 400; decide as `Reported` and as `NotReported`; each refusal of R26; a stale row version → 409; a decided record cannot be decided; two records of one Customer; the list with each filter; an Adviser, a SystemAdmin and a Customer → 403; the two-tenant fixture → 404. After an open and a decision, every read an Adviser can call for that Customer returns what it returned before, byte for byte |
| Application.FunctionalTests | `AccountMonitoring/MonitoringStopsNothingTests`, `MonitoringPrivacyTests` | R6, R37, R38, R40: for a Customer with open alerts of every rule and an open suspicion record, a receipt is matched, a buy order is placed, a withdrawal is requested, approved and paid, a transfer is requested and a Custodial account opens, as for another; the Customer's reads and the Customer item hold nothing of this spec; every new route → 403 for a Customer; after each write that succeeds, one of each that fails and a run of the job, no captured log line holds a note, the grounds, a reference, a payer name or an amount of a detail; no outbox row was written |
| Application.FunctionalTests | `Tenants/TenantMonitoringSettingsTests` | R30, R33: create without the field; create and update with it; update without it; each wrong shape; a TenantAdmin reads it on the own firm's item, and an Adviser's item has no such field |
| Application.FunctionalTests | `RichSeed/` (extended), `ShowcaseSeed/` (the full run only) | §9.1: the alerts in their states, the reason and the suspicion record; `checkedThrough` at the end of the seed; the top-up run adds them once |
| Infrastructure.IntegrationTests | All of it (the change touches `database/schema/`); `AppliedSchema/AccountMonitoringSchemaTests`, `AppliedSchema/AccountMonitoringJobTests` | The new tables, keys and CHECKs; the tenant composite keys; two alerts of one Customer, rule and key refused; an alert by hand with a key refused; a closed row without who refused; a reported record without a reference refused; a review reason of the kind 7 with and without its alert; the settings and the `checkedThrough` the script gave the Tenants it met. The job registered once on the queue `due-diligence` with its cron |

No Simulator.Tests: the simulator does not change. No portal test: no page changes. The new functional fixtures are `[Parallelizable]`.

---

## 11. Locked in this spec

No new ADR. [ADR 0017](../adr/0017-background-worker.md) applies as written: the job runs on the `worker` and reads local tables. [ADR 0013](../adr/0013-roles-authorization-single-user-table.md) keeps its decision: the two permissions go to an existing role, and the table of permissions is in api-design.

| Item | Lock |
| --- | --- |
| An alert | Of a Customer; stored; raised once per rule and fact; `Open` or `Closed`; never deleted; its detail kept as it was found |
| Rules | `PayerName`, `ExpectedDeposits`, `InAndOut`, `NewPayee`, `OwnerChange`, and `RaisedByPerson` by a person |
| What an alert does | Nothing. No flow reads one, and none sets a restriction |
| The check | Every 15 minutes on the `worker`, for each Tenant that is not disabled, over the facts recorded since the last run; nothing from before the slice |
| Closing | One holder of `monitoring-alerts.manage`, with `Explained` or `Unexplained` and a note; 1 to 50 alerts of one Customer; final |
| `Unexplained` | One review reason of the kind `MonitoringAlert` per alert, on an approved record |
| A suspicion record | Of a Customer; `Open`, `Reported` with a day and a reference, or `NotReported` with a note; decided by one person; final; it changes nothing else |
| The band | That of the approval; `High` with no approved submission |
| Settings | `monitoring` on the Tenant: five rules, three numbers per band and one percent; written by a SystemAdmin; the starting value of R30 |
| Readers | Alerts: `monitoring-alerts.manage`. Suspicion records: `suspicion-records.manage`. The settings: those two and `tenants.manage`. The account activity: the staff who read the Customer. An Adviser and a Customer: no alert and no record |
| Job | `account-monitoring`, queue `due-diligence`, every 15 minutes |
| Script | `0090_account_monitoring.sql` |
| Problem codes, events, ports, pages | None |

### What was read for this spec

Read on 2026-12-16 from local copies (roadmap §11, S1, S3, S18, S19): of the Anti-Money Laundering and Countering Financing of Terrorism Act 2009 as at 1 July 2026, sections 31, 39A, 40, 41, 44, 46, 49, 49A and 51; of the AML/CFT (Requirements and Compliance) Regulations 2011 as at 19 May 2026, regulations 12AB and 15J; of the Department of Internal Affairs' "AML/CFT Programme Guidance", paragraphs 101 to 113, 122 to 125 with its check list K to M, and 131 to 147 with its check list O to R; of its "Guidance: Enhanced Customer Due Diligence", version 2.0, paragraphs 63, 64, 96 to 98, 139, 140, 151 and 152; of its "Guidance: Outsourcing to a Third-Party Agent", version 1.0, July 2026, paragraphs 15, 16, 19 to 24, 28, 29 and 43 to 47. The platform records; the firm decides what its own programme needs (roadmap P1).

| What this spec does | What was read |
| --- | --- |
| Rules that compare what a Customer does with what the firm holds (R10 to R14) | Section 31(2): a firm undertakes account monitoring to "ensure that the business relationship and the transactions relating to that business relationship are consistent with the reporting entity's knowledge about the customer and the customer's business and risk profile" and to "identify any grounds for reporting a suspicious activity". Section 31(4)(a): it must "regularly review the customer's account activity and transaction behaviour" |
| A system that raises alerts for a person (R4, R17) | The programme guidance, paragraph 112: "You can use a manual or electronic system (or a combination of the two)", which "must enable you to detect complex or unusually large transactions, or unusual patterns of transactions or behaviour, and/or where there are grounds to report a suspicious activity". The enhanced due diligence guidance, paragraph 98: monitoring "should generate ML/TF alerts for review and examination" |
| The expectation of the record is in a rule (R11) | The programme guidance, paragraph 113: "Nature and purpose information obtained during CDD (at on-boarding or ongoing). This information can be built into the rules themselves and/or used as part of the review into any alerts generated" |
| Numbers per band of risk rating, and a firm's own choice of rules (R30 to R32) | Section 31(3)(b): "the level of risk involved". Paragraph 113: "Setting appropriate, risk-based rule thresholds and parameters targeting higher-risk activities, transactions, products, customers and countries". The enhanced due diligence guidance, paragraph 98: "You should be able to justify the rationale behind your rules set based on your ML/TF risks." Check list L |
| Once per rule and fact (R5) | Paragraph 113: "Including controls to manage circumstances in which the same transaction is flagged multiple times for review" |
| Every alert is closed by a person, with a note (R21) | Paragraph 113: "all alerts should be reviewed and triaged, in accordance with a risk-based approach"; "How you maintain records of your monitoring activity". The enhanced due diligence guidance, paragraph 152: "Maintaining clear and logical records of decisions made, by whom, and the reasons for them will help you demonstrate your appropriate handling of unusual or suspicious activities" |
| An alert that is not explained makes the record due for review (R23) | The programme guidance, paragraph 107: ongoing due diligence and account monitoring "should leverage each other"; paragraph 108: a trigger is when "your account monitoring rules trigger an alert (that is not a false positive)". Regulation 15J(1)(a): the firm updates the customer information following its review |
| The review may be at the enhanced level, which a person states (§1.1) | Section 22(1)(c), as the programme guidance cites it in paragraph 122: enhanced due diligence when a customer "seeks to conduct a complex, unusually large transaction or unusual pattern of transactions that have no apparent or visible economic or lawful purpose"; paragraph 123: this "may only be identifiable post-transaction (for example if transaction monitoring software detects a sequence of transactions as unusual requiring examination)". The circumstance `UnusualTransactions` is due-diligence-enhanced R7 |
| An alert comes after the fact and stops nothing (R6) | Paragraph 123, above. Section 31 asks for a review and names no hold. Regulation 12AB(3) names "obtaining senior management approval for transactions" as one measure a firm may choose; on the platform a withdrawal and a transfer are approved by a second person already |
| A suspicion record with the day the suspicion was formed (R25, R26) | Section 40(1): a firm must report "as soon as practicable but no later than 3 working days after forming its suspicion". Section 39A: a suspicious activity is one where the firm "has reasonable grounds to suspect" that a transaction, a service or an inquiry "is or may be relevant to" the investigation or prosecution of an offence. The programme guidance, paragraph 135: the test is objective |
| The grounds in words, and the reason of a decision (R25, R26) | Section 41(1)(c): a report contains "a statement of the grounds on which the reporting entity … holds the suspicions". The enhanced due diligence guidance, paragraph 63: a firm should record "why you escalated a transaction monitoring alert to a SAR after conducting enhanced CDD. This could be part of a formal decision log" |
| A suspicion needs no alert, and may be about a person who pays in (R25) | The programme guidance, paragraph 134: the duty applies "in relation to any person (i.e. not just a person that is your customer as defined in the Act). For example, it includes a person making payments to your customer through you", and to a transaction that was sought and not conducted |
| The platform sends no report and holds no copy (R29, R41) | Section 41(1)(e): a report is forwarded "by way of secure electronic transmission by a means specified or provided by the Commissioner". The programme guidance, paragraph 137: "You must submit SARs via the FIU's online goAML system." Section 49A: the firm "must keep a copy of that report" for at least 5 years |
| A permission of its own for suspicion records, and nothing that shows one to anyone else (R1, R27, R28) | Section 46(1): the section covers a report, information that identifies who handled, prepared or made one, and "any information that discloses, or is reasonably likely to disclose, the existence of a suspicious activity report". Section 46(2): a firm must not disclose it to any person except the Police, the supervisor, "an officer or employee of the reporting entity, for any purpose connected with the performance of that person's duties", a lawyer, and a member of its designated business group. Check list R: "ensuring that only officers and employees that need to know about the existence of a SAR as part of their AML/CFT duties are able to access this information" |
| An Adviser may ask a Customer about an alert's subject without reading the alert (§1.1) | The programme guidance, paragraph 137, and the enhanced due diligence guidance, paragraph 151: such enquiries, "when conducted properly and in good faith, do not constitute 'tipping off'" |
| A firm keeps this on software it does not run (§2, R29) | The outsourcing guidance, paragraph 43: firms use "third-party software solutions", among them "account monitoring, prescribed and suspicious transaction reporting, and/or record keeping"; paragraph 44: this "differs from relying on an agent. This is because you are the user of the software … and have control over its functionality"; paragraph 45: its use is "fully detailed in your AML/CFT programme". Whether section 46 lets a firm keep the fact of a report where the operator of the software could read it is not said there (§11, "Found while writing") |
| Alerts and suspicion records are kept (R41) | Section 51(1)(c): a firm keeps "any other records (for example, account files, business correspondence, and written findings) relating to, and obtained during the course of, a business relationship that are reasonably necessary to establish the nature and purpose of, and activities relating to, the business relationship". The time for such records is regulation 15N(2), as due-diligence-decision read it |
| No prescribed transaction report (§2) | The programme guidance, paragraph 144: a report for a domestic cash transaction of NZD 10,000 or more, and for an international wire transfer of NZD 1,000 or more "when you are an ordering or beneficiary institution of the wire transfer". The platform takes no cash and is no institution of a transfer; what the firm is, for a payment through its client money account, is not answered here |
| The name of a person who formed a suspicion in face-to-face dealings (not held) | Section 49(2)(f): the records of a transaction contain the name of the officer or employee who handled it, if that person "has face-to-face dealings in respect of the transaction" and "has formed a suspicion". A suspicion record keeps who opened it; it does not say who dealt with the Customer |

Not read for this spec: the supervisor's wire transfer guidance and its practice note, which its page for financial institutions still listed as "TBC, November 2026" on 2026-12-16; the pages of the Financial Intelligence Unit on goAML and on the content of a report, beyond what the roadmap read on 2026-12-11; the rules under section 156C that prescribe the details of a report; sections 42, 43, 45, 47 and 48 of the Act; the AML/CFT (Exemptions) Regulations 2011, which the programme guidance cites for a Commissioner's order; the user guide of the annual report, for any question on the number of reports; the Privacy Act again. Not checked: whether a rule made under section 156B adds to section 31(4), whose paragraph (c) names such rules; whether a later version of the Act, of the regulations or of the three guidance documents exists; where the bill of the roadmap's S21 stands, and whether it changes sections 31 and 39A to 48. The legislation site refuses a fetch, so these need a person.

### Points confirmed

Each point states the recommendation, written into the rules above, and the alternative. All twenty-six were confirmed as recommended on 2026-12-16.

1. **An alert is a stored line of a Customer, raised once per rule and fact, with its detail kept** (R4, R5, R8). Recommended. Stored, it has a person who closed it and a note, which is the record the supervisor asks for; kept, it still says what was found after a threshold has changed. It belongs to the Customer and not to the due diligence record, since a Customer from before the gate has accounts and no record. Alternative: one alert per fact that lists every rule it met, which makes one closing for the withdrawal of §1.1 and one line that mixes two reasons.
2. **Five rules, and an alert by hand** (R10 to R15; the item's "What"; roadmap Q17). Recommended: the five working rules of the roadmap, each over a fact the platform stores today. What is left out is in §2: a single large amount is caught by the sum of a year once an expectation is written; a payer that pays several Customers cannot be told from four characters of an account. Alternative: start with the payer's name alone, as Q17 names it first, and add a rule per later spec.
3. **The rules run in a job every 15 minutes, over the facts recorded since the last run** (R17, R18; the item's "Also decide": when the flow posts, by an outbox event, or in a daily run). Recommended: neither of the two. A posting writes a `TransactionPosted` row that carries the whole Transaction and that no handler reads, a withdrawal and a transfer raise no event at their request, and a dead-lettered event is silent ([known issue](../known-issues/outbox-dead-letter-silent.md)); a rule of a window needs a query in any case. A daily run would raise the alert of a withdrawal after a second person has approved it. Its cost: an approver who is quick decides before the alert exists, and no flow changes to prevent that. Alternatives: a daily run at 16:00 UTC beside the review check; the two withdrawal rules worked out inside the request, so that the alert is there before any approval; a check of one Customer on demand.
4. **Nothing from before the slice is read** (R19). Recommended: on a host with history, the first run would otherwise write an alert for every withdrawal to a bank account that was new on its day. A firm raises an alert by hand for an old fact. Alternative: the first run reads the last 365 days.
5. **An alert stops nothing and never sets a restriction** (R6; the item's "Also decide": recommended never; roadmap P1). Recommended. A rule that held a withdrawal would be the platform deciding, from two texts or a sum, that a payment may not leave, and a restriction set by a rule would stop the first payment that a link waits for. Alternative: a Tenant setting that holds a withdrawal with an open alert until the alert is closed.
6. **`PayerName` compares the payer with the name of the approved record, as KY7 compares a bank account, and a missing payer raises it** (R10). Recommended: one comparison a person can foresee, with its limits said. A regular payer with another name raises an alert each time, which a person closes with one note for several; a list of accepted payers is a later refinement. Alternative: a deposit with no payer name raises nothing, for a firm whose bank sends none.
7. **`ExpectedDeposits` adds the deposits of 365 days and compares them with a share of the expectation, and every deposit above the line raises an alert** (R11; due-diligence-records R16, "KY10 may"). Recommended: the alerts end when the firm writes a new expectation in a submission that a second person approves, which is what the alert asks for. Alternative: one alert per approved submission, after which the rule is silent until the next approval.
8. **`InAndOut` compares what came in with what is asked out over a window that ends on the request, and asks that the smaller is a share of the larger** (R12). Recommended: it catches 150,000 in and 140,000 out, and three withdrawals that add up to it, and not a small deposit beside a large withdrawal of older money. Alternative: an amount in the Tenant's reporting currency above which any withdrawal after a deposit raises the alert.
9. **The two withdrawal rules read the request, not the payout** (R12, R13). Recommended: the alert is then as early as it can be without changing a flow, and a withdrawal that is rejected leaves a fact worth a look. Alternative: the payout, which is what the bank did.
10. **`OwnerChange` is the flag of the transfer, in both directions** (R14). Recommended: the person who requested the transfer said that ownership passes, and a second person approves the transfer without being told that this is a reason to look at the record. Alternative: only a transfer out.
11. **The numbers are per band of the risk rating, and a Customer with no approved record gets those of `High`** (R30, R32; the item's "Depends on"). Recommended: the band is what every Tenant's list maps to. A Customer the firm has not rated has no claim to the wider numbers. Alternatives: numbers per rating of the list, as `reviewMonths` is; the numbers of `Medium` for a Customer with no rating.
12. **The settings are written by a SystemAdmin with the Tenant, every Tenant that exists gets the starting value, and only the people who read alerts read them** (R30, R33). Recommended: no route, no page and no permission, as for the review and the screening settings; the rules are on from the first run, since nothing old is read. An Adviser does not read the thresholds. Alternatives: a TenantAdmin writes them, which is closer to "have control over its functionality" in the supervisor's words; the Tenants that exist start with no rule.
13. **Alerts are read by a TenantAdmin only, under a permission of their own, and an Adviser may raise one and read none** (R1, R15; roadmap Q9). Recommended: the Adviser is the person who talks to the Customer, and is asked a question by the person who reads the alert. The Adviser is also the person who notices things, so the write is open to them. Alternative: an Adviser reads the alerts of their own Customers, which puts the firm's doubts in front of the person most likely to pass them on.
14. **One person closes an alert, with one of two outcomes and a note, for up to 50 alerts of one Customer at once, and a closing is final** (R21, R24; the item's "closes it with a note"). Recommended: most alerts are explained, and two people for each would double the work for the decision with the least effect; nothing was held, so a closing lets nothing through. Alternatives: `Explained` proposed by one person and confirmed by another, as "not a match" is; a third outcome that names a suspicion, which would tell every reader of alerts.
15. **`Unexplained` raises a review reason of a new kind, read with the alert permission; `Explained` raises nothing** (R23; due-diligence-review R17, "an alert (KY10)"). Recommended: the supervisor names an alert "that is not a false positive" as a trigger of a review, so the reason is raised when a person says so, not when the rule fires. One person may close that reason with a no-update decision, as any reason but a match. Alternative: every alert raises a reason when it is raised, and the list of reasons fills with what a person will close as explained.
16. **A suspicion record is a resource of its own, with a permission of its own, and needs no alert** (R25, R28; roadmap Q9). Recommended: the law limits who may know of a report more narrowly than anything else on the platform, and a suspicion may come from outside any rule. Alternative: an outcome and three more fields on an alert.
17. **`Reported` with a day and a reference, or `NotReported` with a note; one person decides; a decided record does not change** (R26; the item's "the date and the reference the firm types in"). Recommended: the decision is that of the person the firm's programme names, and a second reader is a second person who knows. Alternative: `NotReported` confirmed by a second holder of the permission.
18. **The platform counts no working days, sends nothing and holds no copy of a report** (R26, R29, §2). Recommended: it has no calendar of holidays, the report goes to a system of the Police, and a copy on the platform would be the content of a report in a second place. Alternative: a day "report by" worked out with weekends only, which is wrong in a week with a public holiday.
19. **A suspicion record changes nothing that another caller reads, and its reads are not recorded** (R27, R28). Recommended for the first; for the second, the permission is what keeps the readers few, and every TenantAdmin holds it today. Alternative: each read of a record writes who read it and when, as a read of a document number does (due-diligence-evidence R34), for a firm that wants to show its supervisor who looked.
20. **The account activity is a read for the staff who read the Customer** (R35; due-diligence-review, "the review of account activity"). Recommended: a person who reviews a record needs the deposits beside the expectation, and every figure is a sum of what that person may read already. Alternative: no such read, and the detail of an `ExpectedDeposits` alert is the only place the two meet.
21. **Nothing on the Customer item, and nothing for a Customer** (R37; roadmap P8, Q13). Recommended. Its cost: a TenantAdmin finds the alerts of a Customer through the list with a filter, not on the Customers list. Alternative: a count of open alerts on the item for a caller who holds the permission.
22. **An amount is folded at the stored rate of its own day, and what cannot be folded is left out** (§4.3). Recommended: the fold of the performance of a Customer, with its age limit. Its cost: on a day with no rate a sum is too small, and the detail says `complete` `false`. Alternative: each rule looks at one currency only, which a Customer passes by paying into an account of another currency.
23. **The detail of an alert is one JSON text; the settings and the state of the check are tables of their own** (§6). Recommended: five rules keep five shapes that are written once and read back whole, and a run every 15 minutes must not change the row version of a Tenant. Alternative: a column per value of a detail, with a CHECK per rule, as the review reasons have.
24. **The seeds** (§9.1; roadmap P12). Recommended: the rich seed shows an alert of a rule, alerts by hand in each state, a record that is due for one and a suspicion record, and moves `checkedThrough` past its own facts; no fixture of another slice changes. Alternative: no seeded suspicion record on a host that others may see.
25. **No page in this slice, and a portal spec next** (§9). Recommended, as every server slice before. Its cost is in §9: alerts are written from the first run and are closed over the API only until the pages land.
26. **The names** (§5, §8). Recommended: "alert", "monitoring rule", "monitoring check", "suspicion record"; the rules of §4.3; the outcomes `Explained` and `Unexplained`; `Reported` and `NotReported`; `monitoring`, `checkedThrough`, `account-activity`; the routes `/monitoring-alerts` and `/suspicion-records`; the permissions `monitoring-alerts.manage` and `suspicion-records.manage`; the job `account-monitoring`; the file `account-monitoring.md`, which is not a `due-diligence-` file because an alert is not part of a record. The law's words are "account monitoring", "suspicious activity" and "suspicious activity report"; this spec says "suspicion record" so that nobody reads it as the report.

Four glossary terms are new, accepted with this spec, in [glossary.md](../glossary.md): **Alert (of account monitoring)**, **Monitoring rule**, **Monitoring check** and **Suspicion record**.

### Found while writing

- **The operator of the platform can read its database.** No route gives a SystemAdmin an alert or a suspicion record, and the operator holds the tables and their backups. For a personal detail the Privacy Act treats what a provider holds for a firm as held by the firm (its section 11, as due-diligence-identity-checks read it). Section 46 of the Act has no such words: it lists who may be told that a report exists. The supervisor's guidance names software for "suspicious transaction reporting, and/or record keeping" as something firms use, and asks that its use is in the firm's programme. Whether a firm may keep `Reported`, a day and a reference here is a question for the firm and its lawyer. A firm that decides against it keeps its suspicions elsewhere and uses the alerts alone: no rule of this spec asks for a suspicion record.
- **The roadmap named five documents for this item, and the spec changes more.** Its §10 listed deposit-matching, withdrawals, in-kind-transfers, outbox and adviser-portal. The outbox does not change (point 3), and the review spec, the records spec, tenants, customers and the reference docs do (§13); the row of §10 names them since the acceptance.
- **An approver may be quicker than the check.** A withdrawal that is requested at 10:02 and approved at 10:05 has no alert until 10:15. The second person decides as today, on what the withdrawal item shows (point 3).
- **The first rule needs a bank that names the payer.** The feed's payer name is optional and cut to 140 characters (deposit-matching R10). A bank that sends none makes every deposit an alert, and a firm then takes the rule off its list.
- **A payer name is what the paying bank printed.** "NGATA C" holds "Ngata". "C NGATA-RIVERS" holds it too. "CASEY N" does not, and neither does a former name: each is an alert that a person closes. The rule is a line for a person, not a check of an account holder, as the comparison of KY7 is.
- **`ExpectedDeposits` counts money only.** Securities that arrive by an in-kind transfer or a migration entry have a cost and no payment, and are not in the sum. A Customer who brings a portfolio and pays in little is under the line.
- **A deposit that is undone and matched again is a new deposit.** The second Transaction has another id, so it may raise an alert that a person closed for the first.
- **A reader of alerts reads the band.** The item carries it, and the numbers of a detail give it away in any case. Every TenantAdmin holds `due-diligence.approve` today; a role that read alerts without it (KY15) would read the band of a rating and not its name. The compliance role holds both permissions, as one set, so the case does not arise ([compliance-role.md](compliance-role.md) R8; accepted 2026-12-17, landed 2026-12-17).
- **A person who closes a `MonitoringAlert` reason must read it.** A holder of `due-diligence.approve` without `monitoring-alerts.manage` cannot name such a reason in a no-update decision, and an approval closes it unseen, as it closes a match for a submitter who cannot read it (due-diligence-review, "Found while writing"). No role is in that place today.
- **An alert that is not explained raises no reason for a Customer with no approved record.** Three rules run for such a Customer, and a closing as `Unexplained` is then a note and nothing more. The Customers list shows them as `None` or `InPreparation`.
- **A suspicion about a payer is filed under the Customer.** The duty covers a person who pays in through the firm. The platform knows that person as a name and four characters, so the record hangs on the Customer whose account was paid, and the grounds say who is meant.
- **A restriction that follows a suspicion is visible.** Staff read the mark `restricted`, and an Adviser may ask why. The reason is read with `customers.restrict` only, and the person who words it should not write a suspicion there (due-diligence-decision R38).
- **`InAndOut` does not see a detour.** Money that comes in, is used to buy, is sold and leaves is two fills between the deposit and the withdrawal; the rule adds the deposit and the withdrawal all the same, since it reads no order. Money that leaves as securities is not seen at all.
- **The window of `InAndOut` is by the value date of a deposit and the day of a request.** A deposit that is matched by hand a week late, with an old value date, may fall outside the window of a withdrawal that was requested after it was posted.
- **The link by first payment is now in front of a second person.** A first deposit from another payer raises `PayerName` with `firstPaymentLinkOpen`. The Adviser who should complete the link does not read the alert; the TenantAdmin who reads it tells them. Nothing holds the deposit, as due-diligence-identity-checks decided.
- **Enhanced monitoring is a band.** Regulation 12AB names "enhanced monitoring of a business relationship" as a further measure. On the platform a Customer rated in the band `High` has the strict numbers, and a firm that wants more for one Customer has no setting per Customer.
- **The check reads every Tenant every 15 minutes.** Each run is three queries by a time for each Tenant, and more only for the Customers that have a new fact. A host with many Tenants may want a longer interval, which is one cron.
- **Every time is UTC.** The day of a request and the day of a verification are UTC days, so a bank account verified at 23:30 UTC and used at 00:10 is "one day before".

### Found while building

- **A Tenant with no row of the check.** The script gives every Tenant that exists its `checkedThrough`; a Tenant created later has no row, and the check reads it as checked through the time the Tenant was created and writes the row at the end of its first complete run. So R19 holds on every path that creates a Tenant, also the test hosts and the seeds, with no write at the creation. The settings are an owned type of `Tenant` in their own table: a Tenant made through the Domain factory gets the row with the starting value, and the tenant query filter of the database context leaves owned types to their owner.
- **"The sum this deposit leaves" (R11).** The deposits added for a deposit are those posted up to it (by its id), with a value date in the window. Without that, a deposit read again in the hour of overlap took in deposits posted after it on the same value date, and a deposit that was under the line at its first read raised an alert at its second. In the same way, `InAndOut` (R12) adds the withdrawals of the window that were asked for before the one it is about.
- **Amounts in a detail** have the decimal places of their currency (`5000.00`, not the `5000.0000` the ledger stores); the expected amount is the amount as the record reads it.
- **Messages the rules do not spell out:** `Note is required and must be at most 2000 characters.` (an alert by hand and a closing); `Outcome must be Explained or Unexplained.`; `Status must name one or more of Open and Closed, comma-separated.` and `Rule must name one or more of PayerName, ExpectedDeposits, InAndOut, NewPayee, OwnerChange and RaisedByPerson, comma-separated.` (the list of alerts); `Status must name one or more of Open, Reported and NotReported, comma-separated.` (the list of records); on a suspicion record `FormedOn must be a day from 1900-01-01 to the day after the current day.`, `Grounds is required and must be at most 4000 characters.`, `Alerts must name at most 50 alerts of the customer, without a repeat.`, `Decision must be Reported or NotReported.`, `ReportedOn must be a day from the day the suspicion was formed to the day after the current day for Reported, and null for NotReported.`, `Reference must be 1 to 100 characters for Reported, and null for NotReported.`, `Note must be 1 to 4000 characters, and is required for NotReported.` and `RowVersion is required.`
- **The order of the refusals:** of an alert by hand, the body (`errors.Note`, a field no rule names), then the Customer in scope (404), then `errors.AccountId`; of a closing, the body (`errors.Alerts` for a count or a repeat, `errors.Outcome`, `errors.Note`), then the alerts in the database (`errors.Alerts`); of a record, the body, the Customer (404), then the alerts of that Customer; of a decision, the body (`errors.Decision`, `errors.RowVersion`), the record (404), the row version (409), then the status and the fields of R26 in that order.
- **The staff read of the record** gains a third flag beside the screening and the rating, whether the caller reads alerts, so that `review.reasons` names `MonitoringAlert` for a holder of `monitoring-alerts.manage` (R36); the review reads that go through `ReviewReasonAccess` needed no change.
- **The tenant item** leaves `monitoring` out with a property that is not written when it is empty, rather than a second type of item. A write of the settings changes the row version of the Tenant, as any write of the Tenant does; the check changes neither the Tenant nor its row version.
- **The seeds:** at the scale of the functional tests every Custodial Customer of the rich seed has another part of the seed (a change, a restriction, the enhanced level), so the alerts by hand go to Customers with no other part first and then to those, never to the restricted one or to one the review makes due. The step is the last of the seed, so that `checkedThrough` is the time it ends. The alert of the rule `NewPayee` is on the first seeded withdrawal whose bank account was verified.
- **The functional host keeps the real clock:** a test of the check runs it with a time it chooses, and the facts carry the time they were written.
- **The commits differ from §12 in four places:** the mapping of each table landed with the behaviour that first reads it, not with the script; the service of the check landed with `OwnerChange` (behaviour 4) and each rule after it added its part; the tests that an alert stops nothing and that no text reaches a log (behaviour 13) were one commit, since they passed from the start; and a new approval with a higher expectation is a real second submission, written, submitted and approved over the routes.
- **Earlier tests that changed with the rules they test:** the schema test of script `0087` takes kind 8 as out of range, since 7 is now `MonitoringAlert`; the message of the filter `kind` of `GET /review-reasons` names the eighth kind; the unit test of `ReviewReasonAccess` that read every kind with two permissions needs the third; the tests of the check and of `OwnerChange` run `OwnerChange` alone once `PayerName` landed, since the fake bank feed's default payer does not hold the name of the approval fixture's Customer. The integration tests that delete their Tenants delete the Tenant's monitoring settings and check state first, as they delete its risk ratings.
- **The privacy tests of R40 passed from the start:** the new commands print ids, alerts and the outcome or the decision only, and the job logs ids and counts. They were seen to fail once against an alert by hand whose command printed its note.

Still open, not this slice:

- The settings of a Tenant in the Back Office: [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) (accepted and landed 2026-12-18)
- More rules: a single large amount, a payer that pays several Customers, an account that wakes, securities that come in and leave, a sale that is withdrawn at once
- A list of payers that a firm has accepted for a Customer
- A rule worked out inside a request, before a second person approves (point 3)
- A hold of a withdrawal or of a receipt while an alert is open, and a transaction limit (point 5)
- Numbers per Customer, for enhanced monitoring of one relationship
- A second person for closing an alert and for `NotReported` (points 14, 17)
- A record of each read of a suspicion record (point 19)
- A day by which a report is due, which needs a calendar of working days (point 18)
- The alerts of a Customer in the file, and counts of alerts and of closings in the register (KY11). Its spec: [due-diligence-file-and-register.md](due-diligence-file-and-register.md) (accepted 2026-12-16, landed 2026-12-17).
- A compliance role that reads alerts and suspicion records without being a TenantAdmin (KY15). Specified: [compliance-role.md](compliance-role.md) (accepted 2026-12-17, landed 2026-12-17)
- Monitoring settings written by a TenantAdmin (point 12)
- A check of one Customer on demand, a stored run, and a check of old facts (points 3, 4)
- A count of open alerts on the Customer item for those who may read them (point 21)
- A notice to the person who has work to do
- A prescribed transaction report, once the supervisor's wire transfer guidance is published and read
- The end of retention (KY16). The keep-until day is shown since [due-diligence-file-and-register.md](due-diligence-file-and-register.md) (accepted 2026-12-16, landed 2026-12-17)
- A time zone of a Tenant: every day of this spec is a UTC day

---

## 12. Suggested commits

The repository should build after each commit. Agents split each line into red then green.

1. The script `0090_account_monitoring.sql` and the mapping of its tables and columns.
2. The monitoring settings of a Tenant: the starting value, the tenant writes and reads, and who reads the field.
3. An alert by hand; the list of alerts and one alert; who reads them.
4. The monitoring check with `checkedThrough`, and the rule `OwnerChange`.
5. The rule `NewPayee`, with the numbers of a band and of a Customer with no approved record.
6. The rule `PayerName`.
7. The rule `ExpectedDeposits`, with the fold.
8. The rule `InAndOut`.
9. Closing: one alert and several, the two outcomes; the review reason of the kind `MonitoringAlert`, who reads it, and how it is closed.
10. A suspicion record: open, decide, the reads; `suspicionRecords` on an alert.
11. The account activity of a Customer.
12. The job `account-monitoring` on the queue `due-diligence`.
13. An alert stops nothing; the reads of a Customer and of an Adviser, unchanged; nothing of a text in a log, an event or another item.
14. The rich seed, with the top-up run. Then the landing: the docs of §13.

---

## 13. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-12-16), and the rows marked "with the code" when it landed (2026-12-16). Each changed rule says that it is accepted and landed.

| Doc | Change |
| --- | --- |
| [kyc-roadmap.md](../roadmaps/kyc-roadmap.md) | §9 row 10 and KY10: its spec and what it decided. §8: Q17 is written as rules, and Q9 gains the rule ids for an alert and a suspicion record. §10: the documents the item touches. §11: what was read again of S1, S3, S18 and S19, and the outsourcing guidance. With the code: §1.1 and §3, what the platform holds and does |
| [due-diligence-review.md](due-diligence-review.md) | R4, R17 and §4.3: an eighth kind, `MonitoringAlert`, written by the closing of an alert. R25, R38: who reads it and who names it in a no-update decision. R34 to R36, R39: the kind in the reads and the filter. §5, §6: the enum and the column. §2 "Out" and "Still open": an alert has its spec. History row |
| [due-diligence-records.md](due-diligence-records.md) | R16: a rule of account monitoring compares the deposits of 365 days with `expectedDeposits`. R20: the kind `MonitoringAlert` in `review.reasons`. No rule of the record changes. History row |
| [due-diligence-decision.md](due-diligence-decision.md) | R20, R23: the band an approval kept gives the numbers of the monitoring rules. R30: an alert sets no restriction. No rule changes. History row |
| [due-diligence-identity-checks.md](due-diligence-identity-checks.md) | R30 and "Still open": a first deposit from another payer raises an alert that says the link is open; a limit while a link is open is not taken up. No rule changes. A new section, History |
| [due-diligence-enhanced.md](due-diligence-enhanced.md), [due-diligence-screening.md](due-diligence-screening.md), [due-diligence-entities.md](due-diligence-entities.md), [due-diligence-evidence.md](due-diligence-evidence.md) | None. Checked at acceptance (2026-12-16): no rule reads a hit, a level or a document; the name of an entity and of a trustee is read through the comparison of KY7 |
| [deposit-matching.md](deposit-matching.md) | R11, R32: the payer name and the value date of a deposit are read by two monitoring rules; a deposit is posted as before. No rule changes. History row |
| [withdrawals.md](withdrawals.md) | R12, R18: the day a nominated bank account was verified and the request of a withdrawal are read by two monitoring rules; nothing is refused. No rule changes. History row |
| [in-kind-transfers.md](in-kind-transfers.md) | R21: `changesBeneficialOwner` is read by a monitoring rule; it is still not acted on by the transfer. History row |
| [customers.md](customers.md) | "What belongs to a Customer besides the person": the alerts and the suspicion records, and that no field of a Customer changes. History row |
| [tenants.md](tenants.md) | A new rule, R29, for `monitoring`, with who reads it, and the item of §8.1. History row |
| [outbox.md](outbox.md) | None: no event is raised and none is read (point 3) |
| [architecture.md](../architecture.md) | §10: the job `account-monitoring` on the queue `due-diligence`. Change log |
| [api-design.md](../api-design.md) | §3.1: the two permissions. §6: two new resources and the Customers row. §7.3: `monitoring` on the Tenant. §7.4: the routes, the items, the cases. Change log. No code |
| [domain-model.md](../domain-model.md) | A new section §8.39: the alert, the rules, the suspicion record, the settings of a Tenant. §8.36 points to it for the new kind. §4.1: the settings. §7: the line on KYC. Change log |
| [database-design.md](../database-design.md) | §9: the script, not written yet. A new section §11.34 for the tables and the column. Change log |
| [glossary.md](../glossary.md) | The four terms: accepted. "Review reason": the eighth kind. "Deposit", "Bank receipt detail", "Nominated bank account", "Risk rating", "Restriction (of a Customer)", "Link (of an electronic verification)": one clause each. "Indicator", "Hit": the alert has its entry |
| [known-issues/request-log-prints-record-requests.md](../known-issues/request-log-prints-record-requests.md) | "Why it matters now": the commands of this slice |
| [known-issues/four-eyes-rule-separates-accounts.md](../known-issues/four-eyes-rule-separates-accounts.md) | None: a closing and a decision on a suspicion record are not under the rule |
| [adviser-portal-due-diligence.md](../adviser-portal/adviser-portal-due-diligence.md) | "Still open": the pages of account monitoring are a portal spec of their own. No rule changes |
| [customer-portal-due-diligence.md](../customer-portal/customer-portal-due-diligence.md) | None: no read of a Customer changes (R37) |
| [bff-adviser-portal.md](bff-adviser-portal.md), [bff-customer-portal.md](bff-customer-portal.md) | The route tables: the account activity under the prefix `/users`, with "no page calls it yet"; for the Customer Portal, that `webapi` answers 403. No allow-list change until the portal spec |
| [rich-demo-seed.md](rich-demo-seed.md), [rich-seed-outside-development.md](rich-seed-outside-development.md) | With the code. rich-demo-seed: a rule for the alerts and the suspicion record, R4 for the top-up run, §9 for the coverage. The other: one line |
| [demo-tenant-seed.md](demo-tenant-seed.md), [smoke-test.md](../smoke-test.md), [simulator.md](simulator.md) | None |
| [adr/0013-roles-authorization-single-user-table.md](../adr/0013-roles-authorization-single-user-table.md), [adr/0017-background-worker.md](../adr/0017-background-worker.md) | None: the table of permissions is in api-design, and the job is in architecture |
| [function-plan.md](../function-plan.md) | §7, the row "KYC / AML": the spec is accepted and not built. With the code: §3 and §7, what is built |
| [features/README.md](README.md), [README.md](../README.md), [index.md](../index.md) | Status: KY10 accepted. "Current work" of the README names this spec as open |

---

## 14. Where the code and its tests are

| Part | Code | Tests |
| --- | --- | --- |
| Tables and mapping (§6) | `database/schema/0090_account_monitoring.sql`; `src/Infrastructure/Data/Configurations/AccountMonitoringConfiguration.cs`, `TenantConfiguration.cs`, `DueDiligenceReviewConfiguration.cs`; `src/Infrastructure/Data/ApplicationDbContext.cs` | integration `AppliedSchema/AccountMonitoringSchemaTests.cs`, `AppliedSchema/TenantCompositeKeysSchemaTests.cs`, `AppliedSchema/DueDiligenceReviewSchemaTests.cs` |
| The settings of a Tenant and the permissions (R1, R30 to R33) | `src/Domain/AccountMonitoring/MonitoringSettings.cs`; `src/Domain/Entities/Tenant.cs`, `TenantMonitoringSettings.cs`; `src/Application/Tenants/MonitoringSettingsRule.cs`, `TenantDto.cs`, `CreateTenant.cs`, `UpdateTenant.cs`, the three tenant reads; `src/Application/Common/Security/Policies.cs`, `RolePermissions.cs`; `src/Web/DependencyInjection.cs` | unit `Entities/TenantMonitoringSettingsTests.cs`, `Common/Security/RolePermissionsTests.cs`; functional `Tenants/TenantMonitoringSettingsTests.cs` |
| An alert, by hand, and its reads (R4, R9, R15, R34) | `src/Domain/Entities/MonitoringAlert.cs`; `src/Domain/Enums/MonitoringRule.cs`, `MonitoringAlertStatus.cs`, `AlertOutcome.cs`, `AlertSubjectKind.cs`; `src/Application/AccountMonitoring/RaiseMonitoringAlert.cs`, `GetMonitoringAlerts.cs`, `MonitoringAlertDto.cs`, `MonitoringAlertView.cs`; `src/Web/Endpoints/MonitoringAlerts.cs` | unit `AccountMonitoring/MonitoringAlertTests.cs`, `RaiseMonitoringAlertValidatorTests.cs`; functional `AccountMonitoring/RaiseMonitoringAlertTests.cs`, `MonitoringAlertReadsTests.cs` (with `MonitoringHttp.cs`) |
| The check and the five rules (R5, R8, R10 to R14, R16, R17, R19, R20, R32, §4.3) | `src/Domain/AccountMonitoring/MonitoringRules.cs`; `src/Domain/Entities/MonitoringCheckState.cs`; `src/Application/AccountMonitoring/MonitoringChecks.cs` | unit `AccountMonitoring/MonitoringRulesTests.cs`; functional `AccountMonitoring/MonitoringCheckTests.cs`, `OwnerChangeRuleTests.cs`, `PayerNameRuleTests.cs`, `ExpectedDepositsRuleTests.cs`, `WithdrawalRulesTests.cs` (with `MonitoringDb.cs`, `MonitoringFacts.cs`) |
| Closing, and the review reason `MonitoringAlert` (R21 to R24, R36) | `src/Domain/Entities/MonitoringAlert.cs`, `DueDiligenceReviewReason.cs`; `src/Domain/Enums/ReviewReasonKind.cs`; `src/Application/AccountMonitoring/CloseMonitoringAlerts.cs`; `src/Application/DueDiligence/ReviewReasonAccess.cs`, `ReviewReasonView.cs`, `ReviewReader.cs`, `ReviewDto.cs`, `DueDiligenceReader.cs`, `GetCustomerDueDiligence.cs`, `GetReviewReasons.cs` | unit `AccountMonitoring/MonitoringAlertTests.cs`, `DueDiligence/DueDiligenceReviewReasonTests.cs`, `CloseMonitoringAlertsValidatorTests.cs`, `DueDiligence/ReviewReasonAccessTests.cs`; functional `AccountMonitoring/CloseMonitoringAlertsTests.cs` |
| Suspicion records (R25 to R29) | `src/Domain/Entities/SuspicionRecord.cs`; `src/Domain/Enums/SuspicionStatus.cs`; `src/Domain/AccountMonitoring/SuspicionRecordRefusal.cs`; `src/Application/AccountMonitoring/SuspicionRecords.cs`, `SuspicionRecordDto.cs`; `src/Web/Endpoints/SuspicionRecords.cs` | unit `AccountMonitoring/SuspicionRecordTests.cs`, `SuspicionRecordValidatorTests.cs`; functional `AccountMonitoring/SuspicionRecordTests.cs` |
| The account activity (R35) | `src/Application/AccountMonitoring/GetCustomerAccountActivity.cs`; `src/Web/Endpoints/MonitoringAlerts.cs` (`AccountActivity`) | functional `AccountMonitoring/AccountActivityTests.cs` |
| The job (R18) | `src/Application/AccountMonitoring/RunMonitoringChecks.cs`; `src/Infrastructure/AccountMonitoring/AccountMonitoringJob.cs`; `src/Infrastructure/DependencyInjection.cs`; `src/Worker/Program.cs` | functional `AccountMonitoring/MonitoringJobTests.cs`; integration `AppliedSchema/AccountMonitoringJobTests.cs` |
| Stops nothing, the Customer's reads and privacy (R6, R37, R38, R40) | the `ToString()` of the command classes | functional `AccountMonitoring/MonitoringStopsNothingTests.cs`, `MonitoringPrivacyTests.cs` |
| Seeds (§9.1) | `src/Infrastructure/Data/RichSeeding/RichSeedDueDiligence.AccountMonitoring.cs`, `RichSeedDueDiligence.cs`, `RichSeed.cs` | unit `RichSeeding/RichSeedDueDiligencePlanTests.cs`; functional `RichSeed/RichSeedDueDiligenceChecks.cs` in `RichSeedWholeRunTests.cs` |

---

## 15. History

What changed in this file after it landed. The text of each change is in git (`git log -p -- docs/features/account-monitoring.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-12-16 | [due-diligence-file-and-register.md](due-diligence-file-and-register.md) | R38, R39: a due diligence file prints the alerts of a Customer and their closings, and the register counts alerts; a suspicion record is in neither. R41, §2 "Out" and "Still open": the keep-until day, and the file and the register have their spec. No rule of an alert or a suspicion record changed. Accepted, not landed |
| 2026-12-17 | [due-diligence-file-and-register.md](due-diligence-file-and-register.md) | The rows of 2026-12-16 above landed as written. No rule changed |
| 2026-12-17 | [compliance-role.md](compliance-role.md) | R1, R2, R28: a holder of each permission where the spec says a TenantAdmin; `due-diligence.manage` on the alert by hand and the account activity; the readers of a suspicion record in a Tenant that reserves compliance. §2 "Out", "Found while writing" and "Still open". No rule of an alert or a suspicion record changed. Accepted, not landed |
| 2026-12-17 | [compliance-role.md](compliance-role.md) | The row above landed as written. No rule changed |
| 2026-12-17 | [due-diligence-reliance.md](due-diligence-reliance.md) | R39: a reliance file holds no alert and no suspicion record. No rule changed. Accepted, not landed |
| 2026-12-17 | [due-diligence-reliance.md](due-diligence-reliance.md) | The row above landed as written. No rule changed |
| 2026-12-18 | [adviser-portal-account-monitoring.md](../adviser-portal/adviser-portal-account-monitoring.md) | §8: the prefixes are added by that file. §9: the staff pages are that file. Accepted, not landed |
| 2026-12-18 | [adviser-portal-account-monitoring.md](../adviser-portal/adviser-portal-account-monitoring.md) | The staff pages landed. §9: the bullets of the pages until then are a paragraph of what the pages do now. No rule changed |
| 2026-12-18 | [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) | §9 and "Still open": the settings of a Tenant in the Back Office are that file. No rule changed. Accepted, not landed |
| 2026-12-18 | [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) | The row above landed as written. No rule changed |
| 2026-12-25 | [managed-funds.md](managed-funds.md) | R16, R17: the rules and the check read the facts of the Custodial accounts of Customers; a fund account is in neither. Accepted and landed |
| 2026-12-26 | [fund-dealing.md](fund-dealing.md) | R16: a note, no rule reads a dealing instruction. No rule changed. Accepted, landed 2026-12-26 |
| 2026-12-26 | [fund-charges.md](fund-charges.md) | R16: a note, no rule reads a fund charge. No rule changed. Accepted, landed 2026-12-26 |
| 2026-12-27 | [fund-pricing-errors.md](fund-pricing-errors.md) | R16: a note, no rule reads a compensation. No rule changed. Accepted, landed 2026-12-27 |
