---
title: Back Office — Due diligence settings
status: accepted
language: en
created: 2026-12-18
updated: 2026-12-23
related:
  - README.md
  - back-office.md
  - back-office-ledger.md
  - back-office-advisory-fees.md
  - ../roadmaps/kyc-roadmap.md
  - ../features/tenants.md
  - ../features/due-diligence-decision.md
  - ../features/due-diligence-enhanced.md
  - ../features/due-diligence-screening.md
  - ../features/due-diligence-review.md
  - ../features/due-diligence-identity-checks.md
  - ../features/account-monitoring.md
  - ../features/due-diligence-file-and-register.md
  - ../features/compliance-role.md
  - ../adviser-portal/adviser-portal-due-diligence.md
  - ../adr/0021-outside-parties-behind-ports.md
  - ../glossary.md
---

# Back Office — Due diligence settings

Back Office cut for customer due diligence. It is what the order of [kyc-roadmap.md](../roadmaps/kyc-roadmap.md) still owes the Back Office (§9.1, Q19): the six settings of a Tenant that the server items KY3, KY5, KY6, KY7, KY9, KY10 and KY11 added, and the two lists of providers that KY6 and KY9 added. It consumes [tenants](../features/tenants.md) R25 to R30, [due-diligence-decision](../features/due-diligence-decision.md), [due-diligence-enhanced](../features/due-diligence-enhanced.md), [due-diligence-screening](../features/due-diligence-screening.md), [due-diligence-review](../features/due-diligence-review.md), [due-diligence-identity-checks](../features/due-diligence-identity-checks.md), [account-monitoring](../features/account-monitoring.md) and [due-diligence-file-and-register](../features/due-diligence-file-and-register.md), all accepted and landed. Backend contracts live in those Feature Specs. This file owns the page scope, the field bindings and the acceptance rows `BO-D` in the Back Office.

**What is missing.** Checked on 2026-12-18 in the docs and in the code of `src/BackOffice`.

| Thing | On the server | In the Back Office |
| --- | --- | --- |
| The risk ratings of a Tenant, with the band, `requiresEnhanced` and `reviewMonths` of each | `riskRatings` on the tenant item and on `PUT /tenants/{id}` | Not read, not sent |
| The screening settings | `screening` | Not read, not sent |
| The identity check setting | `identityChecks` | Not read, not sent |
| The review settings | `review` | Not read, not sent |
| The monitoring settings | `monitoring` | Not read, not sent |
| The record keeping settings | `recordKeeping` | Not read, not sent |
| The screening connections with the state of their last send | `GET /screening-connections` | No call |
| The identity check connections with the state of their last send | `GET /identity-check-connections` | No call |
| The compliance officers and reserved compliance | `/users/compliance-officers`, `compliance` | Built (BO37 to BO40) |
| The Due Diligence Register as a catalog report and its grant | `GET /reports/catalog`, `/tenants/{id}/reports` | Built, as for every report (BO8, BO11) |

`TenantItem` of the Back Office holds none of the six members, and the two forms of a Tenant send none of them. So every Tenant runs on the values it was given: a Tenant that existed when a script ran has what the script gave it, and a Tenant made since has the starting values. A SystemAdmin changes them through Scalar only. Each of the seven Feature Specs and seven of the Adviser Portal specs name "a Back Office spec" for this; it is this file.

This cut needs **no server change**: no route, field, permission or problem code. So it is a portal spec and not a Feature Spec.

**Status is `accepted`** (2026-12-18), and it landed on 2026-12-18. The twelve points of "Points confirmed" were confirmed as recommended on 2026-12-18, and the changes of "Changes to other docs" were made when it was accepted. No mockup was drawn for it: the pages are forms and tables in the look the Back Office has.

Backend prerequisites (landed):

- `GET /tenants/{id}` (`tenants.manage`) returns `riskRatings`, `screening`, `identityChecks`, `review`, `monitoring` and `recordKeeping` (tenants R25 to R30). A SystemAdmin reads `monitoring` (account-monitoring R33).
- `PUT /tenants/{id}` (`tenants.manage`) takes each of the six as an optional member: left out or `null` leaves it as it is, and sent, it replaces the whole of it. `name` and `rowVersion` are required on every PUT. A wrong value → 400 at `errors.RiskRatings`, `errors.Screening`, `errors.IdentityChecks`, `errors.Review`, `errors.Monitoring` or `errors.RecordKeeping`, each with one sentence of the server.
- `GET /screening-connections` and `GET /identity-check-connections` (`tenants.manage`): the list envelope of `{ name, adapter, country, countryName, checks }`, sorted by name, every entry on page 1 (due-diligence-screening R7, due-diligence-identity-checks R7).

Session is the Back Office cookie. Calls go to `webapi` with Bearer. No BFF. No new policy.

---

## Current slice

**In**

- A page **Due diligence settings** of a Tenant, `/tenants/{id}/due-diligence`, with six groups, each with its own Save: Risk ratings, Review, Screening, Identity checks, Account monitoring and Record keeping.
- A button "Due diligence" on the tenant detail page, and one sentence on the new tenant form.
- A page **Due diligence providers**, `/due-diligence-providers`, with the screening connections and the identity check connections and the state of the last send of each, and its nav item.

**Out**

- Any server change.
- The six groups on the new tenant form. A Tenant is made with the starting values and set on the page afterwards (point 5).
- Reserved compliance. It stays on the tenant detail page (BO39, BO40; point 4).
- Anything about a Customer. A SystemAdmin reads no due diligence record, hit, review reason, alert or file: those routes answer 403 to the role.
- The three jobs of the `worker` that read the settings (`screening-repeat`, `due-diligence-review`, `account-monitoring`): when each last ran for a Tenant, and a trigger. No route returns it to a SystemAdmin.
- Which Tenants name a connection, and how many screenings or identity checks wait on it.
- A history of the settings: who changed a number and when. The tenant item does not carry it.
- The settings in the Adviser Portal for a person of the firm. A TenantAdmin and a ComplianceOfficer read them on their own tenant item and write none (`tenants.read`).
- The reliance arrangements of a firm. They are the firm's, in the Adviser Portal (due-diligence-reliance §9).

---

## Routes

Routes in **bold** are new.

| Path | Who | Notes |
| --- | --- | --- |
| **`/tenants/{id}/due-diligence`** | SystemAdmin | The due diligence settings of the Tenant. Reached from the tenant detail page |
| **`/due-diligence-providers`** | SystemAdmin | The screening connections and the identity check connections. In the navigation, under "Custodian" |
| `/tenants/{id}` | SystemAdmin | Gains the button "Due diligence" beside "Compliance officers" |
| `/tenants/new` | SystemAdmin | Gains one sentence under the form |

Another role that reaches either new page is shown `/forbidden`, as for every Back Office page (BO3).

---

## How a group is read and written

The six groups are six members of one tenant item, written by one route. These rules hold for every group; the sections under "Field bindings" give the fields of each.

| ID | Rule |
| --- | --- |
| S1 | **Read.** The page opens with three calls: `GET /tenants/{id}`, `GET /screening-connections` and `GET /identity-check-connections`. Each group is set from its member of the item. The heading is "Due diligence settings" with the name of the Tenant as a link to `/tenants/{id}`. A Tenant that is not found shows the failure, as the tenant detail page does. |
| S2 | **One Save per group.** A Save sends `PUT /tenants/{id}` with three things: `name`, the name of the item as it was read; `rowVersion`; and the member of that group, whole. It sends no other group and none of `reportingCurrency`, `allowedCustodyModes`, `brokerConnection`, `firmDetails` and `compliance`, each left out or `null`, which the server reads alike. So a Save changes one group and nothing else of the Tenant. |
| S3 | **After a 204** the page reads the item again, takes its `rowVersion`, sets the saved group from it and says "Saved." at the group. What was typed in another group stays. |
| S4 | **A refusal.** A 400 at the group's own member of `errors` is shown at the group, with the sentence of the server. A 409 is shown above the groups as "This tenant changed. Reload the page.", as on the tenant detail page. Any other failure is shown above the groups. |
| S5 | **Numbers.** Every number field takes a whole number and is bounded to the limits its row names, so the page sends no number outside them. A field whose row says "empty: …" may be empty and is then sent as `null`. Any other number field must hold a number: the Save of its group is disabled while one is empty. Every other check is the server's. |
| S6 | **Every member of a group is sent.** A Save sends each member the server names for the group, also one the person did not touch, and each of the four members of every risk rating. Nothing is left to the value the server gives a member that is left out. |
| S7 | **Starting values.** Under each group one line names the values a new Tenant starts with and says: "Starting values, not rules of law. The numbers are the firm's." The line does not change with what the Tenant holds. |

A Save writes the settings and nothing else: no record, hit, review reason or alert changes at that moment, and no job is started (due-diligence-decision R25, due-diligence-review R33, tenants R29, R30). What each group says under its fields is about what follows later.

---

## Field bindings

The groups are in this order on the page. Under the heading, one line: "Who decides on due diligence in this firm is set on the tenant page, under Compliance." with a link to `/tenants/{id}`, and a link "Providers" to `/due-diligence-providers`.

### Risk ratings

Member `riskRatings`. Field rules: due-diligence-decision R23 to R25, due-diligence-enhanced R33, due-diligence-review R31.

A table with one row per rating, in the order of the list. The decision card of the Adviser Portal offers the ratings in this order.

| Column | Binding |
| --- | --- |
| Name | `name`. A text of at most 50 characters |
| Band | `band`. A select of Low, Medium and High |
| Needs the enhanced level | `requiresEnhanced`. A checkbox |
| Review every (months) | `reviewMonths`. 1 to 120; empty: a record with this rating has no scheduled review |
| | "Up" and "Down" move the row. "Remove" takes it off |

"Add rating" under the table adds a row at the end with an empty name and the band Low. It is disabled with ten rows. "Remove" is disabled with one row.

Choosing a band in a row sets the two fields beside it to what the server gives that band when they are left out: Low, not ticked and empty; Medium, not ticked and 24; High, ticked and 12. The person may change both afterwards (point 7).

Save sends `riskRatings` as the rows in their order, each `{ name, band, requiresEnhanced, reviewMonths }`.

**The confirm step.** A name **leaves the list** when the item holds it and no row carries it, compared without regard to case and to spaces at either end. A rating that is renamed leaves the list under its old name. When a Save would take one or more names off, the page sends nothing and shows a step in place of the Save button, as the Repair action of the ledger check does (BO-L11): "Taken off the list: High, Very high. Every approved due diligence record that carries one of these names gets a review reason at the next review check, and has no scheduled review until a person of the firm approves it again with a rating of the list. The reason stays if the name is put back later." with "Save the list" and "Cancel". "Save the list" sends the PUT; "Cancel" sends nothing and keeps the rows. A Save that takes no name off sends at once (point 6).

Under the table:

- "An approval keeps the name and the band it was given. A change here changes no decision that was made."
- "The band of a rating gives the numbers of the monitoring rules below. The months are read at each review check."
- The starting line (S7): "A new tenant starts with Low, Medium and High, each with its own band; High needs the enhanced level; no scheduled review for Low, every 24 months for Medium and every 12 for High."

A 400 at `errors.RiskRatings` is shown under the table.

### Review

Member `review`. Field rules: due-diligence-review R10 to R16b, R30, R32, R33.

| Field | Binding |
| --- | --- |
| "Changes that raise a review reason" | Two checkboxes for `changes`: "Tax residency: the tax residency of the customer is no longer what the approval was shown" (`TaxResidencyChanged`) and "Bank account name: a nominated bank account whose name does not hold the customer's name" (`BankAccountName`). Sent as the list of the ticked names, in this order; none ticked sends an empty list |
| "Review a record approved at the enhanced level every (months)" | `enhancedReviewMonths`. 1 to 120; empty: the level gives no interval |

Under the fields:

- "When a record has an interval from its rating and this one, the shorter is used."
- "The review check runs every day and reads these settings then. A shorter interval makes records due at the next check. A longer or an empty one closes no reason that is open. A change that is taken off raises no new reason and closes none."
- "A match after the approval, withdrawn evidence, a rating that left the list, an alert closed as not explained and an ended reliance arrangement raise a reason whatever is set here."
- The starting line: "A new tenant starts with both changes and 12 months."

A 400 at `errors.Review` is shown under the fields.

### Screening

Member `screening`, with its three members `connection`, `approvalWaits` and `repeatDays`. Field rules: due-diligence-screening R6, R11 to R13, R34.

| Field | Binding |
| --- | --- |
| "Screening provider" | `connection`. A select: "None" (`null`), then the names of `GET /screening-connections`. When the item names a connection that the list does not hold, it is offered too, as "<name> (not configured on this host)" |
| Under the select | For a connection of the list: "Holds what it is sent in <countryName> (<country>).", from the entry of the list, so it follows the choice before it is saved. With no `countryName`, the code alone |
| "An approval waits for a screening" | `approvalWaits`. A checkbox |
| "Screen approved customers again every (days)" | `repeatDays`. 1 to 366; empty: nobody is screened again |

The group says what three choices do, each as a notice of the tone of information, worked out from the fields as they are, before a Save:

| When | Notice |
| --- | --- |
| "None" is chosen and "An approval waits" is ticked | "With no provider, a record is approved only after a person of the firm has recorded a search of their own for every person on it." |
| "None" is chosen and the days are not empty | "With no provider nobody is screened again." |
| The connection that is not configured is chosen | "This connection is not configured on this host. No screening is asked of it, and the firm is told that it has no provider. The server takes a save only with a provider of the list or None." |

Under the fields:

- "A change holds for the next screening that is asked for. A screening that waits for its answer stays with the provider it was asked of."
- The starting line: "A new tenant starts with no provider, an approval that waits, and 30 days."

A 400 at `errors.Screening` is shown under the fields. With no connection configured on the host, the select holds "None" and the group says: "No screening connection is configured on this host."

### Identity checks

Member `identityChecks`, with its one member `connection`. Field rules: due-diligence-identity-checks R6, R13, R24.

| Field | Binding |
| --- | --- |
| "Identity check provider" | `connection`. A select: "None" (`null`), then the names of `GET /identity-check-connections`, and the item's own connection when the list does not hold it, as for the screening |
| Under the select | The country line and the notice of a connection that is not configured, as for the screening, with "No identity check is asked of it" |

Under the field:

- "With no provider, people of the firm cannot ask for an identity check on the platform. They record an electronic check that was made elsewhere as a source they type."
- "A check that waits for its answer stays with the provider it was asked of."
- The starting line: "A new tenant starts with no provider."

A 400 at `errors.IdentityChecks` is shown under the field. With no connection configured on the host: "No identity check connection is configured on this host."

### Account monitoring

Member `monitoring`, with its five members. Field rules: account-monitoring R10 to R16, R30 to R32.

Five checkboxes for `rules`, sent as the list of the ticked names in this order:

| Checkbox | Name |
| --- | --- |
| "Payer name: the payer of a deposit is not the customer" | `PayerName` |
| "Expected deposits: more came in than the record expects" | `ExpectedDeposits` |
| "In and out: money comes in and goes out within days" | `InAndOut` |
| "New payee: a withdrawal to a bank account verified days ago" | `NewPayee` |
| "Owner change: securities change their beneficial owner" | `OwnerChange` |

A table of numbers with the columns Low, Medium and High, one number per band, and one number beside it:

| Row | Binding | Limits |
| --- | --- | --- |
| "Expected deposits: alert when the deposits of 365 days pass this percent of the expected amount" | `expectedDepositsPercent`: `low`, `medium`, `high` | 100 to 1,000 |
| "In and out: days before a withdrawal that are looked at" | `inAndOutDays`: `low`, `medium`, `high` | 1 to 90 |
| "New payee: alert when a withdrawal is asked for within this many days after its bank account was verified" | `newPayeeDays`: `low`, `medium`, `high` | 1 to 90 |
| "In and out: alert when the smaller of money in and money out is at least this percent of the larger" | `inAndOutPercent`, one number for every band | 1 to 100 |

The numbers of a rule that is not ticked stay in their fields and are sent as they are: the server asks for all five members (S6). The page puts no order on the three bands of a row: which band is watched more closely is the firm's.

With no rule ticked the group says: "With no rule on, the check raises no alert. People of the firm can still raise one by hand."

Under the fields:

- "The band is that of the risk rating a customer was approved with. A customer with no approved record is watched with the numbers of High."
- "The check runs every 15 minutes and reads these settings then. A fact that was already checked is not checked again, and an alert keeps the numbers it was raised with."
- "Advisers of the firm do not read these numbers."
- The starting line: "A new tenant starts with all five rules; 200, 150 and 100 percent; 7, 14 and 30 days; 50 percent; 7, 14 and 30 days."

A 400 at `errors.Monitoring` is shown under the fields.

### Record keeping

Member `recordKeeping`, with its two members. Field rules: due-diligence-file-and-register R9, R11 to R13.

| Field | Binding | Limits |
| --- | --- | --- |
| "Keep records for (years) after the end of a business relationship" | `retentionYears` | 5 to 50 |
| "A record that is due for review is overdue after (days)" | `reviewOverdueDays` | 1 to 365 |

Under the fields:

- "The platform takes no number of years below 5."
- "Both numbers are read each time a page, a due diligence file or the register is made. A change moves the keep-until day of every customer whose relationship has ended, and writes nothing. Nothing is removed on that day."
- "A record that is overdue is said so on the due diligence file and in the register. Nothing stops because of it."
- The starting line: "A new tenant starts with 5 years and 30 days."

A 400 at `errors.RecordKeeping` is shown under the fields.

### Due diligence providers

The page `/due-diligence-providers`, with the nav item "Due diligence providers" under "Custodian". Under the heading: "Configured connections to screening providers and to identity check providers. A tenant names one of each, or none, in its due diligence settings."

Two sections, "Screening" from `GET /screening-connections` and "Identity checks" from `GET /identity-check-connections`, each a table:

| Column | Source |
| --- | --- |
| Name | `name` |
| Adapter | `adapter` |
| Country | "<countryName> (<country>)"; with no `countryName`, the code alone. The column heading has the hint "Where the provider holds what it is sent" |
| Checks | From `checks`: `null` → "No check sent yet"; `lastFailedAt` later than `lastSucceededAt` (or no success) → "Failing since <lastFailedAt>: <failure label>"; otherwise "Last answered <lastSucceededAt>". Times as BO18 |

Failure labels, for both sections: `Unreachable` "Provider not reachable", `Timeout` "Provider did not answer in time", `Unauthorized` "Provider refused the key", `Unavailable` "Provider unavailable", `BadResponse` "Answer not understood", `InvalidAnswer` "Answer cannot be stored". Any other name is shown as it came.

With no entry: "No screening connection is configured. No firm can use a screening provider; people of a firm record their own searches." and "No identity check connection is configured. No firm can ask for an identity check on the platform."

The page shows no URL, key or timeout; the server returns none. It has no action.

### The tenant pages

- `/tenants/{id}`: a button "Due diligence" beside "Compliance officers", which opens `/tenants/{id}/due-diligence`. The button "Advice" of [back-office-advice.md](back-office-advice.md) is beside it (accepted and landed 2026-12-23). The form of the page and its PUT do not change: it sends none of the six groups, so a save there leaves them as they are.
- `/tenants/new`: under the form, "A new tenant starts with no screening provider and no identity check provider, and with the starting values of the other due diligence settings. Set them under Due diligence once the tenant is made." The POST does not change.

---

## Acceptance (BO-D)

| ID | Behaviour |
| --- | --- |
| BO-D1 | `/tenants/{id}/due-diligence` opens with `GET /tenants/{id}`, `GET /screening-connections` and `GET /identity-check-connections`, shows "Due diligence settings" with the name of the Tenant as a link to its page, and the six groups in the order Risk ratings, Review, Screening, Identity checks, Account monitoring, Record keeping, each set from the item. |
| BO-D2 | The Save of a group sends `PUT /tenants/{id}` with `name` as the item gave it, `rowVersion` and the member of that group, and with every other group and every other setting of the Tenant left out or `null`. After the 204 the page reads the item again, uses its `rowVersion` for the next Save, and says "Saved." at the group. |
| BO-D3 | A 400 at the member of a group is shown at that group with the sentence of the server. A 409 is shown above the groups as "This tenant changed. Reload the page." |
| BO-D4 | A number field does not go outside its limits. A field that may be empty is sent as `null` when it is; the Save of a group is disabled while a field that may not be empty is. |
| BO-D5 | Risk ratings: the table has the rows of `riskRatings` in their order with Name, Band, "Needs the enhanced level" and "Review every (months)". "Up" and "Down" move a row, "Add rating" adds one at the end and is disabled with ten rows, "Remove" is disabled with one. |
| BO-D6 | Risk ratings: choosing a band sets the flag and the months of that row to the values of the band: Low, off and empty; Medium, off and 24; High, on and 12. |
| BO-D7 | Risk ratings: Save sends the rows in their order, each with `name`, `band`, `requiresEnhanced` and `reviewMonths`, an empty months field as `null`. |
| BO-D8 | Risk ratings: a Save that takes a name of the item off the list, a rename among them and a change of case not, sends nothing and shows the confirm step with the names taken off. "Save the list" sends the PUT. "Cancel" sends nothing and keeps the rows. |
| BO-D9 | Review: the two checkboxes follow `changes` and the months field follows `enhancedReviewMonths`. Save sends `review` with `changes` as the ticked names and `enhancedReviewMonths` as the number or `null`. |
| BO-D10 | Screening: the select offers "None" and the names of `GET /screening-connections`, with the country line of the chosen connection. Save sends `screening` with `connection` as the name or `null`, `approvalWaits` and `repeatDays` as the number or `null`. |
| BO-D11 | Screening: with "None" and a ticked "An approval waits", and with "None" and days, the group shows the notice of each. With no connection configured on the host the group says so. |
| BO-D12 | Screening and identity checks: a connection of the item that the list does not hold is offered as "<name> (not configured on this host)" and chosen when the page opens, with its notice. |
| BO-D13 | Identity checks: the select offers "None" and the names of `GET /identity-check-connections`, with the country line. Save sends `identityChecks` with `connection` as the name or `null`. |
| BO-D14 | Account monitoring: the five checkboxes follow `rules`, and the ten numbers follow the four other members. Save sends `monitoring` with all five members, `rules` as the ticked names in the order of the group, and the numbers of a rule that is not ticked as they are. With no rule ticked the group says that the check raises no alert. |
| BO-D15 | Record keeping: the two fields follow `recordKeeping`. Save sends `recordKeeping` with both numbers. |
| BO-D16 | Each group shows its sentences and its starting line. No group offers a way to run a job, to read a Customer or to see who changed a setting. |
| BO-D17 | The tenant detail page has the button "Due diligence", which opens `/tenants/{id}/due-diligence`. Its own Save sends none of the six groups, as before. The new tenant form shows its sentence, and its POST sends none of the six. |
| BO-D18 | `/due-diligence-providers` lists `GET /screening-connections` under "Screening" and `GET /identity-check-connections` under "Identity checks": Name, Adapter, Country and Checks, with the three states of Checks and the failure labels. |
| BO-D19 | With no connection of a kind, the section shows its sentence in place of the table. |
| BO-D20 | The nav has the item "Due diligence providers" under "Custodian". Another role that reaches either page of this cut is shown `/forbidden`. |

---

## Tests

The Back Office tests of `tests/Application.FunctionalTests/BackOffice` will be the executable form of the rows. The repository has no component test host, so what a page does over the interactive circuit is tested where it is worked out: in plain classes beside the pages, as `LedgerRepair` and `BrokerConnectionChoice` are. Suggested places:

| Rows | Where |
| --- | --- |
| BO-D2, BO-D7, BO-D9, BO-D10, BO-D13, BO-D14, BO-D15 | `BackOfficeApiTests.cs`: the PUT of each group, its body and what it leaves out; the two list calls |
| BO-D4 to BO-D8, BO-D11, BO-D12, BO-D14 | A test class per form model: the rows of the risk ratings with their moves, limits and band values; the names taken off, with a rename and a change of case; the options of a provider select; the notices; the body of each group |
| BO-D1, BO-D5, BO-D9 to BO-D16 | `BackOfficePageTests`, a partial file for this cut: the prerendered page over the stub, for a Tenant on the starting values and for one with its own |
| BO-D3 | `BackOfficeValidationErrorsTests.cs`: the six members of `errors` |
| BO-D17 | The page tests of the tenant detail and of the new tenant |
| BO-D18 to BO-D20 | `BackOfficePageTests`: the providers page with a connection that was never used, one that answered and one that fails; the nav; `BackOfficeForbiddenTests.cs` |

Do not re-prove here what the server decides: the limits of a member, an unknown connection, who reads `monitoring`, what a review check or a monitoring check does with a setting.

The pages are looked at in a browser before the cut lands, signed in as the SystemAdmin of the seed, on the rich seed: a Tenant on the values of the scripts; a save of each group; a rating renamed, with the confirm step; "None" as the screening provider; the providers page after the simulator answered and with the simulator stopped.

### Suggested cuts

Each a failing-tests commit and then its code. Each depends only on those before it.

| Cut | What | Rows |
| --- | --- | --- |
| 1 | The client: the six members on `TenantItem`, a PUT of one group, the two list calls | BO-D2 |
| 2 | The page Due diligence providers and its nav item | BO-D18 to BO-D20 |
| 3 | The page Due diligence settings with Screening and Identity checks; the button and the sentence on the tenant pages | BO-D1, BO-D3, BO-D4, BO-D10 to BO-D13, BO-D17 |
| 4 | Risk ratings with the confirm step, and Review | BO-D5 to BO-D9 |
| 5 | Account monitoring and Record keeping; the sentences of every group | BO-D14 to BO-D16 |

### Found while building

- **The cuts were built as suggested**, each a commit of failing tests and then its code. The forbidden cases of BO-D20 passed from their first run: the host sends another role to `/forbidden` on every route.
- **Each group reads a member the item leaves out as the starting values**, so a form is never empty. A SystemAdmin always gets all six members (tenants R25 to R30, account-monitoring R33).
- **"Saved." stays at a group until its next Save**, even after a field of the group is changed. It says that the last Save of the group answered 204. It does not say that the fields still hold what is stored.
- **A number that no longer fits its limits is brought within them by the page.** That covers a number typed into the field and one that leaves the form. So the page sends no number outside its row's limits (S5), and the server's limits stay the server's.
- **In the browser** the page was looked at on the AppHost, signed in as the SystemAdmin of the seed on Demo Advisory 2. That Tenant has the values the scripts gave it: `simulator` for both providers and the starting values of the rest. A Save of each group with the values as they were answered 204 and said "Saved.". "High" renamed to "High risk" showed the confirm step with "Taken off the list: High.", and "Cancel" kept the rows. A change of case only, "HIGH" and then "High", saved at once. A band chosen on a new row set the flag and 12 months. "None" as the screening provider showed both of its notices, and was not saved. Nothing of the Tenant changed. On the providers page both connections said "No check sent yet" at first, since no check had been sent on this database. After an "Ask again" in the Adviser Portal the screening connection said "Last answered". With the simulator stopped and one more "Ask again", it said "Failing since …: Provider did not answer in time". When the simulator started again it said "Last answered". The identity check connection stayed at "No check sent yet".

---

## Where the code and its tests are

The code is under `src/BackOffice/`, the tests under `tests/Application.FunctionalTests/BackOffice/`. The page tests render a page over the stub `StubApi` of `BackOfficePageTests`, whose tenant item carries the six members through `WithDueDiligence`.

| Part | Code | Tests |
| --- | --- | --- |
| The calls and the models (BO-D2, BO-D18) | `IPlatformApi.cs`, `PlatformApi.cs` (`UpdateTenantDueDiligenceAsync`, `ListScreeningConnectionsAsync`, `ListIdentityCheckConnectionsAsync`), `PlatformModels.cs` | `BackOfficeApiTests.cs` |
| The providers page and its nav item (BO-D18 to BO-D20) | `Components/Pages/DueDiligenceProviders.razor`, `DueDiligenceText.cs`; `Components/Layout/MainLayout.razor` | `DueDiligenceTextTests.cs`, `BackOfficeDueDiligenceTests.cs`, `BackOfficeForbiddenTests.cs` |
| The page, its reads and a Save (BO-D1 to BO-D4, BO-D16) | `Components/Pages/TenantDueDiligence.razor`, `DueDiligenceSave.cs`, `DueDiligenceLimits.cs` | `DueDiligenceProviderFormTests.cs` (`DueDiligenceSaveTests`), `BackOfficeValidationErrorsTests.cs`, `BackOfficeDueDiligenceTests.cs` |
| Risk ratings and Review (BO-D5 to BO-D9) | `RiskRatingsForm.cs`, `ReviewForm.cs`, `NamedChoice.cs` | `DueDiligenceRatingsFormTests.cs`, `BackOfficeDueDiligenceTests.cs` |
| Screening and Identity checks (BO-D10 to BO-D13) | `ProviderChoice.cs`, `ScreeningForm.cs` | `DueDiligenceProviderFormTests.cs`, `BackOfficeDueDiligenceTests.cs` |
| Account monitoring and Record keeping (BO-D14, BO-D15) | `MonitoringForm.cs` | `DueDiligenceMonitoringFormTests.cs`, `BackOfficeDueDiligenceTests.cs` |
| The tenant pages (BO-D17) | `TenantDetail.razor`, `TenantNew.razor` | `BackOfficeDueDiligenceTests.cs` |

---

## Points confirmed

Each point states the recommendation, which the sections above are written by, and the alternative. All twelve were confirmed as recommended on 2026-12-18.

1. **One spec for the six settings and the two lists.** Recommended: the six are members of one item, written by one route under one permission, and a SystemAdmin who takes on a firm sets them in one sitting; the lists are what two of the selects read. The Adviser Portal needed nine specs because each server item brought pages of its own; here each brings one group of a form. Alternatives: a spec per server item, six small files that each restate S1 to S7; or rows straight into [back-office.md](back-office.md), as the valuation runs were written.
2. **A page of its own.** Recommended: `/tenants/{id}/due-diligence`. The tenant detail page holds the name, the currency, the custody modes, the broker, the firm details and reserved compliance in one form with one Save; six more groups with a table of ratings and ten numbers would make it a form nobody reads to the end, and one Save would write things the person did not look at. The configuration page holds grants, accounts and runs, which are rows with their own routes, not members of the tenant item. Alternatives: the six groups on the tenant detail page, as the custody modes and the firm details are; or on `/tenants/{id}/config`.
3. **One Save per group.** Recommended: the server takes each member alone and answers for it at its own place of `errors`; a group that is sent is a group that is written, and a sent list of ratings is deleted and written again (due-diligence-decision R24). A person who changes the years of retention then writes two numbers. Alternative: one Save for the page, which sends all six on every save.
4. **Reserved compliance stays on the tenant page.** Recommended: it landed there on 2026-12-17 with its sentence and its 400 (BO39), and it says who decides, not what the firm's programme says. The new page links to it. Alternative: move the group to the new page as a seventh, and change BO39 and BO40.
5. **The new tenant form sends none of the six, and says so.** Recommended: a firm's settings are entered when the firm's programme is in hand, which is rarely the minute the Tenant is made, and the server gives every group a starting value. The sentence is there because two of the starting values are "no provider" (found while writing, below). Alternative: the two provider selects on the create form, as the broker connection is.
6. **A confirm step when a name leaves the list of ratings.** Recommended: it is the one save of this page that the firm cannot take back (found while writing, below), and a rename looks harmless. The step names the names. No other save of the page has one, as no run form of the Back Office has one. Alternatives: no step and a sentence under the table only; or no rename and no removal on the page at all, which leaves both to Scalar.
7. **Choosing a band sets the flag and the months beside it.** Recommended: the server does the same for a member that is left out (due-diligence-enhanced R33, due-diligence-review R31), and the page always sends every member (S6), so without this a new rating of the band High would be saved as not needing the enhanced level unless the person thinks of it. Alternative: the band changes nothing else, and a new row starts not ticked and empty.
8. **The page says what a choice does, and judges none.** Recommended: three notices on the screening group and one on monitoring, each a consequence that the Feature Specs state and that the fields do not show: no provider with a waiting approval, no provider with a repeat, a connection that is not configured, no rule. No notice says that a number is too high or too low, and no order is put on the bands: the numbers are the firm's (roadmap P10). Alternative: no notice, and the sentences under the fields only.
9. **One page for both kinds of provider.** Recommended: "Due diligence providers" with two tables. The two lists have the same shape and no feed of records under them, so two pages would be two short tables each behind a nav item. Alternatives: a page per party role, "Screening" and "Identity checks", as Broker and Custodian are; or two sections on the settings page of every Tenant, which repeats a platform fact per firm.
10. **A starting line under each group.** Recommended: a SystemAdmin who is asked "what did we start with" reads it on the page, and the line says each time that the value is no rule of law (due-diligence-review R32, account-monitoring R31, due-diligence-file-and-register R12). Alternative: no line; the values are in the Feature Specs.
11. **No "Reset to the starting values" action.** Recommended: it would be a second way to take ratings off the list, and the line of point 10 lets a person type them. Alternative: a button per group.
12. **No glossary term.** The page uses the terms that exist: risk rating, screening connection, identity check connection, review reason, monitoring rule, keep-until day, overdue for review.

### Found while writing

- **A rating that is renamed or removed marks every record that carries it, for good.** The review check compares the name an approval kept with the names of the list (due-diligence-review R15). A name that is gone raises `RiskRatingNotOnList` on each such record at the next check, and the record loses its scheduled review (R10). The reason has the number of the approved submission as its fact key, is raised once for the life of the record and is closed by no check (R6, R19): putting the name back before the next daily check, at 16:00 UTC, avoids it, and putting it back later does not close what was raised. A person of the firm can also start a check of one record at any time (R21). So "High" renamed to "High risk" puts every Customer of that rating on the firm's review list. A change of case only is no removal.
- **A Tenant made in the Back Office has no screening provider and an approval that waits.** `Tenant.Create` gives no connection, `approvalWaits` `true` and 30 days (due-diligence-screening R6), and no identity check connection (due-diligence-identity-checks R6). The scripts gave every Tenant that existed then the connection `simulator` for both. So in a firm made since, every approval needs an own search for each person on the record (R34), "Ask for a check" answers that the firm has no provider, and nobody is screened again, until a SystemAdmin writes the two settings through Scalar. This cut is where that gets a page.
- **A connection that is no longer configured cannot be saved again.** A write of `screening` or of `identityChecks` that names a connection the host does not configure is refused (`Unknown screening connection.`), also when it is the one the Tenant already holds. So for such a Tenant the days and the waiting cannot be changed without choosing a provider of the list or "None". The scripts' `simulator` is such a name on a host that configures no simulator.
- **`PUT /tenants/{id}` has no way to write a group without the name.** The validator asks for `name` on every PUT. The page sends the name it read, and the `rowVersion` keeps it from undoing a rename made elsewhere: that PUT answers 409.
- **Nothing says who changed a setting, or what it was before.** The row of the Tenant keeps its last writer and the time, and the item returns neither. What was decided keeps its own values: an approval the name and the band of its rating (due-diligence-decision R25), an alert the numbers it was raised with (account-monitoring R8). The numbers of a past day are not kept anywhere.
- **The firm reads its settings and writes none.** A TenantAdmin and a ComplianceOfficer see the ratings, the provider and its country, the review settings and the record keeping on their own tenant item, and the monitoring numbers when they hold the compliance permissions. Each Feature Spec calls the values "the firm's own programme", and only the platform team can change them.
- **The server puts no order on the bands.** A Tenant may be given a High that is watched less closely than its Low. The page does not say so (point 8).
- **A SystemAdmin cannot see whether the three jobs run.** The time of the last review check is on a record, and the time through which the facts were checked is on the account activity of a Customer; a SystemAdmin reads neither. The providers page shows the last send of a connection, which is the nearest thing.

---

## Still open

- The settings of a firm, written by the firm in the Adviser Portal. It needs a permission and a route that a person of the firm may call, so it is a Feature Spec first.
- A history of the settings.
- A view of the jobs `screening-repeat`, `due-diligence-review` and `account-monitoring` for a SystemAdmin, across Tenants.
- Which Tenants name a connection, and what waits on it.
- A rename of a risk rating that keeps the records that carry it. It is a server change: an approval keeps the name as text.
- A write of the other two screening values for a Tenant whose connection is no longer configured.
- "Your details" in the Customer Portal for a Customer that is a company or a trust ([kyc-roadmap.md](../roadmaps/kyc-roadmap.md) §9.1). It is the last thing the order owes, and it is not a Back Office page.

---

## Changes to other docs

Made on 2026-12-18, when this file was accepted. The rows of the landing are made with the code. The row of this file in [README.md](README.md), the index, and the rows of [kyc-roadmap.md](../roadmaps/kyc-roadmap.md) that say whether a spec exists were written with this file.

| Doc | Change |
| --- | --- |
| [back-office.md](back-office.md) | "Current slice": the due diligence settings of a Tenant and the providers page, with this file as the contract. Routes: the two new paths. A section "Due diligence settings" that points here (BO-D1 to BO-D20). "Later slices": the bullet of the other settings leaves. Front matter. History row |
| [README.md](README.md) | The row of this file: accepted |
| [features/tenants.md](../features/tenants.md) | §9: the Back Office writes R25 to R30 on the page of this file. History row |
| [features/due-diligence-decision.md](../features/due-diligence-decision.md), [features/due-diligence-enhanced.md](../features/due-diligence-enhanced.md) | §9 and "Still open" of each: the form of the risk ratings is this file |
| [features/due-diligence-screening.md](../features/due-diligence-screening.md), [features/due-diligence-identity-checks.md](../features/due-diligence-identity-checks.md) | §9 and "Still open" of each: the setting of a Tenant and the list of connections are this file |
| [features/due-diligence-review.md](../features/due-diligence-review.md), [features/account-monitoring.md](../features/account-monitoring.md) | §9 and "Still open" of each: the settings of a Tenant are this file |
| [features/due-diligence-file-and-register.md](../features/due-diligence-file-and-register.md) | R51: the Back Office writes `recordKeeping` on the page of this file. "Still open". History row |
| [adviser-portal-due-diligence.md](../adviser-portal/adviser-portal-due-diligence.md) and the specs of the enhanced level, the screening, the review, the identity checks, account monitoring and the file | "Out" and "Still open" of each: the Back Office form is this file |
| [kyc-roadmap.md](../roadmaps/kyc-roadmap.md) | §9.1, Q19 and the last paragraph of §9.2: accepted |
| [docs/README.md](../README.md), [function-plan.md](../function-plan.md) | "Current work" names this file as open |

---

## History

What changed in this file after it was written. The text of each change is in git.

| Date | Change |
| --- | --- |
| 2026-12-18 | Accepted. The twelve points confirmed as recommended; "Changes to other docs" made. Not landed |
| 2026-12-18 | Landed as written, in five cuts. "Found while building" and "Where the code and its tests are" added. The pages were looked at in a browser on the AppHost, signed in as the SystemAdmin of the seed |
| 2026-12-23 | "The tenant pages": the button "Advice" of [back-office-advice.md](back-office-advice.md) is beside "Due diligence". No rule changed. Accepted, not landed |
| 2026-12-23 | The button "Advice" landed. No rule changed |
