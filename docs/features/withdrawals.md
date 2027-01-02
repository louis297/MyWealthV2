---
title: Nominated bank accounts and withdrawals
status: accepted
language: en
owner: ""
created: 2026-11-20
last_updated: 2027-01-02
related:
  - account-monitoring.md
  - managed-funds.md
  - ../roadmaps/custodial-roadmap.md
  - ../adr/0021-outside-parties-behind-ports.md
  - ../adr/0015-idempotency-keys.md
  - bank-returns.md
  - deposit-matching.md
  - client-money-accounts.md
  - simulator.md
  - transaction-source.md
  - adjustments.md
  - custody-modes.md
  - posting.md
  - accounts.md
  - customers.md
  - internal-transfers.md
  - portfolios.md
  - bff-adviser-portal.md
  - bff-customer-portal.md
  - ../adviser-portal/adviser-portal-dashboard.md
  - ../customer-portal/customer-portal.md
  - ../known-issues/custodial-account-gaps.md
  - ../architecture.md
  - ../deployment.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../glossary.md
  - account-closure.md
  - interest-run.md
  - trade-settlement.md
  - rebalances.md
  - migration-batches.md
  - adjustment-review.md
  - period-close.md
  - outside-date-booking.md
  - transaction-create-routes.md
  - compliance-role.md
  - fund-dealing.md
  - fund-charges.md
  - fund-pricing-errors.md
---

# Nominated bank accounts and withdrawals

Step 6 of [custodial-roadmap.md](../roadmaps/custodial-roadmap.md) §13. It covers roadmap items **B5** (nominated bank account) and **B6** (withdrawals, available cash), with the payments side of the simulator bank (**S1 payments**). It follows [ADR 0021](../adr/0021-outside-parties-behind-ports.md) rules 1–20, including the outgoing-call rules 12–14 that no slice has used yet, and does not re-decide them. It amends [deposit-matching.md](deposit-matching.md), [posting.md](posting.md), [custody-modes.md](custody-modes.md), [transaction-source.md](transaction-source.md), [internal-transfers.md](internal-transfers.md), [portfolios.md](portfolios.md), [adjustments.md](adjustments.md), [accounts.md](accounts.md), [simulator.md](simulator.md) and the Adviser Portal and Customer Portal contracts.

An Adviser records a Customer's own bank account as a **nominated bank account**, and a TenantAdmin other than the person who added it verifies it. An Adviser then requests a **withdrawal** from a Custodial account to a verified nominated bank account. The amount is **reserved** at once, so it cannot be spent twice. A TenantAdmin other than the requester approves it. The `worker` sends an **outgoing payment** to the bank through a new port, and the withdrawal's **payout** (a `TransferOut` with source `Payment`) is posted only when the bank statement shows the money leaving. From this slice on, a person can no longer enter a `TransferOut` on a Custodial account.

The other debit lines that [deposit-matching.md](deposit-matching.md) R14 leaves waiting (sending a receipt back to its payer, a recall by the payer's bank, a debit the platform did not cause) are step 6b, [bank-returns.md](bank-returns.md). This slice processes only the debit line of its own payout and the credit line that returns it.

New: permissions `nominated-bank-accounts.read`, `nominated-bank-accounts.manage`, `nominated-bank-accounts.verify`, `withdrawals.read`, `withdrawals.request` and `withdrawals.approve`; routes under `/nominated-bank-accounts` and `/withdrawals`; port `IBankPayments`; source kind `Payment`; item fields `reservedCash` and `availableCash` (account), `payment` (transaction), `relatedLineId`, `withdrawalId` and `returnReason` (statement line); the `direction` filter on `GET /statement-lines`. Scripts `0042_nominated_bank_accounts.sql` and `0043_withdrawals.sql`; simulator script `database/simulator/0004_bank_payments.sql`. No new `TransactionType`, problem code or domain event.

**Status is `accepted` (2026-11-20), landed 2026-11-21.** The points of §11 were confirmed in discussion on 2026-11-20, every one as recommended, and are written into the rules. The amendments to accepted docs listed in §12 were made when it was accepted.

Notes from landing:

- `AccountNumberMask` is the old `PayerAccountMask`, renamed without a change of behaviour; it masks payer, payee and nominated account numbers alike (§5).
- The nominated bank account item writes `added`, `review` and `removal` with one shape, `{ by: { id, name }, at, note }`; `added.note` is always `null`. A person on an item is a `PersonRefDto` (`{ id, name }`).
- `0042` and `0043` add the tenant keys the composite FKs need: `UQ_NominatedBankAccounts_TenantId_Id`, `UQ_Withdrawals_TenantId_Id` and `UQ_BankStatementLines_TenantId_Id`. `0043` and simulator `0004` run the statements that use their new columns inside `EXEC`, so each batch compiles before the columns exist (as `0039`).
- `AccountCash` (reserved and available cash) sits next to `TransactionCash` in Application. The R36 check is `AvailableCashGuard`, run after each write is saved and still under the Account lock, as the posting R9 check is; its refusal uses the same empty `errors` key as the R9 message. A rebalance plans with available cash; its trades still pass the real cash `SUM` to the factories.
- Approve and cancel take an optional note: blank is stored as no note. Reject needs one (R27). A withdrawal's `decision` is the last decision: a cancel after an approval replaces it.
- R43 is extended to undo match: a credit line matched with method `PaymentReturn` (or `Payment`) refuses `unmatch` with `This line returned a payment and cannot be unmatched.` (400 `errors.Status`), since its Reversal belongs to the payment flow.
- `IBankPayments` is dispatched like `IBankFeed` (`BankPaymentsDispatcher`, `IBankPaymentsAdapter`) and registered on both hosts; only the `worker` has the connection's URL, so a call from `webapi` would be `Unreachable`. `SendBankPayments` is an Application service with `RunAsync(connection)`, as the pull and the processing are. A disabled Tenant's payment with no attempt is not read at all; one with an attempt is sent again (R32).
- The pull links a line whose `returnOf` names a stored line of the connection (also one earlier in the same page) by a second save in the page's transaction; processing resolves `returnOf` again when the link is missing.
- Processing a debit line: an `endToEndId` that is not a GUID, names no withdrawal of the line's Tenant, or names one whose payment is `Rejected`, `Cancelled` or from another client money account leaves the line `Received` (R39). A payment already `Paid` or `Returned` makes the line `PaymentMismatch` (R40). A returned payout to a withdrawal not `Paid` is `PaymentMismatch` too.
- The simulator bank keeps the statuses `Held`, `Executed`, `Returned` and `Rejected` (R55): in `Execute` mode a payment is accepted and executed in one step, so no payment rests in `Accepted`. The party answer is `Accepted` for every payment but a rejected one. A body that breaks R49 is a bare 400. A second call that races the first on one instruction id gets the first answer, or 409. `GET /control/bank/payments` pages by `page` and `pageSize` (default 50, at most 200).
- `TestSeed` gives the nominated bank account to the Customer of each seeded firm (the demo firm and the second one), as it does with client money accounts; it is skipped while the firm's TenantAdmin, Adviser or Customer is missing.
- Tests that took cash out of a Custodial account by hand use `CustodialHttp.WithdrawAsync` (§10 fan-out); it adds a TenantAdmin approver and a Verified nominated bank account straight to the database when the tenant has none.
- Adviser Portal: `CloseOut` is a type of the new transaction form only on a Custodial account with a remainder below the minor unit, with the amount fixed at minus the balance (D44). Withdraw is the last link of the action bar. On `/withdrawals/:id` approve and cancel share one optional note field; reject asks for its note in a dialog. The send attempt's failure uses the BO18 labels. The Withdrawals filter's default option reads "Waiting for approval".
- Customer Portal: the profile reads `GET /nominated-bank-accounts?status=Pending,Verified`; the account page reads `GET /withdrawals?accountId=` and keeps open withdrawals and those requested in the last 90 days on the client (C24).

---

## 1. Summary

```mermaid
sequenceDiagram
  participant Adv as Adviser (Adviser Portal)
  participant TA as TenantAdmin (Adviser Portal)
  participant API as webapi
  participant Job as worker: bank sync per connection
  participant Bank as Simulator bank (party surface)
  Adv->>API: add nominated bank account (Pending)
  TA->>API: verify it (Verified)
  Adv->>API: POST /withdrawals 300.00 USD (Requested, 300.00 reserved)
  TA->>API: approve (Approved, outgoing payment Pending)
  Job->>Bank: POST payment, instruction id = withdrawal id
  Bank-->>Job: Accepted, payment id
  Job->>API: withdrawal Sent
  Job->>Bank: GET statement lines after cursor
  Bank-->>Job: debit line, end-to-end id = withdrawal id
  Job->>API: TransferOut (Payment) posted, reservation released, withdrawal Paid
```

| | Today | After this slice |
| --- | --- | --- |
| Money leaving a Custodial account | A person types a `TransferOut` with any amount | A withdrawal to a verified nominated bank account, approved by a second person, paid by the bank; the platform posts it from the statement |
| Hand `TransferOut` on a Custodial account | Allowed (transitional) | Refused (400). External accounts unchanged |
| Hand `CloseOut` on a Custodial account | Allowed for the whole balance (transitional) | Allowed only for a remainder smaller than the currency's minor unit |
| Cash a person can spend | Cash balance | **Available cash**: cash balance minus cash reserved for open withdrawals |
| A Customer's own bank account | Not recorded | Nominated bank account, verified by a TenantAdmin |
| A payout returned by the payee's bank | — | The payout is reversed by the flow and the withdrawal is `Returned` |
| Cash between two Customers' Custodial accounts | `InternalTransfer` allowed | Refused (roadmap D14) |

The rule that distinguishes this slice: money leaves a Custodial account only as a payment the bank made to an account a second person verified, and the ledger moves only when the bank statement shows it.

---

## 2. Scope

**In**

- Domain: `NominatedBankAccount` aggregate; `Withdrawal` aggregate; `OutgoingPayment` aggregate; `TransactionSourceKind.Payment` and `TransactionSource.Payment(withdrawalPublicId)`; `TransactionPaymentDetail` (child of `Transaction`); factory `Transaction.PostPayout`; `Reverse` copies the detail; `BankStatementLine` gains end-to-end id, returned line, return reason and withdrawal, one reason and two match methods; `CustodyRules` cells `TransferOut` / Custodial refused, `CloseOut` / Custodial limited, `InternalTransfer` / Custodial same Customer; `AvailableCash`
- Application: port `IBankPayments`; the send step `SendBankPayments(connection)`; `ProcessStatementLines` processes payouts and returned payouts; nominated bank account commands and reads; withdrawal commands and reads; the available cash rule in every Custodial write that lowers cash; `GetAccounts`, `GetAccountById` and `GetAccountCashBalance` map `reservedCash` and `availableCash`; transaction reads map `payment`
- Infrastructure: `SimulatorBankPayments` adapter (HTTP, `X-Api-Key`); `BankStatementSyncJob` runs send, pull, process; `SimulatorBankFeed` reads the new wire fields; EF mappings
- Scripts: `database/schema/0042_nominated_bank_accounts.sql`, `database/schema/0043_withdrawals.sql`; `database/simulator/0004_bank_payments.sql`
- Security: six permissions (R1, R17)
- HTTP (`webapi`): `/nominated-bank-accounts` (six routes), `/withdrawals` (six routes), the new item fields, the matrix refusals, the statement line additions
- Simulator: payments to a payee on the party surface, payment mode, execute and return a payment on the control surface, debit lines in the feed
- Adviser Portal: bank accounts on the Customer page, the verification list, Withdraw on a Custodial account, the withdrawals pages, the payment on the transaction page, the Direction filter and new labels on the Bank receipts pages; BFF prefixes `/nominated-bank-accounts` and `/withdrawals`
- Customer Portal: nominated bank accounts on the profile, available cash and withdrawals on the account page, the payout label; BFF prefixes `/nominated-bank-accounts` and `/withdrawals`
- `TestSeed`: one verified nominated bank account for the demo Customer
- Tests listed in §10

**Out**

- Sending a receipt back to its payer, recalls and dishonours of receipts, debit lines the platform did not cause, and any action on a debit line: [bank-returns.md](bank-returns.md) (step 6b). Until it lands, those debit lines stay `Received` (deposit-matching R14) and a `ReturnRequested` receipt stays a status only (deposit-matching R28)
- A Customer acting in the Customer Portal: adding a bank account, requesting a withdrawal (roadmap D6). The Customer Portal stays read-only
- Bank reconciliation, closing balances, break lists (B7). The simulator keeps its own balance for B7 to read later
- The account closure flow (B8). `CloseOut` is limited, not replaced (R46)
- Settled versus unsettled cash, and buy orders with their reservations: [orders.md](orders.md) R39–R46. This spec ships the reservation mechanism and its first user, the withdrawal
- Third-party payments: a withdrawal to an account that is not the Customer's own (roadmap X4)
- A withdrawal in another currency than the account's, or FX at payout (roadmap D20)
- A payment status feed: a rejection that the bank reports after it accepted a payment. In this slice a bank rejects synchronously or returns the money later (R33, §11 point 12)
- Proof of account ownership as a document (a bank statement or deposit slip upload). The verifier records what they checked in the note (R11)
- Withdrawal limits, daily caps, or an amount above which another approver is needed
- Expiry of a withdrawal that waits for approval
- Notifying the Customer, the Adviser or the TenantAdmin of a request, approval or payout
- An operations role separate from TenantAdmin (roadmap D5)
- Bank interest on the trust account (B7, I2)
- A real bank adapter
- Named scenarios and the scenario library (§11 point 22)
- A Back Office page. SystemAdmin has none of the new permissions
- Any change to External accounts beyond the new item fields

---

## 3. Stories

1. As an Adviser I record my Customer's own bank account (bank, account name, account number, currency) so money can later be paid to it.
2. As a TenantAdmin I check a newly added bank account against evidence the Customer gave and verify it, or reject it with a reason. I cannot verify an account I added myself.
3. As an Adviser I remove a nominated bank account the Customer no longer uses. Its details never change; a correction is a new account.
4. As an Adviser I request a withdrawal from my Customer's Custodial account to one of their verified bank accounts in the same currency. The amount is reserved at once and the account's available cash goes down.
5. As a TenantAdmin I approve or reject a withdrawal someone else requested. I cannot approve my own. A very small firm has two TenantAdmin logins for this.
6. As an Adviser or TenantAdmin I cancel a withdrawal before the bank was asked to pay it.
7. As the platform I send an approved withdrawal to the bank once, with the same key on every retry, and post it to the ledger only when the statement shows the payment.
8. As a Customer I see my nominated bank accounts, my withdrawals and their status, and my available cash.
9. As an Adviser I see a payout that the payee's bank sent back put back on the account.
10. As an Adviser I can no longer type a withdrawal on a Custodial account, close one out with more than a rounding remainder, or move its cash to another Customer.
11. As the simulator operator I make the bank pay, hold or reject payments, and return a payment a day later, so every path can be shown.

---

## 4. Rules

### 4.1 Nominated bank accounts (B5)

| ID | Rule |
| --- | --- |
| R1 | **Access.** New permissions: `nominated-bank-accounts.read` (TenantAdmin, Adviser, Customer), `nominated-bank-accounts.manage` (TenantAdmin, Adviser) and `nominated-bank-accounts.verify` (TenantAdmin). SystemAdmin has none of them → 403. Missing / dead Bearer → 401, never 302. A disabled current tenant → 403. Scope is the Customer's: TenantAdmin any Customer of the tenant; Adviser assigned Customers only; Customer own only. A nominated bank account outside the caller's scope, of another tenant, or missing → 404. No caller names a tenant; a `tenantId` in a query or body → 400. A ComplianceOfficer holds `nominated-bank-accounts.read` and `withdrawals.read` and none of the permissions that write: it reads the rows of the whole Tenant, as a TenantAdmin does, and a row of another Tenant or an unknown id → 404 ([compliance-role.md](compliance-role.md) R9, R12; accepted 2026-12-17, landed 2026-12-17). |
| R2 | **Fields.** `customerId` (Customer PublicId), `currency` (an enabled currency of the catalog, else 400 `errors.Currency`), `bankName` (trimmed, 1–100), `accountName` (the holder's name as the bank shows it, trimmed, 1–140) and `accountNumber` (trimmed, 1–34 characters of letters, digits, spaces and hyphens, no two spaces in a row; the client-money-accounts R2 shape). Each refused with its own `errors` key. |
| R3 | **Full account number.** The number is stored and returned in full on the nominated bank account item to every caller who can read it, the Customer included: the platform pays to it and the Adviser and TenantAdmin must check it. The withdrawal item and the payment detail show it masked (R25, R41). It is never written to a log. |
| R4 | **Add.** `POST /nominated-bank-accounts` with the R2 fields → 201 `{ "id" }`. The Customer must be in scope (else 404) and not Disabled (else 400 `disabled` / `target=user`). The new row is `Pending`, with the caller and time as added by and at. The body must not carry `status`, `tenantId` or `id` (400). No `Idempotency-Key`: the duplicate rule (R5) refuses a second add. |
| R5 | **No duplicates.** A Customer has at most one `Pending` or `Verified` nominated bank account with the same account number (compared without regard to case, spaces and hyphens) and currency. A second → 400 `errors.AccountNumber` with the message `This bank account is already nominated for this customer.` `Rejected` and `Removed` rows do not count. The same number may be nominated by two Customers (a joint account). |
| R6 | **No edit.** There is no PUT. The R2 fields never change. A wrong detail is corrected by removing the row and adding a new one, which is verified again. |
| R7 | **Statuses.** |

| Action | Route | Permission | From | To |
| --- | --- | --- | --- | --- |
| Verify | `POST /nominated-bank-accounts/{id}/verify` | `nominated-bank-accounts.verify` | `Pending` | `Verified` |
| Reject | `POST /nominated-bank-accounts/{id}/reject` | `nominated-bank-accounts.verify` | `Pending` | `Rejected` |
| Remove | `POST /nominated-bank-accounts/{id}/remove` | `nominated-bank-accounts.manage` | `Pending`, `Verified` | `Removed` |

| ID | Rule |
| --- | --- |
| R8 | **Every action.** Body with `rowVersion`; missing → 400, stale → 409 `stale_row_version`. A row not in a "From" status → 400 `errors.Status` with the message `This bank account is <status> and cannot be <verified / rejected / removed>.` Success → 204. `Rejected` and `Removed` are final. |
| R9 | **Four eyes.** Verify and reject are refused when the caller is the person who added the row → 400 `errors.Status` with the message `A bank account must be verified by someone other than the person who added it.` The usual way: an Adviser adds, a TenantAdmin verifies. A TenantAdmin who adds needs another TenantAdmin to verify. |
| R10 | **Customer state.** Verify needs the Customer not Disabled (400 `disabled` / `target=user`). Reject and remove work whatever the Customer's state. |
| R11 | **Note.** `note`: trimmed, 1–200 characters. Required on verify (what was checked, for example `Bank statement sighted 2026-11-20`), reject and remove (400 `errors.Note`). |
| R12 | **Record.** Verify and reject record the reviewer, time and note; remove records the remover, time and note. Each is kept in its own columns, so the row shows who added, who reviewed and who removed it. No history table, because the details never change (R6). No domain event, no outbox row. A `Pending` or `Verified` nominated bank account whose `accountName` does not hold the family name on the Customer's approved due diligence record may raise a review reason on that record, while the Tenant names that change; no rule of a nominated bank account changes, and nothing is refused ([due-diligence-review.md](due-diligence-review.md) R12; accepted 2026-12-15, landed 2026-12-15). The day a nominated bank account was verified is read by the monitoring rule `NewPayee` against the day a withdrawal to it is requested; nothing is refused ([account-monitoring.md](account-monitoring.md) R13; accepted 2026-12-16, landed 2026-12-16). |
| R13 | **List.** `GET /nominated-bank-accounts` → list envelope, newest added first. Optional filters: `customerId`, `status` (one or more names, comma-separated; unknown → 400 `errors.Status`), `currency`. A Customer's list is their own. `GET /nominated-bank-accounts/{id}` → the item. |
| R14 | **Removal with open withdrawals.** Remove is allowed while a withdrawal to the row is open. An open withdrawal to a row that is no longer `Verified` cannot be approved (R29); one already approved is paid as approved, because the bank has its details. |
| R15 | **Not tied to Custodial accounts.** A nominated bank account belongs to the Customer, not to an Account, and does not need a Custodial account to exist. Only withdrawals use it in this slice. |
| R16 | **Customer read.** The Customer sees every field of their own rows, including who added and reviewed them by name, but not the note of a reject or a remove (`note: null` on those for a Customer). |

### 4.2 Withdrawals (B6)

| ID | Rule |
| --- | --- |
| R17 | **Access.** New permissions: `withdrawals.read` (TenantAdmin, Adviser, Customer), `withdrawals.request` (TenantAdmin, Adviser) and `withdrawals.approve` (TenantAdmin). SystemAdmin none → 403. 401 / 403 / tenant rules as R1. Scope is the Account's: TenantAdmin any Account of the tenant; Adviser Accounts of assigned Customers; Customer own Accounts. A withdrawal outside scope, of another tenant, or missing → 404. |
| R18 | **Request.** `POST /withdrawals` with `accountId`, `nominatedBankAccountId`, `amount`, optional `reference`, optional `memo` → 201 `{ "id" }`. Requires `Idempotency-Key` (posting R21, ADR 0015): replay with the same hash → the original 201; same key, other hash → 409; missing → 400. The withdrawal is `Requested`, with the caller and time as requested by and at. A request is read by two monitoring rules after it is written, `InAndOut` and `NewPayee`; an alert holds no approval and nothing is refused ([account-monitoring.md](account-monitoring.md) R6, R12, R13; accepted 2026-12-16, landed 2026-12-16). |
| R19 | **Account.** The Account must be in scope (else 404), Custodial (else 400 `errors.AccountId`, `A withdrawal can be requested only from a Custodial account.`), Open (400, posting R6) and its Customer not Disabled (400 `disabled` / `target=user`). A withdrawal names an Account of a Customer: for a fund account `POST /withdrawals` → 400 `errors.AccountId`, `A withdrawal pays a customer. A fund account has none.`, for every caller who can see the account, with nothing written ([managed-funds.md](managed-funds.md) R31; accepted and landed 2026-12-25). A restriction of the Customer does not stop a withdrawal, at the request, the approval or the payout, nor a nominated bank account ([due-diligence-decision.md](due-diligence-decision.md) R34; accepted 2026-12-14, landed 2026-12-14). `POST /withdrawals` for a **closing** account (an account closure `InProgress`) → 400 with `This account is being closed and accepts no new activity.` under the empty `errors` key (account-closure R12). An account closure with a payout creates its withdrawal inside its own request (account-closure R8): requested by the closure's requester at the same time, amount the payout (the cash balance rounded down to the minor unit), to the nominated bank account the closure names (checked as R20), reference the deposit reference (R23), memo the closure's memo. It has no `Idempotency-Key` of its own; the closure's key covers it. From then on it is an ordinary withdrawal: R28 approval, R30 cancel, R32 send, R40 payout. |
| R20 | **Nominated bank account.** It must belong to the Account's Customer (another Customer's, another tenant's or a missing one → 404 for the whole command), be `Verified` (else 400 `errors.NominatedBankAccountId`, `The bank account is not verified.`) and be in the Account's currency (else 400 `errors.NominatedBankAccountId`, `The bank account is in NZD; this account is USD.`). |
| R21 | **Amount.** `amount > 0`, with no more decimal places than the Account currency's `DecimalPlaces` (else 400 `errors.Amount`), and not more than the Account's available cash (R35) when the request is made (else 400 `errors.Amount`, `The account's available cash is 120.00 USD.`). No minimum, no maximum. The amount must also not be more than the Account's **withdrawable cash** (available cash minus unsettled cash, never below 0) when the request is made; otherwise 400 `errors.Amount` with the message `The account's withdrawable cash is 120.00 USD. 500.00 USD is from sales that have not settled.` (orders R44, R45). Unsettled cash is checked only here: approve (R29) and the payout (R40) check no cash. With an unpaid advisory fee the message shows available cash as `0.00` when it is below 0 and ends with `An advisory fee of 195.89 USD is unpaid.` ([advisory-fee-collection.md](advisory-fee-collection.md) R19). |
| R22 | **Reserve under the Account lock.** The request locks the Account row as every posting does (posting R22) and checks R21 against the available cash under that lock, so a request and a posting on the same Account never both see the old cash. From then on the amount is **reserved** (R35). |
| R23 | **Reference and memo.** `reference` is the text the bank puts on the payee's statement: trimmed, 1–18 characters of letters, digits, spaces, hyphens and full stops; omitted → the Account's deposit reference, so the Customer recognises the payment. `memo` is an internal note: trimmed, 1–200, never sent to the bank. |
| R24 | **Statuses.** A withdrawal is **open** while it is `Requested`, `Approved` or `Sent`. Only an open withdrawal reserves cash. |

| Status | Means | Reserved | Next |
| --- | --- | --- | --- |
| `Requested` | Waiting for approval | yes | `Approved`, `Rejected`, `Cancelled` |
| `Approved` | An outgoing payment waits to be sent, or its outcome is not known yet | yes | `Sent`, `Paid`, `Failed`, `Cancelled` (R30) |
| `Sent` | The bank accepted the payment | yes | `Paid` |
| `Paid` | The statement showed the payment; the payout is posted | no | `Returned` |
| `Rejected` | A TenantAdmin refused it | no | final |
| `Cancelled` | Withdrawn before the bank was asked | no | final |
| `Failed` | The bank refused the payment | no | final |
| `Returned` | The money came back after it was paid; the payout is reversed | no | final |

| ID | Rule |
| --- | --- |
| R25 | **Item.** `{ id, accountId, customerId, nominatedBankAccount: { id, bankName, accountName, accountNumber }, amount, currency, reference, memo, status, requestedBy, requestedAt, decision, payment, payoutTransactionId, returnTransactionId, failureReason, returnReason, rowVersion }`. `accountNumber` is masked to its last four letters or digits as `****1234` (deposit-matching R11 shape). `decision` is `{ action, by, at, note }` for the approve, reject or cancel, else `null`. `payment` is the outgoing payment's `{ status, attempts, lastAttemptAt, lastFailure, sentAt }` once approved, else `null`. A Customer sees every field except `memo` and the decision `note` (`null` for a Customer). The item also carries `accountClosureId`, the PublicId of the closure that created the withdrawal, else `null`. |
| R26 | **List.** `GET /withdrawals` → list envelope, newest requested first. Optional filters: `accountId`, `customerId`, `status` (one or more names, comma-separated; unknown → 400 `errors.Status`). `GET /withdrawals/{id}` → the item. |

| Action | Route | Permission | From | To |
| --- | --- | --- | --- | --- |
| Approve | `POST /withdrawals/{id}/approve` | `withdrawals.approve` | `Requested` | `Approved` |
| Reject | `POST /withdrawals/{id}/reject` | `withdrawals.approve` | `Requested` | `Rejected` |
| Cancel | `POST /withdrawals/{id}/cancel` | `withdrawals.request` | `Requested`, `Approved` (R30) | `Cancelled` |

| ID | Rule |
| --- | --- |
| R27 | **Every action.** Body with `rowVersion`; missing → 400, stale → 409 `stale_row_version`. A withdrawal not in a "From" status → 400 `errors.Status` with the message `This withdrawal is <status> and cannot be <approved / rejected / cancelled>.` Success → 204. No `Idempotency-Key`: the status and `rowVersion` make a repeat a 400 or a 409. `note`: trimmed, 1–200; required on reject (400 `errors.Note`), optional on approve and cancel. Rejecting a closure's withdrawal ends the closure in the same database transaction (`Cancelled` with `WithdrawalRejected`); the Account stays Open with its cash (account-closure R20). |
| R28 | **Four eyes.** Approve and reject are refused when the caller requested the withdrawal → 400 `errors.Status` with the message `A withdrawal must be approved by someone other than the person who requested it.` This holds for every tenant, also one with a single TenantAdmin: there an Adviser requests, or the firm has a second TenantAdmin login (§11 point 9). Only a TenantAdmin approves; an Adviser never does, also not another Adviser's request. The same four-eyes rule holds for the posting of a migration batch (the person who posts is not the person who submitted; migration-batches R24) and for an adjustment request (the person who approves or rejects is not the person who made it; adjustment-review R5). |
| R29 | **Approve.** Under the Account lock: the Account is Open (400, posting R6), its Customer not Disabled (400 `disabled` / `target=user`), the nominated bank account still `Verified` (400 `errors.NominatedBankAccountId`, `The bank account is no longer verified.`), and the Tenant has an active client money account in the currency (400 `errors.AccountId`, `There is no active client money account in USD to pay from.`). That is the bank account of the Account's custody pool; a withdrawal is always of an Account of a Customer, so it is always a client money account and never a fund bank account ([managed-funds.md](managed-funds.md) R19, R31; accepted and landed 2026-12-25). Then, in one database transaction, the withdrawal becomes `Approved` and an outgoing payment (R31) is created, `Pending`, from that client money account. The reservation is already held, so approve checks no cash. |
| R30 | **Cancel.** From `Requested`; or from `Approved` while its outgoing payment has no send attempt (R32), in which case the payment becomes `Cancelled` in the same database transaction. After the first attempt → 400 `errors.Status` with the message `The bank has been asked to pay this withdrawal, so it can no longer be cancelled.` The `RowVersion` of the outgoing payment guards the race with the send step. Cancelling a closure's withdrawal ends the closure (`Cancelled` with `WithdrawalCancelled`; account-closure R20). |
| R31 | **Outgoing payment.** One record per payment the platform asks a bank to make from a client money account: the client money account and its connection, the instruction's PublicId (the withdrawal's), the withdrawal, amount and currency, the reference, status (`Pending`, `Accepted`, `Rejected`, `Cancelled`, `Paid`, `Returned`), send attempts, last attempt and failure, the bank's payment id. It has no HTTP route of its own; the withdrawal shows it. Unique on the instruction PublicId. In this slice every outgoing payment pays a withdrawal; [bank-returns.md](bank-returns.md) adds the return of a receipt. An outgoing payment has a kind. `Withdrawal` (0) is this rule. `ReceiptReturn` (1) has no withdrawal, no payee and no reference; it names the statement line it returns, and its instruction id is its own new PublicId (bank-returns R5). `TradeSettlement` (2) is a payment of the firm's net to the broker, from the client money account, to the broker's bank account in configuration, with its own PublicId as instruction id, a reference only when the broker settlement id is a valid payment reference, and no approval (trade-settlement R12). Exactly one of a withdrawal, a returned line and a trade settlement is set, by kind; a trade settlement has at most one `Pending` or `Accepted` payment. An outgoing payment belongs to the custody pool of its bank account. A payment of kind `ReceiptReturn` or `TradeSettlement` may be from a fund bank account, for a receipt or a trade of a managed fund, and the send step (R32) sends it by the same rules; a payment of kind `Withdrawal` is always from a client money account ([managed-funds.md](managed-funds.md) R16, R22, R25; accepted and landed 2026-12-25). `DealingSettlement` (3) is the payment of a dealing settlement of a managed fund, between the client money account and a fund bank account in either direction, with its own PublicId as instruction id and the settlement's reference; the payee is the other bank account ([fund-dealing.md](fund-dealing.md) R24; accepted 2026-12-26, landed 2026-12-26). `FundCharge` is a payment of a fund charge from a fund bank account to the firm bank account, with its own PublicId as instruction id and the payment's reference ([fund-charges.md](fund-charges.md) R26; accepted 2026-12-26, landed 2026-12-26). |

### 4.3 Sending payments

| ID | Rule |
| --- | --- |
| R32 | **The send step.** The recurring job `bank-statement-sync:{connection}` (deposit-matching R6) gains a first step: before the pull, it sends every `Pending` outgoing payment of the connection whose client money account is active, oldest first. Per payment: record the attempt (attempts + 1, time) and commit, then call the port (ADR 0021 rules 12, 13). The job id, schedule, queue, lock and no-retry rule are unchanged. A Tenant that is disabled gets no first attempt; a payment that already has an attempt is still sent again, because the bank may have it (§11 point 24). The send step sends `ReceiptReturn` and `TradeSettlement` payments too, in the same order and with the same rules. The outcome of a `ReceiptReturn` changes the returned line, not a withdrawal (bank-returns R6); `Rejected` on a `TradeSettlement` payment makes the trade settlement `PaymentFailed` (trade-settlement R17). The step sends `DealingSettlement` payments too, with the same rules ([fund-dealing.md](fund-dealing.md) R26; accepted 2026-12-26, landed 2026-12-26). The step sends `FundCharge` payments too, with the same rules ([fund-charges.md](fund-charges.md) R27; accepted 2026-12-26, landed 2026-12-26). |
| R33 | **Outcome of a call.** `Accepted` with the bank's payment id → payment `Accepted` and its withdrawal `Sent`. `Rejected` with a reason → payment `Rejected` and its withdrawal `Failed` with the reason; the reservation is released. A failure of the call (`Unreachable`, `Timeout`, `Unauthorized`, `Unavailable`, `UnknownAccount`, `BadResponse`) → the payment stays `Pending` with `lastFailure` set, and the next run sends it again with the same instruction id. Each outcome is one database transaction guarded by the payment's `RowVersion`. A payment's failure never stops the others or the pull. A bank rejection of a closure's payment ends the closure (`Cancelled` with `PaymentFailed`; account-closure R20). A debit line whose `endToEndId` is the instruction id of a `TradeSettlement` payment with the same amount is `Matched` with method `Settlement`, the payment `Paid` and the settlement `Completed`; another amount → `PaymentMismatch` (trade-settlement R18). `Rejected` on a `DealingSettlement` payment makes the dealing settlement `PaymentFailed` ([fund-dealing.md](fund-dealing.md) R26; accepted 2026-12-26, landed 2026-12-26). `Rejected` on a `FundCharge` payment makes the fund charge payment `PaymentFailed` ([fund-charges.md](fund-charges.md) R27; accepted 2026-12-26, landed 2026-12-26). |
| R34 | **Rejection reasons.** `InvalidAccount`, `AccountClosed`, `InsufficientFunds`, `Refused`. A reason the adapter does not know → `Refused`. The withdrawal item shows it as `failureReason`. Rejection reasons also have `UnknownLine` (the bank knows no line to return; bank-returns). |

### 4.4 Available cash

| ID | Rule |
| --- | --- |
| R35 | **Definition.** **Reserved cash** of an Account is the sum of the amounts of its open withdrawals (R24). **Available cash** is the cash balance (the cash `SUM`, posting R9) minus reserved cash. On an External account reserved cash is always 0. Reserved cash also counts the reserved cash of the Account's live buy orders (orders R39). Migrated cash (an `Opening` with source `Migration`) is available and withdrawable at once: it is neither reserved nor unsettled, and it is already in the trust account through the batch's funding. An open adjustment request reserves no cash. On a Custodial account available cash is also less the unpaid advisory fee, and may then be below 0: [advisory-fee-collection.md](advisory-fee-collection.md) R15, R16 replaces this definition. Reserved cash also counts the amount of each `Waiting` application of the Account and, on a fund account, each redemption settlement whose payment is not posted ([fund-dealing.md](fund-dealing.md) R9, R25; accepted 2026-12-26, landed 2026-12-26). On a fund account it also counts each fund charge payment that has an open payment ([fund-charges.md](fund-charges.md) R26; accepted 2026-12-26, landed 2026-12-26). And each `Compensation` settlement that is not paid ([fund-pricing-errors.md](fund-pricing-errors.md) R32; accepted 2026-12-27, landed 2026-12-27). |
| R36 | **Every Custodial write keeps available cash `≥ 0`.** On a Custodial account, every write that lowers cash must leave available cash `≥ 0`, computed under the Account lock: `Buy` (with its fee), `CloseOut` (R46), the from side of `InternalTransfer` and `FxConversion`, an `Adjustment` with a negative amount, a hand reverse that lowers cash, a rebalance, and an undo match (deposit-matching R30). This replaces "cash `SUM ≥ 0`" (posting R9) for those writes; External accounts keep R9 as it is. A later flow that lowers cash on a Custodial account follows this rule too ([bank-returns.md](bank-returns.md) for a recall). The only write exempt is the payout (R40), which releases its own reservation in the same database transaction. The rule also bounds a buy order when it is placed (orders R12), and a buy fill is checked with its own order's reservation recomputed (orders R36). A rebalance lowers cash only through its orders, and a buy wave is sized so that its reservations are not more than the available cash (rebalances R16). For an adjustment the check runs when it is requested and again when it is approved, under the Account lock (adjustment-review R4, R9). The net of an interest posting is never negative, so it only raises available cash (interest-run R28). Since advisory-fee-collection R17, R18 every write a person starts counts the unpaid advisory fee; a write that does not lower the cash balance is never refused for available cash; the fill of a buy order, a sell fill that lowers the cash (its fee is more than its proceeds; orders R36), the Reversal of a broken sell and the recall of a receipt keep the check against reserved cash alone, and on a fund account the first three count, of what the fund owes, only what is being paid (orders R36); the payout and a collection of the fee stay exempt. Two postings more release their own reservation and are exempt: the `UnitIssue` of an application and the `TransferOut` of a redemption settlement ([fund-dealing.md](fund-dealing.md) R15, R27; accepted 2026-12-26, landed 2026-12-26). The `Fee` of a fund charge releases its own reservation and is exempt as the payout is ([fund-charges.md](fund-charges.md) R28; accepted 2026-12-26, landed 2026-12-26). The payment of a `Compensation` settlement releases its own reservation in the same way ([fund-pricing-errors.md](fund-pricing-errors.md) R32; accepted 2026-12-27, landed 2026-12-27). |
| R37 | **Refusal.** When the cash `SUM` after the write would still be `≥ 0` but below reserved cash → 400 with the ordinary message `Available cash cannot become negative: 300.00 USD is reserved for withdrawals.`, under the same `errors` key each write already uses for posting R9. When the `SUM` itself would be negative, the existing message stays. A rebalance plans with available cash in place of the cash balance (portfolios R8 `V`, R11), so its trades never need the refusal. Since orders the message reads `Available cash cannot become negative: 1055.25 USD is reserved for withdrawals and orders.` With an unpaid advisory fee the message names it: `Available cash cannot become negative: 300.00 USD is reserved for withdrawals and orders and 195.89 USD is an unpaid advisory fee.`, and with nothing reserved `Available cash cannot become negative: 195.89 USD is an unpaid advisory fee.` (advisory-fee-collection R19). The message names applications too: `… is reserved for withdrawals, orders and applications.` ([fund-dealing.md](fund-dealing.md) R9; accepted 2026-12-26, landed 2026-12-26). |

### 4.5 The payout and a returned payout on the statement

Amendment to [deposit-matching.md](deposit-matching.md) R10, R13, R14 and the line item.

| ID | Rule |
| --- | --- |
| R38 | **Three new line fields.** The bank's wire item gains three optional fields (R48): `endToEndId` (the instruction id the platform sent, echoed on the line the payment caused), `returnOf` (the outside id of the line this line takes back) and `returnReason`. The statement line stores `EndToEndId` and `ReturnOfOutsideId` as sent (each at most 100 characters, else the page is refused as `InvalidLine`, deposit-matching R10) and `ReturnReason` cut to 140; `returnOf` is resolved to the stored line of the same connection when that line exists (`RelatedLineId`). |
| R39 | **What is processed.** Deposit-matching R13 now also processes, in the same order and the same way (one line per database transaction, `RowVersion`), every `Received` **debit** line with an `endToEndId` that names a withdrawal of the line's Tenant (R40), and every `Received` **credit** line whose `returnOf` names the line of a payout (R42). Every other debit line stays `Received` (deposit-matching R14) until [bank-returns.md](bank-returns.md). Every other credit line goes through deposit matching as today (deposit-matching R15–R20). Every other debit line is processed by bank-returns R2. A debit line whose `endToEndId` names a withdrawal that R40 cannot pay (not a GUID, no such withdrawal in the Tenant, a payment `Rejected` or `Cancelled`, or one from another client money account) becomes `Unmatched` with reason `UnknownPayment`; it does not wait as `Received`. |
| R40 | **Payout.** A debit line whose `endToEndId` is the PublicId of a withdrawal of the line's Tenant, with its outgoing payment `Pending` or `Accepted` from the line's client money account (a payout never arises on a fund bank account, since no withdrawal names a fund account; [managed-funds.md](managed-funds.md) R20, R31; accepted and landed 2026-12-25): when the amount equals the withdrawal's, in one database transaction, with the Account row locked, the platform posts a `TransferOut` (R41), the withdrawal becomes `Paid` and its reservation is released, the payment becomes `Paid`, and the line becomes `Matched` with method `Payment` (Account and payout Transaction). It is posted even when the Customer is Disabled: the bank has paid, and the books follow the bank (deposit-matching R19). A `Pending` payment whose accepted answer was lost is paid the same way. When the amount differs, nothing is posted and the line becomes `Unmatched` with reason `PaymentMismatch`; no action applies to it until [bank-returns.md](bank-returns.md) allows ignore on debit lines. A withdrawal already `Paid` is not paid twice: a second line with its id is `PaymentMismatch` too. The withdrawal of a closure is an ordinary withdrawal of the payout after the advisory fee step of the request ([advisory-fee-at-closure.md](advisory-fee-at-closure.md) R8, R18; note). After the payout of a closure's withdrawal is posted, the same database transaction writes off the remainder, closes the Account and completes the closure (account-closure R17, R18). If the Account cannot be closed, the payout is still posted and the closure ends `NotClosable` (account-closure R19). |
| R41 | **The payout on the ledger.** A Transaction of type `TransferOut` with one `Principal` cash leg on the Account, amount = − the withdrawal's amount; source `Payment` (4) with the withdrawal's PublicId as source id; `bookedAt` = platform time when it is posted (ADR 0021 rule 10), or the last instant of the debit line's value date when the line is late, that day is open for the Account and the cash of that day covers it ([outside-date-booking](outside-date-booking.md) R11, R16, R34, accepted 2026-11-30); memo `Withdrawal`; `reference` `null`; and a **payment detail**: the line's value date, the reference sent, the payee name and the masked payee account. Built by `Transaction.PostPayout` without the manual entry matrix (custody-modes R7). `CreatedBy` is the worker's system name. |
| R42 | **Returned payout.** A credit line whose `returnOf` is the line of a `Paid` withdrawal's payout, with the same amount, returns it: in one database transaction the platform posts `Transaction.Reverse` of the payout with source `Payment` and the same withdrawal PublicId (transaction-source R7), copying the payment detail; the withdrawal becomes `Returned` with the line's `returnReason`; the payment becomes `Returned`; the line becomes `Matched` with method `PaymentReturn` (Account and Reversal). A Disabled Customer does not stop it. A Closed Account → nothing is posted and the line becomes `Unmatched` with reason `AccountClosed`; a TenantAdmin reopens the Account and matches the line by hand as a deposit (deposit-matching R26). A different amount → `Unmatched` with `PaymentMismatch`, a suspense line the TenantAdmin handles like any receipt. A returned payout of an earlier withdrawal of a closing account → nothing posted, line `Unmatched` with reason `AccountClosing` (account-closure R14). A return to a Closed account stays `AccountClosed`, also after a completed closure (account-closure R21). It is not bounded by the close date of the Tenant: the Reversal is booked at the platform time, whatever period the original is booked in ([period-close](period-close.md) R23). |
| R43 | **No hand reverse.** `Payment` is not a hand-reversible source (transaction-source R12). `POST /transactions/{id}/reverse` of a payout or its Reversal → 400 by transaction-source R13. |
| R44 | **Statement line additions.** Unmatched reason `PaymentMismatch = 7`. Match methods `Payment = 2`, `PaymentReturn = 3`. A `Matched` line still has an Account and a Transaction, so the Matched CHECK of `0041` is unchanged. The line item gains `relatedLineId` (the PublicId of the line this line returns, `null` otherwise), `withdrawalId` (on a payout line and a returned payout line) and `returnReason`. `GET /statement-lines` gains an optional `direction` filter (`Credit`, `Debit`; unknown → 400 `errors.Direction`). |

### 4.6 The manual entry matrix

| ID | Rule |
| --- | --- |
| R45 | **Hand `TransferOut` refused on a Custodial account.** The manual entry matrix cell `TransferOut` / Custodial becomes **refused**: `POST /transactions/transfer-out` → 400 `errors.AccountId` (transaction-create-routes R5) with the message `Withdrawals from a Custodial account are paid to the customer's nominated bank account. Request a withdrawal.`, for every caller, SystemAdmin included. External accounts unchanged. A `TransferOut` entered by hand before this slice keeps source `Manual` and can still be reversed by hand. |
| R46 | Removed 2026-11-22 (account-closure R23): a hand `CloseOut` of a remainder below the minor unit. A hand `CloseOut` on a Custodial account is refused for every amount; the remainder is written off by the account closure. |
| R47 | **Same Customer on Custodial transfers (roadmap D14).** `POST /transactions/transfer` between two Custodial accounts of two different Customers → 400 `errors.ToAccountId` with the message `Cash can be transferred between Custodial accounts of the same customer only.` Without it, cash could reach another Customer's account and leave through that Customer's own verified bank account, around the review of a third-party payment (roadmap X4). External accounts unchanged. Existing transfers stay and can still be reversed. A transfer with a fund account on either side → 400 `errors.ToAccountId`, `Cash is not transferred into or out of a fund account.` ([managed-funds.md](managed-funds.md) R26; accepted and landed 2026-12-25). |

### 4.7 The simulator bank, payments side (S1 payments)

Amendment to [simulator.md](simulator.md) and [deposit-matching.md](deposit-matching.md) §4.6. Party routes stay under `/party/bank/…`, control routes under `/control/bank/…`.

| ID | Rule |
| --- | --- |
| R48 | **Wire item.** Deposit-matching R45 gains `endToEndId`, `returnOf` and `returnReason` (each a string or `null`) and `direction` `Debit`. On a debit line the `payerName` and `payerAccount` fields carry the payee: the account the money went to. |
| R49 | **Payment route.** Party port: `POST /party/bank/accounts/{accountNumber}/payments` with `{ instructionId, amount, currency, reference, payee: { accountNumber, name } }`. `instructionId` 1–100 characters. Unknown trust account → 404. A body that breaks the field rules (amount `> 0` with at most 4 decimals, currency = the account's, `reference` ≤ 18, payee number by deposit-matching R38's shape, name 1–140) → 400. Key and outage as every party route (simulator R27, R30). |
| R50 | **Answer.** 200 `{ "paymentId", "status": "Accepted" }` or 200 `{ "paymentId", "status": "Rejected", "reason" }`. `paymentId` is `{WorldId:N}-P{n}`, never repeated (simulator R25). The payment mode (R52) decides. |
| R51 | **Idempotent on the instruction id (ADR 0021 rule 13).** A second call with the same `instructionId` on the same account and the same body → the first answer again, nothing new. The same `instructionId` with another body → 409. |
| R52 | **Payment mode.** `POST /control/bank/payment-mode` `{ "mode": "Execute" | "Hold" | "Reject", "reason"? }` sets how the bank answers new payments: `Execute` (default) accepts and executes at once; `Hold` accepts and leaves the payment held; `Reject` rejects with `reason` (one of R34's names, required with `Reject`, else 400 `errors.Reason`). Log action `BankPaymentModeChanged`. A reset sets `Execute`. |
| R53 | **Execute.** An executed payment adds a **debit** line on the trust account: the payment's amount, value date = the simulator date, `endToEndId` = the `instructionId`, `reference` = the payment's, payee in the payer fields (R48). It enters the feed at once (deposit-matching R43). `POST /control/bank/payments/{paymentId}/execute` executes a held payment (400 `errors.Status` otherwise). Log action `BankPaymentExecuted`. A payment to one of the simulator's own bank accounts also adds a credit line there ([fund-dealing.md](fund-dealing.md) R31; accepted 2026-12-26, landed 2026-12-26). |
| R54 | **Return a payment.** `POST /control/bank/payments/{paymentId}/return` `{ "reason", "availableAfter"? }` on an executed payment not returned before (else 400 `errors.Status`) adds a **credit** line: the same amount, `returnOf` = the payment's debit line id, `returnReason` = `reason` (1–140), payer fields = the payee; `availableAfter` as deposit-matching R41. Log action `BankPaymentReturned`. |
| R55 | **Its own books.** `GET /control/bank/payments` lists payments newest first (envelope as simulator R28) with status (`Accepted`, `Held`, `Executed`, `Returned`, `Rejected`), mode at the time, instruction id and the lines they caused. The account `balance` (deposit-matching R46) includes debit lines. The simulator does not refuse a payment for the balance; `InsufficientFunds` comes only from the `Reject` mode (§11 point 21). A payment received on the party port is not a control action and is not in the control log. |
| R56 | **Reset.** A reset also empties the payments and sets the mode to `Execute` (simulator R24). |
| R57 | **No platform knowledge.** The simulator stores `instructionId` as an opaque string and echoes it as `endToEndId`. It does not read withdrawals or nominated bank accounts (simulator R33). |

### 4.8 The platform adapters

| ID | Rule |
| --- | --- |
| R58 | **`IBankPayments` and `SimulatorBankPayments`.** The port sends one payment for a connection and a trust account number and returns `Accepted(paymentId)`, `Rejected(reason)` or a failure. The adapter for `Adapter = Simulator` calls R49 at the connection's `BaseUrl` with `X-Api-Key`, the connection's timeout, and its own wire types. Failures as deposit-matching R49: no connection → `Unreachable`; timeout → `Timeout`; 401 → `Unauthorized`; 503 → `Unavailable`; 404 → `UnknownAccount`; 400, 409, any other status or an unreadable body → `BadResponse`. A `BadResponse` payment stays `Pending` and is sent again; the body is built from stored data only, so a 409 cannot come from a changed body. `BankPaymentRequest` carries either a payee or the outside id of the line returned (`returnOf`). |
| R59 | **`SimulatorBankFeed`.** Reads the three new wire fields (R38) and debit lines. |

Policies: the six of R1 and R17 (new). Grants: as R1 and R17.

---

## 5. Domain

| Type | Kind | Change |
| --- | --- | --- |
| `NominatedBankAccount` | Aggregate (new) | `TenantId`, `PublicId`, `CustomerId`, `Currency`, `BankName`, `AccountName`, `AccountNumber`, `Status`, added (`ByUserId`, `At`), review (`ByUserId`, `At`, `Note`), removal (`ByUserId`, `At`, `Note`), `RowVersion`. `Add(...)`, `Verify(byUserId, note, at)`, `Reject(...)`, `Remove(...)`. Holds R2, R6–R9, R11, R12 |
| `NominatedBankAccountStatus` | Enum (new) | `Pending = 0`, `Verified = 1`, `Rejected = 2`, `Removed = 3` |
| `Withdrawal` | Aggregate (new) | `TenantId`, `PublicId`, `AccountId`, `NominatedBankAccountId`, `Amount`, `Currency`, `Reference`, `Memo`, `Status`, requested (`ByUserId`, `At`), decision (`Action`, `ByUserId`, `At`, `Note`), `PayoutTransactionId`, `ReturnTransactionId`, `FailureReason`, `ReturnReason`, `RowVersion`. `Request(...)`, `Approve`, `Reject`, `Cancel`, `MarkSent`, `MarkPaid(transactionId)`, `MarkFailed(reason)`, `MarkReturned(transactionId, reason)`; `IsOpen`. Holds R24, R27, R28 |
| `WithdrawalStatus` | Enum (new) | `Requested = 0`, `Approved = 1`, `Sent = 2`, `Paid = 3`, `Rejected = 4`, `Cancelled = 5`, `Failed = 6`, `Returned = 7` |
| `WithdrawalDecision` | Enum (new) | `Approved = 0`, `Rejected = 1`, `Cancelled = 2` |
| `OutgoingPayment` | Aggregate (new) | `TenantId`, `PublicId`, `ClientMoneyAccountId`, `Connection`, `InstructionPublicId`, `WithdrawalId`, `Amount`, `Currency`, `Reference`, `Status`, `Attempts`, `LastAttemptAt`, `LastFailure`, `BankPaymentId`, `AcceptedAt`, `RejectReason`, `RowVersion`. `ForWithdrawal(...)`, `RecordAttempt(at)`, `Accept(paymentId, at)`, `Reject(reason)`, `RecordFailure(failure)`, `Cancel()` (only with no attempt), `MarkPaid()`, `MarkReturned()` |
| `OutgoingPaymentStatus` / `PaymentRejectReason` | Enums (new) | `Pending = 0`, `Accepted = 1`, `Rejected = 2`, `Cancelled = 3`, `Paid = 4`, `Returned = 5`; `InvalidAccount = 0`, `AccountClosed = 1`, `InsufficientFunds = 2`, `Refused = 3`. `LastFailure` reuses `BankFeedFailure` values 0–5 |
| `BankStatementLine` | Aggregate (existing) | `EndToEndId`, `ReturnOfOutsideId`, `RelatedLineId`, `ReturnReason`, `WithdrawalId`. `Receive(...)` takes the three wire fields. New: `MarkPayout(accountId, transactionId, withdrawalId, at)`, `MarkPaymentReturn(accountId, transactionId, withdrawalId, relatedLineId, at)`, `MarkPaymentMismatch()`. `UnmatchedReason.PaymentMismatch = 7`; `StatementLineMatchMethod.Payment = 2`, `PaymentReturn = 3` |
| `TransactionSourceKind` | Enum (existing) | Add `Payment = 4`. Not hand-reversible |
| `TransactionSource` | VO (existing) | `TransactionSource.Payment(Guid withdrawalPublicId)`; the id must not be empty |
| `TransactionPaymentDetail` | Entity (new, child of `Transaction`) | `ValueDate`, `Reference`, `PayeeName`, `PayeeAccount` (masked). 0..1 per Transaction |
| `Transaction` | Aggregate (existing) | `PostPayout(tenantId, account, amount, bookedAt, source, paymentDetail)`: one `TransferOut` cash leg, `amount > 0` given and posted negative, source kind must be `Payment`. `Reverse` copies the payment detail |
| `CustodyRules` | Static (existing) | `AllowsManualEntry(Custodial, TransferOut)` → `false` with the R45 message; `CloseOutMessage(currency)` for R46; `AllowsCustodialTransfer(fromCustomerId, toCustomerId)` for R47. The matrix still lives in one Domain class |
| `AvailableCash` | Static (new) | `Of(cashSum, reserved)`; `Allows(cashSumAfter, reserved)` (R35–R37) |
| `AccountNumberMask` | Static (existing `PayerAccountMask`, renamed) | Used for payee and nominated account numbers too |

```text
NominatedBankAccount.Add(...)                         -> Pending
  Verify(by, note, at)   Pending -> Verified          by != addedBy
  Reject(by, note, at)   Pending -> Rejected          by != addedBy
  Remove(by, note, at)   Pending | Verified -> Removed

Withdrawal.Request(...)                               -> Requested (reserves)
  Approve(by, note?, at)   Requested -> Approved      by != requestedBy
  Reject(by, note, at)     Requested -> Rejected      by != requestedBy
  Cancel(by, note?, at)    Requested | Approved (payment not attempted) -> Cancelled
  MarkSent()               Approved -> Sent
  MarkFailed(reason)       Approved -> Failed
  MarkPaid(txId)           Approved | Sent -> Paid
  MarkReturned(txId, why)  Paid -> Returned
  IsOpen = Requested | Approved | Sent

OutgoingPayment: Pending -> Accepted | Rejected | Cancelled (no attempt) ; Pending | Accepted -> Paid ; Paid -> Returned
```

Invariants:

- A nominated bank account's details never change; it is verified or rejected by someone other than the person who added it.
- A withdrawal is approved or rejected by a TenantAdmin other than the person who requested it.
- On a Custodial account, cash `SUM − reserved ≥ 0` after every write except a payout. Held by Application under the Account lock (R22, R36).
- A payout has source `Payment` with the PublicId of its withdrawal, and a payment detail. A withdrawal has at most one payout and at most one return Reversal. Held by `PostPayout`, the withdrawal and the statement line processing.
- An outgoing payment is unique on its instruction PublicId and is cancelled only before its first attempt.
- On a Custodial account no person enters a `TransferOut`, a `CloseOut` of more than a remainder, or an `InternalTransfer` to another Customer. Held by `CustodyRules`, called by Application.

Domain events: none.

Update [domain-model.md](../domain-model.md) §8.5, §8.6 and §8.9, and add §8.10 (nominated bank account) and §8.11 (withdrawal, outgoing payment), when this spec is accepted.

---

## 6. Database

Forward only. Do not add EF migrations.

### 6.1 Script `0042_nominated_bank_accounts.sql`

| Table | Change | Index / FK |
| --- | --- | --- |
| `NominatedBankAccounts` | Add | PK `Id`. Unique `PublicId`. FK `TenantId` → `Tenants`; `Currency` → `Currencies.Code`; `(TenantId, CustomerId)`, `(TenantId, AddedByUserId)`, `(TenantId, ReviewedByUserId)`, `(TenantId, RemovedByUserId)` → `Users (TenantId, Id)`, all RESTRICT. Unique filtered `UX_NominatedBankAccounts_Customer_Number` on `(TenantId, CustomerId, AccountNumberKey, Currency) WHERE Status IN (0, 1)` (R5). Index `(TenantId, Status, AddedAt DESC)` |

| Column | Type | Null | Notes |
| --- | --- | --- | --- |
| Id | int identity | no | |
| PublicId | uniqueidentifier | no | |
| TenantId | int | no | Tenant query filter |
| CustomerId | int | no | A `Users` row with role Customer |
| Currency | char(3) | no | |
| BankName | nvarchar(100) | no | |
| AccountName | nvarchar(140) | no | |
| AccountNumber | nvarchar(34) | no | As entered, trimmed |
| AccountNumberKey | nvarchar(34) | no | Upper case, spaces and hyphens removed (R5) |
| Status | int | no | CHECK 0–3 |
| AddedByUserId, AddedAt | int, datetimeoffset | no | |
| ReviewedByUserId, ReviewedAt, ReviewNote | int, datetimeoffset, nvarchar(200) | yes | Set together or not at all (CHECK). Set when `Status IN (1, 2)`; null when `Status = 0`; either when `Status = 3` (removed after or before a verify) |
| RemovedByUserId, RemovedAt, RemovedNote | int, datetimeoffset, nvarchar(200) | yes | All set iff `Status = 3` (CHECK) |
| Created, CreatedBy, LastModified, LastModifiedBy | audit | | |
| RowVersion | rowversion | no | |

### 6.2 Script `0043_withdrawals.sql`

| Table | Change | Index / FK |
| --- | --- | --- |
| `Withdrawals` | Add | PK `Id`. Unique `PublicId`. FK `TenantId` → `Tenants`; `(TenantId, AccountId)` → `Accounts`; `(TenantId, NominatedBankAccountId)` → `NominatedBankAccounts`; `(TenantId, RequestedByUserId)`, `(TenantId, DecisionByUserId)` → `Users`; `(TenantId, PayoutTransactionId)`, `(TenantId, ReturnTransactionId)` → `Transactions`; all RESTRICT. Index `(TenantId, AccountId, Status)` for reserved cash; index `(TenantId, Status, RequestedAt DESC)` |
| `OutgoingPayments` | Add | PK `Id`. Unique `PublicId`. Unique `UX_OutgoingPayments_Instruction` on `InstructionPublicId`. FK `TenantId` → `Tenants`; `ClientMoneyAccountId` → `ClientMoneyAccounts`; `(TenantId, WithdrawalId)` → `Withdrawals`; all RESTRICT. Index `(Connection, Status, Id)` for the send step |
| `TransactionPaymentDetails` | Add | PK `TransactionId`; `TenantId`; FK `(TenantId, TransactionId)` → `Transactions (TenantId, Id)` RESTRICT, as `TransactionBankReceiptDetails` |
| `BankStatementLines` | Add `EndToEndId nvarchar(100) NULL`, `ReturnOfOutsideId nvarchar(100) NULL`, `ReturnReason nvarchar(140) NULL`, `RelatedLineId int NULL`, `WithdrawalId int NULL`. Widen `UnmatchedReason` CHECK to 0–7 and `MatchMethod` CHECK to 0–3. The Matched CHECK is unchanged | FK `(TenantId, RelatedLineId)` → `BankStatementLines`, `(TenantId, WithdrawalId)` → `Withdrawals`, RESTRICT. Index `(Connection, EndToEndId)` filtered `WHERE EndToEndId IS NOT NULL`; index `(Connection, ReturnOfOutsideId)` filtered `WHERE ReturnOfOutsideId IS NOT NULL` |
| `Transactions` | Drop and re-add `CK_Transactions_SourceKind` (`BETWEEN 0 AND 4`) and `CK_Transactions_SourcePublicId` (`(SourceKind IN (0, 1) AND SourcePublicId IS NULL) OR (SourceKind IN (2, 3, 4) AND SourcePublicId IS NOT NULL)`) | none |

`Withdrawals`: `Id`, `PublicId`, `TenantId`, `AccountId`, `NominatedBankAccountId`, `Amount decimal(18,4)` (CHECK `> 0`), `Currency char(3)`, `Reference nvarchar(18)`, `Memo nvarchar(200) NULL`, `Status int` (CHECK 0–7), `RequestedByUserId`, `RequestedAt`, `DecisionAction int NULL` (CHECK 0–2), `DecisionByUserId`, `DecisionAt`, `DecisionNote nvarchar(200)` (all null, or all but the note set), `PayoutTransactionId int NULL` (set iff `Status IN (3, 7)`), `ReturnTransactionId int NULL` (set iff `Status = 7`), `FailureReason int NULL` (set iff `Status = 6`), `ReturnReason nvarchar(140) NULL`, audit, `RowVersion`.

`OutgoingPayments`: `Id`, `PublicId`, `TenantId`, `ClientMoneyAccountId`, `Connection nvarchar(50)`, `InstructionPublicId uniqueidentifier`, `WithdrawalId int NOT NULL`, `Amount decimal(18,4)`, `Currency char(3)`, `Reference nvarchar(18) NULL`, `Status int` (CHECK 0–5), `Attempts int` (default 0), `LastAttemptAt datetimeoffset NULL`, `LastFailure int NULL` (CHECK 0–5), `BankPaymentId nvarchar(100) NULL`, `AcceptedAt datetimeoffset NULL`, `RejectReason int NULL` (CHECK 0–3), audit, `RowVersion`. [bank-returns.md](bank-returns.md) adds the kind and the returned line in its own script.

`TransactionPaymentDetails`: `TransactionId int` PK, `TenantId int NOT NULL`, `ValueDate date NOT NULL`, `Reference nvarchar(18) NULL`, `PayeeName nvarchar(140) NULL`, `PayeeAccount nvarchar(40) NULL`.

No back-fill: no Transaction has source `Payment` before this slice; existing statement lines keep null in the new columns. Debit lines already stored as `Received` have no `endToEndId` and stay as they are (R39); the simulator sent none before this slice (deposit-matching R14).

### 6.3 Simulator script `database/simulator/0004_bank_payments.sql`

| Table | Content |
| --- | --- |
| `BankPayments` | `Id bigint` identity PK, `PaymentId nvarchar(100)` unique, `BankAccountId` FK, `InstructionId nvarchar(100)`, unique `(BankAccountId, InstructionId)`, `RequestHash varbinary(32)`, `Amount decimal(18,4)`, `Reference nvarchar(18) NULL`, `PayeeAccountNumber nvarchar(34)`, `PayeeName nvarchar(140)`, `Status int`, `RejectReason nvarchar(30) NULL`, `Mode int`, `ReceivedAt` (simulator time), `DebitLineId bigint NULL`, `ReturnLineId bigint NULL` |
| `BankLines` | Add `EndToEndId nvarchar(100) NULL`, `ReturnOfLineId bigint NULL` (FK self), `ReturnReason nvarchar(140) NULL` |
| `World` | Add `NextPaymentNumber bigint NOT NULL DEFAULT 1`, `BankPaymentMode int NOT NULL DEFAULT 0`, `BankPaymentRejectReason nvarchar(30) NULL` |

A reset deletes `BankPayments` with the other bank tables and resets the three `World` columns (R56).

Update [database-design.md](../database-design.md) §9, §11.4, §11.9 and §15, and add §11.10 and §11.11, when this spec is accepted.

---

## 7. Application use cases

| Kind | Name | Change |
| --- | --- | --- |
| Command | `AddNominatedBankAccount`, `VerifyNominatedBankAccount`, `RejectNominatedBankAccount`, `RemoveNominatedBankAccount` (new) | R1–R12, R14 |
| Query | `GetNominatedBankAccounts`, `GetNominatedBankAccountById` (new) | R1, R13, R16 |
| Command | `RequestWithdrawal` (new) | R17–R23; `Idempotency-Key` |
| Command | `ApproveWithdrawal`, `RejectWithdrawal`, `CancelWithdrawal` (new) | R27–R30 |
| Query | `GetWithdrawals`, `GetWithdrawalById` (new) | R17, R25, R26 |
| Port | `IBankPayments` (new) | `Task<BankPaymentResult> SendAsync(BankPaymentRequest request, CancellationToken)`. `BankPaymentRequest(Connection, TrustAccountNumber, InstructionId, Amount, Currency, Reference?, Payee)`. Infrastructure dispatches by connection (deposit-matching R1) |
| Service | `SendBankPayments(connection)` (new) | R32–R34. A `RunAsync(connection)` service like `PullBankStatements` (deposit-matching notes from landing) |
| Job | `BankStatementSyncJob` (existing) | Runs `SendBankPayments`, `PullBankStatements`, `ProcessStatementLines` in that order (R32, R39) |
| Service | `PullBankStatements` (existing) | Stores the three new fields (R38) |
| Service | `ProcessStatementLines` (existing) | Payouts and returned payouts (R39–R42) |
| Service | `AccountCash` (new, Application) | `SumAsync`, `ReservedAsync`, `AvailableAsync` for one Account under its lock; replaces the direct `TransactionCash.SumAsync` checks of R36 |
| Command | `CreateInternalTransfer`, `CreateFxConversion`, `CreateAdjustment`, `ReverseTransaction`, `RebalanceAccount`, `UnmatchStatementLine` | R36, R37 (Custodial); `CreateInternalTransfer` R47 |
| Command | `CreateCashEntry` ([transaction-create-routes.md](transaction-create-routes.md) §7) | R45. A Custodial account is refused before any cash is read, so R36 and R37 are not reached there (transaction-create-routes R10) |
| Query | `GetAccounts`, `GetAccountById`, `GetAccountCashBalance` | Map `reservedCash` and `availableCash` (R35) |
| Query | `GetTransactions`, `GetTransactionById` | Map `payment` (R41) and source kind `Payment` |
| Query | `GetStatementLines`, `GetStatementLineById` | R44 |

Where each rule lives:

| Rule | Where |
| --- | --- |
| Nominated account transitions, four eyes (R7–R9) | `NominatedBankAccount` |
| Withdrawal transitions, four eyes (R24, R27, R28) | `Withdrawal` |
| Cancel before the first attempt (R30) | `OutgoingPayment.Cancel`, called by `CancelWithdrawal` in the same transaction |
| Reserve and available cash (R22, R35–R37) | `AccountCash` with `AvailableCash`, under the Account lock in each handler |
| Matrix (R45–R47) | `CustodyRules` |
| Which lines are processed (R39) | `ProcessStatementLines` |

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| GET | `/nominated-bank-accounts` | `nominated-bank-accounts.read` | 200 envelope | 400 / 401 / 403 |
| GET | `/nominated-bank-accounts/{id}` | `nominated-bank-accounts.read` | 200 item | 401 / 403 / 404 |
| POST | `/nominated-bank-accounts` | `nominated-bank-accounts.manage` | 201 `{ id }` | 400 / 401 / 403 / 404 |
| POST | `/nominated-bank-accounts/{id}/verify` | `nominated-bank-accounts.verify` | 204 | 400 / 401 / 403 / 404 / 409 |
| POST | `/nominated-bank-accounts/{id}/reject` | `nominated-bank-accounts.verify` | 204 | 400 / 401 / 403 / 404 / 409 |
| POST | `/nominated-bank-accounts/{id}/remove` | `nominated-bank-accounts.manage` | 204 | 400 / 401 / 403 / 404 / 409 |
| GET | `/withdrawals` | `withdrawals.read` | 200 envelope | 400 / 401 / 403 |
| GET | `/withdrawals/{id}` | `withdrawals.read` | 200 item | 401 / 403 / 404 |
| POST | `/withdrawals` | `withdrawals.request` | 201 `{ id }` | 400 / 401 / 403 / 404 / 409 |
| POST | `/withdrawals/{id}/approve` | `withdrawals.approve` | 204 | 400 / 401 / 403 / 404 / 409 |
| POST | `/withdrawals/{id}/reject` | `withdrawals.approve` | 204 | 400 / 401 / 403 / 404 / 409 |
| POST | `/withdrawals/{id}/cancel` | `withdrawals.request` | 204 | 400 / 401 / 403 / 404 / 409 |
| GET | `/accounts`, `/accounts/{id}`, `/accounts/{id}/cash-balance` | unchanged | item has `reservedCash`, `availableCash` | — |
| POST | `/transactions/transfer-out`, `/transactions/close-out` | unchanged | — | 400 `errors.AccountId` on a Custodial account (R45; account-closure R23) |
| POST | `/transactions/transfer` | unchanged | — | adds 400 `errors.ToAccountId` (R47); R37 |
| POST | `/transactions/fx`, `/transactions/adjustment`, `/transactions/{id}/reverse`, `/accounts/{id}/rebalance`, `/statement-lines/{id}/unmatch` | unchanged | — | R37 |
| GET | `/transactions`, `/transactions/{id}` | unchanged | item has `payment`; `source.kind` may be `Payment` | — |
| GET | `/statement-lines[/{id}]` | unchanged | R44 fields; `direction` filter | adds 400 `errors.Direction` |

### 8.1 Bodies

Nominated bank account, add:

```json
{
  "customerId": "<customer publicId>",
  "currency": "USD",
  "bankName": "ANZ",
  "accountName": "J Smith",
  "accountNumber": "06-0123-0456789-00"
}
```

Item:

```json
{
  "id": "<publicId>",
  "customerId": "<customer publicId>",
  "currency": "USD",
  "bankName": "ANZ",
  "accountName": "J Smith",
  "accountNumber": "06-0123-0456789-00",
  "status": "Verified",
  "added": { "by": { "id": "<user publicId>", "name": "Alex Adviser" }, "at": "2026-11-20T03:00:00Z" },
  "review": { "by": { "id": "<user publicId>", "name": "Ana Admin" }, "at": "2026-11-20T03:10:00Z", "note": "Bank statement sighted 2026-11-20" },
  "removal": null,
  "rowVersion": "<base64>"
}
```

Verify, reject, remove: `{ "note": "…", "rowVersion": "<base64>" }`.

Withdrawal, request (`Idempotency-Key` header):

```json
{
  "accountId": "<account publicId>",
  "nominatedBankAccountId": "<nominated bank account publicId>",
  "amount": 300.00,
  "reference": null,
  "memo": "Customer asked by phone 2026-11-20"
}
```

Item:

```json
{
  "id": "<withdrawal publicId>",
  "accountId": "<account publicId>",
  "customerId": "<customer publicId>",
  "nominatedBankAccount": { "id": "<publicId>", "bankName": "ANZ", "accountName": "J Smith", "accountNumber": "****8900" },
  "amount": 300.00,
  "currency": "USD",
  "reference": "K7M3Q9PXB",
  "memo": "Customer asked by phone 2026-11-20",
  "status": "Sent",
  "requestedBy": { "id": "<user publicId>", "name": "Alex Adviser" },
  "requestedAt": "2026-11-20T04:00:00Z",
  "decision": { "action": "Approved", "by": { "id": "<user publicId>", "name": "Ana Admin" }, "at": "2026-11-20T04:05:00Z", "note": null },
  "payment": { "status": "Accepted", "attempts": 1, "lastAttemptAt": "2026-11-20T04:06:00Z", "lastFailure": null, "sentAt": "2026-11-20T04:06:01Z" },
  "payoutTransactionId": null,
  "returnTransactionId": null,
  "failureReason": null,
  "returnReason": null,
  "rowVersion": "<base64>"
}
```

Approve, cancel: `{ "rowVersion": "<base64>", "note": null }`. Reject: `{ "rowVersion": "<base64>", "note": "Customer has not confirmed" }`.

Account item and `cash-balance` (other fields unchanged):

```json
{ "cashBalance": 1000.00, "reservedCash": 300.00, "availableCash": 700.00, "currency": "USD" }
```

Transaction item of a payout:

```json
{
  "id": "<transaction publicId>",
  "type": "TransferOut",
  "bookedAt": "2026-11-20T04:07:02Z",
  "memo": "Withdrawal",
  "reference": null,
  "source": { "kind": "Payment", "id": "<withdrawal publicId>" },
  "payment": { "valueDate": "2026-11-20", "reference": "K7M3Q9PXB", "payeeName": "J Smith", "payeeAccount": "****8900" },
  "bankReceipt": null,
  "cash": [ { "accountId": "<account publicId>", "amount": -300.00, "currency": "USD", "...": "..." } ],
  "...": "..."
}
```

Statement line item, additions (other fields as deposit-matching §8.1):

```json
{
  "direction": "Debit",
  "status": "Matched",
  "relatedLineId": null,
  "withdrawalId": "<withdrawal publicId>",
  "returnReason": null,
  "match": { "accountId": "<account publicId>", "customerId": "<customer publicId>", "transactionId": "<payout publicId>", "method": "Payment", "at": "…" }
}
```

Simulator, party port, `POST /party/bank/accounts/SIM-DEMO-USD/payments`:

```json
{
  "instructionId": "6b1f…",
  "amount": 300.00,
  "currency": "USD",
  "reference": "K7M3Q9PXB",
  "payee": { "accountNumber": "06-0123-0456789-00", "name": "J Smith" }
}
```

```json
{ "paymentId": "3f2c…e1-P4", "status": "Accepted" }
```

Feed item of the payout: `{ "id": "3f2c…e1-L12", "direction": "Debit", "amount": 300.00, "endToEndId": "6b1f…", "returnOf": null, "returnReason": null, "payerName": "J Smith", "payerAccount": "06-0123-0456789-00", "reference": "K7M3Q9PXB", "...": "..." }`.

Control log actions gain `BankPaymentModeChanged`, `BankPaymentExecuted` and `BankPaymentReturned`.

### 8.2 Errors

All refusals are ordinary validation (400 with `errors`, no problem `code`) except where named.

| Case | Response |
| --- | --- |
| Caller without the permission of the route | 403 |
| A nominated bank account, withdrawal or Account outside scope, of another Tenant, or missing | 404 |
| `tenantId` in a query or body | 400 |
| Duplicate nominated bank account | 400 `errors.AccountNumber` |
| Verify or reject by the person who added; approve or reject by the requester | 400 `errors.Status` |
| Action from a wrong status; cancel after the first attempt | 400 `errors.Status` |
| Missing note where required | 400 `errors.Note` |
| Missing / stale `rowVersion` | 400 / 409 `stale_row_version` |
| Withdrawal from an External account; no active client money account on approve | 400 `errors.AccountId` |
| Nominated bank account not verified, or in another currency | 400 `errors.NominatedBankAccountId` |
| Amount above available cash, or too many decimals | 400 `errors.Amount` |
| Closed Account | 400 (posting R6) |
| Disabled Customer | 400 `disabled` / `target=user` |
| Missing `Idempotency-Key` on request / same key other body | 400 / 409 |
| A Custodial write below reserved cash | 400 (R37) |
| Hand `TransferOut` or `CloseOut` on a Custodial account | 400 `errors.AccountId` on its route |
| Transfer between two Customers' Custodial accounts | 400 `errors.ToAccountId` |
| Hand reverse of a payout or its Reversal | 400 (transaction-source R13) |
| Unknown `direction` on `GET /statement-lines` | 400 `errors.Direction` |

Cross-tenant or wrong-collection id → **404**, not 403. Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these rules.

---

## 9. UI

Page contracts: [adviser-portal-dashboard.md](../adviser-portal/adviser-portal-dashboard.md) (D40–D49) and [customer-portal.md](../customer-portal/customer-portal.md) (C22–C25), amended and accepted together with this spec. The Adviser Portal BFF's prefix allow-list ([bff-adviser-portal.md](bff-adviser-portal.md) R20) and the Customer Portal BFF's ([bff-customer-portal.md](bff-customer-portal.md) R20) gain `/nominated-bank-accounts` and `/withdrawals`. Back Office: none.

**Adviser Portal**

| ID | Behaviour |
| --- | --- |
| D40 | `/customers/:id` gains a "Bank accounts" section from `GET /nominated-bank-accounts?customerId=`: Bank, Account name, Account number, Currency, Status (Pending "Waiting for check", Verified "Verified", Rejected "Rejected", Removed "Removed"), Added by. Removed and Rejected rows are behind "Show removed". An "Add bank account" button opens D41. Each Pending or Verified row has Remove (D43). |
| D41 | Add form: Bank, Account name, Account number, Currency (enabled currencies). A sentence above it: "Add only an account in the customer's own name. A firm administrator checks it before money can be paid to it." A 400 is shown at its field. Success returns to the Customer page. |
| D42 | A TenantAdmin sees a nav item "Bank account checks" (`/nominated-bank-accounts`), listing Pending rows of the firm: Customer, Bank, Account name, Account number, Currency, Added by, Added. A row opens a dialog with every field and Verify and Reject, each with a required note ("What did you check?" / "Why is it rejected?"). On a row the TenantAdmin added, both buttons are disabled with "Added by you. Another administrator must check it." An Adviser does not see the nav item; a 403 on the route shows "Only a firm administrator can check bank accounts." A 409 reloads with "This bank account changed. Check it and try again." |
| D43 | Remove asks for a required note in a dialog: "Remove this bank account? Withdrawals already approved to it are still paid." |
| D44 | D18 and D39 change: on a Custodial account the action buttons and the type selector no longer offer TransferOut, and offer CloseOut only when `0 < cashBalance <` the minor unit. A "Withdraw" button opens `/accounts/:id/withdraw` on an Open Custodial account. The account header shows "Cash", "Reserved for withdrawals" (only when not 0) and "Available". Open withdrawals of the account are listed under the holdings (D46 columns). On the transfer form (D19), a Custodial account of another Customer stays listed, greyed out, with the reason "Another customer". External accounts unchanged. |
| D45 | `/accounts/:id/withdraw`: To (the Customer's Verified bank accounts in the account's currency; none → "No verified bank account in USD. Add one on the customer page." with a link), Amount (shows "Available 700.00 USD"), Reference (placeholder: the deposit reference), Memo. Review: "Withdraw 300.00 USD from <account> to <bank> <accountName> ****8900. A firm administrator must approve it." Confirm posts `POST /withdrawals` with one `Idempotency-Key` per form open and opens `/withdrawals/:id`. A 400 is shown at its field. |
| D46 | Nav item "Withdrawals" (`/withdrawals`) for TenantAdmin and Adviser: Requested, Customer, Account, Amount, Currency, To, Status, Requested by. Status filter, default "Waiting for approval" (Requested); options Requested, Approved, Sent, Paid, Rejected, Cancelled, Failed, Returned, All. Status labels: Requested "Waiting for approval", Approved "Approved, sending", Sent "Sent to bank", Paid "Paid", Rejected "Rejected", Cancelled "Cancelled", Failed "Bank refused", Returned "Returned by bank". |
| D47 | `/withdrawals/:id` shows every field, the decision, the payment (attempts, last failure label as BO18), the failure or return reason, and links to the payout and the return Reversal (`/transactions/:id`). Actions: a TenantAdmin who did not request it sees Approve (optional note) and Reject (required note) on a Requested one; the requester sees "Waiting for another administrator to approve." in their place; an Adviser sees neither. Cancel (optional note) is offered on Requested, and on Approved while `payment.attempts` is 0. A 400 shows its sentence; a 409 reloads with "This withdrawal changed. Check it and try again." |
| D48 | `/transactions/:id` of a payout or its Reversal shows a "Payment" section: Value date, Reference, Payee, Payee account. The Source line (D26) shows "Withdrawal" for `Payment`, with a link to `/withdrawals/:source.id`. Reverse is not offered (D27). |
| D49 | The Bank receipts pages (D34, D35) gain a Direction filter (Receipts, the default; Payments out; All). New reason label: PaymentMismatch "Amount differs from the payment". New method labels: Payment "Paid by the platform", PaymentReturn "Payment returned". A line with a withdrawal links to `/withdrawals/:id`; a line with a related line links to it. A debit line offers no action. |

**Customer Portal**

| ID | Given | When | Then |
| --- | --- | --- | --- |
| C22 | Customer with nominated bank accounts | Profile page | A "Bank accounts" section lists Pending and Verified rows: Bank, Account name, Account number, Currency, and "Verified" or "Being checked". No add or remove control. "To change your bank accounts, contact your adviser." |
| C23 | Customer with a Custodial account | Account page | Under the cash balance: "Available to withdraw" with `availableCash`, and when `reservedCash` is not 0, "Withdrawals in progress" with it. |
| C24 | Customer with withdrawals on a Custodial account | Account page | A "Withdrawals" section lists open withdrawals and those of the last 90 days: Requested, Amount, To (****8900), Status ("Waiting for approval", "Approved", "Sent to bank", "Paid", "Rejected", "Cancelled", "Bank refused", "Returned by bank"). No action. No memo or note. |
| C25 | Customer with a payout on a Custodial account | Account page activity | The row is labelled "Withdrawal" instead of the `TransferOut` label and shows "Value date <date>" under it. Its Reversal stays "Reversal". A `TransferOut` without `payment` keeps today's label. |

### 9.1 Seeds and hosting

- `TestSeed`: one Verified nominated bank account in USD for the demo Customer (`SIM-PAYEE-0001`), added by the demo Adviser and verified by the demo TenantAdmin, so a withdrawal can be requested in Development without a check. Idempotent on (Customer, account number).
- `DevelopmentSmokeSeeder`, demo seed: no change.
- AppHost and VPS: no new key. The payment calls use the bank connection's `BaseUrl` and `ApiKey` (deposit-matching R1).
- TestAppHost: functional tests replace `IBankPayments` with a fake whose answers the test sets (§10).

---

## 10. Tests

The tests are the executable form of §4. Where they live:

| Project | Where |
| --- | --- |
| Domain.UnitTests | `Entities/WithdrawalTests.cs`, `NominatedBankAccountTests.cs`, `OutgoingPaymentTests.cs`, `PayoutTests.cs` |
| Application.FunctionalTests | Folders `Withdrawals/`, `NominatedBankAccounts/` and `StatementLines/`; `Custody/CustodialTransferOutRefusedTests.cs`, `CustodialAvailableCashTests.cs`, `CustodialTransferSameCustomerTests.cs` |
| Infrastructure.IntegrationTests | `AppliedSchema/WithdrawalsSchemaTests.cs`, `NominatedBankAccountsSchemaTests.cs`, `TestSeedNominatedBankAccountTests.cs` |
| Simulator.Tests | The simulator bank, payments side |

---

## 11. Locked in this spec

No new ADR. It follows [ADR 0021](../adr/0021-outside-parties-behind-ports.md) rules 1–20, and is the first slice to use rules 12–14 (instructions, idempotent outgoing calls, outcome as a signal). Roadmap D3 (instructions are their own aggregates; posting §1 amended), D6 (the Customer Portal stays read-only) and D14 (same Customer on Custodial transfers) are written as rules here.

| Item | Lock |
| --- | --- |
| Nominated bank account | Per Customer and currency, full number, immutable; Pending → Verified / Rejected by a TenantAdmin other than the adder; removed with a note. `/nominated-bank-accounts` |
| Withdrawal | Instruction aggregate, `/withdrawals`; reserved on request; approved by a TenantAdmin other than the requester; cancelled only before the first send attempt |
| Outgoing payment | One record per payment from a client money account, unique on the instruction PublicId; every one pays a withdrawal in this slice |
| Port and job | `IBankPayments`, adapter `SimulatorBankPayments`; sent by the existing `bank-statement-sync:{connection}` before its pull |
| Payout | `TransferOut`, source `Payment` (4) with the withdrawal id, payment detail, server `bookedAt`, posted from the debit line; reversed by the flow when the payout comes back |
| Available cash | Cash balance minus open withdrawals; every Custodial write that lowers cash keeps it `≥ 0`, except the payout |
| Matrix | Hand `TransferOut` refused; hand `CloseOut` only for a remainder; `InternalTransfer` same Customer only (all on Custodial) |
| Statement lines | Payout and returned payout lines processed; other debit lines wait for [bank-returns.md](bank-returns.md) |
| Permissions | `nominated-bank-accounts.read` / `.manage` / `.verify`, `withdrawals.read` / `.request` / `.approve` |
| Scripts | `0042_nominated_bank_accounts.sql`, `0043_withdrawals.sql`; simulator `0004_bank_payments.sql` |
| Problem codes, events | None added |

### Confirmed in review (2026-11-20)

Each point was confirmed in discussion on 2026-11-20 as recommended, and is written into the rules above as stated here. The alternatives are kept for the record.

1. **One spec for B5 and B6; the other debit lines in their own spec** (this file, [bank-returns.md](bank-returns.md)). Decided: one spec for the roadmap step, since no withdrawal exists without a nominated bank account and B5 alone ships nothing a person can use. Receipt returns, recalls and unknown debit lines, which deposit-matching left for B6, are step 6b, so each spec can be accepted and landed on its own. Alternatives: `nominated-bank-accounts.md` on its own first; or everything in one spec landed in stages.
2. **The full account number on the nominated bank account item** (R3). Decided: the platform pays to it, the TenantAdmin must check it, and it is the Customer's own; it is masked on the withdrawal, the payment detail and the statement. Alternative: mask it for the Customer and the Adviser, and show it in full only to the verifier.
3. **A nominated bank account has a currency, and a withdrawal pays only into the same currency** (R2, R20). Decided: no FX at payout (roadmap D20), and a USD account at a New Zealand bank is a separate account number anyway. Alternative: no currency on the nominated account, and the bank converts, which puts an outside rate the platform cannot see into the payment.
4. **Details never change** (R6). Decided: the same rule as client money accounts; a changed number is the classic payment fraud, so it must go through a new check. Alternative: an edit that sets the row back to Pending.
5. **Four eyes on verification** (R9). Decided: the verifier is a TenantAdmin and never the person who added the row; in the demo tenant the Adviser adds and the TenantAdmin verifies. Alternative: an Adviser may add and verify, with a TenantAdmin review later.
6. **Six new permissions** (R1, R17). Decided: read, manage and verify for each resource, so the approving permission can later move to an operations role (roadmap D5) without touching the others; SystemAdmin has none, as for `statement-lines.manage`. Alternative: reuse `customers.manage(-own)` and `transactions.create` for the writes.
7. **Withdrawal as an instruction, payout from the statement** (R24, R40; roadmap D3, ADR 0021 rules 12–14). Decided: the `TransferOut` is posted when the debit line arrives, not when the bank accepts the call; posting §1 is amended to say that instructions are separate aggregates and the Transaction itself is still posted in one step. Alternative: post at acceptance, and reverse on a later failure.
8. **Reserve on request, and every Custodial write respects it** (R22, R35–R37). Decided: reserving at request means nobody can spend money that is waiting for approval, so approval never fails for lack of cash. Flows (undo match, later a recall) and rebalance respect it too, so a payout never makes the cash `SUM` negative. Alternatives: reserve at approval, which lets the cash be spent between request and approval, so the approver must check cash again and may have to reject; or no reservation, which can leave a paid withdrawal on an account without the cash, a negative balance and a break with the bank.
9. **Only a TenantAdmin approves, and never their own request** (R28). Decided: the four-eyes rule is what the approval is for; an Adviser requests and cancels but never approves, also not another Adviser's request, so two Advisers cannot approve each other. A firm with one TenantAdmin has its Advisers request, or keeps two TenantAdmin logins, which is how very small firms work in practice. Alternative: allow self-approval when the tenant has a single TenantAdmin, recorded on the withdrawal.
10. **Cancel only before the first send attempt** (R30). Decided: after the first call the bank may have the payment, even if the answer was lost; cancelling then could let the money leave with nothing reserved. Alternative: a cancel call to the bank port, which a pull-only first version (ADR 0021 rule 5) does not have.
11. **One outgoing payment record, sent by the existing job** (R31, R32). Decided: one table holds attempts, failures and the bank's id for every payment out of a trust account (withdrawals here, receipt returns in [bank-returns.md](bank-returns.md)); the per-connection job sends before its pull, so a payment and its debit line can meet in one run. The job id stays `bank-statement-sync:{connection}`, so no deploy change. Alternatives: the send state on the withdrawal itself; a second recurring job `bank-payments:{connection}`; renaming the job to `bank-sync:{connection}`.
12. **The bank rejects at once or returns later** (R33, R42). Decided: a rejection is the answer to the call; a payment the bank accepted and could not complete comes back as a return credit line, as on a real statement. Alternative: a payment status feed (as pain.002), a second inbound feed for one case.
13. **Payout lines found by end-to-end id, a returned payout by the returned line's id** (R39). Decided: the platform sends its instruction id and the bank echoes it, as real payment schemes do; a return names the line it takes back. Alternative: match debit lines by amount and date, which is ambiguous when two withdrawals have the same amount.
14. **A payout is posted even for a Disabled Customer; a return to a Closed account waits in suspense** (R40, R42). Decided: the money has left; the books must follow the bank. A Closed account has a zero balance by rule, so the return is a new receipt for a person to place. Alternative: refuse both and list them for a TenantAdmin.
15. **Hand `TransferOut` refused for every caller** (R45). Decided: this is the cell step 6 closes; the adjustment is the break-glass write. Alternative: keep it for SystemAdmin.
16. **`CloseOut` limited to the rounding remainder now** (R46). Decided: with `TransferOut` refused, a hand `CloseOut` of the whole balance would be the one way to take cash out without the bank; limiting it keeps closing possible (withdraw, then close out the remainder) and leaves B8 the automation. Alternative: keep `CloseOut` as it is until B8 and keep the known-issue row for it.
17. **Roadmap D14 in this slice** (R47). Decided: a transfer to another Customer's Custodial account would let cash leave through that Customer's own verified bank account, and the approver would see nothing wrong; it closes with withdrawals. Alternative: its own small amendment to internal-transfers.
18. **No balance check in the simulator bank** (R55). Decided: the `TestSeed` funding of `Demo custodial brokerage` is not in the simulator's books (deposit-matching §11, still open), so a balance check would refuse the first demo withdrawal; `Reject` with `InsufficientFunds` shows the case on demand. B7 decides the seed's funding. Alternative: refuse a payment above the simulated balance.
19. **Still no scenario library** (§2 Out). Deposit-matching §11 point 16 expected one from B6. Decided: the payment mode and the control calls cover every path one step at a time; the library earns its place with B7, where a day of receipts, payments and a closing balance is one scenario. Alternative: add the library now with the step kinds receipt, payment mode, execute, return and advance clock.
20. **The payment reference defaults to the deposit reference** (R23). Decided: the Customer sees on their statement the same code they pay in with. Alternative: a required reference typed by the Adviser.
21. **A disabled Tenant** (R32). Decided: no new payment is sent for it, but a payment already attempted is sent again with the same key, and its statement lines are still processed (deposit-matching R19). Alternative: send everything, as the bank would accept it.
22. **No limits** (R21). Decided: no minimum, maximum or daily cap in this slice; the second person's approval is the control. Alternative: a Tenant setting for an amount above which approval needs a note.
23. **`Idempotency-Key` on request only** (R18, R27). Decided: the request creates a row that reserves money, like a posting; the actions are status changes guarded by `rowVersion`, as on statement lines. Alternative: no key, relying on the available cash check, which lets a double click reserve twice when the cash allows.
24. **A seeded verified nominated bank account** (§9.1). Decided: Development and the TestAppHost can request a withdrawal without first going through a check. Alternative: none; every demo starts with add and verify.

Still open, not this slice:

- Receipt returns, recalls, unknown debit lines ([bank-returns.md](bank-returns.md), step 6b)
- Bank reconciliation of payments sent but not yet on the statement (B7)
- The `TestSeed` funding of the demo Custodial account in the simulator's books (B7)
- Settled cash and buy order reservations (O1, O2)
- The account closure flow that withdraws the balance and closes out the remainder (B8)
- A withdrawal that waits for approval for ever, and notifications
- A payment status feed, and cancelling a payment at the bank
- How many Customers nominate the same account number, as a check for the verifier
- Third-party payments (X4)
- A real bank adapter

---

## 12. Docs changed when this spec was accepted

[posting.md](posting.md) (§1 and D3: instructions are separate aggregates; R9 on Custodial accounts reads available cash; a `TransferOut` may be a payout with a payment detail; R16 `TransferOut` refused and `CloseOut` limited on Custodial), [custody-modes.md](custody-modes.md) (R5 matrix: `TransferOut` refused, `CloseOut` remainder only, `InternalTransfer` same Customer; §4.2.1 messages; the `CloseOut` paragraph), [transaction-source.md](transaction-source.md) (kind `Payment` = 4, not hand-reversible, check widened), [deposit-matching.md](deposit-matching.md) (R10, R13, R14, R30 and the item: payout lines, returned payouts, available cash on undo, the `direction` filter), [internal-transfers.md](internal-transfers.md) (D14), [portfolios.md](portfolios.md) (R8 `V` and R11 use available cash on Custodial), [adjustments.md](adjustments.md) (R9 available cash), [accounts.md](accounts.md) (`reservedCash`, `availableCash`), [customers.md](customers.md) (nominated bank accounts belong to the Customer), [simulator.md](simulator.md) (S1 payments amendment: R48–R57, script `0004`), [bff-adviser-portal.md](bff-adviser-portal.md) and [bff-customer-portal.md](bff-customer-portal.md) (two prefixes each), [api-design.md](../api-design.md) (§3.1 six permission rows, §7.6, §7.7 rows, catalog entries for `/nominated-bank-accounts` and `/withdrawals`, change log), [domain-model.md](../domain-model.md), [database-design.md](../database-design.md), [architecture.md](../architecture.md) (the first outgoing port), [adviser-portal-dashboard.md](../adviser-portal/adviser-portal-dashboard.md) (D40–D49, D18, D19, D34, D35, D39), [customer-portal.md](../customer-portal/customer-portal.md) (C22–C25), [known-issues/custodial-account-gaps.md](../known-issues/custodial-account-gaps.md) (the withdrawal half of the first row; the `CloseOut` part stays until B8 in a smaller form), [function-plan.md](../function-plan.md) §5, [features/README.md](README.md) row status, the roadmap §5 B5 / B6, §11 S1 and §13 status.

---

## 13. History

What changed in this file after it was accepted. The text of each change is in git (`git log -p -- docs/features/withdrawals.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-11-21 | [bank-returns.md](bank-returns.md) | R31–R34, R39, R58: outgoing payments of kind `ReceiptReturn` |
| 2026-11-22 | [account-closure.md](account-closure.md) | R19, R25, R27, R30, R33, R40, R42, R46: the withdrawal of an account closure; hand `CloseOut` refused |
| 2026-11-22 | [interest-run.md](interest-run.md) | R36: an interest posting only raises available cash |
| 2026-11-23 | [orders.md](orders.md), [rebalances.md](rebalances.md) | R21, R35–R37: withdrawable cash; reserved cash counts buy orders |
| 2026-11-23 | [trade-settlement.md](trade-settlement.md) | R31–R33: outgoing payments of kind `TradeSettlement` |
| 2026-11-24 | [migration-batches.md](migration-batches.md) | R35, R28: migrated cash; the four-eyes rule |
| 2026-11-25 | [adjustment-review.md](adjustment-review.md) | R36, R28: an adjustment request |
| 2026-11-26 | — | The changes above were folded into the body. No rule changed |
| 2026-11-30 | [period-close.md](period-close.md) | R42: a note that the close date does not bound it. No rule changed |
| 2026-11-30 | [outside-date-booking.md](outside-date-booking.md) | R41: `bookedAt` of the payout by R11 there |
| 2026-12-02 | [advisory-fee-collection.md](advisory-fee-collection.md) | R21: the message with an unpaid fee. R35: the definition of available cash. R36: the writes that count the unpaid fee and those that do not. R37: the messages |
| 2026-12-02 | [advisory-fee-at-closure.md](advisory-fee-at-closure.md) | R40: the withdrawal of a closure is the payout after the advisory fee (note) |
| 2026-12-06 | [transaction-create-routes.md](transaction-create-routes.md) | R45, §7, §8: a hand `TransferOut` on a Custodial account is refused at `errors.AccountId` on `POST /transactions/transfer-out` |
| 2026-12-14 | [due-diligence-decision.md](due-diligence-decision.md) | R19: a restriction of the Customer does not stop a withdrawal or a nominated bank account. No rule changed. Accepted, not landed |
| 2026-12-15 | [due-diligence-review.md](due-diligence-review.md) | R12: the account name of a nominated bank account may raise a review reason on the due diligence record (note). No rule changed. Accepted, not landed |
| 2026-12-15 | [due-diligence-review.md](due-diligence-review.md) | Landed with the code: the rules named in the row above hold as written. No rule changed |
| 2026-12-16 | [account-monitoring.md](account-monitoring.md) | R12, R18: the day a nominated bank account was verified and the request of a withdrawal are read by two monitoring rules; nothing is refused. No rule changed. Accepted, not landed |
| 2026-12-16 | [account-monitoring.md](account-monitoring.md) | R12, R18: landed as written. No rule changed |
| 2026-12-17 | [compliance-role.md](compliance-role.md) | R1: a ComplianceOfficer reads the nominated bank accounts and the withdrawals of the Tenant, and adds, verifies, requests and approves none. No rule changed. Accepted, not landed |
| 2026-12-17 | [compliance-role.md](compliance-role.md) | R1: landed as written; the reads take a ComplianceOfficer with the scope functions as they were. No rule changed |
| 2026-12-25 | [managed-funds.md](managed-funds.md) | R19: a withdrawal names an Account of a Customer; a fund account is refused. R29, R40: the bank account of the Account's custody pool, always a client money account for a withdrawal. R31: a return or a settlement payment may be from a fund bank account. R47: a transfer with a fund account is refused. Accepted and landed |
| 2026-12-26 | [fund-dealing.md](fund-dealing.md) | R31 to R33: the outgoing payment kind `DealingSettlement`. R35 to R37: reserved cash counts a waiting application and an unpaid redemption settlement, the two exempt postings, the message. R53: a payment to an account of the simulator. Accepted, landed 2026-12-26 |
| 2026-12-26 | [fund-charges.md](fund-charges.md) | R31 to R33: the outgoing payment kind `FundCharge`. R35, R36: the reserved cash of a fund account counts a fund charge payment with an open payment, and the `Fee` of a fund charge is exempt. Accepted, landed 2026-12-26 |
| 2026-12-27 | [fund-pricing-errors.md](fund-pricing-errors.md) | R35, R36: the reserved cash of a fund account counts a `Compensation` settlement, whose payment releases it. Accepted, landed 2026-12-27 |
| 2027-01-02 | [orders.md](orders.md) | R36: a sell fill is checked only when it lowers the cash; what a fill and a broken sell count on a fund account |
