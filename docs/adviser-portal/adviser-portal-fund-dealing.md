---
title: Adviser Portal — Managed funds: applications and redemptions
status: accepted
language: en
created: 2026-12-27
updated: 2027-01-01
related:
  - README.md
  - frontend-conventions.md
  - adviser-portal.md
  - adviser-portal-managed-funds.md
  - adviser-portal-fund-charges.md
  - adviser-portal-page-structure.md
  - adviser-portal-nav-groups.md
  - adviser-portal-place-order.md
  - adviser-portal-compliance-officer-accounts.md
  - ../roadmaps/managed-fund-roadmap.md
  - ../features/fund-dealing.md
  - ../features/fund-units.md
  - ../features/managed-funds.md
  - ../features/trade-confirmation.md
  - ../features/bank-reconciliation.md
  - ../features/compliance-role.md
  - ../features/bff-adviser-portal.md
  - ../customer-portal/customer-portal-fund-units.md
  - ../glossary.md
---

# Adviser Portal — Managed funds: applications and redemptions

Portal cut for dealing in the units of a managed fund. It is the second of the five portal specs of item **MF6** of [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md), and it draws the item **MF4**. It consumes [features/fund-dealing.md](../features/fund-dealing.md), accepted and landed on 2026-12-26. Backend contracts live in that Feature Spec. This file owns the page scope, the field bindings, the words and the acceptance rows `UD` in the Adviser Portal.

It adds the forms that enter an application and a redemption for a Custodial account of a Customer, with an estimate of the units or the money; the nav item **Unit dealing** with the instructions in the caller's scope; the page of one instruction with its cancel and its Unit Confirmation; the instructions that wait on the page of an account; the tab **Dealing** of the page of a fund, with the dealing settlements and "Pay"; and the unit dealing detail on the page of a Transaction.

It needs **three server changes**, in "Server part": the prefixes `/dealing-instructions` and `/dealing-funds` on the allow-list of this portal's BFF, three fields more on an item of the list of instructions, and one on a statement line. No route, table, permission or problem code. The seeded instructions are in [adviser-portal-managed-funds.md](adviser-portal-managed-funds.md) S2.

**Status is `accepted`** (2026-12-27), landed 2026-12-27. The eleven points of "Points confirmed" are confirmed as recommended, and the docs of "Changes to other docs" are changed. What building it found is in "Found while building". It is built after [adviser-portal-managed-funds.md](adviser-portal-managed-funds.md), whose page of a fund it adds a tab to.

Nothing on a page of this cut gives a price that an instruction will be dealt at. A page shows the last published price, says that it is the last, and says that the price of the pricing day is not known (roadmap P3). No page says "order", "buy" or "sell" of a unit (fund-dealing R3).

Backend prerequisites (landed):

- `GET` and `POST /dealing-instructions`, `GET /dealing-instructions/{id}`, `POST /dealing-instructions/{id}/cancel`, `GET /dealing-funds` (fund-dealing R6, R11, R41 to R43).
- `GET /managed-funds/{id}/dealing-settlements`, the item and `POST …/pay` (fund-dealing R25, R44).
- `reservedUnits`, `reservedCash`, `unsettledCash` and `withdrawableCash` on the account item; `unitDealing` on the transaction item; `dealingSettlementId` on the statement line item (fund-dealing R45).

Session stays the BFF cookie. All calls go through `/api`.

---

## Current slice

**In**

- On the tab Holdings of a Custodial account of a Customer: "Apply for units" and "Redeem units", and the reserved units of a holding of units.
- The form of an application and the form of a redemption.
- In the nav group Managed funds, the item **Unit dealing** (`/dealing-instructions`): the instructions of the firm, or of an Adviser's own Customers.
- The page of one instruction, with "Cancel" until the cut-off and the Unit Confirmation.
- On the tab Overview of an account, in the section In progress: the instructions that wait.
- The tab **Dealing** of the page of a fund: what the next instruction would get, the instructions that wait, and the dealing settlements; the page of one settlement with "Pay".
- The unit dealing detail on the page of a Transaction, and the words of the two Transaction types wherever a type is shown.
- The lines of a fund valuation of the two dealing kinds; the dealing settlement of a bank receipt; the item and the count of dealing in a bank reconciliation.
- A ComplianceOfficer reads the list, the page of an instruction and the tab Dealing, and sees no action.
- The server part.

**Out**

- The pricing settings with the cut-off and the two least amounts: the form is in [adviser-portal-managed-funds.md](adviser-portal-managed-funds.md) (its point 12).
- A Customer who enters an instruction (roadmap P10). What a Customer reads: [customer-portal-fund-units.md](../customer-portal/customer-portal-fund-units.md).
- A unit as a target of a portfolio, and a rebalance that proposes an application: candidate MF13.
- A switch from one fund to another in one step. It is a redemption, then an application when the money has arrived (fund-dealing §11).
- A way to release the instructions of a fund whose price stays held: candidate MF16.
- A correction of a deal: MF7.

---

## Routes

Routes in **bold** are new.

| Path | Who | Notes |
| --- | --- | --- |
| **`/accounts/:id/apply`** | TenantAdmin, Adviser | The form of an application. `?fund=<managedFundId>` chooses the fund |
| **`/accounts/:id/redeem`** | TenantAdmin, Adviser | The form of a redemption. `?fund=<managedFundId>` chooses the fund |
| **`/dealing-instructions`** | TenantAdmin, Adviser, ComplianceOfficer | The instructions in the caller's scope |
| **`/dealing-instructions/:id`** | TenantAdmin, Adviser, ComplianceOfficer | The page of an instruction |
| **`/managed-funds/:id/dealing`** | TenantAdmin, ComplianceOfficer | Tab Dealing of the page of a fund, fifth of seven |
| **`/managed-funds/:id/dealing/settlements/:settlementId`** | TenantAdmin, ComplianceOfficer | The page of a dealing settlement, under the tab Dealing |
| `/accounts/:id`, `/accounts/:id/holdings` | as today | The instructions that wait; the two actions and the reserved units |
| `/transactions/:id` | as today | The unit dealing detail |

- The two forms are pages of their own, reached from the tab Holdings, and return to it (PS8). On `/dealing-instructions` and the page of an instruction the nav item Unit dealing is current.
- Every new path is added to the paths a sign-in may return to.
- "May write" in this file means a TenantAdmin or an Adviser for an instruction, and a TenantAdmin for a dealing settlement.

---

## Calls

| Call | When | Notes |
| --- | --- | --- |
| `GET /dealing-funds?pageSize=100` | The two forms; the tab Holdings of a Custodial account of a Customer; the tab Dealing | Needs the BFF prefix of "Server part". On the tab Holdings it is sent for every reader, a ComplianceOfficer among them, and for an account of any status ([adviser-portal-fund-update.md](adviser-portal-fund-update.md) UP36; accepted and landed 2027-01-01) |
| `GET /accounts/{id}`, `GET /accounts/{id}/holdings` | The two forms | The withdrawable cash, the reserved units, the units held. Both are sent today |
| `POST /dealing-instructions` | "Enter" of either form | With an `Idempotency-Key` made when the form opens and kept until it is left |
| `GET /dealing-instructions?kind=&status=&managedFundId=&pricingDay=&from=&to=&page=&pageSize=20` | The list | |
| `GET /dealing-instructions?accountId=&status=Waiting&pageSize=100` | The tab Overview of a Custodial account of a Customer | |
| `GET /dealing-instructions?managedFundId=&status=Waiting&page=&pageSize=20` | The tab Dealing | |
| `GET /dealing-instructions/{id}` | The page of an instruction | |
| `POST /dealing-instructions/{id}/cancel` | "Cancel" | With `rowVersion` |
| `GET /managed-funds/{id}/dealing-settlements?open=&page=&pageSize=20` | The tab Dealing | `open=true` unless "Show completed" is ticked |
| `GET /managed-funds/{id}/dealing-settlements/{settlementId}` | The page of a settlement | |
| `POST /managed-funds/{id}/dealing-settlements/{settlementId}/pay` | "Pay" | With `rowVersion` |
| `GET /reports/executions/{executionId}/download` | "Unit confirmation" | As a trade confirmation is downloaded |

An Adviser is sent no call under `/managed-funds`: what an Adviser reads of a fund is `GET /dealing-funds` (fund-dealing R43).

---

## Words

| Value | Shown as |
| --- | --- |
| Kind: `Application`, `Redemption` | "Application", "Redemption" |
| Status of an instruction: `Waiting`, `Dealt`, `Cancelled`, `Rejected` | "Waiting for its price", "Dealt", "Cancelled", "Rejected" |
| A `Dealt` redemption with `settled` `false` | "Dealt, the money has not arrived" |
| `form`: `Units`, `Amount`, `All` | "A number of units", "An amount of money", "All the units" |
| `rejectedReason` `NoUnits` | For an application: "The amount buys no unit at the price of the day." For a redemption: "The account held no unit when it was dealt." |
| Transaction types `UnitIssue`, `UnitCancellation`; `UnitCompensation` | "Units issued", "Units cancelled"; "Compensation for a pricing error" ([adviser-portal-fund-pricing-errors.md](adviser-portal-fund-pricing-errors.md) PE32; accepted and landed 2026-12-29). With `fundTax`: "Units issued for a tax credit", "Units cancelled for tax" ([adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) FT35; accepted and landed 2027-01-01) |
| Source kinds `DealingInstruction`, `DealingSettlement`; `PricingErrorCompensation`, `PricingErrorPayment` | "Application or redemption", "Dealing settlement"; "Pricing error compensation", "Firm's payment for a pricing error" ([adviser-portal-fund-pricing-errors.md](adviser-portal-fund-pricing-errors.md) PE32; accepted and landed 2026-12-29) |
| `direction`: `Applications`, `Redemptions`, `Compensation` | "Applications: the client money account pays the fund", "Redemptions: the fund pays the client money account", "Compensation: the fund pays the client money account" ([adviser-portal-fund-pricing-errors.md](adviser-portal-fund-pricing-errors.md) PE33; accepted and landed 2026-12-29) |
| Status of a settlement: `AwaitingCash`, `AwaitingPayment`, `AwaitingReceipt`, `PaymentFailed`, `Completed` | "Waiting for cash in the fund", "Payment sent to the bank", "Paid, not yet received", "Payment failed", "Completed" |
| `failure`: `NoBankAccount`, `PaymentRejected`, `PaymentReturned` | "A bank account is missing", "The bank rejected the payment", "The payment came back" |
| Statement line method `DealingSettlement`; reason `SettlementMismatch` on a line whose reference starts with `DS-` | "Dealing settlement"; "The amount is not that of the dealing settlement it names". An item of a bank reconciliation carries no reference and reads "Does not match the settlement it names" |
| Bank reconciliation item `UnitDealingUnsettled` | "Units dealt or compensation credited, money not yet moved" ([adviser-portal-fund-pricing-errors.md](adviser-portal-fund-pricing-errors.md) PE36; accepted and landed 2026-12-29; before it "Units dealt, money not yet moved") |

A settlement that is `AwaitingCash` or `PaymentFailed` has the tone of something that waits for a person. A waiting instruction is plain text: nothing of it waits for a person.

---

## Holdings of an account

On the tab Holdings of an Open Custodial account of a Customer, for a person who may write:

- **"Apply for units"** beside Place order, when `GET /dealing-funds` has a fund whose `baseCurrency` is the currency of the account. Otherwise it is not shown.
- On the row of a holding whose Instrument is the `instrumentId` of a fund of that read: under the quantity, "<units> reserved for a redemption" when `reservedUnits` has an entry of the fund with units above 0; and the link **"Redeem"**, which opens the form on that fund.
- Under the table, when the account holds units: "Units of a managed fund are issued and cancelled by the fund. They cannot be bought, sold or transferred."

For every reader of a Custodial account of a Customer, a ComplianceOfficer among them: on the row of a holding of units, the link "Fund updates" to the released fund updates of the fund, when it has one ([adviser-portal-fund-update.md](adviser-portal-fund-update.md) UP36; accepted and landed 2027-01-01).

An account that follows a portfolio shows "Apply for units" disabled with "An account that follows a portfolio cannot apply for units." The server refuses the same (fund-dealing R8).

---

## The form of an application

`/accounts/:id/apply`. The header of the account stays; the form is in the place of the tabs' content.

- **Fund.** A select of the funds of `GET /dealing-funds` whose `baseCurrency` is the currency of the account, by name, with none chosen unless `?fund=` names one or there is only one.
- **About the fund**, once one is chosen, read from its entry: "Last published price: <lastPrice.price> <currency> for <lastPrice.date>" or "No price is published yet. The launch price applies while no unit is on issue."; "An application entered now gets the price of <nextPricingDay>. It can be cancelled until <nextCutOffAt>."; "Least application: <minimumApplicationAmount> <currency>" when it is above 0. When `heldDate` is not `null`, in the tone of something that waits: "The price of <heldDate> of this fund is held. An application waits until it is settled, and its money stays reserved." When `latestFundUpdate` is not `null`, a last line with the latest released fund update as a download and the link "All fund updates", in the form of a redemption too ([adviser-portal-fund-update.md](adviser-portal-fund-update.md) UP35; accepted and landed 2027-01-01).
- **Amount**, in the currency of the account. Under it: "Withdrawable cash: <withdrawableCash>". The form refuses, before it sends, an amount of 0 or less, above the withdrawable cash, or below the least application, with the server's words for each.
- **The estimate**, while an amount and a last price are there: "About <units> units at the last published price. An estimate only: the price of <nextPricingDay> is worked out after that day and is not known now." The units are the amount divided by the last price, cut to the `unitDecimals` of the entry. With no last price no estimate is shown.
- **Memo**, optional, with "An internal note. The customer does not read it."
- Over the button: "The amount is reserved in the account until the application is dealt. It is dealt two days after its pricing day at the earliest."
- **"Enter application"** sends `POST /dealing-instructions` with `kind` `Application`, `managedFundId`, `accountId`, `amount` and `memo`, and opens the page of the instruction. A 400 is shown at its field, one under the empty key over the button, and a 400 with a `code` (`customer_restricted`, `disabled`) by its `detail`.

---

## The form of a redemption

`/accounts/:id/redeem`. As the form of an application, with these differences.

- **Fund.** The funds of the read whose units the account holds.
- **About the fund**: the last price; "A redemption entered now gets the price of <nextPricingDay>. It can be cancelled until <nextCutOffAt>."; "Units held: <held>. Available to redeem: <held less reserved>."; "Least holding: <minimumHoldingUnits> units. A redemption that would leave fewer takes all the units." when it is above 0; the sentence of a held price.
- **How much.** Three choices: "A number of units" with a field Units; "An amount of money" with a field Amount; "All the units" with no field. The form refuses units above the available units before it sends.
- **The estimate**, with a last price. For units and for all: "About <amount> <currency> at the last published price." For an amount: "About <units> units at the last published price." Each ends "An estimate only: the price of <nextPricingDay> is not known now."
- Over the button: "The units stay in the account until the redemption is dealt. The money can buy at once when it is dealt, and can be withdrawn once the fund has paid it into the client money account."
- **"Enter redemption"** sends `kind` `Redemption`, `form`, and `units` or `amount` as the form has them.

---

## The list of instructions

`/dealing-instructions`. A table from the list call, newest first: Entered, Kind, Fund (the name and the symbol), Customer (a link), Account (a link), Asked for (the amount of an application; "<units> units", "<amount>" or "All the units" of a redemption), Pricing day, Status, and for a `Dealt` one "<units> units at <price>, <amount>". A row opens the page of the instruction. Filters: Kind, Status, Fund (from `GET /dealing-funds`), Pricing day, and Entered from and to. A pager. With none: "No application or redemption." There is no "New" on the list: an instruction is entered from the account it is for.

## The page of an instruction

`/dealing-instructions/:id`. A heading "<Kind> for <fund name> (<symbol>)" with the status. A grid: Customer and Account, as links; Asked for; Pricing day; Cut-off (`cutOffAt`); Entered (`enteredAt`, with `enteredBy.name`); Memo.

- When `firstPricingDay` is not the `pricingDay`: "First set for <firstPricingDay>. That day had no price, so the instruction moved on. Its cut-off has passed."
- A `Waiting` one: "It waits for the price of <pricingDay>, which is worked out after that day." For a person who may write, "Cancel" while `canCancel` is `true`; it asks once and sends the cancel with `rowVersion`. With `canCancel` `false`: "The cut-off has passed, so it cannot be cancelled."
- A `Dealt` one: Units, Price per unit, Amount, Dealt (`dealtAt`), "This redemption took all the units of the account." when `allUnits` is `true`, the link "Transaction", and for a TenantAdmin and a ComplianceOfficer the link "Dealing settlement". For a redemption that is not `settled`: "The fund has not paid this money into the client money account yet. It can buy, and cannot be withdrawn."
- **Unit confirmation.** When `documents.confirmation.status` is `Succeeded`: the link "Unit confirmation", which downloads the file. `Failed`: "The unit confirmation could not be made." Any other status: "The unit confirmation is being made." `null`: nothing, as the trade documents of an order say it. The report is granted to a ComplianceOfficer too, who sees and downloads it.
- A `Cancelled` one: "Cancelled by <cancelledBy.name>, <cancelledAt>". A `Rejected` one: the words of its reason, and "Nothing was booked."

## The instructions that wait, on an account

On the tab Overview of a Custodial account of a Customer, the section In progress (PS11) gains a table "Applications and redemptions", only when it has a row: Kind, Fund, Asked for, Pricing day, and a link to the instruction. Among the cash figures, Reserved cash and Unsettled cash already count an application that waits and a redemption whose money has not arrived; the sentence under Reserved cash names "applications" beside withdrawals and orders.

---

## The tab Dealing of a fund

`/managed-funds/:id/dealing`, for a fund with a unit. A fund with no unit shows "This fund has no unit, so nobody can deal in it."

- **The next instruction.** From the entry of the fund in `GET /dealing-funds`: "An instruction entered now gets the price of <nextPricingDay>, with a cut-off at <nextCutOffAt>." A Closed fund, which the read leaves out, shows "A closed fund takes no instruction." Dealt through, from the fund item.
- **Waiting.** A table of the `Waiting` instructions of the fund: Entered, Kind, Customer, Account, Asked for, Pricing day. A pager. Over it the number that waits (`unit.waitingInstructions`). With none: "No instruction waits."
- **Dealing settlements.** A table, newest pricing day first: Pricing day, the words of the direction, Amount, Instructions (`instructionCount`), Reference, Status, and the words of the failure. A row opens the page of the settlement. "Show completed", off to start. With none: "No dealing settlement is open." Over the table: "One payment moves the money of all the applications, and one that of all the redemptions, of a pricing day between the client money account and the fund's bank account."

### The page of a dealing settlement

A heading with the pricing day and the direction, and the status. A grid: Amount; Reference; From (`payingAccount`: the account name and the masked number, with "Client money account" or "Fund bank account"); To (`receivingAccount`, the same); Paid (`paidAt`); Received (`receivedAt`). A table **Instructions**: Customer, Account, Amount, each row a link to its instruction. A table **Payments**, as on the page of a trade settlement.

- `AwaitingCash`: "The fund's account cannot pay this yet. The redemptions are dealt and the customers have their money as unsettled cash. Sell holdings of the fund, then have it paid." For a TenantAdmin: "Pay".
- `PaymentFailed`: the words of the failure, and for a TenantAdmin "Pay again".
- A settlement of the direction `Compensation` has a table **Compensation lines** in the place of Instructions, and its own sentences ([adviser-portal-fund-pricing-errors.md](adviser-portal-fund-pricing-errors.md) PE33; accepted and landed 2026-12-29).
- "Pay" and "Pay again" ask once and send the pay with `rowVersion`. A 400 (`The fund account can pay …`) is shown in the dialog.

---

## Pages that exist

- **The page of a Transaction.** For a Transaction with `unitDealing`: a section **Unit dealing**: Fund (a link to the page of the fund for a TenantAdmin and a ComplianceOfficer; text for an Adviser), Pricing day, Price per unit, Units, the link "Instruction", and the Unit confirmation as on the page of the instruction. Under it: "Booked when the instruction was dealt, not on its pricing day." "Reverse" is not shown on a `UnitIssue` or a `UnitCancellation`: "An issue or a cancellation of units is corrected by its fund." A Transaction whose `unitDealing.dealingInstructionId` is `null` has no link "Instruction" and no Unit confirmation; for a compensation the section says when it was booked in its own words ([adviser-portal-fund-pricing-errors.md](adviser-portal-fund-pricing-errors.md) PE29; accepted and landed 2026-12-29), and so it does for the tax of a fund ([adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) FT33; accepted and landed 2027-01-01).
- **Type and source.** Every list and page that shows a Transaction type or a source kind uses the words of "Words".
- **A fund valuation of a day** ([adviser-portal-managed-funds.md](adviser-portal-managed-funds.md)). A line `ApplicationsReceivable` or `RedemptionsPayable` reads "Pricing day <pricingDay>", with a link to its dealing settlement.
- **A bank receipt.** A line with `dealingSettlementId` links to the settlement, and accepts no action. The reason `SettlementMismatch` is one code for two kinds of settlement: a line whose reference starts with `DS-`, the platform's reference of a dealing settlement, has the words of "Words", and any other keeps those of a trade settlement.
- **A bank reconciliation.** The item `UnitDealingUnsettled` has its words and its count. A run of a fund bank account or of a client money account shows "Open dealing settlements: <count>, <sum>" when the count is above 0.
- **Close account and Assign.** The refusals of fund-dealing R36 are shown as the server words them, where the page shows a refusal today.

---

## Server part

### S1. The prefixes `/dealing-instructions` and `/dealing-funds`

[bff-adviser-portal.md](../features/bff-adviser-portal.md) R20 and §8.3: the allow-list of the Adviser Portal BFF gains `/dealing-instructions` (`GET`, `POST`; `dealing-instructions.read` and `dealing-instructions.place`) and `/dealing-funds` (`GET`; `dealing-instructions.read`). fund-dealing §8 left them to this item. The routes of a dealing settlement are under `/managed-funds`, which [adviser-portal-managed-funds.md](adviser-portal-managed-funds.md) S1 adds.

Test, in `Bff/BffApiTests`: a signed-in session is proxied to `GET /dealing-instructions` and to `GET /dealing-funds`, and a `POST /dealing-instructions` keeps its `Idempotency-Key`.

### S2. `settled`, `rejectedReason` and `documents` on an item of the list

[fund-dealing.md](../features/fund-dealing.md) R41: an item of `GET /dealing-instructions` gains `settled`, `rejectedReason` and `documents`, with the values the item of R42 has. The list shows "Dealt, the money has not arrived" from `settled`, and the list of the Customer Portal shows the reason and the Unit Confirmation ([customer-portal-fund-units.md](../customer-portal/customer-portal-fund-units.md) C146, C147, C150). The documents of a page are read in one call.

Test, in `DealingInstructionReadTests`: the three fields of a dealt, a not settled and a rejected instruction are the same on the list and on the item.

### S3. `dealingSettlementFundId` on a statement line

[fund-dealing.md](../features/fund-dealing.md) R45: the item of a statement line gains `dealingSettlementFundId`, the fund of its `dealingSettlementId`. The page of a settlement is under its fund, and a line on the client money account names no fund.

Test, in `DealingBankLineTests`: the line that paid the applications of a day, on the client money account, gives the fund of its settlement.

---

## Acceptance (UD)

| ID | Behaviour |
| --- | --- |
| UD1 | The tab Holdings of an Open Custodial account of a Customer shows "Apply for units" to a TenantAdmin and an Adviser when a fund of `GET /dealing-funds` is in the currency of the account, and not otherwise. An External account, a fund account and a ComplianceOfficer never have it. |
| UD2 | An account that follows a portfolio shows "Apply for units" disabled with its sentence. |
| UD3 | The row of a holding of units shows the reserved units of its fund when they are above 0, and "Redeem". The sentence under the table is shown when the account holds units. |
| UD4 | The form of an application lists only the funds in the currency of the account, chooses the fund of `?fund=`, or the only one, and none otherwise. |
| UD5 | "About the fund" shows the last price with its day, the pricing day and the cut-off an instruction would get, the least application when above 0, and the sentence of a held price when `heldDate` is not `null`. |
| UD6 | The form shows the withdrawable cash and refuses, before it sends, an amount of 0 or less, above the withdrawable cash or below the least application. |
| UD7 | The estimate of an application is the amount divided by the last price, cut to `unitDecimals`, with its sentence. With no last price there is none. The words "price" and "units" of the estimate never stand without "estimate" or "about". |
| UD8 | "Enter application" sends the five fields with an `Idempotency-Key` that is the same for a second press, and opens the page of the instruction after a 201. A 400 is shown at its field, under the button, or by its `detail`. |
| UD9 | The form of a redemption lists the funds whose units the account holds, and shows the units held and the units available. |
| UD10 | Each of the three choices of "How much" sends its `form` and only its own field. Units above the available units are refused before the send. |
| UD11 | The estimate of a redemption is in money for units and for all, and in units for an amount, each with its sentence. |
| UD12 | The nav group "Managed funds" shows the item "Unit dealing" for a TenantAdmin, an Adviser and a ComplianceOfficer. It has no count. |
| UD13 | The list shows the columns as written, the filters, the pager and "No application or redemption." with none, and has no "New". |
| UD14 | The page of an instruction shows the grid, and the sentence of a moved instruction when `firstPricingDay` differs. An Adviser sees the fund as text. |
| UD15 | "Cancel" is shown to a person who may write while `canCancel` is `true`, asks once and sends `rowVersion`. With `canCancel` `false` the page shows its sentence. |
| UD16 | A `Dealt` instruction shows the units, the price, the amount, the link to its Transaction, the sentence of `allUnits`, and for a redemption that is not settled its sentence. "Dealing settlement" is a link for a TenantAdmin and a ComplianceOfficer only. |
| UD17 | The Unit confirmation is a link only when its status is `Succeeded`, and downloads the file. The other states show their words. |
| UD18 | A `Cancelled` and a `Rejected` instruction show who or why, and no action. |
| UD19 | The section In progress of a Custodial account of a Customer shows the instructions that wait, only when there is one. |
| UD20 | The tab Dealing is the fifth tab of the page of a fund, for a TenantAdmin and a ComplianceOfficer, and shows its sentence for a fund with no unit. |
| UD21 | The tab shows what the next instruction would get, the instructions that wait with their number, and the open dealing settlements, with "Show completed" off to start. |
| UD22 | The page of a settlement shows the grid, the two accounts with a masked number and their kind, its instructions and its payments. |
| UD23 | "Pay" is shown to a TenantAdmin on a settlement that is `AwaitingCash`, and "Pay again" on one that is `PaymentFailed`. Each asks once, sends `rowVersion`, and shows a 400 in the dialog. |
| UD24 | The page of a Transaction with `unitDealing` shows the section Unit dealing with its sentence, and no "Reverse". A Transaction of the tax has no instruction, and a section Fund tax beside this one ([adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) FT33; accepted and landed 2027-01-01). |
| UD25 | `UnitIssue`, `UnitCancellation`, `DealingInstruction` and `DealingSettlement` are shown in the words of "Words" on every list and page that shows a type or a source. The two Transactions of the tax, and the source kinds `FundTax` and `FundTaxPayment`, have words of their own ([adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) FT35; accepted and landed 2027-01-01). |
| UD26 | A ComplianceOfficer opens the list, the page of an instruction, the tab Dealing and the page of a settlement, and sees no "Cancel", no "Pay" and neither form. |
| UD27 | On the page of a fund valuation, a line of the two dealing kinds shows its pricing day and links to its settlement. |
| UD28 | A bank receipt with `dealingSettlementId` links to the settlement. A bank reconciliation shows the words of `UnitDealingUnsettled` and the open dealing settlements of a run. |
| UD29 | No page of this cut holds the words "order", "buy" or "sell" about a unit, and none shows a price for a pricing day that is not `Published`. |
| UD30 | Server part S1, S2 and S3. |

---

## Tests

| Rows | Where |
| --- | --- |
| UD1–UD3 | `features/accounts/HoldingsTab.test.tsx` |
| UD4–UD8 | `features/unitDealing/ApplicationFormPage.test.tsx` |
| UD9–UD11 | `features/unitDealing/RedemptionFormPage.test.tsx` |
| UD12, UD13 | `layouts/ShellLayout.test.tsx`, `features/unitDealing/DealingInstructionsPage.test.tsx` |
| UD14–UD18 | `features/unitDealing/DealingInstructionPage.test.tsx` |
| UD19 | `features/accounts/AccountOverview.test.tsx` |
| UD20–UD23 | `features/managedFunds/FundDealingTab.test.tsx`, `DealingSettlementPage.test.tsx` |
| UD24, UD25 | `features/transactions/TransactionDetailPage.test.tsx`, `TransactionsListPage.test.tsx`, `transactionLabels.test.ts` |
| UD26 | `app/complianceOfficer.test.tsx`, and the tests of the pages named |
| UD27, UD28 | `features/managedFunds/FundValuationPage.test.tsx`; the tests of `statementLines` and `bankReconciliations` |
| UD29 | `features/unitDealing/unitDealingWords.test.ts`, which reads the sources of the feature |
| UD30 | `Bff/BffApiTests`, `DealingInstructionReadTests`, `DealingBankLineTests` |

What the server decides is not proved here: the pricing day of an instruction, what it reserves, whether it may be cancelled, the units and the money of a deal.

The pages are looked at in a browser before the cut lands, at 1280, 800 and 390 pixels, in both themes, with the calls answered from fixtures.

---

## Points confirmed

Confirmed as recommended on 2026-12-27, when this file was accepted.

1. **An instruction is entered from the account it is for.** Recommended: the two actions are on the tab Holdings, beside Place order, and the form keeps the header of the account. The fund is chosen in the form. Alternative: a form under the nav item, where a person first chooses a Customer and an account.
2. **Two forms, not one with a switch.** Recommended: an application asks for money and reads the cash; a redemption asks for one of three things and reads the units. Alternative: one page with Kind as its first field.
3. **The estimate is worked out in the portal, from the last published price, and says that it is an estimate.** Recommended: fund-dealing §2 leaves it to the page, and no read could give a better figure, since the price is not known. It is cut, not rounded up, so it never promises more units or more money than a deal at that price would give. Alternative: no estimate, only the last price.
4. **The form checks the amount and the units before it sends.** Recommended: the figures are on the page, and the server's words are used. The server still decides.
5. **A nav item "Unit dealing" with no count.** Recommended: an instruction waits for a price, not for a person. Alternative: no nav item, and the instructions only on the accounts and on the fund.
6. **An Adviser reads a fund as its name, its last price and what an instruction would get, and nothing else.** Recommended: as the server (fund-dealing R43). Links to the page of a fund are text for an Adviser.
7. **The instructions that wait are in the section In progress of an account.** Recommended: they reserve cash or units, as an open order and an open withdrawal do (PS11).
8. **The tab Dealing shows the open settlements first.** Recommended: a completed settlement is history; one that waits for cash or failed is work. Whether a settlement that waits for a person gets a count is left open: it is rare, and the notice of [adviser-portal-managed-funds.md](adviser-portal-managed-funds.md) is kept for a held price.
9. **"Pay" asks once and has no second person.** Recommended: as the server (fund-dealing R25): the payee is fixed and the amount is the sum of dealt instructions.
10. **The Unit confirmation is a link on the instruction and on its Transaction.** Recommended: as the trade confirmation of a fill. It is not on the Reports page, which leaves out every report made by an event.
11. **"Reverse" is hidden on the two Transaction types.** Recommended: the server refuses it, and the page says who corrects a deal.

### Found at acceptance

- **An item of the list had no `settled`, no `rejectedReason` and no `documents`**: only the item of one instruction had them (fund-dealing R41, R42). S2 adds them. The alternative was a call for each row.

### Found while writing

- **The form reads the units held from the holdings of the account**, and the reserved units from the account item. The two reads are sent by the account page today.
- **A redemption by amount or of all the units reserves every unit**, so a second redemption is refused while it waits (fund-dealing R10). The form shows the available units as 0 then, and the refusal of the server says why.
- **`GET /dealing-funds` leaves out a Closed fund, and no account holds units of one.** A fund is closed only when its accounts are closed, and its account in the base currency is not closed while a unit is on issue (managed-funds R7; fund-dealing R36). So a holding of units always finds its fund in the read.
- **A TenantAdmin reads `GET /dealing-funds` for the tab Dealing**, because the fund item has no next pricing day.
- **The cut-off is shown as an instant**, in the reader's time as the portal shows any instant, while the pricing day is a UTC date. The form names the pricing day and the cut-off in one sentence so that they are read together.

### Found while building

- **A statement line named its settlement and not the fund of it**, so the link of UD28 had no address: the page of a settlement is under its fund. S3 adds `dealingSettlementFundId`.
- **The sentence under Reserved cash did not exist.** It is "For open withdrawals, orders and applications.", for the account of a Customer.
- **The dialog that cancels an instruction names its two answers**: "Cancel the application" or "Cancel the redemption", and "Keep it". After a 409 the page says "This application changed in the meantime. It is shown as it is now."
- **The status is plain words in the list and a badge on the page of an instruction.** The tab Dealing also says "Dealt through <day>." or "Not dealt yet.", and "This fund has no dealing settlement." with the completed ones shown. A list with a filter that finds nothing says "No application or redemption matches these filters."
- **UD29 allows four sentences with "buy" or "sell"**: the two that say units cannot be bought or sold, and the two that say what the money of a redemption can do and that the fund sells holdings to pay.
- **The three choices of "How much" wrap on a phone.** The control had one fixed height and cut the second line; it now grows, for every page that uses it.

---

## Still open

- A count or a Dashboard line for a dealing settlement that waits for cash or failed (point 8).
- An application from a rebalance: candidate MF13. A suspension and a release of waiting instructions: candidate MF16.

---

## Changes to other docs

Made when this file was accepted (2026-12-27). The rows of the landing are made with the code.

| Doc | Change |
| --- | --- |
| [adviser-portal-nav-groups.md](adviser-portal-nav-groups.md) | "Groups": the item Unit dealing in the group Managed funds, with no count; the numbers of items of each role. History row |
| [adviser-portal-page-structure.md](adviser-portal-page-structure.md) | Routes: the routes of this file. PS11, PS12 and the table of actions: the instructions that wait, the two actions, the reserved units. The page of a fund: the tab Dealing. History row |
| [adviser-portal-managed-funds.md](adviser-portal-managed-funds.md) | The tab Dealing; the lines of the two dealing kinds (FU13). History row |
| [adviser-portal.md](adviser-portal.md) | Routes: the routes of this file. The page of a Transaction: the section Unit dealing. The bank receipts and the bank reconciliation: the words of dealing |
| [adviser-portal-compliance-officer-accounts.md](adviser-portal-compliance-officer-accounts.md) | The role sees neither action on the tab Holdings. History row |
| [README.md](README.md) | The row of this file |
| [features/bff-adviser-portal.md](../features/bff-adviser-portal.md) | §8.3: the two prefixes (S1). History row |
| [features/fund-dealing.md](../features/fund-dealing.md) | R41: the three fields of S2. §8 and §9: the pages are this file, and the prefixes are added. History row |
| [features/compliance-role.md](../features/compliance-role.md) | R23: `/dealing-instructions`, the page of an instruction and the nav item for the role. History row |
| [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md) | §9 step 6 and MF6: accepted |
| [docs/README.md](../README.md), [function-plan.md](../function-plan.md) | "Current work" names this file as open |

---

## History

| Date | Change |
| --- | --- |
| 2026-12-27 | Written, for review. Eleven points wait for confirmation |
| 2026-12-27 | Accepted. The eleven points confirmed as recommended; "Changes to other docs" made. "Found at acceptance" and S2 added: three fields on an item of the list of instructions. Not landed |
| 2026-12-27 | Landed. S3 added, the fund of the settlement on a statement line. "Found while building" added; the words of a Unit Confirmation with no status corrected |
| 2026-12-29 | [adviser-portal-fund-pricing-errors.md](adviser-portal-fund-pricing-errors.md) accepted: "Words", the direction `Compensation`, the type `UnitCompensation`, two source kinds and the words of the reconciliation item. The compensation lines of a dealing settlement. The section Unit dealing of a Transaction with no instruction. Landed 2026-12-29 |
| 2027-01-01 | [adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) accepted: "Words" and UD25, the two Transactions of the tax; the section Unit dealing and UD24, one with no instruction for the tax. Landed 2027-01-01 |
| 2027-01-01 | [adviser-portal-fund-update.md](adviser-portal-fund-update.md) accepted: "About the fund" of the two forms and the row of a holding of units, the latest released fund update; "Calls", who is sent `GET /dealing-funds` on the tab Holdings. UD1 to UD3 do not change. Landed 2027-01-01 |
