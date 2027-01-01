---
title: Customer Portal — Look
status: accepted
language: en
created: 2026-12-04
updated: 2027-01-02
related:
  - customer-portal-due-diligence.md
  - README.md
  - customer-portal.md
  - customer-portal-advisory-fees.md
  - ../roadmaps/adviser-portal-interface-roadmap.md
  - ../adviser-portal/adviser-portal-visual-language.md
  - ../adviser-portal/adviser-portal-dashboard-work-first.md
  - ../adviser-portal/adviser-portal-dashboard-net-worth-parts.md
  - ../adviser-portal/adviser-portal-page-pass.md
  - ../adviser-portal/frontend-conventions.md
  - ../features/net-worth.md
  - ../features/net-worth-breakdown-fold.md
  - ../features/valuation-history.md
  - ../features/custody-mode-grouping.md
  - ../features/bff-customer-portal.md
  - ../adr/0003-react-redux-typescript-vite-tailwind-frontend.md
  - ../glossary.md
---

# Customer Portal — Look

Portal spec for the look of the Customer Portal. It is item **UI9** of [adviser-portal-interface-roadmap.md](../roadmaps/adviser-portal-interface-roadmap.md), step 9 of its §8. It owns the theme tokens of the Customer Portal, the defaults of its shared components, the tone of each of its statuses and the form of an amount, and the rows C68 to C87 that it adds to the page contract [customer-portal.md](customer-portal.md). It redraws one page, the Dashboard, and takes the rules to the other pages in a pass.

The Customer Portal has the neutral theme it was created with, the one the Adviser Portal had before UI1: greys with no colour of its own, table text of 12 px, controls 28 px high, every number aligned left, a status as a grey badge or as plain text, and most amounts printed as the server sent them ("5000"). It is the look of a tool for a person who scans rows all day. A Customer signs in now and then to read a few figures.

The design review of 2026-12-03 drew two directions. Direction A became the Adviser Portal (roadmap K1). Direction **B**, "calm, spacious", with a serif face for headings, was drawn for exactly the reader the Customer Portal has, and the roadmap gave it to this portal (Q14: direction B for its Dashboard, with the tokens of UI1 for amounts and status). The roadmap left one thing to this file: how much of B is taken. "How much of direction B is taken" answers it.

This spec needs **no server change**: no route, field, permission, problem code or BFF prefix. The Dashboard reads fields that the net-worth read already sends to a Customer ([net-worth-breakdown-fold](../features/net-worth-breakdown-fold.md) R12) and that no page of this portal shows today. So it is a portal spec and not a Feature Spec (roadmap §1).

**Status is `accepted`** (2026-12-05), landed 2026-12-05 in three cuts, every cut of "Cuts landed". It is the build contract of UI9. Every point of "Points confirmed" was decided by the owner on 2026-12-05, each as recommended. The other docs were changed in place when it was accepted ("Changes to other docs").

Decided by the roadmap, and written as rules here: the Customer Portal takes direction B for its Dashboard, with the tones and the amount format of UI1 (Q14); each portal keeps its own tree of components, and this cut copies tokens and rules, not code (roadmap §6); every figure of the mockups is illustrative (K8).

---

## How much of direction B is taken

Direction B was drawn for three pages of the Adviser Portal: its Dashboard, its accounts list and Place order. None is a page of this portal, so nothing is taken as drawn. What is taken is the language of the direction, and the layout of its Dashboard where a Customer has the same question.

| Part of B | Taken | Why |
| --- | --- | --- |
| The ground of warm paper, white cards, and one ink colour (a dark navy) for the main button, a link, a heading and the chart line | Yes, for every page, as theme tokens ("Tokens") | A token is set once in `index.css` and reaches every page. A Dashboard in B beside four pages in grey would be two portals |
| A serif face for headings and headline figures | Yes: the page title, a section title, a card title and a key figure ("The heading face") | It is the mark of the direction. Tables, labels, sentences and controls stay in Inter |
| Room: a table row of about 47 px, cards with a radius of 14 px, 28 px between the parts of a page | Yes, as the defaults of the shared components ("Type and measures") | The Adviser Portal counts rows (roadmap U1). A Customer has a handful of accounts and reads each row |
| The Dashboard: the headline figures in one card at the top, then the tables in cards, two side by side | Yes, with the Customer's parts ("The Dashboard") | The first question of a Customer is "what am I worth", and the page answers it today in a line of 14 px under a table |
| A light nav on the ground of the page, the current item filled with the ink colour | Yes ("The shell") | The portal has four nav items. A dark panel for four links is the heaviest thing on the page |
| A dark set | Not drawn in B. This file gives one ("Tokens") | The portal has a theme toggle today, and the Adviser Portal kept its own (roadmap Q1) |
| "Waiting for you", three cards of work | No | The portal is read only: nothing waits for the Customer. What is in progress on an account is on its account page |
| The "Customers" list of the Dashboard | No | A Customer is one person. A list of the Customer's accounts with a value each needs a field the account item does not have ("Still open") |
| A status as a coloured dot and a word | No. A status is a status badge with a status tone, as in the Adviser Portal ("Status tones") | Roadmap Q14. One meaning of a tone in both portals |
| The filter pills and the pager of the accounts list | No | Roadmap K7. A Customer's accounts are one page in two groups, with no filter |
| A headline amount as "NZD 55,795,158.76" | No: "55,795,158.76 NZD" | Roadmap Q9. One format in both portals |
| The area fill and the grid lines of the chart, the round mark with initials beside the user's name, the line under the page title | No | The chart keeps its form and takes the ink colour by its token. The rest adds nothing a Customer reads ("Where this differs from the mockups") |
| Place order | No | A Customer places no order (custodial roadmap D6) |

---

## Current slice

**In**

- The values of the theme tokens of the Customer Portal, in a light and a dark set (`src/CustomerPortal/src/index.css`), and ten new tokens for the five status tones.
- A serif face for headings, served by the portal.
- The defaults of the shared components: `Table` with a `numeric` cell, `Card`, `Badge`, `Button`, `Input` and the select of `components/ui`; `Page`, `PageHeading`, `Section` and `StatusBadge` of `components/portal.tsx`; a new `KeyFigure` and a new `PartsBar`.
- The shell: a light nav in the light set, the current item, no group label and no role badge.
- The Dashboard, redrawn: a net worth card with the total in the reporting currency and its two parts, held on platform and held elsewhere; the chart; By currency and Top holdings with a value in the reporting currency; By account type with one value per type.
- A pass over the other pages (the accounts list, the account page, "Value on a day", Reports, Profile): the tone of every status, `numeric` on every column of figures, and one format for an amount of money.
- The accounts list: a Cash balance column in place of the Custody column.
- A rule that feature code names no colour, with a test, and a test that every text colour can be read on its ground.

**Out**

- Any server change, and any new call. The portal stays read only.
- The structure of the account page. It holds up to nine blocks in one scroll; page tabs are the Adviser Portal's secondary navigation and are not taken here ("Still open").
- The width of a control. The two forms of the portal (Reports, Profile) keep their caps. The control widths of the Adviser Portal (roadmap UI10) are not taken here.
- The words of a page, but for the ones this file names: the title "By currency", the labels and notes of the net worth card, and the header "In NZD". No status word changes.
- The History of the Reports page as a table. It is a list of status words today ("Found while writing").
- The chart as a drawing: its axes, its markers, its "Show figures" table and its sentences stay. Its line takes `chart-1`.
- The icons, and a logo. The firm's name in the shell ([customer-portal.md](customer-portal.md), "Still open").
- A layout made for a phone. A page must not break at a narrow window, and that is all (roadmap §6).
- A print style, and a high-contrast theme.
- The Adviser Portal and the Back Office. Neither changes.

---

## Routes

None is added or changed.

---

## Session

Unchanged. BFF cookie. Missing or dead session → authorize flow.

---

## Calls

None is added. The Dashboard sends the two calls it sends today: `GET /users/customers/{id}/net-worth` and, for the chart, `GET /net-worth/funds-under-management`.

Fields of the net-worth read that the Dashboard reads for the first time, all sent to a Customer today:

| Field | Since | Use |
| --- | --- | --- |
| `folded.currencies[].value`, `.status` | [valuation-history](../features/valuation-history.md) R14 | The column "In NZD" of By currency, and its order. The page reads `folded.total` and the statuses today (C46) |
| `breakdowns.byCustodyMode[].folded` | [net-worth-breakdown-fold](../features/net-worth-breakdown-fold.md) R4, R12 | The two parts of the net worth card |
| `breakdowns.byAccountType[].folded` | The same | The value of an account type |
| `breakdowns.topHoldings[].folded` | [net-worth-breakdown-fold](../features/net-worth-breakdown-fold.md) R8, R12 | The value of a top holding |

The portal cannot read the currencies: the BFF does not proxy `/currencies` ([bff-customer-portal](../features/bff-customer-portal.md) R20). The decimal places of a currency come from the browser, as today ("Amounts").

---

## Tokens

Each token has a value in the light set (`:root`) and in the dark set (`.dark`). The values are written as hex in `index.css`, so that a reader and the test of C75 can compare them with this table. Today they are the greys of the generated theme, in `oklch`.

The theme toggle keeps its three choices: Light, Dark, System.

### Tokens the portal already has

| Token | Light | Dark | Use |
| --- | --- | --- | --- |
| `--background` | `#F7F6F3` | `#171614` | The page ground, behind the cards, and the ground of the nav |
| `--foreground` | `#1F1D1A` | `#ECEAE5` | Text |
| `--card`, `--popover` | `#FFFFFF` | `#201F1C` | Cards, tables, menus |
| `--card-foreground`, `--popover-foreground` | `#1F1D1A` | `#ECEAE5` | Text on them |
| `--primary` | `#1B2A41` | `#A9BEDC` | The ink colour: the main button, a link, a heading, a key figure, the first part of a parts bar |
| `--primary-foreground` | `#FFFFFF` | `#101A2B` | Text on the ink colour |
| `--secondary`, `--muted`, `--accent` | `#F1EFEA` | `#2B2925` | A quiet button, a quiet fill, a hovered item |
| `--secondary-foreground` | `#4A4741` | `#D8D4CC` | Text on a quiet button |
| `--muted-foreground` | `#6B6760` | `#A8A39A` | Labels, notes, table headers |
| `--accent-foreground` | `#1F1D1A` | `#FFFFFF` | Text of a hovered item |
| `--destructive` | `#B42318` | `#F87171` | An error |
| `--border` | `#E7E4DE` | `#34322D` | The outline of a card, the rule between rows |
| `--input` | `#D9D5CD` | `#45423C` | The outline of a control |
| `--ring` | `#1B2A41` | `#A9BEDC` | The focus ring |
| `--chart-1` | `#1B2A41` | `#A9BEDC` | The line of a chart |
| `--chart-2` | `#C9C3B8` | `#5E5A52` | The second part of a parts bar, "Held elsewhere" on the net worth card. It differs from `--primary` in lightness in both sets. It is not a text colour |
| `--radius` | `0.625rem` | `0.625rem` | A card is 14 px (`xl`), a control 8 px (`md`), a badge 6 px (`sm`). Today `0.45rem` |
| `--sidebar` | `#F7F6F3` | `#171614` | The nav ground: the page ground of the set |
| `--sidebar-foreground` | `#4A4741` | `#C4BFB6` | Nav text |
| `--sidebar-primary` | `#1B2A41` | `#A9BEDC` | The current item, and the mark in the nav header |
| `--sidebar-primary-foreground` | `#FFFFFF` | `#101A2B` | Text of the current item |
| `--sidebar-accent` | `#EDEBE6` | `#2B2925` | A hovered item |
| `--sidebar-accent-foreground` | `#1F1D1A` | `#FFFFFF` | Text of a hovered item |
| `--sidebar-border` | `#E7E4DE` | `#34322D` | The line between the nav and the page |
| `--sidebar-ring` | `#1B2A41` | `#A9BEDC` | |
| `--font-heading` | `'Newsreader Variable', Georgia, serif` | The same | The heading face. Today it is the sans face |

`--chart-3` to `--chart-5` keep their values; nothing uses them. `--accent` stays a quiet fill: a hovered menu item is not tinted with the ink colour.

The light set is the one drawn in B. The dark set was not drawn: it has the same hues, a warm dark ground, lighter text and a pale tint of the ink colour, and every pair of it passes the contrast test of C75. It is looked at in a browser when it is built, and a value that reads badly is changed in this file then.

### New tokens

Each is also named in the `@theme` block, so that a utility exists for it (`bg-status-done`, `text-status-done-foreground`).

| Token | Light | Dark | Use |
| --- | --- | --- | --- |
| `--status-neutral` | `#EDEBE6` | `#34322D` | The fill of a neutral status |
| `--status-neutral-foreground` | `#4A4741` | `#D8D4CC` | Its text |
| `--status-progress` | `#E1EBFA` | `#172B4D` | In progress |
| `--status-progress-foreground` | `#1E429F` | `#A9C8FF` | |
| `--status-attention` | `#FFF8EB` | `#3A2A0A` | Needs action |
| `--status-attention-foreground` | `#7A4A00` | `#F6C76B` | Also the colour of a warning sentence on a card or on the page ground |
| `--status-done` | `#E6F4EA` | `#12301F` | Done |
| `--status-done-foreground` | `#14532D` | `#86D9A5` | |
| `--status-failed` | `#FDECEC` | `#3B1518` | Failed |
| `--status-failed-foreground` | `#991B1B` | `#F8A5A5` | |

The four tones that have a hue (`progress`, `attention`, `done`, `failed`) have the values of the Adviser Portal ([visual language](../adviser-portal/adviser-portal-visual-language.md), "New tokens"), in both sets: a tone looks the same in both portals. The `neutral` tone has a warm grey of this portal, because the cool grey of the Adviser Portal reads as a colour on warm paper.

Not taken from the Adviser Portal, because nothing here uses them: `--count` (no count of work is shown to a Customer), `--primary-subtle` (no chosen row, no segmented field and no custody tag) and `--text-data` (the table text is 14 px, which is a step Tailwind has).

---

## The heading face

- The face is **Newsreader**, a serif made for reading on a screen, as B draws it. It is served by the portal from the package `@fontsource-variable/newsreader`, as Inter is from `@fontsource-variable/inter`. The page asks no other origin for a font.
- It is the value of `--font-heading`, a token the theme already has and sets to the sans face today. A component names the token (`font-heading`), never the face.
- **Where it is used:** the page title (`PageHeading`), a section title (`Section`), a card title (`CardTitle`), the value of a key figure (`KeyFigure`), and the words "Customer Portal" in the nav header. Nowhere else: a table, a label, a sentence, a nav item, a badge and a control are in Inter.
- It is used in two weights, 400 and 500. A heading is not bold.
- A key figure asks for lining, tabular figures (`lining-nums tabular-nums`), so that its digits stand on the line and do not move when a figure changes.
- Until the face has loaded, the browser shows the fallback of the token (`Georgia`, then any serif), and swaps.

---

## Type and measures

What changes, with what the portal has today. Anything not in this table stays.

| What | Today | Rule |
| --- | --- | --- |
| Page title (`PageHeading`) | 18 px, weight 600, the sans face, the text colour | The heading face, 36 px, weight 400, in `primary`; 28 px below the `sm` breakpoint. A description under it is 14 px in `muted-foreground`, as today |
| Section title (`Section`) | 16 px, weight 500, the sans face | The heading face, 22 px, weight 400, in `primary` |
| Card title (`CardTitle`) | 14 px, weight 500 | The heading face, 18 px, weight 500 |
| Key figure (`KeyFigure`) | None: the total is a sentence of 14 px | A label of 13 px in `muted-foreground`; a value in the heading face, 44 px, weight 400, in `primary`, with lining tabular figures, never wrapped, and 32 px below the `sm` breakpoint; a note of 13 px in `muted-foreground`, or in the `attention` text colour for a warning. In `components/portal.tsx`, with `KeyFigureNote` for each note. First use: the net worth card of the Dashboard |
| Table text (`Table`) | 12 px | 14 px |
| Table header (`TableHead`) | 12 px, weight 500, the text colour, 40 px high | 12 px, weight 500, `muted-foreground`, not upper case, 40 px high, with 20 px left and right |
| Table cell (`TableCell`) | 8 px on every side | 13 px above and below, 20 px left and right, so that a row of one line is about 47 px |
| Numeric cell | None: every cell is aligned left | `numeric` on `TableHead` and on `TableCell`: aligned right, tabular figures, not wrapped |
| Card (`Card`) | A 1 px ring of the text colour at 10%, radius `lg`, 16 px inside | A 1 px line of `border`, radius `xl` (14 px), no shadow, 24 px inside. A card that holds only a table keeps no padding, as today |
| Badge (`Badge`) | A pill, 10 px, weight 500, 20 px high | Radius `sm` (6 px), 12 px, weight 500, 22 px high |
| Button (`Button`) | 28 px high, 12 px; `sm` 24 px | 36 px high, 14 px, radius `md` (8 px); `sm` 32 px high, 13 px |
| Input and select (`Input`, `SelectTrigger`) | 28 px high | 36 px high, 14 px, radius `md` |
| Page (`Page`) | At most 1,152 px wide, centred, 24 px between its parts | At most 1,152 px wide, 28 px between its parts. It starts at the left edge, also with a narrower cap (Profile), so that every page title starts at the same place |
| Space around the page (the shell) | 16 px | 24 px, and 40 px from the `lg` breakpoint |
| Parts bar (`PartsBar`) | None | A bar 8 px high and as wide as what holds it, of two parts with a gap of 2 px and a radius of 4 px at its two ends: the first in `primary`, the second in `chart-2`. A part is as wide as its share and at least 2 px. It is hidden from a screen reader: the share of each part is text beside it. In `shared/components` |

Unchanged, and named so that the pass does not change them: a sentence (`Muted`, 14 px); the label and the value of a detail line (`DetailItem`, 12 px and 14 px); a note under a figure or a label (12 px in `muted-foreground`); the row hover (`muted` at half strength); the caps of the Reports form and of the Profile page.

These measures are B's: its table text, its cell padding, its card radius, its page title and its headline figure. They are larger than the Adviser Portal's on purpose (roadmap U1 is a rule of that portal only).

---

## The shell

- **The nav** has the ground of the page and a 1 px line of `sidebar-border` at its right. The content is not an inset panel on a second ground. In the dark set the nav is dark, as the page is.
- **The items** are the five of C2, in the same order, with their icons: Dashboard, Accounts, Advice, Reports, Profile. An item is 14 px. Advice is of [customer-portal-advice.md](customer-portal-advice.md) C108 (accepted and landed 2026-12-23).
- **The current item** has the fill `sidebar-primary` and its text colour. A hovered item has the fill `sidebar-accent`. Which item is current is decided as today.
- **The group label "Navigate" is not shown.** Four items need no heading. The nav keeps an accessible name, "Main".
- **The nav header** shows the mark and the words "Customer Portal", in the heading face, 18 px, weight 500.
- **The nav still folds** to its icon rail, from the same control.
- **The header bar** shows the name from `/users/me`, the theme toggle and "Sign out". **The role badge is not shown**: every session of this portal is a Customer's (C3), so the badge says the same word to every user.

---

## Status tones

A status is shown by `StatusBadge`: its word, on the fill of one tone, in the text colour of that tone. The word is always shown; a tone is never the only sign (roadmap U9).

The tones are the five of the Adviser Portal, by name. A tone says what the status asks of the reader, and the reader here is the Customer:

| Tone | When, for a Customer | Examples |
| --- | --- | --- |
| `neutral` | The thing has ended and neither `done` nor `failed` applies | Closed, Cancelled, Expired |
| `progress` | Someone else is working on it: the firm, the broker or the bank. The Customer has nothing to do | Waiting for approval, With the broker, On its way |
| `attention` | It waits for the Customer | No status has it today, because the portal is read only |
| `done` | It ended as intended, or it is a standing good state | Paid, Done, Open, Verified |
| `failed` | It ended and did not do what was asked | Not accepted, Bank refused, Returned by bank |

So a withdrawal that waits for the firm's approval is `attention` on the Adviser Portal and `progress` here. The status is the same; the reader is not.

Rules:

- `StatusBadge` takes `tone`. It writes the tone on its element as `data-tone`.
- With no `tone`, the tone comes from the word, whatever its case: "Open" and "Active" are `done`; "Failed" is `failed`; every other word is `neutral`.
- A page that knows what its statuses mean passes `tone`. Each label function of the account page (`orderStatusLabel`, `transferStatusLabel`, `withdrawalStatusLabel`) gains a tone function beside it.
- A warning that is a sentence or a figure, not a status, has the text colour of `attention` (`text-status-attention-foreground`): a currency that is not converted, a holding that could not be valued, a cost that is not available.
- An error keeps `destructive`.

### The tone of each status

The words are those of the page contract and do not change.

| Where | Status | Word | Tone |
| --- | --- | --- | --- |
| The accounts list and the account page | `Open` | Open | `done` |
| | `Closed` | Closed | `neutral` |
| Orders of an account (C32) | `Placed`, `Working` | With the broker | `progress` |
| | `PartlyFilled` | Partly filled (4 of 10) | `progress` |
| | `Filled` | Done | `done` |
| | `Cancelled` | Cancelled | `neutral` |
| | `Rejected` | Not accepted | `failed` |
| | `Expired` | Expired | `neutral` |
| Transfers of an account (C39) | `Requested` | Being checked | `progress` |
| | `Approved`, `Sent` | On its way | `progress` |
| | `Completed` | Done | `done` |
| | `Rejected` | Not accepted | `failed` |
| | `Cancelled` | Cancelled | `neutral` |
| | `Failed`, `SetAside` | Not completed | `failed` |
| Withdrawals of an account (C24) | `Requested` | Waiting for approval | `progress` |
| | `Approved` | Approved | `progress` |
| | `Sent` | Sent to bank | `progress` |
| | `Paid` | Paid | `done` |
| | `Rejected` | Rejected | `failed` |
| | `Cancelled` | Cancelled | `neutral` |
| | `Failed` | Bank refused | `failed` |
| | `Returned` | Returned by bank | `failed` |
| Bank accounts on Profile (C22) | `Verified` | Verified | `done` |
| | `Pending` | Being checked | `progress` |
| A report run, in History and under the form | `Queued` | Queued | `progress` |
| | `Running` | Running | `progress` |
| | `Succeeded` | Succeeded | `done` |
| | `Failed` | Failed | `failed` |
| "Your details" on Profile ([customer-portal-due-diligence.md](customer-portal-due-diligence.md) C102; accepted 2026-12-14, landed 2026-12-14) | `Approved` | Approved | `done` |
| | `InProgress` | In progress | `progress` |
| A tax year of a fund on the account page ([customer-portal-fund-tax.md](customer-portal-fund-tax.md) C165, C166; accepted and landed 2027-01-02) | `final` `true` | Final | `done` |
| | `final` `false` | Year so far | `progress` |

A status the page does not know is shown as sent, with the tone `neutral`.

Each of these is a `StatusBadge` after the pass. Today only the account status is a badge; the others are plain text in a Status cell, and a report run is a bare word.

### Statuses that stay text

They are part of a sentence or a line under a label, not a cell of their own:

- "Settles 25 Nov", "Settled" and "Cancelled" under a fill in the activity (C34, C36).
- "Rebalance" under an order (C37).
- ", closed" at a tax year of the select, and the line under it (C60).
- "This account is being closed. …" and "Closed on <date>." above the cash figures (C26).
- "Dividends are reinvested" and "Dividends are paid in cash" (C44).

---

## Amounts

- **An amount of money** is written by `formatMoney(value, currency)` of `shared/format/money.ts`: the amount, grouped, with the decimal places of its currency, then the currency code ("1,250.00 NZD", "11,510,712 JPY"). A key figure has the same format.
- **The decimal places of a currency** are its minor unit as the browser knows it (`Intl`), 2 for a code the browser does not know. It is what `minorDigits` of `features/accounts/feeFormat.ts` does today; the function moves to `shared/format/money.ts`. An amount sent with more decimals than the minor unit keeps them, up to 4.
- **One function.** Today the portal has three: `formatMoney`, which writes the value as sent; `formatPayout`, local to the account page; and `formatMinor` of the fee rows. After the pass an amount of money is written by `formatMoney`, and the other two are gone.
- In a table whose first column or whose header names the currency, the cell has the amount with no code, by `formatAmount` with the decimal places of that currency.
- **A quantity, a price, an average cost, an amount per share and a rate** are written as sent, grouped, as today. They are not amounts of money at the minor unit: a price can have more decimals.
- The three roundings the contract already has stay: the interest earned so far is rounded down (C29), the advisory fee so far is rounded half away from 0 with "about" (C63), and a share is rounded as below.
- **A share** is written with one decimal, rounded half away from 0 ("76.0%"). A share above 0 that rounds to 0.0 is "<0.1%". It is the rule of the Adviser Portal ([work first](../adviser-portal/adviser-portal-dashboard-work-first.md), "By currency"), written here in `shared/format/share.ts`.
- An amount inside a sentence the server wrote is not touched.
- A column of amounts, quantities, prices or rates is `numeric`, in its header and in its cells. An amount is never wrapped onto two lines.

---

## The Dashboard

The page, top to bottom:

| Row | Content | Rows |
| --- | --- | --- |
| Heading | "Dashboard" | C76 |
| 1 | The net worth card: the total, and its two parts | C76, C77 |
| 2 | The chart "Held on platform over time", when it is shown | C78 |
| 3 | "By currency" and "Top holdings", side by side | C79, C80 |
| 4 | "By account type" | C81 |

- Row 1 is one card, as wide as the page. From the `lg` breakpoint it has two columns: the total at the left, the two parts at the right. Below that width the parts are under the total.
- Row 3 is two columns of equal width from the `lg` breakpoint, By currency at the left. Below that width the two stack, By currency first.
- **The section "Held on platform and elsewhere" is gone** (C14, C15). Its two rows are the two parts of the card.
- **The line "Total in NZD: …" is gone** (C46). It is the key figure of the card.
- Each table is in a card, with its section title above it, as today.

`NZD` in this section stands for the Tenant's reporting currency, `folded.currency`.

### The net worth card

- A key figure: the label "Your net worth", and the value `folded.total` in `folded.currency`, written by `formatMoney` ("10,000.00 NZD").
- Under it a note: "In NZD, at today's exchange rates." When the only currency of the top-level `currencies` is the reporting currency, no rate was used and the note is not shown.
- When `folded.complete` is `false`, a second note in the `attention` text colour: "Not counted: JPY (no exchange rate), USD (exchange rate too old)", one part for each line whose `status` is not `Folded`, by currency code. The words are those of C46 today.
- With no Open account, `currencies` is empty: the value is "0.00 NZD", the note reads "No balances.", and the card has no part.
- The card shows the figures of now. It names no date.

### The two parts

Under the total at a narrow window, beside it at a wide one: a parts bar, and one line for each custody mode that has an entry in `breakdowns.byCustodyMode`.

| Line | Label | Entry |
| --- | --- | --- |
| 1 | "Held on platform" | The `Custodial` entry |
| 2 | "Held elsewhere" | The `External` entry |

- A line has, at the left, a mark in the colour of its part of the bar, the label in 14 px and weight 500, and under it the amounts of the entry. At the right it has the value, the entry's `folded.total` written by `formatMoney` in the reporting currency, in 14 px, weight 600 and tabular figures; and under it the share in 12 px and `muted-foreground`.
- **The note** "Held elsewhere: recorded by your adviser from outside statements. The platform has not checked these figures." is under the amounts of the "Held elsewhere" line, word for word (C14).
- The two lines are always in this order.
- **A custody mode with no entry has no line** (C15). The bar is drawn only when both lines have a share: a bar of one part says nothing.
- The values are figures of now at today's rates, as the total is. The chart under the card shows what is held on the platform up to the last final day at each day's rate, and says so in its own sentence (C45). The two differ by design; the card repeats no figure of the chart.

### One value for several currencies

A line of the card and a row of By account type show an **entry**: amounts in one or more currencies and a `folded` of its own, a total in the reporting currency, `complete`, and one line per currency with its `total`, its `status` and its `value`. The rules are those of the Adviser Portal Dashboard ([net worth parts](../adviser-portal/adviser-portal-dashboard-net-worth-parts.md), "One value for several currencies"), and they are written out here because this portal has its own code.

**The value.** `folded.total` of the entry, in the reporting currency.

**The amounts.** Under the name of the entry, one line in 12 px and `muted-foreground`: the `total` of each line of the entry's `folded.currencies`, written by `formatMoney`, in the order sent, with " · " between them ("6,000.00 NZD · 1,000.00 USD"). An amount is not wrapped; the line wraps between amounts. An entry whose only line is in the reporting currency shows no amounts: the line would repeat the value.

**What is not converted.**

| The lines of the entry | The value shows | Under the value |
| --- | --- | --- |
| Every line is `Folded` | `folded.total` | Nothing more |
| Some are `Folded`, some are not | `folded.total` | "Not counting JPY", the currencies whose line is not `Folded`, by code, with ", " between them, in 12 px and the `attention` text colour |
| None is `Folded` | "Not converted", in the `attention` text colour, in place of the value | Nothing. The entry has no share |

**The share**, on the two lines of the card only: the entry's `folded.total` over the top-level `folded.total`. No share is shown when the top-level `folded.total` is 0 or below, and none for an entry with no `Folded` line. By currency, Top holdings and By account type show no share: a Customer reads the value.

The page adds nothing up. The value of an entry is the one the server sent, and the total above the two lines is the top-level `folded.total`, not the sum of the two.

### The chart

The chart "Held on platform over time" of C45 is row 2, in a card. Its title, its sentence, its points and its "Show figures" table are as C45 has them. The Total column of its figures table is `numeric`. Its line is drawn in `chart-1`.

Since [customer-portal-performance](customer-portal-performance.md) (accepted 2026-12-06) the card is drawn from the performance of the Customer: it has four periods in place of 90 days and 1 year, opened on "Since the first day"; the figures table has the columns Money in and Money out, `numeric`; "Your return" is in the card, under the chart; and the card is not shown for a Customer with no account held on the platform or none valued yet (C92, C93, C96). The form of the chart does not change.

### By currency

The table of totals per currency (C4), from the top-level `currencies` and from `folded`. Its title is "By currency"; today it is a caption, "Per currency".

| Column | From | Cell |
| --- | --- | --- |
| Currency | `currency` | The code |
| Cash | `assets.cash` | Numeric, with the decimal places of the row's currency |
| Holdings | `assets.holdings` | The same |
| Liabilities | `liabilities.total` | The same. The column is shown only when a row has a value that is not 0 |
| Net | `net` | The same |
| In NZD | `value` of the line of `folded.currencies` with the row's currency | Numeric, with the decimal places of the reporting currency. The header names `folded.currency` |

- **The Assets column is gone.** It was Cash plus Holdings. **The Liabilities column is shown only when a row has one**, which no account type has today.
- An amount has no currency code in its cell: the first column names the currency of the row, and the header the currency of "In NZD".
- **Order.** The rows whose line is `Folded`, by `value`, the largest first, then by currency code. After them the rows whose line is not `Folded`, by currency code. The server sends the currencies by code; the page sorts them.
- **A row that is not converted** has, in the last column, "Not converted (no exchange rate)" or "Not converted (exchange rate too old)", in the `attention` text colour, and no value.
- The table has no total row: the card above it holds the total.
- **One currency, the reporting currency.** Nothing is converted, so the table has no "In NZD" column.
- With no currency the section shows "No balances.", as today.

### Top holdings

From `breakdowns.topHoldings`. Its title is "Top holdings".

| Column | From | Cell |
| --- | --- | --- |
| Holding | `symbol` | The symbol, as today |
| Market value | `marketValue`, `currency` | Numeric, written by `formatMoney` with the code ("800.00 USD") |
| In NZD | `folded.value` | Numeric, with the decimal places of the reporting currency and no code. The header names the top-level `folded.currency` |

- **Order.** As sent: the largest value in the reporting currency first, the holdings that are not converted last, at most 10 (C4). The page does not sort and does not cut. So the order of the list is the order of its last column, which closes the gap that [net-worth-breakdown-fold](../features/net-worth-breakdown-fold.md) left ("Found while writing").
- **A holding that is not converted** (`folded.status` `NoRate` or `StaleRate`) has "Not converted (no exchange rate)" or "Not converted (exchange rate too old)" in the last column, in the `attention` text colour.
- **One currency, the reporting currency.** The table has no "In NZD" column: it would repeat Market value.
- With no item the section shows "No balances.", as today.

### By account type

From `breakdowns.byAccountType`. Its title is "By account type".

| Column | From | Cell |
| --- | --- | --- |
| Type | `type`, `folded.currencies` | The type name as sent, as today; under it the amounts of the entry |
| In NZD | `folded.total` | Numeric, with the decimal places of the reporting currency and no code. "Not counting …" under it, or "Not converted" in its place, by the rules above |

- **Order.** The entries with at least one `Folded` line, by `folded.total`, the largest first, then by `type`. After them the entries with none, by `type`.
- With no entry the section shows "No balances.", as today.

### Worked example

A Customer of a firm whose reporting currency is NZD has four Open accounts. Today's stored rate of USD into NZD is 1.6. There is no rate of JPY into NZD.

| Account | Custody | Type | Currency | Cash | Holdings |
| --- | --- | --- | --- | --- | --- |
| A | Held on platform | Brokerage | NZD | 1,000.00 | 5,000.00 (FNZ) |
| B | Held on platform | Brokerage | USD | 200.00 | 800.00 (VTI) |
| C | Held elsewhere | Bank | NZD | 2,400.00 | — |
| D | Held elsewhere | Brokerage | JPY | 0 | 50,000 (7203) |

The net worth card:

- "Your net worth": **10,000.00 NZD** (8,400.00 NZD, and 1,000.00 USD at 1.6 = 1,600.00).
- "In NZD, at today's exchange rates."
- "Not counted: JPY (no exchange rate)".
- "Held on platform", "6,000.00 NZD · 1,000.00 USD": **7,600.00 NZD**, 76.0%.
- "Held elsewhere", "50,000 JPY · 2,400.00 NZD", then the note: **2,400.00 NZD**, 24.0%, "Not counting JPY".
- The bar has two parts, 76% and 24% of its width.

By currency:

| Currency | Cash | Holdings | Net | In NZD |
| --- | --- | --- | --- | --- |
| NZD | 3,400.00 | 5,000.00 | 8,400.00 | 8,400.00 |
| USD | 200.00 | 800.00 | 1,000.00 | 1,600.00 |
| JPY | 0 | 50,000 | 50,000 | Not converted (no exchange rate) |

Top holdings, in the order sent:

| Holding | Market value | In NZD |
| --- | --- | --- |
| FNZ | 5,000.00 NZD | 5,000.00 |
| VTI | 800.00 USD | 1,280.00 |
| 7203 | 50,000 JPY | Not converted (no exchange rate) |

By account type:

| Type | In NZD |
| --- | --- |
| Brokerage, "50,000 JPY · 6,000.00 NZD · 1,000.00 USD" | 7,600.00, "Not counting JPY" |
| Bank | 2,400.00 |

Bank shows no amounts: its only line is in the reporting currency.

---

## The other pages

The pass takes the rules above to the pages the cut does not redraw. A page changes in three ways only: the tone of its statuses ("The tone of each status"), `numeric` on its columns of figures, and the format of its amounts of money ("Amounts"). The tokens, the heading face and the measures reach every page with the first cut, through `index.css` and the shared components.

### The accounts list

`/accounts`, the two groups of C16. One layout change:

| Column | Today | After |
| --- | --- | --- |
| Name | The name, a link | The same |
| Type | The type | The same |
| Custody | "Held on platform" or "Held elsewhere" | **Gone.** The title of the group says it for every row of the group |
| Currency | The code | The same |
| Cash balance | — | **New.** `cashBalance` of the account item, numeric, with the decimal places of the row's currency and no code |
| Status | A badge | A status badge with its tone |

The account item carries `cashBalance` today; no call is added. The note under the "Held elsewhere" title stays (C16).

### The account page

`/accounts/:id`. Its blocks, their order and their words stay.

- The status is a status badge with its tone. The statuses of the Orders, Transfers and Withdrawals tables become status badges.
- The cash figures (Cash or Cash balance, Reserved, From sales not settled yet, Available to withdraw) are written by `formatMoney`. Today they are the value as sent and the code ("5000 USD").
- The chart section is the section "Value and return" of [customer-portal-performance](customer-portal-performance.md) (C89–C91) on an account held on the platform; the amounts of "Your return" are written by `formatMoney`.
- `numeric`: Quantity of Holdings, with the notes under it; Amount of Withdrawals; Amount of Activity, with the lines under it (Gross, the tax lines, the rate line); in the Advisory fee section, Rate a year of the rates table, and Days, Average value, Fee, Paid and Still owed of the charges; Total, Money in and Money out of the figures table of the chart; in the section "Fund tax" ([customer-portal-fund-tax.md](customer-portal-fund-tax.md); accepted and landed 2027-01-02), Income, Tax and Net tax of "Each quarter", and Taxable income, Tax before credits, Credits used and Net tax of "At each rate".
- An amount of a cash leg in Activity, and the Amount of a withdrawal, are written by `formatMoney`. A row with two legs keeps both, with ", " between them.
- Not numeric: a date, "Booked at", the account number of "To", and a cell that mixes a figure with words ("Buy 10 ACME.SIM", "100 ACME.SIM from Harbour Brokers").

### Value on a day

`/accounts/:id/valuation`.

- Cash, Holdings and Total, the Value of a line and the market value under it are written by `formatMoney` with the minor unit. Cost and "Gain or loss" are amounts of money in the currency of the holding and take its minor unit, with more decimals kept up to 4.
- Price and Average cost are written as sent, grouped, with their code, as today.
- `numeric`: Quantity, Price, Value, Cost, Average cost, Gain or loss. "Not available", "—" and "Could not be valued on this day." keep their place in the cell.
- A loss keeps its minus sign (C55). No amount is coloured by its sign.

### Reports

`/reports`.

- The status of a run in History is a status badge with its tone. "Failed" under the form, after a run that failed, is a badge of tone `failed`.
- The forms keep their fields, their words and their cap.

### Profile

`/profile`.

- The Status of a bank account is a status badge: "Verified" `done`, "Being checked" `progress`.
- The page keeps its cap and starts at the left ("Type and measures", `Page`).

---

## No colour in feature code

Feature code names a token, never a colour.

- No file under `src/features`, `src/layouts` or `src/shared`, and not `src/components/portal.tsx`, has a Tailwind palette colour utility (`text-amber-600`, `bg-red-500/10` and the like) or a colour literal (`#…`, `rgb(…)`, `hsl(…)`, `oklch(…)`).
- `src/components/ui` and `src/index.css` may: they are where a token gets its value.
- The rule holds today: no file of the portal names a colour. The test keeps it so.

---

## Cuts

Three cuts, each landed alone, in this order.

| Cut | What | Rows |
| --- | --- | --- |
| 1 | The language: the tokens, the heading face, the shared components, the shell, and the two tests that read the sources. Every page changes its look at once and keeps its content | C68–C75 |
| 2 | The Dashboard | C76–C82 |
| 3 | The pass: the accounts list, the account page, "Value on a day", Reports and Profile | C83–C86 |

C87 holds for every cut.

After cut 1 and before cut 3, a column of numbers aligned left and a status in plain text on a page of the pass are not defects of cut 1.

### Cuts landed

| Cut | Landed |
| --- | --- |
| 1 The language | 2026-12-05 |
| 2 The Dashboard | 2026-12-05 |
| 3 The pass | 2026-12-05 |

Each cut was looked at in a browser before it landed (2026-12-05): its pages at 1,440 px and 600 px, in both themes, with the calls answered from fixtures. No token was changed. One change came of it, in cut 2: "Not converted (…)" wraps in its cell, so that the column "In NZD" of By currency stays inside its card beside Top holdings.

---

## Acceptance

Rows of the page contract, in the form of [customer-portal.md](customer-portal.md). The ids continue its `C` rows.

| ID | Given | When | Then |
| --- | --- | --- | --- |
| C68 | The portal | `index.css` | Every token of "Tokens" has its value in `:root` and in `.dark`, as hex. Each new token is named in `@theme`. `--font-heading` names Newsreader with its fallbacks. `--chart-3` to `--chart-5` are as before. |
| C69 | A Customer | The theme toggle | It offers Light, Dark and System, as before, and the choice is kept as before. The nav has the ground of the page in each set. |
| C70 | A Customer | Any page | The page title, each section title, each card title, the value of a key figure and "Customer Portal" in the nav header name the heading face (`font-heading`). No table, label, nav item, badge or control does. The portal loads the face from its own origin. |
| C71 | The portal | The shared components | `TableHead` and `TableCell` take `numeric`: with it the cell is aligned right, has tabular figures and does not wrap; without it the cell is aligned left. `Table`, `Card`, `Badge`, `Button`, `Input`, the select, `Page`, `PageHeading` and `Section` have the measures of "Type and measures". `KeyFigure` and `PartsBar` exist with their measures. A `Page` with a cap starts at the left. |
| C72 | The portal | `StatusBadge` | It shows its word and has `data-tone` with one of `neutral`, `progress`, `attention`, `done`, `failed`. `tone` sets it. With no `tone`: "Open", "open" and "Active" give `done`, "Failed" gives `failed`, "Closed" and any other word give `neutral`. |
| C73 | A Customer | The shell | The nav lists Dashboard, Accounts, Advice, Reports and Profile, as C2, with no group label and with the accessible name "Main". The current item is marked as before and has the fill of "The shell". The header bar shows the name, the theme toggle and "Sign out", and no role badge. The nav folds to its rail as before. |
| C74 | The portal | The sources | No file of "No colour in feature code" names a palette colour or a colour literal. |
| C75 | The portal | Each set | Every text colour of "Tokens" has a contrast of at least 4.5:1 on each ground it is used on: `foreground` and `muted-foreground` on `background`, `card` and `muted`; `primary` on `background` and `card`; `primary-foreground` on `primary`; `secondary-foreground` on `secondary`; `destructive` on `background` and `card`; each tone's text colour on its fill; `status-attention-foreground` on `background` and `card`; `sidebar-foreground` on `sidebar`; `sidebar-primary-foreground` on `sidebar-primary`; `sidebar-accent-foreground` on `sidebar-accent`. |
| C76 | A Customer with Open accounts in more than one currency | Dashboard | The first part of the page is the net worth card: the key figure "Your net worth" with `folded.total` in the reporting currency, and "In NZD, at today's exchange rates." With `folded.complete` `false`, "Not counted: …" with the reason of each currency, in the `attention` text colour. With no Open account: "0.00 NZD" and "No balances." The line "Total in NZD: …" of C46 is not on the page. |
| C77 | A Customer with a Custodial and an External account | Dashboard, the net worth card | A line "Held on platform" and a line "Held elsewhere", in this order, each with the `folded.total` of its entry of `byCustodyMode`, its share of the total and the amounts of the entry under its label; the note of C14 under the amounts of "Held elsewhere"; "Not counting …" under a value that leaves a currency out, and "Not converted" for an entry with nothing converted. A parts bar with a part for each line. With accounts of one custody mode only, that line alone and no bar. The section "Held on platform and elsewhere" is not on the page. |
| C78 | A Customer with a Custodial account | Dashboard | The chart of C45 is under the net worth card, in a card, with its title, its choice of the period, its sentence and its figures table; the Total column of the figures table is `numeric`, and so are Money in and Money out. Under the chart, in the card, is "Your return" ([customer-portal-performance](customer-portal-performance.md) C92, C93). With no account held on the platform, or none valued yet, the card is not shown (C96). |
| C79 | A Customer | Dashboard, "By currency" | The columns Currency, Cash, Holdings, Net and "In NZD", and Liabilities only when a row has one; no Assets column. Each amount is numeric, with the decimal places of its currency and no code. The rows are ranked by their value in the reporting currency, the largest first; a row that is not converted is last and says "Not converted (no exchange rate)" or "Not converted (exchange rate too old)". No total row. |
| C80 | A Customer | Dashboard, "Top holdings" | The columns Holding, Market value with its code, and "In NZD". The rows are in the order sent, at most 10 (C4). A holding that is not converted says so in the last column. |
| C81 | A Customer | Dashboard, "By account type" | One row per type with the type, the amounts of the entry under it, and its `folded.total` under "In NZD"; "Not counting …" or "Not converted" by the rules of the card. The rows are ranked by that value, the largest first. |
| C82 | A Customer whose only currency is the reporting currency | Dashboard | The card shows the total with no note about exchange rates. By currency and Top holdings have no "In NZD" column. An entry shows no amounts under its name. The shares of the two lines stay. |
| C83 | A Customer | Accounts list | Each group of C16 has the columns Name, Type, Currency, Cash balance and Status. Cash balance is numeric, with the decimal places of the row's currency and no code. There is no Custody column; the title of the group and the note of C16 are as before. |
| C84 | A Customer | The accounts list, the account page, Profile, Reports | Every status of "The tone of each status" is a `StatusBadge` with the word and the tone of its row. The statuses of "Statuses that stay text" are text, as before. |
| C85 | A Customer | The account page, "Value on a day" | The columns of "The other pages" are `numeric`, in their header and in their cells. A date, a reference and a cell that mixes a figure with words are not. |
| C86 | A Customer | The account page, "Value on a day" | Every amount of money is written by `formatMoney` with the minor unit of its currency, then the code. A quantity, a price, an average cost, an amount per share and a rate are as before. The roundings of C29 and C63 are as before. |
| C87 | A Customer | Any page | No route and no call is added. No word of a page changes but those this file names: "By currency", the labels and notes of the net worth card, "In NZD", the nav label that is gone, and the form of an amount. |

---

## Tests

The portal tests of `src/CustomerPortal/src`, written from these rows:

| Rows | Test |
| --- | --- |
| C68, C69, C75 | `theme.test.ts`: reads `index.css` and works out each contrast. It holds no colour value of its own |
| C70 | `components/shared.test.tsx`: the titles and the key figure name `font-heading`, a table does not; `theme.test.ts` reads the token. That the face is drawn is not asserted |
| C71, C72 | `components/shared.test.tsx` (`Table`, `KeyFigure`, `PartsBar`, `Page`) and `components/StatusBadge.test.tsx` |
| C73 | `portal.test.tsx`, the shell test of C73 |
| C74 | `noColour.test.ts`: reads the sources and names each file and class it finds |
| C76–C82 | `portal.test.tsx`, "Customer Portal Dashboard", from the worked example: the card, the two parts with one custody mode and with two, a currency that is not converted, the order of By currency and of By account type, the order sent of Top holdings, and the case of one currency; the chart tests of C45 for C78 |
| C83–C86 | `portal.test.tsx` and `features/accounts/AccountValuationPage.test.tsx`: the tone of every status by `data-tone`, the numeric columns by their header and cells, and the amounts by their text |
| Amounts | `shared/format/money.test.ts` and `shared/format/share.test.ts` |
| C87 | Every other portal test, unchanged but where it reads an amount, a status cell or one of the words named |

Not asserted by a test: a colour value, a size in pixels and the face that is drawn. The test environment has no layout. The measures of C71 are checked against this file in review, and each cut is looked at in a browser in both themes, at a wide and a narrow window, before it lands.

Do not re-prove here what the server decides: a fold, a rank, a rate, or what a Customer may read.

---

## Where this differs from the mockups

B was drawn for the Adviser Portal, in a light set only. What this file does not take as drawn, beyond "How much of direction B is taken":

| Mockup | The portal | This file |
| --- | --- | --- |
| Two headline figures side by side, "Total net worth" and "Funds under management", then the chart in the same card | The chart is of what is held on the platform up to the last final day; the total is of now | One key figure. The second figure is a line of the card, with "Held elsewhere" beside it, so that the two add up to the total (roadmap K3). The chart has a card of its own |
| Top holdings with the quantity under the symbol, "87,099 units" | The table has Symbol and Market value | No quantity: a Customer sees it on the account page, and "units" is not a word of the portal |
| By currency with Cash, Holdings and Net | The same read also sends the value in the reporting currency | The column "In NZD", and the order by it (roadmap U3) |
| A page title of 36 px with a line of 14 px under it that names the date of the prices | Net worth now names no date (net-worth R7) | The title, and no line |
| Row rules lighter than the card outline (`#EFEDE8` and `#E7E4DE`) | One token, `border` | One value, the card outline |
| Buttons and inputs of about 32 and 38 px | 28 px | 36 px for both, the default step of the component library |
| A count on a nav item, in amber | No count | No `--count` token |
| A dark set | Not drawn | Chosen here: "Tokens" |

---

## Found while writing

- **The Customer already receives every figure of the new Dashboard.** The net-worth read sends a Customer the `folded` of each entry and of each holding since UI4 ([net-worth-breakdown-fold](../features/net-worth-breakdown-fold.md) R12). The type of the read in `features/dashboard/dashboardApi.ts` does not name them, so no page could read them.
- **The top holdings are ranked by a value the page does not show.** Since UI4 the list is in the order of the value in the reporting currency, and the table has Symbol and Market value: 800.00 USD stands above 1,200.00 NZD with no column that says why. C80 ends it.
- **Three functions write an amount of money**, and they do not agree: `formatMoney` writes the value as sent ("1,250.5 NZD"), `formatPayout` and `formatMinor` the minor unit ("1,250.50 NZD"). The cash figures of the account page use none of them and print the value as sent with no grouping ("5000 USD").
- **The Dashboard prints every amount as sent**, and By account type and the custody rows write the code first ("NZD 6000"), as the Adviser Portal Dashboard did before UI3.
- **Only the account status is a badge.** The statuses of orders, transfers, withdrawals and bank accounts are plain text in a Status column, and `StatusBadge` knows two looks, grey and outlined.
- **The History of the Reports page is a list of status words.** Each run is its status and, when it succeeded, a Download button: no report name and no date. The pass gives the word its tone and changes nothing else; a table with the report and the date is a change of the page contract (C7) and is left open.
- **No file of the portal names a colour today.** The rule of "No colour in feature code" needs no clean-up, only its test.
- **The theme has a `--font-heading` token already**, set to the sans face, and `CardTitle` names it. The heading face needs no new token.
- **The page title of the account page is the account's name.** At 36 px a long name wraps onto two lines; it is not cut.
- **The Profile page is centred with a cap of its own**, so its title starts further right than the title of every other page at a wide window. The `Page` rule moves it to the left.

---

## Found while building

- **One `formatMoney` reaches every page at once.** It changed in cut 2, so the amounts of money of "Value on a day" and of the chart took the minor unit then, and not in cut 3; a price and an average cost stayed as sent. The tests of that page were changed in the same step.
- **A wide "Not converted (…)" pushed the last column of By currency out of its card** at 1,440 px, beside Top holdings. The words wrap in their cell. A test cannot see it: the test environment has no layout.
- **The header of the first column of Top holdings is "Holding"**, as the table of "Top holdings" names it, where the page said "Symbol".
- **The quantity of a holding on the account page is not grouped** ("1000"). It is "as today" by "Amounts" and was left so.

---

## Points confirmed

Confirmed by the owner on 2026-12-05, every one as recommended. Each point states the choice written into the sections above, why, and the alternative that was not taken.

1. **One spec for the language, the Dashboard and the pass, in three cuts.** Recommended: the portal has six pages and about thirty status words, where the Adviser Portal had eighty pages and ninety; the roadmap counts one spec for UI9. Alternative: a visual language spec, a Dashboard spec and a pass spec, as UI1, UI3 and UI8.
2. **Direction B for the whole portal through the tokens, not for the Dashboard alone.** Recommended: a token reaches every page, and a Dashboard in one look beside four pages in another is two portals. Roadmap Q14 names the Dashboard; this reads it as the one page that is redrawn. Alternative: restyle the Dashboard only, with classes of its own.
3. **Newsreader as the heading face, served by the portal, for titles and the key figure only.** Recommended: it is the face B draws, it is the mark of the direction, and one more package beside Inter's is the whole cost. Alternative: Inter for everything, with B's colours and room only.
4. **A dark set, chosen here and not drawn.** Recommended: the portal has a theme toggle today, and removing it takes something from a Customer. The set passes the contrast test and is looked at in a browser when built. Alternative: a light set only, and no toggle.
5. **A light nav in the light set.** Recommended: as drawn, and right for four items. Alternative: the dark nav of the Adviser Portal in both sets, so that the two portals share a frame.
6. **The tones by what they ask of the Customer, so that a thing that waits for the firm is `progress`.** Recommended: the question a reader asks of a status is "is this waiting for me", and here the answer is always no. `attention` keeps its token for a warning sentence and for the first status that does wait for the Customer. Alternative: the tones of the Adviser Portal for the same statuses, where "Waiting for approval" is `attention`.
7. **The four tones with a hue have the Adviser Portal's values; `neutral` has a warm grey.** Recommended: roadmap Q14 asks for the tokens of UI1, and a tone should look the same in both portals; the cool grey alone reads as a colour on this ground. Alternative: all ten values as UI1 has them.
8. **Room: table text of 14 px, a row of about 47 px, controls of 36 px.** Recommended: as drawn, for a reader who reads each row. Alternative: the measures of the Adviser Portal (13 px, 31 px, 28 px).
9. **The net worth card replaces the section "Held on platform and elsewhere" and the line "Total in NZD".** Recommended: one place answers "what am I worth, and where is it held", and the two parts add up to the total beside them. C14, C15 and C46 change in place. Alternative: keep the section under the card.
10. **A share on the two lines of the card only.** Recommended: the bar needs it as text. A percentage beside each currency, holding and type is what an adviser compares; a Customer reads the value. Alternative: a share column on every table, as the Adviser Portal Dashboard has.
11. **By currency and Top holdings gain "In NZD"; By account type shows one value per type.** Recommended: the value is sent, it is what the list is ranked by, and without it amounts of different currencies stand in one column (roadmap T4). Alternative: the tables as today, formatted.
12. **The accounts list drops Custody and gains Cash balance.** Recommended: the title of each group says the custody mode of its rows, and the balance is the first figure a Customer looks for; it is on the item. C13 and C16 change in place. Alternative: the columns as today.
13. **No group label in the nav and no role badge in the header.** Recommended: each says one fixed word to every user. Alternative: both stay.
14. **One `formatMoney`, with the minor unit from the browser.** Recommended: the portal cannot read the currencies, and two of its three functions already do this. Alternative: proxy `/currencies` through the BFF, which is a change of [bff-customer-portal](../features/bff-customer-portal.md) R20.
15. **A page with a cap starts at the left.** Recommended: as the Adviser Portal decided (roadmap UI10), for the same reason. Alternative: centred, as today.
16. **The rows are C68 to C87, in this file, and no glossary term is added.** Recommended: the ids continue the page contract, as the advisory fees file does. The rows of the glossary for the visual language, the status tone and the share of net worth are widened to name this portal. Alternative: an id series of this file.

---

## Still open

- The account page in page tabs. It stacks the cash figures, the chart, the advisory fee, the deposit instructions, the holdings, the orders, the transfers, the withdrawals and the activity in one scroll.
- The History of reports as a table, with the report and the date of each run.
- The accounts of a Customer on the Dashboard, each with its value in the reporting currency. The account item has no such value.
- What is in progress across the accounts (withdrawals, orders, transfers) on the Dashboard. It needs a read per account today.
- The control widths of the Adviser Portal for the two forms of this portal.
- The chart drawn as in B: an area under the line and horizontal grid lines. Three marks wait for the form of the chart: the contributed value as a line, a mark on the day of a payment, and a chart of the return, which the Adviser Portal draws ([customer-portal-performance](customer-portal-performance.md), point 2).
- The firm's name in the nav header ([customer-portal.md](customer-portal.md), "Still open").
- The outline of a control (`--input`) has a contrast below 3:1 on a card, as drawn and as in the Adviser Portal.
- A print style.

---

## Changes to other docs

Made when this file was accepted (2026-12-05). Each doc is changed in place.

| Doc | Change |
| --- | --- |
| [customer-portal.md](customer-portal.md) | "Current slice" and the `/dashboard` route row: the net worth card and the tables as here. C2: no group label. C4: the tables of the Dashboard as C79–C81. C13 and C16: the columns of the accounts list (C83); "Account custody mode" says where the custody mode is shown. C14 and C15: the two rows are the two lines of the card (C77). C45: the chart is under the card (C78). C46: the line is the key figure (C76). C22, C24, C32, C39: the status is a status badge with its tone (C84). C23, C33, C55, C56: the amounts by `formatMoney` (C86). A section "Look" that points here for C68–C87. "Still open": the value of a top holding is shown. Front matter. History row |
| [README.md](README.md) | The row of this file: accepted. The last paragraph: the look of this portal is this file, and the Adviser Portal's conventions are not its style rules |
| [../adviser-portal/adviser-portal-visual-language.md](../adviser-portal/adviser-portal-visual-language.md) | "Current slice", Out, and "Still open": the Customer Portal has its tokens here. History row |
| [../adviser-portal/frontend-conventions.md](../adviser-portal/frontend-conventions.md) | "Style": the paragraph is the Adviser Portal's; the Customer Portal's rules are this file |
| [../features/net-worth-breakdown-fold.md](../features/net-worth-breakdown-fold.md) | §2 Out, §9, "Found while writing" and "Still open": the Customer Portal Dashboard shows the value that ranks the top holdings |
| [../features/custody-mode-grouping.md](../features/custody-mode-grouping.md), [../features/valuation-history.md](../features/valuation-history.md) | Their UI sections: C14, C15, C45 and C46 as changed, and the accounts list without Custody. History rows |
| [../glossary.md](../glossary.md) | Visual language, Status tone, Numeric cell and Share of net worth: each row names the Customer Portal and this file. For a status tone, the reader is the Customer here |
| [../roadmaps/adviser-portal-interface-roadmap.md](../roadmaps/adviser-portal-interface-roadmap.md) | UI9, §1, §8 step 9 and §9: this file, accepted |
| [../README.md](../README.md), [../adviser-portal/README.md](../adviser-portal/README.md) | The roadmap row: UI9 is this file, accepted, not landed |

---

## History

What changed in this file after it was accepted. The text of each change is in git (`git log -p -- docs/customer-portal/customer-portal-look.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-12-06 | [customer-portal-performance](customer-portal-performance.md) | "The chart" and C78: the card is drawn from the performance of the Customer, with four periods, Money in and Money out in its figures table and "Your return" under the chart. "The account page": the section "Value and return". "Still open": the marks that wait for the form of the chart |
| 2026-12-14 | [customer-portal-due-diligence.md](customer-portal-due-diligence.md) | "The tone of each status": the two states of "Your details". Accepted, not landed |
| 2026-12-14 | [customer-portal-due-diligence.md](customer-portal-due-diligence.md) | Landed: the two states of "Your details" in "The tone of each status" as built. No rule changed |
| 2026-12-23 | [customer-portal-advice.md](customer-portal-advice.md) | "The shell": five items. The content beside the nav may be narrower than its widest table, so that the table scrolls and not the page |
| 2027-01-02 | [customer-portal-fund-tax.md](customer-portal-fund-tax.md) | "The tone of each status": the two states of a tax year of a fund. "The account page": the `numeric` columns of the section "Fund tax". Accepted and landed 2027-01-02 |
