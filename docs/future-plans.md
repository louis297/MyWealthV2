---
title: Future plans
status: note
language: en
created: 2026-11-10
updated: 2026-12-11
related:
  - README.md
  - function-plan.md
  - features/README.md
  - roadmaps/advisory-fee-roadmap.md
  - roadmaps/fif-roadmap.md
  - roadmaps/custodial-roadmap.md
  - roadmaps/ledger-replay-roadmap.md
  - roadmaps/reports-roadmap.md
  - features/advisory-fee-collection.md
  - features/rebalances.md
  - features/fx-conversions.md
  - features/cross-currency-trades.md
  - features/external-caller-numbers.md
  - features/demo-tenant-seed.md
  - features/rich-demo-seed.md
  - features/rich-seed-outside-development.md
  - adr/0011-ledger-cash-holdings-reversal.md
  - adr/0016-bff-for-first-party-portals.md
  - deployment.md
---

# Future plans

A reminder list of large directions the product may take. This file is not a build contract and not a backlog. Nothing here gives an order. Do not implement, create tables, or create routes from anything here. Each item needs its own discussion and Feature Spec before any work starts.

Names used here are working descriptions. They are not glossary terms until a spec adopts them.

This list holds only what is not built. A direction that lands leaves this list, and what is built is in [function-plan.md](function-plan.md) §3. Section numbers do not move and are not reused, because other docs cite them; the numbers that are gone are in the table at the end.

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

Recorded in discussion (2026-11-15), not planned for now. This is different from the trade fee and the advisory fee ([function-plan.md](function-plan.md) §8). Those are booked in a Customer's ledger. Platform billing is the platform company's own receivable from a tenant: a business-to-business invoice that never touches a Customer ledger. Custodial accounts can be its base, as they are for the advisory fee.

Questions to settle when this opens:

- Pricing model: a subscription, a charge per open Account, basis points on the assets the tenant manages, or a mix.
- Invoices: numbering, GST invoice content, credit notes.
- Where the platform's own books live. This is where double-entry accounting (general ledger, receivables, revenue recognition) is used, which function-plan §8 keeps out of the Customer ledger.
- Whether a wrap-style platform administration fee, deducted from Customer cash, is also wanted. That one is a standalone fee in the Customer ledger (§10), not platform billing.

---

---

## 10. Fee and tax follow-ups

Left open by the business domain roadmap ([function-plan.md](function-plan.md) §8). All six of its steps have landed and no seventh step is decided.

- **GST on advisory fees.** Not in the advisory fee collection ([features/advisory-fee-collection.md](features/advisory-fee-collection.md) R7, §11 point 13): whether a fee is a taxable supply differs by firm, so it is an item of its own with a Tenant setting (the taxable share of the fee, effective-dated), a GST amount on a charge and its Transaction, and the taxable supply information a Customer is owed.
- **A fee sweep** that moves the firm's collected fees out of the trust account. Today they stay there as a known difference ([advisory-fee-roadmap.md](roadmaps/advisory-fee-roadmap.md) D9, §6).
- **Other standalone fees**, such as a platform administration fee deducted from Customer cash (§8), or a transfer or withdrawal fee.
- **Whether individuals can deduct advisory fees.** Not part of FIF income under either method ([fif-roadmap.md](roadmaps/fif-roadmap.md) §7).
- **Brokerage under the comparative value method.** Transaction fees are part of the cost for the $50,000 threshold (read 2026-11-27); how the comparative value method treats them is still to be read from the Act ([fif-roadmap.md](roadmaps/fif-roadmap.md) Q10).
- **Content-type reports:** what a client statement must contain, adviser conduct duties. The roadmap put algorithmic topics first and left these for later. The reports are now planned in [reports-roadmap.md](roadmaps/reports-roadmap.md) (`note`, 2026-12-08): the Customer statement, the trade confirmation and the reports of the firm. Its first item, a period in a report schedule, landed 2026-12-08: [features/report-schedule-period.md](features/report-schedule-period.md). Adviser conduct duties are not part of that plan and stay here. Its second item, the Customer statement, landed 2026-12-08: [features/customer-statement.md](features/customer-statement.md), the platform's own answer to what a statement holds, set against the regulations on a custodian's report to a client. What it still lacks for them, delivery of a statement among it, is the roadmap's follow-ups F1 to F6. Its third item, one instruction that makes a report for each Customer it is turned on for, landed on 2026-12-09: [features/report-batches.md](features/report-batches.md). Its fourth item, the trade confirmation, a document per fill made by an event for a Customer it is turned on for, landed on 2026-12-09: [features/trade-confirmation.md](features/trade-confirmation.md). No rule about a document per trade was read for it. Its fifth item, the first report of the firm about itself, how its funds under management moved over a period with a read of that movement, is accepted (2026-12-10) and landed 2026-12-10: [features/funds-under-management-report.md](features/funds-under-management-report.md). Its sixth item, the fees of the firm over a period with a read of fee income, was accepted and landed on 2026-12-10: [features/fee-income-report.md](features/fee-income-report.md). It prints the fees taken to date and not what is still in the trust account; GST on fees and the fee sweep stay open. Its seventh item, the Custodian Reconciliation Report, a PDF of one stored custodian reconciliation, is accepted (2026-12-11) and has not landed: [features/custodian-reconciliation-report.md](features/custodian-reconciliation-report.md). With it every item of the roadmap's order has a spec; its candidates RP8 to RP12 and its follow-ups F1 to F6 stay.

---

## 11. Cross-currency security trades

A security trade whose quote currency differs from its Account's currency.

Today: a conversion between two Accounts of one Customer is built ([features/fx-conversions.md](features/fx-conversions.md)). An External account takes the caller's rate on a `Buy` or `Sell` ([features/external-caller-numbers.md](features/external-caller-numbers.md)). On a Custodial account a buy order across currencies is refused ([custodial-roadmap.md](roadmaps/custodial-roadmap.md) D20).

[features/cross-currency-trades.md](features/cross-currency-trades.md) is still a `draft`. It was written before the two rules above and must be reworked before review. §5 asks a related question: whether a buy order across currencies is allowed once an Account can hold cash in several currencies.

---

## 12. Custodial account follow-ups

Left open by the custodial roadmap and the ledger replay roadmap ([function-plan.md](function-plan.md) §5 items 10 and 11).

- The scenario library of the simulator. Step 16 of [custodial-roadmap.md](roadmaps/custodial-roadmap.md), the end-to-end run across all outside parties, was done by hand and accepted on 2026-12-07; no named scenario was built.
- Order aggregation and allocation (O4) and FX through an outside party (O5). Both are parked: nothing depends on them.
- History on a Custodial account, and the other server follow-ups of ledger replay, each when something needs it ([ledger-replay-roadmap.md](roadmaps/ledger-replay-roadmap.md) §10.1).
- Real custody and bank connections behind the ports that the simulator drives today.

---

## 13. Property and loans

`Property` and `Credit` are reserved account types that cannot be opened ([function-plan.md](function-plan.md) §5.1).

Question to settle when this opens: whether a valuation-only record for property and loans replaces the `Other`, `Property` and `Credit` account types.

---

## Numbers no longer in use

These directions have landed. A citation of one of these sections in another doc now means the place in the last column.

| § | Was | Landed | Where it lives now |
| --- | --- | --- | --- |
| 1 | Business domain roadmap: its six steps, its scope and its working method | 2026-11-15 to 2026-12-06 | [function-plan.md](function-plan.md) §8. What it left open: §10 |
| 3 | FX conversion trades | 2026-11-11 | [features/fx-conversions.md](features/fx-conversions.md). What it left open: §11 |
| 4 | Type-specific transaction create routes | 2026-12-06 | [features/transaction-create-routes.md](features/transaction-create-routes.md) |
| 9 | Custody modes, with the Custodial flows and ledger replay | 2026-11-17 to 2026-12-01 | [function-plan.md](function-plan.md) §5 items 9 to 11. What it left open: §12, §13 |
