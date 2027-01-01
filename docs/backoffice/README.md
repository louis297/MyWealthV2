---
title: Back Office
status: accepted
language: en
created: 2026-10-24
updated: 2027-01-02
related:
  - ../README.md
  - ../function-plan.md
  - ../architecture.md
  - ../glossary.md
  - back-office.md
  - back-office-instruments.md
  - back-office-ledger.md
  - back-office-advisory-fees.md
  - back-office-due-diligence.md
  - back-office-advice.md
  - back-office-disclosure.md
  - back-office-managed-funds.md
  - back-office-fund-tax.md
---

# Back Office

Platform-ops UI for SystemAdmin. Independent of the Adviser Portal.

The Adviser Portal (`docs/adviser-portal/`) is a first-party firm UI (React + BFF).  
This folder owns the Back Office host only.

| Doc | Owns |
| --- | --- |
| [back-office.md](back-office.md) | Aspire resource, auth model, routes, page slices (accepted 2026-10-25; instruments routes added 2026-11-09) |
| [back-office-instruments.md](back-office-instruments.md) | Instruments catalog management page contract (accepted 2026-11-09) |
| [back-office-ledger.md](back-office-ledger.md) | Ledger check and repair UI (accepted, landed 2026-11-30). The Ledger check page with the Repair action, the ledger replay records, and the close date on the Tenant page, read only. Consumes [ledger-check](../features/ledger-check.md), [ledger-replay](../features/ledger-replay.md) and [period-close](../features/period-close.md); no server change. Step 2 of [ledger-replay-roadmap.md](../roadmaps/ledger-replay-roadmap.md) §10.3. |
| [back-office-advisory-fees.md](back-office-advisory-fees.md) | Advisory fee runs UI (accepted and landed 2026-12-02). An "Advisory fee runs" section on the tenant configuration page: the currencies the firm has a schedule in, the newest ten runs and a "Run through a date" form. Consumes [advisory-fee-accrual](../features/advisory-fee-accrual.md), [advisory-fee-collection](../features/advisory-fee-collection.md) and [advisory-fee-at-closure](../features/advisory-fee-at-closure.md); no server change. Step 4 of [advisory-fee-roadmap.md](../roadmaps/advisory-fee-roadmap.md) §8 (AF4). |
| [back-office-due-diligence.md](back-office-due-diligence.md) | Due diligence settings UI (accepted and landed 2026-12-18). A page "Due diligence settings" of a Tenant with six groups, each with its own Save: the risk ratings, and the review, screening, identity check, monitoring and record keeping settings. A page "Due diligence providers" with the screening connections and the identity check connections and the state of their last send. Consumes [tenants](../features/tenants.md) R25 to R30 and the due diligence Feature Specs; no server change. What the order of [kyc-roadmap.md](../roadmaps/kyc-roadmap.md) §9.1 still owes the Back Office. |
| [back-office-advice.md](back-office-advice.md) | Advice settings and the risk questionnaire UI (accepted and landed 2026-12-23). The fourth of the four portal specs of item AD6 of the advice roadmap. A page Advice of a Tenant with the group Assignments and the firm's risk questionnaire, a form that writes a new version with a try-out of answers and a step that names the portfolios whose suited profile the version drops, and a page of an earlier version. No server change. Its nine points were confirmed as recommended |
| [back-office-disclosure.md](back-office-disclosure.md) | Disclosure statement and the disclosure setting UI (accepted and landed 2026-12-24). The first of the three portal specs for the pages of item AD7 of the advice roadmap. A group Disclosure on the page Advice of a Tenant, with the firm's disclosure statement in seven sections, read only, its versions and the setting "Give advice only after disclosure"; a form that writes a new version, with a checkbox on each section for a material change and a step that says what the write does; a page of one version. No server change. Its ten points were confirmed as recommended |
| [back-office-managed-funds.md](back-office-managed-funds.md) | Managed funds UI (`accepted`, 2026-12-27; landed 2026-12-27). The fifth of the five portal specs of item MF6 of the managed fund roadmap. On the configuration page of a Tenant the sections Managed funds and Firm bank accounts; a page of one fund with its fund bank accounts and its fund safekeeping accounts; the counts of a valuation run that are about funds; a fund account and the unit registers on the ledger pages; a unit on the Instruments pages. No server change. Its seven points were confirmed as recommended |
| [back-office-fund-tax.md](back-office-fund-tax.md) | Managed funds: pricing errors, tax and limits (`accepted`, 2027-01-02; landed 2027-01-02). The eighth of the nine specs of §9.1 of the managed fund roadmap, the pages that the order still owes; it draws what a SystemAdmin reads of MF7 to MF12, and the role writes nothing of them. The eleven new counts in the table of the valuation runs; a section State on the page of a fund; the Instruments that the income of a fund waits for; the reports of a managed fund that a firm is not granted. No server change. BO-T1–BO-T11. Its seven points were confirmed as recommended |

Backend verbs stay in Feature Specs (`tenants`, `tenant-admins`, report grants, and later ledger slices).  
The Back Office is a client of the existing `webapi` resource API. It does not replace those endpoints.
