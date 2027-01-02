---
title: "Fund pricing errors: a wrong unit price and its compensation"
status: accepted
language: en
owner: ""
created: 2026-12-27
last_updated: 2027-01-02
related:
  - ../roadmaps/managed-fund-roadmap.md
  - ../adr/0013-roles-authorization-single-user-table.md
  - ../adr/0021-outside-parties-behind-ports.md
  - ../adr/0022-derived-cost-restated-in-place.md
  - ../adr/0023-accounts-of-a-managed-fund.md
  - ../function-plan.md
  - ../known-issues/four-eyes-rule-separates-accounts.md
  - managed-funds.md
  - fund-valuation.md
  - fund-units.md
  - fund-dealing.md
  - fund-charges.md
  - fund-tax.md
  - fund-tax-statements.md
  - fund-update.md
  - valuation-run.md
  - account-valuation.md
  - closed-day-market-data.md
  - market-data-history.md
  - outside-date-booking.md
  - corporate-actions.md
  - withdrawals.md
  - bank-returns.md
  - deposit-matching.md
  - trade-settlement.md
  - bank-reconciliation.md
  - account-closure.md
  - posting.md
  - holdings.md
  - transaction-source.md
  - custody-modes.md
  - period-close.md
  - ledger-replay.md
  - account-performance.md
  - customer-statement.md
  - tax-year-events.md
  - reports.md
  - trade-confirmation.md
  - fee-income-report.md
  - compliance-role.md
  - outbox.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../glossary.md
---

# Fund pricing errors: a wrong unit price and its compensation

Item **MF7** of [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md), step 7 of its §9: "pricing errors". It writes the roadmap's **Q11** as rules, the half of **Q12** that is the question a person asks, and the points of the item's "Also decide". It answers what three specs left to it: [fund-units.md](fund-units.md) (MF3) R26 and R48, [fund-dealing.md](fund-dealing.md) (MF4) R46 and [fund-charges.md](fund-charges.md) (MF5) R41. MF1 to MF6 are accepted and landed.

After MF6 a managed fund has a price for every pricing day, people who come in and go out at it, and a fee inside it. A published price is never changed ([fund-units.md](fund-units.md) R26). So when a price turns out to be wrong, nothing on the platform says so, and the people who dealt at it keep what they got.

This slice adds the **pricing error**: the firm's record that the published price of one or more pricing days was wrong, with the price each day should have had. The published price stays. The platform lists every application and redemption that was dealt at a wrong price, and works out for each account what it got too little or too much. The size of the error is shown beside the fund's **materiality threshold**, and two TenantAdmins say whether it is material. A material error is put right in five ways: units for a unit holder who got too little and still holds units; money for one who has left; a payment of the firm into the fund for what the fund lost; a notice to each person who got too little; and a report with the content the Regulations ask for. Before any of that, a **price check** answers the question that starts it: would a past day now price differently.

It is the first correction of the platform that pays compensation, and the first payment of the firm into a fund.

It refines the roadmap in one place. The roadmap closes an error "by issuing or cancelling units for current unit holders". This spec cancels no unit: a unit holder who gained by the error keeps the gain, and the firm pays the fund for it (R17, §11 point 8).

New: the tables `PricingErrors`, `PricingErrorDays`, `PricingErrorDeals` and `PricingErrorCompensationLines`, and changes to seven tables (one script); two fields of the pricing settings; one Transaction type and two kinds of its source; one reason of a register line; one direction of a dealing settlement; two kinds of line of a fund valuation; one match method of a statement line; a compensation step in the valuation run; one domain event; two catalog reports; the routes of §8; eight glossary terms. No permission, port, job, queue, AppHost resource or setting of a host. No change to a portal, a BFF allow-list, a seed or the simulator.

**Status is `accepted` (2026-12-27), landed 2026-12-27.** It is a build contract. Where the code and its tests are: §13. The thirty points of §11 were confirmed as recommended on 2026-12-27, and with them the answer Q11 of the roadmap and the rest of Q12. The docs listed in §12 were changed with the acceptance; the rows marked "with the code" changed when it landed.

Nothing in this spec says that an error the platform records is a pricing error under the Act, that the platform's threshold is what makes one material, that its arithmetic restores a person as the Regulations ask, that its notice or its report is the one a regulation asks for, or that a firm which uses it meets the law (roadmap P9). §11 names what was read.

---

## 1. Summary

| | After MF6 | After this slice |
| --- | --- | --- |
| Would a past day now price differently | Nobody can ask | A price check: the platform works the day out again as the books stand now, and shows the result beside the published price. It writes nothing (R5 to R8) |
| A published price that was wrong | Stays, and nothing says so | Stays. A pricing error records the day and the net asset value it should have had; the platform works out the correct price (R9 to R11) |
| How large it is | — | The difference as a percentage of the correct price, beside the materiality threshold of the fund, 0.30% at the start (R4, R11) |
| Who says it is material | — | Two TenantAdmins: one proposes the outcome with a reason, another approves it. The platform only measures (R21, R22) |
| Who was affected | — | Every instruction dealt at the price of a day of the error, worked out again at the correct price (R14 to R16) |
| What an account is owed | — | One compensation line per account, netted over its deals (R17) |
| A unit holder who got too little and holds units | — | Is issued the units they are short of, at no cost (R27) |
| One who got too little and has left | — | Is paid the difference into the Custodial account, by the fund (R28, R32) |
| One whose account is closed | — | Is paid by the firm outside the platform, and a TenantAdmin records it (R29) |
| A difference below the fund's least compensation | — | Nothing is issued or paid; the person is told (R18) |
| A unit holder who got too much | — | Keeps it. The firm pays the fund what the fund lost (R17, R20) |
| The management fee on value that was not there | Stays with the firm | Is part of the firm's payment (R19) |
| How the firm pays | — | By itself, into the fund bank account, with a reference that the platform matches (R33) |
| When units are issued and money is credited | — | In the valuation run, in the dealing step of the next pricing day that is published (R25) |
| The net asset value | — | Counts what the firm owes the fund and what the fund owes former unit holders, from the day after (R34) |
| The unit holder's document | — | A Pricing Error Notice per account that got too little (R37, R38) |
| The firm's document | — | A Pricing Error Report with the seven matters of regulation 98, on request (R39, R40) |
| An error that is not material | — | Leaves the record, and nothing else (R23) |

The rule that distinguishes this slice: **a wrong price is never rewritten; it is measured, decided by two people, and put right forward.** The fund gives back what it gained, the firm pays what the fund lost, and nothing is taken from a unit holder.

### 1.1 Worked example

The fund is the `North Balanced Fund` of [fund-charges.md](fund-charges.md) §1.1: base currency NZD, unit `NBF`, priced Monday to Friday, a price and units to 4 decimals, a management fee of 1.00% a year. Nobody has dealt since February, so 1,001,508.1781 units are on issue at the end of Monday 2027-06-07. From 2027-05-01 the pricing settings have a least compensation of 5.00 NZD; the materiality threshold has its starting value, 0.30%. All figures are invented and are worked out here once; they are the numbers of the tests (roadmap P11).

The cause. The fund holds 1,000 shares of `KORU`, an invented share in NZD that the data vendor prices. `KORU` consolidates 10 for 1 with the ex date Tuesday 06-08: the vendor's close is 0.60 on 06-07 and 6.00 on 06-08. Nobody enters the consolidation until Friday 06-11 at 15:00. By then the valuation runs of 06-10 and 06-11 have stored 06-08 and 06-09 with 1,000 shares at 6.00: 6,000.00 where 600.00 is right, 5,400.00 too much on each day. From 06-10 on the stored days are right ([account-valuation.md](account-valuation.md) R18).

The two prices:

| Day | Net asset value the price was worked out from | Units on issue, day before | Published | Correct net asset value | Correct price | Too high by | Reaches 0.30% |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Tue 06-08 | 1,107,560.00 | 1,001,508.1781 | **1.1059** | 1,102,160.00 | **1.1005** | 0.49% | yes |
| Wed 06-09 | 1,126,950.00 | 1,017,305.7184 | **1.1078** | 1,121,550.00 | **1.1025** | 0.48% | yes |

Who dealt at them:

| Pricing day | Who | Instruction | As dealt | At the correct price | Loss, NZD |
| --- | --- | --- | --- | --- | --- |
| 06-08 | Sam Patel | Application of 20,000.00 | 18,084.8177 units | 18,173.5574 units | 97.66: 88.7397 units short |
| 06-08 | Taylor Reid | Application of 3,000.00 | 2,712.7226 units | 2,726.0336 units | 14.65: 13.3110 units short |
| 06-08 | Jordan Lee | Redemption of 5,000.0000 units | 5,529.50 | 5,502.50 | −27.00: 27.00 too much |
| 06-09 | Riley Chen | Application of 500.00 | 451.3450 units | 453.5147 units | 2.39: 2.1697 units short |
| 06-09 | Casey Wong | Redemption of all 40,000.0000 units | 44,312.00 | 44,100.00 | −212.00: 212.00 too much |

Taylor Reid redeemed everything a few days later, at the price of 06-14, and holds no unit since.

How the figures are worked out:

- **The correct price.** 1,102,160.00 ÷ 1,001,508.1781 = 1.10050025, a price of 1.1005. The difference: (1.1059 − 1.1005) ÷ 1.1005 = 0.4907%, shown as 0.49%. The threshold test multiplies: 0.0054 × 100 = 0.54 is at least 0.30 × 1.1005 = 0.33015.
- **Sam Patel.** 20,000.00 ÷ 1.1059 = 18,084.8177, rounded down. At 1.1005 it is 18,173.5574. Sam is short of 88.7397 units, worth 88.7397 × 1.1005 = 97.66 at the correct price.
- **Jordan Lee.** 5,000.0000 × 1.1059 = 5,529.50, and at 1.1005 it is 5,502.50. Jordan got 27.00 too much, and the unit holders who stayed paid for it.
- **Riley Chen.** 2.1697 units short, worth 2.1697 × 1.1025 = 2.39. That is below the fund's least compensation of 5.00.
- **What the fund lost.** 27.00 + 212.00 = **239.00**.
- **The management fee.** The fee of each of the two days was worked out on 5,400.00 that was not there: 1.00 ÷ 100 × 5,400.00 ÷ 365 = 0.14794521 a day, **0.29589042** for the two.
- **The firm's payment.** 239.00 + 0.29589042 = 239.29589042, to the cent **239.30**.

What the people do, and when:

| When (UTC) | Who | What | After it |
| --- | --- | --- | --- |
| Mon 06-21 09:00 | TenantAdmin A | `GET …/unit-price-checks?from=2027-06-01&to=2027-06-17` | Two days differ: 06-08, published 1.1059, checked 1.1005; 06-09, published 1.1078, checked 1.1025. Both reach the threshold |
| Mon 06-21 09:30 | TenantAdmin A | `POST …/pricing-errors` with the cause, `foundOn` 2027-06-21, the text for the notice, and the two days with their correct net asset values | A `Draft` with the two prices, the five deals and five compensation lines |
| Mon 06-21 10:00 | TenantAdmin A | `POST …/{errorId}/propose` with `Material` and a reason | `Proposed` |
| Mon 06-21 10:05 | TenantAdmin A | `POST …/{errorId}/approve` | 400: `A pricing error is approved by a second person.` |
| Mon 06-21 11:00 | TenantAdmin B | `POST …/{errorId}/approve` | `Approved`. Nothing is posted yet |
| Wed 06-23 13:00 | `worker` | The run through 06-21 publishes the price of 06-21, deals, and then applies the error | Sam holds units: a `UnitIssue` of 88.7397 `NBF` with no cash, and a register line `Issue` dated 06-21. Taylor holds none: a `UnitCompensation` of 14.65 NZD on `Taylor custodial NZD`, unsettled. A `Compensation` settlement of 14.65 from the fund bank account to the client money account. Riley: nothing. The error is `Applied`; the firm's payment of 239.30 is `AwaitingReceipt`, reference `PE-7C1E44B09A3F` |
| Wed 06-23 13:05 | bank job | Sends the 14.65; the bank pays | A `TransferOut` of 14.65 on the fund account. Taylor's 14.65 can be withdrawn |
| Wed 06-23 13:10 | outbox | Delivers the event of the error | Three Pricing Error Notices: Sam Patel, Taylor Reid and Riley Chen |
| Thu 06-24 09:40 | The firm | Pays 239.30 from its own bank account to the fund bank account, with the reference | A credit line, matched: a `TransferIn` of 239.30 on `North Balanced Fund NZD`. The firm's payment is `Received`, and the error is settled |
| Thu 06-24 13:00 | `worker` | The run through 06-22 | The fund valuation of 06-22 has a line `CompensationReceivable` 239.30 and a line `CompensationPayable` 14.65. Its price divides by 975,133.0805 units, Sam's 88.7397 among them |
| Fri 06-25 10:00 | TenantAdmin A | `POST /reports/request` for the Pricing Error Report of the error | A stored PDF |

Who reads what, on Friday 06-25:

| Who asks | Route | Answer |
| --- | --- | --- |
| TenantAdmin | `GET /managed-funds/{id}/pricing-errors/{errorId}` | The item of §8.1: `Applied`, settled, with the two days, the totals and the firm's payment |
| TenantAdmin | `GET /managed-funds/{id}/unit-prices/2027-06-08` | The item of [fund-units.md](fund-units.md) §8.1, still `Published` at 1.1059, with `pricingError`: the error, its status and the correct price 1.1005 |
| TenantAdmin | `GET /managed-funds/{id}/unit-register/lines` | The line of Sam Patel: `Issue`, 2027-06-21, 88.7397 units, reason `PricingErrorCompensation` |
| Sam Patel | `GET /transactions/{id}` of the `UnitIssue` | The Transaction with `pricingErrorCompensation` and its notice |
| ComplianceOfficer | The reads of this slice under `/managed-funds` | 200. Every write → 403 |
| Adviser, Customer | Any route of this slice under `/managed-funds` | 403 |
| TenantAdmin of another Tenant | Any of them | 404 |

What the example shows:

- **The price of 06-08 is still 1.1059.** Every valuation, statement and return that read it reads it still. The correct price is on the pricing error, beside it.
- **The fund gives back what it gained.** Sam and Taylor paid 112.31 too much for their units. Sam gets units and Taylor money, and both come out of the fund.
- **The firm pays what the fund lost.** Jordan and Casey keep their 239.00. The firm pays it, with the fee it earned on value that was not there.
- **Nobody is asked for anything.** No unit is cancelled and no money is taken back.
- **A small difference is told and not paid.** Riley gets a notice that says 2.39 is below 5.00.
- **Two people.** The person who proposes that an error is material, or that it is not, cannot be the one who approves it.

---

## 2. Scope

**In**

- Domain: `PricingError` with its days, its deals and its compensation lines; the rules of a correct price, of the difference of a deal, of a compensation line and of the firm's payment; the two fields of `UnitPricingSettings`; the new reason of a register line, direction of a dealing settlement, Transaction type, source kinds and kinds of a fund valuation line.
- Application: the commands and queries of §7 under `src/Application/ManagedFunds/PricingErrors/`; the price check; the compensation step of the valuation run; the handling of the bank's line for the firm's payment; the two reports.
- Database: one script (§6).
- HTTP: the routes of §8.
- Tests: §10, with the cross-tenant 404, and the worked example of §1.1 as fixed numbers.

**Out**

- Pages in the Adviser Portal, the Customer Portal and the Back Office, the BFF allow-lists and a pricing error in the rich seed: a portal spec of its own, written with this item (roadmap §9). The routes of this slice are called from Scalar and from tests.
- A price that is changed. A published unit price and its price row stay as written ([fund-units.md](fund-units.md) R26), and so does every stored result that read it: a stored valuation of an Account, an advisory fee accrual, a return, a statement.
- Units cancelled, or money asked back, from a unit holder who gained by an error (R17, §11 point 8).
- Interest on a compensation, and the change of the unit price between the day of a deal and the day it is put right (R17, §11 point 11).
- A day worked out again by the platform for the days after a wrong deal. The units on issue after a wrong deal are off by the units the deal was wrong by, until the error is applied. The correct price of a day is worked out with the units its record divided by (R11, §11 point 5).
- A second pricing error on a day that is already in one that was applied (R10).
- Units cancelled for tax at a wrong price: MF9 adds them to the deals of an error (R46).
- A fund expense that accrued too much. An accrual row never changes ([fund-charges.md](fund-charges.md) R16), and this slice gives back the management fee only (R19).
- A wrong price that held nobody back: a price that should have been held and was published, a late price, a day passed over without need. A pricing error is about a price that people dealt at or were valued at.
- The record of what the firm agreed with its supervisor, and a login for the supervisor: candidate MF20. Sending a notice or a report to anybody: the platform stores the documents (R37, R39).
- Counting working days, and "as soon as is reasonably practicable": the platform shows dates and counts calendar days (roadmap Q23).
- A change of the symbol or the launch price of a fund that were typed wrong ([fund-units.md](fund-units.md) §11 "Still open"; §11 point 27).
- A payment from the firm bank account that the platform sends. The firm pays by itself; the platform has no connection to that account ([fund-charges.md](fund-charges.md) R22).

---

## 3. Stories

1. As a TenantAdmin I ask whether the prices of the last weeks would now be worked out differently, so that I find an error before a unit holder does.
2. As a TenantAdmin I record that the price of a day was wrong, with the cause and the net asset value the day should have had.
3. As a TenantAdmin I see how large the error is beside the threshold of the fund, and who dealt at the wrong price.
4. As a TenantAdmin I propose that the error is material, or that it is not, with my reason, and a second TenantAdmin approves it.
5. As a unit holder who got too few units I am issued the units I am short of, and I am told.
6. As a former unit holder who was paid too little I am paid the difference, and I am told.
7. As a unit holder who stayed I am not worse off because somebody else got too much: the firm pays the fund.
8. As the firm I pay one amount into the fund with one reference, and the platform finds it.
9. As a TenantAdmin I ask for a report of the error with what the Regulations ask a manager to report.
10. As a ComplianceOfficer I read the errors, the two people of each, the deals, the lines and the documents, and write nothing.
11. As the author of the next items I find, for a day whose price was wrong, the correct price beside the published one.

---

## 4. Rules

### 4.1 Access

| ID | Rule |
| --- | --- |
| R1 | **Access.** No new permission. The reads of R7 and R41 to R43 take `managed-funds.read` (SystemAdmin, TenantAdmin, ComplianceOfficer; [managed-funds.md](managed-funds.md) R1). The writes of R12, R21, R22, R24 and R29 take `managed-funds.manage` (TenantAdmin). An Adviser and a Customer hold neither → 403. Missing or dead Bearer → 401, never 302. A disabled current Tenant → 403. A fund or a pricing error of another Tenant, an error or a line that is not of the fund or the error in the path, or an unknown id → 404, not 403. A TenantAdmin and a ComplianceOfficer name no Tenant: a `tenantId` in a query or a body → 400. A SystemAdmin reads the fund of any Tenant by its id. Path ids and JSON ids are PublicId; `{date}` is a day as `yyyy-MM-dd`. The two reports follow the rules of their scope (R37, R39). |
| R2 | **Who does what** (roadmap Q20, P1). A TenantAdmin asks for a price check, records a pricing error and proposes its outcome. A second TenantAdmin approves the outcome (R22). One TenantAdmin writes the follow-up of an error and records a payment made outside the platform. The `worker` applies an approved error. The firm pays its part by itself, from its own bank account. A ComplianceOfficer and a SystemAdmin read. An Adviser and a Customer read nothing under `/managed-funds`: a Customer meets an error in a Transaction on the account and in a notice. No role is added. |

### 4.2 Words and settings

| ID | Rule |
| --- | --- |
| R3 | **Words** (roadmap Q24). A **pricing error** is the firm's record that the published unit price of one or more pricing days of a managed fund was wrong: the days, the net asset value each should have had, the cause in the firm's words, and when the firm found it. The **correct price** of a day of a pricing error is the price the day should have had, worked out by the platform from that net asset value (R11). A **price check** is the platform working a past pricing day out again as the books stand now (R5). A **compensation line** is what one Account is owed, or gained, over the deals of one pricing error (R17). The **firm compensation payment** is what the firm pays into the fund for one pricing error (R20, R33). The **materiality threshold** and the **least compensation** are the two settings of R4. "Pricing error", "material", "reimburse" and "compensate" are also words of the Financial Markets Conduct Act 2013 and its Regulations; the platform's words claim no more than what this spec says (§11). |
| R4 | **Two settings more** (roadmap Q11, P7). The pricing settings of a fund ([fund-units.md](fund-units.md) R9 to R11; [fund-dealing.md](fund-dealing.md) R4) gain two fields, so a row has nine. `pricingErrorThresholdPercent`: above 0 and at most 100, with at most 2 decimals; starting value 0.30. `minimumCompensationAmount`: 0 or more, in the base currency with at most its decimal places; starting value 0, which is no minimum. They are dated with the row, written by the same routes with the same rules, and a row in effect is never changed. The two are optional in every body that carries a row, on `POST /managed-funds/{id}/unit` and on the two writes of a row: a missing one takes its starting value, also in a `PUT`, so a page that does not know them still writes a row (§9). A value outside its shape → 400 `errors` at the field. The threshold of a day of a pricing error is that of the settings of that day. The least compensation and the `unitDecimals` of a pricing error are those of the settings of its last day. So no firm changes, after an error, the number the error is measured against. The starting values are a start that a firm sets to its governing document. 0.30 is the figure of an industry draft that a news article reports (roadmap §2); it is not a rule of law, and neither value is a statement of what is material. |

### 4.3 The price check

| ID | Rule |
| --- | --- |
| R5 | **What a price check is** (roadmap Q12). A price check works out one past pricing day of a fund again, as the books stand at the moment of the read, and shows the result beside the published price. It is for a day whose unit price is `Published` on the basis `NetAssetValue` or `StatedValue`; a day on the basis `Launch` has no check, because nothing was divided. It writes nothing, changes nothing and opens nothing. A person who reads a difference records a pricing error (R12), or does not. No job runs a check and nothing tells a person of a difference they did not ask for: a stored day stays as written, and a check is a question. |
| R6 | **How a day is worked out again.** The check builds the fund valuation of day `d` again with these lines. (a) An `Account` line for each fund account expected on `d` ([fund-valuation.md](fund-valuation.md) R7): the valuation of that account for `d` as the valuation read works it out now ([account-valuation.md](account-valuation.md) R3 to R19), with the position cut at the end of `d`, the price and rate rows as they are now, and the same basis for a split, a consolidation or a bonus that was entered by hand since (its R18). (b) A `DividendReceivable` line for each entitlement that [fund-valuation.md](fund-valuation.md) R10 counts on `d`, with the entitlements as they are now. (c) Every other line of the stored fund valuation of `d`, as stored: the dealing lines, the fund charges payable, and the two kinds of R34. The lines are folded with the rate rows as they are now and added up ([fund-valuation.md](fund-valuation.md) R12 to R14). `checkedNetAssetValue` is the result. `checkedPrice = Round(checkedNetAssetValue ÷ units, priceDecimals, AwayFromZero)`, with the `units` and the `priceDecimals` of the unit price record of `d`. |
| R7 | **The reads.** `GET /managed-funds/{id}/unit-price-checks?from=&to=` (`managed-funds.read`): `from` and `to` are required days, `from` on or before `to`, at most 31 days from the first to the last (else 400 `errors.From` / `errors.To`; `A check covers at most 31 days.`). → `{ items }`, one item per day of the range that has a check (R5), oldest first: `{ date, basis, currency, publishedPrice, pricedNetAssetValue, checkedNetAssetValue, checkedPrice, differencePercent, thresholdPercent, reachesThreshold, complete, pricingErrorId }`. `pricedNetAssetValue` is the figure the published price was worked out from: the stated value on the basis `StatedValue`, else the net asset value of the record. `differencePercent = Round((publishedPrice − checkedPrice) ÷ checkedPrice × 100, 2, AwayFromZero)`; `reachesThreshold` is the test of R11 with the checked price. When the checked valuation is not complete ([fund-valuation.md](fund-valuation.md) R14), `complete` is `false` and `checkedPrice`, `differencePercent` and `reachesThreshold` are `null`. `pricingErrorId` is the pricing error that has the day (R10), or `null`. `GET /managed-funds/{id}/unit-price-checks/{date}` → the item with `managedFundId`, `unitsOnIssue`, `priceDecimals`, `storedNetAssetValue`, `checkedAt` and `lines`: `{ kind, side, accountId, accountName, currency, storedAmount, checkedAmount, storedValue, checkedValue, difference }`, sorted as the lines of a fund valuation. `{date}` not a date → 400 `errors.Date`; a day with no check → 404. A fund with no unit → an empty list. Both reads take no lock and no `Idempotency-Key`. A line that is on one side only, as the dividend that was entered late, has an amount and a value of 0 on the other. A value is `null` on a line that is not `Counted`; `difference` is `checkedValue − storedValue` with 0 in the place of a `null`, so the differences of the assets less those of the liabilities add up to `checkedNetAssetValue − storedNetAssetValue`. |
| R8 | **What a check sees, and what it does not.** A check sees what changed the value of a past day after it was stored. It does not see a mistake that the books still hold. The table below gives each case. So a check with no difference does not prove that a price was right, and a person may record a pricing error whatever a check says. |

| What happened after the day was stored | In a check |
| --- | --- |
| A split, a consolidation or a bonus was entered by hand, with an ex date on or before the day | Seen: the valuation read puts the quantity and the price on the same basis ([account-valuation.md](account-valuation.md) R18) |
| A price row or a rate row that was missing was inserted | Seen, unless the day is closed: a read of a closed day leaves out a late row ([closed-day-market-data.md](closed-day-market-data.md) R5) |
| A dividend was entered late for an earlier ex day | Seen ([fund-valuation.md](fund-valuation.md) R10) |
| A dividend that the day counted was ended by two people ([dividends.md](dividends.md) §4.14) | Seen: its line has nothing now |
| A booking was made late on a fund account: a fill reported late, an adjustment, a Reversal | Not seen. It is booked at the platform time, never on a day before yesterday ([outside-date-booking.md](outside-date-booking.md) R6, R7), so the position of the past day is as it was |
| A close of the data vendor was wrong | Not seen. A final price row never changes ([market-data-history.md](market-data-history.md) R4) |
| A ledger replay restated a cost | No difference. A cost is in no net asset value ([ADR 0022](../adr/0022-derived-cost-restated-in-place.md) rule 14) |
| A fund charge was accrued on a wrong value | Not worked out again. The check takes the charges payable as stored; R19 measures the fee |

### 4.4 The pricing error

| ID | Rule |
| --- | --- |
| R9 | **The record.** A pricing error is of one fund. It has `cause` (trimmed, 1 to 2,000 characters: the nature and the cause of the error, in the firm's words); `foundOn` (a day: when the firm became aware of it; on or after the first day of the error and not after the platform's UTC date); `noticeText` (trimmed, 1 to 1,000 characters, optional in a draft: what the notice tells a unit holder about the error); its days (R10); the working of R13; a status; and the people and the times of each step. Status: `Draft`, `Proposed`, `Approved`, `Applied` or `NotMaterial`. `Applied` and `NotMaterial` are final. It also has the follow-up of R24. |
| R10 | **The days.** 1 to 366 days, each `{ date, correctNetAssetValue }`. A day must be a pricing day of the fund whose unit price is `Published` on the basis `NetAssetValue` or `StatedValue`, on or before the fund's `dealtThrough`, named once, and in no other pricing error of the fund whose status is not `NotMaterial`. Else 400 at `errors["Days[i].Date"]`: `No unit price was published for 2027-06-12.`; `The price of 2027-02-01 was the launch price: no unit was on issue.`; `The dealing of 2027-06-21 is not done yet.`; `2027-06-08 is already in a pricing error of this fund.` The days need not follow each other. So a day has at most one pricing error that counts, and a day whose error was applied never gets a second one. |
| R11 | **The correct price, and the size.** `correctNetAssetValue` is the net asset value of the fund on that day as the firm states it should have been, in the base currency: above 0, with at most the decimal places of the base currency. It is one figure, after the fund charges of the day, as a stated value is ([fund-units.md](fund-units.md) R30). `correctPrice = Round(correctNetAssetValue ÷ units, priceDecimals, AwayFromZero)`, with the `units` and the `priceDecimals` of the unit price record of the day. It must be above 0 and must not equal the published price: else 400 `errors["Days[i].CorrectNetAssetValue"]`, `The correct price of 2027-06-08 is the published price, 1.1059.` `errorPercent = Round((publishedPrice − correctPrice) ÷ correctPrice × 100, 2, AwayFromZero)`: above 0 when the published price was too high. The day **reaches the threshold** when `Abs(publishedPrice − correctPrice) × 100` is at least `pricingErrorThresholdPercent × correctPrice`, with the threshold of the settings of the day (R4); the test multiplies and never divides. `overstatement = pricedNetAssetValue − correctNetAssetValue` (R7), which is below 0 when the day was understated. A pricing error reaches the threshold when one of its days does. The unit price record and its price row are not touched: the correct price is stored on the pricing error, beside the published one ([fund-units.md](fund-units.md) R26). A figure so far from the published price that a result does not fit its column of §6 is refused too: 400 `errors["Days[i].CorrectNetAssetValue"]`, `The figures of 2027-06-08 at this value are too large to store. Check the value.` |
| R12 | **Record, change, delete.** `POST /managed-funds/{id}/pricing-errors` (`managed-funds.manage`) with `cause`, `foundOn`, the optional `noticeText` and `days` → 201 `{ "id" }` with `Location`. The fund must have a unit (else 400 under the empty `errors` key, `The fund has no unit.`) and be Open (`The fund is closed.`). Then R9 to R11. The error is `Draft`, with the caller and the platform time as entered by and at. While it is `Draft`: `PUT …/{errorId}` with the whole body and `rowVersion` → 204, with the same checks, and the caller becomes the person who entered it; `DELETE …/{errorId}` → 204. Any other status → 400 under the empty `errors` key, `This pricing error is Proposed and cannot be changed.` Missing `rowVersion` → 400; stale → 409 `stale_row_version`. No `Idempotency-Key`: a repeat of a create is refused by its days. A draft posts nothing and tells nobody. A change that moves the first day of the error past a `correctedOn` that the follow-up already has (R24) → 400 `errors.Days`, `The cause was put right on 2027-06-07, before the first day of the error. Change the follow-up first.` |
| R13 | **The working is stored.** Every write of a draft works out R14 to R20 and stores the result with the error: the figures of each day, the deals, the compensation lines and the three amounts. A read never works them out again. Each input is a row that no longer changes: a `Published` unit price, a `Dealt` instruction ([fund-dealing.md](fund-dealing.md) R12), the settings of a past day, an accrual row. So the figures that a second person approves are the figures that were proposed, and the figures of an error do not move while it waits. |

### 4.5 Who was affected, and by how much

| ID | Rule |
| --- | --- |
| R14 | **The deals of an error.** Every `Dealt` dealing instruction of the fund whose `pricingDay` is a day of the error ([fund-dealing.md](fund-dealing.md) R14, R42). Its price is the published price of that day. A `Rejected` and a `Cancelled` instruction are not deals. A register line of another reason dated on such a day, a compensation of another error among them, was not priced and is not a deal. A unit holder tax line that cancelled or issued units at the price of such a day is a deal too ([fund-tax.md](fund-tax.md) R33; accepted 2026-12-28, landed 2026-12-28). |
| R15 | **The deal as it should have been.** The platform works each deal out again by the rules that dealt it ([fund-dealing.md](fund-dealing.md) R15, R16), with the correct price `q` of its pricing day in the place of the published price, and everything else as it was: what was asked for and its form, the `unitDecimals` and the `minimumHoldingUnits` of the settings of the pricing day, the decimal places of the currency, and `held`, the quantity of the unit Instrument on the Account just before the deal's Transaction. The result is `correctUnits` and `correctAmount`. An application that buys no unit at `q` has both 0: it would have been rejected. A tax deal is worked out again from its net tax: the units it would have cancelled or issued at `q` ([fund-tax.md](fund-tax.md) R22, R33; accepted 2026-12-28, landed 2026-12-28). |
| R16 | **The difference of a deal.** `unitsShort` is the units the Account would hold more, had the deal been at `q`: for an application `correctUnits − units`, for a redemption `units − correctUnits`. `cashShort` is the money it would have more: for an application `amount − correctAmount`, for a redemption `correctAmount − amount`. Either is below 0 when the Account got more than at `q`. `lossUnits = unitsShort + cashShort ÷ q`, not rounded. `loss = Round(unitsShort × q + cashShort, dp, AwayFromZero)`, with `dp` the decimal places of the base currency: the difference in money, at the correct price of the day of the deal. A `loss` above 0 is what the unit holder got too little. A `loss` below 0 is what the unit holder got too much; the fund, which is the unit holders who stayed, lost that amount. For units cancelled for tax `unitsShort` is `units − correctUnits`, for units issued for a tax credit `correctUnits − units`, and `cashShort` is 0 ([fund-tax.md](fund-tax.md) R33; accepted 2026-12-28, landed 2026-12-28). |
| R17 | **Compensation line** (regulation 99(2)(a)). One line per Account that has at least one deal of the error. Its `loss` is the sum of the `loss` of its deals and its `lossUnits` the sum of their `lossUnits`: a person who gained on one deal and lost on another is owed the net. Its `position` is `Disadvantaged` when `loss` is above 0, `Advantaged` when it is below 0, and `Unaffected` when it is 0. A `Disadvantaged` line has `units = RoundDown(lossUnits, unitDecimals)`, the units the Account is short of, or 0 when that is below 0, and `amount` = `loss`; which of the two it gets is decided when the error is applied (R26). An `Advantaged` line gets no entry: no unit is cancelled and no money is asked back. The `fundLoss` of the error is the sum of `−loss` over its `Advantaged` lines. So the fund gives back what it gained from those who got too little, and is paid by the firm what it lost to those who got too much (R20). Nothing is added for interest or for the change of the price since the day of the deal. |
| R18 | **The least compensation** (regulation 99(3)). A `Disadvantaged` line whose `loss` is below the `minimumCompensationAmount` of the error (R4) is `belowMinimum`: it gets no units and no money, and what the fund gained from it stays in the fund. It still gets a notice (R37). The test is per Account. |
| R19 | **The management fee on value that was not there** (regulation 99(2)(c)). A day `e` of the error with `overstatement(e)` above 0 stands for itself and for each day after it that is not a pricing day, up to the next pricing day: such a day carries the closes of `e` ([fund-valuation.md](fund-valuation.md) R4). For each of those days `c` that has a `ManagementFee` accrual row ([fund-charges.md](fund-charges.md) R16): `excess(c) = Min(amount of the row, Round(ratePercent of the row ÷ 100 × overstatement(e) ÷ 365, 8, AwayFromZero))`. `managementFeeExcess` is their sum, with 8 decimals. It is the fee the firm was accrued on value the fund did not have. No accrual row is changed, and the fund still pays the fee it accrued; the firm gives the excess back in its payment (R20). A day that was understated gives nothing: the platform accrues no fee again, so the firm bears that. A fund expense does not depend on the value of the fund and has no excess. A day that has no accrual row yet when the draft is written, as the weekend after a Friday that was found at once, is not in the excess; a change of the draft works it out again. |
| R20 | **What the firm pays.** `firmPaymentAmount = Round(fundLoss + managementFeeExcess, dp, AwayFromZero)`. It is one amount per pricing error, in the fund's base currency. With an amount of 0 the firm pays nothing. |

### 4.6 The outcome, by two people

| ID | Rule |
| --- | --- |
| R21 | **Propose.** `POST …/{errorId}/propose` (`managed-funds.manage`) with `outcome`, `reason` (trimmed, 1 to 500 characters) and `rowVersion` → 204. `outcome` is `Material` or `NotMaterial`. Allowed on a `Draft` (else 400 under the empty `errors` key, `This pricing error is Approved and cannot be proposed.`). `Material` needs a `noticeText`: else 400 `errors.NoticeText`, `Write what the notice tells a unit holder before the error is proposed as material.` The error becomes `Proposed`, with the outcome, the reason, the person and the time. The platform proposes nothing and refuses no outcome: it shows the size of each day beside the threshold, and a person says what that means (roadmap P1). `POST …/{errorId}/withdraw` with `rowVersion` → 204, by any holder of `managed-funds.manage`: a `Proposed` error becomes `Draft` again and the proposal is dropped. |
| R22 | **Approve** (four eyes). `POST …/{errorId}/approve` (`managed-funds.manage`) with `rowVersion` → 204, by a TenantAdmin **other than the one who proposed it**: the same person → 400 under the empty `errors` key, `A pricing error is approved by a second person.` Not `Proposed` → 400, `This pricing error does not wait for approval.` With the outcome `NotMaterial` the error becomes `NotMaterial` (R23). With `Material` it becomes `Approved`, and the next valuation run applies it (R25); the approval itself posts nothing. Both outcomes take two people: an outcome of `NotMaterial` decides that nobody is compensated, and it is not left to the person who found the error. The rule compares two person ids, as every four-eyes rule of the platform does ([known issue](../known-issues/four-eyes-rule-separates-accounts.md)). Missing `rowVersion` → 400; stale → 409 `stale_row_version`. |
| R23 | **Not material.** A `NotMaterial` error leaves the record and nothing else: no unit, no money, no payment of the firm, no notice and no event. The management fee excess is not paid either. Its figures stay as they were worked out, with the reason and the two people. It never changes. Its days are free for a later pricing error (R10), which is how a firm corrects a decision it regrets. |
| R24 | **Follow-up.** `PUT …/{errorId}/follow-up` (`managed-funds.manage`) with `correctedOn`, `preventionSteps` and `rowVersion` → 204, in any status, by one person. `correctedOn`: a day or `null`, the day the cause was put right; on or after the first day of the error and not after the platform's UTC date. `preventionSteps`: `null`, or trimmed, 1 to 2,000 characters: what the firm did or will do so that it does not happen again. Both are words of the firm for its report (R40) and change no figure. They may be written when they are known, and the report says "Not stated yet." until then. |

### 4.7 Applying an approved error

| ID | Rule |
| --- | --- |
| R25 | **The compensation step.** An `Approved` error is applied by the valuation run, in the dealing step of a pricing day `d` of the fund whose unit price is `Published` ([fund-dealing.md](fund-dealing.md) R13), after the instructions of the day are dealt. The step takes every pricing error of the fund that is `Approved` when it starts, in `Id` order, and each `Disadvantaged` line of it that is not `belowMinimum` and has no remedy yet, in `Id` order, each in its own database transaction with the Account row locked (R26 to R29). Then the database transaction that ends the dealing of `d`, under the lock on the fund's row, stores the `Compensation` settlement of `d` (R32) and makes each of those errors `Applied`, with `appliedDay` = `d`, the time, the run and its firm compensation payment (R33). An error with no line to apply becomes `Applied` there too. On a day with no price the errors wait for the next pricing day that is published. It is done here and not at the approval because a register line is never dated before the latest pricing day that has a unit price record, and the units a stored price divided by never change ([fund-units.md](fund-units.md) R15, R21): the dealing step is the one place where the register of a fund moves, between the price of a day and the next day. A decision on `webapi` applies nothing; `POST /valuation-runs` is the way to apply at once. |
| R26 | **Units, money, or outside the platform** (regulation 99(4)(b), (c)). The remedy of a line is decided when it is applied, with the Account row locked. `held` is the quantity of the unit Instrument on the Account then. `Units`: `held` is above 0 and the line's `units` are above 0; the Account is a current unit holder. `Payment`: otherwise, when the Account is Open and no closure of it is in progress; the Account is a former unit holder, or the units it is short of round to none. `OutsidePlatform`: otherwise; nothing can be posted on the Account. The remedy is stored on the line and never changes. |
| R27 | **Units.** A Transaction of type `UnitIssue` on the Account ([fund-dealing.md](fund-dealing.md) R21): one security leg of plus the line's `units` of the unit Instrument and no cash leg. Its unit dealing detail has the fund, the pricing day `d`, the published price of `d` and the units. In the same database transaction a register line `Issue` ([fund-units.md](fund-units.md) R13): the Account, the units, `date` = `d`, the new reason `PricingErrorCompensation`, the compensation line and the Transaction. The units count in the units on issue from the end of `d`, so in the price of the next pricing day. They are issued at no cost: the cost of the holding does not change and its average cost falls, as if the application had been dealt at the correct price. It is posted whatever the status of the Customer. The units have the `unitDecimals` of the error (R4), and the register line is checked against them, also when the settings of `d` have fewer: a row that is written after the error does not stop the compensation. |
| R28 | **Money.** A Transaction of the new type `UnitCompensation` on the Account: one `Principal` cash leg of plus the line's `amount`, and no security leg. The line is counted in the `Compensation` settlement of `d` (R32). Until that settlement is received the amount is **unsettled cash** of the Account, as the money of a redemption is ([fund-dealing.md](fund-dealing.md) R30): it can buy and cannot be withdrawn. |
| R29 | **Outside the platform.** Nothing is posted for a line with the remedy `OutsidePlatform`. The firm pays the person by itself, as regulation 99(4)(c) names it: by direct credit to a bank account or by cheque. `POST …/{errorId}/compensation-lines/{lineId}/record-payment` (`managed-funds.manage`) with `paidOn` (a day, on or after `appliedDay` and not after the platform's UTC date), `note` (trimmed, 1 to 500 characters) and `rowVersion` → 204: the line stores both with the person and the time. A line with another remedy, or one that is already recorded → 400 under the empty `errors` key, `This line is not paid outside the platform.` / `This payment is already recorded.` The platform moves no money for such a line and checks nothing about the payment. The fund keeps what it gained from that person; nothing is netted against the firm's payment. |
| R30 | **In the ledger.** Both Transactions are booked at the platform time at which the line is applied, read after the lock ([fund-dealing.md](fund-dealing.md) R20), with the new source kind `PricingErrorCompensation` and the PublicId of the compensation line, and the memo `Pricing error compensation`. They are built by `Transaction.PostUnitIssue` and the new `Transaction.PostUnitCompensation`, without the manual entry matrix ([custody-modes.md](custody-modes.md) R7); `CreatedBy` is the worker's system name. No route creates either, and a hand reverse is refused: 400 under the empty `errors` key, `A compensation for a pricing error is corrected by its fund.` Each posting releases nothing and reserves nothing. To the return of an account and to funds under management neither is an external flow: the leg of a `UnitCompensation` has the effect of the cash leg of a `Sell` ([account-performance.md](account-performance.md) R7), so a compensation shows as return in the period it is booked in. To the tax-year ledger a `UnitIssue` with no cash leg is an acquisition with a `principal` of 0, and a `UnitCompensation` gives no event: it has no security leg ([tax-year-events.md](tax-year-events.md) R9, R10). Neither raises `DealingInstructionDealt`, so no Unit Confirmation is made; the notice of R38 states what was issued or paid. |
| R31 | **A failure, and the count.** A failure while one line is applied (any exception) rolls that line back and is logged with its PublicId. The fund stops there, as at a failed instruction ([fund-dealing.md](fund-dealing.md) R22): `dealtThrough` stays, the fund is counted as failed, and the next run goes on at that line. The lines applied before it stay applied. The stored run gains one count, `pricingErrorsApplied`. |

### 4.8 The money

| ID | Rule |
| --- | --- |
| R32 | **A third direction of a dealing settlement.** `Compensation`, beside `Applications` and `Redemptions` ([fund-dealing.md](fund-dealing.md) R23): the fund's active fund bank account in the base currency pays the Tenant's active client money account. The fund has at most one per pricing day. Its `amount` is the sum of the `amount` of the lines with the remedy `Payment` that were applied in the dealing step of that day, over every pricing error; none is stored for a sum of 0. Each of those lines names it. Everything that [fund-dealing.md](fund-dealing.md) R23 and R25 to R29 say of a `Redemptions` settlement holds for it: the reference, the reserved cash of the fund account, `AwaitingCash` and `pay`, the payment through the bank port, the `TransferOut` on the fund account from the bank's debit line (memo `Compensation`), the credit line on the client money account, a rejection and a return. A line is **settled** when its settlement is received. The reserved cash of the fund counts it with the redemption settlements, so it comes before a fund charge ([fund-charges.md](fund-charges.md) R26). |
| R33 | **The firm compensation payment.** A pricing error has a `reference`: `PE-` and the first 12 characters of its PublicId, upper case, unique in the Tenant. Its `firmPayment` is the `firmPaymentAmount`, the reference and a status. The status is `None` until the error is `Applied`, and for ever when the amount is 0; an error that becomes `Applied` with an amount above 0 gets `AwaitingReceipt`. The firm pays by itself, from its own bank, into a fund bank account of the fund in the base currency, with the reference. The platform sends nothing: it has no connection to the firm bank account ([fund-charges.md](fund-charges.md) R22). A credit line of a fund bank account of the fund, with no `returnOf` and the kind `Transfer`, whose reference text, trimmed and compared without regard to case, equals the reference of a pricing error of the line's Tenant, is the firm's payment and is never matched as a deposit. When the payment is `AwaitingReceipt`, the line is in the base currency, the amount equals its amount and the fund has an Open account in the base currency: in one database transaction, with the fund account row locked, the line becomes `Matched` with the new method `PricingErrorPayment` and the error; a `TransferIn` is posted on the fund account: one `Principal` cash leg of the amount, the new source kind `PricingErrorPayment` with the error's PublicId, the bank receipt detail and the booking time of a deposit ([deposit-matching.md](deposit-matching.md) R32), memo `Pricing error compensation`; and the payment becomes `Received` with `receivedAt` and the Transaction. Otherwise the line is `Unmatched` with `SettlementMismatch`. The matched line cannot be unmatched, like the line of a dealing settlement (400 `errors.Status`). The check runs with that of a dealing settlement ([fund-dealing.md](fund-dealing.md) R28), before deposit matching. This is one more way by which money comes into a fund that has a unit ([fund-dealing.md](fund-dealing.md) R34). A receipt that the bank recalls after it was matched leaves the recall line `Unmatched` with `RecallNotCovered`. The platform sends no reminder and adds no interest. |
| R34 | **Two kinds of line of a fund valuation** ([fund-valuation.md](fund-valuation.md) R30). `CompensationReceivable`, an asset: a pricing error has a line on day `e` when its `appliedDay` is before `e`, its `firmPaymentAmount` is above 0, and its `TransferIn` (R33) does not exist or has a `bookedAt` at or after 00:00 UTC of `e + 1`. The line names the error and the fund's account in the base currency; its `amount` is the `firmPaymentAmount`, so it is `Counted` with no rate. `CompensationPayable`, a liability: a `Compensation` settlement has a line by the rule of a `RedemptionsPayable` line ([fund-dealing.md](fund-dealing.md) R32). So from the day after `appliedDay` the net asset value counts what the firm owes the fund and what the fund owes former unit holders, and the units issued are in the units on issue: the price of the next pricing day is the first one after the correction, whether the money has moved or not. The firm's debt counts until it is booked, also when the firm is late. No stored fund valuation changes. |
| R35 | **Bank reconciliation.** In a run of a client money account ([bank-reconciliation.md](bank-reconciliation.md) R10), the cash leg of a `UnitCompensation` is split by the settlement of its line, as the legs of a deal are by the settlement of their instruction ([fund-dealing.md](fund-dealing.md) R35): no item once the credit line of the settlement is matched on that account, and the item `UnitDealingUnsettled` until then. `openDealingSettlements` counts a `Compensation` settlement. In a run of a fund bank account, the `TransferOut` of a `Compensation` settlement and the `TransferIn` of the firm's payment are in the ledger through a line of that account and make no item. No item kind is added. |
| R36 | **Settled, and open.** An `Applied` error is **settled** when its firm compensation payment is `None` or `Received`, every `Compensation` settlement its lines name is `Completed`, and every line with the remedy `OutsidePlatform` has its payment recorded. It is worked out on the read; no status follows `Applied`. A pricing error is **open** when it is `Draft`, `Proposed` or `Approved`, or `Applied` and not settled. |

### 4.9 The documents

| ID | Rule |
| --- | --- |
| R37 | **Pricing Error Notice** (regulation 99(2)(b)). Catalog row: code `customer-pricing-error-notice`, PublicId `70938645-6afd-4381-b5cb-5844f6a2d5b5`, name "Pricing Error Notice", function "A notice to a Customer of a pricing error of the firm's managed fund, with what was done to put it right.", scope `Customer`, allowed triggers `["event"]`, active. It has no request by hand, no schedule and no batch, and no new permission, as the Unit Confirmation ([fund-dealing.md](fund-dealing.md) R37). The event `PricingErrorApplied` is raised by the error when it becomes `Applied`, with `TenantId`, the PublicId of the error and `OccurredAt`, and is stored in the outbox in that database transaction ([outbox.md](outbox.md) R1). The handler stores one execution for each `Disadvantaged` line of the error, a `belowMinimum` one and one paid outside the platform included: trigger kind `Event`, event key `{lineId}:Notice`, snapshot `{ "customerId", "pricingErrorId", "compensationLineId", "document": "Notice" }`, when the report is active and granted to the Tenant. It does not read the choice of the Customer for automatic reports. An `Advantaged` and an `Unaffected` line get none: nothing was done for them. A `NotMaterial` error raises nothing. The platform stores the document and sends nothing: regulation 99(4)(d) asks that a notice is given or sent to the person, and that is the firm's to do. The Fund Exit Notice of [fund-tax-statements.md](fund-tax-statements.md) (R23; accepted 2026-12-28, landed 2026-12-28) is made the same way. |
| R38 | **What the notice prints.** The generator reads the error, its days, the line, its deals, the Transaction of the line if it has one, the fund, the Tenant's firm details, the Customer's name and the Account. Every number is a stored field; it forms none. Header: the firm block; the title "Notice of a pricing error"; "Customer: {name}"; "Account: {account name} ({currency})"; "Fund: {fund name} ({symbol})"; "Generated: {time} (UTC)". Then "What happened": the `noticeText` of the error, as written. Then a table "Your dealing at these prices", one row per deal of the line: "Pricing day"; "Instruction" (`Application of 20,000.00 NZD`, `Redemption of 5,000.0000 units`, `Redemption of all units`); "Price published"; "Correct price"; "As dealt" (the units of an application, the money of a redemption, and both for a redemption by amount); "At the correct price"; "Difference", the `loss` of the deal with the currency, with "in your favour" when it is below 0. Under it "In all: {loss} {currency}." Then "What we have done", one of four. `Units`: "We issued {units} units of {fund} to this account on {UTC date of bookedAt}, at no cost to you. They are the units you are short of." `Payment`: "We paid {amount} {currency} into this account on {date}. It can be withdrawn once the fund has paid it into our client money account." `OutsidePlatform`: "We owe you {amount} {currency}. Nothing can be paid into this account, so {firm} will pay you directly." `belowMinimum`: "The difference is below {minimum} {currency}, the least amount this fund pays for a pricing error. Nothing was issued or paid." Under it, each printed as written: "The published price of a day is not changed. The correct price is shown here for your records."; "Check this against your own records. If it is not what you expect, tell {firm}."; "Every date is a UTC date." It prints no tax, no balance, no holding, no other person, and no statement that it is the notice or the confirmation a regulation asks for (roadmap P9). The same line always prints the same content. A tax deal has "Units cancelled for tax of 172.40 NZD" or "Units issued for a tax credit of 9.87 NZD" as its "Instruction", and its units under "As dealt" and "At the correct price" ([fund-tax.md](fund-tax.md) R33; accepted 2026-12-28, landed 2026-12-28). |
| R39 | **Pricing Error Report** (regulations 97 and 98). Catalog row: code `pricing-error-report`, PublicId `259619e7-bf90-40ae-be83-931f0a9a27fb`, name "Pricing Error Report", function "One pricing error of a managed fund of the firm: its cause, its size, who was affected and what was done.", scope `Tenant`, allowed triggers `["manual"]`, active. Access as the Fee Income Report ([fee-income-report.md](fee-income-report.md) R23): `reports.tenant.create` to request, `reports.tenant.read` to list and download, which only a TenantAdmin holds. Parameters of a request: `{ "pricingErrorId": "<publicId>" }`, required: 400 `errors.pricingErrorId`, `pricingErrorId is required.`; an error that is not of the Tenant → 400 `errors.pricingErrorId`, `The pricing error was not found.`; a `Draft` → 400 `errors.pricingErrorId`, `A draft has no report. Propose its outcome first.` Any other field → 400 `errors.parameters`, `unknown field.` The stored snapshot is `{ pricingErrorId }`. No schedule and no batch. A report may be asked for more than once: regulation 98(2) asks for a further report when more is known, and each execution prints the error as it is then, with its status and the time. The platform sends it to nobody. |
| R40 | **What the report prints.** Header: the firm block; the title "Pricing Error Report"; "Fund: {name} ({symbol}), {base currency}"; "Supervisor: {the fund's supervisor name}" ([managed-funds.md](managed-funds.md) R4); "Status: {status}", with "settled" or "not settled" on an `Applied` error; "Generated: {time} (UTC)". Then eight sections, the first seven in the order of regulation 98(1). **1. The fund.** The name of the fund and of the firm. **2. The nature and the cause.** The `cause`, as written. **3. The size.** One row per day: "Pricing day"; "Published price"; "Correct price"; "Difference" (`errorPercent`, "of the correct price"); "Net asset value used"; "Correct net asset value"; "Threshold of the fund"; "Reaches the threshold" (Yes / No). Under it the largest difference of the days. **4. Who was affected.** The number of deals; the number of Accounts and of Customers that got too little, split into those that hold units of the fund when the report is made and those that hold none; the same for those that got too much; "The fund has one class of units." **5. The dates.** The first and the last day of the error; "Found on"; the calendar days from the first day to the day it was found; "Cause put right on" (`correctedOn`, or "Not stated yet."); the days of the proposal and of the approval, with the two people and the reason. **6. What was done, or will be.** For a `NotMaterial` error: "Two people of the firm decided that this error is not material. Nothing was issued or paid.", and the figures below as worked out. Otherwise: the total of what is owed to those who got too little; once applied, the units issued, the money paid into accounts and the money to pay outside the platform, each with its number of Accounts, and the day it was done, when an Account got it; the number and the total of the lines below the least compensation, with the minimum; "What the fund lost" (`fundLoss`); "Management fee on value that was not there" (`managementFeeExcess`, 8 decimals); "Payment of the firm into the fund" with its amount, its reference and "Received on {date}" or "Not received yet.", or "Not due: the error is not material." for a `NotMaterial` error, or "Nothing to pay." for an amount of 0; before the error is applied, "The compensation is approved and not applied yet." or "The outcome is proposed and not approved yet." **7. What was done so that it does not happen again.** `preventionSteps`, or "Not stated yet." **8. What to know about these figures.** Each printed as written: "The published prices are not changed. A correct price is worked out from the net asset value that the firm stated for the day."; "A difference is measured at the correct price of the day of the deal. No interest is added."; "A unit holder who got too much keeps it. The firm pays that amount into the fund."; "Dates are UTC dates, and days are calendar days."; "Whether an error is material is decided by the firm. The threshold is a setting of the fund." It names no Customer and no Account, and makes no statement that it is the report a regulation asks for (roadmap P9). The generator checks that the lines add up to the totals; when they do not, the execution is `Failed`. Section 4 counts the dealing instructions, and beside them, when there are any, the entries for the tax of a quarter ([fund-tax.md](fund-tax.md) R33; accepted 2026-12-28, landed 2026-12-28). |

### 4.10 Reads

| ID | Rule |
| --- | --- |
| R41 | **List.** `GET /managed-funds/{id}/pricing-errors` (`managed-funds.read`) → list envelope, the latest `lastDay` first, then newest first. Optional filters: `status` (one or more names, comma-separated; unknown → 400 `errors.Status`) and `open=true` (R36). An item is `{ id, status, settled, firstDay, lastDay, dayCount, largestErrorPercent, reachesThreshold, currency, dealCount, firmPaymentAmount, foundOn, enteredAt }`. `largestErrorPercent` is the `errorPercent` of the day whose difference is the largest, with its sign. `page` default 1, `pageSize` default 20, at most 100. |
| R42 | **Item.** `GET …/{errorId}` → the item of §8.1: the fields of R41, `managedFundId`, `cause`, `noticeText`, `days` (`{ date, publishedPrice, basis, pricedNetAssetValue, unitsOnIssue, priceDecimals, correctNetAssetValue, correctPrice, errorPercent, thresholdPercent, reachesThreshold, overstatement, managementFeeExcess, dealCount }`, oldest first), `totals` (`{ disadvantagedCount, advantagedCount, unaffectedCount, belowMinimumCount, compensation, belowMinimumAmount, unitsIssued, amountPaid, amountOutsidePlatform, fundLoss, managementFeeExcess, minimumCompensationAmount }`), `firmPayment` (`{ amount, reference, status, receivedAt, transactionId }`), `proposal` (`{ outcome, reason, proposedBy, proposedAt }` or `null`), `approvedBy`, `approvedAt`, `enteredBy`, `enteredAt`, `appliedDay`, `appliedAt`, `correctedOn`, `preventionSteps`, `allowed` and `rowVersion`. `compensation` is the sum of the `loss` of the `Disadvantaged` lines that are not `belowMinimum`; `unitsIssued`, `amountPaid` and `amountOutsidePlatform` are `null` until the error is applied. `allowed` lists what the error takes now: `Change`, `Delete`, `Propose`, `Withdraw`, `Approve`. A person is `{ id, name }`. |
| R43 | **Deals and lines.** `GET …/{errorId}/deals` → list envelope, by pricing day, then by the instruction's `Id`: `{ dealingInstructionId, pricingDay, kind, form, accountId, accountName, customerId, customerName, publishedPrice, correctPrice, units, amount, correctUnits, correctAmount, unitsShort, cashShort, loss, compensationLineId }`. `GET …/{errorId}/compensation-lines` → list envelope, sorted by the Customer's name, then the Account's name, then its id: `{ id, accountId, accountName, customerId, customerName, position, loss, units, amount, belowMinimum, remedy, expectedRemedy, transactionId, dealingSettlementId, settled, appliedAt, paidOutside, documents, rowVersion }`. Optional filters: `position`, `remedy`, `belowMinimum`. `units` and `amount` are `null` on a line that is not `Disadvantaged`. `remedy` is `null` until the line is applied; `expectedRemedy` is what R26 would give at the moment of the read, `null` once `remedy` is set and on a line that gets none. `settled` is `true` or `false` on a line with the remedy `Payment` (R32), and `null` on every other. `paidOutside` is `{ paidOn, note, by, at }` or `null`. `documents` is `{ "notice": { executionId, status } or null }`, the newest execution with the event key of R37. A deal may have the `kind` `TaxCancellation` or `TaxIssue`; its `dealingInstructionId` and `form` are then `null`. A deal also carries `fundTaxLineId`. The tax deals of a day come after its instructions ([fund-tax.md](fund-tax.md) R42; accepted 2026-12-28, landed 2026-12-28). |
| R44 | **Fields on items that exist.** The unit price item ([fund-units.md](fund-units.md) R42, R43) gains `pricingError`: `{ id, status, correctPrice, errorPercent }` of the pricing error that has the day (R10), or `null`. The fund item's `unit` ([fund-units.md](fund-units.md) R41) gains `openPricingErrors`, a count (R36). The item of a pricing settings row carries the two fields of R4. A register line ([fund-units.md](fund-units.md) R45) may have the reason `PricingErrorCompensation`; it then has `dealingInstructionId` `null` and gains `pricingErrorId`. The transaction item carries `pricingErrorCompensation`: `{ managedFundId, managedFundName, pricingErrorId, compensationLineId, documents }`, `null` on every other Transaction, with `documents` as in R43; a `UnitIssue` of a compensation has its `unitDealing` with `dealingInstructionId` `null`. The transaction item of the firm's `TransferIn` carries `pricingErrorPayment`: `{ managedFundId, pricingErrorId }`. A dealing settlement ([fund-dealing.md](fund-dealing.md) R44) may have the direction `Compensation`; its item then has `instructions` empty and gains `compensationLines` (`{ id, pricingErrorId, accountName, customerName, amount }`). A line of a fund valuation of the two new kinds ([fund-valuation.md](fund-valuation.md) R26) adds `pricingErrorId`, or `dealingSettlementId`, `pricingDay` and `direction`. The account item counts R28 in `unsettledCash`. The statement line item gains `pricingErrorId`. The run item gains the count of R31. Whoever reads the item sees the field. |

### 4.11 For later items, and what stays

| ID | Rule |
| --- | --- |
| R45 | **What an open error stops.** The plain close of the fund's account in its base currency ([managed-funds.md](managed-funds.md) R14) is refused, 400 under the empty `errors` key, after the refusals of [fund-charges.md](fund-charges.md) R35: `Cannot close an account while a pricing error of the fund is open.` Closing the fund needs its accounts closed, so it needs this too. A draft that is not wanted is deleted. [account-closure.md](account-closure.md) R5 gains one refusal, 400 `errors.AccountId`: a `UnitCompensation` of the Account that is not settled → `The money of a compensation must arrive before the account can be closed.` Nothing else waits for an error: the fund is priced and dealt in while an error is open. After it comes the refusal for tax that is not applied or not paid ([fund-tax.md](fund-tax.md) R34; accepted 2026-12-28, landed 2026-12-28). |
| R46 | **What later items rely on, and add.** The pages are a portal spec of this item: the check, the errors with their steps, the notice a Customer reads, and a pricing error in the rich seed. MF8 and MF9 work out income and tax from the published prices; MF9 adds the units it cancels for tax at the price of a day to the deals of an error on that day, and says what the tax of a compensation is. MF11 reads the return of a fund from its published prices, so a wrong price stays in the series; it says so where it prints one. Candidate MF20 gives the supervisor a read of the errors. A later reason of a line, direction of a settlement or kind of deal changes no record that is already stored. MF8 is answered: it works the income out from the stored days and reads no price, so a wrong price changes no income; the tax of a compensation stays MF9's ([fund-income.md](fund-income.md) R16, R24, R32; accepted 2026-12-27, landed 2026-12-28). MF9 is answered: units cancelled or issued for tax at a wrong price are deals of the error, and no tax is worked out on a compensation ([fund-tax.md](fund-tax.md) R33; accepted 2026-12-28, landed 2026-12-28). MF11 is answered: a wrong price stays in the series, and a return names each `Approved`, `Applied` or `NotMaterial` error on a price it read ([fund-update.md](fund-update.md) R14; accepted 2026-12-29, landed 2026-12-29). The rich seed is answered: one pricing error of a day with no deal, approved by a second person ([rich-seed-fund-tax.md](rich-seed-fund-tax.md) R20; accepted and landed 2027-01-02). |
| R47 | **Nothing else changes.** A published unit price, its price row, a fund valuation and a fund charge accrual stay as written ([fund-units.md](fund-units.md) R26; [fund-valuation.md](fund-valuation.md) R20; [fund-charges.md](fund-charges.md) R16). So does every stored result that read a wrong price: the stored valuation of an Account that holds units, its advisory fee accrual, its return, its statement and its tax-year figures. A unit holder who did not deal on a day of an error has no entry. Period close gets no new bound: every booking of this slice is at the platform time, which is in an open period, or takes the booking time of a deposit or a payout. No monitoring rule reads a compensation. A fund with no pricing error, and a Tenant with no fund, see no route answer differently, except the new fields that are empty or 0. The simulator does not change: the firm's payment is a credit line that a test or an operator adds on the control surface of the bank, as a deposit is. |

Policies: none new. The reads take `managed-funds.read` and the writes `managed-funds.manage`.

---

## 5. Domain

| Type | Kind | Notes |
| --- | --- | --- |
| `PricingError` | aggregate (new, `src/Domain/ManagedFunds`) | `TenantId`, `ManagedFundId`, `Status`, `Cause`, `NoticeText?`, `FoundOn`, `FirstDay`, `LastDay`, `ReachesThreshold`, `Currency`, `MinimumCompensationAmount`, `UnitDecimals`, `FundLoss`, `ManagementFeeExcess`, `FirmPaymentAmount`, the proposal (outcome, reason, person, time), the people and the times of entry and approval, `AppliedDay?`, `AppliedAt?`, `ValuationRunId?`, the firm payment (reference, status, `ReceivedAt?`, `TransactionId?`), `CorrectedOn?`, `PreventionSteps?`, `RowVersion`. `Record(fund, terms, working, by, today, now)`, `Change(...)`; `Propose(outcome, reason, by, now)`, `Withdraw()`, `Approve(by, now)` hold R21 and R22; `WriteFollowUp(...)` (R24); `MarkApplied(day, run, now)` (R25) raises `PricingErrorApplied`; `ReceiveFirmPayment(at, transactionId)` (R33); `IsSettled(...)`, `IsOpen(...)` (R36). Nothing changes an error that is `NotMaterial`, and nothing but the follow-up, the receipt and its lines one that is `Applied` |
| `PricingErrorDay` | entity (new) | `PricingErrorId`, `UnitPriceId`, `Date`, `PublishedPrice`, `Basis`, `PricedNetAssetValue`, `UnitsOnIssue`, `PriceDecimals`, `CorrectNetAssetValue`, `CorrectPrice`, `ErrorPercent`, `ThresholdPercent`, `ReachesThreshold`, `ManagementFeeExcess`, `Live`. `Live` is `false` once its error is `NotMaterial` (R10) |
| `PricingErrorDeal` | entity (new) | `PricingErrorId`, `PricingErrorDayId`, `DealingInstructionId`, `CompensationLineId`, `HeldBefore`, `Units`, `Amount`, `CorrectUnits`, `CorrectAmount`, `UnitsShort`, `CashShort`, `LossUnits`, `Loss` |
| `PricingErrorCompensationLine` | entity (new) | `PublicId`, `PricingErrorId`, `AccountId`, `Position`, `LossUnits`, `Loss`, `Units?`, `Amount?`, `BelowMinimum`, `Remedy?`, `TransactionId?`, `UnitRegisterLineId?`, `DealingSettlementId?`, `AppliedAt?`, the payment outside the platform (day, note, person, time), `RowVersion`. `ApplyUnits(...)`, `ApplyPayment(...)`, `MarkOutsidePlatform(...)`, `AttachSettlement(...)`, `RecordPaymentOutside(...)` hold R26 to R29 |
| `PricingErrorStatus`, `PricingErrorOutcome` | enums (new) | `Draft = 0`, `Proposed = 1`, `Approved = 2`, `Applied = 3`, `NotMaterial = 4`. `Material = 0`, `NotMaterial = 1` |
| `CompensationPosition`, `CompensationRemedy`, `FirmPaymentStatus` | enums (new) | `Disadvantaged = 0`, `Advantaged = 1`, `Unaffected = 2`. `Units = 0`, `Payment = 1`, `OutsidePlatform = 2`. `None = 0`, `AwaitingReceipt = 1`, `Received = 2` |
| `PricingErrorRules` | static (new) | `CorrectPrice(netAssetValue, units, decimals)` and `ErrorPercent(published, correct)`; `ReachesThreshold(published, correct, thresholdPercent)`, which multiplies and never divides (R11); `Difference(deal, correctDeal, correctPrice, dp)`, which gives `unitsShort`, `cashShort`, `lossUnits` and `loss` (R16); `Line(deals, minimum, unitDecimals)` (R17, R18); `ManagementFeeExcess(rows, overstatement)` (R19); `FirmPayment(fundLoss, excess, dp)` (R20); `Remedy(held, units, canPost)` (R26). No I/O |
| `DealingRules` | static (MF4) | Unchanged. R15 calls `UnitsFor` and `Redeem` with the correct price |
| `UnitPricingSettings` | aggregate (MF3) | `PricingErrorThresholdPercent`, `MinimumCompensationAmount` (R4) |
| `UnitRegisterLineReason` | enum (MF4) | `PricingErrorCompensation = 2`. A line with it names a compensation line and no dealing instruction |
| `DealingDirection` | enum (MF4) | `Compensation = 2`. `DealingSettlement.ForCompensation(...)`: the fund pays, as `ForRedemptions` |
| `Transaction` | aggregate (existing) | `PostUnitCompensation(account, line, …)`; `PostUnitIssue` takes a compensation line in the place of an instruction (R27, R28, R30) |
| `TransactionType` | enum (existing) | `UnitCompensation`, with the next free value |
| `TransactionSourceKind` | enum (existing) | `PricingErrorCompensation`, `PricingErrorPayment`, each with the next free value |
| `FundValuationLineKind` | enum (MF2) | `CompensationReceivable` (asset), `CompensationPayable` (liability), each with the next free value (R34) |
| `StatementLineMatchMethod` | enum (existing) | `PricingErrorPayment`, with the next free value |
| The unsettled cash of an Account | existing | Counts R28 |
| `ValuationRun` | aggregate (existing) | One count more (R31) |

```text
record or change a draft                                              (R12, R13)
  each day:  the Published unit price of the day -> CorrectPrice, ErrorPercent, ReachesThreshold   (R11)
  each Dealt instruction with PricingDay in the days                                               (R14)
      held before the deal -> DealingRules again at the correct price -> Difference                (R15, R16)
  per Account -> PricingErrorRules.Line                                                            (R17, R18)
  the ManagementFee accrual rows of the days they stand for -> ManagementFeeExcess                 (R19)
  FirmPayment(fundLoss, excess)                                                                    (R20)
  store the error with its days, deals, lines and amounts

one fund, the dealing step of pricing day d, price Published          (fund-dealing R13; R25)
  the instructions of d: Dealt or Rejected                             (fund-dealing R15 to R17)
  each Approved pricing error, each Disadvantaged line above the minimum with no remedy,
  one database transaction each, Account row locked:
      Remedy(held, units, canPost)                                     (R26)
      Units           -> UnitIssue with no cash; register line Issue dated d   (R27)
      Payment         -> UnitCompensation                                       (R28)
      OutsidePlatform -> the remedy only                                        (R29)
  one database transaction under the lock on the fund row:
      the settlements of d, the Compensation one among them            (fund-dealing R23; R32)
      each such error: MarkApplied(d), its firm payment                (R25, R33)
      MarkDealt(d)
```

Invariants:

- A pricing error has 1 to 366 days, each of a `Published` unit price of its fund that is not on the basis `Launch`. The correct price of a day is above 0 and is not the published price.
- A unit price is the day of at most one pricing error that is not `NotMaterial`.
- The deals of an error are the `Dealt` instructions of its fund whose pricing day is one of its days, each once. Each deal belongs to the line of its Account.
- `FundLoss` is the sum of `−Loss` over the `Advantaged` lines. `FirmPaymentAmount` is `Round(FundLoss + ManagementFeeExcess, dp)`.
- The person who approved an error is not the person who proposed it.
- A line has a remedy only when its error is `Approved` or `Applied`, and only when it is `Disadvantaged` and not `BelowMinimum`. `Units` has one `UnitIssue` and one register line, `Payment` one `UnitCompensation` and one settlement, `OutsidePlatform` neither.
- An `Applied` error has every such line with a remedy. No unit is cancelled and no cash leg is negative for a pricing error.
- A register line with the reason `PricingErrorCompensation` is an `Issue` and names its compensation line.
- A firm compensation payment is `Received` if and only if it has its `TransferIn`.

Domain events:

- `PricingErrorApplied`: `TenantId`, the PublicId of the error, `OccurredAt`. Handled by the Pricing Error Notice (R37).

Update [domain-model.md](../domain-model.md) in the same change.

---

## 6. Database

| Table | Change | Index / FK |
| --- | --- | --- |
| `PricingErrors` | add (columns below) | PK `Id`. UQ `PublicId`. UQ `(TenantId, Id)`. UQ `(TenantId, FirmPaymentReference)`. FK `(TenantId, ManagedFundId)` → `ManagedFunds`, `Currency` → `Currencies`, `(TenantId, ValuationRunId)` → `ValuationRuns`, `(TenantId, FirmPaymentTransactionId)` → `Transactions`, the three people → `Users (TenantId, Id)`. Index `(ManagedFundId, Status, LastDay)` |
| `PricingErrorDays` | add (columns below) | PK `Id`. UQ `(TenantId, Id)`. UQ `(PricingErrorId, PriceDate)`. Unique filtered `(UnitPriceId) WHERE Live = 1`. FK `(TenantId, PricingErrorId)` → `PricingErrors`, `(TenantId, UnitPriceId)` → `UnitPrices` |
| `PricingErrorDeals` | add: `Id bigint`, `TenantId`, `PricingErrorId`, `PricingErrorDayId`, `DealingInstructionId`, `CompensationLineId`, `HeldBefore decimal(18,8)`, `Units decimal(18,8)`, `Amount decimal(18,4)`, `CorrectUnits decimal(18,8)`, `CorrectAmount decimal(18,4)`, `UnitsShort decimal(18,8)`, `CashShort decimal(18,4)`, `LossUnits decimal(28,12)`, `Loss decimal(18,4)` | PK `Id`. UQ `(PricingErrorId, DealingInstructionId)`. FK to `PricingErrors`, `PricingErrorDays`, `DealingInstructions` and `PricingErrorCompensationLines`, each with `TenantId`. Index `(CompensationLineId)` Changed by script `0111`: `Kind`, `FundTaxLineId NULL`, `DealingInstructionId` may be `NULL`, exactly one of the two by `Kind`, and each unique in an error by a filtered index ([fund-tax.md](fund-tax.md) §6; accepted 2026-12-28, landed 2026-12-28) |
| `PricingErrorCompensationLines` | add (columns below) | PK `Id`. UQ `PublicId`. UQ `(TenantId, Id)`. UQ `(PricingErrorId, AccountId)`. FK `(TenantId, PricingErrorId)` → `PricingErrors`, `(TenantId, AccountId)` → `Accounts`, `(TenantId, TransactionId)` → `Transactions`, `(TenantId, DealingSettlementId)` → `DealingSettlements`, `UnitRegisterLineId` → `UnitRegisterLines`, the person → `Users`. Index `(DealingSettlementId)` |
| `UnitPricingSettings` | alter. Add `PricingErrorThresholdPercent decimal(5,2) NOT NULL DEFAULT 0.30`, `MinimumCompensationAmount decimal(18,4) NOT NULL DEFAULT 0` | CHECK `PricingErrorThresholdPercent > 0 AND ≤ 100`. CHECK `MinimumCompensationAmount ≥ 0` |
| `UnitRegisterLines` | alter. Add `PricingErrorCompensationLineId int NULL` | FK. CHECK `Reason` 0–2. The CHECK of what a reason names gains its arm: the reason 2 names a compensation line and no dealing instruction, and is of the kind `Issue`. Unique filtered `(PricingErrorCompensationLineId) WHERE … IS NOT NULL` |
| `Transactions` | alter | CHECK `Type`, CHECK `SourceKind` and the CHECK of the source id gain the new values |
| `DealingSettlements` | alter | CHECK `Direction` 0–2. The CHECK of `AwaitingCash` becomes `Status <> 0 OR Direction IN (1, 2)` |
| `FundValuationLines` | alter. Add `PricingErrorId int NULL` | FK. CHECK `Kind` gains the two kinds. The CHECK of what each kind names: `CompensationReceivable` names a pricing error and the fund account; `CompensationPayable` names a dealing settlement and the fund account. Unique filtered `(FundValuationId, PricingErrorId) WHERE PricingErrorId IS NOT NULL` |
| `BankStatementLines` | alter. Add `PricingErrorId int NULL` | FK. CHECK `MatchMethod` gains the method; `CK_BankStatementLines_Match` gains its arm |
| `ValuationRuns` | alter. Add `PricingErrorsApplied int NOT NULL DEFAULT 0` | CHECK `≥ 0` |
| `Reports` | insert the catalog rows of R37 and R39 | |

`PricingErrors`:

| Column | Type | Null | Notes |
| --- | --- | --- | --- |
| Id | int identity | no | |
| PublicId | uniqueidentifier | no | |
| TenantId | int | no | Tenant query filter |
| ManagedFundId | int | no | |
| Status | int | no | CHECK 0–4 |
| Cause | nvarchar(2000) | no | |
| NoticeText | nvarchar(1000) | yes | CHECK not null when `ProposedOutcome = 0` |
| FoundOn | date | no | CHECK `FoundOn >= FirstDay` |
| FirstDay, LastDay | date | no | CHECK `LastDay >= FirstDay` |
| ReachesThreshold | bit | no | |
| Currency | char(3) | no | The fund's base currency |
| MinimumCompensationAmount | decimal(18,4) | no | Of the settings of `LastDay`. CHECK `≥ 0` |
| UnitDecimals | int | no | Of the settings of `LastDay`. CHECK 0–8 |
| FundLoss | decimal(18,4) | no | CHECK `≥ 0` |
| ManagementFeeExcess | decimal(18,8) | no | CHECK `≥ 0` |
| FirmPaymentAmount | decimal(18,4) | no | CHECK `≥ 0` |
| EnteredByUserId, EnteredAt | int, datetimeoffset | no | |
| ProposedOutcome | int | yes | CHECK 0–1. With `OutcomeReason nvarchar(500)`, `ProposedByUserId` and `ProposedAt`: all four set when `Status <> 0`, all four null when `Status = 0` (CHECK) |
| ApprovedByUserId, ApprovedAt | int, datetimeoffset | yes | Both set if and only if `Status IN (2, 3, 4)` (CHECK). CHECK `ApprovedByUserId <> ProposedByUserId`. CHECK `Status <> 4 OR ProposedOutcome = 1`; CHECK `Status NOT IN (2, 3) OR ProposedOutcome = 0` |
| AppliedDay, AppliedAt, ValuationRunId | date, datetimeoffset, int | yes | All three set if and only if `Status = 3` (CHECK) |
| FirmPaymentReference | varchar(18) | no | |
| FirmPaymentStatus | int | no | CHECK 0–2. CHECK `FirmPaymentStatus = 0` unless `Status = 3` and `FirmPaymentAmount > 0` |
| FirmPaymentReceivedAt, FirmPaymentTransactionId | datetimeoffset, int | yes | Both set if and only if `FirmPaymentStatus = 2` (CHECK) |
| CorrectedOn | date | yes | CHECK `CorrectedOn >= FirstDay` |
| PreventionSteps | nvarchar(2000) | yes | |
| RowVersion, audit | | | |

`PricingErrorDays`:

| Column | Type | Null | Notes |
| --- | --- | --- | --- |
| Id | int identity | no | |
| TenantId | int | no | Tenant query filter |
| PricingErrorId | int | no | |
| UnitPriceId | int | no | The `Published` unit price of the day |
| PriceDate | date | no | |
| PublishedPrice | decimal(18,8) | no | CHECK `> 0` |
| Basis | int | no | CHECK 1–2: never `Launch` |
| PricedNetAssetValue, CorrectNetAssetValue | decimal(18,4) | no | CHECK `CorrectNetAssetValue > 0` |
| UnitsOnIssue | decimal(18,8) | no | CHECK `> 0` |
| PriceDecimals | int | no | CHECK 0–8 |
| CorrectPrice | decimal(18,8) | no | CHECK `> 0`. CHECK `CorrectPrice <> PublishedPrice` |
| ErrorPercent | decimal(9,2) | no | |
| ThresholdPercent | decimal(5,2) | no | Of the settings of the day |
| ReachesThreshold | bit | no | |
| ManagementFeeExcess | decimal(18,8) | no | CHECK `≥ 0` |
| Live | bit | no | 1 unless the error is `NotMaterial` |

`PricingErrorCompensationLines`:

| Column | Type | Null | Notes |
| --- | --- | --- | --- |
| Id | int identity | no | |
| PublicId | uniqueidentifier | no | |
| TenantId | int | no | Tenant query filter |
| PricingErrorId, AccountId | int | no | |
| Position | int | no | CHECK 0–2 |
| LossUnits | decimal(28,12) | no | |
| Loss | decimal(18,4) | no | CHECK its sign follows `Position` |
| Units | decimal(18,8) | yes | CHECK `≥ 0`. With `Amount decimal(18,4)`: both set if and only if `Position = 0` (CHECK) |
| BelowMinimum | bit | no | CHECK `BelowMinimum = 0 OR Position = 0` |
| Remedy | int | yes | CHECK 0–2. CHECK null unless `Position = 0 AND BelowMinimum = 0` |
| TransactionId | int | yes | Set if and only if `Remedy IN (0, 1)` (CHECK) |
| UnitRegisterLineId | bigint | yes | Set if and only if `Remedy = 0` (CHECK) |
| DealingSettlementId | int | yes | CHECK null unless `Remedy = 1` |
| AppliedAt | datetimeoffset | yes | Set if and only if `Remedy IS NOT NULL` (CHECK) |
| PaidOutsideOn, PaidOutsideNote, PaidOutsideByUserId, PaidOutsideAt | date, nvarchar(500), int, datetimeoffset | yes | All four set or all four null (CHECK). CHECK null unless `Remedy = 2` |
| RowVersion | | | |

Every FK is RESTRICT; the days, the deals and the lines of a draft are deleted with it by the Application, and replaced as a whole on a change. No back-fill beyond the defaults: every settings row that exists gets 0.30 and 0, no fund has a pricing error before the script, and the new count of an existing run is 0. Held by the domain and the application, since they span rows or need a read: that a day is a pricing day on or before `dealtThrough`; that the deals of an error are all the `Dealt` instructions of its days; that a line is the sum of its deals; that `FundLoss` is the sum of the `Advantaged` lines; that the amount of a `Compensation` settlement is the sum of its lines.

Size: one row per error, one per day of it, one per deal and one per Account. Errors are rare.

Script: `database/schema/0109_fund_pricing_errors.sql`, if no other script is written first. It runs after the script of [fund-charges.md](fund-charges.md) §6.

Update [database-design.md](../database-design.md) in the same change. Do not add EF migrations.

---

## 7. Application use cases

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Query | `GetUnitPriceChecks`, `GetUnitPriceCheckByDate` (new) | `{ items }`, item | R1, R5 to R8 |
| Service | `CheckFundDay` (new): the fund valuation of one fund and day worked out again, with nothing stored | the checked lines and totals | R6 |
| Command | `RecordPricingError`, `ChangePricingError`, `DeletePricingError` (new) | PublicId; none | R1, R9 to R13 |
| Service | `WorkOutPricingError` (new): the days, the deals, the lines and the amounts of a draft | the working | R11, R13 to R20 |
| Command | `ProposePricingError`, `WithdrawPricingError`, `ApprovePricingError` (new) | none | R1, R21 to R23 |
| Command | `WritePricingErrorFollowUp` (new) | none | R1, R24 |
| Service | `ApplyPricingErrors` (new): the compensation step of one fund and day, called by `DealFundDay` | counts | R25 to R31 |
| Service | `DealFundDay`, `StoreFundValuations`, `RunValuations` (existing, MF2 to MF5) | | R25, R32, R34 |
| Command | `RecordCompensationPaidOutside` (new) | none | R1, R29 |
| Query | `GetPricingErrors`, `GetPricingErrorById`, `GetPricingErrorDeals`, `GetPricingErrorCompensationLines` (new) | list envelope, item | R1, R41 to R43 |
| Service | The line processing of the bank job (existing) | | R32, R33 |
| Service | `ReconcileClientMoneyAccount` (existing) | | R35 |
| Handler | `QueuePricingErrorNotices`, of `PricingErrorApplied` (new), and the generators of the two reports | executions | R37 to R40 |
| Command | The routes of the pricing settings and `SetUpFundUnit` (MF3) | | R4 |
| Command | The plain close of an Account, `RequestAccountClosure`, `ReverseTransaction` (existing) | | R45, R30 |
| Query | `GetUnitPrices`, `GetUnitPriceByDate`, `GetManagedFundById`, the register lines, the dealing settlements, the transaction, statement line and run items (existing) | | R44 |

The feature folder is `src/Application/ManagedFunds/PricingErrors/`. The two reports are in `src/Application/Reports/` with the other catalog reports.

Where each rule lives:

| Rule | Where |
| --- | --- |
| The correct price, the size and the threshold test (R11) | `PricingErrorRules` in Domain |
| The deal again at the correct price (R15) | `DealingRules`, the functions that dealt it. The Application reads what was held before the deal and passes it in |
| The difference, the line, the excess and the firm's payment (R16 to R20) | `PricingErrorRules`. The Application reads the instructions, the settings and the accrual rows |
| The working is stored once per write (R13) | `WorkOutPricingError`, called by the two commands that write a draft and by nothing else |
| Two people (R22) | `PricingError.Approve` |
| A day in one error (R10) | The check in the command and the filtered unique index on `PricingErrorDays` |
| The check of a day (R6) | `CheckFundDay`, which calls the builder of the lines of `StoreFundValuations` with a reader of account valuations that values now. No second copy of the fold |
| Applied in order, and before the next day (R25) | `DealFundDay`, between the instructions and `MarkDealt` |
| The remedy (R26) | `PricingErrorRules.Remedy`, with the holding read under the Account lock |
| The line of the bank that is the firm's payment (R33) | The classification of a statement line, beside the rules of a dealing settlement |

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| GET | `/managed-funds/{id}/unit-price-checks` | `managed-funds.read` | 200 `{ items }` | 400 / 401 / 403 / 404 |
| GET | `/managed-funds/{id}/unit-price-checks/{date}` | `managed-funds.read` | 200 item | 400 / 401 / 403 / 404 |
| GET, POST | `/managed-funds/{id}/pricing-errors` | `managed-funds.read`; `managed-funds.manage` | 200 envelope; 201 `{ "id" }` | 400 / 401 / 403 / 404 |
| GET, PUT, DELETE | `/managed-funds/{id}/pricing-errors/{errorId}` | `managed-funds.read`; `managed-funds.manage` | 200 item; 204 | 400 / 401 / 403 / 404 / 409 |
| POST | `/managed-funds/{id}/pricing-errors/{errorId}/propose`, `…/withdraw`, `…/approve` | `managed-funds.manage` | 204 | 400 / 401 / 403 / 404 / 409 |
| PUT | `/managed-funds/{id}/pricing-errors/{errorId}/follow-up` | `managed-funds.manage` | 204 | 400 / 401 / 403 / 404 / 409 |
| GET | `/managed-funds/{id}/pricing-errors/{errorId}/deals` | `managed-funds.read` | 200 envelope | 401 / 403 / 404 |
| GET | `/managed-funds/{id}/pricing-errors/{errorId}/compensation-lines` | `managed-funds.read` | 200 envelope | 400 / 401 / 403 / 404 |
| POST | `/managed-funds/{id}/pricing-errors/{errorId}/compensation-lines/{lineId}/record-payment` | `managed-funds.manage` | 204 | 400 / 401 / 403 / 404 / 409 |

List envelope: `{ items, page, pageSize, totalCount }`; page default 1, pageSize default 20 max 100.

No route applies an error, writes a register line, creates a `UnitIssue` or a `UnitCompensation`, or marks the firm's payment received. Neither BFF gained a prefix for the routes of this slice. The BFF of the Adviser Portal proxies `/managed-funds` since MF6, so the pages of [adviser-portal-fund-pricing-errors.md](../adviser-portal/adviser-portal-fund-pricing-errors.md) (accepted and landed 2026-12-29) need no change of it.

### 8.1 Bodies

A pricing error, `POST /managed-funds/{id}/pricing-errors` (§1.1):

```json
{
  "cause": "KORU consolidated 10 for 1 with the ex date 8 June. The consolidation was entered on 11 June. The valuations of 8 and 9 June counted 1,000 shares at the new price of 6.00, where 100 is right: 5,400.00 NZD too much on each day.",
  "foundOn": "2027-06-21",
  "noticeText": "On 8 and 9 June 2027 one holding of the fund was counted at too high a value, so the unit price of those two days was too high.",
  "days": [
    { "date": "2027-06-08", "correctNetAssetValue": 1102160.00 },
    { "date": "2027-06-09", "correctNetAssetValue": 1121550.00 }
  ]
}
```

Propose: `{ "outcome": "Material", "reason": "Both days are above the 0.30% of the fund, and five instructions were dealt at them.", "rowVersion": "<base64>" }`. Withdraw and approve: `{ "rowVersion": "<base64>" }`. Follow-up: `{ "correctedOn": "2027-06-11", "preventionSteps": "The corporate actions of every holding are checked against the vendor's list each morning.", "rowVersion": "<base64>" }`. Record a payment outside the platform: `{ "paidOn": "2027-06-25", "note": "Paid to the nominated bank account, reference NBF-COMP-0142.", "rowVersion": "<base64>" }`.

The item, `GET /managed-funds/{id}/pricing-errors/{errorId}`, on 2027-06-25:

```json
{
  "id": "7c1e44b0-9a3f-4d2b-8e57-1f6a0c3d9b24",
  "managedFundId": "5d0c1b7e-3a52-4f0e-9c1d-7b2e4a6f8c10",
  "status": "Applied",
  "settled": true,
  "cause": "KORU consolidated 10 for 1 with the ex date 8 June. …",
  "noticeText": "On 8 and 9 June 2027 one holding of the fund was counted at too high a value, so the unit price of those two days was too high.",
  "foundOn": "2027-06-21",
  "firstDay": "2027-06-08",
  "lastDay": "2027-06-09",
  "dayCount": 2,
  "largestErrorPercent": 0.49,
  "reachesThreshold": true,
  "currency": "NZD",
  "dealCount": 5,
  "days": [
    {
      "date": "2027-06-08",
      "publishedPrice": 1.1059,
      "basis": "NetAssetValue",
      "pricedNetAssetValue": 1107560.00,
      "unitsOnIssue": 1001508.1781,
      "priceDecimals": 4,
      "correctNetAssetValue": 1102160.00,
      "correctPrice": 1.1005,
      "errorPercent": 0.49,
      "thresholdPercent": 0.30,
      "reachesThreshold": true,
      "overstatement": 5400.00,
      "managementFeeExcess": 0.14794521,
      "dealCount": 3
    },
    {
      "date": "2027-06-09",
      "publishedPrice": 1.1078,
      "basis": "NetAssetValue",
      "pricedNetAssetValue": 1126950.00,
      "unitsOnIssue": 1017305.7184,
      "priceDecimals": 4,
      "correctNetAssetValue": 1121550.00,
      "correctPrice": 1.1025,
      "errorPercent": 0.48,
      "thresholdPercent": 0.30,
      "reachesThreshold": true,
      "overstatement": 5400.00,
      "managementFeeExcess": 0.14794521,
      "dealCount": 2
    }
  ],
  "totals": {
    "disadvantagedCount": 3,
    "advantagedCount": 2,
    "unaffectedCount": 0,
    "belowMinimumCount": 1,
    "compensation": 112.31,
    "belowMinimumAmount": 2.39,
    "unitsIssued": 88.7397,
    "amountPaid": 14.65,
    "amountOutsidePlatform": 0.00,
    "fundLoss": 239.00,
    "managementFeeExcess": 0.29589042,
    "minimumCompensationAmount": 5.00
  },
  "firmPayment": {
    "amount": 239.30,
    "reference": "PE-7C1E44B09A3F",
    "status": "Received",
    "receivedAt": "2027-06-24T09:40:17Z",
    "transactionId": "<transaction publicId>"
  },
  "proposal": {
    "outcome": "Material",
    "reason": "Both days are above the 0.30% of the fund, and five instructions were dealt at them.",
    "proposedBy": { "id": "<user publicId>", "name": "Alex Admin" },
    "proposedAt": "2027-06-21T10:00:12Z"
  },
  "approvedBy": { "id": "<user publicId>", "name": "Blair Admin" },
  "approvedAt": "2027-06-21T11:00:40Z",
  "enteredBy": { "id": "<user publicId>", "name": "Alex Admin" },
  "enteredAt": "2027-06-21T09:30:05Z",
  "appliedDay": "2027-06-21",
  "appliedAt": "2027-06-23T13:00:58Z",
  "correctedOn": "2027-06-11",
  "preventionSteps": "The corporate actions of every holding are checked against the vendor's list each morning.",
  "allowed": [],
  "rowVersion": "<base64>"
}
```

A deal, of `GET …/{errorId}/deals`, that of Sam Patel:

```json
{
  "dealingInstructionId": "<instruction publicId>",
  "pricingDay": "2027-06-08",
  "kind": "Application",
  "form": null,
  "accountId": "<account publicId>",
  "accountName": "Sam custodial NZD",
  "customerId": "<user publicId>",
  "customerName": "Sam Patel",
  "publishedPrice": 1.1059,
  "correctPrice": 1.1005,
  "units": 18084.8177,
  "amount": 20000.00,
  "correctUnits": 18173.5574,
  "correctAmount": 20000.00,
  "unitsShort": 88.7397,
  "cashShort": 0.00,
  "loss": 97.66,
  "compensationLineId": "<line publicId>"
}
```

Two compensation lines, of `GET …/{errorId}/compensation-lines`, those of Taylor Reid and of Jordan Lee:

```json
[
  {
    "id": "<line publicId>",
    "accountId": "<account publicId>",
    "accountName": "Taylor custodial NZD",
    "customerId": "<user publicId>",
    "customerName": "Taylor Reid",
    "position": "Disadvantaged",
    "loss": 14.65,
    "units": 13.3110,
    "amount": 14.65,
    "belowMinimum": false,
    "remedy": "Payment",
    "expectedRemedy": null,
    "transactionId": "<transaction publicId>",
    "dealingSettlementId": "<settlement publicId>",
    "settled": true,
    "appliedAt": "2027-06-23T13:00:55Z",
    "paidOutside": null,
    "documents": { "notice": { "executionId": "<execution publicId>", "status": "Succeeded" } },
    "rowVersion": "<base64>"
  },
  {
    "id": "<line publicId>",
    "accountId": "<account publicId>",
    "accountName": "Jordan custodial NZD",
    "customerId": "<user publicId>",
    "customerName": "Jordan Lee",
    "position": "Advantaged",
    "loss": -27.00,
    "units": null,
    "amount": null,
    "belowMinimum": false,
    "remedy": null,
    "expectedRemedy": null,
    "transactionId": null,
    "dealingSettlementId": null,
    "settled": null,
    "appliedAt": null,
    "paidOutside": null,
    "documents": { "notice": null },
    "rowVersion": "<base64>"
  }
]
```

A price check, `GET /managed-funds/{id}/unit-price-checks/2027-06-08`, on 2027-06-21 at 09:00:

```json
{
  "managedFundId": "5d0c1b7e-3a52-4f0e-9c1d-7b2e4a6f8c10",
  "date": "2027-06-08",
  "basis": "NetAssetValue",
  "currency": "NZD",
  "unitsOnIssue": 1001508.1781,
  "priceDecimals": 4,
  "publishedPrice": 1.1059,
  "pricedNetAssetValue": 1107560.00,
  "storedNetAssetValue": 1107560.00,
  "checkedNetAssetValue": 1102160.00,
  "checkedPrice": 1.1005,
  "differencePercent": 0.49,
  "thresholdPercent": 0.30,
  "reachesThreshold": true,
  "complete": true,
  "pricingErrorId": null,
  "checkedAt": "2027-06-21T09:00:31Z",
  "lines": [
    {
      "kind": "Account",
      "side": "Asset",
      "accountId": "<fund account publicId>",
      "accountName": "North Balanced Fund NZD",
      "currency": "NZD",
      "storedAmount": 724310.20,
      "checkedAmount": 718910.20,
      "storedValue": 724310.20,
      "checkedValue": 718910.20,
      "difference": -5400.00
    }
  ]
}
```

The example shows one line of the day; the read gives every line, also one with a difference of 0.

The field that is new on the unit price of a day, `GET /managed-funds/{id}/unit-prices/2027-06-08`: `"pricingError": { "id": "7c1e44b0-9a3f-4d2b-8e57-1f6a0c3d9b24", "status": "Applied", "correctPrice": 1.1005, "errorPercent": 0.49 }`.

The two new lines of the fund valuation of 2027-06-22 ([fund-valuation.md](fund-valuation.md) §8.1):

```json
[
  {
    "kind": "CompensationReceivable",
    "side": "Asset",
    "accountId": "<fund account publicId>",
    "accountName": "North Balanced Fund NZD",
    "currency": "NZD",
    "amount": 239.30,
    "status": "Counted",
    "fx": null,
    "value": 239.30,
    "pricingErrorId": "7c1e44b0-9a3f-4d2b-8e57-1f6a0c3d9b24"
  },
  {
    "kind": "CompensationPayable",
    "side": "Liability",
    "accountId": "<fund account publicId>",
    "accountName": "North Balanced Fund NZD",
    "currency": "NZD",
    "amount": 14.65,
    "status": "Counted",
    "fx": null,
    "value": 14.65,
    "dealingSettlementId": "<settlement publicId>",
    "pricingDay": "2027-06-21",
    "direction": "Compensation"
  }
]
```

The request of the report, `POST /reports/request`: `{ "reportId": "259619e7-bf90-40ae-be83-931f0a9a27fb", "parameters": { "pricingErrorId": "7c1e44b0-9a3f-4d2b-8e57-1f6a0c3d9b24" } }`.

### 8.2 Errors

No problem code is added to [api-design.md](../api-design.md) §4.2. `stale_row_version` is used as it is. Every other refusal is ordinary validation (400 with `errors`).

| Case | Answer |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| An Adviser or a Customer on a route under `/managed-funds`; a ComplianceOfficer or a SystemAdmin on a write there | 403 |
| A caller of a disabled Tenant | 403 |
| A fund of another Tenant; an error that is not of the fund in the path; a line that is not of the error; an unknown id | 404, not 403 |
| A check with no `from` or `to`, with `from` after `to`, or of more than 31 days | 400 `errors.From` / `errors.To` |
| `{date}` not a date; a day with no check | 400 `errors.Date`; 404 |
| A pricing error on a fund with no unit, or on a Closed fund | 400 under the empty `errors` key |
| `cause`, `foundOn` or `noticeText` outside its shape; no day, or more than 366 | 400 `errors` at the field |
| A day that is not a pricing day with a published price, was priced at the launch price, is not dealt yet, is named twice, or is in another error | 400 `errors["Days[i].Date"]` |
| A correct net asset value that is 0 or less or has too many decimals, whose price is not above 0 or is the published price, or whose figures are too large to store | 400 `errors["Days[i].CorrectNetAssetValue"]` |
| A change whose first day is after the `correctedOn` of the follow-up | 400 `errors.Days` |
| A change, a delete or a proposal of an error that is not `Draft`; a withdrawal or an approval of one that is not `Proposed` | 400 under the empty `errors` key |
| A proposal as `Material` with no `noticeText` | 400 `errors.NoticeText` |
| An approval by the person who proposed | 400 under the empty `errors` key |
| `correctedOn` before the first day of the error, or after today | 400 `errors.CorrectedOn` |
| A recorded payment for a line that is not paid outside the platform, or that is already recorded; a `paidOn` before `appliedDay` or after today | 400 under the empty `errors` key; 400 `errors.PaidOn` |
| A missing `rowVersion`; a stale one | 400; 409 `stale_row_version` |
| A hand reverse of a `UnitIssue` or a `UnitCompensation` of a pricing error | 400 under the empty `errors` key |
| A plain close of the fund's base currency account while a pricing error is open | 400 under the empty `errors` key |
| A closure of an Account whose compensation money has not arrived | 400 `errors.AccountId` |
| A request of the Pricing Error Report with no error, an error of another Tenant, or a draft | 400 `errors.pricingErrorId` |
| `tenantId` in a query or a body, from a TenantAdmin or a ComplianceOfficer | 400 |

Cross-tenant or wrong-collection id → **404**, not 403.

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these rules.

---

## 9. UI

The pages of the Adviser Portal are [adviser-portal-fund-pricing-errors.md](../adviser-portal/adviser-portal-fund-pricing-errors.md) (accepted and landed 2026-12-29). What a Customer reads of a compensation and of its notice is [customer-portal-fund-tax.md](../customer-portal/customer-portal-fund-tax.md) (accepted and landed 2027-01-02). What a SystemAdmin reads, the count of a valuation run and the number of open pricing errors, is [back-office-fund-tax.md](../backoffice/back-office-fund-tax.md) (accepted and landed 2027-01-02). What follows is what this slice did.

None in this slice. The pages are a portal spec of this item, written with it (roadmap §9): the check of a range of days, the pricing errors of a fund with their steps, the deals and the lines, a pricing error on the page of a unit price, and the Customer's view of a compensation and its notice. The routes of this slice are called from Scalar and from tests.

Pages that exist show what they already show. The page of a unit price shows the published price and no `pricingError`. The transaction page shows a `UnitIssue` with its `unitDealing`, and a `UnitCompensation` with its leg, and no section for `pricingErrorCompensation`. The page of the dealing settlements of a fund lists a `Compensation` settlement with its direction as text. The page of a fund valuation shows the two new kinds by their names. The forms of the pricing settings send a whole row, so they must send the two new fields before a firm can change them; until the portal spec lands a new row written from a page takes the starting values. The Reports page of the Adviser Portal lists the Pricing Error Report when it is granted, with no form for its parameter.

### 9.1 Seeds and hosting

- No change to `webapi --seed-demo`, `TestSeed`, the Development smoke seed or the rich seed, except the two catalog rows, which the script inserts, and their grant to the demo firm where the Unit Confirmation is granted. The fund of the rich seed gets the starting values of the two settings and no pricing error. [rich-seed-fund-tax.md](rich-seed-fund-tax.md) seeds one (accepted and landed 2027-01-02).
- The script of §6 runs with the schema applicator on the next start of `webapi` or `worker`.
- No setting of a host, no AppHost resource, no secret, no job and no queue. The daily job `valuation-run` applies an approved error. The bank job matches the firm's payment and pays a `Compensation` settlement. The outbox delivers the event.
- The simulator does not change (R47).

---

## 10. Tests

The tests are the executable form of §4; §13 says where each part is tested. The feature partition is `ManagedFunds`. The slice changes the valuation run, the bank job, the bank reconciliation, the reports, the close of an Account and the Transaction types, so their partitions run with it: `Valuations`, `BankFeed`, `BankReconciliations`, `StatementLines`, `Reports`, `Accounts`, `AccountClosures`, `Transactions`, `TaxYears` and `Performance`. The new functional fixtures are `[Parallelizable]`. Neither the simulator nor a portal changes, so there is no test of either.

The example of §1.1 is in the future, and no run values a day that is not final. The functional tests replay it on June 2021, whose days have the same weekdays, with the same amounts, and store the instructions and the least compensation through the Domain, since no route writes one for a past day.

---

## 11. Locked in this spec

No new ADR. [ADR 0022](../adr/0022-derived-cost-restated-in-place.md) rule 14 keeps a stored result of the past as written; a pricing error is the correction that it leaves room for, and the ADR gets a dated pointer to it. [ADR 0023](../adr/0023-accounts-of-a-managed-fund.md) decision 5 keeps the pools apart: a compensation moves money from the pool of a fund to the Customers' pool by a payment between two bank accounts, and the firm's payment comes into the pool of a fund from outside every pool.

| Item | Lock |
| --- | --- |
| A wrong price | Never changed. The correct price is stored on the pricing error, beside it |
| The correct figure | The net asset value of the day as the firm states it; the platform works out the price with the units and the decimals of the record |
| The size | The difference as a percentage of the correct price; a day reaches the threshold at or above it |
| Settings | Two fields more on the pricing settings: the materiality threshold, 0.30% at the start, and the least compensation, 0 at the start |
| The price check | A read that works a day out again with the account lines and the dividend lines of now; it writes nothing |
| Who decides | One TenantAdmin proposes `Material` or `NotMaterial` with a reason; another approves |
| The deals | The `Dealt` instructions of the days, each worked out again by the dealing rules at the correct price |
| A line | One per Account, netted; the loss in money at the correct price of the day of each deal |
| The remedy | Units for an Account that holds units, money for one that holds none, outside the platform when nothing can be posted; decided when applied |
| A unit holder who gained | Keeps it |
| The firm pays | What the fund lost, and the management fee on value that was not there, as one amount by reference into the fund bank account |
| Applied | By the valuation run, in the dealing step of the next published pricing day, with lines dated on it |
| The ledger | A `UnitIssue` with no cash leg; the new type `UnitCompensation`; a `TransferIn` for the firm's payment |
| The money of a former unit holder | A `Compensation` dealing settlement from the fund bank account to the client money account |
| The net asset value | Two kinds of line, from the day after the error is applied until the money is booked |
| Not material | The record only |
| Documents | A Pricing Error Notice per Account that got too little, by the event; a Pricing Error Report on request |
| Script | One: four tables, changes to seven tables, two catalog rows |
| Permissions, ports, jobs, problem codes, pages, seeds | None |

### What was read for this spec

Read on 2026-12-27, from the local copies in `laws/` (roadmap §11, S3, S4, S6, S11, S12, S13). The platform administers and the firm manages (roadmap P1): whether an error is material, and how a person is restored, is the firm's to decide with its supervisor, and nothing below makes the platform's arithmetic that decision.

| What this spec does | What was read |
| --- | --- |
| A wrong price is recorded, measured and put right; a person says whether it is material (R9, R21, R22) | Financial Markets Conduct Act 2013, section 168, in full. It applies when the manager "makes or includes an error in the calculation of the price at which the managed investment products are issued or redeemed", or "fails to comply with the methodology for pricing", and "the pricing error or non-compliance is material". The manager must then ensure that it "is corrected", "is reported to the supervisor (or to the FMA if there is no supervisor) in the prescribed manner", and that "the prescribed steps are taken". Section 168(3): whether it is material "must be determined in accordance with the frameworks and methodologies specified in notices issued by the FMA under subpart 4 of Part 9 (if any)" |
| The threshold is a setting of the fund, and no rule (R4) | Section 568(1)(b) of the Act: the FMA "may issue a notice that specifies frameworks or methodologies" for "determining the materiality of limit breaks or pricing errors under Part 4". Two web searches on 2026-12-27 found no such notice. The news article of the roadmap (S11), again: an industry working group's draft, "all unit pricing errors greater than or equal to 0.05% for cash funds and 0.30% for other funds are considered as material", and the regulator "had indicated any guidance on unit-pricing error reporting should come from the supervisors rather than the regulator". The searches found no adopted version of that draft |
| The firm has a written number to measure against (R4, R11) | The Financial Markets Authority's "Licensing Application Guide, Part B3", version 5, March 2024, page 26, the minimum standards for pricing: "You have an explicit policy to determine when a pricing error or non-compliance with pricing methodology is material" (2); "Pricing errors (and processes that could lead to errors) are promptly identified and amended" (4). Its question 45 asks how a manager identifies when an error is material and reports it to the supervisor |
| Units for a current unit holder, money for a former one, and nothing asked back (R17, R26 to R29) | Financial Markets Conduct Regulations 2014, regulation 99, in full. 99(2)(a): the manager must take all reasonable steps to "ensure that every disadvantaged current scheme participant is reimbursed, and every disadvantaged former scheme participant is compensated, so as to restore that person as near as possible to the position the person would be in (in relation to the scheme) had the pricing error or non-compliance not occurred". 99(4)(b): reimbursement may be made "by issuing more managed investment products to a current scheme participant or otherwise adjusting a current scheme participant's holdings", or "by direct credit to a bank account or by cheque (if reimbursement under subparagraph (i) is impracticable)". 99(4)(c): compensation to a former participant "by direct credit to a bank account or by cheque". The regulation names the disadvantaged only; it says nothing of a person who gained |
| A deal of either kind counts (R14) | Regulation 99(4)(a): a disadvantaged participant "includes a current or former scheme participant who is disadvantaged by the pricing error or non-compliance on the issue or transfer of a managed investment product". Regulation 97(2) defines a pricing error as an error in the price at which products "are transferred or redeemed", where section 168 says "issued or redeemed"; the platform has no transfer of units |
| The least compensation (R18) | Regulation 99(3): no payment is required "if the amount of reimbursement or compensation is less than the minimum level specified in, or determined in accordance with, the governing document" |
| The firm pays what the fund lost and gives back its fee (R19, R20) | Regulation 99(2)(c): "ensure that the manager and its associated persons do not retain any benefit from the pricing error or non-compliance". International Organization of Securities Commissions, "Principles for the Valuation of Collective Investment Schemes", May 2013, principle 5 with its text: "Pricing errors that result in a material harm to CIS investors should be addressed promptly, and investors fully compensated"; an incorrect price "could also potentially affect the CIS's payments to its service providers and to the CIS operator"; "Pricing errors can occur for a number of reasons. For example, incorrect accrual of CIS fees, late reporting of trades in assets, or simple human error in inputting data". Its feedback statement on principle 5: a respondent asked that the responsible entity "should compensate the CIS itself, in the interests of ongoing investors, as well as investors that have suffered as they invested or redeemed", and that pricing errors "may also adversely affect investors that continue to hold CIS shares" |
| A notice to each person who got too little, which the platform stores and does not send (R37, R38) | Regulation 99(2)(b): "notify each of those current or former scheme participants of (i) the pricing error or non-compliance; and (ii) any action that has been or will be taken to compensate or reimburse them". 99(4)(d): the notice "must be provided by giving it to A or delivering or sending it to A's address" |
| The report, its seven matters and their order, and a report again when more is known (R39, R40) | Regulation 97(1): the error is reported "as soon as is reasonably practicable after the manager becomes aware". Regulation 98(1): the report must disclose (a) the name of the scheme and of the fund; (b) "the nature and cause"; (c) "the amount of the pricing error or the cost of the non-compliance as a percentage of the price of the relevant managed investment product or of the net asset value of the fund"; (d) "the number and classes of current and former scheme participants affected"; (e) "the date on which the pricing error or non-compliance was corrected and the period of time before which the manager became aware"; (f) the steps "to correct, reimburse for, and compensate for" it; (g) the steps "to minimise risk of a recurrence". Regulation 98(2): what is "not reasonably ascertainable" is left out and reported later |
| A second person (R22) | Regulation 99(2) asks that the steps are taken "in consultation with the supervisor". The platform has no supervisor on it (candidate MF20); the second TenantAdmin is the platform's own check, not that consultation |
| The price check (R5 to R8) | The Financial Markets Authority's information sheet "MIS manager valuation and pricing practices", December 2018, the finding under principle 5: managers "have policies and procedures in place that seek to detect, prevent and correct pricing errors". Nothing read says how a manager looks for one |

Not read for this spec: any notice of the FMA under subpart 4 of Part 9 of the Act, since none was found; any guidance of a supervisor or of the Trustees Corporations Association on pricing errors, since none was found; the policies on unit pricing errors that two New Zealand managers publish on the offer register, which a web search on 2026-12-27 named and whose addresses answered 404; the guidance of the Australian regulators on unit pricing, which is not New Zealand law; sections 142 to 146 of the Act on the manager's duties again; the Income Tax Act 2007 on the tax of a compensation (MF9); regulation 5(5A) on who is a wholesale investor. No amendment made after the versions of the local copies was checked.

Nothing read gives a threshold, a least amount, a way to work out a compensation, a rate of interest, or a number of days. R4, R16, R17 and R19 are the platform's choices.

### Points confirmed

Each point states the recommendation, written into the rules above, and the alternative. All thirty were confirmed as recommended on 2026-12-27, with the acceptance. Points 1 and 2 are answers of the roadmap's §8, Q11 and the half of Q12 that MF3 left here, confirmed with them.

1. **A price that was wrong stays, and a person decides against a setting** (R4, R9, R11, R21; roadmap Q11). Recommended: as the roadmap. The correct price is stored on the error; the threshold starts at 0.30% and the least compensation at 0, both dated settings. Alternative: a price row that is corrected, with every stored result that read it worked out again.
2. **Whether a past day would now price differently is a read that a person asks for** (R5; roadmap Q12). Recommended: as the roadmap. The price check writes nothing, and no job runs it. Alternative: a nightly check of the last days that tells a TenantAdmin of a difference above the threshold; it would report every late price row of a closed market as an error.
3. **The check works out the account lines and the dividend lines again, and takes the rest as stored** (R6, R8). Recommended: those are the lines that a later entry can change. It reads the valuation of an account by the read that exists, so there is one way to value a day. Alternative: also the fund charges again, on the checked assets, which changes the checked figure by a few cents and needs a second accrual.
4. **The correct figure is a net asset value that a person states, one per day** (R10, R11). Recommended: as a stated value is given ([fund-units.md](fund-units.md) R30). A check cannot see every cause (R8), so a person must be able to state the figure; and one way to give it is enough. A page can fill it in from a check. Alternative A: the platform takes the checked figure by itself. Alternative B: a correct price typed as a price, which says nothing of the value the fee was charged on.
5. **An error names its days, and the days after a wrong deal are not worked out again** (R10, R11, §2). Recommended: the correct price of a day divides by the units its record divided by. After a wrong deal the units on issue are off by a few units until the error is applied, and every price in between carries that; a firm that finds it matters records those days too. Alternative: the platform replays the fund from the first wrong day, with the units and the cash as they should have been, which is a second set of books.
6. **The size is the difference as a percentage of the correct price, and a day reaches the threshold at or above it** (R11). Recommended: regulation 98(1)(c) asks for a percentage of the price, and the draft the article reports says "greater than or equal to". Alternative: a percentage of the published price, or of the net asset value.
7. **The threshold of a day is that of the settings of that day** (R4). Recommended: a row in effect never changes, so the number an error is measured against was written before the error. Alternative: the settings of the day the error is recorded.
8. **A unit holder who gained keeps the gain, and the firm pays the fund** (R17, R20). Recommended: this refines the roadmap, which says "issuing or cancelling units". Regulation 99 names the disadvantaged only; cancelling the units of a Customer who did nothing wrong, for an error of the firm, is a step no rule read asks for. The fund is made whole in money. Alternative: the units an Account holds too many are cancelled when it still holds units, as the roadmap says, and the firm pays only for those who left.
9. **One line per Account, netted over its deals** (R17). Recommended: the Regulations restore a person, not a deal. Alternative: one line per deal, which compensates a loss and leaves a gain of the same person untouched.
10. **Units for an Account that holds units, money for one that holds none, decided when the error is applied** (R26). Recommended: the words of regulation 99(4): a current unit holder is reimbursed by units, a former one is paid. An Account may leave the fund between the approval and the run, so the remedy is read under the lock. Alternative A: fixed when the error is proposed, which can issue units to an Account that has since redeemed everything. Alternative B: money for everybody.
11. **The units an Account is short of; money at the correct price of the day of the deal; no interest** (R16, R17). Recommended: units restore a current unit holder exactly, whatever the price did since. Money is the difference on the day of the deal, a figure that no later price changes. Alternative: money worked out at the price of the day it is paid, or with interest at a rate that somebody would have to set.
12. **The least compensation covers units and money alike, per Account, and a line below it still gets a notice** (R18). Recommended: regulation 99(3) excuses the payment and not the notice. Alternative: a minimum for money only.
13. **The fund gives back what it gained; the firm pays what the fund lost** (R17, R20, R32). Recommended: units and money for those who got too little come out of the fund, which got that much too much from them. The firm's payment is for those who got too much. Each of the three, the person, the fund and the firm, ends where it would have been. Alternative: the firm pays every compensation, and the fund keeps what it gained.
14. **The management fee on value that was not there is part of the firm's payment** (R19). Recommended: regulation 99(2)(c). A pricing day stands for the days after it that are not pricing days. An understated day gives the firm nothing back. Alternative: no fee correction, since it is cents on most errors.
15. **The firm pays by itself, and the platform finds the payment by its reference** (R33). Recommended: the platform has no connection to the firm bank account and sends nothing from it ([fund-charges.md](fund-charges.md) R22). Alternative: a bank connection for the firm bank account, which is an item of its own.
16. **A former unit holder is paid into the Custodial account, by a `Compensation` settlement from the fund** (R28, R32). Recommended: money for a Customer reaches the platform's own record of that Customer, and leaves it by a withdrawal with its second person. Alternative: every former unit holder is paid by the firm outside the platform, which leaves the platform with a list and no money.
17. **An Account that takes no posting is paid outside the platform, and one person records it** (R29). Recommended: a closed Account cannot be credited, and the Regulations name a bank account or a cheque for a former unit holder. Alternative: the Account is opened again for the payment.
18. **Two people for either outcome** (R21, R22). Recommended: one proposes with a reason, another approves; for `NotMaterial` too, because that outcome decides that nobody is compensated. The second person is another than the one who proposed. Alternative A: one person may close an error that is below the threshold on every day. Alternative B: the second person is another than the one who recorded it, as the roadmap words it; here the person who proposes stands for the draft.
19. **An approved error is applied by the valuation run, in the dealing step of the next published pricing day** (R25). Recommended: the register of a fund moves in one place, and the units issued count in the next price with the money owed. It costs two days or more after the approval. Alternative: units are issued in the request that approves, with a line dated on the last dealt day, which writes the register from `webapi` beside a run.
20. **A `UnitIssue` with no cash leg, and one new Transaction type for money** (R27, R28; [fund-dealing.md](fund-dealing.md) R21). Recommended: MF4 made the cash leg optional for this. Money with no units fits neither type, so `UnitCompensation` is added. Alternative: an adjustment by hand for each person.
21. **Two kinds of line in the fund valuation, from the day after the error is applied** (R34). Recommended: the units issued, the money owed and the money due all count from the same day, so one price carries the whole correction. The firm's debt counts until it is paid. Alternative: no line, and the price moves when each sum is booked.
22. **An error that is not material leaves the record only** (R23; roadmap MF7 "Also decide"). Recommended: as the roadmap. The fee excess is not paid either. Alternative: the firm gives back the fee excess whatever the outcome.
23. **A day is in one pricing error, and an applied error is not corrected again** (R10). Recommended: a second correction would have to start from what the first one did. Alternative: a later error on the same day, measured from the first correct price.
24. **The notice is a Customer document made by the event, one per Account that got too little, with words the firm wrote** (R37, R38). Recommended: as the Unit Confirmation. The platform prints figures; what happened is the firm's text. Alternative: a text the platform forms from the cause.
25. **The report is made on request, in the order of regulation 98, and names no person** (R39, R40). Recommended: a firm reports when it becomes aware and again when more is known, so the report prints the error as it is. Alternative: one report, made when the error is applied.
26. **No permission is added** (R1, R2; roadmap Q20). Recommended: recording an error is a TenantAdmin's, as the roadmap says; `managed-funds.read` and `managed-funds.manage` carry it. Alternative: a permission of its own for the approval.
27. **The symbol and the launch price of a fund stay as they were set** (§2; roadmap MF7 "Also decide"). Recommended: a launch price is the price of a day on which nothing could be divided; whatever it is, the first applicants own the whole fund. It is no pricing error. Alternative: a change of either until the first unit is issued.
28. **No page and no seed** (§9). Recommended: as MF1 to MF5. A portal spec follows with this item.
29. **One spec for MF7.** Recommended: one. The check, the record, the compensation and the documents are one flow, and none can be tested without the one before it.
30. **The words** (R3; roadmap Q24). Recommended: pricing error, correct price, price check, compensation line, firm compensation payment, materiality threshold, least compensation. "Correct price" and not "right price": the report says "corrected".

Eight glossary terms are new, in [glossary.md](../glossary.md): **Pricing error**, **Correct price**, **Price check**, **Compensation line**, **Firm compensation payment**, **Materiality threshold**, **Pricing Error Notice** and **Pricing Error Report**.

### Found while building

- **The page of a Transaction in the Adviser Portal has a dead link for a compensation.** The block of the units of a Transaction always draws a link "Instruction" to the dealing instruction. The `UnitIssue` of a compensation has none (R44: `dealingInstructionId` is null), so the link leads nowhere. A portal is not part of this slice; the portal spec of this item draws the pricing error in its place (§9). The list of the register draws no link for such a line.
- **The line of the firm's payment is refused at `Status`.** R33 said that an unmatch is refused under the empty key. The line of a dealing settlement, which it names as its model, is refused at `errors.Status`, as every line that cannot be unmatched is. R33 now says so.
- **The settlement item gets `compensationLines` for every direction.** The array is empty for an application and a redemption (§8.1), so the field list of the settlement item changed for all of them.
- **Three cases of the firm's payment on the report had no words.** R40 named "Received on {date}" and "Not received yet." only. An error that is not material owes the fund nothing, and an error can owe it 0. A remedy that no Account got has no day it was done. R40 now has the words.
- **A report about an error that has gone back to a draft.** R39 refuses a draft when the report is asked for. The outcome can be withdrawn, or the error deleted, before the job runs. The execution then ends `Failed` with "The pricing error of this report was deleted, or it is a draft again."

### Found while writing

- **The roadmap's own example is one that a check sees.** "A consolidation of a holding was applied late" is the case of [account-valuation.md](account-valuation.md) R18: once the consolidation is entered, the valuation read of the past day puts the quantity and the price on one basis, and the stored day does not. A fill that the broker reports late is the case a check cannot see: it is booked at the platform time.
- **A check of a closed day leaves out a late price row.** The read of a closed day was built to keep its value still ([closed-day-market-data.md](closed-day-market-data.md) R5). So a missing price that arrives after the period was closed shows in no check. A person states the figure.
- **The regulation and the Act use two wordings.** Section 168 says "issued or redeemed" and regulation 97(2) "transferred or redeemed". The platform issues and redeems, and transfers nothing.
- **A unit holder who dealt on no day of the error can still have lost.** When somebody got too much, everybody who stayed paid for it. The firm's payment into the fund is how they are restored: it is in the net asset value, and none of them has an entry.
- **The stored results that read a wrong price stay wrong.** An Account that held units on 06-08 was valued at 1.1059 on that day, and its advisory fee of that day was accrued on that value: 0.49% too much of a fee of about 1% a year, for a day. Nothing puts that right. It is named here and not built.
- **The prices between the error and its correction carry the wrong units.** In §1.1 the fund has about a hundred units too few on issue after the two days, and 239.00 too little cash from the two redemptions, until the error is applied. On a fund of a million that is a few hundredths of a percent, at the edge of the fourth decimal. On a large deal at a large error it is not, and those days are then days of the error too (point 5).
- **The firm's money arrives weeks after the loss, with no return on it.** The fund was 239.00 short from 06-08 to 06-24. No interest is added (point 11).
- **The fund keeps a little.** What it gained from a line below the least compensation stays in it, and so does what it owed a person whom the firm then pays outside the platform. Both favour the unit holders who stay.
- **The firm is never paid for an understated day.** It was accrued too little fee, and the platform accrues no fee again.
- **A fund expense that was typed wrong makes every price of its days wrong.** A firm can record those days as a pricing error and compensate the deals. The accrual rows stay, and the liability with them: nothing takes an expense that accrued too much off the fund. A firm that does not ask for its payment leaves it in every net asset value. It needs a correction of a fund charge, which is not this slice.
- **The Regulations ask for the manager "and its associated persons" to keep no benefit.** The platform knows the fee. It does not know which unit holder is an associate of the firm; an `Advantaged` line of such a person keeps its gain like any other. That is the firm's to see.
- **A compensation issue is an issue of units, and gets no Unit Confirmation.** The confirmation is made by the event of a dealt instruction, and a compensation has none. The notice states the units and the day. Whether it serves as confirmation information is not the platform's to say.
- **The notice of a payment is made before the money has arrived.** The event is raised when the error is applied; the fund's payment follows minutes later, or waits for cash. The notice says that the money can be withdrawn once the fund has paid it.
- **`pricingDay` of a `Compensation` settlement is the day the error was applied on**, not a day of the error. The field keeps its name.
- **A held price holds a compensation too.** An approved error waits for a published pricing day, behind every held one.
- **A firm that does not pay leaves a receivable in every net asset value.** The line counts the firm's debt until it is booked. The fund item counts the open errors; nothing writes the debt off.
- **The least compensation is tested per Account.** A person with two Accounts in the fund is measured twice. Regulation 99(3) speaks of a participant.
- **An application that was rejected for buying no unit at the published price** might have bought one at the correct price. It is not a deal and gets nothing.
- **The compliance role counts its permissions.** [compliance-role.md](compliance-role.md) R9 says twenty. Still twenty: the reads of this slice take `managed-funds.read`.
- **The forms of the pricing settings send a whole row.** Until the portal spec lands, a row written from the page of today takes the starting values of the two new fields (§9).

### Found at acceptance

- **The two new settings are optional in every body.** R4 said "the same rules", which makes them required on a row; §9 says that a row written from the page of today takes the starting values. The second holds (R4).
- **A later row of settings could stop a compensation.** A register line is checked against the unit decimals of the settings of its day. With fewer decimals on the day an error is applied, the line would be refused at every run and the fund would never go on. The line is checked against the settings of the last day of the error (R27).
- **The follow-up is written in any status, and a draft can still move its days.** A `correctedOn` before a new first day is refused with a 400 at the days, not by the CHECK of the database (R12).
- **The firm's payment is one amount in one currency.** A line of another currency with the reference is a `SettlementMismatch` (R33).
- **A typed net asset value can be wrong by a factor.** A figure whose results do not fit the columns is refused at its field (R11).
- **The fee of the weekend may come after the draft.** An error of a Friday that is recorded on the Monday can miss the accrual rows of the Saturday and the Sunday. It is cents, and a change of the draft reads them (R19).
- **A line of a check can be on one side only** (R7).

Still open, not this slice:

- A pricing error in the rich seed ([rich-seed-fund-tax.md](rich-seed-fund-tax.md), accepted and landed 2027-01-02). The Customer's view of a compensation has its spec: [customer-portal-fund-tax.md](../customer-portal/customer-portal-fund-tax.md) (accepted and landed 2027-01-02). The pages of the Adviser Portal have their spec: [adviser-portal-fund-pricing-errors.md](../adviser-portal/adviser-portal-fund-pricing-errors.md) (accepted and landed 2026-12-29)
- Units cancelled for tax at a wrong price, and the tax of a compensation (MF9)
- A second correction of a day whose error was applied
- Units or money asked back from a unit holder who gained
- Interest on a compensation, and on the firm's payment
- A correction of a fund charge that accrued too much
- A write-off of a firm compensation payment that never arrives
- The stored results that read a wrong price: the valuation, the advisory fee and the return of an Account
- A read of the errors for the supervisor, and a record of what was agreed with it (candidate MF20)
- Working days (roadmap Q23)
- The symbol and the launch price of a fund that were typed wrong

---

## 12. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-12-27). The rows marked "with the code" changed when it landed.

| Doc | Change |
| --- | --- |
| [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md) | §9 row 7: accepted. MF7: its spec and what it decided, with the refinement of "issuing or cancelling units". §8: Q11 is written as rules, and Q12 for the question a person asks. MF9 and MF11: what R46 leaves to them. §5.1: the row of day 100. §10: the docs this spec changed. §11 and §11.1: what was read, and what was looked for and not found |
| [fund-units.md](fund-units.md) | R9 to R11, R46 and §8.1: the two fields more of a settings row. R13, R15, R17, R45: the reason `PricingErrorCompensation`, and that a wrong deal is put right by a line of the kind `Issue`. R26: a pricing error records the correct price beside the published one. R42, R43: `pricingError` on the unit price item. R41: `openPricingErrors`. R48: answered here. "Still open". §6: the columns. History row |
| [fund-dealing.md](fund-dealing.md) | R21: a `UnitIssue` with no cash leg is written by a pricing error; the type `UnitCompensation` beside the two. R23, R25, R27 to R29, R44: the direction `Compensation`. R30: the unsettled cash of a compensation. R32: the kind `CompensationPayable`. R34: the firm's payment as one more way into a fund with units. R35: the leg of a `UnitCompensation` in a reconciliation. R46: answered here. §6: the CHECKs. History row |
| [fund-valuation.md](fund-valuation.md) | R13, R19, R26, R30 and §8.1: the two kinds of line and what each names. R20: the question a person asks is the price check. History row |
| [fund-charges.md](fund-charges.md) | R16: an accrual row stays; a pricing error gives the management fee excess back in the firm's payment. R26: the reserved cash of a fund counts a `Compensation` settlement. R35: the refusal of an open pricing error follows. R41: answered here. "Still open": a correction of an expense. History row |
| [managed-funds.md](managed-funds.md) | R2: who records and who approves a pricing error. R14: the close of the base currency account. R22: the firm's payment by reference is no deposit. R31: money leaves a fund for a former unit holder by a `Compensation` settlement. "Still open". History row |
| [valuation-run.md](valuation-run.md) | R13, R22: the compensation step inside the dealing step, and one count more. R14: a line that fails stops its fund and fails the job. §6.1: the column. History row |
| [account-valuation.md](account-valuation.md), [closed-day-market-data.md](closed-day-market-data.md), [market-data-history.md](market-data-history.md) | A note each: the price check reads the valuation of a past day as it is worked out now; a check of a closed day leaves out a late row; a final row never changes, and a wrong one is a pricing error. No rule changes. History rows |
| [deposit-matching.md](deposit-matching.md), [trade-settlement.md](trade-settlement.md), [bank-returns.md](bank-returns.md) | The rule of the firm's payment in the order of the checks; the match method `PricingErrorPayment`; `SettlementMismatch` is also its reason; a recall of it. History rows |
| [bank-reconciliation.md](bank-reconciliation.md) | R10: the legs of the two new sources. R13: `openDealingSettlements` counts the third direction. History row |
| [withdrawals.md](withdrawals.md), [orders.md](orders.md) | R35, R36 and R44, R45: the reserved cash of a fund account counts a `Compensation` settlement; the unsettled cash of an Account counts a compensation. History rows |
| [account-closure.md](account-closure.md) | R5: one refusal more. History row |
| [posting.md](posting.md), [holdings.md](holdings.md), [transaction-source.md](transaction-source.md), [custody-modes.md](custody-modes.md), [outside-date-booking.md](outside-date-booking.md) | The type `UnitCompensation` and its one leg; a `UnitIssue` at no cost; the two source kinds, not reversed by hand; both built without the manual entry matrix and booked at the platform time. History rows |
| [account-performance.md](account-performance.md), [customer-performance.md](customer-performance.md), [funds-under-management-report.md](funds-under-management-report.md) | R7: the leg of a `UnitCompensation` has the effect of the cash leg of a `Sell`. A note: a past return that read a wrong price stays. History rows |
| [customer-statement.md](customer-statement.md) | R18, R19, R22: the entries "Units issued for a pricing error" and "Compensation for a pricing error", with the fund. History row |
| [tax-year-events.md](tax-year-events.md) | R9, R10: a `UnitIssue` with no cash leg is an acquisition with a `principal` of 0; a `UnitCompensation` gives no event. History row |
| [trade-confirmation.md](trade-confirmation.md), [reports.md](reports.md), [fee-income-report.md](fee-income-report.md) | A fourth report with an event side; the two catalog rows; a Tenant report with an id as its parameter. History rows |
| [period-close.md](period-close.md), [ledger-replay.md](ledger-replay.md) (R19), [account-monitoring.md](account-monitoring.md) | A note each: no new bound; a replay changes no price, and whether a past day would now price differently is asked by a price check; no rule reads a compensation (R47). History rows |
| [compliance-role.md](compliance-role.md) | R12: the reads of this slice are among what `managed-funds.read` opens. No permission is added. History row |
| [outbox.md](outbox.md) | The event `PricingErrorApplied` in the list of events. History row |
| [adr/0022-derived-cost-restated-in-place.md](../adr/0022-derived-cost-restated-in-place.md) | A dated pointer at rule 14: a unit price that was wrong is not restated; a pricing error records the correct price and compensates |
| [future-plans.md](../future-plans.md) | §15: the pricing question has its spec |
| [bff-adviser-portal.md](bff-adviser-portal.md), [bff-customer-portal.md](bff-customer-portal.md), the portal specs, [rich-demo-seed.md](rich-demo-seed.md), [simulator.md](simulator.md) | None. The portal spec of this item |
| [api-design.md](../api-design.md) | §6: the routes on the row "Managed funds"; the items of R44; the two reports. Change log |
| [domain-model.md](../domain-model.md) | A new section: the pricing error with its days, deals and lines, and their enums. The sections of MF2 to MF4: the settings fields, the line's reason, the direction, the line kinds. §8.6, §8.9: the Transaction type, the source kinds and the match method. The section of the valuation run: the count. Change log |
| [database-design.md](../database-design.md) | The script. A new section for the four tables; the changes to the seven tables. Change log |
| [glossary.md](../glossary.md) | The eight terms: accepted. "Four-eyes rule": a pricing error among what it applies to. "Unit price", "Unit register", "Dealing settlement", "Unsettled cash" and "Net asset value": a pointer each |
| [function-plan.md](../function-plan.md) | §7: the row "A managed fund of the firm". With the code: §3, what is built |
| [features/README.md](README.md), [README.md](../README.md) | Status: MF7 accepted. "Current work" of the README names this spec |
| `laws/INDEX.md` | Done with this spec: what was read of the Act, the Regulations, the principles, the licensing guide and the article, and what was looked for and not found |

---

## 13. Where the code and its tests are

Functional tests are in `tests/Application.FunctionalTests/ManagedFunds/`, on the shared `PricingErrorWorld` (the example of §1.1 in June 2021) with `PricingErrorDb` and `PricingErrorHttp`, unless a folder is named. The Application code is in `src/Application/ManagedFunds/PricingErrors/` and the Domain code in `src/Domain/ManagedFunds/` unless a path is given.

| Part | Code | Tests |
| --- | --- | --- |
| The script and the mapping (§6) | `database/schema/0109_fund_pricing_errors.sql`; `src/Infrastructure/Data/Configurations/PricingErrorConfiguration.cs` | integration `AppliedSchema/FundPricingErrorsSchemaTests.cs`, `TenantCompositeKeysSchemaTests.cs` |
| The correct price and its size, the difference of a deal, what an Account is owed, the fee excess, the firm's payment, the remedy (R11, R15 to R20, R26) | `PricingErrorRules.cs`, `PricingErrorWorking.cs` | unit `ManagedFunds/PricingErrorRulesTests.cs` |
| The pricing error, its two people, its follow-up, applied, settled (R9 to R14, R17 to R29, R33, R36) | `PricingError.cs`, `PricingErrorDay.cs`, `PricingErrorDeal.cs`, `PricingErrorCompensationLine.cs` | unit `ManagedFunds/PricingErrorTests.cs` |
| What it writes: the register line, the two Transactions and the firm's `TransferIn`, the settlement, the statement line, the kinds of a valuation line (R27, R28, R30 to R34) | `UnitRegisterLine.cs`, `DealingSettlement.cs`, `FundValuation.cs`; `src/Domain/Entities/Transaction.cs`, `BankStatementLine.cs` | unit `ManagedFunds/PricingErrorPostingsTests.cs`, `Custody/CustodyRulesTests.cs` |
| The two settings (R4) | `UnitPricingSettings.cs`, `UnitPricingTerms.cs`; `src/Application/ManagedFunds/Units/` | unit `ManagedFunds/UnitPricingSettingsTests.cs`; functional `UnitPricingSettingsRouteTests.cs` |
| The price check (R5 to R8) | `CheckFundDay.cs`, `UnitPriceCheckQueries.cs` | functional `UnitPriceCheckTests.cs` |
| The working of a draft and its writes (R9 to R19) | `WorkOutPricingError.cs`, `PricingErrorWrites.cs`, `PricingErrorCommands.cs` | functional `PricingErrorRecordTests.cs` |
| The two people, the follow-up and the reads (R1, R21 to R24, R36, R41 to R43) | `PricingErrorDecisions.cs`, `PricingErrorQueries.cs`, `PricingErrorReader.cs` | functional `PricingErrorDecisionTests.cs`, `PricingErrorRecordTests.cs` |
| The compensation step and a payment outside the platform (R25 to R31) | `ApplyPricingErrors.cs`, `RecordCompensationPayment.cs`; `src/Application/ManagedFunds/Dealing/DealFundDay.cs`; `src/Application/Valuations/Runs/RunValuations.cs` | functional `PricingErrorRunTests.cs` |
| The settlement, the unsettled cash and the reconciliation (R28, R32, R35) | `src/Application/ManagedFunds/Dealing/DealingReservations.cs`, `DealingSettlementPayments.cs`; `src/Application/BankFeed/BankDealings.cs`; `src/Application/BankReconciliations/ReconcileClientMoneyAccount.cs` | functional `PricingErrorMoneyTests.cs`, `DealingReconciliationTests.cs` |
| The firm's payment (R33, R35, R36) | `src/Application/BankFeed/BankPricingErrorPayments.cs`, `ProcessStatementLines.cs` | functional `PricingErrorFirmPaymentTests.cs`, `DealingReconciliationTests.cs` |
| The two lines of a fund valuation (R34) | `src/Application/ManagedFunds/Valuations/FundDayLines.cs`, `StoreFundValuations.cs` | functional `PricingErrorValuationTests.cs` |
| What an open error stops, no reverse by hand (R30, R45) | `src/Application/Accounts/Commands/CloseAccount/CloseAccount.cs`; `src/Application/AccountClosures/Commands/RequestAccountClosure.cs`; `src/Application/Transactions/Commands/ReverseTransaction/ReverseTransaction.cs` | functional `PricingErrorRefusalTests.cs` |
| The fields on items that exist and the entries of the statement (R44) | `src/Application/ManagedFunds/Units/`; `src/Application/Transactions/TransactionLegReader.cs`; `src/Application/Reports/CustomerStatement/` | functional `PricingErrorFieldTests.cs`; unit `Reports/CustomerStatement/CustomerStatementEntriesTests.cs` |
| The Pricing Error Notice (R37, R38, R43) | `src/Application/Reports/CustomerPricingErrorNotice/`; `src/Application/Reports/CustomerTradeConfirmation/TradeConfirmationPdf.cs` | unit `Reports/CustomerPricingErrorNotice/PricingErrorNoticeContentTests.cs`; functional `Reports/PricingErrorNotice/PricingErrorNoticeTests.cs`; integration `Data/WorkerOutboxHandlersTests.cs` |
| The Pricing Error Report (R39, R40) | `src/Application/Reports/FundPricingError/` | unit `Reports/FundPricingError/PricingErrorReportContentTests.cs`; functional `Reports/PricingErrorReport/PricingErrorReportTests.cs` |

---

## 14. History

| Date | Change |
| --- | --- |
| 2026-12-27 | Written, for review. Thirty points wait for confirmation |
| 2026-12-27 | Accepted. The thirty points of §11 confirmed as recommended, Q11 and the rest of Q12 of the roadmap among them; the docs of §12 changed. "Found at acceptance" added to §11: R4, R7, R11, R12, R19, R27, R33 and §8.2 |
| 2026-12-27 | Landed. "Found while building" added to §11; R33 and R40 corrected. §10 says what is tested and §13 where; the test plan and the suggested commits they held are gone |
| 2026-12-27 | [fund-income.md](fund-income.md) accepted: R46, the income of a fund reads no price. Accepted 2026-12-27, landed 2026-12-28 |
| 2026-12-28 | [fund-tax.md](fund-tax.md) accepted: R14 to R16, R38, R40, R43, a unit holder tax line as a deal. R45, the refusal that follows. R46, answered. §6, `PricingErrorDeals`. Accepted 2026-12-28, landed 2026-12-28 |
| 2026-12-28 | [fund-tax-statements.md](fund-tax-statements.md) accepted: R37, a pointer. No rule changed. Accepted 2026-12-28, landed 2026-12-28 |
| 2026-12-29 | [fund-update.md](fund-update.md) accepted: R46, answered. No pricing error changes. Accepted 2026-12-29, landed 2026-12-29 |
| 2026-12-29 | [adviser-portal-fund-pricing-errors.md](../adviser-portal/adviser-portal-fund-pricing-errors.md) accepted: §8, §9 and "Still open", the pages of the Adviser Portal are that file. No rule changed. Landed 2026-12-29 |
| 2027-01-02 | [customer-portal-fund-tax.md](../customer-portal/customer-portal-fund-tax.md) accepted: §9 and "Still open", what a Customer reads is that file. No rule changed. Landed 2027-01-02 |
| 2027-01-02 | [back-office-fund-tax.md](../backoffice/back-office-fund-tax.md) accepted: §9, what a SystemAdmin reads is that file. No rule changed. Landed 2027-01-02 |
| 2027-01-02 | [rich-seed-fund-tax.md](rich-seed-fund-tax.md) accepted: R46, §9.1 and "Still open", the pricing error of the rich seed is that file. No rule changed. Landed 2027-01-02 |
| 2027-01-02 | [dividends.md](dividends.md) §4.14: R8, a row for a dividend that two people ended. No rule changed |
