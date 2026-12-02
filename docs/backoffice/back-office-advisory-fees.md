---
title: Back Office — Advisory fee runs
status: accepted
phase: 3
language: en
created: 2026-12-02
updated: 2026-12-02
related:
  - README.md
  - back-office.md
  - ../adviser-portal/adviser-portal-advisory-fees.md
  - ../customer-portal/customer-portal-advisory-fees.md
  - ../roadmaps/advisory-fee-roadmap.md
  - ../features/advisory-fee-accrual.md
  - ../features/advisory-fee-collection.md
  - ../features/advisory-fee-at-closure.md
  - ../features/interest-run.md
  - ../features/valuation-run.md
  - ../features/trade-fees.md
  - ../api-design.md
  - ../glossary.md
---

# Back Office — Advisory fee runs

Back Office cut for the advisory fee. It is the Back Office part of step 4 of [advisory-fee-roadmap.md](../roadmaps/advisory-fee-roadmap.md) §8, roadmap item **AF4**: "the run section, as the interest run". It consumes [features/advisory-fee-accrual.md](../features/advisory-fee-accrual.md) (AF1), [features/advisory-fee-collection.md](../features/advisory-fee-collection.md) (AF2) and [features/advisory-fee-at-closure.md](../features/advisory-fee-at-closure.md) (AF3), all accepted and landed. Backend contracts live in those Feature Specs. This file owns the page scope, the field bindings and the acceptance in the Back Office. The Adviser Portal part is [adviser-portal-advisory-fees.md](../adviser-portal/adviser-portal-advisory-fees.md), and the Customer Portal part is [customer-portal-advisory-fees.md](../customer-portal/customer-portal-advisory-fees.md).

The advisory fee run is the third date-driven job of a Tenant, after the interest run and the valuation run. The tenant configuration page has a section for each of those two (BO20, BO21, BO34, BO35). For the advisory fee a SystemAdmin reads the runs and starts one after a missed day from Scalar (advisory-fee-accrual §9).

This cut needs **no server change**: no route, field, permission or problem code. So it is a portal spec and not a Feature Spec.

**Status is `accepted`** (2026-12-02). It is the build contract of this cut. The six points of "Points confirmed" were accepted as recommended, and the changes of "Changes to other docs" are made. Landed 2026-12-02.

Notes from landing:

- The section is in `src/BackOffice/Components/Pages/TenantConfig.razor`, after Valuation runs. The three calls are `ListAdvisoryFeeRunsAsync`, `StartAdvisoryFeeRunAsync` and `ListAdvisoryFeeSchedulesAsync` on `IPlatformApi` / `PlatformApi`. The records are in `PlatformModels.cs`.
- The default through date reads an injected `TimeProvider`, which `AddPlatformApi` registers as `TimeProvider.System`. The other two run forms still read `DateTime.UtcNow`.
- "Show account closures" is a plain checkbox that reads the runs again.
- Tests:
  - `BackOfficeApiTests.cs`: the three calls, their query strings and the body of the POST.
  - `BackOfficeAdvisoryFeeTests.cs`: the section on the prerendered page, with a fixed clock that `BackOfficeFactory` takes as `time`.
  - The reload after a run and a 400 at the date are not tested on the page. The page runs them over the interactive circuit, and the repository has no component test host. The client tests and `BackOfficeValidationErrorsTests.cs` cover them, as for the other two run forms.

Backend prerequisites (landed):

- `GET /fees/advisory-runs?tenantId=` with the filter `trigger`, policy `advisory-fee-runs.read`; a SystemAdmin must send `tenantId` (advisory-fee-accrual R28). The item has `billingDate`, `chargesCreated`, `collectionsPosted` and, per currency of `totals`, `chargedAmount` and `collectedAmount` (advisory-fee-collection R30), and `accountId` on a run with the trigger `AccountClosure` (advisory-fee-at-closure R15).
- `POST /fees/advisory-runs` with `{ tenantId, throughDate }`, policy `advisory-fee-runs.start`, a SystemAdmin only (advisory-fee-accrual R23). It runs at once and answers 201 `{ id }`. A through date after the last final day → 400 `errors.ThroughDate`.
- `GET /fees/advisory-schedules?tenantId=`, policy `fees.read`, which a SystemAdmin holds (advisory-fee-accrual R1, R8).

Session is the Back Office cookie. Calls go to `webapi` with Bearer. No BFF. No new policy.

---

## Current slice

**In**

- An "Advisory fee runs" section on the tenant configuration page (`/tenants/{id}/config`), under "Valuation runs": the currencies the firm has a schedule in, the newest ten runs, and a "Run through a date" form.

**Out**

- Any server change.
- A page for one run, and the accounts a run failed on. The run item gives a count; the reason is in the log (advisory-fee-accrual R20).
- Managing a firm's advisory fee schedules. A SystemAdmin has `fees.manage` and uses Scalar, as for trade fee schedules ([back-office.md](back-office.md), "Later slices"). The firm's TenantAdmin sets them in the Adviser Portal.
- The charges, the daily amounts and the unpaid fee of an account. The Back Office has no account page ("Cross-tenant ledger pages" stays a later slice), and a SystemAdmin cannot waive a charge (advisory-fee-collection R1).
- A run for every Tenant at once, and turning the daily job on or off for a firm.
- A through date after the last final day. The server has no option for it, in any environment (advisory-fee-accrual R23).

---

## Routes

None is added. The cut changes `/tenants/{id}/config`.

---

## Field bindings

### The schedules line

Above the table, from `GET /fees/advisory-schedules?tenantId=&pageSize=100`: the distinct `currency` of the rows, in code order.

| Rows | Line |
| --- | --- |
| At least one | "Schedules in: NZD, USD." |
| None | "This firm has no advisory fee schedule. The daily run skips it, and a run started here does nothing." |

The line is about which currencies have a schedule at all. It does not say which row applies today.

### The runs table

The newest ten runs, from `GET /fees/advisory-runs?tenantId=&trigger=Scheduled,Manual&pageSize=10`.

| Column | Source |
| --- | --- |
| Through | `throughDate` |
| Trigger | `Scheduled` "Daily run", `Manual` "Run by the platform team", `AccountClosure` "Account closure" |
| Accounts | `accountsProcessed` |
| Failed | `accountsFailed`, in red when above 0 |
| Days accrued | `daysAccrued` |
| Incomplete | `daysIncomplete` |
| Charges | `chargesCreated`, and per currency `chargedAmount` of `totals` ("3 · 842.46 NZD") |
| Collections | `collectionsPosted`, and per currency `collectedAmount` of `totals` ("2 · 500.00 NZD") |

A checkbox "Show account closures" above the table, not ticked. When it is ticked the read has no `trigger`, so the ten newest runs of every trigger are listed. A run of an account closure shows under its trigger "by <ranBy.name>" and the `accountId` as text. With no run: "No advisory fee runs yet."

Amounts have the decimal places the Back Office uses for the totals of an interest run (BO20).

### Run through a date

A form "Run through a date" under the table.

| Item | Binding |
| --- | --- |
| Through date (UTC) | A date. Default: the last final day, today minus two days (UTC) |
| Run | `POST /fees/advisory-runs` with `{ tenantId, throughDate }`. 201 → the table is read again |
| 400 `errors.ThroughDate` | Shown at the date |
| Any other failure | Shown above the form, as the page shows the failure of a valuation run |

Under the form: "Runs every day by itself, after the valuation run. Use this after a missed run. A run bills each month that is accrued in full and takes the fee from customers' cash, as the daily run does. A day is accrued once and a month is billed once, so a repeat changes nothing. The last two days cannot be accrued yet."

---

## Acceptance (BO-A)

| ID | Behaviour |
| --- | --- |
| BO-A1 | `/tenants/{id}/config` gains an "Advisory fee runs" section under "Valuation runs": the newest ten runs from `GET /fees/advisory-runs?tenantId=&trigger=Scheduled,Manual&pageSize=10` with Through, Trigger ("Daily run", "Run by the platform team"), Accounts, Failed (in red when above 0), Days accrued, Incomplete, Charges and Collections, each of the last two with its amounts per currency. With no run: "No advisory fee runs yet." |
| BO-A2 | "Show account closures" reads the runs again without `trigger`. A run with the trigger `AccountClosure` is labelled "Account closure", with the name of the person and the id of the Account under it. |
| BO-A3 | Above the table the section names the currencies the firm has a schedule in, from `GET /fees/advisory-schedules?tenantId=`, or says that the firm has no schedule and that a run does nothing. |
| BO-A4 | A "Run through a date" form in that section: a through date (default the last final day: today minus two days, UTC) and Run, which posts `POST /fees/advisory-runs` and reloads the table. A 400 `errors.ThroughDate` is shown at the date. The sentence under the form says that a run bills and collects. |
| BO-A5 | The section offers no schedule form, no page for a run, no link to an account and no waive action. Another role that reaches the page is shown `/forbidden`, as for every Back Office page (BO3). |

---

## Tests

Back Office tests assert the section on the tenant configuration page: the three calls and their query strings, the rows of a daily run, a manual run and a closure run, the red count, the two forms of the schedules line, the default through date from a fixed clock, the body of the POST, the reload, and a 400 at the date. Do not re-prove here what the server decides: what a run accrues, bills and collects, the last final day, or which Tenant a SystemAdmin may name.

---

## Points confirmed

Accepted 2026-12-02 as recommended. Each point states the choice, written into the sections above, and the alternative that was not taken.

1. **A file of its own for one section.** Recommended: roadmap AF4 asks for one page contract per portal, and [back-office.md](back-office.md) gets a section that points here, as it does for the ledger pages. Alternative: two rows, BO36 and BO37, straight into back-office.md, as the valuation runs were written.
2. **The section is on the tenant configuration page, as the two other runs are.** Recommended: a SystemAdmin who looks after a missed day finds the three jobs of a firm together. Alternative: a page "Advisory fee runs" of its own.
3. **The table starts on the daily and the manual runs.** Recommended: every account closure that takes a fee stores a run (advisory-fee-at-closure R6). A firm that closes a few accounts on one day would push the daily runs out of a table of ten. Alternative: the ten newest of every trigger, as the interest runs are listed (BO20).
4. **The form has no confirm step, and its sentence says that a run takes money.** Recommended: a run does what the daily job does, each day and each month once, so a second run changes nothing (advisory-fee-collection R24). The forms of the two other runs have no confirm step. Unlike a valuation run, this one posts Transactions, so the sentence says so. Alternative: a confirm step that names the firm and the date.
5. **The section says whether the firm has a schedule.** Recommended: the daily job skips a firm with no schedule (advisory-fee-accrual R22), and without the line an empty table looks like a job that is not running. One read answers it. Alternative: no line.
6. **No page for a run and no schedule page.** Recommended: the Adviser Portal gives a TenantAdmin the run page and the schedules, and the platform team needs to see that the job ran and to run it again. Alternative: a run page with the totals per currency.

### Found while writing

- **A manual run of this job moves customers' cash.** A manual valuation run stores figures; a manual interest run posts interest to customers. This one takes a fee from them. It is still safe to repeat (point 4).
- **The run of an account closure has no place in the Back Office to link to.** The Back Office has no account page, so BO-A2 shows the id as text, as the ledger pages do ([back-office-ledger.md](back-office-ledger.md), Out).
- **A through date before the newest run is accepted.** It finds every account accrued and stores a run with zero counts (advisory-fee-accrual R23). The table then shows that run first.

---

## Still open

- A page for one run, with the accounts it failed on. The run stores a count only.
- Advisory fee schedules and trade fee schedules in the Back Office ([back-office.md](back-office.md), "Later slices").
- A view of the firms whose daily run failed, across Tenants.

---

## Changes to other docs

Made when this file was accepted (2026-12-02). Each doc is changed in place.

| Doc | Change |
| --- | --- |
| [back-office.md](back-office.md) | "Current slice": the advisory fee runs of a Tenant, with this file as the contract. A section "Advisory fee runs" that points here (BO-A1 to BO-A5). "Later slices": advisory fee schedules stay with Scalar. Front matter. History row |
| [README.md](README.md) | The row of this file: accepted |
| [features/advisory-fee-accrual.md](../features/advisory-fee-accrual.md) | §9 and "Still open": a SystemAdmin starts a run in the Back Office |
| [features/advisory-fee-collection.md](../features/advisory-fee-collection.md), [features/advisory-fee-at-closure.md](../features/advisory-fee-at-closure.md) | §9 of each: the Back Office run section is this file |
| [advisory-fee-roadmap.md](../roadmaps/advisory-fee-roadmap.md) | AF4 and §8 step 4: accepted, for this portal |
| [docs/README.md](../README.md), [future-plans.md](../future-plans.md) | The roadmap row and step 4: this file accepted |
