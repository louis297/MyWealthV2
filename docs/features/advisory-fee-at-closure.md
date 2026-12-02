---
title: Advisory fee at account closure
status: accepted
phase: 3
language: en
owner: ""
created: 2026-12-02
last_updated: 2026-12-02
related:
  - ../roadmaps/advisory-fee-roadmap.md
  - ../future-plans.md
  - advisory-fee-accrual.md
  - advisory-fee-collection.md
  - account-closure.md
  - interest-run.md
  - withdrawals.md
  - valuation-run.md
  - accounts.md
  - in-kind-transfers.md
  - transaction-source.md
  - bank-reconciliation.md
  - period-close.md
  - bff-adviser-portal.md
  - bff-customer-portal.md
  - ../adviser-portal/adviser-portal-dashboard.md
  - ../adr/0020-account-custody-mode.md
  - ../adr/0021-outside-parties-behind-ports.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../glossary.md
---

# Advisory fee at account closure

Step 3 of [advisory-fee-roadmap.md](../roadmaps/advisory-fee-roadmap.md) §8. It covers roadmap item **AF3** and writes the decision **D10** as rules, with the closure half of **D6**. It answers the part of the open question **Q6** that AF1 left: what a closure collects. It builds on [advisory-fee-collection.md](advisory-fee-collection.md) (AF2), which bills a calendar month and collects it, and on [account-closure.md](account-closure.md), whose request already posts the interest accrued so far before it works out the payout ([interest-run.md](interest-run.md) R33). Every page is roadmap item AF4.

When an account closure is requested, the platform takes the advisory fee before it works out the payout. Under the lock of the request it accrues the Account through its last stored valuation, bills every accrual row that is not billed yet as one advisory fee charge, whatever its month, and collects every unpaid charge from the cash. The payout is what is left. When the cash does not cover the fee, the closure is refused, unless a TenantAdmin asks for the part that cannot be collected to be waived; the closure then waives it and keeps the amount. The refusal of advisory-fee-collection R21 (no closure while a fee is unpaid) goes.

New: columns on `AdvisoryFeeRuns` and `AccountClosures` in script `0072_advisory_fee_at_closure.sql`; advisory fee run trigger `AccountClosure` (2) with the run's Account; the optional field `waiveAdvisoryFee` on `POST /accounts/{accountId}/closures`; `advisoryFeeCollected` and `advisoryFeeWaived` on the closure item; `accountId` on the advisory fee run item; `billable` on the accrual row item. No new table, route, permission, `TransactionType`, fee kind, source kind, reconciliation item kind, problem code, job, queue, port, setting, domain event or simulator change. No portal page.

**Status is `accepted` (2026-12-02), landed 2026-12-02.** It is a build contract. The thirteen points of §11 were confirmed as recommended on 2026-12-02.

Notes from landing:

- §5: `AdvisoryFeeRun.Start` takes the Account as an optional last parameter, `accountId`. `AccountClosure.StartWithPayout` and `CompleteAtOnce` take `advisoryFeeCollected` (and `CompleteAtOnce` also `advisoryFeeWaived`) as optional parameters after `publicId`, `0` by default.
- §6.1: the new constraints are `FK_AdvisoryFeeRuns_Accounts_TenantId_AccountId`, `CK_AdvisoryFeeRuns_Account`, `CK_AccountClosures_AdvisoryFeeCollected`, `CK_AccountClosures_AdvisoryFeeWaived` and `CK_AccountClosures_WaivedWithoutPayout`.
- §7: `IAccountAdvisoryFee.ChargeAtClosureAsync` runs the private accrue, bill and collect steps of `AccountAdvisoryFee` that the daily run uses. The bill step takes the billing date, which a closure leaves out, and the collect step takes the reserved cash, `0` at a closure. It returns `ClosureFee` with the counts of R6, the amount collected and the unpaid fee left. `RequestAccountClosure` saves the run before the step, because its rows and its charge name it, and removes it again when the step wrote nothing (R6). The 403 of R1 is checked first, before the idempotency record is looked up. The request hash includes `waiveAdvisoryFee` as `false` when it is left out. A failure inside the step (for example a stored valuation missing between `advisoryFeeAccruedThrough` and `valuedThrough`) is thrown and fails the whole request.
- R7: the amount in the message has the currency's decimal places, followed by its code.
- §10: the functional cases are in `Application.FunctionalTests/AccountClosures` (`AdvisoryFeeAtClosureTests`, `UnpaidAdvisoryFeeClosureTests`, `CancelledClosureAdvisoryFeeTests`, `AdvisoryFeeAtClosureReadTests`, with the world `ClosureFeeWorld`) and `AdvisoryFees/GetAdvisoryFeeAccrualsTests`. They run §1.1 in USD on the withdrawals test world, with the days moved back to 2021 as in advisory-fee-collection, and `ValuedThrough` set by the test. `webapi` has no moved clock, so the through date of a closure run is the real last final day, not 18 May. Accrual still stops at `valuedThrough` (R3). Two AF2 tests follow this spec: the rows before a completed closure are tested with a closure written straight to the database, as one before this slice would have left it, and the test of a closing account requests its closure before April is valued, so that its own fee step bills nothing. The domain cases are in `Domain.UnitTests/AdvisoryFees/AdvisoryFeeRunTests` and `Entities/AccountClosureTests`, and the schema cases in `AppliedSchema/AdvisoryFeeAtClosureSchemaTests` and the tenant composite keys. The tests that pinned trigger 2 as unknown now pin 3.
- Not tested as their own case: `unpaidAdvisoryFee` `0` on a closing or a Closed account (R18). It holds through R7 and R8, which are tested.

---

## 1. Summary

```mermaid
sequenceDiagram
  participant P as Adviser or TenantAdmin
  participant API as webapi
  participant DB as MyWealthDbV2
  P->>API: POST /accounts/{id}/closures
  Note over API,DB: one database transaction under the Account lock
  API->>DB: the checks of account-closure R3, R5, R6
  API->>DB: interest accrued through yesterday, posted (interest-run R33)
  API->>DB: advisory fee accrued through valuedThrough
  API->>DB: AdvisoryFeeCharges: every row not billed, whatever its month
  API->>DB: Transaction Fee for each unpaid charge, the oldest first
  alt the cash covered the fee
    API->>DB: payout = the cash that is left; withdrawal; the account is closing
  else a part is left and waiveAdvisoryFee is true (TenantAdmin)
    API->>DB: the part is waived; nothing to pay out; the account is Closed
  else a part is left
    API-->>P: 400, nothing written
  end
```

| | After AF2 | After this slice |
| --- | --- | --- |
| The accruals of the month an account is closed in | Never billed (advisory-fee-collection R6) | Billed by the closure as one charge, through the last stored valuation |
| An unpaid fee when a closure is requested | The closure is refused until it is collected or waived | The closure collects it from the cash, before the payout |
| The cash does not cover the fee | — | Refused; a TenantAdmin may close the account with `waiveAdvisoryFee`, and the closure waives what is left |
| The payout | The whole cash balance, after the interest | The cash balance after the interest and after the fee |
| The record of a closure | Cash at request, payout, write-off | Also the advisory fee it collected and the fee it waived |
| The source of the `Fee` Transactions of a closure | — | An advisory fee run with trigger `AccountClosure`, for that one Account and the requester |
| A row that was never billed | Told from the date of the closure | `billable` `false` on the accrual row |

The rule that distinguishes this slice: a Custodial account never closes while it owes the firm. The fee is settled in the same database transaction that fixes the payout: collected from the cash, or given up on record by a person who may give it up.

### 1.1 Worked example

One Tenant. Its schedule for NZD is 1.00 % from 0 and 0.75 % from 500,000, in effect from Thursday 1 April 2027, as in advisory-fee-collection §1.1. It has no interest rate schedule, so the interest step of a closure posts nothing. All accounts are Custodial, in NZD, and hold nothing but cash unless said. All days are UTC days. The valuation run is at 13:00 UTC and the advisory fee run at 13:30 UTC, both through the last final day. The figures of this section are the tests of §10.

**Account G: a closure with a payout.** G holds 200,000.00 of cash. Each day of April accrues 5.47945205. On Sunday 2 May the daily run bills April as charge G1 (164.38) and collects it, so G holds 199,835.62 from then on.

| Days | Count | Stored total | Accrual of each day | Sum |
| --- | --- | --- | --- | --- |
| Sat 1 May | 1 | 200,000.00 | 5.47945205 | 5.47945205 |
| Sun 2 – Tue 18 May | 17 | 199,835.62 | 5.47494849 | 93.07412433 |

| When | What happens | Cash | Unpaid |
| --- | --- | --- | --- |
| Wed 19 May 13:30, run through Mon 17 May | G is accrued through 17 May. Nothing to bill: May is not over | 199,835.62 | 0.00 |
| Thu 20 May 13:10 | An Adviser requests the closure with a verified bank account. The valuation run of 13:00 has stored Tuesday 18 May; the fee run of 13:30 has not run yet. The fee step accrues 18 May, bills 1 to 18 May as charge G2 (18 days, accrued 98.55357638, amount **98.55**, average value 199,844.7522) and posts a `Fee` Transaction of −98.55. The payout is 199,737.07. The withdrawal is `Requested` and G is closing | 199,737.07 | 0.00 |
| Thu 20 May 13:30 | The daily run skips G: it is closing | 199,737.07 | 0.00 |
| Mon 24 May | The withdrawal was approved on Friday. The bank pays, the payout is posted and G is Closed | 0.00 | 0.00 |

The closure of G reads `cashBalanceAtRequest` 199,737.07, `advisoryFeeCollected` 98.55, `advisoryFeeWaived` 0 and `payoutAmount` 199,737.07. Its fee step is stored as an advisory fee run with trigger `AccountClosure`: through 18 May, 1 day accrued, 1 charge, 1 collection. Wednesday 19 to Monday 24 May are never accrued (R12).

**Account H: the cash does not cover the fee.** H paid April in full. From 1 May it holds 100,000.00 of securities at a price that does not move, and 3.00 of cash. On Monday 17 May all its securities are transferred out in kind.

| Days | Count | Stored total | Accrual of each day | Sum |
| --- | --- | --- | --- | --- |
| Sat 1 – Sun 16 May | 16 | 100,003.00 | 2.73980822 | 43.83693152 |
| Mon 17 – Tue 18 May | 2 | 3.00 | 0.00008219 | 0.00016438 |

| When | What happens |
| --- | --- |
| Thu 20 May 13:10 | An Adviser requests the closure. The fee step would bill 1 to 18 May as 43.84 and collect 3.00. 40.84 would be left → 400 `errors.AccountId`: `The cash of this account does not cover its advisory fee: 40.84 NZD would be left unpaid. A firm administrator can close the account and waive it.` Nothing is written: no row of 18 May, no charge, no Transaction |
| Thu 20 May 13:30, run through Tue 18 May | The daily run accrues 18 May. Nothing to bill, nothing to collect |
| Thu 20 May 14:00 | The Adviser sends the request again with `waiveAdvisoryFee` `true` → 403 |
| Fri 21 May 02:00 | A TenantAdmin requests the closure with `waiveAdvisoryFee` `true`. The fee step bills 1 to 18 May as charge H1 (18 days, accrued 43.83709590, amount **43.84**, average value 88,891.8889), posts a `Fee` Transaction of −3.00 and waives the 40.84 that is left, with the note `Not collected when the account was closed.` Nothing is left to pay out. H is Closed at once |

The closure of H reads `cashBalanceAtRequest` 0.00, `advisoryFeeCollected` 3.00, `advisoryFeeWaived` 40.84 and `payoutAmount` 0. H1 reads `collectedAmount` 3.00, `waivedAmount` 40.84 and `unpaidAmount` 0.

**Account J: the closure is cancelled.** J is G again, with charge J1 for April and J2 (98.55) from the same request on Thursday 20 May. On Friday 21 May at 03:00 a TenantAdmin rejects the withdrawal.

| When | What happens |
| --- | --- |
| Fri 21 May 03:00 | The closure is `Cancelled` (`WithdrawalRejected`). J is Open with 199,737.07. J2 and its Transaction stay |
| Fri 21 May 13:30, run through Wed 19 May | J is accrued for 19 May (5.47494849, on 199,835.62). The runs go on daily |
| Wed 2 Jun 13:30, run through Mon 31 May | May is accrued in full. The rows of 20 to 31 May are 12 × 5.47224849, on 199,737.07. Charge J3: 19 to 31 May, 13 days, accrued 71.14193037, amount **71.14**, average value 199,744.6508, collected. Cash 199,665.93 |

**Account K: rows from before an earlier closure.** K was closed on Monday 12 April by a closure that took no fee, as a closure did before this slice. Its ten rows of 1 to 10 April (10 × 1.36986301 = 13.69863010, on 50,000.00) were never billed. It is reopened on Monday 3 May and 50,000.00 is paid in. On Thursday 20 May at 13:10 its closure is requested: the fee step accrues 18 May and bills 3 to 18 May as charge K1 (16 days, accrued 21.91780816, amount **21.92**), collected. The payout is 49,978.08. The ten rows of April stay as they are: they have no charge, and their `billable` is `false`.

**Account L: an amount that rounds to nothing.** L holds 1.00 of cash and nothing else, as account D of advisory-fee-collection §1.1. Its closure is requested on Thursday 20 May at 13:10. The fee step accrues 18 May. Its 48 rows of 1 April to 18 May sum to 0.00131520, which rounds to 0.00: no charge and no Transaction. The run of the fee step is stored with one day accrued. The payout is 1.00. When the closure completes, the rows are never billed.

What the example shows:

- **The fee is taken before the payout is fixed** (R2, R8). G is paid 199,737.07, not 199,835.62.
- **A closure bills a part month** (R4). G2 is 1 to 18 May. A daily run would have billed May on 2 June.
- **The closure accrues what the daily run has not** (R3). At 13:10 the day of 18 May is stored and not accrued yet.
- **The days after the last stored valuation are not charged** (R3, R12). G pays nothing for 19 to 24 May.
- **A closure never waives by itself** (R7). H is refused until a TenantAdmin says the 40.84 is given up.
- **A refused request writes nothing** (R7). The row of 18 May is stored by the daily run, not by the refused request.
- **A cancelled closure keeps what it collected** (R11). J2 was owed for days that had passed. The rest of May is a second charge.
- **Rows before a completed closure are never billed** (R13). K is not charged in May for a time before its first payout.

---

## 2. Scope

**In**

- Domain: `AdvisoryFeeRunTrigger.AccountClosure`; `AdvisoryFeeRun.AccountId`; `AccountClosure.AdvisoryFeeCollected` and `AdvisoryFeeWaived`
- Application: `AccountAdvisoryFee` gains the fee step of a closure; `RequestAccountClosure` calls it after the interest step, refuses or waives, and works out the payout from what is left; the refusal of advisory-fee-collection R21 is removed; the closure, run and accrual reads map the new fields
- Infrastructure: EF mappings
- Script: `database/schema/0072_advisory_fee_at_closure.sql`
- HTTP (`webapi`): the request field and the item fields of §8
- Tests listed in §10

**Out**

- Every page (roadmap AF4). The Adviser Portal pages are [adviser-portal-advisory-fees.md](../adviser-portal/adviser-portal-advisory-fees.md)
- A fee for the days after the last stored valuation, the days an account is closing, and the days it was Closed (roadmap Q6; R12)
- A fee step when a closure completes. Nothing is owed by then (R10)
- A preview of what a closure would collect
- Reversing or refunding a fee when a closure is cancelled (R11)
- Billing the rows of an earlier closure when an account is closed again (R13)
- Waiving part of what is left, and a note typed by the TenantAdmin for the waiver. The closure's memo says why the account is closed
- Selling or moving holdings to pay the fee. The account holds nothing when it is closed (account-closure R6)
- A check of the unpaid fee on an in-kind transfer out (§11, found while writing)
- GST, a minimum fee, the fee sweep (roadmap §6)
- Any change to the daily run, the accrual rules, the billing period or the collection rules of AF1 and AF2 for an account that is not being closed
- External accounts: they have no account closure and no advisory fee

---

## 3. Stories

1. As the platform I take the advisory fee an account owes before I pay its balance out, so that a closure never pays out cash that is owed to the firm.
2. As an Adviser I close my Customer's account in one step, also when a fee is unpaid or the month is not billed yet.
3. As an Adviser I am told how much would be left unpaid when the cash does not cover the fee, and nothing is written.
4. As a TenantAdmin I close such an account and give up what cannot be collected, in one request, and the waiver is on record with my name.
5. As a Customer I see on the closure what was taken as advisory fee before my payout, and what was waived.
6. As a TenantAdmin or a SystemAdmin I see the fee step of each closure among the advisory fee runs, with its Account.
7. As an Adviser or a Customer I see which accrued days will never be charged.
8. As a firm I cannot read another firm's closures or runs, and an Adviser cannot close or read the account of another Adviser's Customer (404).

---

## 4. Rules

### 4.1 Access

| ID | Rule |
| --- | --- |
| R1 | **Access.** No new permission and no new route. `POST /accounts/{accountId}/closures` keeps `account-closures.request` (TenantAdmin, Adviser) and the scope of account-closure R1. The new body field `waiveAdvisoryFee` is optional, `true` or `false`, default `false`. `true` from a caller who does not hold `advisory-fee-charges.waive` (TenantAdmin only, advisory-fee-collection R1) → 403, whatever the Account owes; so an Adviser never sends it. The closure reads keep `account-closures.read`, the run reads `advisory-fee-runs.read`, and the accrual reads `accounts.read`, each with the scope it has today. Missing / dead Bearer → 401, never 302. A disabled current tenant → 403. An Account of another Tenant, of an unassigned Customer or of another Customer, or a missing id → 404. Path `{id}` and JSON `id` are PublicIds. |

### 4.2 The fee step of a closure

| ID | Rule |
| --- | --- |
| R2 | **Where it runs** (roadmap D10). The request of an account closure (account-closure R2–R9) gains a fee step. It runs after the checks of account-closure R3, R5 and R6 and after the interest step (interest-run R33), and before the payout is worked out (account-closure R7), under the same Account lock and in the same database transaction. So the fee is collected from a cash balance that already holds the final interest, and the payout is worked out from a cash balance the fee has left. The step does three things in order: accrue (R3), bill (R4), collect (R5). They are the three steps of a daily run for one Account (advisory-fee-collection R23), with the differences R3 and R4 name. A failure of the step fails the request, and nothing is written. |
| R3 | **Accrue.** The Account is accrued through the last final day (`ValuationRules.LastFinalDay`, valuation-run R4) as in advisory-fee-accrual R17: every day after `advisoryFeeAccruedThrough` up to its `valuedThrough`, on the stored valuation of the day, at the schedule of the day. So the step stores the rows a daily run would have stored by then, and no other. It reads no live valuation, no price and no ledger leg (roadmap P1). A day after `valuedThrough` is not accrued: at the request these are yesterday, today, and the day before yesterday while its valuation is not stored yet. A Tenant with no schedule in the Account's currency accrues nothing. |
| R4 | **Bill.** The step takes every accrual row of the Account that has no charge and may be billed (R13), **whatever its month**: the billing date of advisory-fee-collection R3 is not applied. From there advisory-fee-collection R4 and R5 hold as they are: `amount = Round(the sum of the rows, dp, AwayFromZero)`; with no row, or an amount of `0`, no charge is written and the rows stay; otherwise one advisory fee charge is written and every row is stamped with it. Its `periodFrom` and `periodTo` are the earliest and the latest day of its rows, so the charge of a closure usually ends in the middle of a month. The run that billed it is the run of R6. |
| R5 | **Collect.** Advisory-fee-collection R8–R11 hold as they are. The collectable cash is the cash `SUM` rounded down to the currency's `DecimalPlaces`: nothing is reserved, because account-closure R5 refuses a closure with an open withdrawal or a live order. For each charge of the Account with an unpaid part, the oldest first, the step posts one `Fee` Transaction of the lower of the unpaid part and the cash that is left. That covers the charge of R4 and every charge an earlier run left unpaid. The Transaction is as advisory-fee-collection R10: type `Fee`, one `Fee` cash leg of kind `Advisory` naming its charge, `bookedAt` the platform time, memo `Advisory fee`. Its source is `AdvisoryFeeRun` with the PublicId of the run of R6, and its `CreatedBy` is the requester. |
| R6 | **The run of a closure.** `AdvisoryFeeRunTrigger` gains `AccountClosure = 2`. When the fee step stores an accrual row, writes a charge or posts a Transaction, the platform also stores an advisory fee run: trigger `AccountClosure`, the Account, the requester as the person, the through date of R3 (the last final day), start and end at the time of the request, `accountsProcessed` 1, `accountsFailed` 0, and `daysAccrued`, `daysIncomplete`, `chargesCreated` and `collectionsPosted` as the step did them. It is the run of those rows and of that charge, and the source of those Transactions (roadmap P7), as an interest run with trigger `AccountClosure` is for the final interest (interest-run R33). A fee step that writes none of the three stores no run. A run with another trigger names no Account. A refused request stores nothing, the run included. |
| R7 | **What the cash does not cover** (roadmap D6). Let `left` be the unpaid advisory fee of the Account after R5 (advisory-fee-collection R15). `left` is above 0 only when the collectable cash ran out. `left = 0`: the request goes on, and `waiveAdvisoryFee` is not used. `left > 0` and `waiveAdvisoryFee` is not `true` → 400 `errors.AccountId` with the message `The cash of this account does not cover its advisory fee: 40.84 NZD would be left unpaid. A firm administrator can close the account and waive it.` The whole database transaction is rolled back: the rows, the charge, the `Fee` Transactions and the interest posting of this request are not written, and no idempotency record is kept. `left > 0` and `waiveAdvisoryFee` is `true` (a TenantAdmin, R1): for each charge with an unpaid part the platform adds the whole part to its `waivedAmount` and stores the note `Not collected when the account was closed.`, the requester and the time, as `AdvisoryFeeCharge.Waive` does for a waiver by hand (advisory-fee-collection R22). No Transaction is written: the amount was never in the ledger. A closure never waives without the field. |
| R8 | **The payout comes after the fee.** Account-closure R7 works out `S`, the payout `P` and the remainder from the cash `SUM` after the fee step. `cashBalanceAtRequest` is that `S`: the cash after the interest and after the fee. Account-closure R8 and R9 go on from there unchanged. When `left > 0` the collectable cash was taken in full, so `P = 0`: a closure that waives has no payout and completes at once (account-closure R9), with its remainder written off as today. A closure with a payout has nothing left unpaid and waives nothing. A fee that takes the whole collectable cash exactly also leaves `P = 0`, with nothing waived; the Account is then closed at once, without a withdrawal and without an approval. |
| R9 | **The refusal of AF2 goes.** The refusal that advisory-fee-collection R21 added to account-closure R5 (`This account has an unpaid advisory fee of … It must be collected or waived before the account can be closed.`) is removed. An unpaid fee no longer stops a request: R5 collects it, and R7 says what happens to the part the cash does not cover. Accruals that are not billed do not stop a closure either, as before; R4 now bills them. |

### 4.3 After the request

| ID | Rule |
| --- | --- |
| R10 | **A closing account owes nothing.** A closure is `InProgress` only with a payout (account-closure R11), and a closure with a payout left nothing unpaid (R8). While the Account is closing the daily run skips it: no day is accrued, nothing is billed and nothing is collected (advisory-fee-accrual R18, advisory-fee-collection R21, both unchanged). So the unpaid advisory fee of a closing account is 0 until its closure ends, and the completion of account-closure R17 needs no fee step. The waive route of advisory-fee-collection R22 answers 400 on a closing account, because nothing is unpaid. |
| R11 | **A cancelled closure.** When a closure ends with its withdrawal (account-closure R20), everything the fee step wrote stays: the rows, the charge, the `Fee` Transactions and the run. The fee was owed for days that had passed, whether or not the Account closes. The Account is Open again, and the next daily run accrues it from the day after its `advisoryFeeAccruedThrough`, the days it was closing included (advisory-fee-accrual R18). The rows of the rest of the month are billed with the month, as a second charge for that month. No flow reverses a `Fee` Transaction of a closure (advisory-fee-collection R12). A closure that waived is never cancelled: it completed at once (R8). |
| R12 | **A completed closure, and the days it does not charge** (roadmap Q6). A closure charges through the Account's `valuedThrough` at the request and no further. Advisory-fee-accrual R19 holds as it is: no day up to and including the UTC date on which the closure completed is accrued afterwards. So these days are never charged: the days between `valuedThrough` and the request (at most two), the day of the request, and the days the payout was on its way. On all of them the Account held cash only (account-closure R6, R12). The firm gives them up; a closing account earns no interest for the same days (account-closure R11). |
| R13 | **Rows that are never billed.** Advisory-fee-collection R6 holds as it is, and R4 follows it: an accrual row of a day on or before the UTC date on which the Account's latest account closure completed is never billed, by a daily run or by a later closure. From this slice on such rows are of two kinds: the rows of an Account that was closed before this slice landed (roadmap AF3, "Also decide"), and rows whose sum rounded to `0` when their closure was requested. A reopened account is billed for the days after its latest completed closure only. The rows stay as stored (advisory-fee-accrual R16), they do not count in `accruedAdvisoryFee` (advisory-fee-collection R26), and the accrual row item says so (R16). |

### 4.4 Reads

| ID | Rule |
| --- | --- |
| R14 | **Closure item.** The item of account-closure R25 gains `advisoryFeeCollected` (the sum of the `Fee` Transactions the request posted, `0` when none) and `advisoryFeeWaived` (the sum the request waived by R7, `0` when none), both in the Account's currency. `cashBalanceAtRequest` is the cash after the interest and the fee (R8), so the cash before the fee is `cashBalanceAtRequest + advisoryFeeCollected`. A closure requested before this slice reads `0` for both. Every caller who can read the closure sees them, the Customer included. The `closure` object on the account item (account-closure R27) does not change. |
| R15 | **Run item.** `trigger` may be `AccountClosure`, also in the `trigger` filter of `GET /fees/advisory-runs` (advisory-fee-accrual R28). The item gains `accountId`: the Account of a run with trigger `AccountClosure`, `null` on every other run. `ranBy` is the requester. `throughDate` is the last final day at the request. `billingDate` (advisory-fee-collection R30) equals `throughDate` on such a run: a closure bills every accrued day. `totals` is summed on read as for any run. |
| R16 | **Accrual row item.** The item of `GET /accounts/{accountId}/advisory-fee-accruals` (advisory-fee-accrual R26, advisory-fee-collection R28) gains `billable`: `true` while the row has no charge and may still be billed; `false` once it has a charge, and `false` on a row that will never be billed (R13). So a row with `chargeId` `null` and `billable` `false` is a day that was accrued and never charged. The filter `billed` keeps its meaning (`chargeId` set or not). The sum of the rows with `billable` `true` is `accruedAdvisoryFee`. |
| R17 | **Charge item.** No new field. A charge that a closure waived reads as any waived charge (advisory-fee-collection R27): `waiver` is `{ amount, note, waivedBy, waivedAt }` with the note of R7, the requester and the time of the request; a Customer sees no `note` and no `waivedBy`. `runId` of a charge that a closure billed is the run of R6. |
| R18 | **Other readers: unchanged.** A `Fee` Transaction of a closure is read as any `Fee` Transaction: `source` is `{ "kind": "AdvisoryFeeRun", "id": "<run PublicId>" }` (advisory-fee-collection R29); it counts in the known difference `AdvisoryFees` of the bank reconciliation, which is summed by type and fee kind and not by run (advisory-fee-collection R31); the Customer Transactions Report prints it (advisory-fee-collection R32). It is booked at the platform time, which is in the open period ([period-close](period-close.md) R16). The withdrawal of a closure is an ordinary withdrawal of the payout after the fee. The account item of a closing or Closed account reads `unpaidAdvisoryFee` `0`. |
| R19 | **Reads only.** R14–R18 write nothing, take no lock and take no `Idempotency-Key`. |

Policies: none new. `account-closures.request`, `account-closures.read`, `advisory-fee-charges.waive`, `advisory-fee-runs.read` and `accounts.read` (existing). Grants: unchanged.

---

## 5. Domain

| Type | Kind | Change |
| --- | --- | --- |
| `AdvisoryFeeRunTrigger` | Enum (existing) | Add `AccountClosure = 2` |
| `AdvisoryFeeRun` | Aggregate (existing) | `AccountId?`: set if and only if the trigger is `AccountClosure`. `Start` takes it and refuses a closure run without an Account or a person, and an Account on another trigger (R6) |
| `AccountClosure` | Aggregate (existing) | `AdvisoryFeeCollected`, `AdvisoryFeeWaived`, both `≥ 0`. `StartWithPayout` takes the collected amount and no waived amount; `CompleteAtOnce` takes both. They never change afterwards (R14) |
| `AdvisoryFeeCharge` | Aggregate (existing) | No change. `Bill` takes the rows it is given, `Collect` and `Waive` are as they are (R4, R5, R7) |
| `AdvisoryFeeAccrual`, `Transaction`, `TransactionSource`, `AvailableCash`, `ClosureAmounts`, `BillingPeriod` | Existing | No change. `AvailableCash.Collectable` is given reserved cash of `0` |

```text
POST /accounts/{id}/closures, one database transaction under the Account lock
  the checks of account-closure R3, R5, R6          (no refusal for an unpaid fee any more, R9)
  interest through yesterday, posted                 (interest-run R33)

  the fee step                                       (R2)
    accrue through min(last final day, ValuedThrough)                             (R3)
    rows   = the accrual rows with no charge and a day after the latest completed closure
    amount = Round(sum(rows.Amount), dp)                                          (R4)
    amount > 0 -> charge; stamp the rows
    left   = floor to dp (cash SUM)                                               (R5)
    for each charge with Unpaid > 0, oldest first, while left > 0:
        c = min(charge.Unpaid, left);  post Fee Transaction of -c;  charge.Collected += c;  left -= c
    a row, a charge or a Transaction was written -> run: AccountClosure, the Account, the requester   (R6)

  unpaid = sum of Unpaid of the Account's charges                                 (R7)
    unpaid > 0, waiveAdvisoryFee not true -> 400, roll back
    unpaid > 0, waiveAdvisoryFee true     -> each charge.Waive(requester, note, now)

  S = cash SUM;  P = floor to dp (S)                                              (R8)
    P > 0 -> withdrawal of P, closure InProgress      (collected, waived 0)
    P = 0 -> write off S, close, closure Completed    (collected, waived)
```

Invariants:

- A closing account and a Closed Custodial account have no unpaid advisory fee. Held by R7 and R8 at the request, and by the daily run, which skips both.
- A closure with `AdvisoryFeeWaived` above 0 has no payout. Held by R8 and a CHECK.
- A closure's `AdvisoryFeeCollected` equals the sum of the `Fee` Transactions whose source is the run of its fee step; with no such run it is 0. Held by R5 and R6 writing them in one database transaction.
- An advisory fee run names an Account if and only if its trigger is `AccountClosure`, and then it has a person. Held by `AdvisoryFeeRun.Start` and CHECKs.
- The invariants of advisory-fee-collection §5 hold unchanged: a row has at most one charge; `0 ≤ CollectedAmount + WaivedAmount ≤ Amount`; a `Fee` Transaction never takes reserved cash.

Domain events: the existing `TransactionPosted`, and `AccountClosed` when the closure completes. None new.

[domain-model.md](../domain-model.md) §8.13 and §8.29 were updated when this spec was accepted.

---

## 6. Database

Forward only. Do not add EF migrations.

### 6.1 Script `0072_advisory_fee_at_closure.sql`

| Table | Change | Index / FK |
| --- | --- | --- |
| `AdvisoryFeeRuns` | Add `AccountId int NULL`. Drop and re-add `CK_AdvisoryFeeRuns_Trigger` as 0–2. Add CHECK `(Trigger = 2 AND AccountId IS NOT NULL) OR (Trigger <> 2 AND AccountId IS NULL)`. `CK_AdvisoryFeeRuns_RanBy` stays: a closure run has a person | FK `(TenantId, AccountId)` → `Accounts`, RESTRICT |
| `AccountClosures` | Add `AdvisoryFeeCollected decimal(18,4) NOT NULL DEFAULT 0` and `AdvisoryFeeWaived decimal(18,4) NOT NULL DEFAULT 0`; CHECK each `≥ 0`; CHECK `AdvisoryFeeWaived = 0 OR PayoutAmount = 0` | none |

No back-fill. Every existing run keeps its trigger and gets `AccountId` `NULL`. Every existing closure gets `0` for both amounts, which is what it collected and waived. No index is added: the runs of an Account are found through its closures, and the run list is read by Tenant and start time as today.

[database-design.md](../database-design.md) §9, §11.13 and §11.25 were updated when this spec was accepted.

---

## 7. Application use cases

| Kind | Name | Change |
| --- | --- | --- |
| Service | `AccountAdvisoryFee` (existing) | Gains the fee step of a closure behind `IAccountAdvisoryFee`: accrue (R3), bill without the billing date (R4), collect (R5), for an Account its caller has locked, inside the caller's database transaction. It throws on a failure instead of returning it, and returns the counts of R6, the amount collected and the amount left unpaid. `AccrueThroughAsync`, which the daily run calls, does not change |
| Command | `RequestAccountClosure` (existing) | Takes `waiveAdvisoryFee` and answers 403 when the caller may not waive (R1). The refusal of advisory-fee-collection R21 is removed (R9). After the interest step it starts the run of R6, calls the fee step, refuses or waives (R7), keeps or drops the run (R6), and works out the payout from the cash that is left (R8). It passes the two amounts to the closure. The request hash of its idempotency record includes `waiveAdvisoryFee` |
| Service | `AccountClosureCompletion` (existing) | No change (R10) |
| Service | `RunAdvisoryFees`, `AdvisoryFeeRunJob` (existing) | No change |
| Query | `GetAccountClosures`, `GetAccountClosureById` (existing) | Map `advisoryFeeCollected`, `advisoryFeeWaived` (R14) |
| Query | `GetAdvisoryFeeRuns`, `GetAdvisoryFeeRunById` (existing) | `accountId`; the trigger `AccountClosure` in the item and the filter; `billingDate` of such a run (R15) |
| Query | `GetAdvisoryFeeAccruals` (existing) | `billable` (R16), from the latest completed closure as `accruedAdvisoryFee` reads it |

Where each rule lives:

| Rule | Where |
| --- | --- |
| The three steps and their order (R2–R5) | `AccountAdvisoryFee`, sharing its accrue and collect steps with the daily run |
| Which rows a closure bills (R4, R13) | `AccountAdvisoryFee`: the rows of the daily bill step without the billing date |
| The run and when it is stored (R6) | `RequestAccountClosure`, `AdvisoryFeeRun.Start` |
| Who may waive (R1, R7) | `RequestAccountClosure`, from the caller's permissions |
| Waive all that is unpaid of a charge (R7) | `AdvisoryFeeCharge.Waive` |
| The payout after the fee (R8) | `RequestAccountClosure`, `ClosureAmounts.Split` on the cash `SUM` read after the fee step |
| The amounts of the record (R14) | `AccountClosure` |

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| POST | `/accounts/{accountId}/closures` | unchanged | 201 `{ id }`; body may have `waiveAdvisoryFee` | adds 400 `errors.AccountId` when the cash does not cover the fee (R7) and 403 for `waiveAdvisoryFee` without the permission (R1); no longer 400 for an unpaid fee (R9) |
| GET | `/accounts/{accountId}/closures`, `/accounts/{accountId}/closures/{id}` | unchanged | item has `advisoryFeeCollected`, `advisoryFeeWaived` | — |
| GET | `/fees/advisory-runs`, `/fees/advisory-runs/{id}` | unchanged | `trigger` may be `AccountClosure`; item has `accountId` | — |
| GET | `/accounts/{accountId}/advisory-fee-accruals` | unchanged | item has `billable` | — |

### 8.1 Bodies

Request (H of §1.1, by a TenantAdmin; `Idempotency-Key` header):

```json
{
  "memo": "Customer moved to another provider, holdings transferred out on 17 May",
  "waiveAdvisoryFee": true
}
```

Closure item of G, read on Thursday 20 May (other fields as account-closure §8.1):

```json
{
  "id": "<closure publicId>",
  "status": "InProgress",
  "requestedAt": "2027-05-20T13:10:00Z",
  "currency": "NZD",
  "cashBalanceAtRequest": 199737.07,
  "advisoryFeeCollected": 98.55,
  "advisoryFeeWaived": 0,
  "payoutAmount": 199737.07,
  "withdrawalId": "<withdrawal publicId>",
  "writeOffAmount": null,
  "completedAt": null
}
```

Closure item of H: `"status": "Completed"`, `"cashBalanceAtRequest": 0.00`, `"advisoryFeeCollected": 3.00`, `"advisoryFeeWaived": 40.84`, `"payoutAmount": 0`, `"nominatedBankAccount": null`, `"withdrawalId": null`, `"completedAt": "2027-05-21T02:00:00Z"`.

Charge item of H1 (other fields as advisory-fee-collection §8.1): `"periodFrom": "2027-05-01", "periodTo": "2027-05-18", "days": 18, "averageValue": 88891.8889, "accruedAmount": 43.83709590, "amount": 43.84, "collectedAmount": 3.00, "waivedAmount": 40.84, "unpaidAmount": 0` and

```json
"waiver": {
  "amount": 40.84,
  "note": "Not collected when the account was closed.",
  "waivedBy": { "id": "<user publicId>", "name": "Tina Admin" },
  "waivedAt": "2027-05-21T02:00:00Z"
}
```

Run item of the fee step of G's closure:

```json
{
  "id": "<run publicId>",
  "throughDate": "2027-05-18",
  "billingDate": "2027-05-18",
  "trigger": "AccountClosure",
  "ranBy": { "id": "<user publicId>", "name": "Alex Adviser" },
  "accountId": "<account publicId>",
  "startedAt": "2027-05-20T13:10:00Z",
  "completedAt": "2027-05-20T13:10:00Z",
  "accountsProcessed": 1,
  "accountsFailed": 0,
  "daysAccrued": 1,
  "daysIncomplete": 0,
  "chargesCreated": 1,
  "collectionsPosted": 1,
  "totals": [
    { "currency": "NZD", "daysAccrued": 1, "amount": 5.47494849, "chargedAmount": 98.55, "collectedAmount": 98.55 }
  ]
}
```

Accrual rows of K, `GET /accounts/{accountId}/advisory-fee-accruals?to=2027-05-03`, read after its second closure was requested:

```json
{
  "items": [
    { "date": "2027-05-03", "value": 50000.00, "complete": true, "ratePercent": 1.0000, "scheduleId": "<schedule publicId>", "amount": 1.36986301, "chargeId": "<K1 publicId>", "billable": false },
    { "date": "2027-04-10", "value": 50000.00, "complete": true, "ratePercent": 1.0000, "scheduleId": "<schedule publicId>", "amount": 1.36986301, "chargeId": null, "billable": false }
  ],
  "page": 1,
  "pageSize": 2,
  "totalCount": 11
}
```

### 8.2 Errors

All refusals are ordinary validation (400 with `errors`, no problem `code`) except where named. No new problem code.

| Case | Response |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| `waiveAdvisoryFee` `true` from a caller without `advisory-fee-charges.waive` (an Adviser) | 403 |
| `waiveAdvisoryFee` that is not `true` or `false` | 400 (the JSON reader) |
| The cash does not cover the advisory fee and `waiveAdvisoryFee` is not `true` | 400 `errors.AccountId` (R7) |
| An unpaid advisory fee that the cash covers | No refusal (R9) |
| An Account of another Tenant, of an unassigned Customer or of another Customer; a missing id | 404 |
| Unknown `trigger` filter on the run list | 400 `errors.Trigger`, as today; `AccountClosure` is now known |
| Every other refusal of a closure request | As account-closure §8.2 |

Cross-tenant or wrong-collection id → **404**, not 403. Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these rules.

---

## 9. UI

None in this slice. The pages are roadmap AF4, one page contract per portal. Adviser Portal: [adviser-portal-advisory-fees.md](../adviser-portal/adviser-portal-advisory-fees.md) (accepted 2026-12-02). The Close account page (adviser-portal-dashboard D54) shows the advisory fee that is taken first, worked out as an estimate from `unpaidAdvisoryFee` and `accruedAdvisoryFee` of the account item, and "about" at the payout; the withdrawal it creates shows the amount that is paid. When the estimate leaves part of the fee unpaid, a TenantAdmin can tick the waive option, which sends `waiveAdvisoryFee`; otherwise the page shows the server's message of R7 at the account. The account page shows the fee a closure took and waived (D55). A page that lists the Transactions of an account shows the `Fee` Transaction of a closure as an advisory fee collection. Customer Portal: [customer-portal-advisory-fees.md](../customer-portal/customer-portal-advisory-fees.md) (accepted 2026-12-02): the note of a closing or a closed account names the fee the closure took and waived, from the closure item (R14). Back Office: [back-office-advisory-fees.md](../backoffice/back-office-advisory-fees.md) (accepted 2026-12-02): the runs of account closures, behind "Show account closures".

`bff-adviser-portal` and `bff-customer-portal` already proxy the prefix `/accounts`, and `bff-adviser-portal` the prefix `/fees`. No BFF change.

### 9.1 Seeds and hosting

- `TestSeed`, `DevelopmentSmokeSeeder` and `webapi --seed-demo`: no change.
- AppHost, TestAppHost and VPS: no new setting, secret, key, queue or container. No job changes.
- Simulator: no change. The fee never passes through the bank; the payout is an ordinary payment of a smaller amount.

---

## 10. Tests

Suggested layout; the tests are the executable form of §4.

| Project | Where | Assert |
| --- | --- | --- |
| Domain.UnitTests | `AdvisoryFees/AdvisoryFeeRunTests` | R6: a run with trigger `AccountClosure` has an Account and a person; one without either is refused; an Account on a `Scheduled` or `Manual` run is refused |
| Domain.UnitTests | `Entities/AccountClosureTests` | R8, R14: `StartWithPayout` keeps the collected amount and waives nothing; `CompleteAtOnce` keeps both; a negative amount is refused |
| Application.FunctionalTests | `AccountClosures/AdvisoryFeeAtClosureTests` | §1.1 on the route with a moved clock and stored valuations. G: the row of 18 May, G2 (98.55, 18 days, the average value), the `Fee` Transaction with the requester as `CreatedBy`, the payout of 199,737.07 on the withdrawal, the closure item of §8.1, the run of §8.1, the daily run skipping G, the completion with no fee step. An older unpaid charge and the charge of the closure are collected oldest first, as two Transactions of one run. K: only the rows after the earlier closure are billed. L: no charge, a payout of 1.00, a run with one day and no charge. A Tenant with no schedule: no run, both amounts 0. A request before the valuation run of the day charges through the day before. With an interest rate schedule the interest is posted first and the fee is collected from the cash that holds it (R2–R6, R8, R10, R13) |
| Application.FunctionalTests | `AccountClosures/UnpaidAdvisoryFeeClosureTests` (existing, rewritten) | R7, R9: an unpaid fee that the cash covers no longer refuses the request and is collected. H: the Adviser → 400 with the message, and no row, charge, Transaction, run, interest posting or idempotency record is left; the Adviser with `waiveAdvisoryFee` → 403; a TenantAdmin without the field → 400; a TenantAdmin with it → the closure item and the charge item of §8.1, the Account Closed at once, no withdrawal. A fee that takes the cash exactly: no payout, nothing waived. `waiveAdvisoryFee` with nothing left unpaid changes nothing |
| Application.FunctionalTests | `AccountClosures/CancelledClosureAdvisoryFeeTests` | R11, R12: J after a rejected, a cancelled and a failed withdrawal keeps J2 and its Transaction; the next run accrues 19 May and the days it was closing; J3 on 2 June (71.14, 13 days). After G completes, no day from 19 May on is ever accrued, also after a reopen |
| Application.FunctionalTests | `AdvisoryFees/GetAdvisoryFeeRunsTests`, `GetAdvisoryFeeAccrualsTests` (existing) | R15, R16: the run item of §8.1, the filter `trigger=AccountClosure`, `accountId` `null` on a daily run, a TenantAdmin of another Tenant → 404; `billable` on a row that waits, a billed row and the rows of K, and the sum of the `billable` rows equal to `accruedAdvisoryFee` |
| Application.FunctionalTests | `AccountClosures/` (existing read tests) | R14: both fields on the list and the item; a Customer sees them; a closure requested before this slice reads 0; the two-tenant 404 of the closure reads holds |
| Infrastructure.IntegrationTests | `AppliedSchema/AdvisoryFeeAtClosureSchemaTests.cs`, `TenantCompositeKeysSchemaTests` | The script: the trigger check 0–2; an Account if and only if the trigger is 2; the two amounts `≥ 0`; a waived amount only without a payout; the tenant composite key of the run's Account. The schema test that pinned the old upper bound of the trigger check pins the next value |

No new route, so no new isolation fixture: the two-tenant cases of the closure request, the closure reads, the run reads and the accrual reads cover the new fields. No Simulator.Tests: the simulator does not change. No Application.UnitTests: no permission is added.

---

## 11. Locked in this spec

No new ADR. The fee step calls no outside party ([ADR 0021](../adr/0021-outside-parties-behind-ports.md) rule 10 gives the `bookedAt` of the `Fee` Transaction). [ADR 0020](../adr/0020-account-custody-mode.md) gives roadmap P2: only a Custodial account is charged, and only a Custodial account has an account closure.

| Item | Lock |
| --- | --- |
| Where | In the request of an account closure: after its checks and the interest step, before the payout, under the same lock and in the same database transaction |
| Accrue | Through `valuedThrough`, from stored valuations only; the days after it are not charged |
| Bill | Every row not billed, whatever its month, as one charge |
| Collect | Every unpaid charge, the oldest first, from the whole cash; `Fee` Transactions as AF2 |
| Run | Trigger `AccountClosure` (2) with the Account and the requester; stored when the step wrote a row, a charge or a Transaction |
| Cash short | Refused, unless a TenantAdmin sends `waiveAdvisoryFee`; then the unpaid part of every charge is waived with a fixed note, and the Account closes at once |
| Payout | The cash after the interest and the fee |
| Record | `advisoryFeeCollected`, `advisoryFeeWaived` on the closure |
| Afterwards | No fee step at completion; a cancelled closure keeps what it collected; no day up to a completed closure is charged later; rows before it are never billed |
| Reads | `accountId` on the run item; `billable` on the accrual row |
| AF2 | The refusal of advisory-fee-collection R21 is removed |
| Script | `0072_advisory_fee_at_closure.sql` |
| Permissions, routes, types, kinds, problem codes, jobs, events | None added |

### Points confirmed

Each point was confirmed as recommended on 2026-12-02. The alternatives are kept for the record.

1. **The fee step is in the request, after the interest and before the payout** (R2; roadmap D10). Recommended: it is where the interest step already is (interest-run R33), and it keeps account-closure R16 true: the payout is fixed once, with nothing owed. Alternatives: a fee step when the payout is posted, which needs a second payment or leaves cash on a Closed account; the fee before the interest, which collects from less cash.
2. **A closure charges through `valuedThrough` and not a day further** (R3, R12; roadmap Q6). Recommended: the roadmap's answer. An accrual is always explained by a stored valuation (roadmap P1), and the closure stores exactly the rows a daily run would have. The firm gives up the fee of the last two or three days and of the days the payout is on its way, on an account that holds cash only. Alternatives: accrue the last days from the cash balance in the ledger, which is exact here because the account holds nothing else, and is a second base for an accrual; a live valuation.
3. **The closure bills every row not billed, whatever its month, as one charge** (R4). Recommended: the rule of the final interest (interest-run R33, "whatever its month"), and the reason this item exists: without it the part month is never collected. One charge keeps one `Fee` Transaction for it. Alternatives: one charge per calendar month the rows fall in; bill only complete months and give the rest up.
4. **When the cash does not cover the fee the closure is refused, and a TenantAdmin closes it with `waiveAdvisoryFee`** (R1, R7). Roadmap D6 says a closure "records what it cannot take as waived", for whoever requests it. Recommended: waive only on request, and only for a caller who may waive. AF2 gave waiving to the TenantAdmin alone, under a permission of its own, because the money given up is the firm's (advisory-fee-collection point 11); a closure with no payout needs no second person (account-closure point 3), so without this rule an Adviser alone could give up a fee of any size by closing the account. A refusal first also means no waiver is a surprise: the TenantAdmin reads the amount and then says so. The amount can be large only when the assets left without passing through cash (an in-kind transfer out; see "Found while writing"). Alternatives: waive for every requester, as D6 reads word for word; waive without a field whenever the requester is a TenantAdmin; keep the refusal of AF2 and have the TenantAdmin waive each charge by hand first, which cannot cover the charge the closure itself writes.
5. **The fee step is stored as an advisory fee run with trigger `AccountClosure`** (R6). Recommended: the roadmap's answer and the pattern of interest-run R33. An accrual row, a charge and a `Fee` Transaction each name a run, so the closure needs one, and no new source kind is added. It is stored only when it wrote something, so the run list holds no empty closure runs. Alternatives: source kind `AccountClosure` on the `Fee` Transaction, with rows and a charge that name no run; always store a run.
6. **The closure keeps two amounts, and `cashBalanceAtRequest` stays the cash the payout is worked out from** (R8, R14). Recommended: `S`, `P` and the remainder keep their meaning in account-closure R7, as they did when the interest step was added, and the two new figures say what came off before. Alternatives: `cashBalanceAtRequest` as the cash before the fee; a link from the closure to the run, with the amounts summed on read.
7. **A cancelled closure keeps what the fee step collected** (R11). Recommended: the fee was owed for days that had passed, and a `Fee` Transaction is never reversed (advisory-fee-collection R12). The Customer of a cancelled closure paid a part of the month early. Alternative: reverse the Transactions and reopen the charge when the closure is cancelled.
8. **No fee step at completion** (R10). Recommended: a closing account is frozen (account-closure R12–R16) and owes nothing, and the days it was closing are not charged (roadmap Q6). Alternative: charge the closing days at completion, from a payout that was already paid.
9. **Rows before a completed closure are never billed, also the rows of an account that was closed before this slice** (R13; roadmap AF3 "Also decide"). Recommended: the roadmap's answer, and the rule AF2 already holds (advisory-fee-collection R6, point 14): a reopened account is not billed for a time before its payout. No back-fill and no charge for the past. Alternative: the first closure after a reopen bills them.
10. **`billable` on the accrual row** (R16). The roadmap asks that "the account read says so". Recommended: one derived field on the row, which also makes `accruedAdvisoryFee` the sum of the rows a reader can see. Alternatives: no field, with the reader comparing dates with the closure; a field on the account item with the amount that was never billed.
11. **A waiver by a closure is told by its note and by the closure's amount, with no link between them** (R7, R17). Recommended: the charge already holds who, when and a note, and an Account has few charges. Alternative: a column on the charge that names the closure.
12. **A valuation that is behind does not stop a closure** (R3). An Account whose stored valuations stopped (a failing valuation run) is charged through the last stored day only, and the days after it are lost when the closure completes. Recommended: accept it. Such an account is already reported by the valuation run (`accountsFailed`), and a refusal would leave an Adviser with a closure nobody at the firm can unblock. Alternative: refuse a closure while `valuedThrough` is more than one day behind the last final day.
13. **No page and no preview** (§9). Recommended: roadmap AF4 holds every page of step 4, and the account item already shows `unpaidAdvisoryFee` and `accruedAdvisoryFee`, from which a page can say what a closure will take to within a day's accrual. Alternative: a preview route that answers the fee, the amount left unpaid and the payout without writing.

### Found while writing, not changed here

- **An in-kind transfer out does not look at the unpaid advisory fee.** It lowers no cash, so advisory-fee-collection R17 does not list it. An Account can be emptied of its securities while it owes a fee, and then nothing is left to collect from: the fee stays unpaid, or a TenantAdmin waives it at the closure (H of §1.1). Whether a transfer out should wait for an unpaid fee belongs to [in-kind-transfers.md](in-kind-transfers.md) and is not decided here.
- **The Close account page works out "To pay out" in the page** (adviser-portal-dashboard D54). After this slice the figure is before the fee, as it is before the interest today (D62). AF4 changes the page.
- **`AccountAdvisoryFee.AccrueThroughAsync` opens its own database transaction and returns a failure instead of throwing.** A closure needs the three steps inside its own transaction and needs a failure to fail the request, so the service gains a second entry (§7). The code is not changed by this docs change.
- **The functional tests of advisory-fee-collection R21** (`AccountClosures/UnpaidAdvisoryFeeClosureTests`) assert a refusal that this spec removes. They are rewritten with R7 and R9, not weakened: the spec they follow changes.
- **Advisory-fee-collection R6 says rows that are never billed "exist only on an Account that was closed after AF1 landed".** From this slice on they are also the rows that rounded to nothing at a closure (R13). The sentence was corrected when this spec was accepted.
- **Interest and the advisory fee still differ on a reopened account** (advisory-fee-accrual, "Found while writing"): interest accrues the days a payout was on its way, the fee does not. Not changed here.

Still open, not this slice:

- An in-kind transfer out on an Account that owes a fee
- GST on the advisory fee, a minimum fee, the fee sweep (roadmap §6)
- A fee for the last days before a closure from the ledger's cash (point 2)
- A preview of a closure (point 13)
- Closing every account of a Customer, and a closure statement (account-closure §11)

---

## 12. Changes to other docs

Made when this spec was accepted (2026-12-02):

[account-closure.md](account-closure.md) (R2: the field `waiveAdvisoryFee`; R5: the refusal for an unpaid advisory fee is removed; R7: the fee step after the interest, and `S` after the fee; R8, R9: the payout after the fee, and a closure that waives completes at once; R10, R25: the two amounts; R11: a closing account owes nothing; R17: no fee step at completion; R20: a cancelled closure keeps the fee; §2 Out and "Still open": the final advisory fee is this spec; §5, §6, §8; History), [advisory-fee-collection.md](advisory-fee-collection.md) (§2 Out and "Still open": the fee at a closure is this spec; R6: the two kinds of rows that are never billed; R21: the refusal is removed and replaced by the fee step; R22: a waiver by a closure, note; R23, R24: a third trigger, which the job and the manual run do not use; R28: `billable`; R30: `accountId` and the `billingDate` of a closure run; a new History section), [advisory-fee-accrual.md](advisory-fee-accrual.md) (R17, R19: a closure accrues through `valuedThrough`, and what it collects is this spec; R21, R28: the trigger `AccountClosure` and `accountId`; R26: `billable`; §5: the enum; "Still open"; History), [interest-run.md](interest-run.md) (R33: the advisory fee step follows the interest step, note), [withdrawals.md](withdrawals.md) (the withdrawal of a closure is the payout after the fee, note), [accounts.md](accounts.md) (the closure fields; `unpaidAdvisoryFee` is 0 on a closing and a Closed account, note), [valuation-run.md](valuation-run.md) (R25: a closure is a second reader of the stored days, note), [in-kind-transfers.md](in-kind-transfers.md) ("Still open": a transfer out on an Account that owes a fee), [api-design.md](../api-design.md) (§7.6: the request field and the closure fields, `billable`; §7.9: the trigger and `accountId` on the run item; change log), [domain-model.md](../domain-model.md) (§8.13: the two amounts and the fee step; §8.29: the trigger, the run's Account), [database-design.md](../database-design.md) (§9 the script; §11.13 and §11.25 the columns; change log), [glossary.md](../glossary.md) ("Account closure", "Advisory fee run", "Advisory fee charge" and "Unpaid advisory fee" gain their notes; no new term), [function-plan.md](../function-plan.md) §5 (the fees line), [features/README.md](README.md) row status, [README.md](../README.md) (the roadmap row), [future-plans.md](../future-plans.md) (§1 step 4: its third item), and [advisory-fee-roadmap.md](../roadmaps/advisory-fee-roadmap.md) (Q6 moves to decided; D6 and AF3 corrected as point 4 says; §8 row).

---

## 13. Suggested commits

Removed when the slice landed (2026-12-02). The commits are in git.

---

## 14. History

What changed in this file after it was accepted. The text of each change is in git (`git log -p -- docs/features/advisory-fee-at-closure.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-12-02 | [adviser-portal-advisory-fees.md](../adviser-portal/adviser-portal-advisory-fees.md) | §2 Out, §9, "Still open": the Adviser Portal pages, with the fee and the waive option on the Close account page |
| 2026-12-02 | [customer-portal-advisory-fees.md](../customer-portal/customer-portal-advisory-fees.md) | §9, "Still open": the Customer Portal rows |
| 2026-12-02 | [back-office-advisory-fees.md](../backoffice/back-office-advisory-fees.md) | §9, "Still open": the Back Office run section |
