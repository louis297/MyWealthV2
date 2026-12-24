---
title: "Accounts list: the customer's name, a search by it and a status filter"
status: accepted
language: en
owner: ""
created: 2026-12-03
last_updated: 2026-12-25
related:
  - ../roadmaps/adviser-portal-interface-roadmap.md
  - accounts.md
  - managed-funds.md
  - customers.md
  - account-custody-mode.md
  - deposit-matching.md
  - advisory-fee-collection.md
  - bff-adviser-portal.md
  - bff-customer-portal.md
  - ../adviser-portal/adviser-portal-accounts-list.md
  - ../adviser-portal/adviser-portal-dashboard.md
  - ../customer-portal/customer-portal.md
  - ../api-design.md
  - ../glossary.md
---

# Accounts list: the customer's name, a search by it and a status filter

The server half of item **UI6** of [adviser-portal-interface-roadmap.md](../roadmaps/adviser-portal-interface-roadmap.md), step 7 of its §8. It writes decision **Q12** as rules. The page is [adviser-portal-accounts-list](../adviser-portal/adviser-portal-accounts-list.md), a portal spec; a portal spec does not add a field or a parameter ([README](../README.md), "What each kind of doc owns"), so the changes of the read are here.

Before this slice the account item named its Customer by `customerId` only. A list of accounts therefore could not say whose account a row was, and many accounts share a name: a firm has an "Everyday account" for each of its Customers. `GET /accounts` took a search that matched the account's name, so a user who knew the Customer and not the account could not find the row. And the list could be narrowed to the Open accounts (`enabledOnly=true`), and not to the Closed ones.

This slice adds the Customer's name to the account item, matches the search against that name too, adds a `status` filter, and gives the list a complete order.

New: field `customerName` on the account item, on `GET /accounts` and `GET /accounts/{id}`; query parameter `status` on `GET /accounts`. Changed: what `search` matches, and the order of the list. No script, table, route, permission, problem code, domain event, port, job, setting or Domain type. Nothing is stored. No portal page changes here.

**Status is `accepted`** (2026-12-03), landed 2026-12-03. It is the build contract of the server part of UI6. The eight points of §11 state what this file decides, each with the alternative that was not taken.

---

## 1. Summary

| | Today | After this slice |
| --- | --- | --- |
| The Customer of an account item | `customerId` | `customerId` and `customerName`, the Customer's name as stored now (R2) |
| `search` on `GET /accounts` | The account's name contains it, or the account's id equals it | The same, or the Customer's name contains it (R5) |
| A filter by status | `enabledOnly=true`: the Open accounts. No way to ask for the Closed ones | `enabledOnly` as today, and `status=Open` or `status=Closed` (R6) |
| The order of the list | Name, then type. Two accounts with the same name and type have no order between them | Name, then the Customer's name, then type, then the order they were opened in (R7) |
| A filter by custody mode | `custodyMode` | Unchanged. The roadmap asked whether the route has one; it has (account-custody-mode R8) |
| Who reads what | — | Unchanged (R1). A caller sees the name of a Customer whose account the caller can read, and no other |

The rule that distinguishes this slice: nothing new can be learned. Every caller who can read an account can already read its Customer by the id on the item; the name saves that call.

### 1.1 Worked example

One Tenant, North, with two Advisers. Ana has the Customers Jack Harris and Mia Robinson. Ben has the Customer Raj Patel. A second Tenant, South, has a Customer named Jack Harris too. The accounts of North:

| Account | Customer | Type | Custody mode | Status |
| --- | --- | --- | --- | --- |
| ASX shares | Jack Harris | Brokerage | External | Open |
| ASX shares | Raj Patel | Brokerage | External | Open |
| Everyday account | Mia Robinson | Bank | External | Open |
| Harris family trust | Mia Robinson | Other | External | Open |
| Old savings | Jack Harris | Bank | External | Closed |

| # | Request | Caller | Rows, in order |
| --- | --- | --- | --- |
| 1 | `GET /accounts` | TenantAdmin of North | ASX shares (Jack Harris), ASX shares (Raj Patel), Everyday account, Harris family trust, Old savings. Each item has its `customerName` |
| 2 | `GET /accounts?search=harris` | TenantAdmin of North | ASX shares (Jack Harris), Harris family trust, Old savings: the Customer's name matches twice and the account's name once. The Jack Harris of South is in no row |
| 3 | `GET /accounts?search=patel` | Ana | None. Raj Patel is not her Customer |
| 4 | `GET /accounts?status=Closed` | TenantAdmin of North | Old savings |
| 5 | `GET /accounts?status=Open&search=harris` | TenantAdmin of North | ASX shares (Jack Harris), Harris family trust |
| 6 | `GET /accounts?status=closed` | TenantAdmin of North | 400, `errors.Status` |
| 7 | `GET /accounts/{Old savings}` | Ana | 200, with `customerName` "Jack Harris" |
| 8 | `GET /accounts/{ASX shares of Raj Patel}` | Ana | 404, as today |

Row 1 shows the new order: the two accounts named "ASX shares" are in the order of their Customers' names, on every page and on every call.

---

## 2. Scope

**In**

- Application: `GetAccounts` takes `status`, matches `search` against the Customer's name, and sorts by a complete order; the account item gains `customerName`
- HTTP: `customerName` on the item of `GET /accounts` and `GET /accounts/{id}`; the query parameter `status` on `GET /accounts`
- Tests listed in §10

**Out**

- Any change to who can read an account, or to the scope of the list (accounts R17, R18)
- Any other field of the Customer on the account item: the email, the status, the Adviser
- A search by the Customer's email, by the deposit reference or by the Customer's id in `search`. `customerId` and `depositReference` are parameters of their own (accounts R17)
- A filter by Adviser on the accounts list
- A parameter that chooses the order, and a sort by the Customer's name first
- A count of the accounts per status, type or custody mode
- A status for an account that is being closed: an Open account with an account closure in progress is `Open` (account-closure R11)
- A change to `enabledOnly`, `type`, `custodyMode`, `customerId`, `depositReference`, `hasUnpaidAdvisoryFee`, `page` or `pageSize`
- The Customer's name on any other item (a Transaction leg, a holding, a withdrawal)
- Portal pages. The accounts list of the Adviser Portal is [adviser-portal-accounts-list](../adviser-portal/adviser-portal-accounts-list.md); the Customer Portal and the Back Office do not change (§9)
- Seed changes

---

## 3. Stories

1. As a TenantAdmin or an Adviser I see whose account each row of the accounts list is, without opening it.
2. As a TenantAdmin or an Adviser I find the accounts of a Customer by typing the Customer's name.
3. As a TenantAdmin or an Adviser I list the Closed accounts alone, to find one that was closed.
4. As a user who pages through the list I see every account once: no row moves between two pages because two accounts share a name.
5. As an Adviser I see no name of a Customer of another Adviser, and a search by such a name finds nothing.
6. As a firm I see no Customer of another firm, by name or by search (404 for a named account, as today).

---

## 4. Rules

| ID | Rule |
| --- | --- |
| R1 | **Access.** No permission and no route is added. `GET /accounts` and `GET /accounts/{id}` keep `accounts.read`, the scope of each caller and their answers: 401 never 302, 403 on the policy, 404 for an account outside the scope (accounts R1, R17, R18). |
| R2 | **`customerName` on the item.** The account item gains `customerName`: the `Name` of the Account's Customer as it is stored at the read. It is on every item of `GET /accounts` and on `GET /accounts/{id}`. On an Account of a Customer it is never `null` and never empty: such an Account has one Customer (accounts R5), and a name is required of a person. It is beside `customerId`, which stays. A fund account has no Customer: its `customerId` and `customerName` are `null`, and it is in the list only when the caller sends `managedFundId`, so no item of the list without that filter has a `null` name ([managed-funds.md](managed-funds.md) R14, R15; accepted 2026-12-25, not landed). |
| R3 | **It is read from the Customer, not stored.** Nothing is written to the Account. A Customer who is renamed has the new name on the next read. A Disabled Customer's name is sent as any other: the accounts of a Disabled Customer are still listed (accounts R6). |
| R4 | **Who gets it.** Every caller who gets the item: a TenantAdmin, an Adviser for an assigned Customer, a SystemAdmin, and a Customer, whose own name it then is. No caller gets the name of a Customer whose account the caller cannot read. It is not a body field: no create and no update takes it (accounts R14). |
| R5 | **`search`.** After trimming, an account matches when its name contains the text, or its Customer's name contains the text, or its id equals the text when the text is a GUID. The match of a name is by the collation of the column, which ignores case, as today. An empty text is no filter. The search is applied inside the scope of the caller (R1): a text that matches only the name of a Customer outside the scope finds nothing. It does not match the Customer's email or id. The list without `managedFundId` holds no fund account, so the search finds none there ([managed-funds.md](managed-funds.md) R14; accepted 2026-12-25, not landed). |
| R6 | **`status`.** Optional. `Open` or `Closed`, the exact enum name of `AccountStatus`: the list then holds the accounts with that status. Omitted: every status, as today. Any other value, an empty one too → 400 `errors.Status` with "Status must be Open or Closed." It is combined with every other filter by "and". `enabledOnly` stays, and `enabledOnly=true` gives what `status=Open` gives (accounts R11); the two sent together are both applied, so `enabledOnly=true&status=Closed` is an empty list and not a 400. |
| R7 | **Order.** The list is sorted by the account's name, then by the Customer's name, then by type, then by the order the accounts were opened in (the internal id, which is not sent). The order is complete: no two accounts are equal in it, so a page holds the same rows on every call while the data does not change. Before, the order was the name, then the type. This is the order of the list of the Accounts of Customers, and it does not change. With `managedFundId` the list holds the accounts of one managed fund, sorted by currency; a fund has at most one account per currency, so that order is complete too ([managed-funds.md](managed-funds.md) R11, R14; accepted 2026-12-25, not landed). |
| R8 | **Count and pages.** `totalCount` counts the rows after every filter, as today. `page` and `pageSize` are unchanged. |
| R9 | **Existing clients.** A client that ignores `customerName` and sends no `status` reads every field it read before. It gets the list in the order of R7, which differs from before only between accounts of the same name. The forms that list the accounts of one Customer (`customerId=`) get them by name and then by type, as before. |
| R10 | **A read only.** It writes nothing and stores nothing. The list already joins the Customer for the scope of an Adviser, so the name costs no query. |

Policies: none added.

---

## 5. Domain

None. No type, invariant or event changes. `AccountStatus` (`Open`, `Closed`) is used as it is.

---

## 6. Database

None. No script. The search by the Customer's name is a `LIKE` on `Users.Name` inside one Tenant, as the customers list has ([customers.md](customers.md)); it gets no index, as the search by the account's name has none.

---

## 7. Application use cases

| Kind | Name | Change |
| --- | --- | --- |
| Query | `GetAccounts` (existing) | Takes `Status`. The validator refuses a value that is not a name of `AccountStatus`. The handler filters by it, matches `Search` against the Customer's name too, and sorts by R7 |
| Query | `GetAccountById` (existing) | No change of its own: the item is the same DTO |
| DTO | `AccountDto` (existing) | Gains `CustomerName`, set from the Customer that `AccountDto.From` already takes |

Where each rule lives:

| Rule | Where |
| --- | --- |
| The name on the item (R2–R4) | `AccountDto.From` |
| The value of `status` (R6) | `GetAccountsQueryValidator`, as `Type` and `CustodyMode` are checked today |
| The search, the filter and the order (R5–R7) | `GetAccountsQueryHandler` |
| The parameter `status` on the route | `Accounts.GetAccounts` in `src/Web/Endpoints/Accounts.cs`, passed to `GetAccountsQuery.Status` |

---

## 8. API

No new route. No new policy.

| Method | Route | Change |
| --- | --- | --- |
| GET | `/accounts` | `customerName` on each item; the query parameter `status`; `search` also matches the Customer's name; the order of R7 |
| GET | `/accounts/{id}` | `customerName` on the item |

Query parameters of `GET /accounts` after this slice. Only `status` is new:

| Parameter | Value | Rule |
| --- | --- | --- |
| `page`, `pageSize` | Default 1 and 20, at most 100 | accounts R17 |
| `enabledOnly` | `true` / `false` | accounts R17 |
| `status` | `Open` / `Closed` | R6 |
| `search` | Text | R5 |
| `customerId` | The Customer's PublicId | accounts R17 |
| `type` | An account type name | accounts R17 |
| `custodyMode` | `External` / `Custodial` | account-custody-mode R8 |
| `depositReference` | A deposit reference | accounts R17 |
| `hasUnpaidAdvisoryFee` | `true` / `false` | advisory-fee-collection R26 |
| `tenantId` | The Tenant's PublicId, a SystemAdmin only | accounts R4a |

### 8.1 Body (success)

The item of list and get. Fields that do not change are shortened.

```json
{
  "id": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "tenantId": "<publicId>",
  "customerId": "<publicId>",
  "customerName": "Jack Harris",
  "name": "ASX shares",
  "type": "Brokerage",
  "custodyMode": "External",
  "currency": "AUD",
  "status": "Open",
  "isActive": true,
  "cashBalance": 11235.57,
  "rowVersion": "<base64>"
}
```

### 8.2 Errors

One is added: `status` with a value that is not `Open` or `Closed` → 400 with `errors.Status`, an ordinary validation error.

A search that finds nothing is 200 with an empty list. Cross-tenant or unassigned account id → **404**, not 403, as today.

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for the new field and parameter.

---

## 9. UI

None in this slice. Neither BFF changes: `/accounts` is on both allow-lists.

- **Adviser Portal.** The accounts list gains the Customer column, the search and the filters by [adviser-portal-accounts-list](../adviser-portal/adviser-portal-accounts-list.md). No other page reads the new field or sends `status`. The Place order page of roadmap UI7 shows the account with its Customer, and can read the name from `GET /accounts/{id}`.
- **Customer Portal.** Its pages list the Customer's own accounts and ignore the field. They show the order of R7, which for one Customer is the name and then the type, as before.
- **Back Office.** No page lists accounts.

### 9.1 Seeds and hosting

- `TestSeed`, `DevelopmentSmokeSeeder` and `webapi --seed-demo`: no change.
- AppHost, TestAppHost and the VPS: no new setting, secret or container.

---

## 10. Tests

The tests are the executable form of these rules. They are in `Application.FunctionalTests`, folder `Accounts/`:

| Rules | Where |
| --- | --- |
| R2–R4 | `AccountsListFiltersTests`: `Item_CarriesCustomerName_OnListAndGet_ForEveryCaller` (a TenantAdmin, an Adviser of the Customer, a SystemAdmin and the Customer, on the list and on the get) and `CustomerName_IsReadAtTheRead_AfterARename_AndForADisabledCustomer` |
| R5, R1 | `Search_MatchesTheCustomerName_AndTheAccountName_EachRowOnce` (example row 2, a trimmed name, the account's name and id, no match on an email, with `totalCount`) and `Search_ByTheNameOfACustomerOutsideTheScope_FindsNothing` (example row 3, and the two-tenant fixture: a search by the name the other Tenant's Customer shares finds no row of that Tenant, and its account id is 404) |
| R6, R8 | `Status_FiltersByOpenOrClosed_AndIsCombinedWithTheOtherFilters` (rows 4 and 5, with `search`, `type`, `custodyMode`, `customerId`, an Adviser's scope, `enabledOnly` and `totalCount`) and `Status_OtherThanOpenOrClosed_Returns400` (`closed`, `Active`, an empty value, `OPEN`, `1` → 400 `errors.Status`) |
| R7 | `List_IsInACompleteOrder_NameThenCustomerNameThenTypeThenOpening` (example row 1; one Customer's accounts of one name by type and then by opening; a page size of 1) |
| R9 | `GetAccountTests` passes unchanged, `Search_HitsNameAndPublicId` and `EnabledOnlyTrue_OmitsClosed` among them. No test listed the properties of an item exactly |

The world of the tests is the worked example of §1.1, built through `POST /accounts`, with Old savings closed in the database.

No Domain.UnitTests: no Domain type changes. No Infrastructure.IntegrationTests: there is no script and no mapping. No portal test here: the page is the portal spec's. No Application.UnitTests: the value of `status` is refused by the validator and proved through the API, as `IllegalQuery_Returns400` proves the other values.

---

## 11. Locked in this spec

No new ADR.

| Item | Lock |
| --- | --- |
| The name | `customerName` on the account item of list and get, read from the Customer at the read, beside `customerId` |
| Search | The account's name, the Customer's name, or the account's id; inside the caller's scope |
| Status | `status` = `Open` or `Closed`, exact enum names; `enabledOnly` unchanged; both applied when both are sent |
| Order | The account's name, the Customer's name, the type, the order of opening |
| Routes, policies, scripts, problem codes, events, Domain types | None added |

### Points confirmed

Accepted 2026-12-03 as recommended. Each point states the choice, written into the rules above, and the alternative that was not taken. Point 1 is the one the roadmap decided (Q12); points 3 and 4 are its "Also decide".

1. **The name is a field of the item, on the list and on the get** (R2). Recommended: Q12 decided the field for the list; the two reads share one item, and a second shape of it would need a rule of its own. The Place order page (roadmap UI7) shows the account with its Customer and reads the get. Alternative: on the list only.
2. **It is `customerName`, a flat field beside `customerId`** (R2). Recommended: `customerId` stays where every client reads it, and another item names a Customer the same way (a corporate action entitlement). Alternative: a nested `customer` `{ id, name }`, which says the id twice or moves it.
3. **`search` also matches the Customer's name, in the same parameter** (R5). Recommended: a user types a name into one box and does not say whose name it is (roadmap §10.4, "Account or customer name"), and a search by a Customer's name belongs to the server because both lists are paged (Q12). Alternatives: a second parameter `customerSearch`; or the email too, which the customers list matches and which an accounts list does not show.
4. **A `status` parameter with the two enum names** (R6). Recommended: the page draws Open, Closed and All (roadmap §10.4), and `enabledOnly` cannot ask for the Closed ones; the item already has `status` with these names, and `type` and `custodyMode` are filtered by their enum names. Alternative: no parameter, and a filter with Open and All only.
5. **`enabledOnly` stays, and both are applied when both are sent** (R6). Recommended: the forms of the portal and the Customer Portal send `enabledOnly`, and every other pair of filters is combined by "and". Alternatives: 400 for the pair; or `enabledOnly` removed and its callers moved to `status`.
6. **The order gains the Customer's name and a last key** (R7). Recommended: with a Customer column, rows of the same name read in the order of that column; and a paged list needs a complete order, or a row can be on two pages or on none. Alternative: the order of today, with the defect.
7. **No parameter for the order** (R7). Recommended: one order serves the page, and no client asks for another. Alternative: `sort=customer`, for a list grouped by Customer.
8. **No permission and no narrower rule for the name** (R1, R4). Recommended: whoever reads an account can read its Customer today, the Customer themselves included. Alternative: the name for staff only, and two shapes of one item.

### Found while writing

- **The route already filters by custody mode.** `custodyMode` is a query of `GET /accounts` since [account-custody-mode](account-custody-mode.md) (R8; accounts R17), and the manual match of a bank receipt sends it (D36). The roadmap left it "to check in the spec"; nothing is added.
- **The order of today is not complete.** `GetAccounts` sorts by name and type and by nothing after them. Two accounts of the same name and type, which a firm has for every "Everyday account", can change places between two calls. No test and no page shows it today, because the accounts list has no column that tells them apart.
- **"Contains (CI)" is the collation, not code.** accounts R17 says the search ignores case. The handler calls `Contains` and the column's collation does the rest. R5 keeps it so for the Customer's name.
- **`enabledOnly=true` and `status=Open` are the same filter.** `IsActive` is derived from `Status` (accounts R11). Both stay (point 5).
- **`GET /accounts/{id}` gains the field with no code of its own.** `AccountDto.From` takes the Customer for `customerId`.
- **An account that is being closed is `Open`.** A user who filters by Open sees it, with nothing in the list that marks it. The account page shows the banner (D55).

Still open, not this slice:

- A filter by Adviser on the accounts list, for a TenantAdmin
- A status or a mark for an account that is being closed, on the list
- A search by the Customer's email or by the deposit reference in the same box
- A parameter for the order
- The Customer's name on other items that carry `customerId` alone

---

## 12. Changes to other docs

Made when this spec was accepted (2026-12-03). Each doc is changed in place.

| Doc | Change |
| --- | --- |
| [accounts.md](accounts.md) | R17: every item includes `customerName`; `search` also matches the Customer's name; the optional `status`; the sort. §7: `GetAccounts`. §8.1: `customerName` in the item. §11 "Still open": "Adviser Portal Accounts page" names the page contract. History row |
| [customers.md](customers.md) | None: no rule of a Customer changes (checked on accept) |
| [bff-adviser-portal.md](bff-adviser-portal.md), [bff-customer-portal.md](bff-customer-portal.md) | None: no route and no prefix |
| [api-design.md](../api-design.md) | §6 the Accounts resource row; §7.6: `customerName`, `status`, the search and the order. Change log |
| [domain-model.md](../domain-model.md), [database-design.md](../database-design.md) | None: no Domain type and no script |
| [glossary.md](../glossary.md) | None: no new term |
| [adviser-portal-interface-roadmap.md](../roadmaps/adviser-portal-interface-roadmap.md) | UI6 and its row of §8: accepted. §2 "Accounts list" |
| [features/README.md](README.md), [adviser-portal/README.md](../adviser-portal/README.md), [README.md](../README.md) | Status: accepted |

---

## 13. History

What changed in this file after it was accepted. The text of each change is in git (`git log -p -- docs/features/accounts-list-filters.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-12-25 | [managed-funds.md](managed-funds.md) | R2: `customerName` is never `null` on an Account of a Customer; a fund account is in the list only with `managedFundId`. R5, R7: unchanged for the list without that filter; the order of a fund's accounts. Accepted, not landed |
