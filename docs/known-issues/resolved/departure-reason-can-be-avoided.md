---
title: "Known issue — the departure reason of advice can be avoided"
status: resolved
language: en
created: 2026-12-24
updated: 2026-12-25
related:
  - ../../features/portfolio-purpose.md
  - ../../features/advice-records.md
  - ../../features/advice-document.md
  - ../../features/portfolios.md
  - ../../features/risk-profiles.md
  - ../../adviser-portal/adviser-portal-advice-records.md
  - ../../adviser-portal/adviser-portal-portfolios.md
  - ../../customer-portal/customer-portal-advice.md
  - ../../roadmaps/advice-roadmap.md
---

# Known issue: the departure reason of advice can be avoided

**Status: resolved** (2026-12-25). A portfolio for which the firm states no risk profile needs a reason too, and a given record keeps who stated what the portfolio suits. Two ways are left that a reader of the record can see and that the platform does not stop ("What the fix does not close"). Found by a review of the advice work on 2026-12-24.

## Problem (before the fix)

An advice record asks for one thing because of what the platform worked out. When a recommended portfolio names suited profiles and the Customer's risk profile is not among them, the profile match is `NotNamed`, the recommendation is a departure, and the record is not given without a `departureReason` ([advice-records.md](../../features/advice-records.md) R22, R23). `Named`, `NotStated` and `NoProfile` asked for no reason.

The suited profiles of a portfolio are stated by a person with `portfolios.manage`. An Adviser holds it, and states the purpose of every portfolio that is not Shared ([portfolio-purpose.md](../../features/portfolio-purpose.md) R17 and point 13). So the person who gives the advice may be the person who says what the portfolio suits. Such a person could give advice with no reason asked in three ways:

1. They add the Customer's profile to the suited profiles of the portfolio, give the record, and take the profile off again. The match reads `Named` at the give.
2. They take every suited profile off the portfolio. The match reads `NotStated`.
3. They make a portfolio of their own and state no suited profile for it. The match reads `NotStated`.

Nothing was refused, and no page said that it happened. The record kept the suited profiles and the time of the statement, and not the person.

## Fix

One question came first: should `NotStated` ask for a reason too? Decided on 2026-12-25: yes, for every firm. It takes back point 10 of advice-records for `NotStated`.

1. **`NotStated` needs a reason** (advice-records R23). The give refuses a recommendation without one, with the message of a departure, and a record in preparation names it in `missing`. It is still no departure: the firm stated nothing to depart from. The advice document and the Customer Portal give the reason to the Customer, as they do for a departure. This closes ways 2 and 3.
2. **A portfolio keeps who stated its purpose** (portfolio-purpose R20). Beside `purposeStatedAt`, the portfolio item has `purposeStatedBy`, the person by id and with the name as it was then. A SystemAdmin has no Tenant, so for one the id is `null` and the name is kept. Script `0103_portfolio_purpose_stated_by.sql`.
3. **A given record keeps it** (advice-records R27), with the rest of the portfolio as it was. So for way 1 the record says for good that the purpose was stated by this person at this time, and that the advice was given by that person at that time, whatever is changed back later. The Customer does not read it (R40), and the advice document does not print it.
4. **Two pages of the Adviser Portal show it**: the page of a portfolio (P21) and the page of an advice record (AR6), "Stated <time> by <name>".

Looked at and not chosen:

- **Only a TenantAdmin states the suited profiles** (the alternative of point 13 of portfolio-purpose). An Adviser's own model would wait for a TenantAdmin.
- **A setting by which advice names only a portfolio with suited profiles stated.** A reason in writing asks for less and says more.
- **A history of purposes** (the alternative of point 17 of portfolio-purpose). The kept record and the person answer way 1 without it.
- **A mark on a record** whose giver stated the purpose while the record was in preparation. In a small firm where Advisers build their own models it would be on most records.

## What the fix does not close

- **Way 1 is still possible.** The platform asks for no reason, since the firm's statement names the profile at the give. The record now shows who made that statement and when, beside who gave the advice and when. "How to check" lists such records.
- **The Customer's assessment can be withdrawn.** An Adviser may withdraw it ([risk-profiles.md](../../features/risk-profiles.md) R26), and with no other assessment the match reads `NoProfile`, which asks for nothing. The withdrawal keeps the person, the time and a required note, and the record says that the Customer had no risk profile. Found while this fix was planned, and not changed: whether advice needs a risk profile is a question of its own, and advice-records leaves it open by its point 11.
- **A record that was given before the fix stays as it is** (advice-records R31). One with `NotStated` has no reason, and none names the person.
- **The platform does not read the reason.** It asks for a text, and a person of the firm judges it.

## How to check

On the VPS, in the folder that holds `compose.yml` and `.env`, list the recommendations of given records that rest on `Named` and whose purpose was stated by the person who gave the advice, in the seven days before the give. It is a list to read by hand, not proof of misuse: an Adviser who states the purpose of a new model and then advises on it is on it too.

```bash
SA=$(grep '^SQL_SA_PASSWORD=' .env | cut -d= -f2-)
docker compose exec sql /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$SA" -C -d MyWealthDbV2 -Q "
SELECT r.PublicId, r.Title, r.GivenAt, r.GivenByName,
       JSON_VALUE(m.PortfolioJson, '\$.name') AS Portfolio,
       JSON_VALUE(m.PortfolioJson, '\$.purposeStatedAt') AS PurposeStatedAt
FROM AdviceRecommendations m
JOIN AdviceRecords r ON r.TenantId = m.TenantId AND r.Id = m.AdviceRecordId
JOIN Users u ON u.TenantId = r.TenantId AND u.Id = r.GivenByUserId
WHERE r.GivenAt IS NOT NULL
  AND m.ProfileMatch = 0
  AND TRY_CONVERT(uniqueidentifier, JSON_VALUE(m.PortfolioJson, '\$.purposeStatedBy.id')) = u.PublicId
  AND TRY_CONVERT(datetimeoffset, JSON_VALUE(m.PortfolioJson, '\$.purposeStatedAt')) > DATEADD(day, -7, r.GivenAt)
ORDER BY r.GivenAt DESC"
```

`ProfileMatch` 0 is `Named`. A record that was given before the fix names no person and is not listed. The records with "No risk profile" are a filter of the list of the firm's records ([adviser-portal-advice-records.md](../../adviser-portal/adviser-portal-advice-records.md)).

The tests are `AdviceRecordGapsTests`, `PortfolioPurposeTests` and `AdviceDocumentContentTests` (unit), `PortfolioPurposeSchemaTests` (integration), `GiveAdviceRecordTests`, `AdviceRecordMomentTests`, `GetMyAdviceRecordsTests`, `SetPortfolioPurposeTests` and `CreatePortfolioTests` (functional), and the vitest files of the pages in both portals.
