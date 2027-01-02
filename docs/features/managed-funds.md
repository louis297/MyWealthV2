---
title: "Managed funds"
status: accepted
language: en
owner: ""
created: 2026-12-25
last_updated: 2027-01-02
related:
  - ../roadmaps/managed-fund-roadmap.md
  - ../adr/0023-accounts-of-a-managed-fund.md
  - ../adr/0020-account-custody-mode.md
  - ../adr/0021-outside-parties-behind-ports.md
  - ../adr/0013-roles-authorization-single-user-table.md
  - ../function-plan.md
  - ../future-plans.md
  - accounts.md
  - accounts-list-filters.md
  - custody-modes.md
  - tenant-custody-modes.md
  - client-money-accounts.md
  - deposit-matching.md
  - bank-reconciliation.md
  - bank-returns.md
  - withdrawals.md
  - account-closure.md
  - in-kind-transfers.md
  - custodian-reconciliation-report.md
  - orders.md
  - trade-settlement.md
  - trade-fees.md
  - trade-confirmation.md
  - corporate-actions.md
  - dividends.md
  - interest-run.md
  - fx-conversions.md
  - internal-transfers.md
  - adjustment-review.md
  - posting.md
  - leg-accounts.md
  - valuation-run.md
  - fund-valuation.md
  - fund-units.md
  - account-valuation.md
  - valuation-history.md
  - funds-under-management-report.md
  - net-worth.md
  - advisory-fee-accrual.md
  - advisory-fee-collection.md
  - fee-income-report.md
  - account-performance.md
  - account-monitoring.md
  - portfolios.md
  - rebalances.md
  - migration-batches.md
  - period-close.md
  - ledger-check.md
  - ledger-replay.md
  - tenant-admin-ledger-reads.md
  - compliance-role.md
  - simulator.md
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

# Managed funds

Item **MF1** of [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md), step 1 of its §9: "the fund and its accounts". It writes the roadmap's **Q2**, **Q3**, **Q20** and **Q25** as rules, **Q4** and **Q24** as far as this item needs them, and the points of the item's "Also decide". The decision on who owns an Account is [ADR 0023](../adr/0023-accounts-of-a-managed-fund.md) (`accepted`).

Today every Account belongs to a Customer ([accounts.md](accounts.md) R5). The firm owns nothing on the platform: its client money account and its safekeeping account are records of where the assets of its Customers are held. A fund has nowhere to hold its cash and its holdings.

This slice adds the **managed fund** of a Tenant and lets it own Accounts. A **fund account** is a Custodial account with a fund as its owner. It takes the flows of a Custodial account: cash from the bank feed, orders and fills, settlement, corporate actions, dividends, and a conversion between two accounts of the fund. The fund has a bank account and an account at a custodian of its own, each reconciled by itself. The fund's assets are valued every day and are counted in no figure about Customers.

It is the pool and nothing more. A fund has no units and no price (MF2, MF3), nobody invests in it (MF4), it pays no fee (MF5) and it has no page (MF6). Cash can come into a fund in this slice and cannot leave it.

New: the table `ManagedFunds` and columns on four tables (one script); the permissions `managed-funds.read` and `managed-funds.manage`; the routes under `/managed-funds` and under `/tenants/{tenantId}/managed-funds/{fundId}`; one filter on `GET /accounts`; one statement line method and one unmatched reason; five glossary terms. No problem code, domain event, outbox event, port, job, AppHost resource or setting. No change to a portal, a BFF allow-list, a report, a seed or the simulator.

**Status is `accepted` (2026-12-25), landed 2026-12-25.** It is a build contract. Where the code and its tests are: §13. The twenty-six points of §11 were confirmed as recommended on 2026-12-25, and with them the answers Q2, Q3, Q4, Q20, Q24 and Q25 of the roadmap. The docs listed in §12 were changed with the acceptance; the rows marked "with the code" when it landed. What building it found is in §11, "Found while building".

Nothing in this spec says that a fund on the platform is a registered scheme, that the firm is licensed to manage one, or that a firm which uses the platform meets the law (roadmap P9). §11 names what was read.

---

## 1. Summary

| | Today | After this slice |
| --- | --- | --- |
| Who owns an Account | A Customer | A Customer, or a managed fund (R10) |
| A fund of the firm | Does not exist. A fund of another manager is an Instrument | A record of the Tenant: a name, a base currency, a start day, the names of its supervisor and its custodian (R3, R4) |
| Where a fund's assets are on the platform | Nowhere | On fund accounts, one per currency, each a Custodial account (R11, R12) |
| Where they are outside | — | In a fund bank account and a fund safekeeping account per currency, which are not the firm's client money account or its safekeeping account (R17, R18) |
| "Every Custodial account of the Tenant" | One set | The accounts of one **custody pool**: the Customers' pool, or the pool of one fund. Each rule that names the set says which it means (R16, R19, §12) |
| What a fund account takes | — | Deposits from its bank account, the bank's interest, orders, fills, settlement, corporate actions, dividends, a conversion inside the fund, an adjustment (R21 to R30) |
| What it refuses | — | A withdrawal, an account closure, a portfolio, an in-kind transfer, a migration batch, a transfer of cash, a reinvested dividend (R31) |
| Tax on a dividend or interest of a fund account | — | None is withheld by the platform (R29) |
| Funds under management, the advisory fee, the interest the firm credits, net worth, account monitoring, the reports about Customers | Every Custodial account | The accounts of Customers only. A fund account is in none of them (R35) |
| The stored valuation, the ledger check, period close | Every account | Unchanged: a fund account is in all three (R34, R36) |
| Who works on a fund | — | A TenantAdmin. A ComplianceOfficer and a SystemAdmin read. A SystemAdmin sets the bank account and the account at the custodian (R1, R2) |

The rule that distinguishes this slice: **an Account has an owner, and nothing crosses a pool.** A fund's cash is never in the trust account, a Customer's cash is never in a fund's bank account, and no entry of the ledger touches both.

### 1.1 Worked example

The Tenant North Advisory has NZD and USD client money accounts and allows Custodial accounts. Its broker connection and its market data are as today. All names are invented.

| Step | Who | Call | What the platform holds after it |
| --- | --- | --- | --- |
| 1 | TenantAdmin | `POST /managed-funds` with the name `North Balanced Fund`, base currency `NZD`, start day `2027-02-01`, supervisor `Harbour Supervisors Limited`, custodian `Harbour Custody Nominees Limited` | A fund, `Open`, with no account |
| 2 | TenantAdmin | `POST /managed-funds/{id}/accounts` with `NZD` | 400 `errors.Currency`: `The fund has no active bank account in NZD, so a fund account cannot be opened in NZD.` |
| 3 | SystemAdmin | `POST /tenants/{tenantId}/managed-funds/{fundId}/bank-accounts` for NZD and for USD, and `…/safekeeping-accounts` for NZD and for USD | Two fund bank accounts and two fund safekeeping accounts. The client money accounts of the Tenant are as they were |
| 4 | TenantAdmin | `POST /managed-funds/{id}/accounts` with `NZD`, then with `USD` | Two fund accounts: Custodial, Brokerage, each with a deposit reference, named `North Balanced Fund NZD` and `North Balanced Fund USD` |
| 5 | The fund's bank | A receipt of 1,000,000.00 NZD on the fund's NZD bank account, with the reference of the NZD fund account | The line is `Matched`; a `TransferIn` of 1,000,000.00 on the NZD fund account, source `BankFeed` |
| 6 | The same payer, by mistake | A receipt of 5,000.00 NZD on the firm's NZD **client money account**, with the same reference | The line is `Unmatched`, reason `UnknownReference`: the reference names no account of the Customers' pool. Nothing is posted |
| 7 | TenantAdmin | `POST /transactions/fx` from the NZD fund account to the USD fund account | An `FxConversion` at the reference rate. A conversion to a Customer's account → 400 |
| 8 | TenantAdmin | `POST /orders`: buy 2,000 `ACME.SIM` on the USD fund account | An order with the fund's USD bank account as its settlement account and the fund's USD safekeeping account. No trade fee schedule. Its fills post a `Buy`; no trade confirmation is made |
| 9 | The broker and the fund's custodian | The settlement report; the debit line on the fund's USD bank account; the `Trade` movement on the fund's USD safekeeping account | A trade settlement of the fund's bank account, `Completed`; the movement `Matched` to the fill |
| 10 | The issuer | A dividend of `ACME.SIM` goes ex | One `Pending` entitlement for every Custodial account that holds it: the Customers' accounts and the USD fund account |
| 11 | The fund's custodian | A receipt on the fund's USD bank account, with the issuer's id of the event as its reference | The line is `Matched` with method `Dividend`. The fund account's entitlement is posted: the gross, less the foreign tax, **and no New Zealand tax**. The Customers' entitlements wait for the receipt on the client money account, as today |
| 12 | The fund's bank | A credit line of kind `Interest` on the fund's NZD bank account | An `Interest` Transaction on the NZD fund account, source `BankFeed`, with no tax leg. The same kind of line on the client money account is set aside, as today |
| 13 | `worker` | The valuation run, the bank reconciliations and the custodian reconciliations of the day | A stored valuation for each fund account. A bank reconciliation of each fund bank account against the cash of the fund's account in that currency, and of each client money account against the cash of the Customers' accounts. The same for the two safekeeping accounts in USD |

Who reads what, after step 13:

| Who asks | Route | Answer |
| --- | --- | --- |
| TenantAdmin | `GET /managed-funds/{id}` | 200: the fund, its two accounts, its bank accounts and its accounts at the custodian |
| TenantAdmin | `GET /accounts` | The accounts of Customers. No fund account |
| TenantAdmin | `GET /accounts?managedFundId={id}` | The two fund accounts, with `customerId` `null` and `managedFundName` `North Balanced Fund` |
| TenantAdmin | `GET /net-worth`, `GET /net-worth/funds-under-management` | The figures of step 0. The fund's 1,000,000.00 is in neither |
| Adviser | `GET /accounts/{fund account id}`, `GET /managed-funds` | 404; 403 |
| ComplianceOfficer | `GET /managed-funds/{id}`, `GET /accounts/{fund account id}` | 200; 200. Every write → 403 |
| Customer | Any of them | 403 on `/managed-funds`; 404 on the fund account |
| TenantAdmin of another Tenant | `GET /managed-funds/{id}` | 404 |
| TenantAdmin | `POST /withdrawals` for the NZD fund account | 400 `errors.AccountId` |

What the example shows:

- **Two steps by two people open a fund.** The firm creates the record; the platform's operator says where its money and its securities really are. Without the second, no account opens.
- **The same reference is two different things on two bank accounts.** Money for the fund that reaches the trust account is not the fund's, and nobody can post it there.
- **One market event, two payments.** The fund's custodian pays the fund's dividend into the fund's bank account. The firm's custodian pays the Customers' dividend into the trust account. Neither waits for the other.
- **The firm's figures did not move.** Nothing the firm reads about its Customers changed when a million dollars arrived in the fund.

---

## 2. Scope

**In**

- Domain: `ManagedFund`; the owner of an `Account`; the custody pool of an Account, a client money account row and a safekeeping account row; the receipt of a fund account's dividend entitlement; `Transaction.PostBankInterest`.
- Application: the commands and queries of §7, under `src/Application/ManagedFunds/`; the scope of a fund account in `AccountScope` and its copies; the pool in the flows and the two reconciliations; the sums of R35.
- Database: one script (§6).
- HTTP: the routes of §8.
- Tests: §10, with the cross-tenant 404, and one test per sum of R35 with a fund account in the Tenant.

**Out**

- The net asset value of a fund: MF2. A fund has stored valuations of its accounts and no figure of its own.
- Units, the unit register, the unit Instrument and the unit price: MF3.
- An application, a redemption and any payment between the client money account and a fund bank account: MF4. No Customer holds anything of a fund in this slice.
- The management fee and any other cost paid out of a fund: MF5.
- Pages in the Adviser Portal, the Customer Portal and the Back Office: MF6. The routes of this slice are called from Scalar and from tests.
- The tax settings of a fund, whether it is a PIE, and the income of the fund: MF8. This slice stores no tax status of a fund (R29).
- A payment out of a fund bank account other than the settlement of a trade. Cash leaves a fund only when it buys. A receipt that is not the fund's goes back by the return flow that exists (R22).
- A fund account in a model portfolio, a rebalance of a fund, an in-kind transfer into a fund, a migration of an existing fund from another administrator, a dividend reinvestment plan for a fund (R31).
- A trade fee of the firm on a fund's trades (R24), and any benefit the firm gets from the fund. The rules on related party benefits were not read (§11).
- More than one investor class, and a fund that holds another fund of the firm: candidate MF15.
- A login for the supervisor: candidate MF20.
- Whether the fund is registered, the firm's licences, the governing document and the statement of investment policy: the firm's (roadmap §7).
- Winding up a fund. A fund whose accounts are all Closed can be closed (R7).
- A seed. No seeded Tenant gets a fund in this slice (§9.1).
- New names for the tables `ClientMoneyAccounts` and `SafekeepingAccounts` (ADR 0023).

---

## 3. Stories

1. As a TenantAdmin I open a managed fund of my firm, with its name, its base currency and its start day, so that the fund has a record.
2. As a SystemAdmin I record the bank account and the account at the custodian that hold a fund's assets, so that the platform reads them and reconciles them.
3. As a TenantAdmin I open an account of the fund in each currency it invests in.
4. As a TenantAdmin I see the money that reached the fund's bank account on the fund's account, and money without a reference in suspense, as for a Customer.
5. As a TenantAdmin I convert cash between two accounts of the fund and place orders for the fund.
6. As a TenantAdmin I see the fund's dividends and the bank's interest arrive on the fund's accounts with no tax taken off by the platform.
7. As a TenantAdmin I read a daily bank reconciliation and a daily custodian reconciliation of the fund by itself, and those of my Customers' assets unchanged.
8. As a TenantAdmin I read funds under management, the fee income and the net worth of my firm and find the fund in none of them.
9. As a ComplianceOfficer I read the fund and its accounts and write nothing.
10. As an Adviser I cannot see a fund account, and I cannot tell whether it exists.
11. As the author of the next item I find, for each day, a stored valuation of every account of a fund.

---

## 4. Rules

### 4.1 Access

| ID | Rule |
| --- | --- |
| R1 | **Permissions.** Two new permissions. `managed-funds.read`: SystemAdmin, TenantAdmin, ComplianceOfficer. `managed-funds.manage`: TenantAdmin. An Adviser and a Customer hold neither → 403 on every `/managed-funds` route. The routes under `/tenants/{tenantId}/managed-funds/{fundId}` take `tenants.manage` (SystemAdmin only), as the client money account routes do. Missing or dead Bearer → 401, never 302. A disabled current Tenant → 403. Path ids and JSON ids are PublicId. A fund of another Tenant, or an unknown id → 404, not 403. A TenantAdmin and a ComplianceOfficer name no Tenant: a `tenantId` in a query or a body → 400. A SystemAdmin has no Tenant on the token: `GET /managed-funds` requires `tenantId` (omitted → 400; unknown → 404), and `GET /managed-funds/{id}` may read any Tenant's fund, as accounts R4a. |
| R2 | **Who works on a fund** (roadmap Q20). A TenantAdmin opens a fund, changes it, opens its accounts, places its orders, converts its cash and closes it. A ComplianceOfficer reads the fund, its accounts and their Transactions, with the reads it holds today, and writes nothing. A SystemAdmin reads, and sets where the fund's assets are held (R17, R18). An Adviser does nothing on a fund in this slice; what an Adviser needs to enter an application for a Customer comes with MF4. No role is added. One person is enough for every write of this slice: no write moves money out of a fund, and the rules that need a second person (an adjustment, R30) keep theirs. An Adviser enters and cancels applications and redemptions for their own Customers and reads the funds that can be dealt in, `GET /dealing-funds`; every route under `/managed-funds` stays closed to them ([fund-dealing.md](fund-dealing.md) R2, R43; accepted 2026-12-26, landed 2026-12-26). A TenantAdmin writes the management fee rate of a fund. A fund expense takes two of them, one who enters it and another who approves it. A SystemAdmin sets the firm bank account that a fund pays its charges into ([fund-charges.md](fund-charges.md) R2; accepted 2026-12-26, landed 2026-12-26). A TenantAdmin records a pricing error and proposes its outcome, and another approves it ([fund-pricing-errors.md](fund-pricing-errors.md) R2, R22; accepted 2026-12-27, landed 2026-12-27). A TenantAdmin writes the fund update settings and the target investment mix of a fund, and releases, replaces and withdraws a fund update, each by one person; a ComplianceOfficer and a SystemAdmin read them ([fund-update.md](fund-update.md) R2; accepted 2026-12-29, landed 2026-12-29). A TenantAdmin writes a range on a row of the target investment mix, records, ends, withdraws and assesses a limit breach, and writes the last PIE day of a fund, each by one person; a ComplianceOfficer and a SystemAdmin read them ([fund-limits.md](fund-limits.md) R2; accepted 2026-12-29, landed 2026-12-29). |

### 4.2 The managed fund

| ID | Rule |
| --- | --- |
| R3 | **What it is.** A managed fund is a record of one Tenant: a pool of assets that the firm manages and that is not the firm's and not one Customer's. It is not a `User` and not a Customer: it has no login, no Adviser, no due diligence record, no tax profile and no nominated bank account (roadmap Q2; ADR 0023 decision 1). The word is **managed fund**, or **fund** where no money is meant; "funds" for money stays in *funds under management* only (roadmap Q24). The rules of this spec are written for a fund that is a registered scheme, because those are the rules that are written down (roadmap Q4). The platform stores no status of registration and no licence, and claims neither. |
| R4 | **Fields.** `name`: required, trimmed, 1 to 200 characters, kept as typed; unique among the funds of the Tenant without regard to case, Open or Closed, else 400 `errors.Name`, `A fund with this name already exists.` `baseCurrency`: required, an enabled code of the currency catalog, stored upper case, never changed; it is the currency later items state the fund's value and price in. `startDate`: required, a day as `yyyy-MM-dd`, not before the current UTC day, else 400 `errors.StartDate`, `StartDate cannot be in the past.` It is the first day the fund is valued as a fund, which MF2 and MF3 read. `supervisorName` and `custodianName`: optional texts, trimmed, 1 to 200 characters, an empty string stored as `null`: the names of the supervisor of the fund and of the custodian that holds its assets, as the firm's governing document names them. They are printed by later documents and checked against nothing. |
| R5 | **Open a fund.** `POST /managed-funds` (`managed-funds.manage`) with the fields of R4 → 201 `{ "id" }` with `Location`. The fund is `Open`. It has no account, no bank account and no account at a custodian. A body with `status`, `isActive`, `tenantId` or `id` → 400. No `Idempotency-Key`: a repeat is refused by the name. A Tenant needs no setting to have a fund; what stops a fund from holding anything is R12. |
| R6 | **Change a fund.** `PUT /managed-funds/{id}` (`managed-funds.manage`) with `name`, `startDate`, `supervisorName`, `custodianName` and `rowVersion` → 204. The body is the whole of the four fields: one left out is read as `null`, which is refused for `name` and `startDate`. `startDate` may change only while the fund has no account; with an account, a body whose `startDate` is not the stored one → 400 `errors.StartDate`, `The start day cannot change once the fund has an account.` Once a fund valuation of the fund is stored it may not change either, with an account or without one: the days are stored from the start day without a gap ([fund-valuation.md](fund-valuation.md) R5, R6). Another `startDate` → 400 `errors.StartDate`, `The start day cannot change once the fund has been valued.` A body with `baseCurrency` → 400 `errors.BaseCurrency`. A Closed fund → 400 with the message `The fund is closed.` under the empty `errors` key. Missing `rowVersion` → 400; stale → 409 `stale_row_version`. A fund that has a unit takes its unit Instrument with it: a change of `name` renames the unit Instrument in the same database transaction ([fund-units.md](fund-units.md) R5; accepted 2026-12-25, landed 2026-12-26). A fund with tax settings refuses a `startDate` after the day from which it is a multi-rate PIE: 400 `errors.StartDate`, `The start day cannot be after the day from which the fund is a multi-rate PIE.` ([fund-income.md](fund-income.md) R5; accepted 2026-12-27, landed 2026-12-28). |
| R7 | **Close and reopen.** `POST /managed-funds/{id}/close` and `…/reopen` (`managed-funds.manage`) with `rowVersion` → 204. A fund has `status` `Open` or `Closed`, and `isActive` follows it, as on an Account (accounts R11). Close is refused while any account of the fund is Open: 400 with the message `Close the accounts of the fund first.` Already in the target state → 204 and nothing written. A fund is never deleted. A Closed fund keeps its accounts, its bank accounts and its history. |
| R8 | **Reads.** `GET /managed-funds` (`managed-funds.read`) → list envelope, sorted by name, then by the order of opening. Optional `enabledOnly` (`true` = Open only; any value other than `true` or `false` → 400). `page` and `pageSize` as everywhere. `GET /managed-funds/{id}` → the item of §8.1: the fields of R4, `status`, `isActive`, `accounts` (each fund account: `id`, `currency`, `name`, `status`), `bankAccounts` and `safekeepingAccounts` (R17, R18, active and inactive), and `rowVersion`. A list item has no `bankAccounts` and no `safekeepingAccounts`. The item and the list item also carry `valuedThrough`, the last day a fund valuation is stored for, a date or `null` ([fund-valuation.md](fund-valuation.md) R6, R27; accepted 2026-12-25, landed 2026-12-26). They also carry `unit`: `null` for a fund with no unit, else `{ instrumentId, symbol, launchPrice, pricedThrough, heldDate, lastPrice, unitsOnIssue }` ([fund-units.md](fund-units.md) R41; accepted 2026-12-25, landed 2026-12-26). The item also carries `managementFee`, the rate of today or `null`, and `openFundChargePayments`, a count ([fund-charges.md](fund-charges.md) R40; accepted 2026-12-26, landed 2026-12-26). The item and the list item also carry `multiRatePieFrom` and `incomeThrough`, each a date or `null`: the day from which the firm states that the fund is a multi-rate PIE, and the last day a fund income is stored for ([fund-income.md](fund-income.md) R9, R28; accepted 2026-12-27, landed 2026-12-28). And `attributedThrough`, a date or `null`, and `openFundTaxQuarters`, a count ([fund-tax.md](fund-tax.md) R42; accepted 2026-12-28, landed 2026-12-28). And `targetInvestmentMix`, the rows of today or `null`, and `latestFundUpdate`, the quarter end of the latest released fund update or `null` ([fund-update.md](fund-update.md) R42, R46; accepted 2026-12-29, landed 2026-12-29). And `limitsCheckedThrough` and `multiRatePieTo`, each a date or `null`, and two counts, `openLimitBreaches` and `unassessedLimitBreaches`; the item alone also carries `pieRequirements`, the latest quarter end of a PIE with its state, or `null` ([fund-limits.md](fund-limits.md) R34; accepted 2026-12-29, landed 2026-12-29). |
| R9 | **Several funds** (roadmap Q25). A Tenant may have any number of funds. Each has its own accounts, its own bank accounts and its own accounts at a custodian, and shares none with another fund. A fund has one investor class; the model has no class. |

### 4.3 Fund accounts

| ID | Rule |
| --- | --- |
| R10 | **The owner of an Account.** An Account belongs to one Customer or to one managed fund of its Tenant, never to both and never to neither. The owner is set when the Account is opened and never changes. An Account of a Customer is opened by `POST /accounts`, as today; a body there with `managedFundId` → 400 `errors.ManagedFundId`, `A fund account is opened on its fund.` Every Account that exists when the script runs belongs to a Customer. |
| R11 | **Fund account.** An Account whose owner is a managed fund. Its custody mode is `Custodial` and its type is `Brokerage` (custody-modes R3). A fund has at most one account per currency, Open or Closed: a Closed one is reopened, a second is never opened. It has a deposit reference, as every Custodial account has (client-money-accounts R14 to R18). Custody mode, type, currency and owner never change. On a fund account `Custodial` says what it says on any account: the server sets the numbers, every entry comes from a flow, and the entries must agree with a bank and a custodian. It does not say that the firm holds the assets: the fund's custodian does (ADR 0023 decision 4). |
| R12 | **Open a fund account.** `POST /managed-funds/{id}/accounts` (`managed-funds.manage`) with `currency` and an optional `name` → 201 `{ "id" }`, the PublicId of the Account, with `Location` on `/accounts/{id}`. `name`: trimmed, 1 to 200; left out, it is the fund's name, a space and the currency code, cut to 200 characters. Checks, in this order: the fund is Open (else 400, `The fund is closed.`); `currency` is an enabled code (400 `errors.Currency`); the fund has no account in it (400 `errors.Currency`, `The fund already has an account in USD.`); the Tenant allows the custody mode `Custodial` (400 `errors.CustodyMode`, tenant-custody-modes R7); the fund has an active fund bank account in the currency (400 `errors.Currency`, `The fund has no active bank account in USD, so a fund account cannot be opened in USD.`). A fund safekeeping account is not needed to open an account, as a safekeeping account is not (in-kind-transfers R6). No Customer is read: the checks of accounts R6 (a Disabled Customer, a restriction, the due diligence record, the end of a business relationship) apply to an Account of a Customer only. The deposit reference is drawn as client-money-accounts R17. `AccountOpened` is raised, as for any Account. |
| R13 | **The scope of a fund account.** A fund account is in scope for a caller who holds `managed-funds.read` and whose Tenant is the fund's; a SystemAdmin, who has no Tenant, reads the fund accounts of any Tenant. A write on a fund account needs `managed-funds.manage` beside the permission of its route. For every other caller a fund account is an account that is not theirs: 404, never 403, on every route that takes an Account id, and no row of it in any list. This is one rule for every route whose scope is "the Account's" today (accounts R1, R17, R18; leg-accounts R6 to R8; orders R1; withdrawals R17; account-valuation R1; and the routes under `/accounts/{id}`). The scope of an Account of a Customer does not change. |
| R14 | **The account routes on a fund account.** `GET /accounts` returns no fund account unless the caller sends `managedFundId` (a fund PublicId; a fund the caller cannot see, or a caller without `managed-funds.read` → an empty list, not a 403, as the `depositReference` filter answers): it then returns the accounts of that fund and no other, with the other filters applied, sorted by currency. `managedFundId` with `customerId` → 400 `errors.ManagedFundId`. `GET /accounts/{id}`, `…/cash-balance`, `…/holdings`, `…/deposit-instructions`, `…/valuation`, `…/valuations` and `…/performance` answer for a fund account as for any Custodial account, within R13; the deposit instructions carry the details of the fund bank account (R19). `…/interest-accruals`, `…/advisory-fee-accruals` and `…/advisory-fee-charges` answer with an empty list, and `…/advisory-fee-schedule` with `current` `null` and `upcoming` empty, as for an External account. `PUT /accounts/{id}` renames it. `POST /accounts/{id}/close` closes a fund account that has no cash, no holding, no live order and no `Pending` entitlement (else 400 under the empty `errors` key, as accounts R16); the rule that a Custodial account closes through an account closure applies to an Account of a Customer only. `POST /accounts/{id}/reopen` needs an Open fund (else 400, `The fund is closed.`). The plain close of the fund's account in its base currency is also refused while the fund has a unit on issue, a `Waiting` instruction or a dealing settlement that is not `Completed` ([fund-dealing.md](fund-dealing.md) R36; accepted 2026-12-26, landed 2026-12-26). It is also refused while an expense of the fund still accrues or the fund owes fund charges ([fund-charges.md](fund-charges.md) R35; accepted 2026-12-26, landed 2026-12-26). And while a pricing error of the fund is open ([fund-pricing-errors.md](fund-pricing-errors.md) R45; accepted 2026-12-27, landed 2026-12-27). And while a fund tax quarter is not applied or its payment is not recorded ([fund-tax.md](fund-tax.md) R34; accepted 2026-12-28, landed 2026-12-28). The return of the fund itself is the fund return, `GET /managed-funds/{id}/returns`, from its published unit prices ([fund-update.md](fund-update.md) R10, R44; accepted 2026-12-29, landed 2026-12-29). |
| R15 | **The owner on an item.** The account item gains `managedFundId` and `managedFundName`, `null` on an Account of a Customer. On a fund account `customerId` and `customerName` are `null`. Every other item that names the Customer of an Account does the same: the entitlement of a corporate action (corporate-actions R36), the statement line that is matched to an Account, the lines of the ledger check and of a ledger replay record, the order and the Transaction where they carry a Customer. A read that names the Customer of each account in a list never fails and never drops a row because one account is a fund's. On a fund account the computed fields of accounts R23 are worked out as on any Custodial account, with `closure` `null`, `accruedInterest` `0`, `interestAccruedThrough` `null`, the three advisory fee fields `0`, `0` and `null`, and `reinvestDividends` `false`. |

### 4.4 Custody pools

| ID | Rule |
| --- | --- |
| R16 | **Custody pool.** The Custodial accounts of a Tenant fall into custody pools, and every Custodial account is in exactly one. The **Customers' pool** holds every Custodial account of a Customer. Each managed fund has a pool of its own, which holds its fund accounts. A client money account and a safekeeping account belong to the Customers' pool. A fund bank account and a fund safekeeping account belong to the pool of their fund. Everything that hangs on one of those four belongs to its pool: a bank statement line, a feed cursor, an outgoing payment, a trade settlement, a bank reconciliation, a custody movement, a custodian position, a custodian reconciliation. An External account is in no pool. |
| R17 | **Fund bank account.** The bank account in which the fund's custodian holds the cash of one managed fund in one currency. It has the fields of a client money account (`currency`, `bankName`, `accountName`, `accountNumber`, `bankConnection`, `isActive`; client-money-accounts R2, R3, deposit-matching R2) and follows its rules: it is never edited, only disabled and enabled; its account number is unique among the active rows of the platform, client money accounts and fund bank accounts together (client-money-accounts R5), so a fund's cash and the trust account are never one bank account; the bank statement job reads it while it is active (deposit-matching R5). A fund has at most one active fund bank account per currency: a second → 400 `errors.Currency`, `The fund already has an active bank account in USD.` Routes, all `tenants.manage`: `POST`, `GET` (list, item) under `/tenants/{tenantId}/managed-funds/{fundId}/bank-accounts`, and `POST …/{id}/disable` and `…/enable` with `rowVersion`. A fund of another Tenant than `{tenantId}` → 404. Create on a Closed fund → 400, `The fund is closed.`; on a disabled Tenant → 400 `disabled` / `target=tenant`. It is not a client money account: `GET /tenants/{tenantId}/client-money-accounts` never returns it, the Tenant's `clientMoneyCurrencies` do not count it, and no Custodial account of a Customer may be opened because of it. |
| R18 | **Fund safekeeping account.** The account at a custodian in which the securities of one managed fund that are quoted in one currency are held. It has the fields of a safekeeping account (`currency`, `custodianName`, `accountName`, `accountNumber`, `custodianConnection`, `isActive`; in-kind-transfers R3, R7) and follows its rules: never edited; read by the custodian job while active (in-kind-transfers R9, R10); an account number unique among the active rows of both kinds. A fund has at most one active per currency: a second → 400 `errors.Currency`, `The fund already has an active safekeeping account in USD.` Routes, all `tenants.manage`, as R17, under `/tenants/{tenantId}/managed-funds/{fundId}/safekeeping-accounts`. It is not the firm's safekeeping account: `GET /tenants/{tenantId}/safekeeping-accounts` never returns it. A holding of a fund account belongs to the fund safekeeping account of its Instrument's quote currency, and to no other. |
| R19 | **The bank account and the safekeeping account of an Account.** For a Custodial account in currency `K`, its **bank account** is the active bank account of its pool in `K`: the Tenant's active client money account in `K` for an Account of a Customer, the fund's active fund bank account in `K` for a fund account. Its **safekeeping account** for an Instrument quoted in `Q` is the active one of its pool in `Q`. Wherever an accepted rule says "the Tenant's active client money account in the currency" or "the Tenant's active safekeeping account in the quote currency" for an Account, an order or a holding, it means these two. Wherever an accepted rule compares or sums "every Custodial account of the Tenant" against one bank account or one safekeeping account, it means the Custodial accounts of that account's pool. §12 lists each such rule. |
| R20 | **Nothing crosses a pool.** The leg accounts of one Transaction are in one pool, or are all External (custody-modes R8 already keeps the two custody modes apart). A statement line is matched only to an Account, a trade settlement, a payment or a dividend entitlement of its own pool. A migration batch opens the balances of Accounts of Customers, so a line of a fund bank account matched by hand to one → 400 `errors.MigrationBatchId`, `A receipt of a managed fund cannot fund a migration batch.` ([migration-batches.md](migration-batches.md) R13). A custody movement is matched only to a fill whose order carries its safekeeping account, or to a corporate action of its Tenant. An order's settlement account and its safekeeping account are those of its Account's pool. No route of this slice moves cash or securities between two pools; MF4 adds the first, as two entries and a payment between two bank accounts. The first movement between two pools is a dealing settlement: a payment between the client money account and a fund bank account, with an entry in each pool of its own ([fund-dealing.md](fund-dealing.md) R23; accepted 2026-12-26, landed 2026-12-26). |

### 4.5 What a fund account takes

| ID | Rule |
| --- | --- |
| R21 | **The flows.** A fund account takes the entries of the table below and no other. Each flow keeps its own rules; this spec changes only what the table and R22 to R30 say. Where a flow checks the Customer of the Account (Disabled, restricted, the end of the business relationship, an advice record), the check applies to an Account of a Customer only: a fund account has none and is not refused for it. |

| Entry on a fund account | Written by | Rule |
| --- | --- | --- |
| `TransferIn` | Deposit matching, from a line of the fund's bank account | R22 |
| `Interest` | The bank's interest line on the fund's bank account | R23 |
| `Buy` / `Sell` | The fill of an order | R24, R25 |
| `FxConversion` | A TenantAdmin, between two accounts of one fund | R26 |
| `Split` / `Bonus` | Corporate actions | R27 |
| `Dividend` | Corporate actions, when the fund's own receipt has arrived | R28, R29 |
| `Adjustment` | An adjustment request that a second person approves | R30 |
| `Fee` | A fund charge payment, from the debit line of the fund bank account (accepted 2026-12-26, landed 2026-12-26) | [fund-charges.md](fund-charges.md) R28, R30 |
| `TransferOut` / `TransferIn` | The record of a tax payment to Inland Revenue, or of a refund by it, from the line of the fund bank account (accepted 2026-12-28, landed 2026-12-28) | [fund-tax.md](fund-tax.md) R29 |
| `Reversal` | The flow that wrote the original | R30 |

| ID | Rule |
| --- | --- |
| R22 | **Deposits.** A credit line of a fund bank account is processed as a line of a client money account is (deposit-matching R13 to R20), with the candidates of deposit-matching R16 looked up **among the accounts of the line's pool**: a reference that names an Account of another pool is treated exactly as one that names no Account. So a line of a fund bank account is matched only to an account of that fund, and a line of a client money account only to an Account of a Customer. The checks of deposit-matching R17 on the Customer do not apply to a fund account; the others do (Open, the currency, the precision). The deposit is deposit-matching R32. A TenantAdmin matches a line by hand (deposit-matching R26) only to an Account of the line's pool: otherwise 400 `errors.AccountId`, `This receipt is in another bank account than the one that holds the cash of this account.` Ignore, request return, reopen and undo match work as today; a return is paid from the line's own bank account. A deposit to a fund account issues nothing to anybody: it is the fund's own money. Whether a deposit by reference stays possible once a fund has units is MF4's to decide (§11). The reason is sharper with the unit: with no unit on issue the unit price is the launch price whatever the fund holds, so money that a deposit put into a fund belongs to no unit holder, and the first person to come in would own all of it ([fund-units.md](fund-units.md) R22, R48 and §11 "Found while writing"; accepted 2026-12-25, landed 2026-12-26). Once the fund has a unit, a reference to its account is not matched as a deposit: the line is `Unmatched` with `FundHasUnit`, and a match by hand is refused ([fund-dealing.md](fund-dealing.md) R34; accepted 2026-12-26, landed 2026-12-26). The payment of the firm for a pricing error is found by its reference and is no deposit ([fund-pricing-errors.md](fund-pricing-errors.md) R33; accepted 2026-12-27, landed 2026-12-27). |
| R23 | **The bank's interest.** On a fund bank account the bank's interest is the fund's income. A `Received` credit line of kind `Interest` (interest-run R40) of a fund bank account is not set aside: in one database transaction the platform posts a Transaction of type `Interest` on the fund's account in the line's currency and the line becomes `Matched` with the new method `Interest`. The Transaction has one `Principal` cash leg of the line's amount, source `BankFeed` with the line's PublicId, the bank receipt detail of a deposit, memo `Bank interest`, the booking time of a deposit (deposit-matching R32), no interest detail and no `Tax` leg (R29). Built by `Transaction.PostBankInterest`, without the manual entry matrix. When it cannot be posted, the line becomes `Unmatched`: with the new reason `NoFundAccount` when the fund has no account in the currency, with `AccountClosed` when that account is Closed, with `AmountPrecision` when the amount has more decimal places than the currency allows. A TenantAdmin who then matches the line by hand to the fund's account posts the same `Interest` Transaction, with method `Manual`, whether the fund has a unit or not ([fund-dealing.md](fund-dealing.md) R34). A matched interest line takes no undo: a wrong one is corrected with an adjustment. The interest run never accrues a fund account (R35), and a line of kind `Interest` on a client money account is set aside as today. |
| R24 | **Orders and fills.** `POST /orders` and `POST /orders/preview` take a fund account from a caller with `orders.place` and `managed-funds.manage` (R13). The order is an ordinary order at the Tenant's broker connection: quantity, `Market`, `Day`, the reference price and the price limit, the reservation of cash, cancel, the execution reports, the posting of each fill as a `Buy` or a `Sell` with source `OrderFill` (orders R5 to R48). Three things differ. It stores **no trade fee schedule**, so its fills carry no fee (trade-fees R7): the schedule is the fee of the firm to its Customers, and a fee out of a fund is MF5's. It takes no `adviceRecordId` (400 if sent). Its fills make no trade confirmation: the document is for a Customer (trade-confirmation R10), and the event of a fund account's fill is skipped without a failed execution. A fee out of a fund has its spec, and the trades of a fund still carry none ([fund-charges.md](fund-charges.md) §2, R42; accepted 2026-12-26, landed 2026-12-26). |
| R25 | **Settlement and delivery.** The settlement account of a fund account's order is the fund's bank account in the Account's currency, on the conditions of trade-settlement R3, and its safekeeping account is the fund's in the Instrument's quote currency (in-kind-transfers R46), both by R19. From there nothing changes: a broker settlement is grouped by the bank account of its orders, so a fund's fills settle in a trade settlement of the fund's bank account, paid from it or into it (trade-settlement R8 to R20), and the custodian's `Trade` movement on the fund's safekeeping account is matched to the fill (in-kind-transfers R16). The broker's bank account is the one of the broker connection, as today. |
| R26 | **Conversions and transfers.** `POST /transactions/fx` and `POST /transactions/fx/quote` take two fund accounts **of the same fund**, from a caller with `transactions.create` and `managed-funds.manage`: the rule "both Accounts belong to the same Customer" (fx-conversions R7) reads "the same owner". A conversion between a fund account and any other Account → 400 `errors.ToAccountId`, `A conversion stays between two accounts of one owner.` Rate, `expectedRate`, staleness and the booking time are those of a Custodial conversion (fx-conversions R9 to R12, custody-modes R12). `POST /transactions/transfer` with a fund account on either side → 400 `errors.ToAccountId`, `Cash is not transferred into or out of a fund account.` A fund has one account per currency, so no transfer inside a fund exists. |
| R27 | **Corporate actions.** A corporate action belongs to one Instrument of one Tenant and applies to **every Custodial account of the Tenant, of every pool,** that holds it (corporate-actions R2, R22): a fund account gets its entitlement as any account does, and its open orders in the Instrument get the same cancel request. A TenantAdmin sees the entitlement of a fund account; an Adviser does not (R13). The custodian of each pool reports its own `CorporateAction` movement on its own safekeeping account, and each is matched to the one corporate action (in-kind-transfers R17). |
| R28 | **Dividends.** When a dividend goes ex, a fund account that holds the Instrument gets a `Pending` entitlement with its entitled quantity and its source amounts, as every account (dividends R13, R14). A holding of a fund in an Instrument is on the fund's account in the quote currency and nowhere else (a buy needs the quote currency, orders R9, and nothing else brings a holding onto a fund account, R31), so **a fund has at most one entitlement per dividend**, and the receipt of the fund's dividend belongs to that entitlement. (a) The entitlement of a fund account never reinvests (dividends R18): its `reinvestDividends` is `false` and `PUT /accounts/{id}/dividend-reinvestment` → 400 `errors.AccountId`, `Dividends are not reinvested on a fund account.` (b) The **expected amount** of a dividend, its one receipt, its election and "paid" (dividends R15, R20 to R31) are about the Customers' pool: they read the entitlements of the Accounts of Customers and the client money account only. A dividend that no Account of a Customer is entitled to expects no payment there. (c) **The fund's receipt.** A credit line of a fund bank account with no `returnOf` and kind `Transfer`, whose reference text equals the party action id of a `Feed` dividend of the Tenant quoted in the line's currency (compared as dividends R24), is a dividend receipt and never a deposit. When the dividend is `Effective`, the fund has a `Pending` entitlement of it with no receipt, and the line's amount is within 2 minor units of that entitlement's `grossAmount − foreignTax`, the line becomes `Matched` with method `Dividend` and the corporate action, and the entitlement stores the line and its amount. Otherwise the line is `Unmatched` with `DividendMismatch`. A TenantAdmin with `corporate-actions.manage` matches a line of a fund bank account to a dividend by hand (dividends R26) on the same conditions without the amount; with no such entitlement → 400 `errors.CorporateActionId`, `This fund has no dividend entitlement that waits for its payment.` A matched receipt stays (dividends R27). (d) **Posting.** The apply step posts the `Pending` entitlement of a fund account once it has its receipt, whatever the state of the Customers' payment, and the Customers' entitlements once the dividend is paid, whatever the state of the fund's (dividends R36). The dividend is `Applied` when no entitlement of any pool is `Pending`. The entitlement item gains `receivedAmount` and `statementLineId`, `null` except on a fund account's entitlement. The corporate action item says what each fund is owed and received in `fundPayments` (dividends R49). (e) **A dividend that will not be paid.** Two TenantAdmins end it (dividends R67 to R70): the entitlement of a fund that has no receipt is never paid, that of a fund that has one is posted as usual. |
| R29 | **No New Zealand tax is withheld on a fund account** (roadmap MF1, "Also decide"). A fund has no tax profile, and the platform never treats it as a Customer who gave none. A `Dividend` on a fund account has the gross as its `Principal` leg and the foreign tax as its `ForeignWithholding` leg, as on any account, and no `Rwt` and no `Nrwt` leg: `newZealandTax` is 0 whatever the `taxSource` (dividends R33, R34). The imputation credit stays on the dividend detail as stored; the income of the fund (MF8) reads it. An `Interest` on a fund account has no `Tax` leg (R23). The Act excludes from resident passive income a dividend and interest derived by a person who has RWT-exempt status, and a portfolio investment entity is among those who may apply for it (§11). Whether a fund has that status is the firm's to know and to tell whoever pays the fund: this slice stores no tax status of a fund, and MF8 adds what the tax of a fund needs. Tax that somebody outside withheld before the money reached the fund's bank account is not seen by the platform, as today. MF8 is answered: the fund tax settings state from which day the fund is a multi-rate PIE, and that is the firm's statement and no tax status that the platform checked. The imputation credit of a dividend is part of the income of its ex day when the share is not one of the periodic method ([fund-income.md](fund-income.md) R4, R12; accepted 2026-12-27, landed 2026-12-28). |
| R30 | **Adjustments and reversals.** An adjustment request may name a fund account, from a caller with `transactions.adjust` and `managed-funds.manage`, and is approved by another TenantAdmin as any adjustment is (adjustment-review R16); it is how a break of a fund's reconciliation is corrected (bank-reconciliation R15). Every flow undoes its own writes on a fund account as on any Custodial account: the undo of a matched deposit, the reversal of a broken trade, the correction of a corporate action. No Transaction on a fund account has source `Manual` except a conversion, which a TenantAdmin reverses by hand within the rules of its type. |
| R31 | **What a fund account refuses.** Each row is refused for every caller who may call the route and has the account in scope, with nothing written. A caller without the route's permission gets the 403 of that route first, a SystemAdmin too. This does not change with dealing: money leaves a fund for its unit holders by a dealing settlement, not by a withdrawal ([fund-dealing.md](fund-dealing.md) R25; accepted 2026-12-26, landed 2026-12-26). Money leaves a fund for the firm by a fund charge payment, not by a withdrawal ([fund-charges.md](fund-charges.md) R23; accepted 2026-12-26, landed 2026-12-26). Money leaves a fund for a former unit holder by a `Compensation` dealing settlement ([fund-pricing-errors.md](fund-pricing-errors.md) R32; accepted 2026-12-27, landed 2026-12-27). |

| Route | Answer on a fund account |
| --- | --- |
| `POST /withdrawals` | 400 `errors.AccountId`, `A withdrawal pays a customer. A fund account has none.` |
| `POST /accounts/{accountId}/closures` | 400 under the empty `errors` key, `A fund account is closed with a plain close.` |
| `POST /accounts/{id}/portfolio`, `POST /accounts/{id}/rebalance` | 400 `account_not_eligible`, `A fund account cannot follow a portfolio.` |
| `POST /in-kind-transfers` | 400 `errors.AccountId`, `Securities are not transferred in kind into or out of a fund account.` |
| A line of a migration batch that names a fund account | The line is refused as one that names no Account of the Tenant (migration-batches R7) |
| `POST /transactions/transfer` | R26 |
| `PUT /accounts/{id}/dividend-reinvestment` | R28 |
| The 13 create routes of a hand entry | Refused as on any Custodial account (custody-modes R5, R6) |

### 4.6 The two reconciliations

| ID | Rule |
| --- | --- |
| R32 | **Bank reconciliation, one per bank account of a pool.** A bank reconciliation of bank account A compares the statement balance of A with the cash of **every Custodial account of A's pool** in A's currency (bank-reconciliation R8), and its items, its reserved cash, its payments in flight and its open settlements read that pool only (bank-reconciliation R9 to R14 and the items that later specs added). For a client money account that is every Custodial account of a Customer; a fund account is never in it. For a fund bank account it is the fund's one account in that currency. An item `OtherClientMoneyAccount` names another bank account of the same pool; no item ever names a bank account of another pool. The daily job runs for every active fund bank account as for every active client money account, and "Run now" takes either (R33). The item kinds that are about the firm and its Customers (`InterestCredited`, `TaxWithheld`, `AdvisoryFees`, `TradeFees`) do not arise in a run of a fund bank account, because nothing writes their legs on a fund account. The reserved cash of a fund bank account's run also counts the redemption settlements that are not paid, and a run records the open dealing settlements of its account ([fund-dealing.md](fund-dealing.md) R25, R35; accepted 2026-12-26, landed 2026-12-26). The reserved cash of a fund bank account's run also counts the fund charge payments that have an open payment ([fund-charges.md](fund-charges.md) R26, R31; accepted 2026-12-26, landed 2026-12-26). |
| R33 | **Custodian reconciliation, one per safekeeping account of a pool.** The platform side of a run for safekeeping account S is the sum of every security leg on **every Custodial account of S's pool**, per Instrument quoted in S's currency (in-kind-transfers R51, R58). The daily job runs for every active fund safekeeping account. On the routes of both reconciliations, of the statement lines, of the trade settlements and of the custody movements, a fund's record is named apart: a body or a filter takes `fundBankAccountId` in the place of `clientMoneyAccountId`, or `fundSafekeepingAccountId` in the place of `safekeepingAccountId`, exactly one of the two (both → 400); an item that names its bank account or its safekeeping account carries the id in the field of its kind, with the other `null`, and `managedFundId` and `managedFundName`, `null` in the Customers' pool. Where an item names the account as an object (`clientMoneyAccount`, `safekeepingAccount`), the object of a fund's record is `fundBankAccount` or `fundSafekeepingAccount`, with the same fields and the other object `null`. Both ids sent → 400 at `errors.FundBankAccountId` or `errors.FundSafekeepingAccountId`. The lists return the rows of both kinds. The permissions of these routes do not change: they are held by a TenantAdmin, who holds `managed-funds.manage` too. The Bank Reconciliation Report and the Custodian Reconciliation Report take the same two parameters and print the fund's name in the header. |

### 4.7 Counted once

| ID | Rule |
| --- | --- |
| R34 | **A fund account is valued.** The valuation run values a fund account as any Account of the Tenant, from the day it was opened, and stores its valuation of each day (valuation-run R2, R5, R8, R13). `valuedThrough` moves as on any account. This is what the fund valuation reads: the valuation run, as a second step, folds the stored valuations of a fund's accounts of a day into the net asset value of the fund ([fund-valuation.md](fund-valuation.md) R3, R8, R22; accepted 2026-12-25, landed 2026-12-26). The valuation of a day (`GET /accounts/{id}/valuation`) and the stored valuations are read within R13. |
| R35 | **A fund account is in no figure about Customers.** Each row reads the Custodial accounts of Customers only, or starts from a Customer; a fund account is never in it, whoever asks. A test proves each row with a fund account that holds cash and a holding in the Tenant. |

| Figure or run | Rule that is read again |
| --- | --- |
| Net worth, of the firm, of an Adviser's Customers and of a Customer, with its breakdowns | net-worth R3, R9; custody-mode-grouping R6; net-worth-breakdown-fold R7 |
| Funds under management now, the series and the movement, and the Funds Under Management Report | valuation-history R4; funds-under-management-report R2 |
| The advisory fee: the schedule, the accrual run, the charges | advisory-fee-accrual R4, R17, R18; advisory-fee-collection R23 |
| The interest run and the cut-off date of a rate schedule | interest-run R12, R20, R30 |
| Fee income and the Fee Income Report | fee-income-report R2; the management fee of the funds is a part of its own there ([fund-charges.md](fund-charges.md) R32; accepted 2026-12-26, landed 2026-12-26) |
| Account monitoring: the facts the check reads | account-monitoring R16, R17 |
| The Adviser Balances Report, the Customer statement, the reports and the report batches of Customers, the Due Diligence Register | Each starts from Customers |
| The portfolios, their Books and the rebalance job | portfolios §4.1; custody-modes R14, R15 |

| ID | Rule |
| --- | --- |
| R36 | **A fund account is in the ledger.** The ledger check, a ledger replay and a ledger repair cover a fund account as any account of the Tenant (ledger-check R17, ledger-replay R27, tenant-admin-ledger-reads R4), and their lines name the fund where they name a Customer (R15). The close date of a Tenant holds for its fund accounts (period-close R5). The posting rules (cash never below 0, a holding never below 0, the row lock, the server's booking time) are those of a Custodial account. |

### 4.8 What stays

| ID | Rule |
| --- | --- |
| R37 | **Nothing else changes.** No Account of a Customer, no client money account and no safekeeping account is changed by this slice, and no route answers differently for a Tenant with no fund. The simulator does not change: its bank accounts and its custodian accounts are keyed by an account number and know no Tenant (deposit-matching R38). No job is added: the bank statement job, the custodian job, the two reconciliation jobs, the valuation run and the corporate action jobs read a fund's rows because they read the tables. No domain event is added, and `AccountOpened`, `AccountClosed` and `AccountReopened` are raised for a fund account as for any. |

Policies: `managed-funds.read`, `managed-funds.manage`. Grants per role are in the role permission table, [api-design.md](../api-design.md) §3.1.

---

## 5. Domain

| Type | Kind | Notes |
| --- | --- | --- |
| `ManagedFund` | aggregate (new) | Tenant, `Name`, `BaseCurrency`, `StartDate` (`DateOnly`), `SupervisorName?`, `CustodianName?`, `Status`, derived `IsActive`, `RowVersion`. `Open(tenantId, name, baseCurrency, startDate, supervisorName, custodianName)`; `Change(name, startDate, supervisorName, custodianName, hasAccount)` holds R6; `Close(hasOpenAccount)` and `Reopen()` hold R7 |
| `ManagedFundStatus` | enum (new) | `Open = 0`, `Closed = 1` |
| `Account` | aggregate (existing) | `CustomerId` becomes `int?`; `ManagedFundId` (`int?`) is new. `Create(...)` stays the factory for an Account of a Customer. `CreateForFund(tenantId, managedFundId, name, currency, depositReference)` makes a `Custodial` `Brokerage` account. `IsFundAccount`. `Close()` for a fund account is the plain close |
| `ClientMoneyAccount`, `SafekeepingAccount` | aggregates (existing) | Each gains `ManagedFundId` (`int?`), set when the row is created and never changed. A row with a fund is a fund bank account or a fund safekeeping account |
| `CustodyPool` | value object (new) | The pool of a Custodial account, a bank account row or a safekeeping account row: the Tenant and the fund, or no fund for the Customers' pool. Two things are in the same pool when their Tenant and their fund are equal. It is derived, not stored |
| `CustodyRules` | Domain class (existing) | The owner rule of a conversion and of a transfer (R26) beside the custody mode rule. The hand entry matrix does not change |
| `CorporateActionEntitlement` | entity (existing) | `ReceiptLineId?`, `ReceivedAmount?`; `TakeReceipt(lineId, amount)` for the entitlement of a fund account (R28) |
| `Transaction` | aggregate (existing) | Factory `PostBankInterest(...)` (R23). `PostDividend` takes "no New Zealand tax" for a fund account (R29) |
| `StatementLineMatchMethod`, `UnmatchedReason` | enums (existing) | `Interest` and `NoFundAccount`, each with the next free value |

Invariants:

- An Account has exactly one owner, of its own Tenant. A fund account is `Custodial` and `Brokerage`.
- A fund has at most one account per currency.
- A fund's name is unique in its Tenant without regard to case.
- A fund has at most one active fund bank account and at most one active fund safekeeping account per currency. A Tenant has at most one active client money account and one active safekeeping account per currency, as today.
- The leg accounts of a Transaction are in one custody pool, or are all External.
- A fund account has at most one entitlement per corporate action, and an entitlement has at most one receipt.
- A Closed fund has no Open account.

Domain events:

- None added.

Update [domain-model.md](../domain-model.md) in the same change.

---

## 6. Database

| Table | Change | Index / FK |
| --- | --- | --- |
| `ManagedFunds` | add. `Id`, `PublicId`, `TenantId`, `Name nvarchar(200)`, `BaseCurrency char(3)`, `StartDate date`, `SupervisorName nvarchar(200) NULL`, `CustodianName nvarchar(200) NULL`, `Status int`, `IsActive` (persisted computed, `1` iff `Status = 0`). RowVersion + audit | `PublicId` unique. Unique `(TenantId, Name)`. Unique `(TenantId, Id)`. FK `TenantId` → `Tenants`; `BaseCurrency` → `Currencies`. CHECK `Status` in 0–1 |
| `Accounts` | alter. `CustomerId` becomes `NULL`. Add `ManagedFundId int NULL` | FK `(TenantId, ManagedFundId)` → `ManagedFunds (TenantId, Id)`. CHECK exactly one of `CustomerId` and `ManagedFundId` is set. CHECK `ManagedFundId IS NULL OR (CustodyMode = 1 AND Type = 2)`. Unique filtered `(ManagedFundId, Currency) WHERE ManagedFundId IS NOT NULL`. The existing FK to `Users` and the index `(TenantId, CustomerId)` stay |
| `ClientMoneyAccounts` | alter. Add `ManagedFundId int NULL` | FK `(TenantId, ManagedFundId)` → `ManagedFunds`. `UX_ClientMoneyAccounts_TenantId_Currency_Active` is replaced by the same index with `AND ManagedFundId IS NULL`. New unique filtered `(ManagedFundId, Currency) WHERE IsActive = 1 AND ManagedFundId IS NOT NULL`. The unique index on the active account number stays, over both kinds |
| `SafekeepingAccounts` | alter. Add `ManagedFundId int NULL` | As `ClientMoneyAccounts`, on its two filtered unique indexes |
| `CorporateActionEntitlements` | alter. Add `ReceiptLineId int NULL`, `ReceivedAmount decimal(18,4) NULL` | FK `(TenantId, ReceiptLineId)` → `BankStatementLines`. Unique filtered `(ReceiptLineId) WHERE ReceiptLineId IS NOT NULL`. CHECK both set or both null |
| `BankStatementLines` | alter | The CHECKs on the match method and on the unmatched reason take one more value each |

Every FK is RESTRICT. No back-fill: every existing row has no fund. No table gets a pool column: a pool is read from the fund of the row, or of the bank account, the safekeeping account or the Account the row hangs on.

Script: `database/schema/0104_managed_funds.sql`.

Update [database-design.md](../database-design.md) in the same change. Do not add EF migrations.

---

## 7. Application use cases

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Command | `OpenManagedFund` (new) | PublicId | R1, R4, R5 |
| Command | `ChangeManagedFund` (new) | none | R1, R4, R6 |
| Command | `CloseManagedFund`, `ReopenManagedFund` (new) | none | R1, R7 |
| Query | `GetManagedFunds`, `GetManagedFundById` (new) | list envelope, item | R1, R8 |
| Command | `OpenFundAccount` (new) | Account PublicId | R1, R11, R12 |
| Command | `AddFundBankAccount`, `DisableFundBankAccount`, `EnableFundBankAccount` (new) | PublicId, none | R1, R17 |
| Query | `GetFundBankAccounts`, `GetFundBankAccountById` (new) | list envelope, item | R1, R17 |
| Command, Query | The same five for a fund safekeeping account (new) | | R1, R18 |
| Query | `GetAccounts`, `GetAccountById` and the reads under an Account (existing) | | R13, R14, R15 |
| Command | `CloseAccount`, `ReopenAccount`, `UpdateAccount` (existing) | | R13, R14 |
| Service | `ProcessStatementLines`, the hand match and the undo (existing) | | R22, R23, R28 |
| Command | `PlaceOrder`, `PreviewOrder` (existing) | | R24, R25 |
| Command | `CreateFxConversion`, `QuoteFxConversion`, `CreateInternalTransfer` (existing) | | R26 |
| Service | The corporate action effect and the apply step (existing) | | R27, R28, R29 |
| Service | `ReconcileClientMoneyAccount`, `ReconcileSafekeepingAccount` (existing) | | R32, R33 |
| Service | The runs and reads of R35 (existing) | | R35 |

The feature folder is `src/Application/ManagedFunds/`.

Where each rule lives:

| Rule | Where |
| --- | --- |
| The owner of an Account, the shape of a fund account (R10, R11) | `Account` in Domain, and the CHECKs of §6 |
| The scope of an Account (R13) | `AccountScope`, with its copies (`TransactionVisibility`, `ValuationAccounts`, the hand entry, conversion and transfer scopes) brought to the one rule |
| The pool of an Account and of a row, and "the bank account of an Account" (R16, R19) | `CustodyPool` in Domain; one Application service that returns the active bank account and the active safekeeping account of an Account |
| "The Custodial accounts of Customers" (R35) | One named query filter in Application, used by every sum of R35. No sum writes `CustodyMode == Custodial` by itself |
| Nothing crosses a pool (R20) | `CustodyRules` for a conversion and a transfer; the match rules of the statement lines and the custody movements |
| No New Zealand tax on a fund account (R29) | The apply step passes "no withholding" for a fund account; `DividendWithholding` and `WithholdingRates` are not asked |

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| GET | `/managed-funds` | `managed-funds.read` | 200 envelope | 400 / 401 / 403 / 404 |
| GET | `/managed-funds/{id}` | `managed-funds.read` | 200 item | 401 / 403 / 404 |
| POST | `/managed-funds` | `managed-funds.manage` | 201 `{ "id" }` | 400 / 401 / 403 |
| PUT | `/managed-funds/{id}` | `managed-funds.manage` | 204 | 400 / 401 / 403 / 404 / 409 |
| POST | `/managed-funds/{id}/close`, `…/reopen` | `managed-funds.manage` | 204 | 400 / 401 / 403 / 404 / 409 |
| POST | `/managed-funds/{id}/accounts` | `managed-funds.manage` | 201 `{ "id" }` | 400 / 401 / 403 / 404 |
| GET, POST | `/tenants/{tenantId}/managed-funds/{fundId}/bank-accounts` | `tenants.manage` | 200 envelope; 201 `{ "id" }` | 400 / 401 / 403 / 404 |
| GET | `…/bank-accounts/{id}` | `tenants.manage` | 200 item | 401 / 403 / 404 |
| POST | `…/bank-accounts/{id}/disable`, `…/enable` | `tenants.manage` | 204 | 400 / 401 / 403 / 404 / 409 |
| GET, POST | `/tenants/{tenantId}/managed-funds/{fundId}/safekeeping-accounts`, and `…/{id}`, `…/{id}/disable`, `…/{id}/enable` | `tenants.manage` | As the five rows above | As above |
| GET | `/accounts?managedFundId=` | `accounts.read`; it returns rows only to a holder of `managed-funds.read` (R14) | 200 envelope | 400 / 401 / 403 |

List envelope: `{ items, page, pageSize, totalCount }`; page default 1, pageSize default 20 max 100.

Neither BFF proxies `/managed-funds`, and no portal calls a route of this slice. MF6 adds the prefix to the allow-list of the Adviser Portal's BFF with its pages.

### 8.1 Bodies

Open a fund, `POST /managed-funds`:

```json
{
  "name": "North Balanced Fund",
  "baseCurrency": "NZD",
  "startDate": "2027-02-01",
  "supervisorName": "Harbour Supervisors Limited",
  "custodianName": "Harbour Custody Nominees Limited"
}
```

The fund item, `GET /managed-funds/{id}`:

```json
{
  "id": "5d0c1b7e-3a52-4f0e-9c1d-7b2e4a6f8c10",
  "tenantId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "name": "North Balanced Fund",
  "baseCurrency": "NZD",
  "startDate": "2027-02-01",
  "supervisorName": "Harbour Supervisors Limited",
  "custodianName": "Harbour Custody Nominees Limited",
  "status": "Open",
  "isActive": true,
  "valuedThrough": null,
  "unit": null,
  "accounts": [
    { "id": "<account publicId>", "currency": "NZD", "name": "North Balanced Fund NZD", "status": "Open" },
    { "id": "<account publicId>", "currency": "USD", "name": "North Balanced Fund USD", "status": "Open" }
  ],
  "bankAccounts": [
    { "id": "<publicId>", "currency": "NZD", "bankName": "Simulator Bank", "accountName": "Harbour Custody Nominees Ltd - North Balanced Fund", "accountNumber": "SIM-NBF-NZD", "isActive": true }
  ],
  "safekeepingAccounts": [
    { "id": "<publicId>", "currency": "USD", "custodianName": "Harbour Custody", "accountName": "North Balanced Fund", "accountNumber": "SIM-NBF-CUST-USD", "isActive": true }
  ],
  "rowVersion": "<base64>"
}
```

Change a fund, `PUT /managed-funds/{id}`: `{ "name", "startDate", "supervisorName", "custodianName", "rowVersion" }`. Close and reopen: `{ "rowVersion" }`.

Open a fund account, `POST /managed-funds/{id}/accounts`: `{ "currency": "USD" }`, or with `"name"`.

A fund bank account, `POST /tenants/{tenantId}/managed-funds/{fundId}/bank-accounts`: the body of a client money account (`currency`, `bankName`, `accountName`, `accountNumber`, `bankConnection`). Its item is that of a client money account with `managedFundId`. A fund safekeeping account takes the body of a safekeeping account, and its item is that of one with `managedFundId`.

The account item of a fund account, the fields that differ:

```json
{
  "id": "<account publicId>",
  "customerId": null,
  "customerName": null,
  "managedFundId": "5d0c1b7e-3a52-4f0e-9c1d-7b2e4a6f8c10",
  "managedFundName": "North Balanced Fund",
  "name": "North Balanced Fund USD",
  "type": "Brokerage",
  "custodyMode": "Custodial",
  "currency": "USD",
  "depositReference": "K7M3Q9PXB"
}
```

### 8.2 Errors

Refusals are ordinary validation (400 with `errors`) except the stale row version and `account_not_eligible`, which exists. No `code` or `target` of [api-design.md](../api-design.md) §4.1 or §4.2 is added.

| Case | Answer |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| An Adviser or a Customer on `/managed-funds`; anyone but a SystemAdmin on the routes under `/tenants/{tenantId}/managed-funds` | 403 |
| A ComplianceOfficer or a SystemAdmin on a write of `/managed-funds` | 403 |
| A caller of a disabled Tenant | 403 |
| A fund of another Tenant; an unknown fund; a fund account for a caller without `managed-funds.read` | 404, not 403 |
| A name that another fund of the Tenant has | 400 `errors.Name` |
| A start day in the past; a start day changed on a fund with an account | 400 `errors.StartDate` |
| `baseCurrency` not an enabled code; `baseCurrency` in a `PUT` | 400 `errors.BaseCurrency` |
| A write on a Closed fund; close with an Open account | 400 under the empty `errors` key |
| A second account, a second active bank account or a second active safekeeping account of a fund in one currency; no active fund bank account in the currency | 400 `errors.Currency` |
| The Tenant does not allow `Custodial` | 400 `errors.CustodyMode` |
| `managedFundId` on `POST /accounts`; `managedFundId` with `customerId` on `GET /accounts` | 400 `errors.ManagedFundId` |
| A hand match of a line to an Account of another pool | 400 `errors.AccountId` |
| A conversion between two owners; a transfer with a fund account | 400 `errors.ToAccountId` |
| A hand match of a fund's line to a dividend with no waiting entitlement | 400 `errors.CorporateActionId` |
| The refusals of R31 | As its table |
| `fundBankAccountId` with `clientMoneyAccountId`, or `fundSafekeepingAccountId` with `safekeepingAccountId` | 400 at the fund's field: `Send clientMoneyAccountId or fundBankAccountId, not both.`, `Send safekeepingAccountId or fundSafekeepingAccountId, not both.` |
| `rowVersion` not in the body | 400 `errors.RowVersion` |
| A stale `rowVersion` | 409 `stale_row_version` |

Cross-tenant or wrong-collection id → **404**, not 403.

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these rules.

---

## 9. UI

The pages are [adviser-portal-managed-funds.md](../adviser-portal/adviser-portal-managed-funds.md) and [back-office-managed-funds.md](../backoffice/back-office-managed-funds.md), accepted and landed 2026-12-27; the prefix `/managed-funds` on the BFF of the Adviser Portal and the fund of the rich seed are in the "Server part" of the first. What follows is what this slice did.

None in this slice. The funds of the firm, a fund's page and its forms in the Adviser Portal, and what a SystemAdmin sets for a fund in the Back Office, are MF6, with a spec in `adviser-portal/` and one in `backoffice/`.

The pages of today read lists that a fund's rows now appear in for a TenantAdmin: the bank receipts, the trade settlements, the two reconciliations, the custody movements, the orders, the entitlements of a corporate action and the ledger check. No such row exists until a person opens a fund through the API, and no seed has one (§9.1). Whether each page shows a row with no Customer well is checked when MF6 is written, not here.

### 9.1 Seeds and hosting

- No change to `webapi --seed-demo`, `TestSeed`, the Development smoke seed or the rich seed. No seeded Tenant gets a fund in this slice (point 24).
- The script of §6 runs with the schema applicator on the next start of `webapi` or `worker`. Every Account, every client money account and every safekeeping account that exists has no fund.
- No setting, no AppHost resource, no secret, no job. The simulator does not change. A person who wants to try a fund in Development opens the fund's bank accounts and custodian accounts in the simulator by its control routes, with the account numbers of R17 and R18, as for a new Tenant.

---

## 10. Tests

The tests are the executable form of §4; §13 says where each part is tested. The feature partition is `ManagedFunds`. The slice changes shared code that other features call (the scope of an Account, the bank account of an Account, the sums of R35), so the partitions of those features run with it. The new functional fixtures are `[Parallelizable]`. There is no test of the simulator or of a portal: neither changes.

---

## 11. Locked in this spec

New ADR: [adr/0023-accounts-of-a-managed-fund.md](../adr/0023-accounts-of-a-managed-fund.md), accepted with this spec (2026-12-25). [ADR 0020](../adr/0020-account-custody-mode.md) does not change; it has a dated link to ADR 0023 at its end.

| Item | Lock |
| --- | --- |
| The fund | A record of a Tenant, beside a Customer; several per Tenant; one investor class |
| Its fields | Name, base currency, start day, the names of the supervisor and the custodian as text; `Open` or `Closed` |
| The owner of an Account | A Customer or a managed fund, set at open, never changed |
| A fund account | `Custodial`, `Brokerage`, one per fund and currency, opened on the fund, with a deposit reference |
| Custody pools | The Customers' pool and one per fund; a bank account and a safekeeping account per pool and currency; nothing crosses a pool |
| Where a fund's records are stored | Beside the client money accounts and the safekeeping accounts, with the fund; with routes and names of their own |
| Flows | Deposits, bank interest, orders, fills, settlement, corporate actions, dividends, a conversion inside the fund, adjustments |
| Refused | Withdrawal, account closure, portfolio, in-kind transfer, migration, transfer of cash, reinvested dividend |
| Tax | No New Zealand tax withheld on a fund account; no tax status stored |
| Fees | No trade fee on a fund's order |
| Sums | A fund account is valued and is in the ledger; it is in no figure about Customers |
| Who | TenantAdmin works; ComplianceOfficer and SystemAdmin read; SystemAdmin sets the bank account and the account at the custodian; Adviser and Customer nothing |
| Script | One: one table, columns on four |
| Problem codes, events, ports, jobs, settings, pages, seeds | None |

### The law read for this spec

Read on 2026-12-25 from the local copies (roadmap §11, S1 to S4). The platform records and administers; the firm manages and answers for the fund (roadmap P1).

| What this spec does | What was read |
| --- | --- |
| A fund's assets are not in the firm's client money account or its safekeeping account (R16 to R18) | Financial Markets Conduct Act 2013, section 156(1): the supervisor "must hold the scheme property" or contract it to a person who meets the external custodianship requirements. Section 156(4)(b): that person must "not be the same person as, or be associated with, the manager". Section 157(1), (2): the custodian "holds the scheme property on trust for the scheme" and holds it "separate from property held by" the custodian and "any related party of the scheme" on their own account |
| The fund stores the names of its supervisor and its custodian, and nothing else about them (R4) | Sections 156 and 127(1) as the roadmap summarises it. No status of either is read by a rule |
| A daily bank reconciliation and a daily custodian reconciliation per fund (R32, R33) | Section 158(1): the custodian keeps records that "identify the scheme property". Financial Markets Conduct Regulations 2014, regulation 86(1): the custodian reconciles its records "with records kept by sub-custodians and third parties". Regulation 86(3): "all records of money must be reconciled daily". These are duties of the custodian. The platform's run is the manager's own check of its books against the custodian's accounts, and it claims nothing for the custodian |
| No New Zealand tax is withheld on a fund account (R29) | Income Tax Act 2007, section RE 2(3)(b) and (5)(d): interest and a dividend "derived by a person who has RWT-exempt status under section RE 27" are excluded from resident passive income. Section RE 2(5)(bb) excludes "a dividend from a portfolio investment entity". Section RE 27(1), (4): a person listed in section 32E(2) of the Tax Administration Act 1994 may apply for the status, and "must notify their investment provider" of it. Tax Administration Act 1994, section 32E(2)(eb): "a portfolio investment entity" is on that list. The status is applied for and can end; R29 does not say that a fund has it |
| A unit trust or a fund is a company for tax, so the rate of a person does not fit it (R29, why a fund is not given a tax profile) | The roadmap's summary of section YA 1 "company" and section HM 9. Not read again |

Not read for this spec: the Act's rules on related party benefits (section 173 and what follows it) and regulation 100, which bear on any fee the firm would take from a fund (R24); section 159 and regulations 87 and 88 on the custodian's reports and its assurance engagement; sections RE 28 to RE 31 and 32F to 32L on how the status is given and ends; subpart HM, which MF8 and MF9 read; Schedule 1 clause 3 of the Act (roadmap Q4). No amendment made after the versions of the local copies was checked.

### Points confirmed

Each point states the recommendation, written into the rules above, and the alternative. All twenty-six were confirmed as recommended on 2026-12-25, with the acceptance. Points 1 to 6 are answers of the roadmap's §8, confirmed with them for this item.

1. **The fund is a record of its own, not a Customer** (R3; roadmap Q2; ADR 0023). Recommended: as the roadmap. Alternative: a Customer of the kind `Trust`, which needs no change to the model and then needs an exception in the advisory fee, funds under management, net worth, the due diligence gate and the custody of its cash.
2. **The fund has a bank account and an account at a custodian of its own** (R17, R18; roadmap Q3). Recommended: as the roadmap, with section 157 as the reason. Alternative: the fund's cash in the client money account and its securities in the firm's safekeeping account, with no second reconciliation; it mixes scheme property with client money.
3. **The spec is written for a registered managed fund, and stores no status of it** (R3; roadmap Q4). Recommended: as the roadmap. Nothing in MF1 depends on the answer; it decides only which rules the later items cite. Alternative: a field that says which kind of fund it is, which no rule of this slice would read.
4. **A TenantAdmin works on a fund; no role is added; an Adviser does nothing on a fund yet** (R1, R2; roadmap Q20). Recommended: two permissions, with the read also held by a ComplianceOfficer and a SystemAdmin. Alternative: one permission; or the Adviser reads the fund item now, which MF4 can add when it knows what an Adviser needs.
5. **The words** (R3, R11, R16 to R18; roadmap Q24). Recommended: managed fund; fund account; custody pool and Customers' pool; fund bank account; fund safekeeping account. "Custody pool" is new in this spec; the roadmap has no word for it. Alternatives for it: "asset pool", or no word and the phrase "the accounts a bank account holds cash for" each time.
6. **Several funds per Tenant, one class each** (R9; roadmap Q25). Recommended: as the roadmap.
7. **A fund account is `Custodial`, with the owner as a second dimension** (R11; roadmap MF1 "Also decide"; ADR 0023 decision 3 and its alternatives). Recommended: as the roadmap. The flows read `Custodial` at dozens of places and work unchanged; the sums are made safe by R35 and a test per sum. Alternative: a third custody mode `Fund`, under which every sum leaves the fund out by default and every flow must be opened for it one by one.
8. **Custody pools as the one idea behind every changed rule** (R16, R19, R20). Recommended: one rule that says how to read "the Tenant's client money account" and "every Custodial account of the Tenant", and a list of the rules it touches (§12). Alternative: no general rule, and each accepted rule reworded by itself; the same result, with more places to get wrong.
9. **A fund's bank account and its account at the custodian are stored in the tables of the client money accounts and the safekeeping accounts** (R17, R18; ADR 0023 decision 8). Recommended: one column on each. Eight tables hang on those two and work for a fund as they are. The cost is a name: in the code and the schema a fund's record sits in `ClientMoneyAccounts`. The docs and the routes never call it one. Alternative: two new tables and a second key or a twin for each of the eight; or new names for the two tables, a rename through every flow of the custodial roadmap.
10. **A fund's records are named apart on the routes** (R33): `fundBankAccountId` beside `clientMoneyAccountId`, and the same for safekeeping. Recommended: two fields, exactly one set, so that no caller ever sends a fund's record as a client money account. Alternative: one neutral field `bankAccountId` on every route, which changes the contract of five accepted specs for the Customers' pool too.
11. **A SystemAdmin sets a fund's bank account and its account at the custodian; the TenantAdmin opens the fund and its accounts** (R5, R12, R17, R18). Recommended: as for the client money account and the safekeeping account of a Tenant: wiring to an outside party is the platform operator's. It is also the only gate: a Tenant needs no setting to have a fund. Alternative: a Tenant setting "may have managed funds", as the allowed custody modes; or the TenantAdmin sets both.
12. **A fund account is opened on the fund, one per currency, and not through `POST /accounts`** (R10 to R12). Recommended: the checks of the two are different (a Customer and its gates on one side, a fund and its bank account on the other), and one route for both would branch on every line. Alternative: `POST /accounts` with `managedFundId` in the place of `customerId`.
13. **`GET /accounts` leaves fund accounts out unless asked** (R14). Recommended: that list is the list of the accounts of Customers, sorted and searched by the Customer's name, and accounts-list-filters R2 says the name is never `null`. Alternative: fund accounts in the list for a caller who may read them, with `customerName` `null`, which every reader of the list must then handle.
14. **Deposits to a fund account are matched by the deposit reference, inside the pool** (R22). Recommended: the smallest change to deposit matching, and the reference check keeps a stray receipt out. Alternative: every transfer credit on a fund's bank account is posted to the fund's account without a reference, since the bank account has one account behind it; then a receipt that is not the fund's is posted too.
15. **The bank's interest on a fund's bank account is posted to the fund as it arrives; the interest run never accrues a fund account** (R23, R35). Recommended: the interest run is what the firm credits its Customers out of the trust account, at the firm's own rates; a fund earns what its bank pays. Alternative: an interest rate schedule per fund and an accrual by the day, which would give MF2 its "interest accrued" line and would invent a rate the bank did not agree to.
16. **No New Zealand tax is withheld on a fund account, and no tax status of a fund is stored** (R29; roadmap MF1 "Also decide"). Recommended: as the roadmap. A fund is not a person with a rate, and a PIE may hold RWT-exempt status. Alternative: a flag on the fund, RWT-exempt or not, and the company rate withheld while it is not; a rule the platform would then have to get right before MF8 reads the tax of a fund at all.
17. **A fund's dividend has a receipt of its own, on the fund's entitlement** (R28). Recommended: a dividend of today has one receipt, one election and one "paid" for the whole Tenant. A fund's custodian pays apart from the firm's, and a fund has at most one entitlement per dividend, so the fund's receipt fits on that entitlement and nothing of the Customers' payment changes. Alternative: a corporate action per pool, which makes two splits and two dividends of every event for a person to follow; or a payment record per pool under the dividend, which rewrites the payment and the election of dividends.md.
18. **A fund account never reinvests a dividend** (R28, R31). Recommended: the reinvestment plan is a standing instruction of a Customer; a manager who wants more of a share places an order. Alternative: an election per pool.
19. **No trade fee of the firm on a fund's order** (R24). Recommended: the trade fee schedule is the firm's price to its Customers. A fee that the firm takes out of a fund is a matter of the governing document and of the rules on related party benefits, which were not read; MF5 is the item for a fund's fees. Alternative: the Tenant's schedule applies to a fund as to anyone.
20. **What a fund account refuses** (R31). Recommended: the seven rows. Each is a flow about a Customer, or a way in or out of the fund that is another item's or nobody's. Alternative for one of them: an in-kind transfer into a fund, for a firm that starts a fund with shares it already manages.
21. **Cash cannot leave a fund in this slice** (§2). Recommended: nothing in MF1 has a reason to pay out, and a payee other than a Customer's nominated bank account is a decision of MF4 (roadmap §1.2). A fund account closes only when it is empty, so a fund that was funded for a trial is emptied by buying nothing and returning the receipt. Alternative: a withdrawal of a fund to a bank account typed by a TenantAdmin and approved by a second, built now.
22. **The start day is not in the past and is fixed once the fund has an account** (R4, R6). Recommended: a Custodial account has no history before it was opened (custody-modes R10), so a fund cannot start before its first account. Alternative: any day, for a firm that brings a fund with a past; no item of the roadmap reads such a past.
23. **Closing** (R7, R14). Recommended: a fund account closes by the plain close when it is empty, and a fund when all its accounts are Closed; both can be reopened. Alternative: no close in this slice.
24. **No seed gets a fund** (§9.1; roadmap P12). Recommended: a fund with no units and no page shows nothing in Development, and the pages of today are not written for its rows; MF6 seeds a fund with its pages, with unit holders by then. Alternative: `TestSeed` gets a fund with two accounts now, and the simulator its standing accounts, so that MF2 to MF5 are tried by hand as they land.
25. **The performance read of a fund account works as for any Custodial account** (R14). Recommended: it is the return of one account in its currency, read from the stored valuations, and it costs nothing. It is not the return of the fund, which MF11 reads from the unit prices (roadmap Q21). Alternative: a status of its own with no figure, so that nobody takes it for the fund's return.
26. **One spec for MF1.** Recommended: one, because the owner of an Account, the pools and the sums cannot be accepted apart: an Account that a fund owns and that the advisory fee still charges is wrong on the day it lands. It is large: fifteen suggested commits (§13), and it reads every accepted spec of §12 again. Alternative: two specs, the fund with its accounts and the sums first (R1 to R20, R34 to R36), then the flows (R21 to R33); between the two a fund account would exist that nothing can pay into.

Five glossary terms are new, in [glossary.md](../glossary.md): **Managed fund**, **Fund account**, **Custody pool**, **Fund bank account** and **Fund safekeeping account**.

### Found while writing

- **An Account reaches its Customer by a join, in about thirty places.** Read in the code on 2026-12-25 and not run. `Account` has no navigation to its Customer; each read joins `Users` on `CustomerId` by itself. An Account with no Customer would be left out without a word by `AccountScope`, `FundsUnderManagementScope` and `NetWorthReader`; counted by the valuation run, the interest run, the advisory fee run and both reconciliations; and would make a read fail where a dictionary of Customers is built and then indexed (`GetLedgerCheck`, `GetLedgerReplays`, `RepairLedger`, `StatementLineReader`) or a Customer is loaded with `SingleAsync` (`BankDeposits`, `OrderChecks`, `ProposeRebalance`, `RequestWithdrawal`, `RequestAccountClosure`). R13, R15 and R35 are written so that each of the three groups has a rule and a test. Reported, not changed.
- **The interest run would tax a fund as a Customer who gave no IRD number.** A Customer with no saved tax profile reads as resident with no number held, and is withheld at the non-declaration rate. An owner with no profile at all would get the same. R29 and R35 keep a fund account out of both paths.
- **net-worth R9 does not say "of Customers".** "TenantAdmin sees the firm." The code leaves an account with no Customer out through the join; the rule would have counted it. §12 has the words.
- **`FundsUnderManagementScope.Firm()` says "every Custodial account of the Tenant" in its comment and joins the Customers.** The same finding as the one above, in the other direction. Not changed here.
- **A dividend has one receipt and one election for the whole Tenant.** They are columns of the corporate action. Point 17 is how this spec fits a second payer in.
- **The glossary says that on a Custodial account "the assets are held by the platform".** That was never exact (the firm's bank and its custodian hold them), and for a fund account it is wrong in a way that matters. §12 changes the entry.
- **A ComplianceOfficer holds no `orders.read`, no `corporate-actions.read` and no reconciliation permission.** "A ComplianceOfficer reads" (roadmap Q20) therefore means the fund, its accounts, their Transactions, holdings and valuations in this slice. Reading a fund's orders is for the item that needs it.
- **MF2 has no source yet for "interest accrued".** The roadmap lists it among what a fund is owed. With R23 the platform learns of interest when the bank pays it. MF2 decides whether that is enough.
- **The roadmap's worked example opens a fund "with an account in NZD and one in USD" in one step.** Here it is three: the fund, its bank accounts by a SystemAdmin, its accounts. The roadmap row was corrected with the acceptance.
- **A deposit to a fund account issues no units.** In this slice there are none. From MF3 on, money that enters a fund outside an application would raise the price for every unit holder. MF4 must say what a plain deposit is then.
- **The firm is a related party of its own fund.** Every benefit it takes from the fund is caught by rules that were not read (roadmap §11.1). R24 takes none.
- **Regulation 86(3) asks the custodian to reconcile records of money daily.** The platform's daily bank reconciliation of a fund bank account is the manager's check. It is not the custodian's reconciliation and does not stand in for it.
- **`function-plan.md` §5 item 13 and §5.2 speak of Accounts "of one Customer".** They stay true for the Accounts they speak of. Checked, not changed.

### Found at acceptance

Found on 2026-12-25 while the docs of §12 were changed. Each is written into the doc it belongs to.

- **More rules changed than §12 lists.** [account-closure.md](account-closure.md) R22 said that the plain close of an Open Custodial account is refused "for every caller"; it now says "of a Customer". [deposit-matching.md](deposit-matching.md) R13 said that every credit line of kind `Interest` is ignored. [dividends.md](dividends.md) R25 and R49: the rounding allowance and the `payment` and `election` of a dividend are those of the Customers' pool. [dividends.md](dividends.md) R28 and [in-kind-transfers.md](in-kind-transfers.md) R17: the new shares of a reinvested dividend come only on a safekeeping account of the Customers' pool. [in-kind-transfers.md](in-kind-transfers.md) R19 and R22, [withdrawals.md](withdrawals.md) R19, [bank-reconciliation.md](bank-reconciliation.md) R20, [custodian-reconciliation-report.md](custodian-reconciliation-report.md) R5, the matrix rows `FxConversion` and `Interest` of [custody-modes.md](custody-modes.md) §4.2, and [accounts.md](accounts.md) R19, R22 and §8. None adds a rule to this spec.
- **R31 said "refused for every caller, a SystemAdmin too".** A SystemAdmin holds no `account-closures.request` and gets 403 before the account is read. R31 now says that the 403 of a route comes first.
- **R33 did not name the field of an item that carries its account as an object.** The trade settlement item and the two overviews do. R33 now names `fundBankAccount` and `fundSafekeepingAccount`, and the `errors` key of the 400.
- **A fund account that is Closed is still valued.** [valuation-run.md](valuation-run.md) R3 ends the days of a Closed account on the day its account closure completed. A fund account closes by the plain close and has no account closure, so it is valued through every run, with empty days. R3 says so; it is what R34 means by "as any Account".
- **A dividend that only a managed fund holds never becomes "paid".** It expects no payment on a client money account, its `payment.expectedAmount` reads 0, and it becomes `Applied` when the fund account's entitlement is posted (R28). No rule changed.
- **The two new enum values have the next free numbers of today.** `Interest` = 8 and `NoFundAccount` = 16 in [deposit-matching.md](deposit-matching.md) R18. [database-design.md](../database-design.md) gives no number before the script is written. If another script takes one first, deposit-matching follows.
- **The new sections.** [domain-model.md](../domain-model.md) §8.49 and [database-design.md](../database-design.md) §11.46. The script is `0104` if no other script is written first.
- **The sections of [domain-model.md](../domain-model.md) that §12 names** are the client money account (§8.8), the bank reconciliation (§8.12), corporate actions (§8.15) and the safekeeping account (§8.20). Deposit matching is §8.9 and the Transaction is §8.6; both got a pointer, since §5 changes their types.
- **[fx-conversions.md](fx-conversions.md) and [internal-transfers.md](internal-transfers.md) still say "the same Customer" outside the rules §12 names** (the opening text, the summary, the lock table). True for the Accounts of Customers they speak of; the rule carries the owner.
- **The header of the two reconciliation reports** prints "Managed fund: {name}" after the Tenant line ([custodian-reconciliation-report.md](custodian-reconciliation-report.md) R11). R33 said only that the name is printed.
- **The form of a report in the Adviser Portal fills its select from an overview** that now returns a fund's rows too. Left for MF6, as §9 says of every page.
- **The pointer in [advisory-fee-accrual.md](advisory-fee-accrual.md) R4 says the management fee has no spec.** It changes when MF5 gets one.
- **[simulator.md](simulator.md), [rich-demo-seed.md](rich-demo-seed.md), [customers.md](customers.md) and [due-diligence-decision.md](due-diligence-decision.md)** were read for a rule that names every Custodial account of a Tenant. None does in a way a fund account changes. Not changed.

### Found while building

- **The lookups of a pool come before the first fund bank account.** Many flows looked for "the active client money account of this Tenant and currency" and expected at most one. With a fund's row beside it each would have failed for the Customers too. `PoolAccounts` is the one place that asks now, for a pool, and a row of a fund is never an answer for the Customers' pool.
- **A receipt of a fund cannot fund a migration batch** (R20). The spec ruled it out and gave no message. The hand match answers 400 `errors.MigrationBatchId`, `A receipt of a managed fund cannot fund a migration batch.`
- **"Paid" is read per pool.** The payment, the election and the rounding allowance of a dividend are those of the Customers' pool, and the entitlement of a fund account carries its own receipt (R28). A hand match of a line of a client money account to a dividend that no Customer waits for is refused with the message that exists, `Only a dividend that waits for its payment can take a receipt.`
- **A custody movement of a fund does not fill the reinvestment election of a dividend.** The new shares of an election come on the safekeeping account of the Customers' pool only.
- **A rebalance is refused before it is stored.** `POST /accounts/{id}/rebalance` on a fund account answers 400 `account_not_eligible` and leaves no `Failed` rebalance.
- **An adjustment request is read within the scope of its Account.** A person who may read adjustment requests and holds no `managed-funds.read` does not see one on a fund account. No role is in that place today.
- **A recall of a receipt that was matched to a dividend or to a trade settlement stops the bank run of its connection.** Read in the code, not run, and older than this slice: `BankRecalls.ReverseAsync` reads the matched Account of the receipt, and such a receipt has none. It is the same for a receipt of a fund. It needs a rule of its own. Reported, not changed.
- **Two sets of pages do not know a fund yet.** Once a Tenant has a fund, a page of the Adviser Portal that lists bank or custodian records reads the client money account or the safekeeping account of each row, which is `null` on a row of a fund; and the ledger pages of the Back Office expect a Customer on each Account. No seed opens a fund, so neither happens until a fund is opened through the API. The pages are MF6, which fixed both on 2026-12-27 ([adviser-portal-managed-funds.md](../adviser-portal/adviser-portal-managed-funds.md) FU33 to FU41; [back-office-managed-funds.md](../backoffice/back-office-managed-funds.md) BO-F10).
- **`unit` is not on the fund item yet** (R8, §8.1), and a rename of a fund renames no unit Instrument (R6). They come with [fund-units.md](fund-units.md). `valuedThrough` came with [fund-valuation.md](fund-valuation.md).

Still open, not this slice:

- The net asset value is built: [fund-valuation.md](fund-valuation.md) (accepted 2026-12-25, landed 2026-12-26). The unit, the unit register and the unit price have a spec: [fund-units.md](fund-units.md) (accepted 2026-12-25, landed 2026-12-26)
- Money between a Customer and a fund, and what a deposit by reference is once a fund has units, have a spec: [fund-dealing.md](fund-dealing.md) (accepted 2026-12-26, landed 2026-12-26)
- The payment of the management fee and of the expenses of a fund has a spec: [fund-charges.md](fund-charges.md) (accepted 2026-12-26, landed 2026-12-26). Any other payment out of a fund's bank account: MF9
- The management fee has a spec: [fund-charges.md](fund-charges.md) (accepted 2026-12-26, landed 2026-12-26). The firm charges a fund nothing for its trades (its §2)
- A unit price that was wrong, and its compensation, have a spec: [fund-pricing-errors.md](fund-pricing-errors.md) (accepted 2026-12-27, landed 2026-12-27)
- The pages, the BFF allow-list and the seeds (MF6)
- The tax status of a fund (MF8)
- New names for `ClientMoneyAccounts` and `SafekeepingAccounts`
- A fund that takes securities in kind, a fund in a model portfolio (candidate MF13), a reinvestment plan for a fund

---

## 12. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-12-25). The rows marked "with the code" changed when it landed. Where a row says "the pool", the rule gets the reading of R19: the accounts, the bank account or the safekeeping account of one custody pool.

| Doc | Change |
| --- | --- |
| [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md) | §9 row 1: accepted. MF1: its spec and what it decided. §8: Q2, Q3, Q20 and Q25 are written as rules, with the rule ids; Q4 and Q24 for this item. §5.1: the first row of the example is three steps. §1.1 and §3: what the platform now holds |
| [adr/0023](../adr/0023-accounts-of-a-managed-fund.md) | Accepted |
| [adr/0020](../adr/0020-account-custody-mode.md) | A dated link at the end: who owns an Account is a second dimension (ADR 0023). The body is not rewritten |
| [accounts.md](accounts.md) | §1, R5, §5, §11: an account belongs to one Customer or to one managed fund; `POST /accounts` opens an Account of a Customer. R1, R17, R18: the scope of a fund account; the `managedFundId` filter; the list leaves fund accounts out. R6, R19: the checks on the Customer apply to an Account of a Customer. R16: a fund account closes by the plain close. R22: the client money account check is for an Account of a Customer. R23 and the item: `managedFundId`, `managedFundName`; the fields on a fund account. §6.1: `CustomerId` nullable, `ManagedFundId`. History row |
| [accounts-list-filters.md](accounts-list-filters.md) | R2: `customerName` is never `null` on an Account of a Customer; a fund account is in the list only with `managedFundId`. R5, R7: unchanged for the default list. History row |
| [custody-modes.md](custody-modes.md) | R3, R4: a fund account is `Custodial` and `Brokerage`; its open has checks of its own. R8: the leg accounts of a Transaction are also in one custody pool. The matrix row `InternalTransfer` and §4.2.1: the two new messages. R14, R15: a fund account is not eligible. R18: the plain close of a fund account. History row |
| [tenant-custody-modes.md](tenant-custody-modes.md) | R7, R9: the open of a fund account reads the setting too |
| [client-money-accounts.md](client-money-accounts.md) | §1, R4, R5: one active per Tenant and currency among the rows with no fund; the account number is unique over both kinds. R11: for an Account of a Customer. R20 to R22: the deposit instructions of a fund account carry its fund bank account. R23: `clientMoneyCurrencies` counts no fund's row. A note that a fund bank account is stored beside it and is not one. History row |
| [deposit-matching.md](deposit-matching.md) | R5, R9, R12: a fund bank account is read as a client money account is. R16: candidates among the accounts of the line's pool. R17, R18, R26, R30: the checks on the Customer apply to an Account of a Customer; the new reason `NoFundAccount` and the new method `Interest`; the hand match inside the pool. R22: the filter `fundBankAccountId`. History row |
| [bank-returns.md](bank-returns.md) | A return is paid from the line's own bank account, of either kind. History row |
| [bank-reconciliation.md](bank-reconciliation.md) | R6, R8, R10, R14: the pool. R16 to R19: a fund bank account is run daily and by "Run now"; the overview and the items name the fund. R24, R25: the report's second parameter and the fund's name in the header. §11: the lock on "every Custodial account of the Tenant". History row |
| [withdrawals.md](withdrawals.md) | R29, R31, R40: the bank account of the Account's pool; a withdrawal names an Account of a Customer. R47: a transfer with a fund account is refused. History row |
| [account-closure.md](account-closure.md) | R3: an account closure is for an Account of a Customer. History row |
| [in-kind-transfers.md](in-kind-transfers.md) | R3, R5: the firm's safekeeping account holds the securities of the Custodial accounts of Customers; one active per Tenant and currency among the rows with no fund. R6, R46: the safekeeping account of the order's pool. R8 to R10, R57: a fund safekeeping account is read and run. R17: one corporate action, a movement per pool. R23, R31: an in-kind transfer names an Account of a Customer. R51, R58: the pool. R59: the overview names the fund. History row |
| [custodian-reconciliation-report.md](custodian-reconciliation-report.md) | R1, R3, R4: the second parameter; the fund's name in the header. History row |
| [orders.md](orders.md) | R1: the scope of a fund account. R6, R20: the settlement account and the safekeeping account of the Account's pool. R7: the checks on the Customer apply to an Account of a Customer. R11: no fee schedule on a fund account's order. History row |
| [trade-settlement.md](trade-settlement.md) | R3: the bank account of the Account's pool. R10, R16: a trade settlement of a fund bank account; the filter. R25: `TradeFees` does not arise for a fund. History row |
| [trade-fees.md](trade-fees.md) | R7: an order of a fund account has no schedule. History row |
| [trade-confirmation.md](trade-confirmation.md) | R10: a fill of a fund account makes no document. History row |
| [corporate-actions.md](corporate-actions.md) | R2, R22: every Custodial account of the Tenant, of every pool. R28: a custodian per pool. R36: the entitlement item names the fund; `receivedAmount`, `statementLineId`. History row |
| [dividends.md](dividends.md) | R13: unchanged, stated for a fund account. R15, R20 to R31: the Customers' pool. R17, R18: a fund account never reinvests. R24, R26: the fund's receipt. R33: no New Zealand tax on a fund account. R36: the posting of a fund account's entitlement. R44, R45: the pool. History row |
| [interest-run.md](interest-run.md) | R12, R20, R30: the Custodial accounts of Customers. R24: the tax profile of the Account's Customer; a fund account is never posted by the run. R40: a line of kind `Interest` of a fund bank account is posted to the fund. R41, R42: the Customers' pool. History row |
| [fx-conversions.md](fx-conversions.md), [internal-transfers.md](internal-transfers.md) | fx-conversions R7, R21: the same owner. internal-transfers R8: a fund account is refused. History rows |
| [posting.md](posting.md), [leg-accounts.md](leg-accounts.md) | posting R5, R7 and leg-accounts R6 to R8: the scope of a fund account; the Disabled-Customer check is for a leg account that has a Customer. History rows |
| [valuation-run.md](valuation-run.md), [account-valuation.md](account-valuation.md) | valuation-run R1, R2 and account-valuation R1: a fund account is valued, and read within its scope. History rows |
| [valuation-history.md](valuation-history.md), [funds-under-management-report.md](funds-under-management-report.md) | valuation-history R4 and funds-under-management-report R2 already read "of the Customers in the scope"; a sentence that a fund account is in neither. History rows |
| [net-worth.md](net-worth.md), [custody-mode-grouping.md](custody-mode-grouping.md), [net-worth-breakdown-fold.md](net-worth-breakdown-fold.md) | net-worth R3, R9: the accounts of Customers. The two others: the `Custodial` entry and every breakdown read the same accounts. History rows |
| [advisory-fee-accrual.md](advisory-fee-accrual.md), [advisory-fee-collection.md](advisory-fee-collection.md) | advisory-fee-accrual R4, R17, R18: the Custodial accounts of Customers; a pointer that a managed fund has a fee of its own (MF5). advisory-fee-collection R23, R31: the same accounts; the Customers' pool. History rows |
| [fee-income-report.md](fee-income-report.md) | R2, R17: no line for a fund. History row |
| [account-performance.md](account-performance.md) | R1, R2: a fund account answers as a Custodial account, within its scope; it is not the return of the fund. History row |
| [account-monitoring.md](account-monitoring.md) | R16, R17: the facts of the Custodial accounts of Customers. History row |
| [portfolios.md](portfolios.md), [rebalances.md](rebalances.md) | portfolios R4 and rebalances R6: a fund account is not eligible. History rows |
| [migration-batches.md](migration-batches.md) | R7: a line that names a fund account. R13: a receipt of a fund funds no batch. History row |
| [period-close.md](period-close.md), [ledger-check.md](ledger-check.md), [ledger-replay.md](ledger-replay.md), [tenant-admin-ledger-reads.md](tenant-admin-ledger-reads.md) | period-close R5: of every Customer and of every fund. The three others: a fund account is covered; a line names the fund. History rows |
| [compliance-role.md](compliance-role.md) | R9, R12: the role holds `managed-funds.read`. History row |
| [simulator.md](simulator.md), [rich-demo-seed.md](rich-demo-seed.md), [customers.md](customers.md), [due-diligence-decision.md](due-diligence-decision.md) | None. Checked at acceptance |
| [bff-adviser-portal.md](bff-adviser-portal.md), [bff-customer-portal.md](bff-customer-portal.md), the portal specs | None. MF6 |
| [api-design.md](../api-design.md) | §3.1: the two permissions. §6: Managed funds; the Accounts row. §7.3: the routes under a Tenant's fund. §7.6: the owner of an Account. §7.14, §7.17: the two fields that name a fund's record. Change log |
| [domain-model.md](../domain-model.md) | §8.1 to §8.3, §8.5: an Account belongs to a Customer or to a managed fund. A new section: `ManagedFund`, the custody pool. §8.8, §8.12, §8.15, §8.20: the pool. Change log |
| [database-design.md](../database-design.md) | The script. A new section for `ManagedFunds`; the changed columns and indexes of `Accounts`, `ClientMoneyAccounts`, `SafekeepingAccounts`, `CorporateActionEntitlements`. Change log |
| [glossary.md](../glossary.md) | The five terms: accepted. "Account": under a Customer or a managed fund. "Custodial account": what `Custodial` says, and that it does not say the firm holds the assets. "Client money account", "Safekeeping account", "Bank reconciliation", "Custodian reconciliation", "Funds under management", "Net worth": the Customers' pool. A line under "Outside party": the custodian of a managed fund is a custodian behind the same port |
| [function-plan.md](../function-plan.md) | §7: the row "A managed fund of the firm". With the code: §3, what is built; §5.2 |
| [future-plans.md](../future-plans.md) | §15: the first of its questions is answered. With the code |
| [features/README.md](README.md), [README.md](../README.md), [adr/README.md](../adr/README.md) | Status: MF1 accepted, ADR 0023 accepted. "Current work" of the README names this spec |

---

## 13. Where the code and its tests are

Functional tests are in `tests/Application.FunctionalTests/ManagedFunds/`, on the shared `FundWorld`.

| Part | Code | Tests |
| --- | --- | --- |
| The script and the mapping (§6, R10, R11) | `database/schema/0104_managed_funds.sql`; `src/Infrastructure/Data/Configurations/ManagedFundConfiguration.cs`, `AccountConfiguration.cs`, `ClientMoneyAccountConfiguration.cs`, `CustodianConfiguration.cs`, `CorporateActionConfiguration.cs` | integration `AppliedSchema/ManagedFundsSchemaTests.cs`, `TenantCompositeKeysSchemaTests.cs` |
| The managed fund (R3 to R9) and its permissions (R1, R2) | `src/Domain/Entities/ManagedFund.cs`; `src/Application/ManagedFunds/`; `src/Web/Endpoints/ManagedFunds.cs` | unit `ManagedFunds/ManagedFundTests.cs`, `ManagedFunds/ManagedFundValidatorTests.cs`; functional `ManagedFundsTests.cs` |
| Fund bank accounts and fund safekeeping accounts (R17, R18) | `src/Application/ManagedFunds/FundBankAccountCommands.cs`, `FundSafekeepingAccountCommands.cs` and their queries; `src/Web/Endpoints/FundBankAccounts.cs`, `FundSafekeepingAccounts.cs` | functional `FundBankAndSafekeepingAccountTests.cs` |
| Custody pools (R16, R19 to R21) | `src/Domain/Custody/CustodyPool.cs`; `src/Application/Accounts/PoolAccounts.cs`, `PoolRecords.cs` | unit `Custody/CustodyPoolTests.cs`; functional `CustomersPoolTests.cs` |
| Fund accounts, their scope and their owner (R10 to R15) | `src/Domain/Entities/Account.cs`; `src/Application/ManagedFunds/Commands/OpenFundAccount/`; `src/Application/Accounts/AccountScope.cs`, `OwnedAccount.cs` | unit `Entities/AccountTests.cs`; functional `FundAccountTests.cs` |
| Counted once (R34 to R36) | `src/Application/Accounts/CustomerAccounts.cs` and each sum of R35 | functional `CountedOnceTests.cs` |
| The two reconciliations and their reports (R32, R33) | `src/Application/BankReconciliations/`, `CustodianReconciliations/`, `Reports/BankReconciliation/`, `Reports/CustodianReconciliation/` | functional `FundReconciliationTests.cs` |
| Deposits and the bank's interest (R20, R22, R23) | `src/Application/BankFeed/BankDeposits.cs`, `ProcessStatementLines.cs`; `src/Application/StatementLines/`; `src/Domain/Entities/Transaction.cs` | functional `FundDepositTests.cs` |
| Orders, fills, settlement and delivery (R24, R25) | `src/Application/Orders/OrderChecks.cs`, `OrderReader.cs`; `src/Application/TradeSettlements/`; `src/Application/CustodyMovements/` | functional `FundOrderTests.cs` |
| A conversion inside a fund; a transfer refused (R26) | `src/Domain/Custody/CustodyRules.cs`; `src/Application/Transactions/FxConversionScope.cs`, `Commands/CreateInternalTransfer/` | unit `Custody/CustodyRulesTests.cs`; functional `FundConversionTests.cs` |
| Corporate actions and dividends (R27 to R29) | `src/Domain/Entities/CorporateActionEntitlement.cs`; `src/Application/CorporateActions/PoolEntitlements.cs`, `ApplyCorporateActions.cs`, `DividendFigures.cs`; `src/Application/BankFeed/BankDividends.cs`; `src/Application/StatementLines/Commands/DividendReceipt.cs` | unit `CorporateActions/CorporateActionDividendTests.cs`; functional `FundCorporateActionTests.cs` |
| Adjustments, and what a fund account refuses (R30, R31) | `src/Application/AdjustmentRequests/`; `RequestWithdrawal.cs`, `RequestAccountClosure.cs`, `RequestInKindTransfer.cs`, `AssignPortfolio.cs`, `RebalanceAccount.cs`, `MigrationBatchBodyResolver.cs` | functional `FundRefusalTests.cs` |

---

## 14. History

| Date | Change |
| --- | --- |
| 2026-12-25 | Written, for review. Twenty-six points wait for confirmation |
| 2026-12-25 | Accepted. The twenty-six points of §11 confirmed as recommended; ADR 0023 accepted; the docs of §12 changed. "Found at acceptance" added to §11 |
| 2026-12-25 | [fund-valuation.md](fund-valuation.md) accepted: R8 and §8.1, `valuedThrough` on the fund item. R34: the fund valuation is the reader it names. "Still open": the net asset value has a spec. Accepted, landed 2026-12-26 |
| 2026-12-25 | [fund-units.md](fund-units.md) accepted: R6, a rename of the fund renames its unit Instrument. R8 and §8.1, `unit` on the fund item. R22: why MF4 must say what a deposit by reference is once a fund has a unit. "Still open": the unit and the price have a spec. Accepted, landed 2026-12-26 |
| 2026-12-25 | Found while building. R20: the answer when a receipt of a fund is matched to a migration batch |
| 2026-12-25 | Landed. "Found while building" added to §11; §8.2 has the two messages of the filters. §10 says what is tested and §13 where; the test plan and the suggested commits they held are gone |
| 2026-12-26 | [fund-valuation.md](fund-valuation.md) landed: R6, the start day is also fixed once a day of the fund is valued. "Found while building" and "Still open": `valuedThrough` is on the fund item |
| 2026-12-26 | [fund-dealing.md](fund-dealing.md) accepted: R2, what an Adviser does and reads. R14, the close of the base currency account. R20, the first movement between two pools. R22, a deposit by reference once the fund has a unit. R31, R32, the fund's payment out, its reserved cash and its open dealing settlements. "Still open". Accepted, landed 2026-12-26 |
| 2026-12-26 | [fund-charges.md](fund-charges.md) accepted: R2, who writes a rate and who approves an expense. R8, two fields on the fund item. R14, the close of the base currency account. R21, the entry `Fee`. R24, R31, money that leaves a fund for the firm. R32, the reserved cash of a run. R35, fee income. "Still open": the management fee has a spec. Accepted, landed 2026-12-26 |
| 2026-12-27 | [adviser-portal-managed-funds.md](../adviser-portal/adviser-portal-managed-funds.md), [back-office-managed-funds.md](../backoffice/back-office-managed-funds.md) accepted: §9, the pages, the prefix of the BFF and the fund of the rich seed. No rule changed. Accepted, landed 2026-12-27 |
| 2026-12-27 | [fund-pricing-errors.md](fund-pricing-errors.md) accepted: R2, who records and who approves a pricing error. R14, the close of the base currency account. R22, the firm's payment by reference. R31, money that leaves a fund for a former unit holder. "Still open". Accepted, landed 2026-12-27 |
| 2026-12-27 | [fund-income.md](fund-income.md) accepted: R6, a start day after the first day as a multi-rate PIE. R8, two fields more on the fund item. R29, the tax settings of a fund and what reads the imputation credit. Accepted 2026-12-27, landed 2026-12-28 |
| 2026-12-28 | [fund-tax.md](fund-tax.md) accepted: R8, two fields more on the fund item. R14, the close of the base currency account. R21, the entries of a tax payment. Accepted 2026-12-28, landed 2026-12-28 |
| 2026-12-29 | [fund-update.md](fund-update.md) accepted: R2, what a TenantAdmin writes for a fund update. R8, two fields more on the fund item. R14, a pointer to the return of the fund. Accepted 2026-12-29, landed 2026-12-29 |
| 2026-12-29 | [fund-limits.md](fund-limits.md) accepted: R2, what a TenantAdmin writes for the limits of a fund. R8, the new fields on the fund item. Accepted 2026-12-29, landed 2026-12-29 |
| 2027-01-02 | R23: a pointer to [fund-dealing.md](fund-dealing.md) R34, whose refusal does not reach the bank's interest. No rule changed |
| 2027-01-02 | [dividends.md](dividends.md) R49 changed: R28, a pointer to `fundPayments`. No rule changed |
| 2027-01-02 | [dividends.md](dividends.md) §4.14: R28 (e), a dividend that two people end |
