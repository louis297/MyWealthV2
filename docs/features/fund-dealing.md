---
title: "Fund dealing: applications and redemptions"
status: accepted
language: en
owner: ""
created: 2026-12-25
last_updated: 2027-01-02
related:
  - ../roadmaps/managed-fund-roadmap.md
  - ../roadmaps/custodial-roadmap.md
  - ../adr/0013-roles-authorization-single-user-table.md
  - ../adr/0021-outside-parties-behind-ports.md
  - ../adr/0022-derived-cost-restated-in-place.md
  - ../adr/0023-accounts-of-a-managed-fund.md
  - ../function-plan.md
  - managed-funds.md
  - fund-valuation.md
  - fund-units.md
  - fund-charges.md
  - accounts.md
  - account-closure.md
  - orders.md
  - trade-settlement.md
  - withdrawals.md
  - bank-returns.md
  - deposit-matching.md
  - bank-reconciliation.md
  - client-money-accounts.md
  - outside-date-booking.md
  - period-close.md
  - valuation-run.md
  - posting.md
  - holdings.md
  - transaction-source.md
  - portfolios.md
  - rebalances.md
  - due-diligence-decision.md
  - account-monitoring.md
  - compliance-role.md
  - reports.md
  - trade-confirmation.md
  - advice-document.md
  - customer-statement.md
  - account-performance.md
  - tax-year-events.md
  - funds-under-management-report.md
  - simulator.md
  - outbox.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../glossary.md
  - fund-pricing-errors.md
  - fund-tax.md
  - fund-tax-statements.md
  - fund-update.md
  - fund-limits.md
---

# Fund dealing: applications and redemptions

Item **MF4** of [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md), step 4 of its §9: "applications and redemptions". It writes the roadmap's **Q5** and **Q9** as rules and the points of the item's "Also decide", and it answers what the three specs before it left to it: [managed-funds.md](managed-funds.md) (MF1) R2, R20 and R22, [fund-valuation.md](fund-valuation.md) (MF2) R30, and [fund-units.md](fund-units.md) (MF3) R48. All three are accepted (2026-12-25) and landed.

After MF3 a managed fund has a unit, a price for each pricing day and a unit register. The register is empty: nothing issues a unit, so nobody can come in or go out.

This slice adds the two instructions that do. An **application** asks for units of a fund for an amount of money from a Customer's Custodial account. A **redemption** asks for units of that account to be cancelled against money. An Adviser or a TenantAdmin enters each for a Customer. Each waits for the unit price of its pricing day, which is not known when it is entered. When that price is published the platform **deals**: it issues or cancels the units on the register and in the Customer's account, at that price. The money then moves between the client money account and the fund bank account, as one payment per fund, pricing day and direction. The Customer gets a confirmation of each deal as a document.

It is the first flow that moves money between a Customer and something that is not the Customer's, the first writer of a register line, and the first payment out of a fund.

New: the tables `DealingInstructions` and `DealingSettlements`, a detail of a Transaction, and columns on eight tables (one script); two types of Transaction and two kinds of its source; a dealing step in the valuation run; two kinds of line of a fund valuation; one hold reason of a unit price; one kind of outgoing payment, one match method and one unmatched reason of a statement line; one item kind of a bank reconciliation; two permissions; one domain event; one catalog report made by that event; the routes of §8; one change to the simulator; seven glossary terms. No port, job, queue, AppHost resource or setting of a host. No change to a portal, a BFF allow-list or a seed.

**Status is `accepted` (2026-12-26), landed 2026-12-26.** It is a build contract. Where the code and its tests are: §13. The thirty-two points of §11 were confirmed as recommended on 2026-12-26, and with them the answers Q5 and Q9 of the roadmap. The docs listed in §12 were changed with the acceptance; the rows marked "with the code" when it landed. What building it found is in §11, "Found while building".

Nothing in this spec says that the platform's dealing is the way a registered scheme issues and redeems, that its document is the confirmation the Regulations ask for, that money it reserves is held on trust as the Act asks, or that a firm which uses it meets the law (roadmap P9). §11 names what was read.

---

## 1. Summary

| | After MF3 | After this slice |
| --- | --- | --- |
| How a Customer comes into a fund | Not possible | An application for an amount, entered by an Adviser or a TenantAdmin for a Custodial account of the Customer (R3, R6) |
| How a Customer goes out | Not possible | A redemption of a number of units, of an amount, or of all the units (R10) |
| Who may invest | — | A Customer of the fund's Tenant, through an Open Custodial account in the fund's base currency (R8) |
| Which price an instruction gets | — | The price of the first pricing day whose cut-off is after the time it was entered. The price is not known then (R5) |
| Until when it can be cancelled | — | Until that cut-off (R11) |
| Where the money of an application is while it waits | — | In the Customer's account, reserved (R9) |
| When units are issued and cancelled | — | When the price of the pricing day is published, in the valuation run, before the fund's next day is valued (R13) |
| The units of an application | — | The amount ÷ the price, rounded down to the fund's unit decimals. The Customer pays the whole amount (R15) |
| The money of a redemption | — | The units × the price, rounded down to the currency's decimals (R16) |
| The register | Empty | A line per deal, dated on the pricing day, with its reason and its instruction (R19) |
| In the Customer's account | — | One Transaction per deal, of type `UnitIssue` or `UnitCancellation`, booked at the platform time (R20, R21) |
| How the money reaches the fund, and comes back | — | A dealing settlement: one payment between the client money account and the fund bank account per fund, pricing day and direction (R23 to R29) |
| A redemption the fund's cash cannot pay | — | Is dealt at its price; its settlement waits for cash, and the fund buys nothing until it is paid (R25) |
| The net asset value | Assets only | Also counts the money of applications dealt and not paid in, less redemptions dealt and not paid out (R32) |
| A deposit by reference to a fund account | The fund's own money | Not matched once the fund has a unit (R34) |
| Money in a fund with no unit on issue | Belongs to no holder; the next person in would own it | The price is held when an application waits for it (R33) |
| The Customer's document | — | A Unit Confirmation per deal, made by the event (R37 to R40) |
| What an Adviser reads of a fund | Nothing | The funds that can be dealt in, with their last price and their dealing settings (R43) |

The rule that distinguishes this slice: **nobody deals at a price they could know, and nobody shares a price with money that was not in the fund.** An instruction is fixed before the cut-off of its pricing day. It is dealt at the price of that day and counts in the fund from the day after.

### 1.1 Worked example

The fund is the `North Balanced Fund` of [fund-units.md](fund-units.md) §1.1: base currency NZD, unit `NBF`, launch price 1.0000, priced Monday to Friday, a price to 4 decimals and units to 4 decimals. Its dealing settings have their starting values: a cut-off at 02:00 UTC, no least application and no least holding. All figures are invented and are worked out here once; they are the numbers of the tests (roadmap P11).

The example goes on where that of fund-units stops. On Monday 2027-02-15 the register has 25 holders of 40,000.0000 units, 1,000,000.0000 units on issue. The last published price is 1.0793, of Friday 02-12. Jordan Lee is one of the 25. Morgan Tane and Riley Chen are Customers of the firm who hold no unit; each has an Open Custodial account in NZD with cash that can be withdrawn.

What is entered:

| When (UTC) | Who | Instruction | Pricing day | Why |
| --- | --- | --- | --- | --- |
| Mon 02-15 01:30 | Adviser | Application A1: 10,000.00 NZD for `Morgan custodial NZD` | Mon 02-15 | Entered before Monday's cut-off at 02:00 |
| Mon 02-15 03:10 | Adviser | Redemption R1: 12,345.6789 units of `Jordan custodial NZD` | Tue 02-16 | Monday's cut-off has passed |
| Mon 02-15 09:00 | TenantAdmin | Application A2: 5,000.00 NZD for `Riley custodial NZD` | Tue 02-16 | The same |
| Mon 02-15 09:05 | TenantAdmin | Cancels A1 | — | 400: `The cut-off of this instruction has passed, so it cannot be cancelled.` |

From 01:30 Morgan's account has 10,000.00 NZD of reserved cash, and from 03:10 Jordan's has 12,345.6789 reserved units. Nothing is posted.

What the valuation runs do. A run of day `D + 2` works through day `D` ([valuation-run.md](valuation-run.md) R4).

| Run | Day | Fund valuation, NZD | Units on issue, day before | Price | Dealing of the day |
| --- | --- | --- | --- | --- | --- |
| Wed 02-17 13:00 | Mon 02-15 | Accounts 1,081,600.00. Net asset value **1,081,600.00** | 1,000,000.0000 | **1.0816** (+0.21%) | A1: 10,000.00 ÷ 1.0816 = 9,245.56213…, **9,245.5621 units** issued to Morgan. Settlement S1, `Applications`, 10,000.00 |
| Thu 02-18 13:00 | Tue 02-16 | Accounts 1,085,031.00; applications receivable 10,000.00 (S1). Net asset value **1,095,031.00** | 1,009,245.5621 | **1.0850** (+0.31%) | R1: 12,345.6789 × 1.0850 = 13,395.0616…, **13,395.06 NZD** to Jordan. A2: 5,000.00 ÷ 1.0850 = 4,608.29493…, **4,608.2949 units** to Riley. Settlements S2, `Applications`, 5,000.00, and S3, `Redemptions`, 13,395.06 |
| Fri 02-19 13:00 | Wed 02-17 | Accounts 1,093,829.62; applications receivable 5,000.00 (S2); redemptions payable 13,395.06 (S3). Assets 1,098,829.62, liabilities 13,395.06, net asset value **1,085,434.56** | 1,001,508.1781 | **1.0838** (−0.11%) | No instruction waits |

How the rows are worked out:

- **02-15.** The price divides by the units at the end of Sunday, so Morgan's units are not in it, and neither is Morgan's money: on 02-15 it was in Morgan's account. 1,081,600.00 ÷ 1,000,000.0000 = 1.0816.
- **02-16.** Morgan's 9,245.5621 units are dated 02-15, so they are on issue at the end of 02-15: 1,009,245.5621. Morgan's 10,000.00 reached the fund's bank account on 02-17 and was booked on the fund account that day, so the stored valuation of the fund account of 02-16 does not hold it. The fund valuation of 02-16 counts it as a line of its own (R32). 1,095,031.00 ÷ 1,009,245.5621 = 1.08499957, a price of 1.0850. Without the line the price would be 1.0751, and Morgan would have taken a share of the others' assets with money the fund did not count.
- **02-17.** The units at the end of 02-16: 1,009,245.5621 + 4,608.2949 − 12,345.6789 = 1,001,508.1781. The 10,000.00 of S1 is in the cash of the fund account now, so S1 has no line. S2 and S3 were paid on 02-18, so both have a line. 1,085,434.56 ÷ 1,001,508.1781 = 1.0837999966, a price of 1.0838.

What the money does:

| When (UTC) | What | After it |
| --- | --- | --- |
| Wed 02-17 13:00 | The run deals A1 | Morgan's account: a `UnitIssue` of −10,000.00 NZD and +9,245.5621 `NBF`, booked at 13:00 on 02-17. The reservation is gone. A register line `Issue` dated 02-15. S1 is `AwaitingPayment`, with an outgoing payment of 10,000.00 from the client money account to the fund bank account, reference `DS-5D0C1B7E3A52` |
| Wed 02-17 13:05 | The bank job sends the payment; the bank pays | A debit line on the client money account, matched to S1. A credit line on the fund bank account with the reference, matched to S1: a `TransferIn` of 10,000.00 on the fund account. S1 is `Completed` |
| Wed 02-17 13:10 | The outbox delivers the event of A1 | A Unit Confirmation for Morgan Tane, as a stored PDF |
| Thu 02-18 13:00 | The run deals R1 and A2 | Jordan's account: a `UnitCancellation` of −12,345.6789 `NBF` and +13,395.06 NZD. The 13,395.06 is unsettled cash: it cannot be withdrawn yet. Jordan holds 27,654.3211 units. The fund account has 21,300.00 NZD that can be paid out, so S3 is `AwaitingPayment` with a payment from the fund bank account to the client money account, and 13,395.06 is reserved on the fund account |
| Thu 02-18 13:05 | The bank job sends both payments; the bank pays | S2 as S1. S3: a debit line on the fund bank account, matched, a `TransferOut` of 13,395.06 on the fund account; a credit line on the client money account with the reference, matched. S3 is `Completed`, and Jordan's 13,395.06 can be withdrawn |

Had Jordan asked for an amount: a redemption of 5,000.00 NZD at 1.0838 cancels 5,000.00 ÷ 1.0838 = 4,613.39730…, rounded up, 4,613.3974 units, and pays 5,000.00.

Who reads what, on Thursday 02-18 at 14:00:

| Who asks | Route | Answer |
| --- | --- | --- |
| Adviser of Morgan Tane | `GET /dealing-instructions?accountId=…` | A1, `Dealt`: 10,000.00 NZD, 9,245.5621 units at 1.0816, pricing day 02-15, with its confirmation |
| Morgan Tane | `GET /dealing-instructions/{id}` of A1 | The same item. An instruction of another Customer → 404 |
| Adviser | `GET /dealing-funds` | `North Balanced Fund`: `NBF`, the last price 1.0850 of 02-16, the next cut-off Fri 02-19 02:00 for the pricing day 02-19 |
| Adviser | `GET /managed-funds/{id}`, `…/dealing-settlements` | 403 |
| TenantAdmin | `GET /managed-funds/{id}/dealing-settlements` | S3, S2 and S1, all `Completed` |
| TenantAdmin | `GET /managed-funds/{id}/unit-register/lines` | Three lines: `Issue` 02-15, `Cancellation` 02-16 and `Issue` 02-16, each with its reason and its instruction |
| ComplianceOfficer | The reads of this slice | 200. Every write → 403 |
| TenantAdmin of another Tenant | Any of them | 404 |

What the example shows:

- **The price of an instruction is not known when it is entered.** A1 is entered on Monday before 02:00 and gets Monday's price, which rests on closes that came later that day and is worked out on Wednesday.
- **An instruction counts from the day after its pricing day.** Its units are on issue at the end of that day, and its money is in the next day's net asset value, whether the bank has moved it or not.
- **A rounding never costs the others.** Morgan pays 10,000.00 for units worth 9,999.99997 at the price. Jordan gets 13,395.06 for units worth 13,395.0616.
- **The Customer's account is continuous.** Morgan has cash until the deal and units from it. Jordan has units until the deal and cash from it, in one entry.
- **Money moves once per fund, day and direction**, and each bank account explains it by one line.

---

## 2. Scope

**In**

- Domain: `DealingInstruction` and its rules; `DealingSettlement`; the dealing fields of `UnitPricingSettings`; the reason and the source of a `UnitRegisterLine`; `ManagedFund.DealtThrough`; two Transaction types with their detail; the new kinds of a fund valuation line, of a hold reason, of an outgoing payment and of a statement line match.
- Application: the commands and queries of §7 under `src/Application/ManagedFunds/Dealing/`; the dealing step of the valuation run; the handling of the bank's lines for a dealing settlement; the Unit Confirmation report with its event side.
- Database: one script (§6).
- HTTP: the routes of §8.
- Simulator: a payment to one of its own bank accounts adds the credit line there (R31).
- Tests: §10, with the cross-tenant 404, and the worked example of §1.1 as fixed numbers.

**Out**

- Pages in the Adviser Portal, the Customer Portal and the Back Office, the BFF allow-lists and a seeded fund with unit holders: MF6. The routes of this slice are called from Scalar and from tests.
- A Customer who applies or redeems in the Customer Portal: custodial-roadmap D6 (roadmap P10).
- An estimate of the units or the money of an instruction before it is dealt. A page works one out from the last price of R43 and says that it is an estimate (MF6).
- An entry fee, an exit fee and a spread between the price to come in and the price to go out: none. Candidate MF16. The management fee is MF5.
- A suspension of dealing, a limit on the redemptions of a day, and a redemption paid in instalments: candidate MF16. A redemption that the fund's cash cannot pay waits for cash (R25).
- A dealt instruction that is undone, and a deal at a price that is found wrong: MF7. This slice reverses no `UnitIssue` and no `UnitCancellation`.
- Units cancelled for tax, and the 0% rate of a unit holder who leaves in a quarter: MF9.
- A transfer of units between two holders. The register has no line for it.
- A switch between two funds in one instruction. It is a redemption and, when its money is paid in, an application.
- A unit holder who is not a Customer, the firm itself included: candidate MF17. A fund that holds units of a fund: candidate MF15.
- An application in a currency other than the fund's base currency (roadmap §7).
- An application or a redemption that a rebalance proposes, and a unit on an account that follows a portfolio: candidate MF13 (R8, R36).
- A recommendation of an advice record that names a fund, and an instruction that names an advice record: candidate MF21.
- A standing instruction (an application every month) and a distribution: not planned; candidate MF14.
- Netting the applications against the redemptions of a day into one payment (§11 point 20).
- Winding up a fund, and what becomes of the remainders of rounding in a fund with no unit on issue (roadmap §7; R33).
- Sending the confirmation to the Customer. The platform stores the document; how it is given is the firm's (R37).

---

## 3. Stories

1. As an Adviser I enter an application for one of my Customers from a Custodial account, so that the Customer comes into the firm's fund.
2. As an Adviser I enter a redemption of some units, of an amount or of all the units, so that the Customer gets money back into the same account.
3. As an Adviser I see which price day an instruction will get and until when it can be cancelled.
4. As a TenantAdmin I set the cut-off of the fund, its least application and the least holding that may stay.
5. As a TenantAdmin I know that no instruction is dealt at a price that was known when it was entered, and that nobody changes one after the cut-off.
6. As a Customer I read my instructions and the confirmation of each deal.
7. As a TenantAdmin I see the money that moves between the Customers' bank account and the fund's, and each bank reconciliation explains it.
8. As a TenantAdmin I see a redemption settlement that waits for cash, sell holdings of the fund, and have it paid.
9. As a ComplianceOfficer I read the instructions, the settlements and the register lines, and write nothing.
10. As the author of the next items I find a register with lines that name their reason, a net asset value that counts what was dealt and not paid, and two Transaction types that issue and cancel units.

---

## 4. Rules

### 4.1 Access

| ID | Rule |
| --- | --- |
| R1 | **Permissions.** Two new permissions. `dealing-instructions.read`: TenantAdmin, Adviser, ComplianceOfficer, Customer. `dealing-instructions.place`: TenantAdmin, Adviser. A SystemAdmin holds neither → 403. The scope of an instruction is its Account's, as for an order ([orders.md](orders.md) R1): a TenantAdmin and a ComplianceOfficer any Account of the Tenant, an Adviser the Accounts of assigned Customers, a Customer their own. An instruction outside the scope, of another Tenant, or unknown → 404, not 403. The reads and the write of a dealing settlement (R44, R25) take `managed-funds.read` and `managed-funds.manage` ([managed-funds.md](managed-funds.md) R1). Missing or dead Bearer → 401, never 302. A disabled current Tenant → 403. A `tenantId` in a query or a body → 400. Path ids and JSON ids are PublicId. `dealing-instructions.read` also opens the released fund updates of a fund, `GET /dealing-funds/{managedFundId}/fund-updates` and the download of one, to every holder in the Tenant with no scope of Accounts ([fund-update.md](fund-update.md) R1, R42, R43; accepted 2026-12-29, landed 2026-12-29). |
| R2 | **Who does what** (roadmap Q20, P10). An Adviser enters and cancels instructions for their own Customers, and a TenantAdmin for any Customer of the firm. One person is enough: an application leaves the money with the same Customer, as units, and a redemption pays into the Customer's own Custodial account. Money leaves the platform only by a withdrawal, which keeps its second person ([withdrawals.md](withdrawals.md) R28). A TenantAdmin reads the dealing settlements and has one paid again. A ComplianceOfficer reads. A Customer reads their own instructions and enters none. The `worker` deals. No role is added. |

### 4.2 The instruction

| ID | Rule |
| --- | --- |
| R3 | **Words** (roadmap Q24). An **application** is an instruction to issue units of one managed fund to one Custodial account of a Customer for an amount of money. A **redemption** is an instruction to cancel units of one managed fund on one such account against money. Both are a **dealing instruction**, or instruction for short, of kind `Application` or `Redemption`. To **deal** an instruction is to issue or cancel its units at the unit price of its pricing day. Neither is an *order*: an order is an instruction to the Tenant's broker, and no broker sees a dealing instruction. An instruction is not a Transaction and moves nothing in the ledger until it is dealt. |
| R4 | **Dealing settings** (roadmap P7). The pricing settings of a fund ([fund-units.md](fund-units.md) R9 to R11) gain three fields, so a row has seven. `cutOffTime`: a time of day in UTC as `HH:mm`, from `00:00` to `23:59`; starting value `02:00`. `minimumApplicationAmount`: 0 or more, in the base currency with at most its decimal places; starting value 0, which is no minimum. `minimumHoldingUnits`: 0 or more, with at most the `unitDecimals` of the row; starting value 0, which is no minimum. They are dated with the row, written by the same routes with the same rules, and a row in effect is never changed. `POST /managed-funds/{id}/unit` takes the three as optional fields. A value outside its shape → 400 `errors` at the field. The starting values are a start that a firm sets to its governing document. None is a rule of law. |
| R5 | **Cut-off and pricing day** (roadmap Q9, P3). The **cut-off** of a pricing day `d` of a fund is the instant `d` at the `cutOffTime` of the settings of `d`, in UTC. An instruction entered at the platform time `t` gets as its `pricingDay` the earliest pricing day of the fund ([fund-units.md](fund-units.md) R12) whose cut-off is after `t`, by the settings as they are at `t`. So an instruction entered before the cut-off of a pricing day gets the price of that day, and a later one the price of the next. The instruction stores `pricingDay` and `cutOffAt`. The price of that day is worked out two days later at the earliest ([fund-units.md](fund-units.md) R20), so no caller can know it. The platform does not check the cut-off against the hours of any market: a firm sets it so that no close of the pricing day is known before it. |
| R6 | **Enter.** `POST /dealing-instructions` (`dealing-instructions.place`) with `kind`, `managedFundId`, `accountId`, the fields of R9 or R10, and an optional `memo` (an internal note, trimmed, 1 to 200 characters) → 201 `{ "id" }` with `Location`. Requires `Idempotency-Key` ([posting.md](posting.md) R21, ADR 0015): a replay with the same hash → the original 201; the same key with another hash → 409; missing → 400. A body with a price, `pricingDay`, `bookedAt`, `status`, `tenantId` or `id` → 400. The checks run in the order R7, R8, then R9 or R10, with the Account row locked ([posting.md](posting.md) R22). The instruction is `Waiting`, with the caller and the platform time as entered by and at. Nothing is posted and nothing is sent to a bank. |
| R7 | **The fund.** `managedFundId` names a managed fund of the caller's Tenant (another Tenant's or an unknown one → 404 for the whole command). It must be Open (else 400 `errors.ManagedFundId`, `The fund is closed.`), have a unit (`The fund has no unit.`), have an Open fund account in its base currency (`The fund has no open account in NZD.`) and an active fund bank account in it (`The fund has no active bank account in NZD.`). The Tenant must have an active client money account in that currency (`The firm has no active client money account in NZD.`). A fund whose price is held is not refused: the instruction waits as every other does. |
| R8 | **The account** (roadmap Q5). `accountId` must be in the caller's scope (else 404). It must be an Account of a Customer (a fund account → 400 `errors.AccountId`, `Units are held by a customer's account.`), Custodial (`Units are held on a Custodial account.`), in the fund's base currency (`North Balanced Fund is in NZD and this account is in USD.`), Open (400, [posting.md](posting.md) R6) and not closing (400, the message of [account-closure.md](account-closure.md) R12), and its Customer not Disabled (400 `disabled` / `target=user`). An application also needs a Customer who is not restricted (400 `customer_restricted`) and an account with no Active portfolio assignment (400 with the message of the portfolio trade lock, [portfolios.md](portfolios.md) R18): the two refusals of a buy order ([orders.md](orders.md) R7, R8). A redemption is refused for neither, as a sell order is not. Every other gate is the account's own and exists already: a Custodial account is opened only for a Customer whose due diligence record is approved ([due-diligence-decision.md](due-diligence-decision.md) R26). This slice adds no check of due diligence and no monitoring rule. An application is dealt whatever the investor requirements of a PIE read: a limit of a fund stops nothing ([fund-limits.md](fund-limits.md) R14; accepted 2026-12-29, landed 2026-12-29). |
| R9 | **An application.** Body field `amount`: above 0, with at most the decimal places of the base currency (else 400 `errors.Amount`); at least the `minimumApplicationAmount` of the settings of the pricing day (else 400 `errors.Amount`, `The least application for North Balanced Fund is 1,000.00 NZD.`); and at most the Account's withdrawable cash ([orders.md](orders.md) R44), since the money will leave the Customers' bank account (else 400 `errors.Amount`, `The account's withdrawable cash is 4,200.00 NZD.`, with the endings of [orders.md](orders.md) R12 and R45 for an unpaid advisory fee and for unsettled cash). A body with `units` or `form` → 400. The amount of a `Waiting` application is **reserved cash** of the Account: the definition of [withdrawals.md](withdrawals.md) R35 and [orders.md](orders.md) R39 gains it, and the refusal of withdrawals R37 reads `… is reserved for withdrawals, orders and applications.` The money stays in the Customer's account, and so in the client money account, until the instruction is dealt. |
| R10 | **A redemption.** Body field `form`: `Units`, `Amount` or `All`. `Units` takes `units`: above 0, with at most the `unitDecimals` of the settings of the pricing day (else 400 `errors.Units`). `Amount` takes `amount`: above 0, with at most the decimal places of the base currency (else 400 `errors.Amount`). `All` takes neither. A field that does not belong to the form → 400. The **reserved units** of an Account in a fund are the sum of the `units` of its `Waiting` redemptions of the form `Units`; while a redemption of the form `Amount` or `All` waits, they are every unit the Account holds. **Available units** are the units the Account holds less its reserved units. A `Units` redemption needs `units` at most the available units (else 400 `errors.Units`, `The account has 27,654.3211 NBF available to redeem.`). An `Amount` and an `All` redemption need available units above 0 and no other `Waiting` redemption of the fund on the Account (else 400 under the empty `errors` key, `A redemption of this account waits for its price. Enter this one after it is dealt, or cancel that one.`). The amount of an `Amount` redemption is not checked against the holding: its price is not known (R16). A redemption reserves no cash. |
| R11 | **Cancel.** `POST /dealing-instructions/{id}/cancel` (`dealing-instructions.place`, the Account in scope) with `rowVersion` → 204. Allowed while the instruction is `Waiting` and the platform time is before its `cutOffAt`: it becomes `Cancelled` with the person and the time, and its reservation is released. After the cut-off → 400 under the empty `errors` key, `The cut-off of this instruction has passed, so it cannot be cancelled.` Not `Waiting` → 400, `This instruction is Dealt and cannot be cancelled.` Missing `rowVersion` → 400; stale → 409 `stale_row_version`. No route changes an instruction: a wrong one is cancelled and entered again. After the cut-off nobody changes or removes an instruction, a TenantAdmin included. |
| R12 | **Status.** `Waiting` (entered, not dealt), `Dealt`, `Cancelled` (R11) or `Rejected` (R17). The last three never change. A `Dealt` instruction has `units`, `price`, `amount`, `allUnits`, `dealtAt`, its Transaction, its register line and, when its amount is above 0, its dealing settlement. It is **settled** when that settlement has been received in the Customers' bank account (R28), or at once when its amount is 0. |

### 4.3 Dealing

| ID | Rule |
| --- | --- |
| R13 | **Dealt through, and the dealing step.** A fund with a unit has `dealtThrough`: the last day whose dealing is done, a date or `null`. It follows `pricedThrough` ([fund-units.md](fund-units.md) R33): it is set with it when the units are set up, it only moves forward, and it is `pricedThrough` or the day before it. The valuation run takes day `d` of a fund only when `valuedThrough`, `pricedThrough` and `dealtThrough` are equal ([fund-units.md](fund-units.md) R35 gains the third). So the instructions of a day are dealt before the fund valuation of the next day is stored and before the next pricing day is priced, which is what [fund-units.md](fund-units.md) R21 and R48 ask. The **dealing step** of day `d` runs in step 2 of the run ([fund-units.md](fund-units.md) R34), right after the database transaction that settled the price of `d`, and first of all when a run finds a fund with `dealtThrough` behind `pricedThrough`, as after a decision of a TenantAdmin on a held price ([fund-units.md](fund-units.md) R32). It has three parts. (a) When the unit price of `d` is `Published`: every `Waiting` instruction of the fund whose `pricingDay` is `d` or earlier is dealt (R15, R16) or rejected (R17), in `Id` order, each in its own database transaction. (b) When `d` has no price, because it is not a pricing day or is `NotPriced`: every such instruction moves on (R18). (c) One database transaction under the lock on the fund's row stores the dealing settlements of `d` (R23) and sets `dealtThrough` to `d`. A decision on `webapi` deals nothing; `POST /valuation-runs` is the way to deal at once. After the compensation step the same run applies the tax of each quarter that is `Ready`, one database transaction per line, and the transaction of (c) makes the quarter `Applied` ([fund-tax.md](fund-tax.md) R19, R24; accepted 2026-12-28, landed 2026-12-28). The fund limit check of a day follows `dealtThrough`: it is stored once the day is dealt ([fund-limits.md](fund-limits.md) R8, R9; accepted 2026-12-29, landed 2026-12-29). |
| R14 | **At the price of the day, and no other.** An instruction is dealt only at the `price` of the `Published` unit price of its `pricingDay`, of whatever basis: `NetAssetValue`, `Launch` or `StatedValue`. It is never dealt at a price row of another day, at an estimate, or at a price a person types. While the price of its day is `Held`, it waits, and so does every later instruction of the fund. |
| R15 | **Dealing an application.** With `p` the price and `a` the amount: `units = RoundDown(a ÷ p, unitDecimals)`, with the `unitDecimals` of the settings of the pricing day. Units of 0 → R17. Otherwise, in one database transaction with the Account row locked: a Transaction of type `UnitIssue` on the Account (R21) with a `Principal` cash leg of `−a` and a security leg of `+units` of the unit Instrument; the register line (R19); and the instruction becomes `Dealt` with `units`, `price` `p` and `amount` `a`. The Customer pays the whole amount: what the rounding leaves, less than the value of the smallest part of a unit, stays in the fund (roadmap Q8). The posting releases the instruction's own reservation in the same database transaction, so it is exempt from the available cash rule, as a payout is ([withdrawals.md](withdrawals.md) R36). It is posted whatever the status of the Customer then, and whether a restriction was set after the instruction was entered: a live order is not cancelled for either ([orders.md](orders.md) R7). |
| R16 | **Dealing a redemption.** With the Account row locked, `held` is the quantity of the unit Instrument on the Account. `held` of 0 → R17. The units to cancel, `u`: for `Units`, the instruction's `units`, as they were asked for, also when the settings of the pricing day have fewer `unitDecimals` than those it was entered under ([fund-units.md](fund-units.md) R13); for `Amount`, `RoundUp(amount ÷ p, unitDecimals)`; for `All`, `held`. A redemption never cancels more than the Account holds: `u` above `held` becomes `held`. When the units that would stay, `held − u`, are above 0 and below the `minimumHoldingUnits` of the settings of the pricing day, `u` becomes `held`. The money, `m`: the instruction's `amount` for an `Amount` redemption whose `u` was not changed by either rule; otherwise `RoundDown(u × p, dp)`, with `dp` the decimal places of the base currency. So a redemption by amount pays the amount and cancels a little more than its worth, and every other pays a little less than the worth of its units: no rounding costs those who stay (roadmap Q8). In one database transaction: a Transaction of type `UnitCancellation` on the Account with a security leg of `−u` and a `Principal` cash leg of `+m`, left out when `m` is 0; the register line; and the instruction becomes `Dealt` with `units` `u`, `price` `p`, `amount` `m` and `allUnits`, which is `true` when `u` equals `held`. A redemption whose money is 0 still cancels its units, so that a remainder can leave an account. |
| R17 | **Rejected.** An instruction that cannot be dealt becomes `Rejected` with a reason, the time and no person; its reservation is released, nothing is posted and no register line is written. The reasons: `NoUnits`, an application whose amount buys no unit at the price, or a redemption of an Account that holds none. No other check is made again at dealing: who may invest was decided when the instruction was entered (R8). A rejected instruction is not tried again. |
| R18 | **A day with no price.** An instruction whose `pricingDay` turns out to have no price moves to the next pricing day of the fund after it, and stays `Waiting` with its reservation. This is the case of a day that a TenantAdmin passed over ([fund-units.md](fund-units.md) R31), and of a day that is no longer a pricing day because a pending settings row was changed after the instruction was entered. The instruction keeps `firstPricingDay` and `cutOffAt` as they were, so it still cannot be cancelled. It is not dealt at an earlier price and not at the price of the day it was moved on. |
| R19 | **The register line.** Dealing writes one register line per instruction ([fund-units.md](fund-units.md) R13 to R16): `Issue` for an application, `Cancellation` for a redemption, with the Account, the units and `date` = the instruction's `pricingDay`. A line gains two fields: `reason`, `Application` or `Redemption` in this slice, and its source: the dealing instruction and the Transaction that moved the units. The line and the Transaction are written in the same database transaction, so the register and the holdings agree at every moment ([fund-units.md](fund-units.md) R18). The line is dated on the pricing day and written after it, which [fund-units.md](fund-units.md) R15 allows until the next pricing day has a unit price record: R13 holds that order. |
| R20 | **Booked at the platform time.** The `bookedAt` of a `UnitIssue` and of a `UnitCancellation` is the platform time at which the instruction is dealt, read after the lock ([custody-modes.md](custody-modes.md) R12). It is never the pricing day. A deal is made two days after its pricing day at the earliest, and no day before yesterday is ever open for a booking on a Custodial account ([outside-date-booking.md](outside-date-booking.md) R6, R7): the stored valuation, the interest accrual and the advisory fee accrual of that day may be stored, and none of them changes. So the pricing day is a fact of the deal, kept in the detail of the Transaction (R21) and on the register line, as the trade date of a fill that is posted late is kept in its execution detail. Between its pricing day and its deal, an application is cash in the Customer's account and a redemption is units there; the register says who holds how many units on a day, and the ledger says what was booked when. This refines the roadmap, which recommended postings that carry the pricing day. |
| R21 | **Two Transaction types.** `UnitIssue` and `UnitCancellation`, each with the next free value. Each has one security leg of the unit Instrument and at most one `Principal` cash leg, both on the same Account, with the source `DealingInstruction` (a new source kind) and the instruction's PublicId. Each carries a **unit dealing detail**: the managed fund, the pricing day, the unit price and the units. The cost of the holding follows the rules of a `Buy` and of a `Sell` ([holdings.md](holdings.md)): a `UnitIssue` adds its amount as cost, and a `UnitCancellation` releases cost by `AverageCost.Release`. Built by `Transaction.PostUnitIssue` and `Transaction.PostUnitCancellation`, without the manual entry matrix ([custody-modes.md](custody-modes.md) R7). `CreatedBy` is the worker's system name. No route creates either, no fee leg and no tax leg is written, and a hand reverse of either is refused: 400 under the empty `errors` key, `An issue or a cancellation of units is corrected by its fund.` To the return of an account and to funds under management the legs of both are no external flow: they have the effect of the legs of a `Buy` and of a `Sell` ([account-performance.md](account-performance.md) R7). MF7 and MF9 use the two types for an issue and a cancellation that is not a deal. To the tax-year ledger a `UnitIssue` is an acquisition and a `UnitCancellation` a disposal, with the amount of the cash leg, or 0 when there is none ([tax-year-events.md](tax-year-events.md) R9, R10). A pricing error writes a `UnitIssue` with no cash leg, with the source `PricingErrorCompensation`, and the type `UnitCompensation`, one `Principal` cash leg and no security leg, for money without units ([fund-pricing-errors.md](fund-pricing-errors.md) R27, R28, R30; accepted 2026-12-27, landed 2026-12-27). The tax of a quarter writes a `UnitCancellation` or a `UnitIssue` with no cash leg, with the source `FundTax` ([fund-tax.md](fund-tax.md) R23; accepted 2026-12-28, landed 2026-12-28). |
| R22 | **A failure.** A failure while one instruction is dealt (any exception) rolls that instruction back and is logged with its PublicId. The fund stops there: `dealtThrough` stays, the fund is counted as failed ([fund-valuation.md](fund-valuation.md) R21), and the next run goes on at that instruction. The instructions dealt before it stay dealt. The stored run gains two counts, `instructionsDealt` and `instructionsRejected`. |

### 4.4 The money between the two pools

| ID | Rule |
| --- | --- |
| R23 | **Dealing settlement.** A dealing settlement is the platform's record of one payment between the Customers' pool and the pool of one fund ([managed-funds.md](managed-funds.md) R16, R20): the fund, the pricing day, the `direction`, the amount in the base currency, the bank account that pays and the one that receives, a reference and a status. `Applications`: the Tenant's active client money account in the base currency pays the fund's active fund bank account. `Redemptions`: the other way. Part (c) of the dealing step stores at most one per direction: its `amount` is the sum of the `amount` of the instructions of that kind that were dealt for the day, and none is stored for a sum of 0. Each of those instructions names it. Its `reference` is `DS-` and the first 12 characters of its PublicId, upper case, which is a valid payment reference ([withdrawals.md](withdrawals.md) R23) and unique in the Tenant. A dealing settlement is not a Transaction. It is how MF1's "two entries and a payment between two bank accounts" is done: the entries of the Customers are those of R15 and R16, and the entry of the fund is R27 or R28. With no active bank account on one side when it is stored, the settlement is `PaymentFailed` with the failure `NoBankAccount`. A third direction, `Compensation`: the fund bank account pays the client money account what a pricing error owes to former unit holders. Its instructions are none; the compensation lines name it ([fund-pricing-errors.md](fund-pricing-errors.md) R32; accepted 2026-12-27, landed 2026-12-27). |
| R24 | **Applications: the Customers' pool pays.** The settlement is `AwaitingPayment`, and the same database transaction stores an outgoing payment ([withdrawals.md](withdrawals.md) R31) of the new kind `DealingSettlement`: `Pending`, from the client money account, the settlement's amount, its own new PublicId as instruction id, the fund bank account as payee (its account number and its account name), and the settlement's reference. No person approves it, no Account row is locked and no available cash is checked: the cash left the Custodial accounts when the applications were dealt, as with the firm's payment of a trade settlement ([trade-settlement.md](trade-settlement.md) R12). |
| R25 | **Redemptions: the fund pays, when it can.** The amount of a `Redemptions` settlement is **reserved cash** of the fund's account in the base currency from the moment it is stored until its payment is posted (R27). So a redemption that is owed comes before a new purchase: a buy order of the fund is refused while its available cash is below 0 ([withdrawals.md](withdrawals.md) R36). A trade that the broker has done does not wait for it: the check of a fill and of a broken sell counts only a settlement that is `AwaitingPayment` ([orders.md](orders.md) R36, [trade-settlement.md](trade-settlement.md) R30). The settlement gets its payment when the fund account can pay it: with the fund account row locked, its cash balance, less its unsettled cash, less the reserved cash of its buy orders, less the amounts of the fund's `Redemptions` settlements that have an open payment, is at least the settlement's amount. Then the settlement is `AwaitingPayment` with an outgoing payment as R24, from the fund bank account to the client money account. Otherwise it is `AwaitingCash`, with no payment. The instructions are dealt either way: the price of a redemption does not wait for the fund's cash. `POST /managed-funds/{id}/dealing-settlements/{settlementId}/pay` (`managed-funds.manage`) with `rowVersion` → 204 makes the check again and stores the payment: from `AwaitingCash`, or from `PaymentFailed` for either direction (else 400 `errors.Status`, `This settlement is Completed and cannot be paid again.`); not enough cash → 400 `errors.Status`, `The fund account can pay 4,100.00 NZD and this settlement is 13,395.06 NZD.` The platform does not try by itself: a TenantAdmin sells holdings of the fund and has the settlement paid. A settlement has at most one open payment, `Pending` or `Accepted`. The check also takes off the fund charge payments of the fund that have an open payment. An unpaid redemption settlement comes before a fund charge ([fund-charges.md](fund-charges.md) R26; accepted 2026-12-26, landed 2026-12-26). What this rule says of a `Redemptions` settlement holds for a `Compensation` settlement, and the check of either takes off both ([fund-pricing-errors.md](fund-pricing-errors.md) R32; accepted 2026-12-27, landed 2026-12-27). It does not take off the tax that the fund owes Inland Revenue: a unit holder who is owed money comes first ([fund-tax.md](fund-tax.md) R28; accepted 2026-12-28, landed 2026-12-28). |
| R26 | **Sending.** The send step of the bank job ([withdrawals.md](withdrawals.md) R32) sends `DealingSettlement` payments too, with the same rules for order, attempts and an inactive bank account. `Accepted` → the payment is `Accepted`; the settlement does not change. `Rejected` → the payment is `Rejected` and the settlement `PaymentFailed` with the failure `PaymentRejected` and the reason's name. A failure of the call leaves the payment `Pending` for the next run. |
| R27 | **Paid: the debit line.** A debit line whose `endToEndId` is the instruction id of a `DealingSettlement` payment of the line's Tenant and bank account, `Pending` with an attempt or `Accepted`, with the same amount: in one database transaction the line becomes `Matched` with the new method `DealingSettlement` and the settlement, the payment `Paid`, and the settlement stores `paidAt`. For a `Redemptions` settlement the same transaction posts, with the fund account row locked, a `TransferOut` on the fund account: one `Principal` cash leg of minus the amount, source `DealingSettlement` (a new source kind) with the settlement's PublicId, the payment detail and the booking time of a payout ([withdrawals.md](withdrawals.md) R41), memo `Redemptions`. It releases the settlement's reservation and is exempt from the available cash rule. For an `Applications` settlement nothing is posted. A different amount, or a payment in any other state → `Unmatched` with `PaymentMismatch`. A `Compensation` settlement posts the same `TransferOut`, memo `Compensation` ([fund-pricing-errors.md](fund-pricing-errors.md) R32; accepted 2026-12-27, landed 2026-12-27). |
| R28 | **Received: the credit line.** A credit line with no `returnOf` and kind `Transfer`, whose reference text, trimmed and compared without regard to case, equals the reference of a dealing settlement of the line's Tenant whose receiving bank account is the line's, is dealing money and is never matched as a deposit. When the settlement has no `receivedAt` and the amount equals its amount: the line becomes `Matched` with the method `DealingSettlement`, and the settlement stores `receivedAt`. For an `Applications` settlement the same database transaction posts a `TransferIn` on the fund account: one `Principal` cash leg of the amount, source `DealingSettlement`, the bank receipt detail and the booking time of a deposit ([deposit-matching.md](deposit-matching.md) R32), memo `Applications`. For a `Redemptions` settlement nothing is posted: the Customers' accounts were credited when the redemptions were dealt, and its instructions are now settled (R12). Otherwise the line is `Unmatched` with `SettlementMismatch`. The check runs with that of a trade settlement ([trade-settlement.md](trade-settlement.md) R19), before the dividend receipt rule and deposit matching. A settlement is `AwaitingReceipt` once it is paid and not received, and `Completed` when it has both `paidAt` and `receivedAt`; the two lines may arrive in either order. A line matched to a dealing settlement accepts no action. For a `Compensation` settlement nothing is posted, as for `Redemptions`; its lines are then settled ([fund-pricing-errors.md](fund-pricing-errors.md) R32; accepted 2026-12-27, landed 2026-12-27). |
| R29 | **A payment that comes back.** A credit line whose `returnOf` is the debit line of a `Paid` dealing payment, with the same amount: the line becomes `Matched` with the method `PaymentReturn`, the payment `Returned`, and the settlement `PaymentFailed` with the failure `PaymentReturned`, without its `paidAt`. For a `Redemptions` settlement the flow posts the Reversal of its `TransferOut` in the same database transaction, and the amount is reserved again. A TenantAdmin has it paid again (R25). A settlement that was already received is not returned by this rule: the line is `Unmatched` with `PaymentMismatch`. A receipt that the bank recalls after it was matched to a settlement leaves the recall line `Unmatched` with `RecallNotCovered`. A returned `Compensation` payment is handled as one of `Redemptions` ([fund-pricing-errors.md](fund-pricing-errors.md) R32; accepted 2026-12-27, landed 2026-12-27). |
| R30 | **The money of a redemption is unsettled cash.** The `amount` of a `Dealt` redemption that is not settled (R12) counts in the **unsettled cash** of its Account ([orders.md](orders.md) R44). So it is in the cash balance, it can buy at once, and it cannot be withdrawn, transferred or converted before the fund's money is in the Customers' bank account ([orders.md](orders.md) R45). The cash of an application has already left the balance. So is the money of a compensation until its settlement is received ([fund-pricing-errors.md](fund-pricing-errors.md) R28; accepted 2026-12-27, landed 2026-12-27). |
| R31 | **The simulator.** An executed payment of the simulator's bank whose payee account number is one of the simulator's own bank accounts, in the payment's currency, also adds a **credit** line on that account: the same amount and value date, the payment's reference and its instruction id, and the paying account in the payer fields. It enters the feed as any line ([simulator.md](simulator.md), [withdrawals.md](withdrawals.md) R53). A return of that payment adds a debit line there with `returnOf`. A payee that is not an account of the simulator is as today. Without this the money of a dealing settlement would leave one bank account of the simulated bank and arrive nowhere. |

### 4.5 In the figures of the fund and of the firm

| ID | Rule |
| --- | --- |
| R32 | **Two kinds of line of a fund valuation** ([fund-valuation.md](fund-valuation.md) R30). `ApplicationsReceivable`, an asset, and `RedemptionsPayable`, a liability: the first kind on the liability side ([fund-valuation.md](fund-valuation.md) R13). A dealing settlement of the fund has a line on day `e` when both hold. (a) Its pricing day is before `e`. (b) Its money was not booked on the fund account by the end of `e`: the `TransferIn` of R28, or the `TransferOut` of R27, does not exist, or has a `bookedAt` at or after 00:00 UTC of `e + 1`; a `TransferOut` that was reversed (R29) does not count from the day its Reversal is booked: what counts is the net of what the settlement booked before 00:00 UTC of `e + 1`. The line names the settlement and the fund's account in the base currency; its `amount` is the settlement's, in the base currency, so it is `Counted` with no rate. On the day the money is booked the line goes and the cash of the account line changes by the same amount. The settlements are read as they are when the day is stored, and R13 makes sure that the settlements of every earlier pricing day exist then. A settlement of any status counts, a failed one too: the money is owed until it is booked. No stored fund valuation changes. Two kinds more stand beside `RedemptionsPayable`: `ManagementFeePayable` and `ExpensePayable` ([fund-charges.md](fund-charges.md) R19; accepted 2026-12-26, landed 2026-12-26). A `Compensation` settlement has a line by the same rule, of the kind `CompensationPayable` ([fund-pricing-errors.md](fund-pricing-errors.md) R34; accepted 2026-12-27, landed 2026-12-27). |
| R33 | **Money in a fund with no unit on issue.** A unit price gains the hold reason `ValueWithoutUnits`: it applies on the basis `Launch`, when the net asset value of the day is not 0 and at least one `Waiting` application of the fund has that day as its `pricingDay` ([fund-units.md](fund-units.md) R23). With no unit on issue the price is the launch price whatever the fund holds, so the applicants of that day would own what the fund holds, or owe what it lacks, beside their own money. The record takes two of the three ways out: a release at the launch price, by a person who saw the figure, or a pass ([fund-units.md](fund-units.md) R28). A day on which nobody comes in is published as before. This is the case of a fund that took deposits before it had a unit ([managed-funds.md](managed-funds.md) R22), and of a fund from which every unit was redeemed and that kept the remainders of rounding or the result of selling its holdings. |
| R34 | **A deposit by reference, once a fund has a unit.** A credit line of a fund bank account whose reference names the deposit reference of an account of a fund **that has a unit** is not matched as a deposit ([managed-funds.md](managed-funds.md) R22): it becomes `Unmatched` with the new reason `FundHasUnit`. A match by hand to such an account → 400 `errors.AccountId`, `Money comes into a fund with units by an application.` The bank's interest is the exception: a credit line of kind `Interest` of the fund bank account is the income of the fund and no money for units, so one that waits is matched by hand with a unit as without one, and posts the `Interest` of [managed-funds.md](managed-funds.md) R23. The line can be ignored or returned, as any receipt. Money comes into such a fund by a dealing settlement, a broker's settlement, a dividend or the bank's interest, and by nothing else. A fund with no unit takes deposits as before. One way more: the payment of the firm for a pricing error, found by its reference ([fund-pricing-errors.md](fund-pricing-errors.md) R33; accepted 2026-12-27, landed 2026-12-27). And another: a refund of tax by Inland Revenue, which a TenantAdmin records from the credit line ([fund-tax.md](fund-tax.md) R29; accepted 2026-12-28, landed 2026-12-28). |
| R35 | **Bank reconciliation.** In a run of a client money account A ([bank-reconciliation.md](bank-reconciliation.md) R10), the cash legs of a Transaction with the source `DealingInstruction` are split by the settlement of their instruction. An instruction whose settlement has its line on A matched (the debit line of an `Applications` settlement, the credit line of a `Redemptions` settlement): no item, because the line's amount equals the legs. Every other one: the new item `UnitDealingUnsettled` (Timing), with `amount` = minus the sum of those legs and `count` = the instructions. One whose line was matched on another bank account of the pool is that account's cash, `OtherClientMoneyAccount`, as any receipt or payment there. In a run of a fund bank account, a leg with the source `DealingSettlement` is in the ledger through a line of that account and makes no item. A run also records `openDealingSettlements`, the count and the sum of the dealing settlements of its account that are not `Completed`; the reserved cash of a fund bank account's run counts R25. The items of a run still add up to its difference. The cash leg of a `UnitCompensation` is split by the settlement of its compensation line in the same way ([fund-pricing-errors.md](fund-pricing-errors.md) R35; accepted 2026-12-27, landed 2026-12-27). |
| R36 | **What a waiting instruction and a holding of units stop.** [account-closure.md](account-closure.md) R5 gains two refusals, each 400 `errors.AccountId`: a `Waiting` instruction → `Applications and redemptions must be dealt or cancelled before the account can be closed.`; a redemption that is not settled → `The money of a redemption must arrive before the account can be closed.` An account that holds units is closed after they are redeemed, as one that holds any security. `POST /accounts/{id}/portfolio` on an Account that holds units of a fund or has a `Waiting` application → 400 `account_not_eligible`, `An account that holds units of a managed fund cannot follow a portfolio.`: a rebalance would try to sell what no order can sell ([fund-units.md](fund-units.md) R6). The plain close of the fund's account in its base currency ([managed-funds.md](managed-funds.md) R14) is refused, 400 under the empty `errors` key: `Cannot close an account while the fund has units on issue.`, `Cannot close an account while an application or a redemption of the fund waits.` or `Cannot close an account while a dealing settlement of the fund is not completed.` Two refusals more follow these: `Cannot close an account while an expense of the fund still accrues.` and `Cannot close an account while the fund owes fund charges.` ([fund-charges.md](fund-charges.md) R35; accepted 2026-12-26, landed 2026-12-26). |

### 4.6 The confirmation

| ID | Rule |
| --- | --- |
| R37 | **Catalog row.** Code `customer-unit-confirmation`, PublicId `9c4e2a17-5b3d-4f68-8e1a-2d7c6b0f3a59`, name "Unit Confirmation", function "A confirmation of each issue and each redemption of units of the firm's managed fund for a Customer.", scope `Customer`, allowed triggers `["event"]`, active. It has no request by hand, no schedule and no batch ([trade-confirmation.md](trade-confirmation.md) R1). A Tenant uses it only when it is granted ([reports.md](reports.md) §5). No new permission: an execution is read and downloaded as any Customer-scoped execution, by a TenantAdmin, the Adviser of the Customer and the Customer, and made again by a TenantAdmin ([trade-confirmation.md](trade-confirmation.md) R2, R27). The platform stores the document and sends nothing: whether the Customer agreed to read it in a portal, or is sent it, is the firm's to arrange (roadmap P1). Three more documents of a fund came with [fund-tax-statements.md](fund-tax-statements.md) (R15, R23, R40; accepted 2026-12-28, landed 2026-12-28). |
| R38 | **The event.** `DealingInstructionDealt` is raised by the instruction when it becomes `Dealt`, with `TenantId`, the PublicId of the instruction and `OccurredAt`, and is stored in the outbox in the database transaction of the deal ([outbox.md](outbox.md) R1). A `Rejected` and a `Cancelled` instruction raise nothing. The report has an event side ([trade-confirmation.md](trade-confirmation.md) R5 to R9): the handler stores an execution with the trigger kind `Event`, the event key `{instructionId}:Confirmation` and the snapshot `{ "customerId", "dealingInstructionId", "document": "Confirmation" }`, when the report is active and granted to the Tenant. It does **not** read the choice of the Customer: the report is not an automatic report and has no switch ([advice-document.md](advice-document.md) R8). One instruction has at most one confirmation. An execution that has ended never changes. |
| R39 | **The document.** The generator reads the instruction, its Transaction with its legs and its unit dealing detail, the fund, the Tenant's firm details, the Customer's name and the Account. It reads no price row, no valuation and no balance, and forms no figure: every number is a field of the instruction or a leg ([trade-confirmation.md](trade-confirmation.md) R17). It checks that the legs equal the instruction's `units` and `amount`; when they do not, the execution is `Failed` with the kind `Faulted` and `The entries of this deal are not the units and the amount of its instruction.` A deal that is not the Customer's, or that is not there, is `Refused` with `The deal of this document was not found.` The page is laid out as a trade confirmation. Header: the firm block; the title "Unit Confirmation"; "Customer: {name}"; "Account: {account name} ({currency})"; "Reference: {the first 8 characters of the Transaction's PublicId}"; "Generated: {time} (UTC)". Then a table of labels and values, in this order. "We issued to you" or "We redeemed for you": the units, with "units of {fund name} ({symbol})". "Managed by": the first line of the firm block. "Price per unit": the price, with the currency. "Pricing day": the instruction's pricing day. "Entered": the UTC date it was entered. "Dealt and booked to your account": the UTC date of `bookedAt`. "Amount": for an application "Paid from your account", for a redemption "Paid into your account", the amount with the currency's decimal places. "Fees deducted": "None". For a redemption with `allUnits`: "This redemption took all the units of this account." Under the table, each printed as written: "The price of a pricing day is worked out after that day. It was not known when this instruction was entered."; for a redemption, "The money can be withdrawn once the fund has paid it into our client money account."; "Check this against your own records. If it is not what you expect, tell {firm}."; "Every date is a UTC date." It prints no tax, no balance, no holding, and no statement that it is the document a regulation asks for (roadmap P9). The same instruction always prints the same content. "Fees deducted: None" stays true with the fund charges: they are inside the price, and no fee is charged to one unit holder ([fund-charges.md](fund-charges.md) §2; accepted 2026-12-26, landed 2026-12-26). |
| R40 | **`documents` on an instruction.** The instruction item, and the unit dealing detail of the transaction item, gain `documents`: `{ "confirmation": { "executionId", "status" } or null }`, the newest execution with the event key ([trade-confirmation.md](trade-confirmation.md) R25). Every caller who reads the instruction gets it. |

### 4.7 Reads

| ID | Rule |
| --- | --- |
| R41 | **List.** `GET /dealing-instructions` (`dealing-instructions.read`) → list envelope within the caller's scope, newest `enteredAt` first. Optional filters: `accountId`, `customerId`, `managedFundId`, `kind`, `status` (one or more names, comma-separated; unknown → 400 `errors.Status`), `pricingDay`, `from` and `to` on the UTC date of `enteredAt`. An id the caller cannot see → an empty page. `page` default 1, `pageSize` default 20, at most 100. An item is `{ id, kind, status, managedFundId, managedFundName, symbol, accountId, accountName, customerId, customerName, currency, form, requestedAmount, requestedUnits, pricingDay, cutOffAt, units, price, amount, enteredAt, settled, rejectedReason, documents }`. The last three have the values of R42; the documents of a page are read in one call ([adviser-portal-fund-dealing.md](../adviser-portal/adviser-portal-fund-dealing.md) S2; accepted and landed 2026-12-27). |
| R42 | **Item.** `GET /dealing-instructions/{id}` → the item of §8.1: the fields of R41, `firstPricingDay`, `canCancel`, `enteredBy`, `memo`, `allUnits`, `dealtAt`, `transactionId`, `dealingSettlementId`, `cancelledBy`, `cancelledAt` and `rowVersion`. `form` is `null` on an application. `requestedAmount` and `requestedUnits` are what was entered; `units`, `price` and `amount` are `null` until it is dealt. A person is `{ id, name }`. `memo`, `enteredBy`, `cancelledBy` and `dealingSettlementId` are `null` for a Customer. |
| R43 | **The funds that can be dealt in.** `GET /dealing-funds` (`dealing-instructions.read`) → list envelope of the Open funds of the caller's Tenant that have a unit, sorted by name: `{ managedFundId, name, baseCurrency, instrumentId, symbol, lastPrice, heldDate, nextPricingDay, nextCutOffAt, cutOffTime, minimumApplicationAmount, minimumHoldingUnits, priceDecimals, unitDecimals }`. `lastPrice` is `{ date, price }` of the latest `Published` unit price, or `null`; `nextPricingDay` and `nextCutOffAt` are what an instruction entered now would get (R5). It is what an Adviser reads of a fund ([managed-funds.md](managed-funds.md) R2): no account, no bank account, no valuation and no register. The routes under `/managed-funds` stay closed to an Adviser and a Customer. The list item also carries `latestFundUpdate`, the quarter end of the latest released fund update or `null` ([fund-update.md](fund-update.md) R42; accepted 2026-12-29, landed 2026-12-29); the Adviser Portal shows it on the page Fund updates, in the two forms and beside a holding of units ([adviser-portal-fund-update.md](../adviser-portal/adviser-portal-fund-update.md); accepted and landed 2027-01-01). |
| R44 | **Dealing settlements.** `GET /managed-funds/{id}/dealing-settlements` (`managed-funds.read`) → list envelope, newest pricing day first, then `Applications` before `Redemptions`. Optional filters: `status`, `direction`, `open=true` (not `Completed`). An item is `{ id, pricingDay, direction, currency, amount, instructionCount, reference, status, failure, paidAt, receivedAt }`. `GET …/{settlementId}` → the item with `payingAccount` and `receivingAccount` (each `{ kind, id, accountName, accountNumber }` with the number masked as on a statement line), `instructions` (`{ id, accountName, customerName, amount }`), `payments` (as on a trade settlement, [trade-settlement.md](trade-settlement.md) R16) and `rowVersion`. Status: `AwaitingCash`, `AwaitingPayment`, `AwaitingReceipt`, `PaymentFailed`, `Completed`. A settlement may have the direction `Compensation`; `instructions` is then empty, and the item of every settlement carries `compensationLines` (`{ id, pricingErrorId, accountName, customerName, amount }`) ([fund-pricing-errors.md](fund-pricing-errors.md) R44; accepted 2026-12-27, landed 2026-12-27). |
| R45 | **Fields on items that exist.** The account item gains `reservedUnits`: a list of `{ managedFundId, symbol, units }`, empty when nothing is reserved; `reservedCash`, `unsettledCash` and `withdrawableCash` follow R9 and R30. A register line ([fund-units.md](fund-units.md) R45) gains `reason`, `dealingInstructionId` and `transactionId`. The fund item's `unit` ([fund-units.md](fund-units.md) R41) gains `dealtThrough` and `waitingInstructions`, a count. A line of a fund valuation of the two new kinds carries `dealingSettlementId`, `pricingDay` and `direction` ([fund-valuation.md](fund-valuation.md) R26); liabilities are sorted after assets, by pricing day. The item of a pricing settings row carries the three fields of R4. The statement line item gains `dealingSettlementId` and `dealingSettlementFundId`, the fund of that settlement: a line on the client money account names no fund, and a settlement is read under its fund. The run item gains the two counts of R22. The transaction item carries `unitDealing`: `{ managedFundId, managedFundName, dealingInstructionId, pricingDay, unitPrice, units, documents }`, `null` on every other type. |

### 4.8 For later items, and what stays

| ID | Rule |
| --- | --- |
| R46 | **What later items rely on, and add.** MF5 adds the fee as a liability line beside `RedemptionsPayable`, and pays it out of the fund by a payment of its own. MF6 adds the pages, the BFF allow-lists, the estimate on the form and a seeded fund with unit holders. MF7 corrects a deal by a `UnitIssue` or a `UnitCancellation` with a reason of its own, pays a former unit holder, and reads which instructions were dealt at a price. MF9 cancels units for tax with a reason of its own, decides what a waiting redemption of the form `Units` is when a tax cancellation takes units first, and reads the redemptions of a quarter for the 0% rate. MF12 reads the register. A later reason of a line and a later kind of settlement change no record that is already stored. MF5 is answered: two kinds of liability line, and a payment of its own, the fund charge payment ([fund-charges.md](fund-charges.md) R19, R23; accepted 2026-12-26, landed 2026-12-26). MF7 is answered: the deals of a wrong price are worked out again by the rules of R15 and R16 at the correct price; units are issued, a former unit holder is paid, and nothing is cancelled ([fund-pricing-errors.md](fund-pricing-errors.md) R14 to R17, R26 to R28; accepted 2026-12-27, landed 2026-12-27). MF9 is answered: the tax takes units before a redemption that waits, and a unit holder who holds nothing when the tax is applied is taxed at 0% ([fund-tax.md](fund-tax.md) R21, R25; accepted 2026-12-28, landed 2026-12-28). |
| R47 | **Nothing else changes.** A fund with no unit, and a Tenant with no fund, see no route answer differently, except the new fields that are empty or 0. A unit that a Customer holds is a holding: net worth, funds under management, the advisory fee, the performance and the statement of the Customer count it at its price row, as [fund-units.md](fund-units.md) R49 says. A dealing settlement is in no figure about Customers. The advisory fee still counts the units (roadmap Q14; MF5). No monitoring rule reads an instruction: an application and a redemption move nothing into or out of the platform, and the rules read deposits, withdrawals and in-kind transfers ([account-monitoring.md](account-monitoring.md) R10 to R14, R16). Period close gets no new bound: a `UnitIssue` and a `UnitCancellation` are booked at the platform time, which is never in a closed period, and the bound of [fund-units.md](fund-units.md) R39 already keeps a close date behind the fund's prices. |

Policies: `dealing-instructions.read`, `dealing-instructions.place`. Grants per role are in the role permission table, [api-design.md](../api-design.md) §3.1.

---

## 5. Domain

| Type | Kind | Notes |
| --- | --- | --- |
| `DealingInstruction` | aggregate (new, `src/Domain/ManagedFunds`) | `TenantId`, `ManagedFundId`, `AccountId`, `Kind`, `Form?`, `RequestedAmount?`, `RequestedUnits?`, `PricingDay`, `FirstPricingDay`, `CutOffAt`, `Status`, `Units?`, `Price?`, `Amount?`, `AllUnits`, `DealtAt?`, `TransactionId?`, `UnitRegisterLineId?`, `DealingSettlementId?`, `RejectedReason?`, the people and the times of entry and of cancellation, `Memo?`, `RowVersion`. `EnterApplication(...)`, `EnterRedemption(...)`; `Cancel(by, now)` holds R11; `MoveTo(pricingDay)` holds R18; `WorkOut(price, settings, held, dp)` holds R15 and R16 and returns what to post, or nothing when there is no unit to move; then `MarkDealt(deal, transactionId, unitRegisterLineId, at)` or `Reject(reason)` (R17); `AttachSettlement(...)`. Raises `DealingInstructionDealt` |
| `DealingInstructionKind` | enum (new) | `Application = 0`, `Redemption = 1` |
| `RedemptionForm` | enum (new) | `Units = 0`, `Amount = 1`, `All = 2` |
| `DealingInstructionStatus` | enum (new) | `Waiting = 0`, `Dealt = 1`, `Cancelled = 2`, `Rejected = 3` |
| `DealingRejectedReason` | enum (new) | `NoUnits = 0` |
| `DealingRules` | static (new) | `PricingDayFor(enteredAt, pricing days and settings)` and `CutOff(day, cutOffTime)` (R5); `UnitsFor(amount, price, decimals)`, which rounds down; `Redeem(form, requested, price, held, minimumHolding, unitDecimals, dp)`, which gives the units, the money and `allUnits` (R15, R16); `ReservedUnits(waiting redemptions, held)` (R10). No I/O |
| `DealingSettlement` | aggregate (new) | `TenantId`, `ManagedFundId`, `PricingDay`, `Direction`, `Currency`, `Amount`, the paying and the receiving bank account (a client money account and a fund bank account, by direction), `Reference`, `Status`, `Failure?`, `PaidAt?`, `ReceivedAt?`, `RowVersion`. `ForApplications(...)`, `ForRedemptions(...)`; `StartPayment(...)`, `EnsureCanBePaid()`, `MarkPaid(at)`, `MarkReceived(at)`, `RejectPayment()`, `ReturnPayment()` hold R24 to R29. A new `Redemptions` settlement is `AwaitingCash` until its payment is started. `Completed` if and only if both times are set |
| `DealingDirection`, `DealingSettlementStatus`, `DealingSettlementFailure` | enums (new) | `Applications = 0`, `Redemptions = 1`. `AwaitingCash = 0`, `AwaitingPayment = 1`, `AwaitingReceipt = 2`, `PaymentFailed = 3`, `Completed = 4`. `NoBankAccount = 0`, `PaymentRejected = 1`, `PaymentReturned = 2` |
| `UnitPricingSettings` | aggregate (MF3) | `CutOffTime` (`TimeOnly`), `MinimumApplicationAmount`, `MinimumHoldingUnits` (R4) |
| `UnitRegisterLine` | entity (MF3) | `Reason`, `DealingInstructionId?`, `TransactionId` (R19). `Issue(...)` and `Cancel(...)` take them |
| `UnitRegisterLineReason` | enum (new) | `Application = 0`, `Redemption = 1`. Later items add theirs |
| `ManagedFund` | aggregate (MF1) | `DealtThrough` (`DateOnly?`). `MarkDealt(day)`: only to `PricedThrough`. `MarkValued` and `MarkPriced` are refused unless `DealtThrough` equals `PricedThrough` (R13) |
| `Transaction` | aggregate (existing) | `PostUnitIssue(...)`, `PostUnitCancellation(...)`; `TransactionUnitDealingDetail` (R21) |
| `TransactionType` | enum (existing) | `UnitIssue`, `UnitCancellation`, each with the next free value |
| `TransactionSourceKind` | enum (existing) | `DealingInstruction`, `DealingSettlement`, each with the next free value |
| `FundValuationLineKind` | enum (MF2) | `ApplicationsReceivable` (asset), `RedemptionsPayable` (liability), each with the next free value (R32) |
| `UnitPriceHoldReasons` | flags enum (MF3) | `ValueWithoutUnits = 16` (R33) |
| `OutgoingPaymentKind` | enum (existing) | `DealingSettlement`, with the next free value: `ForDealingSettlement(settlement, payingAccount)` |
| `StatementLineMatchMethod`, `UnmatchedReason` | enums (existing) | `DealingSettlement`; `FundHasUnit`. Each with the next free value |
| `ReconciliationItemKind` | enum (existing) | `UnitDealingUnsettled` (Timing), with the next free value |
| `AvailableCash`, the unsettled cash of an Account | existing | Count R9, R25 and R30 |
| `ValuationRun` | aggregate (existing) | Two counts more (R22) |

```text
one fund with a unit, run through D                                  (fund-units R34, step 2)
  DealtThrough < PricedThrough ?      -> the dealing step of PricedThrough        (R13)
  for d = ValuedThrough + 1 .. D:
      ValuedThrough == PricedThrough == DealtThrough ?   no -> stop: the fund waits   (R13)
      one database transaction: the fund valuation of d, with the lines of R32;
                                the price of d                                (fund-units R34)
      price of d is Held ?            -> stop: the fund waits                   (fund-units R35)
      the dealing step of d:                                                    (R13)
          Published -> each Waiting instruction with PricingDay <= d, in Id order,
                       one database transaction each: Dealt (R15, R16) or Rejected (R17)
          no price  -> each such instruction moves to the next pricing day      (R18)
          one database transaction: the settlements of d (R23 to R25), MarkDealt(d)
      failure -> roll back that instruction, log, stop this fund                (R22)
```

Invariants:

- An instruction names a Custodial account of a Customer and a fund of the same Tenant, in the fund's base currency.
- An application has a requested amount and no form. A redemption has a form, and the requested field of that form.
- A `Dealt` instruction has units, a price, an amount, one Transaction and one register line; it has a dealing settlement if and only if its amount is above 0. No other instruction has any of them.
- The pricing day of a `Dealt` instruction has a `Published` unit price, and its price is that record's.
- A `Waiting` application reserves its amount as cash of its Account. The reserved units of an Account in a fund are at most the units it holds.
- `DealtThrough` is `PricedThrough` or the day before it. No `Waiting` instruction has a pricing day on or before `DealtThrough`.
- A fund has at most one dealing settlement per pricing day and direction. Its amount is the sum of the amounts of its instructions, and above 0.
- A dealing settlement has at most one open payment. A `Redemptions` settlement has at most one `TransferOut` that is not reversed, and an `Applications` settlement at most one `TransferIn`.
- A register line with the reason `Application` or `Redemption` names its instruction.

Domain events:

- `DealingInstructionDealt`: `TenantId`, the PublicId of the instruction, `OccurredAt`. Handled by the Unit Confirmation (R38).

Update [domain-model.md](../domain-model.md) in the same change.

---

## 6. Database

| Table | Change | Index / FK |
| --- | --- | --- |
| `DealingInstructions` | add (columns below) | PK `Id`. UQ `PublicId`. UQ `(TenantId, Id)`. FK `(TenantId, ManagedFundId)` → `ManagedFunds`, `(TenantId, AccountId)` → `Accounts`, `(TenantId, TransactionId)` → `Transactions`, `(TenantId, DealingSettlementId)` → `DealingSettlements`, the two people → `Users (TenantId, Id)`; `UnitRegisterLineId` → `UnitRegisterLines`. Index `(ManagedFundId, Status, PricingDay)`; index `(TenantId, AccountId, Status)`; index `(DealingSettlementId)` |
| `DealingSettlements` | add (columns below) | PK `Id`. UQ `PublicId`. UQ `(TenantId, Id)`. UQ `(ManagedFundId, PricingDay, Direction)`. UQ `(TenantId, Reference)`. FK `(TenantId, ManagedFundId)` → `ManagedFunds`, `(TenantId, ClientMoneyAccountId)` → `ClientMoneyAccounts`, `(TenantId, FundBankAccountId)` → the fund bank accounts of [managed-funds.md](managed-funds.md) §6. Index `(TenantId, Status)` A third `Direction`, 2, which may await cash ([fund-pricing-errors.md](fund-pricing-errors.md) §6; accepted 2026-12-27, landed 2026-12-27). |
| `TransactionUnitDealingDetails` | add: `TransactionId` (PK, FK), `TenantId`, `ManagedFundId`, `PricingDay date`, `UnitPrice decimal(18,8)`, `Units decimal(18,8)` | One row per `UnitIssue` and `UnitCancellation`, as the other details of a Transaction |
| `UnitPricingSettings` | alter. Add `CutOffTime time(0) NOT NULL DEFAULT '02:00'`, `MinimumApplicationAmount decimal(18,4) NOT NULL DEFAULT 0`, `MinimumHoldingUnits decimal(18,8) NOT NULL DEFAULT 0` | CHECK each of the two amounts `≥ 0` |
| `UnitRegisterLines` | alter. Add `Reason int NOT NULL`, `DealingInstructionId int NULL`, `TransactionId int NOT NULL` | CHECK `Reason` 0–1. CHECK `DealingInstructionId IS NOT NULL` for the reasons 0 and 1. FK to `DealingInstructions` and `Transactions`. Unique filtered `(DealingInstructionId) WHERE DealingInstructionId IS NOT NULL`. The table is empty before this script, so the columns need no default A third reason, 2, names a compensation line in the place of an instruction ([fund-pricing-errors.md](fund-pricing-errors.md) §6; accepted 2026-12-27, landed 2026-12-27). |
| `ManagedFunds` | alter. Add `DealtThrough date NULL` | CHECK `DealtThrough IS NULL OR PricedThrough IS NOT NULL`. CHECK `DealtThrough IS NULL OR DealtThrough <= PricedThrough` |
| `FundValuationLines` | alter. Add `DealingSettlementId int NULL` | FK. The CHECK of the line's kinds and of what each names gains the two kinds |
| `UnitPrices` | alter | CHECK `HoldReasons` 0–31 |
| `OutgoingPayments` | alter. Add `DealingSettlementId int NULL` | FK. The CHECK "exactly one of" gains the arm of the kind `DealingSettlement`. Unique filtered: one open payment per settlement |
| `BankStatementLines` | alter. Add `DealingSettlementId int NULL` | FK. `CK_BankStatementLines_Match` gains its arm |
| `ValuationRuns` | alter. Add `InstructionsDealt`, `InstructionsRejected`, each `int NOT NULL DEFAULT 0` | CHECK each `≥ 0` |
| `BankReconciliations` | alter. Add `OpenDealingSettlementsCount int NOT NULL DEFAULT 0`, `OpenDealingSettlementsAmount decimal(18,4) NOT NULL DEFAULT 0` (R35) | |
| `BankReconciliationItems` | alter | CHECK `Kind` gains the new kind |
| `Reports` | insert the catalog row of R37 | |

`DealingInstructions`:

| Column | Type | Null | Notes |
| --- | --- | --- | --- |
| Id | int identity | no | |
| PublicId | uniqueidentifier | no | |
| TenantId | int | no | Tenant query filter |
| ManagedFundId, AccountId | int | no | |
| Kind | int | no | CHECK 0–1 |
| Form | int | yes | CHECK 0–2. Set if and only if `Kind = 1` (CHECK) |
| RequestedAmount | decimal(18,4) | yes | CHECK `> 0`. Set for an application and for the form `Amount` only (CHECK) |
| RequestedUnits | decimal(18,8) | yes | CHECK `> 0`. Set for the form `Units` only (CHECK) |
| PricingDay, FirstPricingDay | date | no | CHECK `PricingDay >= FirstPricingDay` |
| CutOffAt | datetimeoffset | no | The cut-off of the first pricing day |
| Status | int | no | CHECK 0–3 |
| Units, Price | decimal(18,8) | yes | |
| Amount | decimal(18,4) | yes | |
| AllUnits | bit | no | Default 0 |
| DealtAt | datetimeoffset | yes | `Units`, `Price`, `Amount`, `DealtAt`, `TransactionId` and `UnitRegisterLineId`: all set when `Status = 1`, all null otherwise (CHECK) |
| TransactionId | int | yes | |
| UnitRegisterLineId | bigint | yes | |
| DealingSettlementId | int | yes | CHECK null unless `Status = 1` |
| RejectedReason | int | yes | Set if and only if `Status = 3` (CHECK) |
| EnteredByUserId, EnteredAt | int, datetimeoffset | no | |
| CancelledByUserId, CancelledAt | int, datetimeoffset | yes | Both set if and only if `Status = 2` (CHECK) |
| Memo | nvarchar(200) | yes | |
| RowVersion, audit | | | |

`DealingSettlements`:

| Column | Type | Null | Notes |
| --- | --- | --- | --- |
| Id | int identity | no | |
| PublicId | uniqueidentifier | no | |
| TenantId | int | no | Tenant query filter |
| ManagedFundId | int | no | |
| PricingDay | date | no | |
| Direction | int | no | CHECK 0–1 |
| Currency | char(3) | no | The fund's base currency |
| Amount | decimal(18,4) | no | CHECK `> 0` |
| ClientMoneyAccountId, FundBankAccountId | int | yes | The two bank accounts; which pays is the direction's. One or both are null only with the failure `NoBankAccount` (CHECK) |
| Reference | varchar(18) | no | |
| Status | int | no | CHECK 0–4. CHECK `Status <> 0 OR Direction = 1` |
| Failure | int | yes | CHECK 0–2. Set if and only if `Status = 3` (CHECK) |
| PaidAt, ReceivedAt | datetimeoffset | yes | CHECK `Status = 4` if and only if both are set |
| RowVersion, audit | | | |

Every FK is RESTRICT. No back-fill beyond the defaults: no fund has a unit before the script of [fund-units.md](fund-units.md), `DealtThrough` starts `null`, and a fund whose unit is set up before this script runs gets `DealtThrough` = `PricedThrough` from the script. Held by the domain and the application, since they span rows or need a read: the scope of an instruction's Account; the reservations; that a settlement's amount is the sum of its instructions; that a register line and its Transaction carry the same units.

Script: `database/schema/0107_fund_dealing.sql`. It runs after the script of [fund-units.md](fund-units.md) §6.

Update [database-design.md](../database-design.md) in the same change. Do not add EF migrations.

---

## 7. Application use cases

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Command | `EnterDealingInstruction` (new) | PublicId | R1, R5 to R10 |
| Command | `CancelDealingInstruction` (new) | none | R1, R11 |
| Query | `GetDealingInstructions`, `GetDealingInstructionById` (new) | list envelope, item | R1, R41, R42 |
| Query | `GetDealingFunds` (new) | list envelope | R1, R43 |
| Service | `DealFundDay` (new): the dealing step of one fund and day | counts | R13 to R23 |
| Service | `StoreFundValuations`, `PriceFundDay`, `RunValuations` (existing, MF2 and MF3) | | R13, R32, R33 |
| Command | `PayDealingSettlement` (new) | none | R1, R25 |
| Query | `GetDealingSettlements`, `GetDealingSettlementById` (new) | list envelope, item | R1, R44 |
| Service | The send step and the line processing of the bank job (existing) | | R26 to R29, R34 |
| Service | `ReconcileClientMoneyAccount` (existing) | | R35 |
| Handler | `QueueUnitConfirmation`, of `DealingInstructionDealt` (new), and the report's generator | execution | R37 to R39 |
| Command | `RequestAccountClosure`, `AssignPortfolio`, the plain close of an Account, `ReverseTransaction` (existing) | | R36, R21 |
| Command | The routes of the pricing settings and `SetUpFundUnit` (MF3) | | R4 |

The feature folder is `src/Application/ManagedFunds/Dealing/`. The report is in `src/Application/Reports/` with the other catalog reports.

Where each rule lives:

| Rule | Where |
| --- | --- |
| The pricing day and the cut-off of an instruction (R5) | `DealingRules`, with the clock read once in the command |
| The units of an application and the units and the money of a redemption (R15, R16) | `DealingRules` and `DealingInstruction` in Domain. The Application reads the price, the holding and the settings and passes them in |
| The reservations (R9, R10, R25) | The sums that `AvailableCash` and the account item already read, under the Account lock |
| In order, and before the next day (R13) | `ManagedFund.MarkDealt`, and the guards of `MarkValued` and `MarkPriced` |
| The booking time (R20) | The platform time in `DealFundDay`. No call to the rules of an outside date |
| The lines of a fund valuation (R32) | The builder of the lines in `StoreFundValuations` |
| The line of a bank that belongs to a settlement (R27 to R29) | The classification of a statement line, beside the rules of a trade settlement |

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| GET, POST | `/dealing-instructions` | `dealing-instructions.read`; `dealing-instructions.place` | 200 envelope; 201 `{ "id" }` | 400 / 401 / 403 / 404 / 409 |
| GET | `/dealing-instructions/{id}` | `dealing-instructions.read` | 200 item | 401 / 403 / 404 |
| POST | `/dealing-instructions/{id}/cancel` | `dealing-instructions.place` | 204 | 400 / 401 / 403 / 404 / 409 |
| GET | `/dealing-funds` | `dealing-instructions.read` | 200 envelope | 401 / 403 |
| GET | `/managed-funds/{id}/dealing-settlements` | `managed-funds.read` | 200 envelope | 400 / 401 / 403 / 404 |
| GET | `/managed-funds/{id}/dealing-settlements/{settlementId}` | `managed-funds.read` | 200 item | 401 / 403 / 404 |
| POST | `/managed-funds/{id}/dealing-settlements/{settlementId}/pay` | `managed-funds.manage` | 204 | 400 / 401 / 403 / 404 / 409 |

List envelope: `{ items, page, pageSize, totalCount }`; page default 1, pageSize default 20 max 100.

No route deals an instruction, writes a register line or creates a `UnitIssue` or a `UnitCancellation`. Neither BFF proxies the routes of this slice (MF6).

### 8.1 Bodies

An application, `POST /dealing-instructions`:

```json
{
  "kind": "Application",
  "managedFundId": "5d0c1b7e-3a52-4f0e-9c1d-7b2e4a6f8c10",
  "accountId": "<account publicId>",
  "amount": 10000.00,
  "memo": "First investment, agreed at the review of 12 February"
}
```

A redemption: `{ "kind": "Redemption", "managedFundId": "…", "accountId": "…", "form": "Units", "units": 12345.6789 }`, or `"form": "Amount", "amount": 5000.00`, or `"form": "All"`.

The item, `GET /dealing-instructions/{id}`, of A1 of §1.1 on 2027-02-18:

```json
{
  "id": "<instruction publicId>",
  "kind": "Application",
  "status": "Dealt",
  "managedFundId": "5d0c1b7e-3a52-4f0e-9c1d-7b2e4a6f8c10",
  "managedFundName": "North Balanced Fund",
  "symbol": "NBF",
  "accountId": "<account publicId>",
  "accountName": "Morgan custodial NZD",
  "customerId": "<user publicId>",
  "customerName": "Morgan Tane",
  "currency": "NZD",
  "form": null,
  "requestedAmount": 10000.00,
  "requestedUnits": null,
  "pricingDay": "2027-02-15",
  "firstPricingDay": "2027-02-15",
  "cutOffAt": "2027-02-15T02:00:00Z",
  "canCancel": false,
  "units": 9245.5621,
  "price": 1.0816,
  "amount": 10000.00,
  "allUnits": false,
  "enteredAt": "2027-02-15T01:30:12Z",
  "enteredBy": { "id": "<user publicId>", "name": "Avery Adviser" },
  "memo": "First investment, agreed at the review of 12 February",
  "dealtAt": "2027-02-17T13:00:41Z",
  "settled": true,
  "transactionId": "<transaction publicId>",
  "dealingSettlementId": "<settlement publicId>",
  "rejectedReason": null,
  "cancelledBy": null,
  "cancelledAt": null,
  "documents": { "confirmation": { "executionId": "<execution publicId>", "status": "Succeeded" } },
  "rowVersion": "<base64>"
}
```

Cancel and pay: `{ "rowVersion": "<base64>" }`.

A dealing settlement, `GET /managed-funds/{id}/dealing-settlements/{settlementId}`, S3 of §1.1 on 2027-02-18 at 13:02:

```json
{
  "id": "<settlement publicId>",
  "pricingDay": "2027-02-16",
  "direction": "Redemptions",
  "currency": "NZD",
  "amount": 13395.06,
  "instructionCount": 1,
  "reference": "DS-8A41C09D2E7B",
  "status": "AwaitingPayment",
  "failure": null,
  "paidAt": null,
  "receivedAt": null,
  "payingAccount": { "kind": "FundBankAccount", "id": "<publicId>", "accountName": "North Balanced Fund NZD", "accountNumber": "****4410" },
  "receivingAccount": { "kind": "ClientMoneyAccount", "id": "<publicId>", "accountName": "Demo Wealth client money NZD", "accountNumber": "****7702" },
  "instructions": [
    { "id": "<instruction publicId>", "accountName": "Jordan custodial NZD", "customerName": "Jordan Lee", "amount": 13395.06 }
  ],
  "payments": [
    { "status": "Pending", "attempts": 0, "lastFailure": null, "createdAt": "2027-02-18T13:00:09Z" }
  ],
  "rowVersion": "<base64>"
}
```

A line of the fund valuation of 2027-02-17 ([fund-valuation.md](fund-valuation.md) §8.1), of the new liability kind:

```json
{
  "kind": "RedemptionsPayable",
  "side": "Liability",
  "accountId": "<fund account publicId>",
  "accountName": "North Balanced Fund NZD",
  "currency": "NZD",
  "amount": 13395.06,
  "status": "Counted",
  "fx": null,
  "value": 13395.06,
  "dealingSettlementId": "<settlement publicId>",
  "pricingDay": "2027-02-16",
  "direction": "Redemptions"
}
```

A fund of `GET /dealing-funds`, on 2027-02-18 at 14:00:

```json
{
  "managedFundId": "5d0c1b7e-3a52-4f0e-9c1d-7b2e4a6f8c10",
  "name": "North Balanced Fund",
  "baseCurrency": "NZD",
  "instrumentId": "<instrument publicId>",
  "symbol": "NBF",
  "lastPrice": { "date": "2027-02-16", "price": 1.0850 },
  "heldDate": null,
  "nextPricingDay": "2027-02-19",
  "nextCutOffAt": "2027-02-19T02:00:00Z",
  "cutOffTime": "02:00",
  "minimumApplicationAmount": 0.00,
  "minimumHoldingUnits": 0.0000,
  "priceDecimals": 4,
  "unitDecimals": 4
}
```

### 8.2 Errors

No problem code is added to [api-design.md](../api-design.md) §4.2. `customer_restricted`, `disabled`, `account_not_eligible` and `stale_row_version` are used as they are. Every other refusal is ordinary validation (400 with `errors`).

| Case | Answer |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| A SystemAdmin on `/dealing-instructions` or `/dealing-funds`; a Customer or a ComplianceOfficer on a write | 403 |
| An Adviser or a Customer on a route under `/managed-funds` | 403 |
| A caller of a disabled Tenant | 403 |
| An Account outside the caller's scope; an instruction of another Customer, for a Customer or another Adviser; a fund or an instruction of another Tenant; an unknown id | 404, not 403 |
| A fund that is closed, has no unit, has no open account or no active bank account in its base currency | 400 `errors.ManagedFundId` |
| An Account that is a fund's, External, in another currency, closed or closing | 400 `errors.AccountId`, or the message of the rule it comes from |
| A Disabled Customer; a restricted Customer on an application | 400 `disabled` / `target=user`; 400 `customer_restricted` |
| An application on an account that follows a portfolio | 400 with the message of the portfolio trade lock |
| An amount of 0 or less, with too many decimals, below the least application, or above the withdrawable cash | 400 `errors.Amount` |
| Units of 0 or less, with too many decimals, or above the available units | 400 `errors.Units` |
| A field that does not belong to the kind or the form; a missing or unknown `form` | 400 `errors` at the field |
| A second redemption while one of the form `Amount` or `All` waits, and one of those two while any waits | 400 under the empty `errors` key |
| A missing `Idempotency-Key`; the same key with another body | 400; 409 |
| A cancel after the cut-off, or of an instruction that is not `Waiting` | 400 under the empty `errors` key |
| A pay of a settlement that is not `AwaitingCash` or `PaymentFailed`, or that the fund account cannot pay | 400 `errors.Status` |
| A missing `rowVersion`; a stale one | 400; 409 `stale_row_version` |
| A hand reverse of a `UnitIssue` or a `UnitCancellation` | 400 under the empty `errors` key |
| A match by hand of a receipt to an account of a fund that has a unit | 400 `errors.AccountId` |
| A portfolio assigned to an account that holds units | 400 `account_not_eligible` |

Cross-tenant or wrong-collection id → **404**, not 403.

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these rules.

---

## 9. UI

The forms, the instructions and the settlements are [adviser-portal-fund-dealing.md](../adviser-portal/adviser-portal-fund-dealing.md), the Customer's view is [customer-portal-fund-units.md](../customer-portal/customer-portal-fund-units.md), and the counts of a run are [back-office-managed-funds.md](../backoffice/back-office-managed-funds.md), all accepted and landed 2026-12-27; each names the prefixes its BFF gains. The compensation lines of a dealing settlement and the unit dealing detail of a compensation are drawn by [adviser-portal-fund-pricing-errors.md](../adviser-portal/adviser-portal-fund-pricing-errors.md) (accepted and landed 2026-12-29). What follows is what this slice did.

None in this slice. The forms to enter an application and a redemption, the list of instructions, the settlements of a fund and the Customer's view of units and confirmations are MF6 (roadmap MF6, Q19). The routes of this slice are called from Scalar and from tests.

Pages that exist show what they already show. The holdings, the valuation and the net worth of a Customer list the units as a holding. The transaction page shows a `UnitIssue` and a `UnitCancellation` with their legs and no section for the unit dealing detail until MF6. The Customer Statement prints both (§12). The Reports History of both portals leaves a Unit Confirmation out, as it leaves out every report made by an event ([trade-confirmation.md](trade-confirmation.md) R26).

### 9.1 Seeds and hosting

- No change to `webapi --seed-demo`, `TestSeed`, the Development smoke seed or the rich seed, except the catalog row of R37, which the script inserts, and its grant to the demo firm where the trade confirmation is granted. No seeded Tenant has a fund ([managed-funds.md](managed-funds.md) §9.1). MF6 seeds a fund with unit holders.
- The script of §6 runs with the schema applicator on the next start of `webapi` or `worker`.
- No setting of a host, no AppHost resource, no secret, no job and no queue. The daily job `valuation-run` deals. The bank job sends and matches. The outbox delivers the event.
- The simulator's bank gets the rule of R31. Its control surface and its party surface keep their routes.

---

## 10. Tests

The tests are the executable form of §4; §13 says where each part is tested. The feature partition is `ManagedFunds`. The slice changes the valuation run, the bank job, the bank reconciliation, the reports, account closure and the portfolio assignment, so their partitions run with it, and all of `Simulator.Tests`. The new functional fixtures are `[Parallelizable]`. No page changes, so there is no portal test.

The example of §1.1 is in the future, and no run values a day that is not final. The functional tests replay it on past days with the same amounts, and every price, unit count and net asset value it prints is asserted. No route enters an instruction for a day of the past, so the tests of the dealing step store theirs through `DealingInstruction` itself.

---

## 11. Locked in this spec

No new ADR. [ADR 0023](../adr/0023-accounts-of-a-managed-fund.md) decision 5 keeps the pools apart, and this slice is the first to move money between two of them, by a payment between two bank accounts. [ADR 0022](../adr/0022-derived-cost-restated-in-place.md) rule 14 and the open days of [outside-date-booking.md](outside-date-booking.md) decide R20.

| Item | Lock |
| --- | --- |
| The instruction | An application by amount; a redemption by units, by amount or of all; entered by an Adviser or a TenantAdmin, by one person |
| Who may invest | A Customer of the Tenant, through an Open Custodial account in the fund's base currency |
| The price | That of the first pricing day whose cut-off is after the entry; cancel until the cut-off |
| Settings | Three fields more on the pricing settings: the cut-off time, the least application, the least holding |
| Rounding | An application down in units; a redemption down in money, or up in units when it is by amount |
| Dealing | In the valuation run, after the price of the day and before the next day of the fund; `dealtThrough` |
| The ledger | `UnitIssue` and `UnitCancellation`, booked at the platform time, with the pricing day in their detail |
| The register | A line per deal, dated on the pricing day, with a reason and its instruction |
| The money | One dealing settlement per fund, pricing day and direction; a payment through the bank port; the fund's entry from the bank's line |
| The fund's cash | A redemption settlement reserves it; without enough, it waits for a person |
| The net asset value | Two kinds of line, from the day after the pricing day until the money is booked |
| A fund with no unit on issue | A held price when an application waits and the fund holds something |
| Deposits by reference | Not matched to a fund that has a unit |
| The document | A Unit Confirmation per dealt instruction, made by the event, whatever the Customer chose |
| Permissions | `dealing-instructions.read`, `dealing-instructions.place` |
| Script | One: two tables, a detail table, columns on eight tables, a catalog row |
| Ports, jobs, pages, seeds | None |

### What was read for this spec

Read on 2026-12-25, from the local copies in `laws/` (roadmap §11, S3, S4, S12). The platform administers and the firm manages (roadmap P1): how units are issued and redeemed is the firm's governing document, and nothing below makes the platform's flow that document.

| What this spec does | What was read |
| --- | --- |
| The money of an application stays in the Customer's account, in the client money account, until the units are issued (R9, R15) | Financial Markets Conduct Act 2013, section 87, in full: money paid "to acquire the financial products" is held "in trust for A until … the financial products are issued or transferred", or "the money is repaid to A"; and money that needs to be repaid is repaid "as soon as practicable and, in any event, no later than 1 month after the obligation to repay arises". On the platform a cancelled or rejected application never left the Customer's account. The "prescribed manner" of section 87(3)(a) was not read |
| A document for each issue and each redemption (R37, R38) | Section 100 of the Act, in full: an issuer "must, in the prescribed circumstances, provide to a product holder either the financial product or confirmation information". Financial Markets Conduct Regulations 2014, regulation 65(1): the circumstances are "when a regulated product is issued to a person (other than a wholesale investor)", when it is transferred, and "when a regulated product held by a person … is redeemed". Regulation 66(1): "The issuer of the regulated product must provide the confirmation information to the product holder" |
| What the document prints (R39) | Regulation 67(2): the information must "include a brief description of the transaction and the parties to the transaction", "identify the financial products involved", "state the price per financial product if known at the relevant time", "state the number or amount of financial products", "state any fees or costs deducted if known at the relevant time", "state the total amount paid or payable for the transaction if known at the relevant time" and "state the date of the transaction". Regulation 67(1) asks for what the holder needs "to have a reasonable understanding of the nature of the transaction"; that judgement is the firm's |
| The document is made when the instruction is dealt, and the platform sends nothing (R37, R38) | Regulation 68(1): the information is provided "by making it available through an electronic facility on a substantially continuous basis (but only if the product holder has agreed to this method)", or each half year for a continuous issue with the holder's agreement, or by giving or sending it "not later than 5 working days after a financial product is issued or transferred or redeemed". The platform holds no agreement of a Customer to a method and counts no working days (roadmap Q23) |
| An instruction is fixed before a cut-off and dealt at a price worked out later (R5, R11, R14) | International Organization of Securities Commissions, "Principles for the Valuation of Collective Investment Schemes", May 2013, principle 9, as read for MF3: "The purchase and redemption of CIS interests generally should not be effected at historic NAV", with its text on forward pricing and cut-off times. Not read again |
| One person enters an instruction; nobody changes one after the cut-off (R2, R11) | Section 143 of the Act, as the roadmap summarises it: the manager must "treat the scheme participants equitably". Not read again |

Not read for this spec: the regulations made under section 87(3)(a) on how application money is dealt with while it is held in trust; regulation 5(5A) on who is a wholesale investor; regulations 69 and 70, which are about KiwiSaver and superannuation schemes; the rules of the Act on a redemption that a scheme cannot pay and on the suspension of redemptions, if any, and the regulator's guide on liquidity risk (roadmap §11.1; candidate MF16); the Anti-Money Laundering and Countering Financing of Terrorism Act 2009 for a transaction between a Customer and the firm's own fund. No amendment made after the versions of the local copies was checked.

Nothing read gives a cut-off time, a least application or a least holding. R4 gives starting values, and each is the platform's choice.

### Points confirmed

Each point states the recommendation, written into the rules above, and the alternative. All thirty-two were confirmed as recommended on 2026-12-26, with the acceptance. Points 1 and 2 are answers of the roadmap's §8, Q5 and Q9, confirmed with them.

1. **Who may invest** (R8; roadmap Q5). Recommended: as the roadmap, a Customer of the fund's Tenant through an Open Custodial account in the fund's base currency, with the refusals of a buy order for an application. Alternative: none seen inside the plan; others are candidate MF17.
2. **The cut-off is a time of day in UTC, and an instruction can be cancelled until it** (R4, R5, R11; roadmap Q9). Recommended: as the roadmap. The starting value is 02:00 UTC, the early afternoon in New Zealand; nothing read gives a time. Alternative: a cut-off at 00:00 only, so that nothing entered on a day gets that day's price.
3. **The dealing settings are three fields more on the pricing settings row** (R4). Recommended: one dated row per fund and day, one set of routes. [fund-units.md](fund-units.md) has landed, so its row grows in the script of this slice. Alternative: a second dated table with routes of its own.
4. **A `UnitIssue` and a `UnitCancellation` are booked at the platform time, not on the pricing day** (R20; roadmap MF4 "Also decide", refined). Recommended: the platform time. The pricing day is two days back at the earliest, and no such day is open for a booking on a Custodial account; the register line and the detail carry the pricing day. The cost: between its pricing day and its deal a redemption is still valued as units in the stored valuations of the account, at each day's price. Alternative: book on the pricing day, which needs an exception to the open days for one flow, and every stored result of the account (its valuation, its interest accrual, its advisory fee accrual) to wait for the deal.
5. **Dealing is a step of the valuation run, and the fund waits for it** (R13). Recommended: `dealtThrough`, so that the order "price, deal, next day" holds whatever fails. Alternative: dealing in the database transaction that publishes the price, which puts every deal of a day into one transaction and into the request of a TenantAdmin who releases a held price.
6. **A decision of a TenantAdmin on a held price deals nothing by itself** (R13). Recommended: the next run deals, and `POST /valuation-runs` deals at once. Alternative: the decision queues a run.
7. **An application is rounded down in units and the Customer pays the whole amount** (R15; roadmap Q8). Recommended: as the roadmap. Alternative: the Customer pays only the worth of the units, and the rest stays as cash in the account.
8. **A redemption has three forms** (R10, R16; roadmap MF4). Recommended: `Units`, `Amount` and `All`. `All` cancels what the account holds when it is dealt, which a number typed two days before cannot promise once MF9 cancels units for tax. Alternative: `Units` and `Amount` only, as the roadmap names them.
9. **A redemption by amount cancels units rounded up and pays the amount; one that asks for more than is held takes all** (R16). Recommended: the Customer who asks for money gets that money, and nothing is rejected for a price that moved. Alternative: a redemption by amount that the holding cannot cover is rejected.
10. **Reserved units** (R10). Recommended: a redemption by units reserves its units; one by amount or of all reserves the whole holding, so no second redemption is taken beside it. Alternative: at most one waiting redemption per account and fund, whatever its form.
11. **The least application and the least holding are settings that start at 0** (R4, R9, R16; roadmap MF4 "Also decide"). Recommended: both as settings; a redemption that would leave less than the least holding takes all, when it is dealt. Alternative: a refusal when the instruction is entered, which a redemption by amount cannot be tested for.
12. **An application needs withdrawable cash** (R9). Recommended: the money will leave the Customers' bank account, so unsettled cash from a sale cannot fund it, as it cannot fund a withdrawal. Alternative: available cash, as a buy order.
13. **One person, for an application and for a redemption** (R2; roadmap MF4 "Also decide"). Recommended: as the roadmap for an application, and the same for a redemption, whose money returns to the Customer's own Custodial account. The fund's own bank account is set by a SystemAdmin and never edited ([managed-funds.md](managed-funds.md) R17), so it has no change for a second person to check. Alternative: a second person for a redemption.
14. **Nothing is checked again when an instruction is dealt** (R15, R17). Recommended: who may invest is decided at entry; a Customer who is disabled or restricted afterwards is still dealt, as a live order is still filled. Alternative: a rejection at dealing.
15. **An instruction of a day with no price moves to the next pricing day** (R18; [fund-units.md](fund-units.md) R31, R48). Recommended: the next pricing day after it, and no new right to cancel. Its closes may be known to the person who passes the day over; that person decides for the firm, with a reason that is kept. Alternative: the first pricing day whose cut-off has not passed when the day is passed over, which is forward again and later.
16. **The register line gets a reason and its instruction** (R19; [fund-units.md](fund-units.md) R13). Recommended: `Application` and `Redemption`, with room for the reasons of MF7 and MF9.
17. **Two Transaction types that later items reuse** (R21; roadmap MF4 "Changes"). Recommended: `UnitIssue` and `UnitCancellation`, with a cash leg that may be absent, so that a compensation and a tax cancellation need no third and fourth type. Alternative: `UnitApplication` and `UnitRedemption`, with new types later.
18. **A deal is no external flow of the account** (R21). Recommended: as a buy and a sell: the Customer's money did not leave the Customer. Alternative: a flow out and a flow in, which would take the fund out of the Customer's return.
19. **The money moves by a dealing settlement per fund, pricing day and direction** (R23). Recommended: one payment for the applications and one for the redemptions of a day. Alternative: a payment per instruction, with as many bank lines as instructions.
20. **Applications and redemptions are not netted** (R23). Recommended: two payments, so that each bank account's line equals one sum of entries. Alternative: one net payment, which needs less cash in the fund on a day with both.
21. **The fund's entry follows the bank's line; the Customers' entries are made at the deal** (R15, R16, R27, R28; roadmap MF4 "Also decide"). Recommended: the Customers' cash moves when units do, so their accounts are continuous, and the fund account's cash moves when its bank account does, so the fund's bank reconciliation has no item for it. The fund valuation counts the gap (R32). Alternative: the fund account is credited and debited at the deal too, which puts a timing item into the fund's reconciliation and needs no line in the fund valuation.
22. **A redemption that the fund's cash cannot pay is dealt, and its settlement waits for a person** (R25; roadmap MF4 "Also decide"). Recommended: as the roadmap: it waits, a person sees it, and the fund buys nothing meanwhile. Alternative A: the instruction is refused or not dealt, which lets the fund's cash decide who gets which price. Alternative B: the platform tries the payment again on every run.
23. **The money of a redemption is unsettled cash until it arrives** (R30). Recommended: it cannot be withdrawn before the client money account holds it, as the proceeds of a sale. Alternative: withdrawable at once, which would pay one Customer with the money of others.
24. **Two kinds of line in the fund valuation, from the day after the pricing day** (R32; [fund-valuation.md](fund-valuation.md) R30). Recommended: as MF2 planned, a line per settlement until its money is booked on the fund account.
25. **A price is held when an application waits for a fund that has no unit on issue and holds something** (R33; [fund-units.md](fund-units.md) §11 "Found while writing"). Recommended: the hold reason `ValueWithoutUnits`, released by one person. Alternative A: no check, and the first applicants own what the fund held. Alternative B: the units of a fund are set up only while the fund holds nothing.
26. **A deposit by reference is not matched to a fund that has a unit** (R34; [managed-funds.md](managed-funds.md) R22). Recommended: money comes into such a fund by an application. A firm that puts its own money in is a unit holder that is not a Customer, candidate MF17. Alternative: the deposit stays possible and the price counts it for the holders of that day.
27. **An application is refused on an account that follows a portfolio, and such an account is not assigned while it holds units** (R8, R36). Recommended: until candidate MF13 a rebalance cannot deal in units.
28. **The Unit Confirmation is made for every dealt instruction, whatever the Customer chose** (R38). Recommended: it is not an automatic report with a switch: the Regulations ask for confirmation of every issue and redemption. Alternative: an automatic report that is off by default, as the Trade Confirmation.
29. **The document prints the pricing day and the day of the deal, and names neither "the date of the transaction"** (R39). Recommended: both, with the sentence that the price was not known at entry. Which of the two the Regulations mean is not the platform's to say.
30. **Two permissions, and a Customer reads their own instructions** (R1, R42; roadmap Q19, Q20). Recommended: `dealing-instructions.read` and `.place`, with the scope of an order. Alternative: the permissions of orders, which a ComplianceOfficer does not hold.
31. **An Adviser reads a list of the funds that can be dealt in, and nothing else of a fund** (R43; [managed-funds.md](managed-funds.md) R2). Recommended: `GET /dealing-funds`. Alternative: `managed-funds.read` for an Adviser, which opens the fund's accounts and its register.
32. **The simulator's bank credits its own account when it is the payee** (R31). Recommended: without it no test and no showcase can settle a deal. Alternative: an operator adds the credit line by hand on the control surface.

Seven glossary terms are new, in [glossary.md](../glossary.md): **Application**, **Redemption**, **Dealing instruction**, **Cut-off**, **Dealing settlement**, **Reserved units** and **Unit Confirmation**.

### Found while writing

- **The roadmap's "postings carry that day" meets the open days.** A deal is made two days after its pricing day at the earliest, and [outside-date-booking.md](outside-date-booking.md) R7 says that no day before yesterday is ever open. Point 4.
- **Between its pricing day and its deal, a redemption's units are still in the stored valuations of the account.** Those days are valued at their own price, not at the money the Customer gets. Over the whole stretch the return of the account is right, because nothing flows. The advisory fee accrual of those days reads the same stored figure.
- **The register and the holdings differ by date, not by amount.** The register dates a line on the pricing day; the ledger books it two days later. The register check compares both as they stand and agrees ([fund-units.md](fund-units.md) R18). A read of the register as at a day and a stored valuation of that day can show different units for the days in between.
- **A held price holds the money of every waiting application.** The cash stays reserved in the Customers' accounts and no cancel is possible after the cut-off. A TenantAdmin can pass days over, which moves the instructions and frees nothing. A way to release them is part of a suspension, candidate MF16.
- **The example of fund-units starts with money in the fund and units on the register on the same day.** With this slice the 25 first holders would apply before the cut-off of 2027-02-01, be dealt at the launch price on 02-03, and the fund would hold their money from 02-03, with a receivable line on 02-02. Its numbers stay as a test of the division; its story is not how a fund starts once this slice lands.
- **A fund cannot invest the money of an application before it is dealt.** The firm's order of things is: the price, the deal, the payment, the order at the broker.
- **A cut-off after a market's close is not forward pricing.** The platform takes any time of day. The US close of a UTC date is known at about 21:00 UTC of that date, and the New Zealand close at about 04:45 UTC. R5 leaves the choice to the firm and says so.
- **The fund's available cash can be below 0** while a redemption settlement waits for cash. That is the mark that the fund owes more than it has, and it refuses a buy order by the rule that exists.
- **An executed payment of the simulator went nowhere.** It added a debit line on the paying account only (R31).
- **The compliance role counts its permissions.** [compliance-role.md](compliance-role.md) R9 says nineteen; `dealing-instructions.read` makes twenty.
- **A switch from one fund to another takes two instructions and about four days.** The money of the redemption is unsettled until it arrives, and an application needs withdrawable cash.
- **`cutOffAt` is the cut-off of the first pricing day.** An instruction that was moved keeps it, so `canCancel` stays `false`.

### Found while building

- **A redemption with no available unit is refused by the same message as one that asks for too many.** R10 names the message for `Units`. For `Amount` and `All` on an account whose units are all reserved, or that has none, it is `The account has 0 NBF available to redeem.` too.
- **The run takes the dealing step before anything else, not only for a fund with a day to value.** After a decision on a held price a fund can have a day to deal and none to value. Such a fund is in `fundsProcessed` (R22).
- **The unsettled cash of a redemption and the reserved cash of the fund are two sides of one settlement, and end at two different lines.** The fund's reservation ends at the debit line of its bank account (R27), and the Customer's cash becomes withdrawable at the credit line of the client money account (R28). Between the two the money is in neither, as it is between two banks.
- **A recall of a receipt that was matched to a settlement of either kind stopped the bank job.** The rule of a recalled deposit read the account of the match, and a line matched to a trade settlement has none. Such a recall line is now `Unmatched` with `RecallNotCovered`, for a trade settlement too.
- **A payment that comes back makes the item of a bank reconciliation appear again.** The debit line and its return add up to nothing, so the deals of that settlement are unsettled again (R35) until the next payment is matched.
- **A close of the fund's account reads three things in this order**: units on issue, waiting instructions, settlements that are not completed. The first that applies is the message (R36). The checks for no cash and no holding come before them, as for any account.

### Found at acceptance

- **The run of a bank reconciliation had no column for `openDealingSettlements`.** R35 records a count and a sum, and §6 did not name them. Two columns on `BankReconciliations` are added to §6, as trade settlement added its two.
- **The tax-year ledger knows no type for a unit.** [tax-year-events.md](tax-year-events.md) R9 gives no event for a type that is not in its table, so the units of a Customer would be missing from the year with nothing said. A `UnitIssue` is an `Acquisition` and a `UnitCancellation` a `Disposal`, as a `Buy` and a `Sell` are (R21). A unit is a New Zealand Instrument (`NotForeign`), so no figure of FIF income changes.
- **The guards of R13 come with the dealing step.** `MarkValued` and `MarkPriced` may wait for `dealtThrough` only once something moves it, so §13 builds the date first and the two guards with the step.
- **Some folders of §10 have other names in the code.** The performance tests are in `Performance/`, the statement's in `Reports/CustomerStatement/`, and the confirmation gets `Reports/UnitConfirmation/`.

Still open, not this slice:

- The pages, the estimate on the form, the BFF allow-lists and the seeds (MF6)
- The management fee, and its payment out of the fund (MF5)
- A deal at a wrong price has a spec: [fund-pricing-errors.md](fund-pricing-errors.md) (accepted 2026-12-27, landed 2026-12-27)
- Units cancelled for tax, and a waiting redemption beside them (MF9)
- A suspension of dealing, a spread, and a way to release the instructions of a fund whose price stays held (candidate MF16)
- A unit holder who is not a Customer, the firm's own money in its fund included (candidate MF17)
- A unit on an account that follows a portfolio (candidate MF13)
- What becomes of what a fund holds when no unit is on issue, beyond the question of R33

---

## 12. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-12-26). The rows marked "with the code" changed when it landed.

| Doc | Change |
| --- | --- |
| [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md) | §9 row 4: accepted. MF4: its spec and what it decided. §8: Q5 and Q9 are written as rules. MF4 "Also decide": the booking time as R20 refines it. MF5, MF6, MF7 and MF9: what R46 leaves to them. Candidate MF16: the release of waiting instructions. §5.1: the example deals at the platform time. §11: what was read again |
| [fund-units.md](fund-units.md) | R9 to R11, R46 and §8.1: the three dealing fields of a settings row. R13, R17, R45: the reason and the source of a line, and the first writer. R23, R28: the hold reason `ValueWithoutUnits` and its ways out. R33 to R35 and §5: `dealtThrough`, the dealing step in step 2, the third condition of the wait. R37: two counts more. R41: `dealtThrough` and `waitingInstructions`. R48: answered here. §6: the columns. History row |
| [fund-valuation.md](fund-valuation.md) | R13, R19, R26, R30 and §8.1: the two kinds of line, the liability side in use, what a line of each names. History row |
| [managed-funds.md](managed-funds.md) | R2: what an Adviser reads and does. R14: the close of the base currency account. R20: the first movement between two pools. R22: a deposit by reference once the fund has a unit. R31: a fund account still takes no withdrawal; a redemption settlement is the fund's payment out. R32: the reserved cash and the open dealing settlements of a fund bank account's run. "Still open". History row |
| [valuation-run.md](valuation-run.md) | R13, R22: the dealing step inside step 2 and two counts more. R14: an instruction that fails stops its fund and fails the job. §6.1: the two columns. History row |
| [withdrawals.md](withdrawals.md) | R31, R32, R33: the outgoing payment kind `DealingSettlement`, sent by the same step. R35, R37: reserved cash counts a waiting application, and on a fund account an unpaid redemption settlement; the message. R36: the two postings that release their own reservation. R53: a payment to an account of the simulator. History row |
| [orders.md](orders.md) | R39, R44, R45: reserved cash, and the unsettled cash of a redemption. A pointer: an application and a redemption are not orders. History row |
| [deposit-matching.md](deposit-matching.md) | R13: the dealing settlement rule in the order of the checks. R16, R17, R26: `FundHasUnit`. The match method `DealingSettlement`. History row |
| [trade-settlement.md](trade-settlement.md), [bank-returns.md](bank-returns.md) | R19, R21 and R2: the dealing settlement rule beside the trade settlement rule; a `Matched` line has one more possible target; `SettlementMismatch` and `PaymentMismatch` are also the reasons of a dealing line. History rows |
| [bank-reconciliation.md](bank-reconciliation.md) | R10: the legs of the two new sources. R13, R14: `openDealingSettlements`, and the reserved cash of a fund. §5: the kind `UnitDealingUnsettled`. History row |
| [account-closure.md](account-closure.md) | R5: the two refusals. History row |
| [portfolios.md](portfolios.md), [rebalances.md](rebalances.md) | The refusal of an assignment on an account that holds units or has a waiting application; a pointer from the portfolio trade lock to an application. History rows |
| [posting.md](posting.md), [holdings.md](holdings.md), [transaction-source.md](transaction-source.md), [custody-modes.md](custody-modes.md) | The two Transaction types, their legs and their cost; the two source kinds; that both are built without the manual entry matrix and take no hand reverse. History rows |
| [outside-date-booking.md](outside-date-booking.md) | R4: a deal is not a flow with an outside date; it is booked at the platform time (R20). The `TransferIn` and the `TransferOut` of a dealing settlement take the booking time of a deposit and of a payout. History row |
| [period-close.md](period-close.md) | A note at R7: no new bound (R47). History row |
| [account-performance.md](account-performance.md), [customer-performance.md](customer-performance.md), [funds-under-management-report.md](funds-under-management-report.md) | R7: the legs of the two types have the effect of the legs of a `Buy` and a `Sell`. History rows |
| [customer-statement.md](customer-statement.md) | R18, R19, R22: the entries "Units issued" and "Units redeemed", with the fund, the units, the price and the pricing day from the detail. History row |
| [tax-year-events.md](tax-year-events.md) | R9, R10: a `UnitIssue` is an acquisition and a `UnitCancellation` a disposal. History row |
| [trade-confirmation.md](trade-confirmation.md), [reports.md](reports.md), [advice-document.md](advice-document.md) | R5, R28: a third report with an event side, which reads no choice of the Customer. The catalog row. History rows |
| [compliance-role.md](compliance-role.md) | R9, R12: `dealing-instructions.read`, twenty permissions; the reads of the dealing settlements are among what `managed-funds.read` opens. History row |
| [account-monitoring.md](account-monitoring.md) | A note at R16: no rule reads a dealing instruction. No rule changes. History row |
| [accounts.md](accounts.md) | R23: `reservedUnits` on the account item. History row |
| [simulator.md](simulator.md) | The bank: a payment to one of its own accounts adds the credit line, and its return the debit line. History row |
| [outbox.md](outbox.md) | The event `DealingInstructionDealt` in the list of events. History row |
| [bff-adviser-portal.md](bff-adviser-portal.md), [bff-customer-portal.md](bff-customer-portal.md), the portal specs, [rich-demo-seed.md](rich-demo-seed.md) | None. MF6 |
| [api-design.md](../api-design.md) | §3.1: the two permissions. §6: the rows "Dealing instructions" and "Dealing funds"; the dealing settlements on the row "Managed funds"; the items of R45. Change log |
| [domain-model.md](../domain-model.md) | A new section: the instruction, the settlement and their enums. The sections of MF1 to MF3: `DealtThrough`, the settings fields, the line's reason, the line kinds, the hold reason. §8.6, §8.9: the Transaction types, the source kinds, the payment kind, the match method and the reason. Change log |
| [database-design.md](../database-design.md) | The script. A new section for the two tables and the detail table; the columns on the eight tables. Change log |
| [glossary.md](../glossary.md) | The seven terms. "Reserved cash", "Unsettled cash", "Order", "Unit register", "Custody pool" and "Outgoing payment": a pointer each |
| [function-plan.md](../function-plan.md) | §7: the row "A managed fund of the firm". With the code: §3, what is built |
| [features/README.md](README.md), [README.md](../README.md) | Status: MF4 accepted. "Current work" of the README names this spec |
| `laws/INDEX.md` | Done with this spec: what was read of the Act and the Regulations |

---

## 13. Where the code and its tests are

Functional tests are in `tests/Application.FunctionalTests/ManagedFunds/`, on the shared `DealingWorld` (in `DealingHttp.cs`) with `DealingDb` and `DealingSettlementDb`, unless a folder is named. The Application code is in `src/Application/ManagedFunds/Dealing/` unless a path is given.

| Part | Code | Tests |
| --- | --- | --- |
| The script and the mapping (§6) | `database/schema/0107_fund_dealing.sql`; `src/Infrastructure/Data/Configurations/DealingInstructionConfiguration.cs`, `DealingSettlementConfiguration.cs`, `TransactionConfiguration.cs` and those of the changed tables | integration `AppliedSchema/FundDealingSchemaTests.cs`, `TenantCompositeKeysSchemaTests.cs` |
| The pricing day, the units and the money (R5, R10, R15, R16) | `src/Domain/ManagedFunds/DealingRules.cs` | unit `ManagedFunds/DealingRulesTests.cs` |
| The dealing fields of the settings (R4) | `src/Domain/ManagedFunds/UnitPricingSettings.cs`, `UnitPricingTerms.cs`; `src/Application/ManagedFunds/Units/` | unit `ManagedFunds/UnitPricingSettingsTests.cs`; functional `UnitPricingSettingsRouteTests.cs` |
| The instruction (R9 to R12, R17, R18) | `src/Domain/ManagedFunds/DealingInstruction.cs` | unit `ManagedFunds/DealingInstructionTests.cs` |
| The settlement (R23 to R29) | `src/Domain/ManagedFunds/DealingSettlement.cs` | unit `ManagedFunds/DealingSettlementTests.cs` |
| The day a fund is dealt through, the source of a register line (R13, R19) | `src/Domain/Entities/ManagedFund.cs`; `src/Domain/ManagedFunds/UnitRegisterLine.cs` | unit `ManagedFunds/ManagedFundDealingTests.cs`, `UnitRegisterTests.cs` |
| The two Transaction types, their cost, their tax-year events (R21) | `src/Domain/Entities/Transaction.cs`; `src/Domain/Tax/TaxLedger.cs` | unit `Entities/`, `Tax/`; functional `DealingRunTests.cs`, `DealingTransactionTests.cs` |
| Enter an instruction, and what it reserves (R1, R2, R5 to R10) | `EnterDealingInstruction.cs`, `DealingReservations.cs`; `src/Application/Transactions/AccountCash.cs` | functional `DealingInstructionRouteTests.cs` |
| Cancel and read (R11, R41 to R43, R45) | `CancelDealingInstruction.cs`, `DealingInstructionQueries.cs`, `DealingInstructionReader.cs`, `DealingFundQueries.cs` | functional `DealingInstructionReadTests.cs` |
| The dealing step and its place in the run (R13 to R20, R22) | `DealFundDay.cs`; `src/Application/ManagedFunds/Valuations/StoreFundValuations.cs`; `src/Application/Valuations/Runs/` | functional `DealingRunTests.cs`; unit `Valuations/ValuationRunTests.cs` |
| The settlements of a day, their payments, `pay` and the reads (R23 to R26, R44) | `DealingSettlementPayments.cs`, `PayDealingSettlement.cs`, `DealingSettlementQueries.cs`; `src/Application/BankFeed/SendBankPayments.cs` | functional `DealingSettlementTests.cs`, `DealingSettlementRouteTests.cs` |
| What a fill and a broken sell of a fund leave (R25; [orders.md](orders.md) R36, [trade-settlement.md](trade-settlement.md) R30) | `DealingReservations.cs`; `src/Application/Broker/PostOrderFills.cs` | functional `FundFillCashTests.cs` |
| The simulator (R31) | `src/Simulator/Bank/BankTransfers.cs`, `BankPartyEndpoints.cs`, `BankControlEndpoints.cs` | `tests/Simulator.Tests/Bank/BankPaymentToOwnAccountTests.cs` |
| The lines of the bank and the unsettled cash (R27 to R30) | `src/Application/BankFeed/BankDealings.cs`, `ProcessStatementLines.cs`, `BankRecalls.cs`; `AccountCash.cs` | functional `DealingBankLineTests.cs`; unit `ManagedFunds/DealingMoneyTests.cs` |
| The two kinds of line and `ValueWithoutUnits` (R32, R33) | `src/Application/ManagedFunds/Valuations/`; `src/Domain/ManagedFunds/UnitPriceRules.cs` | functional `DealingValuationTests.cs` (the example of §1.1); unit `ManagedFunds/UnitPriceRulesTests.cs`, `UnitPriceTests.cs` |
| A deposit by reference, the reconciliation (R34, R35) | `src/Application/BankFeed/BankDeposits.cs`; `src/Application/BankReconciliations/ReconcileClientMoneyAccount.cs`; `src/Domain/Entities/BankReconciliation.cs` | functional `DealingReconciliationTests.cs`; unit `Entities/BankReconciliationDealingTests.cs` |
| What dealing stops (R36) | `RequestAccountClosure.cs`, `AssignPortfolio.cs`, `CloseAccount.cs` | functional `DealingRefusalTests.cs` |
| `unitDealing` on a Transaction, the entries of the statement (R21, R45) | `src/Application/Transactions/TransactionLegReader.cs`; `src/Application/Reports/CustomerStatement/` | functional `DealingTransactionTests.cs`; unit `Reports/CustomerStatement/CustomerStatementEntriesTests.cs` |
| The Unit Confirmation (R37 to R40) | `src/Application/Reports/CustomerUnitConfirmation/`; `src/Infrastructure/Data/DemoCatalog.cs` | functional `Reports/UnitConfirmation/UnitConfirmationTests.cs`; unit `Reports/CustomerUnitConfirmation/UnitConfirmationContentTests.cs`; integration `Data/WorkerOutboxHandlersTests.cs` |

---

## 14. History

| Date | Change |
| --- | --- |
| 2026-12-25 | Written, for review. Thirty-two points wait for confirmation |
| 2026-12-26 | Accepted. The thirty-two points of §11 confirmed as recommended, Q5 and Q9 of the roadmap among them; the docs of §12 changed. "Found at acceptance" added to §11: two columns on `BankReconciliations` in §6, and the tax-year ledger in R21 |
| 2026-12-26 | Landed. "Found while building" added to §11. R29, R31, R32, R35, R36, R39, §5, §7 and §8.1 say what was built. §10 says what is tested and §13 where; the test plan and the suggested commits they held are gone |
| 2026-12-26 | [fund-charges.md](fund-charges.md) accepted: R25, the check of a redemption settlement takes off the fund charge payments with an open payment. R32, two kinds of line more. R36, two refusals more. R39, a note. R46, answered. Accepted, landed 2026-12-26 |
| 2026-12-27 | [adviser-portal-fund-dealing.md](../adviser-portal/adviser-portal-fund-dealing.md), [customer-portal-fund-units.md](../customer-portal/customer-portal-fund-units.md), [back-office-managed-funds.md](../backoffice/back-office-managed-funds.md) accepted: R41, an item of the list has `settled`, `rejectedReason` and `documents` too; R42 follows. §9, the pages. Accepted, landed 2026-12-27 |
| 2026-12-27 | [fund-pricing-errors.md](fund-pricing-errors.md) accepted: R21, a `UnitIssue` with no cash leg and the type `UnitCompensation`. R23, R25, R27 to R29, R44, the direction `Compensation`. R30, the unsettled cash of a compensation. R32, the kind `CompensationPayable`. R34, the firm's payment. R35, the leg of a `UnitCompensation`. R46, answered. Accepted, landed 2026-12-27 |
| 2026-12-28 | [fund-tax.md](fund-tax.md) accepted: R13, the tax step after the compensation step. R21, the two types with the source `FundTax` and no cash leg. R25, what the check does not take off. R34, a refund of tax. R46, answered. Accepted 2026-12-28, landed 2026-12-28 |
| 2026-12-28 | [fund-tax-statements.md](fund-tax-statements.md) accepted: R37, a pointer. No rule changed. Accepted 2026-12-28, landed 2026-12-28 |
| 2026-12-29 | [fund-update.md](fund-update.md) accepted: R1, R43, the released fund updates under `/dealing-funds` and one field more. No dealing changes. Accepted 2026-12-29, landed 2026-12-29 |
| 2026-12-29 | [fund-limits.md](fund-limits.md) accepted: R8, R13, two pointers. No rule changed. Accepted 2026-12-29, landed 2026-12-29 |
| 2026-12-29 | [adviser-portal-fund-pricing-errors.md](../adviser-portal/adviser-portal-fund-pricing-errors.md) accepted: §9, a pointer to the fields of a pricing error that the file draws. No rule changed. Landed 2026-12-29 |
| 2027-01-01 | [adviser-portal-fund-update.md](../adviser-portal/adviser-portal-fund-update.md) accepted: R43, pages that read `latestFundUpdate`. No rule changed. Landed 2027-01-01 |
| 2027-01-02 | [orders.md](orders.md) R36 and [trade-settlement.md](trade-settlement.md) R30 changed: R25, a fill and a broken sell do not wait for what the fund owes, only for what it is paying |
| 2027-01-02 | R16: a redemption by units is dealt as it was asked for when the firm has lowered `unitDecimals` since. Found in a review of the managed fund: the fund stopped at that redemption in every run |
| 2027-01-02 | R34: the bank's interest that waits is matched by hand to an account of a fund with a unit, as [managed-funds.md](managed-funds.md) R23 says. Found in a review of the managed fund: the two rules disagreed |
