---
title: Customer Portal
status: accepted
language: en
created: 2026-11-02
updated: 2026-11-30
related:
  - ../README.md
  - ../function-plan.md
  - ../features/bff-customer-portal.md
  - customer-portal.md
---

# Customer Portal

UI and OIDC-client contract for the Customer Portal. Backend handlers stay in [features/](../features/README.md).

This folder owns the Customer Portal SPA only. Session edge is the BFF Feature Spec. Adviser Portal lives in [../adviser-portal/](../adviser-portal/). Back Office lives in [../backoffice/](../backoffice/).

| Doc | Owns |
| --- | --- |
| [customer-portal.md](customer-portal.md) | Aspire SPA resource, routes, page slices (accepted). OIDC client is held by the BFF |
| [../features/bff-customer-portal.md](../features/bff-customer-portal.md) | Session edge (accepted). Not a page spec |

[customer-portal.md](customer-portal.md) is **accepted**. Implementation follows this file and the BFF Feature Spec.

In `review`, not a build contract (2026-11-30): the day of an activity row that was booked on its outside date, and one line at the interest earned so far, the rows C57 and C58. They are written in [../adviser-portal/adviser-portal-outside-date.md](../adviser-portal/adviser-portal-outside-date.md), "Customer Portal rows (PC2)", and move into [customer-portal.md](customer-portal.md) when that spec is accepted.

Frontend conventions currently live with the Adviser Portal ([../adviser-portal/frontend-conventions.md](../adviser-portal/frontend-conventions.md)). Customer Portal reuses the same stack (ADR 0003) and BFF session shape (ADR 0016).
