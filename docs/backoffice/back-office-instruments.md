---
title: Back Office — Instruments
status: accepted
language: en
created: 2026-11-09
updated: 2027-01-02
related:
  - README.md
  - back-office.md
  - ../features/instruments.md
  - ../features/currencies.md
  - ../features/instrument-tax-attributes.md
  - ../features/portfolio-purpose.md
  - ../adr/0010-instrument-catalog.md
  - ../adr/0013-roles-authorization-single-user-table.md
---

# Back Office — Instruments

Platform-ops page for the tenant instrument catalog. Consumes the landed instruments feature (`docs/features/instruments.md`). Backend contracts live in the Feature Spec. This file owns routes, page scope, field bindings, and behavioural acceptance for the Back Office.

**Status is `accepted`.** Implementation follows this file.

Backend prerequisites (landed):

- `GET /instruments` (SystemAdmin requires `?tenantId=`), `GET /instruments/{id}`, `POST /instruments`, `PUT /instruments/{id}`, `POST /instruments/{id}/disable`, `POST /instruments/{id}/enable`.
- Policies: `instruments.read`, `instruments.create`, `instruments.manage` — SystemAdmin has all three.
- Create and list for SystemAdmin require `tenantId` (tenant PublicId). Get / PUT / disable / enable use the instrument PublicId only and may cross tenants.
- `QuoteCurrency` immutable after create. Symbol unique per tenant (including disabled). No physical delete. `rowVersion` on PUT / disable / enable.
- Adviser Portal has no Instruments management page. Catalog management is Scalar or this host.
- Tax attributes ([instrument-tax-attributes.md](../features/instrument-tax-attributes.md)): `PUT /instruments/{id}/tax-attributes` (`instruments.manage`) and `GET /countries` (any authenticated caller). The instrument item carries `issuerCountry` and `fifTreatments`.
- Asset categories ([portfolio-purpose.md](../features/portfolio-purpose.md); accepted and landed 2026-12-23): `PUT /instruments/{id}/asset-categories` (`instruments.manage`). The instrument item carries `assetCategories` and `assetCategoryNote`.

Session is the Back Office cookie. Calls go to `webapi` with Bearer. No BFF. No new policy.

---

## Current slice

**In**

- Instruments list for a chosen tenant (`/instruments` with tenant filter).
- Create instrument for the chosen tenant (symbol, name, quoteCurrency).
- Detail + rename (symbol and/or name) with `rowVersion`.
- Disable / enable with `rowVersion`.
- Search and `enabledOnly` on the list.
- Display of `isActive`, `quoteCurrency`, `tenantId`.
- Tax attributes of an instrument: the issuer country and the FIF treatment per tax year, on the detail page, and two list columns ("Tax attributes" below).
- Asset categories of an instrument: the rows of a category and a percentage, with a note, on the detail page, and one list column ("Asset categories" below; accepted and landed 2026-12-23).

**Out**

- Price display or price edit (catalog HTTP does not return a price; `IMarketData` is server-side only). The item names the market data connection that prices it ("Market data connection" below); that is not a price.
- Changing `QuoteCurrency` after create.
- Physical delete.
- Cross-tenant ledger pages (Accounts, Transactions, Holdings, Net worth) — separate later slice.
- Adviser / Customer instruments screens.
- Instrument typeahead or picker UI (those stay on firm portals).
- Seeding or editing TestSeed rows from this host.
- Platform-wide instrument catalog (rows remain tenant-scoped).

---

## Routes

| Path | Who | Notes |
| --- | --- | --- |
| `/instruments` | SystemAdmin | List. Requires a tenant selection (query or picker). Links to create / detail. |
| `/instruments/new` | SystemAdmin | Create. Tenant required (pre-filled from list selection when present). |
| `/instruments/{id}` | SystemAdmin | Detail + rename / disable / enable. |

All routes require an authenticated SystemAdmin. Other roles that reach the host are shown `/forbidden`.

Tenant selection on the list is a required filter. The page does not show a cross-tenant union. Unknown tenant → empty list or the API 404 surfaced as an error state. Missing tenant selection shows a prompt to choose a tenant; it does not call `GET /instruments` without `tenantId`.

---

## Pages (field bindings)

Consumes existing endpoints. Field rules and validation live in `features/instruments.md`.

### List (`/instruments`)

- Tenant picker (required). Source: existing `GET /tenants` (or a local cache of tenants already loaded).
- List: `GET /instruments?tenantId={tenantPublicId}` (envelope).
- Query: `enabledOnly` (default all; `true` = active only), optional `search` (Symbol / Name contains CI or PublicId exact), `page` / `pageSize` (default 1 / 20, max 100).
- Columns: Symbol, Name, QuoteCurrency, IsActive, Country, FIF treatment, Asset category, actions (open). The two tax columns are BO-I12, and the asset category column is BO-I16.
- Sort is server-side (symbol then name). The page does not re-sort.
- Create button navigates to `/instruments/new` with the selected tenant pre-filled.
- Empty state: “No instruments” when the tenant has none (distinct from “choose a tenant”).

### Create (`/instruments/new`)

- Fields: tenant (required, PublicId), symbol, name, quoteCurrency.
- `POST /instruments` with `{ tenantId, symbol, name, quoteCurrency }`.
- Symbol: trim, stored upper case, 1–32, letters / digits / `.` / `-` only. Uniqueness is server-side (including disabled rows).
- Name: 1–200, trim, preserve casing.
- QuoteCurrency: picker of enabled platform currencies (`GET /currencies?enabledOnly=true`). Immutable after create; the field is not shown on edit.
- Success: 201 `{ id }` → navigate to the detail (or back to the list for that tenant).
- Disabled tenant on create → surface the `disabled` / `target=tenant` error. Do not offer create when the selected tenant is known disabled (list of tenants can hide or disable the option).

### Detail (`/instruments/{id}`)

- Load: `GET /instruments/{id}` (SystemAdmin may open any tenant’s id).
- Display: Symbol, Name, QuoteCurrency (read-only), IsActive, TenantId (link to tenant detail when known).
- Rename: `PUT /instruments/{id}` with `{ symbol, name, rowVersion }`. Symbol and/or name only. Other fields in the body are not sent.
- Disable: `POST /instruments/{id}/disable` with `{ rowVersion }` when `isActive` is true.
- Enable: `POST /instruments/{id}/enable` with `{ rowVersion }` when `isActive` is false.
- Already-disabled + disable, or already-enabled + enable, is 204 (idempotent). The UI may hide the irrelevant action.
- Conflict: 409 on stale `rowVersion` → reload the item and show a short conflict message.
- Tax attributes: the section of BO-I9 to BO-I11, under the rename form. The page of a managed fund links here for each Instrument that the income of the fund waits for, because it has no FIF treatment for a tax year ([back-office-fund-tax.md](back-office-fund-tax.md) BO-T6; accepted and landed 2027-01-02). This page does not change.
- Asset categories: the section of BO-I13 to BO-I15, under the tax attributes.
- No price column. No “view holdings” action in this slice (ledger inspection is separate).

QuoteCurrency is never editable. Physical delete is never offered. Disable is the only removal path.

---

## Acceptance (BO-I)

| ID | Behaviour |
| --- | --- |
| BO-I1 | `/instruments` without a selected tenant does not call `GET /instruments`. It prompts to choose a tenant. |
| BO-I2 | With a tenant selected, the list calls `GET /instruments?tenantId=` and shows Symbol, Name, QuoteCurrency, IsActive. `enabledOnly=true` omits inactive rows. Search is passed through. |
| BO-I3 | Create sends `POST /instruments` with `tenantId`, `symbol`, `name`, `quoteCurrency`. Success navigates to the new detail or the list. Duplicate symbol or disabled currency surfaces the 400. |
| BO-I4 | Detail loads `GET /instruments/{id}`. Rename sends `PUT` with `symbol` and/or `name` plus `rowVersion` only. QuoteCurrency is displayed and not editable. |
| BO-I5 | Disable and enable send the matching `POST` with `rowVersion`. The opposite action is not offered for the current state. 409 reloads the item. |
| BO-I6 | No physical delete action. No price field. No ledger navigation from this page. |
| BO-I7 | Non-SystemAdmin is shown `/forbidden`. Unauthenticated visit redirects to hosted login. |
| BO-I8 | The page does not call `/instruments` without `tenantId` on list or create. Get / PUT / disable / enable use the instrument id only. |

---

## Tests

Back Office tests assert routes, the tenant-required list, and that the UI client sends the shapes expected by `features/instruments.md`. Do not re-prove backend isolation, uniqueness, or `rowVersion` conflict handling here.

---

## Notes

- Instruments remain tenant-scoped. There is no platform catalog page.
- SystemAdmin already has the three instrument policies. No policy amendment.
- Adviser Portal continues to have no Instruments management page. Firm users create and read via existing firm flows or Scalar; management UI for SystemAdmin is this host.
- Later: optional link from tenant detail to this list pre-filtered to that tenant. Not required for this slice.

---

## Tax attributes

Field rules: [instrument-tax-attributes.md](../features/instrument-tax-attributes.md) §4, §8. Rules R9 to R12 there.

| ID | Behaviour |
| --- | --- |
| BO-I9 | The detail page `/instruments/{id}` has a section "Tax attributes" under the rename form. It shows "Issuer country", a picker filled from `GET /countries` that shows the name and the code and can be cleared, and a table "FIF treatment" with one line per row of `fifTreatments`: Tax year, Treatment and Note. "Add tax year" adds a line; each line can be removed. Under the table the page says: "A treatment that is not an exemption stands for the later tax years until the next line. An exemption stands for its own tax year only." With no line it says "Not classified". |
| BO-I10 | The Treatment options read "Not foreign (New Zealand issuer)", "Exempt: ASX-listed Australian share", "Exempt: other (name it in the note)", "Attributing interest" and "Attributing interest, FDR not allowed". The page does not fill in a treatment from the country or from the quote currency, and it offers no check against an outside tool. |
| BO-I11 | "Save tax attributes" sends `PUT /instruments/{id}/tax-attributes` with the country, every line and the `rowVersion` of the loaded item, then reloads the item. A 400 is shown at its input; `errors.FifTreatments` under the table. A 409 reloads the item and shows the short conflict message of BO-I5. The rename form and the disable / enable actions do not send a tax attribute. |
| BO-I12 | The list `/instruments` gains two columns: "Country" (the code, or empty) and "FIF treatment", which shows the row with the latest tax year as "<label> from <year>" for a treatment that stands for later years and "<label> <year>" for an exemption, or "Not classified" with no row. The create page `/instruments/new` does not change. |

---

## Asset categories

Accepted and landed 2026-12-23. Field rules: [portfolio-purpose.md](../features/portfolio-purpose.md) §4.2, §8. Rules R4 to R10 there.

| ID | Behaviour |
| --- | --- |
| BO-I13 | The detail page `/instruments/{id}` has a section "Asset categories" under "Tax attributes". It shows a table with one line per row of `assetCategories`: Category and Percent. "Add category" adds a line; each line can be removed. Under the table is the field "Note". The page says: "A share or a bond has one category at 100. A fund that holds more than one kind of asset gets a line for each kind. The percentages add up to 100." With no line it says "Not categorised". |
| BO-I14 | The Category options read "Cash and cash equivalents", "New Zealand fixed interest", "International fixed interest", "Australasian equities", "International equities", "Listed property", "Unlisted property", "Commodities" and "Other (say what it is in the note)". The page fills in no category from the issuer country, the quote currency or the symbol, and it does not complete a percentage. |
| BO-I15 | "Save asset categories" sends `PUT /instruments/{id}/asset-categories` with every line, the note and the `rowVersion` of the loaded item, then reloads the item, so that the tax attributes form has the new `rowVersion` too. `errors.AssetCategories` is shown under the table and `errors.AssetCategoryNote` at the note. A 409 reloads the item and shows the short conflict message of BO-I5. The rename form, the tax attributes form and the disable and enable actions do not send an asset category. |
| BO-I16 | The list `/instruments` gains the column "Asset category": the label of the one category; "Several (n)" for an Instrument with n rows; "Not categorised" with no row. The create page `/instruments/new` does not change. |

---

## Market data connection

Field rules: [simulated-instruments.md](../features/simulated-instruments.md). Rule R6 there; [back-office.md](back-office.md) BO22.

- List and detail: under the symbol of an instrument whose `marketDataConnection` is set, the line "Prices from <connection>". No line when it is `null`. No filter on it.
- Create: under the symbol field, the note "A symbol that ends with a market data suffix (for example .SIM) is priced by that connection." The create body does not change.
- Rename: renaming the symbol can change the line, from the item the page reloads.

---

## History

What changed in this file after it was accepted. Each row is a section above. The text of each change is in git (`git log -p -- docs/backoffice/back-office-instruments.md`).

| Date | With | Section |
| --- | --- | --- |
| 2026-11-22 | [simulated-instruments.md](../features/simulated-instruments.md) | Market data connection |
| 2026-11-26 | — | The amendments became the sections above. No behaviour changed |
| 2026-11-27 | [instrument-tax-attributes.md](../features/instrument-tax-attributes.md) | Backend prerequisites, Current slice, List, Detail, Tax attributes (BO-I9 to BO-I12) |
| 2026-12-23 | [portfolio-purpose.md](../features/portfolio-purpose.md) | Backend prerequisites, Current slice, List, Detail, Asset categories (BO-I13 to BO-I16). Accepted, not landed |
| 2026-12-23 | [portfolio-purpose.md](../features/portfolio-purpose.md) | The row above landed as written. No rule changed |
| 2026-12-27 | [back-office-managed-funds.md](back-office-managed-funds.md) | List, Detail: a unit of a managed fund, with its fund in the place of the market data connection and no change, Disable or Enable (its BO-F12). Accepted, landed 2026-12-27 |
| 2027-01-02 | [back-office-fund-tax.md](back-office-fund-tax.md) | Detail: the page of a fund links to the page of an Instrument that the income of the fund waits for. Nothing of this file changes. Accepted, landed 2027-01-02 |
