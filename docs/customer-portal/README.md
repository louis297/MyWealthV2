---
title: Customer Portal
status: accepted
language: en
created: 2026-11-02
updated: 2026-12-01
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

In `review`, not a build contract (2026-12-01): the chart and the stored day of an account held elsewhere, the row C59 with C47 and C54 changed in place, written in [../adviser-portal/adviser-portal-closed-day-valuations.md](../adviser-portal/adviser-portal-closed-day-valuations.md), "Customer Portal rows (PC3)"; and a closed tax year in the tax year form of the Reports page, the row C60, written in [../adviser-portal/adviser-portal-closed-tax-year.md](../adviser-portal/adviser-portal-closed-tax-year.md), "Customer Portal row (PC4)". Each moves into [customer-portal.md](customer-portal.md) when its spec is accepted.

Frontend conventions currently live with the Adviser Portal ([../adviser-portal/frontend-conventions.md](../adviser-portal/frontend-conventions.md)). Customer Portal reuses the same stack (ADR 0003) and BFF session shape (ADR 0016).
