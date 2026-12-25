---
title: "ADR 0010: Instrument is an in-database catalog"
status: accepted
language: en
date: 2026-08-31
updated: 2026-12-25
related:
  - 0009-currencies-catalog.md
  - 0011-ledger-cash-holdings-reversal.md
  - 0013-roles-authorization-single-user-table.md
  - ../function-plan.md
  - ../features/instrument-tax-attributes.md
  - ../features/portfolio-purpose.md
  - ../features/fund-units.md
  - ../domain-model.md
  - ../features/instruments.md
---

# ADR 0010: Instrument is an in-database catalog

Status: accepted

Feature contract: [features/instruments.md](../features/instruments.md). This ADR records why the catalog looks like this. Do not implement from this file alone.

## Context

Free-text name/symbol on a holding cannot be de-duplicated and cannot attach a quote. The catalog is a tenant table so an Adviser can create rows without a platform master-data team.

## Decision

- `Instruments` is the first Phase-2 ledger table (`0010_instruments.sql`).
- **Tenant catalog.** A holding (later) stores `InstrumentId` only.
- `Symbol` is the instrument code (unique CI per tenant, including disabled). `Name` is the display name (duplicates allowed).
- No `Isin`, `Exchange`, `InstrumentKind`, or price column in this slice. Price lives on `IMarketData`, not on the row.
- An Adviser may create and read. Update / disable / enable is TenantAdmin or SystemAdmin. Customer has no policy. SystemAdmin list/create takes the tenant PublicId.
- `QuoteCurrency` is immutable after create. Cost currency equals quote currency (no second column).
- `IMarketData.TryGetPrice` and `IFxRate.GetRate` ship with this slice. Same-currency FX is 1. Cross-currency is never treated as 1. Infrastructure now reads local tables (`InstrumentPrices` / `FxRates`); see [features/instrument-prices.md](../features/instrument-prices.md) and [features/fx-rates.md](../features/fx-rates.md).

## Alternatives considered

| Option | Why not |
| --- | --- |
| Keep free-text symbols | No mark-to-market, no corporate actions |
| Global ISIN master data | Not needed; prices are keyed by `InstrumentId` via `IMarketData` |
| Platform-level catalog | Harder isolation and “Adviser may create” |
| Price column on `Instruments` | Second write path; prices change; conflicts with `IMarketData` |
| ISIN / Exchange now | Optional later ALTER; this slice does not consume them |
| SystemAdmin 403 on ledger APIs | Back Office / Scalar must manage any tenant |

## Consequences

Instruments come before accounts and holdings. Later slices must not store a free-text symbol on a holding. Port implementations read local caches (EODHD for prices, Frankfurter for FX); request paths do not call vendors.

## Amendment 2026-11-27: tax attributes on the catalog

[features/instrument-tax-attributes.md](../features/instrument-tax-attributes.md) adds two tax attributes to the catalog: `Instruments.IssuerCountry` (an ISO 3166-1 alpha-2 code, optional) and the table `InstrumentFifTreatments` (one FIF treatment per Instrument and tax year), in script `0061_instrument_tax_attributes.sql`. They stay the Tenant's: each Tenant classifies its own rows by hand, and nothing is shared between Tenants. ISIN, exchange and kind stay out, as decided above.

## Amendment 2026-12-23: asset categories on the catalog

[features/portfolio-purpose.md](../features/portfolio-purpose.md) (accepted and landed 2026-12-23) adds asset categories to the catalog: the table `InstrumentAssetCategories`, rows of one of nine fixed categories with a percentage, and `Instruments.AssetCategoryNote`, in the script `0096_portfolio_purpose.sql`. They say what kind of asset an Instrument is, for advice and for reports. They stay the Tenant's: each Tenant states its own rows by hand, and nothing is shared between Tenants. They change nothing that an Instrument does: no posting, valuation, order or price reads them. So they are not the `InstrumentKind` that this ADR keeps out, which was a type of product with behaviour of its own. ISIN, exchange and such a kind stay out, as decided above.

## Amendment 2026-12-25: an Instrument that the platform creates and prices

[features/fund-units.md](../features/fund-units.md) (accepted 2026-12-25, landed 2026-12-26) adds a second kind of row to the catalog: the **unit** of a managed fund of the Tenant. `Instruments.ManagedFundId` says which fund an Instrument is the unit of; it is `NULL` on every other row, set once and never changed, and a fund has at most one unit. Three decisions of this ADR are read with it.

- **Who creates a row.** A unit Instrument is created by the platform when a TenantAdmin sets up the units of a fund, not by `POST /instruments`. Its name follows the fund's name and its symbol never changes; it is not renamed, disabled or enabled on the catalog routes.
- **Where the price lives.** Still not on the row, and still behind `IMarketData`: the price of a unit is a row of `InstrumentPrices` with the source `UnitPrice`, which the platform inserts when it publishes the unit price of a pricing day. No vendor and no market data connection is asked for it. The alternative "Price column on `Instruments`" stays rejected.
- **A holding stores `InstrumentId` only.** A unit that somebody holds is a holding of the unit Instrument, so the catalog stays the one list of what an Account can hold. A unit comes into an Account and leaves it only through a line of the unit register; the flows that trade or move an Instrument refuse a unit.

The catalog stays the Tenant's, and nothing changes for a row that is not a unit.
