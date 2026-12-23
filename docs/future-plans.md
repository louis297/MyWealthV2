---
title: Future plans
status: note
language: en
created: 2026-11-10
updated: 2026-12-24
related:
  - README.md
  - function-plan.md
  - features/README.md
  - roadmaps/advisory-fee-roadmap.md
  - roadmaps/fif-roadmap.md
  - roadmaps/custodial-roadmap.md
  - roadmaps/ledger-replay-roadmap.md
  - roadmaps/reports-roadmap.md
  - roadmaps/kyc-roadmap.md
  - roadmaps/advice-roadmap.md
  - roadmaps/performance-roadmap.md
  - features/portfolios.md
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
- **Content-type reports:** what a client statement must contain, adviser conduct duties. The reports are planned in [reports-roadmap.md](roadmaps/reports-roadmap.md) (`note`), and every item of its order has landed (2026-12-11): a period in a report schedule, the Customer statement, the report batch, the trade confirmation, and three reports of the firm, funds under management, fee income and the custodian reconciliation. What is left of this direction: what the Customer statement still lacks for the regulations on a custodian's report, delivery among it (the roadmap's follow-ups F1 to F6, which it takes next); its candidates RP8 to RP12; and adviser conduct duties, which are not part of that plan and are now §14. GST on fees and the fee sweep are items of their own above.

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

## 14. Advice

Record what a firm advises a Customer to do, and why the advice suits the Customer.

Today: an Adviser assigns a model portfolio to a Custodial account, and nothing says why it suits the Customer ([features/portfolios.md](features/portfolios.md)). The due diligence record holds the purpose of the relationship, the source of funds and the activity the firm expects, for the anti-money laundering law. It holds no goal, no risk tolerance and no financial situation, and the KYC roadmap leaves suitability to a direction of its own ([kyc-roadmap.md](roadmaps/kyc-roadmap.md) §7). No advice document existed when this was recorded; the plan below says what is built since.

Recorded in discussion (2026-12-22) as one of three candidates, with §15 and §16, for the next large direction after the KYC roadmap, and the one that was planned. Its plan is [advice-roadmap.md](roadmaps/advice-roadmap.md) (`note`, 2026-12-22): ten items in an order, from the fact find of a Customer to the review of advice, and eight candidates. The answers of its §8 were confirmed on 2026-12-22. Its first item, AD1, the fact find, was accepted and landed on 2026-12-22 ([features/fact-finds.md](features/fact-finds.md)). Its second, AD2, the risk profile, was accepted and landed on 2026-12-22 ([features/risk-profiles.md](features/risk-profiles.md)). Its third, AD3, what a portfolio is for, was accepted and landed on 2026-12-23 ([features/portfolio-purpose.md](features/portfolio-purpose.md)). Its fourth, AD4, the advice record, was accepted and landed on 2026-12-23 ([features/advice-records.md](features/advice-records.md)). Its fifth, AD5, an assignment that follows advice, was accepted and landed on 2026-12-23 ([features/advice-assignments.md](features/advice-assignments.md)). Its sixth, AD6, the pages, has four portal specs, accepted and landed on 2026-12-23: two for the Adviser Portal, one for the Customer Portal and one for the Back Office. Its seventh, AD7, disclosure, was accepted and landed on 2026-12-23 ([features/advice-disclosure.md](features/advice-disclosure.md)). Its eighth, AD8, the advice document, was accepted and landed on 2026-12-23 ([features/advice-document.md](features/advice-document.md)). Its ninth, AD9, the projection of a goal, was accepted and landed on 2026-12-23 ([features/goal-projections.md](features/goal-projections.md)). Its tenth and last, AD10, the review of advice, was accepted on 2026-12-24 and has not landed ([features/advice-review.md](features/advice-review.md)). Every item of the order has a spec; the candidates have none.

The plan owns the items, the questions and the sources. The Financial Markets Conduct Act 2013, which the first version could not read, was read on 2026-12-22; what it adds to the answers is in its §8.1.

This section stays until the direction lands.

---

## 15. A managed fund of the firm

The firm runs a fund of its own: Customers hold units, and the platform works out the unit price.

Today: the platform trades and holds the Instruments of the catalog for a Customer. The price of an Instrument comes from a market data connection; the platform works out no price. A fund that a Customer holds is an Instrument like any other, with a published unit price ([fif-roadmap.md](roadmaps/fif-roadmap.md) §2). The tax of a portfolio investment entity (PIE) is not built; listed PIE dividends are out of [features/dividends.md](features/dividends.md).

Recorded in discussion (2026-12-22) as one of three candidates, with §14 and §16, for the next large direction. §14 was planned first; this one is not chosen. It is the most algorithmic of the three, and it adds a second kind of product. It needs a roadmap of its own.

What it may hold:

- A fund with its own assets on the platform, its units, and a register of who holds how many units.
- Unit pricing: the net asset value of a unit for each valuation day, from the valuation of the fund's assets less what the fund owes and the fees accrued.
- Applications and redemptions at the unit price of a day, with the cash that moves between a Customer's account and the fund.
- A management fee accrued inside the unit price. The advisory fee is charged on a Customer's account and stays as it is.
- The tax of the fund attributed to each investor at the investor's own rate, when the fund is a PIE.
- The reports of a fund: its returns, its fees and its largest holdings.

Rule sources: none read. To read first: the PIE rules of the Income Tax Act 2007 and Inland Revenue's guides for PIEs, and what the Financial Markets Conduct Regulations 2014 ask a managed fund to report.

Questions to settle when this opens:

- Whether a unit is a holding of an Instrument whose price the platform works out, so that the holdings, valuation and reports of a Customer stay as they are, or a new kind of holding.
- Who the fund is in the model: which Account holds its assets, and who owns that Account.
- Who may invest: the Customers of the fund's Tenant only, or others.
- Pricing rules: the cut-off of an application, rounding, and what happens when a price is found wrong after units were bought at it. Ledger replay restates a cost in place (ADR 0022); a unit price that people traded at cannot be restated that way.
- Whether the tax of a PIE is part of the first item, and which kind of PIE the fund is.
- What the direction leaves out of the duties of a licensed manager and a supervisor.

---

## 16. Performance follow-ups

A benchmark beside a return, what each holding added to a return, and risk figures.

Today: the time-weighted and the money-weighted return of a Custodial account and of a Customer, after and before advisory fees, with the Performance Report and the pages ([performance-roadmap.md](roadmaps/performance-roadmap.md), all four items landed 2026-12-06). Its §7 lists what it left out; the rows marked "Later" are this section.

Recorded in discussion (2026-12-22) as one of three candidates, with §14 and §15, for the next direction. §14 was planned first; this one is not chosen. It is the smallest of the three: a few slices, which may be new items of the performance roadmap.

What it may hold:

- A benchmark beside a return: an index, or a blend of indexes, with a price history of its own, and the return above or below it.
- The return of one holding, and contribution: what each holding or currency added to the total. The stored valuation lines hold the value of each holding per day.
- Attribution against a benchmark: how much of the difference comes from the weights and how much from the choice of Instruments.
- Risk figures: volatility, drawdown, a ratio.
- The return of a model portfolio and of the accounts that follow one. This needs a history of portfolio assignments (performance-roadmap §7), which item AD5 of [advice-roadmap.md](roadmaps/advice-roadmap.md) added ([features/advice-assignments.md](features/advice-assignments.md) R16, R19; accepted and landed 2026-12-23); an assignment removed before it landed has a start and no end day.

Rule sources: the GIPS standards for the methods, as in the performance roadmap. The presentation rules and a claim of compliance stay out.

Questions to settle when this opens:

- Where an index lives: an Instrument of a new kind, or a table of its own. Whether the market data connection has the indexes that are wanted; it has no NZX prices today ([known-issues/eodhd-nz-jp-coverage.md](known-issues/eodhd-nz-jp-coverage.md)).
- Whether an index is a price index or a total return index, and how its currency is set against the currency of the account.
- Whether a benchmark belongs to a model portfolio, an account or a Customer.
- Which risk figures, over which period, and from daily or monthly returns.
- Whether attribution waits for a benchmark with weights per day.

---

## Numbers no longer in use

These directions have landed. A citation of one of these sections in another doc now means the place in the last column.

| § | Was | Landed | Where it lives now |
| --- | --- | --- | --- |
| 1 | Business domain roadmap: its six steps, its scope and its working method | 2026-11-15 to 2026-12-06 | [function-plan.md](function-plan.md) §8. What it left open: §10 |
| 3 | FX conversion trades | 2026-11-11 | [features/fx-conversions.md](features/fx-conversions.md). What it left open: §11 |
| 4 | Type-specific transaction create routes | 2026-12-06 | [features/transaction-create-routes.md](features/transaction-create-routes.md) |
| 9 | Custody modes, with the Custodial flows and ledger replay | 2026-11-17 to 2026-12-01 | [function-plan.md](function-plan.md) §5 items 9 to 11. What it left open: §12, §13 |
