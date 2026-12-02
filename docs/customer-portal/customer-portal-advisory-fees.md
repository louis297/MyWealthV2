---
title: Customer Portal — Advisory fees
status: accepted
phase: 3
language: en
created: 2026-12-02
updated: 2026-12-02
related:
  - README.md
  - customer-portal.md
  - ../adviser-portal/frontend-conventions.md
  - ../adviser-portal/adviser-portal-advisory-fees.md
  - ../backoffice/back-office-advisory-fees.md
  - ../roadmaps/advisory-fee-roadmap.md
  - ../features/advisory-fee-accrual.md
  - ../features/advisory-fee-collection.md
  - ../features/advisory-fee-at-closure.md
  - ../features/account-closure.md
  - ../features/accounts.md
  - ../features/interest-run.md
  - ../features/bff-customer-portal.md
  - ../glossary.md
---

# Customer Portal — Advisory fees

Portal cut for the advisory fee. It is the Customer Portal part of step 4 of [advisory-fee-roadmap.md](../roadmaps/advisory-fee-roadmap.md) §8, roadmap item **AF4**. It consumes [features/advisory-fee-accrual.md](../features/advisory-fee-accrual.md) (AF1), [features/advisory-fee-collection.md](../features/advisory-fee-collection.md) (AF2) and [features/advisory-fee-at-closure.md](../features/advisory-fee-at-closure.md) (AF3), all accepted and landed. Backend contracts live in those Feature Specs. This file owns the rows the cut adds to the page contract [customer-portal.md](customer-portal.md): the field bindings, the Customer's words and the acceptance. The Adviser Portal part is [adviser-portal-advisory-fees.md](../adviser-portal/adviser-portal-advisory-fees.md), and the Back Office part is [back-office-advisory-fees.md](../backoffice/back-office-advisory-fees.md).

Since AF2 a Customer's account is charged every month, and the Customer Portal says nothing about it. The activity of the account shows a row "Fee" with an amount. When the cash did not cover a fee, "Available to withdraw" is lower than the cash, or 0, and no row says why. The rates a Customer pays can be read through the API (advisory-fee-accrual R27) and are on no page.

This cut needs **no server change**: no route, field, permission or BFF prefix. Every new read is under `/accounts`, which the BFF already proxies ([bff-customer-portal.md](../features/bff-customer-portal.md) R20). It stays read only: a Customer waives nothing and starts nothing.

**Status is `accepted`** (2026-12-02). It is the build contract of this cut. The nine points of "Points confirmed" were accepted as recommended, and the changes of "Changes to other docs" are made. Landed 2026-12-02.

Notes from landing:

- `src/CustomerPortal/src/features/accounts/AdvisoryFeeSection.tsx` is the section of C62–C64 and C67. It reads the rates only for an Open account held on the platform that is not being closed, and the charges only once `advisoryFeeAccruedThrough` is set.
- `features/accounts/feeFormat.ts` holds the minor unit from `Intl`, the rounding half away from zero of C63, and the day of a sentence with its year when it is not the year of today.
- `AccountDetailPage.tsx` holds the row and the line of C61, the activity row of C65 and the closure read and notes of C66. The closure read is sent only for an account held on the platform (C67).
- The reads are `getAdvisoryFeeSchedule`, `getAdvisoryFeeCharges` and `getAccountClosure` in `features/accounts/accountsApi.ts`.
- The cash figures that were there before (Cash, Reserved, Available to withdraw) still print the amount as sent. The row Advisory fee owed has the currency's decimals.
- Tests: `portal.test.tsx`, block "Customer Portal advisory fees (customer-portal-advisory-fees C61–C67)".

Backend prerequisites (landed):

- `GET /accounts/{accountId}/advisory-fee-schedule` → `{ currency, current, upcoming }`, with `accounts.read`, own accounts only (advisory-fee-accrual R27). It is the read by which a Customer sees the rates; a Customer has no `fees.read`.
- `GET /accounts/{accountId}/advisory-fee-charges` (advisory-fee-collection R27). A Customer sees every field of a charge except the `note` and `waivedBy` of a waiver.
- `accruedAdvisoryFee` and `advisoryFeeAccruedThrough` on the account item, and `unpaidAdvisoryFee` on the account item and on `GET /accounts/{id}/cash-balance`; `withdrawableCash` after the unpaid fee (advisory-fee-accrual R25; advisory-fee-collection R26).
- `type` `Fee` and `advisoryFee` on the Transaction item (advisory-fee-collection R29).
- `advisoryFeeCollected` and `advisoryFeeWaived` on the item of `GET /accounts/{accountId}/closures/{id}`, which a Customer reads with `account-closures.read` (account-closure R1, R25; advisory-fee-at-closure R14).

Session stays the BFF cookie. All calls go through `/api`.

---

## Current slice

**In**

- The advisory fee a Customer owes, in the cash figures of the account page, with a line that says why less can be withdrawn.
- An "Advisory fee" section on the page of an account held on the platform: the rates of the firm that apply to the account, the rates that start later, the fee so far that is not charged yet, and the charges with what was paid, waived and is still owed.
- The activity row of an advisory fee: its label, its period, and that it is part of a larger fee when it is.
- The advisory fee an account closure took, in the note of a closing or a closed account.

**Out**

- Any server change, and any write. A Customer does not waive, pay or dispute a fee here.
- The daily amounts of an account. The API gives them to a Customer (advisory-fee-accrual R26); the page explains a fee by its charge: the days and the average value (point 5).
- A page for one charge, and a link from a fee row to its charge.
- The note and the person of a waiver. The server does not send them to a Customer.
- The schedules of the firm as a list, and the trade fee schedules. A Customer reads the rates of an account only.
- A notice that a fee is unpaid: an email or a message at sign-in.
- The Dashboard and the accounts list. Neither shows a fee.
- GST on the fee, and a tax statement of fees paid (roadmap §6).

---

## Routes

None is added. The cut changes `/accounts/:id`.

---

## Session

Unchanged from [customer-portal.md](customer-portal.md).

---

## API calls added

All under the existing `/accounts` prefix. Policy and self-scope are enforced by the backend.

| Call | When | Notes |
| --- | --- | --- |
| `GET /accounts/{id}/advisory-fee-schedule` | Account page of an Open account held on the platform that is not being closed | Own account or 404. Not called for an account held elsewhere, a closing or a Closed account |
| `GET /accounts/{id}/advisory-fee-charges?page=1&pageSize=12` | Account page of an account held on the platform whose `advisoryFeeAccruedThrough` is set | Own account or 404. An account that was never accrued has no charge, so the call is not sent |
| `GET /accounts/{id}/closures/{closureId}` | Account page of an account whose item has a `closure` that is `InProgress` or `Completed` | The two amounts of C66. Own account or 404 |

The account item, the cash balance and the Transaction list are the calls the page makes today; the cut reads four more fields of them.

---

## Dates, amounts and words

- A date (`effectiveFrom`, `periodFrom`, `periodTo`, `advisoryFeeAccruedThrough`) stays a string. In a sentence it is written as the page writes a day today (`shortDay`, "8 Feb"), with the year when it is not the year of today; in a table it is `2027-04-30`.
- An amount of money is shown with the currency code, as the cash figures of the page are. `accruedAdvisoryFee` has 8 decimals on the wire and is rounded half away from zero to the minor unit of the currency, with "about".
- A rate is `ratePercent` as sent, with "%".
- The words are the Customer's: "advisory fee", "charged", "paid", "still owed". The page does not say accrual, charge row, run or schedule.
- The examples are the accounts of advisory-fee-collection §1.1 (A, B) and of advisory-fee-at-closure §1.1 (G, H).

---

## Field bindings

### The cash figures

The cash block of an account held on the platform (C23, C33) gains one row and one line.

| Row | When | Source |
| --- | --- | --- |
| Advisory fee owed | `unpaidAdvisoryFee` of the cash balance above 0; after "Reserved" and before "From sales, not settled yet" | `unpaidAdvisoryFee` |
| Available to withdraw | As today | `withdrawableCash` |

When "Advisory fee owed" is shown, under "Available to withdraw": "The advisory fee you owe is taken off first. It is paid from the next money that comes into this account." With `withdrawableCash` 0 the line ends: "Until then nothing can be withdrawn."

For A on Monday 3 May: Cash `0.00 NZD`, Advisory fee owed `195.89 NZD`, Available to withdraw `0.00 NZD` with both sentences. After the deposit of Wednesday 5 May: Cash `1000.00 NZD`, Advisory fee owed `195.89 NZD`, Available to withdraw `804.11 NZD` with the first sentence. After the run of Thursday 6 May the row and the line are gone.

### The "Advisory fee" section

A section "Advisory fee" on the page of an account held on the platform, after the value chart and before "How to pay in".

| Account | The section shows |
| --- | --- |
| Held elsewhere | No section, and no request |
| Held on the platform, Open, not being closed | The opening sentence, the rates, the fee so far, the charges |
| Held on the platform, being closed | The charges |
| Held on the platform, Closed | "This account is closed and is no longer charged.", and the charges |

The section is not shown when there is nothing to say: on an Open account, when `current` is `null`, `upcoming` is empty, `accruedAdvisoryFee` is 0 and `advisoryFeeAccruedThrough` is `null`; on a closing or Closed account, when `advisoryFeeAccruedThrough` is `null`. While the schedule read has not answered the section waits; when it fails, the section shows what the account item and the charges give.

| Item | Binding |
| --- | --- |
| Opening sentence | "Your adviser's firm charges this fee for its advice. It is worked out each day on the value of this account, cash included, and taken from the account's cash after the end of each month." |
| Rates | `current`, as the rates table below, under "Rates now". `current` `null`: "No advisory fee is charged on this account now." |
| Later rates | For each row of `upcoming`, "From 8 Feb 2027 the rates are:" and its rates table |
| Fee so far | With `accruedAdvisoryFee` above 0: "Fee so far, not charged yet: about 98.55 NZD". Under it: "Counted up to 18 May. Each day is added two days later." with the day of `advisoryFeeAccruedThrough` |

The rates table of a schedule, from its `bands`:

| Bands | Shown |
| --- | --- |
| One band | One sentence: "1% a year of the account's value." |
| Several | A table with the columns "Part of the account's value" and "Rate a year". The first row is "Up to 500,000.00 NZD", a middle row "From 500,000.00 to 1,000,000.00 NZD", the last row "Above 1,000,000.00 NZD". Under it: "Each rate is charged only on its part of the value." |

**Charges.** A table from the charges read, the latest period first, under "Fees charged":

| Column | Source |
| --- | --- |
| Period | "<periodFrom> to <periodTo>" |
| Days | `days` |
| Average value | `averageValue` |
| Fee | `amount`. With `waivedAmount` above 0, under it: "64.38 NZD of this fee was waived by your adviser's firm." |
| Paid | `collectedAmount` |
| Still owed | `unpaidAmount`, or "—" when 0 |

Under the table: "The fee of a period is the daily fees of its days added up. The average value is the average of the account's value over those days." When `totalCount` is above the rows shown, a button "Show earlier" reads the next page of 12 and adds its rows. With no charge: "No fee has been charged yet."

### The activity row

A Transaction of the activity is **an advisory fee** when its `advisoryFee` is not `null`.

| Row | Cell |
| --- | --- |
| Type | "Advisory fee" in place of `Fee`. Under it: "For 2027-04-01 to 2027-04-30". When the leg on this account is less than `advisoryFee.chargeAmount`, a second line: "Part of a fee of 595.89 NZD." |
| Booked at | As today: `bookedAt` in local time. A fee is never booked on an outside date (C57) |
| Amount | As today: the leg on this account, `-400.00 NZD` |

A `Fee` Transaction with `advisoryFee` `null` keeps today's row.

### An account closure

The note of C26 gains the advisory fee the closure took, from the closure read.

| Account | Change |
| --- | --- |
| Being closed | With `advisoryFeeCollected` above 0, after the sentence of C26: "An advisory fee of 98.55 NZD was taken first." |
| Closed, its latest closure `Completed` | After "Closed on <date>.": "An advisory fee of 3.00 NZD was taken before the account was closed." when `advisoryFeeCollected` is above 0, and "40.84 NZD of advisory fee was waived by your adviser's firm." when `advisoryFeeWaived` is above 0 |

While the closure read has not answered, and when it fails, the note is as today.

---

## Acceptance

Rows of the page contract, in the form of [customer-portal.md](customer-portal.md). The ids continue its `C` rows.

| ID | Given | When | Then |
| --- | --- | --- | --- |
| C61 | A Customer with an account held on the platform whose `unpaidAdvisoryFee` is above 0 | Account page | The cash block shows "Advisory fee owed" with the amount, after "Reserved", and under "Available to withdraw" the sentence about the fee, with "Until then nothing can be withdrawn." when `withdrawableCash` is 0. An account that owes nothing, and an account held elsewhere, show neither. |
| C62 | A Customer with an Open account held on the platform, the firm having a schedule in its currency | Account page | An "Advisory fee" section with the opening sentence and "Rates now": one sentence for one band, the table for several. Each schedule of `upcoming` has its heading with the date and its table. With no schedule today and one that starts later: "No advisory fee is charged on this account now." above the later rates. The page shows no schedule id and no link. |
| C63 | A Customer with an account whose `accruedAdvisoryFee` is above 0 | Account page | "Fee so far, not charged yet: about <amount>", rounded to the minor unit, with "Counted up to <day>. Each day is added two days later." under it. |
| C64 | A Customer with an account that has been charged | Account page | "Fees charged" lists the charges, the latest period first, 12 to a read, with the columns above; a waived charge has its sentence, and no note or name. "Show earlier" adds the next 12. An account accrued and not charged yet shows "No fee has been charged yet." |
| C65 | A Customer with an advisory fee in the activity | Account page activity | The row is labelled "Advisory fee" with "For <periodFrom> to <periodTo>" under it, and "Part of a fee of <chargeAmount>." when the leg is less than the charge. Two collections of one charge are two rows with the same period. |
| C66 | A Customer with an account that is being closed, or was closed by an account closure | Account page | The note of C26 gains the fee the closure took, and for a closed account the fee it waived, from the closure read. With both amounts 0, or with no answer, the note is as before. |
| C67 | A Customer | Account page of an account held elsewhere; of an account never accrued whose firm has no schedule; of a closing or Closed account | An account held elsewhere shows no section and sends none of the three reads. An Open account with nothing to say shows no section. A closing account shows the charges only; a Closed one shows its sentence and the charges; neither sends the schedule read. |

---

## Tests

Portal tests assert the cash rows of A before its deposit, after it and after the fee is paid; the section for each kind of account of the table, and when it is hidden; the rates of one band, of three bands and of a schedule that starts later; the fee so far with its rounding and its day; the charges table with a part paid charge, a waived charge and "Show earlier"; the three forms of the activity row; the two notes of a closure; and that an account held elsewhere sends none of the three reads. The time zone of the tests is `Pacific/Auckland`.

Do not re-prove here what the server decides: a rate, an accrual, a charge, what is owed, what a Customer may read, or tenant isolation.

---

## Messages

| Situation | Message |
| --- | --- |
| Under "Available to withdraw", a fee is owed | The advisory fee you owe is taken off first. It is paid from the next money that comes into this account. |
| The same, nothing can be withdrawn | Until then nothing can be withdrawn. |
| The opening sentence of the section | Your adviser's firm charges this fee for its advice. It is worked out each day on the value of this account, cash included, and taken from the account's cash after the end of each month. |
| No schedule applies today | No advisory fee is charged on this account now. |
| One band | 1% a year of the account's value. |
| Under a rates table | Each rate is charged only on its part of the value. |
| The fee so far | Counted up to 18 May. Each day is added two days later. |
| Under the charges | The fee of a period is the daily fees of its days added up. The average value is the average of the account's value over those days. |
| A waived charge | 64.38 NZD of this fee was waived by your adviser's firm. |
| No charge yet | No fee has been charged yet. |
| A Closed account | This account is closed and is no longer charged. |
| A closing account | An advisory fee of 98.55 NZD was taken first. |
| A closed account, a fee was taken | An advisory fee of 3.00 NZD was taken before the account was closed. |
| A closed account, a fee was waived | 40.84 NZD of advisory fee was waived by your adviser's firm. |

---

## Points confirmed

Accepted 2026-12-02 as recommended. Each point states the choice, written into the sections above, and the alternative that was not taken.

1. **A file of its own in this folder, which owns its rows.** Recommended: roadmap AF4 asks for one page contract per portal. [customer-portal.md](customer-portal.md) stays the contract of the portal and gets a section that points here, as the Adviser Portal contract points to its cuts; the rows it already has are changed in place. Alternative: the rows carried by the Adviser Portal file and moved into customer-portal.md, as the steps of the ledger replay roadmap did.
2. **Everything is on the account page.** Recommended: the roadmap names the account page, a Customer has few accounts, and the fee belongs to one account. Alternative: a "Fees" nav item with the fees of every account.
3. **The owed fee is a row of the cash figures.** Recommended: it is the one place where a Customer sees that less can be withdrawn than the cash, and the row is the reason. The Customer sees no figure below 0: the page shows "Available to withdraw", which is never below 0. Alternative: the Adviser's "Available" with its minus sign.
4. **The rates are a small table in the Customer's words, and the later rates are shown.** Recommended: the roadmap target is that a Customer can see the rates (roadmap §3), and a rate that starts next month is what a Customer most needs to see before it starts; there is no notice by email (roadmap §6). Alternative: the rate that applies today only.
5. **A charge is explained by its days and its average value, not by a table of days.** Recommended: twelve rows a year tell a Customer what was charged, on what value, and what is still owed. The daily amounts stay with the Adviser, who can open the stored value of each day. Alternative: an expandable list of the days of each charge, from the accrual read the Customer may call.
6. **The fee so far is rounded to the minor unit and says "about".** Recommended: a charge is the rounded sum of its days (advisory-fee-collection R4), so the figure is close to what the month's fee will be so far. Eight decimals mean nothing to a Customer. Alternative: round down, as the interest earned so far (C29).
7. **A waiver is shown, without its reason.** Recommended: the server sends a Customer the amount and the time and withholds the note and the person (advisory-fee-collection R27). Without the sentence the columns of a waived charge would not add up. Alternative: show the waived part as paid.
8. **The fee of a closure is one more read, on a closing or closed account only.** Recommended: the `closure` object of the account item has no fee (advisory-fee-at-closure R14), and a Customer who is paid less than the cash they saw should be told why at the note of the payout. Alternative: nothing, since the fee is also a row of the activity.
9. **The rows are C61 to C67, and no glossary term is added.** Recommended: the ids continue the page contract. The Customer's words ("fee so far", "still owed") are words of the page, not terms of the domain. Alternative: an id series of this file.

### Found while writing

- **A fee row already shows in the activity, as "Fee".** The type has no label, so the page prints its name with the amount of the leg. Nothing breaks (advisory-fee-collection §9).
- **"Available to withdraw" already counts the fee.** The cash block shows `withdrawableCash`, which is after the unpaid fee since AF2. Only the reason is missing.
- **The Customer Portal has no page that shows `availableCash`.** C23 named "Available to withdraw" with `availableCash`; since orders (C33) the row shows `withdrawableCash`. So a Customer never sees a figure below 0.
- **The portal cannot read the currencies.** The BFF does not proxy `/currencies` (bff-customer-portal R20). The page takes the minor unit of a currency from the browser (`Intl`), as it does for the interest earned so far (C29), and C63 does the same.
- **A Customer learns of a new rate only by opening the page.** There is no notice period and no message (roadmap §6). C62 shows the later rates as soon as the firm has written them.
- **A fee can be paid out of a dividend or of interest.** Money that comes in is taken by the next run (advisory-fee-collection, found while writing). The line of C61 says "the next money that comes into this account" for that reason.

---

## Still open

- The daily amounts for a Customer, and a page for one charge.
- A notice of a new rate and of an unpaid fee.
- The fees of a year as one figure, for a Customer's own records.
- The firm's name in the sentences, in place of "your adviser's firm" ([customer-portal.md](customer-portal.md), "Still open").
- GST on the fee (roadmap §6).

---

## Changes to other docs

Made when this file was accepted (2026-12-02). Each doc is changed in place.

| Doc | Change |
| --- | --- |
| [customer-portal.md](customer-portal.md) | "Current slice" and Routes: the account page shows the advisory fee. "API calls used by the portal": the three calls. C23, C33: the row "Advisory fee owed" and the line (C61). C26: the fee of a closure (C66). A section "Advisory fees" that points here for C61–C67. Front matter. History row |
| [README.md](README.md) | The row of this file: accepted |
| [features/advisory-fee-accrual.md](../features/advisory-fee-accrual.md), [features/advisory-fee-collection.md](../features/advisory-fee-collection.md), [features/advisory-fee-at-closure.md](../features/advisory-fee-at-closure.md) | §9 of each: the Customer Portal rows are this file |
| [features/account-closure.md](../features/account-closure.md) | §9: C26 as changed |
| [features/bff-customer-portal.md](../features/bff-customer-portal.md) | R20: no prefix added; the `/accounts` row names the new reads |
| [advisory-fee-roadmap.md](../roadmaps/advisory-fee-roadmap.md) | AF4 and §8 step 4: accepted, for this portal |
| [docs/README.md](../README.md), [future-plans.md](../future-plans.md) | The roadmap row and step 4: this file accepted |
