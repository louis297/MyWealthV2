---
title: Adviser Portal — Visual language
status: accepted
phase: 2
language: en
created: 2026-12-03
updated: 2026-12-06
related:
  - README.md
  - frontend-conventions.md
  - adviser-portal.md
  - adviser-portal-dashboard.md
  - adviser-portal-dashboard-work-first.md
  - adviser-portal-page-pass.md
  - adviser-portal-control-widths.md
  - ../roadmaps/adviser-portal-interface-roadmap.md
  - ../adr/0003-react-redux-typescript-vite-tailwind-frontend.md
  - adviser-portal-page-structure.md
---

# Adviser Portal — Visual language

Portal cut for the colours, type and measures of the Adviser Portal. It is item **UI1** of [adviser-portal-interface-roadmap.md](../roadmaps/adviser-portal-interface-roadmap.md), step 1 of its §8. It owns the theme tokens, the defaults of the shared components, the status tones and the rule for a numeric cell. It owns no page: a page contract keeps its own rows.

The portal has the neutral theme it was created with: greys with no colour of its own, numbers aligned left in every table, a status as a grey badge whatever it means, and a warning as an amber text class written in the page. The design review of 2026-12-03 chose direction A of the mockups (roadmap K1). This file turns that direction into rules.

This cut needs **no server change**: no route, field, permission, problem code or BFF prefix. So it is a portal spec and not a Feature Spec (roadmap §1).

**Status is `accepted`** (2026-12-03), landed 2026-12-03. It is the build contract of UI1 and, with [adviser-portal-page-pass.md](adviser-portal-page-pass.md), of the page pass, UI8. "Points confirmed" lists what this file decides beyond the roadmap.

Decided by the roadmap, and written as rules here: the dark theme stays, with a set of its own (Q1); the rules live in this file (Q2); an amount has one format (Q9).

---

## Current slice

**In**

- The values of the theme tokens, in a light and a dark set (`src/AdviserPortal/src/index.css`).
- New tokens: five status tones, the count, a tint of the primary colour, and a text size for data.
- The defaults of the shared components: `Table` with a `numeric` cell, `Card`, `Badge`, and `StatusBadge`, `Page` and `Section` of `components/portal.tsx`.
- The first uses: the orders table (the tone of each status, and its two numeric columns), the count in the nav, and the warnings that are an amber text class today.
- A rule that feature code names no colour, with a test.
- A test that every text colour of this file can be read on its ground.

**Out**

- The nav in groups, Profile in a menu, and the page title in the header bar: UI2.
- The layout of any page. The Dashboard is UI3 and UI5, the accounts list UI6, Place order UI7.
- Numeric columns and tones on every other page: the page pass, UI8, in [adviser-portal-page-pass.md](adviser-portal-page-pass.md), which takes the rules of this file to each page ("Where the rules apply").
- The size of a control. A button, an input and a select keep their height and their text size. How wide each is, is [adviser-portal-control-widths.md](adviser-portal-control-widths.md) (roadmap UI10).
- The words of any page. No label, sentence or message changes.
- The typeface. Inter stays, one face for every text.
- The icons, and a logo.
- The look of a chart, and a second series in it: [adviser-portal-chart-look.md](adviser-portal-chart-look.md) (roadmap UI12) sets both. `--chart-3` to `--chart-5` keep their values here, and nothing uses them. `--chart-ref`, the colour of a reference line and of a flow mark, is in `index.css` since [adviser-portal-performance.md](adviser-portal-performance.md) (RT19), with the values of the chart look. `--chart-2` has a value since [adviser-portal-dashboard-net-worth-parts](adviser-portal-dashboard-net-worth-parts.md): the second part of a parts bar.
- The Back Office. The Customer Portal has a look of its own, with its own tokens and measures and the five status tones of this file read for a Customer: [customer-portal-look](../customer-portal/customer-portal-look.md) (roadmap UI9).
- A print style, and a high-contrast theme.
- Any server change.

---

## Routes

None is added or changed.

---

## Session

Unchanged. BFF cookie. Missing / dead session → authorize flow. Wrong role → `/forbidden`.

---

## Tokens

Each token has a value in the light set (`:root`) and in the dark set (`.dark`). The values are written as hex in `index.css`, so that a reader and the test of VL9 can compare them with this table.

The theme toggle keeps its three choices: Light, Dark, System.

### Tokens the portal already has

| Token | Light | Dark | Use |
| --- | --- | --- | --- |
| `--background` | `#F4F5F7` | `#0B1220` | The page ground, behind the cards |
| `--foreground` | `#111827` | `#E6E9EE` | Text |
| `--card`, `--popover` | `#FFFFFF` | `#131C2E` | Cards, tables, menus, dialogs |
| `--card-foreground`, `--popover-foreground` | `#111827` | `#E6E9EE` | Text on them |
| `--primary` | `#0B5F7A` | `#5CC0DE` | The main button, a link, the chosen option. A chart draws its line in `--chart-1` ([adviser-portal-chart-look.md](adviser-portal-chart-look.md)) |
| `--primary-foreground` | `#FFFFFF` | `#06222C` | Text on the primary colour |
| `--secondary`, `--muted`, `--accent` | `#EEF0F2` | `#1E2838` | A quiet button, a quiet fill, a hovered item |
| `--secondary-foreground` | `#374151` | `#D5DAE1` | Text on a quiet button |
| `--muted-foreground` | `#5B6472` | `#9AA3AF` | Labels, notes, table headers |
| `--accent-foreground` | `#111827` | `#FFFFFF` | Text of a hovered item |
| `--destructive` | `#B42318` | `#F87171` | An error, a destructive action |
| `--border` | `#E3E6EA` | `#263042` | The outline of a card, the rule between rows |
| `--input` | `#D5D9DF` | `#334155` | The outline of a control |
| `--ring` | `#0B5F7A` | `#5CC0DE` | The focus ring |
| `--chart-1` | `#0B5F7A` | `#5CC0DE` | The line, the marker and the bar of the first series of a chart ([adviser-portal-chart-look.md](adviser-portal-chart-look.md)) |
| `--chart-2` | `#B8C4CC` | `#56657A` | The second part of a parts bar, External assets on the net worth card ([adviser-portal-dashboard-net-worth-parts](adviser-portal-dashboard-net-worth-parts.md)). It differs from `--primary` in lightness in both sets. It is not a text colour |
| `--chart-axis` | `#A9B1BC` | `#4A5870` | The axis line of a chart, and 0 on a chart that includes 0, a step stronger than a grid line in `--border` ([adviser-portal-chart-look.md](adviser-portal-chart-look.md)). It is not a text colour |
| `--radius` | `0.5rem` | `0.5rem` | A card is 8 px (`lg`), a control 6.4 px (`md`), a badge 4.8 px (`sm`) |
| `--sidebar` | `#111827` | `#111827` | The nav ground. The nav is dark in both sets |
| `--sidebar-foreground` | `#C9CED6` | `#C9CED6` | Nav text |
| `--sidebar-primary` | `#0B5F7A` | `#0B5F7A` | The mark in the nav header |
| `--sidebar-primary-foreground` | `#FFFFFF` | `#FFFFFF` | |
| `--sidebar-accent` | `#1F2937` | `#1F2937` | The current item and a hovered item |
| `--sidebar-accent-foreground` | `#FFFFFF` | `#FFFFFF` | |
| `--sidebar-border` | `#1F2937` | `#263042` | |
| `--sidebar-ring` | `#5CC0DE` | `#5CC0DE` | |

`--accent` stays a grey. A hovered menu item or select option is not tinted with the primary colour.

### New tokens

Each is also named in the `@theme` block, so that a utility exists for it (`bg-status-done`, `text-status-done-foreground`, `bg-count`, `text-data`).

| Token | Light | Dark | Use |
| --- | --- | --- | --- |
| `--status-neutral` | `#EEF0F2` | `#263042` | The fill of a neutral status |
| `--status-neutral-foreground` | `#4B5563` | `#C9CED6` | Its text |
| `--status-progress` | `#E1EBFA` | `#172B4D` | In progress |
| `--status-progress-foreground` | `#1E429F` | `#A9C8FF` | |
| `--status-attention` | `#FFF8EB` | `#3A2A0A` | Needs action |
| `--status-attention-foreground` | `#7A4A00` | `#F6C76B` | Also the colour of a warning sentence on a card or on the page ground |
| `--status-done` | `#E6F4EA` | `#12301F` | Done |
| `--status-done-foreground` | `#14532D` | `#86D9A5` | |
| `--status-failed` | `#FDECEC` | `#3B1518` | Failed |
| `--status-failed-foreground` | `#991B1B` | `#F8A5A5` | |
| `--primary-subtle` | `#E3F1F6` | `#0E3340` | A tint of the primary colour: a chosen row, such as the chosen row of the instrument list of Place order; the chosen segment of `SegmentedField`; the Custodial tag (`CustodyTag` in `components/portal.tsx`, first used on the accounts list, [adviser-portal-accounts-list.md](adviser-portal-accounts-list.md) AL7) |
| `--primary-subtle-foreground` | `#08465A` | `#8AD3EA` | |
| `--count` | `#F59E0B` | `#F59E0B` | A count of work that waits |
| `--count-foreground` | `#1F1300` | `#1F1300` | |
| `--text-data` | `0.8125rem` | `0.8125rem` | 13 px: the text of a table cell |

---

## Type and measures

What changes, with what the portal has today. Anything not in this table stays.

| What | Today | Rule |
| --- | --- | --- |
| Table text (`Table`) | 12 px | 13 px (`text-data`), line height 4/3 as the 12 px step had, so that a row is about 31 px |
| Table header (`TableHead`) | 12 px, weight 500, the text colour, 40 px high | 11 px, weight 600, upper case, letter spacing 0.04em, `muted-foreground`, on `muted` at half strength, 32 px high |
| Table cell (`TableCell`) | 8 px on every side | 7 px above and below, 12 px left and right. The header has the same 12 px |
| Numeric cell | None: every cell is aligned left | `numeric` on `TableHead` and on `TableCell`: aligned right, tabular figures, not wrapped |
| Card (`Card`) | A 1 px ring of the text colour at 10% | A 1 px line of `border`, radius 8 px, no shadow |
| Badge (`Badge`) | A pill, 10 px, weight 500 | Radius `sm`, 11 px, weight 600. 20 px high as today |
| Page (`Page`) | At most 1,152 px wide, 24 px between its parts | At most 1,280 px wide, 16 px between its parts |
| Section title (`Section`) | 16 px, weight 500 | 14 px, weight 600 |
| Key figure (`KeyFigure`) | None: a headline figure was a line of text in its page | A label of 12 px, weight 600, in `muted-foreground`; a value of 24 px, weight 600, with tabular figures, never wrapped; a note of 12 px in `muted-foreground`, or in the `attention` text colour for a warning. First use: the net worth card of the Dashboard ([adviser-portal-dashboard-work-first.md](adviser-portal-dashboard-work-first.md)) |
| Share bar (`ShareBar`) | None | A track 64 px wide and 6 px high on `muted`, with a fill in `primary` as wide as the share of the track, and at least 2 px wide for a share above 0. It is hidden from a screen reader: the percentage beside it is the text, and a bar is never the only sign of size |
| Parts bar (`PartsBar`) | None | A bar 8 px high and as wide as its card, of two parts with a gap of 2 px and a radius of 4 px at its two ends: the first in `primary`, the second in `chart-2`. A part is as wide as its share, at least 2 px for a share above 0, and not drawn with no share. It is hidden from a screen reader, as the share bar. First use: the net worth card of the Dashboard ([adviser-portal-dashboard-net-worth-parts.md](adviser-portal-dashboard-net-worth-parts.md)) |
| Segmented field (`SegmentedField`) | None: a choice of two was a select | A label above, then the options side by side in one control as high as a control, with a 1 px line of `input` around it. The group is a `radiogroup` and each option a `radio`. The chosen segment has the fill `primary-subtle`, its text colour and weight 600; the others the text colour on the ground. First use: Side on Place order ([adviser-portal-place-order.md](adviser-portal-place-order.md)) |
| Page tabs | The tab row of Fees, drawn in its feature folder, and the tabs of Reports, kept in the state of the page | The secondary navigation of a page, as one shared component of `components`: a row of links under the header of the page, each a route, with the look the tab row of Fees has (a ground of `muted`, the current tab on `background`). The row scrolls sideways at a narrow window and does not wrap. Feature code draws no tab row of its own. Rules: [adviser-portal-page-structure.md](adviser-portal-page-structure.md) PS1–PS8 |
| Width of a control (`TextField`, `SelectField`, `Field`) | None: a control fills whatever holds it | One of four widths by what the field holds, as `width` and `data-width`: `short` 160 px, `standard` 224 px, the default, `long` 320 px, `full` at most 480 px. Below 640 px a field is as wide as what holds it. Which field has which width, a row of fields and the filter bar are in [adviser-portal-control-widths.md](adviser-portal-control-widths.md) |
| Width of a button (`Button`) | Stretched when it is a direct child of a column | As wide as its words and its icon. The actions of a form are a row at its end, at the left (`FormActions`) |
| Page with a cap (`Page`) | Centred in the page | Narrower from the right: it starts at the left edge, where every page starts |

Unchanged, and named so that the page pass does not change them: the page title (18 px, weight 600, in `PageHeading`); a sentence (`Muted`, 14 px); the height and the text size of a control (28 px high; an input 14 px, a button 12 px); the row hover (`muted` at half strength).

---

## Status tones

A status is shown by `StatusBadge`: its word, on the fill of one tone, in the text colour of that tone. The word is always shown; a tone is never the only sign (roadmap U9).

| Tone | When | Examples |
| --- | --- | --- |
| `neutral` | The thing has ended and neither of the two below applies, or the word is not a state of work | Closed, Cancelled, Expired, Disabled |
| `progress` | The platform or an outside party is working on it. Nobody in the firm has to act | Sending to the broker, At the broker, Partly filled |
| `attention` | It waits for a person of the firm | Needs attention, a request to approve |
| `done` | It ended as intended, or it is a standing good state | Filled, Settled, Open, Active |
| `failed` | It ended and did not do what was asked | Refused by the broker, Failed |

Rules:

- `StatusBadge` takes `tone`. It writes the tone on its element as `data-tone`.
- With no `tone`, the tone comes from the word, whatever its case: "Open" and "Active" are `done`; "Failed" is `failed`; every other word is `neutral`. This keeps the pages that pass a plain status right before the page pass reaches them.
- A page that knows what its statuses mean passes `tone`. The label function of a feature (`orderStatusLabel` and the like) gains a tone function beside it.
- The tone of every status outside the orders table, and how this rule is read for a rejected request, a draft, a thing that can be tried again and a thing that waits for its date, are in [adviser-portal-page-pass.md](adviser-portal-page-pass.md), "Tones".
- A warning that is a sentence or a figure, not a status, has the text colour of `attention` (`text-status-attention-foreground`). A warning box has the fill and the text colour of `attention`.
- An error keeps `destructive`.
- The count of work that waits, in the nav, has the fill `count`.

### The orders table

The first page with tones (D71 of the Dashboard contract):

| Status | Word | Tone |
| --- | --- | --- |
| `Placed` | Sending to the broker | `progress` |
| `Working` | At the broker | `progress` |
| `PartlyFilled` | Partly filled | `progress` |
| `Filled` | Filled | `done` |
| `Rejected` | Refused by the broker | `failed` |
| `Cancelled` | Cancelled | `neutral` |
| `Expired` | Expired | `neutral` |

"Needs attention", beside the status of an order with a fill that is not booked, becomes a `StatusBadge` of tone `attention`. "Cancelling" stays a note in `muted-foreground`.

---

## Amounts

- An amount is written by `formatMoney`: the amount, then the currency code, with the decimal places of the currency ("1,250.00 NZD"). A headline figure has the same format. The mockups' "NZD 55,795,158.76" is not taken (roadmap Q9).
- A column of amounts or quantities is `numeric`, in its header and in its cells.
- An amount is never wrapped onto two lines.

---

## No colour in feature code

Feature code names a token, never a colour.

- No file under `src/features`, `src/layouts` or `src/shared`, and not `src/components/portal.tsx`, has a Tailwind palette colour utility (`text-amber-600`, `bg-red-500/10`, `border-slate-200` and the like) or a colour literal (`#…`, `rgb(…)`, `hsl(…)`, `oklch(…)`).
- `src/components/ui` and `src/index.css` may: they are where a token gets its value.
- Today the rule is broken in nine places, all amber, in eight files: eight texts (the three corporate action pages, the orders table, the order page twice, the dividend reinvestment section and the statement line match page) and one warning box (the ledger check page). This cut moves each to the `attention` tone.

---

## Where the rules apply

| Rule | Applies in this cut | Applies later |
| --- | --- | --- |
| Tokens, and the measures of the shared components | Every page at once, through `index.css` and the components | — |
| No colour in feature code | Every page at once | — |
| A tone passed by the page | The orders table; the "Needs attention" badge | Every other status, by the page pass ([adviser-portal-page-pass.md](adviser-portal-page-pass.md)), one nav group at a time |
| `numeric` columns | Quantity and Filled of the orders table | Every other table, by the page pass ([adviser-portal-page-pass.md](adviser-portal-page-pass.md)) |
| The width of a control and of a button | — | Every page at once for the default width, the button and the filter bar, when the shared components of [adviser-portal-control-widths.md](adviser-portal-control-widths.md) land; then the fields that are not `standard`, one nav group at a time (its "Passes landed") |

Until the page pass reaches a page, a column of numbers aligned left on it is not a defect of this cut. A page that a later spec changes (UI3, UI5, UI6, UI7) follows every rule of this file from that spec on.

---

## Acceptance (VL)

| ID | Behaviour |
| --- | --- |
| VL1 | `index.css` gives every token of "Tokens" its value in `:root` and in `.dark`, as hex. Each new token is named in `@theme`. `--chart-2` and `--chart-axis` have the values of "Tokens"; `--chart-3` to `--chart-5` are as before. |
| VL2 | The theme toggle offers Light, Dark and System, as before, and the choice is kept as before. The nav has the same ground in both sets. |
| VL3 | `TableHead` and `TableCell` take `numeric`. With it the cell is aligned right, has tabular figures and does not wrap. Without it the cell is aligned left, as before. The table text, the header and the cell padding are those of "Type and measures". |
| VL4 | `Card`, `Badge`, `Page` and `Section` have the measures of "Type and measures". A control, the page title and `Muted` are as before, but for the width of a control and of a button, which are the rows `CW` of [adviser-portal-control-widths.md](adviser-portal-control-widths.md). |
| VL5 | `StatusBadge` shows its word and has `data-tone` with one of `neutral`, `progress`, `attention`, `done`, `failed`. `tone` sets it. With no `tone`: "Open", "open" and "Active" give `done`, "Failed" gives `failed`, "Closed", "Disabled" and any other word give `neutral`. |
| VL6 | The orders table, on `/orders` and in the Orders section of an account page: each status has the word and the tone of "The orders table". An order with a fill that is not booked shows a second badge "Needs attention" of tone `attention`. "Cancelling" is as before. The headers and the cells of Quantity and Filled are `numeric`. |
| VL7 | The count beside Transfers, Custody movements and Adjustments in the nav has the fill `count` and its text colour. When it is shown, and its number, are as before (D88, D90, D103). |
| VL8 | No file of "No colour in feature code" names a palette colour or a colour literal. Seven of the eight amber texts have the `attention` text colour; the eighth, "Needs attention" in the orders table, is the badge of VL6. The warning box of the ledger check page has the fill and the text colour of `attention`. Their words are as before. |
| VL9 | In each set, every text colour of "Tokens" has a contrast of at least 4.5:1 on each ground it is used on: `foreground` and `muted-foreground` on `background`, `card` and `muted`; `primary` on `background` and `card`; `primary-foreground` on `primary`; `destructive` on `background` and `card`; each tone's text colour on its fill; `status-attention-foreground` on `background` and `card`; `primary-subtle-foreground` on `primary-subtle`; `count-foreground` on `count`; `sidebar-foreground` on `sidebar`; `sidebar-accent-foreground` on `sidebar-accent`. |
| VL10 | No route, call, label, sentence or message changes. Every portal test that does not name a colour class passes unchanged. |

---

## Tests

The portal tests of `src/AdviserPortal` are the executable form of these rules:

| Rows | Where |
| --- | --- |
| VL1, VL2, VL9 | `src/theme.test.ts`, which reads `index.css` and works out each contrast; it holds no colour value of its own |
| VL3 | `src/components/ui/table.test.tsx` |
| VL5 | `src/components/StatusBadge.test.tsx` |
| VL6 | `src/features/orders/Orders.test.tsx` |
| VL7 | `src/features/inKindTransfers/InKindTransfers.test.tsx` (the nav counts) |
| VL8 | `src/noColour.test.ts`, which reads the sources and names each file and class it finds; the attention colour in `CorporateActionsPortal.test.tsx`, `DividendsPortal.test.tsx` and `LedgerCheckGuidance.test.tsx` |
| VL10 | Every other portal test, unchanged |

Not asserted by a test: a colour value, and a size in pixels. The test environment has no layout. The measures of VL4 were checked against this file in review, and the two themes were looked at in a browser before the cut landed (2026-12-03).

---

## Where this differs from the mockups

Found while writing, by reading the portal's code. Each changes a working value that roadmap §10.1 held before this file was accepted.

| Mockup | The portal | This file |
| --- | --- | --- |
| Drawn as a restyle of a loose layout | Already compact: table text 12 px, controls 28 px high | Table text goes up to 13 px. Controls are not changed; the mockup's inputs of 14 px with 8 px padding are not taken |
| A status badge as a new thing | `StatusBadge` exists, with 35 uses, and picks grey or an outline from the word | The tone is added to `StatusBadge` |
| Numbers aligned right | No table aligns a number right | The `numeric` cell, and the page pass |
| The page title in the header bar | Each page shows its title, through `PageHeading` | Unchanged here; UI2 decides |
| Table header fill `#FAFBFC` | `muted` at half strength for a hovered row and a footer | The header takes `muted` at half strength, which is `#F7F8F9` on a card |
| Blue and red not drawn; a dark set not drawn | — | Chosen here: "Tokens". The dark set has the same hues, lighter text and darker fills |
| An amount as "NZD 55,795,158.76" | "55,795,158.76 NZD" everywhere | The portal's format (roadmap Q9) |

---

## Points confirmed

Accepted 2026-12-03 as recommended. Each point states the choice, written into the sections above, and the alternative that was not taken.

1. **Token values as hex.** Recommended: a reader compares `index.css` with this file at a glance, and the contrast test reads them. Alternative: `oklch`, as the generated theme has today.
2. **Table text 13 px.** Recommended: one pixel more than today is easier to read in a long row of figures, and the smaller padding keeps the row at about 31 px. Alternative: stay at 12 px.
3. **Controls are not changed.** Recommended: they are already smaller than the mockup's, and every form is laid out around them. Alternative: the mockup's larger inputs.
4. **The dark set of "Tokens", with the nav the same in both.** Recommended: built from the same hues and checked for contrast (VL9). It has not been drawn; it is looked at in the browser when built, and a value that reads badly is changed in this file then. Alternative: remove the dark theme (against roadmap Q1).
5. **Five tones, assigned by who has to act.** Recommended: the question a user asks of a status is "is this waiting for me". Alternative: a colour chosen page by page.
6. **The default tone from the word covers "Open", "Active" and "Failed" only.** Recommended: these mean the same on every page. Any other word is `neutral` until its page passes a tone. Alternative: a longer list of words in the component, which then holds the knowledge of every feature.
7. **`data-tone` on the badge.** Recommended: a test asserts the meaning, and the class that draws it can change. Alternative: a test that names the class.
8. **`numeric` as a prop of `TableHead` and `TableCell`.** Recommended: one place holds the three classes. Alternative: each page writes them.
9. **The first uses are the orders table, the nav count and the amber texts.** Recommended: the orders table has every tone, and the amber texts must move for VL8. The rest is the page pass, group by group. Alternative: every page in this cut.
10. **A test reads the sources for a colour (VL8).** Recommended: the portal has no linter, and the rule is broken silently otherwise. Alternative: review only.
11. **A test works out the contrast (VL9).** Recommended: a token is changed in one line, and nothing else would notice that a text became hard to read. Alternative: checked by hand once.
12. **The page is at most 1,280 px wide, with 16 px between its parts.** Recommended: as drawn; a wide table gains 128 px. Alternative: keep 1,152 px and 24 px.
13. **`--accent` stays a grey, and the tint of the primary colour is a token of its own.** Recommended: every menu and select uses `--accent` for a hovered item; a tint there colours the whole portal. Alternative: one token for both.
14. **A badge has a small radius, not a pill.** Recommended: as drawn; a pill reads as a filter that can be pressed. Alternative: keep the pill.

---

## Still open

- The outline of a control (`--input`) has a contrast below 3:1 on a card in the light set, as drawn and as today.
- `--chart-3` to `--chart-5`, when a chart gets a second series. The value of `--chart-3` is chosen in [adviser-portal-chart-look.md](adviser-portal-chart-look.md) ("Colours"); the first chart that draws a second series adds it. `--chart-ref` was added by the performance pages.
- A print style.

---

## Changes to other docs

Made when this file was accepted (2026-12-03). Each doc is changed in place.

| Doc | Change |
| --- | --- |
| [frontend-conventions.md](frontend-conventions.md) | "Style": points here, and names the rule of "No colour in feature code" |
| [adviser-portal-dashboard.md](adviser-portal-dashboard.md) | D71: "Needs attention" is a badge of tone `attention` (VL6), not "in amber". D95: the difference has the `attention` text colour, not "in amber". History row |
| [README.md](README.md) | The row of this file: accepted. The row of the roadmap names this file |
| [adviser-portal-interface-roadmap.md](../roadmaps/adviser-portal-interface-roadmap.md) | UI1 and §8 step 1: accepted. §10.1 becomes a pointer to this file |
| [docs/README.md](../README.md) | The roadmap row: UI1 accepted |
| [glossary.md](../glossary.md) | Visual language, Status tone, Numeric cell |

---

## History

What changed in this file after it was accepted. Each row is a section above. The text of each change is in git (`git log -p -- docs/adviser-portal/adviser-portal-visual-language.md`).

| Date | With | Section |
| --- | --- | --- |
| 2026-12-03 | [adviser-portal-dashboard-work-first](adviser-portal-dashboard-work-first.md) | Type and measures: the key figure and the share bar |
| 2026-12-03 | [adviser-portal-dashboard-net-worth-parts](adviser-portal-dashboard-net-worth-parts.md) | Tokens: `--chart-2`. VL1: its values. Type and measures: the parts bar. Still open: `--chart-3` to `--chart-5` |
| 2026-12-03 | [adviser-portal-accounts-list](adviser-portal-accounts-list.md) | Tokens, `--primary-subtle`: the Custodial tag is `CustodyTag` |
| 2026-12-03 | [adviser-portal-place-order](adviser-portal-place-order.md) | Type and measures: the segmented field. Tokens, `--primary-subtle`: the chosen row of the instrument list and the chosen segment |
| 2026-12-05 | [customer-portal-look](../customer-portal/customer-portal-look.md) | Current slice, Out, and Still open: the Customer Portal has its tokens there |
| 2026-12-03 | [adviser-portal-page-pass](adviser-portal-page-pass.md) | The introduction, Current slice and Where the rules apply: the page pass has a file. Status tones: the tone of every other status is in its "Tones". Still open: the tone of every status is decided there |
| 2026-12-04 | [adviser-portal-page-structure](adviser-portal-page-structure.md) | Type and measures: the page tabs as a shared component |
| 2026-12-04 | [adviser-portal-control-widths](adviser-portal-control-widths.md) | Current slice, Out: the width of a control has a file. Type and measures: the width of a control, the width of a button and a page with a cap. Where the rules apply: the widths. VL4 |
| 2026-12-05 | [adviser-portal-chart-look](adviser-portal-chart-look.md) | Current slice, Out: the look of a chart has a file. Tokens: `--chart-axis`; `--primary` and `--chart-1` name that file. VL1: the values of `--chart-axis`. Still open: the values of `--chart-3` and `--chart-ref` are chosen there |
| 2026-12-06 | [adviser-portal-performance](adviser-portal-performance.md) | Tokens: `--chart-ref` is in `index.css`. Still open: `--chart-3` alone waits for a chart |
