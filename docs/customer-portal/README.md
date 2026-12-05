---
title: Customer Portal
status: accepted
language: en
created: 2026-11-02
updated: 2026-12-06
related:
  - ../README.md
  - ../function-plan.md
  - ../features/bff-customer-portal.md
  - customer-portal.md
  - customer-portal-advisory-fees.md
  - customer-portal-look.md
  - customer-portal-performance.md
  - ../roadmaps/adviser-portal-interface-roadmap.md
---

# Customer Portal

UI and OIDC-client contract for the Customer Portal. Backend handlers stay in [features/](../features/README.md).

This folder owns the Customer Portal SPA only. Session edge is the BFF Feature Spec. Adviser Portal lives in [../adviser-portal/](../adviser-portal/). Back Office lives in [../backoffice/](../backoffice/).

| Doc | Owns |
| --- | --- |
| [customer-portal.md](customer-portal.md) | Aspire SPA resource, routes, page slices (accepted). OIDC client is held by the BFF |
| [customer-portal-advisory-fees.md](customer-portal-advisory-fees.md) | Advisory fees on the account page (accepted and landed 2026-12-02). The fee a Customer owes among the cash figures, a section with the rates now and later, the fee so far and the charges, the activity row of a fee, and the fee an account closure took: the rows C61 to C67. Read only. Consumes [advisory-fee-accrual](../features/advisory-fee-accrual.md), [advisory-fee-collection](../features/advisory-fee-collection.md) and [advisory-fee-at-closure](../features/advisory-fee-at-closure.md); no server change and no BFF prefix. Step 4 of [advisory-fee-roadmap.md](../roadmaps/advisory-fee-roadmap.md) §8 (AF4) |
| [customer-portal-look.md](customer-portal-look.md) | The look of the portal (accepted and landed 2026-12-05, in three cuts). Direction B of the design review of 2026-12-03: the theme tokens of a light and a dark set, a serif face for headings, the measures of the shared components, the tone of every status and one format for an amount; the Dashboard redrawn around a net worth card with its two parts, held on platform and held elsewhere, and a value in the reporting currency in each table; a pass over the other pages, and a Cash balance column on the accounts list. It owns the rows C68 to C87, to which customer-portal.md points, and changed C2, C4, C13 to C16, C22 to C24, C32, C33, C39, C45, C46, C55 and C56 in place. No server change and no BFF prefix. Item UI9 of [adviser-portal-interface-roadmap.md](../roadmaps/adviser-portal-interface-roadmap.md) |
| [customer-portal-performance.md](customer-portal-performance.md) | Performance pages (`review`, 2026-12-06). On the page of an account held on the platform, the section "Value and return": a choice of four periods, the chart of the account from the performance read, and a card "Your return" with the time-weighted and the money-weighted return, after and before advisory fees, and the amounts they come from. On the Dashboard, the card "Held on platform over time" with the same choice, opened on "Since the first day", and "Your return" for the accounts held on the platform together. The money in and out of a day in the text of the day and in the figures table; the chart keeps its form. What a period with no return shows; one sentence under the chart of an account held elsewhere. It would own the rows C89 to C98 and change C45, C47, C59 and C78 in place. Read only. Consumes [account-performance](../features/account-performance.md) and [customer-performance](../features/customer-performance.md); no server change and no BFF prefix. Not a build contract until it is accepted. Step 4 of [performance-roadmap.md](../roadmaps/performance-roadmap.md) §9 (PF4) |
| [../features/bff-customer-portal.md](../features/bff-customer-portal.md) | Session edge (accepted). Not a page spec |

[customer-portal.md](customer-portal.md) is **accepted**. Implementation follows this file and the BFF Feature Spec. [customer-portal-advisory-fees.md](customer-portal-advisory-fees.md) is **accepted**: it owns the rows C61 to C67, to which customer-portal.md points. [customer-portal-look.md](customer-portal-look.md) is **accepted**: it owns the rows C68 to C87, to which customer-portal.md points. [customer-portal-performance.md](customer-portal-performance.md) is in **review**: its rows C89 to C98 are not in customer-portal.md, and nothing is built from it.

Frontend conventions currently live with the Adviser Portal ([../adviser-portal/frontend-conventions.md](../adviser-portal/frontend-conventions.md)). Customer Portal reuses the same stack (ADR 0003) and BFF session shape (ADR 0016). Its look is [customer-portal-look.md](customer-portal-look.md): the style rules of the Adviser Portal's conventions and its visual language are not this portal's.
