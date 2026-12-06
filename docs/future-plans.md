---
title: Future plans
status: note
language: en
created: 2026-11-10
updated: 2026-12-06
related:
  - README.md
  - function-plan.md
  - features/posting.md
  - features/buy-sell.md
  - features/leg-accounts.md
  - features/instrument-prices.md
  - features/trade-fees.md
  - features/portfolios.md
  - features/fx-rates.md
  - features/internal-transfers.md
  - api-design.md
  - features/fx-conversions.md
  - deployment.md
  - features/tenants.md
  - adr/0016-bff-for-first-party-portals.md
  - features/identity-auth.md
  - adviser-portal/adviser-portal.md
  - features/account-custody-mode.md
  - features/custody-modes.md
  - adr/0020-account-custody-mode.md
  - features/tenant-custody-modes.md
  - features/external-caller-numbers.md
  - features/custody-mode-grouping.md
  - roadmaps/custodial-roadmap.md
  - features/dividends.md
  - roadmaps/valuation-roadmap.md
  - features/external-income.md
  - roadmaps/fif-roadmap.md
  - roadmaps/ledger-replay-roadmap.md
  - features/ledger-check.md
  - features/ledger-replay.md
  - features/backdated-entries.md
  - features/reverse-in-any-order.md
  - features/cost-on-a-past-day.md
  - features/period-close.md
  - features/outside-date-booking.md
  - features/closed-day-valuations.md
  - features/closed-tax-year.md
  - features/tenant-admin-ledger-reads.md
  - features/closed-day-market-data.md
  - features/broken-trade-retry.md
  - features/instrument-tax-attributes.md
  - features/tax-year-events.md
  - features/tax-cost-threshold.md
  - features/fif-income.md
  - features/fif-report.md
  - features/income-summary.md
  - roadmaps/advisory-fee-roadmap.md
  - features/advisory-fee-accrual.md
  - features/advisory-fee-collection.md
  - features/advisory-fee-at-closure.md
  - adviser-portal/adviser-portal-advisory-fees.md
  - customer-portal/customer-portal-advisory-fees.md
  - backoffice/back-office-advisory-fees.md
  - roadmaps/performance-roadmap.md
  - roadmaps/transaction-create-routes-roadmap.md
  - features/account-performance.md
  - features/customer-performance.md
  - features/performance-report.md
  - features/transaction-create-routes.md
---

# Future plans

A reminder list of large directions the product may take. This file is not a build contract and not a backlog. Only §1 and §9 give an order, and that order is for discussion, not implementation. Do not implement, create tables, or create routes from anything here. Each item needs its own discussion and Feature Spec before any work starts.

Names used here are working descriptions. They are not glossary terms until a spec adopts them.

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

Order. Each step depends only on earlier steps:

| Step | Topic | Why here | Depends on |
| --- | --- | --- | --- |
| 1 | Transaction fee leg ([features/trade-fees.md](features/trade-fees.md), `accepted`) | Changes the posting leg shape. Income events add similar deduction legs, so the shape is settled first. Closes the fee work deferred in buy-sell, fx-conversions, internal-transfers and leg-accounts. | posting, buy-sell |
| 2 | Income events | Dividend and interest, with imputation credit, RWT and foreign withholding tax. Every tax report needs them. Foreign-currency dividends need an answer from §5 or automatic FX. The `Tax` cash leg with its tax detail and the Customer tax profile exist since [features/interest-run.md](features/interest-run.md) (accepted 2026-11-22), which posts interest on Custodial accounts; dividends reuse them. Income on External accounts is [features/external-income.md](features/external-income.md) (accepted and landed 2026-11-27): a hand-entered `Dividend` with its tax and the tax on a hand-entered `Interest`. It answers the foreign-currency question for External accounts with the caller's FX rate, without §5. Step 2 is complete | Step 1 Dividends on Custodial accounts: [features/dividends.md](features/dividends.md) (accepted 2026-11-24). |
| 3 | Historical valuation | Prices and FX rates as of a date, and holding snapshots. Every period report needs them. Closes the open daily snapshots in [function-plan.md](function-plan.md) §5.4. Several features, not one: planned in [valuation-roadmap.md](roadmaps/valuation-roadmap.md) (`note`, 2026-11-25), all landed (2026-11-26). | instrument-prices, fx-rates |
| 4 | Advisory fee | Tiered or blended rates, daily accrual, pro rata for part periods, billing in advance or in arrears, and what happens when cash is short. Several features, not one: planned in [advisory-fee-roadmap.md](roadmaps/advisory-fee-roadmap.md) (`note`, 2026-12-01), four items. Its decisions were confirmed on 2026-12-01: one schedule per Tenant and currency with marginal bands, a daily accrual from the stored valuations of Custodial accounts, billing in arrears, an unpaid fee when cash is short that lowers available cash for every write, and the fees left in the trust account as a known difference until a later fee sweep. Its first item, AF1, is accepted and landed (2026-12-01): [features/advisory-fee-accrual.md](features/advisory-fee-accrual.md), the schedule and the daily accrual, stored and never changed, with no posting. Its second item, AF2, is accepted and landed (2026-12-02): [features/advisory-fee-collection.md](features/advisory-fee-collection.md), a charge per Account and calendar month, collected by every run from the cash that is not reserved as a Transaction of the new type `Fee`, with the unpaid part taken off available cash, and no GST amount: GST on the fee is an item of its own. Its third item, AF3, is accepted and landed (2026-12-02): [features/advisory-fee-at-closure.md](features/advisory-fee-at-closure.md), an account closure that accrues, bills and collects the fee before it works out the payout, and a TenantAdmin alone who may close an account whose cash does not cover the fee, by waiving what is left. Step 4 is complete: its pages are its fourth item, AF4, opened on 2026-12-02 and landed the same day, with three portal specs: [adviser-portal/adviser-portal-advisory-fees.md](adviser-portal/adviser-portal-advisory-fees.md) (the Advisory fees tab, the fee on the account, transaction and Close account pages, and the waiver), accepted 2026-12-02; [customer-portal/customer-portal-advisory-fees.md](customer-portal/customer-portal-advisory-fees.md) (the rates, the charges and the fee owed on the account page), accepted 2026-12-02; and [backoffice/back-office-advisory-fees.md](backoffice/back-office-advisory-fees.md) (the run section), accepted 2026-12-02. None needs a server change. | Step 3 |
| 5 | Performance report | Time-weighted return (TWR) and money-weighted return (MWR), gross and net of fees. Several features, not one: planned in [performance-roadmap.md](roadmaps/performance-roadmap.md) (`note`, 2026-12-05), four items: the return of an account, the return of a Customer, the report and the pages. Its review found that the project is ready: steps 3 and 4 give it every input, and it needs no table and no run of its own. Its answers were confirmed on 2026-12-05, every one as recommended: Custodial accounts only, a read with no table and no run, money in at the start of its day and money out at the end, a net return as the ledger shows it and a gross return with the advisory fee collected added back, RWT and NRWT as money out, and an incomplete day bridged and marked. Its first item, PF1, is accepted (2026-12-05) and landed (2026-12-05): [features/account-performance.md](features/account-performance.md), a read of the time-weighted and the money-weighted return of one Custodial account, net and gross. Its second item, PF2, is accepted (2026-12-05) and landed (2026-12-05): [features/customer-performance.md](features/customer-performance.md), the same returns for all Custodial accounts of one Customer together, in the Tenant's reporting currency. Its third item, PF3, is accepted (2026-12-06) and landed (2026-12-06): [features/performance-report.md](features/performance-report.md), a sixth catalog report that prints those returns as a PDF for one Customer and a period, with the return of each month and three charts, and the builder of a chart on the server. Its fourth item, PF4, the pages, has two portal specs, accepted and landed (2026-12-06): [adviser-portal/adviser-portal-performance.md](adviser-portal/adviser-portal-performance.md) and [customer-portal/customer-portal-performance.md](customer-portal/customer-portal-performance.md), which show the returns of a period on the page of an account and of a Customer in both portals, from the two reads, with no server change. | Steps 3, 4 |
| 6 | FIF tax report | Main goal. FDR and CV methods, the de minimis test, the quick sale adjustment, exempt ASX-listed shares, and the NZ tax year (1 April to 31 March). FIF reports published by NZ investment platforms can serve as test oracles. Several features, not one: planned in [fif-roadmap.md](roadmaps/fif-roadmap.md) (`note`, 2026-11-27), five items and one optional item. Its first item, TR1, is accepted and landed (2026-11-27): [features/instrument-tax-attributes.md](features/instrument-tax-attributes.md), the issuer country and the FIF treatment of an Instrument per tax year. Its second item, TR2, is accepted and landed (2026-11-28): [features/tax-year-events.md](features/tax-year-events.md), a read that turns the ledger of one Customer into the tax events of one tax year in NZD. Its third item, TR3, is accepted and landed (2026-11-28): [features/tax-cost-threshold.md](features/tax-cost-threshold.md), the cost in NZD of each tax holding and the threshold test of a tax year. Its fourth item, TR4, is accepted and landed (2026-11-28): [features/fif-income.md](features/fif-income.md), the FIF income of a tax year under the fair dividend rate and the comparative value methods, with the quick sale adjustment. Its fifth item, TR5, is accepted and landed (2026-11-28): [features/fif-report.md](features/fif-report.md), the report itself, a fourth entry in the reports catalog that prints the tax year read as a PDF for one Customer and one tax year. Its optional sixth item, TR6, is accepted (2026-11-28) and landed (2026-11-29): [features/income-summary.md](features/income-summary.md), the dividends and interest of one Customer in one tax year in NZD, with the tax taken and the imputation credits, as two fields of the tax year read and a fifth catalog report. Its decisions were confirmed on 2026-11-27. One of them is that this step opens neither ledger replay nor period close (§9 below); another is that only the tax year is cut in New Zealand time, and a day stays a UTC date everywhere else. | Steps 2, 3 |

Working method: work each topic out by hand in a spreadsheet with a real or synthetic data set before its spec is written. The worked numbers become the tests.

Questions to settle when step 1 opens:

- Which leg carries the fee, and in which currency.
- Whether a trade fee adds to the holding cost.
- How a reversal treats the fee.

To check against IRD when the related step opens:

- Whether brokerage is part of the cost base, and how the CV method treats it (steps 1, 6). Read 2026-11-27: transaction fees are part of the cost for the $50,000 threshold; the CV half is still to be read from the Act ([fif-roadmap.md](roadmaps/fif-roadmap.md) Q10).
- GST on advisory fees (step 4). Not in AF2 ([features/advisory-fee-collection.md](features/advisory-fee-collection.md) R7, §11 point 13): whether a fee is a taxable supply differs by firm, so it is an item of its own with a Tenant setting (the taxable share of the fee, effective-dated), a GST amount on a charge and its Transaction, and the taxable supply information a Customer is owed.
- Whether individuals can deduct advisory fees (steps 4, 6). Not part of FIF income under either method, so it stays with step 4 ([fif-roadmap.md](roadmaps/fif-roadmap.md) §7).

---

## 2. Automatic rebalance

Rebalance assigned accounts without an Adviser clicking Rebalance.

Today ([features/portfolios.md](features/portfolios.md)): rebalance runs on assign, on a weight change, and on a manual call. Scheduled and drift-triggered rebalance are out of scope there.

Questions to settle when this opens:

- Trigger: a schedule (for example monthly), drift beyond a threshold, new cash above the residual, or a mix.
- Who configures it: per portfolio, per assignment, or per tenant.
- Guard rails: minimum interval between runs, what happens when prices or FX rates are missing, how failures are reported to the Adviser.
- Whether the Customer is told before or after a run.

---

## 3. FX conversion trades

Moved to a Feature Spec: [features/fx-conversions.md](features/fx-conversions.md) (`draft`). Decided in discussion (2026-11-10):

- An Account keeps one cash currency. A conversion is one Transaction across two Accounts of different currencies of the same Customer. Moving cash to another Customer in another currency is a conversion followed by an `InternalTransfer`; there is no cross-Customer conversion.
- The server prices the conversion from the cached reference rate and stores the rate used.
- Manual trades that add a holding require the instrument quote currency to equal the Account currency. Portfolio rebalance and manual `Sell` keep the automatic FX of buy-sell R12 and store the rate. That change is an amendment to buy-sell and portfolios: [features/cross-currency-trades.md](features/cross-currency-trades.md) (`draft`).

---

## 4. Type-specific transaction create routes

Move existing types from `POST /transactions` to their own `POST /transactions/{action}` routes, so each create body is small and has no type-dependent field rules.

Decided (2026-11-10): every new `TransactionType` gets its own `POST /transactions/{action}` route ([api-design.md](api-design.md) §7.7). `InternalTransfer` (`/transactions/transfer`) and `FxConversion` (`/transactions/fx`) are the first two. Existing types move off `POST /transactions` step by step, each move in its own spec amendment.

Where it stands (checked against the code on 2026-12-06):

- The rule for new types holds. Every type added since 2026-11-10 stays off `POST /transactions`, which refuses it at `errors.Type`:
  - `InternalTransfer`: `POST /transactions/transfer`.
  - `FxConversion`: `POST /transactions/fx`, with the quote at `POST /transactions/fx/quote`.
  - `Adjustment`: its own route `POST /transactions/adjustment` was removed on 2026-11-25. An `Adjustment` is now posted only when an adjustment request is approved ([features/adjustment-review.md](features/adjustment-review.md)).
  - `Fee`: no create route. Only the platform writes it ([features/advisory-fee-collection.md](features/advisory-fee-collection.md) R14).
- `Dividend` has had its own route, `POST /transactions/dividend`, since 2026-11-27 ([features/external-income.md](features/external-income.md)). This is not a move: before that, a person could not enter a dividend at all, and `POST /transactions` never accepted it.
- No existing type has moved yet. `POST /transactions` still accepts 13 types: `TransferIn`, `TransferOut`, `Interest`, `CloseOut`, `Opening`, `OpeningHoldings`, `Buy`, `Sell`, `StockIn`, `StockOut`, `Split`, `Bonus` and `Scrip`. Its body still has field rules that depend on the type. External income added one more: `taxes`, accepted on `Interest` only. No spec amendment for a move has been opened.
- On a Custodial account, `POST /transactions` refuses every type ([features/custody-modes.md](features/custody-modes.md) §4.2), so in practice the route is now used only for hand entries on External accounts.

Planned in [roadmaps/transaction-create-routes-roadmap.md](roadmaps/transaction-create-routes-roadmap.md) (`note`, 2026-12-06): seven items, one per family of types and one that removes `POST /transactions`, with an estimate of the size of each. Its §7 recommends an answer to each question below. The Feature Spec is [features/transaction-create-routes.md](features/transaction-create-routes.md) (`accepted`, 2026-12-06): 13 routes, one per type, built in seven cuts. Every point was confirmed on 2026-12-06, as recommended. The four questions below are answered: all 13 types move in six families (roadmap Q1, Q2); no time in which both routes accept a type (Q5); the BFFs do not change and the portal keeps its one page (Q12); `POST /transactions` answers 405 once every type has moved (Q6).

Questions to settle when a move opens:

- Which types to move, and in what groups (for example buy / sell together, corporate actions together).
- Transition: how long both routes accept a moved type, given the rule of one create route per type.
- Portal changes and the BFF allow-list.
- Whether `POST /transactions` disappears once every type has moved.

---

## 5. Multi-currency cash in one Account

Hold cash in more than one currency inside one Account, for example keeping a USD dividend in USD inside an NZD brokerage Account.

Today: an Account has one cash currency (ADR 0011 §6, posting R8). FX happens through a conversion between two Accounts ([features/fx-conversions.md](features/fx-conversions.md)) or through the automatic FX of portfolio rebalance and `Sell`.

Considered and not chosen (2026-11-10): a portfolio as a group of hidden per-currency sub-accounts. It would need an Account group, automatic opening of sub-accounts, a multi-Account rebalance with FX legs, and a decision on every list, report and net worth view about hidden Accounts. If multi-currency cash is wanted, change the Account model directly (cash legs carry their own currency, balance per `(Account, Currency)`), starting with an amendment to ADR 0011.

Questions to settle when this opens:

- What `Account.Currency` means once cash can be in several currencies (base or reporting currency).
- Close rule, net worth breakdown and Opening per currency.
- Whether automatic FX in rebalance and `Sell` is replaced by holding the foreign cash.
- Dividends in a foreign quote currency (a later Dividend spec needs either this or automatic FX).

---

## 6. Demo data for visitors

Let visitors of the public showcase try the portals without an invitation.

Today ([deployment.md](deployment.md) §13 item 7): the first deploy has no demo data. Production holds only the smoke tenant, whose passwords are secret. [features/tenants.md](features/tenants.md) R17 allows seeding only in Development.

Specified and accepted 2026-11-14: [features/demo-tenant-seed.md](features/demo-tenant-seed.md). The operator command `webapi --seed-demo` creates the demo tenant `demo` (reporting `USD`), its 18-instrument catalog and its two report grants in any environment, and amends tenants R17. It seeds no people. The rest of this section is still open.

Accepted 2026-12-02 for Development only: [features/rich-demo-seed.md](features/rich-demo-seed.md). The rich seed fills the demo tenant with people, a year of history and items in each workflow status, for designing the portals. It is a candidate data set for visitors; how it fits a nightly reset is still open.

Accepted 2026-12-04, not built yet: [features/rich-seed-outside-development.md](features/rich-seed-outside-development.md). The operator runs the rich seed on the showcase, for the owner: every seeded person has one password that is kept secret, real prices are kept, and the only way back is a backup taken before the run. It adds no login for visitors, no guard on a shared login and no reset; those are the questions below.

Direction chosen in discussion (2026-11-12), not yet a spec: a writable demo tenant with shared Adviser and Customer accounts, reset to a known state every night by a `worker` job. A read-only demo would need a new read-only role and a second authorization model, so it was not chosen.

Questions to settle when this opens:

- Whether the nightly reset reuses the demo seed, and how the shared logins are created (the tenant itself is settled by demo-tenant-seed).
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
- Rough size: `webapi` needs almost no change (it already validates Bearer through JWKS, and ADR 0016 lets non-portal callers reach it directly). `identity` needs a new client. The UI (about 7.4k lines of `.tsx`) and most component tests are a rewrite, because shadcn, Base UI, Tailwind, lucide-react and React Router are DOM-only. About 1.3k lines of non-UI TypeScript are reusable; only the base query changes.

Sign-in shape (needs a new ADR next to ADR 0016):

- A new **public** OIDC client (working name `adviser-mobile`), authorization code + PKCE, no client secret (RFC 8252).
- Hosted login on `identity` opens in the system browser (ASWebAuthenticationSession / Custom Tabs). The redirect is a custom scheme or a universal link.
- Tokens are kept in the OS secure store (Keychain / Keystore). The app calls `webapi` directly with Bearer and refreshes on 401. There is no BFF for the app.
- Code touched: `OpenIddictSeeder` (it only seeds confidential clients today), `ClientCookieSchemes`, `ClientRoleAllowList`, logout and revocation.

Questions to settle when this opens:

- Whether a responsive web portal or a PWA is enough. A native app is worth it only for push notifications, biometric unlock, offline use or a store listing.
- API compatibility: old app versions stay installed, so breaking `webapi` changes need a support window or versioning. This affects §4 (moving types off `POST /transactions`).
- Which pages the first release has, and which roles may use the client.
- Report download: today it uses the BFF cookie and a browser `Blob`. The app needs a Bearer download and the system share sheet.
- Local development: a device or emulator reaching `identity` over https.
- Build and release: EAS builds, signing, store review, over-the-air updates, a separate CI path filter, and the domain files for universal links ([deployment.md](deployment.md)).

---

## 8. Platform billing

The platform charges each tenant for using MyWealthV2.

Recorded in discussion (2026-11-15), not planned for now. This is different from the fees in §1. Those are booked in a Customer's ledger. Platform billing is the platform company's own receivable from a tenant: a business-to-business invoice that never touches a Customer ledger.

Questions to settle when this opens:

- Pricing model: a subscription, a charge per open Account, basis points on the assets the tenant manages, or a mix.
- Invoices: numbering, GST invoice content, credit notes.
- Where the platform's own books live. This is where double-entry accounting (general ledger, receivables, revenue recognition) is used, which §1 keeps out of the Customer ledger.
- Whether a wrap-style platform administration fee, deducted from Customer cash, is also wanted. That one is a standalone fee in the Customer ledger (§1 step 4), not platform billing.

---

## 9. Custody modes

Tell apart the accounts the platform holds and trades from the accounts that only record assets held elsewhere.

Decided in discussion (2026-11-16), recorded in [ADR 0020](adr/0020-account-custody-mode.md) (accepted 2026-11-17): every Account has a custody mode, `External` or `Custodial`, on the Account and not on the Tenant. This comes before any work that turns hand-entered transactions into platform-side flows, because each such flow replaces a manual type on Custodial accounts only.

Slices. All five have a spec. Slices 3 to 5 do not depend on each other:

| Slice | Content | Behaviour change |
| --- | --- | --- |
| 1 | The attribute on the Account. Only `External` can be opened; `Custodial` is a reserved value. [features/account-custody-mode.md](features/account-custody-mode.md) (accepted, landed 2026-11-17) | None |
| 2 | Custodial accounts can be opened, with all of their rules in one spec: which account types they may have, which manual transaction types they refuse, the same custody mode on every leg account of a Transaction, who sets `bookedAt`, and portfolio assignment and rebalance by custody mode. [features/custody-modes.md](features/custody-modes.md) (accepted, landed 2026-11-17) | Most of the change |
| 3 | A tenant setting for which custody modes may be opened, checked when an account is opened. [features/tenant-custody-modes.md](features/tenant-custody-modes.md) (accepted, landed 2026-11-18) | Small |
| 4 | External accounts take the caller's numbers: executed price and fee on `Buy` / `Sell`, both amounts on an `FxConversion`. Server pricing, trade fee schedules and the reference rate then apply to Custodial accounts only. [features/external-caller-numbers.md](features/external-caller-numbers.md) (accepted, landed 2026-11-18) | Medium |
| 5 | Read side: net worth, the two reports and the portal pages show the two modes as two groups; the Custodial group is the funds under management, and the Customer is told that External figures are not checked by the platform. [features/custody-mode-grouping.md](features/custody-mode-grouping.md) (accepted 2026-11-18, landed 2026-11-19) | Read only |

After slice 2, some writes on a Custodial account are still entered by hand or are missing. Each later item replaces one of them. The plan for these items, their order, the decisions they need and the simulator is [custodial-roadmap.md](roadmaps/custodial-roadmap.md) (`note`, 2026-11-19):

- Deposits and withdrawals matched to a bank statement, replacing hand-entered `TransferIn` / `TransferOut`.
- An interest job and income events (§1 step 2), replacing hand-entered `Interest`. The interest job is [features/interest-run.md](features/interest-run.md) (accepted 2026-11-22). Dividends on Custodial accounts, with RWT, NRWT, foreign withholding tax and the imputation credit, are [features/dividends.md](features/dividends.md) (accepted 2026-11-24); dividends and the tax on a hand `Interest` on External accounts are [features/external-income.md](features/external-income.md) (accepted and landed 2026-11-27).
- Corporate action events, replacing hand-entered `Split` / `Bonus` / `Scrip`. Splits, consolidations and bonus issues are [features/corporate-actions.md](features/corporate-actions.md) (accepted 2026-11-22); dividends and their reinvestment are [features/dividends.md](features/dividends.md) (accepted 2026-11-24); `Scrip` stays unwritten on a Custodial account.
- In-kind transfer and migration batches, replacing `Opening`, `OpeningHoldings`, `StockIn` and `StockOut`.
- Orders, replacing the immediate `Buy` / `Sell`. Orders, fills and settlement are [features/orders.md](features/orders.md) (accepted 2026-11-23); settlement cash through the client money account and broken trades are [features/trade-settlement.md](features/trade-settlement.md) (accepted 2026-11-23); rebalance through orders is [features/rebalances.md](features/rebalances.md) (accepted 2026-11-23).
- A controlled manual adjustment as the only hand-entered write.
- A simulator of the outside parties (a bank first, then a broker) to drive these flows without real connections.
- Rebuilding an account's position by replaying its transactions in order. Deferred until after the items above are under way. Planned in [ledger-replay-roadmap.md](roadmaps/ledger-replay-roadmap.md) (`note`, 2026-11-29): seven items. Its first item, LR1, has landed (2026-11-29): [features/ledger-check.md](features/ledger-check.md), a walk of one holding in the order of the dates and a read that lists the holdings whose stored cost differs from it; it writes nothing. Its second item, LR2, has landed (2026-11-29): [features/ledger-replay.md](features/ledger-replay.md), the write that restates the cost of the legs the walk disagrees with and records every change, run by hand as a repair, with [ADR 0022](adr/0022-derived-cost-restated-in-place.md) accepted. Its third item, LR3, has landed (2026-11-29): [features/backdated-entries.md](features/backdated-entries.md), which checks a hand entry on an External account at its own place in the order of the dates and restates the later legs in the same database transaction. Its fourth item, LR4, was accepted and landed on 2026-11-29: [features/reverse-in-any-order.md](features/reverse-in-any-order.md), which lets a Transaction be reversed whatever was posted after it and restates the later legs in the same database transaction. Its fifth item, LR5, has landed (2026-11-30): [features/cost-on-a-past-day.md](features/cost-on-a-past-day.md), which puts the cost, the average cost and the unrealised gain of a past day on each line of a valuation, from the same walk cut at the end of that day. Its sixth item, LR6, was accepted and landed on 2026-11-30: [features/period-close.md](features/period-close.md), a close date per Tenant on or before which no Transaction is booked and none is reversed. Its decisions were confirmed on 2026-11-29. One of them is that a Custodial account keeps booking at processing time, so a flow does not book at its outside date and history is not entered there. That item, LR7, was opened by choice on 2026-11-30 all the same, and its spec was accepted and landed the same day: [features/outside-date-booking.md](features/outside-date-booking.md) books a deposit, a payout, a fill and an in-kind transfer on the outside date of their record while that day is still open for the Account, at most one day back, with no stored result restated. It leaves history as it is: for history the decision stands. What is left after the seven items is in its §10. The two follow-ups that period close was opened for have specs: [features/closed-day-valuations.md](features/closed-day-valuations.md), accepted and landed (2026-11-30), stores the valuation of each closed day of an External account and stops a reopening at a stored day, and [features/closed-tax-year.md](features/closed-tax-year.md), accepted and landed (2026-11-30), marks a closed tax year on the tax year read and on the FIF report and the income summary. Step 6 of its §10.3 has two specs: [features/tenant-admin-ledger-reads.md](features/tenant-admin-ledger-reads.md) (accepted 2026-11-30, landed 2026-12-01) gives a TenantAdmin the ledger check and the ledger replay records of the firm, and [adviser-portal/adviser-portal-ledger-check.md](adviser-portal/adviser-portal-ledger-check.md) (accepted 2026-11-30, landed 2026-12-01) is the page for them. Step 7 has two specs: [features/closed-day-market-data.md](features/closed-day-market-data.md), accepted and landed (2026-12-01), makes a closed day keep the prices and the rates it was closed with, and [features/broken-trade-retry.md](features/broken-trade-retry.md), accepted and landed (2026-12-01), lets a TenantAdmin have a broken trade that was held for a closed period tried again after a reopening. Step 8, the page work the two specs of step 5 left, has two portal specs: [adviser-portal/adviser-portal-closed-day-valuations.md](adviser-portal/adviser-portal-closed-day-valuations.md), accepted and landed (2026-12-01), shows the stored days of an External account and names the stored-through date on the Period close page, and [adviser-portal/adviser-portal-closed-tax-year.md](adviser-portal/adviser-portal-closed-tax-year.md), accepted and landed (2026-12-01), marks a closed tax year in the report forms of both portals.

Status on 2026-11-25: every flow in the list has landed. The roadmap has two steps left (an end-to-end run with the scenario library, and the review of an adjustment by a second person). Replay and period close are moved out of it: they open when §1 needs a write in the past. Their plan is [ledger-replay-roadmap.md](roadmaps/ledger-replay-roadmap.md); it finds that the steps left of §1 do not need one, so opening it is a choice (its §1.3). Step 6 was expected to be that point and is not: the FIF report reads the Transactions in order and writes nothing ([fif-roadmap.md](roadmaps/fif-roadmap.md) §1.2, decided 2026-11-27). After those two steps, work returns to §1 at what is left of step 2, then step 3 ([custodial-roadmap.md](roadmaps/custodial-roadmap.md) §13.1).

Related: the advisory fee (§1 step 4) and platform billing (§8) can then use Custodial accounts as their base.

Questions that the slice 2 spec answers. Its answers were confirmed when that spec was accepted on 2026-11-17 ([features/custody-modes.md](features/custody-modes.md) §11):

- Whether the server sets `bookedAt` on a Custodial account. Decided: yes. It stops backdating without a replay, but a hand-entered deposit cannot be dated yesterday, and history can only be built by the seed.
- What happens to existing portfolio assignments. Decided: a script removes them, and every existing account stays External. The other option turns accounts with an Active assignment into Custodial ones and keeps hand-entered history in them.
- Whether to accept that a Custodial holding cannot record a split until corporate action events exist. Decided: yes, recorded in [known-issues/custodial-account-gaps.md](known-issues/custodial-account-gaps.md).
- Whether `CloseOut` is refused on a Custodial account. Decided: no, it stays until an account closure flow exists, because it is the only type that can clear a balance smaller than the currency's minor unit.

Still open:

- Whether a valuation-only record for property and loans replaces the `Other`, `Property` and `Credit` account types.
