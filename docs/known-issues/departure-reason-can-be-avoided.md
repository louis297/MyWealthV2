---
title: "Known issue — the departure reason of advice can be avoided"
status: open
language: en
created: 2026-12-24
updated: 2026-12-24
related:
  - ../features/portfolio-purpose.md
  - ../features/advice-records.md
  - ../features/advice-review.md
  - ../features/advice-assignments.md
  - ../features/portfolios.md
  - ../features/risk-profiles.md
  - ../adviser-portal/adviser-portal-advice-records.md
  - ../adviser-portal/adviser-portal-portfolios.md
  - ../roadmaps/advice-roadmap.md
---

# Known issue: the departure reason of advice can be avoided

**Status: open.** Found by a review of the advice work on 2026-12-24. Nothing is built for it. A fix is proposed below and is not decided: one question comes first, and it changes a table and two pages, so it is left for a session of its own.

## Problem

An advice record asks for one thing because of what the platform worked out. When a recommended portfolio names suited profiles and the Customer's risk profile is not among them, the profile match is `NotNamed`, the recommendation is a departure, and the record is not given without a `departureReason` ([advice-records.md](../features/advice-records.md) R22, R23). `Named`, `NotStated` and `NoProfile` ask for no reason.

The suited profiles of a portfolio are stated by a person with `portfolios.manage`. An Adviser holds it, and states the purpose of every portfolio that is not Shared ([portfolio-purpose.md](../features/portfolio-purpose.md) R17 and point 13; [portfolios.md](../features/portfolios.md) PB3, PB9). So the person who gives the advice may be the person who says what the portfolio suits. Such a person gives advice with no reason asked in three ways:

1. They add the Customer's profile to the suited profiles of the portfolio, give the record, and take the profile off again. The match reads `Named` at the give.
2. They take every suited profile off the portfolio. The match reads `NotStated`.
3. They make a portfolio of their own and state no suited profile for it. The match reads `NotStated`.

Nothing is refused, and no page says that it happened. Ways 2 and 3 need no second write, and way 3 needs no change of anything that exists.

## What still holds

- A given record keeps the suited profiles of each portfolio and `purposeStatedAt`, the time of the last write of the purpose, as they were at the give (advice-records R27; portfolio-purpose R29). A later change of the portfolio does not change the record. The read of a record returns both; the page of a record shows the suited profiles and not the time.
- A given record keeps its profile match. The list of the firm's records has a filter for it: "Nothing stated for the portfolio" lists the records of ways 2 and 3 ([adviser-portal-advice-records.md](../adviser-portal/adviser-portal-advice-records.md), "The records of the firm").
- An Adviser cannot change the purpose of a Shared portfolio, which is one that an account outside their Book follows. A TenantAdmin can.
- A change of the suited profiles may raise the advice review reason `SuitedProfilesChanged`, with the names before and after ([advice-review.md](../features/advice-review.md) R16). It is raised only while the firm names that kind, and only for an Active assignment whose advice link reads `Follows`.
- `PortfolioSuitedProfiles.CreatedBy` holds the person who added a name, while the name is on the portfolio. A name that was taken off leaves no row. `Portfolios.LastModifiedBy` holds the last person who wrote the portfolio, for any write.

What is not kept: who stated a purpose, on any read (portfolio-purpose R20 and "Found while writing"), and what the purpose was before a write (portfolio-purpose point 17, no history).

## Why it is accepted now

- The platform is a showcase, and its tenants are demo firms.
- The advice roadmap has the platform mark and not judge (P1), and puts a mark before a stop (P5). The departure reason asks a person to write down why. It was not built to hold against the person who writes it.
- Point 13 of portfolio-purpose chose that the person who builds a model says what it is for, and gave the alternative, a TenantAdmin only, which was not taken.

## How to check

On the VPS, in the folder that holds `compose.yml` and `.env`, list the recommendations of given records that asked for no reason and whose portfolio had its purpose stated in the seven days before the give. It is a list to read by hand, not proof of misuse: a firm that states the purpose of a new model and then advises on it matches too.

```bash
SA=$(grep '^SQL_SA_PASSWORD=' .env | cut -d= -f2-)
docker compose exec sql /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$SA" -C -d MyWealthDbV2 -Q "
SELECT r.PublicId, r.Title, r.GivenAt, r.GivenByName, r.AdviserName,
       JSON_VALUE(m.PortfolioJson, '\$.name') AS Portfolio,
       JSON_VALUE(m.PortfolioJson, '\$.purposeStatedAt') AS PurposeStatedAt,
       m.ProfileMatch
FROM AdviceRecommendations m
JOIN AdviceRecords r ON r.TenantId = m.TenantId AND r.Id = m.AdviceRecordId
WHERE r.GivenAt IS NOT NULL
  AND m.ProfileMatch IN (0, 2)
  AND TRY_CONVERT(datetimeoffset, JSON_VALUE(m.PortfolioJson, '\$.purposeStatedAt')) > DATEADD(day, -7, r.GivenAt)
ORDER BY r.GivenAt DESC"
```

`ProfileMatch` 0 is `Named` and 2 is `NotStated`. A portfolio with no purpose stated at all has no `purposeStatedAt` and is not listed; the filter of the list of the firm's records finds those.

## Proposed fix

Proposed on 2026-12-24, not decided and not a spec. The platform cannot stop the three ways without taking the purpose away from the Adviser, so the fix keeps who stated it.

1. **A portfolio keeps who stated its purpose.** Beside `PurposeStatedAt`: the person, by id and with the name as it was then, returned to the staff as `purposeStatedBy`. A SystemAdmin has no Tenant, so that key cannot be a tenant composite key: the id is empty for one and the name is kept. This takes back "the person is on no read" of portfolio-purpose.
2. **A given record keeps it.** The portfolio that a record keeps gains `purposeStatedBy`. A record then says for good that the purpose was stated by that person at that time, and the advice given by this one at this time, whatever is changed back later. Staff reads only: not the Customer's read and not the advice document. A record given before the fix has none.
3. **Two pages show it.** The page of a portfolio and the page of an advice record, both in the Adviser Portal: "Stated <time> by <name>".

What it changes: two columns on `Portfolios`, by a new script; one field in the kept portfolio; the two pages. The advice review check reads the kept portfolio and needs no change.

**The question that comes first.** Ways 2 and 3 end in `NotStated`, which asks for nothing by design. Should `NotStated` ask for a reason too, or should a firm be able to say that advice names only a portfolio with suited profiles stated? portfolio-purpose left "whether an assignment needs a portfolio with a purpose" open, and no spec has decided it. Without an answer, the fix says who stated a purpose and leaves the match that asks for nothing.

Looked at and not proposed:

- **Only a TenantAdmin states the suited profiles** (the alternative of point 13). An Adviser's own model then stays `NotStated` until a TenantAdmin states its purpose, and `NotStated` asks for nothing. It needs the question above first.
- **A history of purposes** (the alternative of point 17). It would show what the purpose was before a write. The kept record and the person answer way 1 without it.
- **A mark on a record** whose giver stated the purpose while the record was in preparation. In a small firm where Advisers build their own models it is on most records.

When a fix lands, set this issue to `resolved` and move the file to `resolved/`.

## Revisit when

- A real firm gives advice on the platform.
- A spec decides whether advice or an assignment needs a portfolio with a purpose stated.
- A report or a list counts departures, since the count then rests on the suited profiles.
