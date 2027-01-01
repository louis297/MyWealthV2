---
title: Adviser Portal — Managed funds: the management fee and the expenses
status: accepted
language: en
created: 2026-12-27
updated: 2027-01-01
related:
  - README.md
  - frontend-conventions.md
  - adviser-portal.md
  - adviser-portal-managed-funds.md
  - adviser-portal-fund-dealing.md
  - adviser-portal-page-structure.md
  - adviser-portal-fees.md
  - adviser-portal-advisory-fees.md
  - ../roadmaps/managed-fund-roadmap.md
  - ../features/fund-charges.md
  - ../features/fund-valuation.md
  - ../features/managed-funds.md
  - ../features/fee-income-report.md
  - ../features/compliance-role.md
  - ../backoffice/back-office-managed-funds.md
  - ../glossary.md
---

# Adviser Portal — Managed funds: the management fee and the expenses

Portal cut for the charges of a managed fund. It is the third of the five portal specs of item **MF6** of [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md), and it draws the item **MF5**. It consumes [features/fund-charges.md](../features/fund-charges.md), accepted and landed on 2026-12-26. Backend contracts live in that Feature Spec. This file owns the page scope, the field bindings, the words and the acceptance rows `FC` in the Adviser Portal.

It adds the tab **Charges** of the page of a fund, with the management fee rate and its rows, the fund expenses with their approval by a second person, their stop and their payment, and the payments of the fund's charges; a page of the accruals by the day; the page of one payment with "Pay"; the two lines of a fund valuation that a charge adds; and the fund charge of a `Fee` Transaction.

It needs **no server change**. Its routes are under `/managed-funds`, which [adviser-portal-managed-funds.md](adviser-portal-managed-funds.md) S1 puts on the allow-list of the BFF. The seeded rate and expenses are in its S2.

**Status is `accepted`** (2026-12-27), landed 2026-12-27. The nine points of "Points confirmed" are confirmed as recommended, and the docs of "Changes to other docs" are changed. What building it found is in "Found while building". It is built after [adviser-portal-managed-funds.md](adviser-portal-managed-funds.md), and may be built before or after [adviser-portal-fund-dealing.md](adviser-portal-fund-dealing.md).

Nothing on a page of this cut says that a fee is fair, reasonable or allowed by a governing document, or that the "fund charges" of a page are those of a fund update (fund-charges R3; roadmap P9). A page says what was accrued, on which base and at which rate, and what was paid.

Backend prerequisites (landed): the routes of fund-charges §8 under `/managed-funds`; `managementFee` and `openFundChargePayments` on the fund item; `accrued`, `paid`, `fundExpenseId` and `fundExpenseName` on a line of a fund valuation; `fundCharge` on the transaction item; `fundChargePaymentId` on the statement line item (fund-charges R40).

Session stays the BFF cookie. All calls go through `/api`.

---

## Current slice

**In**

- The tab **Charges** of the page of a fund, sixth of seven, with the sections Management fee, Expenses and Payments.
- The form of a management fee rate; the change and the removal of a pending rate.
- The form of a fund expense; the change and the removal of a proposed one; "Approve", "Stop" and "Pay what has accrued".
- The page of the accruals of a fund, by the day.
- The page of one fund charge payment, with "Pay" and "Pay again".
- On the tab Overview of a fund: the management fee rate of today, and the charges that wait for a person.
- On the page of a fund valuation: the lines `ManagementFeePayable` and `ExpensePayable`.
- On the page of a Transaction: the section Fund charge, and words for the kind of a fee.
- A ComplianceOfficer reads all of it and sees no action.

**Out**

- The firm bank account: a SystemAdmin sets it in the Back Office ([back-office-managed-funds.md](../backoffice/back-office-managed-funds.md)).
- A page of fee income with the management fee. `GET /fees/income` has no page today; the figures are read in the Fee Income Report (fund-charges R33).
- A preview of what a rate would accrue. The base of a day is not known before the day is valued.
- GST, a performance-based fee, a payment from a fund to a supplier (fund-charges §2).
- A charge that was accrued on a wrong value: MF7.
- An Adviser and a Customer on any page of this cut (fund-charges R2).

---

## Routes

Routes in **bold** are new.

| Path | Who | Notes |
| --- | --- | --- |
| **`/managed-funds/:id/charges`** | TenantAdmin, ComplianceOfficer | Tab Charges of the page of a fund |
| **`/managed-funds/:id/charges/rates/new`**, **`…/rates/:rateId/edit`** | TenantAdmin | The form of a rate |
| **`/managed-funds/:id/charges/expenses/new`**, **`…/expenses/:expenseId/edit`** | TenantAdmin | The form of an expense |
| **`/managed-funds/:id/charges/expenses/:expenseId`** | TenantAdmin, ComplianceOfficer | The page of an expense |
| **`/managed-funds/:id/charges/accruals`** | TenantAdmin, ComplianceOfficer | The accruals by the day, under the tab Charges |
| **`/managed-funds/:id/charges/payments/:paymentId`** | TenantAdmin, ComplianceOfficer | The page of a fund charge payment |
| `/managed-funds/:id`, `/managed-funds/:id/valuations/:date`, `/transactions/:id` | as they are | The fee on Overview; the two lines; the section Fund charge |

Every new path is added to the paths a sign-in may return to. "May write" in this file means a TenantAdmin.

---

## Calls

`F` stands for `/managed-funds/{id}`.

| Call | When | Notes |
| --- | --- | --- |
| `GET F/management-fee-rates?pageSize=100`, `GET …/{rateId}` | The section Management fee; the edit form | |
| `POST F/management-fee-rates`, `PUT …/{rateId}`, `DELETE …/{rateId}` | The form of a rate; "Remove" | |
| `GET F/expenses?status=&page=&pageSize=20`, `GET …/{expenseId}` | The section Expenses; the page and the edit form of an expense | |
| `POST F/expenses`, `PUT …/{expenseId}`, `DELETE …/{expenseId}` | The form of an expense; "Remove" | |
| `POST F/expenses/{expenseId}/approve`, `/stop`, `/pay` | The three actions | `rowVersion`; `lastDay`, `reason` and `rowVersion`; an empty body |
| `GET F/expenses?status=Proposed&pageSize=1` | The tab Overview | Its `totalCount` |
| `GET F/fund-charge-payments?open=&kind=&page=&pageSize=20` | The section Payments | `open=true` unless "Show paid" is ticked |
| `GET F/fund-charge-payments/{paymentId}`, `POST …/{paymentId}/pay` | The page of a payment; "Pay" | The pay with `rowVersion` |
| `GET F/fund-charge-accruals?kind=&fundExpenseId=&complete=&from=&to=&page=&pageSize=20` | The page of the accruals | |
| `GET F/fund-charge-accruals?kind=ManagementFee&pageSize=1` | The section Management fee | The newest day accrued |

---

## Amounts and words

- An accrued amount is shown with the 8 decimals the server keeps. An amount of a payment, an amount of an expense and a payable are shown with the decimal places of the base currency. A rate is shown as the server sent it, with "% a year". The portal adds and rounds nothing: each figure is a field.
- Every day is a UTC date, as on every page of a fund.

| Value | Shown as |
| --- | --- |
| Kind of a charge: `ManagementFee`, `Expense` | "Management fee", "Expense" |
| State of a rate: `InEffect`, `Pending` | "In effect", "Not yet in effect" |
| Status of an expense: `Proposed`, `Approved` | "Proposed, waits for a second person", "Approved" |
| An approved expense with `stopped` | "Approved, stopped after <stopped.lastDay>" |
| Status of a payment: `AwaitingCash`, `AwaitingPayment`, `PaymentFailed`, `Paid` | "Waiting for cash in the fund", "Payment sent to the bank", "Payment failed", "Paid" |
| `failure`: `NoBankAccount`, `PaymentRejected`, `PaymentReturned` | "A bank account is missing", "The bank rejected the payment", "The payment came back" |
| An accrual with `complete` `false` | "On a value with something left out" |
| Fee kind of a leg: `Brokerage`, `Advisory`, `Management`, `FundExpense` | "Trade fee", "Advisory fee", "Management fee", "Fund expense" |
| Source kind `FundChargePayment`; statement line method `FundCharge` | "Fund charge payment"; "Fund charge" |

A proposed expense that another person may approve, and a payment that is `AwaitingCash` or `PaymentFailed`, have the tone of something that waits for a person. Everything else is plain text.

---

## The tab Charges

`/managed-funds/:id/charges`. Three sections. Over them: "The charges of a fund are accrued for every day the fund is valued, two days after the day, and are inside the unit price of that day. No unit holder has an entry for them."

### Management fee

- A line: "Rate today: <managementFee.ratePercent>% a year, from <managementFee.effectiveFrom>", or "No rate: the fund is charged no management fee." Beside it, from the one accrual call: "Accrued through <date>", or "Nothing accrued yet."
- Under it: "The fee of a day is the rate, times the assets of the fund's valuation of that day, divided by 365. It is paid to the firm after each calendar month, by the platform."
- A table of the rows, by `effectiveFrom`: From, Rate, State. For a TenantAdmin of an Open fund: "New rate from a day"; on a `Pending` row "Edit" and "Remove" (which asks once).
- The link "Accruals by the day" opens the page of the accruals with the kind Management fee.

The form of a rate: From (a date after today) and Rate in percent a year (0 to 100, at most 4 decimals). Over the button: "A rate takes effect on its day and cannot be changed from then on. To stop charging, add a rate of 0." A 400 is shown at its field; a 409 `management_fee_rate_in_effect` shows its `detail` and reads the rows again.

### Expenses

- A table from the list call, the latest first: Name (a link to the page of the expense), Amount, Days ("<from> to <lastDay>", with "of <to>" when it was stopped), A day (`dailyAmount`), Status, Accrued (`accruedAmount`), Paid (`paidAmount`), To pay now (`payableAmount`). A filter Status. A pager. With none: "This fund has no expense."
- For a TenantAdmin of an Open fund: "New expense".
- Over the table: "An expense is a cost of running this fund, spread evenly over its days. One person enters it and another approves it. It is paid back to the firm when a person asks, up to what has accrued."

The form of an expense: Name; Amount in the base currency; From (a date after today) and To (at most 366 days from the first to the last); Memo, optional. "Save" sends the whole body, with `rowVersion` on a change. A 400 is shown at its field.

**The page of an expense** shows its fields; "Entered by <enteredBy.name>, <enteredAt>"; "Approved by <approvedBy.name>, <approvedAt>" when it is; "Stopped after <stopped.lastDay> by <stopped.by.name>, <stopped.at>: <stopped.reason>" when it was; the three amounts; the link "Its accruals", which opens the page of the accruals with this expense; and its payments, a table of `GET F/fund-charge-payments?fundExpenseId=`. Actions, for a TenantAdmin of an Open fund:

| Action | Shown when | What it does |
| --- | --- | --- |
| "Edit", "Remove" | `Proposed` | The form; a question, then `DELETE` |
| "Approve" | `Proposed`, and `enteredBy.id` is not the signed-in person | A dialog: the name, the amount, the days and the amount of a day once more, and "From <from> the fund is charged <dailyAmount> a day. An approved expense cannot be changed, only stopped." Sends `approve` |
| "Stop" | `Approved`, and `lastDay` is today or later | A dialog: Last day (today or later, before the last day it has) and a reason. "The expense accrues through that day and no longer. What has accrued stays." Sends `stop` |
| "Pay what has accrued" | `Approved`, and `payableAmount` is above 0 | A dialog: "<payableAmount> <currency> is paid from the fund's bank account to the firm's bank account: what has accrued through <valuedThrough>, less what was paid." Sends `pay`, and opens the page of the payment |

For the person who entered a proposed expense, in the place of "Approve": "A second person approves an expense you entered." A 400 is shown in the dialog; after a 409 the page reads the expense again.

### Payments

A table from the list call: Charge ("Management fee", or the name of the expense), Period ("<periodFrom> to <periodTo>"), Days, Amount, Reference, Status with the words of the failure, Paid (`paidAt`). A row opens the page of the payment. "Show paid", off to start. With none: "No payment is open."

**The page of a payment** shows: the charge; the period and its days; Accrued in the period (`accruedAmount`, 8 decimals); Amount; for a management fee, "Average assets of the period: <averageBase>"; Reference; From (`payingAccount`, the name and the masked number, "Fund bank account") and To (`payee`, "Firm bank account"); "Asked for by <requestedBy.name>" on an expense; Paid; the link "Transaction" when `transactionId` is not `null`; and the table of its outgoing payments, as on the page of a dealing settlement.

- `AwaitingCash`: "The fund's account cannot pay this yet. Redemptions that are owed come first." For a TenantAdmin: "Pay".
- `PaymentFailed`: the words of the failure; for `NoBankAccount`, "The fund needs an open account and an active bank account in <currency>, and the firm an active bank account in <currency>. The platform team records the bank accounts."; and for a TenantAdmin "Pay again".
- "Pay" and "Pay again" ask once and send the pay with `rowVersion`. A 400 is shown in the dialog.
- A payment of the management fee carries: "The platform stored this payment after the month ended. Nobody asked for it."

---

## The accruals by the day

`/managed-funds/:id/charges/accruals`. A table from the accrual call, newest day first: Day (a link to the fund valuation of the day), Charge, Assets of the day (`base`; empty on an expense), Rate (`ratePercent`; empty on an expense), Amount (8 decimals), and the mark of an accrual with `complete` `false`. Filters: Charge (Management fee, or one expense), From, To, and "Only days with something left out". A pager. With none: "Nothing is accrued yet." Under the table: "An accrual is written once and never changed. A day accrued on a value with something left out is not worked out again."

---

## Pages that exist

- **Overview of a fund** ([adviser-portal-managed-funds.md](adviser-portal-managed-funds.md)). The grid gains "Management fee": the rate of today with "% a year", or "None". Under the grid, each only when its number is above 0, in the tone of something that waits: "<openFundChargePayments> payment(s) of fund charges are not paid." and "<n> expense(s) wait for a second person.", each a link to the tab Charges.
- **A fund valuation of a day.** A line `ManagementFeePayable` reads "Management fee not yet paid" and a line `ExpensePayable` "Expense not yet paid: <fundExpenseName>", each with "Accrued <accrued>, paid <paid>" under it; the second links to its expense. Neither names an account.
- **The page of a Transaction.** For a Transaction with `fundCharge`: a section **Fund charge**: Fund (a link), the kind, the name of the expense when it is one, Period ("<periodFrom> to <periodTo>"), and the link "Payment". "Reverse" is not shown on it: "A fund charge that was wrongly paid is corrected by an adjustment." The fee leg of every Transaction shows the words of its kind, in the place of the name the server sends.
- **A bank receipt** with `fundChargePaymentId` links to the payment, shows the method "Fund charge", and accepts no action.

---

## Acceptance (FC)

| ID | Behaviour |
| --- | --- |
| FC1 | The tab Charges is the sixth tab of the page of a fund, for a TenantAdmin and a ComplianceOfficer, with its three sections and its sentence. |
| FC2 | The section Management fee shows the rate of today or "No rate…", the newest day accrued, the sentence of the formula, and the rows with their state. |
| FC3 | "New rate from a day" is shown to a TenantAdmin of an Open fund; "Edit" and "Remove" only on a `Pending` row. |
| FC4 | The form of a rate sends `effectiveFrom` and `ratePercent`, with `rowVersion` on a change, shows a 400 at its field and the `detail` of a 409 `management_fee_rate_in_effect`. |
| FC5 | The table of expenses shows the columns as written, the days of a stopped expense with its first last day, and the three amounts as the server sent them. |
| FC6 | The form of an expense sends the whole body, with `rowVersion` on a change, and shows a 400 at its field. |
| FC7 | The page of an expense shows who entered, approved and stopped it, the three amounts, the link to its accruals and its payments. |
| FC8 | "Approve" is not shown to the person whose id is `enteredBy.id`, who sees the sentence in its place. Its dialog shows the amount of a day and its two sentences. A refusal of the server is shown in the dialog. |
| FC9 | "Stop" is shown on an `Approved` expense whose `lastDay` is today or later, and sends `lastDay`, `reason` and `rowVersion`. |
| FC10 | "Pay what has accrued" is shown only when `payableAmount` is above 0, names that amount and `valuedThrough` in its dialog, sends an empty body and opens the page of the new payment. |
| FC11 | The section Payments shows the open payments to start, and all with "Show paid". |
| FC12 | The page of a payment shows the period, the amount accrued with 8 decimals, the amount, the average assets of a management fee, the two accounts with a masked number and their kind, and its outgoing payments. |
| FC13 | "Pay" is shown to a TenantAdmin on a payment that is `AwaitingCash`, "Pay again" on one that is `PaymentFailed`; each asks once, sends `rowVersion`, and shows a 400 in the dialog. A payment with the failure `NoBankAccount` shows its sentence. |
| FC14 | The page of the accruals shows the columns as written, an amount with 8 decimals, the mark of an incomplete accrual, the filters and the pager. A day links to its fund valuation. |
| FC15 | Overview of a fund shows the management fee of today, and each of the two sentences only when its number is above 0. |
| FC16 | A ComplianceOfficer opens the tab, the page of an expense, of a payment and of the accruals, and sees no form, no button and no dialog. |
| FC17 | On the page of a fund valuation, the two lines of a charge show their words, the accrued and the paid figure, and no account; an expense line links to its expense. |
| FC18 | The page of a Transaction with `fundCharge` shows the section Fund charge and no "Reverse". A fee leg shows the words of its kind for each of the four kinds. |
| FC19 | A bank receipt with `fundChargePaymentId` links to the payment and shows the method in its words. A bank receipt of a tax payment of the fund, with `fundTaxQuarterId`, does the same for its quarter ([adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) FT38; accepted and landed 2027-01-01). |
| FC20 | No page of this cut works out an amount: every figure shown is a field of a read. No page holds the words "fair", "reasonable" or "total fund charges". |

---

## Tests

| Rows | Where |
| --- | --- |
| FC1–FC4 | `features/fundCharges/FundChargesTab.test.tsx`, `ManagementFeeRateFormPage.test.tsx` |
| FC5–FC10 | `features/fundCharges/FundExpenses.test.tsx`, `FundExpensePage.test.tsx`, `FundExpenseFormPage.test.tsx` |
| FC11–FC13 | `features/fundCharges/FundChargePayments.test.tsx`, `FundChargePaymentPage.test.tsx` |
| FC14 | `features/fundCharges/FundChargeAccrualsPage.test.tsx` |
| FC15, FC17 | `features/managedFunds/ManagedFundOverview.test.tsx`, `FundValuationPage.test.tsx` |
| FC16 | `app/complianceOfficer.test.tsx`, `app/router.test.tsx`, `features/session/session.test.ts` |
| FC18, FC19 | `features/transactions/TransactionDetailPage.test.tsx`; the tests of `statementLines` |
| FC20 | `features/fundCharges/fundChargeWords.test.ts`, which reads the sources of the feature |

What the server decides is not proved here: an accrual, what is payable, who may approve, whether the fund can pay.

The pages are looked at in a browser before the cut lands, at 1280, 800 and 390 pixels, in both themes, with the calls answered from fixtures.

---

## Points confirmed

Confirmed as recommended on 2026-12-27, when this file was accepted.

1. **One tab Charges with three sections, and the accruals on a page under it.** Recommended: the rate, the expenses and the payments are read together, and the accruals are a long list that a person opens to check a figure (PS8). Alternative: a tab for the fee and a tab for the expenses, which the limit of seven tabs does not allow.
2. **An expense has a page; a rate has none.** Recommended: an expense has people, a stop, payments and three actions; a rate has two fields.
3. **"Approve" is hidden from the person who entered the expense**, with a sentence in its place, as every four-eyes page of the portal. The server still decides.
4. **"Pay what has accrued" names the amount and takes none.** Recommended: as the server (fund-charges R25): the fund pays what has accrued through the last stored day, never more.
5. **The payments open on the ones that are not paid.** Recommended: a paid month is history. A payment that waits for cash or failed is named on Overview of the fund; it gets no nav count, which is kept for a held price.
6. **The formula of the fee is a sentence on the tab.** Recommended: a person who reads an accrual can check it from the row: the assets, the rate, 365. Alternative: no sentence, and the formula only in the docs.
7. **A fee leg shows words for its kind on every Transaction**, the advisory fee and a trade fee too. Recommended: the page prints the server's name today, and "FundExpense" is not a word. This changes two labels of pages that exist.
8. **No page of fee income.** Recommended: the read has no page for the advisory fee either, and the Fee Income Report prints the management fee of the funds. Alternative: a section on the Fees page, which is a cut of its own.
9. **The firm bank account is not shown in this portal.** Recommended: the page of a payment names the payee, and a missing one is said in a sentence that names the platform team. Alternative: a read-only line on the tab, which needs a read that a TenantAdmin does not hold (`tenants.manage`).

### Found while writing

- **A TenantAdmin cannot see whether the firm has a bank account** until a payment fails with `NoBankAccount`. The routes of the firm bank account are a SystemAdmin's. Point 9.
- **`payableAmount` of an expense and the payable of its line can differ.** The first takes off every payment, also one that waits; the second counts a payment once it is paid (fund-charges §11). The page shows each where the server gives it and adds no sentence.
- **A stop keeps the first last day in `to`.** The table shows "<from> to <lastDay>, of <to>".
- **The section Fund charge and the advisory fee section of a Transaction never meet**: `Management` and `FundExpense` are on a fund account only, and `Advisory` on an account of a Customer only (fund-charges R30).

### Found while building

- **The server refuses every write on a charge of a Closed fund**, so the actions on an expense and on a payment are shown for an Open fund only. A form opened on a Closed fund goes to the tab; the form of a rate that is in effect goes to the tab, and that of an approved expense to its page.
- **Saving an expense opens its page.** Saving a rate, and removing a rate or an expense, opens the tab.
- **The filter and the page of the expenses and of the accruals are in the address**; "Show paid" and the page of the payments are not. The filter of the accruals lists the first 100 expenses. With a filter that finds nothing: "No expense has this status." and "No accrual is in this filter."
- **On a Transaction, the fund and the payment are text for a role that cannot open a fund.**

---

## Still open

- A page of fee income, with the management fee of the funds beside the advisory fee (point 8).
- A read of the firm bank account for a TenantAdmin (point 9).
- A count or a Dashboard line for a charge that waits for a person (point 5).

---

## Changes to other docs

Made when this file was accepted (2026-12-27). The rows of the landing are made with the code.

| Doc | Change |
| --- | --- |
| [adviser-portal-page-structure.md](adviser-portal-page-structure.md) | Routes: the routes of this file. The page of a fund: the tab Charges. History row |
| [adviser-portal-managed-funds.md](adviser-portal-managed-funds.md) | The tab Charges; the two sentences and the fee on Overview; the lines of the two kinds of a charge (FU13). History row |
| [adviser-portal.md](adviser-portal.md) | Routes: the routes of this file. The page of a Transaction: the section Fund charge and the words of a fee kind |
| [adviser-portal-advisory-fees.md](adviser-portal-advisory-fees.md), [adviser-portal-fees.md](adviser-portal-fees.md) | The fee leg of a Transaction shows "Advisory fee" and "Trade fee" (point 7). History rows |
| [README.md](README.md) | The row of this file |
| [features/fund-charges.md](../features/fund-charges.md) | §8 and §9: the pages are this file. History row |
| [features/compliance-role.md](../features/compliance-role.md) | R23: the routes of this file for the role. History row |
| [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md) | §9 step 6 and MF6: accepted |
| [docs/README.md](../README.md), [function-plan.md](../function-plan.md) | "Current work" names this file as open |

---

## History

| Date | Change |
| --- | --- |
| 2026-12-27 | Written, for review. Nine points wait for confirmation |
| 2026-12-27 | Accepted. The nine points confirmed as recommended; "Changes to other docs" made. Not landed |
| 2026-12-27 | Landed. "Found while building" added. The actions on an expense and on a payment are for an Open fund only |
| 2027-01-01 | [adviser-portal-fund-tax.md](adviser-portal-fund-tax.md) accepted: FC19, a bank receipt of a tax payment beside that of a fund charge. No row changed. Landed 2027-01-01 |
