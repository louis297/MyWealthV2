---
title: Known issues
status: draft
language: en
created: 2026-11-08
updated: 2026-12-07
---

# Known issues

Open gaps that are accepted for now. Not a backlog. A closed issue stays here with status `resolved` so the reason is not lost.

| Issue | Status | Notes |
| --- | --- | --- |
| [EODHD does not cover NZX or Tokyo](eodhd-nz-jp-coverage.md) | open | NZD / JPY seed instruments have no real EOD price. Job skips them. |
| [Deploy copy leaves stale files on the VPS](deploy-copy-leaves-stale-files.md) | open | `scp` never deletes; a file removed or renamed in `deploy/` stays on the VPS. |
| [Hosted login lockout can be triggered by anyone](hosted-login-lockout.md) | open | Five wrong passwords lock any known tenantCode + email for five minutes, smoke accounts included; unlock in SQL. |
| [Fixed Docker subnet for the compose network](deploy-fixed-docker-subnet.md) | open | `172.30.0.0/24` is pinned and repeated in `ForwardedHeaders__KnownNetworks__0` and the Caddyfile; change all of them together. |
| [Refresh grant does not re-check person or tenant status](refresh-grant-skips-status-check.md) | open | Revocation waits for the outbox; a dead-lettered event leaves a refresh token valid for up to 14 days. `webapi` still refuses its access tokens after a disable. |
| [Data Protection keys are not encrypted at rest](dataprotection-keys-unencrypted.md) | open | Key rings in `data/dataprotection/<host>/` are plain XML; readable by root or the `docker` group. |
| [Two hosts run the schema applicator without a lock](schema-applicator-two-hosts.md) | open | `webapi` and `worker` both apply scripts at start-up; on an empty Development database one of them can fail once. The VPS start order avoids it. |
| [The four-eyes rule separates accounts, not people](four-eyes-rule-separates-accounts.md) | open | A TenantAdmin creates Advisers with a password they choose, so one person can act on both sides of a withdrawal or an in-kind transfer out. Planned fix: a second TenantAdmin approves a new Adviser, who sets their own password. |
| [Custodial accounts still rely on hand entry, and some writes are missing](custodial-account-gaps.md) | open | Every flow of the custodial roadmap has landed (2026-11-25), so one gap is left: history cannot be entered on a Custodial account. A flow books a late record on its outside date, at most one day back (outside-date-booking, 2026-11-30); nothing older can be built, and no person can date an entry. Not planned to close. |
| [Gaps in the Development seed](development-seed-gaps.md) | open | Without an EODHD key the real instruments have no recent price, so orders and rebalances are refused. On a new database, the VPS included, real prices and the rate history arrive only with the next scheduled run (12:00 and 11:30 UTC). One spec for both, [market-data-on-demand](../features/market-data-on-demand.md), accepted on 2026-12-07 and not built. The simulator custodian's VTI 40 against 30 in the books, and the demo catalog classified for tax year 2027 only ([demo-catalog-tax-years](../features/demo-catalog-tax-years.md)), were fixed on 2026-12-07. |
| [Some Adviser Portal pages show Loading… for ever on a 404](detail-pages-hang-on-404.md) | open | Order, rebalance and trade settlement detail pages have no "Not found" branch. Fix decided, not built. |
