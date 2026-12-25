---
title: "ADR 0023: An Account may belong to a managed fund, and Custodial accounts fall into custody pools"
status: accepted
language: en
date: 2026-12-25
updated: 2026-12-25
related:
  - ../roadmaps/managed-fund-roadmap.md
  - ../features/managed-funds.md
  - ../features/accounts.md
  - ../features/custody-modes.md
  - ../features/client-money-accounts.md
  - ../features/in-kind-transfers.md
  - ../features/bank-reconciliation.md
  - ../features/dividends.md
  - ../glossary.md
  - 0005-shared-database-tenantid-isolation.md
  - 0011-ledger-cash-holdings-reversal.md
  - 0013-roles-authorization-single-user-table.md
  - 0020-account-custody-mode.md
  - 0021-outside-parties-behind-ports.md
---

# ADR 0023: An Account may belong to a managed fund, and Custodial accounts fall into custody pools

Status: accepted (2026-12-25), together with its first slice, [features/managed-funds.md](../features/managed-funds.md). The slice landed on 2026-12-25.

Questions Q2 and Q3 of [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md) (step 1, item MF1), and the point of MF1 on the custody mode of a fund's account. Every later item of that roadmap builds on the answer.

## Context

Every Account belongs to one Customer ([accounts](../features/accounts.md) R5). Nothing else owns assets on the platform. The firm's client money account and its safekeeping account are records of where the cash and the securities of its Customers are held.

A managed fund is a pool of assets that many people own together. It must buy, hold and be paid on assets, and its assets must have a value for each day. The flows that do this exist, and all of them work on an Account: deposits from the bank feed, orders and fills, settlement, corporate actions, dividends, the stored valuation of a day. So the fund needs Accounts. The question is who owns them, and where their cash and securities are held outside the platform.

Three facts shape the answer:

- **The law keeps the assets of a registered scheme apart from the manager.** The supervisor holds the scheme property, or contracts it to a custodian who is not the manager and is not associated with the manager. The custodian holds it on trust and separate from its own property and from that of any related party of the scheme (Financial Markets Conduct Act 2013, sections 156 and 157). The firm's client money account and its safekeeping account are the firm's own arrangements for its Customers. A fund's assets cannot be in them.
- **Many rules sum over "every Custodial account of the Tenant".** The bank reconciliation, the custodian reconciliation, the entitlements of a corporate action, the interest run, the advisory fee and funds under management all do. If a fund's assets sat on a Custodial account and the fund's units on the accounts of the Customers, the fee and funds under management would count the same money twice, and the two reconciliations would compare a bank account with cash that is not in it.
- **In the code an Account reaches its Customer by a join.** A row with no Customer falls out of some reads without a word, stays in others, and breaks a third group. The change cannot be made in one place and trusted to hold everywhere else. Each rule that names the Custodial accounts of a Tenant must say which accounts it means.

The choice must be made once, before the first item, because the net asset value (MF2), the unit price (MF3) and dealing (MF4) all read a fund's Accounts.

## Decision

An Account belongs to a Customer or to a managed fund, never both, and every Custodial account is in exactly one custody pool.

1. **A managed fund is a record of a Tenant, beside a Customer.** It is not a `User`. It has no login, no Adviser, no due diligence record and no tax profile.
2. **An Account has one owner: a Customer or a managed fund.** The owner is set when the Account is opened and never changes. An Account of a managed fund is a **fund account**.
3. **A fund account is a `Custodial` account.** The custody mode goes on answering the question [ADR 0020](0020-account-custody-mode.md) gave it: where the numbers come from and which controls apply. On a fund account the server decides the price, the cost, the rate and the booking time, every entry comes from a flow, and every entry must agree with a bank and a custodian. Who owns the Account is a second dimension, beside the custody mode and the type.
4. **`Custodial` on a fund account does not say that the firm holds the assets.** The fund's custodian holds them. The platform's ledger is the manager's record of the fund, and it is checked against the custodian's bank account and securities account every day.
5. **The Custodial accounts of a Tenant fall into custody pools.** One pool holds every Custodial account of a Customer: the **Customers' pool**. Each managed fund has a pool of its own, with its fund accounts. A pool has its own bank account per currency and its own account at a custodian per currency. For the Customers' pool they are the client money account and the safekeeping account. For a fund they are the **fund bank account** and the **fund safekeeping account**.
6. **Nothing crosses a pool.** No Transaction has leg accounts in two pools. A bank statement line is matched only inside the pool of its bank account, and a custody movement only inside the pool of its safekeeping account. An order settles and delivers through the accounts of its own pool. A reconciliation compares one outside account with the Custodial accounts of its pool.
7. **Each rule that names "the Custodial accounts of a Tenant" is read again.** A rule about what the platform holds and must prove (a reconciliation, a corporate action, a stored valuation, the ledger check, period close) means the accounts of one pool, or of every pool. A rule about what the firm does for its Customers (funds under management, the advisory fee, the interest the firm credits, net worth, account monitoring, the reports about Customers) means the Customers' pool only. The Feature Spec lists every such rule with its reading.
8. **A fund bank account and a fund safekeeping account are stored beside the client money accounts and the safekeeping accounts,** in the same tables, with the fund they belong to. The bank feed, the statement lines, the outgoing payments, the trade settlements, the custody movements and both reconciliations hang on those tables and work for a fund without a second copy. They have routes and names of their own. A client money account is never a fund's, and no route for client money accounts returns one.

## Alternatives considered

| Option | Why not |
| --- | --- |
| The fund is a Customer of the kind `Trust` | It would work today with no change to the model. The fund would have a login, an Adviser and a due diligence record. It would be charged the advisory fee, counted in funds under management and in net worth, and its cash would sit in the firm's client money account, which is the custody the Act keeps a manager away from. Every one of those would then need an exception for one kind of Customer. |
| A third custody mode, `Fund` | Every sum that reads `Custodial` would leave a fund account out without a change, which is the safe default for the sums. But every flow reads `Custodial` too, at dozens of places, and each would have to be opened for the new mode. The custody mode would then answer two questions, where the numbers come from and who owns the Account, which is what ADR 0020 refused for `Account.Type`. The safety is kept another way: decision 7 and a test per sum. |
| The fund's cash in the client money account and its securities in the firm's safekeeping account | No new record and no second reconciliation. It puts scheme property with client money and under the firm's own arrangements, and the glossary says both accounts hold Customers' assets only. The bank reconciliation could no longer say whose money a difference is. |
| New tables for a fund's bank account and its account at the custodian | The names would be exact. Eight tables refer to a client money account or a safekeeping account (cursors, statement lines, outgoing payments, trade settlements, bank reconciliations, custody movements, positions, custodian reconciliations). Each would need a second key or a twin. |
| Rename `ClientMoneyAccounts` and `SafekeepingAccounts` to names that fit both | The honest name for the tables. It is a rename through every flow of the custodial roadmap for no change in behaviour. It can be done later as a refactor; nothing in this decision blocks it. |
| A separate ledger for a fund | Two write models, and every flow built twice. ADR 0020 refused it for External accounts for the same reason. |

## Consequences

- `Accounts.CustomerId` becomes nullable and an Account gains the fund it belongs to. Every read that joins an Account to its Customer is checked: a fund account must be in it with its fund, out of it on purpose, or refused.
- A third dimension on the Account, beside the type and the custody mode. The rule matrix of [custody-modes](../features/custody-modes.md) stays the matrix for hand entry; what a fund account takes and refuses is a list in the Feature Spec.
- A firm with a fund has two bank reconciliations per currency and two custodian reconciliations per currency, one per pool. Each is still one outside account against one set of accounts.
- A sum that forgets decision 7 counts a fund twice and nothing fails. Each sum that leaves the fund accounts out gets a test with a fund account in the Tenant.
- The names `ClientMoneyAccount` and `SafekeepingAccount` in the code and the schema hold a fund's records too. The docs and the routes never call a fund's record a client money account.
- Later items add what moves between pools: an application and a redemption (MF4), the management fee (MF5) and the tax (MF9). Each is two entries, one in each pool, tied by a record of its own, with a payment between the two bank accounts. No Transaction ever spans two pools.
- Still open: a unit holder who is not a Customer (candidate MF17), a fund that holds units of another fund (candidate MF15), and whether the two tables get new names.

## Links

- Feature spec: [features/managed-funds.md](../features/managed-funds.md) (`accepted`, 2026-12-25; landed 2026-12-25)
- Plan: [roadmaps/managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md), MF1, Q2, Q3
- Related ADRs: 0020 (custody mode; this ADR adds the owner beside it and does not change it), 0011 (the account container), 0021 (the bank and the custodian behind ports), 0013 (permissions), 0005 (tenancy)
