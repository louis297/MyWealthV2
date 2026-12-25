# Agent rules (Claude Code)

This file is for agents working in the **MyWealthV2 repository**. Design lives in `docs/`. Do not copy Feature Specs or ADRs into this file.

## `draft/` is off-limits

Do not read, list, search, edit, create, delete, move, or otherwise touch anything under `draft/`. Treat that directory as if it does not exist. Work from `docs/` and the rest of the repo instead.

## Language

- Chat may be in English, Chinese, or a mix of both. Reply in whichever language the user is using.
- Everything written to the repo is **English only**: docs, code, comments, test names, commit messages, and log or error text.
- When a design idea is discussed in Chinese, write it in English using the terms in `docs/glossary.md`. If no term fits, add one to the glossary. Do not leave Chinese words in brackets in the docs.

## Docs tasks

When the user says it is a docs task (for example "It's a docs task", "docs only", or "这是文档任务"), we are discussing design. The task stays in docs mode until the user says otherwise.

- Change files under `docs/` and `laws/` only. Do not change code, tests, `database/schema/`, config, or CI.
- `laws/` holds the local copies of legislation and official guidance that the docs cite. It is git-ignored, so a change there is not committed. When a docs task reads a file of `laws/` for a spec, or adds one, update `laws/INDEX.md` in the same task: the "Read" column, the date, and the "Missing" list.
- You may read code to check how something works now. Do not "fix" code you find that disagrees with a doc. Note it in the doc or tell the user.
- All design docs live under `docs/`. Do not put doc files at the repo root, next to code, or in a new top-level folder. The only exceptions are the existing root `README.md`, `CLAUDE.md`, and tool READMEs such as `.devcontainer/README.md`.
- Follow the doc conventions in `docs/README.md`: front matter, `status`, glossary terms.
- Do not set a spec's `status` to `accepted` unless the user says so. `accepted` makes it a build contract.
- Commit each docs change as its own step (see below). The TDD rules do not apply.

## What to implement

- Implement only **`accepted`** specs. The work that is open is named under "Current work" in `docs/README.md`; the contract is the slice Feature Spec or portal spec.
- Do not use the word "phase" for work, and do not number work by phase (`docs/README.md` conventions, `docs/function-plan.md` §1).
- `draft`, `review`, and `note` are not build contracts. Do not create tables, routes, or handlers from them.
- Schema truth is `database/schema/NNNN_*.sql`, applied by the schema applicator. Do not add EF migrations. Do not use `EnsureDeleted` / `EnsureCreated` as the normal boot path.
- HTTP ids are `PublicId`. Internal ints never appear on the wire.
- From Tenants onward, every tenant-scoped slice includes cross-tenant isolation tests (two-tenant fixture; other tenant’s id → 404, not 403).
- When code and an accepted doc disagree, change the code or the doc in the **same** change.
- New glossary terms land in `docs/glossary.md` in the same change.
- Portal UI belongs under `docs/portals/`. Do not invent backend routes from a portal page note.

Read order: `docs/README.md` → glossary → function-plan → the slice spec → architecture / domain / database / api-design / ADRs only if needed.

## Always commit each step

Create a git commit after every discrete step of work. Do not leave completed steps uncommitted, and do not batch multiple steps into one commit.

- Commit as soon as the step is done and verified, before starting the next step.
- Stage only the files that belong to that step; leave unrelated changes unstaged.
- Use a short, factual commit message that describes what the step did (repo style: `Add failing tests for …` then `Add …`).
- Never commit secrets, credentials, `.env` files, or generated artifacts that should stay untracked.
- If a step produced no file changes, skip the commit.
- Do not amend, rebase, or rewrite history unless the user explicitly asks.

A Feature Spec §12 lists **behaviour** commits. Split each behaviour into a red commit and a green commit, plus a refactor commit if the refactor changed files. The tree must **compile** after every commit. A red commit has failing tests on purpose; every green or refactor commit must pass the partition tests below, and the last commit of a slice must pass the full suite on CI.

## Use agentic-friendly TDD for development work

For production code, work test-first. Tests are the executable spec; do not start by writing implementation.

1. **Red**: Write the failing tests for one behaviour from the accepted spec. Run them and confirm they fail **on an assertion**, for the reason you expect. A compile error is not a valid red.
2. **Green**: Write the minimum production code that makes those tests pass. Run the focused tests until they pass, then run the partition tests once, just before you commit. Do not add behaviour the tests do not require.

**Focused runs only while iterating.** In the red and green steps, run only the tests for the behaviour you are working on, with a filter. For example: `dotnet test tests/Application.FunctionalTests --no-build --filter "FullyQualifiedName~Reports"`. Do not run a whole test project on every edit.

3. **Refactor** (optional): Clean up only while the tests are green. Add no new behaviour. Skip the step if nothing needs cleaning.

**Partition tests on the dev machine, the full suite on CI.** A full run takes too long on a dev machine and the suite keeps growing, so each commit is checked by partition and CI runs everything once per slice:

- **Before each green or refactor commit**, run the partition tests: all of `Domain.UnitTests` and `Application.UnitTests` (seconds), plus the database-backed tests of each feature the change touches. A feature's partition is named after its folder under `src/Application/` (for example `AdjustmentRequests`): run `--filter "FullyQualifiedName~<Feature>"` on `Application.FunctionalTests` (folder `<Feature>/`) and, when the change touches `src/Infrastructure/`, on `Infrastructure.IntegrationTests` (classes `AppliedSchema/<Feature>*Tests`). Some features have no test folder of their own (`Custodian`, `CustodianReconciliations`, `CustodyMovements`, `SafekeepingAccounts`, `Fx`); their tests sit under `Custody/`, `InKindTransfers/`, `CorporateActions/` or `Transactions/`, so search `tests/` for the feature's types and run those folders.
- When the change touches `database/schema/`, run all of `Infrastructure.IntegrationTests`: schema tests such as the tenant composite keys cover every table. When it touches `src/Simulator/`, run all of `Simulator.Tests`.
- When the change touches shared code that other features call (`Common`, entities, the ledger, hosting, auth), add those features' partitions too; find them with a search for the changed types under `tests/`.
- **Full run only:** `tests/Application.FunctionalTests/ShowcaseSeed/` (the rich seed on a production-shaped database, rich-seed-outside-development §10.1) is no feature's partition. Do not add it to the partition tests, whatever a search for the changed types finds, and do not name it in a filter, except in a commit that adds or changes that fixture itself. CI runs it.
- **When the change touches a portal** (`src/AdviserPortal/`, `src/CustomerPortal/`), run `npm run build` there and the vitest files of the features it touches (`npx vitest run src/features/<feature>`). When it touches code that the portal's features share (`src/shared/`, `src/app/`, `src/test/`), run `npm test` there, not beside a database-backed run: under load its waits run out.
- **Do not run the full suite on the dev machine**, unless the user asks for it or CI cannot run. CI (`.github/workflows/ci.yml`) runs every test project except `Smoke.Tests`, and the tests of both portals, on each pull request and each push to `master`.
- **After the last commit of a slice** (the landing commit), push its branch and open a draft pull request against `master`. The slice is done when "Build and Test" is green on its last commit; then mark the pull request ready. Do not merge it unless the user asks: a green push to `master` is deployed.
- **When CI fails**, read the log of the failed job or its `test-results-*` artifact, and run the failing tests on the dev machine with a filter. Fix a simple cause in its own commit and push. For any other cause, tell the user what failed and why before changing anything.
- Functional and integration partitions may run at the same time. If a concurrent run fails on SQL timeouts, rerun the failing project on its own before treating the failure as real.
- **Remove temporary test containers.** The test SQL Server container is persistent and belongs to the path of its `TestAppHost.csproj`, so database-backed tests run from a copy of the repo (a worktree, a clone, an exported tree) start a container of their own, which stays up after the copy is deleted. When you are done with a copy, and before you end the task:
  1. Work out the suffix from the copy's path: `printf %s "<copy>/tests/TestAppHost/TestAppHost.csproj" | tr 'A-Z' 'a-z' | sha256sum | cut -c1-8`.
  2. Once no test run uses it, remove the container and its network: `docker rm -f dbserver-test-<suffix>`, then `docker network rm aspire-persistent-network-<suffix>-MyWealthV2.Test`. Then delete the copy.
  3. Check with `docker ps -a` that nothing you started is left, including any container you started by hand.

  Remove only what you started. Keep the container of the main checkout (later runs reuse it), `dbserver-<suffix>` without `-test` (the user's own AppHost), and the containers of other projects or sessions.

Rules:

- **One behaviour per cycle, not one test.** A behaviour may need several test cases (happy path, validation cases, the cross-tenant 404). Write them together in one red step.
- **Stubs in red are allowed.** In C#, a test that uses a new type will not compile. The red commit may add the needed signatures (types, members, endpoint shells) with bodies that throw `NotImplementedException` or return a default, so that the tree compiles and the test fails on its assertion. The stubs contain no logic.
- **Prefer the lowest test layer** that can prove the behaviour: domain unit, then application, then functional/integration. Use the functional layer for HTTP status codes, auth, tenant isolation, and SQL schema behaviour.
- Assert outcomes and invariants, not private implementation details.
- Do not skip the red run. A test that never failed is not a test.
- Do not make a failing test pass by weakening it unless the spec was wrong. If it was, fix the spec in the same change and tell the user.
- **Bug fixes** start with a test that reproduces the bug (red), then the fix (green).
- **Exempt from test-first**: docs, config, CI, DI or wiring with no logic of its own, generated files, pure renames or moves, and refactors already covered by green tests. Still build and run the affected tests before you commit.
- **Spikes**: if you need to try out an unknown API or library before you can write a sensible test, you may spike it. Tell the user it is a spike, do not commit it, then throw it away and start the red step.
- **Parallel functional fixtures** (a default, not a hard rule): mark a new `TestBase` fixture `[Parallelizable]`. It then runs on its own database and test hosts. Leave the attribute off when parallel running is awkward, for example when the fixture changes state that the per-test database reset does not clear (OpenIddict client rows, process-wide settings or listeners, fixed paths on disk), or when it does not derive from `TestBase`. Do not rework a fixture only to make it parallel. `tests/Application.FunctionalTests/Parallelism.cs` has the details.

## Stop and hand off (mandatory)

You are implementing, not exploring indefinitely.

Count a **variant** as: one distinct hypothesis about the cause, followed by a code change
and a test run that still fails the same assertion. Compiles, formatter noise, and
re-running the same patch do not increment the count.

After **3 variants** on the same failing assertion (or ~45 minutes wall-clock on that
assertion, whichever first):

1. **Stop.** Do not start a fourth approach. Do not weaken or delete the test.
   Do not “fix” a different layer to make the test green (login, authorize, skip,
   `Ignore`, change expected status).
2. **Revert experimental patches** that did not land in a good commit, so the tree
   matches the last known-good commit plus any already-accepted slices.
3. **End the turn** with the report below and nothing after it that continues coding.
4. Wait for a human review or a brief pasted from web chat. Do not resume that bug
   until the next message explicitly says to continue and names the allowed change.

If you are about to retry the same idea with a different knob
(`TransactionScope.Suppress`, extra log, move the same call one method up), that is
still the same variant. Stop.

### Handoff report (use this shape)

```
## Stopped

- Task / slice:
- Failing tests (exact names):
- Last good commit:

## What is true (do not re-prove)

- …
- …

## What we tried (do not retry)

| Variant | Change | Result |
| --- | --- | --- |
| 1 | | |
| 2 | | |
| 3 | | |

## Likely cause (one paragraph)

## What we will not touch

- Wrong layer / out of spec / would only hide the assertion

## Allowed next step (only after review)

- Files that may change:
- Conditions that must hold together (if two changes are required, say so):
- First command to run:
```
