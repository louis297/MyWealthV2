---
title: Customer Portal
status: accepted
language: en
created: 2026-11-02
updated: 2026-12-02
related:
  - ../README.md
  - ../function-plan.md
  - ../features/bff-customer-portal.md
  - customer-portal.md
  - customer-portal-advisory-fees.md
---

# Customer Portal

UI and OIDC-client contract for the Customer Portal. Backend handlers stay in [features/](../features/README.md).

This folder owns the Customer Portal SPA only. Session edge is the BFF Feature Spec. Adviser Portal lives in [../adviser-portal/](../adviser-portal/). Back Office lives in [../backoffice/](../backoffice/).

| Doc | Owns |
| --- | --- |
| [customer-portal.md](customer-portal.md) | Aspire SPA resource, routes, page slices (accepted). OIDC client is held by the BFF |
| [customer-portal-advisory-fees.md](customer-portal-advisory-fees.md) | Advisory fees on the account page (`review`, 2026-12-02; not a build contract). The fee a Customer owes among the cash figures, a section with the rates now and later, the fee so far and the charges, the activity row of a fee, and the fee an account closure took: the rows C61 to C67. Read only. Consumes [advisory-fee-accrual](../features/advisory-fee-accrual.md), [advisory-fee-collection](../features/advisory-fee-collection.md) and [advisory-fee-at-closure](../features/advisory-fee-at-closure.md); no server change and no BFF prefix. Step 4 of [advisory-fee-roadmap.md](../roadmaps/advisory-fee-roadmap.md) §8 (AF4) |
| [../features/bff-customer-portal.md](../features/bff-customer-portal.md) | Session edge (accepted). Not a page spec |

[customer-portal.md](customer-portal.md) is **accepted**. Implementation follows this file and the BFF Feature Spec. [customer-portal-advisory-fees.md](customer-portal-advisory-fees.md) is in `review`: its rows are not in customer-portal.md, and they are not built, until it is accepted.

Frontend conventions currently live with the Adviser Portal ([../adviser-portal/frontend-conventions.md](../adviser-portal/frontend-conventions.md)). Customer Portal reuses the same stack (ADR 0003) and BFF session shape (ADR 0016).
