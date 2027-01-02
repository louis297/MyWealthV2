---
title: Domain model
status: accepted
language: en
created: 2026-09-11
updated: 2027-01-02
related:
  - README.md
  - glossary.md
  - function-plan.md
  - adr/0014-openiddict-authorization-code-pkce.md
  - features/dividends.md
  - features/adjustment-review.md
  - features/period-close.md
  - features/outside-date-booking.md
  - features/compliance-role.md
  - features/due-diligence-reliance.md
  - features/managed-funds.md
  - features/fund-units.md
  - features/fund-dealing.md
  - features/fund-charges.md
  - features/fund-pricing-errors.md
  - features/fund-income.md
  - features/fund-tax.md
  - features/fund-tax-statements.md
  - features/fund-update.md
  - features/fund-limits.md
---

# Domain model

This document owns **aggregates, value objects, invariants, and domain events**. Scope and phasing live in the function plan. Tables live in database design. HTTP lives in API design.

**Product:** MyWealthV2.

Same rule as the function plan: if a later phase will use it and today's model would have to change, write the final model now. If later use or shape is not decided, wait. Write now: a complete `UserStatus` machine whose invite transition has no Phase-1 entry; Customer as a login principal; `Money` with no balance column. Wait: a single `Transactions.Type` that pretends to be both cash and securities; ledger tables whose storage is still open.

The session protocol (OpenIddict, authorization code + PKCE, refresh) lives on the authorization server / in Infrastructure. It is **not** a domain aggregate. The domain only answers whether a person may be issued a session (tenant enabled, `UserStatus`, role, identity link).

---

## 1. Modelling rules

- Entities inherit `BaseEntity` (`int Id`) or `BaseAuditableEntity`. APIs expose `PublicId` (UUID). Internal keys do not appear in routes or JSON.
- Tenant-scoped business entities carry `TenantId`. Isolation is shared database + database FK + application dual check + EF global query filter (safety net) + isolation tests. The filter is engaged only when a tenant id is known. SystemAdmin has no tenant, so the filter stays disengaged.
- A currency code must exist in the platform catalog and, when used as a **new** reference, be enabled. Access is through `ICurrencyCatalog`. The hot path does not JOIN.
- `Money` is a domain value object (amount + currency). Never persist a bare `decimal`. Phase 1 has no balance column; the type still lives in Domain so the ledger does not invent a second amount shape.
- Invariants live on entities / domain services, not only in FluentValidation.
- Identity stays in Infrastructure. Domain `User.IdentityUserId` points at the login principal. The link is one-way. There is no reverse domain association and no reverse database FK.
- Five roles share one Domain `Users` table and one `ApplicationUser` table (the fifth, `SimulatorOperator`, from ADR 0013 amendment 2026-11-19). Role is immutable. A Customer is a login principal from day one. No Customer Portal client in Phase 1 does not mean no identity.
- The `UserStatus` machine is written once. Phase 1 create may set a password and land in `Active`. `PendingActivation` + `UserTokens` + `IEmailSender` are the invitation seams, not a half-boolean.
- OpenIddict clients, token stores, and the hosted login page are **not** Domain types.
- The Phase-2 ledger is thought as sub-ledgers (cash leg / security leg). §8 records the conceptual model and locked tendencies. It does **not** lock undecided storage (journal header, one vs two physical rows for a buy, Opening columns, close-and-liquidate, daily snapshots).

---

## 2. Phase 1 type diagram

```mermaid
classDiagram
  class Tenant {
    string Name
    string Code
    bool IsActive
    string ReportingCurrency
  }
  class User {
    int? TenantId
    string Name
    string Email
    UserRole Role
    UserStatus Status
    bool IsActive
    int? AdviserId
    string IdentityUserId
  }
  class Currency {
    string Code
    string Name
    int DecimalPlaces
    bool IsActive
  }
  class Money {
    decimal Amount
    string Currency
  }
  Tenant "1" --> "*" User : TenantId
  User "1" --> "*" User : AdviserId (Customer only)
  Tenant --> Currency : ReportingCurrency
  Money --> Currency : Currency
```

- `Currency` is platform master data. It does not belong to a tenant.
- For SystemAdmin, `TenantId` and `AdviserId` are empty.
- `ApplicationUser` and OpenIddict stores sit outside this diagram.
- `UserToken` is an infrastructure seam (invite / reset hash). Phase 1 has no domain behaviour on it; it is not an aggregate on the diagram.

---

## 3. Aggregates and responsibilities (Phase 1)

| Type | Kind | Responsibility |
| --- | --- | --- |
| Tenant | Aggregate | Firm; login code; reporting currency; enabled flag |
| User | Aggregate | Person in any of the five roles; status machine; adviser assignment; link to Identity |
| Currency | Platform entity | ISO catalog; read through `ICurrencyCatalog` |
| Money | Value object | Amount + currency; equality is currency+amount; no cross-currency arithmetic |
| UserToken | Infrastructure entity | Reserved for invite / reset; no Phase-1 write use case and no domain methods |

Authorization (named policies, `RolePermissions`, handler scope checks) is not a domain object. The domain supplies Role / TenantId / AdviserId / Status for the application layer to apply.

---

## 4. Invariants (Phase 1)

### 4.1 Tenant

- `Tenant.Code` is globally unique, case-insensitive, and used at login. Character class `[a-z0-9-]`, length 2–50 (shape-compatible with a later subdomain label; Phase 1 does not parse Host).
- `Tenant.Name` is globally unique, CI.
- `ReportingCurrency` ∈ enabled rows in `Currencies` when **newly set**. identity-auth created Tenant without this column; the currencies slice adds it. Phase 1 may change reporting currency (no ledger balances keyed on it yet). A later disable of that catalog row does not rewrite this field.
- After `IsActive = false`, that Code must not complete login; existing refresh must fail. The check runs in the authorization server / resource pipeline against this invariant.
- A tenant may be re-enabled. Login with that Code works again only if the person’s `Status` is still `Active`.
- `RowVersion` conflict → HTTP 409.
- `Rename` changes `Name` (non-empty; uniqueness is application). `Enable` / `Disable` flip `IsActive` and raise `TenantEnabled` / `TenantDisabled` only when the flag actually changes. `Create` raises `TenantCreated`.
- A Tenant has 1 to 10 risk ratings with different names, each with a band of `Low`, `Medium` or `High`; `Create` gives `Low`, `Medium`, `High` (§8.33; accepted 2026-12-14, landed 2026-12-14).
- A Tenant has screening settings: a screening connection or none, whether its approvals wait for a screening answer, and how many days pass before an approved record is screened again (`null`, or 1 to 366); `Create` gives none, `true` and 30 (§8.35; accepted 2026-12-14, landed 2026-12-15).
- A Tenant has review settings: which of two changes of a Customer's circumstances raise a review reason, and after how many months a record approved at the enhanced level is due for review again (`null`, or 1 to 120); `Create` gives both changes and 12. Each of its risk ratings also says after how many months a record with it is due again (§8.36; accepted 2026-12-15, landed 2026-12-15).
- A Tenant has an identity check connection or none; `Create` gives none (§8.38; accepted 2026-12-16, landed 2026-12-16).
- A Tenant has monitoring settings: which monitoring rules the check works out, and their numbers for each band of risk rating; `Create` gives the starting value, all five rules (§8.39; accepted 2026-12-16, landed 2026-12-16).
- A Tenant has record keeping settings: the years after the end of a business relationship for which the firm keeps its records, and the days after which a due diligence record that is due for review is overdue; `Create` gives the starting value, 5 and 30 (§8.40; accepted 2026-12-16, landed 2026-12-17).
- A Tenant has `ComplianceReserved`, `false` on `Create`: whether only a ComplianceOfficer of the Tenant holds the compliance permissions. `ReserveCompliance(hasActiveOfficer)` refuses a Tenant with no Active ComplianceOfficer; `ReleaseCompliance()` always succeeds. No event. A Tenant that reserves compliance has at least one Active ComplianceOfficer, which is an Application rule, since a Tenant does not hold its people ([features/compliance-role.md](features/compliance-role.md) R14 to R17; accepted 2026-12-17, landed 2026-12-17).
- A Tenant has **allowed custody modes**, `External`, `Custodial` or both, never none. `Create` allows both and keeps its signature. `SetAllowedCustodyModes` replaces the set and refuses an empty one; `Allows(CustodyMode)` reads it. No event. An account is opened only in a mode its Tenant allows at the time of open; Application holds that check, and narrowing the setting changes no existing account ([features/tenant-custody-modes.md](features/tenant-custody-modes.md)).
- A Tenant may name a **broker connection** (`BrokerConnection`, a name from configuration, or none). `SetBrokerConnection(name)` sets it; it is not cleared. An order keeps the connection it was placed on ([features/orders.md](features/orders.md) R3).
- A Tenant has a **close date** (`ClosedThrough`, a date or none; none on `Create`). `ChangeCloseDate(closedThrough, note, lastFinalDay, storedThrough, changedBy, changedAt, unsettledPrice)` sets it and returns the `CloseDateChange` that records it; it refuses the same value, a date after `lastFinalDay`, a close on or after the day of `unsettledPrice` (the earliest `UnsettledUnitPrice` of the Tenant's managed funds, or none; [features/fund-units.md](features/fund-units.md) R39), a reopening to before `storedThrough` (the latest `ValuedThrough` of the Tenant's External accounts) or to none while it is set, and a reopening without a note ([features/period-close.md](features/period-close.md) R7, R8; [features/closed-day-valuations.md](features/closed-day-valuations.md) R15). It is the only way the date changes. The close date always equals `ClosedThroughAfter` of the latest change, or is none with no change (§8.27).
- A Tenant has **firm details** (`FirmDetails`: `Name`, `Address`, `Contact`, `Note`, each a text or none; none on `Create`), the lines a document for a Customer prints about the firm. `SetFirmDetails(details)` replaces the four. `FirmDetails.Create` trims, turns an empty text into none and refuses a name, a contact or a note of more than 200 characters or with a line break, and an address of more than 400 characters or 4 lines. No event ([features/customer-statement.md](features/customer-statement.md) R29, landed 2026-12-08).
- A Tenant has **advice review settings** (`AdviceReviewSettings`): after how many months an advice record is due for review, how old a risk profile may be, each `null` or 1 to 120, and which of five advice review reasons the firm names. `Create` gives 12, 36 and three names; `SetAdviceReview(settings)` replaces all three (§8.48; accepted and landed 2026-12-24).

### 4.2 Person

Role shape (CHECK-level, not a transition accident):

- SystemAdmin: `TenantId` empty, `AdviserId` empty. Email unique **globally**.
- SimulatorOperator: `TenantId` empty, `AdviserId` empty. Email unique among platform-level people (shared with SystemAdmin). No permission; never a `webapi` caller ([features/simulator.md](features/simulator.md), landed 2026-11-19).
- TenantAdmin / Adviser: `TenantId` required, `AdviserId` empty.
- ComplianceOfficer: `TenantId` required, `AdviserId` empty, as a TenantAdmin. Created by a SystemAdmin. `DisableComplianceOfficer(lastActiveWhileReserved)` refuses the last Active one of a Tenant that reserves compliance ([features/compliance-role.md](features/compliance-role.md) R2, R5 to R7; accepted 2026-12-17, landed 2026-12-17).
- Customer: `TenantId` required, `AdviserId` required; target is same-tenant, Role=Adviser, not Disabled.
- All five roles have a login principal: `IdentityUserId` required, points at an existing Identity user, one-to-one.

Uniqueness and immutability:

- Email is unique inside a tenant (filtered unique where `TenantId IS NOT NULL`). Login resolves Domain `User` by `tenantCode + email`, then verifies the password.
- `Role`, `TenantId`, and `Email` cannot change. `Name` can.
- A Customer’s `AdviserId` may be reassigned to another non-disabled Adviser in the same tenant. Method: `User.ReassignAdviser`. Pointer change raises `CustomerAdviserReassigned`. Same id is a no-op. Create does not raise that event.

Status machine (written once):

```text
create ──password path──► Active
create ──no password / invite seam──► PendingActivation ──set password──► Active
Active ──disable──► Disabled
Disabled ──re-enable──► Active
PendingActivation ──disable──► Disabled
```

- Only `Active` may complete authorization-server login. `PendingActivation` and `Disabled` may not.
- `Users.IsActive` is derived from that machine (`Active` → 1; otherwise 0). List `enabledOnly=true` uses the bit. Login still reads `Status`, not the bit alone.
- Phase 1 admin APIs may create with a password and land in `Active` (invitation delivery is not built; that is not an excuse to collapse the machine to a boolean).
- Disable, re-enable, and password change run on the resource API. The authorization server reads Status and tenant enabled at login. Password change / disable / logout revoke that subject's OpenIddict tokens — an application consequence driven by domain events. The User aggregate does not hold tokens.

Disable guards:

- Disable Adviser: reject while assigned Customers are not Disabled; reassign or disable them first. Method: `User.DisableAdviser(bool hasNonDisabledAssignedCustomers)`. `Disable()` stays for TenantAdmin / Customer.
- Disable Customer: reject while any Account for that person is still active (`IsActive`). Closed-only Customers may be disabled. Do not bulk-close. Guard lives on `DisableCustomer`, not on `User.Disable()`.
- Disabling the last TenantAdmin is allowed (known gap).
- Disabling a tenant does **not** bulk-update `User.Status`. Person status is independent; login checks both.

### 4.3 Currency

- Code is ISO 4217, three letters, upper case.
- `DecimalPlaces` is the ISO minor-unit count for input / display / validation (JPY = 0, NZD = 2). It is not the SQL scale of a money column. Phase-2 amount columns stay `decimal(18,4)` for every currency.
- `IsActive` is a **platform** flag on the catalog row. It is not bound to a tenant. One change is visible to every tenant's picker; existing `ReportingCurrency` values are left alone.
- A disabled currency cannot be used as a **new** `ReportingCurrency`. Tenants that already reference it keep the historical value.
- Phase 1 has no currency write API. The catalog is read-only. Seed: NZD, AUD, USD, EUR, GBP, JPY.
- `Money` does not look up the catalog and does not round to `DecimalPlaces`.

### 4.4 Session boundary (not an aggregate)

The domain does **not** contain: OIDC client, authorization code, refresh token, hosted login page.

The domain **does** supply the login gate:

- Non-SystemAdmin must resolve to an enabled Tenant by Code.
- The User for that email in that tenant must exist, `Status = Active`, and `IdentityUserId` must be valid.
- A Customer passing the gate does not receive adviser-management policies. A portal is an OIDC client plus a role gate, not a second kind of person.

---

## 5. Enumerations (Phase 1)

**UserRole:** `SystemAdmin`, `TenantAdmin`, `Adviser`, `Customer`, `SimulatorOperator` (value 4; ADR 0013 amendment 2026-11-19, landed), `ComplianceOfficer` (value 5; ADR 0013 amendment 2026-12-17; [features/compliance-role.md](features/compliance-role.md), accepted 2026-12-17, landed 2026-12-17)  
**UserStatus:** `PendingActivation`, `Active`, `Disabled`

Phase 1 added no fifth role; `SimulatorOperator` comes from [ADR 0021](adr/0021-outside-parties-behind-ports.md). Do not add a role inside a tenant. Ledger permission names are registered when the ledger domain opens. Do not hang empty policies in Phase 1.

---

## 6. Domain events (Phase 1)

Raise even if there is no subscriber yet. The application uses these events to revoke tokens and write audit.

Events are written to `OutboxMessages` in the same database transaction as the business changes (ADR 0018, accepted). Implementation follows [features/outbox.md](features/outbox.md). `Payload` is the serialised domain event. `TenantId` is also stored as a column. Delivery is at-least-once from the background worker via MediatR. A handler failure does not roll back the original change; the side effect is eventually consistent and retryable. Token revocation after a user disable, a password change, or a tenant disable is one of those side effects. See [adr/0018-transactional-outbox.md](adr/0018-transactional-outbox.md) and [fixes/domain-event-dispatch.md](fixes/domain-event-dispatch.md).

| Event | When |
| --- | --- |
| `TenantCreated` | New firm |
| `TenantEnabled` / `TenantDisabled` | Enabled flag changes |
| `UserCreated` | After the dual write for any role |
| `UserActivated` | Entered Active (create-as-Active, invite activation, or re-enable from Disabled) |
| `UserDisabled` | Entered Disabled |
| `UserPasswordChanged` | Resource-API password change succeeded (revoke tokens for the subject) |
| `CustomerAdviserReassigned` | `ReassignAdviser` actually changed the pointer. Payload: `CustomerId`, `TenantId`, `PreviousAdviserId`, `NewAdviserId`. No handler in the customers slice |
| `OrderFillPosted` | A fill of an order became `Posted`. Payload: `TenantId`, the PublicIds of the order and the fill, `OccurredAt`; no entity. Raised by `Order`. Its handler makes the trade confirmation ([features/trade-confirmation.md](features/trade-confirmation.md) R4, R10; accepted 2026-12-09, landed 2026-12-09) |
| `OrderFillBroken` | A `Posted` fill became `Broken`, with the outcome `Reversed` or `NotApplied`. The same payload. Its handler makes the cancellation notice of a fill that has a confirmation ([features/trade-confirmation.md](features/trade-confirmation.md) R4, R12; accepted 2026-12-09, landed 2026-12-09) |
| `AdviceRecordGiven` | An advice record became `Given`. Payload: `TenantId`, the PublicId of the record, `OccurredAt`; no entity. Raised by `AdviceRecord.Give`. Its handler makes the advice document ([features/advice-document.md](features/advice-document.md) R5, R6; accepted and landed 2026-12-23) |
| `DealingInstructionDealt` | A dealing instruction became `Dealt`. Payload: `TenantId`, the PublicId of the instruction, `OccurredAt`; no entity. Raised by `DealingInstruction`. Its handler makes the Unit Confirmation ([features/fund-dealing.md](features/fund-dealing.md) R38; accepted 2026-12-26, landed 2026-12-26) |
| `PricingErrorApplied` | A pricing error became `Applied`. Payload: `TenantId`, the PublicId of the error, `OccurredAt`; no entity. Raised by `PricingError`. Its handler makes the Pricing Error Notices ([features/fund-pricing-errors.md](features/fund-pricing-errors.md) R37; accepted 2026-12-27, landed 2026-12-27) |
| `FundTaxQuarterApplied` | The tax of a managed fund for a quarter became `Applied`. Payload: `TenantId`, the PublicId of the quarter, `OccurredAt`; no entity. Raised by `FundTaxQuarter.MarkApplied`. Its handler makes the Fund Exit Notices ([features/fund-tax-statements.md](features/fund-tax-statements.md) R23; accepted 2026-12-28, landed 2026-12-28) |

The two events of an order fill are the first of the ledger domain that a handler reads. An event carries values, not an entity.

Do not model OpenIddict token revocation itself as a domain event.

---

## 7. Explicitly out of the Phase 1 model

Do not create entities, tables, or empty aggregate roots for:

- Account, Holding, CashEntry, Journal, Transaction
- Household / an invitation domain service (`UserTokens` table may exist with no behaviour)
- KYC beyond the due diligence record of §8.31, the evidence of identity of §8.32, the decision of §8.33, the enhanced level of §8.34, the screening of §8.35, the review reasons of §8.36, the companies, trusts and related parties of §8.37, the identity checks of §8.38, the account monitoring of §8.39 (accepted 2026-12-16, landed 2026-12-16) and the end of a business relationship and the record of a file made of §8.40 (accepted 2026-12-16, landed 2026-12-17): other kinds of holder and joint holders ([roadmaps/kyc-roadmap.md](roadmaps/kyc-roadmap.md))
- Account balances, holding quantities, net worth
- Refresh tokens, OIDC clients, authorization codes

`Instrument` and `IMarketData` ship with the instruments slice (§8.4). `IMarketData` is implemented by the instrument-prices slice ([features/instrument-prices.md](features/instrument-prices.md), accepted 2026-11-02): local `InstrumentPrices` table, EODHD daily job at 12:00 UTC, missing → empty. `IFxRate` is implemented by the fx-rates slice ([features/fx-rates.md](features/fx-rates.md), accepted 2026-11-02): local `FxRates` table, Frankfurter hourly job, same currency = 1, missing pair → `FxRateNotFoundException`. Since [features/market-data-history.md](features/market-data-history.md) (accepted 2026-11-25) both tables hold a row for every source date from the history floor date; a row two or more days old is final (`MarketDataRow.IsFinal`, `src/Domain/MarketData`). `IMarketData.TryGetPriceDetail` returns the price with its date and source; `IMarketData.ListPricesAsync` and `IFxRate.ListRatesAsync` list stored rows. A price or rate row is still not a domain entity.

The `Money` value object **does** live in the Domain assembly, even with no balance column in Phase 1.

---

## 8. Phase 2 ledger — conceptual model (tendencies; invariants when that phase opens)

The ledger is **one domain, several slices**, not an extension of a throwaway Phase-1 transaction table. Slice order (function plan): Instruments → Account container → posting (`Transaction` + cash legs) → holdings / securities → net-worth read model.

Session stack, four roles, and User / Tenant invariants do not change in Phase 2. Add ledger policy names and ledger invariants only.

### 8.1 Locked way of thinking

- **Cash and securities are two legs, not two values of one `Type` column.** A buy/sell has a cash leg and a security leg. Transfer / interest / dividend may be cash-only. Split / Bonus / Scrip is a security leg, no cash, total cost unchanged; the write takes the new total quantity ([features/split.md](features/split.md)). Do not ship a single-row catch-all `Transactions` table and split it later.
- **Do not create ledger tables while storage shape is still open.** `Transaction` + `TransactionCashLeg` are locked in [features/posting.md](features/posting.md). Holdings and security legs are locked in [features/holdings.md](features/holdings.md). No standalone Journal / CashLedger table.
- **Booked postings are not `UPDATE` / `DELETE`**, except a single write of `ReversedByTransactionId` on the original when a Reversal is created, and the cost of a releasing leg, which a ledger replay restates with a record ([ADR 0022](adr/0022-derived-cost-restated-in-place.md)). After that write the original is immutable again. Economic legs are never updated. Correction is a full opposite posting; the Reversal points at the original, and the original points at the Reversal.
- **After a posting, cash must not go negative on non-Credit accounts. Credit may be negative** (liability).
- **Day-to-day holding quantity and cost are not edited by hand.** The only entry that may write quantity and cost directly is Opening — lock the shape when that slice opens; keep the name.
- Instruments are a **tenant catalog**. Adviser may create and read; update / disable is TenantAdmin or SystemAdmin. `QuoteCurrency` locks after create. Cost currency = quote currency.
- An Account is a value container under a Customer, or under a managed fund of the Tenant (a **fund account**; §8.49, [features/managed-funds.md](features/managed-funds.md) R10, accepted and landed 2026-12-25). `Account.Currency` is the cash-ledger booking currency and is immutable after open. `Account.Type` is immutable after open. Openable in Phase 2: Bank / Cash / Brokerage / Other. Reserved, not selectable in Phase 2: Property / Credit. Type does **not** replace the cash ledger: balance comes from cash postings, not from summing rows because `AccountType == Bank`.
- Bank, Cash, and Credit accounts must not hold Instruments. Brokerage, Property, and Other may. “No holdings” is any Instrument, not only listed equities. Phase 2 must not open Property or Credit.
- Credit counts as a liability in net worth. Closed accounts are excluded. Net worth returns per-currency arrays; no FX fold into one number. Current point-in-time read model accepted and landed in [features/net-worth.md](features/net-worth.md) (`GET /net-worth`, `GET /users/customers/{id}/net-worth`, `af422c2`).
- Market data goes through the `IMarketData` port, implemented by the instrument-prices slice (local table, not a live call). Missing → empty. FX goes through `IFxRate`, implemented by the fx-rates slice (local table, not a live call). Same currency = 1. Cross-currency is never silently 1. Missing pair throws `FxRateNotFoundException`.

### 8.2 Conceptual objects (not a table design)

```text
Tenant
  └── Customer (User)
        └── Account                    container: type, booking currency, status
              ├── Transaction          business-event header (append-only)
              │     ├── Cash leg       signed amount in Account.Currency
              │     └── Security leg   OpeningHoldings; Buy/Sell/StockIn/StockOut; Split/Bonus/Scrip accepted
              └── Holding              projection per (Account, Instrument)
        Portfolio                  target-weight model (base currency + lines)   [accepted]
        AccountPortfolioAssignment links Account to one Active Portfolio         [accepted]
        Rebalance                  one run towards the targets, through orders   [accepted]
```

Beside the Customer, accepted and landed 2026-12-25 ([features/managed-funds.md](features/managed-funds.md)):

```text
Tenant
  └── ManagedFund                  a pool of assets the firm manages; not a User
        └── Account                a fund account: Custodial, Brokerage, one per currency
```

An Account hangs under a Customer or under a managed fund, never both (§8.49). A fund account has the Transactions, the legs and the Holdings of any Account, and no portfolio, assignment or rebalance.

A Transaction may carry security legs on the same header. `OpeningHoldings` / `StockIn` / `StockOut` are security only. `Buy` / `Sell` are cash plus security ([features/buy-sell.md](features/buy-sell.md)). `Split` / `Bonus` / `Scrip` are security only: the client sends the new total quantity, the leg stores the signed delta at cost `0`, and holding total cost does not move ([features/split.md](features/split.md)). Reversal is a new Transaction. The Reversal points at the original (`OriginalTransactionId`); the original points at the Reversal (`ReversedByTransactionId`, single write, then immutable again). Quantity 0 deletes the `Holdings` row. A split reverse that would leave quantity `≤ 0` is rejected.

Locked in [features/holdings.md](features/holdings.md), landed `676e77a`:

- `TransactionSecurityLegs` and `Holdings`
- `OpeningHoldings`: quantity `> 0`, cost `≥ 0`, no cash leg, one per `(Account, Instrument)`
- Close also requires no holdings rows

Still not decided — do not turn these into entity fields now:

- Whether a daily snapshot is stored

Lock those when the matching slice opens.

### 8.3 Join to Phase-1 people (said now so Phase 2 does not reshape User)

- An Account belongs to a Customer, and through that Customer to a Tenant; or it belongs to a managed fund of a Tenant and to no Customer (§8.49, [features/managed-funds.md](features/managed-funds.md) R10, R13; accepted and landed 2026-12-25). Adviser visibility stays the `AdviserId` scope, and an Adviser sees no fund account. Do not add a second adviser FK on Account unless a slice proves it needs one.
- Disable Customer: reject if an Account is still open (guard added in Phase 2). A fund account has no Customer and is never read by this guard.
- A Customer who can obtain tokens does not receive ledger-write policies. TenantAdmin and SystemAdmin receive manage policies; Adviser receives create/read where the spec says so.

### 8.4 Instrument (accepted — instruments slice)

| Type | Kind | Notes |
| --- | --- | --- |
| `Instrument` | Aggregate | Tenant catalog row. Not a holding. |
| `InstrumentCreated` / `InstrumentDisabled` / `InstrumentEnabled` | Event | Rename raises nothing. |

Invariants:

- `TenantId` required. No platform row.
- `Symbol` is the instrument code: upper case, unique CI per tenant including disabled.
- `Name` is the display name. Duplicates allowed.
- `QuoteCurrency` set on create from an enabled `ICurrencyCatalog` code, then immutable.
- Cost currency = quote currency. No second currency field.
- `IsActive` only. Not a `UserStatus` machine. HTTP disable / enable flip the bit.
- No ISIN / Exchange / Kind / price on the aggregate. The asset categories of §8.44 are not such a kind: they change nothing that an Instrument does. Price is `IMarketData.TryGetPrice`. FX is `IFxRate.GetRate` (same currency = 1; missing cross pair → `FxRateNotFoundException`).

Field rules: [features/instruments.md](features/instruments.md). Landed in repo 2026-09-20 `9ea2f2a`.

Tax attributes ([features/instrument-tax-attributes.md](features/instrument-tax-attributes.md) §5, accepted 2026-11-27):

| Type | Kind | Notes |
| --- | --- | --- |
| `FifTreatment` | Enum | `NotClassified = 0`, `NotForeign = 1`, `ExemptAsxListed = 2`, `ExemptOther = 3`, `Attributing = 4`, `AttributingNoFdr = 5`. `IsExemption` for 2 and 3; `IsAttributing` for 4 and 5. `NotClassified` is an answer, never stored |
| `InstrumentFifTreatment` | Entity, child of `Instrument` | `TenantId`, `InstrumentId`, `TaxYear`, `Treatment`, `Note?`, audit. Built only by `Instrument`, which passes its `TenantId` down |
| `Countries` | Static | The officially assigned ISO 3166-1 alpha-2 codes with their English short names. `IsKnown(code)`, `All`, `NewZealand = "NZ"`, `Australia = "AU"`. Changes only with a spec amendment |
| `Instrument.IssuerCountry`, `Instrument.FifTreatments` | Members | The issuer's country of tax residence (optional, one per Instrument) and the FIF treatment rows, one per tax year |
| `Instrument.SetTaxAttributes(issuerCountry, rows, latestTaxYear)` | Method | Replaces the country and every row (update, add and remove by tax year). Raises no event |
| `Instrument.FifTreatmentFor(taxYear)`, `FifTreatmentRowFor(taxYear)` | Methods | The treatment of a tax year: the latest row not after it; an exemption row stands for its own year only; none → `NotClassified`. The row variant returns the row chosen, or none |

Invariants of the tax attributes:

- At most one row per tax year and at most 50 rows; a tax year is 2008 to the calendar year of the UTC date plus 1 (passed in by Application).
- An Instrument with a row has an issuer country, which is a code of `Countries`.
- An issuer country `NZ` has only `NotForeign` rows; no other Instrument has a `NotForeign` row.
- An `ExemptAsxListed` row needs issuer country `AU`. An `ExemptOther` row has a note.
- A row belongs to the Tenant of its Instrument.

Asset categories ([features/portfolio-purpose.md](features/portfolio-purpose.md) §5; accepted and landed 2026-12-23): `Instrument.AssetCategories`, `AssetCategoryNote` and `SetAssetCategories`, with the child `InstrumentAssetCategory` and the enum `AssetCategory`. They are in §8.44.

The unit of a managed fund ([features/fund-units.md](features/fund-units.md) §5; accepted 2026-12-25, landed 2026-12-26): `Instrument.ManagedFundId` (`int?`), set by `Instrument.CreateUnit(fund, symbol, taxYear)` and never changed, and `IsFundUnit`. A fund has at most one unit Instrument, and an Instrument is the unit of at most one fund, of its own Tenant, quoted in the fund's base currency. `Rename`, `Disable` and `Enable` are refused for a unit; `RenameForFund(name)` is the fund's. The platform alone prices a unit (§8.51), and the flows that trade or move an Instrument ask `IsFundUnit` in one Application guard and refuse it.

Where an instrument's price comes from is a fact about its symbol and the configuration, not a field on the aggregate ([features/simulated-instruments.md](features/simulated-instruments.md) §5):

| Type | Kind | Notes |
| --- | --- | --- |
| `MarketDataConnection` | Value (from configuration) | `Name`, `Adapter`, `SymbolSuffix`. `Serves(symbol)`: the symbol ends with the suffix, compared without regard to case |
| `MarketDataConnections` | Service | The configured connections. `For(symbol)` → the connection that serves it, or none. Refuses two connections with the same suffix |
| `MarketDataFeed` | Entity | Platform data, no `TenantId`. One per connection and feed kind: `LastSucceededAt`, `LastFailedAt`, `LastFailure`, `Cursor` (unused by `Prices`). `Succeeded(at)`, `Failed(failure, at)` |
| `MarketDataFeedKind` | Enum | `Prices = 0`, `CorporateActions = 1` (a feed with a cursor; [features/corporate-actions.md](features/corporate-actions.md)) |
| `MarketDataFailure` | Enum | `Unreachable = 0`, `Timeout = 1`, `Unauthorized = 2`, `Unavailable = 3`, `BadResponse = 4` |

Invariants: an instrument is served by at most one connection; a price row written from a connection has the platform's UTC date; a served instrument is never sent to EODHD.

### 8.5 Account (accepted, landed)

| Type | Kind | Notes |
| --- | --- | --- |
| `Account` | Aggregate | Container under a Customer or under a managed fund (the owner; §8.49). Not a cash row. |
| `AccountStatus` | Enum | `Open`, `Closed` |
| `AccountType` | Enum | `Bank`, `Cash`, `Brokerage`, `Other`, `Property`, `Credit` |
| `CustodyMode` | Enum | `External`, `Custodial`. [features/account-custody-mode.md](features/account-custody-mode.md), ADR 0020. |
| `AccountOpened` / `AccountClosed` / `AccountReopened` | Event | Rename raises nothing. |

Invariants of every Account:

- `TenantId` required. An Account has exactly one owner of its own Tenant: `CustomerId` or `ManagedFundId` (both `int?`), set on create and immutable. `Create(...)` makes an Account of a Customer; `CreateForFund(tenantId, managedFundId, name, currency, depositReference)` makes a fund account, `Custodial` and `Brokerage`; `IsFundAccount` ([features/managed-funds.md](features/managed-funds.md) R10, R11; accepted and landed 2026-12-25). No second adviser FK.
- `Type`, `Currency` and `CustodyMode` are set on create and immutable.
- Create may select Bank / Cash / Brokerage / Other only.
- `Status` is the machine. `IsActive` is derived (`Open` → 1, `Closed` → 0), persisted computed.
- HTTP close / reopen. No physical delete. Close requires cash `SUM = 0` and no `Holdings` rows ([features/holdings.md](features/holdings.md)).
- Disable Customer rejects while any account of that Customer is active.
- An Account has `ReinvestDividends`, with who changed it and when ([features/dividends.md](features/dividends.md)).

Invariants of a Custodial account ([features/custody-modes.md](features/custody-modes.md)):

- It is a `Brokerage` account: `Create` refuses `Custodial` with any other type. An External account may have any openable type.
- It has a `DepositReference`, and an External account has none: `Create` takes an optional `DepositReference` and refuses a Custodial account without one or an External account with one. The reference never changes. Uniqueness on the platform is held by Application and a unique index. A Custodial account is opened only in a currency with an active client money account at the time of open; Application holds that check, and reopen does not repeat it ([features/client-money-accounts.md](features/client-money-accounts.md)). For a fund account the check reads the active fund bank account of its fund in the currency (§8.49).
- An Active `AccountPortfolioAssignment` is on a Custodial account (held by Application).
- An Account of a Customer is closed only by an `AccountClosure` (§8.13); the plain close is refused for it in Application. A fund account has no account closure: `Close()` on it is the plain close, once it has no cash, no holding, no live order and no `Pending` entitlement ([features/managed-funds.md](features/managed-funds.md) R14). While a closure is `InProgress` the Account is **closing**: it stays Open but accepts no hand write and no portfolio assignment, and deposit matching sends its receipts to suspense ([features/account-closure.md](features/account-closure.md)).
- It has `InterestAccruedThrough` (`DateOnly?`): the last UTC day its daily accrual was worked out for. `MarkInterestAccrued(through)` only moves it forward and is refused on an External account. Only Open Custodial accounts that are not closing are accrued (§8.14, [features/interest-run.md](features/interest-run.md)).
- It has `ValuedThrough` (`DateOnly?`): the last UTC day a stored valuation exists for, on either custody mode. `MarkValued(day, closedThrough)` moves it to the day after it (or sets the first day) and nothing else; on an External account it is refused for a day after `closedThrough` or with no close date (§8.23, [features/valuation-run.md](features/valuation-run.md), [features/closed-day-valuations.md](features/closed-day-valuations.md) R6).
- It has `AdvisoryFeeAccruedThrough` (`DateOnly?`): the last UTC day its advisory fee accrual was worked out for. `MarkAdvisoryFeeAccrued(through)` only moves it forward, is refused on an External account and is never after `ValuedThrough`. Only Open Custodial accounts that are not closing are accrued (§8.29, [features/advisory-fee-accrual.md](features/advisory-fee-accrual.md)).
- With a live order, an unsettled fill or an open in-kind transfer it is not closed, and with a live order or an open in-kind transfer it gets no portfolio assignment ([features/orders.md](features/orders.md) R47, R49; [features/in-kind-transfers.md](features/in-kind-transfers.md) R24).

Figures of a Custodial account. None is stored on the Account; Application works them out under the Account lock (`AccountCash`) with the Domain statics named below. An External account has no reservation: its available and withdrawable cash are its cash `SUM`.

| Figure | Is | Used for |
| --- | --- | --- |
| Reserved cash | The amounts of its open withdrawals, plus for each live buy order the most that what is left of it can still cost | — |
| Available cash | Cash `SUM` minus reserved cash minus the unpaid advisory fee (`AvailableCash`); may be below 0 | Every write a person starts that lowers cash keeps it `≥ 0`, except a payout, which releases its own reservation; a write that does not lower cash is never refused for it; a fill that lowers cash, a broken sell and a recall check reserved cash alone, and the first two count of what a fund owes only what is being paid ([features/orders.md](features/orders.md) R36; [features/withdrawals.md](features/withdrawals.md) R36, [features/advisory-fee-collection.md](features/advisory-fee-collection.md) R16–R18). `AvailableCash.Collectable` is what the advisory fee run may take |
| Unsettled cash | The net cash of posted sell fills that are not settled | — |
| Withdrawable cash | Available cash minus unsettled cash, never below 0 (`AvailableCash.Withdrawable`) | What a withdrawal, a transfer out or a conversion out may take ([features/orders.md](features/orders.md) R39–R46) |
| Reserved quantity (per holding) | The open quantity of its live sell orders, plus its open in-kind transfers `Out` | — |
| Available quantity | Quantity minus reserved quantity (`AvailableQuantity`) | A sell order and an adjustment that lowers the holding keep it `≥ 0` ([features/orders.md](features/orders.md) R13, R40) |
| Unsettled quantity | The quantity of posted buy fills not settled and not broken | — |
| Transferable quantity | Available quantity minus unsettled quantity, never below 0 (`TransferableQuantity`) | What an in-kind transfer out may take ([features/in-kind-transfers.md](features/in-kind-transfers.md) R43–R45) |

A fund account is a Custodial account in every invariant above but the closure. It is never accrued by the interest run or the advisory fee run, and it gets no portfolio assignment: Application leaves it out of each (§8.49, [features/managed-funds.md](features/managed-funds.md) R31, R35).

Field rules: [features/accounts.md](features/accounts.md), [features/account-custody-mode.md](features/account-custody-mode.md), [features/custody-modes.md](features/custody-modes.md), [features/managed-funds.md](features/managed-funds.md).

### 8.6 Transaction (accepted — posting slice; landed)

| Type | Kind | Notes |
| --- | --- | --- |
| `Transaction` | Aggregate | Business-event header in a tenant. Has no Account and no Customer; it belongs to its leg accounts. Not a capture row that later copies into a journal. Has no status. A hand entry on an External account is posted from the position of its holding at its own place, which Application passes to `PostSell`, `PostStockOut` and `PostSplit` ([features/backdated-entries.md](features/backdated-entries.md) R13, R14). |
| `TransactionCashLeg` | Entity | Cash accounting line on one Account (`AccountId`). Has a role (`CashLegRole`). At most one `Principal` leg per `(Transaction, Account)`. Absent on `OpeningHoldings`, `StockIn`, `StockOut`, `Split`, `Bonus`, and `Scrip`. |
| `TransactionSecurityLeg` | Entity | Security accounting line on one Account (`AccountId`). Exactly one on `Buy`, `Sell`, `StockIn`, `StockOut`, `Split`, `Bonus`, and `Scrip`; at most one on an `Adjustment`; one on a `Dividend` with a reinvestment. Quantity is signed. Its cost has an internal setter called only by `Transaction.RestateReleasedCost` ([features/ledger-replay.md](features/ledger-replay.md)). |
| `TransactionType` | Enum | `TransferIn` (0), `TransferOut` (1), `Interest` (2), `CloseOut` (3), `Opening` (4), `Reversal` (5), `Dividend` (6), `Buy` (7), `Sell` (8), `OpeningHoldings` (9), `StockIn` (10), `StockOut` (11), `Split` (12), `Bonus` (13), `Scrip` (14), `InternalTransfer` (15), `FxConversion` (16), `Adjustment` (17), `Fee` (18, a standalone fee: one `Fee` cash leg; [features/advisory-fee-collection.md](features/advisory-fee-collection.md)). With dealing: `UnitIssue` (19) and `UnitCancellation` (20), each with one security leg of a unit Instrument and at most one `Principal` cash leg ([features/fund-dealing.md](features/fund-dealing.md); accepted 2026-12-26, landed 2026-12-26). `UnitCompensation` (21), one `Principal` cash leg and no security leg ([features/fund-pricing-errors.md](features/fund-pricing-errors.md) R28; accepted 2026-12-27, landed 2026-12-27). |
| `CashLegRole` | Enum | `Principal` (0); `Fee` (1), a trade fee on `Buy` / `Sell`, with one fee detail ([features/trade-fees.md](features/trade-fees.md)); `Tax` (2), withholding tax on an interest posting or a `Dividend`, always negative, with one tax detail; `Reinvestment` (3), the reinvested part of a `Dividend` ([features/dividends.md](features/dividends.md)). |
| `FeeKind` / `TaxKind` | Enums | Fee kinds: `Brokerage` (0), `Advisory` (1; its fee detail names an advisory fee charge and no schedule, §8.29). Tax kinds: `Rwt` (0), `Nrwt` (1), `ForeignWithholding` (2). `Management` (2) and `FundExpense` (3) are on a `Fee` Transaction of a fund account ([features/fund-charges.md](features/fund-charges.md); accepted 2026-12-26, landed 2026-12-26). |
| `TransactionSource` | Value object | Who wrote the Transaction: a `TransactionSourceKind` and an optional PublicId. Every factory and `Reverse` take it as a required parameter; it never changes. A Reversal has the source passed to `Reverse`, not the original's ([features/transaction-source.md](features/transaction-source.md)). |
| `TransactionSourceKind` | Enum | The "Sources" table below. |
| `AppliedFxRate` | Value object | Base ≠ quote currency, rate `> 0`, as-of date, source. Input to `Transaction.PostFxConversion` and, as the rate of a trade across currencies, to `PostBuy` / `PostSell`. |
| `CustodyRules` | Static | The manual entry matrix: what a person may enter or reverse on an Account of each custody mode. Application calls it; the factories and `Reverse` do not. The matrix itself is [features/custody-modes.md](features/custody-modes.md) §4.2. |
| `TransactionPosted` / `TransactionReversed` | Event | Side effects only. Must not write the books. |

Details. Each is immutable, a child of the `Transaction` unless the row says otherwise, and copied by `Reverse` to the Reversal (a leg's detail to the matching leg):

| Detail | On | Holds |
| --- | --- | --- |
| `TransactionFxDetail` | 0..1 per Transaction. Exactly one on `FxConversion`; on a trade or a `Dividend` across currencies | Base and quote currency, rate (quote per 1 base), as-of date, source ([features/fx-conversions.md](features/fx-conversions.md)) |
| `TransactionFeeDetail` | Child of a `Fee` cash leg. Exactly one per `Fee` leg, at most one per `(Transaction, kind)` | Kind, schedule (none for an entered fee), basis amount, fee, currency; for the two kinds of a fund charge also the fund charge payment, with no schedule ([features/fund-charges.md](features/fund-charges.md); accepted 2026-12-26, landed 2026-12-26) |
| `TransactionTaxDetail` | Child of a `Tax` cash leg. Exactly one per `Tax` leg, at most one per `(Transaction, kind)`. A cash leg has one if and only if its role is `Tax` | Tax kind, rate percent, basis amount (the gross), tax amount, currency ([features/interest-run.md](features/interest-run.md)) |
| `TransactionInterestDetail` | Exactly one on an interest posting | First and last day, number of days, accrued amount (8 decimals), gross |
| `TransactionAdjustmentDetail` | Exactly one on an `Adjustment`. `Reverse` refuses an `Adjustment`, so no new Reversal carries one | `AdjustmentReason`: `EntryError`, `CorporateAction`, `ReconciliationBreak`, `Other` ([features/adjustments.md](features/adjustments.md)) |
| `TransactionBankReceiptDetail` | Exactly one on a deposit (a `TransferIn` with source `BankFeed`) | Value date, reference text, payer name, masked payer account ([features/deposit-matching.md](features/deposit-matching.md)) |
| `TransactionPaymentDetail` | Exactly one on a payout (a `TransferOut` with source `Payment`) | Value date, reference sent, payee name, masked payee account ([features/withdrawals.md](features/withdrawals.md)) |
| `TransactionCorporateActionDetail` | Exactly one on an entitlement posting | Kind, ratio, ex-date, record date, payment date, quantity before and after ([features/corporate-actions.md](features/corporate-actions.md)) |
| `TransactionExecutionDetail` | Required with source `OrderFill`, refused with any other | The fill's PublicId, price, trade date, settlement date, broker reference ([features/orders.md](features/orders.md)) |
| `TransactionMigrationDetail` | Exactly one on a migrated `Opening` or `OpeningHoldings` | As-of date, previous provider ([features/migration-batches.md](features/migration-batches.md)) |
| `TransactionInKindTransferDetail` | Exactly one on the `StockIn` / `StockOut` of an in-kind transfer | Transfer PublicId, counterparty name, masked counterparty account, `changesBeneficialOwner`, `acquiredOn`, settlement date, custodian reference ([features/in-kind-transfers.md](features/in-kind-transfers.md) R38) |
| `TransactionDividendDetail` | Exactly one on a `Dividend` | Instrument, entitled quantity, amount per share and currency, tax source, imputation credit, the dates, the reinvested quantity and price ([features/dividends.md](features/dividends.md)). The amount per share and the ex-date are optional on a hand-entered dividend ([features/external-income.md](features/external-income.md)) |
| `TransactionUnitDealingDetail` | Exactly one on a `UnitIssue` or a `UnitCancellation` | The managed fund, the pricing day, the unit price and the units ([features/fund-dealing.md](features/fund-dealing.md); accepted 2026-12-26, landed 2026-12-26) |

Invariants:

- `TenantId` required on the header; `AccountId` required on every leg. Every leg and the FX detail carry the header's `TenantId` ([fixes/tenant-composite-keys.md](fixes/tenant-composite-keys.md)). Every leg account is in the header's tenant. At least one leg. Write = posted. No `Created` / draft status.
- `InternalTransfer` and `FxConversion` have legs on two Accounts; every other type builds all its legs on one Account. A Reversal builds one opposite leg per original leg, on that leg's Account, and is all-or-nothing across leg accounts ([features/leg-accounts.md](features/leg-accounts.md)).
- Every leg account of a Transaction has the same custody mode. `PostInternalTransfer` and `PostFxConversion` take both Accounts' custody modes and refuse different ones; `Reverse` copies each leg's Account.
- Cash `SUM` of the cash legs on an Account is its cash balance. Not stored on `Account`. After insert, `SUM ≥ 0`.
- Posted header and legs are not `UPDATE`d / `DELETE`d, **except** a single write of `ReversedByTransactionId` on the original when a Reversal is created, and the cost of a releasing leg ([ADR 0022](adr/0022-derived-cost-restated-in-place.md)). After that write the original is immutable again. Economic legs are never updated, except that cost. `RestateReleasedCost(accountId, instrumentId, cost)` is the one member that changes a posted leg: it sets the cost of the security leg of a `Sell` or a `StockOut` that is not reversed, to a cost `≤ 0` with at most 4 places that differs from the stored one, and only a ledger replay calls it ([features/ledger-replay.md](features/ledger-replay.md) R3–R5). Reversal is a new row with the opposite cash amount and the opposite security quantity and cost. The Reversal stores `OriginalTransactionId`; the original stores `ReversedByTransactionId`.
- A Transaction with a security leg can be reversed whatever was posted after it. The reverse check decides: `HoldingReverse.Check` (§8.25) says whether the walk of each of its holdings without the pair has a fault and whether a later `Split`, `Bonus` or `Scrip` counted it, and Application refuses the reverse otherwise. `Reverse` takes no fact about later activity; it keeps the tests of the cash and the quantity of now. The rule that only the latest security activity is reversed was replaced on 2026-11-29 ([features/reverse-in-any-order.md](features/reverse-in-any-order.md)).
- `Reverse` refuses an `Adjustment`, whatever its source ([features/adjustment-review.md](features/adjustment-review.md)).
- The factories keep their `bookedAt` parameter and do not read the custody mode: the server-set booking time of a Custodial account, and where a number comes from (External: the caller; Custodial: the server or the outside party), are Application rules.
- Closed account rejects new transactions. `Account.Close()` does not write cash.

What each type builds:

- Cash `Opening`: at most one per account; only while no other transaction exists; `amount > 0`.
- `Buy` security cost is `quantity × price` in the quote currency. Cash is that cost times FX, negative, in the account currency. With a trade fee, cost is `quantity × price + fee`, and a separate negative `Fee` leg carries the fee times FX ([features/trade-fees.md](features/trade-fees.md) R14–R16).
- `Sell` and `StockOut` store the released average cost on the security leg (`Round(oldCost × qty / oldQty, 4, AwayFromZero)`; the full quantity releases the whole cost), from `AverageCost.Release` with 4 places (§8.25). `Sell` cash is `quantity × price × FX`, positive; a trade fee is a separate negative `Fee` leg and does not change the release. `StockOut` has no cash leg.
- `PostBuy` / `PostSell` take an optional entered fee (quote currency, `≥ 0`) in place of a schedule, never both; its fee detail has no schedule. They take an optional `AppliedFxRate`, stored as the trade's FX detail; its base is the price currency, its quote the Account currency and its rate the one the cash legs used. `PostFxConversionWithAmounts` builds an `FxConversion` from both amounts: legs equal to them, rate `Round(buy ÷ sell, 8, AwayFromZero)`, FX detail source `Caller` ([features/external-caller-numbers.md](features/external-caller-numbers.md)).
- `PostEnteredDividend` builds a hand-entered `Dividend` on an External account from the caller's numbers in the Instrument's quote currency: each amount converted with the caller's `fxRate` as `Round(amount × fxRate, dp, AwayFromZero)` when the quote currency differs from the Account's (an FX detail with source `Caller`); one `Principal` leg of the gross; one `Tax` leg per `EnteredTax` with its tax detail (basis the gross, plus the imputation credit for `Rwt`); a tax that converts to 0 books no leg; a dividend detail with an optional amount per share and ex-date; no security leg. `PostEnteredInterest` builds an `Interest` with one `Principal` leg of the gross (`> 0`) and one `Tax` leg per `EnteredTax`. Both take only source `Manual`, refuse taxes above the gross, and refuse `Rwt` with `Nrwt` and a kind twice (`EnteredTaxes`) ([features/external-income.md](features/external-income.md))
- `StockIn` stores the client cost and has no cash leg.
- `Split`, `Bonus`, and `Scrip` store the signed quantity delta and cost `0`. Holding total cost is unchanged. They do not call average-cost release and they do not create a holding.
- `PostInternalTransfer` builds exactly two cash legs, `−amount` on the from Account and `+amount` on the to Account: different Accounts, same currency, positive amount, sum zero, from balance not negative ([features/internal-transfers.md](features/internal-transfers.md)).
- `PostFxConversion` takes an `AppliedFxRate` and the side the caller fixed (`Money` in the sell or buy currency), computes the other side with `Round(…, decimalPlaces, AwayFromZero)`, and builds two cash legs (`−sell` on the from Account, `+buy` on the to Account) and one FX detail. Different Accounts, different currencies, rate pair equal to the Account currencies, computed amount not 0, from balance not negative. The Domain does not read `Currencies`; Application passes the decimal places ([features/fx-conversions.md](features/fx-conversions.md)).
- `PostAdjustment` builds an `Adjustment` on one Account: at most one `Principal` cash leg and at most one security leg, at least one of them, a required memo and an adjustment detail. The security leg stores the signed quantity and cost changes as given (no price, no release). Cash `SUM ≥ 0`; the holding after it has quantity `≥ 0`, cost `≥ 0`, and no cost on a zero quantity. The factory does not read the custody mode; Application holds the Custodial-only rule and the `transactions.adjust` permission ([features/adjustments.md](features/adjustments.md)).

Sources. A person's entry has source `Manual`. Every other kind is written by the platform through the factory named here, outside the manual entry matrix, and on a Custodial account is not reversed by hand: the flow undoes its own write through `Reverse` with its own source.

| `TransactionSourceKind` | Id | Factory | Builds |
| --- | --- | --- | --- |
| `Manual` (0) | none | The factory of the type; `PostEnteredDividend`, `PostEnteredInterest` | What a person enters; a hand-entered `Dividend` or `Interest` with tax on an External account ([features/external-income.md](features/external-income.md)) |
| `Seed` (1) | none | The factory of the type | The test seed's history |
| `Rebalance` (2) | The rebalance handle | None. Kept for reading rows written before rebalances went through orders ([features/rebalances.md](features/rebalances.md) R26) | — |
| `BankFeed` (3) | The statement line | `PostBankDeposit` | A deposit: one `Principal` `TransferIn` cash leg, `amount > 0`, a bank receipt detail. Undone by an undo match ([features/deposit-matching.md](features/deposit-matching.md)) |
| `Payment` (4) | The withdrawal | `PostPayout` | A payout: one `Principal` `TransferOut` cash leg, the amount given positive and posted negative, a payment detail. Undone by a returned payout ([features/withdrawals.md](features/withdrawals.md)) |
| `AccountClosure` (5) | The account closure | `PostRemainderWriteOff` | One `Principal` `CloseOut` cash leg of minus the cash `SUM`, where `0 < SUM <` one minor unit ([features/account-closure.md](features/account-closure.md)) |
| `InterestRun` (6) | The interest run | `PostInterest` | One `Principal` `Interest` cash leg of `+gross` (the accrued amount rounded to the minor unit, above 0), a `Tax` cash leg of `−tax` with its tax detail when the withholding tax is above 0, and an interest detail ([features/interest-run.md](features/interest-run.md)) |
| `CorporateAction` (7) | The corporate action | `PostCorporateAction` | An entitlement posting: type `Split` (split or consolidation) or `Bonus`, one security leg of `quantityAfter − quantityBefore` with cost `0` in the quote currency, no cash leg, a corporate action detail. Refuses a `quantityAfter` that is 0 or equal to `quantityBefore` ([features/corporate-actions.md](features/corporate-actions.md)) |
| `CorporateAction` (7) | The corporate action | `PostDividend` | A `Dividend`: one `Principal` leg of the gross; `Tax` legs of kind `ForeignWithholding`, `Rwt` or `Nrwt`, each with its tax detail; with a reinvestment one `Reinvestment` leg and one security leg whose cost equals it; a dividend detail. The legs add up to the net less the reinvested amount, never below 0 ([features/dividends.md](features/dividends.md)) |
| `OrderFill` (8) | The order | `PostBuy` / `PostSell` | A fill, at the broker's price, with the fee of its order and an execution detail. The legs and the cost rules are those of any `Buy` / `Sell`. A rebalance trade is such a fill ([features/orders.md](features/orders.md)) |
| `Migration` (9) | The migration batch | `PostMigratedCash` / `PostMigratedHoldings` | An `Opening` with one `Principal` cash leg of `+amount` (`> 0`); an `OpeningHoldings` with the legs of `PostOpeningHoldings`. Memo `Opening balance`, a migration detail ([features/migration-batches.md](features/migration-batches.md)) |
| `InKindTransfer` (10) | The in-kind transfer | `PostTransferIn` / `PostTransferOut` | A `StockIn` with one security leg of `+quantity` and the transfer's cost; a `StockOut` with one leg of `−quantity` at the holding's average cost. An in-kind transfer detail ([features/in-kind-transfers.md](features/in-kind-transfers.md) R37, R41) |
| `AdjustmentRequest` (11) | The adjustment request | `PostAdjustment` | An `Adjustment`, only from the approval of a request ([features/adjustment-review.md](features/adjustment-review.md)) |
| `AdvisoryFeeRun` (12) | The advisory fee run | `PostAdvisoryFee` | A `Fee`: one `Fee` cash leg of `−amount` with a fee detail of kind `Advisory` naming the charge; not hand-reversible ([features/advisory-fee-collection.md](features/advisory-fee-collection.md) R10–R12) |
| `DealingInstruction` (13) | The dealing instruction | `PostUnitIssue` / `PostUnitCancellation` | A `UnitIssue`: a `Principal` cash leg of `−amount` and a security leg of `+units` whose cost is the amount. A `UnitCancellation`: a security leg of `−units` with the released average cost and a `Principal` cash leg of `+amount`, left out when it is 0. Each with a unit dealing detail. `Reverse` refuses both ([features/fund-dealing.md](features/fund-dealing.md); accepted 2026-12-26, landed 2026-12-26) |
| `DealingSettlement` (14) | The dealing settlement | `PostDealingReceipt` / `PostDealingPayment` | The entry of the fund account: a `TransferIn` with a bank receipt detail, or a `TransferOut` with a payment detail, undone by a returned payment ([features/fund-dealing.md](features/fund-dealing.md); accepted 2026-12-26, landed 2026-12-26) |
| `FundChargePayment` (15) | The fund charge payment | `PostFundCharge` | A `Fee` on the fund account in the base currency: one `Fee` cash leg of minus the amount, with a fee detail of kind `Management` or `FundExpense` and a payment detail; undone by a returned payment ([features/fund-charges.md](features/fund-charges.md); accepted 2026-12-26, landed 2026-12-26) |
| `PricingErrorCompensation` (16) | The compensation line | `PostUnitIssue` / `PostUnitCompensation` | A `UnitIssue` with one security leg at a cost of 0 and no cash leg, with a unit dealing detail; or a `UnitCompensation`. Memo `Pricing error compensation` ([features/fund-pricing-errors.md](features/fund-pricing-errors.md) R27, R28, R30; accepted 2026-12-27, landed 2026-12-27) |
| `PricingErrorPayment` (17) | The pricing error | `PostPricingErrorPayment` | The `TransferIn` of the firm's payment on the fund account, with a bank receipt detail ([features/fund-pricing-errors.md](features/fund-pricing-errors.md) R33; accepted 2026-12-27, landed 2026-12-27) |
| `FundTax` (18) | The unit holder tax line | `PostUnitIssue` / `PostUnitCancellation` | A `UnitIssue` at a cost of 0 or a `UnitCancellation`, each with one security leg and no cash leg, with a unit dealing detail ([features/fund-tax.md](features/fund-tax.md) R23; accepted 2026-12-28, landed 2026-12-28) |
| `FundTaxPayment` (19) | The fund tax payment | `PostFundTaxPayment` | The entry of the fund account for a payment to Inland Revenue, a `TransferOut` with a payment detail, or for a refund by it, a `TransferIn` with a bank receipt detail ([features/fund-tax.md](features/fund-tax.md) R29; accepted 2026-12-28, landed 2026-12-28) |

Every factory other than `PostInterest`, `PostDividend`, `PostEnteredInterest`, `PostEnteredDividend` and `Reverse` refuses a `Tax` leg.

On a fund account (accepted and landed 2026-12-25; [features/managed-funds.md](features/managed-funds.md) R20, R23, R26, R29): `PostBankInterest` posts the bank's interest of a fund bank account, source `BankFeed`: one `Principal` `Interest` cash leg of the line's amount, a bank receipt detail, no interest detail and no `Tax` leg. `PostDividend` takes "no New Zealand tax" for a fund account: the gross and the `ForeignWithholding` leg, and no `Rwt` or `Nrwt` leg. The leg accounts of one Transaction are in one custody pool, or are all External. `CustodyRules` holds the owner rule of a conversion (two accounts of one owner) and of a transfer (no fund account) beside the custody mode rule; the manual entry matrix does not change (§8.49).

Field rules: [features/posting.md](features/posting.md), [features/holdings.md](features/holdings.md), [features/buy-sell.md](features/buy-sell.md), [features/split.md](features/split.md), [features/leg-accounts.md](features/leg-accounts.md), and the specs named above.

### 8.7 Trade fee schedule (accepted — trade-fees slice)

| Type | Kind | Notes |
| --- | --- | --- |
| `TradeFeeSchedule` | Aggregate | Tenant, quote currency (immutable), effective-from date, minimum, optional cap, `FeeBands`. `FeeFor(gross, decimalPlaces)` computes the fee. Only a pending row (effective-from after the cut-off date) may be updated or deleted. |
| `FeeBands` | Value object | Marginal `(from, ratePercent)` steps; first `from` is 0, ascending. Reused by later fee kinds. |

Invariant: no schedule write changes which row applies to a posted `Buy` / `Sell`, or that row's values. Field rules: [features/trade-fees.md](features/trade-fees.md).

### 8.8 Client money account (accepted — client-money-accounts slice)

| Type | Kind | Notes |
| --- | --- | --- |
| `ClientMoneyAccount` | Aggregate | Tenant, currency, bank name, account name, account number, and `BankConnection`, the name of a configured bank connection ([features/deposit-matching.md](features/deposit-matching.md)); all immutable. `IsActive`. `Create`, `Disable`, `Enable` (idempotent). No event. |
| `DepositReference` | Value object | Nine characters from `0123456789ABCDEFGHJKMNPQRSTVWXYZ`, first a letter, last a Luhn mod 32 check symbol. `Generate`, `TryParse`, `IsValid`. |

Invariants: at most one active client money account per (Tenant, currency), and an account number is active on at most one row on the platform. Both span rows, so Application holds them, with filtered unique indexes as the backstop; the aggregate does not. Field rules: [features/client-money-accounts.md](features/client-money-accounts.md).

Custody pool (accepted and landed 2026-12-25; [features/managed-funds.md](features/managed-funds.md) R16, R17, R19): `ClientMoneyAccount` gains `ManagedFundId` (`int?`), set when the row is created and never changed. A row with no fund is a client money account and belongs to the Customers' pool. A row with a fund is a **fund bank account** of that managed fund; it is not a client money account, and no rule or route for client money accounts reads it. "At most one active per (Tenant, currency)" counts the rows with no fund; a managed fund has at most one active fund bank account per currency. The account number is unique among the active rows of both kinds. The bank account of a Custodial account is the active bank account of its custody pool in the Account's currency (§8.49).

### 8.9 Bank statement line (accepted — deposit-matching slice)

| Type | Kind | Notes |
| --- | --- | --- |
| `BankStatementLine` | Aggregate | One line of a client money account's statement, stored once per (connection, outside id). Tenant, client money account, kind, value date, direction, amount, currency, payer, masked payer account, reference text, end-to-end id, the outside id it returns (all immutable, from the port); status, unmatched reason, the current match, the last action. No event. |
| `BankStatementLineStatus` | Enum | `Received`, `Matched`, `Unmatched`, `Ignored`, `ReturnRequested`, `ReturnSent`, `Returned` |
| `StatementLineKind` | Enum | `Transfer` (0), `Interest` (1) |
| `StatementLineMatchMethod` | Enum | `Reference` (0), `Manual` (1), `Payment` (2), `PaymentReturn` (3), `Recall` (4), `Settlement` (5), `Migration` (6), `Dividend` (7); `Interest` (8; accepted and landed 2026-12-25, [features/managed-funds.md](features/managed-funds.md) R23) `DealingSettlement` (9) ([features/fund-dealing.md](features/fund-dealing.md); accepted 2026-12-26, landed 2026-12-26) `FundCharge` (10) ([features/fund-charges.md](features/fund-charges.md); accepted 2026-12-26, landed 2026-12-26) `PricingErrorPayment` (11) ([features/fund-pricing-errors.md](features/fund-pricing-errors.md) R33; accepted 2026-12-27, landed 2026-12-27) `FundTaxPayment` (12) ([features/fund-tax.md](features/fund-tax.md) R29; accepted 2026-12-28, landed 2026-12-28) |
| `UnmatchedReason` | Enum | `NoReference` (0), `UnknownReference` (1), `SeveralReferences` (2), `CurrencyMismatch` (3), `AccountClosed` (4), `CustomerDisabled` (5), `AmountPrecision` (6), `PaymentMismatch` (7), `UnknownPayment` (8), `UnknownReturn` (9), `RecallNotCovered` (10), `ReturnRejected` (11), `AccountClosing` (12), `SettlementMismatch` (13), `DividendMismatch` (14), `CustomerRestricted` (15); `NoFundAccount` (16; accepted and landed 2026-12-25, [features/managed-funds.md](features/managed-funds.md) R23) `FundHasUnit` (17) ([features/fund-dealing.md](features/fund-dealing.md); accepted 2026-12-26, landed 2026-12-26) |
| `BankFeedCursor` | Entity | Per client money account: the opaque cursor and the feed status (last success, last failure and its kind); the statement balance the bank sent with the last stored page, its time, and the opening balance, set once by the first page with a balance (`StorePage`). A page without a balance clears the balance and keeps the opening ([features/bank-reconciliation.md](features/bank-reconciliation.md)). |
| `DepositReferenceScanner` | Domain service | Deposit reference candidates in a free-text reference (tokens and the whole text, Crockford mapping, check symbol). |

What a `Matched` line is matched to, and the methods that do it:

| Match method | The line has | Platform method | By hand | Spec |
| --- | --- | --- | --- | --- |
| `Reference`, `Manual` | An Account and its deposit | `MarkMatched` | `MatchByHand`; `Unmatch` undoes it | [features/deposit-matching.md](features/deposit-matching.md) |
| `Payment` | An Account, the payout and the withdrawal; or, on the debit of a receipt return, the line it returns | `MarkPayout`; `MarkReturnPaid` | — | [features/withdrawals.md](features/withdrawals.md), [features/bank-returns.md](features/bank-returns.md) |
| `PaymentReturn` | The line it returns, with an Account, a Transaction and the withdrawal, or with a trade settlement | `MarkPaymentReturn`; `MarkSettlementReturn` | — | [features/withdrawals.md](features/withdrawals.md), [features/trade-settlement.md](features/trade-settlement.md) |
| `Recall` | The receipt it recalls, with an Account and a Transaction when that receipt had been credited | `MarkRecall` | — | [features/bank-returns.md](features/bank-returns.md) |
| `Settlement` | A trade settlement | `MarkSettlement` | — | [features/trade-settlement.md](features/trade-settlement.md) |
| `Migration` | A migration batch | — | `MatchToMigrationBatch`; `Unmatch` and the recall of a funding line clear it | [features/migration-batches.md](features/migration-batches.md) |
| `Dividend` | A dividend, as its receipt | `MarkDividendReceipt` | `MatchToDividend` | [features/dividends.md](features/dividends.md) |
| `DealingSettlement` | A dealing settlement; its returned payment has the method `PaymentReturn` | `MarkDealingSettlement`; `MarkDealingSettlementReturn` | — | [features/fund-dealing.md](features/fund-dealing.md) (accepted 2026-12-26, landed 2026-12-26) |
| `FundCharge` | A fund charge payment, with the fund account and its `Fee` Transaction; its returned payment has the method `PaymentReturn` | `MarkFundCharge`; `MarkFundChargeReturn` | — | [features/fund-charges.md](features/fund-charges.md) (accepted 2026-12-26, landed 2026-12-26) |
| `PricingErrorPayment` | A pricing error, whose `TransferIn` is on the error | `MarkPricingErrorPayment` | — | [features/fund-pricing-errors.md](features/fund-pricing-errors.md) (accepted 2026-12-27, landed 2026-12-27) |
| `FundTaxPayment` | An Account and a Transaction, and the fund tax payment | `MatchToFundTax` | — | [features/fund-tax.md](features/fund-tax.md) (accepted 2026-12-28, landed 2026-12-28) |

Other methods: `MarkUnmatched`, `MarkPaymentMismatch`, `MarkDividendMismatch` and `MarkUnknown` leave a line `Unmatched` with its reason. `Ignore`, `Reopen` and `RequestReturn` are the TenantAdmin's. `MarkReturnSent`, `MarkReturnRejected` and `MarkReturned` follow a receipt return. `SetAsideAsBankInterest(at)` moves a `Received` credit line of kind `Interest` to `Ignored` with the note `Bank interest` and no person; `Reopen` works on it as on any ignored line ([features/interest-run.md](features/interest-run.md)).

Invariants:

- A `Matched` line has exactly one of the rows of the table above; no other status has a match. A `Returned` line has no match and never changes again.
- The fields from the port never change.
- A debit line accepts `Ignore` (from `Unmatched`) and `Reopen` (from `Ignored`) and refuses the other hand methods. `Reopen` from `ReturnRequested` is refused once the return payment was attempted.
- Uniqueness on (connection, outside id) spans rows, so Application holds it with a unique index as the backstop.
- `AccountClosing`: the reference names an Account with a closure `InProgress`; a returned payout of such an Account gets it too ([features/account-closure.md](features/account-closure.md)).

Field rules: [features/deposit-matching.md](features/deposit-matching.md) and the specs in the table.

### 8.10 Nominated bank account (accepted — withdrawals slice)

| Type | Kind | Notes |
| --- | --- | --- |
| `NominatedBankAccount` | Aggregate | A Customer's own bank account that withdrawals may be paid to: Customer, currency, bank name, account name, full account number (all immutable); status (`Pending`, `Verified`, `Rejected`, `Removed`); who added it, who reviewed it (with a note) and who removed it (with a note). `Add`, `Verify`, `Reject`, `Remove`. |
| `NominatedBankAccountStatus` | Enum | `Pending`, `Verified`, `Rejected`, `Removed` |

Invariants: the details never change; a correction is a new row. Verify and reject only from `Pending`, by someone other than the person who added it. Remove from `Pending` or `Verified`. `Rejected` and `Removed` are final. At most one `Pending` or `Verified` row per (Customer, account number key, currency) spans rows, so Application holds it with a filtered unique index as the backstop. Field rules: [features/withdrawals.md](features/withdrawals.md).

### 8.11 Withdrawal and outgoing payment (accepted — withdrawals slice)

| Type | Kind | Notes |
| --- | --- | --- |
| `Withdrawal` | Aggregate | An instruction to pay cash from a Custodial account to a verified nominated bank account of the same Customer (roadmap D3: an instruction is its own aggregate, not a Transaction). Account, nominated bank account, amount, currency, reference, memo, status (`Requested`, `Approved`, `Sent`, `Paid`, `Rejected`, `Cancelled`, `Failed`, `Returned`), requester, decision (`Approved`, `Rejected`, `Cancelled`, by, at, note), payout and return Transactions, failure and return reasons. Open while `Requested`, `Approved` or `Sent`. |
| `OutgoingPayment` | Aggregate | One payment the platform asks a bank to make from a client money account: kind, connection, instruction PublicId, amount, reference, status (`Pending`, `Accepted`, `Rejected`, `Cancelled`, `Paid`, `Returned`), attempts, last attempt and failure, the bank's payment id, reject reason. Exactly one of a withdrawal, a returned statement line and a trade settlement is set, by kind. |
| `OutgoingPaymentKind` | Enum | `Withdrawal` (0): the instruction PublicId is the withdrawal's. `ReceiptReturn` (1): `ForReceiptReturn(line, clientMoneyAccount)`, its own PublicId as instruction id, the line's amount and currency, no reference and no payee ([features/bank-returns.md](features/bank-returns.md)). `TradeSettlement` (2): `ForTradeSettlement(settlement, payee, reference?)`, its own PublicId as instruction id ([features/trade-settlement.md](features/trade-settlement.md)). `DealingSettlement` (3): `ForDealingSettlement(settlement, payer, payee)`, its own PublicId as instruction id and the settlement's reference ([features/fund-dealing.md](features/fund-dealing.md); accepted 2026-12-26, landed 2026-12-26) `FundCharge` (4): `ForFundCharge(payment, payingAccount, payee)`, its own PublicId as instruction id and the payment's reference ([features/fund-charges.md](features/fund-charges.md); accepted 2026-12-26, landed 2026-12-26) |
| `PaymentRejectReason` | Enum | `InvalidAccount`, `AccountClosed`, `InsufficientFunds`, `Refused`, `UnknownLine` |

Invariants: a withdrawal is approved or rejected by someone other than its requester. It is cancelled only while `Requested`, or `Approved` with an outgoing payment that has no send attempt. A withdrawal has at most one payout and at most one return Reversal. An outgoing payment is unique on its instruction PublicId (a unique index). A statement line has at most one open (`Pending` or `Accepted`) return payment, and a trade settlement at most one open payment, each held by a filtered unique index. No domain event. Field rules: [features/withdrawals.md](features/withdrawals.md).

### 8.12 Bank reconciliation (accepted — bank-reconciliation slice)

| Type | Kind | Notes |
| --- | --- | --- |
| `BankReconciliation` | Aggregate | One run for one client money account, or one fund bank account, at one instant: the bank side (statement balance with its time, opening balance, total of the stored lines), the platform side (cash of every Custodial account of the bank account's custody pool in the currency), the difference, the items, totals per class, status (`Agreed`, `Breaks`, `NoBankBalance`), trigger (`Scheduled`, `Manual`), who ran it, and information (reserved cash, payments in flight, feed status, the open trade settlements). Built by `Compute(inputs, …)` from `ReconciliationInputs`; no other method. |
| `BankReconciliationItem` | Entity (child) | Kind, class, signed amount (its effect on bank minus platform), count, and the statement line as it was at the run, or the other client money account. |
| `ReconciliationItemClass` | Enum | `Break`, `Timing`, `Known`; one fixed class per kind |
| `ReconciliationItemKind` | Enum | The table below |

| Class | Kinds |
| --- | --- |
| Break | `Unexplained` (0), `StatementDifference` (1), `Suspense` (2), `TradesNeedingAction` (16), `UnbookedFills` (17) |
| Timing | `NotProcessed` (3), `ReturnInProgress` (4), `UnsettledTrades` (15), `MigrationNotPosted` (19), `DividendsNotPosted` (20), `UnitDealingUnsettled` (23) |
| Known | `OpeningBalance` (5), `Ignored` (6), `Trades` (7), `FxConversions` (8), `Adjustments` (9), `OtherLedgerCash` (10), `OtherClientMoneyAccount` (11), `BankInterest` (12), `InterestCredited` (13), `TaxWithheld` (14), `TradeFees` (18), `DividendDifference` (21), `AdvisoryFees` (22) |

Kinds 12–14 come from [features/interest-run.md](features/interest-run.md), 15–18 from [features/trade-settlement.md](features/trade-settlement.md), 19 from [features/migration-batches.md](features/migration-batches.md), 20–21 from [features/dividends.md](features/dividends.md), 23 from [features/fund-dealing.md](features/fund-dealing.md) (accepted 2026-12-26, landed 2026-12-26).

Invariants: the items of an `Agreed` or `Breaks` run add up to bank balance minus Custodial cash; a run is `Agreed` exactly when it has no Break item; a run and its items never change; a run counts only its own Tenant's accounts and lines. No domain event. Field rules: [features/bank-reconciliation.md](features/bank-reconciliation.md).

Custody pool (accepted and landed 2026-12-25; [features/managed-funds.md](features/managed-funds.md) R19, R32): a run of bank account A reads the Custodial accounts, the reserved cash, the payments in flight and the open settlements of A's custody pool only. For a client money account that is every Custodial account of a Customer, and never a fund account. For a fund bank account it is the fund's one account in that currency. An `OtherClientMoneyAccount` item names another bank account of the same pool, never one of another pool. The kinds `InterestCredited`, `TaxWithheld`, `AdvisoryFees` and `TradeFees` do not arise in a run of a fund bank account.

### 8.13 Account closure (accepted — account-closure slice)

| Type | Kind | Notes |
| --- | --- | --- |
| `AccountClosure` | Aggregate | The flow that closes one Custodial account: requester and time, memo, cash balance at request, payout (the balance rounded down to the minor unit), nominated bank account and withdrawal (with a payout), write-off amount and Transaction, status, cancel reason, completed or ended time. `StartWithPayout` → `InProgress`; `CompleteAtOnce` → `Completed`; `Complete`; `Cancel(reason)`. |
| `AccountClosureStatus` | Enum | `InProgress`, `Completed`, `Cancelled` |
| `AccountClosureCancelReason` | Enum | `WithdrawalRejected`, `WithdrawalCancelled`, `PaymentFailed`, `NotClosable` |
| `ClosureAmounts` | Static | `Split(cashSum, decimalPlaces)` → payout and remainder |

Invariants: an Account has at most one closure `InProgress` (filtered unique index, Account lock); a closure with a payout has exactly one withdrawal of that amount, created with it, and one without a payout is never `InProgress`; a closure is `Completed` only together with `Account.Close()` in one database transaction; it follows its withdrawal (rejected, cancelled, failed → `Cancelled`). No domain event of its own. Field rules: [features/account-closure.md](features/account-closure.md).

Before the payout is worked out, the request posts the interest accrued through yesterday (§8.14); a closing account is not accrued ([features/interest-run.md](features/interest-run.md)). After the interest, the request takes the advisory fee (§8.29): it accrues the Account through `ValuedThrough`, bills every row not billed yet as one charge and collects every unpaid charge, and the payout is worked out from the cash that is left. `AccountClosure` keeps `AdvisoryFeeCollected` and `AdvisoryFeeWaived` (both `≥ 0`, never changed afterwards); `StartWithPayout` takes the collected amount and waives nothing, `CompleteAtOnce` takes both. A closure with a waived amount has no payout. A closing account and a Closed Custodial account owe no advisory fee ([features/advisory-fee-at-closure.md](features/advisory-fee-at-closure.md)).

### 8.14 Tax profile and interest (accepted — interest-run slice)

| Type | Kind | Notes |
| --- | --- | --- |
| `CustomerTaxProfile` | Entity, one per Customer | Tax residency, IRD number held, chosen RWT rate (or none), who changed it and when. `Set(residency, irdNumberHeld, rwtRatePercent, by, at)` refuses a rate outside the five, a rate without a held IRD number, and a rate with `Overseas`. `NotProvided` is the profile of a Customer with no row. `Withholding` returns the kind, rate and basis. No history; no event. `RefusalOfInvestorRate` says why no investor rate notice can be recorded (§8.56; accepted 2026-12-28, landed 2026-12-28). It may hold the IRD number, with who stored it and when: `StoreIrdNumber(number, by, now)` only while the number is held, `RemoveIrdNumber()`, and `Set(...)` refuses `irdNumberHeld` `false` while one is stored (§8.57; accepted 2026-12-28, landed 2026-12-28). |
| `TaxResidency` | Enum | `NewZealand`, `Overseas` |
| `WithholdingRates` | Static | The five RWT rates (10.5, 17.5, 30, 33, 39), `Default` 33, `NonDeclaration` 45, `NonResident` 15; `For(profile)` → `Withholding(kind, ratePercent, basis)` |
| `WithholdingBasis` | Enum | `Elected`, `Default`, `NonDeclaration`, `NonResident`. Shown, not stored |
| `InterestRateSchedule` | Aggregate | Tenant, currency (immutable), `EffectiveFrom`, `FeeBands` of annual rates (marginal). `AccrualFor(dayBalance)` → `Round(bands.Apply(balance) / 365, 8, AwayFromZero)` and the effective rate. Update and delete take the cut-off date and refuse a row in effect |
| `InterestAccrual` | Entity | One per Account and UTC day: day balance, schedule used, effective annual rate, amount (8 decimals), the Transaction that paid it. Written once; `MarkPosted(transaction)` once |
| `InterestRun` | Aggregate | One execution for one Tenant and as-of date: trigger (`Scheduled`, `Manual`, `AccountClosure`), the person (none for `Scheduled`), the account (only for `AccountClosure`), start and end, counts of accounts processed, failed and Transactions posted. `Complete(counts, at)` once. `PostingDate` is the last day of the latest month that ended on or before the as-of date |
| `InterestRunTrigger` | Enum | `Scheduled`, `Manual`, `AccountClosure` |

Invariants: an `(Account, day)` has at most one accrual row, never after the account's `InterestAccruedThrough` (unique index, Account lock); an accrual row is posted at most once, by exactly one Transaction; the gross of an interest detail is the rounded sum of the rows stamped with its Transaction and equals the `Principal` leg; a tax detail's tax amount is the opposite of its leg's amount and its basis is the gross; an interest rate schedule row in effect never changes; a Customer's withholding is one of the four rows of `WithholdingRates`. No domain event of its own; an interest posting raises `TransactionPosted`. Field rules: [features/interest-run.md](features/interest-run.md).

### 8.15 Corporate actions (accepted — corporate-actions slice)

| Type | Kind | Notes |
| --- | --- | --- |
| `CorporateAction` | Aggregate | One Instrument of one Tenant: kind, ratio (none on a dividend), ex-date, record date, payment date, origin (`Manual` or `Feed` with connection, party action id and feed version), status, memo, who made it effective or cancelled it and when. `Enter`, `Announce` (feed), `Change` (Manual only), `Amend(version)` (Feed only, a later version), `Cancel`, `MakeEffective(at, by?)`, `MarkApplied(at)`; on a dividend `ProposeEnd`, `WithdrawEnd` and `End`. Status moves only forward |
| `CorporateActionKind` | Enum | `Split` (0), `Consolidation` (1), `Bonus` (2), `Dividend` (3) |
| `CorporateActionOrigin` | Enum | `Manual`, `Feed` |
| `CorporateActionStatus` | Enum | `Announced`, `Effective`, `Applied`, `Cancelled` |
| `CorporateActionRatio` | Value object | `New`, `Held` (1–10 000). `IsValidFor(kind)`: a split needs `New > Held`, a consolidation `New < Held`. `Apply(kind, quantity)` → `RoundDown(quantity × factor, 8)`, multiply first. `Text` → `2 for 1` |
| `CorporateActionEntitlement` | Entity | One per corporate action and Custodial account, of every custody pool, that held the instrument when the action took effect: `Pending`, then `Posted` (quantities and the Transaction) or `NotApplied` (`EntitlementReason`: `NoHolding`, `TooSmall`, `NothingToPay`, `Ended`), once. On a dividend it also stores the entitled quantity, gross, imputation credit, foreign tax, `Reinvests`, the participating and reinvested quantities and the net |
| `CorporateActionAnnouncement` | Aggregate (platform data) | One version of one event at a party, unique per (connection, outside id): party action id, version, party status, symbol, currency, kind (none when unknown), ratio, dates. `Received`, then `Processed` or `Skipped` with a reason |
| `DividendTerms` | Value object | On a dividend: amount per share, `DividendTaxSource` (`NewZealand` or `Foreign`), imputation credit per share, foreign tax rate, optional reinvestment price |
| `ReinvestmentElectionStatus` / `ElectionRejectReason` | Enums | `None`, `Pending`, `Accepted`, `Rejected`, `Lapsed`; `UnknownCorporateAction`, `NoPlan`, `NotEntitled`, `TooLate`, `Other` |
| `DividendWithholding` | Static | With the dividend rates of `WithholdingRates` (§8.14), decides the New Zealand tax on a dividend |

A dividend ([features/dividends.md](features/dividends.md) §5) also holds its receipt (statement line and amount), `PaidAt`, and its election: the status, its quantity, safekeeping account, attempts, reject reason, the shares received and the release. `TryPay` makes it paid once it has its receipt, its election is not `Pending`, and with `Accepted` it has its shares or was released. `Allocate` shares the delivered shares out exactly.

Two people may end a dividend that is `Effective` while an entitlement waits for its payment ([features/dividends.md](features/dividends.md) §4.14): `EndReason?`, `EndProposedByUserId?`, `EndProposedAt?`, `EndedByUserId?`, `EndedAt?`. `End` takes every entitlement with its pool (`DividendPool`), marks those with no payment `NotApplied` with `Ended`, lapses the election when the Customers' are among them, and makes the dividend `Cancelled` when nothing was booked, `Applied` when something was, or leaves it `Effective` while a paid one is still to be posted.

A dividend and a fund account (accepted and landed 2026-12-25; [features/managed-funds.md](features/managed-funds.md) R27 to R29): the receipt, the expected amount, the election and "paid" of a dividend are about the Customers' pool; they read the entitlements of the Accounts of Customers and the client money account only. The entitlement of a fund account has a receipt of its own: `ReceiptLineId?` and `ReceivedAmount?`, set once by `TakeReceipt(lineId, amount)` from a line of the fund bank account. It is posted once it has that receipt, whatever the state of the Customers' payment, with no `Rwt` and no `Nrwt` leg, and it never reinvests. A dividend is `Applied` when no entitlement of any pool is `Pending`.

Invariants: a `Feed` action is unique per (Instrument, connection, party action id); a live `Manual` action per (Instrument, kind, ex-date); a corporate action has a ratio if and only if its kind is not `Dividend`; an account has at most one entitlement per action; an entitlement is `Posted` iff it has a Transaction with source `CorporateAction`; an entitlement posting of a split, consolidation or bonus never changes a holding's total cost; a dividend entitlement of an Account of a Customer is posted only when its dividend is paid, and that of a fund account only when it has its receipt; a fund account has at most one entitlement per corporate action, and an entitlement at most one receipt; the reinvested quantities add up to the shares received. Field rules: [features/corporate-actions.md](features/corporate-actions.md), [features/dividends.md](features/dividends.md).

### 8.16 Orders and execution reports (accepted — orders slice)

| Type | Kind | Notes |
| --- | --- | --- |
| `Order` | Aggregate | An instruction to buy or sell a quantity of one Instrument for one Custodial account at the Tenant's broker: side, `Market`, `Day`, quantity, reference price and its date, price limit, the trade fee schedule of the day it was placed, the broker connection, status, filled quantity, posted gross and charged fee, what it reserves, the send attempts, a cancel request, how it ended. Set by `Place` and never changed: the client money account and its settlement account number (both or neither); the safekeeping account and its number (both or neither; set when the Tenant has an active safekeeping account in the Instrument's quote currency, and carried on the place call); the rebalance it belongs to, or none. `Place`, `Accept`, `Reject`, `RecordFailure`, `CancelUnsent`, `RequestCancel`, `AnswerCancel`, `EndAsUnknown`, `AddFill`, `End`, `RecordPostedFill`, `BreakFill`. Open while `Placed`, `Working` or `PartlyFilled`; live while open or with a fill not posted |
| `OrderFill` | Entity (child of `Order`) | One fill the broker reported: quantity, price, trade date, settlement date, broker reference, the broker settlement id and the trade settlement it is in. `Pending` (with a hold reason when it cannot be posted yet) then `Posted` with its Transaction and net cash, once. `Settle(date, at)` once. A break: `BrokenAt`, the report, the reason, the outcome, a hold reason, the Reversal, who resolved it |
| `OrderSide`, `OrderType`, `TimeInForce` | Enums | `Buy`, `Sell`; `Market`; `Day` |
| `OrderStatus`, `OrderRejectReason` | Enums | `Placed`, `Working`, `PartlyFilled`, `Filled`, `Cancelled`, `Rejected`, `Expired`; `UnknownInstrument`, `InvalidOrder`, `MarketClosed`, `Refused` |
| `OrderFillStatus`, `FillHoldReason` | Enums | `Pending`, `Posted`, `Broken`; `InsufficientCash`, `InsufficientHolding`, `AccountClosed`, `NoFxRate` |
| `FillBreakOutcome`, `FillBreakHoldReason` | Enums | `Reversed`, `NotPosted`, `NotApplied`, `ResolvedByHand`; `AccountClosed`, `LaterActivity`, `InsufficientCash`, `PeriodClosed` (3). `LaterActivity` means that the reverse check of the fill's holding fails ([features/reverse-in-any-order.md](features/reverse-in-any-order.md) R24); `PeriodClosed` that the fill is booked in the closed period, tested after `AccountClosed` ([features/period-close.md](features/period-close.md) R22) |
| `OrderRules` | Static | `CollarPercent = 5`, `ReferencePriceMaxAgeDays = 4`; `PriceLimit(side, referencePrice)`; `MaximumGross(quantity, priceLimit)` |
| `ExecutionReport` | Aggregate (platform data) | One thing a broker says about one order, unique per (connection, outside id): kind (`Fill`, `Cancelled`, `Expired`, `Settled`, `Broken`, `Settlement`, or none when unknown), client order id and the kind's fields. `Received`, then `Processed` or `Skipped` with a reason (`UnsupportedKind`, `UnknownOrder`, `UnknownFill`, `Overfill`, `Repeated`, `FillSettled`, `FillBroken`, `UnknownSettlement`) |
| `BrokerFeed` | Entity (platform data) | One per broker connection: the feed cursor, last success, last failure (`BrokerFailure`) |

Invariants:

- A report is the source of at most one fill; an order's filled quantity never exceeds its quantity.
- A fill is `Posted` iff it has a Transaction with source `OrderFill`, its order's PublicId and an execution detail naming the fill.
- A buy order reserves `Round(q × PriceLimit, 4)` plus the schedule's fee on the posted gross with that amount added, minus the fee charged, and a sell order reserves `q`, with `q` the open quantity plus the fills not posted. The fee of a fill is the schedule's fee on the posted gross including it, minus the fee charged.
- A fill is broken at most once and never after it settled. `BreakFill` takes a broken fill out of the filled quantity (and, when reversed, out of the posted gross and charged fee), gives an open order its quantity back and makes a `Filled` order `Cancelled` ([features/trade-settlement.md](features/trade-settlement.md)). `RetryBrokenFill` ends a break held with `PeriodClosed` a second time, through `OrderFill.RetryBreak`: to `Reversed`, which then takes the fill out of the posted gross and the charged fee and works out the reservation again, or to `NotApplied` with another hold reason; the status and the filled quantity do not change ([features/broken-trade-retry.md](features/broken-trade-retry.md)).
- A fill is **delivered** once a `Trade` custody movement is matched to it ([features/in-kind-transfers.md](features/in-kind-transfers.md) R16, R46, R47).
- A person's `RequestCancel` is refused for an order with a rebalance; the platform's is not ([features/rebalances.md](features/rebalances.md)).

Field rules: [features/orders.md](features/orders.md).

### 8.17 Trade settlements (accepted — trade-settlement slice)

| Type | Kind | Notes |
| --- | --- | --- |
| `TradeSettlement` | Aggregate | The platform's record of one broker settlement for one client money account: connection, broker settlement id, currency, settled date, the platform's fill count and net, the broker's fill count, net and settlement account, the `Settlement` report, status, failure, completion, set aside (by, at, note). `Create` decides the first status; `Complete`, `FailPayment`, `PayAgain`, `SetAside`. Writes no Transaction |
| `TradeSettlementStatus` | Enum | `AwaitingPayment`, `AwaitingReceipt`, `Completed`, `PaymentFailed`, `Disputed`, `SetAside` |
| `TradeSettlementFailure` | Enum | `PaymentRejected`, `PaymentReturned`, `NoBrokerAccount` |

Invariants: a trade settlement is unique on (connection, broker settlement id, client money account); a fill is in at most one; a settlement has at most one open outgoing payment; it is `Completed` by exactly one statement line or by a net of 0; `SetAside` is final. No domain event. Field rules: [features/trade-settlement.md](features/trade-settlement.md).

### 8.18 Rebalances (accepted — rebalances slice)

| Type | Kind | Notes |
| --- | --- | --- |
| `Rebalance` | Aggregate | One run that brings one assigned Custodial account towards its portfolio's targets through orders: account, portfolio, assignment, trigger, status, base currency, `V` and the cash it was planned with, its own minimum trade and cash residual, the broker connection it was confirmed with, the waves and buy waves placed, failure code and message, proposed (by, at, expires), confirmed (by, at), cancel request (by, at, note), cancel reason, follow-up, ended at. `Propose`, `NoChange`, `Fail`, `Confirm`, `StartWave`, `Complete`, `EndIncomplete`, `RequestCancel`, `Cancel`, `MarkFollowUp`; `IsOpen`, `IsInProgress`. Moves nothing in the ledger |
| `RebalanceTarget` | Entity (child) | Instrument, target weight, sort order: the rebalance's own copy of the portfolio's lines |
| `RebalanceLine` | Entity (child) | One per Instrument held or targeted when proposed: quantity, weight now, target weight, and the proposed trade (side, quantity, reference price and date, estimated gross and fee, currency). Never changed |
| `RebalanceStatus` | Enum | `Proposed`, `Selling`, `Buying`, `Completed`, `Incomplete`, `Cancelled`, `NoChange`, `Failed`; open while one of the first three, in progress while `Selling` or `Buying` |
| `RebalanceTrigger`, `RebalanceCancelReason` | Enums | `Assign`, `Account`, `Portfolio`, `FollowUp`; `Requested`, `Superseded`, `Unassigned` |
| `RebalanceRules` | Static | `ProposalValidHours = 24`, `MaxBuyWaves = 2` |
| `RebalancePlanner` | Static | Takes the targets and settings it is given (a portfolio's or a rebalance's own), checks `instrument_inactive`, `stale_price` and `currency_mismatch`, and can cost each buy at its reservation. Its outcome is `RebalancePlanOutcome` |

Invariants: an Account has at most one open rebalance (Application and a filtered unique index); a rebalance has orders only after it was confirmed, each on its Account and its connection; a buy wave is placed only while no order of the rebalance is live and never reserves more than the available cash; on an Account with an Active assignment every order has a rebalance; on a Custodial account a person reverses only a `Manual` source. No domain event: `PortfolioWeightsChanged` still starts the job. Field rules: [features/rebalances.md](features/rebalances.md).

### 8.19 Migration batches (accepted — migration-batches slice)

| Type | Kind | Notes |
| --- | --- | --- |
| `MigrationBatch` | Aggregate | A Tenant's load of opening positions from a previous provider: name, previous provider, as-of date, control totals, entries, status; submitted (by, at), returned (by, at, note), posted (by, at), cancelled (by, at, note). `Create`, `Replace`, `Touch`, `Submit`, `Return`, `Cancel`, `MarkPosted`. Holds the shape and limits of the body (500 entries, 5 000 holdings) and the four-eyes rule. Writes nothing to the ledger by itself |
| `MigrationBatchEntry` | Entity (child) | Position, Account, external reference, cash, holdings, and the `Opening` and `OpeningHoldings` Transactions once posted |
| `MigrationBatchHolding` | Entity (child of the entry) | Instrument, quantity, cost |
| `MigrationControlTotals` | Value object | Account count; cash per currency; quantity per Instrument; cost per currency |
| `MigrationBatchStatus` | Enum | `Draft`, `Submitted`, `Posted`, `Cancelled` |
| `MigrationBatchValidation` | Static | `Compute(inputs)`: the computed totals, the funding totals and the issues; a pure function over the batch and the state of its Accounts, Instruments and funding lines |
| `MigrationIssueCode` | Enum | `NoEntries`, `AccountNotCustodial`, `AccountNotOpen`, `CustomerDisabled`, `AccountNotEmpty`, `CashPrecision`, `InstrumentInactive`, `InstrumentCurrencyMismatch`, `ControlTotalMismatch`, `FundingMismatch` |

Invariants: a batch is posted only from `Submitted`, by a person other than its submitter, and only with no issue under the locks of its Accounts; every Transaction of a batch is written in the database transaction that sets it `Posted`; a Transaction with source `Migration` is an `Opening` or `OpeningHoldings` on an Account that had no Transaction before; per currency the funding lines of a `Posted` batch equal its `Opening` cash; a statement line funds at most one batch, and only a `Draft` batch gains or loses a funding line. No domain event. Field rules: [features/migration-batches.md](features/migration-batches.md).

### 8.20 Safekeeping accounts, custody movements, in-kind transfers and custodian reconciliations (accepted — in-kind-transfers slice)

| Type | Kind | Notes |
| --- | --- | --- |
| `SafekeepingAccount` | Aggregate | A Tenant's pooled account at a custodian for the securities of its Customers' Custodial accounts quoted in one currency; with `ManagedFundId` (`int?`, set on create, never changed; accepted and landed 2026-12-25) the row is a **fund safekeeping account** of that managed fund instead: currency, custodian name, account name, account number, custodian connection, `IsActive`. `Create`, `Disable`, `Enable`. Never edited. At most one active per Tenant and currency; an active account number is unique on the platform (Application and filtered unique indexes) |
| `CustodianFeedCursor` | Entity | One per safekeeping account: cursor, last success, last failure and its kind, `PositionsAt`. `StorePage`, `RecordFailure` |
| `CustodianPosition` | Entity | The custodian's quantity per symbol in a safekeeping account; replaced as a set with every page of the feed |
| `CustodyMovement` | Aggregate | The custodian's inbound record of one change of its position: outside id (unique per connection), direction, kind, symbol, currency, Instrument, quantity, settlement date, instruction id, trade reference, corporate action reference, counterparty, status (`Received`, `Matched`, `Unmatched`, `Ignored`), match method (`Transfer`, `Trade`, `CorporateAction`) with its links, or the unmatched reason; last action. `Receive`, `MatchToTransfer`, `MatchToFill`, `MatchToCorporateAction`, `Leave`, `Ignore`, `Reopen`; `SignedQuantity` |
| `InKindTransfer` | Aggregate | An instruction to move a quantity of one Instrument between one Custodial account and a counterparty: direction, quantity, currency, cost and acquired on (`In` only), `ChangesBeneficialOwner`, counterparty, memo, status (`Requested`, `Approved`, `Sent`, `Completed`, `Rejected`, `Cancelled`, `Failed`, `SetAside`), requested, decision, safekeeping account (from the approval), send attempts, failure reason, set aside, Transaction. `Request`, `Approve`, `Reject`, `Cancel`, `RecordAttempt`, `Accept`, `Fail`, `RecordFailure`, `SetAside`, `Complete`; `IsOpen`, `ReservedQuantity` |
| `CustodianReconciliation` | Aggregate | A stored run per safekeeping account: trigger, ran at and by, status (`Agreed`, `Breaks`, `NoPositions`), positions at, line counts per class, transfers in flight, fills not delivered, feed status, lines. `Compute(inputs, trigger, ranBy, at)`; no other method |
| `CustodianReconciliationLine` | Entity (child) | Per symbol: custodian quantity, platform quantity, difference and the five components `notProcessed`, `unsettledTrades`, `suspense`, `unbookedFills`, `unexplained`; class `Break`, `Timing` or `Agreed` |
| `TransferableQuantity` | Static | `Of(quantity, reserved, unsettled)` and `Allows` |

Invariants: a transfer is approved or rejected by a person other than its requester; it is `Completed` if and only if it has a Transaction with source `InKindTransfer` and an in-kind transfer detail, written in the database transaction that matched a custody movement to it; a fill has at most one movement matched to it; the five components of a reconciliation line add up to its difference, and a run never changes. No domain event is added. Field rules: [features/in-kind-transfers.md](features/in-kind-transfers.md).

Custody pool (accepted and landed 2026-12-25; [features/managed-funds.md](features/managed-funds.md) R16, R18 to R20, R33): a safekeeping account with no fund belongs to the Customers' pool, and "at most one active per Tenant and currency" counts those rows; a managed fund has at most one active fund safekeeping account per currency, and the account number is unique among the active rows of both kinds. The safekeeping account of a Custodial account for an Instrument is the active one of its custody pool in the quote currency. A custody movement is matched only to a fill whose order carries its safekeeping account, or to a corporate action of its Tenant: each custodian reports its own `CorporateAction` movement, and each is matched to the one corporate action. The platform side of a `CustodianReconciliation` is the security legs of the Custodial accounts of the safekeeping account's pool. An in-kind transfer names an Account of a Customer.

### 8.21 Adjustment requests (accepted — adjustment-review slice)

| Type | Kind | Notes |
| --- | --- | --- |
| `AdjustmentRequest` | Aggregate | One adjustment a TenantAdmin asks for on a Custodial account: reason, memo, reference, an optional cash amount, an optional holding change (Instrument, quantity change, cost change), status, requested (by, at), decision (action, by, at, note) and the Transaction once approved. `Request`, `Approve`, `Reject`, `Cancel`. Its fields never change after it is stored |
| `AdjustmentRequestStatus` | Enum | `Requested`, `Approved`, `Rejected`, `Cancelled` |

Invariants: a request has a cash part, a holding part or both; it is approved or rejected by a person other than its requester, and only from `Requested`; it is `Approved` if and only if it has a Transaction of type `Adjustment` with source `AdjustmentRequest`, written in the database transaction that approved it; an open request reserves nothing. Field rules: [features/adjustment-review.md](features/adjustment-review.md).

### 8.22 Valuation of a day (accepted — account-valuation slice)

A read model, not an entity: nothing is stored and no event is raised. Types in `src/Domain/Valuations`.

| Type | Kind | Notes |
| --- | --- | --- |
| `LedgerDay` | Static rule | `End(day)`: 00:00 UTC of the next day. `Last(day)`: `End(day)` less one tick, the last instant of the day, where a flow books a late record ([features/outside-date-booking.md](features/outside-date-booking.md) R12). `Of(instant)`: the UTC date. The one place that says which day a `bookedAt` belongs to |
| `AccountPosition` | Value | A day, the cash, and one `PositionLine` per Instrument with a quantity other than 0: its ledger quantity and its `PositionCost`, from the cash legs and the security legs booked before the day ended. `CutAt` is the instant the position was cut at, which the ex-date rule compares a posting's `bookedAt` with: the end of the day for a position of a day; the start or end of a tax year for the tax year read (§8.24) |
| `ValuationRules` | Static | `MaxAgeDays = 4`; `IsFresh(asOfDate, day)`. `UnitPriceMaxAgeDays = 6`, the limit of a price row of the unit Instrument of a managed fund (§8.51; accepted 2026-12-25, landed 2026-12-26) |
| `ValuationLineStatus` | Enum | `Valued`, `NoPrice`, `StalePrice`, `NoRate`, `StaleRate`, `PriceBeforeCorporateAction`, `NegativeQuantity` |
| `BasisChange` | Value | One entitlement posting of a `Manual` corporate action on the Account: Instrument, ex-date, `bookedAt`, kind and ratio |
| `PositionCost` | Value | What a position knows of the cost of one line: the cost at the end of the holding walk cut at the end of the day, or none after a fault, and the Instrument's quote currency. A position built without cost (the tax year read) has none ([features/cost-on-a-past-day.md](features/cost-on-a-past-day.md)) |
| `ValuationCostStatus` | Enum | `Known`, `WalkFault`, `NotRecorded` ([features/cost-on-a-past-day.md](features/cost-on-a-past-day.md)) |
| `AccountValuation` | Value | Day, currency, cash, lines, `HoldingsValue`, `Total`, `Complete`, `UnvaluedCount`. `Compute(position, accountCurrency, decimalPlaces, prices, rates, basisChanges)` reads no clock and no store. Each line carries `CostStatus`, `Cost`, `CostCurrency`, `AverageCost` and `UnrealisedGain`, in the quote currency ([features/cost-on-a-past-day.md](features/cost-on-a-past-day.md) R9–R16) |

Invariants: a line has a value if and only if it is `Valued`; the total is the cash plus the value of every `Valued` line; a price or rate more than 4 days older than the day never produces a value; the quantity differs from the ledger quantity only on a day a corporate action's price is on the new basis and its entitlement is not booked yet; a line has a cost, a cost currency and an average cost if and only if its cost status is `Known`; it has an unrealised gain if and only if it has a cost and a market value, and then the gain is the market value less the cost; a cost is `≥ 0`; a cost that is not known never changes the status of a line, `Complete` or `UnvaluedCount`. Field rules: [features/account-valuation.md](features/account-valuation.md), [features/cost-on-a-past-day.md](features/cost-on-a-past-day.md).

The FX fold of a day ([features/valuation-history.md](features/valuation-history.md)) sits beside it, also a read with no store and no event:

| Type | Kind | Notes |
| --- | --- | --- |
| `FxFold` | Static | `Compute(totals, reportingCurrency, decimalPlaces, rates, day)` → `FoldedTotal`: each currency's total times the `StoredRate` of the directed pair into the reporting currency, rounded to the reporting currency's places (`AwayFromZero`). The reporting currency needs no rate. Reads no clock and no store. `ValueOf(amount, line, decimalPlaces)`: an amount in the currency of a fold line at the rate of that line, the amount itself for the reporting currency, none for a line that is not `Folded` ([features/customer-performance.md](features/customer-performance.md) R12, R13) |
| `FoldLine` | Value | Currency, total, `FoldLineStatus`, the rate row or none, value or none |
| `FoldedTotal` | Value | Reporting currency, lines sorted by currency, `Total`, `Complete` |
| `FoldLineStatus` | Enum | `Folded`, `NoRate`, `StaleRate` |

Invariants: a fold line has a value if and only if it is `Folded`; the folded total is the sum of the values of the `Folded` lines; a rate more than 4 days older than the day never produces a value; the fold is complete only when every line is `Folded`.

### 8.23 Stored valuation and valuation run (accepted — valuation-run slice)

Types in `src/Domain/Valuations` and `src/Domain/Entities`. No domain event: a stored valuation is not posted and nothing listens to it.

| Type | Kind | Notes |
| --- | --- | --- |
| `StoredValuation` | Entity | The valuation of one Account for one day as the run stored it (a Custodial account for a final day, an External account for a closed day): day, the Account's currency, `Cash`, `HoldingsValue`, `Total`, `Complete`, `UnvaluedCount`, the run that stored it, `ValuedAt` and its lines. `From(tenantId, accountId, valuation, runId, at)` copies an `AccountValuation` (§8.22); no method changes one. `long` id, no audit columns |
| `StoredValuationLine` | Entity | One line of the valuation: Instrument, quantity, ledger quantity, status, the price row (amount, currency, date, source), market value, the rate row (rate, date, source), value, and the cost status, cost, cost currency, average cost and unrealised gain; a line stored before [features/cost-on-a-past-day.md](features/cost-on-a-past-day.md) is `NotRecorded` |
| `ValuationRun` | Aggregate | One execution for one Tenant and a through date: trigger, the person (none for `Scheduled`), start and end, `AccountsProcessed`, `AccountsFailed`, `DaysValued`, `DaysIncomplete`. `Start(...)`, `Complete(counts, at)` once, with a `ValuationRunCounts`. For the fund step it also keeps `FundsProcessed`, `FundsFailed`, `FundsWaiting`, `FundDaysValued` and `FundDaysIncomplete` (§8.50). With the unit of a fund it has three counts more, `AccountsWaiting`, `UnitPricesPublished` and `UnitPricesHeld` (§8.51; accepted 2026-12-25, landed 2026-12-26) And `FundChargePayments` (§8.53; accepted 2026-12-26, landed 2026-12-26) And `PricingErrorsApplied` (§8.54; accepted 2026-12-27, landed 2026-12-27) And `FundIncomeDays`, `FundIncomeDaysIncomplete` and `FundsIncomeWaiting` (§8.55; accepted 2026-12-27, landed 2026-12-28) |
| `ValuationRunTrigger` | Enum | `Scheduled`, `Manual` |
| `ValuationRules.LastFinalDay` | Static | `today` minus 2 days: the latest day a stored valuation may be made for |
| `ValuationRules.FirstDay`, `ValuationRules.LastDay` | Static | The first and the last day of an Account for a run through a date, by custody mode: a Custodial account from the day of `Created`, through the date or the day its closure completed; an External account from the earlier of the day of `Created` and of its earliest `bookedAt`, through the earlier of the date and the close date (none with no close date), and a Closed one not after the day of its latest `bookedAt` ([features/closed-day-valuations.md](features/closed-day-valuations.md) R4, R5). They read no clock and no store |

Invariants: an `(Account, day)` has at most one stored valuation; an account's stored valuations cover every day from its first day to `ValuedThrough` without a gap; no stored valuation is of a day after the last final day of the moment it was stored; a stored valuation has the invariants of an `AccountValuation` and is never changed; an External account has stored valuations only for closed days of its Tenant, and a Tenant with one has a close date. Field rules: [features/valuation-run.md](features/valuation-run.md), [features/closed-day-valuations.md](features/closed-day-valuations.md).

### 8.24 Tax year of a Customer (accepted — tax-year-events slice)

A read model, not an entity: nothing is stored and no event is raised. Types in `src/Domain/Tax`. Field rules: [features/tax-year-events.md](features/tax-year-events.md); the tax cost and the threshold test: [features/tax-cost-threshold.md](features/tax-cost-threshold.md); FIF income: [features/fif-income.md](features/fif-income.md); New Zealand time: [features/fif-report.md](features/fif-report.md); interest and the income summary: [features/income-summary.md](features/income-summary.md).

| Type | Kind | Notes |
| --- | --- | --- |
| `TaxYear` | Static rule | `Start(Y)`: 11:00 UTC on 31 March `Y − 1`; `End(Y) = Start(Y + 1)`; `Of(instant)`; `OpeningDay` and `ClosingDay`, the two 31 March dates; `FirstReadable = 2009`. The one place that says which tax year a `bookedAt` belongs to |
| `LedgerFact` | Value | What the walk needs of one Transaction: its ordering key, `bookedAt`, type, whether it is reversed, its legs with their Account, custody mode, role, amount and currency, and its dividend and in-kind transfer detail. Application fills it |
| `TaxEventKind` | Enum | `Acquisition`, `Disposal`, `Dividend`, `Reorganisation`, `Arrival`, `Departure`, `Move`, `Correction` |
| `TaxEvent` | Value | One event: kind, Transaction, Instrument, Account, quantity, the figures in the Account's currency, and for a move its two legs |
| `TaxLedger` | Static | `Build(facts)`: the tax events of a Customer in the order `bookedAt`, then the internal Transaction id, over every tax year; reversed Transactions and Reversals left out; moves paired. Reads no clock and no store |
| `TaxHolding` | Value | One Instrument in one tax year: treatment, opening and closing, events with NZD figures and quantities, peak, reasons and notices, and `Income`, its FIF income |
| `CustomerTaxYear` | Value | The result. `Compute(taxYear, events, treatments, rates, values, decimalPlaces, earlierTreatments)` turns amounts into NZD and works out the comparable quantities, the peak, the reasons and the notices; it calls `TaxCostLedger.Walk` and `ThresholdTest.Compute` and carries `Threshold`, a `TaxCost` on each tax holding and the cost figures on each event; it calls `FifIncome.Compute` after the tax holdings are built and carries `FifIncome`. It takes the close date of the Tenant and carries it as `ClosedThrough`; `Closed` is `ClosedPeriod.CoversTaxYear` of it ([features/closed-tax-year.md](features/closed-tax-year.md) R4). No figure reads either |
| `FifThreshold` | Static rule | `For(taxYear)`: the threshold in NZD, or none. NZ$50,000 for tax years 2009 to 2026; no value from 2027 until amended |
| `TaxCostLedger` | Static | `Walk(events, costed, rates, decimalPlaces)`: the tax cost in NZD of each tax holding after each event, from the Customer's first event on: an acquisition adds principal and fee, a disposal or a departure removes the average, an arrival adds its carried cost, a correction its two deltas; or the cause it is unknown. Reads no clock and no store |
| `TaxCost` | Value | The cost of one tax holding in one tax year: status (`Known`, `Unknown`, `NotRequired`), opening, closing and the first unknown point (`TaxCostUnknownCause`: `NoCarriedCost`, `NoRate`, `StaleRate`, `NegativeQuantity`, `NegativeCost`) |
| `ThresholdTest` | Value | `Compute(...)`: over the `Attributing` and `AttributingNoFdr` tax holdings of the year, the opening, peak and closing totals, the steps, the outcome (`ThresholdOutcome`: `NotAbove`, `Above`, `Unknown`) and the reasons it is incomplete (`ThresholdIncompleteReason`: `NotClassified`, `CostUnknown`, `TreatmentChanged`, `NoThreshold`) |
| `FairDividendRate` | Static rule | `For(taxYear)`: the rate of the fair dividend rate method, 0.05 from tax year 2009 on |
| `FifIncome` | Value | `Compute(taxYear, holdings, decimalPlaces)`: the FIF income of each tax holding and the totals: the FDR amounts, the peak holding method amounts and the quick sale gain amounts summed, the quick sale adjustment (the lesser of the two sums, a gain below zero as zero), the FDR income, the CV amounts summed and the CV income (not below zero), `Lower` (`FifLowerMethod`: `Fdr`, `Cv`, `Equal`), and the tax holdings not computed. No total when one is `NotClassified` or `HoldingIncomplete`. Reads no clock and no store |
| `TaxHoldingIncome` | Value | The FIF income of one tax holding: status (`FifIncomeStatus`: `Computed`, `NotComputed`, `NotRequired`), reason (`FifIncomeReason`: `NotClassified`, `HoldingIncomplete`, `FdrNotAllowed`), the FDR amount, the `QuickSale` and the CV figures |
| `QuickSale` | Value | The quick sale of one tax holding in comparable quantities: the peak holding differential, the purchases of the year and their average cost, the peak holding method amount, the sales matched to the purchases of the year last bought first sold, the matched proceeds, the dividend shares, the matched shares at the average cost and the gain amount |
| `NewZealandTime` | Static rule | `Offset(instant)`: 13 hours from 14:00 UTC on the Saturday before the last Sunday of September until 14:00 UTC on the Saturday before the first Sunday of April, 12 hours otherwise, and none before 14:00 UTC on 29 September 2007; `Local(instant)`: the date and time in New Zealand. Reads no clock, no setting and no time zone data of the host. The FIF report prints its instants by it ([features/fif-report.md](features/fif-report.md) R13), and `DisclosureDays` takes the day of a write from it (§8.46) |
| `TaxIncompleteReason`, `TaxNotice` | Enums | `NotClassified`, `OpeningNotValued`, `ClosingNotValued`, `AmountMissing`, `NegativeQuantity`, `NoComparableQuantity`; `ExternalFigures`, `ArrivalAtMarketValue`, `DepartureAtMarketValue`, `Move`, `Scrip`, `Correction`, `DividendTaxSourceDisagrees`, `CarriedCost` |
| `TaxInterest`, `TaxYearInterest` | Values | One `Interest` Transaction of the Customer, not reversed and not a Reversal, from `TaxLedger.BuildInterest(facts)`: `bookedAt`, the Account and its custody mode, the gross and the three taxes in the Account's currency, the period of an interest run's posting; and, in the tax year, its `sequence`, its NZD figures, its status and its rate row. `LedgerFact` carries the period ([features/income-summary.md](features/income-summary.md) R3–R5) |
| `TaxYearIncome` | Value | The income summary: `Compute(holdings, interest)` gives the dividends in four groups (`IncomeGroup`: `NewZealand`, `ForeignExempt`, `Attributing`, `NotClassified`) with sums per holding, per issuer country and per group; the interest per Account with received and charged apart; the tax taken; the reasons (`IncomeIncompleteReason`: `AmountMissing`, `NotClassified`) and the notices (`IncomeNotice`: `ExternalFigures`, `DividendTaxSourceDisagrees`, `Scrip`, `InterestCharged`). `CustomerTaxYear` gains `Interest` and `Income` ([features/income-summary.md](features/income-summary.md) R6–R14) |

Invariants: a reversed Transaction and a Reversal give no event and count in no quantity; the closing quantity and value of tax year `Y` equal the opening of `Y + 1`; a `Dividend` and a `Move` never change a quantity; an event has an amount only when every figure it is made of could be worked out; a tax holding is complete if and only if it lists no reason; the comparable quantity at the closing equals the quantity. A tax cost is `≥ 0` or unknown, and 0.00 whenever the quantity is 0; a `Reorganisation`, a `Dividend` and a `Move` never change it; the closing tax cost of `Y` equals the opening of `Y + 1`; the highest total is never below the opening or the closing total; `NotAbove` comes only from a complete test; the test never changes `complete` of a tax holding or of the tax year. The FDR amount, the peak holding method amount, the quick sale adjustment, the FDR income and the CV income are `≥ 0`; the quick sale adjustment is never above the sum of the peak holding method amounts; the shares matched are never more than the shares purchased or sold in the year; FIF income totals are given only when no tax holding is `NotClassified` or `HoldingIncomplete`; FIF income never changes `complete` of a tax holding, of the tax year or of the threshold test. `NewZealandTime.Local(TaxYear.Start(Y))` is 00:00 on 1 April `Y − 1` for every tax year that can be read, and the offset is 12 or 13 hours and changes only at the two instants of a year the rule names. In the income summary: a group's total equals the sum of its holding rows and the total the sum of its four groups; every dividend and every interest item is counted once; `grossWithImputation` = `gross + imputationCredit`; `received` and `charged` are never below 0; a sum is `null` if and only if a payment it counts has a missing figure; `income.complete` if and only if `income.incomplete` is empty.

### 8.25 Holding walk and ledger check (accepted — ledger-check slice)

A read model, not an entity: nothing is stored and no event is raised. Types in `src/Domain/Ledger`. Field rules: [features/ledger-check.md](features/ledger-check.md).

| Type | Kind | Notes |
| --- | --- | --- |
| `AverageCost` | Static rule | `Release(cost, quantityOut, quantityBefore, decimalPlaces)`: `cost` when everything held goes out, else `Round(cost × out ÷ before, dp, AwayFromZero)`. The one release function: posting and the holding walk call it with 4 places, the tax cost with NZD's places |
| `HoldingLeg` | Value | What the walk needs of one security leg: the internal id and the PublicId of its Transaction, `BookedAt`, the `TransactionType`, whether the Transaction is reversed, the signed quantity and the stored cost. `PairBookedAt`: the `bookedAt` of the Reversal of its Transaction, or of the original when the leg is of a Reversal, or none; only `WalkAt` reads it |
| `HoldingWalk` | Static | `Walk(legs)`: the legs of one `(Account, Instrument)` in the order `bookedAt`, then the internal Transaction id; a reversed Transaction and every Reversal left out. A fact leg adds its stored quantity and cost; a releasing leg (`Sell`, `StockOut`) takes `AverageCost.Release` and says whether its stored cost differs. No cost after the first fault. `WalkAt(legs, cutAt)`: the legs booked before the cut, a reversed pair left out only when both are booked before it, a Reversal without its original walked as a fact leg; then the steps of `Walk`. It reads the cost of a fact leg only, so a restatement never changes it ([features/cost-on-a-past-day.md](features/cost-on-a-past-day.md) R3–R8) |
| `HoldingWalkStep`, `HoldingWalkResult`, `HoldingWalkFault` | Values | A step: the leg, whether it releases, the quantity and cost after it, the cost it should carry, whether it differs. The result: the steps, the quantity and cost at the end, the count left out, the fault and its step (`HoldingWalkFault`) |
| `HoldingWalkFaultKind` | Enum | `ReleaseFromNothing`, `NegativeQuantity`, `NegativeCost`, `CostWithoutQuantity` |
| `CashWalk`, `CashWalkLeg`, `CashStep`, `CashWalkResult` | Static and values | `Walk(legs)`, one `CashWalkLeg` per cash leg: one step per Transaction with a cash leg on the Account, the sum of its legs there, in the same order, as booked (a reversed pair counts). The balance after each step, at the end, and the first step below 0. `CashWalkResult.FirstBelowZeroFrom(transactionId)`: the first step at or after the step of that Transaction whose balance is below 0, or none ([features/backdated-entries.md](features/backdated-entries.md) R8). The caller leaves a reversed pair out or not (backdated-entries R6, R33). `CashWalkResult.FirstBelowZeroAfter(bookedAt, transactionId)`: the first step after that place whose balance is below 0, or none ([features/reverse-in-any-order.md](features/reverse-in-any-order.md) R15) |
| `HoldingPosition` | Value | `HoldingWalk.PositionAt(legs, bookedAt)` → the position of a holding at the place of an entry: the walk cut after every leg whose `BookedAt` is not later than `bookedAt`. `Quantity`; `Cost`, `null` when the walk has a fault before the place; `FaultBefore`; `LaterStatedQuantity`, the first walked `Split`, `Bonus` or `Scrip` leg after the place, or none; `Backdated`, whether a walked leg falls after the place ([features/backdated-entries.md](features/backdated-entries.md) R12–R17). Reads no clock and no store |
| `HoldingReverse`, `HoldingReverseCheck` | Static and value | `Check(legs, transactionId)` → the reverse check of one holding for the Transaction to reverse. `LaterStatedQuantity`, the first walked `Split`, `Bonus` or `Scrip` leg that falls after the original and was written after it, or none; `Fault`, the fault of the walk with the leg of the original left out, or none; `FaultAlready`, whether the walk had that fault with the leg in; `Balanced`, whether the legs left out sum to 0; `Allowed` ([features/reverse-in-any-order.md](features/reverse-in-any-order.md) R8–R10). Working names until the slice lands. Reads no clock and no store |
| `HoldingCheck`, `HoldingFigure`, `HoldingCheckStatus` | Values and enum | `Compute(legs, projection)`, with `HoldingFigure` for a quantity and a cost: the walk; the sum of every leg; the `Holdings` row; the status (`Agrees`, `CostDiffers`, `Fault`); the cost difference; the count of legs that differ; whether the row agrees with the sum of the legs |

Invariants: the quantity at the end of a holding walk equals the sum of the quantities of every security leg of the holding; a fact leg never differs; with no fault the cost at the end is `≥ 0`, and 0 whenever the quantity is 0; a holding whose legs were all written in the order of the walk, and each reversed while it was the latest security activity or followed by a ledger replay, has no leg that differs; the balance at the end of a cash walk is the cash `SUM` of the Account; a walk changes no input, and two walks of the same legs give the same result. The quantity at the end of `WalkAt` equals the sum of the quantities of the legs before the cut; with a cut after every leg it gives the result of `Walk`; two cut walks of the same facts give the same cost, whatever cost the releasing legs store.

### 8.26 Ledger replay (accepted — ledger-replay slice)

A ledger replay stores the result of the holding walk for one `(Account, Instrument)`: the cost of each releasing leg that differs, and the `Holdings` row, with a record ([ADR 0022](adr/0022-derived-cost-restated-in-place.md)). The plan is in `src/Domain/Ledger`; the record is an aggregate. Field rules: [features/ledger-replay.md](features/ledger-replay.md).

| Type | Kind | Notes |
| --- | --- | --- |
| `HoldingRebuild` | Static | `Plan(legs, projection)` → `HoldingRebuildPlan`. Calls `HoldingCheck.Compute`; reads no clock and no store |
| `HoldingRebuildPlan` | Value | `Outcome`, the `HoldingCheck` it was made from, `Restatements`, `Before` and `After` (`HoldingFigure`; `After` is `null` unless the outcome is `Rebuilt`), `ProjectionBefore` |
| `LegRestatement` | Value | The `HoldingLeg`, `CostBefore` (stored), `CostAfter` (what the walk says it should carry) |
| `HoldingRebuildOutcome` | Enum | `Unchanged` (0), `Rebuilt` (1), `Fault` (2), `Unbalanced` (3), tested in the order `Fault`, `Unbalanced`, `Unchanged`, `Rebuilt` |
| `LedgerReplay` | Aggregate | Tenant, PublicId, Account, Instrument, `Cause`, `RanByUserId?`, `ReplayedAt`, `Quantity`, `CostCurrency`, `CostBefore`, `CostAfter`, the `Holdings` row before (quantity and cost, or none), `RestatedLegs`, and its `Legs`. `Record(plan, …)` builds it from a `Rebuilt` plan and refuses any other outcome. No member changes it. `CauseTransactionId?`: the hand entry or the Reversal that caused it; `Record` refuses an `Entry` or a `Reversal` without one, a `Repair` with one, and an `Entry` with no person ([features/backdated-entries.md](features/backdated-entries.md) R28) |
| `LedgerReplayLeg` | Entity | The Transaction of the restated leg, `CostBefore`, `CostAfter` |
| `LedgerReplayCause` | Enum | `Repair` (0), `Entry` (1), `Reversal` (2). `Entry` is a hand entry on an External account, or a flow's Transaction booked on its outside date on a Custodial account, which has no person; only a `Repair` must name one ([features/outside-date-booking.md](features/outside-date-booking.md) R23) |

Invariants: a plan never restates a fact leg, a leg of a reversed Transaction or a leg of a `Reversal`; the `CostAfter` of a restatement is `≤ 0` and differs from its `CostBefore`; for a `Rebuilt` plan `After.Cost` equals `Before.Cost` plus the sum of the changes and equals the cost of the walk, and `After.Quantity` equals `Before.Quantity`; a plan made again from the legs after its restatements, with the row written, is `Unchanged`; a `LedgerReplay` has `RestatedLegs` equal to the number of its legs, `CostAfter ≥ 0`, and `CostAfter = 0` when `Quantity = 0`; a record is never updated or deleted. No domain event.

### 8.27 Period close (accepted — period-close slice)

One close date per Tenant. No Transaction is written with a `bookedAt` before the end of it, and no Transaction booked there is reversed by hand ([features/period-close.md](features/period-close.md)).

| Type | Kind | Notes |
| --- | --- | --- |
| `Tenant.ClosedThrough`, `Tenant.ChangeCloseDate` | Aggregate members (§4.1) | A date or none; the one method that changes it returns its record |
| `CloseDateChange` | Entity | Tenant, PublicId, `Kind`, `ClosedThroughBefore`, `ClosedThroughAfter`, `Note`, the person, `ChangedAt`. Built only by `Tenant.ChangeCloseDate`; never changed |
| `CloseDateChangeKind` | Enum | `Close` (0), `Reopen` (1) |
| `ClosedPeriod` | Static | `Contains(closedThrough, instant)`: the instant is before `LedgerDay.End(closedThrough)`; `false` with no close date. `OpensAt(closedThrough)`: 00:00 UTC of the day after. `CoversTaxYear(closedThrough, taxYear)`: `TaxYear.End(taxYear)` is not after `LedgerDay.End(closedThrough)`, the closed tax year; `false` with no close date ([features/closed-tax-year.md](features/closed-tax-year.md) R3). `ClosedSince(changes, day)`: the `ChangedAt` of the earliest close date change from which on every change has a `ClosedThroughAfter` of `day` or later, the close that last took the day into the closed period; none when the day is not closed ([features/closed-day-market-data.md](features/closed-day-market-data.md) R3). Reads no clock and no store |

Invariants: a `Close` has a date after and a date before that is earlier or none; a `Reopen` has a date before, a date after that is earlier or none, and a note; when a change is accepted its date after is not later than the last final day. The `Transaction` factories and `Reverse` do not know the close date; the handlers check it (period-close R14, R19, R20).

### 8.28 Booking on the outside date (accepted — outside-date-booking slice)

A deposit, a payout, an order fill and an in-kind transfer on a Custodial account book at the last instant of their record's outside date when the record is late, the day is an open day of the Account and the entry fits there; else at the platform time ([features/outside-date-booking.md](features/outside-date-booking.md)).

| Type | Kind | Notes |
| --- | --- | --- |
| `LedgerDay.Last` | Static member (§8.22) | `End(day)` less one tick |
| `OpenDays` | Static | `First(lastFinalDay, valuedThrough, interestAccruedThrough, advisoryFeeAccruedThrough, closureCompletedOn, createdOn)`: the day after the latest of the first five, a `null` left out, and not before `createdOn`. `Contains(first, today, day)`. Reads no clock and no store |
| `OutsideDateBooking` | Static | `Candidate(outsideDate, now, firstOpenDay)`: `LedgerDay.Last(outsideDate)` when the record is late and its day is open, else none. `FitsCash`: an entry that takes cash leaves no step below 0 from its own on, as booked. `FitsHolding`: the position at the candidate covers a release, no fault before it, no stated quantity after it, and the plan with the leg is neither `Fault` nor `Unbalanced` |

Invariants: the `bookedAt` of a Transaction of one of the four flows is the platform time at which it was posted or `LedgerDay.Last` of the outside date in its detail. The `Transaction` factories do not know how it was chosen (custody-modes R13).

### 8.29 Advisory fee schedule, accrual and run (accepted — advisory-fee-accrual slice)

Types in `src/Domain/Entities`. No domain event: an accrual is not posted and nothing listens to it ([features/advisory-fee-accrual.md](features/advisory-fee-accrual.md)).

| Type | Kind | Notes |
| --- | --- | --- |
| `AdvisoryFeeSchedule` | Aggregate | Tenant row per Account currency (immutable), `EffectiveFrom`, marginal bands (`FeeBands`, §8.7). `AccrualFor(total)`: the bands applied to the total, divided by 365, rounded to 8 decimals away from zero, with the effective annual rate to 4 decimals. `Preview(value)`: the band slices, the fee of a year, the effective rate and the daily accrual. `IsInEffect(today)`. Update and delete take today and refuse a row in effect (`AdvisoryFeeScheduleInEffectException`) |
| `AdvisoryFeeBand` | Entity | One `(From, RatePercent)` row of a schedule |
| `AdvisoryFeeAccrual` | Entity | The fee one Custodial account earned on one UTC day: the stored valuation it read, its `Total` (`Value`) and `Complete`, the schedule, the effective rate, the amount, the run that stored it, `AccruedAt`. `From(account, storedValuation, schedule, runId, at)` is the only way to build one and returns none for a zero amount; no method changes one. `long` id, no audit columns |
| `AdvisoryFeeRun` | Aggregate | One execution for one Tenant and a through date: trigger, the person (none for `Scheduled`), start and end, `AccountsProcessed`, `AccountsFailed`, `DaysAccrued`, `DaysIncomplete`. `Start(...)`, `Complete(...)` once |
| `AdvisoryFeeRunTrigger` | Enum | `Scheduled`, `Manual` |

Invariants: an `(Account, day)` has at most one accrual; an accrual's day is never after the Account's `AdvisoryFeeAccruedThrough`, which is never after `ValuedThrough`; an accrual's `Value` and `Complete` are those of the stored valuation it names; its amount is above 0 and is never changed; a schedule row in effect never changes; an External account has no accrual and no `AdvisoryFeeAccruedThrough`.

Billing and collection (accepted 2026-12-02, [features/advisory-fee-collection.md](features/advisory-fee-collection.md) §5):

| Type | Kind | Notes |
| --- | --- | --- |
| `AdvisoryFeeCharge` | Aggregate | What one Custodial account owes for the complete billing periods not billed yet: `PeriodFrom`, `PeriodTo`, `Days`, `AverageValue`, `AccruedAmount`, `Amount` (rounded to the currency), the run that billed it, `ChargedAt`; `CollectedAmount` and `WaivedAmount` only rise, with the waiver's person, time and note; `RowVersion`. `Bill(account, rows, runId, decimalPlaces, at)` is the only way to build one and returns none when the amount rounds to 0; `Collect(amount)`; `Waive(by, note, at)` once, all that is unpaid. `Unpaid = Amount − CollectedAmount − WaivedAmount` |
| `AdvisoryFeeAccrual` | Entity | Gains `AdvisoryFeeChargeId`; `MarkBilled(charge)` once, with a charge of its Account whose period holds its day |
| `AdvisoryFeeRun` | Aggregate | Gains `ChargesCreated` and `CollectionsPosted`, set by `Complete` |
| `BillingPeriod` | Static | `LastEndOnOrBefore(date)`: the last day of the latest calendar month that ended on or before the date |
| `AdvisoryFeeRunTrigger` | Enum | Gains `AccountClosure` (2): the fee step of one account closure ([features/advisory-fee-at-closure.md](features/advisory-fee-at-closure.md)) |
| `AdvisoryFeeRun` | Aggregate | Gains `AccountId?`: set if and only if the trigger is `AccountClosure`, and then the run has a person. `Start` takes it and refuses a closure run without an Account or a person, and an Account on another trigger |
| `UnpaidAdvisoryFee` | Static | `At(amount, chargedAt, collections, waivedAmount, waivedAt, instant)`: the unpaid part of a charge at a past instant, 0 before the charge was billed; with an instant after every time of the charge it is the charge's `Unpaid`. Read by fee income ([features/fee-income-report.md](features/fee-income-report.md) R8; accepted 2026-12-10, landed 2026-12-10) |

Invariants: an accrual row has at most one charge, of its own Account; a charge's `Amount` is above 0 and its `AccruedAmount` rounded; `0 ≤ CollectedAmount + WaivedAmount ≤ Amount`; a charge's `CollectedAmount` equals the fees of the fee details that name it; a fee detail names a charge if and only if its kind is `Advisory`; a `Fee` Transaction never takes reserved cash. No domain event beyond `TransactionPosted`.

### 8.30 Performance of an account (accepted — account-performance slice)

Types in `src/Domain/Performance`. Functions with no I/O; nothing is stored and no domain event is raised ([features/account-performance.md](features/account-performance.md)). The performance of a Customer uses the same types on folded inputs: the value of each day is the FX fold of §8.22, and each leg has its value in the reporting currency ([features/customer-performance.md](features/customer-performance.md)).

| Type | Kind | Notes |
| --- | --- | --- |
| `LegEffect` | Enum | `None`, `Flow`, `WithholdingTax`, `AdvisoryFee`, `TradeFee`, `Income`, `ForeignTax`, `Internal`: what a cash leg or a security leg is to a return. `Flow` and `WithholdingTax` are external flows; `AdvisoryFee` is one for the gross figures only. `Internal` is a `Flow` leg of a transfer or a conversion between two Custodial accounts of one Customer: no flow to the Customer, and never in the read of an account |
| `LegEffects` | Static | `OfCash(type, role, taxKind, feeKind, adjustmentReason)`, `OfSecurity(type, adjustmentReason, quantity)`. The type of a Reversal is its original's. The one place that says what a leg is to a return. `ForCustomer(effect, type, otherLegOnCustomer)` turns a `Flow` leg of an `InternalTransfer` or `FxConversion` into `Internal` when its other cash leg is on a Custodial account of the same Customer. The movement of funds under management calls it with "the other cash leg is on another account of the scope", the firm or the Customers of an Adviser: no new rule and no new effect ([features/funds-under-management-report.md](features/funds-under-management-report.md) R8; accepted 2026-12-10, landed 2026-12-10) |
| `ReturnDay`, `ReturnFlow` | Values | A day with the stored total and whether it is complete; a leg with its day, its effect and its signed amount, or none when a security flow has no value. For a Customer the amount is the value in the reporting currency, none also when the currency of the leg is not folded on its day, and the leg carries its Account, its currency and the amount in it |
| `AccountReturn` | Value | `Compute(openingValue, openingComplete, days, flows)`: the sub-periods between complete days, the factor of each (Modified Dietz, money in from the start of its day and money out from the end), the index, the time-weighted return, the money-weighted return, the annualised figures above 365 days and the amounts, net and gross Its amounts also have `Fees`, the advisory fees plus the trade fees, none when either is none ([features/customer-statement.md](features/customer-statement.md) R28, landed 2026-12-08). The movement of funds under management takes the amounts and the contributed value of each day from it for the accounts of a scope, and no return ([features/funds-under-management-report.md](features/funds-under-management-report.md) R10, R18; accepted 2026-12-10, landed 2026-12-10) |
| `MoneyWeightedRate` | Static | `Solve(openingValue, flows, closingValue, dayCount)`: the daily factor at which the opening value and the flows grow to the closing value, by halving between fixed bounds, or none |
| `ReturnMonth`, `ReturnMonths` | Value, static | `ReturnMonths.Of(days)`: one `ReturnMonth` per calendar month, by UTC date, that holds a day of the period: its days, `Through` (its last day that has an index), the value at its end, the money in, the money out and the advisory fees of its days, `Approximate`, and the return of the month and the return to date, net and gross, from the standing index. `AccountReturn` has them as `Months`, and each day of a result has `Contributed`: the value at the start plus the money in less the money out up to the day ([features/performance-report.md](features/performance-report.md) R1–R4) |
| `ReturnStatus`, `ReturnDayStatus` | Enums | `Ok`, `OpeningIncomplete`, `ClosingIncomplete`, `FlowNotValued`, `NoCapital`, `NoSolution`; `Daily`, `Bridged`, `Incomplete`, `NoCapital` |

Invariants: a day has a factor if and only if it is complete and closes a sub-period with capital above 0; a figure exists only with status `Ok`, and none is made from an incomplete total or from a flow with no value; with no external flow and no incomplete day the two returns are equal; a factor and an index have 10 decimals, a return 4 decimals of a percent; an `Internal` leg is in no factor, no money-weighted equation and no amount; a sum of the amounts that holds a leg with no value is none.

### 8.31 Due diligence record (accepted 2026-12-12, landed 2026-12-12 — due-diligence-records slice)

[features/due-diligence-records.md](features/due-diligence-records.md) §5. What a firm holds to know who a Customer is and why the Customer is with the firm. It is beside the `User` and changes nothing of it. The kinds `Company` and `Trust`, a party of the kind `Entity` and related parties are §8.37 (accepted 2026-12-15, landed 2026-12-15).

| Type | Kind | Notes |
| --- | --- | --- |
| `DueDiligenceRecord` | Aggregate, at most one per Customer | Tenant, Customer, `HolderKind`, its submissions and its parties, `RowVersion`. `Open(tenant, customer, holderKind, by, at)` creates it with submission 1 and the Customer party. `Prepare(holderKind, customerParticulars, relationship, by, at)` replaces the content of the submission in preparation. `Missing()` lists what a complete record still lacks |
| `DueDiligenceSubmission` | Entity, child | `Number`, the relationship (`Purpose`, `SourceOfFunds`, `ExpectedDeposits` as `Money?`, `ExpectedActivity`), the particulars of each party, who last wrote it and when. No status in this slice; the status and the decision are §8.33 |
| `DueDiligenceParty` | Entity, child | `PublicId`, `Kind`, `Role`. A person the record is about, not an outside party |
| `PersonParticulars` | Value object | `FirstName`, `MiddleNames`, `FamilyName`, `DateOfBirth`, `Address?`. Middle names need a first name; a date of birth is from 1900-01-01 to the current UTC day |
| `Address` | Value object | 1 to 4 lines and a country code of `Countries` |
| `DueDiligenceRelationship` | Value object | `Purpose`, `SourceOfFunds`, `ExpectedDeposits` (`Money?`), `ExpectedActivity`: the relationship of a submission. Holds R14 to R17 except whether the currency is enabled, which the catalog answers |
| `DueDiligencePersonParticulars` | Entity, child of the submission | The stored particulars of one party in one submission, keyed by the two (the fourth table). `Person` gives them as `PersonParticulars` |
| `DueDiligenceRefusal` | Record | A field and a message that names the field and the rule, never the value: what `PersonParticulars`, `Address` and `DueDiligenceRelationship` refuse, and what the validator reports |
| `HolderKind` | Enum | `Individual`. Reserved, accepted by no write: `Company`, `Trust` |
| `PartyKind`, `PartyRole` | Enums | `Person` (reserved: `Entity`); `Customer` |
| `DueDiligenceItem` | Enum | `FamilyName`, `DateOfBirth`, `Address`, `Purpose`: what `Missing()` names |

Invariants: a Customer has at most one record, of the Customer's Tenant; a record has exactly one party of the role `Customer`, of the kind `Person` for `Individual`; a record has at least one submission, and in this slice exactly one; a submission has one set of particulars per party of the kind `Person`; an address has a country and at least one line; expected deposits have an amount and a currency. No domain event.

### 8.32 Evidence of identity (accepted 2026-12-13, landed 2026-12-14 — due-diligence-evidence slice)

[features/due-diligence-evidence.md](features/due-diligence-evidence.md) §5. What a firm keeps to show how it knew that a party of a due diligence record is who the particulars say. It refers to a `DueDiligenceParty` and reads its particulars; it is not a child of `DueDiligenceRecord`, and its writes do not change that record's row version. Seven more document types and three more names of what a verification verifies are §8.34. The identity checks a verification may rest on, and the link of an electronic one, are §8.38 (accepted 2026-12-16, landed 2026-12-16).

| Type | Kind | Notes |
| --- | --- | --- |
| `IdentityDocument` | Aggregate | Tenant, the party, `Type`, `Description`, `IssuingCountry`, `Number` and its normalised form, `IssueDate`, `ExpiryDate`, `DocumentCertification?`, its files, who recorded it and when, who removed it and when. `Record(…)` writes it once; no method changes a field. `AddFile(…)`. `Remove(by, at)` clears the number, the description, the dates and the certification and removes each file; `RemoveFile(…)`. Both only while no verification rests on it, which the handler tells it. `MaskedNumber()`; `IsExpired(today)` |
| `IdentityDocumentFile` | Entity, child | `PublicId`, `ContentType`, `SizeBytes`, `Sha256`, `StorageKey`, who uploaded it and when, who removed it and when. The bytes are in the document store, not in the database |
| `DocumentCertification` | Value object | `CertifierName`, `Capacity`, `CertifiedOn` |
| `IdentityVerification` | Aggregate | Tenant, the party, the submission it read, `Method`, what it verifies, the name and the date of birth it kept, the documents it rests on, `VerifiedOn`, `Source`, `SourceReference`, `Note`, the verifier's id and name, the time, and the withdrawal. `Record(…)` copies the values from the particulars it is given. `Withdraw(by, at, reason)`. `Covers(particular, PersonParticulars)`: in force, verified that particular, and the value it kept equals the one given |
| `DocumentRead` | Entity, written once | The document, the copy if any, `Kind`, who, when |
| `IdentityDocumentType` | Enum | `Passport`, `TravelDocument`, `NationalIdentityCard`, `DriverLicence`, `FirearmsLicence`, `BirthCertificate`, `CitizenshipCertificate`, `PhotoCard`, `BankDocument`, `GovernmentDocument`, `Other` |
| `VerificationMethod` | Enum | `InPerson`, `CertifiedCopy`, `Electronic`, `Other` |
| `VerifiedParticular` | Enum | `Name`, `DateOfBirth`. Reserved, accepted by no write: `Address` |
| `DocumentReadKind` | Enum | `Number`, `Copy` |

Invariants: a document, a verification and the party they name are of one Tenant and of one record; a removed document has no number, description, date or certification, and each of its files is removed; a document on which a verification rests is not removed and loses no file; a verification verifies at least one particular, keeps a family name when it verifies `Name` and a day when it verifies `DateOfBirth`, and rests only on documents of its own party; a withdrawn verification has who, when and why; `Covers` depends on the verification and the particulars it is given, on no clock and no store. No domain event.

### 8.33 Due diligence decision, gate and restriction (accepted 2026-12-14, landed 2026-12-14 — due-diligence-decision slice)

[features/due-diligence-decision.md](features/due-diligence-decision.md) §5. The decision of a second person on a due diligence record, what a Custodial account waits for, and the mark that stops a Customer. It gives the types of §8.31 a status and adds one aggregate.

| Type | Kind | Notes |
| --- | --- | --- |
| `DueDiligenceRecord` | Aggregate (changed) | Gains `Status`, `ChangeStatus` and `StatusAt`, and the actions `Submit`, `Return`, `Approve`, `Decline`, `StartSubmission` and `Discard`. `Prepare` refuses a current submission that is not in preparation. `CurrentSubmission` is the one with the highest number that is not discarded; `ApprovedSubmission` the approved one with the highest number. `IsReady(unverified)`: nothing missing and nothing unverified `Submit` also keeps the open review reasons as answered, `Return` clears them and `Approve` returns them to close (§8.36) |
| `DueDiligenceSubmission` | Entity (changed) | Gains `Status`; who submitted, returned, decided and discarded it, each with a kept name and a time; the notes; `Level`; the name, the band and the reason of the risk rating; the Adviser of the Customer at the decision; the verifications it rests on |
| `DueDiligenceSubmissionStatus` | Enum | `InPreparation`, `Submitted`, `Approved`, `Declined`, `Discarded`. A record's `Status` uses the first four |
| `DueDiligenceLevel` | Enum | `Standard`. Reserved, accepted by no write: `Enhanced`, `Simplified`. §8.34 opens `Enhanced` |
| `RiskRating`, `RiskBand` | Value object; enum | A name of 1 to 50 characters and a band of `Low`, `Medium` or `High`. `Tenant.RiskRatings` is an ordered list of them (§4.1); `SetRiskRatings` replaces it |
| `CustomerRestriction` | Aggregate | Tenant, Customer, `Reason`, who set it and when, who lifted it, when and the note. `Set(…)`, `Lift(by, at, note)`, `InForce`. A match of a screening hit on a sanctions list also sets one (§8.35) |
| `UnmatchedReason`, `MigrationIssueCode` | Enums (existing) | Each gains `CustomerRestricted` |

Invariants: a record has at most one submission that is in preparation or submitted; a submitted or decided submission has who submitted it and when, and a decided one who decided and when; an approved submission has a level and a rating with its band and its reason, and a declined one a note and none of the three; the person who decided is not the person who submitted; a decided submission never changes; a discarded submission has empty content and a number above 1; a record is `Approved` exactly when it has an approved submission; a Customer has at most one restriction that is not lifted. The gate and the restriction check are Application services that the flows call; the domain of an Account, an order and a transfer does not change. No domain event.

### 8.34 Enhanced due diligence (accepted 2026-12-14, landed 2026-12-14 — due-diligence-enhanced slice)

[features/due-diligence-enhanced.md](features/due-diligence-enhanced.md) §5. The second level of a due diligence record: what a submission holds beyond the standard level, what a verification may verify, and what an approval states. It changes the types of §8.31 to §8.33 and adds no aggregate.

| Type | Kind | Notes |
| --- | --- | --- |
| `DueDiligenceSubmission` | Entity (changed) | Gains `SourceOfWealth`, `Enhanced` (`EnhancedDueDiligence?`, read from one bit column per name) and, on a decision, `ShownIndicators`, null for a decision from before the slice. `PreparedLevel` is `Enhanced` when it has an enhanced part, else `Standard`. `AsksFor(party)` is what its level asks to be verified on a party, which the readers of the current submission call |
| `EnhancedDueDiligence` | Value object | One to four `Circumstances`, a `Reason` of 1 to 1,000 characters, and `Examines`, one or two `ExaminedSource` |
| `EnhancedCircumstance` | Enum | `HighRiskCountry`, `PoliticallyExposedPerson`, `UnusualTransactions`, `AssessedRisk`. Reserved, accepted by no write: `Trust`, `NomineeArrangement` |
| `ExaminedSource` | Enum | `SourceOfWealth`, `SourceOfFunds` |
| `DueDiligenceIndicator` | Enum | `AddressOverseas`, `TaxResidencyOverseas`, `HighRiskRating`. Worked out by a reader in Application; the aggregate keeps the ones it is given at a decision. §8.35 adds `PoliticallyExposedPersonMatch` and `SanctionsMatch` |
| `DueDiligenceLevel` | Enum (changed) | Gains `Enhanced`. `Simplified` stays reserved |
| `DueDiligenceItem` | Enum (changed) | Gains `SourceOfWealth` and `SourceOfFunds`, after `Purpose` |
| `DueDiligenceRecord` | Aggregate (changed) | `Prepare` takes the enhanced part and the source of wealth. `Missing()` names an examined source that is not stated. `AsksFor(party)`: what the level of the current submission asks to be verified. `Approve` refuses a level that is not the level of the submission. `StartSubmission` copies the enhanced part and `Discard` clears it |
| `IdentityDocument`, `IdentityDocumentType`, `DocumentGroup` | Aggregate; enum (changed); enum | Seven more types, the supporting documents: `InvestmentStatement`, `IncomeDocument`, `FinancialAccounts`, `SaleAgreement`, `EstateDocument`, `ProfessionalLetter`, `UtilityDocument`. `Group` is the `DocumentGroup` `Identity` or `Supporting`, from the type (`GroupOf`). A supporting document has a description and no number; its issuing country may be left out |
| `IdentityVerification`, `VerifiedParticular` | Aggregate; enum (changed) | May verify `Address`, `SourceOfWealth` and `SourceOfFunds`; keeps the address and the texts it verified; one that verifies a source has a note. A source is verified only when it is given the relationship, which the handler gives for the Customer party only. `Covers` compares what it kept with the particulars and the relationship it is given; `Unverified` lists, of what a level asks for, what nothing covers |
| `RiskRating` | Value object (changed) | Gains `RequiresEnhanced`, which is the value of the band when it is not stated (`true` for `High` only), so the starting list of `Tenant.Create` has it on `High` only. An approval keeps the name and the band, not the flag |

Invariants: a submission has an enhanced part with at least one circumstance, a reason and at least one examined source, or none; an approved submission has the level `Enhanced` exactly when it has an enhanced part; a verification keeps an address exactly when it verifies `Address` and each source text exactly when it verifies that source; a supporting document that is not removed has a description and no number. Which rating needs the enhanced level and who may approve at it are checked in Application (`ApproveEnhancedPermission`), and the indicators are worked out there (`DueDiligenceIndicators`, from the record and the tax residency). No domain event.

### 8.35 Screening (accepted 2026-12-14, landed 2026-12-15 — due-diligence-screening slice)

[features/due-diligence-screening.md](features/due-diligence-screening.md) §5. The check of a party of a due diligence record against lists of politically exposed persons and of sanctions, and the possible matches a person decides. It refers to a `DueDiligenceParty` and reads its particulars; neither aggregate is a child of `DueDiligenceRecord`, and their writes do not change that record's row version.

| Type | Kind | Notes |
| --- | --- | --- |
| `DueDiligenceScreening` | Aggregate | Tenant, record, party, `Kind`, `Status`, the name and the date of birth it screened with the number of the submission they were read from, `Trigger`, `Connection`, who asked, the attempts and the last failure, the answer (time, reference, `MoreHits`), and for an own search who searched, what and on which day. `RequestOf(…)`, `OwnSearch(…)`, `RecordAttempt`, `Fail(kind)`, `Answer(…)`; `Covers(particulars)`: it is answered and what it kept equals the party's name and date of birth |
| `ScreeningKind`, `ScreeningStatus`, `ScreeningTrigger`, `ScreeningFailure` | Enums | `Provider`, `OwnSearch`; `Pending`, `Answered`; `Submission`, `Repeat`, `Request`; `Unreachable`, `Timeout`, `Unauthorized`, `Unavailable`, `BadResponse`, `InvalidAnswer` |
| `ScreeningHit` | Aggregate | Tenant, record, party, `Kind`, the connection and the outside id (none for an own search), `Status`, its results, its actions, the restriction it set. `Match`, `Dismiss`, `Confirm`, `Reopen`; `SeenAgain(result, screening)` keeps the status when the content and the screened particulars are the same, and reopens it otherwise |
| `ScreeningResult` | Entity, child of a hit | The screening that carried it, and the content as it was given: outside id, kind, name, date of birth, country, list name, detail, score. Written once. The content of a hit is that of its latest result |
| `ScreeningHitAction` | Entity, child of a hit | What was done, who with the kept name (nobody when the platform reopened it), when, the note |
| `ScreeningHitKind`, `ScreeningHitStatus`, `ScreeningHitActionKind` | Enums | `PoliticallyExposedPerson`, `Sanctions`; `Open`, `NotAMatchProposed`, `NotAMatch`, `Match`; `Matched`, `Dismissed`, `Confirmed`, `Reopened` |
| `ScreeningSettings` | Value object | `Connection`, `ApprovalWaits`, `RepeatDays`. `Tenant.Screening` (§4.1); `SetScreening` replaces it |
| `DueDiligenceIndicator` | Enum (changed) | Gains `PoliticallyExposedPersonMatch` and `SanctionsMatch` |
| `DueDiligenceSubmission`, `DueDiligenceRecord` | Entity; aggregate (changed) | A decision keeps `screened` and the two indicators with the others. `Approve` is given whether the record is held by its screening and whether a match as a politically exposed person is met by the level and the circumstance, and refuses |

Invariants: a screening keeps a family name and a date of birth; a `Pending` one is of the kind `Provider` and has no answer; an own search is `Answered` from the start and has no connection and no attempt; a party has at most one hit per connection and outside id; a hit has at least one result; a hit that is `NotAMatch` was dismissed by one person and confirmed by another; only a hit of the kind `Sanctions` names a restriction. A party is screened when a screening covers it and no hit of it is `Open` or `NotAMatchProposed`; that, what holds an approval and the restriction a match sets are worked out in Application (`ScreeningReader`, the decision handlers, the match handler). The port `IScreeningChecks` and the two jobs are in [architecture.md](architecture.md) §6 and §10. No domain event.

### 8.36 Review reasons (accepted 2026-12-15, landed 2026-12-15 — due-diligence-review slice)

[features/due-diligence-review.md](features/due-diligence-review.md) §5. Why an approved due diligence record should be looked at again, and the decision of one person that nothing needs to change. Neither aggregate is a child of `DueDiligenceRecord`, and their writes do not change that record's row version.

| Type | Kind | Notes |
| --- | --- | --- |
| `DueDiligenceReviewReason` | Aggregate | Tenant, record, `Kind`, a fact key (none for a reason a person raised), the approved submission it was raised against, when, who with the kept name (nobody for a reason the check wrote), a note, the detail of its kind, `Status`, and how it was closed: by an approval with its submission, or by a no-update decision. `CloseByApproval(…)`, `CloseByNoUpdate(…)` |
| `ReviewReasonKind`, `ReviewReasonStatus`, `ReviewClosedHow` | Enums | `ScheduledReview`, `TaxResidencyChanged`, `BankAccountName`, `ScreeningMatch`, `EvidenceWithdrawn`, `RiskRatingNotOnList`, `RaisedByPerson`, and `MonitoringAlert`, raised by `RaiseForAlert(…)` when a person closes an alert as not explained (§8.39; accepted 2026-12-16, landed 2026-12-16); `Open`, `Closed`; `Approval`, `NoUpdate` |
| `NoUpdateDecision` | Aggregate | Tenant, record, the approved submission of that moment, who with the kept name, when, the note. `Decide(…)` is given the reasons and refuses one that is not open, and a `ScreeningMatch` whose hit is a match |
| `ReviewSchedule` | Static function | The day of the next review from the day of the last one, the months of the risk rating and, at the enhanced level, the months of the Tenant: the smaller of the two, or none. No clock |
| `AccountNameComparison` | Static function | Whether the account name of a nominated bank account holds a family name, by letters and digits only, without regard to case and diacritics |
| `ReviewSettings` | Value object | `Changes`, `EnhancedReviewMonths`. `Tenant.Review` (§4.1); `SetReview` replaces it |
| `RiskRating` | Value object (changed) | Gains `ReviewMonths`, `null` or 1 to 120 |
| `DueDiligenceSubmission`, `DueDiligenceRecord` | Entity; aggregate (changed) | A submission keeps the reasons it answers. `Submit` takes the open reasons, `Return` clears them, `Approve` returns them to close. A record was last reviewed at the later of its approval and its latest no-update decision |
| `DueDiligenceReviewCheck` | Entity | One row per record: when the platform last checked it |

Invariants: a reason belongs to a record that has an approved submission, and names one; a reason of a kind other than `RaisedByPerson` has a fact key and no person, and a record has at most one reason per kind and fact key; a `RaisedByPerson` reason has a person and a note; a closed reason has how, who and when, and names a submission exactly when an approval closed it and a decision exactly when a no-update decision did; a no-update decision closed at least one reason. A record is due for review while it has an open reason; that, the next review day and who reads which reason are worked out by readers in Application and are not stored. No flow reads any of it. No domain event.

### 8.37 Companies, trusts and related parties (accepted 2026-12-15, landed 2026-12-15 — due-diligence-entities slice)

[features/due-diligence-entities.md](features/due-diligence-entities.md) §5. Who a Customer is when it is not one person, and who is behind it or acts for it. No aggregate is added: the record of §8.31 holds more.

| Type | Kind | Notes |
| --- | --- | --- |
| `HolderKind`, `PartyKind`, `PartyRole` | Enums (changed) | `Individual`, `Company`, `Trust`; `Person`, `Entity`; `Customer`, `Related`. No reserved name |
| `EntityParticulars` | Value object | `LegalName`, `LegalForm`, `Country`, `RegistrationNumber`, `FormedOn`, `Address?`, `Structure`, and for the Customer party of a trust `BeneficiaryClasses` and `CharitableObjects` |
| `PartyStanding` | Value object | What a related party is to the Customer in one submission: `Positions`, `BeneficialOwner`, `ActsOnBehalf`, `Authority`, `HoldsLogin`, `Note`. `UnderDueDiligence`: a beneficial owner or a party that acts on behalf |
| `PartyPosition`, `BeneficialOwnershipBasis` | Enums | `Trustee`, `Settlor`, `Protector`, `Beneficiary`, `Director`, `Shareholder`, `NomineeDirector`, `NomineeShareholder`; `Ownership`, `Control` |
| `DueDiligenceSubmissionParty`, `DueDiligenceEntityParticulars` | Entities, children of a submission | A party in a submission with its standing; the entity particulars of a party in a submission |
| `DueDiligenceRecord` | Aggregate (changed) | `Prepare` takes the kind and every party, keeps a related party by its id, adds one and drops one, and refuses a change of kind after a decision or with evidence on the Customer party. `Missing()` and `MissingOf(party)` by kind and by party; `AsksFor(party)`; `PartiesIn(submission)`, `FormerParties` |
| `EnhancedCircumstance`, `EnhancedDueDiligence` | Enum; value object (changed) | Add `PersonalAssetVehicle` and `NomineeArrangement`; gains `RiskMitigated`, for a trust with no further circumstance |
| `IdentityDocumentType`, `VerifiedParticular`, `IdentityVerification` | Enums; aggregate (changed) | Five entity document types; `Structure` and `Authority`; a verification may be of an entity and keeps a legal name, the values of a structure and an authority |
| `DueDiligenceItem` | Enum (changed) | The names of what a company, a trust and a related party lack |
| `WithholdingRates` | Constants (changed) | The RWT rates and the default of a `Company`; `RatesFor(HolderKind?)` |

Invariants: a record has exactly one party of the role `Customer`, of the kind its kind of holder gives; a submission holds the Customer party and at most 29 related parties, each once; a related party in a submission has a position, a beneficial ownership or an authority to act, and its positions are of the record's kind of holder; a beneficial owner and the holder of the login are persons, at most one party of a submission holds the login, and it acts on behalf; `RiskMitigated` is held only by a trust whose one circumstance is `PersonalAssetVehicle`; the kind of holder does not change once the record has a decision. The platform derives no beneficial owner and holds no share of ownership. No domain event.

### 8.38 Identity checks (accepted 2026-12-16, landed 2026-12-16 — due-diligence-identity-checks slice)

[features/due-diligence-identity-checks.md](features/due-diligence-identity-checks.md) §5. A question that a person of the firm asks the Tenant's identity check provider about one party of a due diligence record, the answer as evidence, and the link of an electronic verification. A check refers to a `DueDiligenceParty` and reads its particulars; it is not a child of `DueDiligenceRecord`, and no write of this section changes that record's row version.

| Type | Kind | Notes |
| --- | --- | --- |
| `DueDiligenceIdentityCheck` | Aggregate | Tenant, record, party, `Status`, the name and the date of birth it checked with the number of the submission they were read from, the document it names (the id, never the number), the consent, `Connection`, `ProviderCountry`, who asked, the attempts and the last failure, the answer (time, reference), its results, the cancellation. `Ask(…)`, `RecordAttempt`, `Fail(kind)`, `Answer(…)`, `Cancel(by, at)`; `IsOf(particulars)`: what it kept equals the party's name and date of birth |
| `IdentityCheckResult` | Entity, child of a check | What one source said, written once: `Position`, `Source`, and `Name`, `DateOfBirth` and `Document`, each an `IdentityCheckOutcome`, with an optional `Detail` |
| `IdentityCheckStatus`, `IdentityCheckOutcome`, `IdentityCheckFailure` | Enums | `Pending`, `Answered`, `Cancelled`; `Matched`, `NotMatched`, `NotChecked`; `Unreachable`, `Timeout`, `Unauthorized`, `Unavailable`, `BadResponse`, `InvalidAnswer` |
| `IdentityCheckConsent` | Value object | `GivenOn`, `How`: the statement of the person who asks |
| `VerificationLink`, `LinkMechanism` | Value object; enum | On an `IdentityVerification` with the method `Electronic`: `Biometric`, `FirstPayment`, `InPersonVisit` or `Other`, a note, and the completion (the day, who with the kept name, when, a note, and for a first payment the Transaction with a copy of its value date, payer name and masked payer account). Open until it is completed; a completion is not undone |
| `IdentityVerification` | Aggregate (changed, §8.32) | Gains the identity checks it rests on and `Link`. `Record(…)` takes both; `CompleteLink(…)` |
| `IdentityDocument` | Aggregate (changed, §8.32) | Not removed while a pending check names it |
| `Tenant` | Aggregate (changed, §4.1) | `IdentityCheckConnection`; `SetIdentityCheckConnection(name)` |

Invariants: a check keeps a family name, a date of birth, a consent, a connection and a country; a `Pending` one has no answer, an `Answered` one a time and a reference, a `Cancelled` one who and when and no result; a result names a source once in its check, and says `NotChecked` for the document of a check that named none; a verification rests only on checks of its own party, and only when it verifies the name or the date of birth; only an electronic verification has a link, and only a link by first payment has a receipt. The platform asks for no check by itself, reads no result and records no verification from an answer. Whether a named check is answered and of the particulars, what a receipt holds and `linkOpen` are worked out in Application. The port `IIdentityChecks` and its job are in [architecture.md](architecture.md) §6 and §10. No domain event.

### 8.39 Account monitoring (accepted 2026-12-16, landed 2026-12-16 — account-monitoring slice)

[features/account-monitoring.md](features/account-monitoring.md) §5. Alerts that put something a Customer did in front of a person of the firm, the rules that raise them, the firm's suspicion records, and the monitoring settings of a Tenant. An alert and a suspicion record belong to a Customer, not to a due diligence record; neither is a child of another aggregate, and no write of this section changes the row version of a Transaction, a withdrawal, a transfer, a record or a Tenant.

| Type | Kind | Notes |
| --- | --- | --- |
| `MonitoringAlert` | Aggregate | Tenant, Customer, `Rule`, a fact key (none for an alert by hand), the subject (a Transaction, a withdrawal or an in-kind transfer; none by hand), the Account, `Band`, the detail as it was found, when, who with the kept name (nobody for an alert the check wrote), `Note`, `Status`, and the closing: outcome, who with the kept name, when, the note. `Raise…(…)` per rule; `Close(outcome, note, by, at)` |
| `MonitoringRule`, `MonitoringAlertStatus`, `AlertOutcome`, `AlertSubjectKind` | Enums | `PayerName`, `ExpectedDeposits`, `InAndOut`, `NewPayee`, `OwnerChange`, `RaisedByPerson`; `Open`, `Closed`; `Explained`, `Unexplained`; `Transaction`, `Withdrawal`, `InKindTransfer` |
| `MonitoringRules` | Static functions | `PayerDiffers`, with `AccountNameComparison` of §8.36; `DepositsExceed`; `InAndOut`; `NewPayee`. The arithmetic of each rule; no clock, no store |
| `MonitoringSettings` | Value object | `Rules`, `ExpectedDepositsPercent`, `InAndOutDays`, `InAndOutPercent`, `NewPayeeDays`, the numbers per band in `BandNumbers`. `For(band)`. `Tenant.Monitoring` (§4.1); `SetMonitoring` replaces it |
| `SuspicionRecord` | Aggregate | Tenant, Customer, `FormedOn`, `Grounds`, the alerts it names, who opened it with the kept name, when, `Status`, and the decision: who with the kept name, when, `ReportedOn`, `Reference`, `Note`. `Open(…)`, `Decide(…)` |
| `SuspicionStatus` | Enum | `Open`, `Reported`, `NotReported` |
| `MonitoringCheckState` | Entity | One row per Tenant: `CheckedThrough`, the time the last complete check started |
| `DueDiligenceReviewReason` | Aggregate (changed, §8.36) | `RaiseForAlert(…)`: a reason of the kind `MonitoringAlert`, whose key is the alert |

Invariants: an alert of a rule other than `RaisedByPerson` has a fact key, a subject and no person, and a `RaisedByPerson` alert has a person, a note and no key or subject; a Customer has at most one alert per rule and fact key; a `Closed` alert has an outcome, a note, who and when; a suspicion record has a day, grounds and who opened it, a `Reported` one a day of the report not before `FormedOn` and a reference, a `NotReported` one a note, and it names only alerts of its own Customer; each number of the settings is within its limits. No flow reads an alert or a suspicion record, and none sets a restriction. The check that writes the alerts and its job are in Application and Infrastructure ([architecture.md](architecture.md) §10). No domain event.

### 8.40 The end of a business relationship, the record of a file made, and record keeping (accepted 2026-12-16, landed 2026-12-17 — due-diligence-file-and-register slice)

[features/due-diligence-file-and-register.md](features/due-diligence-file-and-register.md) §5. The statement that a Customer has left, what the platform keeps of a due diligence file it made, and two numbers of a Tenant. The due diligence file and the Due Diligence Register themselves are documents, not types: each is built from the reads of §8.31 to §8.39 and stores nothing of its own (the register is a catalog row, §11).

| Type | Kind | Notes |
| --- | --- | --- |
| `BusinessRelationshipEnd` | Aggregate | Tenant, Customer, `EndedOn`, `Note`, who stated it with the kept name, when, and the withdrawal: who with the kept name, when, the note. `State(…)`, `Withdraw(by, at, note)`, `InForce` |
| `DueDiligenceFileExport` | Entity, written once | Tenant, Customer, who made the file with the kept name, when, `Reason`, `WithCopies`, `CopiesIncluded`, `CopiesMissing` |
| `RecordKeepingSettings` | Value object | `RetentionYears` (5 to 50), `ReviewOverdueDays` (1 to 365). `KeepUntil(endedOn)`: the day plus the years, in calendar years. `Overdue(dueSince, today)`. No clock. `Tenant.RecordKeeping` (§4.1); `SetRecordKeeping` replaces it |
| `DocumentRead` | Entity (existing, §8.32) | Unchanged. An archive of a file writes rows of the kind `Copy` |

Invariants: a Customer has at most one end that is in force; an end has a day, a note, who stated it and when, and a withdrawn one who, when and a note; a record of a file made has a reason, and counts of copies that are 0 unless it was made with copies. A Customer with an end in force has no `Open` account: the statement checks it and the handlers that open and reopen an account keep it, in Application (`BusinessRelationships`), since an Account does not know an end. The keep-until day and "overdue" are worked out by readers and are not stored. Nothing else reads an end, and nothing is removed by a date. No domain event.

### 8.41 Reliance (accepted and landed 2026-12-17 — due-diligence-reliance slice)

[features/due-diligence-reliance.md](features/due-diligence-reliance.md) §5. The firm's record of an arrangement with another firm under which customer due diligence is done by someone else, a verification that names one, and what the platform keeps of a reliance file it made. The reliance file itself is a document, not a type: it is built from the reads of §8.31 to §8.38 and stores nothing of its own.

| Type | Kind | Notes |
| --- | --- | --- |
| `RelianceArrangement` | Aggregate | Tenant, `Direction` (`Inward`, `Outward`), `Basis` (`ReportingEntity`, `OverseasEquivalent`, `BusinessGroupMember`, `Agent`), `FirmName`, `Country`, `Registration`, `AgreedOn`, `Note`, who wrote it with the kept name and when, and the end: the day, who with the kept name, when, the note. `Create(…)`, `Change(…)`, `End(endedOn, by, at, note)`, `InForce`. The direction and the basis are fixed at the create |
| `IdentityVerification` | Aggregate (existing, §8.32) | `VerificationMethod` gains `Reliance`. Such a verification has the arrangement and the firm name it kept, and the verification records: a request (the day, who with the kept name, when) and a receipt (the day, who with the kept name, when, the note). `RequestRecords(…)`, `ReceiveRecords(…)`, which adds documents the verification then rests on; `RecordsState` (`NotRequested`, `Requested`, `Received`), worked out and not stored |
| `IdentityVerificationDocument` | Entity (existing, §8.32) | Gains whether the document came with the verification records |
| `DueDiligenceReviewReason` | Aggregate (existing, §8.36) | `ReviewReasonKind` gains `RelianceEnded`, with the verification and the arrangement as its detail |
| `DueDiligenceFileExport` | Entity (existing, §8.40) | Gains `Form` (`Whole`, `Reliance`), the arrangement with the firm name it kept, and `RequestedOn` |

Invariants: an arrangement, the verifications and the files that name it are of one Tenant; an `OverseasEquivalent` arrangement is `Inward` and has a country other than `NZ`; an ended arrangement has a day, who, when and a note, and one in force none of the four; a verification has an arrangement and a kept firm name exactly when its method is `Reliance`, and the arrangement is `Inward`; only such a verification has a request or a receipt, and a receipt is not before a request; a file made has an arrangement exactly when its form is `Reliance`, and the arrangement is `Outward`. A verification by reliance covers as any other: nothing reads the state of its records but the reads and the review check. No domain event.


### 8.42 Fact find (accepted and landed 2026-12-22 — fact-finds slice)

[features/fact-finds.md](features/fact-finds.md) §5. What a firm learned about a Customer for its advice, as the Customer said it. It is beside the `User` and the due diligence record of §8.31, and reads and changes neither.

| Type | Kind | Notes |
| --- | --- | --- |
| `FactFind` | Aggregate, at most one per Customer | Tenant, Customer, its versions and its goals, `RowVersion`. `Open(tenant, customer, by, at)` creates it with version 1. `Record(content, by, at)` replaces the content of the working version. `Missing()` lists the parts that hold nothing; `Totals()` sums the lines per currency and kind |
| `FactFindVersion` | Entity, child | `Number`; four parts, each with the day the Customer said it: the situation (its lines, `SavingsPerYear` as `Money?`, a note), the needs, the experience, and what the version says of each goal; who last wrote it and when. `KeptAt`, set once when given advice first rests on it (§8.45) |
| `FactFindLine` | Entity, child of a version | `Position`, `Kind`, `Name`, `Amount` as `Money` |
| `FactFindGoal` | Entity, child of the fact find | `PublicId`. The goal as a thing that stays across versions |
| `FactFindGoalStatement` | Entity, child of a version | The goal, `Position`, `Name`, `Amount` as `Money?`, `TargetDate`, `Importance` |
| `FactFindLineKind` | Enum | `Income`, `Spending`, `Asset`, `Debt` |
| `GoalImportance` | Enum | `Essential`, `Important`, `NiceToHave` |
| `FactFindPart` | Enum | `FinancialSituation`, `Needs`, `Goals`: what `Missing()` names |

Invariants: a Customer has at most one fact find, of the Customer's Tenant; a fact find has at least one version, and in this slice exactly one; a part that holds content has a stated day, and a part with no stated day holds nothing; a situation with a stated day holds a line, savings per year or a note; a goals part with a stated day holds 1 to 20 goals, and a version names a goal at most once and only a goal of its own fact find; an amount has a currency. `Missing()` and `Totals()` read the working version and nothing else. The net worth that the reads show beside a fact find is not part of it. No domain event.

### 8.43 Risk profile (accepted and landed 2026-12-22 — risk-profiles slice)

[features/risk-profiles.md](features/risk-profiles.md) §5. The firm's risk questionnaire, and what a Customer answered to it. It is beside the `User`, the fact find of §8.42 and the due diligence record of §8.31, and reads and changes none of them. A risk profile is not the `RiskRating` of a due diligence decision.

| Type | Kind | Notes |
| --- | --- | --- |
| `RiskQuestionnaireVersion` | Aggregate, never changed once created | Tenant, `Number`, `Name`, its profiles and its questions. `Starting(tenant)` is version 1, the starting questionnaire. `Write(tenant, number, content)` holds the shape. `Outcome(answers)` adds up the scores, reads the profile of the sum, finds the ceiling and gives the worked-out profile |
| `RiskQuestionnaireContent` | Value | What a write carries: the name, the profiles and the questions. `Refusals()` holds the shape with every message; `Starting` is the starting questionnaire |
| `RiskQuestionnaireProfile` | Entity, child of a version | `Position`, `Name`, `Description`, `ScoreFrom` (`int?`): the lowest sum that gives the profile, or none |
| `RiskQuestionnaireQuestion` | Entity, child of a version | `Number`, `Kind`, `Text`, its answers |
| `RiskQuestionnaireAnswer` | Entity, child of a question | `Number`, `Text`, `Score` (`int?`), the profile that is its ceiling, or none |
| `RiskOutcome` | Value object | `Score`, `ScoreProfile`, `Ceiling`, `CeilingFrom`, `WorkedOutProfile` |
| `RiskProfileAssessment` | Aggregate, none, one or many per Customer | Tenant, Customer, the version, the chosen answers, `StatedOn`, the outcome as it was worked out, the profile set, `Reason`, `Note`, who recorded it and when, the withdrawal, `RowVersion`. `Record(…)` creates it whole; `Withdraw(by, at, note)` is its one change. `Departure()` and `AboveCeiling()` are the marks. `RiskQuestionnaireVersion.TakesAnswersOf(statedOn, replacedAt)` says whether answers of a day go to an earlier version: up to the day in New Zealand on which the version after it was written (risk-profiles R21; 2026-12-24) |
| `RiskQuestionKind` | Enum | `Tolerance`, `Capacity` |
| `RiskProfileDeparture` | Enum | `None`, `Lower`, `Higher` |

Invariants: a version belongs to one Tenant, its number is used once there and the numbers have no gap; it has 2 to 10 profiles with names used once and 1 to 40 questions, at least one of them a tolerance question, each with 2 to 6 answers; a tolerance answer has a score and no ceiling, and a capacity answer has no score and a ceiling that is a profile of its own version or none; among the profiles that have a `ScoreFrom` the first has 0 and the values rise with the position; a version that exists is never changed. An assessment and its Customer are of one Tenant, and its version is of that Tenant; it has exactly one answer for each question of its version; its outcome is what `Outcome` gives for its answers; it has a reason exactly when its profile is not its worked-out profile; it is withdrawn at most once, with a person, a time and a note. `Outcome`, `Departure()` and `AboveCeiling()` read the version and the assessment and nothing else. Which assessment of a Customer is the current one is worked out at a read and is not stored. No domain event.

### 8.44 Portfolio purpose and asset categories (accepted and landed 2026-12-23 — portfolio-purpose slice)

[features/portfolio-purpose.md](features/portfolio-purpose.md) §5. What kind of asset an Instrument is, what a firm says a model portfolio is for, and the sum of the two. It adds members to the `Instrument` of §8.4 and to the `Portfolio` of [features/portfolios.md](features/portfolios.md) §5. It reads the list of risk profiles of the current `RiskQuestionnaireVersion` (§8.43) and changes nothing there. No assignment, rebalance or order reads it.

| Type | Kind | Notes |
| --- | --- | --- |
| `AssetCategory` | Enum | `CashAndCashEquivalents = 1`, `NewZealandFixedInterest = 2`, `InternationalFixedInterest = 3`, `AustralasianEquities = 4`, `InternationalEquities = 5`, `ListedProperty = 6`, `UnlistedProperty = 7`, `Commodities = 8`, `Other = 9`. `IsGrowth` for 4 to 7. No value for "not categorised": that is an Instrument with no row |
| `InstrumentAssetCategory` | Entity, child of `Instrument` | `TenantId`, `InstrumentId`, `Category`, `Percent`. Built only by `Instrument`, which passes its `TenantId` down |
| `Instrument.AssetCategories`, `Instrument.AssetCategoryNote` | Members | The rows and one note |
| `Instrument.SetAssetCategories(rows, note)` | Method | Replaces every row and the note. Raises no event |
| `PortfolioSuitedProfile` | Entity, child of `Portfolio` | `TenantId`, `PortfolioId`, `Name`: a risk profile of the firm's list, kept as a name |
| `Portfolio.Description`, `Objective`, `SuitedProfiles`, `PurposeStatedAt` | Members | The purpose, and the time of its last write |
| `Portfolio.PurposeStatedByUserId`, `PurposeStatedByName` | Members | The person of that write, with the name as it was then (accepted and landed 2026-12-25). The id is null for a SystemAdmin, who has no Tenant; both are null while nobody is known |
| `PurposeAuthor` | Value object | `UserId` or null, `Name`: who states a purpose |
| `Portfolio.StatePurpose(description, objective, names, at, by)` | Method | Replaces the three, the time and the person. Raises no event. `Create` takes a purpose too |
| `Portfolio.MatchFor(profileName, currentList)` | Method | → `SuitedProfileMatch`: `NotStated` when no suited profile is on the current list, `Named` when the profile is among them, `NotNamed` otherwise. Nothing calls it before the advice record |
| `SuitedProfileMatch` | Enum | `NotStated`, `Named`, `NotNamed` |
| `AssetMix` | Value object | `Shares` (category and share), `NotCategorised`, `GrowthShare` (`decimal?`). `AssetMix.Of(lines)` takes each target weight with the rows of its Instrument |

Invariants: an Instrument has at most one row per category, each percentage is a whole number from 1 to 100, and with at least one row they add up to 100; an Instrument with an `Other` row has a note, and one with no row has none; a row belongs to the Tenant of its Instrument and a suited profile to the Tenant of its portfolio; a portfolio has at most 10 suited profiles and no name twice without regard to case; `PurposeStatedAt` is set once a purpose was written and is never cleared; the shares of an asset mix and its `NotCategorised` add up to 100, and `GrowthShare` is `null` exactly when `NotCategorised` is above 0; `AssetMix.Of` and `MatchFor` read no clock and no store. That each suited profile is on the firm's list when it is written is held by Application; afterwards the list may change without the portfolio. No domain event.

### 8.45 Advice record (accepted and landed 2026-12-23 — advice-records slice)

[features/advice-records.md](features/advice-records.md) §5. One piece of advice that a person of the firm gave to a Customer, and what it rested on. It is beside the `User`, the fact find of §8.42, the risk profile of §8.43 and the due diligence record of §8.31. It reads the fact find, the current assessment, the portfolios of §8.44 and the accounts when it is given, and it changes one thing outside itself: it marks a version of the fact find as kept.

| Type | Kind | Notes |
| --- | --- | --- |
| `AdviceRecord` | Aggregate, none, one or many per Customer | Tenant, Customer, `Status`, `Title`, the scope (a text, the limits, the day they were explained), `Replaces`, `ChangeFromEarlier`, its recommendations, `OtherAdvice`, the firm's part (`Conflicts`, `ExtraCare`), who last wrote and when, what a give keeps, its decisions, the withdrawal, `RowVersion`. `Open(…)` creates it in preparation; `Write(content, references, by, at)` replaces the content; `Needs(basis)` says what it still needs, and `GiveRefusals(basis, givenOn)` why it cannot be given; `Give(basis, givenOn, channel, by, adviser, at)` fixes it; `Decide(…)` adds a decision; `Withdraw(by, at, note)` |
| `AdviceRecordContent` | Value | What a write carries. `Refusals()` holds the shape with every message |
| `AdviceRecommendation` | Entity, child | `PublicId`, `Position`, the account or none (a new account), `Action`, the portfolio or none, the goals it serves, six texts (reasons, benefits, risks, alternatives, what changes, the reason for a departure); after the give `ProfileMatch`, the portfolio as it was, and the portfolio the account followed |
| `AdviceDecision` | Entity, child | `Outcome`, `DecidedOn`, `Channel`, `Understanding`, `Note`, who recorded it with the name, when. Never changed |
| `AdviceBasis` | Value | What the give is handed, read by Application in its transaction: the working version of the fact find or none, the current assessment with its profile or none, the net worth, and for each recommendation the account's status and Active assignment, the portfolio as its read gives it and the answer of `Portfolio.MatchFor` With goal projections (accepted and landed 2026-12-23) also what each projection gave (§8.47) |
| `AdviceRecordStatus` | Enum | `InPreparation`, `Given`, `Withdrawn` |
| `AdviceAction` | Enum | `Assign`, `Keep`, `Change`, `Remove` |
| `ProfileMatch` | Enum | `Named`, `NotNamed`, `NotStated`, `NoProfile`. `ProfileMatches.Of(match, hasProfile)` maps a `SuitedProfileMatch` |
| `AdviceChannel` | Enum | `InPerson`, `Phone`, `VideoCall`, `Email`, `Post`, `Other` |
| `AdviceOutcome` | Enum | `Accepted`, `Declined`, `AcceptedInPart` |
| `AdviceGap` | Enum | What a record still needs before it is given, on the record and on a recommendation |
| `FactFind`, `FactFindVersion` | Aggregate, entity (§8.42) | `FactFindVersion.KeptAt`. `FactFind.Keep(at)` marks the working version; `FactFind.Record` starts a new version with the same content when the working version is kept |

Invariants: an advice record and its Customer are of one Tenant. A record in preparation keeps nothing of a give and has no decision and no withdrawal. A record that is `Given` or `Withdrawn` has a given day, a channel, a time, a person and an Adviser with their names, a scope with a text and a day that is not after the given day, and a recommendation or other advice; each of its recommendations has reasons and risks, a `Change` and a `Remove` say what changes, a recommendation with the match `NotNamed` has a departure reason, and so has one with `NotStated` that was given after that rule (accepted and landed 2026-12-25), and a recommendation with a portfolio has a profile match and the portfolio as it was. An `Assign` and a `Change` have a portfolio and a `Remove` has none; a recommendation for a new account is an `Assign`; a record names an account at most once. The content of a record that is not in preparation never changes, and its decisions only grow. A record is withdrawn at most once, from `Given`. A record replaces at most one record, of the same Customer. A kept version of a fact find never changes, and a fact find has at most one version that is not kept. `Needs` and `ProfileMatches.Of` read what they are given and nothing else. Whether a given record is replaced is worked out at a read and is not stored. That a named account is the Customer's, that a portfolio is the Tenant's and that a replaced record is in force are held by Application. No domain event.


An assignment that follows advice (accepted and landed 2026-12-23; [features/advice-assignments.md](features/advice-assignments.md) §5) adds to this section, to the `AccountPortfolioAssignment` of the portfolios slice, to the order of §8.16 and to the Tenant:

| Type | Kind | Notes |
| --- | --- | --- |
| `AccountPortfolioAssignment` | Entity (existing) | `RemovedAt`, `RemovedBy`, `RemovalKind`, and its advice lines. `Assign(…, advice)` starts with a line when one is given; `Remove(kind, by, at)`; `LinkAdvice(entry, at)` adds a line to an Active assignment; `AdviceLinesLatestFirst()` has the link first; `AdviceStatus(recommendation)` gives the status of the link |
| `AssignmentAdviceLink` | Entity, child of an assignment | The recommendation or none, `Note`, who added it with the name, when. Never changed. `AdviceLinkEntry` is what a person says of it |
| `RecommendationState` | Value object | A recommendation as it is at a moment: its action and portfolio, whether its record is in force, the given day and the decision. What `AdviceStatus` and `AdviceGate` read |
| `AssignmentRemovalKind` | Enum | `Unassigned`, `Replaced`, `PortfolioDisabled` |
| `AdviceLinkStatus` | Enum | `NoAdvice`, `Follows`, `Differs`, `NotInForce` |
| `AdviceSettings` | Value object, on `Tenant` | `AssignmentNeedsAdvice`, `AdviceMonths` (1 to 120). `Tenant.Advice`, `SetAdvice`; `Create` gives `false` and 12 |
| `AdviceGate` | Static | `Check(settings, recommendation, portfolioId, today)`: nothing, or the first condition of the gate that failed, an `AdviceGateFailure`. A pure function |
| `Order.AdviceRecordId` | Member | The advice record an order names, set at the placement and never changed |

Invariants: a line belongs to one assignment and its Tenant, holds a recommendation, a note or both, is added only to an Active assignment and is never changed or removed; an assignment removed since that spec landed has a time and a kind, and an Active one has neither; `AdviceStatus` and `AdviceGate.Check` read what they are given and nothing else. That a recommendation is of the account's Customer, that its record is in force and that a recommendation for a new account serves one account at a time, and no account that its record has a recommendation for, are held by Application. No domain event is added.


### 8.46 Disclosure for advice (accepted and landed 2026-12-23 — advice-disclosure slice)

Feature spec: [features/advice-disclosure.md](features/advice-disclosure.md) §5. What a firm tells a Customer about itself and its advice, who was given it, and what follows for an advice record.

| Type | Kind | Notes |
| --- | --- | --- |
| `DisclosureStatementVersion` | Aggregate, per Tenant and number | `Number` from 1, `ChangeNote`, its sections, when it was written. `Write(tenantId, content, previous)` takes the next number and sets `ChangedIn` of each section from the version before. Never changed |
| `DisclosureStatementSection` | Entity, child | `Section`, `Text`, `ChangedIn`, the number of the version that last changed the section materially |
| `DisclosureStatementContent` | Value | What a write carries: the texts, the sections a person names as materially changed, the change note. `Refusals()` holds the shape with every message |
| `AdviserStatementVersion` | Aggregate, per Adviser and number | `FinancialAdviser`, `Reliability`, `ChangedIn`, who wrote it with the name, when. Never changed |
| `DisclosureLine` | Aggregate, none, one or many per Customer | `GivenOn`, `Channel`, `InWriting`, `WrittenOffered`, the statement version or none with its sections, the adviser statement version or none with the name kept, `Note`, who recorded it with the name, when; the acknowledgement; the withdrawal. `Record`, `Acknowledge`, `Withdraw` |
| `DisclosureState` | Value | The state of each section, of the adviser statement and of the two stages. `DisclosureStates.Of(statementVersions, adviserVersions, lines, day)` is a pure function, of the moment when it is given no day, and so is `FeeScheduleChangedOn(lines, firstDays)` |
| `DisclosureDays` | Static rule | `Of(moment)`: the day in New Zealand on which a version was written, by `NewZealandTime` (§8.24). `LatestTypedDay(now)`: the day after the current UTC day, the latest day of a line and of an acknowledgement |
| `DisclosureSection` | Enum | `Products`, `Limits`, `Reliability`, `Fees`, `Conflicts`, `Complaints`, `Duties`. `StageOf(section)` |
| `DisclosureStage` | Enum | `NatureAndScope`, `Advice` |
| `SectionState` | Enum | `NotGiven`, `Given`, `Changed` |
| `AdviserStatementState` | Enum | `NoStatement`, `NotGiven`, `Given`, `Changed` |
| `StageState` | Enum | `Complete`, `Incomplete` |
| `DisclosureSettings` | Value object, on `Tenant` | `AdviceNeedsDisclosure`. `Tenant.Disclosure`, `SetDisclosure`; `Create` gives `false` |
| `DisclosureGate` | Static | `Check(settings, onTheDay, now)`: nothing, or a `DisclosureGateFailure`, the part of the gate that failed with the sections it names. A pure function |
| `AdviceRecord.DisclosureState` | Member (§8.45) | The state of the first stage as of the given day, set by the give and never changed; `null` in preparation. `Needs(basis)` returns `AdviceGap.Disclosure` when the setting is on and the stage is `Incomplete` |

Invariants: no version of either kind is changed or deleted, and `ChangedIn` is from 1 to the number of its version; a line and its Customer are of one Tenant, it has a section or an adviser statement, and its sections have a text in its version; `WrittenOffered` is set exactly when `InWriting` is `false`; nothing of a line changes after it is recorded, an acknowledgement is set at most once on a line in force and not before `GivenOn`, and a line is withdrawn at most once; `DisclosureStates.Of` and `DisclosureGate.Check` read what they are given and nothing else. That a version is of the Tenant, that a named Adviser is of the Tenant and that `GivenOn` is not before a version was written are held by Application. No domain event.


### 8.47 Goal projections (accepted and landed 2026-12-23 — goal-projections slice)

Feature spec: [features/goal-projections.md](features/goal-projections.md) §5. What the money that a person counts towards a goal of a Customer may be worth on the goal's day, in today's money, and what a firm assumes to work it out.

| Type | Kind | Notes |
| --- | --- | --- |
| `ProjectionAssumptionsVersion` | Aggregate, per Tenant and number | `Number` from 1, `Basis`, `InflationPercent`, `ContributionGrowthPercent`, `SpendingReturnPercent`, its returns. `Starting(tenantId)` is version 1 with the values of the starting assumptions; `Write(tenantId, number, content, currentProfiles)`. Never changed |
| `ProjectionAssumptionReturn` | Entity, child | `Position`, `ProfileName`, `ReturnPercent`: the return of a year that the firm assumes for a risk profile, by its name |
| `ProjectionAssumptionsContent` | Value | What a write carries. `Refusals(currentProfiles)` holds the shape with every message |
| `GoalProjectionInputs` | Value | The goal, the currency, the accounts that count, the other money, what is added each year, the profile whose return is assumed, the years of spending. `Refusals()` holds the shape with every message |
| `GoalProjection` | Static | `Years(asOf, targetDate)`, and `WorkOut(…)`: the result, or the gaps that stop it. The formulas of clauses 6 and 7 of Schedule 7A in decimal arithmetic. A pure function |
| `GoalProjectionResult` | Value | `AsOf`, `Years`, the starting amount and whether it is complete, the version and the four percentages used, `Projected`, `Comparison`, `Difference`, `Weekly` |
| `ProjectionComparison` | Enum | `NoAmount`, `OtherCurrency`, `Reaches`, `Short` |
| `ProjectionGap` | Enum | `Goal`, `TargetDate`, `Account`, `Return`, `StartingAmount` |
| `AdviceProjection` | Entity, child of `AdviceRecord` (§8.45) | `Position`, the inputs with its accounts; after the give the value of each account and the result. `AdviceRecord.Write` takes the projections, `GiveRefusals` refuses one with a gap, `Give` keeps each result |

Invariants: a version of the assumptions never changes and has a return for a profile at most once; a record names a goal in at most one projection and an account in at most one; a projection of a record in preparation keeps no result, and one of a record that is `Given` or `Withdrawn` keeps one that never changes; a kept result has 1 to 100 years, a starting amount of 0 or more, and a difference exactly when it was compared. No domain event.


### 8.48 Review of advice (accepted and landed 2026-12-24 — advice-review slice)

Feature spec: [features/advice-review.md](features/advice-review.md) §5. Why the advice of a Customer should be looked at again, and what a person of the firm decided.

| Type | Kind | Notes |
| --- | --- | --- |
| `AdviceReviewReason` | Aggregate, none, one or many per Customer | Tenant, Customer, `PublicId`, `Kind`, `FactKey` (`null` for `RaisedByPerson`), the advice record or none, the assignment or none, when, who with the kept name (or nobody), `Note`, the detail of its kind, `Status`, and how it was closed: `ClosedHow`, who with the kept name, when, the advice record or the decision. `Raise…(…)` per kind; `Follow(earlierId)`, the key of a fact whose earlier reason does not count (advice-review R7); `Close(how, by, at, …)`. Never deleted |
| `AdviceReviewReasonKind` | Enum | `ScheduledReview`, `FactFindChanged`, `RiskProfileChanged`, `RiskProfileAge`, `AssessmentWithdrawn`, `SuitedProfilesChanged`, `PortfolioWeightsChanged`, `AssignedWithoutAdvice`, `AdviceNotInForce`, `RaisedByPerson`. A kind is about a record, an assignment, both or the Customer |
| `AdviceReviewReasonStatus` | Enum | `Open`, `Closed` |
| `AdviceReviewClosedHow` | Enum | `NewAdvice`, `AdviceLinked`, `Ended`, `Decision` |
| `NoNewAdviceDecision` | Aggregate | Tenant, Customer, `PublicId`, who with the kept name, when, `Note`, the fact find version or none, the assessment or none. `Decide(…)` is given the reasons, each with whether its assignment still reads `NotInForce`, which it does not close, and whether the Customer has a record that is looked at. Never changed |
| `AdviceReviewSchedule` | Static | `NextOn(lastOn, months)` → a day or none, in calendar months; `LastReviewedOn(givenOn, latestDecisionOn)`. No clock |
| `PortfolioComparison` | Static | `NamesDiffer(kept, today)` and `LinesDiffer(kept, today)`: a portfolio as a recommendation keeps it against the portfolio of today; `KeyOf(…)`, the same for the same set in any order |
| `AdviceReviewSettings` | Value object, on `Tenant` | `ReviewMonths`, `RiskProfileMonths`, `Kinds`. `Tenant.AdviceReview`, `SetAdviceReview`; `Create` gives 12, 36 and three names |
| `AdviceReviewCheck` | Entity | One row per Customer: when the platform last checked |
| `FactFind` (§8.42) | Aggregate (unchanged) | `Keep(at)` is called by the decision too |

Invariants: a reason of a kind other than `RaisedByPerson` has a fact key and no person, and a `RaisedByPerson` reason a person, a note and no key; a Customer has at most one reason per kind and fact key; a reason names an advice record and an assignment as its kind asks; a `Closed` reason has how, who and when, and names an advice record exactly when it was closed by `NewAdvice` and a decision exactly when by `Decision`; the two numbers of the settings are `null` or 1 to 120. The closings are called beside the give and the withdrawal of an `AdviceRecord` (§8.45), the new advice line and the removal of an `AccountPortfolioAssignment`. No domain event.

### 8.49 Managed fund and custody pool (accepted and landed 2026-12-25 — managed-funds slice)

Feature spec: [features/managed-funds.md](features/managed-funds.md) §5, with [ADR 0023](adr/0023-accounts-of-a-managed-fund.md). A managed fund is a record of one Tenant, beside a Customer: a pool of assets that the firm manages and that is not the firm's and not one Customer's. It is not a `User`: it has no login, no Adviser, no due diligence record, no tax profile and no nominated bank account. It owns Accounts. It has no units, no price and no net asset value in this slice.

| Type | Kind | Notes |
| --- | --- | --- |
| `ManagedFund` | Aggregate | Tenant, `Name`, `BaseCurrency`, `StartDate` (`DateOnly`), `SupervisorName?`, `CustodianName?`, `Status`, derived `IsActive`, `RowVersion`. `Open(tenantId, name, baseCurrency, startDate, supervisorName, custodianName)`; `Change(name, startDate, supervisorName, custodianName, hasAccount)`: the start day changes only while the fund has no account, and the base currency never; `Close(hasOpenAccount)`, refused while an account of the fund is Open; `Reopen()`. Close and reopen are idempotent. Never deleted. `ValuedThrough` (`DateOnly?`) and `MarkValued(day)` (§8.50); once a day is valued the start day does not change. With its unit it also has `LaunchPrice` (`decimal?`), `PricedThrough` (`DateOnly?`), `SetUpUnit(launchPrice)` and `MarkPriced(day)` (§8.51; accepted 2026-12-25, landed 2026-12-26) |
| `ManagedFundStatus` | Enum | `Open` (0), `Closed` (1) |
| `Account` (§8.5) | Aggregate (changed) | The owner: `CustomerId` or `ManagedFundId`. `CreateForFund(…)`, `IsFundAccount`, the plain `Close()` of a fund account |
| `ClientMoneyAccount` (§8.8), `SafekeepingAccount` (§8.20) | Aggregates (changed) | `ManagedFundId` (`int?`), set on create and never changed. A row with a fund is a fund bank account or a fund safekeeping account |
| `CustodyPool` | Value object | The pool of a Custodial account, a bank account row or a safekeeping account row: the Tenant and the fund, or no fund for the Customers' pool. Two things are in the same pool when their Tenant and their fund are equal. An External account has none. It is derived, not stored |
| `CustodyRules` (§8.6) | Static (changed) | The owner rule of a conversion and of a transfer beside the custody mode rule. The manual entry matrix does not change |
| `CorporateActionEntitlement` (§8.15) | Entity (changed) | `ReceiptLineId?`, `ReceivedAmount?`; `TakeReceipt(lineId, amount)` for the entitlement of a fund account |
| `Transaction` (§8.6) | Aggregate (changed) | Factory `PostBankInterest(…)`. `PostDividend` takes "no New Zealand tax" for a fund account |
| `StatementLineMatchMethod`, `UnmatchedReason` (§8.9) | Enums (changed) | `Interest` and `NoFundAccount`, each with the next free value |

Custody pools. The Custodial accounts of a Tenant fall into custody pools, and every Custodial account is in exactly one. The **Customers' pool** holds every Custodial account of a Customer, with the client money accounts and the safekeeping accounts of the Tenant. Each managed fund has a pool of its own: its fund accounts, its fund bank accounts and its fund safekeeping accounts. Everything that hangs on one of those outside accounts belongs to its pool: a bank statement line, a feed cursor, an outgoing payment, a trade settlement, a bank reconciliation, a custody movement, a custodian position, a custodian reconciliation. Nothing crosses a pool: a statement line is matched only to an Account, a trade settlement, a payment or a dividend entitlement of its own pool, and an order settles and delivers through the bank account and the safekeeping account of its Account's pool. A rule about what the firm does for its Customers (funds under management, the advisory fee, the interest the firm credits, net worth, account monitoring, the reports about Customers) reads the Customers' pool only; Application has one named query filter for it, and no sum writes `CustodyMode == Custodial` by itself. A fund account is valued by the valuation run (§8.23) and is covered by the ledger check, a ledger replay and the close date (§8.25 to §8.27) as any Account.

Invariants:

- An Account has exactly one owner, of its own Tenant. A fund account is `Custodial` and `Brokerage`.
- A fund has at most one account per currency, Open or Closed.
- A fund's name is unique in its Tenant without regard to case.
- A fund has at most one active fund bank account and at most one active fund safekeeping account per currency. A Tenant has at most one active client money account and one active safekeeping account per currency, as before.
- The leg accounts of a Transaction are in one custody pool, or are all External.
- A fund account has at most one entitlement per corporate action, and an entitlement has at most one receipt.
- A Closed fund has no Open account.

No domain event is added. `AccountOpened`, `AccountClosed` and `AccountReopened` are raised for a fund account as for any Account. Field rules: [features/managed-funds.md](features/managed-funds.md).

### 8.50 Fund valuation (accepted 2026-12-25, landed 2026-12-26 — fund-valuation slice)

Feature spec: [features/fund-valuation.md](features/fund-valuation.md) §5. The stored record of the net asset value of one managed fund for one UTC day, in the fund's base currency: the assets less the liabilities. It reads the stored valuations of the fund's accounts of that day (§8.23) and the dividend entitlements of the fund's accounts (§8.15), and values nothing again. Types in `src/Domain/ManagedFunds`.

| Type | Kind | Notes |
| --- | --- | --- |
| `FundValuation` | Entity | `TenantId`, `ManagedFundId`, `Date`, `BaseCurrency`, `Assets`, `Liabilities`, `NetAssetValue`, `Complete`, `IncompleteLines`, the run that stored it, `ValuedAt` and its lines. `From(fund, day, lines, runId, at)` works out the totals; there is no other way to build one and no method changes one. `long` id, no audit columns, as `StoredValuation` `AssetsOf(lines)`: the sum of the asset side, the base of the management fee (§8.53; accepted 2026-12-26, landed 2026-12-26) |
| `FundValuationLine` | Entity | `Kind`, `AccountId`, the stored valuation it read (`StoredValuationId?`) or the entitlement it read (`CorporateActionEntitlementId?`), `Currency`, `Amount`, `Status`, the rate row (rate, date, source), `Value?`. `ForAccount(storedValuation, fold)` and `ForDividend(entitlement, currency, fold)`. Its side is derived from its kind `AccountId` may be `null` and `FundExpenseId?` is set for an expense: `ForManagementFee(payable)`, `ForExpense(expense, payable)` (§8.53; accepted 2026-12-26, landed 2026-12-26) `PricingErrorId?`: `ForFirmPayment(error, accountId)` (§8.54; accepted 2026-12-27, landed 2026-12-27) |
| `FundValuationLineKind` | Enum | `Account` (0), `DividendReceivable` (1) `ApplicationsReceivable` (2, asset) and `RedemptionsPayable` (3, liability) (§8.52; accepted 2026-12-26, landed 2026-12-26) `ManagementFeePayable` (4) and `ExpensePayable` (5), both liabilities (§8.53; accepted 2026-12-26, landed 2026-12-26) `CompensationReceivable` (6, asset) and `CompensationPayable` (7, liability) (§8.54; accepted 2026-12-27, landed 2026-12-27) `TaxPayable` (8, liability) and `TaxReceivable` (9, asset) (§8.56; accepted 2026-12-28, landed 2026-12-28) |
| `FundValuationLineSide` | Enum | `Asset` (0), `Liability` (1). Not stored. No kind of liability exists yet |
| `FundValuationLineStatus` | Enum | `Counted` (0), `NoRate` (1), `StaleRate` (2) |
| `FundValuationRules` | Static | `Fold(amount, currency, baseCurrency, decimalPlaces, rateRow?, day)`: the same currency or an amount of 0 is counted with no rate; no row is `NoRate`; a row more than `ValuationRules.MaxAgeDays` older than the day is `StaleRate`; else the value is the amount times the rate, rounded to the decimal places of the base currency, away from zero. `ExDay(corporateAction)`: the `exDate` of a `Manual` dividend, the UTC date of `effectiveAt` of a `Feed` dividend. `CountsOn(entitlement, exDay, bookedAt?, day)`: the ex day is on or before the day, the entitlement was not posted by the end of the day, and it is not `NotApplied`. `DividendAmount(entitlement)`: the gross amount less the foreign tax. No I/O |
| `ManagedFund` (§8.49) | Aggregate (changed) | `ValuedThrough` (`DateOnly?`); `MarkValued(day)`: only to the day after `ValuedThrough`, or to `StartDate` when it is `null`. For a fund with a unit it is refused unless `PricedThrough` equals `ValuedThrough`: a fund waits at a held price (§8.51; accepted 2026-12-25, landed 2026-12-26) |
| `ValuationRun` (§8.23) | Aggregate (changed) | The five counts of the fund step: a failed and a waiting fund are among the processed ones, and an incomplete day among the valued ones |

Invariants:

- A `(fund, day)` has at most one fund valuation.
- The fund valuations of a fund cover every day from its start day to `ValuedThrough`, without a gap, and none is after `ValuedThrough`.
- No fund valuation is of a day after the last final day of the moment it was stored.
- A line has a `Value` if and only if it is `Counted`. `NetAssetValue` equals `Assets` minus `Liabilities`, and each total is the sum of the values of the `Counted` lines of its side.
- `Complete` is `true` if and only if `IncompleteLines` is 0.
- An `Account` line names a stored valuation of the same day and of a fund account of the same fund. A `DividendReceivable` line names an entitlement of a fund account of the same fund. A stored valuation and an entitlement have at most one line in one fund valuation.
- A fund valuation is never changed.

No domain event: a fund valuation is not posted and nothing listens to it. Field rules: [features/fund-valuation.md](features/fund-valuation.md).

### 8.51 Fund units: the unit, the unit register and the unit price (accepted 2026-12-25, landed 2026-12-26 — fund-units slice)

Feature spec: [features/fund-units.md](features/fund-units.md) §5. A managed fund has at most one **unit**: an Instrument of its Tenant that the platform creates and prices (§8.4). The **unit register** is the list of lines that issue and cancel units for an Account, and the units on issue are their sum. For each **pricing day** of the fund the platform stores a **unit price**: the net asset value of the day (§8.50) divided by the units on issue at the end of the day before, published as a price row of the unit Instrument or held for a person. Types in `src/Domain/ManagedFunds`.

| Type | Kind | Notes |
| --- | --- | --- |
| `ManagedFund` (§8.49) | Aggregate (changed) | `LaunchPrice` (`decimal?`) and `PricedThrough` (`DateOnly?`). `HasUnit`, `NextDayToPrice` and `WaitsForPrice` are derived. `SetUpUnit(launchPrice, priceDecimals)`: once, on an Open fund; sets `PricedThrough` to `ValuedThrough`. `MarkPriced(day)`: only to the day after `PricedThrough`, or to `StartDate` when it is `null`, and never past `ValuedThrough`. `MarkValued(day)` (§8.50) is refused for a fund with a unit unless `PricedThrough` equals `ValuedThrough` |
| `Instrument` (§8.4) | Aggregate (changed) | `ManagedFundId` (`int?`), `CreateUnit(…)`, `IsFundUnit`, `RenameForFund(name)`; `Rename`, `Disable` and `Enable` are refused for a unit |
| `UnitPricingSettings` | Aggregate | `TenantId`, `ManagedFundId`, `EffectiveFrom` (`DateOnly?`, `null` on the first row), `PricingWeekdays`, `PriceDecimals`, `UnitDecimals`, `PriceMoveLimitPercent`, `RowVersion`. The four fields a person writes are `UnitPricingTerms`. `First(fund, terms)`, `From(fund, effectiveFrom, terms, today)`, `Change(fund, effectiveFrom, terms, today)`; `IsInEffect(today)`; `On(rows, day)`, the row of a day; `IsPricingDay(day)`. A row in effect is never changed |
| `PricingWeekdays` | Value object | A set of 1 to 7 weekdays. `Contains(day)` |
| `UnitRegisterLine` | Entity | `TenantId`, `ManagedFundId`, `AccountId`, `Date`, `Kind`, `Units`, `RecordedAt`. `Issue(...)` and `Cancel(...)`; no method changes one. `long` id, no audit columns. No flow writes one in this slice |
| `UnitRegisterLineKind` | Enum | `Issue` (0), `Cancellation` (1) |
| `UnitRegister` | Static | `UnitsOn(lines, day?)` per Account and `OnIssue(lines, day?)` in all; `Differences(registerUnits, holdingQuantities)`, the register check. No I/O |
| `UnitPrice` | Aggregate | `TenantId`, `ManagedFundId`, `Date`, `Status`, `Basis`, `FundValuationId`, `UnitPricingSettingsId`, `PriceDecimals`, `UnitsOnIssue`, `NetAssetValue`, `WorkedOutPrice?`, `PreviousPrice?`, `PreviousPriceDate?`, `HoldReasons`, `Price?`, `PublishedAt?`, the stated value (figure, price, reason, person, time), the decision (kind, reason, person, time), `ValuationRunId`, `WorkedOutAt`, `RowVersion`. `WorkOut(...)` builds it `Published` or `Held`; `Release(fund, ...)`, `StateValue(...)`, `ApproveStatedValue(by, at)`, `WithdrawStatedValue()` and `PassOver(...)` are the ways out of a held price. Nothing changes a record that is `Published` or `NotPriced` |
| `UnitPriceStatus` | Enum | `Held` (0), `Published` (1), `NotPriced` (2) |
| `UnitPriceBasis` | Enum | `Launch` (0), `NetAssetValue` (1), `StatedValue` (2) |
| `UnitPriceHoldReasons` | Flags enum | `IncompleteValuation` (1), `NoValue` (2), `PriceMove` (4), `RegisterDiffers` (8) `ValueWithoutUnits` (16) (§8.52; accepted 2026-12-26, landed 2026-12-26) |
| `UnitPriceDecisionKind` | Enum | `Released` (0), `StatedValueApproved` (1), `PassedOver` (2) |
| `UnitPriceWayOut` | Enum | `Release`, `StateValue`, `PassOver`: what `UnitPrice.Allowed` lists for a held record. Not stored |
| `UnitPriceRules` | Static | `Price(netAssetValue, units, decimals)`, rounded half away from zero; `MovePercent(price, previous)`; `ExceedsMoveLimit(price, previous, limitPercent)`, which multiplies and never divides; `HoldReasons(...)`. No I/O |
| `ValuationRules` (§8.22) | Static (changed) | `UnitPriceMaxAgeDays = 6` |
| `ValuationRun` (§8.23) | Aggregate (changed) | `AccountsWaiting`, `UnitPricesPublished`, `UnitPricesHeld` |
| `Tenant` (§4.1) | Aggregate (changed) | `ChangeCloseDate` takes the earliest `UnsettledUnitPrice`, the name of a fund and its next day to price, or none |

The order of a valuation run. A run takes three steps: every fund account of the Tenant, then every managed fund with its fund valuation and, for a fund with a unit, the price of each pricing day in the same database transaction, then every other Account. A fund with a unit is taken for a day only when the price of the day before is settled (the day is not a pricing day, or its record is `Published` or `NotPriced`); an Account that holds units is not stored for a day whose price is not settled.

Invariants:

- A fund has at most one unit Instrument, and an Instrument is the unit of at most one fund, of its own Tenant. A unit Instrument is quoted in the base currency of its fund.
- A fund has a launch price if and only if it has a unit.
- A fund has exactly one settings row with no `EffectiveFrom` once it has a unit, and at most one row per `EffectiveFrom`.
- A `(fund, day)` has at most one unit price. A day that is not a pricing day has none.
- A fund has at most one `Held` unit price, and it is of the day after `PricedThrough`.
- `PricedThrough` is `ValuedThrough`, or the day before it.
- A unit price has a `Price` if and only if it is `Published`. A `Published` unit price has exactly one price row of the unit Instrument, of its day, with its price and the source `UnitPrice`; no other price row of a unit Instrument exists.
- A `Published` or `NotPriced` unit price is never changed. A price row of a unit Instrument is never changed.
- The person who approved a stated value is not the person who stated it.
- A register line is never changed. The units of an Account are never below 0 at the end of a day. A line is not dated before the latest pricing day of its fund that has a unit price.
- A register line names a Custodial account of a Customer of the fund's Tenant.

No domain event: a price is read where prices are, and nothing is posted to the ledger by this slice. Field rules: [features/fund-units.md](features/fund-units.md).

### 8.52 Fund dealing: the dealing instruction and the dealing settlement (accepted 2026-12-26, landed 2026-12-26 — fund-dealing slice)

Feature spec: [features/fund-dealing.md](features/fund-dealing.md) §5. An **application** asks for units of a managed fund for an amount of money, and a **redemption** for units to be cancelled against money. Each waits for the unit price of its pricing day (§8.51), and the valuation run deals it at that price: a register line and a Transaction of the Customer's Account. A **dealing settlement** then moves the money of a pricing day between the Customers' pool and the pool of the fund (§8.49), as one payment per direction. Types in `src/Domain/ManagedFunds`.

| Type | Kind | Notes |
| --- | --- | --- |
| `DealingInstruction` | Aggregate | `TenantId`, `ManagedFundId`, `AccountId`, `Kind`, `Form?`, `RequestedAmount?`, `RequestedUnits?`, `PricingDay`, `FirstPricingDay`, `CutOffAt`, `Status`, the deal (`Units?`, `Price?`, `Amount?`, `AllUnits`, `DealtAt?`, `TransactionId?`, `UnitRegisterLineId?`, `DealingSettlementId?`), `RejectedReason?`, who entered and who cancelled it with the times, `Memo?`, `RowVersion`. `EnterApplication(...)`, `EnterRedemption(...)`, `Cancel(by, now)`, `MoveTo(pricingDay)`, the deal of each kind and the rejection. Raises `DealingInstructionDealt` |
| `DealingInstructionKind`, `RedemptionForm`, `DealingInstructionStatus`, `DealingRejectedReason` | Enums | `Application` (0), `Redemption` (1). `Units` (0), `Amount` (1), `All` (2). `Waiting` (0), `Dealt` (1), `Cancelled` (2), `Rejected` (3). `NoUnits` (0) |
| `DealingRules` | Static | The cut-off of a day and the pricing day of an entry; the units of an application, rounded down; the units and the money of a redemption; the reserved units of an Account. No I/O |
| `DealingSettlement` | Aggregate | `TenantId`, `ManagedFundId`, `PricingDay`, `Direction`, `Currency`, `Amount`, the client money account and the fund bank account, `Reference`, `Status`, `Failure?`, `PaidAt?`, `ReceivedAt?`, `RowVersion`. `ForApplications(...)`, `ForRedemptions(...)`, `StartPayment()`, `AwaitCash()`, `MarkPaid(at)`, `MarkReceived(at)`, `FailPayment(failure)`, `PaymentReturned()` `ForCompensation(...)` (§8.54; accepted 2026-12-27, landed 2026-12-27) |
| `DealingDirection`, `DealingSettlementStatus`, `DealingSettlementFailure` | Enums | `Applications` (0), `Redemptions` (1). `AwaitingCash` (0), `AwaitingPayment` (1), `AwaitingReceipt` (2), `PaymentFailed` (3), `Completed` (4). `NoBankAccount` (0), `PaymentRejected` (1), `PaymentReturned` (2) `Compensation` (2) of `DealingDirection` (§8.54; accepted 2026-12-27, landed 2026-12-27) |
| `UnitPricingSettings` (§8.51) | Aggregate (changed) | `CutOffTime` (`TimeOnly`, 02:00 at the start), `MinimumApplicationAmount`, `MinimumHoldingUnits` |
| `UnitRegisterLine` (§8.51) | Entity (changed) | `Reason` (`UnitRegisterLineReason`: `Application` (0), `Redemption` (1)), `DealingInstructionId?`, `TransactionId` |
| `ManagedFund` (§8.49) | Aggregate (changed) | `DealtThrough` (`DateOnly?`), set with `PricedThrough` when the units are set up. `MarkDealt(day)`: only to `PricedThrough`. `MarkValued` and `MarkPriced` are refused unless `DealtThrough` equals `PricedThrough` |
| `ValuationRun` (§8.23) | Aggregate (changed) | `InstructionsDealt`, `InstructionsRejected` |
| `BankReconciliation` (§8.12) | Aggregate (changed) | `OpenDealingSettlementsCount`, `OpenDealingSettlementsAmount` |

Invariants:

- An instruction names a Custodial account of a Customer and a fund of the same Tenant, in the fund's base currency.
- A `Dealt` instruction has units, a price, an amount, one Transaction and one register line, and a dealing settlement if and only if its amount is above 0. No other instruction has any of them. Its price is the `Published` unit price of its pricing day.
- A `Waiting` application reserves its amount as cash of its Account. The reserved units of an Account in a fund are at most the units it holds.
- `DealtThrough` is `PricedThrough` or the day before it. No `Waiting` instruction has a pricing day on or before `DealtThrough`.
- A fund has at most one dealing settlement per pricing day and direction. Its amount is the sum of the amounts of its instructions, and above 0. It has at most one open payment.
- A register line with the reason `Application` or `Redemption` names its instruction.

Field rules: [features/fund-dealing.md](features/fund-dealing.md).

### 8.53 Fund charges: the management fee and the expenses of a fund (accepted 2026-12-26, landed 2026-12-26 — fund-charges slice)

Feature spec: [features/fund-charges.md](features/fund-charges.md) §5. A **fund charge** is what a managed fund is charged for its running: its **management fee**, a dated rate a year on the assets of the fund, or one **fund expense**, an amount for a period of days. Each accrues for every day of the fund in the database transaction of its fund valuation (§8.50), before the unit price (§8.51), and is a liability line until it is paid to the **firm bank account**. Types in `src/Domain/ManagedFunds`, except `FirmBankAccount` in `src/Domain/Entities`.

| Type | Kind | Notes |
| --- | --- | --- |
| `ManagementFeeRate` | Aggregate | `TenantId`, `ManagedFundId`, `EffectiveFrom`, `RatePercent`, `RowVersion`. `From(fund, effectiveFrom, ratePercent, today)`, `Change(...)`, `IsInEffect(today)`, `On(rows, day)`. A row in effect is never changed |
| `FundExpense` | Aggregate | `TenantId`, `ManagedFundId`, `Name`, `Currency`, `Amount`, `From`, `To`, `LastDay`, `DailyAmount`, `Status`, `Memo?`, who entered, approved and stopped it with the times, `StopReason?`, `RowVersion`. `Enter(...)`, `Change(...)`, `Approve(by, today, now)` by another person, `Stop(lastDay, reason, by, today, now)`, `AccruesOn(day)` |
| `FundChargeAccrual` | Entity | `TenantId`, `ManagedFundId`, `Date`, `Kind`, `FundExpenseId?`, `ManagementFeeRateId?`, `FundValuationId`, `Base?`, `RatePercent?`, `Amount`, `Complete`, `AccruedAt`. No method changes one. `long` id, no audit columns |
| `FundChargePayment` | Aggregate | `TenantId`, `ManagedFundId`, `Kind`, `FundExpenseId?`, `PeriodFrom`, `PeriodTo`, `Days`, `AccruedAmount`, `AverageBase?`, `Currency`, `Amount`, the fund bank account and the firm bank account, `Reference`, `Status`, `Failure?`, `PaidAt?`, `FeeTransactionId?`, `RequestedByUserId?`, `ValuationRunId?`, `RowVersion`. `ForManagementFee(...)`, `ForExpense(...)`, `StartPayment(...)`, `WaitForCash()`, `FailNoBankAccount()`, `EnsureCanBePaid()`, `MarkPaid(at, transactionId)`, `RejectPayment()`, `ReturnPayment()` |
| `FirmBankAccount` | Aggregate | `TenantId`, `Currency`, `BankName`, `AccountName`, `AccountNumber`, `IsActive`, `RowVersion`. `Disable()`, `Enable()`. No bank connection, in no custody pool |
| `FundChargeRules` | Static | The fee of a day, the daily amount of an expense, what is payable, the amount of a payment, the billing date. No I/O |
| `FundChargeKind`, `FundExpenseStatus`, `FundChargePaymentStatus`, `FundChargePaymentFailure` | Enums | `ManagementFee` (0), `Expense` (1). `Proposed` (0), `Approved` (1). `AwaitingCash` (0), `AwaitingPayment` (1), `PaymentFailed` (2), `Paid` (3). `NoBankAccount` (0), `PaymentRejected` (1), `PaymentReturned` (2) |
| `ValuationRun` (§8.23) | Aggregate (changed) | `FundChargePayments` |

Invariants:

- A fund has at most one rate per `EffectiveFrom`, and a rate is always written before its first day.
- An `Approved` expense has two different people, the one who entered it and the one who approved it. Its `LastDay` is on or before its `To`.
- A fund has at most one `ManagementFee` accrual per day, and an expense at most one. An accrual row is never changed.
- The amounts of the payments of a charge add up to what the charge has accrued through its latest `PeriodTo`, to the cent, so what is payable is never below 0.
- A fund charge payment has at most one open outgoing payment. It is `Paid` if and only if it has its `Fee` Transaction and the time.
- A `Fee` Transaction of kind `Management` or `FundExpense` is on a fund account in the base currency of its fund, and one of kind `Advisory` on an Account of a Customer.
- A Tenant has at most one active firm bank account per currency.

Field rules: [features/fund-charges.md](features/fund-charges.md).

### 8.54 Pricing errors: a wrong unit price and its compensation (accepted 2026-12-27, landed 2026-12-27 — fund-pricing-errors slice)

Feature spec: [features/fund-pricing-errors.md](features/fund-pricing-errors.md) §5. A **pricing error** is the firm's record that the published unit price (§8.51) of one or more pricing days of a managed fund was wrong. The published price stays; the **correct price** of each day is stored on the error. Two TenantAdmins say whether it is material. A material one is applied by the valuation run, inside the dealing step (§8.52) of the next published pricing day. Types in `src/Domain/ManagedFunds`.

| Type | Kind | Notes |
| --- | --- | --- |
| `PricingError` | Aggregate | `TenantId`, `ManagedFundId`, `Status`, `Cause`, `NoticeText?`, `FoundOn`, `FirstDay`, `LastDay`, `ReachesThreshold`, `Currency`, `MinimumCompensationAmount`, `UnitDecimals`, `FundLoss`, `ManagementFeeExcess`, `FirmPaymentAmount`, the proposal, the people and the times, `AppliedDay?`, `AppliedAt?`, `ValuationRunId?`, the firm compensation payment (reference, status, `ReceivedAt?`, `TransactionId?`), `CorrectedOn?`, `PreventionSteps?`, `RowVersion`. `Record(...)`, `Change(...)`, `Propose(...)`, `Withdraw()`, `Approve(by, now)` by another person, `WriteFollowUp(...)`, `MarkApplied(day, run, now)`, `ReceiveFirmPayment(at, transactionId)`. Raises `PricingErrorApplied` |
| `PricingErrorDay` | Entity | The unit price of the day with its figures, `CorrectNetAssetValue`, `CorrectPrice`, `ErrorPercent`, `ThresholdPercent`, `ReachesThreshold`, `ManagementFeeExcess`, `Live` |
| `PricingErrorDeal` | Entity | A dealt instruction of a day of the error: what the Account held before it, the units and the money as dealt and at the correct price, and the difference |
| `PricingErrorCompensationLine` | Entity | One per Account: `Position`, `LossUnits`, `Loss`, `Units?`, `Amount?`, `BelowMinimum`, `Remedy?`, `TransactionId?`, `UnitRegisterLineId?`, `DealingSettlementId?`, `AppliedAt?`, the payment outside the platform, `RowVersion`. `ApplyUnits(...)`, `ApplyPayment(...)`, `MarkOutsidePlatform(...)`, `AttachSettlement(...)`, `RecordPaymentOutside(...)` |
| `PricingErrorRules` | Static | The correct price and its size, the threshold test, the difference of a deal, a line, the fee excess, the firm's payment, the remedy. No I/O |
| `PricingErrorStatus`, `PricingErrorOutcome`, `CompensationPosition`, `CompensationRemedy`, `FirmPaymentStatus` | Enums | `Draft` (0), `Proposed` (1), `Approved` (2), `Applied` (3), `NotMaterial` (4). `Material` (0), `NotMaterial` (1). `Disadvantaged` (0), `Advantaged` (1), `Unaffected` (2). `Units` (0), `Payment` (1), `OutsidePlatform` (2). `None` (0), `AwaitingReceipt` (1), `Received` (2) |
| `UnitPricingSettings` (§8.51) | Aggregate (changed) | `PricingErrorThresholdPercent` (0.30 at the start), `MinimumCompensationAmount` (0 at the start) |
| `UnitRegisterLine` (§8.51) | Entity (changed) | The reason `PricingErrorCompensation` (2) and `PricingErrorCompensationLineId?` |

Invariants:

- A pricing error has 1 to 366 days, each of a `Published` unit price of its fund that is not on the basis `Launch`. A unit price is the day of at most one pricing error that is not `NotMaterial`.
- The deals of an error are the `Dealt` instructions of its fund whose pricing day is one of its days, each once.
- `FundLoss` is the sum of `−Loss` over the `Advantaged` lines, and `FirmPaymentAmount` is it plus `ManagementFeeExcess`, to the cent.
- The person who approved an error is not the person who proposed it.
- An `Applied` error has a remedy on every `Disadvantaged` line that is not `BelowMinimum`, and on no other. No unit is cancelled and no money is taken for a pricing error.
- A firm compensation payment is `Received` if and only if it has its `TransferIn`.

Field rules: [features/fund-pricing-errors.md](features/fund-pricing-errors.md).

### 8.55 Fund income: the tax settings of a fund and its income of a day (accepted 2026-12-27, landed 2026-12-28 — fund-income slice)

Feature spec: [features/fund-income.md](features/fund-income.md) §5. The **fund tax settings** are the firm's statement of the day from which a managed fund is a multi-rate PIE. From that day the valuation run stores one **fund income** per fund and UTC day, after the fund valuation of the day (§8.50) and in a database transaction of its own: its lines, the assessable income, the deductions, the taxable amount and the credits. It reads what the valuation stored and values nothing again. Types in `src/Domain/ManagedFunds`.

| Type | Kind | Notes |
| --- | --- | --- |
| `FundTaxSettings` | Aggregate | `TenantId`, `ManagedFundId`, `MultiRatePieFrom`, `StatedByUserId`, `StatedAt`, `RowVersion`. `State(fund, multiRatePieFrom, by, today, now)`, `Change(...)`, `IsInEffect(today)`, `EnsurePending(today)`. Only for a fund in NZD, for a day after today and not before the start day. Never changed once in effect |
| `ManagedFund` (§8.49) | Aggregate (changed) | `IncomeThrough` (`DateOnly?`). `MarkIncomeWorkedOut(settings, day)`: only to the day after `IncomeThrough`, or to `MultiRatePieFrom` when it is `null`, and never past `ValuedThrough`. `Change(...)` refuses a start day after `MultiRatePieFrom` |
| `FundIncome` | Entity | `TenantId`, `ManagedFundId`, `Date`, `TaxYear`, `DaysInTaxYear`, `FundValuationId`, `AssessableIncome`, `Deductions`, `NetAmount`, `TaxableAmount`, `NotIncomeAmount`, `ImputationCredits`, `ForeignTaxCredits`, `Complete`, `IncompleteLines`, `ValuationRunId`, `WorkedOutAt`, `Lines`. `From(...)` works out the totals. No method changes one. `long` id, no audit columns |
| `FundIncomeLine` | Entity | One source of the day: the row it read, the Instrument and its FIF treatment as read, the fund account, `SourceAmount?`, the rate row, `Amount?`, and the figures of its kind. `ForHolding(...)`, `ForDividend(...)`, `ForInterest(...)`, `ForDisposal(...)`, `ForCharge(...)` |
| `FundIncomeRules` | Static | The amount of the fair dividend rate periodic method, what a FIF treatment makes of a holding, a dividend and a sale, the fold, the totals. No I/O |
| `FundIncomeLineKind`, `FundIncomeLineStatus`, `FundIncomeLineReason` | Enums | `Holding` (0), `Dividend` (1), `Interest` (2), `Disposal` (3), `ManagementFee` (4), `Expense` (5). `Income` (0), `Deduction` (1), `NotIncome` (2), `NotWorkedOut` (3). `FairDividendRateMethod` (0), `ExcludedShareProceeds` (1), `Treatment` (2), `NotValued` (3), `NoRate` (4) |
| `TaxYear` | Static (changed) | `OfDay(day)`, the tax year of a date as written, and `DaysIn(taxYear)`. The instants of a tax year of a Customer do not change |
| `ValuationRun` (§8.23) | Aggregate (changed) | `FundIncomeDays`, `FundIncomeDaysIncomplete`, `FundsIncomeWaiting` |

Invariants:

- A fund has at most one record of tax settings, and its day is never changed once it has come.
- The fund incomes of a fund are one per day, in order, without a gap, from `MultiRatePieFrom` to `IncomeThrough`, which is never after `ValuedThrough`.
- A fund income and its lines are never changed.
- A dividend entitlement, a Transaction and an accrual row are each in at most one line.
- A line has an `Amount` unless it is `NotWorkedOut`, and a fund income is `Complete` if and only if no line of it is.

Field rules: [features/fund-income.md](features/fund-income.md).

### 8.56 Fund tax: the income of each unit holder and the tax of a quarter (accepted 2026-12-28, landed 2026-12-28 — fund-tax slice)

Feature spec: [features/fund-tax.md](features/fund-tax.md) §5. An **investor rate notice** is the rate a Customer told the firm for the income of a multi-rate PIE. A **fund attribution** shares one fund income (§8.55) among the Accounts that held units at the end of the day before. A **fund tax quarter** is the tax of one fund for one quarter, with a **unit holder tax line** per Account; the valuation run applies it in the dealing step of a pricing day by cancelling or issuing units, and the fund owes Inland Revenue the sum until a TenantAdmin records the payment. Types in `src/Domain/ManagedFunds`, except where a row says otherwise.

| Type | Kind | Notes |
| --- | --- | --- |
| `InvestorRateNotice` | Entity (`src/Domain/Entities`) | `TenantId`, `UserId`, `RatePercent`, `NotifiedOn`, `RecordedByUserId`, `RecordedAt`. `Record(...)` refuses a rate the kind of holder cannot notify, an overseas profile, an IRD number not held and a day after today. Never changed |
| `PrescribedInvestorRates` | Static (`src/Domain/Tax`) | The rates 0, 10.5, 17.5 and 28, the default of 28, the rates of a kind of holder, and the rate of a quarter with its `InvestorRateBasis`: `Notified` (0), `NotNotified` (1), `NoIrdNumber` (2), `NonResident` (3). No I/O |
| `FundAttribution`, `FundAttributionLine` | Entity | One per fund and day: the units on issue, the three figures shared, the attributed and the unattributed amount, and a line per Account with its units and its shares to 8 decimals. `From(...)` works them out. No method changes one. `long` ids, no audit columns |
| `FundTaxQuarter` | Aggregate | `TaxYear`, `Quarter`, `From`, `To`, `Status` (`Held` (0), `Ready` (1), `Applied` (2)), `Complete`, the release, `AppliedDay?`, `Price?`, the totals, `TaxPayable?`, `PaidAmount`, `Outstanding`, `PaymentStatus` (`None` (0), `Due` (1), `Recorded` (2)) with the time at which it was settled, `RowVersion`, `Lines`. `WorkOut(...)`, `Release(...)`, `MarkApplied(...)`, `Settle(...)` |
| `FundTaxPayment` | Aggregate | A line of the fund's bank account that paid tax or brought a refund (R29, R46): `StatementLineId`, `TransactionId`, `Amount`, `Difference` with its reason, who recorded it, and `Parts`, what it settles of each quarter. `Record(...)` |
| `FundTaxLine` | Entity | `AccountId`, `CustomerUserId`, the attributed amount, the rate with its basis and notice, the tax, the credits, `NetTax`, and once applied `Outcome` (`UnitsCancelled` (0), `UnitsIssued` (1), `NothingToAdjust` (2), `ZeroRated` (3), `Exited` (4)), the rate applied, the price, the units before and moved, `Amount` and the Transaction. `Apply(...)`, once |
| `FundTaxRules` | Static | The quarter of a day, the share of a day, the tax and the credits of a line, the exit test, the units to cancel and to issue. No I/O |
| `ManagedFund` (§8.49) | Aggregate (changed) | `AttributedThrough` (`DateOnly?`). `MarkAttributed(...)`: the next day only, and never past `IncomeThrough` |
| `UnitRegisterLine` (§8.51) | Entity (changed) | The reasons `Tax` (3) and `TaxCredit` (4), each naming a tax line. A cancellation of every unit of an Account takes any decimals |
| `PricingErrorDeal` (§8.54) | Entity (changed) | `Kind`: `Instruction` (0), `TaxCancellation` (1), `TaxIssue` (2). It names a dealing instruction or a tax line |
| `Transaction` (§8.6) | Aggregate (changed) | `PostUnitIssue` and `PostUnitCancellation` for a tax line, with no cash leg and the source `FundTax` (18); `PostFundTaxPayment`, a `TransferOut` or a `TransferIn` with the source `FundTaxPayment` (19). Neither source is reversed by hand |
| `ValuationRun` (§8.23) | Aggregate (changed) | `FundAttributionDays`, `FundTaxQuartersWorkedOut`, `FundTaxQuartersHeld`, `FundTaxLinesApplied` |

Invariants:

- A notice is never changed, and has a rate that its Customer's kind of holder could notify when it was recorded.
- The fund attributions of a fund are one per day, in order, without a gap, from `MultiRatePieFrom` to `AttributedThrough`, which is never after `IncomeThrough`; the amounts of the lines and the unattributed amount add up to the taxable amount.
- A fund has at most one fund tax quarter per quarter, worked out only when the one before is `Applied`, and a quarter at most one line per Account.
- A line has an outcome if and only if the tax was applied to it, and `TaxPayable` is the sum of the amounts of the lines. Neither changes afterwards.
- A tax line is named by at most one register line, and a register line with a tax reason names one.

Field rules: [features/fund-tax.md](features/fund-tax.md).

### 8.57 Fund tax statements: the tax year of a unit holder and the figures for Inland Revenue (accepted 2026-12-28, landed 2026-12-28 — fund-tax-statements slice)

Feature spec: [features/fund-tax-statements.md](features/fund-tax-statements.md) §5. A **unit holder tax summary** is the tax lines (§8.56) of one Account in one managed fund for one tax year, summed; a **fund tax year** is the summaries of a fund for a tax year, summed. Both are values worked out on a read and stored nowhere. An **Inland Revenue file** is made from them; the platform keeps a record that it was made, and not the file. Types in `src/Domain/ManagedFunds`, except where a row says otherwise.

| Type | Kind | Notes |
| --- | --- | --- |
| `IrdNumber` | Value object (`src/Domain/Tax`) | Nine digits that pass the check digit Inland Revenue publishes. `TryParse(text)` takes out spaces and hyphens, `Masked()` gives `****1981`. No I/O |
| `UnitHolderTaxSummary` | Value | `From(...)` is the one place that sums tax lines: the income, the tax, the credits used, what was zero-rated, the units, the rates and the lower rates. A line that is `ZeroRated` or `Exited` counts as not taxed |
| `CertificateReference` | Static | The deposit reference of the Account, a hyphen and the tax year |
| `QuarterReturnFigures` | Value | The figures of an `Applied` quarter under the names of Inland Revenue's periodic return, from the fund incomes, the attributions, the tax lines and the fund valuation of the last day |
| `FundTaxYear` | Value | The sums over the summaries of a fund, `Final`, `Through` and `Complete` |
| `UnitHolderParticulars` | Value | The name, the date of birth, the address, the email address and the IRD number of a unit holder as they are now, and what is missing |
| `InlandRevenueFileLayout` | Static | The lines of the three files and the forms of a text, a number, a date and a rate. No I/O |
| `InlandRevenueFile` | Entity | The record of a file made: `Kind` (`PeriodicReturn` (0), `AnnualReconciliation` (1), `InvestorCertificates` (2)), the tax year, the quarter, the period end, the lines, the missing numbers, the SHA-256, who and when. Never changed |
| `FundTaxSettings` (§8.55) | Aggregate (changed) | `IrdNumber?`. `SetIrdNumber(...)`, in every state |
| `FundTaxQuarter` (§8.56) | Aggregate (changed) | `MarkApplied(...)` raises `FundTaxQuarterApplied` |

Invariants:

- A stored IRD number passes the check, and the profile it is on has `IrdNumberHeld` `true`.
- The net tax of a summary is its tax less the credits used, and a zero-rated line adds nothing to either.
- The tax paid of a fund tax year is the sum of the tax liability of its quarters, and the net tax liability of a quarter is its `TaxPayable`.

Field rules: [features/fund-tax-statements.md](features/fund-tax-statements.md).

### 8.58 The fund update: the return of a managed fund and the figures of a quarter (accepted 2026-12-29, landed 2026-12-29 — fund-update slice)

Feature spec: [features/fund-update.md](features/fund-update.md) §5. A **fund return** and the **fund update figures** are values worked out on a read from the published unit prices, the fund valuations, the fund charge accruals, the fund attributions and the applied fund tax quarters (§8.50 to §8.56), and are stored nowhere. Types in `src/Domain/ManagedFunds`.

| Type | Kind | Notes |
| --- | --- | --- |
| `FundPriceSeries` | Value | The `Published` unit prices of a fund by day. `PriceOf(day)`, the latest on or before it; `FirstPriceDay` |
| `FundReturn` | Value | `Of(...)` is the one place that works a fund return out, before tax and after tax, with the pricing errors on the prices it read |
| `ModelUnitHolder` | Value | The walk of one unit at the top rate: the units, the stretches, the foreign tax carried and the tax accrued |
| `FundUpdateQuarter` | Static | The quarter ends of a fund, and `Readiness` with `NoPrice`, `NotDealt` and `NotAttributed` |
| `FundChargesOfYear` | Value | The fund charges of a year to 31 March as percentages of the average net asset value, or an estimate |
| `FundAssetMix`, `FundTopAssets` | Value | The mix by `AssetCategory` with `Unknown`, and the 10 largest assets as shares of the net asset value |
| `RiskIndicator` | Value | The annualised standard deviation of at most 260 weekly returns, and the category it falls in by `Bands` |
| `FundUpdateFigures` | Value | `Of(...)` puts the figures of a quarter end together, with the notes and what is missing |
| `FundUpdateSettings` | Aggregate | The texts of a fund update, at most one record per fund, written in place, with at most five `KeyPersonnel` |
| `FundTargetInvestmentMix` | Aggregate | A dated row of a percentage per `AssetCategory`. The first has no `EffectiveFrom`; a row in effect never changes |
| `FundUpdateRelease` | Entity | The execution of the Fund Update that is the one of a fund and a quarter end. `Replace(now)`, `Withdraw(reason, by, now)`; `IsCurrent` |
| `PrescribedInvestorRates` (§8.56) | Static (changed) | `Top`, 28: the rate of the model unit holder |

Invariants:

- A fund return before tax is the ratio of two published prices, and reads no other figure.
- The units of the model unit holder change only at the end of the applied day of a quarter that is applied on or before the last day of the period.
- The percentages of a target investment mix add up to 100.
- A fund and a quarter end have at most one release that is neither replaced nor withdrawn. A release is never deleted, and its execution never changes.

Field rules: [features/fund-update.md](features/fund-update.md).

### 8.59 The limits of a managed fund: checks, breaches and the last PIE day (accepted 2026-12-29, landed 2026-12-29 — fund-limits slice)

Feature spec: [features/fund-limits.md](features/fund-limits.md) §5. A **fund limit check** is a stored result of a day, one more that [ADR 0022](adr/0022-derived-cost-restated-in-place.md) rule 14 keeps as written. A **limit breach** is a stretch of days that the checks open, continue and end, or one that a person records. Types in `src/Domain/ManagedFunds`.

| Type | Kind | Notes |
| --- | --- | --- |
| `MixLimitRange` | Value | `Min` and `Max` on a row of `FundTargetInvestmentMix` (§8.58), around its `Percent`; a `Percent` of 0 only with a range |
| `PieRequirements` | Static | The numbers of the Act, 20, 20% and 5%, and `IsDisregarded(quarterStart, multiRatePieFrom)` |
| `FundInvestorCount` | Value | The units on issue at the end of a day by Customer: how many investors, the largest one, and those at 5% or more, compared without rounding |
| `FundLimitCheck`, `FundLimitCheckLine` | Aggregate | One per fund and day, with a line per limit: `Inside`, `Outside` or `NotChecked` with a reason. Never changed |
| `FundLimitBreach` | Aggregate | `Open`, `Continue`, `End` by a check; `Record`, `EndByPerson`, `Withdraw` by a person; `Assess` |
| `FundLimitBreachAssessment` | Entity | What a TenantAdmin says of a breach. Never changed; the latest is the current one |
| `PieQuarterEnds` | Static | The quarter ends of a PIE and the state of each requirement, worked out on the read and stored nowhere |
| `FundTaxSettings` (§8.55) | Aggregate (changed) | `MultiRatePieTo`, `StateLastDay(...)`, `HasEnded(today)`, `IsTaxedOn(day)` |
| `ManagedFund` (§8.49) | Aggregate (changed) | `LimitsCheckedThrough` |

Invariants:

- A fund has at most one check per day, the checks have no gap, and a stored check never changes.
- A fund has at most one `Open` measured breach per kind and category. A check opens and ends it, and no person does.
- A recorded breach is ended and withdrawn by a person, and no check does. No breach is deleted.
- An assessment never changes, and its outcome is one of its breach's group.
- `MultiRatePieFrom <= MultiRatePieTo`, and a last PIE day that has passed never changes. No fund income, fund attribution or investor line is for a day after it.

No domain event. Field rules: [features/fund-limits.md](features/fund-limits.md).

## 9. Value objects (Domain assembly; may exist in Phase 1)

| Object | Rules |
| --- | --- |
| `Money` | `Amount` (decimal) + `Currency` (three-letter code). Add/subtract only when currencies match. Cross-currency arithmetic must go through the FX port (no Phase-1 caller). The VO does not depend on `ICurrencyCatalog` and does not round to `DecimalPlaces`. Phase 1 has no money column and no Money HTTP. |
| Currency code | Must resolve in `ICurrencyCatalog`. Entities store the code string, not an enum. |

Phase-1 currency field: `Tenant.ReportingCurrency`. Phase-2 currency field on Instrument: `QuoteCurrency`.

---

## 10. Change log

One row per change. The text of each change is in git (`git log -p -- docs/domain-model.md`); the last commit of the amendment form is the tag `docs-pre-consolidation`.

| Date | Change |
| --- | --- |
| 2026-09-11 | First English draft, aligned with function-plan 2026-09-11 |
| 2026-09-12 – 09-13 | Currencies: the catalog, `Tenant.ReportingCurrency`, `DecimalPlaces`, `Money` in Domain (§4.3, §9) |
| 2026-09-17 | `Account.Type` immutable; which types hold Instruments (§8.1) |
| 2026-09-20 – 09-21 | Instrument aggregate and the ports `IMarketData` / `IFxRate` (§8.4). Account aggregate (§8.5). Boolean flags unified to `IsActive` |
| 2026-09-25 | Transaction + cash leg, [features/posting.md](features/posting.md) (§8.6) |
| 2026-10-12 | Net worth read model, [features/net-worth.md](features/net-worth.md). No Domain type |
| 2026-11-02 | FX rates and instrument prices implement the two ports (§7). Portfolios: `Portfolio`, `PortfolioLine`, `AccountPortfolioAssignment` (§8.2), [features/portfolios.md](features/portfolios.md) |
| 2026-11-08 | Instrument prices come from EODHD, daily at 12:00 UTC (§7) |
| 2026-11-10 | Internal transfers: `InternalTransfer`, `PostInternalTransfer` (§8.6). Leg accounts: the Account is on each leg (§8.6) |
| 2026-11-11 | FX conversions: `FxConversion`, `PostFxConversion`, `TransactionFxDetail`, `AppliedFxRate` (§8.6) |
| 2026-11-15 | Trade fees: `CashLegRole`, `FeeKind`, `TransactionFeeDetail` (§8.6); `TradeFeeSchedule`, `FeeBands` (§8.7) |
| 2026-11-16 | Ledger write guards: `Reverse` and the latest security activity (§8.6) |
| 2026-11-17 | Account custody mode: `CustodyMode` (§8.5). Custody modes: a Custodial account is `Brokerage`, `CustodyRules`, one custody mode per Transaction (§8.5, §8.6) |
| 2026-11-18 | Tenant custody modes (§4.1). External caller numbers: entered fee, `AppliedFxRate` on trades, `PostFxConversionWithAmounts` (§8.6) |
| 2026-11-19 | Transaction source: `TransactionSource`, `TransactionSourceKind` (§8.6). Adjustments: `PostAdjustment`, `TransactionAdjustmentDetail` (§8.6). Simulator: fifth role `SimulatorOperator` (§1, §4, §5) |
| 2026-11-20 | Client money accounts (§8.8, §8.5). Deposit matching (§8.9, §8.6, §8.8). Withdrawals (§8.10, §8.11, §8.5, §8.6, §8.9) |
| 2026-11-21 | Bank returns (§8.9, §8.11). Bank reconciliation (§8.12, §8.9); report scope `Tenant` (§11) |
| 2026-11-22 | Account closure (§8.13, §8.5, §8.6, §8.9). Interest run (§8.14, §8.5, §8.6, §8.9, §8.12). Simulated instruments (§8.4). Corporate actions (§8.15, §8.6, §8.4) |
| 2026-11-23 | Orders (§8.16, §8.6, §8.5, §4.1). Trade settlement (§8.17, §8.9, §8.11, §8.12, §8.16). Rebalances (§8.18, §8.16, §8.6) |
| 2026-11-24 | Migration batches (§8.19, §8.6, §8.9, §8.12). In-kind transfers (§8.20, §8.6, §8.5, §8.16). Dividends (§8.15, §8.6, §8.5, §8.9, §8.12) |
| 2026-11-25 | Adjustment review (§8.21, §8.6). Market data history: `MarketDataRow.IsFinal`, `MarketDataHistoryWindow` (§7) |
| 2026-11-26 | The amendments were folded into §4–§8. No rule changed |
| 2026-11-26 | Account valuation: `LedgerDay`, `AccountPosition`, `ValuationRules`, `ValuationLineStatus`, `BasisChange`, `AccountValuation` (§8.22). No entity or event. [features/account-valuation.md](features/account-valuation.md) |
| 2026-11-26 | Valuation run: `StoredValuation`, `StoredValuationLine`, `ValuationRun`, `ValuationRunTrigger`, `ValuationRules.LastFinalDay` (§8.23); `Account.ValuedThrough` and `MarkValued` (§8.5). No event. [features/valuation-run.md](features/valuation-run.md) |
| 2026-11-26 | Valuation history: `FxFold`, `FoldLine`, `FoldedTotal`, `FoldLineStatus` (§8.22). No entity or event. [features/valuation-history.md](features/valuation-history.md) |
| 2026-11-27 | Income on External accounts: `EnteredTax`, `EnteredTaxes`, `Transaction.PostEnteredDividend` and `PostEnteredInterest`; the dividend detail's amount per share and ex-date optional; `CustodyRules` allows `Dividend` on an External account. No event. [features/external-income.md](features/external-income.md) |
| 2026-11-28 | Tax year events in NZD: `TaxYear`, `LedgerFact`, `TaxEventKind`, `TaxEvent`, `TaxLedger`, `TaxHolding`, `CustomerTaxYear`, `TaxIncompleteReason`, `TaxNotice` (§8.24); `AccountPosition.CutAt` (§8.22). No entity or event. [features/tax-year-events.md](features/tax-year-events.md) |
| 2026-11-28 | Cost in NZD and the threshold test: `FifThreshold`, `TaxCostLedger`, `TaxCost`, `TaxCostStatus`, `TaxCostUnknownCause`, `ThresholdTest`, `ThresholdOutcome`, `ThresholdIncompleteReason`; `TaxNotice.CarriedCost`; `CustomerTaxYear.Threshold` (§8.24). No entity or event. [features/tax-cost-threshold.md](features/tax-cost-threshold.md) |
| 2026-11-28 | FIF income: `FairDividendRate`, `FifIncome`, `TaxHoldingIncome`, `QuickSale`, `FifIncomeStatus`, `FifIncomeReason`, `FifLowerMethod`; `CustomerTaxYear.FifIncome`, `TaxHolding.Income` (§8.24). No entity or event. [features/fif-income.md](features/fif-income.md) |
| 2026-11-28 | FIF report: `NewZealandTime` (§8.24); the catalog row `customer-fif` is data (§11). No entity or event. [features/fif-report.md](features/fif-report.md) |
| 2026-11-28 | Tax year income summary: `TaxInterest`, `TaxYearInterest`, `TaxYearIncome` and its enums, `TaxLedger.BuildInterest`, `CustomerTaxYear.Interest` and `Income` (§8.24); the catalog row `customer-income-summary` is data (§11). No entity or event. [features/income-summary.md](features/income-summary.md) |
| 2026-11-29 | Holding walk and ledger check, [features/ledger-check.md](features/ledger-check.md) (§8.25). §8.6: the release is `AverageCost.Release` |
| 2026-11-29 | Ledger replay, [features/ledger-replay.md](features/ledger-replay.md) (§8.26). §8.6: the second exception to "posted rows are not updated" and `Transaction.RestateReleasedCost` ([ADR 0022](adr/0022-derived-cost-restated-in-place.md)) |
| 2026-11-29 | Backdated entries, [features/backdated-entries.md](features/backdated-entries.md). §8.25: `HoldingWalk.PositionAt`, `HoldingPosition`, `CashWalkResult.FirstBelowZeroFrom`. §8.26: the causes `Entry` and `Reversal` and `LedgerReplay.CauseTransactionId`. §8.6: a hand entry on an External account is posted from the position at its place |
| 2026-11-29 | Reverse in any order, [features/reverse-in-any-order.md](features/reverse-in-any-order.md). §8.6: the invariant on the latest security activity is replaced by the reverse check, and `Reverse` loses its order parameter. §8.16: the meaning of `LaterActivity`. §8.25: `HoldingReverse.Check`, `HoldingReverseCheck`, `CashWalkResult.FirstBelowZeroAfter` |
| 2026-11-30 | Cost on a past day, [features/cost-on-a-past-day.md](features/cost-on-a-past-day.md). §8.22: `ValuationCostStatus`, `PositionCost`, the cost fields of a valuation line and their invariants. §8.23: the cost fields of `StoredValuationLine`. §8.25: `HoldingWalk.WalkAt` and `HoldingLeg.PairBookedAt`. No entity or event |
| 2026-11-30 | Period close, [features/period-close.md](features/period-close.md). §4.1: `Tenant.ClosedThrough` and `ChangeCloseDate`. §8.16: `FillBreakHoldReason.PeriodClosed`. §8.27: `CloseDateChange`, `CloseDateChangeKind`, `ClosedPeriod` |
| 2026-11-30 | Booking on the outside date, [features/outside-date-booking.md](features/outside-date-booking.md). §8.22: `LedgerDay.Last`. §8.26: `LedgerReplayCause.Entry` with no person. §8.28: `OpenDays`, `OutsideDateBooking` |
| 2026-11-30 | Stored valuations of closed days, [features/closed-day-valuations.md](features/closed-day-valuations.md). §4.1: the floor in `Tenant.ChangeCloseDate`. §8.5: `ValuedThrough` and `MarkValued(day, closedThrough)` on both custody modes. §8.23: `ValuationRules.FirstDay` and `LastDay`; a stored valuation of an External account. No entity or event |
| 2026-11-30 | Closed tax year, [features/closed-tax-year.md](features/closed-tax-year.md). §8.24: `CustomerTaxYear.ClosedThrough` and `Closed`. §8.27: `ClosedPeriod.CoversTaxYear`. No entity or event |
| 2026-12-01 | Prices and rates of a closed day, [features/closed-day-market-data.md](features/closed-day-market-data.md). §8.27: `ClosedPeriod.ClosedSince`. No entity or event |
| 2026-12-01 | A held broken trade tried again, [features/broken-trade-retry.md](features/broken-trade-retry.md). §8.16: `OrderFill.RetryBreak`, `Order.RetryBrokenFill`. No entity or event |

---

## 11. Phase 3 — Reports (accepted)

Field rules: [features/reports.md](features/reports.md). Not landed.

| Type | Kind | Notes |
| --- | --- | --- |
| `Report` | Entity (platform catalog) | No TenantId. PublicId + stable Code. Name, Function, Scope (`Customer` \| `Book` \| `Tenant`, nvarchar; `Tenant` from [features/bank-reconciliation.md](features/bank-reconciliation.md)), AllowedTriggers (nvarchar), IsActive. |
| `TenantReport` | Entity | Grant. TenantId + ReportId. Presence of the row configures the report for that tenant. |
| `ReportSchedule` | Entity | Recurring definition. ReportId + TenantId + ParametersJson. IsActive. Cron. ParametersJson may name a `SchedulePeriod` in `period` in place of dates. |
| `SchedulePeriod`, `SchedulePeriods` | Enum, static | `LastMonth`, `LastQuarter`, `LastHalfYear`, `LastYear`. `SchedulePeriods.Resolve(period, runDay)` → the first and the last day of the latest whole calendar period that ended before `runDay`; quarters start on 1 January, 1 April, 1 July and 1 October, half years on 1 January and 1 July. UTC days. Reads no clock and no store ([features/report-schedule-period.md](features/report-schedule-period.md) R3–R7; landed 2026-12-08). |
| `ReportBatch`, `ReportBatchItem`, `ReportBatchStatus` | Entity, entity, enum | Accepted 2026-12-08, landed 2026-12-09 ([features/report-batches.md](features/report-batches.md) §5). One instruction that makes one Customer-scoped report per Customer: the report, the parameters without a Customer, the trigger, the person or the schedule, the start. One item per Customer names the execution made for them; an execution does not name its batch. The status (`Queued`, `Running`, `Completed`, `CompletedWithFailures`, `Failed`) is read from the start and the executions, never stored. |
| `CustomerAutomaticReport`, `AutomaticReports` | Entity, static | Accepted 2026-12-08, landed 2026-12-09 ([features/report-batches.md](features/report-batches.md) R31). Whether a report is on or off for a Customer; `AutomaticReports.DefaultEnabled` is `false` and holds where no choice is stored. |
| `ReportSchedule.EveryCustomer`, `ReportExecution.FailureKind` | Members | Accepted 2026-12-08, landed 2026-12-09. A schedule is for one Customer or for every Customer, set once. A `Failed` execution is `Refused` or `Faulted`. |
| `ReportExecution` | Entity | One run. ReportId, optional ScheduleId, TriggerKind, Status, ParametersJson, AsOf (nullable), TriggeredByUserId, ResultStorageKey, ErrorMessage. |
| `ReportExecution.EventKey`, `ReportTriggerKinds` | Member, constants | Accepted 2026-12-09, landed 2026-12-09 ([features/trade-confirmation.md](features/trade-confirmation.md) R7, R8). The text that names the document an execution was made for by a domain event; set if and only if the trigger kind is `Event`. The trigger kinds are `Manual`, `Scheduled` and `Event`. |

Invariants:

- A tenant can run a report only when `Report.IsActive` is true **and** a `TenantReport` row exists.
- A platform-inactive report is not offered for tenant grant. The tenant grant list omits it. Granting it is rejected.
- Disabling a catalog report (`IsActive` false) revokes every `TenantReport` row for that report (Hangfire recurring jobs removed; schedule and execution rows stay; schedule `IsActive` is unchanged). Re-enabling the catalog does not recreate any grants.
- Removing `"scheduled"` from `AllowedTriggers` disables every `ReportSchedule` for that report (IsActive false + Hangfire RemoveIfExists). Rows stay. Grants are not revoked. Adding `"scheduled"` does not re-enable those schedules.
- Scope selects the policy pair (`reports.customer.*`, `reports.book.*` or `reports.tenant.*`).
- AllowedTriggers gates manual / scheduled / event.
- A schedule and an execution each reference exactly one Report.
- An execution has an event key if and only if its trigger kind is `Event`. Among the executions of a Tenant and a report that are not `Failed`, an event key is unique, so an event delivered twice makes one execution ([features/trade-confirmation.md](features/trade-confirmation.md) R7; accepted 2026-12-09, landed 2026-12-09).
- An execution holds dates and never a schedule period: the recurring job turns the period of its schedule into the dates of that run ([features/report-schedule-period.md](features/report-schedule-period.md) R17, R18; landed 2026-12-08).
- ParametersJson is a bound snapshot (max 8 KB, known fields only).
- ResultStorageKey is a relative key (`{tenantPublicId}/{executionPublicId}.pdf`) or null. Absolute paths are not stored.
- Adviser Balances `asOf` is server-set when the execution is created. Not a client field. The FIF Report and the Tax Year Income Summary have no `asOf`.
- A fourth catalog row, `customer-fif` ([features/fif-report.md](features/fif-report.md)), is data, not a type. So is a fifth, `customer-income-summary` ([features/income-summary.md](features/income-summary.md)), and a sixth, `customer-performance` ([features/performance-report.md](features/performance-report.md)), and a seventh, `customer-statement` ([features/customer-statement.md](features/customer-statement.md), landed 2026-12-08). So is `funds-under-management`, scope `Tenant`, manual and scheduled, no `asOf` ([features/funds-under-management-report.md](features/funds-under-management-report.md); accepted 2026-12-10, landed 2026-12-10); the movement it prints is a read and no entity. So is `fee-income`, scope `Tenant`, manual and scheduled, no `asOf` ([features/fee-income-report.md](features/fee-income-report.md); accepted 2026-12-10, landed 2026-12-10); fee income is a read and no entity. So is `custodian-reconciliation`, scope `Tenant`, manual and scheduled, no `asOf` ([features/custodian-reconciliation-report.md](features/custodian-reconciliation-report.md); accepted 2026-12-11, landed 2026-12-11); the run it prints is the stored custodian reconciliation of §8.20, which it does not change. A twelfth catalog row, `due-diligence-register`, scope `Tenant`, manual and scheduled, no `asOf` ([features/due-diligence-file-and-register.md](features/due-diligence-file-and-register.md); accepted 2026-12-16, landed 2026-12-17), is data too: it prints the Customers of a Tenant with the state of their due diligence records (§8.31 to §8.40) and changes none.
- Platform IsActive is writable by SystemAdmin (`PUT /reports/{id}`, `tenants.manage`). Disable cascades a full revoke of tenant grants.

Generator registry maps Report Code / PublicId to `IReportGenerator`. Hangfire entry point is fixed. PDF is QuestPDF. Shared volume via Aspire.

---

## 12. Change log (Reports)

| Date | Change |
| --- | --- |
| 2026-10-26 | Catalog IsActive write + cascade revoke. Disable removes all TenantReports for the report (Hangfire cleaned; schedule/execution rows stay). Re-enable restores no grants. |
| 2026-10-26 | Tenant grant list omits platform-inactive reports. Granting an inactive catalog report is rejected. `GET /reports/catalog` lists every catalog row for SystemAdmin. |
| 2026-11-21 | Third report scope `Tenant` (policies `reports.tenant.*`, TenantAdmin only) and report `bank-reconciliation` ([features/bank-reconciliation.md](features/bank-reconciliation.md)). |
| 2026-11-28 | Fourth catalog row `customer-fif`, scope `Customer`, manual only, no `asOf` ([features/fif-report.md](features/fif-report.md)). No type. |
| 2026-11-28 | Fifth catalog row `customer-income-summary`, scope `Customer`, manual only, no `asOf` ([features/income-summary.md](features/income-summary.md)). No type. |
| 2026-12-06 | Sixth catalog row `customer-performance`, scope `Customer`, manual only, no `asOf` ([features/performance-report.md](features/performance-report.md)). No type. |
| 2026-12-01 | Advisory fee schedule, accrual and run (§8.29); `Account.AdvisoryFeeAccruedThrough` (§8.5); `OpenDays.First` takes it (§8.28) ([features/advisory-fee-accrual.md](features/advisory-fee-accrual.md)) |
| 2026-12-02 | Advisory fee charge, `BillingPeriod`, the accrual's charge and the run's counts (§8.29); `TransactionType.Fee`, `FeeKind.Advisory`, source kind `AdvisoryFeeRun`, `AvailableCash` with the unpaid advisory fee, reconciliation kind `AdvisoryFees` ([features/advisory-fee-collection.md](features/advisory-fee-collection.md)) |
| 2026-12-02 | The advisory fee step of an account closure: `AdvisoryFeeRunTrigger.AccountClosure` and `AdvisoryFeeRun.AccountId` (§8.29); `AccountClosure.AdvisoryFeeCollected` and `AdvisoryFeeWaived` (§8.13) ([features/advisory-fee-at-closure.md](features/advisory-fee-at-closure.md)) |
| 2026-12-05 | Performance of an account (§8.30): `LegEffects`, `AccountReturn`, `MoneyWeightedRate` and their values ([features/account-performance.md](features/account-performance.md)) |
| 2026-12-05 | Performance of a Customer (§8.30, §8.22): `LegEffect.Internal`, `LegEffects.ForCustomer`, `FxFold.ValueOf`; `AccountReturn.Compute` on folded inputs ([features/customer-performance.md](features/customer-performance.md)) |
| 2026-12-06 | The months of a period and the contributed value of a day (§8.30): `ReturnMonth`, `ReturnMonths.Of`, `AccountReturn.Months`, `ReturnDayResult.Contributed`. No entity or event ([features/performance-report.md](features/performance-report.md)) |
| 2026-12-08 | A period in a report schedule (§11): `SchedulePeriod`, `SchedulePeriods.Resolve`; an execution holds dates only. Accepted, not landed. No entity or event ([features/report-schedule-period.md](features/report-schedule-period.md)) |
| 2026-12-08 | Customer statement (§4.1, §8.30, §11): `FirmDetails` on `Tenant` with `SetFirmDetails`; `Fees` on the amounts of `AccountReturn`; a seventh catalog row `customer-statement`, scope `Customer`, manual and scheduled, no `asOf`. Accepted, not landed. No entity or event ([features/customer-statement.md](features/customer-statement.md)) |
| 2026-12-08 | Report batches (§11): `ReportBatch`, `ReportBatchItem`, `ReportBatchStatus`; `CustomerAutomaticReport` with the default off; `EveryCustomer` on a schedule; `FailureKind` on an execution. Accepted, not landed. No event ([features/report-batches.md](features/report-batches.md)) |
| 2026-12-09 | Trade confirmation (§6, §11): the domain events `OrderFillPosted` and `OrderFillBroken`, raised by `Order`, with values only; `EventKey` on an execution and the trigger kind `Event`; an eighth catalog row `customer-trade-confirmation`, scope `Customer`, made by an event only, no `asOf`. Accepted, not landed. No entity ([features/trade-confirmation.md](features/trade-confirmation.md)) |
| 2026-12-10 | Funds under management report (§8.30, §11): the rule of an internal movement is read for the accounts of a scope, and the amounts of `AccountReturn` are taken for a scope; a ninth catalog row `funds-under-management`, scope `Tenant`, manual and scheduled, no `asOf`. Accepted, not landed. No type, entity or event ([features/funds-under-management-report.md](features/funds-under-management-report.md)) |
| 2026-12-10 | Fee income report (§8.29, §11): `UnpaidAdvisoryFee`, the unpaid part of an advisory fee charge at a past instant; a tenth catalog row `fee-income`, scope `Tenant`, manual and scheduled, no `asOf`. Accepted, not landed. No entity or event ([features/fee-income-report.md](features/fee-income-report.md)) |
| 2026-12-11 | Custodian reconciliation report (§11): an eleventh catalog row `custodian-reconciliation`, scope `Tenant`, manual and scheduled, no `asOf`; it prints a stored custodian reconciliation. Accepted, not landed. No entity or event ([features/custodian-reconciliation-report.md](features/custodian-reconciliation-report.md)) |
| 2026-12-12 | Due diligence record (§7, §8.31): `DueDiligenceRecord` with `DueDiligenceSubmission` and `DueDiligenceParty`, `PersonParticulars`, `Address`, `HolderKind`, `PartyKind`, `PartyRole`, `DueDiligenceItem`. Accepted, and landed on that day with three more types: `DueDiligenceRelationship`, `DueDiligencePersonParticulars` and `DueDiligenceRefusal`. No event ([features/due-diligence-records.md](features/due-diligence-records.md)) |
| 2026-12-13 | Evidence of identity (§7, §8.32): `IdentityDocument` with `IdentityDocumentFile` and `DocumentCertification`, `IdentityVerification`, `DocumentRead`, `IdentityDocumentType`, `VerificationMethod`, `VerifiedParticular`, `DocumentReadKind`. Accepted, not landed. No event ([features/due-diligence-evidence.md](features/due-diligence-evidence.md)) |
| 2026-12-14 | Evidence of identity landed (§8.32). Two types more than the spec named: `IdentityVerificationDocument`, the row of a document a verification rests on, and `EvidenceDays`, the bounds of a typed day. No invariant changed |
| 2026-12-14 | Due diligence decision (§4.1, §7, §8.33): the status and the actions of `DueDiligenceRecord` and `DueDiligenceSubmission`, `DueDiligenceSubmissionStatus`, `DueDiligenceLevel`, `RiskRating`, `RiskBand`, `Tenant.RiskRatings`, `CustomerRestriction`, and `CustomerRestricted` on two enums. Accepted, not landed. No event ([features/due-diligence-decision.md](features/due-diligence-decision.md)) |
| 2026-12-14 | Due diligence decision landed (§8.33). Four types more than the spec named: `DueDiligenceActor`, a person with the name of that moment, which every action of a record takes; `DueDiligenceStatusException`, a refusal of the status; `DueDiligenceSubmissionVerification`, a verification a submission rests on; `TenantRiskRating`, a stored row of the list of a Tenant. `MigrationAccountState` gains `CustomerRestricted`. No invariant changed |
| 2026-12-14 | Enhanced due diligence (§7, §8.32, §8.33, §8.34): the enhanced part of a `DueDiligenceSubmission`, `EnhancedDueDiligence`, `EnhancedCircumstance`, `ExaminedSource`, `DueDiligenceIndicator`, `DueDiligenceLevel.Enhanced`, seven more `IdentityDocumentType` values, three more `VerifiedParticular` values, `RiskRating.RequiresEnhanced`. Accepted, not landed. No aggregate and no event ([features/due-diligence-enhanced.md](features/due-diligence-enhanced.md)) |
| 2026-12-14 | Enhanced due diligence landed (§8.34): `DocumentGroup` and `PreparedLevel`, `AsksFor` and `ShownIndicators` on `DueDiligenceSubmission`, the relationship a verification of a source is given, and the flag of a risk rating that is the value of its band when not stated, as built |
| 2026-12-14 | Screening (§4.1, §7, §8.33, §8.34, §8.35): `DueDiligenceScreening`, `ScreeningHit` with `ScreeningResult` and `ScreeningHitAction`, their enums, `ScreeningSettings` and `Tenant.Screening`, two more `DueDiligenceIndicator` values, and `screened` on a decision. Accepted, not landed. No event ([features/due-diligence-screening.md](features/due-diligence-screening.md)) |
| 2026-12-15 | Screening landed (§8.35; [features/due-diligence-screening.md](features/due-diligence-screening.md)): the types as §8.35 names them, with `ScreenedParticulars`, `ScreeningEntry` and `ApprovalScreening` beside them and `ScreeningHoldException`, which an approval throws after its status and four-eyes checks. No rule changed |
| 2026-12-15 | Review reasons (§4.1, §7, §8.33, §8.36): `DueDiligenceReviewReason`, `NoUpdateDecision`, their enums, `ReviewSchedule`, `AccountNameComparison`, `ReviewSettings` and `Tenant.Review`, `ReviewMonths` on a risk rating, and the reasons a submission answers. Accepted, not landed. No event ([features/due-diligence-review.md](features/due-diligence-review.md)) |
| 2026-12-15 | Review reasons landed (§8.36; [features/due-diligence-review.md](features/due-diligence-review.md)): the types as §8.36 names them, with `DueDiligenceSubmissionReviewReason` for what a submission answers and `DueDiligenceRecord.LastReviewedAt`. No rule changed |
| 2026-12-15 | Companies, trusts and related parties (§7, §8.31, §8.37): the kinds `Company` and `Trust`, the party kind `Entity` and the role `Related`, `EntityParticulars`, `PartyStanding` with its positions and bases, the parties of a submission, two circumstances and `RiskMitigated`, five document types, `Structure` and `Authority` on a verification, and the RWT rates of a company. Accepted, not landed. No aggregate and no event ([features/due-diligence-entities.md](features/due-diligence-entities.md)) |
| 2026-12-15 | Companies, trusts and related parties landed (§8.37; [features/due-diligence-entities.md](features/due-diligence-entities.md)): the types as §8.37 names them, with `DueDiligencePartyEntry` for an entry of a write, `PartyParticulars` for what a verification reads of a party, `PlannedEntityCustomer` in the rich seed, and `DueDiligenceRecord.AccountNamesOf` for R35. No rule changed |
| 2026-12-16 | Identity checks (§4.1, §7, §8.32, §8.38): `DueDiligenceIdentityCheck` with `IdentityCheckResult`, their enums and `IdentityCheckConsent`; `VerificationLink` and `LinkMechanism` on `IdentityVerification`, which may rest on identity checks; `Tenant.IdentityCheckConnection`. Accepted, not landed. No event ([features/due-diligence-identity-checks.md](features/due-diligence-identity-checks.md)) |
| 2026-12-16 | Identity checks landed (§8.38; [features/due-diligence-identity-checks.md](features/due-diligence-identity-checks.md)): the types as §8.38 names them, with `IdentityCheckFinding` for a result as it is given to a check, `IdentityVerificationIdentityCheck` for a check a verification rests on, and `LinkStatement`, `LinkCompletion` and `LinkReceipt` beside `VerificationLink`. A check keeps its particulars as `ScreenedParticulars`, the name and the date of birth a screening keeps |
| 2026-12-16 | Account monitoring (§4.1, §7, §8.36, §8.39): `MonitoringAlert`, `SuspicionRecord`, their enums, `MonitoringRules`, `MonitoringSettings` and `Tenant.Monitoring`, `MonitoringCheckState`, and the kind `MonitoringAlert` of a review reason. [features/account-monitoring.md](features/account-monitoring.md) (accepted 2026-12-16, landed 2026-12-17) |
| 2026-12-16 | Account monitoring landed (§8.39; [features/account-monitoring.md](features/account-monitoring.md)): the types as §8.39 names them, with `TenantMonitoringSettings` as the stored row of the settings, `SuspicionRecordAlert` for the alerts a record names, `BandNumbers` for the numbers of a band, and `SuspicionRecordRefusal` for a refusal at its field. No rule changed |
| 2026-12-16 | The due diligence file and the register (§4.1, §7, §8.40, §11): `BusinessRelationshipEnd`, `DueDiligenceFileExport`, `RecordKeepingSettings` and `Tenant.RecordKeeping`; a twelfth catalog row `due-diligence-register`. No event. [features/due-diligence-file-and-register.md](features/due-diligence-file-and-register.md) (accepted 2026-12-16, landed 2026-12-17) |
| 2026-12-17 | The due diligence file and the register landed (§8.40; [features/due-diligence-file-and-register.md](features/due-diligence-file-and-register.md)): the types as §8.40 names them, with `TenantRecordKeepingSettings` as the stored row of the settings of a Tenant; `RecordKeepingSettings` holds `KeepUntil`, `IsOverdue` and `DueDays` |
| 2026-12-17 | The compliance role (§4.1, §4.2, §5): `UserRole.ComplianceOfficer`, the shape of such a person and the guard of the last Active one; `Tenant.ComplianceReserved` with `ReserveCompliance` and `ReleaseCompliance`. No new type, table or event ([features/compliance-role.md](features/compliance-role.md)). Accepted, landed 2026-12-17 |
| 2026-12-17 | The compliance role landed (§4.1, §4.2, §5; [features/compliance-role.md](features/compliance-role.md)): `UserRole.ComplianceOfficer = 5`; `User.DisableComplianceOfficer(lastActiveWhileReserved)` with its sentence `LastOfficerMessage`; `Tenant.ComplianceReserved` with `ReserveCompliance(hasActiveOfficer)` and `ReleaseCompliance()`. No new type, table or event |
| 2026-12-17 | Due diligence done by someone else (§8.41): `RelianceArrangement` with `RelianceDirection` and `RelianceBasis`; `VerificationMethod.Reliance`, the arrangement and the verification records on `IdentityVerification`; `ReviewReasonKind.RelianceEnded`; the form of a `DueDiligenceFileExport`. No event ([features/due-diligence-reliance.md](features/due-diligence-reliance.md)). Accepted, not landed |
| 2026-12-17 | Due diligence done by someone else landed (§8.41; [features/due-diligence-reliance.md](features/due-diligence-reliance.md)): `RelianceArrangement` (`Create`, `Change`, `End`, `RefusalsOf`, `ChangeRefusalsOf`, `EndRefusalsOf`; `InForce` and `Status`, worked out from the end, with `RelianceArrangementStatus`); `IdentityVerification` keeps `RelianceArrangementId` and `RelianceFirmName` and the request and receipt of its records (`RequestRecords`, `ReceiveRecords`, `RecordsState`); `IdentityVerificationDocument.WithRecords`; `DueDiligenceReviewReason.RaiseRelianceEnded`; `DueDiligenceFileExport.RecordReliance` with `Form`. No event |
| 2026-12-22 | Fact find (§8.42): `FactFind` with `FactFindVersion`, `FactFindLine`, `FactFindGoal` and `FactFindGoalStatement`; `FactFindLineKind`, `GoalImportance`, `FactFindPart`. Accepted, not landed. No event ([features/fact-finds.md](features/fact-finds.md)) |
| 2026-12-22 | The fact find landed (§8.42; [features/fact-finds.md](features/fact-finds.md)) as written. What a write carries is `FactFindContent`, whose `Refusals()` holds the shape of the four parts; `FactFind.GoalIdRefusal` refuses an id that is no goal of the fact find. A new order of the goals takes positions no stored row has |
| 2026-12-22 | Risk profile (§8.43): `RiskQuestionnaireVersion` with `RiskQuestionnaireProfile`, `RiskQuestionnaireQuestion` and `RiskQuestionnaireAnswer`; `RiskQuestionnaireContent`, `RiskOutcome`; `RiskProfileAssessment`; `RiskQuestionKind`, `RiskProfileDeparture`. Accepted, not landed. No event ([features/risk-profiles.md](features/risk-profiles.md)) |
| 2026-12-22 | The risk profile landed (§8.43; [features/risk-profiles.md](features/risk-profiles.md)) as written. `RiskQuestionnaireVersion.AnswersRefusal` and `RiskProfileAssessment.Refusals` say what cannot be recorded, each with its field and its message (`RiskProfileRefusal`); `Record` throws on the same refusals |
| 2026-12-23 | Portfolio purpose and asset categories (§8.44, with pointers in §8.4): `AssetCategory`, `InstrumentAssetCategory` and `Instrument.SetAssetCategories`; `PortfolioSuitedProfile`, `Portfolio.StatePurpose` and `MatchFor`, `SuitedProfileMatch`; `AssetMix`. Accepted, not landed. No event ([features/portfolio-purpose.md](features/portfolio-purpose.md)) |
| 2026-12-23 | The portfolio purpose and the asset categories landed (§8.44; [features/portfolio-purpose.md](features/portfolio-purpose.md)) as written. `Instrument.AssetCategoryRefusals` and `Portfolio.PurposeRefusals` say what cannot be stated, each with its field and its message; the two methods throw on the same refusals |
| 2026-12-23 | Advice record (§8.45, with `KeptAt` in §8.42): `AdviceRecord` with `AdviceRecommendation` and `AdviceDecision`; `AdviceRecordContent`, `AdviceBasis`; `AdviceRecordStatus`, `AdviceAction`, `ProfileMatch`, `AdviceChannel`, `AdviceOutcome`, `AdviceGap`; `FactFind.Keep` and a fact find with more than one version. Accepted, not landed. No event ([features/advice-records.md](features/advice-records.md)) |
| 2026-12-23 | An assignment that follows advice (§8.45): the advice lines of `AccountPortfolioAssignment` with `AssignmentAdviceLink`, its removal with `AssignmentRemovalKind`, `AdviceLinkStatus`, `AdviceSettings` on `Tenant`, `AdviceGate`, `Order.AdviceRecordId`. Accepted, not landed. No event ([features/advice-assignments.md](features/advice-assignments.md)) |
| 2026-12-23 | The advice record landed (§8.45; [features/advice-records.md](features/advice-records.md)) as written. What a record still needs is a list of `AdviceNeed`, each an `AdviceGap` with the field and the message that a give answers; `Needs` is on the record and on a recommendation. `FactFind.Record` takes the goals that advice in preparation names, and keeps their rows |
| 2026-12-23 | An assignment that follows advice landed (§8.45; [features/advice-assignments.md](features/advice-assignments.md)) as written, with `RecommendationState`, `AdviceLinkEntry` and `AdviceGateFailure` |
| 2026-12-23 | Disclosure for advice (§8.46): `DisclosureStatementVersion` with its sections, `AdviserStatementVersion`, `DisclosureLine`, `DisclosureState` with five enums, `DisclosureSettings` on `Tenant`, `DisclosureGate`; §8.45: `AdviceRecord.DisclosureState` and `AdviceGap.Disclosure`. Accepted, not landed. No event ([features/advice-disclosure.md](features/advice-disclosure.md)) |
| 2026-12-23 | The advice document (§6, §8.45, §11): the domain event `AdviceRecordGiven`, raised by `AdviceRecord.Give`, with values only; a thirteenth catalog row `customer-advice-document`, scope `Customer`, made by an event only; the event side of a report says whether it reads the choice of a Customer. No entity and no member of an entity. Accepted, not landed ([features/advice-document.md](features/advice-document.md)) |
| 2026-12-23 | Disclosure for advice landed (§8.46; [features/advice-disclosure.md](features/advice-disclosure.md)) as written, with `AdviserStatementContent`, `DisclosureLineContent` and `DisclosureGateFailure` |
| 2026-12-23 | The advice document landed (§6, §8.45, §11; [features/advice-document.md](features/advice-document.md)) as written |
| 2026-12-23 | Goal projections (§8.47): `ProjectionAssumptionsVersion` with its returns, `GoalProjectionInputs`, `GoalProjection`, `GoalProjectionResult`, `ProjectionComparison`, `ProjectionGap`; §8.45: `AdviceProjection`, a child of `AdviceRecord`, and what `AdviceBasis` carries. Accepted, not landed. No event ([features/goal-projections.md](features/goal-projections.md)) |
| 2026-12-23 | Goal projections landed (§8.45, §8.47; [features/goal-projections.md](features/goal-projections.md)). `ProjectionAssumptionsVersion.Write` takes the current list of risk profiles too |
| 2026-12-24 | Review of advice (§8.48): `AdviceReviewReason` with three enums, `NoNewAdviceDecision`, `AdviceReviewSchedule`, `PortfolioComparison`, `AdviceReviewCheck`, `AdviceReviewSettings` on `Tenant` (§4.1). Accepted, not landed. No event ([features/advice-review.md](features/advice-review.md)) |
| 2026-12-24 | Review of advice landed (§4.1, §8.48; [features/advice-review.md](features/advice-review.md)) |
| 2026-12-24 | §8.48: a closed advice review reason that does not count for its fact, and a no-new-advice decision that does not close a reason of an assignment which still holds ([features/advice-review.md](features/advice-review.md) R7, R29) |
| 2026-12-24 | §8.46: `DisclosureDays`. A version of a disclosure statement or of an adviser statement counts from the day in New Zealand on which it was written, and no longer from the UTC day ([features/advice-disclosure.md](features/advice-disclosure.md) R18, R29) |
| 2026-12-24 | §8.43: `RiskQuestionnaireVersion.TakesAnswersOf`, an earlier version takes answers up to the day in New Zealand on which the next was written ([features/risk-profiles.md](features/risk-profiles.md) R21). §8.45: a recommendation for a new account serves one account at a time ([features/advice-assignments.md](features/advice-assignments.md) R6, R7) |
| 2026-12-25 | §8.44: `Portfolio` keeps the person who stated its purpose, `PurposeAuthor`. The advice record: a recommendation with the match `NotStated` needs a reason, as one with `NotNamed` does ([features/portfolio-purpose.md](features/portfolio-purpose.md) R20, [features/advice-records.md](features/advice-records.md) R23) |
| 2026-12-25 | Managed funds (§8.49, with §8.1 to §8.3, §8.5, §8.6, §8.8, §8.9, §8.12, §8.15, §8.20): `ManagedFund` with `ManagedFundStatus`; the owner of an `Account`, a Customer or a managed fund, with `CreateForFund` and `IsFundAccount`; `CustodyPool`, derived; `ManagedFundId` on `ClientMoneyAccount` and `SafekeepingAccount`; the receipt of a fund account's `CorporateActionEntitlement`; `Transaction.PostBankInterest`; the owner rule in `CustodyRules`; the match method `Interest` and the unmatched reason `NoFundAccount`. No domain event. Accepted and landed ([features/managed-funds.md](features/managed-funds.md), [ADR 0023](adr/0023-accounts-of-a-managed-fund.md)) |
| 2026-12-25 | Fund valuation (§8.50, with §8.23 and §8.49): `FundValuation` and `FundValuationLine`, with the enums `FundValuationLineKind`, `FundValuationLineSide` and `FundValuationLineStatus`, and `FundValuationRules`; `ValuedThrough` and `MarkValued` on `ManagedFund`; five counts more on `ValuationRun`. No domain event. Accepted, landed 2026-12-26 ([features/fund-valuation.md](features/fund-valuation.md)) |
| 2026-12-25 | Fund units (§8.51, with §8.4, §8.22, §8.23, §8.49 and §8.50): the unit of a managed fund as an `Instrument` with `ManagedFundId`; `UnitPricingSettings` with `PricingWeekdays`; `UnitRegisterLine` with `UnitRegisterLineKind` and `UnitRegister`; `UnitPrice` with `UnitPriceStatus`, `UnitPriceBasis`, `UnitPriceHoldReasons`, `UnitPriceDecisionKind` and `UnitPriceRules`; `LaunchPrice`, `PricedThrough`, `SetUpUnit` and `MarkPriced` on `ManagedFund`, and the guard on `MarkValued`; `UnitPriceMaxAgeDays`; three counts more on `ValuationRun`. Accepted, landed 2026-12-26 ([features/fund-units.md](features/fund-units.md)) |
| 2026-12-26 | Fund units landed: the signatures of §8.4 and §8.51 as built, `UnitPriceWayOut`, `UnsettledUnitPrice` and the last parameter of `Tenant.ChangeCloseDate` (§4.1) |
| 2026-12-26 | Fund dealing (§8.52, with §6, §8.6, §8.9, §8.11, §8.12, §8.23, §8.49, §8.50 and §8.51): `DealingInstruction`, `DealingSettlement` and `DealingRules` with their enums; two Transaction types with `TransactionUnitDealingDetail`; two source kinds, one payment kind, one match method, one unmatched reason, one reconciliation item kind, two kinds of a fund valuation line and one hold reason; `DealtThrough` and `MarkDealt`; three fields on the pricing settings; the reason and the source of a register line; the domain event `DealingInstructionDealt`. Accepted, landed 2026-12-26 ([features/fund-dealing.md](features/fund-dealing.md)) |
| 2026-12-26 | Fund charges (§8.53, with §8.6, §8.9, §8.11, §8.23 and §8.50): `ManagementFeeRate`, `FundExpense`, `FundChargeAccrual`, `FundChargePayment` and `FirmBankAccount` with their enums, and `FundChargeRules`; two fee kinds, one source kind, one payment kind, one match method and two kinds of a fund valuation line, which name no fund account; `AssetsOf`; `PostFundCharge`; one count more on `ValuationRun`. No domain event. Accepted, landed 2026-12-26 ([features/fund-charges.md](features/fund-charges.md)) |
| 2026-12-27 | Pricing errors (§8.54, with §6, §8.6, §8.9, §8.23, §8.50 to §8.52): `PricingError` with its days, deals and compensation lines, their enums and `PricingErrorRules`; the Transaction type `UnitCompensation`, two source kinds, one match method, one direction of a dealing settlement, one reason of a register line and two kinds of a fund valuation line; two fields on the pricing settings; one count on `ValuationRun`; the domain event `PricingErrorApplied`. Accepted, landed 2026-12-27 ([features/fund-pricing-errors.md](features/fund-pricing-errors.md)) |
| 2026-12-27 | The income of a managed fund (§8.55, with §8.23 and §8.49): `FundTaxSettings`, `FundIncome` and `FundIncomeLine` with their enums, and `FundIncomeRules`; `IncomeThrough` on `ManagedFund`; `TaxYear.OfDay` and `DaysIn`; three counts on `ValuationRun`. No domain event. Accepted 2026-12-27, landed 2026-12-28 ([features/fund-income.md](features/fund-income.md)) |
| 2026-12-28 | The tax of the unit holders of a managed fund (§8.56, with §8.6, §8.9, §8.23, §8.49 to §8.51 and §8.54): `InvestorRateNotice` and `PrescribedInvestorRates`; `FundAttribution`, `FundTaxQuarter` and `FundTaxLine` with their enums, and `FundTaxRules`; `AttributedThrough` on `ManagedFund`; two reasons of a register line, two source kinds, one match method, two kinds of a fund valuation line and the kind of a pricing error deal; four counts on `ValuationRun`. No domain event. Accepted 2026-12-28, landed 2026-12-28 ([features/fund-tax.md](features/fund-tax.md)) |
| 2026-12-28 | The tax year of a unit holder and the figures for Inland Revenue (§8.57, with §6, §8.55, §8.56 and `CustomerTaxProfile`): `IrdNumber`; `UnitHolderTaxSummary`, `FundTaxYear`, `QuarterReturnFigures`, `UnitHolderParticulars` and `InlandRevenueFileLayout`, all worked out and stored nowhere; the entity `InlandRevenueFile`; an IRD number on the tax profile of a Customer and on the tax settings of a fund; the domain event `FundTaxQuarterApplied`. Accepted 2026-12-28, landed 2026-12-28 ([features/fund-tax-statements.md](features/fund-tax-statements.md)) |
| 2026-12-29 | The fund update of a managed fund (§8.58, with §8.56): `FundPriceSeries`, `FundReturn`, `ModelUnitHolder`, `FundUpdateQuarter`, `FundChargesOfYear`, `FundAssetMix`, `FundTopAssets`, `RiskIndicator` and `FundUpdateFigures`, all worked out and stored nowhere; the aggregates `FundUpdateSettings` and `FundTargetInvestmentMix`; the entity `FundUpdateRelease`; `PrescribedInvestorRates.Top`. No domain event. Accepted 2026-12-29, landed 2026-12-29 ([features/fund-update.md](features/fund-update.md)) |
| 2026-12-29 | The limits of a managed fund (§8.59, with §8.49, §8.55 and §8.58): `FundLimitCheck`, `FundLimitBreach` with its assessments, `FundInvestorCount`, `PieRequirements`, `PieQuarterEnds` and `MixLimitRange`; `MultiRatePieTo` on the fund tax settings. No domain event. Accepted 2026-12-29, landed 2026-12-29 ([features/fund-limits.md](features/fund-limits.md)) |
| 2027-01-02 | The end of a dividend (§8.15): `ProposeEnd`, `WithdrawEnd` and `End` on `CorporateAction`, `EntitlementReason.Ended`, `DividendPool` ([features/dividends.md](features/dividends.md) §4.14) |
| 2027-01-02 | `FundTaxPayment` with its parts (§8.56): a line of the bank settles a part of a fund tax quarter, a whole one or several, and may have a difference. `FundTaxQuarter` keeps `PaidAmount` in the place of the line and the Transaction ([features/fund-tax.md](features/fund-tax.md) R29, R46) |
