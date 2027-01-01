---
title: Adviser Portal — Page pass
status: accepted
language: en
created: 2026-12-03
updated: 2027-01-01
related:
  - README.md
  - adviser-portal-visual-language.md
  - adviser-portal-nav-groups.md
  - adviser-portal-dashboard.md
  - adviser-portal-accounts-list.md
  - adviser-portal-place-order.md
  - adviser-portal-portfolios.md
  - adviser-portal-reports.md
  - adviser-portal-fees.md
  - adviser-portal-advisory-fees.md
  - adviser-portal-control-widths.md
  - frontend-conventions.md
  - ../roadmaps/adviser-portal-interface-roadmap.md
  - ../glossary.md
---

# Adviser Portal — Page pass

Portal cut for the pages that no other item of the interface roadmap redraws. It is item **UI8** of [adviser-portal-interface-roadmap.md](../roadmaps/adviser-portal-interface-roadmap.md), step 8 of its §8. It owns the rows `PP` below, and the table that gives every status its tone. It owns no page: each page contract keeps its rows.

The [visual language](adviser-portal-visual-language.md) reached every page at once through the tokens and the shared components. Three of its rules reach a page only when the page is changed: the tone of a status, the numeric cell, and the format of an amount. Before this cut 4 of the 53 files of the portal that draw a table had a numeric cell, 34 of the 36 status badges passed no tone, so that "Waiting for approval" and "Cancelled" were the same grey, and several pages printed an amount as the server sent it ("5000"). The page pass takes these rules to every page, one nav group at a time.

This cut needs **no server change**: no route, field, permission, problem code or BFF prefix.

**Status is `accepted`** (2026-12-03), landed 2026-12-03, every pass of "Passes landed". It is the build contract of UI8, with the [visual language](adviser-portal-visual-language.md) for every measure and colour. "Points confirmed" lists what this file decides beyond the roadmap.

## Why the pass has a spec

The roadmap planned no spec for UI8: "each a refactor under green tests", with the visual language as its contract. Reading the code and that contract shows three things a refactor cannot settle:

1. **The tone of a status is a decision, and the visual language leaves it open.** Its "Still open" says the page pass assigns each tone "by the rule". There are about 90 status words in 21 lists. Several are judgement calls: a request that a colleague rejected, a draft, a payment that failed and can be tried again. Without a table an implementer decides them one at a time and nobody reviews the whole.
2. **A tone and the form of an amount are behaviour.** A badge writes its tone as `data-tone`, and "5000" becomes "5,000.00 NZD". Each needs a failing test first ([CLAUDE.md](../../CLAUDE.md), test-first), and tests of today that read an amount as sent change. That is not a refactor under green tests.
3. **Two specs left work to the pass.** The accounts list left the custody tag of two pages and the question of the pager ([adviser-portal-accounts-list.md](adviser-portal-accounts-list.md), "Still open").

So the pass has this file. It adds no rule of look: every measure and colour stays in the visual language.

---

## Current slice

**In**

- A tone for every status that is a `StatusBadge`, by the table of "Tones".
- Four statuses that are plain text or a plain badge today, as a `StatusBadge` with a tone: a corporate action, a portfolio, an advisory fee charge and a report execution.
- `numeric` on every column of figures, in its header and its cells.
- Every amount of money in the format of the portal.
- The custody tag on the account page and in the accounts table of the customer page.
- The order of the work: seven passes, one per nav group.

**Out**

- The pages another item draws: the Dashboard (UI3, UI5), the accounts list (UI6), Place order (UI7). They follow the visual language already, or with their own cut.
- The words of any page. No label, sentence, message or column name changes. The one change of text is the form of an amount (PP6).
- The order of the columns of a table, and the layout of any page.
- A status that is written as a sentence or with its reason: the cell of the ledger check, a fill that waits ("Waiting: Not enough cash"), an entitlement with its reason, the reinvestment election. They stay text ("Statuses that stay text").
- The forms. They are on the shared controls already ("Found while writing"). How wide their controls are is [adviser-portal-control-widths.md](adviser-portal-control-widths.md).
- The shared pager. It stays as it is (point 7).
- A path before the title, and one way to name the account on the pages under an account ([adviser-portal-place-order.md](adviser-portal-place-order.md), "Still open").
- A new token, a new measure, a new shared component.
- The Customer Portal and the Back Office.
- Any server change.

---

## Routes

None is added or changed.

---

## Session

Unchanged. BFF cookie. Missing / dead session → authorize flow. Wrong role → `/forbidden`.

---

## Calls

None is added, with one exception: a page that formats an amount needs the decimal places of its currency, from `GET /currencies`. A page that does not read the currencies today reads them through the shared query, which is kept for the session. No other call, parameter or body changes.

---

## Tones

The rule is the one of the visual language ("Status tones"): `attention` when the status waits for a person of the firm, `progress` when the platform or an outside party is working on it, `done` when it ended as intended or is a standing good state, `failed` when it ended and did not do what was asked, `neutral` otherwise.

How the rule is read here, for the cases it does not name:

- **A request that a person of the firm rejected is `failed`.** It ended and did not do what was asked, and the person who asked has to notice it. A request that was cancelled is `neutral`: the one who asked withdrew it.
- **A thing set aside, ignored or removed by a person is `neutral`.** It ended by a decision, and nothing waits.
- **A draft is `neutral`.** It has not been asked of anyone yet.
- **A thing that failed and can be tried again by a person of the firm is `attention`,** not `failed`: it has not ended.
- **A thing that waits for its date is `progress`.** The platform acts on the date.

Each feature gains a tone function beside its label function (`withdrawalStatusTone` beside `withdrawalStatusLabel`), as the orders have (`orderStatusTone`). Every `StatusBadge` of feature code passes `tone`.

### Managed funds

Accepted and landed 2026-12-27 ([adviser-portal-managed-funds.md](adviser-portal-managed-funds.md), [adviser-portal-fund-dealing.md](adviser-portal-fund-dealing.md), [adviser-portal-fund-charges.md](adviser-portal-fund-charges.md)).

| List | Status | Word | Tone |
| --- | --- | --- | --- |
| A managed fund | `Open` | Open | `done` |
| | `Closed` | Closed | `neutral` |
| A unit price | `Held` | Held | `attention` |
| | `Published`, `NotPriced` | Published; No price for this day | plain text |
| A dealing settlement, a fund charge payment | `AwaitingCash`, `PaymentFailed` | as their file has them | `attention` |
| An expense | `Proposed` | Proposed, waits for a second person | `attention` |
| A fund tax quarter ([adviser-portal-fund-tax.md](adviser-portal-fund-tax.md); accepted and landed 2027-01-01) | `Held`; a payment that is `Due` | Held; as its file has it | the text of `attention` |
| | `Ready`, `Applied` | Ready to apply; Applied | plain text |
| The IRD number of a unit holder (the same) | not held after six weeks | Not held | the text of `attention` |
| A limit breach, a line of a fund limit check, a quarter end of a PIE ([adviser-portal-fund-limits.md](adviser-portal-fund-limits.md); accepted 2027-01-01, not landed) | `Open`; `Outside`; not assessed; `FirstQuarter`, `NotRemedied` | as its file has them | `attention` |
| | `Ended`, `Withdrawn`; `Inside`, `NotChecked`; every outcome; `Met`, `NotChecked`, `Excepted`, `Disregarded` | as its file has them. None has the tone `done`: "Inside" is what a check measured and no good state of the fund | `neutral` |
| Every other status of the three files | | | plain text |

### People and accounts

| List | Status | Word | Tone |
| --- | --- | --- | --- |
| A person: the customers list and page, the advisers list and page, Profile | `Active` | Active | `done` |
| | `PendingActivation` | PendingActivation | `progress` |
| | `Disabled` | Disabled | `neutral` |
| The due diligence record of a Customer: the customers list, the tab Due diligence and the page of a submission ([adviser-portal-due-diligence.md](adviser-portal-due-diligence.md), "Words and tones"; accepted 2026-12-14, landed 2026-12-14) | `None` | No record | `neutral` |
| | `InPreparation` | In preparation | `neutral` |
| | `Submitted` | Waiting for a decision | `attention` |
| | `Declined` | Declined | `failed` |
| | `Approved` | Approved | `done` |
| | a `change` | Change in preparation / Change waiting for a decision / Change declined | as the status of the same name |
| | a submission that is `Discarded` | Discarded | `neutral` |
| A restricted Customer: the customers list and the header of the customer page | `restricted` | Restricted | `attention` |
| A screening hit: the Screening page of a Customer and the list of the firm's hits ([adviser-portal-due-diligence-screening.md](adviser-portal-due-diligence-screening.md), "Words and tones"; accepted 2026-12-17) | `Open` | To decide | `attention` |
| | `NotAMatchProposed` | Not a match, to confirm | `attention` |
| | `NotAMatch` | Not a match | `neutral` |
| | `Match` | Marked as a match | `neutral` |
| A record due for review: the customers list, the status card of the tab Due diligence and the Review page ([adviser-portal-due-diligence-review.md](adviser-portal-due-diligence-review.md), "Words and tones"; accepted 2026-12-17) | `reviewDue`, `review.due` `true` | Due for review | `attention` |
| A review reason: the Review page and the list of the firm's reasons ([adviser-portal-due-diligence-review.md](adviser-portal-due-diligence-review.md); accepted 2026-12-17) | `Open` | Open | `attention` |
| | `Closed` | Closed | `done` |
| An alert of account monitoring: the list of alerts and the page of one ([adviser-portal-account-monitoring.md](adviser-portal-account-monitoring.md), "Words and tones"; accepted 2026-12-18) | `Open` | Open | `attention` |
| | `Closed`, `Explained` | Closed: explained | `neutral` |
| | `Closed`, `Unexplained` | Closed: not explained | `neutral` |
| A suspicion record: its list and its page ([adviser-portal-account-monitoring.md](adviser-portal-account-monitoring.md); accepted 2026-12-18) | `Open` | Open | `attention` |
| | `Reported` | Reported | `neutral` |
| | `NotReported` | Not reported | `neutral` |
| An ended business relationship: the header of the customer page and the Customers list ([adviser-portal-due-diligence-file.md](adviser-portal-due-diligence-file.md), "Words and tones"; accepted 2026-12-18) | `relationship` not `null` | Relationship ended | `neutral` |
| An end of the business relationship: the tab Due diligence ([adviser-portal-due-diligence-file.md](adviser-portal-due-diligence-file.md); accepted 2026-12-18) | in force | In force | `neutral` |
| | withdrawn | Withdrawn | `neutral` |
| An account: the account page, the accounts table of the customer page | `Open` | Open | `done` |
| | `Closed` | Closed | `neutral` |
| A portfolio: the portfolios list and page | active | Active | `done` |
| | not active | Inactive | `neutral` |
| A Customer's bank account: the customer page | `Pending` | Waiting for check | `attention` |
| | `Verified` | Verified | `done` |
| | `Rejected` | Rejected | `failed` |
| | `Removed` | Removed | `neutral` |
| An advisory fee charge: the advisory fee page of an account, the charge page | — | Paid | `done` |
| | — | Part paid | `progress` |
| | — | Unpaid | `progress` |
| | — | Waived | `neutral` |
| | — | Part paid, rest waived | `neutral` |

The status of a charge is worked out in the page from its three amounts (FA21). An unpaid charge is `progress`: the platform collects it when cash arrives, and nobody has to act.

### Trading

| List | Status | Word | Tone |
| --- | --- | --- | --- |
| An order, on the rebalance page | every status | As the orders table | As the orders table (visual language, "The orders table") |
| A rebalance | `Proposed` | Waiting for confirmation | `attention` |
| | `Selling` | Selling | `progress` |
| | `Buying` | Buying | `progress` |
| | a cancel request, while `Selling` or `Buying` | Cancelling | `progress` |
| | `Completed` | Completed | `done` |
| | `Incomplete` | Ended early | `failed` |
| | `Failed` | Could not be planned | `failed` |
| | `NoChange` | Nothing to trade | `neutral` |
| | `Cancelled` | Cancelled, with or without its reason | `neutral` |
| A trade settlement | `AwaitingPayment` | Paying the broker | `progress` |
| | `AwaitingReceipt` | Waiting for the broker's payment | `progress` |
| | `PaymentFailed` | Payment failed | `attention` |
| | `Disputed` | Figures differ | `attention` |
| | `Completed` | Completed | `done` |
| | `SetAside` | Set aside | `neutral` |

A payment that failed is `attention`: "Pay again" waits for a TenantAdmin (D76).

### Cash and bank

| List | Status | Word | Tone |
| --- | --- | --- | --- |
| A bank receipt | `Unmatched` | Unmatched | `attention` |
| | `Matched` | Matched | `done` |
| | `Ignored` | Ignored | `neutral` |
| | `ReturnRequested` | To be returned | `progress` |
| | `ReturnSent` | Return sent | `progress` |
| | `Returned` | Returned | `neutral` |
| A bank reconciliation run | `Agreed` | Agreed | `done` |
| | `Breaks` | <n> breaks | `attention` |
| | `NoBankBalance` | No bank balance yet | `progress` |
| | no run | Not run yet | `neutral` |
| A withdrawal | `Requested` | Waiting for approval | `attention` |
| | `Approved` | Approved, sending | `progress` |
| | `Sent` | Sent to bank | `progress` |
| | `Paid` | Paid | `done` |
| | `Rejected` | Rejected | `failed` |
| | `Failed` | Bank refused | `failed` |
| | `Returned` | Returned by bank | `failed` |
| | `Cancelled` | Cancelled | `neutral` |

A receipt that was returned is `neutral`, and a withdrawal that was returned is `failed`: the first ended as a TenantAdmin decided, the second did not pay the Customer.

### Custody

| List | Status | Word | Tone |
| --- | --- | --- | --- |
| A custody movement | `Unmatched` | In suspense | `attention` |
| | `Received` | Received | `progress` |
| | `Matched` | Matched | `done` |
| | `Ignored` | Ignored | `neutral` |
| A custodian reconciliation run | `Agreed` | Agreed | `done` |
| | `Breaks` | <n> break, <n> breaks | `attention` |
| | `NoPositions` | No positions yet | `progress` |
| A transfer of securities | `Requested` | Waiting for approval | `attention` |
| | `Approved` | Sending to the custodian | `progress` |
| | `Sent` | With the custodian | `progress` |
| | `Completed` | Completed | `done` |
| | `Rejected` | Rejected | `failed` |
| | `Failed` | Refused by the custodian | `failed` |
| | `Cancelled` | Cancelled | `neutral` |
| | `SetAside` | Set aside | `neutral` |
| A corporate action | `Announced` | Announced | `progress` |
| | `Effective` | Being applied | `progress` |
| | `Applied` | Applied | `done` |
| | `Cancelled` | Cancelled | `neutral` |
| A dividend | `Effective`, not paid yet | Waiting for payment | `progress` |
| | `Effective`, being paid | Being paid | `progress` |
| | `Applied` | Paid | `done` |

A dividend that is `Announced` or `Cancelled` has the word and the tone of a corporate action.

### Ledger

| List | Status | Word | Tone |
| --- | --- | --- | --- |
| An adjustment request | `Requested` | Waiting for approval | `attention` |
| | `Approved` | Approved | `done` |
| | `Rejected` | Rejected | `failed` |
| | `Cancelled` | Cancelled | `neutral` |

Period close and the ledger check have no status badge. The warning box of the ledger check has the `attention` tone since the visual language (VL8).

### Firm setup and Overview

| List | Status | Word | Tone |
| --- | --- | --- | --- |
| A trade fee schedule and an advisory fee schedule | — | Applies today | `done` |
| | — | Scheduled | `progress` |
| | — | Scheduled, locked | `progress` |
| | — | Earlier | `neutral` |
| An interest rate | in effect | In effect | `done` |
| | not yet | Starts <date> | `progress` |
| A migration batch | `Draft` | Draft | `neutral` |
| | `Submitted` | Waiting to be posted | `attention` |
| | `Posted` | Posted | `done` |
| | `Cancelled` | Cancelled | `neutral` |
| A report execution: the Reports page, the Reports section of the customer page | `Queued` | Queued | `progress` |
| | `Succeeded` | Succeeded | `done` |
| | `Failed` | Failed | `failed` |

The state of a schedule is worked out in the page from its dates ([adviser-portal-fees.md](adviser-portal-fees.md) and [adviser-portal-advisory-fees.md](adviser-portal-advisory-fees.md), "State"). A status of a report execution that is not in the table is `progress` until it is `Succeeded` or `Failed`.

### Statuses that become a badge

Four statuses are in a column or on a line labelled "Status" and are not a `StatusBadge` today. Each becomes one, with its word unchanged and the tone of the tables above:

| Status | Today | Where |
| --- | --- | --- |
| A corporate action, and a dividend | Plain text | The Status column of `/corporate-actions`, the Status line of `/corporate-actions/:id` |
| A portfolio | Plain text, "Active" or "Inactive" | The Status column of `/portfolios`, the Status line of `/portfolios/:id` |
| An advisory fee charge | Plain text | The Status column of `/accounts/:id/advisory-fee`, the charge page |
| A report execution | A `Badge` with an outline for "Failed" and a grey fill for any other | The history of `/reports` and of the customer page |

### Statuses that stay text

A status that is written as a sentence, or with a reason beside it, is not a badge. A badge holds a word or two.

The tab Advice of the customer page stays text throughout ([adviser-portal-advice.md](adviser-portal-advice.md), "Words"; [adviser-portal-advice-records.md](adviser-portal-advice-records.md), "Words"; both accepted and landed 2026-12-23): the parts of a fact find, the marks of a risk profile assessment, the status of an advice record, a profile match, a decision of the Customer and the status of an advice link have no tone. One thing there has one: the list "Before this record can be given" on an advice record in preparation is `attention`, since it waits for a person of the firm. No state of disclosure has a tone, on any page ([adviser-portal-disclosure.md](adviser-portal-disclosure.md), "Words"; accepted and landed 2026-12-24).

- The Status cell of the ledger check: "Cost differs", or a fault with its sentence.
- The Status cell of a fill: "Booked" with its link, "Waiting: Not enough cash", a broken fill with its outcome (D72, D77).
- An entitlement: "Waiting", "Done", "No longer held" and the like (D65), and "<n> not applied" under the status of a corporate action.
- The reinvestment election of a dividend (D95).
- "Cancelling" beside the status of an order, and "Inactive" beside a bank account of the bank reconciliation (D51, D71).

The ones that are a warning have the `attention` text colour already (VL8).

---

## Numeric cells

A column is `numeric`, in its header and in every cell, when its cells hold one of these and nothing else:

- an amount of money;
- a quantity of an instrument;
- a price, a rate or a percentage;
- a count of things ("Accounts", "Holdings", "Trades").

Not numeric:

- a date, a time, and a year;
- a reference, an account number, an id, a currency code;
- a cell that mixes a figure with words: "Pay broker 1,001.50", "AAPL quantity +10, cost +250.00 USD", "fee -400.00 NZD", "Sell 40";
- a cell with a control in it.

A note under a figure ("40 reserved", "Fee unpaid 195.89 NZD") is in its cell and is aligned with it. A figure outside a table (a line of a detail grid, a key figure) is not moved: it keeps tabular figures where it has them.

---

## Amounts

The rule is the one of the visual language ("Amounts"): an amount of money is written by `formatMoney`, "1,250.00 NZD", with the decimal places of its currency.

- **An amount printed as sent is formatted.** Examples of today: the cash balance on the account page and in the accounts table of the customer page ("5000"); the cost in the holdings table of the account page; the Cash column of the transactions list ("fee -400 NZD").
- In a table that has a Currency column, or whose header names the currency, the cell has the amount with no code, by `formatAmount`, as the accounts list has (AL8).
- A page that does not know the decimal places yet writes the amount as sent, grouped. This is what `formatMoney` does with no places.
- **A quantity, a price, a rate and a percentage keep the form their page gives them today.** A quantity is written as sent, with no trailing zeros.
- An amount inside a sentence that the server wrote (the message of a 400, a reason) is not touched.

---

## The custody tag

`CustodyTag` marks a Custodial account on the accounts list (AL7). The pass uses it where the custody mode of an account is a cell or a line of its own:

- the Custody line of the account page, `/accounts/:id`;
- the Custody column of the accounts table of the customer page, `/customers/:id`.

"External" stays plain text, as on the accounts list. The custody mode inside a sentence or beside other words ("Custodial · USD" under the title of "Value on a day", the options of the New account form) is not changed.

---

## Passes

One pass per nav group of [adviser-portal-nav-groups.md](adviser-portal-nav-groups.md), in the order of the nav. A pass lands the rules of this file on its pages and on nothing else. After a pass the full suite is green and the pages of the group were looked at in the browser, in both themes.

| Pass | Nav group | Pages | Feature folders |
| --- | --- | --- | --- |
| 1 | Overview | Reports, and the Reports section of the customer page. The Dashboard is done (UI3, UI5) | `reports` |
| 2 | Customers and accounts | The customers list and page, with the bank accounts of a Customer; the account page; Holdings; "Value on a day"; the advisory fee of an account and a charge; the portfolios list and page; Profile, which has the status of a person. The accounts list (UI6) and Place order (UI7) are done by their cuts | `customers`, `accounts`, `accountValuation`, `advisoryFees` (the pages of an account), `portfolios`, `nominatedBankAccounts` (the section of the customer page), `profile` |
| 3 | Trading | The order page; the rebalances list and page; the trade settlements list and page; the transactions list and page. The orders table is done (VL6) | `orders`, `rebalances`, `tradeSettlements`, `transactions` |
| 4 | Cash and bank | Bank receipts and a receipt; the bank reconciliation overview, a run and the history; the withdrawals list and page; Bank account checks | `statementLines`, `bankReconciliations`, `withdrawals`, `nominatedBankAccounts` (the checks page) |
| 5 | Custody | Custody movements; the custodian reconciliation overview, a run and the history; the transfers list and page; the corporate actions list, page and form | `custodyMovements`, `custodianReconciliations`, `inKindTransfers`, `corporateActions` |
| 6 | Ledger | The adjustments list and page; Period close; the ledger check and the ledger replay records | `adjustmentRequests`, `periodClose`, `ledgerCheck` |
| 7 | Firm setup | Fees, both tabs, a schedule and its forms; the advisory fee runs; Interest rates, the runs and a run; the advisers list and page; the migration batches list, page and form | `fees`, `advisoryFees` (the schedules and the runs), `interest`, `advisers`, `migrationBatches` |

Rules:

- **A table that is drawn on two pages belongs to the pass of its nav item.** The withdrawals, transfers, adjustments and orders tables are also sections of the account page; the account page has them in their new form when their pass lands.
- The forms under an account (the transaction form, Transfer, Convert, Withdraw, Adjust, Transfer securities, Close) are in pass 2: an amount they print as sent is formatted, and a table of figures in one of them takes the numeric cell.
- The accounts list passes the tone of an account like the other two pages, so that it meets PP1. What it shows does not change (AL9).
- The passes do not depend on each other. The order is a recommendation; a pass can land alone.
- When a pass lands, its row in "Passes landed" is filled.

### Passes landed

| Pass | Landed |
| --- | --- |
| 1 Overview | 2026-12-03 |
| 2 Customers and accounts | 2026-12-03 |
| 3 Trading | 2026-12-03 |
| 4 Cash and bank | 2026-12-03 |
| 5 Custody | 2026-12-03 |
| 6 Ledger | 2026-12-03 |
| 7 Firm setup | 2026-12-03 |

---

## Acceptance (PP)

Each row holds for the pages of a pass once that pass has landed, and for every page of "Passes" once the seventh has.

| ID | Behaviour |
| --- | --- |
| PP1 | Every `StatusBadge` of a page passes a tone. No file under `src/features` draws a `StatusBadge` without `tone`. |
| PP2 | The badge of each status of "Tones" has its word, as before, and `data-tone` with the tone of its row. A status that is not in the tables has the tone `neutral`. |
| PP3 | The status of a corporate action and of a dividend, of a portfolio, of an advisory fee charge and of a report execution is a `StatusBadge` with the word it has today and the tone of "Tones". The statuses of "Statuses that stay text" are text, as before. |
| PP4 | A column of "Numeric cells" has `numeric` on its header and on each of its cells. A column that is not of that kind has none. The order and the names of the columns are as before. |
| PP5 | A note under a figure is in the cell of the figure. A figure outside a table is where it was. |
| PP6 | An amount of money is written with the decimal places of its currency and grouped: with its code by `formatMoney`, or with no code by `formatAmount` in a table whose Currency column or header names the currency. A quantity, a price, a rate, a percentage and a sentence of the server are written as before. |
| PP7 | The Custody line of `/accounts/:id` and the Custody column of the accounts table of `/customers/:id` show a Custodial account with the custody tag, and an External one as the text "External". |
| PP8 | No route, permission, role gate, label, sentence, message or column name changes. No call changes, but `GET /currencies` on a page that formats an amount and did not read the currencies before. The shared pager is as before. |
| PP9 | The visual language holds as before: no file of feature code names a colour (VL8), and every portal test that does not read an amount as sent passes unchanged. |

---

## Tests

The portal tests of `src/AdviserPortal` are the executable form of these rules. Each block is in the test file of its feature and is named after the row it asserts ("adviser-portal-page-pass PP2" and the like):

| Rows | Where |
| --- | --- |
| PP1 | `src/statusTone.test.ts`, which reads every source under `src/features` that is not a test, as `src/noColour.test.ts` does, and names the file and the line of a `<StatusBadge` with no `tone` |
| PP2, PP3 | One test per list of "Tones", on its list page (or its page where it has no list): each status drawn and its badge read by its word and its `data-tone`. Each tone function is tested alone, with every status of its table and a word that is not in it, in a `*.test.ts` beside it: `shared/status/personStatus.test.ts`, `accounts/accountStatus.test.ts`, `portfolios/portfolioStatus.test.ts`, `nominatedBankAccounts/bankAccountStatus.test.ts`, `advisoryFees/chargeStatus.test.ts`, `reports/reportLabels.test.ts`, `rebalances/rebalanceLabels.test.ts`, `tradeSettlements/tradeSettlementLabels.test.ts`, `statementLines/statementLineLabels.test.ts`, `bankReconciliations/bankReconciliationLabels.test.ts`, `withdrawals/withdrawalLabels.test.ts`, `custodyMovements/custodyMovementLabels.test.ts`, `custodianReconciliations/custodianReconciliationLabels.test.ts`, `inKindTransfers/inKindTransferLabels.test.ts`, `corporateActions/corporateActionText.test.ts`, `adjustmentRequests/adjustmentRequestLabels.test.ts`, `fees/scheduleState.test.ts`, `interest/interestText.test.ts`, `migrationBatches/migrationBatchLabels.test.ts` |
| PP4, PP5 | One test per table, with `numericColumns` of `src/test/numeric.ts`: the names of the numeric headers, and of the headers over the numeric cells of a row. A table that another test already draws (a fee preview, a run, the totals of a batch) is read in that test |
| PP6, PP8 | The amounts of the customer page, the account page, the New transaction form, the Convert form, the transactions list and the adjustments table in their new form; the tests of those pages serve `GET /currencies` |
| PP7 | `features/accounts/AccountDetailPage.test.tsx` and `features/customers/CustomerDetailPage.test.tsx`, with a Custodial and an External account |

The tones live beside the label of each feature, as `orderStatusTone` does: `personStatusTone` in `shared/status/personStatus.ts` for a customer, an adviser and Profile, `scheduleStateTone` in `features/fees/scheduleState.ts` for both kinds of fee schedule, and one function in the labels file of every other feature.

Not asserted by a test: a colour value and a size. Each pass was looked at in a browser before it landed (2026-12-03): the pages of the group that have a table or a status, at a wide and a narrow window, in both themes, as a TenantAdmin, with the calls answered from fixtures.

---

## Found while writing

What a reader of the plan should know.

- **The forms need no pass.** The roadmap lists "their tables, forms and status words". The forms are on `TextField`, `SelectField` and `CheckField` already. Feature code has 23 plain controls in 13 files: the radios of five choices, the label of nine note fields over a shared text area, and one file input. None sets a colour or a height of its own that the shared controls do not have. This holds for colour and height only: the shared controls set no width, so a control fills whatever holds it, and [adviser-portal-control-widths.md](adviser-portal-control-widths.md) (roadmap UI10) gives each a width.
- **No table sets its own text size or padding.** The classes that feature code puts on a cell are `whitespace-normal`, `align-top`, a quiet fill under the two fee previews and the `attention` text colour. So "a local size is removed" has nothing to remove in a table.
- **A numeric column needs the format of an amount.** "5000" and "1250.5" aligned right do not line up on the decimal point. This is why the format of an amount is in the pass and is not left for later.
- **"No contract row changes" holds for the rows, not for every word of the docs.** A doc that quotes an amount as a page prints it today changes with the pass of its page. One is known: [adviser-portal-advisory-fees.md](adviser-portal-advisory-fees.md) says the transactions list reads "fee -400 NZD".
- **A person's status is printed as the server's word**, so a person who is not active yet reads "PendingActivation". The pass does not change words; a label for it is left open.
- **Two reconciliation items share an icon and the pager says "1 / 5".** Neither is part of the pass (point 7; nav groups, "Still open").
- **Some pages write an amount with two decimal places whatever its currency** (the ledger check, the trade settlements, the migration batches, the cost of a security leg). They are formatted, not printed as sent, so the pass leaves them; a JPY amount there reads "500.00 JPY".
- **The badges of Open, Closed, Active and Failed read their tone before the pass**, from the default of the badge. Their tests pass on the page from the start, and the tone function of each is what failed first.
- **The transactions list is wider than a window of 1,440 px** with ids in its Account and Customer columns, as before the pass.

---

## Points confirmed

Accepted 2026-12-03 as recommended. Each point states the choice, written into the sections above, and the alternative that was not taken.

1. **The pass has a spec.** Recommended: "Why the pass has a spec". The roadmap said none. Alternative: no spec; the implementer assigns each tone by the rule of the visual language, and the amounts stay as they are.
2. **The tones of "Tones".** Recommended: each by the rule, with the five readings at the head of the section. The calls that could go the other way: a rejected request is `failed` (alternative `neutral`, as a decision of the firm); a draft migration batch is `neutral` (alternative `attention`, because its author still has to submit it); a failed payment of a trade settlement is `attention` (alternative `failed`, by its word); an unpaid advisory fee charge is `progress` (alternative `attention`, because an Adviser may want to ask the Customer for cash); a scheduled fee schedule is `progress` (alternative `neutral`).
3. **Every badge passes a tone, and a test reads the sources for one that does not.** Recommended: the default of the badge covers three words only, so a new status would be grey without anyone choosing it. Alternative: "Open", "Active" and "Failed" keep relying on the default.
4. **Four plain statuses become a badge, and a status with its reason stays text.** Recommended: the roadmap asks that status words use the shared component; a word in a column named Status is the same kind of thing on every page. A sentence does not fit a badge. Alternative: only the badges of today get a tone, and plain text stays plain.
5. **The format of an amount is part of the pass.** Recommended: the visual language already says how an amount is written, and a numeric column of unformatted amounts does not line up. It changes the text of a page, so the tests of that text change. Alternative: numeric cells and tones only, and the amounts as an item of their own.
6. **A quantity, a price and a rate keep their form.** Recommended: no document says how many decimals a quantity or a price has on a page, and a rule for them is a decision about figures, not about look. Alternative: one format for a quantity and one for a price, here.
7. **The shared pager stays.** Recommended: this closes "Still open" of the accounts list. The pager is one component that every list uses; the footer the mockup drew adds the words "Page" and "of" and the page size, which no user chooses. Alternative: "Page 1 of 5" in the pager, changed in the one component, with every test that reads "1 / 5".
8. **The custody tag on two more pages only.** Recommended: these are the two places where the custody mode is a cell or a line of its own; the accounts list left exactly these. Alternative: also beside the account's name on every page under an account.
9. **Seven passes by nav group, in the order of the nav.** Recommended: as the roadmap; a user sees a whole group change at once. Alternative: by rule (every tone, then every numeric cell, then every amount), which leaves each page half done for longer.
10. **A table drawn on two pages goes with its nav item.** Recommended: the table is one component. Alternative: with the account page, in pass 2, which moves four tables of other groups into it.
11. **The acceptance ids are `PP`, in this file.** Recommended: as the other cuts of the roadmap. Alternative: rows in the visual language.

---

## Still open

- A label for `PendingActivation`.
- One format for a quantity and for a price.
- A badge for a status with a reason, when a page needs one.
- "Page 1 of 5", and the number of rows that match, in the pager.
- The tones of the Customer Portal (roadmap UI9).

---

## Changes to other docs

Made when this file was accepted (2026-12-03), but for the last two rows, which are made as each pass lands. Each doc is changed in place.

| Doc | Change |
| --- | --- |
| [adviser-portal-visual-language.md](adviser-portal-visual-language.md) | The introduction and "Where the rules apply": the page pass is this file. "Status tones": the readings of the rule, by a pointer to "Tones" here. "Still open": the tone of every status is decided here. History row |
| [adviser-portal-accounts-list.md](adviser-portal-accounts-list.md) | "Still open": the custody tag of the two pages is PP7; the pager stays (point 7) |
| [adviser-portal-dashboard.md](adviser-portal-dashboard.md) | "Account custody mode" and D16: the custody tag on the three pages (PP7). A section "Page pass" that points here. History row |
| [adviser-portal-portfolios.md](adviser-portal-portfolios.md), [adviser-portal-reports.md](adviser-portal-reports.md), [adviser-portal-advisory-fees.md](adviser-portal-advisory-fees.md) | The status of a portfolio, of a report execution and of a charge is a status badge with the tone of this file (PP3). History row |
| [README.md](README.md) | The row of this file: accepted. The row of the roadmap says so |
| [adviser-portal-interface-roadmap.md](../roadmaps/adviser-portal-interface-roadmap.md) | UI8 and §8 step 8: accepted |
| [docs/README.md](../README.md) | The roadmap row: UI8 accepted |
| [glossary.md](../glossary.md) | None: no new term |
| This file, with each pass | "Passes landed": the date of the pass |
| A doc that quotes an amount as a page prints it, with the pass of that page | The amount in its new form. Known: [adviser-portal-advisory-fees.md](adviser-portal-advisory-fees.md), the Cash column of the transactions list |
