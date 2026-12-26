---
title: Customer Portal
status: accepted
language: en
created: 2026-11-02
updated: 2026-12-27
related:
  - ../README.md
  - ../function-plan.md
  - ../features/bff-customer-portal.md
  - customer-portal.md
  - customer-portal-advisory-fees.md
  - customer-portal-look.md
  - customer-portal-performance.md
  - customer-portal-due-diligence.md
  - customer-portal-fund-units.md
  - ../roadmaps/adviser-portal-interface-roadmap.md
  - ../roadmaps/kyc-roadmap.md
---

# Customer Portal

UI and OIDC-client contract for the Customer Portal. Backend handlers stay in [features/](../features/README.md).

This folder owns the Customer Portal SPA only. Session edge is the BFF Feature Spec. Adviser Portal lives in [../adviser-portal/](../adviser-portal/). Back Office lives in [../backoffice/](../backoffice/).

| Doc | Owns |
| --- | --- |
| [customer-portal.md](customer-portal.md) | Aspire SPA resource, routes, page slices (accepted). OIDC client is held by the BFF |
| [customer-portal-advisory-fees.md](customer-portal-advisory-fees.md) | Advisory fees on the account page (accepted and landed 2026-12-02). The fee a Customer owes among the cash figures, a section with the rates now and later, the fee so far and the charges, the activity row of a fee, and the fee an account closure took: the rows C61 to C67. Read only. Consumes [advisory-fee-accrual](../features/advisory-fee-accrual.md), [advisory-fee-collection](../features/advisory-fee-collection.md) and [advisory-fee-at-closure](../features/advisory-fee-at-closure.md); no server change and no BFF prefix. Step 4 of [advisory-fee-roadmap.md](../roadmaps/advisory-fee-roadmap.md) §8 (AF4) |
| [customer-portal-look.md](customer-portal-look.md) | The look of the portal (accepted and landed 2026-12-05, in three cuts). Direction B of the design review of 2026-12-03: the theme tokens of a light and a dark set, a serif face for headings, the measures of the shared components, the tone of every status and one format for an amount; the Dashboard redrawn around a net worth card with its two parts, held on platform and held elsewhere, and a value in the reporting currency in each table; a pass over the other pages, and a Cash balance column on the accounts list. It owns the rows C68 to C87, to which customer-portal.md points, and changed C2, C4, C13 to C16, C22 to C24, C32, C33, C39, C45, C46, C55 and C56 in place. No server change and no BFF prefix. Item UI9 of [adviser-portal-interface-roadmap.md](../roadmaps/adviser-portal-interface-roadmap.md) |
| [customer-portal-performance.md](customer-portal-performance.md) | Performance pages (accepted 2026-12-06, landed 2026-12-06). On the page of an account held on the platform, the section "Value and return": a choice of four periods, the chart of the account from the performance read, and a card "Your return" with the time-weighted and the money-weighted return, after and before advisory fees, and the amounts they come from. On the Dashboard, the card "Held on platform over time" with the same choice, opened on "Since the first day", and "Your return" for the accounts held on the platform together. The money in and out of a day in the text of the day and in the figures table; the chart keeps its form. What a period with no return shows; one sentence under the chart of an account held elsewhere. It owns the rows C89 to C98, to which customer-portal.md points, and changed C45, C47, C59 and C78 in place. Read only. Consumes [account-performance](../features/account-performance.md) and [customer-performance](../features/customer-performance.md); no server change and no BFF prefix. Step 4 of [performance-roadmap.md](../roadmaps/performance-roadmap.md) §9 (PF4) |
| [customer-portal-due-diligence.md](customer-portal-due-diligence.md) | Due diligence on the Profile page (`accepted` 2026-12-14, landed 2026-12-14). A section "Your details": the status in two words, "Approved" or "In progress", with one sentence; the legal name, the date of birth and the address the firm holds; what the adviser still needs, from what is missing and what is not verified; and the identity documents the firm has recorded, each by its type and its day. On the Dashboard of a Customer with no account, one line that points there while the status is not approved. No rating, level, note, number of a document, copy or restriction, and no word that a record was declined. It owns the rows C101 to C107, to which customer-portal.md points. Read only. Consumes [due-diligence-records](../features/due-diligence-records.md), [due-diligence-evidence](../features/due-diligence-evidence.md) and [due-diligence-decision](../features/due-diligence-decision.md); no server change and no BFF prefix. Every point as recommended. Step 4 of [kyc-roadmap.md](../roadmaps/kyc-roadmap.md) §9 (KY4), with [the Adviser Portal part](../adviser-portal/adviser-portal-due-diligence.md) |
| [customer-portal-advice.md](customer-portal-advice.md) | Advice (accepted and landed 2026-12-23). The third of the four portal specs of item AD6 of the advice roadmap. A nav item Advice with one read-only page of three sections, "What you told us", "Your risk profile" and "Advice you were given", and the pages of one assessment, of one advice record as it was given and of one version of the fact find. On the page of an account, one line that names the portfolio and the advice it follows, while it follows one. No server change of its own. C108–C124. Its nine points were confirmed, point 9 as decided on 2026-12-23 |
| [customer-portal-disclosure.md](customer-portal-disclosure.md) | Disclosure (accepted and landed 2026-12-24). The third of the three portal specs for the pages of item AD7 of the advice roadmap. A fourth section of the page Advice, "What the firm told you about itself", with a row for each time the Customer was given disclosure, and a page of one line with the firm's texts as they were given, the advisory fee rates of that day, what the firm stated about the adviser and the acknowledgement. Read only, and no state is shown. No server change. C127–C139. Built after the Adviser Portal spec. Its eight points were confirmed as recommended |
| [customer-portal-fund-units.md](customer-portal-fund-units.md) | Units of a managed fund (`accepted`, 2026-12-27; landed 2026-12-27). The fourth of the five portal specs of item MF6 of the managed fund roadmap. On the page of an account held on the platform: the name of the fund and its last published unit price on a holding of units, a section with the Customer's applications and redemptions, and the activity rows of an issue and a redemption of units with the Unit Confirmation. Read only. One server change: the prefixes `/dealing-funds` and `/dealing-instructions` on the BFF, for `GET`. C140–C152. Its seven points were confirmed as recommended |
| [../features/bff-customer-portal.md](../features/bff-customer-portal.md) | Session edge (accepted). Not a page spec |

[customer-portal.md](customer-portal.md) is **accepted**. Implementation follows this file and the BFF Feature Spec. [customer-portal-advisory-fees.md](customer-portal-advisory-fees.md) is **accepted**: it owns the rows C61 to C67, to which customer-portal.md points. [customer-portal-look.md](customer-portal-look.md) is **accepted**: it owns the rows C68 to C87, to which customer-portal.md points. [customer-portal-performance.md](customer-portal-performance.md) is **accepted**: it owns the rows C89 to C98, to which customer-portal.md points. [customer-portal-due-diligence.md](customer-portal-due-diligence.md) is **accepted** and landed 2026-12-14: it owns the rows C101 to C107, to which customer-portal.md points.

Frontend conventions currently live with the Adviser Portal ([../adviser-portal/frontend-conventions.md](../adviser-portal/frontend-conventions.md)). Customer Portal reuses the same stack (ADR 0003) and BFF session shape (ADR 0016). Its look is [customer-portal-look.md](customer-portal-look.md): the style rules of the Adviser Portal's conventions and its visual language are not this portal's.
