---
title: Adviser Portal — Screening pages
status: accepted
language: en
created: 2026-12-17
updated: 2026-12-18
related:
  - README.md
  - frontend-conventions.md
  - adviser-portal-due-diligence.md
  - adviser-portal-due-diligence-enhanced.md
  - adviser-portal-nav-groups.md
  - adviser-portal-dashboard-work-first.md
  - adviser-portal-page-structure.md
  - adviser-portal-page-pass.md
  - ../roadmaps/kyc-roadmap.md
  - ../features/due-diligence-screening.md
  - ../features/due-diligence-decision.md
  - ../features/due-diligence-enhanced.md
  - ../features/due-diligence-entities.md
  - ../features/compliance-role.md
  - ../features/bff-adviser-portal.md
  - ../features/tenants.md
  - ../known-issues/four-eyes-rule-separates-accounts.md
  - ../glossary.md
---

# Adviser Portal — Screening pages

Portal cut for the screening of the parties of a due diligence record, and for the hits a person decides. It is the second of the nine portal specs of [kyc-roadmap.md](../roadmaps/kyc-roadmap.md) §9.2, and it draws roadmap item **KY6**. It consumes [features/due-diligence-screening.md](../features/due-diligence-screening.md), accepted and landed (2026-12-15). Backend contracts live in that Feature Spec. This file owns the page scope, the field bindings, the words and the acceptance rows `SC` in the Adviser Portal.

Since KY6 a submit asks for a screening of each party, and an approval is refused while a hit is not decided. No page shows a screening or a hit, so a record with a hit waits until someone calls the API. A firm with no provider needs an own search before each approval, and no page records one.

It needs **one server change**, in "Server part": the prefix `/screening-hits` on the allow-list of this portal's BFF. No route, table, permission or problem code.

**Status is `accepted`** (2026-12-17), and it landed on 2026-12-17. The twelve points of "Points confirmed" were confirmed as recommended on 2026-12-17, and the changes of "Changes to other docs" were made when it was accepted. No mockup was drawn for it: the pages are looked at in a browser before the cut lands ("Tests").

Nothing on a page of this cut says that a Customer "is" a politically exposed person, "is sanctioned" or "is clear" (due-diligence-screening R32; roadmap P9). A page says what a list returned and what a person of the firm decided, with their name and the day.

Backend prerequisites (landed):

- `screening` on the staff read, `screened` on each decision and the two indicators (due-diligence-screening R38, R39, R41).
- `GET …/due-diligence/screening` and `…/screenings` (R42, R43).
- `POST …/parties/{partyId}/screenings` and `…/screenings/request` (R12, R15).
- `POST …/hits/{hitId}/match`, `/dismiss`, `/confirm`, `/reopen` (R25 to R31).
- `GET /screening-hits` (R44).
- `screening` on the tenant item, with the country of the provider (R46).
- The problem code `due_diligence_not_screened`, and the case of `errors.Level` of R35.

Session stays the BFF cookie. All calls go through `/api`.

---

## Current slice

**In**

- A nav group **Compliance**, with its first item, **Screening hits** (`/screening-hits`): the hits of the firm, with a count of those that are not decided.
- A line for that count in "Waiting for someone" on the Dashboard.
- On the tab Due diligence: the state of the screening on the status card, for everyone who reads the record; for a holder of the compliance permissions also the hits to decide and a link to the screening of the record.
- A page under the tab, **Screening** (`/customers/:id/due-diligence/screening`), for a holder of the compliance permissions: the provider, each party with what was screened and what came back, its hits with the four actions, "Ask again", and every screening of the record.
- A form as a page for an own search.
- On the decision card: what holds the approval, said before the form is sent; the match as a politically exposed person; `screened` on a decision; the two indicators.
- The server part.

**Out**

- The screening settings of a Tenant. A SystemAdmin writes them; the Back Office form is [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) (accepted and landed 2026-12-18). The pages show what the tenant item carries.
- `GET /screening-connections`. It is the Back Office's, on the page "Due diligence providers" of the same file.
- Anything for an Adviser beyond the state of the screening. An Adviser reads that an answer is there and not what it says (R41).
- A notice, an email, a reminder.
- A page that reads again by itself while a screening waits (point 9).
- The Customer Portal. A Customer reads nothing of this (R45).

---

## Routes

Routes in **bold** are new.

| Path | Who | Notes |
| --- | --- | --- |
| **`/screening-hits`** | A holder of the compliance permissions | The hits of the firm |
| **`/customers/:id/due-diligence/screening`** | The same | The screening of one record |
| **`/customers/:id/due-diligence/parties/:partyId/screenings/new`** | The same | Record an own search |
| `/customers/:id/due-diligence` | as today | The state on the status card; the decision card |
| `/customers/:id/due-diligence/submissions/:number` | as today | `screened` on the decision |
| `/dashboard`, the shell | as today | The line of "Waiting for someone", the group and the count of the nav |

- "A holder of the compliance permissions" is a caller whose `compliancePermissions` on `GET /users/me` is `true`: a ComplianceOfficer, and a TenantAdmin of a Tenant that does not reserve compliance (compliance-role R15, R24). The route gate asks that and not the role.
- A caller without them who opens `/screening-hits` sees `/forbidden`. One who opens either route under a Customer sees the tab Due diligence (page structure PS6).
- The two routes under a Customer show the header of the Customer and the tabs with Due diligence current, and the nav item Customers is current (PS34), as the page of a document does. On `/screening-hits` the item Screening hits is current.
- A party id the record does not have shows "Not found" under the header of the Customer.

---

## Session

Unchanged. A ComplianceOfficer opens the three new routes; they join the routes of compliance-role R23.

---

## Calls

`C` stands for `/users/customers/{customerId}`.

| Call | When | Notes |
| --- | --- | --- |
| `GET C/due-diligence` | The tab, as today; the Screening page; the form of an own search | `screening`; the names of the parties; the `rowVersion` of the record |
| `GET C/due-diligence/screening` | The Screening page | For a holder only. The tab does not send it |
| `GET C/due-diligence/screenings?page=&pageSize=20` | The Screening page, when "All screenings" is opened | Newest first |
| `POST C/due-diligence/parties/{partyId}/screenings/request` | "Ask again" | With the `rowVersion` of the record |
| `POST C/due-diligence/parties/{partyId}/screenings` | Save on the form of an own search | With the `rowVersion` of the record |
| `POST C/due-diligence/hits/{hitId}/match`, `/dismiss`, `/confirm`, `/reopen` | The actions on a hit | Each with the `rowVersion` of the hit |
| `GET /screening-hits?status=&kind=&page=&pageSize=20` | The list | Needs the BFF prefix of "Server part" |
| `GET /screening-hits?status=Open,NotAMatchProposed&pageSize=1` | The shell, for a holder only | Its `totalCount` is the count of the nav and of the Dashboard line |
| `GET /countries` | The form of an own search | The country of a hit a person found |

Nothing of a screening or a hit is written to `localStorage`, `sessionStorage`, an address or the console (DB1, DB3 of [adviser-portal-due-diligence.md](adviser-portal-due-diligence.md)).

---

## Words and tones

| Value | Word | Tone | Why this tone |
| --- | --- | --- | --- |
| `screening.state` `NotAsked` | Not asked for | `neutral` | Nothing was asked of anyone |
| `screening.state` `Waiting` | Waiting for an answer | `neutral` | It waits for the provider, not for a person |
| `screening.state` `Answered` | An answer is there | `neutral` | It says nothing about what the answer holds |
| A hit `Open` | To decide | `attention` | It waits for a person of the firm |
| A hit `NotAMatchProposed` | Not a match, to confirm | `attention` | It waits for a second person |
| A hit `NotAMatch` | Not a match | `neutral` | Two people said so |
| A hit `Match` | Marked as a match | `neutral` | One person said so. It is a statement, not a finding (point 6) |
| `kind` `PoliticallyExposedPerson` | Politically exposed person | | |
| `kind` `Sanctions` | Sanctions | | |
| A screening `Provider` | Provider | | |
| A screening `OwnSearch` | Own search | | |
| `trigger` `Submission` | When the record was submitted | | |
| `trigger` `Repeat` | Repeat | | |
| `trigger` `Request` | Asked for by <name> | | |
| An action `Matched` | Marked as a match | | |
| An action `Dismissed` | Proposed as not a match | | |
| An action `Confirmed` | Confirmed as not a match | | |
| An action `Reopened` | Reopened | | |
| `indicators` `PoliticallyExposedPersonMatch` | A hit as a politically exposed person is marked as a match | | |
| `indicators` `SanctionsMatch` | A hit on a sanctions list is marked as a match | | |

- The state of a screening is a line of text, not a badge: "Screening: an answer is there". The status of a hit is a badge.
- A failure of a send, from `lastFailure`: `Unreachable`, `Timeout` and `Unavailable` read "the provider could not be reached"; `Unauthorized` "the provider refused the platform's key"; `BadResponse` and `InvalidAnswer` "the provider's answer could not be read". The page shows no text of a provider: the read carries none (R19).
- A score is shown as the provider gave it, "Score 40 of 100", with no colour and no word for high or low. A hit of an own search has none (R8, R24).
- The name of a party is its legal name from the staff read, found by the id of the party. The name of a hit is the name of the list entry, and the two are never shown as one: a hit reads "List entry: Sam Rivers".
- An action with no person, which the platform wrote when an entry changed (R31), reads "Reopened by the platform on <instant>" with its note.

---

## The tab Due diligence

### The status card

One row joins the card, under the level.

| Caller | Shows | From |
| --- | --- | --- |
| Everyone | "Screening: <state>" | `screening.state` |
| A holder | After the state: "<n> hits to decide", in the tone `attention`, when `hitsToDecide` is above 0; "Marked as a match: <kinds>" when `matches` is not empty; and the link "Screening", which opens the Screening page | `screening.hitsToDecide`, `matches` |
| Everyone else | Nothing more, and no link. The read leaves the three fields out, and the page draws no placeholder for them (R41) | |

- With no record the row is not shown.
- While `state` is `Waiting`: "The answer comes within a few minutes. Open this tab again to see it."
- While `state` is `NotAsked` and the tenant item's `screening.connection` is `null`, for a holder: "Your firm has no screening provider. Record your own search on the Screening page."

### The decision card

For a holder, from `screening` of the record read and the `level` and `enhanced` of the record. The card says what holds the approval before it is sent. The server still decides.

| Case | Sentence | "Approve" |
| --- | --- | --- |
| `hitsToDecide` above 0 | "<n> hits are not decided. Decide them on the Screening page." with the link | Disabled |
| `screened` `false`, `hitsToDecide` 0 and `approvalWaits` `true` | "No screening answer covers every party yet. Wait for the answer, or record your own search on the Screening page." with the link | Disabled |
| `screened` `false`, `hitsToDecide` 0 and `approvalWaits` `false` | "No screening answer covers every party yet. Your firm's setting lets you approve before it; the decision keeps that no answer was there." | Enabled |
| `matches` names `PoliticallyExposedPerson`, and `level` is `Standard` or `enhanced.circumstances` does not name `PoliticallyExposedPerson` | "A hit as a politically exposed person is marked as a match. The record is approved only at the enhanced level with that circumstance. Return it so that it is prepared so." | Disabled |
| `matches` names `Sanctions` | "A hit on a sanctions list is marked as a match, and the customer is restricted. An approval lifts no restriction." | Enabled |

- The first case that applies of the first three is shown; the last two are shown beside it when they apply.
- "Decline" and "Return to preparation" are never disabled by a screening (R34).
- A 400 `due_diligence_not_screened` that still comes shows its `detail` over the card and reads the record again. A 400 `errors.Level` is shown under the level, as [adviser-portal-due-diligence-enhanced.md](adviser-portal-due-diligence-enhanced.md) has it.

### A decision

- The lines of a decision gain "Screened at the decision: yes" or "no", from `screened`; no row when it is `null`, which is a decision from before KY6 (R39). It is shown to everyone who reads the decision.
- The two indicators are among "What the platform held at the decision", for a caller the read returns them to.
- The same on the page of a submission.

### Level of due diligence

The two indicators are lines of the row "The platform holds", for a caller the read returns them to. Under `PoliticallyExposedPersonMatch`: "This one is more than a fact to look at: the record is approved only at the enhanced level with the circumstance of a politically exposed person." (R38).

---

## The Screening page

`/customers/:id/due-diligence/screening`. It reads the record and the screening read. Top to bottom: the provider, one block for each party, "All screenings".

### The provider

| Shows | From |
| --- | --- |
| "Provider: <connection>. It holds what it is sent in <countryName>." or "Your firm has no screening provider. Record your own search for each party." | `provider` |
| "An approval waits for a screening answer." or "An approval may come before the screening answer." | `approvalWaits` |
| "An approved record is screened again every <n> days." or "An approved record is not screened again by itself." | `repeatDays` |
| "What is sent: the name and the date of birth of each party. Nothing else." | Fixed (R18) |
| "A SystemAdmin writes these settings for your firm." | Fixed |

### A party

One block for each entry of `parties`, in the order of the read. The title is the legal name of the party.

| Row | From | Notes |
| --- | --- | --- |
| State | `screened` | "Screened" when `true`. Otherwise the first that applies: "<n> hits to decide"; "Waiting for an answer"; "No screening covers the name and the date of birth on the record." |
| Under due diligence | `underDueDiligence` | Only when `false`: "Not under due diligence. The platform screens this party only when a person asks." (due-diligence-entities R32) |
| The screening that covers | `covering` | "Screened as <name>, born <dateOfBirth>." Then, for `Provider`: the trigger, "answered <instant>", "reference <reference>". For `OwnSearch`: "Own search by <name> on <searchedOn>" and the text of `searched` |
| More hits | `covering.moreHits` | "The provider had more hits than the 50 it returned." |
| The screening that waits | `pending` | "Asked for <instant>." With `attempts` above 0 and a `lastFailure`: "Tried <n> times, last on <instant>: <failure>. The platform tries again by itself." |
| Actions | | "Ask again" and "Record your own search" |

- **"Ask again"** is shown when `provider` is not `null` and `pending` is `null`. It asks for confirmation ("A new screening of <name>, born <date>, is sent to the provider."), then sends `POST …/screenings/request` with the `rowVersion` of the record. A 400 `errors.Screening` or `errors.Party` shows the server's sentence. A 409 shows the conflict notice and reads the record and the screening again.
- **"Record your own search"** opens the form. It is shown for every party, with or without a provider.
- A party with no family name or no date of birth shows neither action, and: "Add the name and the date of birth to the record first." (R10).

### The hits of a party

Under the block of the party, each hit as a card, in the order of the read: those that are not decided first.

| Shows | From |
| --- | --- |
| The kind, and the status badge | `kind`, `status` |
| "List entry: <name>", "born <dateOfBirth>", the country | `name`, `dateOfBirth`, `countryName` |
| "List: <listName>" | `listName` |
| The detail | `detail` |
| "Score <n> of 100, as the provider gave it." | `score`, when not `null` |
| "From the provider" or "From an own search" | `source` |
| "First seen <instant>. Last seen <instant>." | `firstSeenAt`, `lastSeenAt` |
| "The provider's latest answer no longer returns this entry." | `inLatestAnswer` `false` |
| "This match set the restriction on the customer." with a link to the section Restriction of the tab | `restriction`, when not `null` |
| The actions taken, oldest first: the word, by whom, when, and the note | `actions` |

Beside the name of the party in the card, for comparison: "On the record: <legal name>, born <date of birth>." The page puts the two side by side and compares nothing (R8).

**The actions on a hit**, by its status. Each opens a dialog with a note and sends the `rowVersion` of the hit.

| Status | Button | Dialog | Route |
| --- | --- | --- | --- |
| `Open` | "This is a match" | The note is required: "What you found." The sentence of the kind, below | `/match` |
| `Open` | "Not a match" | The note is required: "Why the entry is not this person." Then: "A second person confirms it. Until then the hit holds an approval." | `/dismiss` |
| `NotAMatchProposed` | "Confirm: not a match" | The note is optional | `/confirm` |
| `NotAMatchProposed` | "This is a match" | As above | `/match` |
| `NotAMatchProposed`, `NotAMatch`, `Match` | "Reopen" | The note is required. "The hit is to decide again and holds an approval again." For a `Sanctions` match also: "Reopening lifts no restriction." | `/reopen` |

- **The sentence of a match.** For `PoliticallyExposedPerson`: "You are stating that this list entry is <party>. The record is then approved only at the enhanced level, with the circumstance of a politically exposed person." For `Sanctions`: "You are stating that this list entry is <party>. The customer is restricted at once: no new Custodial account, receipt, buy order, rebalance or transfer in. The platform freezes nothing and reports nothing. What must be frozen and what must be reported is your firm's duty." (R35, R36).
- **The second person.** When the signed-in person is the one of the latest `Dismissed` action, by id, "Confirm: not a match" is not shown, and in its place: "You proposed this. Another person confirms it." (R28). The page compares two logins, as the server does ([known issue](../known-issues/four-eyes-rule-separates-accounts.md)).
- A 400 `errors.Note` is shown in the dialog. A 400 `errors.Status` shows the server's sentence and reads the screening again. A 409 `stale_row_version` shows the conflict notice, reads the screening again and sends nothing again.
- After an action the page reads the screening, the record and the count of the nav again; after a match of the kind `Sanctions` also the Customer item, so that the badge "Restricted" shows.
- A hit can be decided while the record is in any status, also while it is submitted (R30). The page says nothing about the status of the record here.
- A party with no hit shows "No hit."

### All screenings

A section that is closed when the page opens. Opening it sends `GET …/screenings` and shows a table, newest first, with the pager: Asked for (`requestedAt`, or `searchedOn` for an own search); Party; Kind and trigger; Screened as (the name and the date of birth it kept); Status ("Waiting" or "Answered <instant>"); Reference; Results. Under a row, its results: for each the kind, the name, the date of birth, the country, the list, the detail and the score, as that answer carried them (R43). A row whose `coversParticulars` is `false` reads "for a name or a date of birth that was changed since".

---

## The form of an own search

`/customers/:id/due-diligence/parties/:partyId/screenings/new`. It reads the record. It returns to the Screening page.

| Field | Control | Sent as |
| --- | --- | --- |
| What you searched | A text area, required, at most 1,000 characters. "The sources and the terms." | `searched` |
| Searched on | A date input, opened on today's date of the browser | `searchedOn` |
| What you found | A list of 0 to 20 entries, each added with "Add an entry" and taken out with "Remove" | `hits` |

An entry:

| Field | Control | Notes |
| --- | --- | --- |
| Kind | Two radio buttons, "Politically exposed person" and "Sanctions" | Required |
| Name | An input, at most 200 characters | Required. "As the list or the source gives it." |
| List or source | An input, at most 200 characters | Required |
| What it says | A text area, at most 1,000 characters | Required |
| Date of birth | A date input | Optional |
| Country | A select from `GET /countries` | Optional |

- Over the buttons, the statement that is kept: "You are stating that you searched for <legal name>, born <date of birth>, on <day>, and found <n entries / nothing>." The name and the date are those of the record read.
- Under it: "The platform records your statement. It does not check that a search was made. Each entry becomes a hit to decide." (R15).
- With no entry the form can be saved: a search that found nothing is a screening that covers the party.
- The body carries `rowVersion` of the record read. A 409 means the record was written since: "The record changed. Check the name and the date of birth below, then save again." The form reads the record again, keeps what was typed and sends nothing by itself.
- A 400 is shown at its field (`errors.Searched`, `errors.SearchedOn`, `errors.Hits`, `errors.Party`).

---

## The hits of the firm

`/screening-hits`, from `GET /screening-hits`. The title is "Screening hits".

| Column | From | Notes |
| --- | --- | --- |
| Customer | `customer` | The name, a link to the Screening page of that Customer |
| List entry | `name`, `dateOfBirth` | |
| Kind | `kind` | |
| List | `listName` | |
| Status | `status` | A badge |
| First seen | `firstSeenAt` | |
| Last seen | `lastSeenAt`, `inLatestAnswer` | "no longer returned" under the instant when `inLatestAnswer` is `false` |

Two filters, each kept in the address, in the row of filters of the portal:

| Filter | Control | Address | Sent |
| --- | --- | --- | --- |
| Status | A select: To decide; Not a match, to confirm; Not a match; Marked as a match; All | `status=` with `ToDecide`, `NotAMatchProposed`, `NotAMatch`, `Match` or `All` | `status=Open,NotAMatchProposed`; the name; no parameter for All |
| Kind | A select: All; Politically exposed person; Sanctions | `kind=` | `kind=` |

- The list opens on "To decide", which is also what an address with no status, or with a value the select does not have, shows. So the link of the nav and of the Dashboard lists what the count counted.
- The list has no action. A hit is decided on the Screening page of its Customer, with the party and the record beside it.
- A list with no row under "To decide" and no other filter reads "No hit waits for a decision."; under another filter "No hit matches these filters." and "Clear filters".
- The pager of the portal, 20 to a page. The server orders the list: the one seen first at the top.

---

## The nav and "Waiting for someone"

- **A new group, Compliance**, id `compliance`, after "Customers and accounts" and before "Trading". Its first item is **Screening hits**, `/screening-hits`, for a holder of the compliance permissions. The table of [adviser-portal-nav-groups.md](adviser-portal-nav-groups.md), "Groups", gains the group and the item when this file is accepted.
- **The item shows a count**: the `totalCount` of `GET /screening-hits?status=Open,NotAMatchProposed&pageSize=1`, on the fill `count`, only when above 0. It is the fifth count of the shell, and a folded group Compliance shows it.
- A caller without the compliance permissions sees neither the item nor, while it has no other item, the group, and the shell sends no such call.
- **"Waiting for someone" gains a line**, second in the panel, after Due diligence:

| Line | Words | Count | Link | Who |
| --- | --- | --- | --- | --- |
| Screening hits | to decide | The count of the nav item | `/screening-hits` | A holder of the compliance permissions |

- The rules of the panel hold for the line as written. The sum beside the title adds five counts.
- The count includes the hits that the signed-in person proposed as not a match, which a colleague confirms.
- A ComplianceOfficer has no Dashboard and sees the count on the nav only.

---

## Server part

One change, to the Feature Spec that owns the rule, made in place when this file was accepted.

### S1. The prefix `/screening-hits`

[bff-adviser-portal.md](../features/bff-adviser-portal.md) R20 and §8.3: the allow-list of the Adviser Portal BFF gains `/screening-hits` (`GET`; `due-diligence.screen`; due-diligence-screening R44). The list of the firm's hits and the two counts call it. due-diligence-screening §8 left the prefix to this cut. The Customer Portal BFF does not gain it.

Test, written first, in `Bff/BffApiTests`: a signed-in session is proxied to `GET /screening-hits`, and the same path on the Customer Portal BFF answers 404.

---

## Acceptance (SC)

| ID | Behaviour |
| --- | --- |
| SC1 | The nav shows the group Compliance after "Customers and accounts", with the item Screening hits, to a caller whose `compliancePermissions` is `true`, a ComplianceOfficer among them. An Adviser, and a TenantAdmin of a Tenant that reserves compliance, see neither, and `/screening-hits` shows `/forbidden` for them. |
| SC2 | The item shows the `totalCount` of `GET /screening-hits?status=Open,NotAMatchProposed&pageSize=1` when it is above 0, and a folded group shows it. The shell sends the call for a holder and for no other caller. "Waiting for someone" has the line Screening hits second, with that count and the link, and the sum of five counts. |
| SC3 | `/screening-hits` lists the hits with the columns of "The hits of the firm". It opens on "To decide" and sends `status=Open,NotAMatchProposed`. The two filters are kept in the address and sent as written; a change of a filter opens page 1. The name of a Customer opens the Screening page of that Customer. The list has no action. |
| SC4 | The status card of the tab shows "Screening: <state>" to everyone who reads a record. A holder also sees the hits to decide, the kinds marked as a match and the link "Screening". Another caller sees no count, no kind and no link, and the page draws no placeholder. With no record the row is not shown. |
| SC5 | The tab sends no call of the screening read, for any caller. The Screening page sends it, and sends `GET …/screenings` only when "All screenings" is opened. |
| SC6 | `/customers/:id/due-diligence/screening` shows the header of the Customer and the tabs with Due diligence current. A caller without the compliance permissions who opens it, or the form of an own search, sees the tab Due diligence and sends no screening call. |
| SC7 | The page shows the provider with its country, or the sentence of no provider; what an approval waits for; the repeat; and what is sent. |
| SC8 | Each party of the read is a block with its legal name, its state, the screening that covers it and the one that waits, with the words of a failure. A party with `underDueDiligence` `false` says so. |
| SC9 | "Ask again" is shown with a provider and no screening that waits, and sends `POST …/screenings/request` with the `rowVersion` of the record after a confirmation. A party with no family name or no date of birth has neither action and the sentence. |
| SC10 | A hit shows its kind, its status badge, the list entry with what the read carries, the record's name and date of birth beside it, the score as given, where it came from, when it was seen, and its actions with their notes. An action with no person reads "by the platform". |
| SC11 | The buttons of a hit are those of its status. Each opens a dialog; the note is required for a match, a dismissal and a reopening and optional for a confirmation; each sends the `rowVersion` of the hit. The dialog of a match shows the sentence of its kind. |
| SC12 | The person of the latest `Dismissed` action sees no "Confirm: not a match" and the sentence in its place. |
| SC13 | After an action the screening, the record and the count of the nav are read again; after a `Sanctions` match the Customer item too, and the header shows "Restricted". A 409 reads the screening again and sends nothing again. |
| SC14 | "All screenings" lists every screening of the record, newest first, with the results of each as the answer carried them. |
| SC15 | The form of an own search has the fields of its section and sends `searched`, `searchedOn`, `hits` and the `rowVersion` of the record. With no entry it can be saved. The statement names the party with the values of the record read. A 409 reads the record again, keeps what was typed and sends nothing by itself. It returns to the Screening page. |
| SC16 | The decision card shows the sentence of each case of "The decision card", and "Approve" is disabled in the three cases named. "Decline" is never disabled by a screening. A 400 `due_diligence_not_screened` shows its detail and reads the record again. |
| SC17 | A decision shows "Screened at the decision: yes" or "no", and no row for `null`, on the tab and on the page of a submission. The two indicators read with their words where the read returns them. |
| SC18 | No page says that a Customer or a party "is" a politically exposed person, "is sanctioned", "is clear" or "passed". A score has no colour and no word for its height. |
| SC19 | DB1 to DB5 of [adviser-portal-due-diligence.md](adviser-portal-due-diligence.md) hold for a hit, a note and the text of an own search. |
| SC20 | The server part: the prefix `/screening-hits` (S1), by its test. |

---

## Tests

The portal tests of `src/AdviserPortal` will be the executable form of the rows. Suggested places:

| Rows | Where |
| --- | --- |
| SC1, SC2 | `layouts/ShellLayout.test.tsx`, "nav groups" and "nav counts"; the Dashboard test "Waiting for someone"; the route cases of `app/router.test.tsx` |
| SC3 | `features/screening/ScreeningHitsPage.test.tsx` |
| SC4, SC5, SC16, SC17 | `features/dueDiligence/DueDiligenceTab.test.tsx` and `DecisionCard.test.tsx`, with the `screening` object of due-diligence-screening §8.1 as read by a holder and by an Adviser |
| SC6–SC14 | `features/screening/ScreeningPage.test.tsx`, with the screening read of §8.1: a party that is screened; one that waits, with a failure; one with a hit in each status; a firm with no provider |
| SC15 | `features/screening/OwnSearchForm.test.tsx` |
| SC18 | A test that reads the sources of `features/screening` for the words, as `dueDiligenceWords.test.ts` does |
| SC19 | `features/dueDiligence/DueDiligenceBrowser.test.tsx` |
| SC20 | Functional test: "Server part" |

Do not re-prove here what the server decides: what covers a party, when a record is screened, who may confirm, what a match sets, what holds an approval.

The pages are looked at in a browser before the cut lands, at a wide and a narrow window, in both themes, on the rich seed, which holds a hit in each status, a match of each kind and a restricted Customer (due-diligence-screening §9.1): the list; the Screening page of each such Customer; each dialog; the form of an own search with three entries; the decision card in each case.

### Suggested cuts

Each a failing-tests commit and then its code. Each depends only on those before it.

| Cut | What | Rows |
| --- | --- | --- |
| 1 | The server part | SC20 |
| 2 | The words; the state on the status card; `screened` and the indicators on a decision | SC4, SC17 |
| 3 | The Screening page, read only: the provider, the parties, the hits, "All screenings" | SC5–SC8, SC10, SC14 |
| 4 | The four actions on a hit | SC11–SC13 |
| 5 | "Ask again" and the form of an own search | SC9, SC15 |
| 6 | The decision card | SC16 |
| 7 | The list of the firm's hits, the group and the item of the nav, the count and the line of the Dashboard | SC1–SC3 |
| 8 | The words, what stays in the browser | SC18, SC19 |

---

## Messages

| Situation | Message |
| --- | --- |
| Waiting, on the status card | The answer comes within a few minutes. Open this tab again to see it. |
| No provider, on the status card | Your firm has no screening provider. Record your own search on the Screening page. |
| Hits hold the approval | 2 hits are not decided. Decide them on the Screening page. |
| No answer, the approval waits | No screening answer covers every party yet. Wait for the answer, or record your own search on the Screening page. |
| No answer, the approval may go on | No screening answer covers every party yet. Your firm's setting lets you approve before it; the decision keeps that no answer was there. |
| A match as a politically exposed person, on the decision card | A hit as a politically exposed person is marked as a match. The record is approved only at the enhanced level with that circumstance. Return it so that it is prepared so. |
| A match on a sanctions list, on the decision card | A hit on a sanctions list is marked as a match, and the customer is restricted. An approval lifts no restriction. |
| What is sent | What is sent: the name and the date of birth of each party. Nothing else. |
| No provider, on the Screening page | Your firm has no screening provider. Record your own search for each party. |
| Not under due diligence | Not under due diligence. The platform screens this party only when a person asks. |
| No name or date of birth | Add the name and the date of birth to the record first. |
| A send that failed | Tried 3 times, last on 2026-12-17 14:20: the provider could not be reached. The platform tries again by itself. |
| More hits | The provider had more hits than the 50 it returned. |
| Confirm "Ask again" | A new screening of Sam Rivers, born 1990-08-12, is sent to the provider. |
| The entry is gone | The provider's latest answer no longer returns this entry. |
| The dialog of a dismissal | A second person confirms it. Until then the hit holds an approval. |
| The proposer | You proposed this. Another person confirms it. |
| The dialog of a reopening | The hit is to decide again and holds an approval again. |
| Under the statement of an own search | The platform records your statement. It does not check that a search was made. Each entry becomes a hit to decide. |
| The list, nothing waits | No hit waits for a decision. |

---

## Points confirmed

Each point states the recommendation, which the sections above are written by, and the alternative. All twelve were confirmed as recommended on 2026-12-17.

1. **A nav group "Compliance", which this cut opens with the item Screening hits.** Recommended: the firm's hits, its review reasons, its alerts, its suspicion records and its reliance arrangements are five lists that belong to no group of today, and four of them are the work of the people with the compliance permissions. A ComplianceOfficer has two nav items today and works in none of the other groups. Each later cut adds its item to the group. Alternative: one item "Compliance" with page tabs for the lists; but they are lists of different things with different readers, and a tab is for views of one subject (PS8). Or a filter on the Customers list, as the records that wait have; but a hit is not on the Customer item, by design (R45).
2. **The screening of a record is a page under the tab, not a section of the tab.** Recommended: deciding a hit is a job of its own, with its own second person, done by other people than those who prepare the record (PS8), and the tab already holds six sections. The status card says how many hits wait and links to the page. The pages of a document and of a submission are under the tab the same way. Alternative: a section "Screening" on the tab, which puts every hit and every action in one scroll with the evidence.
3. **The hits are decided on the page of their Customer, and the list of the firm has no action.** Recommended: a person who decides a hit compares a list entry with a party, and the page of the Customer has the party, the record and the evidence one link away. The list item carries no party name and no action history. Alternative: the four buttons on each row of the list, for a firm with many hits a day.
4. **The decision card says what holds the approval and disables "Approve".** Recommended: the read gives a holder `screened`, `hitsToDecide`, `matches` and `approvalWaits`, so the person learns it before they write a reason for a rating. Alternative: the card as today, with the detail of `due_diligence_not_screened` after it is sent, which names no hit.
5. **An Adviser sees one line and no link.** Recommended: it is what the read gives an Adviser (R41), and it answers the one question an Adviser has after a submit: whether the record still waits for the provider. Alternative: nothing for an Adviser.
6. **A hit marked as a match has the tone `neutral`.** Recommended: a tone of the portal says whether something waits for a person or how a request ended; a match is one person's statement about a list entry (R32), and `failed` or `attention` on it would read as a finding about the Customer. What follows from it is said in words: the restriction has its own badge, and the decision card its sentence. Alternative: `attention`, so that a match stands out in the list.
7. **The form of an own search is a page, and its entries are typed in a list of up to 20.** Recommended: a form that writes is a page (PS8), and most searches find nothing, so the list opens empty. Alternative: a dialog for a search that found nothing, and a page only for one with entries.
8. **The record's name and date of birth are shown beside each list entry, and the page compares nothing.** Recommended: the comparison is the person's job (R8), and it is the first thing they do. Alternative: a mark where the date of birth differs, which is the platform judging a hit.
9. **No page reads again by itself while a screening waits.** Recommended: the answer comes within a minute or two of a submit, the person who decides opens the tab later, and DB5 already reads the tab again on each visit. Alternative: the tab reads the record every 30 seconds while `state` is `Waiting`.
10. **The count of the nav is of the hits that are not decided, also those the person proposed themself.** Recommended: no filter says "proposed by someone else", and "Waiting for someone" is the right word, as for the records (adviser-portal-due-diligence point 7).
11. **"All screenings" is closed until it is opened.** Recommended: what a person needs to decide is the screening that covers each party and its hits; the history is for a later question, and its call returns every result of every answer. Alternative: a page of its own, `…/screening/history`.
12. **No glossary term.** Recommended: screening, own search, hit and screening provider are terms since KY6. "Screening hits" is the label of a nav item.

### Found while writing

- **An item of the firm's list has no party name.** It carries `customer` and the id of the party (R44). For a Customer that is one person the two are the same person; for a company or a trust the row says which Customer and the Screening page says which party.
- **The screening read gives parties by id.** The page takes each legal name from the staff read, which it sends anyway for the `rowVersion`.
- **A TenantAdmin and an Adviser read the provider's country on the tenant item** (R46), which the shell loads. The Screening page uses the screening read; the status card uses the tenant item for the sentence of a firm with no provider.
- **A firm with one holder of the compliance permissions cannot confirm "not a match".** The card says so to the proposer. The firm marks the hit as a match or gets a second person (R28).
- **A submit by a holder shows `Waiting` at once**, because a submit reads the record again (DD5).
- **The route gates of a ComplianceOfficer are a list of routes** (compliance-role R23). This cut adds three, and each later cut of the group Compliance adds its own.

---

## Still open

- The screening settings of a Tenant in the Back Office: [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) (accepted and landed 2026-12-18).
- Actions on the list of the firm's hits.
- A page that reads again while a screening waits.
- A recorded read of a hit (due-diligence-screening point 16; compliance-role, "Also decide").
- The tone of a match.

---

## Changes to other docs

Made on 2026-12-17, when this file was accepted. The rows of the landing are made with the code.

| Doc | Change |
| --- | --- |
| [adviser-portal-nav-groups.md](adviser-portal-nav-groups.md) | "Groups": the group Compliance and the item Screening hits, with its count; the numbers of groups and items of each role. "Counts" and NG1, NG2, NG7: five calls. History row |
| [adviser-portal-dashboard-work-first.md](adviser-portal-dashboard-work-first.md) | "Waiting for someone": the line Screening hits, second; five counts; a line is shown to a caller who sees its count. History row |
| [adviser-portal-due-diligence.md](adviser-portal-due-diligence.md) | DD3, DD6, DD8, DD21: a clause each that points here. "Still open": the pages of the screening leave it. History row |
| [adviser-portal-due-diligence-enhanced.md](adviser-portal-due-diligence-enhanced.md) | "Words": the two indicators. "Out" and "Still open": the screening leaves them |
| [adviser-portal-page-structure.md](adviser-portal-page-structure.md) | Routes: the three routes. History row |
| [adviser-portal-page-pass.md](adviser-portal-page-pass.md) | "Tones": the statuses of a hit |
| [adviser-portal.md](adviser-portal.md) | Routes: `/screening-hits` |
| [README.md](README.md) | The row of this file |
| [features/bff-adviser-portal.md](../features/bff-adviser-portal.md) | §8.3: the prefix `/screening-hits` (S1). History row |
| [features/due-diligence-screening.md](../features/due-diligence-screening.md) | §8 and §9: the pages are this file, and the prefix is added. History row |
| [features/compliance-role.md](../features/compliance-role.md) | R23: the three routes and the group Compliance for the role. History row |
| [kyc-roadmap.md](../roadmaps/kyc-roadmap.md) | §9 step 6 and §9.2: accepted. With the code: §3, a page shows a screening and decides a hit |
| [docs/README.md](../README.md), [function-plan.md](../function-plan.md) | "Current work" names this file as open |

### Found while building

- **The Screening page names each party from the staff read**, as "Found while writing" said, and also each row of "All screenings". A party the record no longer holds reads "A party".
- **The tab's fixtures had no `screening`.** Every record of `test/dueDiligence.tsx` now carries `{ "state": "NotAsked", "approvalWaits": true }`, the shape an Adviser reads, and a test that wants the fields of a holder gives them. With no `screened` the decision card says nothing of the screening.
- **Two tests of the enhanced pages used `PoliticallyExposedPersonMatch` and `SanctionsMatch` as indicators the page does not know.** The page knows them now, so those tests use another name.
- **The tests of the nav and of the Dashboard held seven groups and four counts for a TenantAdmin.** They hold eight and five, and a TenantAdmin of a Tenant that reserves compliance holds seven and three, the line Due diligence and the line Screening hits being both for a holder of the compliance permissions. The test user of the shell holds the permissions by its role, as the fee user does.
- **A nav item may now be shown by `compliancePermissions`**: `NavItem.visible` takes it beside the role, and `visibleNavGroups` passes it. The route `/screening-hits` has a gate of its own, `ComplianceGate`, which asks the same thing and sends anyone else to `/forbidden`; the two routes under a Customer send anyone else to the tab.
- **A write that fails still reads the record again.** The mutations of the record invalidate its tags whatever the answer, so a 400 `due_diligence_not_screened` reads the record again with no code of its own; the test of it passed from the start.
- **The section Restriction of the tab has the anchor `#restriction`**, which the line of a hit that set the restriction links to. `Section` takes an `id` for it.
- **Twenty entries of an own search take jsdom more than five seconds to draw**, each with a select. The test of the limit has thirty.
- **The words test caught its own rule in a comment** of `screeningLabels.ts`, which quoted the words no page may say. The comment was reworded.
- **In the browser**, at 1400 and 420 px in both themes with the calls answered from fixtures and not by the backend, the cell "Screened as" of "All screenings" wrapped a word to a line on a narrow window, and the kind of an entry of an own search had no visible label. Both were fixed. The portal's flaky unhandled `_location` error after the teardown of a test file shows in some full runs, as before this cut; every test passes.

## Where the code and its tests are

The paths are under `src/AdviserPortal/src/`. The fixtures are `test/dueDiligence.tsx`, with the bodies of due-diligence-screening §8.1. The server part is `src/BffAdviserPortal/ApiProxy.cs`, tested in `tests/Application.FunctionalTests/Bff/BffApiTests.cs` and `BffCustomer/CustomerBffTests.cs`.

| Part | Code | Tests |
| --- | --- | --- |
| The reads, the writes and the words | `features/screening/screeningApi.ts`, `screeningLabels.ts`; `features/dueDiligence/dueDiligenceApi.ts` (`screening`, `screened`), `dueDiligenceLabels.ts` (the two indicators); `shared/types/tenant.ts` (`screening`) | the files below |
| The status card, a decision, the indicators (SC4, SC17) | `features/dueDiligence/DueDiligenceTab.tsx` (`ScreeningRow`), `dueDiligenceParts.tsx` (`DecisionLines`, `LevelBlock`) | `DueDiligenceTab.test.tsx`, `SubmissionPage.test.tsx` |
| The Screening page (SC5 to SC10, SC14) | `features/screening/ScreeningPage.tsx` | `ScreeningPage.test.tsx`, `OwnSearchForm.test.tsx` (SC9) |
| The actions on a hit (SC11 to SC13) | `features/screening/HitActions.tsx`, `NoteDialog.tsx` | `HitActions.test.tsx` |
| The form of an own search (SC15) | `features/screening/OwnSearchForm.tsx` | `OwnSearchForm.test.tsx` |
| The decision card (SC16) | `features/dueDiligence/DecisionCard.tsx` | `DecisionCard.test.tsx` |
| The list, the nav, the count, the Dashboard line, the gate (SC1 to SC3) | `features/screening/ScreeningHitsPage.tsx`; `layouts/navGroups.ts`, `navCounts.ts`, `ShellLayout.tsx`; `features/dashboard/WaitingPanel.tsx`; `features/session/ComplianceGate.tsx`; `app/router.tsx`; `features/customers/customerPageRoutes.tsx` | `ScreeningHitsPage.test.tsx`, `layouts/ShellLayout.test.tsx`, `features/dashboard/DashboardPage.test.tsx`, `app/router.test.tsx`, `app/complianceOfficer.test.tsx` |
| The words, what stays in the browser (SC18, SC19) | — | `features/screening/screeningWords.test.tsx`, `features/dueDiligence/DueDiligenceBrowser.test.tsx` |

---

## History

What changed in this file after it was written. The text of each change is in git.

| Date | Change |
| --- | --- |
| 2026-12-17 | Accepted. The twelve points confirmed as recommended; "Changes to other docs" made. Not landed |
| 2026-12-17 | Landed as written, in eight cuts. "Found while building" and "Where the code and its tests are" added. The pages were looked at in a browser at 1400 and 420 px in both themes, with the calls answered from fixtures and not by the backend |
| 2026-12-17 | "Out": the review reason of a match after an approval leaves it; [adviser-portal-due-diligence-review.md](adviser-portal-due-diligence-review.md) (accepted 2026-12-17) shows it on the Review page, with a link to the Screening page |
| 2026-12-18 | "Out" and "Still open": the Back Office form is [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) (accepted 2026-12-18, not landed). No rule changed |
| 2026-12-18 | The Back Office pages of [back-office-due-diligence.md](../backoffice/back-office-due-diligence.md) landed as written. No rule changed |
