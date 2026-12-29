---
title: "What a portfolio is for"
status: accepted
language: en
owner: ""
created: 2026-12-22
last_updated: 2026-12-29
related:
  - ../roadmaps/advice-roadmap.md
  - ../roadmaps/reports-roadmap.md
  - ../function-plan.md
  - ../future-plans.md
  - portfolios.md
  - instruments.md
  - instrument-tax-attributes.md
  - risk-profiles.md
  - fact-finds.md
  - advice-records.md
  - rebalances.md
  - demo-tenant-seed.md
  - rich-demo-seed.md
  - rich-seed-outside-development.md
  - simulated-instruments.md
  - bff-adviser-portal.md
  - ../adviser-portal/adviser-portal-portfolios.md
  - ../adviser-portal/adviser-portal-page-structure.md
  - ../backoffice/back-office-instruments.md
  - ../backoffice/back-office.md
  - ../adr/0010-instrument-catalog.md
  - ../adr/0013-roles-authorization-single-user-table.md
  - ../fixes/tenant-composite-keys.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../glossary.md
  - fund-units.md
  - fund-update.md
  - fund-limits.md
---

# What a portfolio is for

Item **AD3** of [advice-roadmap.md](../roadmaps/advice-roadmap.md), step 3 of its §9: "what a portfolio is for". It answers the four points of the item's "Also decide". It writes no answer of the roadmap's §8 as a rule: none of them is about a portfolio.

Today a model portfolio is a name, a base currency and target weights ([portfolios.md](portfolios.md)). Nothing says what the firm made it for, how much investment risk it carries, or which Customers the firm means it for. An Instrument has a symbol, a name, a quote currency and tax attributes. Nothing says whether it is a share, a bond or cash. So the next item of the roadmap, the advice record (AD4), has nothing to compare the risk profile of a Customer with.

This slice adds two things.

- The **asset categories** of an Instrument: which of nine kinds of asset it is, by a fixed list. A share is one category. A fund that holds more than one kind of asset is split over several categories, in whole percentages that add up to 100.
- The **purpose** of a portfolio: a description, an investment objective, and the **suited profiles**, which are the risk profiles of the firm's list that the firm says the portfolio suits.

From the two the platform works out the **asset mix** of a portfolio, which is the share of its target weights in each category, and the **growth share**, which is the part in equities and property. It shows both beside what the firm stated, and compares nothing.

A person with `instruments.manage` states the asset categories. A person with `portfolios.manage` states the purpose. Both have pages in this slice: the Back Office instrument page and the Adviser Portal portfolio pages.

It compares no portfolio with a Customer (AD4), it changes no assignment and no rebalance (AD5), and a Customer reads nothing new (AD4, AD6, AD8).

New: the tables `InstrumentAssetCategories` and `PortfolioSuitedProfiles`, a column on `Instruments` and three on `Portfolios` (one script); two routes (§8); fields on the instrument item and the portfolio item; a section of the Back Office instrument page and of the Adviser Portal portfolio pages; the demo catalog categorised; five glossary terms. No permission, problem code, domain event, outbox event, port, job or AppHost resource. No change to a BFF allow-list, a report, the Customer Portal or the simulator.

**Status is `accepted` (2026-12-23), landed 2026-12-23.** It is a build contract. Where the code and its tests are: §12. The twenty points of §11 were confirmed as recommended on 2026-12-23. The docs listed in §13 were changed with the acceptance, and the parts marked "with the code" when it landed. What building it found is in §11, "Found while building".

Nothing in this spec claims that a portfolio is suitable for anyone, that an asset category is right, or that a growth share measures risk (roadmap P1, P6). The asset categories and the suited profiles are statements of people of the firm. The platform adds up.

---

## 1. Summary

| | Today | After this slice |
| --- | --- | --- |
| What kind of asset an Instrument is | Not held | Its **asset categories**: 0 to 9 rows, each one of nine categories with a whole percentage, which add up to 100. With no row it is **not categorised** (R4, R5) |
| The nine categories | — | Those of the Regulations for a discretionary service: cash and cash equivalents, New Zealand fixed interest, international fixed interest, Australasian equities, international equities, listed property, unlisted property, commodities, other (R4) |
| Who says so | — | A person with `instruments.manage`, by hand, per Tenant. The platform works out no category (R2, R7) |
| What a portfolio is | A name | Also a description and an investment objective, in the firm's words (R12, R13) |
| Who a portfolio is meant for | Not held | Its **suited profiles**: none, one or several risk profiles of the firm's list (R14) |
| A profile that leaves the firm's list | — | Its name stays on the portfolio, and the read says that it is off the list (R15) |
| What a portfolio holds by kind of asset | Not worked out | Its **asset mix**: the share of the target weights in each category, and the share that is not categorised (R22, R23) |
| How much of it is in growth assets | Not worked out | Its **growth share**: the part in the two equity and the two property categories. Not given while a part is not categorised (R24) |
| A change of the purpose of a portfolio in use | — | Is taken. It proposes no rebalance and changes no assignment (R19) |
| The risk profile of a Customer and the portfolio | Never compared | Still never compared in this slice. AD4 asks one question (R28) |

The rule that distinguishes this slice: a person states, and the platform adds up. A person says what kind of asset an Instrument is and which risk profiles a portfolio suits. The platform multiplies and sums those statements into an asset mix, and shows it beside them. It never works out what a portfolio suits, and it never says that the two disagree.

### 1.1 Worked example

A firm keeps four NZD Instruments for one of its models. Three of them are invented for this example.

| Symbol | What it is | Asset categories, as a TenantAdmin states them |
| --- | --- | --- |
| `AIA` | Auckland International Airport, a share | Australasian equities 100 |
| `USF` | A fund of United States shares, listed in New Zealand | International equities 100 |
| `NZB` | A fund of New Zealand government bonds | New Zealand fixed interest 100 |
| `BAL` | A fund that holds shares, bonds and cash | International equities 35, Australasian equities 25, listed property 5, international fixed interest 20, New Zealand fixed interest 10, cash and cash equivalents 5 |

`USF` shows why a person states the category. The fund is listed in New Zealand, and what it holds is international equities. The platform cannot know that (R7).

The TenantAdmin states `BAL` with `PUT /instruments/{id}/asset-categories`:

```json
{
  "assetCategories": [
    { "category": "InternationalEquities", "percent": 35 },
    { "category": "AustralasianEquities", "percent": 25 },
    { "category": "ListedProperty", "percent": 5 },
    { "category": "InternationalFixedInterest", "percent": 20 },
    { "category": "NewZealandFixedInterest", "percent": 10 },
    { "category": "CashAndCashEquivalents", "percent": 5 }
  ],
  "assetCategoryNote": "From the fund's target mix, as its manager published it in September 2026.",
  "rowVersion": "<base64>"
}
```

→ 204.

The portfolio "Balanced model" has four lines: `AIA` 15, `USF` 25, `NZB` 30, `BAL` 30. The platform works out its asset mix (R22):

| Category | From | Share |
| --- | --- | --- |
| Cash and cash equivalents | `BAL` 30 × 5% | 1.5 |
| New Zealand fixed interest | `NZB` 30 + `BAL` 30 × 10% | 33 |
| International fixed interest | `BAL` 30 × 20% | 6 |
| Australasian equities | `AIA` 15 + `BAL` 30 × 25% | 22.5 |
| International equities | `USF` 25 + `BAL` 30 × 35% | 35.5 |
| Listed property | `BAL` 30 × 5% | 1.5 |
| Total | | 100 |

The growth share is 22.5 + 35.5 + 1.5 = 59.5 (R24).

Adviser A, whose Customers are the only ones on this portfolio, states its purpose with `PUT /portfolios/{id}/purpose`:

```json
{
  "description": "A mix of shares and bonds through four holdings, about three fifths in growth assets.",
  "objective": "Moderate growth over ten years or more, with smaller falls in value than a portfolio of shares alone.",
  "suitedProfiles": ["Balanced"],
  "rowVersion": "<base64>"
}
```

→ 204. `GET /portfolios/{id}` then returns, beside what it returns today:

```json
{
  "description": "A mix of shares and bonds through four holdings, about three fifths in growth assets.",
  "objective": "Moderate growth over ten years or more, with smaller falls in value than a portfolio of shares alone.",
  "suitedProfiles": [ { "name": "Balanced", "onList": true } ],
  "purposeStatedAt": "2026-12-23T02:10:00Z",
  "purposeStatedBy": { "id": "<user publicId>", "name": "Alex Adviser" },
  "assetMix": {
    "categories": [
      { "category": "CashAndCashEquivalents", "share": 1.5 },
      { "category": "NewZealandFixedInterest", "share": 33 },
      { "category": "InternationalFixedInterest", "share": 6 },
      { "category": "AustralasianEquities", "share": 22.5 },
      { "category": "InternationalEquities", "share": 35.5 },
      { "category": "ListedProperty", "share": 1.5 }
    ],
    "notCategorised": 0,
    "growthShare": 59.5
  }
}
```

| Who asks | Request | Answer |
| --- | --- | --- |
| The TenantAdmin | `BAL` with rows that add up to 95 | 400 `errors.AssetCategories` |
| The TenantAdmin | An Instrument with `Other` 100 and no note | 400 `errors.AssetCategoryNote` |
| Adviser A | `PUT /instruments/{id}/asset-categories` | 403. An Adviser creates an Instrument and does not categorise it (R1) |
| Anyone who reads the portfolio, before `BAL` is categorised | `GET /portfolios/{id}` | `notCategorised` is 30, and `growthShare` is `null`: a part of the portfolio is not known (R23, R24) |
| Adviser A | The purpose with `"suitedProfiles": ["Balanced", "Steady"]` | 400 `errors.SuitedProfiles`. The firm has no profile "Steady" |
| Adviser A | The purpose, while Customers of the portfolio have Active assignments | 204. No rebalance is proposed and no assignment changes (R19) |
| Adviser A, after Adviser B assigned the portfolio to a Customer of B's | The purpose again | 409 `portfolio_shared`. The portfolio is now a model of the firm, and a TenantAdmin states its purpose (R17) |
| Adviser A | `PUT /portfolios/{id}` with `"objective"` in the body | 400 `errors.Objective`. The purpose has its own route (R18) |
| A SystemAdmin | Writes version 2 of the firm's risk questionnaire, where "Balanced" is renamed "Moderate" | 204, as today. The portfolio then reads `{ "name": "Balanced", "onList": false }`. Nothing is rewritten (R15) |
| A TenantAdmin, after that | The purpose with `["Balanced"]` again | 400 `errors.SuitedProfiles`. The person names "Moderate" |
| A Customer, a ComplianceOfficer | Any of the routes | 403, as on the portfolio and instrument routes today |
| Anyone | `GET /accounts/{id}/portfolio`, a rebalance, an order | As today. Nothing of this slice is in them (R27) |

What the example shows:

- **Two statements and one sum.** The categories and the suited profiles are typed by people. The asset mix and the growth share are arithmetic on the weights.
- **The platform does not judge.** A growth share of 59.5 beside "Balanced" is shown, and so would be a growth share of 95. Nothing is marked.
- **A change of the purpose is not a change of the weights.** It trades nothing.

---

## 2. Scope

**In**

- Domain: the enum `AssetCategory`; the child entity `InstrumentAssetCategory` and `Instrument.SetAssetCategories`; the child entity `PortfolioSuitedProfile`, `Portfolio.StatePurpose` and `Portfolio.MatchFor`; the value object `AssetMix`; the enum `SuitedProfileMatch`.
- Application: the commands `SetInstrumentAssetCategories` and `SetPortfolioPurpose`; `CreatePortfolio` takes the purpose; `UpdatePortfolio` refuses it; the instrument reads and the portfolio reads map the new fields. Under the folders `Instruments/` and `Portfolios/` that exist.
- Database: one script.
- HTTP: `PUT /instruments/{id}/asset-categories` and `PUT /portfolios/{id}/purpose`; fields on the two items.
- Seeds: the asset categories of the demo catalog and of the two simulated instruments; the purpose of the three seeded portfolios.
- Back Office: the section "Asset categories" of the instrument page and one list column (§9.1).
- Adviser Portal: the purpose and the asset mix on the page of a portfolio, a form for the purpose, the purpose on the create form (§9.2).
- Tests: §10, with the cross-tenant 404 on both routes.

**Out**

- A comparison of a portfolio with the risk profile of a Customer, the mark of a mismatch, and an advice record that keeps what a portfolio stated (AD4). R28 and R29 say what AD4 finds here.
- Anything on an assignment: a reason, a link to advice, a refusal of an assignment to a portfolio with no purpose (AD5; roadmap Q8).
- A read for the Customer. A Customer has no portfolio permission today and gets none. What the portfolio of their account is for reaches them with the advice record and the advice document (AD4, AD8) and a page (AD6).
- A read for the ComplianceOfficer, who holds no portfolio permission (compliance-role R9).
- A level of risk that the platform works out for a portfolio, a risk indicator, a volatility, an expected return, and a comparison of the growth share with the suited profiles (point 9).
- The assumed return of a risk profile, for a projection (AD9).
- The asset mix of what an account holds, by market value. This slice works out the mix of the target weights of a model. The pie graph of an investor's portfolio in a yearly report is reports-roadmap F5.
- The other things the investment proposal of a discretionary service lists for a model portfolio: the country of each asset, the credit rating of a debt security, the 10 largest assets, the past return (AD12). R30 says what AD12 finds here.
- A country of the asset, an exchange and an ISIN on an Instrument, and a kind that changes what an Instrument does. They stay out, as instruments §2 says. An asset category changes nothing that an Instrument does.
- A category that the platform works out, suggests, or copies from another Tenant; a check of a category against the issuer country, the quote currency or an outside source (R7).
- Asset categories that differ by day. An Instrument has one set of rows, and a write replaces it.
- A list of categories that a Tenant changes. The nine are fixed in code (point 3).
- A minimum time to hold, a benchmark and a fee of a portfolio as fields. A firm writes them in the description.
- A history of earlier purposes of a portfolio, and versions of a purpose (point 17).
- A filter of `GET /portfolios` by a suited profile or of `GET /instruments` by a category (point 20).
- A review reason when the purpose or the weights of a portfolio change (AD10). It has its spec: [advice-review.md](advice-review.md) (accepted and landed 2026-12-24).
- A page for the asset categories in the Adviser Portal. A TenantAdmin uses the API; a SystemAdmin uses the Back Office, as for the tax attributes.
- SystemAdmin portfolio screens in the Back Office. A SystemAdmin states a purpose over the API, as today for every portfolio write.

---

## 3. Stories

1. As a SystemAdmin I open an Instrument of a Tenant in the Back Office and say what kind of asset it is.
2. As a TenantAdmin I do the same for my firm's catalog through the API.
3. As the person who categorises, I split a fund that holds shares and bonds over its categories, so that a portfolio of such funds does not read as "other".
4. As an Adviser I create a portfolio and say what it is, what it aims at and which of my firm's risk profiles it suits.
5. As an Adviser I read, on the page of a portfolio, how its target weights are spread over the kinds of asset, and how much is in growth assets.
6. As a TenantAdmin I state the purpose of a model that Customers of several Advisers use, and an Adviser cannot change it.
7. As an Adviser I change the purpose of a portfolio that accounts follow, and nothing is traded.
8. As a person of the firm I see that a portfolio names a risk profile the firm no longer has.
9. As a person of the firm I see that a part of a portfolio is not categorised, and I am not given a growth share that leaves that part out.
10. As a Customer and as a ComplianceOfficer I receive 403 on every route of this slice.
11. As the author of the advice record (AD4) I ask one question, "does this portfolio name this risk profile", and get one of three answers.
12. As the author of a report of a discretionary service (AD12, reports-roadmap F5) I find the asset categories that its pie graph is drawn from.

---

## 4. Rules

### 4.1 Access and common rules

| ID | Rule |
| --- | --- |
| R1 | **Access.** No new permission. `PUT /instruments/{id}/asset-categories` takes `instruments.manage`, with the rules of `PUT /instruments/{id}` (instruments R1, R2, R4, R4a): missing or dead Bearer → 401, never 302; an Adviser, a ComplianceOfficer and a Customer → 403; a caller of a disabled Tenant → 403; another Tenant's id or an unknown id → 404 for a TenantAdmin, not 403; a SystemAdmin writes any Tenant's Instrument by its PublicId. `PUT /portfolios/{id}/purpose` takes `portfolios.manage`, with the rules of `PUT /portfolios/{id}` (portfolios R1, R2, R3, R16, R17): a ComplianceOfficer and a Customer → 403; another Tenant's id or an unknown id → 404 for a TenantAdmin and an Adviser; a SystemAdmin writes any Tenant's portfolio. The new fields of an Instrument are read with `instruments.read` and those of a portfolio with `portfolios.read`, by everyone who reads the item today. `{id}` and every JSON `id` are PublicIds. |
| R2 | **Who states.** A person with `instruments.manage` states the asset categories of an Instrument, by hand, per Tenant, because the catalog is the Tenant's. A person with `portfolios.manage` states the purpose of a portfolio. Two Tenants may hold the same symbol and categorise it differently. The platform never sets, suggests or changes an asset category or a purpose outside the seeds of §4.7 (roadmap P1). |
| R3 | **It stops nothing.** No assign, rebalance, order, valuation, report or job reads an asset category or a purpose in this slice. A portfolio with no purpose is assigned and rebalanced as today, and an Instrument that is not categorised is traded, valued and reported as today (roadmap P5). The fund update of a managed fund is the first document that reads the asset categories of what is held; it stops nothing either ([fund-update.md](fund-update.md) R23, R25; accepted 2026-12-29, landed 2026-12-29). The daily check of a managed fund reads them too, and stops nothing ([fund-limits.md](fund-limits.md) R9, R14; accepted 2026-12-29, landed 2026-12-29). |

### 4.2 The asset categories of an Instrument

| ID | Rule |
| --- | --- |
| R4 | **Asset category.** One of the nine values of the table below, the categories of assets of the Financial Markets Conduct Regulations 2014 for a discretionary investment management service (Schedule 21 clause 1(2); §11). The list is fixed in code and is the same for every Tenant. An Instrument has **asset categories**: 0 to 9 rows, each a category with a percentage. An Instrument with one row of 100 is of that category. An Instrument with more than one row is a fund, or another asset, that holds more than one kind. An Instrument with no row is **not categorised**. |
| R5 | **Rows.** `assetCategories` is a list of 0 to 9 rows `{ category, percent }`. `category`: one of the nine values by exact name. Each category appears at most once. `percent`: a whole number from 1 to 100. With at least one row the percentages add up to exactly 100. Anything else → 400 `errors.AssetCategories`, `AssetCategories must list each asset category at most once, each with a whole percentage from 1 to 100, and the percentages must add up to 100.` The rows are stored and returned in the order of the table below, not in the order sent. The unit Instrument of a managed fund is created with no asset category, and a person states its rows on the same route as for any Instrument; the platform does not work them out from what the fund holds ([fund-units.md](fund-units.md) R5; accepted 2026-12-25, landed 2026-12-26). |
| R6 | **Note.** `assetCategoryNote`: where the statement comes from, or what the asset is; trimmed, 1 to 500 characters, or `null`; an empty string is stored as `null`. It is required when a row is `Other`, and it then says what the asset is, as the Regulations ask for that category (§11): else 400 `errors.AssetCategoryNote`, `AssetCategoryNote is required when a category is Other: say what the asset is.` With no row it must be `null`, and it is never longer than 500 characters: else 400 `errors.AssetCategoryNote`, `AssetCategoryNote must be at most 500 characters, and is taken only with at least one category.` An Instrument has one note, not one per row. |
| R7 | **What the platform does not work out or check.** It does not work out a category from the issuer country, the quote currency, the symbol, the market data connection or the name, and it checks no category against them. The issuer country of an Instrument is where its issuer is tax resident (instrument-tax-attributes R4). The country that decides between "Australasian" and "international" is another one: for a listed asset, the country of the market it is listed on (Schedule 21 clause 1(3)), which the platform does not hold. And the category of a fund follows what the fund holds, as its provider judges it (§11). So an Instrument with the issuer country `US` may be Australasian equities, and nothing is refused. The platform does not check that a split is right either. |
| R8 | **The write.** `PUT /instruments/{id}/asset-categories` takes `{ assetCategories, assetCategoryNote, rowVersion }` and replaces every row and the note with what the body states. `assetCategories` and `assetCategoryNote` must both be present: `assetCategories` may be an empty list and `assetCategoryNote` may be `null`. A missing one → 400 at the field. Any other field in the body → 400. `rowVersion` is the Instrument's own (instruments R13): missing → 400, stale → 409. Success → 204, and the `rowVersion` of the Instrument always moves, also when the body equals what is stored. A disabled Instrument is taken: a portfolio may still name it and an account may still hold it. Holdings, orders, portfolios and stored reports do not block the write. It raises no domain event. |
| R9 | **Other writes.** `POST /instruments` takes no asset category: a new Instrument is not categorised, and an Adviser, who may create, does not categorise. `PUT /instruments/{id}` still takes `name` and `symbol` only, and refuses `assetCategories` and `assetCategoryNote` with a 400 at the field, as it refuses a tax attribute (instruments R14, R27). `PUT /instruments/{id}/tax-attributes` does not change. Renaming, disabling or enabling an Instrument does not change its asset categories. |
| R10 | **The read.** The item of `GET /instruments` and `GET /instruments/{id}` gains `assetCategories`, every row as `{ category, percent }` in the order of the table, an empty list when there is none, and `assetCategoryNote`. Every caller who can read the Instrument reads them. There is no filter and no sort on them. Every read that embeds an Instrument as `{ id, symbol, name }` is unchanged. |
| R11 | **Existing data.** No back-fill. Every Instrument that exists when the script runs is not categorised, until a person or a seed (§4.7) says otherwise. |

The categories of R4, in their order, with the words of the Regulations:

| Value | The Regulations say | Growth asset (R24) |
| --- | --- | --- |
| `CashAndCashEquivalents` | Cash and cash equivalents | No |
| `NewZealandFixedInterest` | New Zealand fixed interest: fixed-interest assets the country of which is New Zealand | No |
| `InternationalFixedInterest` | International fixed interest: fixed-interest assets the country of which is not New Zealand | No |
| `AustralasianEquities` | Australasian equities: equities the country of which is Australia or New Zealand | Yes |
| `InternationalEquities` | International equities: equities the country of which is not Australia or New Zealand | Yes |
| `ListedProperty` | Listed property | Yes |
| `UnlistedProperty` | Unlisted property | Yes |
| `Commodities` | Commodities | No |
| `Other` | Other. A note says what the asset is (R6) | No |

### 4.3 The purpose of a portfolio

| ID | Rule |
| --- | --- |
| R12 | **Portfolio purpose.** What a firm states that a model portfolio is for: a description, an investment objective and the suited profiles. Each is optional, and a portfolio that states none of them has **no purpose stated**. All three are the firm's words and the firm's judgement. The platform holds them, shows them and checks only their shape (R16). |
| R13 | **Description and objective.** `description`: what the portfolio is, for a person who reads it; `null`, or trimmed, 1 to 1,000 characters, else 400 `errors.Description`, `Description must be at most 1000 characters.` `objective`: the investment objective, which is what the portfolio aims at and over what time; `null`, or trimmed, 1 to 1,000 characters, else 400 `errors.Objective`, `Objective must be at most 1000 characters.` An empty string is stored as `null`. |
| R14 | **Suited profiles.** `suitedProfiles` is a list of 0 to 10 names. Each must be the name of a risk profile of the Tenant, which is a profile of the current version of its risk questionnaire (risk-profiles R5), matched after trimming and without regard to case. Each profile is named at most once. Else 400 `errors.SuitedProfiles`, `SuitedProfiles must name risk profiles of the firm's current risk questionnaire, each once.` A name is stored as the firm's list spells it. For a Tenant that has written no questionnaire the list is that of the starting questionnaire (risk-profiles R7); the write of a purpose stores no version of a questionnaire. An empty list means that the firm has not said whom the portfolio suits. It does not mean that it suits nobody. A change of the suited profiles of a portfolio that an account follows on advice may raise an advice review reason, `SuitedProfilesChanged`, while the firm names that change; the write of a purpose does nothing itself ([advice-review.md](advice-review.md) R16; accepted and landed 2026-12-24). |
| R15 | **A name that leaves the list.** A new version of the questionnaire changes no portfolio. A suited profile whose name is not on the list of the current version stays on the portfolio, and every read gives it with `onList` `false` (roadmap Q7). It counts for nothing in R28. A later write of the purpose must leave it out, since R14 takes names of the current list only. |
| R16 | **What the platform does not check.** It does not check that the suited profiles are neighbours in the firm's list, that a portfolio with a high growth share names a high profile, that two portfolios differ, or that a description says anything true. It compares the asset mix with nothing (roadmap P1; point 9). |
| R17 | **The write.** `PUT /portfolios/{id}/purpose` takes `{ description, objective, suitedProfiles, rowVersion }` and replaces the three with what the body states. All three must be present: `description` and `objective` may be `null`, and `suitedProfiles` may be an empty list. A missing one → 400 at the field. Any other field → 400. `rowVersion` is the portfolio's own: missing → 400, stale → 409 `stale_row_version`. Success → 204, always: the route never answers 202. For an Adviser on a Shared portfolio → 409 `portfolio_shared`, as on `PUT /portfolios/{id}` (portfolios PB3), with the order of checks of PB6: validation, the lookup, `portfolio_shared`, `rowVersion`. A TenantAdmin and a SystemAdmin are not limited (PB5). A disabled portfolio is taken. |
| R18 | **Create and update.** `POST /portfolios` takes `description`, `objective` and `suitedProfiles` beside what it takes today, with the rules of R13 and R14. Each may be left out, which means `null` or an empty list. `PUT /portfolios/{id}` does not take them: a body that names one of the three is refused with a 400 at that field, `… is set with PUT /portfolios/{id}/purpose.`, so that no client believes it changed a purpose. Nothing else of that route changes: a body without the three leaves the purpose as it is. |
| R19 | **A portfolio in use.** A portfolio with Active assignments takes a new purpose as any other. The write proposes no rebalance, enqueues no job, and changes no assignment, no open rebalance and no order: the weights did not change. It raises no domain event. A change of the weights (`PUT /portfolios/{id}`) does not change the purpose. What a change of either means for advice that was given is AD10's. |
| R20 | **When it was stated, and by whom.** A portfolio keeps `PurposeStatedAt`: the time of the last write of its purpose, by `PUT …/purpose` or by a `POST /portfolios` that stated at least one of the three. It is `null` until then. A write that clears all three sets it too. The read gives it as `purposeStatedAt`. The portfolio also keeps who made that write, with the name as it was then, and every write replaces the person with the time. The read gives the person as `purposeStatedBy`, `{ id, name }`. A SystemAdmin has no Tenant, so for one the name is kept and `id` is `null`. `purposeStatedBy` is `null` until the first write, for a purpose that was stated before this was kept, and for one that a seed wrote with no person (accepted and landed 2026-12-25). |
| R21 | **Existing data.** No back-fill. Every portfolio that exists when the script runs has no purpose stated. |

### 4.4 The asset mix of a portfolio

Each rule here is a pure function of the target lines of a portfolio and of the asset categories of their Instruments: no clock, no store, no Customer.

| ID | Rule |
| --- | --- |
| R22 | **Asset mix.** For each category, the **share** is the sum over the target lines of `targetWeight × percent / 100`, where `percent` is the row of that category on the Instrument of the line. A share is exact: a weight has 2 decimals and a percentage has none, so a share has at most 4 decimals, and nothing is rounded. The mix lists the categories with a share above 0, in the order of R4. |
| R23 | **Not categorised.** `notCategorised` is the sum of the target weights of the lines whose Instrument has no row. The shares of the mix and `notCategorised` add up to exactly 100. A disabled Instrument counts as any other. |
| R24 | **Growth share.** The sum of the shares of `AustralasianEquities`, `InternationalEquities`, `ListedProperty` and `UnlistedProperty`. These four are the **growth assets** of this spec: shares and property, as Sorted groups them (§11). The Regulations name no growth asset. `Commodities` and `Other` are not counted. While `notCategorised` is above 0 the growth share is `null`: a figure that leaves a part of the portfolio out is not given. It is a share of the target weights. It is not a level of risk, and the platform reads no risk profile from it. |
| R25 | **Worked out at the read.** Nothing of the mix is stored. It follows the target weights and the asset categories as they are when the portfolio is read, so a new statement about an Instrument changes the mix of every portfolio that names it. An advice record keeps what it showed (R29). The fund limit check of a day reads the asset categories as they are when it is stored, and keeps what it measured ([fund-limits.md](fund-limits.md) R8, R9; accepted 2026-12-29, landed 2026-12-29). |

### 4.5 The reads

| ID | Rule |
| --- | --- |
| R26 | **The portfolio item.** The item of `GET /portfolios` and `GET /portfolios/{id}` gains: `description`; `objective`; `suitedProfiles`, each `{ name, onList }`, first those on the firm's current list in the order of that list, then the others by name; `purposeStatedAt`; `purposeStatedBy` (R20; accepted and landed 2026-12-25); and `assetMix`, `{ categories, notCategorised, growthShare }` with `categories` as a list of `{ category, share }`. Each line of the item gains `assetCategories`, the rows of its Instrument as on the instrument item (R10). `onList` is worked out from the questionnaire of the portfolio's Tenant, for a SystemAdmin too. There is no filter and no sort on any of them. |
| R27 | **Other reads.** `GET /accounts/{id}/portfolio`, the reads of a rebalance and of an order, the holdings and every report are unchanged. A Customer and a ComplianceOfficer have no portfolio permission and no instrument permission, and read nothing of this slice on a route of this slice. Both read a portfolio as a given advice record keeps it, with its purpose, its lines and its asset mix, and a ComplianceOfficer also as a record in preparation shows it; that is a read of the advice record, under its permission (advice-records R37, R40; accepted and landed 2026-12-23). A ComplianceOfficer reads there who stated the purpose; a Customer does not (advice-records R40; accepted and landed 2026-12-25). |

### 4.6 What the fields mean for later items

Not called by anything in this slice. Written here so that AD4, AD12 and the yearly report start from one contract.

| ID | Rule |
| --- | --- |
| R28 | **One question.** A later item asks `Portfolio.MatchFor(profileName, currentList)` and nothing else about the suited profiles. It answers one of three: `NotStated`, when the portfolio has no suited profile that is on the current list; `Named`, when the profile is among them, without regard to case; `NotNamed` otherwise. `NotStated` is never read as "suits" or as "does not suit". The answer says what the firm stated. It does not say that a portfolio is suitable for a Customer (R34). The advice record asks it for each recommendation that has a portfolio, with the profile set in the Customer's current assessment, and adds an answer of its own, `NoProfile`, for a Customer who has none: the profile match (advice-records R22; accepted and landed 2026-12-23). |
| R29 | **What an advice record keeps.** An advice record that recommends a portfolio keeps the description, the objective, the suited profiles, the target lines and the asset mix as they were when it was given (roadmap P2). This slice stores no history, so that copy is the only one. The advice record stores it as the portfolio item of R26 at the moment it is given, written once (advice-records R27, §6; accepted and landed 2026-12-23). It keeps `purposeStatedAt` and `purposeStatedBy` with the rest, so a given record says for good who stated what the portfolio suits, and when, whatever is written on the portfolio afterwards (accepted and landed 2026-12-25). The advice review check compares that copy with the portfolio of today ([advice-review.md](advice-review.md) R16, R17; accepted and landed 2026-12-24). |
| R30 | **What a document of a discretionary service reads.** A pie graph by asset category is drawn from the asset mix of R22, or from the same rows applied to what an account holds. In a list of the largest assets, an Instrument with one row has that category as its type, and an Instrument with more than one row is "an interest in a diversified fund" (Schedule 21 clause 27(4)). A note of an `Other` row is the explanation that the Regulations ask for with that category. The Fund Update of a managed fund does so for what the fund holds. `Unknown`, for an Instrument with no row, and `DiversifiedFund`, for the type of one with more than one row, are words of that spec and no asset category ([fund-update.md](fund-update.md) R23, R25; accepted 2026-12-29, landed 2026-12-29). |

### 4.7 Seeds

| ID | Rule |
| --- | --- |
| R31 | **The demo catalog.** `DemoCatalog` holds one asset category of 100 for each of its 18 instruments, as §5.1 lists them. The demo seed and `TestSeed` write it on an instrument they create, and on a demo catalog instrument that exists and is not categorised. An instrument that has a row is left unchanged. The two simulated instruments of the seed base get theirs by the same rule: `ACME.SIM` international equities, `KIWI.SIM` Australasian equities. The disabled `NZD-CASH` of `TestSeed` gets none. The log line of demo-tenant-seed R12 gains `instruments categorised 18, already categorised 0`. |
| R32 | **The seeded portfolios.** The portfolio of `TestSeed`, "Demo Growth", and the two of the rich seed, "Global equities" and "NZ income", get the purpose of §5.1 when a seed creates them. `TestSeed` also writes it on its portfolio when that exists with no purpose stated. The rich seed creates its portfolios once, so a database where it has run keeps them with no purpose stated until a person states one. The texts are invented, as every fact of a seed is (roadmap P10). |

### 4.8 What it never says

| ID | Rule |
| --- | --- |
| R33 | **A suited profile is a risk profile.** It is never a risk rating, and no read of this spec returns one (roadmap P3). |
| R34 | **No claim.** No field, name or message of this spec says that a portfolio is suitable, appropriate or recommended for a Customer, that a category is correct, or that a growth share is a measure of risk. "Suited profiles" names what the firm stated about its own model. `Named` and `NotNamed` say whether a name is on that statement (roadmap P1, P6). |
| R35 | **No event, no job.** No write of this spec raises a domain event or an outbox event, and no job runs for an asset category or a purpose. |

Policies: none added. `instruments.manage` writes the asset categories; `portfolios.manage` writes the purpose.

---

## 5. Domain

| Type | Kind | Notes |
| --- | --- | --- |
| `AssetCategory` | enum (new) | The nine values of R4, numbered 1 to 9 in that order. `IsGrowth` for 4 to 7 (R24). There is no value for "not categorised": it is an Instrument with no row |
| `InstrumentAssetCategory` | entity (new), child of `Instrument` | `TenantId`, `InstrumentId`, `Category`, `Percent`. Built only by `Instrument`, which passes its `TenantId` down |
| `Instrument` | aggregate (existing) | `AssetCategories`, `AssetCategoryNote`. `SetAssetCategories(rows, note)` holds R5 and R6 and replaces the rows. `Create`, `Rename`, `Disable`, `Enable` and `SetTaxAttributes` do not change |
| `PortfolioSuitedProfile` | entity (new), child of `Portfolio` | `TenantId`, `PortfolioId`, `Name` |
| `Portfolio` | aggregate (existing) | `Description`, `Objective`, `SuitedProfiles`, `PurposeStatedAt`, `PurposeStatedByUserId`, `PurposeStatedByName`. `StatePurpose(description, objective, names, at, by)` holds the shape of R13 and of R14 that needs no list: at most 10 names, each once, each 1 to 50 characters. `MatchFor(profileName, currentList)` is R28. `Create` takes a purpose. `Rename`, `ReplaceLines`, `ApplySettings` and `Disable` do not change |
| `SuitedProfileMatch` | enum (new) | `NotStated`, `Named`, `NotNamed` |
| `AssetMix` | value object (new) | `Shares` (category and share), `NotCategorised`, `GrowthShare` (`decimal?`). `AssetMix.Of(lines)` takes each target weight with the rows of its Instrument and holds R22 to R24 |
| `RiskQuestionnaireVersion`, `PortfolioLine`, `AccountPortfolioAssignment`, `Rebalance` | — | Unchanged |

Invariants:

- An Instrument has at most one row per category. With at least one row its percentages add up to 100, and each is a whole number from 1 to 100.
- An Instrument with an `Other` row has a note. An Instrument with no row has no note.
- A row belongs to the Tenant of its Instrument, and a suited profile to the Tenant of its portfolio.
- A portfolio has at most 10 suited profiles, and no name twice without regard to case.
- `PurposeStatedAt` is set once a purpose was written, and is never cleared.
- The person who stated a purpose is that of the last write: a name, with the id of a person of the portfolio's Tenant or with none. A write with no person clears the one before (accepted and landed 2026-12-25).
- The shares of an asset mix and its `NotCategorised` add up to 100. `GrowthShare` is `null` exactly when `NotCategorised` is above 0.
- `AssetMix.Of` and `MatchFor` depend on what they are given and on nothing else: no clock, no store.

That each suited profile is on the firm's list when it is written (R14) is held by Application, which reads the current version. The domain cannot hold it afterwards, because the list changes without the portfolio (R15).

Domain events:

- None.

Update [domain-model.md](../domain-model.md) in the same change.

### 5.1 What the seeds state

The asset categories of the demo catalog, each one row of 100:

| Symbols | Category |
| --- | --- |
| `AIA`, `FPH`, `MEL` (listed in New Zealand); `BHP`, `CBA`, `WOW` (listed in Australia); `KIWI.SIM` | `AustralasianEquities` |
| `VTI`, `AAPL`, `MSFT`, `SAP`, `AIR`, `OR`, `SHEL`, `HSBA`, `ULVR`, `7203`, `6758`, `9984`; `ACME.SIM` | `InternationalEquities` |

No instrument of the demo catalog is a bond, cash or a property fund, so every seeded portfolio has a growth share of 100 (§11, "Found while writing"). `VTI` is a fund of United States shares. It holds a little cash, which the row leaves out.

The purpose of the seeded portfolios. The suited profiles are names of the starting questionnaire; a seed leaves out a name that the Tenant's current list does not have.

| Portfolio | Description | Objective | Suited profiles |
| --- | --- | --- | --- |
| Demo Growth | One fund of United States shares. | Growth over ten years or more. The value can fall a long way in a bad year. | Growth, Aggressive |
| Global equities | A fund of United States shares and two large United States companies. | Growth over ten years or more. The value can fall a long way in a bad year. | Growth, Aggressive |
| NZ income | Three New Zealand companies that pay regular dividends. | Dividend income in New Zealand dollars, with some growth. All of it is in shares, so the value can fall a long way. | Growth |

---

## 6. Database

Forward only. Do not add EF migrations.

Script `database/schema/0096_portfolio_purpose.sql`:

| Table | Change | Index / FK |
| --- | --- | --- |
| `Instruments` | add `AssetCategoryNote nvarchar(500) NULL` | — |
| `InstrumentAssetCategories` | add. `Id`, `TenantId`, `InstrumentId`, `Category tinyint`, `Percent tinyint`. Audit. No PublicId and no RowVersion: a row is never addressed over HTTP, and the Instrument's token guards the write (R8) | Unique `(InstrumentId, Category)`. FK `(TenantId, InstrumentId)` → `Instruments (TenantId, Id)`; FK `TenantId` → `Tenants`. CHECK `Category` 1 to 9; CHECK `Percent` 1 to 100 |
| `Portfolios` | add `Description nvarchar(1000) NULL`, `Objective nvarchar(1000) NULL`, `PurposeStatedAt datetimeoffset NULL` | — |
| `PortfolioSuitedProfiles` | add. `Id`, `TenantId`, `PortfolioId`, `Name nvarchar(50)`. Audit. No PublicId and no RowVersion | Unique `(PortfolioId, Name)`. FK `(TenantId, PortfolioId)` → `Portfolios (TenantId, Id)`; FK `TenantId` → `Tenants` |

Script `database/schema/0103_portfolio_purpose_stated_by.sql` (accepted and landed 2026-12-25): `Portfolios` gains `PurposeStatedByUserId int NULL` and `PurposeStatedByName nvarchar(200) NULL`. FK `(TenantId, PurposeStatedByUserId)` → `Users (TenantId, Id)`; index on `PurposeStatedByUserId`; CHECK a name when there is an id, and a `PurposeStatedAt` when there is a name. No back-fill: `LastModifiedBy` holds the last person who wrote the portfolio for any reason, so it does not say who stated the purpose.

Every FK is RESTRICT. The composite keys use `UQ_Instruments_TenantId_Id` and `UQ_Portfolios_TenantId_Id`, which exist ([tenant-composite-keys](../fixes/tenant-composite-keys.md)). No back-fill (R11, R21): the script writes no row, and the seeds categorise the demo catalog.

A suited profile is a name and not a key to a row of `RiskQuestionnaireProfiles`. The rows of a questionnaire belong to one version and a new version has new rows, so a key would point at a list that is no longer the firm's (point 8).

These are held by the domain, since they span rows: the percentages of an Instrument add up to 100; a note goes with an `Other` row and with no empty list.

Update [database-design.md](../database-design.md) in the same change.

---

## 7. Application use cases

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Command | `SetInstrumentAssetCategories` (new) | none | R1, R5, R6, R8. Finds the Instrument as `UpdateInstrument` does |
| Command | `SetPortfolioPurpose` (new) | none | R1, R13, R14, R17, R19, R20. Finds the portfolio as `UpdatePortfolio` does, and asks `PortfolioBook` for PB3 |
| Command | `CreatePortfolio` (existing) | the PublicId | Takes the purpose (R18) |
| Command | `UpdatePortfolio` (existing) | unchanged | Refuses the three fields (R18) |
| Command | `CreateInstrument`, `UpdateInstrument`, `SetInstrumentTaxAttributes` (existing) | unchanged | `UpdateInstrument` refuses the two fields (R9) |
| Query | `GetInstruments`, `GetInstrumentById` (existing) | the item with `assetCategories` and `assetCategoryNote` | R10 |
| Query | `GetPortfolios`, `GetPortfolioById` (existing) | the item with the purpose, the asset mix and the rows of each line | R15, R22 to R26 |

Where each rule lives:

| Rule | Where |
| --- | --- |
| The rows and the note (R5, R6) | `Instrument.SetAssetCategories`; the validator reports what the same domain rules return, so a rule and its message are written once |
| The names of the current list (R14, R15) | Application, through the reader of the current questionnaire version that risk-profiles has (`RiskQuestionnaireReader`). It reads the constant for a Tenant with no row and stores nothing |
| The Shared portfolio (R17) | `PortfolioBook.EnsureNotSharedAsync`, as `UpdatePortfolio` calls it |
| The asset mix and the growth share (R22 to R24) | `AssetMix.Of` in Domain. The two portfolio reads call it |
| The question of R28 | `Portfolio.MatchFor` in Domain. Nothing calls it in this slice but its tests |

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| PUT | `/instruments/{id}/asset-categories` | `instruments.manage` | 204 (R8) | 400 / 401 / 403 / 404 / 409 |
| PUT | `/portfolios/{id}/purpose` | `portfolios.manage` | 204 (R17) | 400 / 401 / 403 / 404 / 409 `stale_row_version` / 409 `portfolio_shared` |
| GET | `/instruments`, `/instruments/{id}` | unchanged | the item gains `assetCategories` and `assetCategoryNote` (R10) | — |
| GET | `/portfolios`, `/portfolios/{id}` | unchanged | the item gains the fields of R26 | — |
| POST | `/portfolios` | unchanged | takes the purpose (R18) | 400 |
| PUT | `/portfolios/{id}` | unchanged | unchanged; one of the three fields in the body → 400 (R18) | — |
| POST | `/instruments`; PUT `/instruments/{id}` | unchanged | unchanged; an asset category in the body of the `PUT` → 400 (R9) | — |

Two routes are new, both under prefixes that exist. The Adviser Portal BFF proxies `/portfolios`, `/instruments` and `/tenants` already ([bff-adviser-portal.md](bff-adviser-portal.md) §8.3), and the Back Office calls `webapi` with Bearer. No allow-list changes. Neither `PUT` takes an `Idempotency-Key`: each states the whole result.

### 8.1 Bodies

The two writes and the new fields of the portfolio item are in §1.1.

An Instrument of one category: `{ "assetCategories": [ { "category": "InternationalEquities", "percent": 100 } ], "assetCategoryNote": null, "rowVersion": "<base64>" }`.

Take every asset category off again: `{ "assetCategories": [], "assetCategoryNote": null, "rowVersion": "<base64>" }`.

The instrument item (the other fields are those of instruments §8.1):

```json
{
  "id": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "symbol": "BAL",
  "name": "Balanced Fund",
  "quoteCurrency": "NZD",
  "isActive": true,
  "assetCategories": [
    { "category": "CashAndCashEquivalents", "percent": 5 },
    { "category": "NewZealandFixedInterest", "percent": 10 },
    { "category": "InternationalFixedInterest", "percent": 20 },
    { "category": "AustralasianEquities", "percent": 25 },
    { "category": "InternationalEquities", "percent": 35 },
    { "category": "ListedProperty", "percent": 5 }
  ],
  "assetCategoryNote": "From the fund's target mix, as its manager published it in September 2026.",
  "rowVersion": "<base64>"
}
```

An Instrument nobody has categorised has `"assetCategories": [], "assetCategoryNote": null`.

Create a portfolio with its purpose:

```json
{
  "name": "Balanced model",
  "baseCurrency": "NZD",
  "lines": [
    { "instrumentId": "…", "targetWeight": 15.00 },
    { "instrumentId": "…", "targetWeight": 25.00 },
    { "instrumentId": "…", "targetWeight": 30.00 },
    { "instrumentId": "…", "targetWeight": 30.00 }
  ],
  "description": "A mix of shares and bonds through four holdings, about three fifths in growth assets.",
  "objective": "Moderate growth over ten years or more, with smaller falls in value than a portfolio of shares alone.",
  "suitedProfiles": ["Balanced"]
}
```

A line of the portfolio item:

```json
{
  "instrumentId": "…",
  "symbol": "AIA",
  "name": "Auckland International Airport",
  "targetWeight": 15.00,
  "sortOrder": 0,
  "assetCategories": [ { "category": "AustralasianEquities", "percent": 100 } ]
}
```

A portfolio with no purpose stated and one line that is not categorised has `"description": null, "objective": null, "suitedProfiles": [], "purposeStatedAt": null`, and an `assetMix` with that line's weight in `notCategorised` and `"growthShare": null`.

### 8.2 Errors

All refusals are ordinary validation (400 with `errors`), except the two 409s, which exist. No `code` or `target` of [api-design.md](../api-design.md) §4.1 or §4.2 is added.

| Case | Answer |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| An Adviser, a ComplianceOfficer or a Customer on `PUT /instruments/{id}/asset-categories` | 403 |
| A ComplianceOfficer or a Customer on `PUT /portfolios/{id}/purpose` | 403 |
| A caller of a disabled Tenant | 403 |
| An unknown id; another Tenant's id for a caller who is not a SystemAdmin | 404, not 403 |
| `assetCategories` or `assetCategoryNote` not in the body; any other field | 400 (R8) |
| A category that is not one of the nine; a category twice; a percentage that is not a whole number from 1 to 100; percentages that do not add up to 100; a tenth row | 400 `errors.AssetCategories` (R5) |
| An `Other` row with no note; a note with no row; a note longer than 500 characters | 400 `errors.AssetCategoryNote` (R6) |
| `description`, `objective` or `suitedProfiles` not in the body of the purpose; any other field | 400 (R17) |
| A description or an objective longer than 1,000 characters | 400 `errors.Description`, `errors.Objective` (R13) |
| A name that is no risk profile of the firm's current list; a profile twice; an 11th name | 400 `errors.SuitedProfiles` (R14) |
| `rowVersion` missing; stale | 400; 409 `stale_row_version` |
| An Adviser on a Shared portfolio | 409 `portfolio_shared` (R17) |
| `description`, `objective` or `suitedProfiles` on `PUT /portfolios/{id}`; `assetCategories` or `assetCategoryNote` on `PUT /instruments/{id}` | 400 at the field (R9, R18) |

A portfolio with no purpose, an Instrument that is not categorised, a suited profile that is off the list and a growth share of any size are not errors.

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these rules.

---

## 9. UI

Two page contracts gained a section with the acceptance. Neither page says that a portfolio is suitable for a Customer (R34).

### 9.1 Back Office

Page contract: [back-office-instruments.md](../backoffice/back-office-instruments.md), which holds the section "Asset categories" with BO-I13 to BO-I16.

| ID | Behaviour |
| --- | --- |
| BO-I13 | The detail page `/instruments/{id}` has a section "Asset categories" under "Tax attributes". It shows a table with one line per row of `assetCategories`: Category and Percent. "Add category" adds a line; each line can be removed. Under the table is the field "Note". The page says: "A share or a bond has one category at 100. A fund that holds more than one kind of asset gets a line for each kind. The percentages add up to 100." With no line it says "Not categorised". |
| BO-I14 | The Category options read "Cash and cash equivalents", "New Zealand fixed interest", "International fixed interest", "Australasian equities", "International equities", "Listed property", "Unlisted property", "Commodities" and "Other (say what it is in the note)". The page fills in no category from the issuer country, the quote currency or the symbol, and it does not complete a percentage. |
| BO-I15 | "Save asset categories" sends `PUT /instruments/{id}/asset-categories` with every line, the note and the `rowVersion` of the loaded item, then reloads the item, so that the tax attributes form has the new `rowVersion` too. `errors.AssetCategories` is shown under the table and `errors.AssetCategoryNote` at the note. A 409 reloads the item and shows the short conflict message of BO-I5. The rename form, the tax attributes form and the disable and enable actions do not send an asset category. |
| BO-I16 | The list `/instruments` gains the column "Asset category": the label of the one category; "Several (n)" for an Instrument with n rows; "Not categorised" with no row. The create page `/instruments/new` does not change. |

### 9.2 Adviser Portal

Page contract: [adviser-portal-portfolios.md](../adviser-portal/adviser-portal-portfolios.md), which holds the section "What a portfolio is for" with P21 to P26. Calls: `GET /portfolios/{id}`, `PUT /portfolios/{id}/purpose`, `POST /portfolios`, and `GET /tenants/{tenantId}/risk-questionnaire` for the Tenant of the signed-in person. The BFF proxies all of them.

| ID | Behaviour |
| --- | --- |
| P21 | `/portfolios/:id` shows a block "What it is for" above the target lines: "Description", "Investment objective" and "Suits risk profiles", each with its value or "Not stated". The suited profiles are the names in the order of the item. A name with `onList` `false` is followed by "(no longer on the firm's list)". Under the block: "Stated <time> by <name>", "Stated <time>" when `purposeStatedBy` is `null`, or nothing while `purposeStatedAt` is `null` (accepted and landed 2026-12-25). |
| P22 | `/portfolios/:id` shows a block "Asset mix": a table Category, Share, with one line for each category of `assetMix` under the labels of BO-I14 ("Other" for the last), and a line "Not categorised" when that share is above 0. Under it "Growth assets: <share>%", or, while `growthShare` is `null`, "Growth assets: not known. Some instruments have no asset category." and under that "Growth assets are equities and property. The shares are of the target weights, not of what an account holds." The target lines table gains the column "Asset category", as BO-I16 words it. A share is shown with up to 2 decimals. |
| P23 | "Edit what it is for" in the block of P21 opens the form `/portfolios/:id/purpose`: "Description" and "Investment objective" as text areas, and "Suits risk profiles" as one checkbox for each risk profile of the firm, in the order of the firm's list, with the description of the profile under its name. A name the portfolio holds that is off the list is shown as text with "(no longer on the firm's list; it is removed when you save)" and is not sent. "Save" sends `PUT /portfolios/{id}/purpose` with the `rowVersion` of the loaded item and returns to `/portfolios/:id`. There is no confirmation dialog: nothing is traded. Under the checkboxes: "This is your firm's statement about the portfolio. It changes no account and proposes no rebalance." |
| P24 | A 409 of the save is handled as P12 says: `stale_row_version` shows the conflict notice and refetches; `portfolio_shared`, or any other code, shows the server `detail` and keeps what was typed. A 400 is shown at its field. |
| P25 | The create form `/portfolios/new` gains the three fields of P23, all optional, and sends them with `POST /portfolios`. The form `/portfolios/:id/edit` does not change and sends none of them. |
| P26 | The list `/portfolios` gains the column "Suits": the names that are on the list, joined by commas, or "Not stated". The Assign control of the account page does not change. |

Customer Portal: no change.

### 9.3 Seeds and hosting

- The demo seed, `TestSeed` and the rich seed: R31, R32.
- The script of §6 runs with the schema applicator on the next start of `webapi` or `worker`. It adds four columns and two empty tables.
- No setting, no AppHost resource, no secret, no job. The simulator does not change.

---

## 10. Tests

The tests are the executable form of §4; §12 says where each part is tested. The partitions are `Instruments` and `Portfolios`, with `BackOffice` for the page of an Instrument. The new functional fixtures are `[Parallelizable]`. There is no test of the simulator or of the Customer Portal: neither changes.

---

## 11. Locked in this spec

No new ADR. [ADR 0010](../adr/0010-instrument-catalog.md) has a dated amendment (2026-12-23) that names the new table and column. The ADR keeps `InstrumentKind` out. An asset category says what kind of asset an Instrument is, for advice and for reports, and it changes nothing that an Instrument does. A kind with behaviour of its own stays out.

| Item | Lock |
| --- | --- |
| Asset categories | The nine of Schedule 21 clause 1(2), fixed in code; rows of a category and a whole percentage that add up to 100; no row means not categorised |
| Who categorises | `instruments.manage`, by hand, per Tenant. Nothing is worked out and nothing is checked against the issuer country |
| The purpose | A description, an investment objective and the suited profiles, all optional, on a route of their own |
| Suited profiles | Names of the firm's current list of risk profiles, kept as names; a name off the list stays and is marked |
| The asset mix | The shares of the target weights by category, exact, worked out at each read; the share that is not categorised beside them |
| The growth share | The two equity and the two property categories; not given while a part is not categorised |
| A portfolio in use | Takes a new purpose; nothing is proposed, traded or changed on an assignment |
| A Shared portfolio | An Adviser cannot state its purpose, as they cannot change it |
| The platform | Compares the mix with nothing, and works out no level of risk |
| Later items | One question, `Portfolio.MatchFor`, with three answers |
| Pages | The Back Office instrument page and the Adviser Portal portfolio pages, in this slice |
| Script | One: two tables, four columns |
| Permissions, problem codes, events, ports, jobs | None added |

### What was read for this spec

Read on 2026-12-22 from the local copies in `laws/`. A person states; the platform adds up (roadmap P1).

| What this spec does | What was read |
| --- | --- |
| The nine categories (R4) | Financial Markets Conduct Regulations 2014, as at 1 July 2026, Schedule 21 clause 1(2), read again in full with clause 1(1): "The categories of assets for the purposes of this schedule are the following", and the nine. Schedule 4 clause 1(4), for a managed fund, has the same list |
| A person states the category, and "Australasian" does not follow from the issuer country (R7) | The same Schedule, clause 1(3): "The country of an asset is, if the asset is approved for trading on 1 or more financial product markets, the country of the financial product market that has primary jurisdiction for the listing requirements for the asset", else the country in which the issuing entity is incorporated, else where the issuer or the asset is located. Clause 1(3A): New Zealand may be treated as the country of a fixed-interest asset that is denominated in New Zealand currency, or hedged into it |
| A split over several categories (R4, R5) | The same Schedule, clause 28(2) and its example: the pie graph "must be based on the information that the provider judges to be the most appropriate to produce an accurate representation of the assets", and "if a fund in which the model portfolio invests is a US equities fund, the provider may judge the most appropriate classification of the model portfolio's holdings of that fund to be international equities with an allowance for some cash held by the fund". Clause 27(4): when a model portfolio includes an interest in a fund "and there is no one asset type that is judged to be the most appropriate, the asset must be classified as an interest in a diversified fund" |
| A note with `Other` (R6) | The same Schedule, clause 28(1): if the category "other" is used, the proposal includes "an explanation of the nature of each of the financial products included in that category". Regulation 211(2)(ea) says the same of the yearly report |
| An investment objective and a target mix of a model portfolio (R12, R13, R22) | The same Schedule, clause 1(1): a model portfolio of assets "means 1 or more lists of the financial products, and proportions of the financial products, that are used as a model on which to base an investment strategy". Clause 27(2): the investment proposal describes the investment strategy, "including the investment objectives and a diagram or other description summarising the target investment mix under the strategy". Clause 27(3): for a strategy based on a model portfolio, a pie graph by the asset categories and the 10 highest-value individual assets with their name, country, type, credit rating and proportion |
| The same categories serve the yearly report (R30) | Regulation 211(1)(l), with (2)(ea) and (2)(eb): "a pie graph showing the composition of the financial products in the investor's portfolio at the end of the disclosure year, according to the asset categories specified in clause 1(2) of Schedule 21" |
| "Not categorised" as a share of its own (R23) | The same Regulations, Schedule 4 clause 68: a fund update shows the mix by category "but including the category 'unknown' for assets for which the manager does not know, and cannot reliably assess, the appropriate category". Schedule 21 has no such category; this spec keeps the unknown part apart in the same way |
| A firm states what a model is for, and an Adviser may rest on it (R2, R12, R17) | Code of Professional Conduct for Financial Advice Services, version 2, standard 3 and its commentary, read again: reasonable grounds in relation to "any strategy supporting the financial advice" and "any financial advice product covered by the financial advice"; and "A person who gives financial advice may rely on another person's assessment of a financial advice product or strategy. The person giving the financial advice should be able to demonstrate that it is reasonable to rely on the other person's assessment." FMA, guidance "Reasonable grounds for financial advice about financial products" (February 2023), the parts "Exercise professional judgement" and "Consider your client's relevant circumstances", read again: "If you rely on someone else's assessment of a financial advice product or strategy, you should be able to demonstrate that it is reasonable to rely on their assessment", and "If your financial advice is based on an investment strategy, this may help support the suitability of the advice. Asset allocation and diversification are important principles of wealth management advice" |
| A portfolio names the risk profiles it suits, for the advice record to compare (R14, R28) | FMA, "Financial Advice Provider Monitoring Insights" (30 May 2024), the section "Suitability of advice", as the roadmap read it: recommendations "outside of a client's risk tolerance without rationale". FMA, DIMS licensing guide, Part B4, version 5 (December 2024), page 16, read again: a provider explains how it will "Match the investment strategy to the investor's investment objectives and authority" and "Describe the investment strategy to them" |
| Growth assets are shares and property (R24) | Sorted (Te Ara Ahunga Ora Retirement Commission), "KiwiSaver: which fund suits?", as saved on 2026-12-22, page modified 28 April 2026: "the proportion of growth assets (shares, commercial property, derivatives)". Sorted, "Types of investments", as saved on 2026-12-22: "Alternatives" are what falls "outside the standard asset classes of cash, bonds, shares and property", and include commodities. Both were found and saved for this spec |
| No level of risk is read from the growth share (R16, R24) | The same page of Sorted: "At Sorted, we group the funds into five categories in this way", by the proportion in growth assets: Defensive 0–9.9%, Conservative 10–34.9%, Balanced 35–62.9%, Growth 63–89.9%, Aggressive 90–100%. It is one publisher's grouping of KiwiSaver funds. The platform does not apply it (point 9) |

Not read:

- The Financial Markets Conduct Act 2013, again. The roadmap read sections 431A to 431U and 432A to 441. No section names an asset category or a model portfolio, and no rule of this spec rests on one.
- Schedule 21 clauses 2 to 24 and 33 to 44, and the rest of Schedule 4. The risk indicator of a managed fund (Schedule 4 clauses 5 to 8AA) was not read, and this spec works out no indicator.
- A definition of "fixed interest", "equities" and "property" in the Regulations, if there is one. A search of the local copy for "Australasian equities" found the list in clause 1 of Schedules 4 and 21 and nowhere else. What a category means is left to the person who states it.
- Any standard for classifying assets by an index provider or an industry body.
- The product disclosure of any fund. The split of `BAL` in §1.1 is invented.

Nothing read says that a model portfolio must state which risk profiles it suits, or what a growth asset is. The Regulations give the nine categories and ask for a described strategy with a target mix. The suited profiles and the growth share are choices of this spec.

### Points confirmed

Each point states the recommendation, written into the rules above, and the alternative. All twenty were confirmed as recommended on 2026-12-23, with the acceptance.

1. **The pages are in this slice** (§9; the item's "Changes" names "the portfolio form" and "the Back Office instrument page", and AD6 names "what a portfolio is for on its form" again). Recommended: here. Both pages exist, the additions are small, and without them the only way to categorise an Instrument is the API. The tax attributes of an Instrument came with their Back Office section in one slice. AD6 loses that part. Alternative: the API only, as AD1 and AD2, and the pages in AD6.
2. **An Instrument is split over categories, in whole percentages that add up to 100** (R4, R5; the item says "an asset category"). Recommended: rows. A model portfolio is often made of funds that hold shares and bonds. With one category such a fund can only be "other", and the growth share of a portfolio of them is wrong. The Regulations expect the case twice (§11: clause 27(4) and the example of clause 28(2)). A share is still one row of 100, and a list in the API is costly to add later. Alternative A: one category per Instrument, as the item says. Alternative B: one category, with a tenth value "diversified fund", which gives a slice of the pie graph that the Regulations do not have.
3. **The nine categories of Schedule 21 clause 1(2), fixed in code** (R4; the item's recommendation). Recommended: the investment proposal (AD12) and the yearly report (reports-roadmap F5) need exactly these. Alternative: a list per Tenant, which no report could read; or a tenth category "unknown", as Schedule 4 has, in place of the share that is not categorised.
4. **A person states the category, and the platform checks it against nothing** (R7; the item's "Also decide"). Recommended. Clause 1(3) decides the country by the market of the listing, and the platform holds no market for an Instrument. The issuer country it holds is the tax residence, which is another thing. And a fund's category follows what the fund holds. Alternative A: work out "Australasian" or "international" from the issuer country, which is wrong for a fund of United States shares that is listed in New Zealand. Alternative B: a 400 when the two disagree, as the tax attributes have for `NZ` and `NotForeign`; that agreement follows from a definition, and this one does not.
5. **A note per Instrument, required with `Other`** (R6). Recommended: the Regulations ask for an explanation of each product in that category, and for a split the note says where the percentages come from. Alternative: a note per row; or no note.
6. **A route of its own under `instruments.manage`, and nothing at create** (R8, R9). Recommended: as the tax attributes. An Adviser creates an Instrument and does not categorise it, and reads a share that is not categorised until a TenantAdmin does. Alternative: `instruments.create` may categorise, so that an Adviser who builds a model can complete it alone.
7. **A portfolio states a description, an investment objective and the suited profiles, and each is optional** (R12 to R14). Recommended: nothing read asks for them, and a firm that uses portfolios without advice loses nothing on the day this lands (roadmap P5). Whether an assignment needs a purpose is AD5's question. Alternative: required at create; or required before a portfolio is assigned.
8. **The suited profiles are names of the firm's current list, kept as names** (R14, R15, §6). Recommended. The list of profiles is part of a version of the questionnaire, and a version never changes. A key to its rows would point at an old list after the next write. A name stays readable, the read says when it is off the list, and AD4 compares by name, as an assessment's `profileOnList` does (risk-profiles R28). Alternative A: keys that the write of a questionnaire moves to the new version, which makes that write change every portfolio. Alternative B: a lowest and a highest profile in place of a set.
9. **A person states what a portfolio suits; the platform shows the asset mix and the growth share beside it and compares nothing** (R16, R24; the item's "Also decide"). Recommended: the roadmap's P1. A firm's profiles are its own names, and nothing read says which mix belongs to which. Alternative A: the platform works out a profile from the growth share by the ranges of Sorted, which are one publisher's grouping of KiwiSaver funds into five types that a firm need not have. Alternative B: a mark when the growth share and the suited profiles are far apart, which needs the same table.
10. **Growth assets are the two equity and the two property categories; no growth share while a part is not categorised** (R24). Recommended: it is what the one published definition found says, and a partial figure would read as a low one. `Commodities` and `Other` are in neither group. Alternative A: a setting of the Tenant that says which categories are growth. Alternative B: no growth share, only the mix. Alternative C: a growth share of the categorised part, with a mark.
11. **The purpose has a route of its own; create takes it; `PUT /portfolios/{id}` refuses it** (R17, R18). Recommended. `PUT /portfolios/{id}` answers 202 and proposes rebalances when weights change, and a change of the purpose must never do that. The edit form of today sends that `PUT` without the three fields, and must not clear them. Alternative: three more fields on `PUT /portfolios/{id}`, where a field that is left out keeps its value, as its settings do; a client could then not tell "left out" from "cleared" without care.
12. **A portfolio in use may change its purpose, and nothing follows in this slice** (R19; the item's "Also decide"). Recommended: as the item. The advice record keeps what it saw (R29), and AD10 raises the reason. `purposeStatedAt` says when. Alternative: refuse while a portfolio has Active assignments, which would freeze the description of every model in use.
13. **An Adviser states the purpose of a portfolio they may change, and not of a Shared one** (R17). Recommended: the person who builds a model says what it is for, and the firm's models belong to the TenantAdmin (portfolios §4.1). The Code lets an Adviser rest on another person's assessment of a strategy. Alternative: a TenantAdmin only, with a new permission, so that every statement is the firm's.
14. **No new permission, and a Customer and a ComplianceOfficer read nothing** (R1, R27). Recommended: a Customer reads what their portfolio is for with their advice (AD4, AD8), kept as it was given. A ComplianceOfficer has no portfolio read today. Alternative: `GET /accounts/{id}/portfolio`, which a Customer may call, gains the purpose and the mix now.
15. **The asset mix is worked out at each read, exact, and not stored** (R22, R25). Recommended: one source, the weights and the rows. Whole percentages keep a share to 4 decimals with no rounding, so the shares add up to 100. Alternative: percentages with decimals and shares rounded to 2 places, which then do not always add up.
16. **The seeds categorise the demo catalog and state the purpose of the three seeded portfolios** (R31, R32; roadmap P10). Recommended: the pages of this slice then show something on the showcase. A database where the rich seed has run keeps its two portfolios without a purpose. Alternative: no seed, as AD1 and AD2 (their points 19 and 20).
17. **No domain event and no history** (R19, R35). Recommended: nothing subscribes, and an advice record keeps its own copy. Alternative: an event `PortfolioPurposeChanged` for AD10; or versions of a purpose, as a questionnaire has.
18. **The words and the routes** (§8). Recommended: "asset category", "asset mix", "growth share", "portfolio purpose" and "suited profiles"; `/instruments/{id}/asset-categories` and `/portfolios/{id}/purpose`. "Suited" is the firm's statement about its model, and the word "suitable" is on no page. Alternative: `riskProfiles` on the portfolio, which reads as the risk of the portfolio; or "mandate", which is a word of a discretionary service (AD12).
19. **The question of AD4 is built here** (R28). Recommended: `Portfolio.MatchFor` with its three answers and its tests, as the tax attributes built `FifTreatmentFor` before anything read it. AD4 then starts from a contract. Alternative: AD4 builds it.
20. **No filter and no field elsewhere** (R10, R26, R27). Recommended: no page of this slice needs `GET /portfolios?suitsProfile=`. AD4 or AD6 adds it with the page that picks a portfolio for a Customer. Alternative: the filter now.

Five glossary terms are new, in [glossary.md](../glossary.md): **Asset category**, **Asset mix (of a portfolio)**, **Growth share**, **Portfolio purpose** and **Suited profile**.

### Found while writing

- **The roadmap names the portfolio form twice.** AD3 lists it under "Changes", and AD6 lists "what a portfolio is for on its form". Point 1 settles it; AD6 lost the words with the acceptance.
- **The Regulations name no growth asset.** The roadmap's "growth share" had no source. Two pages of Sorted were found and saved for it (`laws/INDEX.md`). They are a publisher's words for KiwiSaver funds, not a rule.
- **"Derivatives" are growth assets for Sorted and have no category in the Regulations.** A derivative would be `Other`, which this spec does not count as growth. The platform holds no derivative.
- **ADR 0010 keeps `InstrumentKind` out, and an asset category is a kind of asset.** The ADR meant a type of product that the ledger treats differently. An asset category is read by a sum and by reports, and by nothing that posts. The ADR has a dated amendment that says so.
- **The issuer country of an Instrument is not the country of the asset.** The first is the tax residence (instrument-tax-attributes R4). The second is the country of the market of the listing (Schedule 21 clause 1(3)). The investment proposal of AD12 lists the country of each of the 10 largest assets, and the platform holds no such field. AD12 decides it.
- **Every instrument of the demo catalog is a share or a fund of shares.** So every seeded portfolio has a growth share of 100, and the showcase cannot show a portfolio for a Conservative Customer. A bond fund and a cash fund in the demo catalog need prices and a market data source, which is a change of its own.
- **"NZ income" of the rich seed holds three New Zealand shares.** Its name says income and its growth share is 100. The seed states "Growth" for it, and the page shows both. It is a small example of why the platform compares nothing.
- **`PUT /portfolios/{id}` ignores a field it does not know.** The command is not marked to refuse unknown fields, as the newer commands are. This spec makes it refuse the three names of the purpose and leaves the rest as it is.
- **The person who stated a purpose was on no read.** A SystemAdmin has no Tenant, so a key to the person cannot be a tenant composite key, as risk-profiles found for a questionnaire. The time alone was kept and shown. Decided otherwise on 2026-12-25 (R20): the key is empty for a SystemAdmin and the name is kept.
- **risk-profiles R13 says that nothing else reads the questionnaire.** From this slice the portfolio writes and reads read its current list of profiles. R13 changed with the acceptance. Its point 18 stays as decided: the tenant item gains no field.
- **The glossary says of a risk profile that the platform "holds no asset mix and no figure for it".** That stays true. A portfolio names profiles and has an asset mix; a profile has neither.
- **Any Adviser can make a portfolio Shared by assigning it** (portfolios §4.1, "Consequences"). The Adviser who stated its purpose can then no longer change it, and a TenantAdmin can.
- **A portfolio item is the same on the list and by id.** The list returns the lines today, so the mix is on both, and the list reads the rows of every Instrument it names.
- **A purpose can name a profile for a portfolio whose lines cannot be traded.** A line that is quoted in another currency than an account fails the plan of a rebalance (rebalances R8). Nothing of this slice looks at it.

### Found at acceptance

- **The rich seed has a top-up run, and this slice adds nothing to it.** On a database where the rich seed has run, a later run writes prices and some due diligence and nothing else (rich-demo-seed R4). So such a database keeps its two portfolios with no purpose stated, as R32 says. The seed base, which holds `ACME.SIM` and `KIWI.SIM`, runs only on a full run (rich-seed-outside-development R7), so there the two simulated instruments stay not categorised until a person states their category in the Back Office. The 18 instruments of the demo catalog are categorised when the operator runs `webapi --seed-demo` again, which changes nothing else.
- **Two docs got a section of their own in place of the edits §13 planned.** [domain-model.md](../domain-model.md) has no section for a portfolio, so the types of this spec are in a new §8.44, with a pointer in §8.4. [database-design.md](../database-design.md) has them in a new §11.40, with pointers in §11.1 and §11.6.
- **portfolios §4.1 speaks of "the three portfolio-wide commands".** The purpose is a fourth write on a portfolio that an Adviser may not make on a Shared one. It is a new rule there, PB9, and the three stay three.

### Found while building

- **A field that is refused is refused with `null` too.** R9 and R18 say "a body that names" one of the fields, so `PUT /instruments/{id}` and `PUT /portfolios/{id}` refuse `"description": null` as they refuse a text. The tax attribute fields of the first let a `null` through, as before; that did not change.
- **The order of the checks of a purpose.** The shape of the body (400), the portfolio (404), the Shared portfolio (409 `portfolio_shared`), the `rowVersion` (409), then the names against the firm's list (400). So an Adviser on a Shared portfolio hears that, with a stale `rowVersion` too, and a caller with a stale read does not hear that a name is unknown.
- **For a SystemAdmin the list is that of the portfolio's Tenant**, which is not the Tenant of the caller.
- **The `rowVersion` moves with every write**, also when only a name or a percentage changed and the row of the portfolio or of the Instrument did not. The two writes mark that row as changed.
- **The names load in a query of their own.** One query for the lines and the names would return each line once per name.
- **The rules are asked in one place.** `Instrument.AssetCategoryRefusals` and `Portfolio.PurposeRefusals` hold the rules with every message. The validators report what they return, and the domain throws on the same refusals.
- **"No purpose stated" is R12 for the seed too.** `TestSeed` states the purpose of "Demo Growth" when the three parts are empty. So a purpose that a person cleared there is written again at the next start of Development.
- **There is no form without the firm's list.** The form of P23 sends the names it can offer. While the list cannot be read a save would take every suited profile away, so the page says that the risk profiles could not be loaded and shows no form. The create form (P25) says it at the checkboxes and still creates.
- **The pages of the portal were looked at in a browser**, in the light and the dark theme and at the width of a phone. The calls were answered from fixtures and not by the backend. The Back Office section is tested by its page tests and was not looked at in a browser.

Still open, not this slice:

- The comparison with a Customer's risk profile, the mark and the reason for a departure have their spec: [advice-records.md](advice-records.md) (AD4; accepted and landed 2026-12-23)
- An assignment that names advice, and whether one needs a portfolio with a purpose (AD5)
- What a Customer reads about the portfolio of their account (AD4, AD6, AD8)
- A review reason when the purpose or the weights change (AD10). It has its spec: [advice-review.md](advice-review.md) (accepted and landed 2026-12-24)
- The assumed return of each risk profile has its spec: [goal-projections.md](goal-projections.md) (AD9; accepted and landed 2026-12-23). It is a figure that the firm states for a profile, and none is read from a portfolio
- The country of an asset, the credit rating of a debt security and the past return of a model (AD12)
- The asset mix of what an account holds, and its pie graph (reports-roadmap F5)
- A page for the asset categories in the Adviser Portal, for the TenantAdmin
- Bond, cash and property instruments in the demo catalog
- A filter of the portfolios by a suited profile (point 20)
- A ComplianceOfficer who reads portfolios
- Asset categories by day, and a history of purposes (point 17)
- The Back Office page of a questionnaire names the portfolios whose suited profile a new version drops, before it saves: [back-office-advice.md](../backoffice/back-office-advice.md) (BO-A12; accepted and landed 2026-12-23)

---

## 12. Where the code and its tests are

| Part | Code | Tests |
| --- | --- | --- |
| The asset categories of an Instrument (R4 to R6) | `src/Domain/Enums/AssetCategory.cs`; `src/Domain/Instruments/AssetCategories.cs`; `src/Domain/Entities/InstrumentAssetCategory.cs`, `Instrument.cs` | unit `Entities/InstrumentAssetCategoriesTests.cs` |
| The asset mix and the growth share (R22 to R24) | `src/Domain/ValueObjects/AssetMix.cs` | unit `Portfolios/AssetMixTests.cs` |
| The purpose, and the question of R28 (R12 to R14, R20, R28) | `src/Domain/Entities/Portfolio.cs`, `PortfolioPurpose.cs`, `PortfolioSuitedProfile.cs`; `src/Domain/Enums/SuitedProfileMatch.cs` | unit `Entities/PortfolioPurposeTests.cs` |
| The script (§6) | `database/schema/0096_portfolio_purpose.sql`; `src/Infrastructure/Data/Configurations/InstrumentAssetCategoryConfiguration.cs`, `PortfolioSuitedProfileConfiguration.cs`, `InstrumentConfiguration.cs`, `PortfolioConfiguration.cs` | integration `AppliedSchema/PortfolioPurposeSchemaTests.cs`, `TenantCompositeKeysSchemaTests.cs` |
| The write of the asset categories and the instrument item (R1, R8 to R10) | `src/Application/Instruments/Commands/SetInstrumentAssetCategories/`, `Commands/UpdateInstrument/`, `AssetCategoryDto.cs`, `InstrumentDto.cs`; `src/Web/Endpoints/Instruments.cs` | unit `Common/Security/RolePermissionsTests.cs`; functional `Instruments/SetInstrumentAssetCategoriesTests.cs`, `UpdateInstrumentTests.cs` |
| The write of the purpose (R1, R13 to R15, R17, R19, R20) | `src/Application/Portfolios/Commands/SetPortfolioPurpose/`, `PortfolioPurposeProfiles.cs`; `src/Application/RiskProfiles/CurrentRiskProfiles.cs`; `src/Web/Endpoints/Portfolios.cs` | functional `Portfolios/SetPortfolioPurposeTests.cs`, `AdviserBookPortfolioTests.cs` |
| Who stated the purpose (R20, R26, R29) | `database/schema/0103_portfolio_purpose_stated_by.sql`; `src/Domain/Entities/Portfolio.cs`, `PortfolioPurpose.cs` (`PurposeAuthor`); `src/Application/Portfolios/PortfolioCaller.cs`, `PortfolioDto.cs`, `Queries/GetPortfolioById/`; `src/Application/AdviceRecords/AdviceRecordDto.cs`, `MyAdviceRecordDto.cs` | unit `Entities/PortfolioPurposeTests.cs`; integration `AppliedSchema/PortfolioPurposeSchemaTests.cs`, `TenantCompositeKeysSchemaTests.cs`; functional `Portfolios/SetPortfolioPurposeTests.cs`, `CreatePortfolioTests.cs`, `AdviceRecords/GiveAdviceRecordTests.cs`, `GetMyAdviceRecordsTests.cs` |
| Create and update (R18) | `src/Application/Portfolios/Commands/CreatePortfolio/`, `UpdatePortfolio/` | functional `Portfolios/CreatePortfolioTests.cs`, `UpdatePortfolioTests.cs` |
| The portfolio item (R22 to R27) | `src/Application/Portfolios/PortfolioDto.cs`, `Queries/GetPortfolioById/`, `Queries/GetPortfolios/` | functional `Portfolios/GetPortfolioAssetMixTests.cs` |
| The seeds (R31, R32) | `src/Infrastructure/Data/DemoCatalog.cs`, `DemoTenantSeed.cs`, `SeedBase.cs`, `TestSeed.cs`, `RichSeeding/RichSeedTrading.cs` | integration `AppliedSchema/DemoTenantSeedTests.cs`, `TestSeedInstrumentsTests.cs`, `TestSeedAccountsTests.cs`; functional `RichSeed/SeedBaseTests.cs`, `RichSeedWholeRunTests.cs` |
| Back Office (BO-I13 to BO-I16) | `src/BackOffice/AssetCategoryChoice.cs`, `Components/Pages/InstrumentDetail.razor`, `Components/Pages/Instruments.razor`, `PlatformApi.cs` | functional `BackOffice/AssetCategoryChoiceTests.cs`, `BackOfficePageTests.cs`, `BackOfficeApiTests.cs` |
| Adviser Portal (P21 to P26) | `src/AdviserPortal/src/features/portfolios/PortfolioPurposeSections.tsx`, `PortfolioPurposePage.tsx`, `PortfolioPurposeFields.tsx`, `assetCategories.ts`, `CreatePortfolioPage.tsx`, `PortfoliosListPage.tsx` | vitest, the same folder: `PortfolioPurpose.test.tsx`, `CreatePortfolioPage.test.tsx`, `PortfolioDetailPage.test.tsx`, `PortfoliosListPage.test.tsx` |

---

## 13. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-12-23), and the parts marked "with the code" when it landed on the same day. Each changed rule says that it is accepted and landed.

| Doc | Change |
| --- | --- |
| [advice-roadmap.md](../roadmaps/advice-roadmap.md) | §9 row 3: accepted. AD3: its spec and what it decided, with the four points of "Also decide" answered. AD6: "what a portfolio is for on its form" is gone (point 1). §2: a row for Schedule 21 clauses 1, 27 and 28 as this spec read them, and one for a growth asset. §10: the docs AD3 touches. §11: what S2 read for it, and the two pages of Sorted as S17. With the code: §1.1 and §3, what the platform holds |
| [portfolios.md](portfolios.md) | Intro, §1 and §2: a portfolio has a purpose and an asset mix, owned by this spec. New rules R26 (the purpose and its route), R27 (create takes it, update refuses it) and R28 (the asset mix on the item). §4.1: a new rule PB9, by which PB3, PB5, PB6 and PB7 hold for `PUT /portfolios/{id}/purpose`. §5: the new members and child. §6: the columns and the table. §7, §8, §8.1: the route, the fields of the item and of a line. §9: the pages. §10: where the tests will be. §11: a lock row. History row |
| [instruments.md](instruments.md) | Intro and §1: an Instrument has asset categories, owned by this spec. "Added by later specs": R28 (the two fields on the item) and R29 (the route, and that create and rename take none). §5: the member and the child. §6.1: `AssetCategoryNote`; the sentence under the table says that an asset category is not a kind. §8: the route and the item. §9, §9.1: the Back Office section and the `TestSeed` rows. §11: a lock row. History row |
| [instrument-tax-attributes.md](instrument-tax-attributes.md) | R4: the issuer country is not the country that an asset category rests on. No rule changes. History row |
| [risk-profiles.md](risk-profiles.md) | R13: the writes and the reads of a portfolio read the current list of profiles, and a new version changes no portfolio. §2 "Out" and "Still open": what a portfolio suits has its spec. Point 18 stays as decided: the tenant item gains no field. History row |
| [rebalances.md](rebalances.md) | None. Checked at acceptance: its R10 and R12 name the routes that propose, and the purpose route is not one of them |
| [demo-tenant-seed.md](demo-tenant-seed.md) | R6: the seed writes the asset category of §5.1 on an instrument it creates and on one that is not categorised. R12: the log line. R13: the `TestSeed` extras and its portfolio. §5.1: the category of each row. §10: the tests. §11: the lock row "Catalog". History row |
| [rich-demo-seed.md](rich-demo-seed.md), [rich-seed-outside-development.md](rich-seed-outside-development.md) | rich-demo-seed R4 and §9: the two portfolios are created with the purpose of §5.1 here, and the top-up run states none, so a database where the seed has run keeps them without. rich-seed-outside-development R7: the two simulated instruments of the seed base get their category on a full run. History rows |
| [back-office-instruments.md](../backoffice/back-office-instruments.md) | Backend prerequisites: the route. "Current slice" In: the asset categories. List and Detail: the column and the section. A section "Asset categories" with BO-I13 to BO-I16. History row |
| [back-office.md](../backoffice/back-office.md) | The Instruments summary names the asset categories section |
| [adviser-portal-portfolios.md](../adviser-portal/adviser-portal-portfolios.md) | Backend prerequisites: the route and the read of the questionnaire. "Current slice" In: the purpose and the asset mix. Routes: `/portfolios/:id/purpose`. A section "What a portfolio is for" with P21 to P26. Tests. History row |
| [adviser-portal-page-structure.md](../adviser-portal/adviser-portal-page-structure.md) | Routes: `/portfolios/:id/purpose`. PS31: the page of a portfolio has the two blocks above the target lines, and a second form. History row |
| [bff-adviser-portal.md](bff-adviser-portal.md) | The route tables: the two new routes under prefixes that exist, and the read of the questionnaire, which a page now calls |
| [api-design.md](../api-design.md) | §6: the Portfolios row and the Instruments row each gain the route. §7.5: the instrument route and the two fields. §7.6: a note for the purpose route and the fields of the portfolio item. §3.1: no row changes; the owner notes of `instruments.manage` and `portfolios.manage` name the routes. Change log |
| [domain-model.md](../domain-model.md) | A new section §8.44: `AssetCategory`, `InstrumentAssetCategory` and the members of `Instrument`; `PortfolioSuitedProfile`, the members of `Portfolio`, `SuitedProfileMatch` and `AssetMix`, with the invariants of §5. §8.4: a pointer, and that an asset category is not the kind it keeps out. Change log |
| [database-design.md](../database-design.md) | §9: the script, not written yet. A new section §11.40 for the two tables and the four columns. §11.1 and §11.6: a pointer each. Change log |
| [ADR 0010](../adr/0010-instrument-catalog.md) | A dated amendment at the end: the asset categories are on the catalog, as a statement that changes no behaviour; ISIN, exchange and a kind with behaviour of its own stay out |
| [glossary.md](../glossary.md) | The five terms: accepted, not landed. "Portfolio": has a purpose and an asset mix. "Instrument": has asset categories. "Risk profile": a portfolio may name it as a suited profile. "Issuer country": not the country an asset category rests on. "Demo catalog": its asset categories |
| [reports-roadmap.md](../roadmaps/reports-roadmap.md) | F5: the asset category of an Instrument and the objective of a portfolio have a spec |
| `laws/INDEX.md` (not in the repository) | Changed with this spec, on 2026-12-22: what was read for it, and the two pages of Sorted under "Have" |
| [function-plan.md](../function-plan.md) §7 | The row "Advice documents / SoA": the spec of AD3 is accepted and not built. History row. With the code: §3, what is built |
| [future-plans.md](../future-plans.md) §14 | AD3 has a spec and its state |
| [features/README.md](README.md), [README.md](../README.md), [index.md](../index.md) | Status: AD3 accepted, not landed. "Current work" of the README names this spec as open |
| [compliance-role.md](compliance-role.md), [customer-portal.md](../customer-portal/customer-portal.md), [bff-customer-portal.md](bff-customer-portal.md) | None. Checked at acceptance: a ComplianceOfficer and a Customer hold no instrument or portfolio permission, and no page of the Customer Portal reads a portfolio (R27) |

---

## 14. History

| Date | Change |
| --- | --- |
| 2026-12-22 | Written, for review. Twenty points wait for confirmation |
| 2026-12-23 | Accepted. The twenty points of §11 confirmed as recommended; the docs of §13 changed. "Found at acceptance" added to §11 |
| 2026-12-23 | Landed as written. No rule changed. "Found while building" added to §11. §10 says what is tested and §12 where; the test plan and the suggested commits they held are gone |
| 2026-12-23 | [advice-records.md](advice-records.md): R27, R28, R29. The advice record calls `Portfolio.MatchFor` and keeps the portfolio item as it was given; a Customer and a ComplianceOfficer read a portfolio through an advice record. "Still open": the comparison has a spec. No rule of a category, a purpose or an asset mix changed. Accepted, not landed |
| 2026-12-23 | [back-office-advice.md](../backoffice/back-office-advice.md): "Still open", the page that names the portfolios whose suited profile a new version of the questionnaire drops. [customer-portal-advice.md](../customer-portal/customer-portal-advice.md): a Customer reads the description and the objective of a portfolio through an advice record. No rule changed. Accepted, not landed |
| 2026-12-23 | [advice-records.md](advice-records.md): landed as written. No rule changed |
| 2026-12-23 | [customer-portal-advice.md](../customer-portal/customer-portal-advice.md): landed. A Customer reads the description and the objective of a portfolio that was recommended to them, and the form of a purpose says so. No rule changed |
| 2026-12-23 | [back-office-advice.md](../backoffice/back-office-advice.md): landed. The form of a new questionnaire names the portfolios whose suited profile it drops. No rule changed |
| 2026-12-23 | [goal-projections.md](goal-projections.md): "Still open", the assumed return of a risk profile has a spec. No return is read from a portfolio, its asset mix or its growth share. No rule changed. Accepted, not landed |
| 2026-12-23 | [goal-projections.md](goal-projections.md): landed. No rule changed |
| 2026-12-24 | [advice-review.md](advice-review.md): R14 and R29, a change of the suited profiles may raise an advice review reason for the accounts that follow the portfolio on advice, and the check compares the kept copy with the portfolio of today. §2 "Out" and "Still open". No rule of a purpose, a category or an asset mix changed. Accepted, not landed |
| 2026-12-24 | [advice-review.md](advice-review.md): landed. No rule changed |
| 2026-12-24 | "Still open": who stated a purpose is on no read, and the known issue that follows from it ([departure-reason-can-be-avoided.md](../known-issues/resolved/departure-reason-can-be-avoided.md)). No rule changed |
| 2026-12-25 | R20, R26, R27, R29, §5, §6, P21: a portfolio keeps who stated its purpose, the staff read it, and a given advice record keeps it ([departure-reason-can-be-avoided.md](../known-issues/resolved/departure-reason-can-be-avoided.md)). Accepted and landed |
| 2026-12-25 | R5: a note that the asset categories of the unit Instrument of a managed fund are stated by hand ([fund-units.md](fund-units.md) R5). No rule changed. Accepted, landed 2026-12-26 |
| 2026-12-29 | [fund-update.md](fund-update.md) accepted: R3, R30, the first document that reads the asset categories of what is held. No rule changed. Accepted 2026-12-29, landed 2026-12-29 |
| 2026-12-29 | [fund-limits.md](fund-limits.md) accepted: R3, R25, the daily check of a managed fund reads the asset categories as they are when it is stored. No rule changed. Accepted 2026-12-29, landed 2026-12-29 |
