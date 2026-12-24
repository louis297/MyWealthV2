---
title: Ledger check and ledger replay records for a TenantAdmin
status: accepted
language: en
owner: ""
created: 2026-11-30
last_updated: 2026-12-25
related:
  - ../roadmaps/ledger-replay-roadmap.md
  - ../future-plans.md
  - ledger-check.md
  - ledger-replay.md
  - backdated-entries.md
  - reverse-in-any-order.md
  - period-close.md
  - closed-day-valuations.md
  - valuation-run.md
  - interest-run.md
  - tenants.md
  - tenant-admins.md
  - identity-auth.md
  - bff-adviser-portal.md
  - ../adviser-portal/adviser-portal-ledger-check.md
  - ../adviser-portal/adviser-portal-period-close.md
  - ../backoffice/back-office-ledger.md
  - ../adr/0013-roles-authorization-single-user-table.md
  - ../api-design.md
  - ../glossary.md
  - managed-funds.md
---

# Ledger check and ledger replay records for a TenantAdmin

Follow-up **LF4** of [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) §10.1, the server half of step 6 of its §10.3. It is the follow-up that [ledger-check](ledger-check.md) (point 1), [ledger-replay](ledger-replay.md) (points 1 and 12), [backdated-entries](backdated-entries.md) (R31) and [period-close](period-close.md) ("Found while writing") name: a TenantAdmin reads the ledger check and the ledger replay records of the firm.

The ledger check and the three routes of `/ledger-replays` are a SystemAdmin's (`tenants.manage`). That was right while the check was a diagnostic of the platform's own books. Two things changed since.

- **A TenantAdmin closes the books and cannot see a fault first.** A holding with a walk fault at a leg booked in the closed period cannot be corrected until the close date moves back (period-close R27). Once the valuation run has stored a day of that period for an External account, the date cannot move back before it, so the fault stays ([closed-day-valuations](closed-day-valuations.md) R18). ledger-check R23 says a person runs the check before a close for this reason. The person who closes cannot run it.
- **The firm's own writes restate cost.** Since LR3 and LR4 a hand entry and a reverse end with a ledger replay. The Transaction item says that a leg was restated and what it was posted with (backdated-entries R31). The record itself, with the person, the time and every figure the leg carried, is readable by the platform team only.

This slice gives a TenantAdmin the three reads for the caller's own Tenant. It changes who reads, and nothing about what is read. A ledger repair stays a SystemAdmin's.

New: the permissions `ledger-check.read` and `ledger-replays.read` (SystemAdmin and TenantAdmin); the prefix `/ledger-replays` on the allow-list of the Adviser Portal BFF. Changed: the policy of `GET /tenants/{tenantId}/ledger-check`, `GET /ledger-replays` and `GET /ledger-replays/{id}`, and how each of the three finds its Tenant. No script, table, route, field, problem code, domain event, `TransactionType`, port, job or setting. Nothing is stored. No portal page: the page is [adviser-portal-ledger-check](../adviser-portal/adviser-portal-ledger-check.md) (roadmap PA7).

**Status is `accepted` (2026-11-30).** The fourteen points of §11 were confirmed on 2026-11-30, every one as recommended. They are written into the rules. The changes to the docs listed in §12 were made when it was accepted. It is a build contract. Landed 2026-12-01.

Notes from landing:

- §7: the permissions are `Policies.LedgerCheckRead` and `Policies.LedgerReplaysRead`, granted in `RolePermissions` and registered as policies in `src/Web/DependencyInjection.cs`. The three handlers take `ICurrentUser` and ask the role, as the valuation run reads do. `GetLedgerCheck` adds `Id == currentUser.TenantId` to the lookup of the Tenant in the path for a caller who is not a SystemAdmin, so another Tenant's id and an unknown id find nothing and give the same 404. `GetLedgerReplays` takes the caller's Tenant in `TenantAsync`; its validator has two `When` branches, today's rules for a SystemAdmin and `tenantId is null` for any other caller. `GetLedgerReplayById` adds the caller's Tenant to the lookup of the record. `RepairLedger` and `POST /ledger-replays` are unchanged.
- R3: no code. A TenantAdmin of a disabled Tenant resolves to no user (`LoginEligibility`), so the permission check fails and `webapi` answers 403, as on every other route.
- R9: an empty `tenantId` from a TenantAdmin (`?tenantId=`) counts as sent: 400 `errors.TenantId` with the same message.
- §10: the access cases are in `LedgerChecks/GetLedgerCheckAccessTests` and `LedgerReplays/LedgerReplayAccessTests`, with a two-tenant fixture named after example 1 (Acme and Birch). The same item for both readers is `LedgerChecks/GetLedgerCheckTests.ATenantAdmin_GetsTheBodyASystemAdminGets_…`, on a Tenant with a posted migration batch on two Custodial accounts, three External accounts of two Customers and a Closed one; and `LedgerReplays/GetLedgerReplaysTests.ATenantAdminsList_…` and `ARecordReadByATenantAdmin_…`. Example 2 is `GetLedgerCheckTests.Example2OfTheTenantAdminReads_ALookBeforeAClose`, with the dates of the example 3 world of ledger-check (the fault on 1 June, the new `StockOut` and `TransferOut` on 11 June).
- §10, BFF: `BffAllowListTests` has no list of prefixes. The prefix is proved by `Bff/BffApiTests.Session_ProxiesLedgerReplaysAndTheLedgerCheck_AndPassesTheForbiddenOfWebApiThrough`, against a recording `webapi`: the list, a record and the check are proxied, and the POST gets the 403 of `webapi`. That a real `webapi` answers 403 to an Adviser is proved by the access tests.

---

## 1. Summary

| | Today | After this slice |
| --- | --- | --- |
| The ledger check of a Tenant | A SystemAdmin (`tenants.manage`) | A SystemAdmin as today, and a TenantAdmin for the caller's own Tenant (`ledger-check.read`) |
| The ledger replay records, the list and one record | A SystemAdmin (`tenants.manage`) | A SystemAdmin as today, and a TenantAdmin for the caller's own Tenant (`ledger-replays.read`) |
| A ledger repair, `POST /ledger-replays` | A SystemAdmin | Unchanged. A TenantAdmin gets 403 (R12) |
| An Adviser, a Customer | 403 on all four routes | 403 on all four routes |
| The figures, the items, the order of the lists, the snapshot | — | Unchanged, the same for both readers (R5, R8, R11) |
| A stored run of the check, a job | None | None (R15) |
| A close of a period | Reads no ledger (period-close R10). The person who closes cannot read the check | Reads no ledger. The person who closes can read the check first (R13) |

The rule that distinguishes this slice: a second reader, the same read. A TenantAdmin gets the item a SystemAdmin gets, for one Tenant, and no write.

### 1.1 Worked examples

Roadmap W10 asks for worked examples before the spec. All times are UTC.

**Example 1: who reads what.** Two Tenants. Acme holds the External accounts of [ledger-check](ledger-check.md) §1.1: `E2` with `BBB`, whose cost differs, and `E3` with `CCC`, whose walk has a fault and whose cash was below 0. Birch has nothing to list. Sam is a SystemAdmin, Tara a TenantAdmin of Acme, Ben a TenantAdmin of Birch, Ada an Adviser of Acme and Carl a Customer of Acme. `R1` is a ledger replay record of Acme.

| # | Request | Sam | Tara | Ben | Ada, Carl |
| --- | --- | --- | --- | --- | --- |
| 1 | `GET /tenants/{Acme}/ledger-check` | 200 | 200, the same body | 404 | 403 |
| 2 | `GET /tenants/{Acme}/ledger-check?accountId={E2}` | 200 | 200, the same body | 404 | 403 |
| 3 | `GET /tenants/{Birch}/ledger-check` | 200, `agrees` `true` | 404 | 200, `agrees` `true` | 403 |
| 4 | `GET /tenants/{Birch}/ledger-check?accountId={E2}` | 404: `E2` is not Birch's | 404: Birch is not Tara's | 404: `E2` is not Birch's | 403 |
| 5 | `GET /ledger-replays?tenantId={Acme}` | 200, Acme's records | 400 `errors.TenantId` | 400 `errors.TenantId` | 403 |
| 6 | `GET /ledger-replays` | 400 `errors.TenantId` | 200, Acme's records | 200, an empty page | 403 |
| 7 | `GET /ledger-replays?accountId={E2}` | 400 `errors.TenantId` | 200, the records of `E2` | 404 | 403 |
| 8 | `GET /ledger-replays/{R1}` | 200 | 200, the same body | 404 | 403 |
| 9 | `POST /ledger-replays` with `{ "tenantId": "{Acme}" }` | 200 | 403 | 403 | 403 |

Sam's column is today's answer in every row. Rows 1, 2 and 8 give Tara the body Sam gets, field for field.

**Example 2: a look before a close.** Tara wants to close Acme's books through 30 June 2026. On Wednesday 8 July, before she closes, she reads the check (row 1). It lists three things:

| Listed | What it says | Where it is booked |
| --- | --- | --- |
| `E3` / `CCC`, `Fault` | `ReleaseFromNothing` at step 1: the `StockOut` C2 | 1 June 2026 |
| `E3`, cash below 0 | The first step below 0 is the `TransferOut` K2, balance −400.00 | 1 June 2026 |
| `E2` / `BBB`, `CostDiffers` | Two sales carry a cost that is not the cost of the walk; the stored cost is 86.25 too high | March 2026 |

The first two are in the period she is about to close. She corrects them with writes she already has:

| # | Tara's request | Result |
| --- | --- | --- |
| 1 | Reverse C2 | Accepted: the walk of `CCC` without the pair has no fault (reverse-in-any-order R10) |
| 2 | `StockOut` 20 of `CCC`, `bookedAt` 11 June | Accepted at its own place, after the `StockIn` of 10 June. It releases 500 × 20 ÷ 50 = 200 |
| 3 | Reverse K2 | Accepted: a reverse that gives cash back is not checked |
| 4 | `TransferOut` 400.00, `bookedAt` 11 June | Accepted: the balance is 1,000.00 before it and 600.00 after |

She reads the check again. `E3` is not listed any more: the walk of `CCC` ends at 30 / 300, and the cash of `E3`, with the reversed pair left out, was never below 0 (ledger-check R15). `E2` / `BBB` is still listed. She cannot repair it (row 9 of example 1), and she does not have to before a close: a ledger repair is not stopped by a close date (period-close R26). She asks the platform team. Sam runs `POST /ledger-replays` for `E2`, and Tara reads the record that names the two restated sales, with Sam as `ranBy` (R11). The check then answers `agrees` `true`, and she closes through 30 June.

Had she closed first, C2 and K2 could not have been reversed (period-close R20). Once the next valuation run, at 13:00 UTC, had stored the days of `E3` through 30 June, the close date could not have moved back before them (closed-day-valuations R15), and `CCC` would have kept a cost that is not known.

What the examples show:

- **The same read.** A TenantAdmin gets the item a SystemAdmin gets (example 1, rows 1, 2 and 8).
- **Another Tenant is a 404**, never a 403, and nothing says whether it exists (rows 1 to 4 and 8, Ben).
- **A TenantAdmin never names a Tenant on `/ledger-replays`, and a SystemAdmin always does** (rows 5 to 7).
- **A fault is the firm's to correct, a cost that differs is the platform's to repair** (example 2).
- **The check is advice before a close, not a condition of it.** Nothing refuses a close of a period with a fault in it (R13).

---

## 2. Scope

**In**

- Application: the permissions `ledger-check.read` and `ledger-replays.read` in `Policies` and `RolePermissions`; `GetLedgerCheck`, `GetLedgerReplays` and `GetLedgerReplayById` take them and keep a TenantAdmin inside the caller's Tenant
- HTTP: no new route. The three reads change their policy
- Adviser Portal BFF: the prefix `/ledger-replays` on the allow-list
- Tests listed in §10

**Out**

- A ledger repair by a TenantAdmin. `POST /ledger-replays` keeps `tenants.manage` (R12; §11 point 9)
- A stored run of the check, a job that runs it, a history of earlier checks, a mark on the Tenant and a notice to anybody (R15; §11 point 10)
- A check of every Tenant at once
- A read for an Adviser or a Customer (§11 point 5)
- A close that is refused, or warns, while the check lists a fault in the period (period-close point 6; R13)
- A check cut at a date, and a check that says which steps are in the closed period. A client compares `bookedAt` with `closedThrough` of the Tenant item (period-close R28, R31)
- The id of a record on the Transaction item, and a filter of the records by Transaction (roadmap LF11; R14)
- An index for the check on a large Tenant (roadmap LF15)
- Any change to a figure, an item, a list order or the snapshot of the three reads
- Any portal page. The Adviser Portal page is [adviser-portal-ledger-check](../adviser-portal/adviser-portal-ledger-check.md). The Back Office pages do not change: a SystemAdmin's calls are as today (R2)

---

## 3. Stories

1. As a TenantAdmin I read, for my firm, which holdings carry a cost that differs from the cost in the order of the dates, which holdings have a history that cannot be walked, and which Accounts had cash below 0, with the Transaction where each breaks.
2. As a TenantAdmin I read the check before I close a period, so that I correct a fault while it can still be corrected.
3. As a TenantAdmin I read which ledger replays changed a cost in my firm's books: when, caused by what, by whom, and the cost of each leg before and after.
4. As a TenantAdmin I cannot read the check or a record of another firm (404), and I cannot run a ledger repair (403).
5. As a SystemAdmin I call the three reads exactly as today and get the same answers.
6. As an Adviser or a Customer I still cannot call any of the four routes (403).

---

## 4. Rules

### 4.1 Access

| ID | Rule |
| --- | --- |
| R1 | **Two permissions.** `ledger-check.read` and `ledger-replays.read` are added, each granted to SystemAdmin and TenantAdmin. `GET /tenants/{tenantId}/ledger-check` takes `ledger-check.read` in place of `tenants.manage` (ledger-check R1). `GET /ledger-replays` and `GET /ledger-replays/{id}` take `ledger-replays.read` in place of `tenants.manage` (ledger-replay R1). `POST /ledger-replays` keeps `tenants.manage`. Missing / dead Bearer → 401, never 302. An Adviser and a Customer → 403 on all four routes. A TenantAdmin → 403 on the POST. |
| R2 | **A SystemAdmin's calls do not change.** Every request a SystemAdmin sends today gets the answer it gets today: the check of any Tenant by the id in the path, a disabled one too (ledger-check R1, R24); the list with a required `tenantId` and the record of any Tenant by its id (ledger-replay R1, R37, R38). The Back Office needs no change. |
| R3 | **A TenantAdmin reads the caller's own Tenant.** The Tenant is the one of the caller's token. An id of another Tenant, wherever it is sent, is answered as an id that does not exist: 404, not 403 (R6, R7, R9, R10). A TenantAdmin of a disabled Tenant gets 403 on every route, as on every other route of `webapi` ([identity-auth](identity-auth.md) §4.5). |
| R4 | **The whole Tenant.** A TenantAdmin reads every Account of the Tenant: of every Customer and of every managed fund, of both custody modes and of any status, as the check walks them (ledger-check R17). There is no scope by Customer or by Adviser. A line of a fund account names the managed fund where it names a Customer ([managed-funds.md](managed-funds.md) R15, R36; accepted 2026-12-25, not landed). |
| R5 | **What stays.** Every rule of [ledger-check](ledger-check.md) R2 to R27 and of [ledger-replay](ledger-replay.md) R2 to R39 holds, but who may read. The three reads write nothing, take no lock, raise no domain event and take no `Idempotency-Key`. The check is still worked out on each call, in one database transaction at `SNAPSHOT`, and nothing is stored (ledger-check R23, R26). |

### 4.2 The ledger check for a TenantAdmin

| ID | Rule |
| --- | --- |
| R6 | **The Tenant in the path.** A TenantAdmin calls `GET /tenants/{tenantId}/ledger-check` with the `PublicId` of the caller's own Tenant, which is the `id` of the item of `GET /tenants/by-code/{code}`. Any other value, the id of another Tenant or an id that no Tenant has, → 404. The two cases give the same answer, as an unknown code and another firm's code do on `GET /tenants/by-code/{code}` ([tenants](tenants.md) R1a). |
| R7 | **`accountId`** names any Account of the Tenant. A missing Account, or one of another Tenant, → 404. A value that is not a GUID → 400 `errors.AccountId`, tested before the Tenant is looked up, as today (ledger-check R24). |
| R8 | **The same item.** The answer is the item of ledger-check R25: the same holdings and Accounts, every step of each walk, the same order and `tenantId`. No field is left out for a TenantAdmin and none is added. |

### 4.3 The records for a TenantAdmin

| ID | Rule |
| --- | --- |
| R9 | **The list.** `GET /ledger-replays` answers the records of the caller's Tenant. A TenantAdmin never names a Tenant: `tenantId` in the query → 400 `errors.TenantId` (`tenantId cannot be set; the tenant is the caller's.`), also when it is the id of the caller's own Tenant, as on `/valuation-runs` ([valuation-run](valuation-run.md) R1). The filters `accountId` and `instrumentId`, the paging and the order are those of ledger-replay R37; an Account or an Instrument that is missing or of another Tenant → 404. Records of every cause are listed: `Repair`, `Entry` and `Reversal`. A SystemAdmin must still send `tenantId` (R2). |
| R10 | **One record.** `GET /ledger-replays/{id}` answers a record of the caller's Tenant with its restated legs (ledger-replay R38). A record of another Tenant → 404, as a missing one. |
| R11 | **The same item, with the person.** The list item and the record are those of ledger-replay R37 and R38 for both readers. `ranBy` is `{ id, name }` of the person who caused the record, or `null` for a flow. On a `Repair` that person is a SystemAdmin, and a TenantAdmin reads the name, as a TenantAdmin reads `ranBy` of a manual valuation run and of a manual interest run (valuation-run R22, interest-run R37). No route gives a TenantAdmin more about that person. |

### 4.4 What a TenantAdmin still cannot do

| ID | Rule |
| --- | --- |
| R12 | **No ledger repair.** `POST /ledger-replays` is a SystemAdmin's (R1). A holding that the check lists as `CostDiffers` is rebuilt by a ledger repair that the platform team runs, or by the next ledger replay of that holding: a hand entry with a security leg on it on an External account, or a reverse on it (backdated-entries R18, reverse-in-any-order R18). A holding with a fault is not rebuilt by anybody (ledger-replay R9): the firm corrects the history with the writes it has, a reverse of the Transaction at the fault or an entry of the one that is missing before it. Cash below 0 at a step is corrected the same way (ledger-replay R36). |
| R13 | **A close still reads no ledger.** `POST /period-close/changes` does not change. It runs no check and is accepted whatever the check lists (period-close R10). Reading the check before a close stays advice; this slice lets the person who closes follow it. |
| R14 | **The Transaction item does not change.** `security[].restated` and `ledgerReplay` carry no id of a record (backdated-entries R31). A TenantAdmin finds the records of a holding with the filters `accountId` and `instrumentId`, which are on the security leg of the Transaction item, and knows the record of a Transaction by its `causeTransactionId` or by the `transactionId` of a restated leg. |
| R15 | **Nothing is stored, and existing data.** No script runs. No run of the check is kept, no job runs it, and no Tenant, Account or holding is marked by it. Every record that exists, also one written before this slice, is readable by a TenantAdmin of its Tenant from the deploy on. |

### 4.5 The BFF

| ID | Rule |
| --- | --- |
| R16 | **Allow-list.** The Adviser Portal BFF gets the prefix `/ledger-replays` ([bff-adviser-portal](bff-adviser-portal.md) R20, §8.3). The check needs none: it is under `/tenants`, on the list since the first slice. The BFF filters by neither role nor method, so an Adviser gets the 403 of `webapi` on the reads, and a TenantAdmin gets it on the POST. The Customer Portal BFF does not change. |

Policies: `ledger-check.read` and `ledger-replays.read` (new; SystemAdmin and TenantAdmin). `tenants.manage` keeps `POST /ledger-replays`.

---

## 5. Domain

None. No type, member, invariant or domain event is added or changed. `HoldingWalk`, `CashWalk`, `HoldingCheck`, `HoldingRebuild` and `LedgerReplay` are as they are.

---

## 6. Database

No script. No table, column, index or constraint is added or changed.

The grants of a role are code, not rows: `RolePermissions` in `src/Application/Common/Security` ([api-design.md](../api-design.md) §3.1).

The check still reads every security leg and every cash leg of the Tenant on each call, with no index of its own (ledger-check §6). A second reader does not change the cost of one call; it changes how often a call is made (§11, "Found while writing").

---

## 7. Application use cases

The names of new members are working names; the landing notes fix them.

| Kind | Name | Change |
| --- | --- | --- |
| Security | `Policies`, `RolePermissions` (existing) | `LedgerCheckRead` = `ledger-check.read` and `LedgerReplaysRead` = `ledger-replays.read`, each for SystemAdmin and TenantAdmin (R1) |
| Query | `GetLedgerCheck` (existing) | Takes `ledger-check.read`. For a caller who is not a SystemAdmin, a `tenantId` that is not the caller's Tenant → `NotFoundException`, with no read of the Tenant it names (R6). Nothing else changes: it still names the Tenant in every query and does not depend on the tenant query filter |
| Query | `GetLedgerReplays` (existing) | Takes `ledger-replays.read`. The validator asks `tenantId` of a SystemAdmin and refuses it from any other caller; the handler takes the Tenant of the caller when the caller is not a SystemAdmin, as `ValuationRunReader.TenantIdAsync` does (R9) |
| Query | `GetLedgerReplayById` (existing) | Takes `ledger-replays.read`. For a caller who is not a SystemAdmin the record is looked up inside the caller's Tenant (R10) |
| Command | `RepairLedger` (existing) | No change. It keeps `tenants.manage` (R12) |
| Service | `LedgerChecks`, `LedgerReplays` (existing) | No change |
| BFF | `ApiProxy` of `BffAdviserPortal` (existing) | The prefix `/ledger-replays` (R16) |

Where each rule lives:

| Rule | Where |
| --- | --- |
| Who holds the two permissions (R1) | `RolePermissions` |
| The Tenant of a TenantAdmin on the check (R6) | `GetLedgerCheck` |
| The Tenant of a TenantAdmin on the list, and the 400 on `tenantId` (R9) | The validator and the handler of `GetLedgerReplays` |
| A record of another Tenant is a 404 (R10) | `GetLedgerReplayById` |
| The prefix (R16) | `ApiProxy` |

---

## 8. API

No new route.

| Method | Route | Policy today | Policy after | Rule from this spec |
| --- | --- | --- | --- | --- |
| GET | `/tenants/{tenantId}/ledger-check` | `tenants.manage` | `ledger-check.read` | A TenantAdmin reads the caller's own Tenant; any other id → 404 (R6–R8) |
| GET | `/ledger-replays` | `tenants.manage` | `ledger-replays.read` | A TenantAdmin sends no `tenantId` and reads the caller's Tenant (R9, R11) |
| GET | `/ledger-replays/{id}` | `tenants.manage` | `ledger-replays.read` | A TenantAdmin reads a record of the caller's Tenant; another → 404 (R10, R11) |
| POST | `/ledger-replays` | `tenants.manage` | `tenants.manage` | Unchanged (R12) |

### 8.1 Bodies

No body changes. The check answers the item of ledger-check §8.1 and the records the items of ledger-replay §8.1.

A TenantAdmin's requests name no Tenant on the records:

```text
GET /tenants/<own tenant publicId>/ledger-check
GET /tenants/<own tenant publicId>/ledger-check?accountId=<account publicId>
GET /ledger-replays?page=1&pageSize=20
GET /ledger-replays?accountId=<account publicId>&instrumentId=<instrument publicId>
GET /ledger-replays/<ledger replay publicId>
```

`GET /ledger-replays?tenantId=<any>` from a TenantAdmin:

```json
{
  "status": 400,
  "errors": { "TenantId": ["tenantId cannot be set; the tenant is the caller's."] }
}
```

### 8.2 Errors

All refusals are ordinary validation (400 with `errors`, no problem `code`). The rows of a SystemAdmin are those of ledger-check §8.2 and ledger-replay §8.2, unchanged.

| Case | Response |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| An Adviser or a Customer, on any of the four routes | 403 |
| A TenantAdmin on `POST /ledger-replays` | 403 |
| A TenantAdmin of a disabled Tenant | 403 |
| A TenantAdmin with a `{tenantId}` in the path of the check that is not the caller's Tenant | 404 |
| A TenantAdmin with an `accountId` or an `instrumentId` that is missing or of another Tenant; a record `{id}` that is missing or of another Tenant | 404 |
| A TenantAdmin with `tenantId` in the query of the list | 400 `errors.TenantId` |
| `accountId` or `instrumentId` not a GUID | 400 at its field, as today |

Cross-tenant or wrong-collection id → **404**, not 403.

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for who reads, and at ledger-check and ledger-replay for the field rules.

---

## 9. UI

None in this slice.

- **Adviser Portal.** The pages are [adviser-portal-ledger-check](../adviser-portal/adviser-portal-ledger-check.md) (roadmap PA7; accepted 2026-11-30): a Ledger check page, the list of ledger replay records and a page for one record, for a TenantAdmin. That spec is built after this one has landed. This slice adds the BFF prefix it needs.
- **Back Office.** No change. The pages of [back-office-ledger](../backoffice/back-office-ledger.md) call the same routes with the same requests (R2).
- **Customer Portal.** No change. A Customer has no read of either.

### 9.1 Seeds and hosting

No change to `TestSeed`, the demo seed, AppHost or the VPS. No job is added.

---

## 10. Tests

| Project | Assert |
| --- | --- |
| Application.UnitTests (`Common/Security/RolePermissionsTests`) | R1: `ledger-check.read` and `ledger-replays.read` are held by SystemAdmin and TenantAdmin and by no other role. `tenants.manage` is still a SystemAdmin's only |
| Application.FunctionalTests (`LedgerChecks/GetLedgerCheckAccessTests`) | R1–R3, R6, R7; example 1, rows 1 to 4. A TenantAdmin reads the check of the caller's Tenant: 200. With the id of the other Tenant of the two-tenant fixture, and with an id no Tenant has: 404, the same body shape. `accountId` of the caller's Tenant: 200; of the other Tenant: 404; not a GUID: 400 `errors.AccountId`. An Adviser and a Customer: 403. No Bearer: 401 not 302. A TenantAdmin of a disabled Tenant: 403. A SystemAdmin: every case of today, unchanged, a disabled Tenant too. The case "a TenantAdmin → 403" of today is replaced by these |
| Application.FunctionalTests (`LedgerChecks/GetLedgerCheckTests`) | R4, R8: for a Tenant that holds the three examples of ledger-check §1.1, the body a TenantAdmin gets equals the body a SystemAdmin gets, but `ledgerReadAt`. It lists a Custodial account and an External account, of two Customers, and a Closed Account. The read writes nothing |
| Application.FunctionalTests (`LedgerChecks/GetLedgerCheckTests`) | Example 2 through the API as a TenantAdmin: the check lists `E3` twice; after the two reverses and the two entries it lists `E3` no more and still lists `E2` / `BBB`; after a SystemAdmin's repair of `E2` it answers `agrees` `true` |
| Application.FunctionalTests (`LedgerReplays/LedgerReplayAccessTests`) | R1–R3, R9, R10, R12; example 1, rows 5 to 9. A TenantAdmin: the list with no `tenantId` → 200 with the records of the caller's Tenant and none of the other; with `tenantId`, the caller's own or another → 400 `errors.TenantId`; `accountId` or `instrumentId` of the other Tenant → 404; a record of the caller's Tenant → 200; a record of the other Tenant, and a missing id → 404; the POST → 403. An Adviser and a Customer: 403 on the three routes. A TenantAdmin of a disabled Tenant: 403. A SystemAdmin: every case of today, unchanged. The cases "a TenantAdmin → 403" on the two reads are replaced by these |
| Application.FunctionalTests (`LedgerReplays/GetLedgerReplaysTests`) | R9, R11: a TenantAdmin's list holds a record of each cause, `Repair` with the SystemAdmin as `ranBy`, `Entry` with the person of the firm, and one that a flow caused with `ranBy` `null`; the filters, each alone and together; paging. A record read by a TenantAdmin equals the one a SystemAdmin reads, with its legs in the order of the walk |
| Application.FunctionalTests (`Bff/`) | R16: `/api/ledger-replays` and `/api/tenants/{id}/ledger-check` are proxied to `webapi` for a signed-in TenantAdmin; an Adviser gets the 403 of `webapi`; a TenantAdmin's `POST /api/ledger-replays` gets the 403 of `webapi`. `BffAllowListTests` has the new prefix |

No Domain.UnitTests and no Infrastructure.IntegrationTests: no Domain type, script or mapping changes. The partitions of this slice are `LedgerChecks`, `LedgerReplays` and `Bff` on Application.FunctionalTests, with Application.UnitTests for the grants. The Back Office tests run too, because the policy of routes they call changes: `BackOffice` on Application.FunctionalTests.

---

## 11. Locked in this spec

No new ADR.

| Item | Lock |
| --- | --- |
| Permissions | `ledger-check.read` and `ledger-replays.read`, each for SystemAdmin and TenantAdmin |
| The check | `GET /tenants/{tenantId}/ledger-check`. A TenantAdmin: the caller's own Tenant in the path; any other id → 404 |
| The records | `GET /ledger-replays` and `GET /ledger-replays/{id}`. A TenantAdmin: no `tenantId` (400 when sent), the caller's Tenant; another Tenant's record → 404 |
| The items | Those of ledger-check R25 and ledger-replay R37, R38, the same for both readers, `ranBy` included |
| A ledger repair | `POST /ledger-replays`, `tenants.manage`, a SystemAdmin only |
| A close | Reads no ledger, as before |
| BFF | The prefix `/ledger-replays` on the Adviser Portal list |
| Script, routes, fields, problem codes, events, ports, jobs, settings, stored results | None |

### Points confirmed

Confirmed on 2026-11-30, every one as recommended. Each point states the recommendation, written into the rules above, and the alternative that was not taken.

1. **A Feature Spec of its own.** Roadmap §10.1 words LF4 as "an amendment to ledger-check and ledger-replay, with a permission". Recommended: this file, as roadmap §10.3 answers for every server change: it adds permissions and changes the access rule of two accepted specs, and a change to an accepted spec is made in place only when the spec that causes it is accepted. Alternative: edit ledger-check R1 and ledger-replay R1 directly.
2. **Two permissions, named after the two resources, and the POST keeps `tenants.manage`** (R1). Recommended: a permission follows a resource here (`valuation-runs.read`, `interest-runs.read`), ledger-check point 1 and ledger-replay point 1 looked ahead to these two names, and a repair by nobody new needs no new permission. Alternative: one permission `ledger.read` for the three reads; or a third, `ledger-replays.run`, for the POST, as `valuation-runs.start` is.
3. **The routes that exist, each with the way it already names its Tenant** (R6, R9). Recommended: no new route. The check keeps the Tenant in its path, and a TenantAdmin sends the caller's own id, which the portal shell already holds; the BFF prefix `/tenants` covers it. The records follow `/valuation-runs`, whose shape they took: a TenantAdmin names no Tenant. Alternative: a second route `GET /ledger-check` with the Tenant from the token, so that a TenantAdmin never names one; or `tenantId` accepted on the list when it is the caller's own.
4. **Another Tenant's id is a 404, in the path too** (R3, R6). Recommended: the rule of the repository for an id of another Tenant, and what `GET /tenants/by-code/{code}` does for another firm's code. A 403 would say that the Tenant exists. Alternative: 403, as a policy failure.
5. **A TenantAdmin only** (R1). Recommended: roadmap PA7 names a TenantAdmin, the check is of the whole firm, and a close is a TenantAdmin's. Alternative: an Adviser too, with the check narrowed to the Accounts of the Adviser's Customers; the check walks per Account, so it could be narrowed, but an Adviser can neither close nor read the close date changes.
6. **The whole Tenant, both custody modes, with every step** (R4, R8). Recommended: one item for both readers, so that the platform team and the firm talk about the same figures, and a fault on a Custodial account is something the firm should be able to report. Alternative: External accounts only for a TenantAdmin, because only there can the firm correct the history by hand.
7. **`ranBy` as it is, a SystemAdmin's name too** (R11). Recommended: the same item for both readers, and it is what a TenantAdmin already reads on a manual valuation run and a manual interest run. A page can still show "the platform team" for a `Repair`. Alternative: `ranBy` without the name, or a different field, when the reader is a TenantAdmin and the person is a SystemAdmin, which gives two shapes of one item.
8. **Records of every cause** (R9). Recommended: a record is a changed figure of the firm's books whoever caused it, and most records are caused by the firm's own entries and reverses. Alternative: the records of `Entry` and `Reversal` only, with a `Repair` left to the platform team.
9. **No ledger repair for a TenantAdmin** (R12). Recommended: roadmap LF4 names the two reads. A repair restates posted figures of every Customer of the firm and cannot be undone. What a first repair corrects are rows from before the write guards, which is a matter of the platform's history; since LR3 and LR4 the firm's own writes keep a holding in agreement, and a holding that still differs is rebuilt by its next entry or reverse. Alternative: a permission `ledger-replays.run` for a TenantAdmin, with the Tenant from the token, so that the firm need not ask.
10. **No stored run and no job** (R15). Roadmap LF4 says "if the check stays in use: a stored run and a job". Recommended: not now. The check has a use for a person at a moment, before a close, and a read on demand serves it. A stored run would be a stored result that the next entry contradicts (ledger-check point 11), and a job needs a reader of its result: a mark on the Tenant, a notice, a page. Alternative: a daily job on `worker` with a stored run per Tenant and the count of what does not agree on the Tenant item.
11. **A close still reads no ledger** (R13). Recommended: period-close point 6 decided it, for a reason that holds: a close is a statement by the firm, and one old row must not stop it. Alternative: now that the person who closes can read the check, refuse a close while the check lists a fault or a cash step in the period to be closed.
12. **The Transaction item does not gain the id of a record** (R14). Recommended: the item is read by an Adviser and a Customer too, who cannot open a record, and the filters reach the records of a holding. Alternative: `ledgerReplay.id` on the item, or a filter `transactionId` on the list (roadmap LF11).
13. **The BFF prefix is added here, and the page is a portal spec** (R16, §9). Recommended: as period-close point 18. The reads are usable by a TenantAdmin through the BFF from the first day, and the page is [adviser-portal-ledger-check](../adviser-portal/adviser-portal-ledger-check.md). Alternative: add the prefix with the page.
14. **No glossary term** (§12). Recommended: "Ledger check", "Ledger repair", "Ledger replay", "Restatement" and "Walk fault" are terms already. The entries of "Ledger check" and "Ledger repair" change in who reads. Alternative: none.

### Found while writing

- **The two resources name the Tenant in two ways for a TenantAdmin.** The check has the Tenant in its path, and the records take it from the token. This follows from ledger-replay point 2, which moved the records to the top level and left the check under the Tenant. Point 3 keeps both.
- **`GET /tenants/by-code/{code}` is the only route under `/tenants` that a TenantAdmin calls today.** The check becomes the second, and the first under `/tenants/{tenantId}`. `GET /tenants/{id}` itself stays `tenants.manage`.
- **The check reads every leg of the Tenant on each call.** That was fine for one reader who calls it a few times. A TenantAdmin can now call it too, and a page that runs it when it opens runs it on each visit. Nothing in this slice limits how often. If it proves slow, the index of roadmap LF15 or the stored run of point 10 is the answer.
- **A reopening has a floor since [closed-day-valuations](closed-day-valuations.md).** Until then a wrong close could always be undone. Now a fault in a closed period of an External account stays once the next valuation run has stored its days, so the read before a close matters more than it did when LF4 was written into the roadmap.
- **A TenantAdmin cannot see `Unbalanced`.** The check lists such a holding as `CostDiffers`; only the answer of a repair names the reason (ledger-replay R10, R33), and the answer goes to the SystemAdmin who ran it.
- **A TenantAdmin reads the name of a platform person.** `ranBy` of a `Repair` is a SystemAdmin (R11). This is already so on `/valuation-runs` and `/interest/runs`, and the Adviser Portal prints "Run by the platform team" there and not the name.
- **backdated-entries R31 says "the records stay a SystemAdmin's read".** That sentence changes with this spec (§12). The two fields of the Transaction item do not.
- **Two test cases of today assert the opposite.** `GetLedgerCheckAccessTests` and `LedgerReplayAccessTests` have "a TenantAdmin → 403" on the three reads. They are replaced, because the rule they prove is replaced (§10).
- **A SystemAdmin's token has no Tenant.** So each of the three handlers asks the role, as the valuation run reads do, and the path or the query still names the Tenant for a SystemAdmin.

Still open, not this slice:

- A ledger repair by a TenantAdmin
- A stored run of the check, a job, a mark on the Tenant and a notice
- A read for an Adviser, narrowed to the Adviser's Customers
- A close that warns or is refused while the check lists a fault in its period
- The id of a record on the Transaction item, and a filter of the records by Transaction (roadmap LF11)
- An index for the check on a large Tenant (roadmap LF15)
- A check of every Tenant at once for a SystemAdmin, which needs a stored result

---

## 12. Changes to other docs

Made when this spec was accepted (2026-11-30). Each doc was changed in place.

| Doc | Change |
| --- | --- |
| [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) | §10.1 row LF4 and §10.3 step 6: accepted. §2: who reads the check and the records |
| [ledger-check.md](ledger-check.md) | R1: `ledger-check.read`, a SystemAdmin and a TenantAdmin of the Tenant. R24: any other id from a TenantAdmin → 404. Story 6, §8, §8.2 and "Locked": the reader. R23: a TenantAdmin runs the check before a close. §9 and "Still open": the TenantAdmin reader is this spec. History row |
| [ledger-replay.md](ledger-replay.md) | R1: the two reads take `ledger-replays.read`; the POST keeps `tenants.manage`. R37, R38: a TenantAdmin sends no `tenantId` and reads the caller's Tenant. Story 7, §2 Out, §8, §8.2, §9 and "Still open": the reader. A History section with its first row |
| [backdated-entries.md](backdated-entries.md) | R31: the records are read by a SystemAdmin and by a TenantAdmin of the Tenant; the two fields are unchanged. R30: the access of the reads. History row |
| [period-close.md](period-close.md) | R10: a TenantAdmin can read the check before a close; it is still advice. R27: the person who closes can see the fault first. "Found while writing" and "Still open": closed by this spec. History row |
| [closed-day-valuations.md](closed-day-valuations.md) | R18: the check before a close is a TenantAdmin's read too. No rule changes |
| [tenants.md](tenants.md) | The line of the routes under `/tenants/{tenantId}`: the ledger check is read by a TenantAdmin of that Tenant |
| [bff-adviser-portal.md](bff-adviser-portal.md) | §8.3: the prefix `/ledger-replays`, and the check under `/tenants`. History row |
| [back-office-ledger.md](../backoffice/back-office-ledger.md) | "Found while writing" and "Still open": the firm reads its own check. No page changes |
| [api-design.md](../api-design.md) | §3.1: the two permissions. §3: the scope of a TenantAdmin. §6: the policy of the two catalog rows. §7.3 and §7.19: the access. Change log |
| [glossary.md](../glossary.md) | "Ledger check": a read by a SystemAdmin or a TenantAdmin of the Tenant. "Ledger repair": still a SystemAdmin's. No new term |
| [features/README.md](README.md), [future-plans.md](../future-plans.md) §9, [README.md](../README.md) | Status: LF4 accepted |

---

## 13. Suggested commits

Removed when the slice landed (2026-12-01). The commits are in git.

---

## 14. History

What changed in this file after it was accepted. The text of each change is in git (`git log -p -- docs/features/tenant-admin-ledger-reads.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-12-25 | [managed-funds.md](managed-funds.md) | R4: the reads cover the fund accounts of the Tenant, and a line names the managed fund. Accepted, not landed |
