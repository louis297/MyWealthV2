---
title: "Fund valuation: the net asset value of a day"
status: accepted
language: en
owner: ""
created: 2026-12-25
last_updated: 2027-01-02
related:
  - ../roadmaps/managed-fund-roadmap.md
  - ../roadmaps/valuation-roadmap.md
  - ../adr/0023-accounts-of-a-managed-fund.md
  - ../adr/0022-derived-cost-restated-in-place.md
  - ../function-plan.md
  - managed-funds.md
  - fund-units.md
  - valuation-run.md
  - account-valuation.md
  - valuation-history.md
  - closed-day-valuations.md
  - closed-day-market-data.md
  - market-data-history.md
  - fx-rates.md
  - corporate-actions.md
  - dividends.md
  - simulated-instruments.md
  - outside-date-booking.md
  - advisory-fee-accrual.md
  - account-performance.md
  - period-close.md
  - compliance-role.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../glossary.md
  - fund-dealing.md
  - fund-charges.md
  - fund-pricing-errors.md
  - fund-tax.md
  - fund-update.md
  - fund-limits.md
---

# Fund valuation: the net asset value of a day

Item **MF2** of [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md), step 2 of its §9: "the net asset value of a day". It writes the roadmap's **Q6** as rules, refines **Q7**, and answers the points of the item's "Also decide". It builds on [managed-funds.md](managed-funds.md) (MF1, accepted and landed 2026-12-25).

After MF1 a managed fund has fund accounts, and each fund account has a stored valuation for every day ([managed-funds.md](managed-funds.md) R34). The fund itself has no figure. A stored valuation is in the account's own currency, and it leaves out what the account has earned and has not been paid ([account-valuation.md](account-valuation.md) R6). That is "a known understatement" in a report. In a price it is an error: people come in and go out at it.

This slice adds the **fund valuation**: for every day of a managed fund, one stored record of its **net asset value** in the fund's base currency. It folds the stored valuations of the fund's accounts at the rates of the day, adds a line for each dividend that has gone ex and is not yet paid, and takes off the fund's liabilities, of which this slice has none. It is stored once, with its lines, and never changed. It says when it is not complete, and what it left out.

It is a figure and nothing more. A fund has no units and no price (MF3), nobody deals (MF4), no fee accrues (MF5) and no page shows it (MF6). Nobody writes anything by hand in this slice.

New: the tables `FundValuations` and `FundValuationLines`, one column on `ManagedFunds`, five on `ValuationRuns` and a unique key on `CorporateActionEntitlements` (one script); a second step of the valuation run; two routes under `/managed-funds/{id}/valuations`; two glossary terms. No permission, problem code, domain event, outbox event, port, job, queue, AppHost resource or setting. No change to a portal, a BFF allow-list, a report, a seed or the simulator.

**Status is `accepted` (2026-12-25), landed 2026-12-26.** It is a build contract. Where the code and its tests are: §13. The twenty points of §11 were confirmed as recommended on 2026-12-25, and with them the answer Q6 of the roadmap, and Q7 as this spec refines it. The docs listed in §12 were changed with the acceptance; the rows marked "with the code" when it landed. What building it found is in §11, "Found while building".

Nothing in this spec says that a figure of the platform is the net asset value of a registered scheme, that the way the platform values assets is the methodology of a fund's governing document, or that a firm which uses it meets the law (roadmap P9). §11 names what was read.

---

## 1. Summary

| | After MF1 | After this slice |
| --- | --- | --- |
| The value of a fund on a day | No figure. A stored valuation per fund account, each in its own currency | One fund valuation per fund and day, in the fund's base currency (R2, R4) |
| Where it comes from | — | The stored valuations of the fund's accounts of that day, as stored. Nothing is valued again (R3, R8) |
| When | — | On the second day after, at the earliest: a stored valuation exists only for a day whose prices and rates are final (R3) |
| Which days | — | Every calendar day from the fund's start day (R4, R5) |
| A dividend between its ex day and its payment | In no valuation | A line of the fund valuation, from the ex day until the `Dividend` is booked (R10, R11) |
| Interest the bank has not paid yet | In no valuation | Still in none: the platform has no source for it (R9) |
| Another currency | — | Each line is folded into the base currency at the rate row of the day, and shows the row (R12) |
| What the fund owes | — | A side of the valuation with no line yet. MF4, MF5 and MF9 add theirs (R13, R30) |
| An incomplete day | — | Stored with its mark and the line that caused it, and never worked out again (R14, R15) |
| A missing stored valuation of an account | — | The fund waits at that day (R16) |
| Who works it out | — | The valuation run, as a second step after the accounts (R22) |
| Who reads it | — | Whoever holds `managed-funds.read` (R1) |

The rule that distinguishes this slice: **one figure, one source, stored once.** The net asset value of a day is a sum of rows that already exist and no longer change, so it can be checked by hand from what the read shows, and nothing learned later moves it.

### 1.1 Worked example

The fund is the `North Balanced Fund` of [managed-funds.md](managed-funds.md) §1.1: base currency NZD, start day 2027-02-01, one fund account in NZD and one in USD, both opened in January. All figures are invented and are worked out here once; they are the numbers of the tests (roadmap P11).

The fund holds 2,000 `ACME.SIM` on the USD fund account. A dividend of `ACME.SIM` of 0.72 USD per share, with 15% foreign tax, goes ex on Wednesday 2027-02-03 at 12:01 UTC. The fund's entitlement: gross 1,440.00 USD, foreign tax 216.00 USD, so 1,224.00 USD to come. The fund's custodian pays it on 2027-02-10, and the `Dividend` is booked at 01:10 UTC that day.

The inputs of each day are rows that exist when the day is stored: the stored valuation of each fund account, the entitlement, and the stored rate row USD → NZD.

| Day | NZD account, total | USD account, total | Dividend line | Rate row USD → NZD | Assets in NZD | Complete |
| --- | --- | --- | --- | --- | --- | --- |
| Mon 02-01 | 1,000,000.00 | 0.00 | — | not read | 1,000,000.00 | yes |
| Wed 02-03 | 606,000.00 | 249,300.00 | 1,224.00 USD | 1.6537, dated 02-03 | 1,020,291.54 | yes |
| Sat 02-06 | 607,150.00 | 250,120.00 | 1,224.00 USD | 1.6490, dated 02-05 | 1,021,616.26 | yes |
| Wed 02-10 | 606,480.00 | 252,004.00 | — | 1.6612, dated 02-10 | 1,025,109.04 | yes |
| Thu 02-11 | 606,480.00 | 240,950.00, incomplete: 1 holding not valued | — | 1.6612, dated 02-10 | 1,006,746.14 | **no** |

How each row is worked out:

- **02-01.** The USD account holds nothing. A line of 0 needs no rate (R12). Assets 1,000,000.00.
- **02-03.** USD account: 249,300.00 × 1.6537 = 412,267.41. Dividend: 1,224.00 × 1.6537 = 2,024.1288, rounded to 2,024.13. Assets: 606,000.00 + 412,267.41 + 2,024.13 = **1,020,291.54**. The price of `ACME.SIM` fell by the dividend that day; without the line the fund would be worth 2,024.13 less than it is.
- **02-06.** A Saturday. The stored valuations of the day carry Friday's closes, and the newest rate row on or before the day is Friday's, one day old (R4, R12). USD account: 250,120.00 × 1.6490 = 412,447.88. Dividend: 1,224.00 × 1.6490 = 2,018.376, rounded to 2,018.38. Assets: 607,150.00 + 412,447.88 + 2,018.38 = **1,021,616.26**.
- **02-10.** The `Dividend` was booked at 01:10 UTC, before the day ended, so the 1,224.00 is in the cash of the USD account and the line is gone (R10). USD account: 252,004.00 × 1.6612 = 418,629.0448, rounded to 418,629.04. Assets: 606,480.00 + 418,629.04 = **1,025,109.04**.
- **02-11.** The fund bought 100 `NEWCO.SIM`, which has no price row yet. The stored valuation of the USD account is incomplete and its total leaves that holding out ([account-valuation.md](account-valuation.md) R16). USD account: 240,950.00 × 1.6612 = 400,266.14. Assets: 606,480.00 + 400,266.14 = **1,006,746.14**, with `complete` `false` and the USD account line marked. The figure is not the value of the fund, and the row says so. It is stored and not worked out again (R15).

Liabilities are 0 on every day, so the net asset value equals the assets.

When each day is stored: the valuation run of 2027-02-05 stores 02-03, the last final day of that moment. Suppose the valuation of the USD account fails in the run of 2027-02-14 for the day 02-12. The fund then waits at 02-12 with `valuedThrough` 02-11 (R16). The run of the next day stores the account's day and then the fund's days 02-12 and 02-13.

Who reads what:

| Who asks | Route | Answer |
| --- | --- | --- |
| TenantAdmin | `GET /managed-funds/{id}/valuations/2027-02-03` | 200: the item of §8.1 with three lines |
| TenantAdmin | `GET /managed-funds/{id}/valuations?complete=false` | One item, 02-11 |
| TenantAdmin | `GET /managed-funds/{id}/valuations/2027-02-14` | 404: not stored yet |
| ComplianceOfficer, SystemAdmin | The two reads | 200 |
| Adviser, Customer | The two reads | 403 |
| TenantAdmin of another Tenant | The two reads | 404 |

What the example shows:

- **Every figure can be checked from the read.** A line shows its amount, the rate row it used and its value; the totals are sums of the values.
- **The dividend is counted once on every day.** From its ex day it is a line; from the day it is booked it is cash. On no day is it in both, or in neither.
- **A weekend has a row.** It costs nothing and leaves no gap. Whether a day gets a price is MF3's question (R4).
- **An incomplete day is not hidden and not repaired.** What a person does about a price that would rest on it is MF3's.

---

## 2. Scope

**In**

- Domain: `FundValuation` and its lines; the fold of a line; which dividend entitlements count on a day; `ManagedFund.ValuedThrough`.
- Application: the fund step of the valuation run and the two queries, under `src/Application/ManagedFunds/`.
- Database: one script (§6).
- HTTP: the two routes of §8, and `valuedThrough` on the fund item.
- Tests: §10, with the cross-tenant 404, and the worked example of §1.1 as fixed numbers.

**Out**

- Units, the unit register and the unit price: MF3. No route of this slice divides the net asset value by anything.
- Which days are pricing days, the dealing days of a fund and its cut-off: MF3 and MF4 (R4).
- A check that holds a price back, the release of a held price by a person, and a value that a person states for a holding the platform could not value: MF3 (roadmap Q10). This slice gives nobody a write.
- The money of applications dealt and not yet paid in, and redemptions dealt and not yet paid: MF4. The management fee accrued and other costs: MF5. The tax to pay: MF9. Each adds its kind of line (R30).
- Interest that the fund's bank has not paid yet (R9).
- An estimate of the net asset value of today or of yesterday (§11 point 15).
- A second valuation of the fund's assets. The price of a holding, its age limit and its status are those of the stored valuation ([account-valuation.md](account-valuation.md) R9 to R16).
- The return of a fund: MF11, from the unit prices (roadmap Q21).
- The average net asset value of a period, and any figure of a fund update: MF11.
- A fund valuation in a report, a page or a seed: MF6, MF11.
- A fund that holds units of another fund of the firm: candidate MF15.

---

## 3. Stories

1. As a TenantAdmin I read, for each day of a fund, what the fund was worth in its base currency, so that I know the figure the next items build a price on.
2. As a TenantAdmin I see each line of that figure with the rate it used, so that I can check it by hand.
3. As a TenantAdmin I see a dividend that has gone ex in the fund's value before it is paid, so that the value does not fall and rise again by the dividend.
4. As a TenantAdmin I see at once which days are incomplete and which line is the cause.
5. As a ComplianceOfficer I read the same figures and write nothing.
6. As a SystemAdmin I run the valuation of a Tenant through a date after a missed run, and the funds are valued with it.
7. As the author of the next item I find, for each day of a fund, one stored net asset value that will not change.

---

## 4. Rules

### 4.1 Access

| ID | Rule |
| --- | --- |
| R1 | **Access.** No new permission. `GET /managed-funds/{id}/valuations` and `GET /managed-funds/{id}/valuations/{date}` take `managed-funds.read` (SystemAdmin, TenantAdmin, ComplianceOfficer; [managed-funds.md](managed-funds.md) R1). An Adviser and a Customer do not hold it → 403. Missing or dead Bearer → 401, never 302. A disabled current Tenant → 403. A fund of another Tenant, or an unknown id → 404, not 403. A TenantAdmin and a ComplianceOfficer name no Tenant: a `tenantId` in the query → 400. A SystemAdmin reads the fund of any Tenant by its id, as `GET /managed-funds/{id}`. `{id}` is the fund's PublicId. The routes of the valuation run keep `valuation-runs.read` and `valuation-runs.start` ([valuation-run.md](valuation-run.md) R1). |

### 4.2 What it is, and which days

| ID | Rule |
| --- | --- |
| R2 | **Net asset value and fund valuation.** The **net asset value** of a managed fund on a day is the value of the fund's assets less its liabilities at the end of that UTC day, in the fund's base currency ([managed-funds.md](managed-funds.md) R4). A **fund valuation** is the stored record of it for one fund and one day: the day, the base currency, `assets`, `liabilities`, `netAssetValue`, whether it is complete, and its lines. A day is a UTC date and ends at 00:00 UTC of the next ([account-valuation.md](account-valuation.md) R2). The words are **net asset value**, never "NAV" in a field or a label, and **fund valuation**; a *stored valuation* stays the record of one Account (roadmap Q24). |
| R3 | **One source** (roadmap Q6, P6). A fund valuation reads the stored valuations of the fund's accounts of that day ([valuation-run.md](valuation-run.md) R8), the dividend entitlements of R10 and the stored rate rows of R12. It reads no price, no ledger leg and no `GET /accounts/{id}/valuation`, and it values nothing again. A stored valuation exists only for a day up to the last final day, the platform's UTC date minus 2 days ([valuation-run.md](valuation-run.md) R4), so the net asset value of day `d` is worked out on `d + 2` at the earliest. The wait is what makes every input a row that no longer changes ([market-data-history.md](market-data-history.md) R4). |
| R4 | **Every calendar day** (refines roadmap Q7). A fund valuation is stored for every UTC calendar day from the fund's first day (R5), whatever the weekday. There is no list of holidays and no setting. On a day with no new close, the stored valuations of the accounts carry the last close inside the age limit ([account-valuation.md](account-valuation.md) R11), and the fund valuation carries what they carry. A **pricing day**, a day whose net asset value becomes a unit price and on which the fund deals, is a setting that the unit of a fund adds with the price, Monday to Friday at the start; this slice has no such word in a field. The word is pricing day because a *valuation day* is the UTC date a valuation is for, and a fund valuation exists for every one ([fund-units.md](fund-units.md) R9, R12; accepted 2026-12-25, landed 2026-12-26). |
| R5 | **The days of a fund.** The **first day** is the fund's `startDate` ([managed-funds.md](managed-funds.md) R4), which does not change once a day of the fund is stored ([managed-funds.md](managed-funds.md) R6). The **last day** is the through date of the run (R22). A fund is valued whatever its status: a Closed fund has a row for every day, as a Closed fund account has ([valuation-run.md](valuation-run.md) R3). A day on which the fund has no account yet is stored with no line, `assets` 0 and `complete` `true`. The stored valuations that a fund account has for days before the fund's start day are not read. |
| R6 | **Valued through.** A fund has `valuedThrough`: the last day a fund valuation is stored for, `null` before the first. The days of a fund are stored in order, without a gap: the next day stored is the day after `valuedThrough`, or the first day when it is `null`. It only moves forward, one day with each fund valuation. So a missing row always means "not valued yet". |

### 4.3 What a fund valuation counts

| ID | Rule |
| --- | --- |
| R7 | **The accounts of a day.** A fund account of the fund is **expected** on day `d` when `d` is on or after its first day, the UTC date of `Accounts.Created` ([valuation-run.md](valuation-run.md) R3), whatever its status. Each expected account has one line of the kind `Account` (R8). |
| R8 | **Account line.** The line reads the stored valuation of that account and day: `currency`, `cash`, `holdingsValue`, `total`, `complete` and `unvaluedCount`, as stored. Its `amount` is the `total`. Reserved cash and cash and quantity that are not settled are in it in full, because the ledger books a trade when it is filled ([account-valuation.md](account-valuation.md) R3, R4): a trade that is filled and not settled has no line of its own (roadmap MF2). The detail of the holdings stays in the stored valuation, which the line names. |
| R9 | **What a stored valuation leaves out** ([account-valuation.md](account-valuation.md) R6). For a fund account, each case has an answer here: |

| Left out of a stored valuation | In the fund valuation |
| --- | --- |
| A dividend between its ex day and its payment | A line of the kind `DividendReceivable` (R10, R11) |
| Interest the fund's bank has not paid yet | Not counted. The platform learns of the bank's interest when the bank pays it ([managed-funds.md](managed-funds.md) R23) and accrues nothing for a fund account (its R35). The fund valuation understates the fund by the interest of the bank's own period, and says so here |
| An open order; a fill that is not posted yet | Not counted. Nothing has happened in the ledger |
| A receipt in suspense on a fund bank account | Not counted. It is not the fund's until it is matched ([managed-funds.md](managed-funds.md) R22) |
| A daily accrual of the advisory fee or of the firm's interest; a withdrawal not paid | None exists on a fund account ([managed-funds.md](managed-funds.md) R31, R35) |
| The management fee and the expenses of the fund, accrued and not paid | A line of the kind `ManagementFeePayable` or `ExpensePayable` ([fund-charges.md](fund-charges.md) R19; accepted 2026-12-26, landed 2026-12-26) |
| What the firm owes the fund for a pricing error, and what the fund owes former unit holders for one | A line of the kind `CompensationReceivable` or `CompensationPayable` ([fund-pricing-errors.md](fund-pricing-errors.md) R34; accepted 2026-12-27, landed 2026-12-27) |

| ID | Rule |
| --- | --- |
| R10 | **Which dividends count.** An entitlement of a corporate action of kind `Dividend` on a fund account of the fund has a line on day `d` when all three hold. (a) The **ex day** of the dividend is on or before `d`. (b) The entitlement was not posted by the end of `d`: it is `Pending`, or it is `Posted` by a Transaction whose `bookedAt` is at or after 00:00 UTC of `d + 1`. (c) It is not `NotApplied`. A dividend that two people ended is `NotApplied` from then on ([dividends.md](dividends.md) R68), so it has a line on no day that is stored after that. The ex day of a `Manual` dividend is its `exDate`: a real date, and the date of the first price without the dividend ([corporate-actions.md](corporate-actions.md) R23). The ex day of a `Feed` dividend is the UTC date of its `effectiveAt`: the feed's own ex-date is the party's date and cannot be compared with a platform day ([account-valuation.md](account-valuation.md) R19), and the job run that makes the dividend effective stores the first price on the new basis under the platform's date ([corporate-actions.md](corporate-actions.md) R8). So the price falls and the line appears on the same day. The entitlements are read as they are when the day is stored. One that is fixed later for an earlier ex day, because a person entered the dividend late, has a line from the first day that is stored after it exists, and no stored day changes (R20). The same ex day decides the day on which the entitlement is income of the fund, once ([fund-income.md](fund-income.md) R12; accepted 2026-12-27, landed 2026-12-28). |
| R11 | **Dividend line.** One line per entitlement of R10. Its `amount` is `grossAmount − foreignTax` of the entitlement ([dividends.md](dividends.md) R14), in the dividend's quote currency, which is the currency of the fund account that holds the entitlement ([managed-funds.md](managed-funds.md) R28). That is what the posting adds to the cash of the account, since no New Zealand tax is taken off on a fund account ([managed-funds.md](managed-funds.md) R29). So on the day the `Dividend` is booked the line goes and the cash rises by the same amount. The imputation credit is not counted: it is not money the fund will receive, and the income of the fund (MF8) reads it. The fund's receipt and its `receivedAmount` are not read: a difference inside the allowance is the custodian's rounding, and the bank reconciliation of the fund bank account shows it. An entitlement with an `amount` of 0 has no line. What the income of the fund reads is the gross with the imputation credit, or the gross as a line that is not income, by the FIF treatment of the Instrument ([fund-income.md](fund-income.md) R12; accepted 2026-12-27, landed 2026-12-28). |

### 4.4 The fold and the totals

| ID | Rule |
| --- | --- |
| R12 | **The fold of a line.** A line has a `currency` `C` and an `amount`. `B` is the fund's base currency. When `C` is `B`: the line is `Counted`, with no `fx`, and `value` = `amount`. When the `amount` is 0: `Counted`, `value` 0, and no rate is read. Otherwise the rate is `IFxRate.GetRateDetailAsync(C, B, d)`: the stored row of that directed pair with the latest `AsOfDate` on or before `d`, with its date and source ([account-valuation.md](account-valuation.md) R10); for a closed day of the Tenant, the newest such row that is not late ([closed-day-market-data.md](closed-day-market-data.md) R5). The inverse pair is not used. No row → `NoRate`, no `fx`, no `value`. A row more than 4 days older than `d` (`ValuationRules.MaxAgeDays`) → `StaleRate`, with the row in `fx` and no `value`. Else `Counted`, with `value = Round(amount × rate, dp of B, AwayFromZero)`. One rate row serves every line in `C` of one fund valuation. This is the fold of [valuation-history.md](valuation-history.md) R10, made per line. |
| R13 | **Totals.** A line is on the asset side or the liability side by its kind. `Account` and `DividendReceivable` are assets; this slice has no kind of liability. `assets` is the sum of the `value` of the `Counted` asset lines, `liabilities` the sum of the `value` of the `Counted` liability lines, so 0 in this slice, and `netAssetValue = assets − liabilities`. Nothing is rounded again: each `value` is already in `B` with its decimal places. Two kinds more: `ApplicationsReceivable` is an asset, and `RedemptionsPayable` is the first liability ([fund-dealing.md](fund-dealing.md) R32; accepted 2026-12-26, landed 2026-12-26). Two liabilities more: `ManagementFeePayable` and `ExpensePayable`. The `assets` of a day are the base of its management fee, so they are worked out before the liability lines ([fund-charges.md](fund-charges.md) R13, R19; accepted 2026-12-26, landed 2026-12-26). Two kinds more: `CompensationReceivable` is an asset and `CompensationPayable` a liability ([fund-pricing-errors.md](fund-pricing-errors.md) R34; accepted 2026-12-27, landed 2026-12-27). Two kinds more: `TaxReceivable` is an asset and `TaxPayable` a liability ([fund-tax.md](fund-tax.md) R27; accepted 2026-12-28, landed 2026-12-28). |
| R14 | **Complete.** A fund valuation is **complete** when every line is `Counted` and the stored valuation of every `Account` line is complete. `incompleteLines` is the number of lines for which one of the two fails. When it is not complete, the totals leave out what could not be counted: a line with no rate altogether, and the holdings that an incomplete stored valuation left out of its total ([account-valuation.md](account-valuation.md) R16). They are then not the net asset value of the fund. No line is counted at a rate of 1 or a value of 0. |

### 4.5 Storing a day

| ID | Rule |
| --- | --- |
| R15 | **An incomplete day is stored** with its mark, and `valuedThrough` moves past it. It is not worked out again, as [valuation-run.md](valuation-run.md) R9 says of an account: a stored valuation never changes, so a fund that waited for a complete one would wait for ever. A reader sees that the day is partial and which line is the cause. What happens to a price that would rest on it is MF3's (roadmap Q10). |
| R16 | **The fund waits for its accounts.** Day `d` of a fund is stored only when every account expected on `d` (R7) has a stored valuation of `d`. When one has none, because its valuation failed or the run has not reached it, nothing is stored for `d` or for a later day, and `valuedThrough` stays. The next run takes the fund up at `d`. A fund that waits is not a failure. A fund with a unit has a second cause to wait: day `d` is taken only when the unit price of the day before is settled, so a fund stops at a held price, stores nothing for `d` or for a later day, and is counted in `fundsWaiting` ([fund-units.md](fund-units.md) R33, R35; accepted 2026-12-25, landed 2026-12-26). |
| R17 | **Value through a date.** To value a fund through date `D` (at most the last final day), the platform takes each day from the day after `valuedThrough` (or the first day) up to `D`, in order. For each day `d`, in one database transaction: it locks the `ManagedFunds` row for update, reads `valuedThrough` again under the lock, and when `d` is the day after it (or the first day), checks R16, builds the lines (R7 to R12) and the totals (R13, R14), stores the fund valuation with its lines (R19) and sets `valuedThrough` to `d`. When `valuedThrough` is already `d` or later, it stores nothing for `d`. A fund whose first day is after `D` is left as it is. For a fund with a unit the price of the day is worked out in the same database transaction, right after the fund valuation, and `ManagedFund.MarkValued` is refused unless `pricedThrough` equals `valuedThrough` ([fund-units.md](fund-units.md) R20, R34, R35; accepted 2026-12-25, landed 2026-12-26). The fund charges of `d` are accrued in the same database transaction, after the asset lines are folded and before the liability lines and the totals ([fund-charges.md](fund-charges.md) R12; accepted 2026-12-26, landed 2026-12-26). |
| R18 | **Exactly once.** Each `(fund, day)` has at most one fund valuation, whoever asks and however often. Held by R17 and a unique index. A manual run and the daily job on the same Tenant at the same time store nothing twice. |
| R19 | **What is stored.** The day, the base currency, `assets`, `liabilities`, `netAssetValue`, `complete`, `incompleteLines`, the run that stored it and the time (`valuedAt`). Per line: the kind, the fund account, the stored valuation it read (an `Account` line) or the entitlement it read (a `DividendReceivable` line), `currency`, `amount`, `status`, the rate row it read (rate, date, source) and `value`. The figures of a stored valuation and of an entitlement are not copied: neither ever changes ([valuation-run.md](valuation-run.md) R10; [dividends.md](dividends.md) R14), and a read takes them from the row the line names. A line of the two dealing kinds names the dealing settlement it counts, and the fund's account in the base currency ([fund-dealing.md](fund-dealing.md) R32; accepted 2026-12-26, landed 2026-12-26). A line of the two kinds of a fund charge names no fund account; an `ExpensePayable` line names its expense ([fund-charges.md](fund-charges.md) R19; accepted 2026-12-26, landed 2026-12-26). A `CompensationReceivable` line names the pricing error, and a `CompensationPayable` line the dealing settlement; both name the fund's account in the base currency ([fund-pricing-errors.md](fund-pricing-errors.md) R34; accepted 2026-12-27, landed 2026-12-27). |
| R20 | **Never changed** (roadmap P2). A fund valuation and its lines are never updated or deleted: not when a missing rate row is inserted later, not when a dividend is entered late or ended, or an entitlement is posted or corrected, not when an adjustment or a Reversal is booked on a fund account, not when a ledger replay restates a leg ([ADR 0022](../adr/0022-derived-cost-restated-in-place.md) rule 14), not when the fund is renamed or closed. What is learned later shows in the days stored after it. Whether a past day would now be valued differently is a question a person asks in MF7; this slice works out no past day again. That question is the price check: a read that works the day out again and writes nothing ([fund-pricing-errors.md](fund-pricing-errors.md) R5, R6; accepted 2026-12-27, landed 2026-12-27). |
| R21 | **A failure.** A failure while a day of a fund is worked out or stored (any exception) rolls that day back and is logged with the fund's PublicId and the day. The run stops that fund there and goes on with the next fund. The next run starts the fund at the failed day again. |

### 4.6 In the valuation run

| ID | Rule |
| --- | --- |
| R22 | **A second step of the run.** A valuation run of a Tenant for through date `D` ([valuation-run.md](valuation-run.md) R13) gets a second step: after it valued the Accounts of the Tenant through `D`, it values each managed fund of the Tenant through `D` (R17), in `Id` order. There is no job, queue or run record of its own. The stored run gains five counts: `fundsProcessed` (the funds that had at least one day to value, a failed or a waiting one included), `fundsFailed`, `fundsWaiting` (the funds that stopped at R16), `fundDaysValued` (fund valuations stored) and `fundDaysIncomplete` (of those, the ones with `complete` `false`). Each fund valuation names the run that stored it. The step reads local tables only and calls no outside party. With the unit of a fund the run takes three steps in this order, which replaces the two steps above: every fund account of the Tenant, then every managed fund with the price of each pricing day, then every other Account, each in `Id` order. `fundsWaiting` then has two causes, a missing account day (R16) and a held price; and the run gains three counts more, `accountsWaiting`, `unitPricesPublished` and `unitPricesHeld` ([fund-units.md](fund-units.md) R34, R35, R37; accepted 2026-12-25, landed 2026-12-26). After the days of a fund the step pays the management fee of the calendar months that are complete, for every fund, and the run gains the count `fundChargePayments` ([fund-charges.md](fund-charges.md) R24; accepted 2026-12-26, landed 2026-12-26). After the payment of its management fee comes the income of the fund, through its `valuedThrough`, with three counts more on the run: `fundIncomeDays`, `fundIncomeDaysIncomplete` and `fundsIncomeWaiting`. It changes no fund valuation and holds none ([fund-income.md](fund-income.md) R22, R26; accepted 2026-12-27, landed 2026-12-28). Last comes the attribution of each day of income to the unit holders, with the quarters that can be worked out, and four counts more on the run ([fund-tax.md](fund-tax.md) R26, R36; accepted 2026-12-28, landed 2026-12-28). |
| R23 | **Daily job and manual run.** The daily job `valuation-run` ([valuation-run.md](valuation-run.md) R14) also starts a run for a Tenant that has a managed fund and no Custodial account. A job in which any fund failed is reported to Hangfire as failed after every Tenant was tried; a fund that waits does not fail it. `POST /valuation-runs` ([valuation-run.md](valuation-run.md) R15) runs both steps; its body and its answer do not change. A fund whose income failed is a failed fund; one whose income waits for a classification is not ([fund-income.md](fund-income.md) R21, R25, R26; accepted 2026-12-27, landed 2026-12-28). A fund whose limit step failed is a failed fund ([fund-limits.md](fund-limits.md) R13; accepted 2026-12-29, landed 2026-12-29). |
| R24 | **The first run for a fund** values every day from the fund's start day through `D`. A fund whose start day is still ahead has nothing to value. After the deploy every fund that exists has `valuedThrough` `null`. |

### 4.7 Reads

| ID | Rule |
| --- | --- |
| R25 | **Series.** `GET /managed-funds/{id}/valuations` → list envelope of `{ date, baseCurrency, assets, liabilities, netAssetValue, complete, incompleteLines }`, newest day first. Optional filters: `from` and `to` (days, inclusive, as `yyyy-MM-dd`; not a date → 400 `errors.From` / `errors.To`; `from` after `to` → 400 `errors.From`) and `complete` (`true` / `false`; any other value → 400 `errors.Complete`). `page` default 1, `pageSize` default 20, at most 100. A fund not valued yet → an empty page. |
| R26 | **One day.** `GET /managed-funds/{id}/valuations/{date}` → the item of §8.1: the fields of R25, `managedFundId`, `lines`, `runId` and `valuedAt`. A line is `{ kind, side, accountId, accountName, currency, amount, status, fx, value }` with the fields of its kind: an `Account` line adds `cash`, `holdingsValue`, `valuationComplete` and `unvaluedCount`, read from the stored valuation; a `DividendReceivable` line adds `corporateActionId`, `instrumentId`, `symbol`, `name`, `exDay`, `grossAmount` and `foreignTax`, read from the dividend and its entitlement. `fx` is `{ rate, date, source }` or `null`. `lines` is sorted: assets before liabilities, then `Account` lines by currency code, then `DividendReceivable` lines by `symbol` and `corporateActionId`. `{date}` not a date → 400 `errors.Date`; no fund valuation of that day → 404. A line of the two dealing kinds adds `dealingSettlementId`, `pricingDay` and `direction`; liabilities are sorted by pricing day ([fund-dealing.md](fund-dealing.md) R45; accepted 2026-12-26, landed 2026-12-26). A line of the two kinds of a fund charge has `accountId` and `accountName` `null` and adds `accrued` and `paid`, and an `ExpensePayable` line `fundExpenseId` and `fundExpenseName`; they are sorted after `RedemptionsPayable` ([fund-charges.md](fund-charges.md) R40; accepted 2026-12-26, landed 2026-12-26). A `CompensationReceivable` line adds `pricingErrorId`; a `CompensationPayable` line adds the fields of the two dealing kinds ([fund-pricing-errors.md](fund-pricing-errors.md) R44; accepted 2026-12-27, landed 2026-12-27). A `TaxPayable` and a `TaxReceivable` line add `fundTaxQuarterId`, `taxYear` and `quarter`; `TaxReceivable` is sorted after `CompensationReceivable`, and `TaxPayable` last ([fund-tax.md](fund-tax.md) R42; accepted 2026-12-28, landed 2026-12-28). |
| R27 | **Fund item.** The item and the list item of a managed fund ([managed-funds.md](managed-funds.md) R8) gain `valuedThrough` (a date or `null`). |
| R28 | **A read only.** R25 and R26 write nothing, take no lock and take no `Idempotency-Key`. Whoever may read the fund sees every field. |

### 4.8 For later items, and what stays

| ID | Rule |
| --- | --- |
| R29 | **The figure later items rely on.** An item that needs the value of a fund on a past day reads the fund valuation of that day. When the day is not stored yet, it waits; when the stored day is incomplete, it decides itself what to do, as the readers of a stored valuation do ([valuation-run.md](valuation-run.md) R25). The unit price is the first reader: for each pricing day it divides `netAssetValue` by the units on issue at the end of the day before, and it holds back the price of an incomplete day. The run values the fund's accounts, then the fund and its price, then the other Accounts, so that a unit holder's stored valuation of a day reads that day's price. That is why R22 puts the fund in the valuation run and not in a job beside it ([fund-units.md](fund-units.md) R21 to R23, R34; accepted 2026-12-25, landed 2026-12-26). |
| R30 | **Lines that later items add.** MF4 adds the money of applications dealt and not yet paid in, and redemptions dealt and not yet paid; MF5 the fee accrued and not paid; MF9 the tax to pay. Each is a new kind with a side, a rule of its own for which rows count on a day, and the fold of R12. A new kind changes no fund valuation that is already stored. MF4's two kinds: a settlement has a line from the day after its pricing day until its money is booked on the fund account ([fund-dealing.md](fund-dealing.md) R32; accepted 2026-12-26, landed 2026-12-26). MF5's two kinds: what each fund charge has accrued through the day, to the cent, less what was paid by the end of the day ([fund-charges.md](fund-charges.md) R18, R19; accepted 2026-12-26, landed 2026-12-26). MF7's two kinds: what the firm owes the fund for a pricing error, and what the fund owes former unit holders, each from the day after the error is applied until the money is booked ([fund-pricing-errors.md](fund-pricing-errors.md) R34; accepted 2026-12-27, landed 2026-12-27). MF8 adds no line: the income of a day is a record of its own, and its tax is in no net asset value before MF9 ([fund-income.md](fund-income.md) R33; accepted 2026-12-27, landed 2026-12-28). MF9 adds what the fund owes Inland Revenue for an applied quarter, or is owed by it, from the day after the tax is applied until its payment is booked ([fund-tax.md](fund-tax.md) R27; accepted 2026-12-28, landed 2026-12-28). |
| R31 | **Nothing else changes.** A stored valuation is as it was: it still leaves out a dividend that has gone ex, for a fund account and for every Account of a Customer ([account-valuation.md](account-valuation.md) R6). The performance read of a fund account still follows its stored valuations and is not the return of the fund ([managed-funds.md](managed-funds.md) R14). No figure about Customers reads a fund valuation ([managed-funds.md](managed-funds.md) R35). No domain event is raised, nothing is posted to the ledger, and no route answers differently for a Tenant with no fund. The return of the fund is worked out from its published unit prices ([fund-update.md](fund-update.md) R10; accepted 2026-12-29, landed 2026-12-29). |

Policies: none new. The reads take `managed-funds.read`.

---

## 5. Domain

| Type | Kind | Notes |
| --- | --- | --- |
| `FundValuation` | entity (new, `src/Domain/ManagedFunds`) | `TenantId`, `ManagedFundId`, `Date`, `BaseCurrency`, `Assets`, `Liabilities`, `NetAssetValue`, `Complete`, `IncompleteLines`, `ValuationRunId`, `ValuedAt`, `Lines`. `From(fund, day, lines, runId, at)` works out the totals (R13, R14); there is no other way to build one and no method changes one (R20). `long` id, no audit columns, as `StoredValuation` `AssetsOf(lines)` gives the sum of the asset side before the liability lines exist ([fund-charges.md](fund-charges.md) R13; accepted 2026-12-26, landed 2026-12-26). |
| `FundValuationLine` | entity (new) | `Kind`, `AccountId`, `StoredValuationId?`, `CorporateActionEntitlementId?`, `Currency`, `Amount`, `Status`, the rate (rate, date, source), `Value?`. `ForAccount(storedValuation, fold)` and `ForDividend(entitlement, currency, fold)`. `Side` is derived from `Kind` `AccountId` may be `null`, `FundExpenseId?`, `ForManagementFee(payable)` and `ForExpense(expense, payable)` ([fund-charges.md](fund-charges.md) R19; accepted 2026-12-26, landed 2026-12-26). |
| `FundValuationLineKind` | enum (new) | `Account = 0`, `DividendReceivable = 1` `ManagementFeePayable` and `ExpensePayable`, each with the next free value ([fund-charges.md](fund-charges.md) R19; accepted 2026-12-26, landed 2026-12-26). `CompensationReceivable` and `CompensationPayable`, each with the next free value ([fund-pricing-errors.md](fund-pricing-errors.md) R34; accepted 2026-12-27, landed 2026-12-27). |
| `FundValuationLineSide` | enum (new) | `Asset = 0`, `Liability = 1`. Not stored |
| `FundValuationLineStatus` | enum (new) | `Counted = 0`, `NoRate = 1`, `StaleRate = 2` |
| `FundValuationRules` | static (new) | `Fold(amount, currency, baseCurrency, decimalPlaces, rateRow?, day)` (R12), on `FxFold.Line`, which folds a holding too; `ExDay(corporateAction)` and `CountsOn(entitlement, exDay, bookedAt?, day)` (R10); `DividendAmount(entitlement)` (R11). No I/O |
| `ManagedFund` | aggregate (existing, MF1) | `ValuedThrough` (`DateOnly?`); `MarkValued(day)`: only to the day after `ValuedThrough`, or to `StartDate` when it is `null` (R6). `Change` refuses another `StartDate` once it is set (R5) |
| `ValuationRun` | aggregate (existing) | Five counts more (R22); `Complete(counts, at)` takes a `ValuationRunCounts`, in which failed and waiting funds together are not more than the processed ones |
| `StoredValuation`, `CorporateActionEntitlement`, `ValuationRules` | existing | No change. `ValuationRules.MaxAgeDays` and `LastFinalDay` are read |

```text
one fund, run through D  (D <= LastFinalDay(today))
  for d = (ValuedThrough + 1, or StartDate) .. D:
      one database transaction under the lock on the fund row:                 (R17)
          ValuedThrough still d - 1 ?                       no -> stop
          every account expected on d has a stored valuation of d ?  no -> stop: the fund waits   (R16)
          one Account line per expected account                                 (R7, R8)
          one DividendReceivable line per entitlement that counts on d          (R10, R11)
          fold each line into the base currency                                 (R12)
          FundValuation.From(lines)                                             (R13, R14)
          ManagedFund.MarkValued(d)
      failure -> roll back d, log, stop this fund                               (R21)
```

Invariants:

- A `(fund, day)` has at most one fund valuation.
- The fund valuations of a fund cover every day from its start day to `ValuedThrough`, without a gap, and none is after `ValuedThrough`.
- No fund valuation is of a day after the last final day of the moment it was stored.
- A line has a `Value` if and only if it is `Counted`. `NetAssetValue` equals `Assets` minus `Liabilities`, and each total is the sum of the values of the `Counted` lines of its side.
- `Complete` is `true` if and only if `IncompleteLines` is 0.
- An `Account` line names a stored valuation of the same day and of a fund account of the same fund. A `DividendReceivable` line names an entitlement of a fund account of the same fund. A stored valuation and an entitlement have at most one line in one fund valuation.
- A fund valuation is never changed.

Domain events:

- None. A fund valuation is not posted and nothing listens to it in this slice.

Update [domain-model.md](../domain-model.md) in the same change.

---

## 6. Database

| Table | Change | Index / FK |
| --- | --- | --- |
| `ManagedFunds` | alter. Add `ValuedThrough date NULL` | none |
| `ValuationRuns` | alter. Add `FundsProcessed`, `FundsFailed`, `FundsWaiting`, `FundDaysValued`, `FundDaysIncomplete`, each `int NOT NULL DEFAULT 0` | CHECK each `≥ 0`; CHECK `FundDaysIncomplete ≤ FundDaysValued` |
| `CorporateActionEntitlements` | alter. No column | UQ `(TenantId, Id)`, which the FK of a line needs |
| `FundValuations` | add (columns below) | PK `Id`. UQ `(ManagedFundId, ValuationDate)`. UQ `(TenantId, Id)`. FK `(TenantId, ManagedFundId)` → `ManagedFunds (TenantId, Id)`, `(TenantId, ValuationRunId)` → `ValuationRuns`, `BaseCurrency` → `Currencies`. Index `(TenantId, ValuationDate)` |
| `FundValuationLines` | add (columns below) | PK `Id`. FK `(TenantId, FundValuationId)` → `FundValuations (TenantId, Id)`, `(TenantId, AccountId)` → `Accounts`, `(TenantId, StoredValuationId)` → `StoredValuations (TenantId, Id)`, `(TenantId, CorporateActionEntitlementId)` → `CorporateActionEntitlements`, `Currency` → `Currencies`. Unique filtered `(FundValuationId, StoredValuationId)` and `(FundValuationId, CorporateActionEntitlementId)`, each where its second column is not null. Index `(FundValuationId)` for a read of the lines of a day |

`FundValuations`:

| Column | Type | Null | Notes |
| --- | --- | --- | --- |
| Id | bigint identity | no | |
| TenantId | int | no | Tenant query filter |
| ManagedFundId | int | no | |
| ValuationDate | date | no | A UTC day |
| BaseCurrency | char(3) | no | The fund's base currency |
| Assets | decimal(18,4) | no | |
| Liabilities | decimal(18,4) | no | `0` in this slice. CHECK `≥ 0` |
| NetAssetValue | decimal(18,4) | no | CHECK `NetAssetValue = Assets − Liabilities` |
| Complete | bit | no | CHECK `(Complete = 1 AND IncompleteLines = 0) OR (Complete = 0 AND IncompleteLines > 0)` |
| IncompleteLines | int | no | |
| ValuationRunId | int | no | The run that stored it |
| ValuedAt | datetimeoffset | no | Platform time |

`FundValuationLines`:

| Column | Type | Null | Notes |
| --- | --- | --- | --- |
| Id | bigint identity | no | |
| TenantId | int | no | Tenant query filter |
| FundValuationId | bigint | no | |
| Kind | int | no | `FundValuationLineKind`, CHECK 0–1 |
| AccountId | int | no | The fund account the line is about `NULL` for the two kinds of a fund charge ([fund-charges.md](fund-charges.md) §6; accepted 2026-12-26, landed 2026-12-26). |
| StoredValuationId | bigint | yes | Set if and only if `Kind = 0` (CHECK) |
| CorporateActionEntitlementId | bigint | yes | Set if and only if `Kind = 1` (CHECK) |
| Currency | char(3) | no | |
| Amount | decimal(18,4) | no | CHECK `≥ 0` |
| Status | int | no | `FundValuationLineStatus`, CHECK 0–2 |
| FxRate | decimal(18,8) | yes | With `FxDate` and `FxSource`: all three set or all three null (CHECK) |
| FxDate | date | yes | |
| FxSource | nvarchar(50) | yes | As `FxRates.Source` |
| Value | decimal(18,4) | yes | CHECK `(Status = 0 AND Value IS NOT NULL) OR (Status <> 0 AND Value IS NULL)` |

Every FK is RESTRICT. No back-fill: `ValuedThrough` starts `null`. The five new counts of an existing run are 0.

Size: one `FundValuations` row per fund and day, and one line per fund account and per dividend that waits: about 365 rows and a few times that in lines per fund a year.

Script: `database/schema/0105_fund_valuations.sql`.

Update [database-design.md](../database-design.md) in the same change. Do not add EF migrations.

---

## 7. Application use cases

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Service | `StoreFundValuations` (new): value one fund through a date | the days stored, the days incomplete, whether it waits | R5 to R21 |
| Service | The valuation run (existing, `RunValuations` and the daily job) | | R22, R23, R24 |
| Query | `GetFundValuations` (new) | list envelope | R1, R25 |
| Query | `GetFundValuationByDate` (new) | item | R1, R26 |
| Query | `GetManagedFunds`, `GetManagedFundById` (existing, MF1) | | R27 |
| Query | `GetValuationRuns`, `GetValuationRunById` (existing) | | R22: the five counts on the item |

The feature folder is `src/Application/ManagedFunds/`, with the step and the two queries under `Valuations/`.

Where each rule lives:

| Rule | Where |
| --- | --- |
| The fold of a line, its status and its rounding (R12) | `FundValuationRules.Fold` in Domain. The Application reads the rate row through `IFxRate` and passes it in |
| Which entitlements count on a day, and the ex day (R10) | `FundValuationRules` in Domain. The Application reads the entitlements of the fund's accounts with the `bookedAt` of their Transaction |
| The totals and "complete" (R13, R14) | `FundValuation.From` |
| In order, without a gap, exactly once (R6, R17, R18) | `ManagedFund.MarkValued`, the lock on the fund row and the unique index |
| The fund waits (R16) | `StoreFundValuations`, before it builds a line |
| The order of the two steps (R22) | The valuation run. No other caller values a fund |

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| GET | `/managed-funds/{id}/valuations` | `managed-funds.read` | 200 envelope | 400 / 401 / 403 / 404 |
| GET | `/managed-funds/{id}/valuations/{date}` | `managed-funds.read` | 200 item | 400 / 401 / 403 / 404 |

List envelope: `{ items, page, pageSize, totalCount }`; page default 1, pageSize default 20 max 100.

No route is added for a run: `POST /valuation-runs` and the reads of `/valuation-runs` are those of [valuation-run.md](valuation-run.md), with five fields more on the run item. Neither BFF proxies `/managed-funds` (MF6).

### 8.1 Bodies

The fund valuation of a day, `GET /managed-funds/{id}/valuations/2027-02-03` (§1.1):

```json
{
  "managedFundId": "5d0c1b7e-3a52-4f0e-9c1d-7b2e4a6f8c10",
  "date": "2027-02-03",
  "baseCurrency": "NZD",
  "assets": 1020291.54,
  "liabilities": 0,
  "netAssetValue": 1020291.54,
  "complete": true,
  "incompleteLines": 0,
  "lines": [
    {
      "kind": "Account",
      "side": "Asset",
      "accountId": "<account publicId>",
      "accountName": "North Balanced Fund NZD",
      "currency": "NZD",
      "amount": 606000.00,
      "cash": 100000.00,
      "holdingsValue": 506000.00,
      "valuationComplete": true,
      "unvaluedCount": 0,
      "status": "Counted",
      "fx": null,
      "value": 606000.00
    },
    {
      "kind": "Account",
      "side": "Asset",
      "accountId": "<account publicId>",
      "accountName": "North Balanced Fund USD",
      "currency": "USD",
      "amount": 249300.00,
      "cash": 12500.00,
      "holdingsValue": 236800.00,
      "valuationComplete": true,
      "unvaluedCount": 0,
      "status": "Counted",
      "fx": { "rate": 1.6537, "date": "2027-02-03", "source": "Frankfurter" },
      "value": 412267.41
    },
    {
      "kind": "DividendReceivable",
      "side": "Asset",
      "accountId": "<account publicId>",
      "accountName": "North Balanced Fund USD",
      "corporateActionId": "<corporate action publicId>",
      "instrumentId": "<instrument publicId>",
      "symbol": "ACME.SIM",
      "name": "Acme Simulated",
      "exDay": "2027-02-03",
      "currency": "USD",
      "grossAmount": 1440.00,
      "foreignTax": 216.00,
      "amount": 1224.00,
      "status": "Counted",
      "fx": { "rate": 1.6537, "date": "2027-02-03", "source": "Frankfurter" },
      "value": 2024.13
    }
  ],
  "runId": "<valuation run publicId>",
  "valuedAt": "2027-02-05T13:00:41Z"
}
```

A list item of `GET /managed-funds/{id}/valuations` is the same object without `managedFundId`, `lines`, `runId` and `valuedAt`.

The two kinds of line of a fund charge are shown in [fund-charges.md](fund-charges.md) §8.1 (accepted 2026-12-26, landed 2026-12-26).

The run item of [valuation-run.md](valuation-run.md) R22, the fields that are new:

```json
{
  "fundsProcessed": 1,
  "fundsFailed": 0,
  "fundsWaiting": 0,
  "fundDaysValued": 1,
  "fundDaysIncomplete": 0
}
```

The fund item of [managed-funds.md](managed-funds.md) §8.1 gains `"valuedThrough": "2027-02-03"`.

### 8.2 Errors

Refusals are ordinary validation (400 with `errors`). No `code` or `target` of [api-design.md](../api-design.md) §4.1 or §4.2 is added.

| Case | Answer |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| An Adviser or a Customer | 403 |
| A caller of a disabled Tenant | 403 |
| A fund of another Tenant; an unknown fund | 404, not 403 |
| `from`, `to` not a date; `from` after `to` | 400 `errors.From` / `errors.To` |
| `complete` not `true` or `false` | 400 `errors.Complete` |
| `tenantId` in the query, from a TenantAdmin or a ComplianceOfficer | 400 |
| `{date}` not a date | 400 `errors.Date` |
| No fund valuation of that day: not stored yet, before the start day, or in the future | 404 |

Cross-tenant or wrong-collection id → **404**, not 403.

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these rules.

---

## 9. UI

The page of a day with its lines is [adviser-portal-managed-funds.md](../adviser-portal/adviser-portal-managed-funds.md), and the counts of a run are [back-office-managed-funds.md](../backoffice/back-office-managed-funds.md), both accepted and landed 2026-12-27. The lines `CompensationReceivable` and `CompensationPayable` are drawn by [adviser-portal-fund-pricing-errors.md](../adviser-portal/adviser-portal-fund-pricing-errors.md) (accepted and landed 2026-12-29). What follows is what this slice did.

None in this slice. A fund's page with the net asset value of a day and its lines is MF6 (roadmap MF6). The routes of this slice are called from Scalar and from tests.

The pages of a valuation run in the Back Office show a run item that now has five fields more. They ignore them until MF6.

### 9.1 Seeds and hosting

- No change to `webapi --seed-demo`, `TestSeed`, the Development smoke seed or the rich seed. No seeded Tenant has a fund ([managed-funds.md](managed-funds.md) §9.1), so no seeded run values one.
- The script of §6 runs with the schema applicator on the next start of `webapi` or `worker`.
- No setting, no AppHost resource, no secret, no job and no queue. The daily job `valuation-run` at 13:00 UTC does the new step. The simulator does not change.

---

## 10. Tests

The tests are the executable form of §4; §13 says where each part is tested. The feature partition is `ManagedFunds`. The slice changes the valuation run, so the partition `Valuations` runs with it, and those of the features that read a run (`BackOffice`, `AdvisoryFees`). The new functional fixtures are `[Parallelizable]`. The example of §1.1 is in the future and no run values a day that is not final, so its figures are proved to the cent in the domain tests, and the functional tests use past days. There is no test of the simulator or of a portal: neither changes.

---

## 11. Locked in this spec

No new ADR. [ADR 0023](../adr/0023-accounts-of-a-managed-fund.md) gives a fund its accounts; [ADR 0022](../adr/0022-derived-cost-restated-in-place.md) rule 14 keeps a stored result of the past as written.

| Item | Lock |
| --- | --- |
| The figure | The net asset value of a fund on a UTC day, in the base currency: assets less liabilities |
| Its source | The stored valuations of the fund's accounts of that day, as stored; nothing valued again |
| When | The last final day at the latest: two days after the day |
| Which days | Every calendar day from the start day, whatever the fund's status |
| Lines | One per expected fund account; one per dividend entitlement from its ex day until its `Dividend` is booked. No liability line yet |
| Not counted | Interest the bank has not paid; a receipt in suspense; an open order |
| Fold | Per line, at the rate row of the day, age limit 4 days, rounded to the base currency |
| Incomplete | Stored with its mark; totals leave out what could not be counted; never worked out again |
| Waiting | A fund waits at a day for which an expected account has no stored valuation |
| Never changed | No fund valuation is updated or deleted |
| The run | A second step of the valuation run; five counts more on the run |
| Who | The reads take `managed-funds.read`; nobody writes |
| Script | One: two tables, a column on `ManagedFunds`, five on `ValuationRuns` |
| Permissions, problem codes, events, ports, jobs, settings, pages, seeds | None |

### What was read for this spec

Read on 2026-12-25. The law and the Regulations from the local copies (roadmap §11, S3 and S4); the two guidance documents were fetched on that day and are in `laws/`. The platform administers and the firm manages (roadmap P1): the methodology of a fund is the firm's governing document, and nothing below makes the platform's arithmetic that methodology.

| What this spec does | What was read |
| --- | --- |
| The net asset value is assets less liabilities (R2, R13) | Financial Markets Conduct Regulations 2014, regulation 5(1): "net asset value means, in relation to a fund, the residual value of the fund's assets after all liabilities, other than net assets attributable to investors, have been deducted" |
| A fund valuation for every day (R4) | Regulations, Schedule 4 clause 1(3): "a valuation period is a period that corresponds to the period for valuing the fund's assets that is adopted under the valuation policies and methodologies specified in or by the governing document", with the example "If the assets are valued on a daily basis, each day is a valuation period." The period is the governing document's to choose; a day is one the Regulations name |
| The assets are valued at the last close, with an age limit (R3, R12; account-valuation R9, R11) | International Organization of Securities Commissions, "Principles for the Valuation of Collective Investment Schemes", May 2013, chapters 1 to 4 and appendices A to C in full. Principle 2: "Where possible, assets should be valued according to current market prices, providing that those prices are available, reliable, and frequently updated." Principle 4: assets are "consistently valued according to the policies and procedures", and a price override is documented with its reason and reviewed by an independent party |
| A day that could not be valued in full is marked and not repaired by the platform (R14, R15) | The Financial Markets Authority's information sheet "MIS manager valuation and pricing practices" (roadmap S6), under principle 2: some managers "did not have clear policies for adjusting valuations for stale prices, or for escalating a pricing decision where prices seem to be stale". The sheet says compliance with the principles "is not a legal requirement in New Zealand" |
| The figure is stored before anything is priced from it (R29) | The Financial Markets Authority's "Licensing Application Guide, Part B3: Managed investment scheme (MIS) manager", version 5, March 2024, page 25, minimum standards for asset valuations: "Assets are valued regularly and independently by staff with the right skills, experience and training", and conflicts of interest in asset values are addressed "and values authorised before being used in pricing". Who authorises a value is MF3's |
| A fund is valued on every day it deals (R4) | IOSCO principle 10: "A CIS's portfolio should be valued on any day that CIS units are purchased or redeemed", with its footnote that a portfolio need not be valued "on days when the applicable jurisdiction's stock exchange is closed". Every calendar day covers every dealing day MF3 can choose |

Not read for this spec: section 135 of the Financial Markets Conduct Act 2013 again (the roadmap quotes it); the pages of the licensing guide other than 25 and 26; the feedback statement of the IOSCO report (its appendix D); any accounting standard on when a dividend is recognised. No amendment made after the versions of the local copies was checked.

Nothing read says when a dividend becomes an asset of a fund, or that accrued interest must be in a net asset value. R10 and R9 are the platform's choices, and a fund whose governing document says otherwise cannot state it here.

### Points confirmed

Each point states the recommendation, written into the rules above, and the alternative. All twenty were confirmed as recommended on 2026-12-25, with the acceptance. Points 1 and 2 are answers of the roadmap's §8, confirmed with them: Q6 as the roadmap has it, Q7 as point 2 refines it.

1. **The net asset value reads the stored valuations, two days after the day** (R3; roadmap Q6). Recommended: as the roadmap. Every input is then a row that no longer changes. Alternative: a valuation of its own on the next day, from rows that can still change, which gives a price a day sooner and a second figure for the same assets.
2. **A fund valuation for every calendar day; the valuation days are MF3's setting** (R4; refines roadmap Q7, which makes the valuation days a setting of this item and stores a net asset value for those days only). Recommended: every day. A stored valuation of each fund account exists for every day, so the figure costs nothing and no day is missing. The fee of MF5 is by the calendar day on the value of the day, the income of MF8 is by the day, and the limits of MF12 are checked each day; each then reads one row. A dated setting that is never changed once in effect is needed where people deal, which is the price. Alternative: as the roadmap, a setting of the fund that starts with Monday to Friday and a row for those days only; MF5 then needs a rule for the fee of a Saturday, and a missing row has two meanings.
3. **One stored record per fund and day, with its lines, never changed** (R19, R20; roadmap MF2, P2). Recommended: as the roadmap. Alternative: no table, and the figure worked out on each read from the stored valuations; a rate row inserted later would then change a figure that a price already rests on.
4. **A second step of the valuation run, not a job of its own** (R22). Recommended: one run. From MF3 on the order inside a day matters (fund accounts, then the fund and its price, then the accounts that hold units), and two jobs cannot hold an order ([advisory-fee-accrual.md](advisory-fee-accrual.md) R22 says of its own job that the order "is not relied on"). The manual run of a SystemAdmin then covers the funds with no new route. Alternative: a job `fund-valuation-run` at 13:15 UTC with a run record of its own, moved into the valuation run by MF3.
5. **A dividend is a line from its ex day until its `Dividend` is booked** (R10). Recommended: the ex day is the `exDate` of a hand-entered dividend and the UTC date of `effectiveAt` of a dividend from the feed, so that the line appears on the day the price falls. Alternative A: the date of `effectiveAt` for both, one rule; for a share whose bar is stored on the UTC day after its date the line would then be a day late, and the fund a dividend short for that day. Alternative B: no line, as a stored valuation today, which leaves the understatement of valuation-roadmap Q8 in the price.
6. **The dividend line is the gross less the foreign tax** (R11). Recommended: it equals what the posting adds to the cash, so the fund's value does not move on the day the dividend is paid. The imputation credit is not counted. Alternative: the amount the custodian paid, once the receipt is matched; it differs by the custodian's rounding and would change the line from one day to the next.
7. **No line for interest the bank has not paid** (R9; managed-funds "Found while writing"). Recommended: none. The platform has no rate of the fund's bank and no accrual for a fund account, and an invented rate would be a figure nobody agreed to. The understatement is the interest of the bank's own period on the fund's cash, and it ends on the day the bank pays. Alternative: a dated interest rate per fund bank account, set by a person, and an accrual by the day that the bank's payment clears; an item of its own.
8. **No line for a trade that is filled and not settled, an open order, or a receipt in suspense** (R8, R9; roadmap MF2 "Also decide"). Recommended: as the roadmap for the first. The ledger books a fill on its trade date, cash and holding together. A receipt in suspense is not the fund's until a person or the reference says so.
9. **Each line is folded at the rate row of the day, and the totals are sums of the lines** (R12, R13). Recommended: per line, so that a reader checks one multiplication at a time and the total is an addition. The age limit is the platform's 4 days, the one of a valuation. Alternative: the fold of [valuation-history.md](valuation-history.md) R10 as it is, per currency total, which rounds once per currency and can differ from the sum of the lines by a cent; or an age limit that is a setting of the fund.
10. **An incomplete day is stored, counted as far as it can be, and marked** (R14, R15; roadmap MF2 "Also decide", Q10). Recommended: the platform stores what it could count and says what it left out; no net asset value that is incomplete becomes a price without a person, which MF3 writes. Nobody states a value by hand in this slice. Alternative: a TenantAdmin states a value for a holding the platform could not value, with a reason, checked by a second person, and the day is complete with it: the price override of IOSCO principle 4. It is a write on a figure of the fund and belongs with the release of a price in MF3.
11. **A fund waits for a missing stored valuation of an account, and does not wait for a complete one** (R15, R16). Recommended: a missing row will come with the next run; an incomplete row never changes.
12. **The first day is the start day, and a Closed fund is still valued** (R5). Recommended: both. A Closed fund has only Closed accounts, which are valued with empty days ([valuation-run.md](valuation-run.md) R3), and a fund that is reopened then has no gap. Alternative: no row while the fund is Closed, which needs the day the fund was closed, a field MF1 does not store.
13. **A line of 0 needs no rate** (R12). Recommended: an empty account in a currency with no rate row does not make a fund incomplete.
14. **The reads take `managed-funds.read`; no permission is added; an Adviser reads nothing** (R1). Recommended: as MF1 left it. What an Adviser reads of a fund comes with MF4.
15. **No estimate of today's or yesterday's net asset value** (§2). Recommended: none. The figure of a day exists once, two days later. An estimate that staff can read before the cut-off of that day is the known price that forward pricing keeps away from dealing (roadmap P3). Alternative: a read worked out on demand, as `GET /accounts/{id}/valuation` is, marked as not final.
16. **The words and the fields** (R2; roadmap Q24). Recommended: net asset value and fund valuation; the fields `assets`, `liabilities`, `netAssetValue`. "Gross asset value", the base of the management fee in the roadmap's Q13, is not a field here: MF5 says what its base is once the fee is itself a liability. Alternative: `grossAssetValue` in the place of `assets`.
17. **A liability side now, with no line on it** (R13, R30). Recommended: `liabilities` is stored as 0 and the read has `side`, so that MF4, MF5 and MF9 add a kind and change no field. Alternative: assets only now, and a changed item when the first liability comes.
18. **Five counts more on the valuation run** (R22). Recommended: the run already says how many accounts it valued and how many failed; the funds are counted the same way, with the waiting ones apart so that a missing account day is seen as the cause.
19. **No page and no seed** (§9). Recommended: as MF1's point 24. MF6 seeds a fund with its pages.
20. **One spec for MF2.** Recommended: one. It is the smallest item of the order: one algorithm, two tables, two reads.

Two glossary terms are new, in [glossary.md](../glossary.md): **Net asset value** and **Fund valuation**.

### Found while writing

- **A Closed fund account has no last day.** [valuation-run.md](valuation-run.md) R3 ended the days of a Closed account at its account closure, and a fund account has none. Read in the code on 2026-12-25: such an account is valued through every run, with empty days. Written into valuation-run R3 at the acceptance of MF1. R5 and R7 here rest on it.
- **The feed's ex-date is not a platform day.** [account-valuation.md](account-valuation.md) R19 says so for a split. R10 follows it for a dividend and uses the day the platform made the dividend effective.
- **A hand-entered dividend becomes effective a day after its ex-date for a share whose bar is stored on the next UTC day** ([corporate-actions.md](corporate-actions.md) R23). The stored valuation of the ex-date already reads the price without the dividend. R10 counts the line from the `exDate`, so the two agree; the entitlement exists by the time the day is stored.
- **A dividend that a person enters after its ex-date is missing from the days already stored.** They stay as they are (R20). MF7 is where a person asks whether a past price was wrong.
- **An entitlement is fixed from the holdings at `effectiveAt`, not at the ex-date.** A fund that sold between the two has no entitlement, and one that bought has one. That is [dividends.md](dividends.md) R13 for every account, and the line follows the entitlement.
- **The age limit of a price and of a rate is a constant of the platform, 4 days.** It is the stale price policy every fund on the platform gets. Roadmap P7 names the settings of a fund and this is not among them. Not changed.
- **A fund valuation of a weekend day repeats Friday's closes and rate.** Its assets change only by what was booked on the day. It is not a figure anyone deals at unless MF3 makes the day a pricing day.
- **The roadmap's example works the price of day 1 out "on day 3".** That is the last final day rule, and R3 keeps it.
- **The roadmap's example takes the fee off inside the same day's value.** The fee of a day needs the value of that day before the fee, so MF5 must run inside the fund step, between the assets and the total. R13 leaves room: the liability lines are built before `FundValuation.From`.
- **The Regulations ask for the average net asset value "as at the end of every valuation period"** (Schedule 4 clause 1(2)). With a row for every day MF11 can average over the days of the period the fund's governing document names.
- **`fundsWaiting` has no twin for accounts.** An account never waits for anything. Checked, not changed.

### Found at acceptance

Found on 2026-12-25 while the docs of §12 were changed. Each is written into the doc it belongs to.

- **The new sections.** [domain-model.md](../domain-model.md) §8.50 and [database-design.md](../database-design.md) §11.47. The script is `0105` if no other script is written first; it runs after `0104` of [managed-funds.md](managed-funds.md).
- **§12 named "Q8 and §7" of the valuation roadmap.** Q8 is a row of its §7; the row of what the plan leaves out is in its §6. Both were changed.
- **[valuation-run.md](valuation-run.md) R13 says that a stored run "reads local tables only and calls no outside party".** True of the second step too (R22). Not changed.
- **[valuation-run.md](valuation-run.md) §1 draws the run as a loop over the Custodial accounts.** The diagram is of the account step and stays; R13 carries the second step.
- **[valuation-run.md](valuation-run.md) R26 and [valuation-history.md](valuation-history.md) read stored valuations of the accounts of Customers only** ([managed-funds.md](managed-funds.md) R35). Neither reads a fund valuation. Not changed.
- **[managed-funds.md](managed-funds.md) §5 lists `ManagedFund` without `ValuedThrough`.** Its §5 is the domain of MF1; the field is in §5 here and in [domain-model.md](../domain-model.md) §8.49 and §8.50.
- **The Back Office page of a valuation run** ([valuation-run.md](valuation-run.md) §9) lists the four counts of a run. It ignores the five new ones until MF6, as §9 says.
- **[compliance-role.md](compliance-role.md) R9 counts nineteen permissions.** Still nineteen: the two reads take `managed-funds.read`.

### Found while building

- **The start day has to stay once a day is stored.** [managed-funds.md](managed-funds.md) R6 fixed it only when the fund has an account, and a fund with no account is valued from its start day (R5). A new start day would have left stored days before it, or a gap after it. `PUT /managed-funds/{id}` now refuses it: 400 `errors.StartDate`, `The start day cannot change once the fund has been valued.`
- **A run changes the `rowVersion` of a fund.** `MarkValued` writes the fund row, as it does an Account's. An edit that a person started before a run answers 409 `stale_row_version` and has to be read again.
- **`CorporateActionEntitlements` had no key on `(TenantId, Id)`.** The composite FK of a line needs one (§6).
- **The unique indexes of a line are filtered, so they do not serve a read of the lines of a day.** A plain index on `FundValuationId` does (§6).

Still open, not this slice:

- The unit, the register and the price; the pricing days; what holds a price back and who releases it: they have a spec, [fund-units.md](fund-units.md) (accepted 2026-12-25, landed 2026-12-26). It says "pricing day" where this spec said "valuation day" for a day a fund is priced on
- A value a person states for a holding with no price: a person states the net asset value of the day as one figure, and a second person approves it ([fund-units.md](fund-units.md) R30)
- The lines of dealing, the fee and the tax (MF4, MF5, MF9)
- Interest accrued on a fund's cash
- A page, a seed and the BFF allow-list (MF6)
- Whether a past day would now be valued differently (MF7)

---

## 12. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-12-25). The rows marked "with the code" changed when it landed.

| Doc | Change |
| --- | --- |
| [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md) | §9 row 2: accepted. MF2: its spec and what it decided. §8: Q6 is written as a rule; Q7 is refined, and its setting moves to MF3. MF3 and MF5: the notes of "Found while writing" on the order inside the run. §11: the two documents that are now held and read |
| [managed-funds.md](managed-funds.md) | R8 and §8.1: `valuedThrough` on the fund item. R34: the fund valuation is the reader it names. "Still open": the net asset value has a spec. With the code: R6, the start day is fixed once a day is stored. History row |
| [valuation-run.md](valuation-run.md) | R13: the second step and the five counts. R14: a Tenant with a managed fund gets a run; a failed fund fails the job. R22: the run item. R25: the fund valuation is a reader of the stored valuation of a day. §6: the five columns. History row |
| [account-valuation.md](account-valuation.md) | R6: for a managed fund the fund valuation counts a dividend that has gone ex; a stored valuation still does not. History row |
| [valuation-roadmap.md](../roadmaps/valuation-roadmap.md) | Q8 (its §7) and §6: the understatement is closed for a managed fund by this spec, for a dividend; not for an Account of a Customer |
| [dividends.md](dividends.md) | R14, R36: a note that the entitlement of a fund account is read as a line of the fund valuation until it is posted. No rule changes. History row |
| [corporate-actions.md](corporate-actions.md) | R23: a note that the ex day of a dividend, for a fund valuation, is fund-valuation R10. No rule changes. History row |
| [compliance-role.md](compliance-role.md) | R12: the two reads are among what `managed-funds.read` opens. No permission is added. History row |
| [advisory-fee-accrual.md](advisory-fee-accrual.md), [account-performance.md](account-performance.md), [valuation-history.md](valuation-history.md) | None. Checked at acceptance: none reads a fund valuation |
| [bff-adviser-portal.md](bff-adviser-portal.md), the portal specs, [rich-demo-seed.md](rich-demo-seed.md), [simulator.md](simulator.md) | None. MF6 |
| [api-design.md](../api-design.md) | §6: the two routes on the row "Managed funds"; the run item. Change log |
| [domain-model.md](../domain-model.md) | A new section: `FundValuation`, its line, the three enums, `FundValuationRules`. §8.49: `ValuedThrough` on `ManagedFund`. §8.23: the five counts of `ValuationRun`. Change log |
| [database-design.md](../database-design.md) | The script. A new section for `FundValuations` and `FundValuationLines`; the columns on `ManagedFunds` and `ValuationRuns`. Change log |
| [glossary.md](../glossary.md) | The two terms: accepted. "Stored valuation": a pointer that the record of a fund is a fund valuation |
| [function-plan.md](../function-plan.md) | §7: the row "A managed fund of the firm". With the code: §3, what is built |
| [features/README.md](README.md), [README.md](../README.md) | Status: MF2 accepted. "Current work" of the README names this spec |
| `laws/INDEX.md` | Done with this spec: the two documents are under "Have" with what was read |

---

## 13. Where the code and its tests are

Functional tests are in `tests/Application.FunctionalTests/ManagedFunds/`, on the shared `FundWorld` with `FundValuationDb` and `FundDividends`.

| Part | Code | Tests |
| --- | --- | --- |
| The script and the mapping (§6) | `database/schema/0105_fund_valuations.sql`; `src/Infrastructure/Data/Configurations/FundValuationConfiguration.cs`, `ManagedFundConfiguration.cs` | integration `AppliedSchema/FundValuationsSchemaTests.cs`, `TenantCompositeKeysSchemaTests.cs` |
| The fold of a line, the ex day and the days a dividend counts (R10 to R12) | `src/Domain/ManagedFunds/FundValuationRules.cs`; `src/Domain/Valuations/FxFold.cs` | unit `ManagedFunds/FundValuationRulesTests.cs` |
| The lines, the totals and "complete" (R13, R14); the day a fund is valued through (R6) | `src/Domain/ManagedFunds/FundValuation.cs`; `src/Domain/Entities/ManagedFund.cs` | unit `ManagedFunds/FundValuationTests.cs`, `ManagedFunds/ManagedFundTests.cs` |
| Value a fund through a date (R5 to R9, R15 to R21) | `src/Application/ManagedFunds/Valuations/StoreFundValuations.cs` | functional `FundValuationRunTests.cs` |
| The dividend line (R10, R11) | the same file | functional `FundValuationDividendTests.cs` |
| The second step of the run and its counts (R22, R24) | `src/Application/Valuations/Runs/RunValuations.cs`, `ValuationRunDto.cs`; `src/Domain/Entities/ValuationRun.cs`, `src/Domain/Valuations/ValuationRunCounts.cs` | unit `Valuations/ValuationRunTests.cs`; functional `FundValuationRunTests.cs`, `Valuations/GetValuationRunsTests.cs` |
| The daily job (R23) | `src/Infrastructure/Valuations/ValuationRunJob.cs` | integration `AppliedSchema/ValuationRunJobTests.cs` |
| The two reads and `valuedThrough` (R1, R25 to R28) | `src/Application/ManagedFunds/Valuations/`, `ManagedFundReader.cs`; `src/Web/Endpoints/ManagedFunds.cs` | functional `FundValuationReadTests.cs` |
| The start day of a valued fund (R5) | `src/Domain/Entities/ManagedFund.cs` | unit `ManagedFunds/ManagedFundTests.cs`; functional `ManagedFundsTests.cs` |
| Nothing else changes (R31) | | functional `CountedOnceTests.cs` |

---

## 14. History

| Date | Change |
| --- | --- |
| 2026-12-25 | Written, for review. Twenty points wait for confirmation |
| 2026-12-25 | Accepted. The twenty points of §11 confirmed as recommended, Q6 and Q7 of the roadmap among them; the docs of §12 changed. "Found at acceptance" added to §11 |
| 2026-12-25 | [fund-units.md](fund-units.md) accepted: R4, R29 and §2, "pricing day" in the place of "valuation day" for a day a fund is priced on. R16, R17: a fund with a unit also waits at a held price, and `MarkValued` holds it. R22: the order of a run is three steps, `fundsWaiting` has two causes, three counts more. "Still open": the unit and the price have a spec. Accepted, landed 2026-12-26 |
| 2026-12-26 | Landed. "Found while building" added to §11: the start day is fixed once a day is stored (R5), a unique key and an index more (§6). §5 has the signatures as built. §10 says what is tested and §13 where; the test plan and the suggested commits they held are gone |
| 2026-12-26 | [fund-dealing.md](fund-dealing.md) accepted: R13, R19, R26, R30, the line kinds `ApplicationsReceivable` and `RedemptionsPayable`, the first use of the liability side. Accepted, landed 2026-12-26 |
| 2026-12-26 | [fund-charges.md](fund-charges.md) accepted: R9, R13, R19, R26, R30 and §8.1, the line kinds `ManagementFeePayable` and `ExpensePayable`, which name no fund account. R17, the charges of the day in its database transaction. R22, the payment step and one count more. §5, §6. Accepted, landed 2026-12-26 |
| 2026-12-27 | [adviser-portal-managed-funds.md](../adviser-portal/adviser-portal-managed-funds.md), [back-office-managed-funds.md](../backoffice/back-office-managed-funds.md) accepted: §9, the pages. No rule changed. Accepted, landed 2026-12-27 |
| 2026-12-27 | [fund-pricing-errors.md](fund-pricing-errors.md) accepted: R13, R19, R26, R30, the line kinds `CompensationReceivable` and `CompensationPayable`. R20, the question a person asks is the price check. Accepted, landed 2026-12-27 |
| 2026-12-27 | [fund-income.md](fund-income.md) accepted: R10, R11, the entitlement is also income of its ex day. R22, R23, the income step and three counts more. R30, no line added. Accepted 2026-12-27, landed 2026-12-28 |
| 2026-12-28 | [fund-tax.md](fund-tax.md) accepted: R13, R26, R30, the line kinds `TaxPayable` and `TaxReceivable`. R22, the attribution step and four counts more. Accepted 2026-12-28, landed 2026-12-28 |
| 2026-12-29 | [fund-update.md](fund-update.md) accepted: R31, a pointer. No rule changed. Accepted 2026-12-29, landed 2026-12-29 |
| 2026-12-29 | [fund-limits.md](fund-limits.md) accepted: R23, the limit step in the daily job. Accepted 2026-12-29, landed 2026-12-29 |
| 2026-12-29 | [adviser-portal-fund-pricing-errors.md](../adviser-portal/adviser-portal-fund-pricing-errors.md) accepted: §9, a pointer to the fields of a pricing error that the file draws. No rule changed. Landed 2026-12-29 |
| 2027-01-02 | [dividends.md](dividends.md) §4.14: R10 and R20 name a dividend that two people ended. No rule changed |
