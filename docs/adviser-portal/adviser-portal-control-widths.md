---
title: Adviser Portal — Control widths
status: accepted
phase: 2
language: en
created: 2026-12-04
updated: 2026-12-04
related:
  - README.md
  - adviser-portal-visual-language.md
  - adviser-portal-page-pass.md
  - adviser-portal-accounts-list.md
  - adviser-portal-place-order.md
  - frontend-conventions.md
  - ../roadmaps/adviser-portal-interface-roadmap.md
  - ../glossary.md
---

# Adviser Portal — Control widths

Portal cut for how wide an input, a select and a button are. It is item **UI10** of [adviser-portal-interface-roadmap.md](../roadmaps/adviser-portal-interface-roadmap.md), step 10 of its §8. It owns the rows `CW` below. It owns no page: each page contract keeps its rows.

The [visual language](adviser-portal-visual-language.md) set the height and the text size of a control and left its width to each page. No page decided it: a control took the width of whatever held it. So a date was as wide as a memo, a select with three options as wide as the page, and the button of a form as wide as its card. This file gives a control one of four widths by what it holds, and makes a button as wide as its words.

This cut needs **no server change**: no route, field, permission, problem code or BFF prefix.

**Status is `accepted`** (2026-12-04), landed 2026-12-04, every pass of "Passes landed". It is the build contract of UI10, with the [visual language](adviser-portal-visual-language.md) for every other measure. "Points confirmed" lists what this file decides.

## What was measured

Forty pages were drawn in a browser at a window of 1,440 px, where a page is 1,176 px wide, as a TenantAdmin, with the calls answered from fixtures (2026-12-04). The width of every input, select and button was read from the page.

| What is seen | Where | Width |
| --- | --- | --- |
| Each filter of a list fills the page, and the filters are stacked one under another | Bank receipts, Customers, Transactions, Orders, Withdrawals, Transfers, Custody movements | 1,144 px |
| Every field and the button fill the page | Transfer, Convert | 1,110 px |
| The button of the form is as wide as its card | New customer, New adviser, Profile, New account, Add bank account, Edit customer, Edit adviser, New portfolio, Transfer securities, Adjust | 478 px |
| A date or a currency is as wide as its card | The interest rate form, the two fee schedule forms, the corporate action form, Period close | 638 to 734 px |
| Two fields side by side take half of the card each | The bands of the three schedule forms, the ratio of a share split, Minimum and Cap | 303 to 315 px |
| A count and a file input fill the card | The migration batch form | 862 and 896 px |

Six pages did not draw a control with these fixtures and were not measured: New transaction, Withdraw, Close account, the customer page, the Dashboard and the ledger check.

Three causes, by reading the code before this cut:

1. **A width that a page asks for is not applied.** Thirteen of the 16 filter bars pass a width to the field (`className="w-56"`, 224 px), and one, the corporate actions list, passes none. `Field` gives each of its children the full width by a child selector, and that selector wins over the class on the control. The page asks for 224 px and the control is drawn at 1,144 px. The field itself is also full width, so each filter takes a line of its own. The accounts list and the advisory fee days of an account are right because they put each field in a `div` that has the width.
2. **A button that is a direct child of a form is stretched.** The forms are a column (`flex flex-col`), and a column stretches each child to its width. Eleven buttons of feature code carry `self-start` and two carry `w-fit` to undo this, each in its page.
3. **No rule says how wide a control is.** Each form page picks a cap for the whole page (512, 672, 768 or 896 px, or none), and every control fills it.

The page pass wrote "The forms need no pass", because every form is on the shared controls ([adviser-portal-page-pass.md](adviser-portal-page-pass.md), "Found while writing"). That is true of their colours and their height. It is not true of their width, which the shared controls do not set.

---

## Current slice

**In**

- Four widths of a control, and which one a field has, by what it holds.
- A row of fields: fields side by side at their own widths.
- The filter bar of a list: its fields in one row.
- A button as wide as its words, and the row of actions of a form.
- A narrow page that starts where every page starts, at the left.
- The two forms with no cap, Transfer and Convert, with the cap of the other forms under an account.
- A rule that feature code names no fixed width, with a test.

**Out**

- The height and the text size of a control, a label and a button. They stay ([visual language](adviser-portal-visual-language.md), "Type and measures"), with one exception: a button on the line of a control has the height of the control (CW8).
- The words of any page, the order of the fields of a form, and the order of the actions of a form.
- The cap of each page (512, 672, 768 and 896 px). Each page keeps the one it has; one set of caps is left open.
- The two columns of Place order, and its footer ([adviser-portal-place-order.md](adviser-portal-place-order.md)). Its fields take the widths of this file.
- The width and the footer of a dialog. A field in a dialog is as wide as the dialog, as today.
- The width of a table and of its columns.
- A radio, a checkbox and the segmented field: each is as wide as its words already.
- The Customer Portal and the Back Office.
- Any server change.

---

## Routes

None is added or changed.

---

## Session

Unchanged. BFF cookie. Missing / dead session → authorize flow. Wrong role → `/forbidden`.

---

## Calls

None is added or changed.

---

## The four widths

A control has one of four widths. The width says how much the field expects, so a reader sees at a glance which field takes a date and which a sentence.

| Width | Measure | Holds |
| --- | --- | --- |
| `short` | 160 px (10rem) | A date. A time. A currency: a select of currencies, or a code typed. A rate, a percentage, a weight, an FX rate. A count. A tax year. A symbol typed alone |
| `standard` | 224 px (14rem) | An amount of money. A quantity, a price, a cost. A select of a fixed list of words: a status, a kind, a type, a direction, a reason, a frequency. A date with a time. Any field that no other row names |
| `long` | 320 px (20rem) | A name of a person, an account, a portfolio, a bank or a batch. An email. A password. A reference, an account number, an id. A search inside a form. A select of things the firm has: an adviser, a customer, an instrument, a portfolio, a bank account, a client money account, a report |
| `full` | The width of the form, at most 480 px (30rem) | A memo. A note. The instrument field of Place order, with the list under it. A file input |

`standard` is the default: a field that passes no width has it.

Why these measures. A date with its picker needs 128 px and "Select a currency" 137 px, so `short` is 160 px, not less. The longest status of a list, "Waiting for approval", needs 152 px in a select, and 224 px is the width that the filter bars ask for most often. These three were read from the page. An email address of 32 letters needs about 240 px, by estimate.

How the table is read, for the cases it does not name:

- **The start of a band is an amount**, so it is `standard`; its rate is `short`.
- **The two numbers of a ratio are counts** ("New shares", "For every held"), so each is `short`.
- **A select of rates is `short`** (the RWT rate), as a rate typed is.
- **A select of two or three fixed words is `standard`**, also when its words are short ("New Zealand", "Foreign"). One rule for every select of words is worth more than 64 px.
- **The percentages of a portfolio are `short`**: the weight of a line, "Drift absolute", "Drift relative" and "Cash residual". "Minimum trade" is an amount.
- **An instrument typed as a search inside a form is `long`** (the corporate action form). The instrument field of Place order is `full`, because its list of matches is under it.
- **A note that is a one-line input is `full`**, as a note in a text area is (Period close, the match page of a bank receipt).

Rules for every width:

- **Below 640 px (`sm`) every field is as wide as what holds it.** A fixed width is for a window with room.
- **A control is never wider than what holds it.** A `long` field in a narrow card shrinks to the card.
- **The label is above the control and is not wrapped.** In a column of fields a label may be longer than its control.
- **A sentence under a field is not held to the width of its control.** A note, a help text and an error are as wide as the form allows, at most 480 px.
- **A text area is as wide as what holds it, at most 480 px.**
- **A field in a dialog is `full`**: as wide as the dialog.

---

## A row of fields

Fields that belong together are side by side in a row: the start and the rate of a band, the two numbers of a ratio, Minimum and Cap, the instrument and the weight of a portfolio line, a currency and its total.

- Each field of a row has its own width. A row does not divide its card in halves or thirds.
- The fields are 12 px apart. When the row has no room, a field moves to the next line.
- The controls of a row are on one line, also when one field has a note or an error under it.
- A button of a row ("Remove", "Find", "Search", "Show") is after the last field, on the line of the controls, with their height.
- A button that adds a row ("Add band", "Add line", "Add amount") is under the rows, at the left.

The three fields at the head of the migration batch form (Name, Previous provider, As at) are a row: two `long` and one `short`, not three thirds.

---

## The filter bar

The filters of a list are one row above the table (`FilterBar`).

- **Every filter is `standard`**, whatever it holds: a search, a select of a status, a select of advisers. A list has few filters, and a row of equal fields reads as one thing.
- Two exceptions: **a date is `short`** (From and To of the advisory fee days of an account), and **a field that takes an id is `long`** (Account and Customer of the transactions list), because an id of 36 letters does not fit in 224 px.
- A checkbox and "Clear filters" are in the row, after the fields, as on the accounts list.
- When the row has no room, a filter moves to the next line. Below 640 px each is as wide as the page.

The accounts list changes with this rule: its search goes from 256 px to 224 px and its three selects from 144 and 128 px to 224 px each. Its four fields are then 932 px with their gaps, where they are 708 px today. With the checkbox the row still fits a window of 1,440 px, where a page is 1,176 px; "Clear filters", which is shown when a filter is set, may move to a second line.

---

## Buttons

- **A button is as wide as its words and its icon.** No button is stretched to what holds it: not in a form, not in a card, not in a row. This is the default of `Button`, so no page has to ask for it.
- **The actions of a form are one row at its end** (`FormActions`): the button that sends the form, and "Review", "Confirm", "Back" and "Cancel" where the form has them. The row starts at the left, under the fields. The buttons are 8 px apart, in the order the page has today.
- The footer of Place order stays as its spec sets it: the order in words at the left, "Cancel" and "Review order" at the right.
- A select is not a button for this rule. It has the width of its field.

---

## The form and the page

- **A page starts where every page starts.** Today a page with a cap is centred: the title of the accounts list is 272 px from the left of a window of 1,440 px, the title of "New trade fee schedule" 508 px and the title of "New customer" 588 px. A page with a cap is narrower from the right: its title and the left edge of its cards are where those of a list are.
- Each page keeps the cap it has. A `full` field is at most 480 px also on a page whose cap is wider.
- **Transfer and Convert have the cap of the other forms under an account, 512 px.** They have none today.
- A card that holds a table is as wide as its page allows, as before.

---

## Shared components

Where the rules live, so that a page does not write a width.

| Component | Change |
| --- | --- |
| `TextField`, `SelectField` (`components/portal.tsx`) | Take `width`: `short`, `standard`, `long` or `full`. With none, `standard`. The field has `data-width` with the value |
| `Field` (`components/ui/field.tsx`) | Takes `width` in the same way, for a field that feature code builds itself (the fee schedule forms and the two previews). It no longer gives every child the full width |
| `FieldRow` (`components/portal.tsx`), new | A row of fields, with `data-slot="field-row"`. From 640 px it moves each child that is not a field (a button, a link drawn as a button) down to the line of the controls |
| `FilterBar` (`components/portal.tsx`) | Has `data-slot="filter-bar"`. Its fields need no wrapper |
| `FormActions` (`components/portal.tsx`), new | The row of actions of a form, with `data-slot="form-actions"` |
| `Button` (`components/ui/button.tsx`) | As wide as its content by default. It writes its size as `data-size`, which the tests of CW8 read |
| `Textarea` (`components/ui/textarea.tsx`) | At most 480 px wide |
| `Page` (`components/portal.tsx`) | A cap makes the page narrower from the right |

The four measures are named in one place, the `Field` component. Its control is an `Input`, a `SelectTrigger`, or an element of feature code marked `data-control`: the list of instruments of Place order and the file input of the migration batch form.

**Feature code names no fixed width.** No file under `src/features` has a class that sets a fixed width (`w-56`, `w-[14rem]` and the like), and no `Button` of feature code has a width class or `self-start`. `w-full`, `w-fit`, `w-auto`, `min-w-*` and `max-w-*` on an element that is not a control are not part of the rule: they are layout. Today feature code has 27 fixed widths, every one on a field or around one.

---

## Passes

One landing for the shared components, then one pass per nav group, as the page pass had ([adviser-portal-page-pass.md](adviser-portal-page-pass.md), "Passes"; the same groups and feature folders).

The first landing changes every page at once: every field becomes `standard`, every button as wide as its words, every filter bar a row, every narrow page starts at the left. A pass then gives the fields of its group the widths that are not `standard`, makes their rows a `FieldRow` and their actions a `FormActions`, and removes the fixed widths of its folders. Between the first landing and its pass a page is not broken: a name is in a field of 224 px, not 320 px.

After a pass the Adviser Portal suite is green and the forms and lists of the group were looked at in the browser, at a wide and a narrow window, in both themes.

### Passes landed

| Pass | Landed |
| --- | --- |
| Shared components | 2026-12-04 |
| 1 Overview | 2026-12-04 |
| 2 Customers and accounts | 2026-12-04 |
| 3 Trading | 2026-12-04 |
| 4 Cash and bank | 2026-12-04 |
| 5 Custody | 2026-12-04 |
| 6 Ledger | 2026-12-04 |
| 7 Firm setup | 2026-12-04 |

---

## Acceptance (CW)

CW1, CW6, CW9, CW10 and CW12 hold from the first landing. The other rows hold for the pages of a pass once that pass has landed.

| ID | Behaviour |
| --- | --- |
| CW1 | `TextField`, `SelectField` and `Field` take `width` and write it as `data-width` on the field: `short`, `standard`, `long` or `full`. With no `width` the value is `standard`. |
| CW2 | Each field of a form has the width of "The four widths", read as that section says. |
| CW3 | Each field of a filter bar is `standard`, but a date, which is `short`, and a field that takes an id, which is `long`. The fields of a filter bar are direct children of the bar. |
| CW4 | Fields that are side by side are in a `FieldRow`: the two fields of a band, the two numbers of a ratio, Minimum and Cap, a portfolio line, a currency and its total, a symbol and its quantity, the head of the migration batch form, and a field with its button. No row is a grid of equal columns. |
| CW5 | The actions of a form are in a `FormActions` at the end of the form, in the order they have today. The footer of Place order is as before. |
| CW6 | A `Button` is as wide as its content, also as a direct child of a column. A select has the width of its field. |
| CW7 | A note, a help text and an error under a field are not held to the width of its control. A text area is at most 480 px wide. |
| CW8 | A button of a `FieldRow` has the default size, the height of a control. |
| CW9 | A page with a cap starts at the left edge of the page, as a page with none. Each page has the cap it had. |
| CW10 | Below 640 px a field is as wide as what holds it. Above, a control is never wider than what holds it. |
| CW11 | Transfer and Convert have the cap of 512 px. |
| CW12 | No file under `src/features` has a fixed width class, and no `Button` of feature code has a width class or `self-start`. Until the seventh pass lands, the folders not passed yet are excepted. |
| CW13 | No route, call, permission, role gate, label, sentence or message changes. The order of the fields and of the actions of every form is as before. Every portal test that does not read a width class passes unchanged. |

---

## Tests

Portal tests assert the meaning, never a class or a size in pixels: the test environment has no layout. The portal tests of `src/AdviserPortal` are the executable form of these rules. Each block is in the test file of its page and is named after the rows it asserts ("adviser-portal-control-widths CW2, CW5" and the like):

| Rows | Where |
| --- | --- |
| CW1 | `components/FieldWidth.test.tsx`: the default and each value of `width` on `TextField`, `SelectField` and `Field` |
| `FieldRow`, `FormActions`, the filter bar | `components/FieldRow.test.tsx`: the slot of each, with its fields and buttons inside |
| CW2–CW5, CW8 | One test per form and per filter bar, in the test file of its page, with the helpers of `src/test/fieldWidths.ts`: `notStandard` reads the fields of a form as pairs of label and `data-width` and names those that are not `standard`; `fieldRows` the labels and buttons of each `field-row`; `formActions` the words of the buttons of each `form-actions`; `filterBar` the fields of the bar that are not its direct children, and those that are not `standard`. A row's button is read by its `data-size` |
| CW12 | `src/controlWidth.test.ts`, which reads every source under `src/features` that is not a test, as `src/statusTone.test.ts` does, and names the file and the line of a fixed width class, and of a `Button` with a width class or `self-start` |
| CW13 | Every other portal test, unchanged |

Not asserted by a test: CW6, CW7, CW9, CW10, CW11 and every measure. Each landing was looked at in a browser before it landed (2026-12-04): the forms and the lists of the group, at 1,440 px and 600 px, in both themes, as a TenantAdmin, with the calls answered from fixtures. The widths of the controls were read from the page again, as in "What was measured".

---

## Found while writing

What a reader of the plan should know.

- **Part of this is a defect, not a missing rule.** Thirteen filter bars ask for a width that is not applied (cause 1). The first landing mends it for every list at once.
- **The roadmap's target T1 names "form measures".** UI1 set the measures of a table, a card and a badge, and left a control as it was; UI8 left the forms out. So T1 was not met for forms when UI8 landed.
- **A select is a `button` element.** A rule or a style for "every button" would also make a select as wide as its words. CW6 names the select for this reason.
- **A help text inside a narrow field wraps at the width of the control.** The trade fee schedule form has its help under "Effective from" inside the field. At 160 px it takes six lines. This is why CW7 frees the sentences under a field.
- **80 of the 173 buttons of feature code are the small size (24 px), and a control is 28 px.** Beside an input the two heights show. CW8 mends the buttons of a row; one size for the others is left open.
- **The report forms of `/reports` and of the customer page were not drawn**, because the fixtures had no report. Their fields and their "Generate" button are written like the others and follow the same rules. They were drawn when pass 1 landed, with a report in the fixtures.
- **A portfolio line does not fit the cap of New portfolio.** An instrument (320 px) and a weight (160 px) with the 12 px between them are 492 px; the card of a page capped at 512 px holds 478 px. So on New portfolio the weight is under the instrument, as a row with no room does. The page of a portfolio has no cap, and its lines are one row each. "One set of caps" in "Still open" would decide it.
- **A filter of a list that is not in a filter bar stays `standard`.** The schedules and the history of `/reports` filter by a report with a select above the list, not in a `FilterBar`; it is `standard`, as a filter is, and not `long`, as a select of reports in a form is.
- **No dialog holds a `TextField` or a `SelectField`.** Every field of a dialog is a text area, which is as wide as the dialog up to 480 px. "A field in a dialog is `full`" had no case.
- **An existing test and the suite are not safe under load, before and after this cut.** "lists the movements in suspense by default" of custody movements finds its table before the rows arrive, and failed in two full runs during this cut while it passed alone every time; it now runs before the filter test of its file, in its old place. A full run of the portal suite also reports, in about one run in two, an unhandled jsdom error ("Cannot read properties of null (reading '_location')") from a test file that changes from run to run, which the run before this cut reports as well. Neither comes from a test of this file, and neither was mended here.

---

## Points confirmed

Accepted 2026-12-04 as recommended. Each point states the choice, written into the sections above, and the alternative that was not taken.

1. **A width by what the field holds, not by the width of the page.** Recommended: the width tells the reader what the field expects, and a date is the same on every screen. Alternative: steps by the width of the window, which still stretches a date on a wide one.
2. **Four widths: 160, 224, 320 and at most 480 px.** Recommended: each is about 1.4 times the one before, and each was checked against what it holds. Alternative: three widths, with a name and an amount in the same one.
3. **`standard` is the default, and it is the width of an amount.** Recommended: an amount is the most common field of the portal, and 224 px is what most pages already ask for. Alternative: `long` as the default, with every figure marked.
4. **Every filter is `standard`.** Recommended: one width in a row of filters, and no judgement per list. It widens the three selects of the accounts list, whose row then has less room ("The filter bar"). Alternative: a filter by its kind, as in a form, which keeps the accounts list as it is and makes each bar uneven.
5. **A button is never stretched, and the actions of a form start at the left.** Recommended: the fields are aligned left, and the eye ends there. Alternative: the actions at the right of the card, as Place order has them beside its sentence.
6. **A narrow page starts at the left.** Recommended: the title is in one place on every page, next to the nav. Alternative: stay centred, as today. This changes where 33 pages sit and can be taken out of this cut without the rest.
7. **Each page keeps its cap.** Recommended: the caps were looked at page by page when they were chosen, and with fixed widths the cap of a form matters less. Alternative: one cap for every form and one for every page of details, here.
8. **The widths live in the shared fields, and a test reads the sources for a fixed width.** Recommended: a rule in each page was not kept, as cause 1 shows. Alternative: review only.
9. **`data-width` on the field.** Recommended: a test asserts the meaning and the class can change, as with `data-tone`. Alternative: a test that names the class.
10. **One landing for the shared components, then seven passes.** Recommended: the worst of it is mended on the first day, and each pass is small. Alternative: everything in one landing.
11. **A button of a row has the height of a control.** Recommended: it is on the same line. Alternative: leave every button as it is.
12. **The item is UI10 of the interface roadmap, and the ids are `CW`.** Recommended: it completes T1. Alternative: rows in the visual language.

---

## Still open

- One set of caps for a page: a form, a page of details, a page with a table.
- One size for a button outside a row: 80 are small and 93 are the default.
- One order for the actions of a form: the main action first or last.
- The widths of the Customer Portal (roadmap UI9).

---

## Changes to other docs

Made when this file was accepted (2026-12-04), but for the last row, which is made as each pass lands. Each doc is changed in place.

| Doc | Change |
| --- | --- |
| [adviser-portal-visual-language.md](adviser-portal-visual-language.md) | "Current slice", Out: the width of a control is this file. "Type and measures": a row for the width of a control, a row for a button, a row for a page with a cap, and the line of what is unchanged. "Where the rules apply": a row for the widths. VL4: a control is as before but for its width. History row |
| [adviser-portal-page-pass.md](adviser-portal-page-pass.md) | "Current slice", Out, and "Found while writing", "The forms need no pass": true of colour and height; the width is this file |
| [adviser-portal-accounts-list.md](adviser-portal-accounts-list.md) | "Filters": each field of the row is `standard` (CW3). History row |
| [adviser-portal-place-order.md](adviser-portal-place-order.md) | "The form": the widths of its fields (CW2); the footer stays. A History section, with its first row |
| [frontend-conventions.md](frontend-conventions.md) | "Style": feature code names no fixed width |
| [README.md](README.md) | The row of this file: accepted. The row of the roadmap says so |
| [adviser-portal-interface-roadmap.md](../roadmaps/adviser-portal-interface-roadmap.md) | §1, UI10, §8 step 10 and §9: accepted |
| [docs/README.md](../README.md) | The roadmap row: UI10 accepted |
| [glossary.md](../glossary.md) | Control width |
| This file, with each pass | "Passes landed": the date of the pass |
