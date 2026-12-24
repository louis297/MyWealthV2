---
title: Known issues
status: draft
language: en
created: 2026-11-08
updated: 2026-12-25
---

# Known issues

Open gaps that are accepted for now. Not a backlog. A closed issue moves to [`resolved/`](resolved/) with status `resolved`, and keeps its row in the Resolved table below, so the reason is not lost.

| Issue | Status | Notes |
| --- | --- | --- |
| [EODHD does not cover NZX or Tokyo](eodhd-nz-jp-coverage.md) | open | NZD / JPY seed instruments have no real EOD price. Job skips them. |
| [Deploy copy leaves stale files on the VPS](deploy-copy-leaves-stale-files.md) | open | `scp` never deletes; a file removed or renamed in `deploy/` stays on the VPS. |
| [Hosted login lockout can be triggered by anyone](hosted-login-lockout.md) | open | Five wrong passwords lock any known tenantCode + email for five minutes, smoke accounts included; unlock in SQL. |
| [Fixed Docker subnet for the compose network](deploy-fixed-docker-subnet.md) | open | `172.30.0.0/24` is pinned and repeated in `ForwardedHeaders__KnownNetworks__0` and the Caddyfile; change all of them together. |
| [Refresh grant does not re-check person or tenant status](refresh-grant-skips-status-check.md) | open | Revocation waits for the outbox; a dead-lettered event leaves a refresh token valid for up to 14 days. `webapi` still refuses its access tokens after a disable. |
| [Data Protection keys are not encrypted at rest](dataprotection-keys-unencrypted.md) | open | Key rings in `data/dataprotection/<host>/` are plain XML; readable by root or the `docker` group. |
| [The four-eyes rule separates accounts, not people](four-eyes-rule-separates-accounts.md) | open | A TenantAdmin creates Advisers with a password they choose, so one person can act on both sides of a withdrawal or an in-kind transfer out. Planned fix: a second TenantAdmin approves a new Adviser, who sets their own password. |
| [Custodial accounts still rely on hand entry, and some writes are missing](custodial-account-gaps.md) | open | Every flow of the custodial roadmap has landed (2026-11-25), so one gap is left: history cannot be entered on a Custodial account. A flow books a late record on its outside date, at most one day back (outside-date-booking, 2026-11-30); nothing older can be built, and no person can date an entry. Not planned to close. |
| [Some Adviser Portal pages show Loading… for ever on a 404](detail-pages-hang-on-404.md) | open | Order, rebalance and trade settlement detail pages have no "Not found" branch. Fix decided, not built. |
| [Two jobs for one report execution can leave it Succeeded with no file](report-job-runs-twice.md) | open | `ReportJob.Execute` does not stop a second job for a `Queued` or `Running` execution; the loser deletes the shared file. The event path of the trade confirmation can queue a job twice. |
| [The lists of report executions and schedules page in memory](report-lists-page-in-memory.md) | open | Every row of the Tenant is read before paging; batches and trade confirmations make the lists grow fastest. |
| [A dead-lettered outbox event is silent](outbox-dead-letter-silent.md) | open | After five failures a message is never delivered and nothing says so: a trade document is never made, and no execution records it. |
| [A fill in another currency stores no FX detail](order-fill-no-fx-detail.md) | open | `PostOrderFills` passes no applied rate, so a converted sale keeps no rate and its trade confirmation prints none. |
| [A failed report is not explained or told to anyone](report-failures-not-shown.md) | open | The reason of a failure is on a batch item only; a failed scheduled run, batch item or trade document is told to nobody (reports roadmap F1). |
| [The request log prints the values of a request declared as a record](request-log-prints-record-requests.md) | open | Three pipeline behaviours log the request with `ToString()`: a class prints its type name, a record prints every property. 121 of 246 requests are records. No password or account number is logged today; the search text of the people lists is. |

## Resolved

| Issue | Status | Notes |
| --- | --- | --- |
| [Two hosts run the schema applicator without a lock](resolved/schema-applicator-two-hosts.md) | resolved | Fixed on 2026-12-07: the applicator holds a SQL Server application lock while it applies, so the second host waits and then finds nothing pending. |
| [Gaps in the Development seed](resolved/development-seed-gaps.md) | resolved | All four gaps were fixed on 2026-12-07. The last two by [market-data-on-demand](../features/market-data-on-demand.md): a second run of the rich seed tops up the prices and rates it invented, and `worker --sync-market-data` stores the real prices and the rate history of a new database at once. |
| [A disclosure version is compared by its UTC day](resolved/disclosure-compared-by-utc-day.md) | resolved | Fixed on 2026-12-24: a version counts from the day in New Zealand on which it was written, by the Domain rule New Zealand time. One written on the day of the advice still counts for it. |
| [Advice of a former adviser meets the disclosure of the new one](resolved/late-advice-of-former-adviser.md) | resolved | Fixed on 2026-12-24: the give of an advice record may name the Adviser who gave the advice, and the check, the kept state and the names are those of that person. A TenantAdmin names another Adviser; an Adviser names only themself. |
| [The departure reason of advice can be avoided](resolved/departure-reason-can-be-avoided.md) | resolved | Fixed on 2026-12-25: a portfolio for which the firm states no risk profile needs a reason too, and a portfolio and a given record keep who stated the purpose. Left as they are: a profile that is added for the give and taken off again, which the record now shows, and a withdrawn assessment, after which nothing is compared. |
