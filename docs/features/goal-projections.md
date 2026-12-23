---
title: "Goal projections"
status: accepted
language: en
owner: ""
created: 2026-12-23
last_updated: 2026-12-24
related:
  - ../roadmaps/advice-roadmap.md
  - ../function-plan.md
  - ../future-plans.md
  - fact-finds.md
  - risk-profiles.md
  - portfolio-purpose.md
  - advice-records.md
  - advice-assignments.md
  - advice-disclosure.md
  - advice-document.md
  - account-valuation.md
  - net-worth.md
  - accounts.md
  - tenants.md
  - compliance-role.md
  - rich-demo-seed.md
  - bff-adviser-portal.md
  - bff-customer-portal.md
  - ../adviser-portal/adviser-portal-advice.md
  - ../adviser-portal/adviser-portal-advice-records.md
  - ../customer-portal/customer-portal-advice.md
  - ../backoffice/back-office-advice.md
  - ../domain-model.md
  - ../database-design.md
  - ../api-design.md
  - ../glossary.md
---

# Goal projections

Item **AD9** of [advice-roadmap.md](../roadmaps/advice-roadmap.md), step 9 of its §9: "the projection of a goal". It writes the roadmap's **Q9** as rules, with one refinement, and answers the six points of the item's "Also decide". It builds on [fact-finds.md](fact-finds.md) (AD1), whose goals it projects, on [risk-profiles.md](risk-profiles.md) (AD2), whose list of risk profiles names the assumed returns, on [advice-records.md](advice-records.md) (AD4), whose give keeps a projection, and on [advice-document.md](advice-document.md) (AD8), which prints it. All four have landed.

Before this slice an advice record said what a firm recommends and why. It said nothing of where the recommendation may lead: a Customer who wants to retire in 25 years read the portfolio, its risks and its fees, and no figure for the day the goal is about. Nothing on the platform looked forward (roadmap §1.1).

This slice adds the **goal projection**: an estimate of what the money a person counts towards a goal may be worth on the goal's day, in today's money, and whether that reaches the amount the Customer named. The platform works it out by a published formula, from the value of the accounts that count, the money that is added each year and the **projection assumptions** of the firm: a return for each risk profile, inflation and the growth of what is added. A projection is part of an advice record. While the record is in preparation it is worked out at each read; when the record is given it is worked out once more and kept, with every figure it used.

It is the first figure of the platform that is about the future.

New: the projection assumptions of a Tenant, with versions (three routes, §8); a preview that works a projection out and stores nothing (one route); `projections` on an advice record; a part of the advice document; a group on the Back Office page Advice of a Tenant with its form; a section of the record form and a block on the page of a record in the Adviser Portal; a block on the page of a record in the Customer Portal; one script with four tables; two glossary terms. No permission, problem code, event, job, queue or AppHost resource.

**Status is `accepted` (2026-12-23), landed 2026-12-23.** It is a build contract. Where the code and its tests are: §12. The twenty-six points of §11 were confirmed as recommended on 2026-12-23, and checking the spec against the code changed four things, which "Found at acceptance" in §11 names. The docs listed in §13 were changed with the acceptance; the parts marked "with the code" changed when it landed.

Nothing in this spec claims that a projection will come true, that an assumption is right, that a goal will be reached, or that advice which shows a projection is suitable (roadmap P1, P6, P7). A projection says what a formula gives for the figures a person named and the assumptions a firm wrote.

---

## 1. Summary

| | Today | After this slice |
| --- | --- | --- |
| A figure that looks forward | None | A **goal projection**: what the money counted towards a goal may be worth on the goal's day, in today's money (R11, R21) |
| The method | — | The formulas of Schedule 7A of the Financial Markets Conduct Regulations 2014, with whole years. One figure, not a range (R19 to R24) |
| The assumptions | — | The **projection assumptions** of the Tenant: a return for each risk profile, inflation, the growth of what is added, and a return while money is spent. They have versions that never change (R4 to R10) |
| A Tenant that has written none | — | Has the starting assumptions as version 1: the values of that Schedule (R5) |
| Who chooses what counts | — | A person of the firm: the goal, the accounts, the other money, what is added each year, and the risk profile whose return is assumed. The platform chooses none of them (R3) |
| The value of an account | — | Read from its valuation of the day, never typed (R13) |
| Trying figures | — | A preview works a projection out and stores nothing (R26) |
| Where a projection lives | — | On an advice record: `projections`, at most one for a goal (R27) |
| A record in preparation | — | Each projection is worked out at each read, and says what stops it (R29) |
| A record that is given | — | Each projection is worked out once more and kept, with the assumptions, the value of each account and the day. It is never worked out again (R30, R31) |
| The goal's amount | Compared with nothing | Compared with the projection when both are in one currency: `Reaches` or `Short`, with the difference (R23) |
| A weekly amount | — | When the person states the years the money is to be spent over: what the sum gives a week, in today's money (R22) |
| What it does not count | — | Fees and tax beside the assumed return, any other savings, and New Zealand Superannuation. The document says so (R25, R35) |
| The Customer | Reads the advice | Reads each projection of a given record with its assumptions, on the page and in the advice document (R33, R35, R39) |

The rule that distinguishes this slice: a projection never stands alone. Every read, page and document that shows the figure shows what it was worked out from and the assumptions behind it, and says that it is an estimate.

### 1.1 Worked example

The Customer of the specs before: Riley Chen, of Adviser A. Riley's fact find, version 1, has one goal, "Retire at 65", with the target date 2051-06-30 and no amount, and says that Riley can put aside $6,000 a year. Riley's risk profile is Growth. Riley has no account yet and brings $50,000 of savings. The firm has written no projection assumptions, so it has version 1, the starting assumptions (R5).

On 2026-12-29 Adviser A tries the figures, `POST /users/customers/{customerId}/goal-projections/preview`:

```json
{
  "goalId": "5c1e8a34-2f6b-4d09-b7a1-9e3d6c2f8a10",
  "currency": "NZD",
  "accountIds": [],
  "otherAmount": 50000,
  "contributionPerYear": 6000,
  "returnProfile": "Growth",
  "spendingYears": 25
}
```

→ 200 with the item of §8.1. The platform works out:

| Step | Rule | Figure |
| --- | --- | --- |
| The day | R19 | `asOf` 2026-12-29, the UTC day of the request |
| The years | R19 | 294 whole months to 2051-06-30, which is 24 years and 6 months: 25 years |
| The starting amount `p` | R18 | No account, and $50,000 of other money: 50,000 |
| The rates | R6, R16 | Return `g` 4.5 % (Growth), growth of what is added `k` 3.5 %, inflation `d` 2 %, return while spent `h` 2.5 % |
| The sum on the goal's day `c` | R20 | 6,000 × (1.045^25 − 1.035^25) ÷ 0.01 + 50,000 × 1.045^25 = 385,313.68 + 150,271.72 = 535,585.41 |
| In today's money `b` | R21 | 535,585.41 ÷ 1.02^25 = 326,455.84, shown as **326,000** |
| The weekly amount `r` | R22 | 326,455.84 over 25 years = 265.87 a week, shown as **270** |
| The comparison | R23 | `NoAmount`: the goal has no amount |

These are the figures of the roadmap's §5.1: $535,585 at 65, $326,000 in today's dollars, about $270 a week.

A writes the projection into the record "Investing your savings for retirement", in `projections` of the `PUT`, with the same seven fields, and gives the record that day. The give works the projection out once more and keeps it (R30). The advice document that the give makes has a part "What this may lead to" (R35):

> **Retire at 65, by 2051-06-30**
>
> About 326,000 NZD on that day, in today's money. Spent over 25 years from then, that would be about 270 NZD a week, in today's money.

Under the two sentences a table says what the figure was worked out from, on 2026-12-29: other money of 50,000.00 NZD, which is also the starting amount; 6,000.00 NZD added each year, rising by 3.5 % a year; 25 years; an assumed return of 4.5 % a year, the return the firm assumes for the risk profile Growth; assumed inflation of 2 % a year; and an assumed return of 2.5 % a year while the money is spent. Then the part names the version of the assumptions and prints its three statements.

| Who asks | Request | Answer |
| --- | --- | --- |
| Adviser A | The preview with `"returnProfile": "Balanced"` | 200: 281,000 and 230 a week. The return is 3.5 %, which equals `k`, so the second formula of R20 is used |
| Adviser A | The preview with `"contributionPerYear": 8000` | 200: 405,000 and 330 a week |
| Adviser A | The preview with no `spendingYears` | 200: 326,000, and `"weekly": null` |
| Adviser A, after Riley says that the goal needs $400,000 in today's money | The preview | 200: `"comparison": "Short"`, `"difference": -74000` |
| Adviser A, for a goal with no target date | The preview; a save of a record with it; the give | 200 with `"result": null` and `"missing": ["TargetDate"]`; 204; 400 `errors.Projections` (R29, R30) |
| Adviser A | A save with a `returnProfile` that the assumptions give no return for | 400 `errors.Projections` (R28) |
| Adviser A | A save with two projections that name one account | 400 `errors.Projections`: an account counts towards one goal of a record (R27) |
| Adviser A, a year later, when Riley has an account worth $61,240.15 | A new record with `"accountIds": ["<the account>"]` and no other money | The read shows the account with its value of that day, and the projection from it (R13) |
| A SystemAdmin, in March 2027 | `PUT /tenants/{tenantId}/projection-assumptions` with a return of 4 % for Growth | 204. Version 2. The record of December still reads 4.5 %, version 1, and 326,000 (R10, R31) |
| Riley, in the Customer Portal's session | `GET /users/me/advice-records/{adviceRecordId}` | 200, with `projections` as the give kept them (R33) |
| Riley | The preview; `GET /tenants/{tenantId}/projection-assumptions` | 403; 403 |
| Adviser B, who is not Riley's Adviser | The preview | 404 |
| A ComplianceOfficer of the Tenant | The read of the record; the preview | 200 with `projections`; 403 |
| Adviser A | The read of a record that was given before this slice | `"projections": []`. Its document has no such part (R34, R36) |
| Anyone | An assign, a rebalance, an order, a fee | As today. Nothing reads a projection |

What the example shows:

- **A person names what counts.** The platform does not know which money is for which goal, or how it will be invested.
- **The platform reads what it holds.** The value of an account is its valuation of the day. Only money that is not in an account is typed.
- **One figure, with its assumptions.** No range and no second line.
- **What was shown stays.** New assumptions change no record that was given.

---

## 2. Scope

**In**

- Domain: the projection assumptions of a Tenant with their versions; the function that works a projection out; the projections of an advice record and what a give keeps of them.
- Application: the reads and the write of the assumptions; the preview; `projections` on the writes and the reads of an advice record; the part of the advice document.
- Database: one script with four tables.
- HTTP: the four routes of §8; `projections` on routes that exist.
- Back Office: the group "Projection assumptions" on the page Advice of a Tenant, the form of a new version and the page of a version.
- Adviser Portal: the section "Projections" of the record form, and the block on the page of a record.
- Customer Portal: the block "What this may lead to" on the page of a record.
- Infrastructure: the rich seed gives two of its advice records a projection (R40).
- Tests: §10, with the worked numbers of §4.5 and the cross-tenant 404.

**Out**

- A range of outcomes, a poor outcome beside the estimate, simulated returns and a probability (roadmap §7; point 19).
- A goal that is an income, and a comparison of the weekly amount with anything (point 18).
- New Zealand Superannuation, a pension, and any other income or savings that the person did not count. The projection says that it counts none (R25).
- The age of a Customer. The fact find holds none, and nothing is read from the due diligence record (roadmap P3; fact-finds R8).
- Fees and tax worked out by the platform: the advisory fee, a trade fee, a tax on income. The assumed return is after both (R8).
- A return worked out from a portfolio: from its weights, its asset mix, its growth share or its past (roadmap P1; portfolio-purpose R27).
- The return that a goal needs, and how much must be added each year to reach it.
- A projection that is stored outside an advice record: on a goal, on a Customer or on an account (point 1).
- A projection beside the goals on the tab Advice, on the page of an account, and in a report other than the advice document.
- A chart of the years between today and the goal's day.
- A conversion between currencies (R12).
- A mark that the money added to the goals of a Customer is more than the Customer can put aside (point 8).
- A date on a version of the assumptions (point 10), and a TenantAdmin who writes them (point 11).
- A reason to review advice because the assumptions changed (AD10). AD10 has its spec and raises none: [advice-review.md](advice-review.md) (accepted and landed 2026-12-24).
- A projection the Customer makes themselves (AD11).
- A change to how a record is given, decided on, replaced or withdrawn, beyond R30.

---

## 3. Stories

1. As an Adviser I try what a Customer's goal may come to with the money they have and what they can add, before I write my advice.
2. As an Adviser I put a projection into my advice record, and I see at once what stops it from being worked out.
3. As an Adviser I count the accounts the Customer has with us at their value of the day, without typing a balance.
4. As a Customer I read what my adviser's recommendation may lead to, in today's money, and every assumption behind the figure.
5. As a Customer I find that the projection I was shown a year ago still says what it said then, although the firm has changed its assumptions.
6. As a SystemAdmin I write the assumptions of a firm with the firm, and I see which of its risk profiles have no return yet.
7. As a TenantAdmin or a ComplianceOfficer I read the projection of any advice record of my firm, with the version of the assumptions it used.
8. As a firm I know that the platform never picks the return for a Customer: a person of mine names the risk profile whose return a projection assumes.
9. As the platform I work the same figure out for the preview, for the read of a record and at the give, by one function.
10. As the author of the next item I find, on a given record, the version of the assumptions that its projections used (AD10).

---

## 4. Rules

### 4.1 Access and common rules

| ID | Rule |
| --- | --- |
| R1 | **Access.** No new permission. `PUT /tenants/{tenantId}/projection-assumptions` takes `tenants.manage` (SystemAdmin). The two reads of the assumptions take `tenants.manage` or `advice.read`, which a TenantAdmin, an Adviser and a ComplianceOfficer hold: the access of the risk questionnaire (risk-profiles R1). A SystemAdmin names any Tenant, a disabled one too. Every other caller reads the Tenant of their token: the id of another Tenant → 404, not 403. `POST /users/customers/{customerId}/goal-projections/preview` takes `advice.manage`, which a TenantAdmin and an Adviser hold, with the scope of every `/users/customers` route (customers R17): a TenantAdmin the Customers of the Tenant, an Adviser the Customers assigned to them. A Customer → 403 on all four; a TenantAdmin, an Adviser and a ComplianceOfficer → 403 on the `PUT`; a ComplianceOfficer and a SystemAdmin → 403 on the preview. A caller of a disabled Tenant → 403 (identity-auth §4.5). A Customer of another Tenant, a Customer who is not assigned to the calling Adviser and an unknown id → 404, not 403. Missing or dead Bearer → 401, never 302. Every `{id}` in a path and every JSON `id` is a PublicId. The routes of an advice record keep their access (advice-records R1). This is the roadmap's Q4 and Q6 for a projection. |
| R2 | **Who writes.** A SystemAdmin writes the projection assumptions, with the firm, as the risk questionnaire is written (roadmap Q6). The Adviser of the Customer or a TenantAdmin writes a projection, as a part of an advice record, and calls the preview. A ComplianceOfficer reads. A Customer writes nothing (roadmap P9) and reads the projections of the given records of their own (R33). |
| R3 | **A person chooses, the platform works out** (roadmap P1, Q1). A person names the goal, the accounts that count, the other money, what is added each year, the risk profile whose return is assumed and the years of spending. No route returns a value that the platform chose for one of them: the server offers no default from the fact find, from the Customer's risk profile or from a recommendation. The platform reads the value of an account, reads the assumptions and applies the formula. It never says which portfolio leads to a goal, and no rule of this spec compares a projection with a portfolio, a risk profile or a profile match. |

### 4.2 The projection assumptions of a Tenant

| ID | Rule |
| --- | --- |
| R4 | **Projection assumptions, and their versions.** What a firm assumes about the future when it projects a goal. Every Tenant has one set. It has versions, numbered from 1. A version is one whole document (R6). The version with the highest number is the **current version**. A version is written once and never changed or deleted: a change is a new version (R9). So a projection that an advice record keeps, which names its version, reads the same for good (roadmap P2). The roadmap's Q9 says "dated": a version has a number and the time it was written, and is in effect from that moment; it has no date that a person sets (point 10; risk-profiles R6 and advice-disclosure R5 refine Q6 in the same way). |
| R5 | **The starting assumptions.** A Tenant for which no version was written has the starting assumptions as its version 1: inflation 2 %, growth of what is added 3.5 %, a return while money is spent of 2.5 %, and the returns Defensive 1.5 %, Conservative 2.5 %, Balanced 3.5 %, Growth 4.5 % and Aggressive 5.5 %. `basis` of version 1 is `The rates that Schedule 7A of the Financial Markets Conduct Regulations 2014 sets for the yearly projection of a KiwiSaver member.` They are the values of that Schedule (§11), and the five names are those of the starting questionnaire (risk-profiles §4.3). They are there for every Tenant, the ones that exist when this slice lands and every one created later. The platform stores version 1 for a Tenant the first time something needs the row: the first write of a version, or the first give that keeps a projection. Until then the reads return it from the constant in the code. A version that a SystemAdmin writes has the number 2 or more. The Schedule binds KiwiSaver schemes and no advice of a firm: the values are a start and not a rule of law (roadmap P5, Q9). |
| R6 | **The content of a version.** `basis`: where the firm takes its figures from, in words that a Customer reads; `null`, or trimmed, 1 to 500 characters; an empty string is stored as `null`; else 400 `errors.Basis`. `inflationPercent`: the assumed rise of prices in a year. `contributionGrowthPercent`: the assumed rise, in a year, of what a Customer adds. `spendingReturnPercent`: the assumed return in a year while a sum is spent (R22). `returns`: R7. Each percentage is a number from 0 to 20 with at most 2 decimal places, and the three are required; else 400 at `errors.InflationPercent`, `errors.ContributionGrowthPercent` or `errors.SpendingReturnPercent`, `<Field> is required and must be a percentage from 0 to 20 with at most 2 decimal places.` |
| R7 | **A return for a risk profile.** `returns` is a list of 1 to 10 entries, `{ profile, percent }`. `profile` is the name of a risk profile of the firm's current list (risk-profiles R5), matched after trimming and without regard to case, and stored as the list writes it; each name at most once. `percent` is a percentage as R6 writes it. Anything else → 400 `errors.Returns`, `Returns must give 1 to 10 returns, each for a risk profile of the firm's current list named once, as a percentage from 0 to 20 with at most 2 decimal places.` A profile of the list may be left out: no projection can then assume its return (R16). The platform does not check that a profile with more risk has a higher return. A later version of the risk questionnaire changes no version of the assumptions: a name that left the list stays, and the reads say so (R10). |
| R8 | **What a return means.** The return of a profile is the firm's figure for what money invested for a Customer of that profile may earn in a year, after the fees and the tax that the Customer bears. The platform takes it as written. It takes off no advisory fee, no trade fee and no tax, and it does not check the figure against a fee schedule, a portfolio or a past return. Every page and document that shows a projection says that the return is after fees and tax (R35). The Schedule does not say whether its rates are after fees or tax; a public calculator gives the same five figures as returns after fees and tax (§11). |
| R9 | **The write.** `PUT /tenants/{tenantId}/projection-assumptions` → 204. The body is the whole document: `replaces`, `basis`, `inflationPercent`, `contributionGrowthPercent`, `spendingReturnPercent` and `returns`. It becomes a new version with the next number, and is the current version at once. `replaces` is required: the number of the current version as the caller read it, which is 1 while no version was written. Not the current number → 409 `stale_row_version`, as a stale row version is answered. Two writes with the same `replaces` store one version, and the other answers 409. A document equal to the current one is taken, and is a new version. A body with `version`, `starting`, `tenantId` or any field this spec does not name → 400. `replaces` not in the body → 400 `errors.Replaces`. The write is a setting of a firm and holds nothing about a person; it is logged as the other settings of a Tenant are. |
| R10 | **The reads, and what a new version changes.** `GET /tenants/{tenantId}/projection-assumptions` → 200 with the current version. `GET /tenants/{tenantId}/projection-assumptions/versions/{number}` → 200 with that version; a number that is not a version of the Tenant → 404. The item of §8.1: `version`; `starting`, `true` for version 1 and for no other; `createdAt`, the time the version was written, `null` for version 1; `basis`; the three percentages; `returns`, each `{ profile, percent, onList }`, where `onList` says whether the firm's current list has a profile of that name; and `profilesWithoutReturn`, the names of the current list that the version gives no return for, in the order of the list. From the moment of a write the preview, the read of a record in preparation and a give take the new version and no other. Every projection that a given record keeps stays as it was (R31). Nothing else of the platform reads the assumptions, and the tenant item gains no field. |

### 4.3 What a person names

A projection has seven inputs. They have one shape in the preview and in `projections` of an advice record.

| ID | Rule |
| --- | --- |
| R11 | **Goal projection.** An estimate of what the money that a person counts towards one goal of a Customer's fact find may be worth on the goal's day, in today's money. `goalId` is required: the id of a goal that the working version of the Customer's fact find names (fact-finds R17). The projection reads the name, the amount and the target date of the goal from the fact find, and takes none of them from the request. |
| R12 | **One currency.** `currency` is required: an enabled currency of the catalog. Every amount of the projection is in it: the value of each account, the other money, what is added, and the result. Nothing is converted. The amount of the goal is compared only when it is in the same currency (R23). |
| R13 | **Accounts that count.** `accountIds` is a list of 0 to 20 ids, each once: accounts of this Customer that are `Open` and whose currency is `currency`, of either custody mode. The value of an account is `total` of its valuation for the day of the projection (account-valuation R16, R20; R19 here), read by the code that answers `GET /accounts/{id}/valuation`. It is never sent in a request (roadmap P8). When the valuation is not `complete`, `total` leaves out the holdings that could not be valued, and the projection says so with `complete` on the account and `startingComplete` on the result; nothing is refused for it. An account that is not the Customer's, a `Closed` account, an account in another currency and an unknown id are refused in one way (R28). A recommendation for a new account has no account to name: its money is other money until the account exists. |
| R14 | **Other money.** `otherAmount`: money that counts towards the goal and is in none of the accounts named, as the Customer said it: for example savings that the Customer will pay in. `null`, or an amount of 0 or more with at most 4 decimal places, below 1,000,000,000,000. The platform does not check it against a line of the fact find or against an account. |
| R15 | **Added each year.** `contributionPerYear`: what the Customer adds towards this goal in a year, in the money of today. `null`, or an amount of 0 or more with at most 4 decimal places, below 1,000,000,000,000. The projection takes it to rise each year by `contributionGrowthPercent` (R20). It is a figure for this goal. `savingsPerYear` of the fact find is one figure for the Customer (fact-finds R11); the platform copies it nowhere, and it does not add up what the projections of a Customer assume (point 8). |
| R16 | **The return that is assumed.** `returnProfile` is required: the name of a risk profile for which the current version of the assumptions gives a return, matched after trimming and without regard to case. A person names it: the profile that is closest to how the money is to be invested. It need not be the risk profile of the Customer, and the Customer need not have one. The platform does not read it from the Customer's assessment, from a recommendation or from a portfolio (R3; point 9). |
| R17 | **The years of spending.** `spendingYears`: over how many years from the goal's day the Customer means to spend the sum. `null`, or a whole number from 1 to 60. With it the projection gives a weekly amount (R22); without it, none. |
| R18 | **The least a projection holds, and the starting amount.** A projection names at least one account, or an `otherAmount` above 0, or a `contributionPerYear` above 0. The **starting amount** is the sum of the values of the accounts and the other money. |

### 4.4 What the platform works out

Each rule here is a pure function of the inputs, the goal, the value of each account, the version of the assumptions and the day: no clock and no store. `g` is the return of `returnProfile`, `k` is `contributionGrowthPercent`, `d` is `inflationPercent` and `h` is `spendingReturnPercent`, each as a fraction: 4.5 % is 0.045. `p` is the starting amount and `m` is `contributionPerYear`, 0 when it is `null`.

| ID | Rule |
| --- | --- |
| R19 | **The day and the years.** `asOf` is the current UTC day when the projection is worked out. `months` is the number of whole months from `asOf` to the target date of the goal: the largest number of calendar months that, added to `asOf`, gives a day on or before the target date. `years` is `months` plus 6, divided by 12, without the remainder: the months rounded to whole years, a half rounded up. So a goal that is 24 years and 6 months away has 25 years, and one that is 5 months away has 0. A projection is worked out for 1 to 100 years. The Schedule counts whole years too: an age "rounded to the nearest whole number" (§11). |
| R20 | **The sum on the goal's day.** With `n` for `years`: when `g` is not `k`, `c = m × ((1 + g)^n − (1 + k)^n) ÷ (g − k) + p × (1 + g)^n`. When `g` equals `k`, `c = m × n × (1 + g)^(n − 1) + p × (1 + g)^n`. These are the formulas of clause 6(3) of the Schedule without its term for government contributions. They mean: the starting amount earns `g` for `n` years; `m` is added at the end of the first year and an amount `k` higher at the end of each year after it; each addition earns `g` from then on. `c` is in the money of the goal's day and is returned by no read (point 15). |
| R21 | **In today's money.** `b = c ÷ (1 + d)^n`, clause 6(2) of the Schedule. `projected` is `b` rounded to the nearest 1,000 of the currency, a midpoint rounded up (clauses 5 and 6(1)). It is the one figure of a projection (roadmap Q9, P7). "Today" is `asOf`. |
| R22 | **The weekly amount.** Only with `spendingYears`, `N`. When `h` is not `d`, `r = b × (7 ÷ 365.25) × ((h − d) × (1 + h)^(N − 0.5)) ÷ ((1 + d)^0.5 × ((1 + h)^N − (1 + d)^N))`. When `h` equals `d`, `r = (b ÷ N) × (7 ÷ 365.25)`. These are the formulas of clause 7(2) of the Schedule, with `N` in the place of its 25 years from age 65 to age 90. `b` is the figure before its rounding. `weekly` is `r` rounded to the nearest 10 of the currency, a midpoint rounded up (clause 7(1)). It is what the sum pays a week, in today's money, when it is spent to nothing over `N` years while it earns `h` and prices rise by `d`. It is compared with nothing. |
| R23 | **Compared with the amount of the goal.** `comparison` is one of four values. `NoAmount`: the goal has no amount. `OtherCurrency`: its amount is in another currency than the projection. `Reaches`: `projected` is at least the amount. `Short`: it is below it. `difference` is `projected` less the amount of the goal for `Reaches` and `Short`, and `null` for the other two. The amount of a goal is in the money of the day it was stated (fact-finds R18) and the projection in the money of `asOf`; the platform does not move the one to the other. `Reaches` says that one rounded estimate is not below one stated amount. It does not say that a goal will be reached (R43). |
| R24 | **The arithmetic.** Decimal arithmetic, not binary floating point. A whole power is formed by multiplication, and a half power by a square root to the precision of the decimal type. Nothing is rounded before the end: `projected` and `weekly` are each rounded once. One function in Domain holds R19 to R23, and the preview, the read of a record in preparation and the give call it, so the three never disagree. |
| R25 | **What a projection does not count.** A fee and a tax beside the assumed return (R8). Any money that the person did not name: another account, a line of the fact find, a KiwiSaver balance, a property. New Zealand Superannuation and any other income. A withdrawal before the goal's day. A change of the return as the goal comes nearer. It gives no range, no second figure for a poor outcome and no probability (roadmap §7). The form of the Schedule says of its own figures that they "do not take into account any other retirement savings or income you may have or be entitled to" (§11); the document says the same of these (R35). |

### 4.5 Worked numbers

Worked out by hand first, as [function-plan.md](../function-plan.md) §8 asks, with decimal arithmetic to 40 digits. They are the test cases of R19 to R24. `d` is 2 % in every row but the last. Amounts are in one currency; `c` and `b` are shown to two places.

| Case | `p` | `m` | `g` % | `k` % | `n` | `c` | `b` | `projected` | `h` % | `N` | `r` | `weekly` |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Riley, Growth | 50,000 | 6,000 | 4.5 | 3.5 | 25 | 535,585.41 | 326,455.84 | 326,000 | 2.5 | 25 | 265.8695 | 270 |
| Riley, Balanced: `g` equals `k` | 50,000 | 6,000 | 3.5 | 3.5 | 25 | 460,661.52 | 280,787.42 | 281,000 | 2.5 | 25 | 228.6766 | 230 |
| Riley, Defensive: `g` below `k` | 50,000 | 6,000 | 1.5 | 3.5 | 25 | 346,237.16 | 211,042.24 | 211,000 | 2.5 | 25 | 171.8753 | 170 |
| Riley, Aggressive | 50,000 | 6,000 | 5.5 | 3.5 | 25 | 625,713.83 | 381,391.89 | 381,000 | 2.5 | 25 | 310.6100 | 310 |
| Nothing added | 50,000 | 0 | 4.5 | 3.5 | 25 | 150,271.72 | 91,595.25 | 92,000 | 2.5 | 25 | 74.5962 | 70 |
| More added | 50,000 | 8,000 | 4.5 | 3.5 | 25 | 664,023.30 | 404,742.70 | 405,000 | 2.5 | 25 | 329.6272 | 330 |
| Nothing to start with | 0 | 6,000 | 4.5 | 3.5 | 25 | 385,313.68 | 234,860.58 | 235,000 | — | — | — | — |
| One year | 20,000 | 5,000 | 2.5 | 3.5 | 1 | 25,500.00 | 25,000.00 | 25,000 | — | — | — | — |
| Three years | 12,000 | 3,000 | 2.5 | 3.5 | 3 | 22,470.86 | 21,174.80 | 21,000 | — | — | — | — |
| `h` equals `d` | 50,000 | 6,000 | 4.5 | 3.5 | 25 | 535,585.41 | 326,455.84 | 326,000 | 2 | 25 | 250.2605 | 250 |
| Every rate 0, `d` 0 | 50,000 | 6,000 | 0 | 0 | 25 | 200,000.00 | 200,000.00 | 200,000 | 0 | 25 | 153.3196 | 150 |

The years, for `asOf` 2026-12-29: a target date of 2051-06-30 gives 294 months and 25 years; 2051-06-28 gives 293 months and 24 years; 2027-06-29 gives 6 months and 1 year; 2027-06-28 gives 5 months and 0 years, which is not projected; 2127-06-28 gives 1,205 months and 100 years, and 2127-06-29 gives 101 years, which is not projected.

### 4.6 The preview

| ID | Rule |
| --- | --- |
| R26 | **Preview.** `POST /users/customers/{customerId}/goal-projections/preview` with the seven inputs of §4.3 → 200 with the projection item of §8.1, worked out by the function of R24 with the current version of the assumptions and the valuations of the moment. It stores nothing and changes nothing. The inputs have the checks of R28, each 400 at its own key: `errors.GoalId`, `errors.Currency`, `errors.AccountIds`, `errors.OtherAmount`, `errors.ContributionPerYear`, `errors.ReturnProfile`, `errors.SpendingYears`, and `errors.Projection` for R18. A projection that cannot be worked out is not an error: the answer is 200 with `result` `null` and the names of R29 in `missing`. The route takes no `Idempotency-Key`. Its request log holds no amount and no name of a goal (R41). |

### 4.7 On an advice record

| ID | Rule |
| --- | --- |
| R27 | **The projections of a record.** The document of an advice record gains `projections`: a list of 0 to 20 entries, each the seven inputs of §4.3. A goal is named by at most one projection of a record, and an account by at most one: a value is counted towards one goal. A projection need not be of a goal that a recommendation serves, and a record with no recommendation may have one. The projections are stored and returned in the order sent. A projection has no id: nothing names it, and the goal says which it is. `POST` and `PUT` of a record take `projections` (advice-records R17, R18); a `PUT` that leaves it out clears it, as it clears every other part. A projection alone is not content: a record is still given only with a recommendation or other advice (advice-records R14). The row of a goal that a projection names stays when a later version of the fact find drops the goal, as the row of a goal that a recommendation names does (fact-finds R17): that is how a read can say `Goal` (R29). |
| R28 | **The checks of a write.** Each of these → 400 `errors.Projections`, with a message that names the field and the rule and no value: a `goalId` that the working version of the Customer's fact find does not name, or a goal twice; a `currency` that is not an enabled currency; an account that is not an `Open` account of this Customer in that currency, an account twice in a projection, or an account in two projections; an `otherAmount` or a `contributionPerYear` that is not an amount of R14 and R15; a `returnProfile` for which the current version of the assumptions gives no return; a `spendingYears` that is not a whole number from 1 to 60; a projection that holds nothing of R18; a 21st projection. A write checks the shape of what it carries and never whether the projection can be worked out (advice-records R18): a projection of a goal with no target date is saved. |
| R29 | **In preparation: as it is now.** The read of a record in preparation works each projection out at that moment, with the working version of the fact find, the valuations of the day and the current version of the assumptions (advice-records R24). Each projection has `missing`, the names of what stops it, in this order: `Goal` (the working version of the fact find no longer names the goal), `TargetDate` (the goal has no target date, or the date gives fewer than 1 or more than 100 years), `Account` (an account that it names is not `Open` any more), `Return` (the current version of the assumptions gives no return for `returnProfile`), `StartingAmount` (the starting amount is below 0, which an External account can cause). With anything missing `result` is `null`. With nothing missing `result` is the figures of §4.4. `missing` says what the formula needs. It does not say that a projection with nothing missing is a good estimate (R43). |
| R30 | **At the give.** A record with a projection that has anything in `missing` is not given: 400 `errors.Projections`, `A projection cannot be worked out. See what it is missing.` The record's own `missing` (advice-records R21) does not change: the gap is on the projection, as a gap of a recommendation is on the recommendation. A give that passes works each projection out once more, in the transaction of the give, with `asOf` the UTC day of that moment, and keeps it (R31). `givenOn` is not read: a record whose advice was given on an earlier day keeps a projection of the day it is fixed, as it keeps the portfolio and the net worth of that day (advice-records R27). A valuation that is not complete stops no give. |
| R31 | **What a given record keeps of a projection.** The seven inputs. For each account its id, its value and whether the valuation was complete. `asOf` and `years`. The number of the version of the assumptions, its `basis`, and the four percentages that were used. The starting amount, `projected`, `comparison`, `difference` and `weekly`. The goal is read from the version of the fact find that the record keeps (advice-records R28), which never changes. Nothing of it is changed by any later write: not by a new version of the assumptions, a new version of the fact find or of the risk questionnaire, a new assessment, a price, a closed account, a decision, a replacement or a withdrawal (advice-records R31; roadmap P2, P7). It is never worked out again. A later record that replaces this one has projections of its own. |
| R32 | **The staff reads.** The item of an advice record (advice-records R37) gains `projections`, each the projection item of §8.1: `goal`, `{ id, name, amount, targetDate }`; `currency`; `accounts`, each `{ id, name, value, complete }`, in the order of their names; `otherAmount`; `contributionPerYear`; `returnProfile`; `spendingYears`; `missing`; `result`. For a record in preparation they are of the moment (R29), and `goal.name` is `null` when no version names the goal. For a record that is `Given` or `Withdrawn` they are what the record keeps, `missing` is empty and `result` is never `null`; the name of an account is that of the moment of the read, as on a recommendation (advice-records R38). The two lists of advice records do not change: a line has no projection, and no filter reads one. |
| R33 | **The Customer's own read.** The Customer's own item (advice-records R40) gains `projections`, as R32 gives them for a given record, with `missing` left out. Everything else is there: the goal, the accounts with their values, the money and the years the person named, the risk profile whose return was assumed, the assumptions with their version and their `basis`, the figure and the comparison. It is what the Customer was shown, and the Customer checks the figures about them (roadmap P4, Q11). A Customer calls no preview and reads no projection assumptions of the firm beyond those a projection kept. |
| R34 | **Records from before.** A record that was given before this slice lands keeps no projection: `projections` is an empty list in every read. A record in preparation from before has an empty list until a write carries one. The script fills nothing in. |

### 4.8 The advice document

| ID | Rule |
| --- | --- |
| R35 | **Part 4a, "What this may lead to".** The advice document of a record that keeps at least one projection has this part between part 4, "What this advice rests on", and part 5, "What it costs" (advice-document R24, R25, R42). Under the heading: "These are estimates, not promises. They show what the money named below may come to if every assumption holds." Then one block for each projection, in the order of the record. Its heading: "{name of the goal}, by {target date}". Then "About {projected} on that day, in today's money." With a weekly amount: "Spent over {spendingYears} years from then, that would be about {weekly} a week, in today's money.", with "1 year" for one. Then the sentence of the comparison. `Reaches` with a difference above 0: "You told us this goal needs {amount} in today's money. The estimate is {difference} above that." With a difference of 0: "… The estimate equals that." `Short`: "… The estimate is {difference, without its sign} below that." `OtherCurrency`: "You gave the amount of this goal in {currency of the goal}. It is not compared with this estimate." `NoAmount`: no sentence. Then "Worked out on {asOf} from:" and a table of two columns, "Counted or assumed" and "Figure": "In the account {name}" with its value, once for each account, and under a value that was not complete "This leaves out holdings that had no price on that day."; "Other money you count for this goal" with `otherAmount`, left out when it is `null` or 0; "Starting amount"; "Added each year" with `contributionPerYear` and "rising by {contributionGrowthPercent} % a year", left out when it is `null` or 0; "Years"; "Assumed return" with "{returnPercent} % a year, the return {firm} assumes for the risk profile {returnProfile}"; "Assumed inflation" with "{inflationPercent} % a year"; and, with a weekly amount, "Assumed return while the money is spent" with "{spendingReturnPercent} % a year". After the last block, once: "The assumptions are those of {firm}, version {n}." and its `basis` when it is set; when the projections of a record kept different versions, the sentence is under each block. Then three statements, each printed as written. (1) "An assumed return is after fees and tax, as {firm} estimates them. No fee and no tax is taken off beside it." (2) "The estimates count only the money named above. They take no account of other savings or income you may have or be entitled to, such as New Zealand Superannuation." (3) "The assumptions are about the future: what returns and prices will do, and that the amounts shown are added each year. What happens will differ, and the result may be much lower or higher." `{projected}` and `{weekly}` are rounded figures and are printed with no decimal places, as "326,000 NZD": the two zeros of the document's format would read as more exact than an estimate is. Every other amount has the format of the document. `{firm}` is the first line of the firm block (advice-document §4.4). |
| R36 | **What the generator reads, and records without a projection.** The generator prints the projections from the item of the record, as it prints the rest (advice-document R15 (a)). It reads no valuation and no version of the assumptions, and it works nothing out: every figure of the part is a field that the give kept, so a document that is made later prints the same part (advice-document R17, R18). A record that keeps no projection has no such part: a record given before this slice, and a record whose person wrote none. A document that exists is not made again. |

### 4.9 The portals

The page contracts are [back-office-advice.md](../backoffice/back-office-advice.md), [adviser-portal-advice-records.md](../adviser-portal/adviser-portal-advice-records.md) and [customer-portal-advice.md](../customer-portal/customer-portal-advice.md); their new rows are named in §13.

| ID | Rule |
| --- | --- |
| R37 | **Back Office.** The page Advice of a Tenant gains a group "Projection assumptions" under "Risk questionnaire", read only: "Version {n}", with "written {instant}" or, for version 1, "the starting values that come with the platform"; for version 1, while it is current, the notice "This firm still has the starting assumptions. They are the rates that the regulations set for the yearly projection of a KiwiSaver member, and the firm should state its own."; the `basis`; "Inflation", "Growth of what a customer adds each year" and "Return while a sum is spent", each a percentage a year; a table "Return a year, after fees and tax" with one row for each profile of the firm's current list, its percentage or "No return: no projection can assume this profile"; under it a row for each return whose profile is not on the list, with "No longer a risk profile of the firm"; links to the earlier versions; and the button "Write a new version". The form, `/tenants/{id}/advice/projection-assumptions/new`, starts with the content of the current version, has one row for each profile of the current list with a percentage that may be left empty, and sends the whole document with `replaces` (R9). After a 204 the page Advice says "Version {n} is now the firm's projection assumptions. The projections of advice that was given are not changed." A 400 is shown at its field, and a 409 as the questionnaire form shows it. The page of a version, `…/projection-assumptions/versions/{number}`, shows one version and no action. |
| R38 | **Adviser Portal.** The form of a record gains a section "Projections" after the recommendations, with "Add a projection" and a remove button on each. A projection in the form: "Goal", a select of the goals of the working version of the fact find that no other projection of the form names, each with its target date or "no target date"; "Currency"; "Accounts that count", a checkbox for each `Open` account of the Customer in that currency that no other projection of the form names; "Other money that counts", with the hint "Money that is in none of these accounts, such as savings the customer will pay in."; "Added each year", with the hint "The customer said they can put aside {savingsPerYear} a year." when the fact find holds that figure in the currency; "Assume the return of", a select of the profiles that have a return, each as "{name}: {percent} % a year", with nothing chosen to start, and above it "The customer's risk profile: {profile}." or "The customer has no risk profile."; and "Spent over this many years", which may be empty. A button "Work it out" sends the preview and shows the answer under the fields, with "Worked out now. It is worked out again, and kept, when the record is given." The form works nothing out itself. A 400 `errors.Projections` is shown over the section. The page of a record gains a block "What this may lead to" after the recommendations: for each projection the sentences and the table of R35, in the words of the staff; for a record in preparation the first sentence "As it is now. It is fixed when the record is given.", and for a projection with anything missing the words of each name in the place of the figures. "Before this record can be given" lists those words too. "Give" is disabled while a projection has anything missing. A ComplianceOfficer sees the block and no form. |
| R39 | **Customer Portal.** The page of one advice record gains a block "What this may lead to" after "What your adviser recommended", when the item has a projection: the opening sentence, the blocks and the three statements of R35, in its words, with "your adviser's firm" for `{firm}`, whose name the portal does not hold. Under it: "If a figure about you is not right, tell your adviser." The list shows nothing of a projection, and no other page of the portal shows one. |

### 4.10 Seeds

| ID | Rule |
| --- | --- |
| R40 | **The rich seed.** Two of the advice records of rich-demo-seed R40 gain one projection each, written through the commands of the feature: the record that was given with a departure and its reason, and the record in preparation. Both are of the second Customer of the Custodial accounts, the one Customer of those records whose fact find names goals at every scale (rich-demo-seed R39); the record in preparation, which was the third Customer's, moves to that Customer with its text, and is a departure with no reason there too. The first projection is of the goal "Retire at 65": it counts the account that the Customer has, adds the `savingsPerYear` of the fact find, assumes the return of the Customer's risk profile, Balanced, and has 25 years of spending. The second is of the goal "A year of travel", which has an amount and a target date: it counts no account and has other money and no years of spending. A projection whose risk profile has no return in the current assumptions is left out, which only a Tenant that wrote its own before the seed can cause. A top-up run writes neither (rich-demo-seed R4). Every seeded Tenant keeps the starting assumptions. `TestSeed` and the demo seed do not change. On a database that the rich seed has run on already nothing is added. |

### 4.11 What stays, and what it never says

| ID | Rule |
| --- | --- |
| R41 | **Not in a log.** No log line, validation message or problem detail carries an amount, a value of an account, a name of a goal, a risk profile or a result of a projection or of a preview. A validation message names the field and the rule, never the value that was sent. The request log names the command, the caller, the Customer and the record. A test proves it for a preview that succeeds, for one that fails, for a save and for a give. |
| R42 | **No event, no job, no permission, no problem code.** No write of this spec raises a domain event beyond `AdviceRecordGiven`, which the give raises as before. No job works a projection out: nothing looks at a goal again as its day comes nearer. No permission and no problem code is added. |
| R43 | **No claim.** No field, name or sentence of this spec says that a goal will be reached, that a Customer is "on track", that a return is expected, likely or guaranteed, or that an assumption is reasonable. The words are "projection", "estimate" and "assumed"; "forecast", "prediction", "expected return", "on track" and "will" are used of no figure. `Reaches` and `Short` compare two numbers. `starting` says that a version is the platform's example. A projection in an advice record does not say that the advice is suitable (roadmap P1, P6, P7). |
| R44 | **What later items find.** AD10 finds, on each projection that a record in force keeps, the number of the version of the assumptions and the day; "the firm's assumptions changed since the advice" can be a reason of its own. AD11 finds the preview as the function a Customer's own try would call. A second line for a poor outcome finds a place for a second figure beside `projected`, and a version of the assumptions that can take a second return for a profile. An income goal finds `weekly`, which this slice compares with nothing. AD10 did not take the first up: a new version of the assumptions raises no advice review reason, and a kept projection says which version it used ([advice-review.md](advice-review.md) §2, point 14; accepted and landed 2026-12-24). |

Policies: none added. The three routes of the assumptions and the preview take names that exist.

---

## 5. Domain

| Type | Kind | Notes |
| --- | --- | --- |
| `ProjectionAssumptionsVersion` | aggregate (new), per Tenant and number | `Number`, `Basis`, the three percentages, its returns. `Starting(tenantId)` is version 1 of R5; `Write(tenantId, number, content, currentProfiles)` holds R6 and R7. When it was written is in its audit columns. Never changed. The pattern of `RiskQuestionnaireVersion` |
| `ProjectionAssumptionsContent` | value (new) | What a write carries. `Refusals(currentProfiles)` holds the shape of R6 and R7 with every message |
| `ProjectionAssumptionReturn` | entity (new), child | `Position`, `ProfileName`, `ReturnPercent` |
| `GoalProjection` | static (new) | `Years(asOf, targetDate)` is R19. `WorkOut(inputs, goal, accountValues, version, asOf)` is R19 to R24 and returns the result or the gaps of R29. No clock, no store |
| `GoalProjectionInputs` | value (new) | The seven inputs. `Refusals()` holds the shape of R12 to R18 with every message |
| `GoalProjectionResult` | value (new) | `AsOf`, `Years`, `StartingAmount`, `StartingComplete`, the version and the four percentages, `Projected`, `Comparison`, `Difference`, `Weekly` |
| `ProjectionComparison` | enum (new) | `NoAmount`, `OtherCurrency`, `Reaches`, `Short` |
| `ProjectionGap` | enum (new) | `Goal`, `TargetDate`, `Account`, `Return`, `StartingAmount` |
| `AdviceProjection` | entity (new), child of `AdviceRecord` | `Position`, the goal, the inputs, its accounts; after the give what R31 lists |
| `AdviceRecord` | aggregate (changed) | `Write` takes the projections (R27). `GiveRefusals` adds R30. `Give` keeps each result |
| `AdviceBasis` | value (changed) | Gains, for each projection, what `GoalProjection.WorkOut` gave in the transaction of the give |
| `FactFind`, `Account`, `RiskQuestionnaireVersion` | — | Unchanged. `FactFind.Record` is handed the goals that advice names, which are those of projections too (R27) |

Invariants:

- A version of the assumptions never changes, and the numbers of a Tenant have no gap.
- Every percentage of a version is from 0 to 20, and a version has a return for a profile at most once.
- A record names a goal in at most one projection and an account in at most one.
- A projection of a record that is `InPreparation` keeps no result. A projection of a record that is `Given` or `Withdrawn` keeps one, and it never changes.
- A kept result has 1 to 100 years, a starting amount of 0 or more, and a `Difference` exactly when the comparison is `Reaches` or `Short`.
- `GoalProjection.WorkOut` depends on what it is given and on nothing else.

That a named account is the Customer's and `Open`, and that a goal is of the Customer's fact find, are held by Application, which reads them.

Domain events:

- None.

Update [domain-model.md](../domain-model.md) in the same change.

---

## 6. Database

Forward only. Do not add EF migrations.

Script `database/schema/0101_goal_projections.sql`, or the next free number when it is built:

| Table | Change | Index / FK |
| --- | --- | --- |
| `ProjectionAssumptionVersions` | add. `Id`, `TenantId`, `Number int`, `Basis nvarchar(500) NULL`, `InflationPercent decimal(5,2)`, `ContributionGrowthPercent decimal(5,2)`, `SpendingReturnPercent decimal(5,2)`. Audit, which holds who wrote the version and when: its writer is a SystemAdmin, who has no Tenant, so the table has no key to `Users`. No PublicId: a version is addressed by its number | Unique `(TenantId, Number)`. Unique `(TenantId, Id)`. FK `TenantId` → `Tenants`. CHECK `Number >= 1`; CHECK each percentage from 0 to 20 |
| `ProjectionAssumptionReturns` | add. `VersionId`, `TenantId`, `Position int`, `ProfileName nvarchar(50)`, `ReturnPercent decimal(5,2)` | PK `(VersionId, Position)`. Unique `(VersionId, ProfileName)`. FK `(TenantId, VersionId)` → `ProjectionAssumptionVersions`. CHECK `ReturnPercent` from 0 to 20 |
| `AdviceProjections` | add. `Id`, `TenantId`, `AdviceRecordId`, `Position int`, `GoalId`, `CurrencyCode char(3)`, `OtherAmount decimal(19,4) NULL`, `ContributionPerYear decimal(19,4) NULL`, `ReturnProfile nvarchar(50)`, `SpendingYears int NULL`. Kept at the give, all `NULL` before it: `AsOf date`, `Years int`, `AssumptionsVersionId`, `ReturnPercent`, `InflationPercent`, `ContributionGrowthPercent` and `SpendingReturnPercent`, each `decimal(5,2)`, `StartingAmount decimal(19,4)`, `StartingComplete bit`, `Projected decimal(28,4)`, `Comparison tinyint`, `Difference decimal(28,4)`, `Weekly decimal(28,4)`. Audit | Unique `(TenantId, Id)`. Unique `(AdviceRecordId, Position)`. Unique `(AdviceRecordId, GoalId)`. FK `(TenantId, AdviceRecordId)` → `AdviceRecords`; `(TenantId, GoalId)` → `FactFindGoals`; `(TenantId, AssumptionsVersionId)` → `ProjectionAssumptionVersions`; `CurrencyCode` → `Currencies`. CHECK `SpendingYears` null or 1 to 60; CHECK `Years` null or 1 to 100; CHECK `Comparison` null or 0 to 3; CHECK the kept columns are set together |
| `AdviceProjectionAccounts` | add. `ProjectionId`, `TenantId`, `AdviceRecordId`, `AccountId`, `Value decimal(19,4) NULL`, `Complete bit NULL`, the last two set at the give | PK `(ProjectionId, AccountId)`. Unique `(AdviceRecordId, AccountId)`. FK `(TenantId, ProjectionId)` → `AdviceProjections`; `(TenantId, AccountId)` → `Accounts` |

Every FK is RESTRICT. No back-fill: no Tenant gets a row of the assumptions before something needs it (R5), and no record that exists gets a projection (R34). The script gives each FK column that no key leads with an index.

The kept figures are columns and not a JSON document: there are few, AD10 compares the version, and a test reads them. The `basis` of a kept projection is read from the version, which never changes.

A discard of a record in preparation deletes its projections with their account rows (advice-records R20). A save replaces them.

The unique key `(AdviceRecordId, AccountId)` holds "an account in at most one projection of a record"; that a goal is of the Customer's fact find and that a profile has a return are held by Application and the domain.

Update [database-design.md](../database-design.md) in the same change.

---

## 7. Application use cases

| Kind | Name | Returns | Checks |
| --- | --- | --- | --- |
| Query | `GetProjectionAssumptions` (new), for the current version or for one by its number | the item of R10 | R1, R5, R10 |
| Command | `WriteProjectionAssumptions` (new) | none | R1, R6, R7, R9 |
| Query | `PreviewGoalProjection` (new) | the projection item | R1, R11 to R26 |
| Service | `GoalProjectionReader` (new) | The projections of a record, worked out or as kept | R13, R19 to R24, R29, R32. Reads the goal through `FactFindReader`, each value through the reader of the account valuation, and the current version through `CurrentProjectionAssumptions` |
| Service | `CurrentProjectionAssumptions` (new) | The current version of a Tenant, the starting one when none is stored, and stored as version 1 for a write that needs its row | R5 |
| Service | `GoalProjectionReferenceReader` (new) | The goals, the accounts and the assumptions that a sent projection may name, for the preview and for a write of a record | R12, R13, R16, R28 |
| Command | `OpenAdviceRecord`, `SaveAdviceRecord` (changed) | unchanged | R27, R28 |
| Command | `SaveCustomerFactFind` (changed) | unchanged | R27. A goal that a projection names keeps its row, as one that a recommendation names does |
| Command | `GiveAdviceRecord` (changed) | unchanged | R30, R31. The reader that builds the `AdviceBasis` works each projection out in the transaction of the give |
| Query | `GetCustomerAdviceRecord`, `GetMyAdviceRecord` (changed) | the items with `projections` | R32, R33 |
| Service | `CustomerAdviceDocumentReportGenerator`, with its content and its PDF (changed) | The file | R35, R36 |
| Seed | `RichSeedAdviceRecords` (changed) | — | R40 |
| Internal | `DiscardAdviceRecord`, `RecordAdviceDecision`, `WithdrawAdviceRecord`, the two lists, the handler of `AdviceRecordGiven` | — | No change |

The feature folder is `src/Application/GoalProjections/` for the assumptions and the preview. What an advice record holds of a projection stays in `src/Application/AdviceRecords/`.

Where each rule lives:

| Rule | Where |
| --- | --- |
| The shape of a version (R6, R7) | `ProjectionAssumptionsContent` in Domain, handed the firm's current list of profiles by `CurrentRiskProfiles`, which exists |
| The number of the current version, and `replaces` (R9) | The handler of `WriteProjectionAssumptions`, under the lock of the Tenant, as `WriteRiskQuestionnaire` |
| The shape of the inputs (R12 to R18) | `GoalProjectionInputs.Refusals()` in Domain. The two validators report what it returns and add what needs a read: the goal, the accounts, the profile with a return |
| The years and the figures (R19 to R24) | `GoalProjection` in Domain. The preview, the read and the give call it |
| The value of an account (R13) | The reader that answers `GET /accounts/{id}/valuation`, called for the day `asOf` |
| What stops a projection (R29, R30) | `GoalProjection.WorkOut` returns the gaps; `AdviceRecord.GiveRefusals` reads them from the `AdviceBasis` |
| What a give keeps (R31) | `AdviceRecord.Give` |
| The words of the document (R35) | The generator's content record, built from the item of the record |
| Nothing of a value in the request log (R41) | `PreviewGoalProjection` is a class, not a record, and its `ToString()` names the query and the Customer and none of its other properties |

---

## 8. API

| Method | Route | Policy | Success | Failure |
| --- | --- | --- | --- | --- |
| GET | `/tenants/{tenantId}/projection-assumptions` | `tenants.manage` or `advice.read` | 200, the current version (R10) | 401 / 403 / 404 |
| GET | `/tenants/{tenantId}/projection-assumptions/versions/{number}` | the same | 200, that version | 401 / 403 / 404 |
| PUT | `/tenants/{tenantId}/projection-assumptions` | `tenants.manage` | 204 (R9) | 400 / 401 / 403 / 404 / 409 |
| POST | `/users/customers/{customerId}/goal-projections/preview` | `advice.manage` | 200, the projection item (R26) | 400 / 401 / 403 / 404 |
| POST, PUT | `/users/customers/{customerId}/advice-records`, `…/{adviceRecordId}` | unchanged | unchanged. The body takes `projections` (R27) | 400 `errors.Projections` |
| POST | `…/advice-records/{adviceRecordId}/give` | unchanged | unchanged. The give keeps the projections (R30) | 400 `errors.Projections` |
| GET | `/users/customers/{customerId}/advice-records/{adviceRecordId}` | unchanged | 200. The item has `projections` (R32) | unchanged |
| GET | `/users/me/advice-records/{adviceRecordId}` | unchanged | 200. The item has `projections` (R33) | unchanged |

Four routes are new under `/tenants/{tenantId}/projection-assumptions` and `/users`. The Back Office calls `webapi` itself. The Adviser Portal BFF proxies `/tenants` and `/users` already, and the Customer Portal BFF `/users`: no allow-list changes.

### 8.1 Bodies

The assumptions, `GET /tenants/{tenantId}/projection-assumptions`, for a Tenant that has written none:

```json
{
  "version": 1,
  "starting": true,
  "createdAt": null,
  "basis": "The rates that Schedule 7A of the Financial Markets Conduct Regulations 2014 sets for the yearly projection of a KiwiSaver member.",
  "inflationPercent": 2,
  "contributionGrowthPercent": 3.5,
  "spendingReturnPercent": 2.5,
  "returns": [
    { "profile": "Defensive", "percent": 1.5, "onList": true },
    { "profile": "Conservative", "percent": 2.5, "onList": true },
    { "profile": "Balanced", "percent": 3.5, "onList": true },
    { "profile": "Growth", "percent": 4.5, "onList": true },
    { "profile": "Aggressive", "percent": 5.5, "onList": true }
  ],
  "profilesWithoutReturn": []
}
```

The write, `PUT` on the same path:

```json
{
  "replaces": 1,
  "basis": "Our investment committee's long-term view of March 2027.",
  "inflationPercent": 2,
  "contributionGrowthPercent": 3,
  "spendingReturnPercent": 2.5,
  "returns": [
    { "profile": "Defensive", "percent": 1.5 },
    { "profile": "Conservative", "percent": 2.5 },
    { "profile": "Balanced", "percent": 3.25 },
    { "profile": "Growth", "percent": 4 },
    { "profile": "Aggressive", "percent": 5 }
  ]
}
```

The inputs of a projection, as the body of the preview and as an entry of `projections` in the document of a record:

```json
{
  "goalId": "5c1e8a34-2f6b-4d09-b7a1-9e3d6c2f8a10",
  "currency": "NZD",
  "accountIds": [],
  "otherAmount": 50000,
  "contributionPerYear": 6000,
  "returnProfile": "Growth",
  "spendingYears": 25
}
```

The projection item, as the answer of the preview and as an entry of `projections` in the item of a record:

```json
{
  "goal": {
    "id": "5c1e8a34-2f6b-4d09-b7a1-9e3d6c2f8a10",
    "name": "Retire at 65",
    "amount": null,
    "targetDate": "2051-06-30"
  },
  "currency": "NZD",
  "accounts": [],
  "otherAmount": 50000,
  "contributionPerYear": 6000,
  "returnProfile": "Growth",
  "spendingYears": 25,
  "missing": [],
  "result": {
    "asOf": "2026-12-29",
    "years": 25,
    "startingAmount": 50000,
    "startingComplete": true,
    "assumptions": {
      "version": 1,
      "basis": "The rates that Schedule 7A of the Financial Markets Conduct Regulations 2014 sets for the yearly projection of a KiwiSaver member.",
      "returnPercent": 4.5,
      "inflationPercent": 2,
      "contributionGrowthPercent": 3.5,
      "spendingReturnPercent": 2.5
    },
    "projected": 326000,
    "comparison": "NoAmount",
    "difference": null,
    "weekly": 270
  }
}
```

An account in `accounts`: `{ "id": "…", "name": "Riley's investments", "value": 61240.15, "complete": true }`.

A projection that cannot be worked out: the same item with `"missing": ["TargetDate"]` and `"result": null`.

On the Customer's own item the entry has no `missing`.

### 8.2 Errors

No problem code is added. Every refusal is ordinary validation (400 with `errors`), a 409 `stale_row_version` that exists, or an answer that the routes give today.

| Case | Answer |
| --- | --- |
| No Bearer, or a dead one | 401, never 302 |
| A TenantAdmin, an Adviser, a ComplianceOfficer or a Customer on the `PUT` of the assumptions | 403 |
| A Customer on a read of the assumptions; a Customer, a ComplianceOfficer or a SystemAdmin on the preview | 403 |
| A caller of a disabled Tenant, other than a SystemAdmin | 403 |
| A TenantAdmin, an Adviser or a ComplianceOfficer with the id of another Tenant; an unknown `{tenantId}`; a `{number}` that is no version | 404, not 403 |
| A Customer of another Tenant, a Customer not assigned to the calling Adviser, an unknown `{customerId}` on the preview | 404, not 403 |
| The `PUT` with a `replaces` that is not the current number | 409 `stale_row_version` |
| The `PUT` without `replaces`, with a percentage out of its range, with a return for a name that is not on the firm's current list or for a name twice | 400 at `errors.Replaces`, at the key of the percentage, or at `errors.Returns` |
| The preview with an input that fails a check of R28 | 400 at the key of the input (R26) |
| A save of a record with a projection that fails a check of R28 | 400 `errors.Projections` |
| A give of a record with a projection that has anything missing | 400 `errors.Projections` (R30) |
| A body with a field that this spec does not name | 400 |

A projection with `"result": null` is not an error of the preview or of a read.

Keep the resource catalog in [api-design.md](../api-design.md) pointing here for these rules.

---

## 9. UI

Three portals change, in their page contracts (R37 to R39; §13):

- **Back Office**: the group "Projection assumptions" on the page Advice of a Tenant, the form of a new version, and the page of a version.
- **Adviser Portal**: the section "Projections" of the record form with "Work it out", and the block "What this may lead to" on the page of a record.
- **Customer Portal**: the block "What this may lead to" on the page of a record.

No nav item, no list and no chart. The words of every sentence that a Customer reads are those of R35.

### 9.1 Seeds and hosting

- The script of §6 runs with the schema applicator on the next start of `webapi` or `worker`. It adds four empty tables.
- Every Tenant has the starting assumptions from that moment, with no row stored (R5). A firm projects with them until a SystemAdmin writes its own.
- The preview and the read of a record in preparation read one valuation for each account that a projection names. They call no price source (account-valuation R12).
- The showcase gets the group in the Back Office, and a visitor who writes a record can add a projection. Its advice document then has the part.
- No queue, job, volume, secret or AppHost resource.

---

## 10. Tests

The tests are the executable form of §4; §12 says where each part is tested. The partitions are `GoalProjections`, `AdviceRecords`, `AdviceDocuments`, `BackOffice` and `RichSeed`. The new functional fixtures are `[Parallelizable]`. The part of the PDF, the pages of the Back Office and those of the two portals were looked at before the slice landed.

---

## 11. Locked in this spec

No new ADR.

| Item | Lock |
| --- | --- |
| The method | The formulas of Schedule 7A, clauses 6 and 7, with whole years from 1 to 100. One figure in today's money |
| The assumptions | A set per Tenant with numbered versions that never change; a return for a risk profile by its name, inflation, the growth of what is added, a return while a sum is spent |
| The starting values | The values of the Schedule, as version 1 of every Tenant |
| Who chooses | A person names the goal, the accounts, the other money, what is added, the profile whose return is assumed and the years of spending |
| The value of an account | Its valuation of the day, read and never typed |
| Where it lives | On an advice record; a preview stores nothing |
| At the give | Worked out once more and kept; a projection that cannot be worked out stops the give |
| Rounding | The nearest 1,000 for the sum and the nearest 10 for the weekly amount, a midpoint up |
| What is not counted | Fees and tax beside the return, other money, New Zealand Superannuation |
| Script | One: four tables |
| Permissions, problem codes, events, jobs | None |

### What was read for this spec

Read on 2026-12-23 from the local copies in `laws/`. Nothing that was read asks a firm to project anything for a Customer, and nothing fixes a method for one. The Schedule binds KiwiSaver schemes; here it is a published method whose numbers can be checked (roadmap §2).

| What this spec does | What was read |
| --- | --- |
| The formulas for the sum (R20, R21) | Financial Markets Conduct Regulations 2014, as at 1 July 2026, Schedule 7A clause 6, read in full again: "b = c × {1 ÷ [(1 + d)^(e − f)]}", and for `c` the two formulas of subclause (3), for "g ≠ k" and "g = k". Their middle term is for "the amount of government contributions", which a projection here has none of |
| The formula for the weekly amount (R22) | Clause 7(2): "r = b × (7 ÷ 365.25) × ([(h − d) × (1 + h)^(s − e − 0.5)] ÷ {(1 + d)^0.5 × [(1 + h)^(s − e) − (1 + d)^(s − e)]})", and for "h = d", "r = [b ÷ (s − e)] × (7 ÷ 365.25)". `s − e` is from age 65 to age 90 there |
| The starting values (R5) | Clause 4(1): "d is the assumed rate of inflation, being 2%"; "h is the assumed rate of investment returns applying to A's balance in the scheme after age e, being 2.5%"; "k is the assumed rate of wage and salary inflation, being 3.5%". Clause 4(2), the table: Defensive 1.5%, Conservative 2.5%, Balanced 3.5%, Growth 4.5%, Aggressive 5.5% |
| Rounding (R21, R22) | Clause 5: "if an amount is required to be rounded, an amount at the midpoint is to be rounded up". Clause 6(1): "rounded to the nearest $1,000". Clause 7(1): "rounded to the nearest $10" |
| Whole years (R19) | Clause 4(1): "f is A's age at the end of the accounting period, rounded to the nearest whole number" |
| A person names the profile whose return is assumed (R16) | Clause 4(3) and (4): for a fund that is not of a type of the table, and for a self-select option, "the scheme manager must determine which type of fund listed in the table is most closely comparable" |
| The sentences of the document (R35), and what is not counted (R25) | Clause 1(1), the form: "These figures only relate to KiwiSaver and do not take into account any other retirement savings or income you may have or be entitled to. These figures are estimates only. They are calculated based on your current balance, contribution rate, and fund choice, and an assumed rate of investment returns of [x%]. The calculation uses a number of assumptions, including some about future events such as what investment returns and inflation are likely to be." |
| That the Schedule binds no advice (R5) | Regulation 71AA(1): "This regulation applies to KiwiSaver Schemes" |
| The return is after fees and tax (R8) | The Schedule does not say what its rates are net of. Sorted, "How our calculators and tools work" (saved 2026-12-22), on its KiwiSaver calculator: "Your net return from the managed fund will vary, depending on your type of fund and your PIE tax rate", with 1.5%, 2.5%, 3.5%, 4.5% and 5.5% for the five types at a tax rate of 28%; and on its retirement calculator: "All results are net of fees, taxes, and adjusted for inflation." |
| Inflation of 2 % as a start (R5) | The same page: "The amount of 2% is the midpoint in the government's long-term range for inflation of between 1% and 3%." |
| No second figure for a poor outcome (R25; point 19) | Sorted, "How the retirement navigator works" (saved 2026-12-22): returns "assumed to be normally distributed", with an expected return and a standard deviation for three types of fund, 3.5% and 6.0%, 4.5% and 9.5%, 5.5% and 14.0%; "for each fund type, the overall expected returns are 1% a year higher than the assumptions in our other Sorted tools and across the sector as prescribed by regulations. Point-estimate assumptions for standard deviations are not currently prescribed across the sector." |
| New Zealand Superannuation is not counted (R25; point 18) | Work and Income, "How much you can get for NZ Super" (saved 2026-12-22; rates from 1 April 2026): a rate "depends on your situation and what tax code you use", with three living situations and five tax codes, and "NZ Super rates increase every year on 1 April". The platform holds neither the living situation nor the tax code of a Customer |
| The assumptions are shown with the figure (R35, R43) | Code of Professional Conduct for Financial Advice Services, version 2, standard 3, commentary: reasonable grounds "such as those in relation to: any strategy supporting the financial advice; any assumptions underlying the financial advice". Standard 4, commentary: the client decides "whether the financial advice is based on valid assumptions about the client's circumstances" |

Not read:

- The page of the Financial Markets Authority that the form of clause 1 points to for the assumptions. It is not held.
- The KiwiSaver Act 2006 and subpart MK of the Income Tax Act 2007, for the contributions the Schedule counts. A projection here counts what a person names.
- Section 431P of the Financial Markets Conduct Act 2013, on a statement that is likely to mislead, again. [advice-disclosure.md](advice-disclosure.md) read it; R43 follows it and quotes nothing.
- A life table, for the years of spending. A person types them.
- The method behind the returns of Sorted's actuaries, which the page does not give.
- Whether the Regulations have a later version. Not checked again since 2026-12-22 (`laws/INDEX.md`, "Things to check by hand").

### Points confirmed

Each point states the recommendation, written into the rules above, and the alternative. All twenty-six were confirmed as recommended on 2026-12-23, with the acceptance.

1. **A projection is part of an advice record, and a preview stores nothing** (R26, R27; the item says "a read of a Customer"). Recommended: a figure about the future is shown to a Customer as part of advice, so it lives where the advice is kept. Alternative: a stored projection of each goal on the fact find, read by `GET …/goal-projections`, which a Customer would read outside any advice.
2. **The formulas of Schedule 7A, and one figure** (R20 to R22; roadmap Q9). Recommended: as Q9 says. Alternative: additions each month, which is closer to how money is saved and has no published form.
3. **Whole years, from 1 to 100** (R19). Recommended: the Schedule counts whole years, and whole powers can be worked out exactly. A goal 17 months away is projected as 1 year. Alternative: months, with a power that is not whole.
4. **"Today" is the day it is worked out, at the give too** (R19, R30). Recommended: the values of the accounts are of that day, as the net worth of a record is. Alternative: `givenOn`, which may be a day for which the valuations have changed since.
5. **A person names the accounts, and their value is read** (R13, R14; the item's "Also decide"; roadmap P8). Recommended: accounts by their id at the valuation of the day, and other money typed. Alternative A: the accounts of the recommendations that name the goal, which counts an account twice when it serves two goals. Alternative B: one typed starting amount, which is a typed copy of a balance.
6. **An account of either custody mode** (R13). Recommended: a goal may be served by money that the Customer holds elsewhere and that the firm records as an External account. Alternative: Custodial accounts only, as a recommendation names.
7. **An account counts towards one goal of a record** (R27). Recommended: refused, since the platform can tell. A person splits a balance by naming a part of it as other money. Alternative: allowed, with a mark.
8. **What is added is typed for each projection** (R15). Recommended: how much goes to which goal is advice (fact-finds point 7). Nothing adds the projections up against `savingsPerYear`; the document prints both. Alternative: a mark on a record whose projections add more than the Customer can put aside.
9. **A person names the risk profile whose return is assumed** (R16). Recommended: as the Schedule has the manager say which type a fund is closest to. The pages show the Customer's profile beside the choice and choose nothing. Alternative A: always the risk profile of the Customer, which is wrong when the advice departs from it. Alternative B: from the growth share of the recommended portfolio, which is a level of risk that the platform works out (roadmap P1).
10. **A version has a number and no date** (R4; refines Q9, which says "dated"). Recommended: as AD2 and AD7 refined Q6. Alternative: a version with an effective date, which a give would look up by `givenOn`.
11. **A SystemAdmin writes the assumptions** (R1, R2; roadmap Q6). Recommended: with the firm, as the questionnaire. Alternative: a TenantAdmin.
12. **The values of the Schedule as version 1 of every Tenant** (R5; roadmap Q9). Recommended: a firm can project from the first day, and the Back Office says that the values are a start. Alternative: no assumptions until the firm writes them, so no projection before.
13. **A return may be missing for a profile** (R7). Recommended: a firm that does not want a projection with a profile leaves it out, and a new profile has none until a new version. Alternative: a version must give a return for every profile of the list.
14. **The return is after fees and tax, and the platform takes nothing off** (R8; the item's "Also decide"). Recommended: one figure that the firm states and the document explains. Alternative: a return before fees, less the advisory fee schedule of the day, which the platform would then form.
15. **Only today's money** (R20, R21; roadmap P7). Recommended: the sum in the money of the goal's day is in no read and on no page. Alternative: both, as the roadmap's example prints $535,585 beside $326,000.
16. **The rounding of the Schedule in every currency** (R21, R22). Recommended: the nearest 1,000 and the nearest 10. A small sum is shown coarsely, which fits an estimate. Alternative: three significant figures.
17. **A weekly amount over years that a person types** (R17, R22). Recommended: clause 7 with the years in the place of "to age 90". No age is read. Alternative A: no weekly amount. Alternative B: the date of birth of the due diligence record, against roadmap P3.
18. **A goal stays a sum, and New Zealand Superannuation is not counted** (R25; the item recommends "a setting with a day"). Recommended: no goal of the fact find is an income, so nothing is there to count it against, and its rate needs facts that the platform does not hold. The document says that it is not counted. Alternative: a goal of the kind income with a weekly amount, and the rates as a setting of the Tenant with a day.
19. **No second line for a poor outcome** (R25; the item's "Also decide"). Recommended: later, with a published method. Alternative: a second figure from the return less one standard deviation, with figures that nothing prescribes.
20. **The amount of a goal is compared only in the same currency** (R12, R23). Recommended: nothing is converted, as the fact find folds nothing. Alternative: a fold at the rate of the day.
21. **A projection that cannot be worked out stops the give** (R30). Recommended: a record must not be fixed with a part that shows nothing. The person takes the projection out or mends the goal. Alternative: the record is given and the projection is left out of it.
22. **The give keeps every figure, as columns** (R31, §6). Recommended: the inputs, the values, the assumptions and the results. Alternative: the inputs and the version only, worked out again at each read, which changes when a valuation of that day changes.
23. **The words of the document follow the form of the Schedule** (R35). Recommended: two sentences, a table of what it was worked out from, and three statements. Alternative: a table alone.
24. **The pages are in the slice** (R37 to R39; the item says "a section of both portals"). Recommended: three small changes to three page contracts. Alternative: portal specs of their own.
25. **The rich seed gains two projections** (R40; roadmap P10). Recommended: one kept and one of the moment. Alternative: none until the pages are looked at.
26. **The words** (R11, R43; roadmap Q15). Recommended: "goal projection", "projection assumptions", "estimate". Alternative: "forecast", which reads as a promise.

Two glossary terms are new, in [glossary.md](../glossary.md): **Goal projection** and **Projection assumptions (of a Tenant)**.

### Found while writing

- **The roadmap's example is reproduced.** $535,585, $326,000 and $270 follow from the formulas with 25 years, 4.5 %, 3.5 %, 2 % and 2.5 % (§4.5).
- **The fact find holds no age** (fact-finds, "Found while writing"). The Schedule projects to age 65 and spends to age 90. Here the goal's day stands for the first and typed years for the second.
- **fact-finds §2 says that a goal as an income "is AD9 too".** This spec gives a weekly amount and no income goal (point 18).
- **The Schedule's rates have the names of the starting profiles.** A firm with its own list of profiles has no return for a name the starting assumptions do not hold, and projects nothing with that profile until a SystemAdmin writes a version.
- **A recommendation for a new account has no value to read.** The money a Customer will bring is other money, typed. After the account is opened and paid into, a later record counts the account.
- **The same money can be counted in a line of the fact find, in an account and as other money.** The platform does not know that they are the same (fact-finds R10). The document lists what was counted.
- **The amount of a goal and the projection are in the money of two days**: the day the goal was stated and `asOf` (R23). The two are usually weeks apart.
- **`givenOn` may be long before the give.** The projection of such a record is of the day it is fixed, and says so with `asOf` (R30).
- **A valuation of today can still change** (account-valuation R13). The preview and the give may differ by a price that arrived between them. The give is what is kept.
- **The advice document has seven parts, numbered.** The new part is 4a, so no part and no rule of that spec is renumbered.
- **A return of 0 % is taken.** With every rate at 0 the sum is the starting amount and what was added.

### Found at acceptance

- **A goal that only a projection names was not protected.** The write of a fact find keeps the row of a goal that it drops only when a recommendation names the goal. The key from a projection to its goal would have made such a write fail, and the gap `Goal` of R29 could not occur. R27 and §7 now say that a projection protects its goal in the same way; fact-finds R17 follows.
- **The rich seed has no goal where R40 put its projections.** The record that was given and accepted and the record in preparation were both the third Customer's, who has no fact find on purpose (rich-demo-seed R39). R40 now names two records of the second Customer, and the record in preparation moves there.
- **The audit columns say who wrote a version and when.** §6 had two columns of its own for that. The questionnaire and the disclosure statement have none.
- **R35 left the print of a rounded figure open.** The document prints an amount with the decimal places of its currency. The two rounded figures have none, and the two columns of the table have a heading.
- **§5 follows the questionnaire.** A version is its own aggregate, and the check of `replaces` is held by Application under the lock of the Tenant.

### Found while building

- **Each surface names the firm in its own way.** The document prints the name of the firm. The Adviser Portal writes "your firm". The Customer Portal holds no name of the firm and writes "your adviser's firm", as its sentence about a risk profile does.
- **An edit could drop a part of a projection without a word.** A goal that left the fact find, an account that was closed and a profile whose return is gone are no longer offered by the form. It shows what was stored beside the choices, marked, until a person changes it.
- **`StartingAmount` is tested in Domain only.** No test reaches the gap over the API.
- **A projection keeps no order of its accounts.** They are read in the order of their names.
- **The part of the document is printed from the item of the record**, as R36 says, so the two portals and the document show the same figures.

Still open, not this slice:

- A second line for a poor outcome, and a range (point 19)
- A goal that is an income, and New Zealand Superannuation (point 18)
- A mark when the projections of a Customer add more than the Customer can put aside (point 8)
- A projection beside the goals on the tab Advice, and on the page of an account
- A chart of the years
- A reason to review advice when the assumptions change (AD10). Not taken up by its spec: [advice-review.md](advice-review.md) point 14 (accepted and landed 2026-12-24)
- The Customer's own try (AD11)
- A TenantAdmin who writes the assumptions (point 11)

---

## 12. Where the code and its tests are

| Part | Code | Tests |
| --- | --- | --- |
| The script (§6) | `database/schema/0101_goal_projections.sql`; `src/Infrastructure/Data/Configurations/ProjectionAssumptionsConfiguration.cs`, `AdviceProjectionConfiguration.cs` | integration `AppliedSchema/GoalProjectionsSchemaTests.cs`, `AppliedSchema/TenantCompositeKeysSchemaTests.cs` |
| The projection assumptions (R1, R4 to R10) | `src/Domain/Entities/ProjectionAssumptionsVersion.cs`, `ProjectionAssumptionReturn.cs`; `src/Domain/GoalProjections/ProjectionAssumptionsContent.cs`; `src/Application/GoalProjections/CurrentProjectionAssumptions.cs`, `GetProjectionAssumptions.cs`, `WriteProjectionAssumptions.cs`; `src/Web/Endpoints/ProjectionAssumptions.cs` | unit `GoalProjections/ProjectionAssumptionsTests.cs`; functional `GoalProjections/ProjectionAssumptionsTests.cs` |
| The years and the figures (R19 to R24, §4.5) | `src/Domain/GoalProjections/GoalProjection.cs`, `GoalProjectionResult.cs` | unit `GoalProjections/GoalProjectionTests.cs` |
| The inputs and the preview (R11 to R18, R26) | `src/Domain/GoalProjections/GoalProjectionInputs.cs`; `src/Application/GoalProjections/PreviewGoalProjection.cs`, `GoalProjectionReader.cs`, `GoalProjectionReferenceReader.cs`; `src/Web/Endpoints/GoalProjections.cs` | unit `GoalProjections/GoalProjectionInputsTests.cs`; functional `GoalProjections/PreviewGoalProjectionTests.cs` |
| `projections` on an advice record, and what a give keeps (R27 to R34) | `src/Domain/Entities/AdviceRecord.cs`, `AdviceProjection.cs`, `AdviceProjectionAccount.cs`; `src/Domain/AdviceRecords/`; `src/Application/AdviceRecords/` | unit `AdviceRecords/AdviceRecordProjectionTests.cs`, `AdviceRecords/SaveAdviceRecordValidatorTests.cs`; functional `AdviceRecords/AdviceRecordProjectionTests.cs`, `AdviceRecords/GetMyAdviceRecordsTests.cs` |
| A goal that a projection names keeps its row (R27) | `src/Application/FactFinds/SaveCustomerFactFind.cs` | functional `AdviceRecords/AdviceRecordProjectionTests.cs` |
| The part of the advice document (R35, R36) | `src/Application/Reports/CustomerAdviceDocument/AdviceDocumentReport.cs` | unit `AdviceDocuments/AdviceDocumentProjectionTests.cs`; functional `AdviceDocuments/AdviceDocumentGenerationTests.cs` |
| The Back Office (R37) | `src/BackOffice/Components/Pages/ProjectionAssumptionsBlock.razor`, `ProjectionAssumptionsForm.cs`, `TenantProjectionAssumptionsNew.razor`, `TenantProjectionAssumptionsVersion.razor` | functional `BackOffice/BackOfficeProjectionAssumptionsTests.cs`, `BackOffice/ProjectionAssumptionsFormTests.cs` |
| The Adviser Portal (R38) | `src/AdviserPortal/src/features/advice/ProjectionFields.tsx`, `projectionWrite.ts`, `GoalProjections.tsx`, `AdviceRecordFormPage.tsx`, `AdviceRecordPage.tsx` | vitest `features/advice/AdviceRecordProjections.test.tsx`, `adviceWords.test.ts` |
| The Customer Portal (R39) | `src/CustomerPortal/src/features/advice/MyProjections.tsx`, `AdviceRecordPage.tsx` | vitest `features/advice/AdviceRecordProjections.test.tsx`, `adviceReadOnly.test.tsx` |
| The rich seed (R40) | `src/Infrastructure/Data/RichSeeding/RichSeedAdviceRecords.cs` | functional `RichSeed/RichSeedWholeRunTests.cs`, with `RichSeed/RichSeedAdviceRecordChecks.cs` |
| Not in a log (R41) | `src/Application/GoalProjections/PreviewGoalProjection.cs` | functional `GoalProjections/GoalProjectionPrivacyTests.cs` |

---

## 13. Changes to other docs

Each doc was changed in place when this spec was accepted (2026-12-23). The parts marked "with the code" changed when it landed on the same day. Each changed rule says that it is accepted and landed.

| Doc | Change |
| --- | --- |
| [advice-roadmap.md](../roadmaps/advice-roadmap.md) | §9 row 9: accepted. AD9: its spec and what it decided, with the points of "Also decide" answered. §8: Q9 is written as rules, with the rule ids and its refinement. P7: every figure that looks forward is in today's money. AD10: what it finds (R44). With the code: §1.1 and §3, what the platform holds |
| [advice-records.md](advice-records.md) | R13: a projection is of a goal, whether a recommendation serves it or not. R28: the row of a goal that a projection names stays. R17, R18: the document takes `projections`. R21, R25: a projection with a gap stops a give at `errors.Projections`. R27, R31: what a give keeps of a projection. R37, R40: `projections` on the two items. R44: what AD9 added. §5, §6: the child and its tables. "Still open": the projection has a spec. History row |
| [advice-document.md](advice-document.md) | A new rule R43: part 4a, "What this may lead to", for a record that keeps a projection, in the words of this spec. R15, R17: the part is printed from kept fields. R29: a record that keeps no projection prints none. R42: AD9 has its spec. §1 and §11: the document has seven parts, and an eighth for such a record. History row |
| [fact-finds.md](fact-finds.md) | R11: a projection is handed a figure for one goal, and `savingsPerYear` is copied nowhere. R17: a projection names a goal by its id, and the row of a goal that it names stays. R18: a projection compares the amount. §2: a goal as an income is still open. History row |
| [risk-profiles.md](risk-profiles.md) | R13: the projection assumptions name profiles of the current list, and a new version of the questionnaire changes no version of them. History row |
| [portfolio-purpose.md](portfolio-purpose.md) | "Still open": the assumed return of a risk profile has a spec, and no return is read from a portfolio. History row |
| [account-valuation.md](account-valuation.md) | A new caller of the valuation of the day: the projection of a goal. No rule changes. History row |
| [tenants.md](tenants.md) | A new rule R36: the sub-resource `/tenants/{tenantId}/projection-assumptions`. §8: the sentence that names it. History row |
| [compliance-role.md](compliance-role.md) | The role reads the projection assumptions and the projections of a record with `advice.read`, and calls no preview. No permission changes. History row |
| [rich-demo-seed.md](rich-demo-seed.md) | R40: two of its records carry a projection, and the record in preparation is of the second Customer. History row |
| [back-office-advice.md](../backoffice/back-office-advice.md) | "Routes": the form and the page of a version. A new section "Projection assumptions". New rows BO-A17 to BO-A19. "Still open": the group has a spec. History row |
| [adviser-portal-advice-records.md](../adviser-portal/adviser-portal-advice-records.md) | "Calls": the preview and the read of the assumptions. "The page of a record": the block. "The form of a record": the section. New rows AR29 to AR31; AR24 names the words of R43. "Still open": the projection has a spec. History row |
| [adviser-portal-advice.md](../adviser-portal/adviser-portal-advice.md) | "Still open": a projection is on an advice record, and none is shown beside the goals |
| [customer-portal-advice.md](../customer-portal/customer-portal-advice.md) | "The page of an advice record": the block. A new row C126. "Still open": the projection has a spec. History row |
| [bff-adviser-portal.md](bff-adviser-portal.md), [bff-customer-portal.md](bff-customer-portal.md) | The route tables: the preview and the reads of the assumptions for the Adviser Portal, under prefixes that exist. None for the Customer Portal |
| [api-design.md](../api-design.md) | §6: the Tenants row and the Customers row. §7.3: the sub-resource. §7.4: the preview and `projections`. Change log |
| [domain-model.md](../domain-model.md) | A new §8.47 for the projection assumptions and the goal projection. §8.45: the child of an advice record. Change log |
| [database-design.md](../database-design.md) | §9: the script. §11.44: the four tables. Change log |
| [glossary.md](../glossary.md) | The two terms. "Goal (of a Customer)": a projection is of a goal. "Advice record": a given record keeps its projections. "Advice document": the part |
| [function-plan.md](../function-plan.md) §7 | The row "Advice documents / SoA": the item AD9. History row. With the code: §3, what is built |
| [future-plans.md](../future-plans.md) §14 | AD9 has a spec and its state |
| `laws/INDEX.md` (not in the repository) | Changed with this spec, on 2026-12-23: Schedule 7A and regulation 71AA read again, the two pages of Sorted and the page of Work and Income read for it, standard 3 of the Code read again |
| [features/README.md](README.md), [README.md](../README.md), [index.md](../index.md) | Status: AD9 accepted and landed. "Current work" of the README names this spec as the last that landed |

---

## 14. History

| Date | Change |
| --- | --- |
| 2026-12-23 | Written, for review. Twenty-six points wait for confirmation |
| 2026-12-23 | Accepted. The twenty-six points of §11 confirmed as recommended; the docs of §13 changed. R27, R35, R40, §5, §6 and §7 changed by the check against the code: "Found at acceptance" added to §11 |
| 2026-12-23 | Landed. "Found while building" added to §11. §10 says what is tested and §12 where; the test plan and the suggested commits they held are gone. R32, R35, R39 and R40 name what the build settled: the order of the accounts, "1 year", the words for the firm, and a seeded projection that is left out |
| 2026-12-24 | [advice-review.md](advice-review.md): R44, §2 "Out" and "Still open": a new version of the assumptions is no advice review reason. No rule changed. Accepted, not landed |
| 2026-12-24 | [advice-review.md](advice-review.md): landed. No rule changed |
