---
title: Back Office — Managed funds
status: accepted
language: en
created: 2026-12-27
updated: 2027-01-02
related:
  - README.md
  - back-office.md
  - back-office-ledger.md
  - back-office-instruments.md
  - ../roadmaps/managed-fund-roadmap.md
  - ../features/managed-funds.md
  - ../features/fund-valuation.md
  - ../features/fund-units.md
  - ../features/fund-dealing.md
  - ../features/fund-charges.md
  - ../features/valuation-run.md
  - ../features/ledger-check.md
  - ../adviser-portal/adviser-portal-managed-funds.md
  - back-office-fund-tax.md
  - ../glossary.md
---

# Back Office — Managed funds

Back Office cut for what a SystemAdmin sets and reads for the managed funds of a Tenant. It is the fifth of the five portal specs of item **MF6** of [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md). It consumes [features/managed-funds.md](../features/managed-funds.md) R17 and R18, [features/fund-charges.md](../features/fund-charges.md) R22, and the fields that the five Feature Specs of MF1 to MF5 added to a valuation run, to the ledger check and to an Instrument. Backend contracts live in those Feature Specs. This file owns the page scope, the field bindings and the acceptance rows `BO-F`.

It adds, on the configuration page of a Tenant, the sections **Managed funds** and **Firm bank accounts**; a page of one fund with its **fund bank accounts** and its **fund safekeeping accounts**; the counts of a valuation run that are about funds; a fund account and the unit registers on the ledger pages; and a unit on the Instruments pages.

It needs **no server change**. The Back Office calls `webapi` itself with the SystemAdmin's token, so no allow-list changes.

**Status is `accepted`** (2026-12-27), landed 2026-12-27. The seven points of "Points confirmed" are confirmed as recommended, and the docs of "Changes to other docs" are changed. What building it found is in "Found while building". It can be built at any time: every route it calls has landed. A firm cannot open an account of a fund before a SystemAdmin has recorded the fund's bank account (managed-funds R12), so this cut is what makes a fund usable without Scalar.

---

## Current slice

**In**

- On `/tenants/{id}/config`: a section "Managed funds", a list of the funds of the Tenant, read only; and a section "Firm bank accounts", with add, disable and enable.
- A page `/tenants/{id}/managed-funds/{fundId}`: the fund, read only; its fund bank accounts and its fund safekeeping accounts, each with add, disable and enable and the state of its feed.
- In the section "Valuation runs" of the configuration page: the counts of funds, unit prices, instructions and fund charge payments of a run.
- On the Ledger check page and the pages of the ledger replay records: an account of a fund, and on the Ledger check page the unit registers.
- On the Instruments pages: a unit of a managed fund.

**Out**

- Opening, changing or closing a fund, its accounts, its unit, its settings, its rate and its expenses: a TenantAdmin's, in the Adviser Portal. A SystemAdmin holds `managed-funds.read` and no `managed-funds.manage`.
- A decision on a held price. The page names the day and no more.
- The fund valuations, the unit prices, the register, the instructions, the settlements and the charges of a fund as pages. A SystemAdmin may read them through the API (managed-funds R1); the Back Office shows what its work needs.
- Opening the accounts of the simulator. A standing account of the simulator comes from its configuration ([adviser-portal-managed-funds.md](../adviser-portal/adviser-portal-managed-funds.md) S2).
- A repair of a difference of a unit register (fund-units R19).

---

## Routes

Routes in **bold** are new.

| Path | Who | Notes |
| --- | --- | --- |
| **`/tenants/{id}/managed-funds/{fundId}`** | SystemAdmin | The page of a fund of the Tenant |
| `/tenants/{id}/config` | SystemAdmin | Gains two sections; the section Valuation runs gains counts |
| `/tenants/{id}/ledger-check`, `/tenants/{id}/ledger-replays`, `/ledger-replays/{id}` | SystemAdmin | A fund account; the unit registers |
| `/instruments`, the page of an Instrument | SystemAdmin | A unit |

Calls, all with the SystemAdmin's token:

| Call | Policy | When |
| --- | --- | --- |
| `GET /managed-funds?tenantId=&pageSize=100` | `managed-funds.read` | The section Managed funds; whether the Tenant has a fund, for the columns of a run |
| `GET /managed-funds/{fundId}` | `managed-funds.read` | The page of a fund |
| `GET`, `POST /tenants/{tenantId}/managed-funds/{fundId}/bank-accounts`; `POST …/{id}/disable`, `…/enable` | `tenants.manage` | The fund bank accounts |
| `GET`, `POST /tenants/{tenantId}/managed-funds/{fundId}/safekeeping-accounts`; `POST …/{id}/disable`, `…/enable` | `tenants.manage` | The fund safekeeping accounts |
| `GET`, `POST /tenants/{tenantId}/firm-bank-accounts`; `POST …/{id}/disable`, `…/enable` | `tenants.manage` | The firm bank accounts |
| `GET /bank-connections`, `GET /custodian-connections`, `GET /currencies?enabledOnly=true` | as today | The selects of the three forms |

---

## Field bindings

### The section Managed funds

On `/tenants/{id}/config`, after "Safekeeping accounts". A table from the list call, in the order of the read: Name (a link to the page of the fund), Base currency, Status, Start day, Valued through (or "Not valued yet"), and "Unit price held: <unit.heldDate>" in the warning colour when it is not `null`. With none: "This firm has no managed fund. A TenantAdmin opens one in the Adviser Portal." No action.

### The page of a fund

`/tenants/{id}/managed-funds/{fundId}`. A fund of another Tenant than `{id}`, or an unknown one, shows "This tenant has no such managed fund." and nothing of the fund: the Back Office has no not-found page, and each of its pages says it in its own words.

- **The fund**, read only: Name, Base currency, Status, Start day, Supervisor, Custodian, Valued through; and for a fund with a unit: Unit (the symbol), Priced through, Dealt through, and "Unit price held: <heldDate>" when there is one. A table of its accounts: Currency, Name, Status.
- **Fund bank accounts.** A table from the list call: Currency, Bank, Account name, Account number, Connection, Statement, Active, with Disable or Enable on each row (sending its `rowVersion`). The columns Connection and Statement are those of the client money accounts (BO18), with the same three states and failure labels. "Add fund bank account": a currency picker over the enabled currencies, bank name, account name, account number, and a select of the bank connections. Over the table: "The bank account in which the fund's custodian holds the cash of this fund. It is not the firm's client money account. The firm can open an account of the fund in a currency once this fund has an active bank account in it."
- **Fund safekeeping accounts.** A table and a form as the safekeeping accounts of a Tenant (BO30): Currency, Custodian, Account name, Account number, Connection, Active, the feed with its three states and "Positions as at", and Disable or Enable. Over the table: "The account at a custodian in which the securities of this fund are held. It is not the firm's safekeeping account."
- A 400 is shown at its field: a second active account in a currency (`errors.Currency`), an account number that an active row of the platform has. A write on a Closed fund shows the server's sentence over the form, and the two "Add" forms are not shown for a Closed fund. After a write the table reloads.
- There is no edit: an account of either kind is never changed, only disabled and enabled.
- Between the accounts of the fund and its fund bank accounts: the section State and the Instruments that the income of the fund waits for, which [back-office-fund-tax.md](back-office-fund-tax.md) adds (accepted and landed 2027-01-02).

### The section Firm bank accounts

On `/tenants/{id}/config`, after "Client money accounts". A table from the list call: Currency, Bank, Account name, Account number, Active, with Disable or Enable. "Add firm bank account": currency, bank name, account name, account number. No connection and no feed. Over the table: "The firm's own bank account. A managed fund of this firm pays its management fee and its expenses into it. The platform does not read it and sends nothing from it." A 400 is shown at its field. With no active one, and a fund in the section Managed funds, Open or Closed: "This firm has a managed fund and no firm bank account. A fund charge cannot be paid until one is recorded."

### Valuation runs

The table of the newest ten runs (BO34) gains, **only for a Tenant that has a managed fund**, the columns:

| Column | From | Notes |
| --- | --- | --- |
| Accounts waiting | `accountsWaiting` | Accounts that hold units of a fund whose price is not settled |
| Funds | `fundsProcessed`, with "<fundsFailed> failed" in red and "<fundsWaiting> waiting" when either is above 0 | |
| Fund days | `fundDaysValued`, with "<fundDaysIncomplete> incomplete" when above 0 | |
| Unit prices | "<unitPricesPublished> published", with "<unitPricesHeld> held" in the warning colour when above 0 | |
| Dealt | `instructionsDealt`, with "<instructionsRejected> rejected" when above 0 | |
| Fee payments | `fundChargePayments` | |

Under the table, when a fund of the Tenant has a held price: "The unit price of <fund name> is held for <heldDate>. A TenantAdmin settles it in the Adviser Portal; the fund and the accounts that hold its units wait until then. A run after that deals the instructions that waited." The form "Run through a date" does not change: a run does the three steps (fund-units R34).

Three columns more, two lines in "Dealt" and one more sentence under the table, for what MF7 to MF12 added to a run: [back-office-fund-tax.md](back-office-fund-tax.md) (accepted and landed 2027-01-02).

### The ledger pages

- The model of an account of a ledger line takes a `customerId` of `null`, with `managedFundId` and `managedFundName`. An account of a fund is shown as "<account name> (fund account of <managedFundName>)" on the Ledger check page, in the result of a repair, in the list of the ledger replay records and on the page of one.
- The Ledger check page reads `unitRegisters` and `checked.unitRegisters`: the line of what was checked gains "<n> unit register(s)", and with a difference a section **Unit registers that differ**: Fund, Unit, Account, Units on the register, Units held, Difference. Over it: "The unit register of a fund and the holdings of its unit do not agree for these accounts. The price of the fund is held while they differ. Repair does not take these."
- "Repair" stays as it is and offers nothing for a difference of a register.

### The Instruments pages

An Instrument whose `managedFundId` is not `null` is a unit:

- In the list: "Unit of <managedFundName>" where the row shows the market data connection.
- On its page: "Unit of <managedFundName>. The platform works out its price for each pricing day of the fund; no market data connection is asked for it." in the place of "Prices from <connection>". The actions that the server refuses for a unit are not shown: the change of the Instrument, Disable and Enable (fund-units R6). The tax attributes and the asset categories stay as for any Instrument (fund-units R5).
- The form of a new Instrument does not change: a unit is set up on its fund.

---

## Acceptance (BO-F)

| ID | Behaviour |
| --- | --- |
| BO-F1 | `/tenants/{id}/config` shows the section "Managed funds" after "Safekeeping accounts", with the columns as written, the mark of a held price, the sentence with none, and no action. |
| BO-F2 | The page of a fund shows the fund and its accounts read only, with the fields of a unit only for a fund that has one. A fund of another Tenant shows the sentence that the Tenant has no such fund, and nothing of it. |
| BO-F3 | "Fund bank accounts" lists the accounts of the fund with Connection and Statement as BO18, and Disable or Enable sends the row's `rowVersion`. |
| BO-F4 | "Add fund bank account" sends the five fields, shows a 400 at its field, and reloads the table after a 201. The form is not shown for a Closed fund. |
| BO-F5 | "Fund safekeeping accounts" lists, adds, disables and enables as BO30, under the fund's routes. |
| BO-F6 | `/tenants/{id}/config` shows the section "Firm bank accounts" after "Client money accounts", with its table, its form of four fields, Disable and Enable, and its sentence. |
| BO-F7 | With a fund and no active firm bank account, the section shows the sentence that a fund charge cannot be paid. |
| BO-F8 | The table of valuation runs shows the six columns of this file only for a Tenant that has a managed fund, with a failed, a waiting, an incomplete, a held and a rejected count shown only when above 0. |
| BO-F9 | With a held price, the sentence under the table names the fund and the day. |
| BO-F10 | The Ledger check page, the result of a repair, the list of ledger replay records and the page of one show an account of a fund with the name of the fund, and none fails on a `customerId` of `null`. |
| BO-F11 | The Ledger check page shows the number of unit registers checked and, with a difference, the section "Unit registers that differ" with its sentence. "Repair" offers nothing for it. |
| BO-F12 | The list of Instruments and the page of an Instrument show a unit as written, with no change, Disable or Enable. |
| BO-F13 | No page of this cut has a write on a fund itself, on a price, on an instruction or on a charge. |

---

## Tests

The Back Office tests of `tests/Application.FunctionalTests/BackOffice` are the executable form of the rows, as for the pages that exist. BO-F10 was written first: it was a fault of the pages of that day ("Found while writing").

| What | Where |
| --- | --- |
| The pages as they are drawn first | `BackOfficeManagedFundTests` |
| The calls of the Back Office to the routes | `BackOfficeManagedFundApiTests` |
| The words, and where a refusal is shown | `ManagedFundTextTests`, `LedgerTextTests`, `FundAccountRefusalTests` |
| The result of a repair | `LedgerRepairTests`, which draws the page as a live one with `LivePage` |

Two things are not driven by a test: choosing another value in a select, and the press of "Repair". The pages were not looked at in a browser.

What the server decides is not proved here: the uniqueness of an account number, the one active account in a currency, the counts of a run.

---

## Points confirmed

Confirmed as recommended on 2026-12-27, when this file was accepted.

1. **A page per fund, linked from the configuration page.** Recommended: the two kinds of account belong to one fund, and a Tenant may have several funds (managed-funds R9); two tables per fund on the configuration page would make it longer than it is. Alternative: everything on the configuration page, each fund as a group.
2. **The Back Office reads a fund and writes nothing on it.** Recommended: as the server (managed-funds R1, R2). The page shows the fund so that a SystemAdmin knows which fund an account number is for.
3. **Firm bank accounts are a section of the configuration page, beside the client money accounts.** Recommended: they have the same shape and the same person sets them. The sentence says what the platform does not do with them.
4. **The fund columns of a run are shown only for a Tenant with a fund.** Recommended: six columns of 0 for every other Tenant would hide the four that matter there.
5. **A held price is named under the runs, and settled elsewhere.** Recommended: a SystemAdmin who sees accounts waiting needs the cause, and cannot remove it.
6. **The Back Office shows the unit registers of the ledger check.** Recommended: it is the page a SystemAdmin opens when a firm reports a held price with the reason "the register differs". Nothing repairs it from a page; the fix is a matter for the platform team.
7. **No pages for the valuations, the prices and the register of a fund.** Recommended: they are the firm's work and are in the Adviser Portal. Alternative: read-only copies here, for support.

### Found at acceptance

- **The Back Office has no not-found page.** BO-F2 shows a sentence.
- **A write on a Closed fund is a 400 under the empty key**, which the forms of the configuration page do not show. The page of a fund shows it over the form.

### Found while writing

- **The ledger pages of the Back Office would fail on an account of a fund.** Their model declares the Customer of an account as an id that is never `null`, and the server sends `null` for a fund account (managed-funds R15). The read would throw while the page loads, on the Ledger check page, in the result of a repair, in the list of the ledger replay records and on the page of one. The failing tests of BO-F10 reproduced it, as a `JsonException` on `customerId`. BO-F10 is the fix.
- **The configuration page has no page of one valuation run.** The counts of a run are columns of the table of the newest ten.
- **A fund bank account needs an account at the bank connection.** With the simulator, the account number must be a standing account of its configuration, or the bank answers that it does not know the account and the statement feed fails. The Statement column shows that state as it does for a client money account.
- **A firm bank account is an account the simulator does not hold**, so a payment to it adds the debit line on the fund's bank account and nothing else (fund-charges §9.1).

### Found while building

- **The number of unit registers is always in the line of what was checked**, also when it is 0. With a difference of a register only, the heading of the holdings that differ is still shown, with nothing under it.
- **For a Closed fund only the two "Add" forms are hidden.** Disable and Enable stay: the server answers them.
- **The accounts of a fund of another Tenant are not asked for**: the page stops at its sentence.
- **Words that the rows do not give**: "Not priced yet", "Not dealt yet", "This fund has no account.", "No firm bank accounts.", "No fund bank accounts." and "No fund safekeeping accounts."

---

## Still open

- Read-only pages of a fund's valuations, prices and register for support (point 7).
- A repair or a guided fix of a difference of a unit register.
- A page of one valuation run. [back-office-fund-tax.md](back-office-fund-tax.md) leaves it open too.

---

## Changes to other docs

Made when this file was accepted (2026-12-27). The rows of the landing are made with the code.

| Doc | Change |
| --- | --- |
| [back-office.md](back-office.md) | Routes: the page of a fund. New sections "Managed funds" and "Firm bank accounts" that point here. "Valuation runs": BO34 gains the columns of this file. History rows |
| [back-office-ledger.md](back-office-ledger.md) | An account of a fund on its four pages; the unit registers on the Ledger check page. History row |
| [back-office-instruments.md](back-office-instruments.md) | A unit of a managed fund in the list and on the page of an Instrument. History row |
| [README.md](README.md) | The row of this file |
| [features/managed-funds.md](../features/managed-funds.md), [features/fund-valuation.md](../features/fund-valuation.md), [features/fund-units.md](../features/fund-units.md), [features/fund-dealing.md](../features/fund-dealing.md), [features/fund-charges.md](../features/fund-charges.md) | §9: the Back Office pages are this file. History rows |
| [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md) | §9 step 6 and MF6: accepted |
| [docs/README.md](../README.md), [function-plan.md](../function-plan.md) | "Current work" names this file as open |

---

## History

| Date | Change |
| --- | --- |
| 2026-12-27 | Written, for review. Seven points wait for confirmation |
| 2026-12-27 | Accepted. The seven points confirmed as recommended; "Changes to other docs" made. "Found at acceptance" added: BO-F2 shows a sentence in the place of a not-found page. Not landed |
| 2026-12-27 | Landed. "Found while building" added, and "Tests" names where they are |
| 2027-01-02 | [back-office-fund-tax.md](back-office-fund-tax.md) accepted: "The page of a fund" and "Valuation runs" point there for what it adds. No row changed. Landed 2027-01-02 |
