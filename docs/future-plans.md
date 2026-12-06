---
title: Future plans
status: note
language: en
created: 2026-11-10
updated: 2026-12-06
related:
  - README.md
  - function-plan.md
  - features/README.md
  - roadmaps/valuation-roadmap.md
  - roadmaps/advisory-fee-roadmap.md
  - roadmaps/performance-roadmap.md
  - roadmaps/fif-roadmap.md
  - roadmaps/custodial-roadmap.md
  - roadmaps/ledger-replay-roadmap.md
  - roadmaps/transaction-create-routes-roadmap.md
  - features/trade-fees.md
  - features/interest-run.md
  - features/dividends.md
  - features/external-income.md
  - features/advisory-fee-collection.md
  - features/portfolios.md
  - features/rebalances.md
  - features/fx-conversions.md
  - features/cross-currency-trades.md
  - features/transaction-create-routes.md
  - features/demo-tenant-seed.md
  - features/rich-demo-seed.md
  - features/rich-seed-outside-development.md
  - adr/0011-ledger-cash-holdings-reversal.md
  - adr/0016-bff-for-first-party-portals.md
  - adr/0020-account-custody-mode.md
  - deployment.md
  - api-design.md
---

# Future plans

A reminder list of large directions the product may take. This file is not a build contract and not a backlog. Only §1 gives an order, and that order is for discussion, not implementation. Do not implement, create tables, or create routes from anything here. Each item needs its own discussion and Feature Spec before any work starts.

Names used here are working descriptions. They are not glossary terms until a spec adopts them.

A direction that has landed keeps its section number, because other docs cite it, and shrinks to a pointer to where it lives now. How it got there is in its roadmap, its Feature Specs and git. Every spec and its status is in [features/README.md](features/README.md).

---

## 1. Business domain roadmap

Decided in discussion (2026-11-15): pause new technical infrastructure and move to the business side of the wealth platform. MyWealthV2 stays a learning project. The goal is finance domain knowledge for a developer, shown by reports that follow real rules, not a release.

Scope of the direction:

- **Jurisdiction:** New Zealand. Rule sources are IRD guidance, the FMA and the GIPS standards. Each tax rule is checked against the primary source when its spec is written. This note does not settle any rate or threshold.
- **Focus:** algorithmic topics first, where published worked examples can become tests. Content-type reports (what a client statement must contain, adviser conduct duties) come later.
- **Not the main line:** a general ledger. A one-off exercise that maps existing postings to debit and credit entries and a trial balance may check that the ledger is consistent. It does not add a GL module.

Fees are split into two topics at different points of the order:

- **Transaction fee** (trade fee in the spec): an extra cash leg on a Transaction (brokerage on a trade, FX spread, transfer fee). It only depends on posting.
- **Advisory fee:** computed over a period from account value, then posted as its own Transaction. It depends on historical valuation.

Order. Each step depends only on earlier steps. **All six steps have landed** (the last on 2026-12-06). No seventh step is decided.

| Step | Topic | Where it lives | Landed |
| --- | --- | --- | --- |
| 1 | Transaction fee leg | [features/trade-fees.md](features/trade-fees.md) | 2026-11-15 |
| 2 | Income events: interest, dividends, their tax | [features/interest-run.md](features/interest-run.md) and [features/dividends.md](features/dividends.md) for Custodial accounts; [features/external-income.md](features/external-income.md) for External accounts | 2026-11-27 |
| 3 | Historical valuation | [valuation-roadmap.md](roadmaps/valuation-roadmap.md) | 2026-11-26 |
| 4 | Advisory fee (AF1–AF4) | [advisory-fee-roadmap.md](roadmaps/advisory-fee-roadmap.md) | 2026-12-02 |
| 5 | Performance report (PF1–PF4) | [performance-roadmap.md](roadmaps/performance-roadmap.md) | 2026-12-06 |
| 6 | FIF tax report (TR1–TR6) | [fif-roadmap.md](roadmaps/fif-roadmap.md) | 2026-11-29 |

Working method: work each topic out by hand in a spreadsheet with a real or synthetic data set before its spec is written. The worked numbers become the tests.

Still open from these steps:

- **Brokerage under the CV method** (step 6). Transaction fees are part of the cost for the $50,000 threshold (read 2026-11-27); how the comparative value method treats them is still to be read from the Act ([fif-roadmap.md](roadmaps/fif-roadmap.md) Q10).
- **GST on advisory fees** (step 4). Not in AF2 ([features/advisory-fee-collection.md](features/advisory-fee-collection.md) R7, §11 point 13): whether a fee is a taxable supply differs by firm, so it is an item of its own with a Tenant setting (the taxable share of the fee, effective-dated), a GST amount on a charge and its Transaction, and the taxable supply information a Customer is owed.
- **Whether individuals can deduct advisory fees** (steps 4, 6). Not part of FIF income under either method, so it stays with step 4 ([fif-roadmap.md](roadmaps/fif-roadmap.md) §7).
- **A fee sweep** that moves the firm's collected fees out of the trust account. Today they stay there as a known difference ([advisory-fee-roadmap.md](roadmaps/advisory-fee-roadmap.md) D9, §6).
- **Other standalone fees**, such as a platform administration fee deducted from Customer cash (§8).

---

## 2. Automatic rebalance

Rebalance assigned accounts without a person asking for it.

Today ([features/rebalances.md](features/rebalances.md)): a rebalance is a stored proposal that an Adviser or TenantAdmin confirms; the platform then places orders. A proposal is made on assign, on a person's request, on a weight change and on a bulk request. Scheduled and drift-triggered rebalance are out of scope there.

Questions to settle when this opens:

- Trigger: a schedule (for example monthly), drift beyond a threshold, new cash above the residual, or a mix.
- Whether an automatic proposal still waits for a person to confirm it.
- Who configures it: per portfolio, per assignment, or per tenant.
- Guard rails: minimum interval between runs, what happens when prices or FX rates are missing, how failures are reported to the Adviser.
- Whether the Customer is told before or after a run.

---

## 3. FX conversion trades

Landed: [features/fx-conversions.md](features/fx-conversions.md). A conversion is one `FxConversion` Transaction across two Accounts of different currencies of the same Customer, at `POST /transactions/fx`.

Still a `draft`: [features/cross-currency-trades.md](features/cross-currency-trades.md), the rules for a security trade whose quote currency differs from its Account's currency. It must be reworked before review: since it was written, an External account takes the caller's rate on a `Buy` or `Sell` ([features/external-caller-numbers.md](features/external-caller-numbers.md)), and on a Custodial account a buy order across currencies is refused ([custodial-roadmap.md](roadmaps/custodial-roadmap.md) D20).

---

## 4. Type-specific transaction create routes

Landed 2026-12-06: [features/transaction-create-routes.md](features/transaction-create-routes.md), planned in [transaction-create-routes-roadmap.md](roadmaps/transaction-create-routes-roadmap.md). Every type a person enters has its own `POST /transactions/{action}` route, and a `POST` to `/transactions` answers 405. A new `TransactionType` gets its own route too ([api-design.md](api-design.md) §7.7).

---

## 5. Multi-currency cash in one Account

Hold cash in more than one currency inside one Account, for example keeping a USD dividend in USD inside an NZD brokerage Account.

Today: an Account has one cash currency (ADR 0011 §6, posting R8). Cash changes currency through a conversion between two Accounts ([features/fx-conversions.md](features/fx-conversions.md)), through the caller's rate on a `Buy`, `Sell` or `Dividend` on an External account, and through the reference rate on a sell fill and a dividend on a Custodial account. A buy order across currencies on a Custodial account is refused ([custodial-roadmap.md](roadmaps/custodial-roadmap.md) D13, D20).

Considered and not chosen (2026-11-10): a portfolio as a group of hidden per-currency sub-accounts. It would need an Account group, automatic opening of sub-accounts, a multi-Account rebalance with FX legs, and a decision on every list, report and net worth view about hidden Accounts. If multi-currency cash is wanted, change the Account model directly (cash legs carry their own currency, balance per `(Account, Currency)`), starting with an amendment to ADR 0011.

Questions to settle when this opens:

- What `Account.Currency` means once cash can be in several currencies (base or reporting currency).
- Close rule, net worth breakdown and Opening per currency.
- Whether the conversions of a sell fill and a dividend are replaced by holding the foreign cash.
- Whether a buy order across currencies is then allowed (custodial-roadmap D20).

---

## 6. Demo data for visitors

Let visitors of the public showcase try the portals without an invitation.

What exists ([deployment.md](deployment.md) §2):

- [features/demo-tenant-seed.md](features/demo-tenant-seed.md): the operator command `webapi --seed-demo` creates the demo tenant `demo` (reporting `USD`), its instrument catalog and its report grants in any environment. It seeds no people.
- [features/rich-demo-seed.md](features/rich-demo-seed.md): fills the demo tenant with people, a year of history and items in each workflow status, for designing the portals in Development.
- [features/rich-seed-outside-development.md](features/rich-seed-outside-development.md): the operator runs the rich seed on the showcase, for the owner. Every seeded person has one password that is kept secret, and the only way back is a backup taken before the run.

None of these adds a login for visitors, a guard on a shared login or a reset.

Direction chosen in discussion (2026-11-12), not yet a spec: a writable demo tenant with shared Adviser and Customer accounts, reset to a known state every night by a `worker` job. A read-only demo would need a new read-only role and a second authorization model, so it was not chosen.

Questions to settle when this opens:

- Whether the nightly reset reuses the demo seed or the rich seed, and how the shared logins are created (the tenant itself is settled by demo-tenant-seed).
- What the reset does: delete and recreate the demo tenant's rows, or restore a fixed data set, and how it avoids clashing with outbox events still in flight.
- Demo accounts must not change their own password or email, or one visitor locks the others out. This needs a rule that the change-password and profile routes reject demo accounts.
- What else a visitor must not do: invite people (email is a no-op anyway), disable the demo tenant's users, or create data large enough to slow the VPS.
- How the credentials are shown: on the hosted login page, on the portal landing page, or in the repository README.

---

## 7. Adviser mobile app

A native mobile app for Advisers, built with React Native (Expo), next to the Adviser Portal web app.

Today: the Adviser Portal is a browser SPA (ADR 0003) behind `bff-adviser-portal` (ADR 0016). It has no mobile layout acceptance ([adviser-portal/frontend-implementation-notes.md](adviser-portal/frontend-implementation-notes.md) 13.24).

Direction from discussion (2026-11-15), not planned for now:

- Keep the web Adviser Portal. The app adds a second front end; it does not replace the SPA. The portal is desktop-shaped (tables, sidebar, dialogs, portfolio weights, report schedules), so the app starts with a read-heavy subset: Dashboard, Customers, net worth, viewing reports. Admin flows stay on the web.
- Keep it in this repository, for example `src/AdviserMobile/`, with npm workspaces and a shared package for the non-UI TypeScript: the RTK Query `*Api.ts` slices, shared types, `problem.ts`, `roles.ts`, `cron.ts`. The design docs stay the single source of truth, and an API change and its app change land in one change. The same package can end the `components/ui` duplication between the Adviser and Customer portals. Split into its own repository only if a separate team or release owner appears.
- Rough size: `webapi` needs almost no change (it already validates Bearer through JWKS, and ADR 0016 lets non-portal callers reach it directly). `identity` needs a new client. The UI (about 25k lines of `.tsx` on 2026-12-06, up from 7.4k on 2026-11-15) and most component tests are a rewrite, because shadcn, Base UI, Tailwind, lucide-react and React Router are DOM-only. The non-UI TypeScript is reusable (about 1.3k lines when counted on 2026-11-15); only the base query changes.

Sign-in shape (needs a new ADR next to ADR 0016):

- A new **public** OIDC client (working name `adviser-mobile`), authorization code + PKCE, no client secret (RFC 8252).
- Hosted login on `identity` opens in the system browser (ASWebAuthenticationSession / Custom Tabs). The redirect is a custom scheme or a universal link.
- Tokens are kept in the OS secure store (Keychain / Keystore). The app calls `webapi` directly with Bearer and refreshes on 401. There is no BFF for the app.
- Code touched: `OpenIddictSeeder` (it only seeds confidential clients today), `ClientCookieSchemes`, `ClientRoleAllowList`, logout and revocation.

Questions to settle when this opens:

- Whether a responsive web portal or a PWA is enough. A native app is worth it only for push notifications, biometric unlock, offline use or a store listing.
- API compatibility: old app versions stay installed, so breaking `webapi` changes need a support window or versioning.
- Which pages the first release has, and which roles may use the client.
- Report download: today it uses the BFF cookie and a browser `Blob`. The app needs a Bearer download and the system share sheet.
- Local development: a device or emulator reaching `identity` over https.
- Build and release: EAS builds, signing, store review, over-the-air updates, a separate CI path filter, and the domain files for universal links ([deployment.md](deployment.md)).

---

## 8. Platform billing

The platform charges each tenant for using MyWealthV2.

Recorded in discussion (2026-11-15), not planned for now. This is different from the fees in §1. Those are booked in a Customer's ledger. Platform billing is the platform company's own receivable from a tenant: a business-to-business invoice that never touches a Customer ledger. Custodial accounts can be its base, as they are for the advisory fee.

Questions to settle when this opens:

- Pricing model: a subscription, a charge per open Account, basis points on the assets the tenant manages, or a mix.
- Invoices: numbering, GST invoice content, credit notes.
- Where the platform's own books live. This is where double-entry accounting (general ledger, receivables, revenue recognition) is used, which §1 keeps out of the Customer ledger.
- Whether a wrap-style platform administration fee, deducted from Customer cash, is also wanted. That one is a standalone fee in the Customer ledger (§1), not platform billing.

---

## 9. Custody modes

Every Account has a custody mode, `External` (assets held elsewhere, the platform records them) or `Custodial` (assets the platform holds and trades), on the Account and not on the Tenant. Decided in discussion (2026-11-16), recorded in [ADR 0020](adr/0020-account-custody-mode.md) (accepted 2026-11-17).

Landed. The five slices:

| Slice | Content | Spec | Landed |
| --- | --- | --- | --- |
| 1 | The attribute on the Account | [features/account-custody-mode.md](features/account-custody-mode.md) | 2026-11-17 |
| 2 | Custodial accounts can be opened, with all of their rules | [features/custody-modes.md](features/custody-modes.md) | 2026-11-17 |
| 3 | A tenant setting for which custody modes may be opened | [features/tenant-custody-modes.md](features/tenant-custody-modes.md) | 2026-11-18 |
| 4 | External accounts take the caller's numbers | [features/external-caller-numbers.md](features/external-caller-numbers.md) | 2026-11-18 |
| 5 | Read side: the two modes as two groups | [features/custody-mode-grouping.md](features/custody-mode-grouping.md) | 2026-11-19 |

The flows that replace hand entry on a Custodial account, and the simulator of the outside parties, landed through [custodial-roadmap.md](roadmaps/custodial-roadmap.md) (steps 1 to 15 and 17, 2026-11-19 to 2026-11-25). Ledger replay and period close were moved out of that plan, to open when §1 needed a write in the past; §1 did not need one, and they were opened by choice and landed through [ledger-replay-roadmap.md](roadmaps/ledger-replay-roadmap.md) (LR1 to LR7 and its §10.3 steps 1 to 8, 2026-11-29 to 2026-12-01).

Still open:

- An end-to-end run across all outside parties and the scenario library of the simulator ([custodial-roadmap.md](roadmaps/custodial-roadmap.md) step 16, not specified). Order aggregation (O4) and FX through an outside party (O5) are parked.
- History on a Custodial account, and the other server follow-ups of ledger replay, each when something needs it ([ledger-replay-roadmap.md](roadmaps/ledger-replay-roadmap.md) §10.1).
- Whether a valuation-only record for property and loans replaces the `Other`, `Property` and `Credit` account types.
