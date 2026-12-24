---
title: Adviser Portal — Advice records and the advice of an assignment
status: accepted
language: en
created: 2026-12-23
updated: 2026-12-25
related:
  - README.md
  - frontend-conventions.md
  - adviser-portal.md
  - adviser-portal-advice.md
  - adviser-portal-portfolios.md
  - adviser-portal-place-order.md
  - adviser-portal-page-structure.md
  - adviser-portal-nav-groups.md
  - adviser-portal-page-pass.md
  - adviser-portal-due-diligence.md
  - adviser-portal-compliance-officer-accounts.md
  - ../roadmaps/advice-roadmap.md
  - ../features/advice-records.md
  - ../features/advice-assignments.md
  - ../features/fact-finds.md
  - ../features/risk-profiles.md
  - ../features/portfolio-purpose.md
  - ../features/portfolios.md
  - ../features/orders.md
  - ../features/tenants.md
  - ../features/compliance-role.md
  - ../features/rich-demo-seed.md
  - ../features/bff-adviser-portal.md
  - ../customer-portal/customer-portal-advice.md
  - ../backoffice/back-office-advice.md
  - ../glossary.md
---

# Adviser Portal — Advice records and the advice of an assignment

Portal cut for the advice itself: the advice records of a Customer, and the advice that an assignment and an order name. It is the second of the four portal specs of item **AD6** of [advice-roadmap.md](../roadmaps/advice-roadmap.md), and it draws the items **AD4** and **AD5**. It consumes [features/advice-records.md](../features/advice-records.md) and [features/advice-assignments.md](../features/advice-assignments.md), both accepted and landed on 2026-12-23. Backend contracts live in those Feature Specs. This file owns the page scope, the field bindings, the words and the acceptance rows `AR` in the Adviser Portal.

It adds a third section, **Advice records**, to the tab Advice of [adviser-portal-advice.md](adviser-portal-advice.md), with the page and the form of a record, the give, the decision and the withdrawal; the list of the firm's advice records in the nav; the page of a kept version of a fact find; the advice in the Assign control of an account with the history of its assignments; and the advice record on the order form.

It needs **two server changes**, in "Server part": the prefix `/advice-records` on the allow-list of this portal's BFF, and advice records in the rich seed. No route, table, permission or problem code.

**Status is `accepted`** (2026-12-23), and it landed on 2026-12-23. The fourteen points of "Points confirmed" were confirmed on 2026-12-23, thirteen as recommended and point 12 as it now reads, and the changes of "Changes to other docs" were made when it was accepted. It was built after [adviser-portal-advice.md](adviser-portal-advice.md). No mockup was drawn for it: the pages were looked at in a browser before the cut landed ("Tests").

Nothing on a page of this cut says that advice is suitable, that a portfolio fits a Customer, or that an assignment is in order (advice-records R48; advice-assignments R26; roadmap P1, P6). A page says what a person wrote, what the firm stated about a portfolio, and what a person named. The portal proposes no portfolio and no recommendation.

Backend prerequisites (landed):

- The eight routes under `/users/customers/{customerId}/advice-records` and `GET /advice-records` (advice-records R17 to R39).
- `GET /users/customers/{customerId}/fact-find/versions/{number}`, and `kept` and `versions` on the read of a fact find (advice-records R41).
- `recommendationId` and `adviceNote` on `POST /accounts/{id}/portfolio`; `POST /accounts/{id}/portfolio/advice`; `GET /accounts/{id}/portfolio/assignments`; `advice` on `GET /accounts/{id}/portfolio` (advice-assignments R8, R9, R18, R19).
- `advice` on the tenant item, and the problem code `advice_required` (advice-assignments R12 to R14).
- `adviceRecordId` on `POST /orders` and `adviceRecord` on the order item (advice-assignments R21, R22).
- `GET /portfolios`, `GET /accounts?customerId=` and `GET /users/customers/{customerId}/risk-profile`, which exist.

Accepted and landed ([advice-disclosure.md](../features/advice-disclosure.md), 2026-12-23): the item of an advice record carries `disclosure`, `missing` of a record in preparation may hold `Disclosure` in a Tenant whose disclosure setting is on, and a give may then answer 400 `disclosure_required`. The page has its words for `Disclosure`, a line for the state and the give under the setting from [adviser-portal-disclosure.md](adviser-portal-disclosure.md) (accepted and landed 2026-12-24; AR4, AR7).

Session stays the BFF cookie. All calls go through `/api`.

---

## Current slice

**In**

- On the tab Advice: the section **Advice records**, a table of the records of the Customer and "New advice record".
- The page of one record (`/customers/:id/advice/records/:recordId`), with what it still needs, the profile match of each recommendation, and the actions: edit, discard, give, record the decision, withdraw, and start new advice that replaces it.
- The form of a record (`…/records/new` and `…/records/:recordId/edit`).
- The page of one version of a fact find (`/customers/:id/advice/fact-find/versions/:number`), and "kept" on the section Fact find.
- In the nav group Customers and accounts, the item **Advice records** (`/advice-records`): the records of the firm, or of an Adviser's own Customers.
- On the tab Settings of a Custodial account, in the section Portfolio: the advice in the Assign control, the advice link of the assignment, "Link advice", and the history of the assignments.
- On the tab Holdings of an account, for a ComplianceOfficer: a read-only block **Portfolio and advice**, with the assignments the account had and the advice link of each.
- On Place order: an optional advice record; on the page of an order, the record it names.
- The server part.

**Out**

- The disclosure of a Customer (AD7): [adviser-portal-disclosure.md](adviser-portal-disclosure.md) (accepted and landed 2026-12-24). It adds to this cut the line Disclosure on the page of a record, the words of `Disclosure`, the give under the firm's setting and the fourth filter of the list. The review reasons of advice (AD10) have their pages in "The review of advice" ([advice-review.md](../features/advice-review.md); accepted and landed 2026-12-24). The advice document (AD8) has its line on the page of a record since 2026-12-23 (AR27, AR28), and the projection of a goal (AD9) its block and its section of the form (AR29 to AR31; accepted and landed 2026-12-23).
- A count on the nav, and a line in "Waiting for someone". Nothing of an advice record waits for a second person (advice-records R3). The item Advice reviews has both ([advice-review.md](../features/advice-review.md) R43; accepted and landed 2026-12-24).
- A filter of the portfolios by a suited profile in the form of a recommendation, and any order of the portfolios by the Customer's profile (point 6).
- The advice settings of a Tenant as a form: [back-office-advice.md](../backoffice/back-office-advice.md). This portal reads them.
- What the Customer reads: [customer-portal-advice.md](../customer-portal/customer-portal-advice.md).
- A print view of a record. The advice document is AD8.

---

## Routes

Routes in **bold** are new.

| Path | Who | Notes |
| --- | --- | --- |
| **`/customers/:id/advice/records/new`** | TenantAdmin, Adviser | The form of a new record. `?replaces=<recordId>` starts one that replaces a given record |
| **`/customers/:id/advice/records/:recordId`** | TenantAdmin, Adviser, ComplianceOfficer | The page of a record |
| **`/customers/:id/advice/records/:recordId/edit`** | TenantAdmin, Adviser | The form of a record in preparation |
| **`/customers/:id/advice/fact-find/versions/:number`** | as the tab Advice | One version of the fact find |
| **`/advice-records`** | TenantAdmin, Adviser, ComplianceOfficer | The records in the caller's scope |
| **`/advice-reviews`** | TenantAdmin, Adviser, ComplianceOfficer | The advice review reasons in the caller's scope ([advice-review.md](../features/advice-review.md) R44; accepted and landed 2026-12-24) |
| **`/customers/:id/advice/review`** | as the tab Advice | The review of one Customer's advice ([advice-review.md](../features/advice-review.md) R45; accepted and landed 2026-12-24) |
| `/customers/:id/advice` | as today | Gains the section Advice records |
| `/accounts/:id/settings` | as today | The section Portfolio |
| `/accounts/:id/holdings` | as today | For a ComplianceOfficer, the block Portfolio and advice |
| `/accounts/:id/order`, `/orders/:id` | as today | The advice record of an order |

- The pages under `/customers/:id/advice` show the header of the Customer and the tabs with Advice current. On `/advice-records` the nav item Advice records is current.
- "May write" is as in [adviser-portal-advice.md](adviser-portal-advice.md): a TenantAdmin or an Adviser. A ComplianceOfficer reads the section, the page of a record, the page of a version and the list, and sees no action.

---

## Calls

`C` stands for `/users/customers/{customerId}`.

| Call | When | Notes |
| --- | --- | --- |
| `GET C/advice-records` | The tab Advice | The lines of the section |
| `GET C/advice-records/{recordId}` | The page of a record; the form | |
| `POST C/advice-records` | "Save" of a new record | Returns `{ id }` |
| `PUT C/advice-records/{recordId}` | "Save" of the form | The whole document with `rowVersion` |
| `POST C/advice-records/{recordId}/discard`, `/give`, `/decisions`, `/withdraw` | The four actions | Each with `rowVersion` |
| `GET /users/advisers?page=1&pageSize=100` | The dialog "Give", for a TenantAdmin | The Advisers of the firm, disabled ones too. An Adviser is sent no such call (accepted and landed 2026-12-24) |
| `GET C/fact-find/versions/{number}` | The page of a version | |
| `GET C/fact-find`, `GET C/risk-profile` | The form of a record | The goals of the working version; the risk profile of the Customer |
| `GET /tenants/{tenantId}/projection-assumptions` | The form of a record | The profiles that have a return ([goal-projections.md](../features/goal-projections.md) R10; accepted and landed 2026-12-23) |
| `POST C/goal-projections/preview` | "Work it out" in the form of a record | Stores nothing ([goal-projections.md](../features/goal-projections.md) R26; accepted and landed 2026-12-23) |
| `GET /accounts?customerId=&status=Open` | The form of a record | The Custodial accounts of the Customer; for a projection the accounts of either custody mode (goal-projections R13; accepted and landed 2026-12-23) |
| `GET /portfolios` | The form of a record; the Assign control | The active portfolios of the Tenant, with their suited profiles |
| `GET /advice-records?status=&decision=&profileMatch=&page=&pageSize=20` | The list | Needs the BFF prefix of "Server part" |
| `GET /accounts/{id}/portfolio`, `GET /accounts/{id}/portfolio/assignments` | The section Portfolio | `advice`; the history, when "Earlier assignments" is opened |
| `GET /accounts/{id}/portfolio/assignments` | The tab Holdings of a Custodial account, for a ComplianceOfficer | The one call of the block Portfolio and advice. It takes `advice.read`, which the role holds |
| `GET C/advice-records?status=Given` and the item of each record that is not replaced | The Assign control, "Link advice" and Place order, when their choice of advice is opened | The recommendations in force. A Customer has few given records |
| `POST /accounts/{id}/portfolio` | Assign | With `recommendationId` and `adviceNote` |
| `POST /accounts/{id}/portfolio/advice` | "Link advice" | |
| `POST /orders` | Place order | With `adviceRecordId` when one is chosen |
| `GET C/advice-review` | The tab Advice; the Review page; the page of a record that is given; the section Portfolio of an account and the block Portfolio and advice | Whether the Customer is due, the open reasons, the records that are looked at with their days ([advice-review.md](../features/advice-review.md) R37; accepted and landed 2026-12-24) |
| `GET C/advice-review/reasons?status=Closed&page=&pageSize=20`, `GET C/advice-review/decisions?page=&pageSize=20` | The Review page, when "Closed reasons" or "Past decisions" is opened | Newest first |
| `POST C/advice-review/reasons`, `POST C/advice-review/check`, `POST C/advice-review/decisions` | "Raise a reason", "Check now", "No new advice" | `{ note }`; an empty body; `{ reasons, note }` |
| `GET /advice-review-reasons?status=&kind=&page=&pageSize=20` | The list | Needs the BFF prefix of "Server part" |
| `GET /advice-review-reasons?status=Open&pageSize=1` | The shell | Its `totalCount` is the count of the nav item and of the Dashboard line |

---

## Words

| Value | Shown as |
| --- | --- |
| Status of a record: `InPreparation`, `Given`, `Withdrawn` | "In preparation", "Given", "Withdrawn" |
| A given record that is replaced | "Given, replaced by later advice" |
| `action`: `Assign`, `Keep`, `Change`, `Remove` | "Assign this portfolio", "Keep the portfolio it has", "Change to this portfolio", "Take the portfolio off" |
| An account of `null` | "A new account" |
| `profileMatch` `Named` | "Your firm states this portfolio for the customer's risk profile (<profile>)." |
| `profileMatch` `NotNamed` | "Your firm does not state this portfolio for the customer's risk profile (<profile>). This is a departure: write the reason." |
| `profileMatch` `NotStated` | "Your firm has stated no risk profile for this portfolio. Nothing was compared." |
| `profileMatch` `NoProfile` | "The customer has no risk profile. Nothing was compared." |
| `channel` | "In person", "Phone", "Video call", "Email", "Post", "Other" |
| `outcome` | "Accepted", "Declined", "Accepted in part" |
| `missing` of a record and of a recommendation | "The nature and scope", "The day the scope was explained", "A recommendation or other advice", "What this changes of the earlier advice", "The earlier advice is no longer in force"; "The reasons", "The risks", "What the change means", "The reason for a portfolio that your firm does not state for the risk profile", "The account no longer fits this action", "The portfolio is not active", "A goal is no longer on the fact find". `Disclosure`, last: "The disclosure of the first stage is not all given now", a link to the page of the Customer's disclosure ([adviser-portal-disclosure.md](adviser-portal-disclosure.md); accepted and landed 2026-12-24) |
| Status of an advice link: `Follows`, `Differs`, `NotInForce`, `NoAdvice` | "Follows the advice named", "Differs from the advice named", "The advice named is no longer in force", "No advice named" |
| Kind of a removal: `Unassigned`, `Replaced`, `PortfolioDisabled` | "Taken off", "Replaced by another portfolio", "The portfolio was disabled" |

Only one thing of this cut has a tone: the list "Before this record can be given" on a record in preparation, in the tone of something still to do. A profile match, a departure, a status of an advice link and a decision are plain text. The words "suitable", "unsuitable", "appropriate", "compliant" and "recommended for" are on no page of this cut (AR24). Of a projection the words are "projection", "estimate" and "assumed"; "forecast", "prediction", "expected return" and "on track" are on no page (goal-projections R43; accepted and landed 2026-12-23).

---

## The section Advice records

On the tab Advice, under Risk profile. A table from `GET C/advice-records`, in the order of the read: Title, Status, Given on, By, Recommendations (their number, with the short words of the distinct profile matches), Decision. A row opens the page of the record. With none: "No advice record yet." For a person who may write: "New advice record".

The section Fact find of the tab gains, from `kept` and `versions`: "Advice or a review of advice rests on this version. The next change starts version <n+1>." while `kept` is `true` (a no-new-advice decision keeps a version too: [advice-review.md](../features/advice-review.md) R31, R45; accepted and landed 2026-12-24), and a line "Earlier versions:" with a link for each kept version that is not the working one.

## The page of a record

`/customers/:id/advice/records/:recordId`. Top to bottom:

| Block | Shows | Notes |
| --- | --- | --- |
| Heading | The title, the status in words, and for a given record "Given on <day> by <name>, <channel>. Fixed <instant>. Adviser of the customer then: <name>." | `given` |
| Replaced | "Replaced by <title> of <day>." or "Replaces <title> of <day>.", each a link | `replacedBy`, `replaces` |
| Withdrawn | "Withdrawn <instant> by <name>: <note>" | `withdrawn` |
| Before this record can be given | The words of `missing`, as a list; with none: "Nothing is missing. You can give this record." | Only in preparation. Under it: "This is what the platform asks for. It does not say that the advice is good." |
| Nature and scope | The text, "What it does not cover" with the limits, and "Explained to the customer on <day>" | `scope` |
| What it rests on | "Fact find: version <n>" as a link, with its missing parts in words, or "No fact find."; "Risk profile: <profile>, from the answers of <day>" as a link to the assessment, with "That assessment was withdrawn since." when `withdrawn`, or "No risk profile."; for a given record "Net worth on the platform then: <folded total>"; and the line Disclosure, from `disclosure` of the item, in the words of [adviser-portal-disclosure.md](adviser-portal-disclosure.md) "Disclosure on an advice record" (accepted and landed 2026-12-24) | For a record in preparation the first sentence is "As it is now. It is fixed when the record is given." |
| Recommendations | One card each, below | |
| What this may lead to | One block for each projection, below (accepted and landed 2026-12-23) | `projections`; left out when it is empty |
| Other advice | The text | Left out when `null` |
| Change from the earlier advice | The text | Only with `replaces` |
| Your firm's notes | "Conflicts of interest, and how the customer's interests came first" and "Extra care taken", each with its text or "Nothing written." Over them: "The customer does not read these two." | `conduct` |
| The customer's decision | The decision in words with its day, its channel, "What was done to check that they understood" and the note, who recorded it and when; then "Earlier entries" with the other lines. With none: "No decision recorded." | Only for a record that was given |

A card of a recommendation:

- Heading: the account by its name, or "A new account"; the action in words; the portfolio by its name.
- The sentence of its profile match. Under it the reason, or the words of the gap: for `NotNamed` under the label "Why it is a departure", and for `NotStated` under "Why this portfolio, with no risk profile stated" (advice-records R23; accepted and landed 2026-12-25).
- The portfolio as the read gives it, folded shut to start: its description, its investment objective, "Your firm states it for: <names>", the target lines as a table (Instrument, Weight, Asset category) and the asset mix with the growth share, in the words of [adviser-portal-portfolios.md](adviser-portal-portfolios.md) P21 and P22. Over it, for a given record: "As it was when the advice was given." and a link "The portfolio today". Under the names: "Stated <time> by <name>", in the words of P21, so that a reader sees who said what the portfolio suits, and when (accepted and landed 2026-12-25).
- For `Keep`, `Change` and `Remove`: "The account follows <name>." from `heldPortfolio`.
- "Serves the goals: <names>."
- The texts under their labels: "Why", "What it may bring", "What can go wrong", "What else was considered", "What the change means". An empty one that is never asked for is left out; an empty one that is asked for shows the words of its gap.

Actions, for a person who may write:

| Action | When | What it does |
| --- | --- | --- |
| "Edit" | In preparation | Opens the form |
| "Discard" | In preparation | Asks "Discard this record? It was never given, and it is removed." Sends the discard and returns to the tab |
| "Give" | In preparation; disabled while anything is missing, with the sentence "See what is still missing above." When `Disclosure` is the only name in `missing` it is enabled, since the server looks at the day of the advice ([adviser-portal-disclosure.md](adviser-portal-disclosure.md) DS27; accepted and landed 2026-12-24) | Opens a dialog: "Given to the customer on" (a date, today to start), "How" (a select of the channels), who gave the advice (below; accepted and landed 2026-12-24), and the sentences "After this nobody can change the record, you included. The platform keeps the fact find, the risk profile and each portfolio as they are now. The customer can read the record in their portal." Sends the give and reads the record again. A 400 shows the server's sentence in the dialog and reads the record again, since what it needs may have changed. A 400 `disclosure_required` shows its title, its detail and a link to the page of the Customer's disclosure ([adviser-portal-disclosure.md](adviser-portal-disclosure.md); accepted and landed 2026-12-24) |
| "Record the customer's decision" | Given | A dialog: the outcome, "They told us on", "How", "What you did to check that they understood" (required), and a note, required for "Accepted in part" with the hint "Say which part." Under it: "The customer does not read what you did to check." Sends the decision |
| "Replace with new advice" | Given and in force | Opens `…/records/new?replaces=<recordId>` |
| "Withdraw" | Given, and not replaced | A dialog with a required note and the sentences "Withdraw a record that was given by mistake: under the wrong customer, twice, or before it was finished. Advice that was really given is replaced by new advice, not withdrawn. The record stays on the file, and the customer no longer reads it. A withdrawal cannot be taken back." |

Every action sends the `rowVersion` of the read. A 409 closes the dialog, shows the conflict notice and reads the record again. Every other failure keeps the dialog open with what was typed: the server's sentence, or "The request failed." when there was no answer or one without a sentence. A dialog closes when its request succeeded, and not before.

**Who gave the advice**, in the dialog "Give" (advice-records R25; accepted and landed 2026-12-24). A record keeps one Adviser. It is the Customer's Adviser now, unless the give names another, for example the one who gave the advice before the Customer was assigned to somebody else.

- A TenantAdmin has a select "Adviser who gave the advice". It starts at "The customer's adviser today", which sends no `adviserId`. The other choices are the other Advisers of the firm by name, a disabled one with "(disabled)" after the name, since the person may have left. A 400 `errors.AdviserId` is shown under it.
- An Adviser has no select, since they name only themself. The dialog says: "The record keeps you as the adviser. If another adviser gave this advice, a firm administrator gives the record and names them."

**The advice document** ([advice-document.md](../features/advice-document.md) R35; accepted and landed 2026-12-23). A record that is given or withdrawn shows a line "Document", from `document` of the item. `Succeeded`: a link "Advice document (PDF)", which downloads `GET /reports/executions/{executionId}/download`. `Queued` or `Running`: "Being made". `Failed`: "Could not be made", and for a holder of `advice.manage` a button "Make the document", which sends `POST C/advice-records/{recordId}/document` and reads the record again. `null` on a record that was given less than two minutes ago: "Being made" too, because the event of the give makes the document, and `document` is `null` until it is delivered. `null` on a given record after that: "No document was made for this record." and the same button. While the line reads "Being made" the page reads the record again every 5 seconds. A 400 is shown at the button with the server's message. A withdrawn record shows the link when there is a file and never the button, with "The customer can no longer download it." The lists show nothing of a document.

**The projections** ([goal-projections.md](../features/goal-projections.md) R38; accepted and landed 2026-12-23). The block "What this may lead to" comes after the recommendations, for each entry of `projections`: the sentences and the table of goal-projections R35, in the words of the staff, with the version of the assumptions and its basis. For a record in preparation the first sentence is "As it is now. It is fixed when the record is given.", and a projection with anything in `missing` shows the words of each name in the place of the figures: `Goal` "The goal is no longer on the fact find", `TargetDate` "The goal has no target date from 1 to 100 years ahead", `Account` "An account is no longer open", `Return` "The firm assumes no return for this risk profile", `StartingAmount` "The starting amount is below zero". "Before this record can be given" lists those words too, and "Give" is disabled while there are any. A ComplianceOfficer sees the block.

## The form of a record

`…/records/new` and `…/records/:recordId/edit`. It sends the whole document, built from the read by one function (advice-records R18). A record that is not in preparation shows "This record was given and cannot be changed." and no form.

| Field | Sends | Notes |
| --- | --- | --- |
| "Title" | `title` | Required. The hint: "The customer sees this." |
| "What the advice covers" | `scope.text` | |
| "What it does not cover, and what limits it" | `scope.limits` | The hint: "For example the products or providers you are confined to, or that it rests on little information." |
| "Explained to the customer on" | `scope.explainedOn` | A date |
| "Replaces" | `replaces` | A select of the given records of the Customer that are in force, or "Nothing". Set from `?replaces=` |
| "What this changes of the earlier advice" | `changeFromEarlier` | Shown only with a record in "Replaces" |
| Recommendations, with "Add a recommendation" and a remove button on each | `recommendations` | Below |
| Projections, with "Add a projection" and a remove button on each | `projections` | Below (accepted and landed 2026-12-23) |
| "Other advice" | `otherAdvice` | The hint: "Advice the platform cannot act on, such as money held elsewhere." |
| "Conflicts of interest, and how the customer's interests came first" and "Extra care taken" | `conduct` | Under the heading "Your firm's notes. The customer does not read these." |

A recommendation in the form:

- "Account": a select of the Open Custodial accounts of the Customer by name, and "A new account". An account that another recommendation of the form names is not offered.
- "What to do": the four actions. With "A new account" only "Assign this portfolio" is offered. The select "Portfolio" is shown for "Assign" and "Change".
- "Portfolio": the active portfolios of the Tenant, by name, each with "States: <its suited profiles>" or "States no risk profile" beside the name. Above the select: "The customer's risk profile: <profile>." or "The customer has no risk profile." The portfolios are not filtered and not ordered by the profile, and none is chosen to start (advice-records R5; point 6).
- "Serves the goals": a checkbox for each goal of the working version of the fact find.
- The six texts under the labels of the card. "What the change means" is shown for "Change" and "Take the portfolio off". "Why this portfolio, when your firm does not state it for the risk profile" is always shown, with the hint "Asked for when your firm states the portfolio for other risk profiles, or for none." (accepted and landed 2026-12-25)
- A recommendation that was read keeps its `id`.

A projection in the form ([goal-projections.md](../features/goal-projections.md) R38; accepted and landed 2026-12-23):

- "Goal": a select of the goals of the working version of the fact find that no other projection of the form names, each with its target date or "no target date".
- "Currency", and "Accounts that count": a checkbox for each Open account of the Customer in that currency, of either custody mode, that no other projection of the form names.
- "Other money that counts", with the hint "Money that is in none of these accounts, such as savings the customer will pay in."
- "Added each year", with the hint "The customer said they can put aside <amount> a year." when the fact find holds that figure in the currency.
- "Assume the return of": a select of the profiles that have a return, each as "<name>: <percent> % a year", with nothing chosen to start. Above it "The customer's risk profile: <profile>." or "The customer has no risk profile."
- "Spent over this many years", which may be empty.
- What was stored and can no longer be chosen stays in sight, so that a save does not drop it without a word: "A goal that is no longer on the fact find"; an account as "<name> (no longer open)"; a return as "<name>: no return assumed".
- A figure that is no number shows "Enter a number.", and neither the preview nor a save is sent.
- "Work it out" sends the preview and shows the answer under the fields, with "Worked out now. It is worked out again, and kept, when the record is given." The form works nothing out itself. The answer goes when a field of the projection changes. A 400 of the preview is shown at its field, and a 400 `errors.Projections` of a save over the section.
- With no goal on the fact find: "A projection is of a goal, and the fact find has none.", and no "Add a projection".

"Save" sends `POST` or `PUT` and opens the page of the record, where the profile matches and what is still missing are read from the server. The form works out neither. A 400 is shown at its field; `errors.Recommendations` is shown over the recommendations. After a 409 the person chooses which version to write on (AR15). A save is never refused for what a record still needs (advice-records R18), and the form says so under "Save": "You can save an unfinished record and give it later."

## The page of a version of a fact find

`/customers/:id/advice/fact-find/versions/:number`. The section Fact find of [adviser-portal-advice.md](adviser-portal-advice.md), read from the version, without "On the platform" and without an action. Over it: "Version <n> of the fact find, kept on <instant> because advice or a review of advice rests on it. It does not change." (the words "or a review of advice" come with advice-review R45) A number that is no version shows "Not found".

## The records of the firm

`/advice-records`, the nav item **Advice records** in the group Customers and accounts, after Portfolios, for a TenantAdmin, an Adviser and a ComplianceOfficer, with no count. A table from `GET /advice-records`: Customer (a link to the tab Advice), Title (a link to the page of the record), Status, Given on, By, Recommendations with the words of their profile matches, Decision. Three filters, kept in the address and sent as written: Status (All, In preparation, Given, Withdrawn), Decision (All, None recorded, Accepted, Declined, Accepted in part) and Profile match (All, Departure, Nothing stated for the portfolio, No risk profile, Stated). A fourth, Disclosure, comes with [adviser-portal-disclosure.md](adviser-portal-disclosure.md) (DS29; accepted and landed 2026-12-24). The list has no action. An Adviser reads the records of their own Customers.

## The advice of an assignment

The section Portfolio of the tab Settings of a Custodial account ([adviser-portal-portfolios.md](adviser-portal-portfolios.md) P5, P6, P13).

**The Assign control** gains, under the portfolio select, the field "Advice it follows": a select that is read when it is opened. It offers each recommendation of a given record of the Customer in force that is for this account or for a new account, as "<title> of <day>: <action> <portfolio>"; and "No advice". A record that has a recommendation for this account offers that one alone, and none of its recommendations for a new account: the server refuses those for this account (advice-assignments R6). With "No advice" a text "Why it follows no advice" is shown, which is optional. To start nothing is chosen, and the assign sends neither field.

- While the Tenant's `advice.assignmentNeedsAdvice` is `true`: over the control, "Your firm assigns a portfolio only on advice that the customer accepted in the last <n> months."; "No advice" is not offered; Assign is disabled until a recommendation is chosen. A 400 `advice_required` shows the server's detail.
- When the chosen recommendation names another portfolio than the one selected, the control says before it sends: "This advice recommended <portfolio>. The assignment will read as differing from it." It still sends.
- A 400 `errors.RecommendationId` shows the server's sentence and reads the choice again. For a recommendation for a new account that another account holds, the sentence says what to do on that account (advice-assignments R7).

**The advice link.** For an assigned account, under the line of its portfolio: the status in words; "<title> of <day>" as a link to the page of the record, with "The customer's decision: <outcome>" or "No decision recorded."; the note; "Named <instant> by <name>". For `NoAdvice` with no line: "No advice named."

**"Link advice"**, for a person who may write, on an assigned account: a dialog with the same select and a note, and the sentence "This names the advice the assignment follows. It trades nothing and changes no assignment." It sends `POST …/portfolio/advice` and reads the portfolio of the account again.

**"Earlier assignments"**, folded shut to start: a table from the history. Portfolio, Assigned (the instant and who), Ended (the instant, who, and the kind in words; "Not recorded" for an assignment that ended before the platform kept it), Advice (the status in words and the title of the record). The Active assignment is the first row.

**For a ComplianceOfficer**, who has no tab Settings on an account: the tab Holdings of a Custodial account shows a block **Portfolio and advice** under the table of holdings, read only. It is the table of "Earlier assignments", open, read from the history with one call: the first row is the Active assignment, and an account that follows no portfolio and never followed one shows "This account follows no portfolio." The name of a portfolio is text and no link, since the role cannot open a portfolio. The title of an advice record is a link to the page of the record, which the role reads and which shows the portfolio as it was advised. The note of a link is shown. The block has no action. A TenantAdmin and an Adviser do not see it on Holdings: they have the section Portfolio.

## The advice of an order

On Place order ([adviser-portal-place-order.md](adviser-portal-place-order.md)): under the memo, an optional select "Advice it comes from", read when it is opened: the given records of the Customer, as "<title> of <day>", and "None", which is the start. Under it: "Optional. It marks nothing and stops nothing." The preview does not send it. On the page of an order: a row "Advice" with the title and the day of `adviceRecord` as a link to the page of the record, left out when it is `null`.

---

## The review of advice

[advice-review.md](../features/advice-review.md) (accepted and landed 2026-12-24) puts its pages in this cut. Its rules R43 to R46 say what each page does, and its §9 holds the words: each kind of reason in words, how a reason was closed, the sentences of the Review page, the form "No new advice" with the statement that is kept, and the tones. This section says where the pages are.

- **The nav and the Dashboard.** The item **Advice reviews**, `/advice-reviews`, in the group Customers and accounts after Advice records, for a TenantAdmin, an Adviser and a ComplianceOfficer, with the count of the open reasons in the caller's scope. A line **Advice reviews** in "Waiting for someone", fifth, after Alerts, for a TenantAdmin and an Adviser (R43).
- **The list.** `/advice-reviews`: Customer, Reason, About, Raised, Status; the filters Status, which opens on Open, and Reason; no action (R44). With no row under "Open" and no other filter: "No advice is due for review."; under another filter "No reason matches these filters." and "Clear filters".
- **The tab Advice.** A line above the sections: "Due for advice review since <instant>: <n> open reasons." in the tone `attention`, or "Not due for advice review.", each with a link "Review" (R45).
- **The Review page.** `/customers/:id/advice/review`, with the tab Advice current and the nav item Customers current: the summary with "Check now"; "Advice that is looked at"; the risk profile with the day it is to be asked again; the open reasons with their links and "Replace with new advice" beside a reason about a record; "Raise a reason"; the form "No new advice"; and, closed until opened, the past decisions and the closed reasons, each with the pager. A ComplianceOfficer sees no action (R45).
- **The page of a record.** For a record that is looked at, a line "Review" with the days of its last and its next review and the open reasons about it. The form of a record and the dialog "Give" say how many open reasons the give closes (R46).
- **An account.** In the section Portfolio of the tab Settings, and in the block Portfolio and advice that a ComplianceOfficer reads on the tab Holdings: each open reason about the assignment, in words, under the advice link (R46).
- A page of this section marks nothing as wrong, and proposes no advice.

---

## Server part

Two changes, each to the Feature Spec that owns the rule.

### S1. The prefix `/advice-records`

[bff-adviser-portal.md](../features/bff-adviser-portal.md) R20 and §8.3: the allow-list of the Adviser Portal BFF gains `/advice-records` (`GET`; `advice.read`; advice-records R39). The list calls it. advice-records §8 left the prefix to this cut. The Customer Portal BFF does not gain it.

Test, in `Bff/BffApiTests`: a signed-in session is proxied to `GET /advice-records`.

### S2. The rich seed

[rich-demo-seed.md](../features/rich-demo-seed.md) gains a rule: on a full run, after the fact finds and the assessments of [adviser-portal-advice.md](adviser-portal-advice.md) S1, some of those Customers get advice records, written and given by their Adviser through the commands of the feature, with invented texts (advice-records point 24; advice-assignments point 18).

- One record that was given and accepted, with one recommendation whose profile match is `Named`, for the account that follows that portfolio; the assignment of that account is linked to it and reads `Follows`.
- One record in preparation with a departure and no reason yet.
- One record that was given with a departure and its reason, with no decision.
- One record that was given and is replaced by a later given record that says `Keep`.
- One record that was given and withdrawn.
- One assignment with a note and no recommendation. Every other seeded assignment has no advice link, and every seeded Tenant has the setting off.

The step is `RichSeedAdviceRecords`, after the step that assigns the portfolios. A top-up run writes none of it. `TestSeed` and the demo seed do not change.

The later assessment of the Customer with two is set to Balanced, so that the portfolio advised to that Customer is a departure.

Test, in `RichSeed/RichSeedWholeRunTests`: a whole run leaves each of the six, and a second run changes nothing.

### S3. The prefix `/advice-review-reasons`

Accepted and landed 2026-12-24 ([advice-review.md](../features/advice-review.md) R43). [bff-adviser-portal.md](../features/bff-adviser-portal.md) §8.3: the allow-list of the Adviser Portal BFF gains `/advice-review-reasons` (`GET`; `advice.read`). The list and the count call it. The routes of one Customer's review are under `/users`, which the list has. Test, written first, in `Bff/BffApiTests`: a signed-in session is proxied to `GET /advice-review-reasons`.

---

## Acceptance (AR)

| ID | Behaviour |
| --- | --- |
| AR1 | The tab Advice shows the section Advice records under Risk profile, with the columns as written, "No advice record yet." with none, and "New advice record" only for a person who may write. |
| AR2 | The section Fact find shows the sentence of a kept version while `kept` is `true`, and a link for each earlier kept version. The page of a version shows the version with its sentence and no action. Both sentences say "advice or a review of advice" ([advice-review.md](../features/advice-review.md) R45; accepted and landed 2026-12-24). |
| AR3 | The page of a record shows the heading, the scope, what it rests on, the recommendations, the other advice and the firm's notes with their sentence. For a record in preparation it says that what it rests on is as it is now. |
| AR4 | A record in preparation shows "Before this record can be given" with the words of every name of `missing` of the record and of each recommendation, and "Nothing is missing" with none, with the sentence that says what that does not mean. The entry of `Disclosure` is a link ([adviser-portal-disclosure.md](adviser-portal-disclosure.md) DS26; accepted and landed 2026-12-24). |
| AR5 | A card shows the sentence of its profile match in the words of "Words". For `NotNamed` and `NotStated` (accepted and landed 2026-12-25) it shows the reason, or the words of the gap, each under its own label. No match is drawn in a tone. |
| AR6 | A card shows the portfolio folded shut, and opened as the read gives it, with who stated what it is for and when (accepted and landed 2026-12-25). For a given record it says "As it was when the advice was given." and links to the portfolio of today. |
| AR7 | "Give" is disabled while anything is missing. Its dialog sends `givenOn`, `channel` and `rowVersion`, and `adviserId` when a TenantAdmin chose an Adviser (AR41), shows its three sentences, and reads the record again after a 204 and after a 400. "Give" is enabled when `Disclosure` is the only name in `missing`, and the dialog shows a refusal `disclosure_required` ([adviser-portal-disclosure.md](adviser-portal-disclosure.md) DS27, DS28; accepted and landed 2026-12-24). |
| AR8 | "Discard" asks first, sends the discard and returns to the tab. "Edit", "Discard" and "Give" are shown only in preparation. |
| AR9 | "Record the customer's decision" sends the five fields and `rowVersion`; the note is required for "Accepted in part". The page shows the last line as the decision and the others under "Earlier entries". |
| AR10 | "Withdraw" is not shown for a record that is replaced (advice-records R35): the later record is withdrawn first. It opens its dialog with a required note and its sentences; a request that failed keeps the dialog and the note, and says so. A withdrawn record shows the withdrawal and no action. |
| AR11 | "Replace with new advice" opens the form with "Replaces" set. A replaced record says so with a link, and shows no "Replace with new advice" and no "Withdraw". |
| AR12 | The form sends the whole document built from the read, with the `id` of each recommendation that was read and the `rowVersion`. A new record sends `POST` and opens its page. |
| AR13 | In a recommendation the account select does not offer an account that another recommendation names; "A new account" offers "Assign" only; the portfolio select is shown for "Assign" and "Change", lists every active portfolio by name with what the firm states for it, and has nothing chosen to start. |
| AR14 | The form shows the Customer's risk profile over the portfolio select and works out no profile match. A save of an unfinished record is sent as it is. |
| AR15 | A 400 of a save is shown at its field, and a record that is not in preparation shows its sentence and no form. A 409 shows "Someone saved this while you were writing, so yours is not saved. Load what they saved and lose what you typed, or keep yours: the next save then replaces theirs.", reads the record again, and offers "Load what they saved" and "Keep mine". "Save" is disabled until one is chosen, and neither sends anything. "Load what they saved" fills the form with the record as it is now. "Keep mine" leaves what was typed, and the next save sends the `rowVersion` of the record as it is now; a recommendation that the other person removed is sent as a new one. |
| AR16 | The nav shows the item Advice records in the group Customers and accounts, after Portfolios, to the three roles, with no count. `/advice-records` lists the records with the columns as written; the three filters are kept in the address and sent as written. A fourth filter, Disclosure, is kept and sent in the same way ([adviser-portal-disclosure.md](adviser-portal-disclosure.md) DS29; accepted and landed 2026-12-24). |
| AR17 | The Assign control offers the recommendations in force for the account and for a new account, and "No advice" with its text; with nothing chosen it sends `portfolioId` alone. Of a record that has a recommendation for the account it offers that one alone. |
| AR18 | With `advice.assignmentNeedsAdvice` `true` the control shows its sentence with the months, does not offer "No advice", and disables Assign until a recommendation is chosen. A 400 `advice_required` shows the server's detail. |
| AR19 | An assigned account shows its advice link in words, with the record as a link, the decision, the note and who named it. "Link advice" sends the link and reads the portfolio of the account again. |
| AR20 | "Earlier assignments" sends its call only when opened and lists every assignment with how it ended, "Not recorded" for one with no day. |
| AR21 | Place order sends `adviceRecordId` only when a record is chosen, and the preview never. The page of an order shows the row "Advice" only when the item carries a record. |
| AR22 | A ComplianceOfficer sees the section, the page of a record, the page of a version and the list with no action, and the form routes show the sentence for the role and send no call. |
| AR26 | For a ComplianceOfficer the tab Holdings of a Custodial account shows the block Portfolio and advice from one call to the history: every assignment with its portfolio as text, who assigned it and when, how it ended, and its advice link with the record as a link. It shows no action and no link to a portfolio, and an account with no assignment shows its sentence. A TenantAdmin and an Adviser see no such block on Holdings, and the page sends no such call for them. |
| AR23 | DB1, DB3, DB4 and DB5 of [adviser-portal-due-diligence.md](adviser-portal-due-diligence.md) hold for the texts of a record, of a decision, of a withdrawal and of an advice note. |
| AR24 | No page of this cut holds the words "suitable", "unsuitable", "appropriate", "compliant" or "recommended for", and no page chooses, filters or orders portfolios by a risk profile. |
| AR25 | The server part: the prefix `/advice-records` (S1) and the rich seed (S2), by their tests. |
| AR27 | Accepted and landed 2026-12-23 ([advice-document.md](../features/advice-document.md) R35). The page of a given record shows the line "Document": the link for `Succeeded`, "Being made" for `Queued` and `Running` and for `null` in the first two minutes after the give, "Could not be made" for `Failed`, and "No document was made for this record." for `null` after that. While it reads "Being made" the page reads the record again every 5 seconds, and stops when the line reads anything else. A withdrawn record shows the link when there is a file, with its sentence. A record in preparation shows no line. |
| AR28 | Accepted and landed 2026-12-23 ([advice-document.md](../features/advice-document.md) R9, R35). "Make the document" is shown for `Failed` and for `null` on a record given two minutes ago or more, to a holder of `advice.manage` only; it sends the `POST`, reads the record again, and shows a 400 at the button. A ComplianceOfficer and a withdrawn record have no button. |
| AR29 | Accepted and landed 2026-12-23 ([goal-projections.md](../features/goal-projections.md) R38). The form has the section "Projections" with the fields above. A goal or an account that another projection of the form names is not offered, and no return is chosen to start. A save sends `projections` with the whole document, and `errors.Projections` is shown over the section. |
| AR30 | Accepted and landed 2026-12-23 ([goal-projections.md](../features/goal-projections.md) R26, R38). "Work it out" sends the preview and shows its answer, or the words of what is missing. Nothing of it is saved. |
| AR31 | Accepted and landed 2026-12-23 ([goal-projections.md](../features/goal-projections.md) R32, R38). The page of a record shows the block "What this may lead to" for each projection, with its sentences, its table and its assumptions, or the words of its gaps; "Before this record can be given" lists the gaps, and "Give" is disabled while there are any. A ComplianceOfficer sees the block and no form. A record with no projection shows no block. |
| AR32 | Accepted and landed 2026-12-24 ([advice-review.md](../features/advice-review.md) R43). The nav shows the item Advice reviews in the group Customers and accounts, after Advice records, to the three roles, with the count of `GET /advice-review-reasons?status=Open&pageSize=1` when it is above 0. The shell then sends eight count calls for a TenantAdmin and two for an Adviser. "Waiting for someone" has the line Advice reviews, fifth, with that count, for a TenantAdmin and an Adviser. |
| AR33 | Accepted and landed 2026-12-24 ([advice-review.md](../features/advice-review.md) R44). `/advice-reviews` lists the reasons with the columns as written and each kind in the words of its §9; the two filters are kept in the address and sent as written; the list opens on Open and has no action. |
| AR34 | Accepted and landed 2026-12-24 ([advice-review.md](../features/advice-review.md) R45). The tab Advice shows the line of the review above its sections, in the tone `attention` while the Customer is due. |
| AR35 | Accepted and landed 2026-12-24 ([advice-review.md](../features/advice-review.md) R45). The Review page shows the summary, the records that are looked at with their days, the risk profile with its day, and each open reason in words with its link; a reason about a record offers "Replace with new advice". "Check now" sends the check and reads the page and the count again. |
| AR36 | Accepted and landed 2026-12-24 ([advice-review.md](../features/advice-review.md) R20, R45). "Raise a reason" sends the note and reads the page and the count again; a 400 is shown in the dialog. |
| AR37 | Accepted and landed 2026-12-24 ([advice-review.md](../features/advice-review.md) R29 to R32, R45). The form "No new advice" lists the open reasons, all ticked but one of an account that follows advice no longer in force, with a sentence that says where that one is settled; it takes the note and shows the statement that is kept; with no open reason it has no list and says what recording a review does; it is not shown for a Customer with no reason and no advice that is looked at. It sends `{ reasons, note }`. A 400 is shown at its field, and a 409 with its sentence, after which the page is read again. |
| AR38 | Accepted and landed 2026-12-24 ([advice-review.md](../features/advice-review.md) R45). A ComplianceOfficer reads the list, the line and the Review page and sees none of the three actions. The past decisions and the closed reasons open on demand, each with the pager. |
| AR39 | Accepted and landed 2026-12-24 ([advice-review.md](../features/advice-review.md) R46). The page of a record that is looked at shows the line "Review" with its days and the open reasons about it. The form of a record and the dialog "Give" say how many open reasons the give closes, when there are any. |
| AR40 | Accepted and landed 2026-12-24 ([advice-review.md](../features/advice-review.md) R46). The section Portfolio of an account, and the block Portfolio and advice, show each open reason about the assignment under the advice link. |
| AR41 | Accepted and landed 2026-12-24 ([advice-records.md](../features/advice-records.md) R25). In the dialog "Give" a TenantAdmin chooses the Adviser who gave the advice. The choice to start sends no `adviserId`; any other sends the id of that Adviser. The list leaves out the Customer's Adviser and marks a disabled one. An Adviser sees the sentence in the place of the select, and is sent no call under `/users/advisers`. |

---

## Tests

The portal tests of `src/AdviserPortal` are the executable form of the rows.

| Rows | Where |
| --- | --- |
| AR1, AR2 | `features/advice/AdviceRecordsSection.test.tsx`, `FactFindSection.test.tsx`, `FactFindVersionPage.test.tsx` |
| AR3–AR6 | `features/advice/AdviceRecordPage.test.tsx` |
| AR7–AR11, AR41 | `features/advice/AdviceRecordActions.test.tsx` |
| AR12–AR15 | `features/advice/AdviceRecordFormPage.test.tsx` |
| AR16 | `features/advice/AdviceRecordsPage.test.tsx`; `layouts/ShellLayout.test.tsx` |
| AR17–AR20 | `features/portfolios/AssignAdvice.test.tsx`, with both values of the setting of the Tenant |
| AR21 | `features/orders/PlaceOrderPage.test.tsx`, `Orders.test.tsx` |
| AR22, AR26 | `app/complianceOfficer.test.tsx`; `features/accounts/HoldingsTab.test.tsx`, as a ComplianceOfficer and as an Adviser |
| AR23 | `features/advice/AdviceBrowser.test.tsx` |
| AR24 | `features/advice/adviceWords.test.ts`, which reads the sources of `features/advice`, of `features/adviceReview` and of the Assign control for the words, and for a sort or a filter of portfolios |
| AR25 | Functional tests: "Server part" |
| AR27, AR28 | `features/advice/AdviceRecordDocument.test.tsx` |
| AR32 | `layouts/ShellLayout.test.tsx`, `features/dashboard/DashboardPage.test.tsx` |
| AR33 | `features/adviceReview/AdviceReviewsPage.test.tsx` |
| AR35–AR38 | `features/adviceReview/AdviceReviewPage.test.tsx`; for the ComplianceOfficer also `app/complianceOfficer.test.tsx` |
| AR34, AR39, AR40 | `features/adviceReview/AdviceReviewLines.test.tsx` |

What the server decides is not proved here: the profile match, what a record needs, what a give keeps, which recommendation may be named, the gate of the setting.

The pages were looked at in a browser before the cut landed, at 1280, 800 and 390 pixels, in both themes, with the calls answered from fixtures and not from the rich seed.

### Settled while building

- **Place order reads the list of the given records only**, and not each record.
- **The choice of advice in the Assign control reads "Assign <portfolio>", "Keep <portfolio>" or "Change to <portfolio>"**, by the action of the recommendation.
- **A new recommendation starts as "A new account" with "Assign this portfolio"**, and with no portfolio chosen (AR13).
- **A text whose field is hidden is not sent**: what a change means, for an action that changes nothing; what changed from the earlier advice, for a record that replaces none; a goal that is no longer on the fact find.
- **The section Portfolio on the tab Settings names the portfolio the account follows** in a line of its own, over the advice link.

---

## Points confirmed

Each point states the recommendation, which the sections above are written by, and the alternative. All fourteen were confirmed on 2026-12-23, thirteen as recommended and point 12 as it now reads.

1. **The advice records are a third section of the tab Advice, with a page per record.** Recommended: a record is read with the fact find and the risk profile it rests on, and its page holds what a person does with it (PS8). Alternative: a tab "Advice records" of its own, an eighth.
2. **A page that reads and a form that writes.** Recommended: the form saves, and the page shows what the server worked out: the profile matches and what is still missing. The portal works neither out. Alternative: the form shows the match as the person chooses a portfolio, from the portfolios' suited profiles and the Customer's profile, which is a second copy of a rule of the server.
3. **"Give" is a dialog with three sentences and no second confirmation.** Recommended: it is the one step of this cut that cannot be undone, so the dialog says what it fixes. Alternative: a page of its own that shows the whole record once more.
4. **The decision is a dialog on the page of the record.** Recommended. Alternative: a form page.
5. **The list of the firm is a nav item in Customers and accounts, with no count.** Recommended: nothing of an advice record waits for another person, and a count would read as work. A TenantAdmin finds the departures with the filter (advice-records point 16). Alternative: a nav group "Advice" of its own, which the review reasons of AD10 would join.
6. **The portfolio select is not filtered and not ordered by the Customer's risk profile.** Recommended: it lists every active portfolio by name, with what the firm states for each as text, and has none chosen. A list that puts the "matching" portfolios first, or shows only them, would be the platform recommending (advice-records R5, its point 3). Alternative: a checkbox "Only portfolios your firm states for this profile", off to start.
7. **The firm's notes are on the page under their own heading, with a sentence that the Customer does not read them.** Recommended: a person who writes a note about a Customer's circumstances should know who reads it. Alternative: no sentence.
8. **The portfolio of a recommendation is folded shut.** Recommended: a record with three recommendations would otherwise be three tables of lines. Alternative: always open.
9. **The Assign control has an optional choice of advice, and "No advice" with an optional reason.** Recommended: as the server (advice-assignments R2, R8): nothing is asked for while the setting is off. Alternative: the control asks for one of the two always, which is stricter than the server.
10. **The control reads the Tenant's setting and says what the firm asks for.** Recommended: a person learns the rule before the refusal. The server still decides. Alternative: show only the refusal.
11. **The recommendations for the control are read from the given records of the Customer, one call per record.** Recommended: no server change; a Customer has few given records in force. Alternative: a new read, `GET /accounts/{id}/portfolio/recommendations`, that returns exactly what may be named.
12. **The history of assignments is in the section Portfolio, folded shut, and a ComplianceOfficer reads it on the tab Holdings.** A TenantAdmin and an Adviser have it where the Assign control and "Link advice" are. A ComplianceOfficer has no tab Settings, holds `advice.read` so that the role can look at what the firm advised, and today sees nothing of the portfolio of an account. So the role gets a read-only block on Holdings, from the one call the role may make, with the record as a link and the portfolio as text. No server change. Alternative A: nothing for the role yet, which was the first form of this point. Alternative B: a tab Settings for the role, which would hold one read-only section under a name that says otherwise.
13. **The advice record of an order is one optional select.** Recommended: as the server (advice-assignments R21). Alternative: leave it out of the page and keep it for the API.
14. **The rich seed gets advice records in this cut.** Recommended: as [adviser-portal-advice.md](adviser-portal-advice.md) point 11. Alternative: fixtures only.

### Found while writing

- **A ComplianceOfficer reads a portfolio here that the role cannot open.** The card shows the portfolio as the advice record carries it. The link "The portfolio today" is not shown to the role, which holds no portfolio permission. For the same reason the block on Holdings names a portfolio as text.
- **Before this cut a ComplianceOfficer saw nothing of the portfolio of an account.** The Target column and the line about a portfolio are left out for the role, because they read the portfolio itself ([adviser-portal-compliance-officer-accounts.md](adviser-portal-compliance-officer-accounts.md)). The history of assignments carries the name of each portfolio and takes `advice.read`, so the block needs no other read.
- **The choice of advice in the Assign control costs a call per given record.** It is read only when the select is opened, and not at all in the common case of today, where nothing is named.
- **A recommendation for a new account that another account holds is still offered by the control.** The portal cannot know it without the portfolio of every account. The server refuses it (advice-assignments R7), and the control shows its sentence, which since 2026-12-24 says what to do on the other account: link other advice there, say why it follows none, or take the portfolio off.
- **The form cannot show a profile match before a save.** A person saves and reads the page. Point 2 names the alternative.
- **The decision of the Customer and the "decision" of due diligence are both on the customer page**, on two tabs. This cut says "the customer's decision" everywhere.
- **With the setting on, the Assign control of today would only show a refusal.** This cut is what makes the setting usable in the portal (advice-assignments §9).

---

## Still open

- The review reasons of advice (AD10) have their spec, [advice-review.md](../features/advice-review.md) (accepted and landed 2026-12-24), and their rows AR32 to AR40: a nav item with a count, a list, a Review page under the tab Advice.
- The disclosure beside the give (AD7) has its spec, [adviser-portal-disclosure.md](adviser-portal-disclosure.md) (accepted and landed 2026-12-24). The advice document on the page of a record has its spec, [advice-document.md](../features/advice-document.md) (AD8; accepted and landed 2026-12-23), and its rows AR27 and AR28.
- The projection of a goal has its spec, [goal-projections.md](../features/goal-projections.md) (AD9; accepted and landed 2026-12-23), and its rows AR29 to AR31. It is of a goal of the record and not of a recommendation.
- A read of the recommendations that may be named for an account (point 11).
- A comparison of the portfolio as it was advised with the portfolio of today, side by side on a page. The check of AD10 compares the suited profiles and the target lines and raises a reason ([advice-review.md](../features/advice-review.md) R16, R17; accepted and landed 2026-12-24); the page of a record still shows the portfolio as it was, with a link to the portfolio of today.

---

## Changes to other docs

Made on 2026-12-23, when this file was accepted. The rows of the landing were made with the code.

| Doc | Change |
| --- | --- |
| [adviser-portal-advice.md](adviser-portal-advice.md) | The tab has a third section; the section Fact find says "kept" and links the earlier versions. History row |
| [adviser-portal-nav-groups.md](adviser-portal-nav-groups.md) | "Groups": the item Advice records, with no count; the numbers of items of each role. History row |
| [adviser-portal-page-structure.md](adviser-portal-page-structure.md) | Routes: the five routes. PS12: for a ComplianceOfficer the tab Holdings holds the block Portfolio and advice. PS15: the section Portfolio holds the advice link and the earlier assignments. History row |
| [adviser-portal-compliance-officer-accounts.md](adviser-portal-compliance-officer-accounts.md) | The table of the tabs of an account and CO4: Holdings shows the block Portfolio and advice for the role, with its one call. History row |
| [adviser-portal-portfolios.md](adviser-portal-portfolios.md) | P5, P13: the Assign control has a choice of advice and reads the Tenant's setting. New rows for the advice link, "Link advice" and the earlier assignments. History row |
| [adviser-portal-place-order.md](adviser-portal-place-order.md) | The select "Advice it comes from" under the memo. History row |
| [adviser-portal.md](adviser-portal.md) | Routes: the five routes |
| [adviser-portal-page-pass.md](adviser-portal-page-pass.md) | "Tones": what a record in preparation still needs |
| [README.md](README.md) | The row of this file |
| [features/bff-adviser-portal.md](../features/bff-adviser-portal.md) | §8.3: the prefix `/advice-records` (S1), and the pages that call the routes under `/users` and `/accounts`. History row |
| [features/advice-records.md](../features/advice-records.md), [features/advice-assignments.md](../features/advice-assignments.md) | §8 and §9: the pages are this file, and the prefix is added. §9.1: the rich seed. History rows |
| [features/rich-demo-seed.md](../features/rich-demo-seed.md) | A new rule for the advice records and the advice links (S2), and its row in §9. History row |
| [features/compliance-role.md](../features/compliance-role.md) | R23: the page of a record, the page of a version and `/advice-records` for the role, and the block Portfolio and advice on the tab Holdings of an account. History row |
| [advice-roadmap.md](../roadmaps/advice-roadmap.md) | §9 step 6 and its list of portal specs: accepted. With the code: §1.1 and §3 |
| [docs/README.md](../README.md), [function-plan.md](../function-plan.md) | "Current work" names this file as open |

---

## History

What changed in this file after it was written. The text of each change is in git.

| Date | Change |
| --- | --- |
| 2026-12-23 | Written, for review. Fourteen points wait for confirmation |
| 2026-12-23 | Point 12 decided: a ComplianceOfficer reads the assignments of an account and their advice links in a read-only block on the tab Holdings (AR26). "Still open" loses the point |
| 2026-12-23 | Accepted. The fourteen points confirmed, thirteen as recommended and point 12 as it now reads; "Changes to other docs" made. Not landed |
| 2026-12-23 | Landed. "Tests" says where the tests are, the suggested cuts are gone, and "Settled while building" is new. No row changed |
| 2026-12-23 | [advice-disclosure.md](../features/advice-disclosure.md): "Backend prerequisites" names `disclosure` on the item, `Disclosure` in `missing` and `disclosure_required`. No page rule changed. Accepted, not landed |
| 2026-12-23 | [advice-document.md](../features/advice-document.md): "The page of a record" gains the line "Document", and the acceptance table the rows AR27 and AR28. "Still open" loses the document. Accepted, not landed |
| 2026-12-23 | [advice-disclosure.md](../features/advice-disclosure.md): the backend named in the rows above landed. No page rule changed |
| 2026-12-23 | [advice-document.md](../features/advice-document.md): the line "Document" and the rows AR27 and AR28 landed |
| 2026-12-23 | [goal-projections.md](../features/goal-projections.md): "Calls" gains the preview and the read of the assumptions, "The page of a record" the block "What this may lead to", "The form of a record" the section "Projections", "Words" the words of a projection, and the acceptance table the rows AR29 to AR31. "Still open" loses the projection. Accepted, not landed |
| 2026-12-23 | [goal-projections.md](../features/goal-projections.md): AR29 to AR31 landed. The form also keeps in sight what can no longer be chosen, sends nothing while a figure is no number, and offers no projection while the fact find has no goal |
| 2026-12-24 | [advice-review.md](../features/advice-review.md): a new section, "The review of advice", with the list `/advice-reviews`, the Review page, the line on the tab Advice and on the page of a record, and the reasons of an assignment; "Routes", "Calls", "Server part" S3, AR32 to AR40; AR2 and the two sentences of a kept version; "Out" and "Still open". Accepted, not landed |
| 2026-12-24 | [advice-review.md](../features/advice-review.md): AR32 to AR40 and S3 landed. A closed reason that ended says that the advice was withdrawn or the portfolio was taken off the account, since the read does not say which of the two; the account of a reason opens on Settings, and for a ComplianceOfficer on Holdings, where the reasons are. "Tests" says where the tests are |
| 2026-12-24 | [advice-review.md](../features/advice-review.md) R29: AR37, the reason of an account that follows advice no longer in force is not ticked |
| 2026-12-24 | [advice-records.md](../features/advice-records.md) R35: "Actions", AR10 and AR11, no "Withdraw" for a replaced record |
| 2026-12-24 | "Actions" and AR10: a dialog closes only when its request succeeded, or on a 409. "The advice document", AR27 and AR28: a document on its way reads "Being made" and the page follows it. AR15: after a 409 the person chooses which version to write on. Found by the review of the advice items |
| 2026-12-24 | [adviser-portal-disclosure.md](adviser-portal-disclosure.md): "Backend prerequisites", "Words", "The page of a record", "Actions", AR4 and AR7: the line Disclosure, the words of `Disclosure` as a link, and "Give" enabled when it is the only name. "The records of the firm" and AR16: a fourth filter. "Out" and "Still open". Accepted, not landed |
| 2026-12-24 | [adviser-portal-disclosure.md](adviser-portal-disclosure.md): the line Disclosure, the words of `Disclosure` as a link, the give under the setting and the fourth filter landed as written |
| 2026-12-24 | [advice-records.md](../features/advice-records.md) R25: "Calls", "Actions", AR7 and AR41, the Adviser who gave the advice in the dialog "Give". Accepted and landed |
| 2026-12-24 | [advice-assignments.md](../features/advice-assignments.md) R6, R7: "The advice of an assignment" and AR17, the control offers no recommendation for a new account of a record that has a recommendation for the account; a recommendation that another account holds is refused with a sentence that says what to do there. Found by the review of the advice items. Accepted and landed |
| 2026-12-25 | [advice-records.md](../features/advice-records.md) R23, R27: "Words", the card, the form, AR5 and AR6: a reason is asked for and shown for `NotStated` too, and the portfolio says who stated what it is for. Accepted and landed |
