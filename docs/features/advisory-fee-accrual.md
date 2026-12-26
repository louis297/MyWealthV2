---
title: Advisory fee accrual
status: accepted
language: en
owner: ""
created: 2026-12-01
last_updated: 2026-12-26
related:
  - ../roadmaps/advisory-fee-roadmap.md
  - ../roadmaps/valuation-roadmap.md
  - ../future-plans.md
  - trade-fees.md
  - interest-run.md
  - valuation-run.md
  - account-valuation.md
  - closed-day-valuations.md
  - outside-date-booking.md
  - accounts.md
  - account-closure.md
  - custody-modes.md
  - custody-mode-grouping.md
  - currencies.md
  - bff-adviser-portal.md
  - bff-customer-portal.md
  - ../adr/0020-account-custody-mode.md
  - ../adr/0021-outside-parties-behind-ports.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../architecture.md
  - ../glossary.md
  - fee-income-report.md
  - managed-funds.md
  - fund-units.md
  - fund-charges.md
---

# Advisory fee accrual

Step 1 of [advisory-fee-roadmap.md](../roadmaps/advisory-fee-roadmap.md) §8. It covers roadmap item **AF1** and writes the decisions **D1** to **D4** as rules. It answers the open questions **Q2** (an incomplete day), **Q6** (a closing, Closed or reopened account, for the accrual), **Q7** (two specs) and **Q8** (how a Customer reads the rates). It posts nothing: the fee run that collects the fee is roadmap item AF2.

A TenantAdmin sets, per currency, an **advisory fee schedule**: marginal bands of annual rates, effective from a date. Every day the platform works out, for each Custodial account, the fee that the stored value of the account earned on a day (an **advisory fee accrual**) and stores it. The base is the total of the account's stored valuation of that day ([valuation-run.md](valuation-run.md)), never a live read. Each account keeps the last day it was accrued through. One execution of this work for one Tenant is an **advisory fee run**; it is stored, like a valuation run. Whoever may read an Account, the Customer included, reads its accruals, the amount accrued so far, and the rates that apply to it.

New: tables `AdvisoryFeeSchedules`, `AdvisoryFeeBands`, `AdvisoryFeeAccruals` and `AdvisoryFeeRuns`, and `Accounts.AdvisoryFeeAccruedThrough`, in script `0070_advisory_fee_accruals.sql`; permissions `advisory-fee-runs.read` and `advisory-fee-runs.start`; routes `/fees/advisory-schedules` (with a preview), `/fees/advisory-runs`, `GET /accounts/{accountId}/advisory-fee-accruals` and `GET /accounts/{accountId}/advisory-fee-schedule`; `accruedAdvisoryFee` and `advisoryFeeAccruedThrough` on the account item; problem code `advisory_fee_schedule_in_effect`; the `worker` job `advisory-fee-run` on the new queue `advisory-fee`; two `TestSeed` schedules. No Transaction, cash leg, fee kind, `TransactionType`, source kind, domain event, port, setting or simulator change. No change to available cash. No portal page.

**Status is `accepted` (2026-12-01), landed 2026-12-01.** It is a build contract. The eighteen points of §11 were confirmed as recommended on 2026-12-01.

Notes from landing:

- §5: `AdvisoryFeeSchedule`, `AdvisoryFeeBand`, `AdvisoryFeeAccrual`, `AdvisoryFeeRun` are in `src/Domain/Entities`. `AccrualFor(total)` returns `DailyAdvisoryFee(Amount, EffectiveRatePercent)` and the static `AdvisoryFeeSchedule.Preview(bands, value)` returns `AdvisoryFeePreview`, both in `src/Domain/AdvisoryFees`; the preview and an accrual share one private calculation. `AdvisoryFeeAccrual.From` takes the run's internal id. The domain exception is `AdvisoryFeeScheduleInEffectException`; the problem is `AdvisoryFeeScheduleInEffectProblem`.
- §7: the schedule commands, queries and the preview are in `src/Application/Fees/AdvisorySchedules`, with today as the cut-off date (`AdvisoryFeeScheduleRules.Today`) and the band checks of `TradeFeeScheduleRules.CheckBands`. `IAccountAdvisoryFee`, `IRunAdvisoryFees`, `StartAdvisoryFeeRun`, the run reads and the two account reads are in `src/Application/AdvisoryFees`. The two account reads find the Account with `ValuationAccounts.FindAsync`, as the stored valuations do.
- R17: `AccountAdvisoryFee` takes the Account's first day from `ValuationRules.FirstDay` and the latest completed closure from `ValuationDays.LastClosuresAsync`; a missing stored valuation of a day between `first` and `last` is the failure of R20.
- R22: `AdvisoryFeeRunJob` and `AdvisoryFeeRunRecurringJob` are in `src/Infrastructure/AdvisoryFees`.
- §10: the domain cases are in `Domain.UnitTests/AdvisoryFees` and `Ledger/OpenDaysTests`. The functional cases are in `Application.FunctionalTests/AdvisoryFees`: §1.1 run by run is `AccountAdvisoryFeeTests` (on `IAccountAdvisoryFee`), and R18–R21 are `AdvisoryFeeRunTests` (on `IRunAdvisoryFees`). The world `AdvisoryFeeWorld` moves the days of §1.1 back 364 days, so each keeps its weekday and is final; it writes the schedules and the stored valuations as rows and moves `ValuedThrough` as the valuation run would. The job and the seed cases are `AppliedSchema/AdvisoryFeeRunJobTests` and `TestSeedAdvisoryFeeTests`; the schema cases are `AppliedSchema/AdvisoryFeeAccrualsSchemaTests` and the tenant composite keys.
- Not tested as its own case: "a later price changes nothing" (R15, R16). No code path updates or deletes an accrual row or a stored valuation, so there is nothing to call.

---

## 1. Summary

```mermaid
sequenceDiagram
  participant TA as TenantAdmin
  participant API as webapi
  participant Val as worker: valuation-run (13:00 UTC)
  participant Job as worker: advisory-fee-run (13:30 UTC)
  participant DB as MyWealthDbV2
  TA->>API: POST /fees/advisory-schedules (NZD, 1.00 % up to 500,000, then 0.75 %, from 18 Jan)
  Val->>DB: StoredValuations up to today - 2, ValuedThrough
  loop every Tenant with a schedule
    loop every Open Custodial account, each day after AdvisoryFeeAccruedThrough up to ValuedThrough
      Job->>DB: read the stored total of the day and the schedule of the day
      Job->>DB: AdvisoryFeeAccruals (bands on the total / 365), AdvisoryFeeAccruedThrough
    end
  end
  Note over Job,DB: nothing is posted, and no cash moves (roadmap AF2)
```

| | After step 3 of the business roadmap | After this slice |
| --- | --- | --- |
| What a firm charges for advice | Not on the platform | An advisory fee schedule per currency: marginal bands of annual rates, effective-dated, never changed from its first day on |
| The fee an account earned on a day | Not worked out | Stored once per Custodial account and day, with the stored valuation it read, the schedule, the rate and the amount |
| A part period | — | Needs no rule: a day with no stored valuation, or before the first schedule, earns nothing (roadmap D4) |
| A day with an unpriced holding | Stored as an incomplete valuation | Accrued on the stored total as it is, and marked |
| A missed day | — | The next run accrues every day after the account's `advisoryFeeAccruedThrough` |
| What a Customer sees | — | The rates that apply to the account, the amount accrued so far, and each day's accrual |
| Collecting the fee | — | Not in this slice. The accruals wait for the fee run of roadmap AF2 |

The rule that distinguishes this slice: the fee of a day is worked out once, from figures that are already stored and never change, at a rate that was set before the day began. So an accrual never has to be worked out again.

### 1.1 Worked example

One Custodial account in NZD, opened on Monday 11 January 2027. All days are UTC days. The figures of this section are the tests of §10.

The ledger:

| Day | What happened | Cash after | Holdings |
| --- | --- | --- | --- |
| Mon 11 Jan | A deposit of 600,000.00 | 600,000.00 | none |
| Mon 25 Jan | A `Buy` of `XYZ`, gross 400,000.00, trade fee 1,200.00 | 198,800.00 | `XYZ` |
| Thu 4 Feb | A deposit of 450,000.00 | 648,800.00 | `XYZ` |

The price source has no bar of `XYZ` from Monday 8 to Thursday 11 February. Its bar of Friday 5 February is more than 4 days old from Wednesday 10 February (account-valuation R11), so the line is `StalePrice` on Wednesday 10 and Thursday 11.

The schedules of the Tenant for NZD:

| Schedule | Written | `effectiveFrom` | Bands |
| --- | --- | --- | --- |
| S1 | Tue 12 Jan | Mon 18 Jan | 1.00 % from 0; 0.75 % from 500,000 |
| S2 | Mon 1 Feb, its second rate corrected on Wed 3 Feb | Mon 8 Feb | 0.90 % from 0; 0.70 % from 500,000; 0.50 % from 1,000,000 |

The forty days, in stretches of equal figures. "Stored total" is `total` of the stored valuation of each day.

| Days | Count | Stored total | Complete | Schedule | Fee of a year on the total | Rate | Accrual of each day | Running sum |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Mon 11 – Sun 17 Jan | 7 | 600,000.00 | yes | none | — | — | none | 0 |
| Mon 18 – Sun 24 Jan | 7 | 600,000.00 | yes | S1 | 5,000.00 + 750.00 = 5,750.00 | 0.9583 | 15.75342466 | 110.27397262 |
| Mon 25 – Wed 27 Jan | 3 | 598,800.00 | yes | S1 | 5,000.00 + 741.00 = 5,741.00 | 0.9588 | 15.72876712 | 157.46027398 |
| Thu 28 – Sun 31 Jan | 4 | 612,400.00 | yes | S1 | 5,000.00 + 843.00 = 5,843.00 | 0.9541 | 16.00821918 | 221.49315070 |
| Mon 1 – Wed 3 Feb | 3 | 612,400.00 | yes | S1 | 5,843.00 | 0.9541 | 16.00821918 | 269.51780824 |
| Thu 4 – Sun 7 Feb | 4 | 1,062,400.00 | yes | S1 | 5,000.00 + 4,218.00 = 9,218.00 | 0.8677 | 25.25479452 | 370.53698632 |
| Mon 8 – Tue 9 Feb | 2 | 1,062,400.00 | yes | S2 | 4,500.00 + 3,500.00 + 312.00 = 8,312.00 | 0.7824 | 22.77260274 | 416.08219180 |
| Wed 10 – Thu 11 Feb | 2 | 648,800.00 | **no** | S2 | 4,500.00 + 1,041.60 = 5,541.60 | 0.8541 | 15.18246575 | 446.44712330 |
| Fri 12 – Fri 19 Feb | 8 | 1,068,800.00 | yes | S2 | 4,500.00 + 3,500.00 + 344.00 = 8,344.00 | 0.7807 | 22.86027397 | 629.32931506 |

Thirty-three rows are stored for the forty days. At the end of January the account has accrued 221.49315070 in 14 rows.

The runs. The daily job runs at 13:30 UTC and accrues up to the last final day, the day before yesterday.

| Run | Trigger | Through | `valuedThrough` at the run | Days accrued | `advisoryFeeAccruedThrough` after |
| --- | --- | --- | --- | --- | --- |
| Wed 13 Jan 13:30 | `Scheduled` | Mon 11 | Mon 11 | none: no schedule applies before Mon 18 | `null` |
| Wed 20 Jan 13:30 | `Scheduled` | Mon 18 | Mon 18 | Mon 18 | Mon 18 |
| Thu 21 Jan | — | — | — | none: `worker` was down | Mon 18 |
| Fri 22 Jan 13:30 | `Scheduled` | Wed 20 | Wed 20 | Tue 19, Wed 20 | Wed 20 |
| Sat 23 – Tue 26 Jan, 13:30 | `Scheduled` | Thu 21 – Sun 24 | the same day | one day each | Sun 24 |
| Wed 27 Jan 13:30 | `Scheduled` | Mon 25 | Sun 24: the valuation run of 13:00 failed for this account | none | Sun 24 |
| Thu 28 Jan 13:30 | `Scheduled` | Tue 26 | Tue 26 | Mon 25, Tue 26 | Tue 26 |
| Fri 29 Jan 09:00 | `Manual` | Thu 28 | — | refused: 400 `errors.ThroughDate`, the last final day is Wed 27 | Tue 26 |
| Fri 29 Jan 09:05 | `Manual` | Wed 27 | Tue 26: Wed 27 is stored at 13:00 | none: a run with zero counts | Tue 26 |
| Fri 29 Jan 13:30 | `Scheduled` | Wed 27 | Wed 27 | Wed 27 | Wed 27 |
| Tue 2 Feb 13:30 | `Scheduled` | Sun 31 Jan | Sun 31 Jan | Sun 31 Jan | Sun 31 Jan |
| Fri 12 Feb 13:30 | `Scheduled` | Wed 10 Feb | Wed 10 Feb | Wed 10 Feb, `complete` `false` | Wed 10 Feb |
| Sun 21 Feb 13:30 | `Scheduled` | Fri 19 Feb | Fri 19 Feb | Fri 19 Feb | Fri 19 Feb |

What the example shows:

- **A part period needs no rule** (R4, R17). The account is open from Monday 11 January and the first schedule starts on Monday 18: the first seven days earn nothing, and no row is stored for them.
- **Marginal bands** (R14). On 600,000.00 the first 500,000 earns 1.00 % and the next 100,000 earns 0.75 %: 5,750.00 a year, 0.9583 % of the total. `Round(5,750 / 365, 8)` = 15.75342466.
- **The base is the stored total, cash included** (R13). The `Buy` of Monday 25 January turns cash into a holding, and the base falls only by the trade fee, 1,200.00. The deposit of Thursday 4 February raises the base of that day, because a stored valuation is the position at the end of the day.
- **Catch-up** (R17). The run of Friday 22 January finds the account accrued through Monday 18 and stores Tuesday 19 and Wednesday 20.
- **Never ahead of the stored valuation** (R17). On Wednesday 27 January the valuation of Monday 25 is not stored, so nothing is accrued; the next run takes both days. The manual run of Friday 29 at 09:05 finds nothing to do for the same reason.
- **A schedule is known before its first day** (R5–R7). S2 is written on Monday 1 February to start a week later. On Wednesday 3 February it is still pending, and its second rate is changed. From Monday 8 February it is in effect: a `PUT` answers 409 `advisory_fee_schedule_in_effect`, and a new NZD row with `effectiveFrom` Monday 8 February or earlier answers 400.
- **A rate change needs no split** (R4). Sunday 7 February accrues at S1 and Monday 8 at S2, on the same total.
- **An incomplete day** (R15). On Wednesday 10 and Thursday 11 February the stored total leaves `XYZ` out: 648,800.00, the cash alone. Each day accrues 15.18246575 and its row has `complete` `false`.
- **A later price changes nothing** (R15, R16). On Monday 15 February the price job inserts the bars of `XYZ` that were missing. The stored valuations of Wednesday 10 and Thursday 11 stay as they are (valuation-run R10), and so do the two accruals. With `XYZ` at its last price each day would have accrued 22.77260274: the Customer was charged 7.59013699 a day less, never more.
- **Nothing is collected** (R31). After the run of Tuesday 2 February, January is accrued in full. No Transaction is posted, the cash balance is unchanged, and `accruedAdvisoryFee` goes on growing: 629.32931506 after the run of Sunday 21 February.

---

## 2. Scope

**In**

- Domain: `AdvisoryFeeSchedule` (reusing `FeeBands`), `AdvisoryFeeBand`; `AdvisoryFeeAccrual`; `AdvisoryFeeRun`, `AdvisoryFeeRunTrigger`; `Account.AdvisoryFeeAccruedThrough` and `Account.MarkAdvisoryFeeAccrued`; `OpenDays.First` takes the new date
- Application: schedule commands and queries, and the preview; service `AccountAdvisoryFee` (one account through a date); service `RunAdvisoryFees` (one Tenant); command `StartAdvisoryFeeRun`; run, accrual and account-rate queries; account reads map the two new fields; `FlowBookedAt` passes the new date to `OpenDays.First` (R24)
- Infrastructure: EF mappings; recurring job `advisory-fee-run` on queue `advisory-fee`; `TestSeed` schedules
- Script: `database/schema/0070_advisory_fee_accruals.sql`
- Security: two permissions (R1)
- HTTP (`webapi`): the routes of §8
- Tests listed in §10

**Out**

- Collecting the fee: the fee run's posting, the standalone fee Transaction, fee kind `Advisory`, the source kind, the unpaid fee, and available cash less the unpaid fee (roadmap AF2). Until then an accrual is owed by no one (R31)
- The fee at an account closure (roadmap AF3). A closure collects nothing in this slice; [advisory-fee-at-closure.md](advisory-fee-at-closure.md) adds the fee step
- Every page (roadmap AF4). The Adviser Portal pages are [adviser-portal-advisory-fees.md](../adviser-portal/adviser-portal-advisory-fees.md)
- GST. A rate and an accrual are amounts before any GST (roadmap P10, Q3)
- A minimum fee and a cap (roadmap Q4). The schedule has bands only
- Fee plans per Customer or per Account, householding, whole-amount tiers, billing in advance (roadmap §6)
- External accounts, their stored closed days included ([closed-day-valuations.md](closed-day-valuations.md)): they are never accrued (roadmap P2)
- Changing or deleting an accrual, for any reason: a late or corrected price, a late corporate action, an adjustment, a schedule entered wrongly (R16)
- An accrual from a live valuation, or for today or yesterday, and an option to allow it
- A notice period before a rate starts, and telling a Customer about a new rate (roadmap §6)
- A platform default schedule inherited by Tenants
- Running the manual trigger on the `worker` queue (§11 point 12)
- Any change to the trade fee schedule, the interest run or the valuation run

---

## 3. Stories

1. As a TenantAdmin I set my firm's advisory fee for NZD accounts to 1 % a year up to 500,000 and 0.75 % above, starting next month, so that accounts are charged from then on.
2. As a TenantAdmin I correct or delete a rate that has not started yet, and I cannot change one from its first day on.
3. As a TenantAdmin I see what a set of bands would charge on a few account values before I save it.
4. As an Adviser I see my firm's advisory fee schedules and cannot change them.
5. As the platform I accrue every Open Custodial account for every day its valuation is stored, once, also after a day on which the job did not run.
6. As a Customer I see the rates that apply to my account, the fee accrued so far, and what each day accrued on which value.
7. As an Adviser or a TenantAdmin I explain a day's accrual from the row alone: the stored value, the schedule, the rate and the amount.
8. As a SystemAdmin I start an advisory fee run for a Tenant through a date after a missed run, and see what each run did.
9. As a TenantAdmin I read my firm's advisory fee runs.
10. As an Adviser I cannot read the accruals or the rates of another Adviser's Customer, and a firm cannot read another firm's schedules, runs or accruals (404).
11. As a developer in Development I run the valuations and the advisory fee and get rows to look at, from the seeded schedules.

---

## 4. Rules

### 4.1 Access

| ID | Rule |
| --- | --- |
| R1 | **Access.** The schedule routes and the preview take `fees.read` (reads, preview) and `fees.manage` (writes), with the grants they have today: `fees.read` SystemAdmin, TenantAdmin, Adviser; `fees.manage` SystemAdmin, TenantAdmin (trade-fees R3). A Customer has neither → 403 on every `/fees` route. New permissions: `advisory-fee-runs.read` (TenantAdmin, SystemAdmin) and `advisory-fee-runs.start` (SystemAdmin). `GET /accounts/{accountId}/advisory-fee-accruals` and `GET /accounts/{accountId}/advisory-fee-schedule` take `accounts.read` with the Account's scope, as `GET /accounts/{id}/valuations` (valuation-run R1). Missing / dead Bearer → 401, never 302. Policy fail → 403. A disabled current tenant → 403. TenantAdmin, Adviser and Customer never name a tenant: a `tenantId` in a query or body → 400. A SystemAdmin names one where trade-fees R4 and R28 here say so: create and list of schedules, and the `/fees/advisory-runs` routes; get, update and delete of a schedule use the schedule PublicId and may cross tenants. A schedule, run or Account of another Tenant, an Account of an unassigned Customer or of another Customer, or a missing id → 404. Path `{id}` and JSON `id` are PublicIds. |

### 4.2 Advisory fee schedule

The pattern of the trade fee schedule ([trade-fees.md](trade-fees.md) R5–R13) and the interest rate schedule ([interest-run.md](interest-run.md) R9–R15), per Account currency.

| ID | Rule |
| --- | --- |
| R2 | **Shape.** `currency`: an enabled catalog code. `effectiveFrom`: a date. `bands`: 1 to 10 rows of `{ from, ratePercent }`; the first `from` is `0`; `from` strictly ascending; the last band has no upper end. `ratePercent` is a rate per year, `≥ 0` and `≤ 100`, at most 4 decimals (`1` means 1 % a year). Every `from` has at most the currency's `DecimalPlaces` decimals ([currencies.md](currencies.md) R3). Bands are marginal: each rate applies only to the part of the value inside its band (roadmap D3). There is no minimum and no cap. A rate is the fee before any GST (roadmap P10). Violations → 400 `errors`. |
| R3 | At most one row per `(tenant, currency, effectiveFrom)`. Duplicate → 400 `errors.EffectiveFrom`. |
| R4 | **Applicable schedule.** For an Account in currency `K` and a day `d`, the applicable schedule is the Tenant's row for `K` with the latest `effectiveFrom` on or before `d`. No such row → the day accrues nothing. Every Custodial account of a Customer of the Tenant in `K` has the same schedule: there is no price per Customer, Account or portfolio (roadmap D2, P3). A fund account has no applicable schedule and is never charged the advisory fee: the schedule is the price of the firm to its Customers, and a managed fund has a fee of its own, the management fee, which has a spec, [fund-charges.md](fund-charges.md) (accepted 2026-12-26, landed 2026-12-26) ([managed-funds.md](managed-funds.md) R14, R35; accepted and landed 2026-12-25). The applicable schedules of a day, for every currency of the Tenant, are also returned beside the section `Fees` of a disclosure, to every caller who reads that disclosure, a ComplianceOfficer and a Customer among them, who do not hold `fees.read` ([advice-disclosure.md](advice-disclosure.md) R12; accepted and landed 2026-12-23). No rule of a schedule changes. |
| R5 | **Cut-off date.** The cut-off date is today (UTC), for every Tenant and currency. A row is **in effect** when its `effectiveFrom` is on or before today; otherwise it is **pending**. No accrued-through date is read, as interest-run R12 reads one: an accrual is never written for a day after the last final day (R17, R23), which is two days before today, so every accrued day, and yesterday and today, which are accrued later, lie on or before the cut-off date. |
| R6 | **Create, update, delete.** A new row's `effectiveFrom` must be after today (else 400 `errors.EffectiveFrom`). Only a pending row may be updated (`PUT` with `rowVersion`; the new `effectiveFrom` must also be after today) or deleted. A row in effect → 409 `advisory_fee_schedule_in_effect`. `currency` is immutable. Update replaces the whole band set. To stop charging, add a row with one band `{ from: 0, ratePercent: 0 }`. There is no active flag. |
| R7 | **Invariant.** No schedule write changes which row applies to a day on or before today, or the values of that row. So the schedule of an accrual row never changes, and no day is charged at a rate written on that day or later (roadmap P9). R5 and R6 exist to hold this. |
| R8 | **Routes.** `/fees/advisory-schedules`: list (optional `currency`; sorted by `currency`, then `effectiveFrom`), get, create, update, delete. The item has `inEffect` and `rowVersion`. No `Idempotency-Key` (configuration, not a ledger write). `{id}` routes take a GUID only, so `preview` is never read as an id. A SystemAdmin who names a disabled tenant on create gets 400 `disabled` / `target=tenant`, as for a trade fee schedule. |
| R9 | **Two kinds of schedule.** An advisory fee schedule is never read for a trade, and a trade fee schedule is never read for an accrual. They share `FeeBands` and the `/fees` namespace, not a table. `fee_schedule_in_effect` stays the trade fee schedule's code. |

### 4.3 Preview

A read-only route that works out the fee for a schedule that is not saved, so a form can show it without repeating R14 in TypeScript. The pattern of trade-fees R30–R33.

| ID | Rule |
| --- | --- |
| R10 | `POST /fees/advisory-schedules/preview`, policy `fees.read`. Customer → 403. Current tenant disabled → 403. The body has no `tenantId` for any caller (400 if present): the route reads no tenant data. No `Idempotency-Key`. 200 on success. |
| R11 | Body: `currency` and `bands` with the R2 shape and the same `errors` field names, plus `values`: 1 to 5 account values, each `> 0` with at most 4 decimals (else 400 `errors.Values`). `effectiveFrom` is not part of the body. |
| R12 | For each value the response uses the same Domain calculation as an accrual (`AdvisoryFeeSchedule`), not a second implementation. Per value: `value`, `bands` (only bands whose `from` is below the value: `from`, `ratePercent`, `slice` = the part of the value inside the band, `fee` = `ratePercent / 100 × slice`, a fee of a year), `annualFee` (the sum of the band fees, exact), `effectiveRatePercent` (4 decimals, R16) and `dailyAccrual` (8 decimals, R14). The route writes nothing, reads no schedule row and no Account, and does not look at the cut-off date. Its result is not a quote: a real day accrues on its own stored total. |

### 4.4 Daily accrual

| ID | Rule |
| --- | --- |
| R13 | **The base** (roadmap D1, P1). The base of an Account for day `d` is `total` of its stored valuation of `d` (valuation-run R8): the cash and the value of the holdings at the end of the UTC day, in the Account's currency, as stored. Reserved cash counts. Nothing is taken off: not an amount accrued and not yet collected, not interest accrued and not posted (which is in no valuation, valuation-roadmap Q8). The accrual never reads `GET /accounts/{id}/valuation`, a price, a rate or a ledger leg. A day with no stored valuation is not accrued yet: the accrual waits for it (valuation-run R25). A day may also have no stored valuation because the Account holds units of a managed fund whose unit price of that day is held; the accrual waits as for any missing day, and accrues the day once a TenantAdmin settled the price and the next valuation run stored it ([fund-units.md](fund-units.md) R36; accepted 2026-12-25, landed 2026-12-26). A unit of the firm's own fund stays in the base, although its price already bears the management fee of the fund ([fund-charges.md](fund-charges.md) R34; accepted 2026-12-26, landed 2026-12-26). |
| R14 | **Accrual.** For day `d` with an applicable schedule (R4): `accrual = Round(bands.Apply(total) / 365, 8, AwayFromZero)`, where `bands.Apply` is the sum over bands of `ratePercent / 100 × (the part of the total inside the band)` (trade-fees R8). The divisor is 365 for every currency and every year (Actual/365 Fixed), as interest-run R17. When the accrual is `0` (a total of 0, no schedule, a zero rate) no row is stored. |
| R15 | **An incomplete day** (roadmap Q2). A stored valuation with `complete` `false` is accrued on its `total` as it is stored, and the row is marked `complete` `false`. The total leaves out every line that is not `Valued` (account-valuation R16), and bands never give less for a higher value, so the accrual of an incomplete day is never above what the complete day would have accrued. It is not worked out again when the price or the rate arrives: the stored valuation does not change (valuation-run R10), and neither does the row. |
| R16 | **Accrual row.** One row per Account and day: the day, the stored valuation it read, that valuation's `total` (`value`) and `complete`, the schedule used, the effective annual rate (`bands.Apply(total) / total × 100`, 4 decimals), the amount (8 decimals), the run that stored it and the time. At most one per `(Account, day)`. It is written once. No figure of it is ever changed, and it is never deleted: not when a price arrives late, not when an adjustment or a Reversal is booked, not when the Account is closed. A later slice may add to a row what collected it (R32). Since [advisory-fee-collection.md](advisory-fee-collection.md) (accepted 2026-12-02) a row gains, once, the advisory fee charge that billed it; no figure of the row changes (advisory-fee-collection R4, R5). The rows are also read across a Tenant, each on the day it is the fee of: the `accrued` figure of fee income ([fee-income-report.md](fee-income-report.md) R4, R5; accepted 2026-12-10, landed 2026-12-10). |
| R17 | **Accrue through a day.** Each Custodial account of a Customer has `advisoryFeeAccruedThrough`: the last day the accrual was worked out for, `null` before the first time. On a fund account it stays `null`: nothing accrues a fund account ([managed-funds.md](managed-funds.md) R15, R35; accepted and landed 2026-12-25). To accrue an Account through day `D`, the platform locks the Account row as every posting does (posting R22) and, in one database transaction, takes `last` = the earlier of `D` and the Account's `valuedThrough`, and `first` = the latest of: the day after `advisoryFeeAccruedThrough`; the day after the UTC date on which its latest account closure completed (R19); the Account's first day (valuation-run R3); and the earliest `effectiveFrom` of the Tenant's schedules in the Account's currency. A date that does not exist does not count; with no schedule in the currency there is nothing to accrue. When `first` is after `last`, or `valuedThrough` is `null`, nothing is written and the date stays. Otherwise it stores the row of every day from `first` to `last` that accrues above 0 (R14) and sets `advisoryFeeAccruedThrough` to `last`. So each `(Account, day)` is accrued exactly once, whoever asks and however often, and `advisoryFeeAccruedThrough` is never after `valuedThrough`. The request of an account closure accrues the Account this way through the last final day, so through its `valuedThrough` ([advisory-fee-at-closure.md](advisory-fee-at-closure.md) R3). |
| R18 | **Which accounts.** Every Custodial account of a Customer of the Tenant that is Open and not closing (account-closure R11). A fund account is never accrued, whatever it holds: it is a Custodial account of no Customer ([managed-funds.md](managed-funds.md) R35; accepted and landed 2026-12-25). A disabled Tenant and a Disabled Customer do not stop it: the assets are held by the firm whoever may sign in (interest-run R20). A closing account is skipped and its date stays: when its closure is cancelled, the next run accrues the days in between; when it completes, the Account is Closed. A Closed account is skipped. An External account is never accrued, also not for its stored closed days (roadmap P2). |
| R19 | **A completed closure ends the days before it** (roadmap Q6). No day up to and including the UTC date on which an account closure completed is accrued after that closure completed. A reopened account is accrued again from the day after. The days it was Closed are stored as empty days (valuation-run R3) and would accrue nothing; the days it was closing are not charged either. Rows written before the closure was requested stay as they are. In this slice a closure collects nothing; what it collects is [advisory-fee-at-closure.md](advisory-fee-at-closure.md) (roadmap AF3): the days through `valuedThrough` at the request, and none of the days after it (its R12). |
| R20 | **A failure.** A failure while an Account is accrued (any exception; a missing stored valuation of a day between `first` and `last` is one) rolls that Account back and is logged with the account PublicId. The run goes on with the next Account. The next run starts the Account where its `advisoryFeeAccruedThrough` stands. |

### 4.5 An advisory fee run

| ID | Rule |
| --- | --- |
| R21 | **A run.** One execution for one Tenant and one through date `D`. For each Account of R18, in `Id` order, each in its own database transaction under the Account lock, it accrues the Account through `D` (R17). The run is stored: Tenant, through date, trigger (`Scheduled`, `Manual`), the person (none for `Scheduled`), start and end time, and four counts: `accountsProcessed` (the accounts that had at least one day from `first` to `last`, a failed one included), `accountsFailed`, `daysAccrued` (rows stored) and `daysIncomplete` (of those, the ones with `complete` `false`). A stored run never changes after it ends. It reads local tables only and calls no outside party. Each accrual row names the run that stored it. Roadmap AF2 adds the posting to the same run. Advisory-fee-collection R23 adds two steps for each Account, in the same database transaction under the same lock: bill, then collect. The stored run gains `chargesCreated` and `collectionsPosted`. Advisory-fee-at-closure R6 adds the trigger `AccountClosure`: the fee step of one account closure, for that Account and the requester. |
| R22 | **Daily job.** `worker` registers the recurring job `advisory-fee-run` on a new queue `advisory-fee`, daily at 13:30 UTC (cron `30 13 * * *`), after `valuation-run` at 13:00. It starts one run with trigger `Scheduled` and `D` = the last final day (`ValuationRules.LastFinalDay`, valuation-run R4) for every Tenant that has at least one advisory fee schedule, in `Id` order, a disabled Tenant included. A failure of one Tenant's run is logged and does not stop the others; a job in which any run failed, or any account failed, is reported to Hangfire as failed after every Tenant was tried. No automatic Hangfire retries: R17 makes the next day's run the retry. The order of the two jobs is not relied on: an Account whose valuation of `D` is not stored yet is accrued through its `valuedThrough`, and the next run takes up the rest. |
| R23 | **Manual run** (as valuation-run R15). `POST /fees/advisory-runs` with `{ tenantId, throughDate }` (`advisory-fee-runs.start`) runs R21 at once on `webapi` with trigger `Manual` and the caller as the person, and answers 201 `{ id }` with `Location` on the item route. `tenantId` missing → 400 `errors.TenantId`; an unknown tenant → 404; a disabled one is allowed. `throughDate` missing or not a date → 400 `errors.ThroughDate`; after the last final day → 400 `errors.ThroughDate` (`An advisory fee can be accrued only for a day whose valuation can be stored.`). There is no option that allows a later date, in any environment. A Tenant with no schedule gets a run with zero counts. No `Idempotency-Key`: a repeat finds every Account accrued and stores a run with zero counts. A manual run and the daily job may meet on the same Tenant; the Account lock and R17 keep each day from being accrued twice. |
| R24 | **Open days.** [outside-date-booking](outside-date-booking.md) R6 gains `advisoryFeeAccruedThrough` among the dates whose latest gives the first open day, as its R8 asks. The date is never after `valuedThrough` (R17), which R6 already counts, so no open day changes. It is in R6 so that the rule does not depend on that, as `valuedThrough` is (outside-date-booking R27). A flow reads it from the locked Account row with the others (outside-date-booking R9). |

### 4.6 Reads

| ID | Rule |
| --- | --- |
| R25 | **Account item.** Gains `accruedAdvisoryFee` (the sum of the Account's accrual rows that no posting has collected, 8 decimals; in this slice every row) and `advisoryFeeAccruedThrough` (a date or `null`). On an External account `0` and `null`. Every caller who can read the Account sees them. They follow two days behind the clock, as `valuedThrough` does. Since advisory-fee-collection R26, `accruedAdvisoryFee` is the sum of the rows that have no charge and may still be billed (advisory-fee-collection R6), and the item also has `unpaidAdvisoryFee`. |
| R26 | **Accrual rows.** `GET /accounts/{accountId}/advisory-fee-accruals` → list envelope, newest day first. Optional filters: `from` and `to` (days, inclusive, as `yyyy-MM-dd`; not a date → 400 `errors.From` / `errors.To`; `from` after `to` → 400 `errors.From`) and `complete` (`true` / `false`). Item: `{ date, value, complete, ratePercent, scheduleId, amount }`. `page` default 1, `pageSize` default 20, at most 100. An External account, and an Account never accrued → an empty page. Advisory-fee-collection R28: the item gains `chargeId`, with the filters `billed` and `chargeId`. Advisory-fee-at-closure R16: the item gains `billable`. |
| R27 | **The rates of an account** (roadmap Q8). `GET /accounts/{accountId}/advisory-fee-schedule` → `{ currency, current, upcoming }`. `currency` is the Account's. `current` is the schedule that applies today (UTC) to the Account (R4), or `null`. `upcoming` is the pending rows of the Account's currency, by `effectiveFrom` ascending. Each is `{ id, effectiveFrom, bands }`, with no `rowVersion` and no `inEffect`. An External account answers `current` `null` and `upcoming` empty: it pays no advisory fee. A Closed account answers as an Open one. This is the read by which a Customer sees the rates; a Customer has no `fees.read`. |
| R28 | **Runs.** `GET /fees/advisory-runs` (`advisory-fee-runs.read`) → list envelope, newest start first. A TenantAdmin reads the current Tenant's runs; a SystemAdmin must send `tenantId` (missing → 400, unknown → 404). Optional filters: `trigger` (one or more names, comma-separated; unknown → 400 `errors.Trigger`), `from` and `to` on the through date. `GET /fees/advisory-runs/{id}` → the item: `{ id, throughDate, trigger, ranBy, startedAt, completedAt, accountsProcessed, accountsFailed, daysAccrued, daysIncomplete, totals }`; `ranBy` is `{ id, name }` or `null`. `totals` is one entry per currency, `{ currency, daysAccrued, amount }`, summed on read from the rows the run stored; a list item carries it too. `{id}` takes a GUID only. An Adviser → 403. Advisory-fee-collection R30: the item gains `billingDate`, `chargesCreated` and `collectionsPosted`, and each entry of `totals` gains `chargedAmount` and `collectedAmount`. Advisory-fee-at-closure R15: `trigger` may be `AccountClosure`, also in the filter, and the item gains `accountId`. |
| R29 | **Reads only.** R25–R28 and the schedule reads write nothing, take no lock and take no `Idempotency-Key`. |
| R30 | **Every caller sees every field.** Whoever may read the Account sees every field of R25–R27, the Customer included. `scheduleId` on an accrual row is a PublicId; a Customer cannot open it under `/fees` (403) and reads the bands through R27. |

### 4.7 What the rows mean for later steps

| ID | Rule |
| --- | --- |
| R31 | **Nothing is posted.** This slice writes no Transaction, cash leg or fee detail, adds no fee kind, `TransactionType` or source kind, and changes no check of available cash. An accrued amount is not in the cash balance, in a valuation, in net worth, in funds under management or in any report. It becomes money owed only when a later slice posts it (roadmap AF2). [advisory-fee-collection.md](advisory-fee-collection.md) (accepted 2026-12-02) posts the fee: one charge per Account for the complete months, collected as Transactions of type `Fee`, with the part it cannot collect taken off available cash. |
| R32 | **What the fee run may rely on.** The rows are the record of what each day earned: a later slice sums them and never works a day out again. It may add to a row the Transaction that collected it, as interest-run R22 stamps an accrual; it changes no figure of a row. `accruedAdvisoryFee` then counts only the rows not yet collected (R25). Advisory-fee-collection stamps a row with its advisory fee charge, not with a Transaction: a charge may be collected in parts, or not at all (advisory-fee-collection R4, §11 point 2). |

Policies: the two of R1 (new); `fees.read`, `fees.manage` and `accounts.read` (existing). Grants: as R1.

---

## 5. Domain

| Type | Kind | Change |
| --- | --- | --- |
| `AdvisoryFeeSchedule` | Aggregate (new) | Tenant, currency (immutable), `EffectiveFrom`, `FeeBands`. `AccrualFor(total)` implements R14 and returns the amount and the effective rate; `Preview(value)` returns the band slices, the fee of a year, the effective rate and the daily accrual (R12). `IsInEffect(today)` (R5). Update and delete take today and refuse a row in effect (R6) |
| `AdvisoryFeeBand` | Entity (new) | One `(From, RatePercent)` row of a schedule, as `InterestRateBand` |
| `FeeBands` | Value object (existing) | Reused unchanged for the bands of R2 (trade-fees §5 wrote it for this) |
| `AdvisoryFeeAccrual` | Entity (new) | `TenantId`, `AccountId`, `Date`, `StoredValuationId`, `Value`, `Complete`, `AdvisoryFeeScheduleId`, `EffectiveRatePercent`, `Amount`, `AdvisoryFeeRunId`, `AccruedAt`. `From(account, storedValuation, schedule, run, at)` is the only way to build one, and returns none when the amount is 0; no method changes one (R16). `long` id, no audit columns, like `InterestAccrual` |
| `AdvisoryFeeRun` | Aggregate (new) | `TenantId`, `PublicId`, `ThroughDate`, `Trigger`, `RanByUserId?`, `StartedAt`, `CompletedAt?`, `AccountsProcessed`, `AccountsFailed`, `DaysAccrued`, `DaysIncomplete`. `Start(...)`, `Complete(counts, at)` once |
| `AdvisoryFeeRunTrigger` | Enum (new) | `Scheduled = 0`, `Manual = 1`; `AccountClosure = 2` added by [advisory-fee-at-closure.md](advisory-fee-at-closure.md) |
| `Account` | Aggregate (existing) | `AdvisoryFeeAccruedThrough` (`DateOnly?`); `MarkAdvisoryFeeAccrued(through)`: only forward, only on a Custodial account, never after `ValuedThrough` (R17) |
| `OpenDays` | Static (existing) | `First` takes `AdvisoryFeeAccruedThrough` among the dates whose latest gives the first open day (R24) |
| `StoredValuation`, `ValuationRules` | Existing | No change. `ValuationRules.LastFinalDay` is read as it is |

```text
schedule of a day (R4)
  the Tenant's row for the Account's currency with the latest EffectiveFrom <= d       none -> the day accrues nothing

one account, run through D  (D <= LastFinalDay(today)), one database transaction under the Account lock   (R17)
  last  = min(D, ValuedThrough)
  first = max(AdvisoryFeeAccruedThrough + 1,
              day of the latest completed closure + 1,                                   (R19)
              the Account's first day,
              the earliest EffectiveFrom of the Tenant's schedules in the currency)
  first > last, or no schedule, or ValuedThrough null -> nothing; the date stays
  for d = first .. last:
      v       = the stored valuation of d                                              (R13; missing -> failure, R20)
      accrual = Round(schedule(d).Bands.Apply(v.Total) / 365, 8)                       (R14)
      accrual > 0 -> row: d, v, v.Total, v.Complete, schedule(d), rate, accrual, run   (R15, R16)
  AdvisoryFeeAccruedThrough = last
```

Invariants:

- An `(Account, day)` has at most one accrual row. Held by R17 and a unique index.
- A row's day is never after the Account's `AdvisoryFeeAccruedThrough`, and that date is never after `ValuedThrough`. Held by `MarkAdvisoryFeeAccrued`, R17 and a CHECK.
- A row's `Value` and `Complete` equal `Total` and `Complete` of the stored valuation it names, which is the stored valuation of the same Account and day. Held by `AdvisoryFeeAccrual.From`.
- A row's schedule is the Tenant's row for the Account's currency with the latest `EffectiveFrom` on or before the row's day. It stays so: no schedule write reaches a day on or before today (R7).
- A row's `Amount` is above 0 and equals R14 on its `Value` and its schedule. An accrual row is never changed. Held by the entity (no setter after `From`) and by the absence of any update path.
- An advisory fee schedule row in effect never changes (R7).
- An External account has no `AdvisoryFeeAccruedThrough` and no accrual row. Held by `MarkAdvisoryFeeAccrued`, R18 and a CHECK.

Domain events: none. An accrual is not posted, and nothing listens to it in this slice.

[domain-model.md](../domain-model.md) §8.5 (`AdvisoryFeeAccruedThrough`) and §8.29 (the schedule, the accrual and the run) were updated when this spec was accepted.

---

## 6. Database

Forward only. Do not add EF migrations.

### 6.1 Script `0070_advisory_fee_accruals.sql`

| Table | Change | Index / FK |
| --- | --- | --- |
| `AdvisoryFeeSchedules` | Add: `Id`, `PublicId`, `TenantId`, `Currency char(3)`, `EffectiveFrom date`, audit columns, `RowVersion` | UQ `PublicId`; UQ `(TenantId, Currency, EffectiveFrom)`; UQ `(TenantId, Id)`; FK `Tenants`, `Currencies` |
| `AdvisoryFeeBands` | Add: `Id`, `TenantId`, `AdvisoryFeeScheduleId`, `FromAmount decimal(18,4)`, `RatePercent decimal(7,4)` | UQ `(AdvisoryFeeScheduleId, FromAmount)`; FK `(TenantId, AdvisoryFeeScheduleId)` → schedule; CHECK from `≥ 0`; CHECK rate 0–100 |
| `Accounts` | Add `AdvisoryFeeAccruedThrough date NULL`; CHECK `AdvisoryFeeAccruedThrough IS NULL OR (CustodyMode = 1 AND ValuedThrough IS NOT NULL AND AdvisoryFeeAccruedThrough <= ValuedThrough)` | none |
| `AdvisoryFeeRuns` | Add (columns below) | PK `Id`. UQ `PublicId`. UQ `(TenantId, Id)`. FK `TenantId` → `Tenants`, `RanByUserId` → `Users (Id)` (a SystemAdmin has no tenant, so no composite key), RESTRICT. Index `(TenantId, StartedAt DESC)` |
| `AdvisoryFeeAccruals` | Add (columns below) | PK `Id`. UQ `(AccountId, AccrualDate)`. FK `(TenantId, AccountId)` → `Accounts`, `(TenantId, StoredValuationId)` → `StoredValuations (TenantId, Id)`, `(TenantId, AdvisoryFeeScheduleId)` → `AdvisoryFeeSchedules (TenantId, Id)`, `(TenantId, AdvisoryFeeRunId)` → `AdvisoryFeeRuns (TenantId, Id)`, all RESTRICT. Index `(AdvisoryFeeRunId)` for the totals of R28 |

`AdvisoryFeeRuns`:

| Column | Type | Null | Notes |
| --- | --- | --- | --- |
| Id | int identity | no | |
| PublicId | uniqueidentifier | no | |
| TenantId | int | no | Tenant query filter |
| ThroughDate | date | no | |
| Trigger | int | no | CHECK 0–1 |
| RanByUserId | int | yes | Null iff `Trigger = 0` (CHECK) |
| StartedAt | datetimeoffset | no | Platform time |
| CompletedAt | datetimeoffset | yes | Null while the run is going or after a crash |
| AccountsProcessed, AccountsFailed, DaysAccrued, DaysIncomplete | int | no | `0` until the run ends; CHECK `≥ 0`; CHECK `DaysIncomplete ≤ DaysAccrued` |
| Created, CreatedBy, LastModified, LastModifiedBy | audit | | |

`AdvisoryFeeAccruals`:

| Column | Type | Null | Notes |
| --- | --- | --- | --- |
| Id | bigint identity | no | |
| TenantId | int | no | Tenant query filter |
| AccountId | int | no | A Custodial account (checked in Domain and Application) |
| AccrualDate | date | no | A UTC day |
| StoredValuationId | bigint | no | The stored valuation of the Account and day (R13) |
| Value | decimal(18,4) | no | Its `Total`; CHECK `> 0` |
| Complete | bit | no | Its `Complete` (R15) |
| AdvisoryFeeScheduleId | int | no | The schedule used (R4) |
| EffectiveRatePercent | decimal(7,4) | no | R16 |
| Amount | decimal(18,8) | no | CHECK `> 0` |
| AdvisoryFeeRunId | int | no | The run that stored it |
| AccruedAt | datetimeoffset | no | Platform time |

No back-fill: no account was accrued before this slice, `AdvisoryFeeAccruedThrough` starts `null` everywhere, and no schedule exists. A schedule cannot start before the day after it is written (R6), so the first run after the deploy has no past to work through.

No new index on the ledger tables or on `StoredValuations`: a run reads the stored valuations of one Account for a range of days through `UQ (AccountId, ValuationDate)`.

Size: at most one `AdvisoryFeeAccruals` row per Custodial account and day, about 365 a year per account, and one `AdvisoryFeeRuns` row per Tenant with a schedule and day.

[database-design.md](../database-design.md) was updated when this spec was accepted.

---

## 7. Application use cases

| Kind | Name | Change |
| --- | --- | --- |
| Command | `CreateAdvisoryFeeSchedule`, `UpdateAdvisoryFeeSchedule`, `DeleteAdvisoryFeeSchedule` (new) | R1–R3, R5, R6 |
| Query | `GetAdvisoryFeeSchedules`, `GetAdvisoryFeeSchedule` (new) | R1, R8 |
| Query | `PreviewAdvisoryFee` (new) | R10–R12 |
| Service | `AccountAdvisoryFee` (new) | `AccrueThroughAsync(account, throughDate, run)` under the Account lock: R13–R19. It returns what it did for the account (whether it had a day to accrue, the rows stored, how many were incomplete, the error it stopped at) instead of throwing, as `StoreAccountValuations` does. The one place an accrual is stored. Behind `IAccountAdvisoryFee` |
| Service | `RunAdvisoryFees` (new) | `RunAsync(tenantId, throughDate, trigger, ranBy)`: R18, R20, R21. Used by the job and the command. It reads past the tenant query filter and names the Tenant itself, as `RunValuations` does, and refuses a through date after the last final day itself |
| Job | `AdvisoryFeeRunJob` (new, Infrastructure) | R22 |
| Command | `StartAdvisoryFeeRun` (new) | `advisory-fee-runs.start`; R23 |
| Query | `GetAdvisoryFeeRuns`, `GetAdvisoryFeeRunById` (new) | R28 |
| Query | `GetAdvisoryFeeAccruals` (new) | R1, R26, R30: finds the Account as `GetStoredValuations` does |
| Query | `GetAccountAdvisoryFeeSchedule` (new) | R1, R27 |
| Query | `GetAccounts`, `GetAccountById` (existing) | Map `accruedAdvisoryFee`, `advisoryFeeAccruedThrough` (R25) |
| Service | `FlowBookedAt` (existing) | Passes `Account.AdvisoryFeeAccruedThrough` to `OpenDays.First` with the other dates of outside-date-booking R6 (R24) |

Where each rule lives:

| Rule | Where |
| --- | --- |
| Band shape, the accrual amount, the effective rate (R2, R14, R16) | `AdvisoryFeeSchedule`, `FeeBands`; band errors from the checks the trade fee schedule uses (`TradeFeeScheduleRules.CheckBands`) |
| Cut-off date (R5, R6) | Application, from the platform's clock alone |
| The days of an account (R17, R19) | `AccountAdvisoryFee`, from `Accounts.ValuedThrough`, `Accounts.AdvisoryFeeAccruedThrough`, `Accounts.Created`, `AccountClosures.CompletedAt` and the Tenant's schedules |
| Accrue once (R17) | `AccountAdvisoryFee` under the Account lock; `Account.MarkAdvisoryFeeAccrued`; the unique index is the backstop |
| What a row holds (R16) | `AdvisoryFeeAccrual.From` |
| The last final day (R22, R23) | `ValuationRules.LastFinalDay`, with the platform's clock in the job and in the validator of `StartAdvisoryFeeRun` |
| Scope and the 404 (R1) | The Account lookup `GetStoredValuations` already uses; the schedule lookup of the trade fee schedules |

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| GET | `/fees/advisory-schedules` | `fees.read` | 200 envelope | 400 / 401 / 403 / 404 |
| GET | `/fees/advisory-schedules/{id}` | `fees.read` | 200 item | 401 / 403 / 404 |
| POST | `/fees/advisory-schedules` | `fees.manage` | 201 `{ "id" }` | 400 / 401 / 403 / 404 |
| PUT | `/fees/advisory-schedules/{id}` | `fees.manage` | 204 | 400 / 401 / 403 / 404 / 409 |
| DELETE | `/fees/advisory-schedules/{id}` | `fees.manage` | 204 | 401 / 403 / 404 / 409 |
| POST | `/fees/advisory-schedules/preview` | `fees.read` | 200 preview | 400 / 401 / 403 |
| GET | `/fees/advisory-runs` | `advisory-fee-runs.read` | 200 envelope | 400 / 401 / 403 / 404 |
| GET | `/fees/advisory-runs/{id}` | `advisory-fee-runs.read` | 200 item | 401 / 403 / 404 |
| POST | `/fees/advisory-runs` | `advisory-fee-runs.start` | 201 `{ "id" }` | 400 / 401 / 403 / 404 |
| GET | `/accounts/{accountId}/advisory-fee-accruals` | `accounts.read` | 200 envelope | 400 / 401 / 403 / 404 |
| GET | `/accounts/{accountId}/advisory-fee-schedule` | `accounts.read` | 200 item | 401 / 403 / 404 |
| GET | `/accounts`, `/accounts/{id}` | unchanged | item has `accruedAdvisoryFee`, `advisoryFeeAccruedThrough` | — |

List envelope: `{ items, page, pageSize, totalCount }`; page default 1, pageSize default 20, max 100. `{id}` routes under `/fees/…` take a GUID only.

### 8.1 Bodies

Schedule create (a SystemAdmin adds `tenantId`). Update: the same without `currency`, plus `rowVersion`.

```json
{
  "currency": "NZD",
  "effectiveFrom": "2027-02-08",
  "bands": [
    { "from": 0, "ratePercent": 0.9 },
    { "from": 500000.00, "ratePercent": 0.7 },
    { "from": 1000000.00, "ratePercent": 0.5 }
  ]
}
```

Schedule item (S2 of §1.1, read on 3 February):

```json
{
  "id": "<schedule publicId>",
  "currency": "NZD",
  "effectiveFrom": "2027-02-08",
  "bands": [
    { "from": 0, "ratePercent": 0.9 },
    { "from": 500000.00, "ratePercent": 0.7 },
    { "from": 1000000.00, "ratePercent": 0.5 }
  ],
  "inEffect": false,
  "rowVersion": "<base64>"
}
```

Preview, `POST /fees/advisory-schedules/preview`:

```json
{
  "currency": "NZD",
  "bands": [
    { "from": 0, "ratePercent": 0.9 },
    { "from": 500000.00, "ratePercent": 0.7 },
    { "from": 1000000.00, "ratePercent": 0.5 }
  ],
  "values": [250000.00, 800000.00]
}
```

```json
{
  "currency": "NZD",
  "items": [
    {
      "value": 250000.00,
      "bands": [{ "from": 0, "ratePercent": 0.9, "slice": 250000.00, "fee": 2250.00 }],
      "annualFee": 2250.00,
      "effectiveRatePercent": 0.9000,
      "dailyAccrual": 6.16438356
    },
    {
      "value": 800000.00,
      "bands": [
        { "from": 0, "ratePercent": 0.9, "slice": 500000.00, "fee": 4500.00 },
        { "from": 500000.00, "ratePercent": 0.7, "slice": 300000.00, "fee": 2100.00 }
      ],
      "annualFee": 6600.00,
      "effectiveRatePercent": 0.8250,
      "dailyAccrual": 18.08219178
    }
  ]
}
```

Start a run: `{ "tenantId": "<tenant publicId>", "throughDate": "2027-01-27" }`.

Run item (the run of Friday 22 January in §1.1, for a Tenant with that one account):

```json
{
  "id": "<run publicId>",
  "throughDate": "2027-01-20",
  "trigger": "Scheduled",
  "ranBy": null,
  "startedAt": "2027-01-22T13:30:01Z",
  "completedAt": "2027-01-22T13:30:02Z",
  "accountsProcessed": 1,
  "accountsFailed": 0,
  "daysAccrued": 2,
  "daysIncomplete": 0,
  "totals": [
    { "currency": "NZD", "daysAccrued": 2, "amount": 31.50684932 }
  ]
}
```

`GET /accounts/{accountId}/advisory-fee-accruals?from=2027-02-09&to=2027-02-12` (§1.1):

```json
{
  "items": [
    { "date": "2027-02-12", "value": 1068800.00, "complete": true, "ratePercent": 0.7807, "scheduleId": "<S2 publicId>", "amount": 22.86027397 },
    { "date": "2027-02-11", "value": 648800.00, "complete": false, "ratePercent": 0.8541, "scheduleId": "<S2 publicId>", "amount": 15.18246575 },
    { "date": "2027-02-10", "value": 648800.00, "complete": false, "ratePercent": 0.8541, "scheduleId": "<S2 publicId>", "amount": 15.18246575 },
    { "date": "2027-02-09", "value": 1062400.00, "complete": true, "ratePercent": 0.7824, "scheduleId": "<S2 publicId>", "amount": 22.77260274 }
  ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 4
}
```

`GET /accounts/{accountId}/advisory-fee-schedule`, read on Friday 5 February (§1.1):

```json
{
  "currency": "NZD",
  "current": {
    "id": "<S1 publicId>",
    "effectiveFrom": "2027-01-18",
    "bands": [
      { "from": 0, "ratePercent": 1 },
      { "from": 500000.00, "ratePercent": 0.75 }
    ]
  },
  "upcoming": [
    {
      "id": "<S2 publicId>",
      "effectiveFrom": "2027-02-08",
      "bands": [
        { "from": 0, "ratePercent": 0.9 },
        { "from": 500000.00, "ratePercent": 0.7 },
        { "from": 1000000.00, "ratePercent": 0.5 }
      ]
    }
  ]
}
```

Account item (other fields unchanged), after the run of Tuesday 2 February: `"accruedAdvisoryFee": 221.49315070, "advisoryFeeAccruedThrough": "2027-01-31"`.

`date`, `effectiveFrom`, `throughDate` and `advisoryFeeAccruedThrough` are dates with no zone ([api-design.md](../api-design.md) §2).

### 8.2 Errors

All refusals are ordinary validation (400 with `errors`, no problem `code`) except where named.

| Case | Response |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| Caller without the permission of the route; a Customer on any `/fees` route; an Adviser on a schedule write or on `/fees/advisory-runs` | 403 |
| A schedule, run or Account of another Tenant, an Account of an unassigned Customer or of another Customer, or a missing id | 404 |
| `tenantId` from a TenantAdmin, Adviser or Customer; `tenantId` missing from a SystemAdmin on schedule create, schedule list or `/fees/advisory-runs`; `tenantId` in a preview body | 400 |
| Band shape (R2) | 400 `errors` (`Bands`, `Bands[i].From`, `Bands[i].RatePercent`) |
| `effectiveFrom` not after today, or a duplicate | 400 `errors.EffectiveFrom` |
| `currency` in an update body | 400 `errors.Currency` |
| Update or delete of a schedule in effect | 409 `advisory_fee_schedule_in_effect` |
| Stale `rowVersion` on a schedule | 409 `stale_row_version` |
| Preview `values` empty, more than 5, not above 0 or with more than 4 decimals | 400 `errors.Values` |
| `throughDate` missing, not a date, or after the last final day | 400 `errors.ThroughDate` |
| `from` or `to` not a date; `from` after `to` | 400 `errors.From` / `errors.To` |
| Unknown `trigger` filter | 400 `errors.Trigger` |

New problem code, for the registry in [api-design.md](../api-design.md) §4.2:

| `code` | Status | Meaning | Extra fields |
| --- | --- | --- | --- |
| `advisory_fee_schedule_in_effect` | 409 | The advisory fee schedule row has reached its first day, so it cannot be updated or deleted. Add a new row from a later date instead. | — |

Cross-tenant or wrong-collection id → **404**, not 403. Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these rules.

---

## 9. UI

None in this slice. The pages are roadmap AF4, one page contract per portal. Adviser Portal: [adviser-portal-advisory-fees.md](../adviser-portal/adviser-portal-advisory-fees.md) (accepted 2026-12-02): the Advisory fees tab of the Fees page with the schedules and the preview, the rates and the accrued amount on the account page, the daily amounts of an account, and the advisory fee runs for a TenantAdmin. Customer Portal: [customer-portal-advisory-fees.md](../customer-portal/customer-portal-advisory-fees.md) (accepted 2026-12-02): the rates now and later and the fee so far on the account page, read through `GET /accounts/{accountId}/advisory-fee-schedule` (R27). Back Office: [back-office-advisory-fees.md](../backoffice/back-office-advisory-fees.md) (accepted 2026-12-02): an "Advisory fee runs" section on the tenant configuration page, where a SystemAdmin reads the runs and starts one through a date (R23).

`bff-adviser-portal` already proxies the prefixes `/fees` and `/accounts` ([bff-adviser-portal.md](bff-adviser-portal.md) §8.3), and `bff-customer-portal` the prefix `/accounts`, so every route of §8 but the POST of a run can be reached by a signed-in user who holds its permission. No BFF changes. A SystemAdmin starts a run in the Back Office section.

### 9.1 Seeds and hosting

- `TestSeed` (Development / TestAppHost only): one advisory fee schedule for NZD and one for USD in the demo tenant, both with `EffectiveFrom` 2026-01-01, written as rows (not through the command, which refuses a past date) and only where no row of that Tenant, currency and date exists. NZD and USD: 1.00 % from 0, 0.75 % from 500,000. With the seeded history of valuation-run §9.1, the first run in Development accrues the demo Custodial account from 2026-01-19. No accrual, run or `advisoryFeeAccruedThrough` is seeded: the run makes them.
- `DevelopmentSmokeSeeder` and `webapi --seed-demo`: no change. A demo tenant outside Development has no schedule, so it is not accrued until a TenantAdmin sets one.
- AppHost and TestAppHost: no new setting. `worker` runs the new job on the new queue `advisory-fee`.
- VPS: no new secret, key, setting or container. No Tenant has a schedule after the deploy, so the job stores nothing until one is set.
- Simulator: no change.

---

## 10. Tests

Suggested layout; the tests are the executable form of §4.

| Project | Where | Assert |
| --- | --- | --- |
| Domain.UnitTests | Folder `AdvisoryFees/`: `AdvisoryFeeScheduleTests`, `AdvisoryFeeAccrualTests`, `AdvisoryFeeRunTests`, `AccountAdvisoryFeeAccruedThroughTests` | R2 shape; `AccrualFor` on every stretch of §1.1 (amount and rate) and on roadmap §4.1 (800,000.00 → 19.86301370); a total of 0 and a zero rate give no row; `Preview` on the two values of §8.1; `IsInEffect` on the day before, the day and the day after; `From` copies `Total` and `Complete`; `MarkAdvisoryFeeAccrued` only forward, refuses an External account and a date after `ValuedThrough`; a run completes once |
| Domain.UnitTests | `Ledger/OpenDaysTests` | R24: `OpenDays.First` counts `advisoryFeeAccruedThrough` like the other dates |
| Application.FunctionalTests | Folder `AdvisoryFees/`: `AdvisoryFeeScheduleTests` | R1–R9: create, list, get, update, delete; `effectiveFrom` today → 400, tomorrow → 201; a pending row updated and deleted; a row in effect → 409 `advisory_fee_schedule_in_effect`; duplicate → 400; stale `rowVersion` → 409; an Adviser reads and cannot write; a Customer → 403; SystemAdmin with and without `tenantId`; the two-tenant 404 |
| Application.FunctionalTests | `AdvisoryFees/AdvisoryFeePreviewTests` | R10–R12: the response of §8.1; `tenantId` → 400; `values` errors; nothing written |
| Application.FunctionalTests | `AdvisoryFees/AdvisoryFeeRunTests` | §1.1 as a sequence of runs on a Custodial account with a moved clock and stored valuations: no schedule yet, the first day, catch-up, never ahead of `valuedThrough`, the schedule change, the incomplete days, a later price that changes nothing, a repeat with zero counts, the 33 rows and both sums (R13–R17, R21); R18 (a closing account is skipped and caught up after a cancel; a Closed and an External account are skipped; a Disabled Customer is accrued); R19 (a reopened account starts the day after its closure completed); R20 (a failure on one account, the others go on, the next run takes it up) |
| Application.FunctionalTests | `AdvisoryFees/StartAdvisoryFeeRunTests`, `GetAdvisoryFeeRunsTests` | R23, R28: 201 and the counts; `throughDate` after the last final day → 400; unknown tenant → 404; a TenantAdmin, Adviser or Customer → 403 on the POST; filters, paging, `totals`; an Adviser → 403 on the reads; a TenantAdmin and another Tenant's run → 404 |
| Application.FunctionalTests | `AdvisoryFees/GetAdvisoryFeeAccrualsTests`, `GetAccountAdvisoryFeeScheduleTests` | R25–R27, R30: the rows and filters of §8.1; `current` and `upcoming` before, on and after a first day; an External account; the two account fields; a Customer reads own and sees every field; an Adviser and an unassigned Customer's Account → 404; another Tenant's Account → 404 |
| Application.UnitTests | `RolePermissionsTests` | The two permissions |
| Infrastructure.IntegrationTests | `AppliedSchema/AdvisoryFeeAccrualsSchemaTests.cs`, `TenantCompositeKeysSchemaTests`, `AdvisoryFeeRunJobTests.cs`, `TestSeedAdvisoryFeeTests.cs` | The script: unique `(AccountId, AccrualDate)` and `(TenantId, Currency, EffectiveFrom)`, the CHECKs of §6.1 (the date only on a Custodial account and never after `ValuedThrough`), the tenant composite keys; the job registration (queue, cron, no retries), only Tenants with a schedule, one Tenant's failure not stopping the others; the seeded schedules are written once |

No Simulator.Tests: the simulator does not change. The run tests insert schedules from a past day and stored valuations in the database, since a caller cannot date a schedule in the past and a stored valuation is made by the valuation run.

---

## 11. Locked in this spec

No new ADR. The advisory fee run calls no outside party, so [ADR 0021](../adr/0021-outside-parties-behind-ports.md) applies only through rule 11 (the platform keeps the real clock; a date-driven job gets a manual trigger). [ADR 0020](../adr/0020-account-custody-mode.md) gives roadmap P2: only a Custodial account is charged.

| Item | Lock |
| --- | --- |
| Schedule | Tenant, per Account currency, marginal bands of annual rates, no minimum, no cap, effective-dated, in effect from its first day and never changed from then on |
| Base | `total` of the stored valuation of the Account and day, in the Account's currency, cash included; never a live read |
| Accrual | Per Custodial account and UTC day, Actual/365, 8 decimals, stored once with the valuation, the schedule and the rate it used; an incomplete day as stored, with its mark; never changed |
| Which accounts | Custodial, Open and not closing; nothing up to a completed closure afterwards |
| Marker | `Accounts.AdvisoryFeeAccruedThrough`, never after `ValuedThrough` |
| Run | Per Tenant and through date; daily at 13:30 UTC on queue `advisory-fee` through the last final day; a SystemAdmin trigger; stored |
| Reads | `/fees/advisory-schedules` with a preview; `/fees/advisory-runs`; under the Account the accruals and the rates (`accounts.read`); two fields on the account item |
| Posting | None. No Transaction, fee kind or change to available cash |
| Script | `0070_advisory_fee_accruals.sql` |
| Permissions | `advisory-fee-runs.read`, `advisory-fee-runs.start`; `fees.read` and `fees.manage` reused |
| Problem code | `advisory_fee_schedule_in_effect` |
| Events, ports, settings, `TransactionType`, source kinds | None added |

### Points confirmed

Each point was confirmed as recommended on 2026-12-01. The alternatives are kept for the record.

1. **Two specs: this one accrues, the next one collects** (roadmap Q7). Recommended: the accrual can be checked against §1.1 and land without touching an accepted spec's cash rule; the posting changes available cash in six accepted specs. The cost is a time in which accruals are stored and nothing collects them (point 17). Alternative: one spec for AF1 and AF2, as interest-run was.
2. **An incomplete day is accrued on its stored total, with a mark, and never worked out again** (R15; roadmap Q2). Recommended: the stored day never changes, so the fee is explained by the same figures for ever; the left-out holding can only lower the fee. The cost is the firm's: an account with a holding that stays unpriced pays too little every day (see "Found while writing"). Alternatives: skip an incomplete day (the Customer pays nothing for it, cash included); wait for the price (a suspended instrument holds up every later day); accrue on the last complete day's total.
3. **A closing account is not accrued, and no day up to a completed closure is accrued afterwards** (R18, R19; roadmap Q6). Recommended: it is what interest does for a closing account (account-closure R11), a cancelled closure loses no day, and a reopened account does not get a fee for the days its payout was on its way. The Customer gives up at most the fee of the last two days before the request and of the days the closure took. Alternatives: accrue a closing account like any other (rows that nothing can collect once the payout has emptied the account); let a reopened account catch up the days it was closing.
4. **A Customer reads the rates through the Account** (R27; roadmap Q8). Recommended: `accounts.read` already scopes a Customer to own accounts, so no permission is added and the trade fee schedules stay closed to a Customer; the answer is "what does this account pay", which stays right when fee plans per Customer come. Alternatives: grant a Customer `fees.read` (opens the trade fee schedules too); a new permission and a Customer view of `/fees/advisory-schedules`; show a Customer only the rate of each accrued day.
5. **The cut-off date is today, and a row starts at the earliest tomorrow** (R5–R7; roadmap P9). Recommended: an accrual lags two days, so "the later of today and the latest accrued-through date" of interest-run R12 is always today here; saying so keeps the rule honest. It also means no day is charged at a rate written afterwards. Alternative: a cut-off at the latest accrued-through date, which would let a TenantAdmin change the rate of yesterday before it is accrued.
6. **Actual/365 for every currency and year, 8 decimals, no row for a zero accrual** (R14). Recommended: the figures of interest-run R17, one day count for both accruals, and the roadmap's worked example. Alternatives: the days of the year (366 in a leap year); a row for every day, a zero one too.
7. **The row keeps the stored valuation it read and a copy of its total and its mark, and names its run** (R16). Recommended: the row explains itself in one read (roadmap §3), the reference proves where the figure came from, and the run gives the totals of R28 and roadmap P7. Alternative: the reference alone, with a join on every read.
8. **The run is stored from this slice, with counts and totals per currency, and takes a through date** (R21, R23, R28). Recommended: the job and the manual trigger exist now, so the run they start must be a record now (valuation-run R13); AF2 adds the posting to it. `throughDate` is the word of the valuation run, whose days it follows. Alternative: no run row until AF2, and `asOfDate` as the interest run.
9. **`fees.read` and `fees.manage` are reused with their grants; two new permissions for the runs** (R1). Recommended: the schedule is the sibling of the trade fee schedule under `/fees`, managed by the same people, and a SystemAdmin already manages a Tenant's trade fee schedules for support. The runs follow `valuation-runs.read` / `.start`. Alternatives: `advisory-fees.read` / `.manage` without the SystemAdmin, as `interest-rates.*`; `fees.read` for the runs, which would show them to an Adviser.
10. **A problem code of its own** (R6, §8.2). Recommended: `fee_schedule_in_effect` says "may already apply to a posted trade" in the registry, and a page branches on the code; interest-run added its own for the same reason. Alternative: reuse `fee_schedule_in_effect` with a wider meaning.
11. **The daily job runs at 13:30 UTC on its own queue, for every Tenant with a schedule** (R22). Recommended: half an hour after the valuation run, whose rows it reads; correctness does not depend on the order (R17), only how soon a day is accrued. Alternative: accrue inside the valuation run, in the transaction that stores the day, which ties a fee failure to a valuation.
12. **The manual run: SystemAdmin, at once on `webapi`, through a date not after the last final day, no option for a later date** (R23). Recommended: the pattern of valuation-run R15; there is no stored valuation after the last final day to accrue on. It moves to the `worker` queue with the other two triggers when a request gets too long. Alternative: an option for Development as `Interest:AllowFutureAsOfDates`, which would need a valuation of a day that is not final.
13. **One database transaction per account for all its days** (R17). Recommended: an accrual reads stored rows and is cheap, a schedule cannot start in the past so there is no long first run, and AF2 posts in the same transaction, as interest-run R19 and R22 do. Alternative: one transaction per account and day, as the valuation run.
14. **The preview is in this slice** (R10–R12). Recommended: the roadmap lists it with the schedule, and it is the only way to see what bands charge before a first day arrives. Alternative: with the Advisory fees tab (AF4).
15. **No page, also no Back Office section** (§9). Recommended: roadmap AF4 holds every page of step 4, one contract per portal; this slice then touches no accepted page contract. A SystemAdmin starts a run in Scalar until then. Alternative: the Back Office "Advisory fee runs" section here, as valuation-run shipped BO34 and BO35.
16. **`TestSeed` writes two schedules dated 2026-01-01, as rows** (§9.1). Recommended: a developer gets accruals on the seeded history at once; a schedule made through the command would start tomorrow and show its first row three days later. It is a fixture, like the seeded Transactions with a past date. Alternative: schedules effective the day after the seed, as interest-run §9.1.
17. **Between this slice and AF2 the accruals are stored and nothing collects them** (R31, R32). Recommended: accept it. The first fee run posts every row not yet collected, as an interest run does after missed months. A firm on the VPS should set a schedule only when it means to charge from that day. Alternative: a setting that keeps the job off until AF2 lands.
18. **outside-date-booking R6 gains the date, though it changes no open day** (R24). Recommended: R8 there asks for it, and R6 should not rest on an invariant of another spec, as it does not for `valuedThrough`. Alternative: leave R6 as it is and note there that this date is never after `valuedThrough`.

### Found while writing, not changed here

- **A holding of an inactive Instrument** goes `StalePrice` after four days and every stored day of the account is incomplete from then on (valuation-run §11). With R15 such an account is charged on the rest of its value for as long as it holds the Instrument. The fix named there (keep fetching an Instrument any Account holds) should land before AF2 collects.
- **A reopened account and interest.** account-closure R11 says the days a payout is on its way earn no interest. `AccountInterest` starts a reopened account at the day after `interestAccruedThrough`, so those days are accrued on the cash that was still in the ledger. R19 here does not copy that. The interest run is not changed by this spec.
- **A Custodial account Closed with no completed account closure** (valuation-run §11) has no completion day for R19. It is Closed, so R18 skips it; if it is reopened, it is accrued from the day after its `advisoryFeeAccruedThrough` or from the first schedule.
- **Roadmap AF1 named `fees.read` for TenantAdmin and Adviser only.** A SystemAdmin has it too (api-design §3.1). The roadmap was corrected in its review (§10 there).

Still open, not this slice:

- The fee run's posting, the unpaid fee, available cash, the bank reconciliation item (roadmap AF2): [advisory-fee-collection.md](advisory-fee-collection.md), accepted 2026-12-02
- The fee at an account closure, and the accruals of an account closed before it lands (roadmap AF3): [advisory-fee-at-closure.md](advisory-fee-at-closure.md), accepted 2026-12-02
- GST (Q3), a minimum fee (Q4), an unpaid fee on an assigned account (Q9), unsettled cash (Q10)
- A notice period before a new rate, fee plans, householding (roadmap §6)
- Moving the manual trigger to the `worker` queue
- A Tenant time zone for days

---

## 12. Changes to other docs

Made when this spec was accepted (2026-12-01):

[trade-fees.md](trade-fees.md) (§2 Out: "which schedule applies to which Account" is answered here, one per Tenant and currency; R20 and §5: `FeeBands` is reused for the advisory fee schedule; §8: `/fees/advisory-schedules` and `/fees/advisory-runs` exist), [outside-date-booking.md](outside-date-booking.md) (R6: the date; R8: the first slice that added one; a note beside R27), [valuation-run.md](valuation-run.md) (R25: the accrual is the first reader, it waits for a missing day and takes an incomplete day as stored; §2 Out and "Still open": answered), [closed-day-valuations.md](closed-day-valuations.md) (a stored closed day of an External account is no fee base, note), [accounts.md](accounts.md) (`accruedAdvisoryFee`, `advisoryFeeAccruedThrough`, the two routes under the Account), [account-closure.md](account-closure.md) (R11: a closing account is not accrued for the advisory fee; R21: no day up to the completion is accrued afterwards; §2 Out: the final advisory fee stays roadmap AF3), [custody-mode-grouping.md](custody-mode-grouping.md) (the base of the advisory fee is each account's stored valuation, note), [bff-adviser-portal.md](bff-adviser-portal.md) (§8.3: the `/fees` row names this spec too; no prefix added), [api-design.md](../api-design.md) (§3.1 two permission rows; §4.2 the problem code; §6 the Fees row and a runs row; §7.9 Fees: the routes; §7.6 a note on the two account fields and the two routes; change log), [domain-model.md](../domain-model.md) (§8.5 `AdvisoryFeeAccruedThrough`; a new section for the schedule, the accrual and the run), [database-design.md](../database-design.md) (a new section and the change log), [architecture.md](../architecture.md) (§10 the `worker` job and queue), [glossary.md](../glossary.md) (the review terms become accepted; "Funds under management" and "Open day" gain their notes), [function-plan.md](../function-plan.md) §5 (the fees line), [features/README.md](README.md) row status, [README.md](../README.md) (the roadmap row), [future-plans.md](../future-plans.md) §1 (step 4: its first item), [valuation-roadmap.md](../roadmaps/valuation-roadmap.md) (§6: what a fee does when its base would change), and [advisory-fee-roadmap.md](../roadmaps/advisory-fee-roadmap.md) (Q2, Q7 and Q8 move to decided; Q6 for the accrual; §8 row).

---

## 13. Suggested commits

Removed when the slice landed (2026-12-01). The commits are in git.


---

## 14. History

What changed in this file after it was accepted. The text of each change is in git (`git log -p -- docs/features/advisory-fee-accrual.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-12-02 | [advisory-fee-collection.md](advisory-fee-collection.md) | R16, R32: a row gains its charge, not a Transaction. R21: the run's two further steps and counts. R25: the meaning of `accruedAdvisoryFee`. R26, R28: the new fields and filters. R31: the fee is posted there. "Still open" |
| 2026-12-02 | [advisory-fee-at-closure.md](advisory-fee-at-closure.md) | R17, R19: a closure accrues through `valuedThrough`, and what it collects is that spec. R21, R28: the trigger `AccountClosure` and `accountId`. R26: `billable`. §5: the enum. "Still open" |
| 2026-12-02 | [adviser-portal-advisory-fees.md](../adviser-portal/adviser-portal-advisory-fees.md) | §2 Out, §9, "Still open": the Adviser Portal pages |
| 2026-12-02 | [customer-portal-advisory-fees.md](../customer-portal/customer-portal-advisory-fees.md) | §9, "Still open": the Customer Portal rows |
| 2026-12-02 | [back-office-advisory-fees.md](../backoffice/back-office-advisory-fees.md) | §9, "Still open": a SystemAdmin starts a run in the Back Office |
| 2026-12-10 | [fee-income-report.md](fee-income-report.md) | R16: the rows are read across a Tenant by their day, as the accrued fee of fee income. Accepted, not landed |
| 2026-12-23 | [advice-disclosure.md](advice-disclosure.md) | R4: the applicable schedules of a day are also returned beside the section `Fees` of a disclosure. No rule of a schedule changes. Accepted, not landed |
| 2026-12-23 | [advice-disclosure.md](advice-disclosure.md) | Landed as written. No rule changed |
| 2026-12-25 | [managed-funds.md](managed-funds.md) | R4, R17, R18: the schedule and the accrual are for the Custodial accounts of Customers; a fund account is never accrued; a managed fund has a fee of its own (managed fund roadmap MF5). Accepted and landed |
| 2026-12-25 | [fund-units.md](fund-units.md) | R13: a note that a held unit price is a cause of a missing stored day. No rule changed. Accepted, landed 2026-12-26 |
| 2026-12-26 | [fund-charges.md](fund-charges.md) | R4: the management fee has a spec. R13: the base still counts a unit of the firm's own fund (managed fund roadmap Q14). No rule changed. Accepted, landed 2026-12-26 |
