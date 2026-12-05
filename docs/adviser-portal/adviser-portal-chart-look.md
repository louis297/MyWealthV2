---
title: Adviser Portal — Chart look
status: review
phase: 2
language: en
created: 2026-12-05
updated: 2026-12-05
related:
  - README.md
  - adviser-portal-visual-language.md
  - adviser-portal-dashboard.md
  - adviser-portal-dashboard-work-first.md
  - adviser-portal-page-structure.md
  - adviser-portal-closed-day-valuations.md
  - adviser-portal-valuation-of-a-day.md
  - ../roadmaps/adviser-portal-interface-roadmap.md
  - ../features/valuation-history.md
  - ../features/reports.md
  - ../customer-portal/customer-portal-look.md
  - ../glossary.md
---

# Adviser Portal — Chart look

Portal cut for how a chart looks and how it is read. It is item **UI12** of [adviser-portal-interface-roadmap.md](../roadmaps/adviser-portal-interface-roadmap.md), added on 2026-12-05. It owns the rows `CH` below, the parts of a chart, the rules for its ticks, its marks and its colours, and how a reader reads one day of it. It owns no page: the two charts of the portal stay rows of [adviser-portal-dashboard.md](adviser-portal-dashboard.md), D107 and D109, which are changed in place and point here.

It also owns the look of a chart in a report PDF ("Charts in a report PDF"). No report draws a chart today. The performance report (step 5 of [future-plans.md](../future-plans.md) §1) will, and it follows this file, so that a chart reads the same on a page of the portal and on a page of a report.

**Why.** Both charts of the portal are drawn by one component, `ValueChart` (`src/shared/components/ValueChart.tsx`), as [valuation-history](../features/valuation-history.md) §9 set it: plain SVG, with no chart library. Looked at in a browser on 2026-12-05, with 90 days of an account worth between 460,000 and 530,000 NZD, it has these faults:

| # | Fault | Cause |
| --- | --- | --- |
| F1 | The line is squeezed into the top tenth of the chart, and a change of 10% looks flat | The vertical axis always starts at 0 |
| F2 | The line is a row of 90 beads, and the hollow marker of an incomplete day is lost among them | A filled marker on every day |
| F3 | The axis names two values, 0 and the largest value as it is ("519,759"), and two dates, the first and the last. There is no grid | Only the two ends of each axis are labelled |
| F4 | At a wide window the axis text is larger than the text of the page; at a narrow one it is too small to read | The SVG has a fixed `viewBox` of 640 by 200 and is stretched to its width, text and all |
| F5 | To read a day, the pointer must land on a marker 6 px wide. The figure appears in a line of grey text under the chart. A keyboard reader tabs through 90 stops | Each marker is a focusable `button` and is its own hit target |
| F6 | The chart does not say what the account is worth on its last day, or how much it moved | It has no header |
| F7 | "Show figures" is a bare disclosure triangle | A `details` element with no style |

This cut needs **no server change**: no route, field, permission, problem code or BFF prefix. Every figure it shows is one the two reads already send. So it is a portal spec and not a Feature Spec (roadmap §1).

**Status is `review`.** It is not a build contract until it is accepted. "Points to confirm" lists what this file decides. The direction was agreed with the owner on 2026-12-05 from a mockup in a browser: the axis fitted to the data, short dates on the time axis, the Dashboard chart in the same change, the Customer Portal left as it is, and a file of its own.

---

## Current slice

**In**

- The parts of a chart and their measures: the header, the plot, the axes, the grid, the footer with the legend and "Show figures".
- The rules for the ticks of the value axis and of the time axis, with worked cases that both the portal and the report builder must give.
- The marks: the line, the marker of an incomplete day, the end marker, a reference line, a bar.
- Reading one day: a vertical guide line that follows the pointer to the nearest day, a tooltip, the arrow keys, and the text a screen reader hears.
- Three tokens: `--chart-axis`, `--chart-ref` and `--chart-3`, with their values in both sets.
- The account chart (D109) and the Dashboard chart (D107) in this look.
- The rules for a chart in a report PDF, for the first report that draws one.

**Out**

- The charts of the Customer Portal. They keep the form [customer-portal-look](../customer-portal/customer-portal-look.md) gave them ("The chart keeps its form", no grid). Its owner may adopt this file later ("Still open").
- A chart library. The charts stay plain SVG (valuation-history §11 point 9; roadmap §6).
- A new chart on any page, and a new range choice on either chart. D107 keeps 30 days, 90 days and 1 year; D109 keeps 90 days.
- A return on a page of the portal. The change shown in the header is an amount, not a return (point 4).
- The performance report itself, its figures and its pages. Only the look of its charts is set here.
- A service, or a route, that draws a chart as an image (point 10).
- A print style for the portal (visual language, "Still open").
- Any server change.

---

## Routes

None is added or changed.

---

## Session

Unchanged. BFF cookie. Missing / dead session → authorize flow. Wrong role → `/forbidden`.

---

## Calls

No call is added to the portal, and none is changed. The account chart reads `GET /accounts/{id}/valuations` and the Dashboard chart `GET /net-worth/funds-under-management`, as today, with the same parameters, and `GET /currencies` for the decimal places.

---

## The parts of a chart

A chart sits in a card (`Card`), under the title of its section. Top to bottom:

| Part | Content | Rows |
| --- | --- | --- |
| Header | The key figure and the change line, where the chart has them ("The header") | CH8, CH9 |
| Plot | The grid and the value axis at the left, the marks, the time axis under them | CH1–CH7 |
| Footer | At the left the legend, when the chart has one; at the right the button "Show figures" | CH12, CH13 |
| Figures | The table of every figure, under the footer, shown by the button | CH13 |

Measures of the plot:

- **It is as wide as the card's content.** The component measures that width and draws the SVG at it, one SVG unit to one CSS pixel. It is never stretched. With no width known (a test with no layout) it draws at 640 px.
- **It is 240 px high**, 200 px below the `md` breakpoint (768 px).
- Its text is 12 px, in `muted-foreground`, with tabular figures, at every width (F4).
- The value axis is at the left. It is as wide as its longest label plus 8 px. The time axis is under the plot, 24 px high. The plot leaves 8 px above its highest grid line and 12 px at its right, so that a marker on the last day is not cut.

---

## Ticks

### The value axis

The axis is **fitted to the data**: it spans from the lowest to the highest value of the chart, widened to whole steps (F1, point 1). Three kinds of chart include 0: a chart of returns, a bar chart, and a chart whose values are not all on one side of 0. A chart of money whose values are all above 0 does not.

The rule, the same in the portal and in the report builder:

1. `lo` is the lowest value and `hi` the highest. A chart that includes 0 takes `lo = min(lo, 0)` and `hi = max(hi, 0)`.
2. When `lo` equals `hi` (every value is the same), the axis is widened by a twentieth of the value on each side: `lo − |lo| / 20` and `hi + |hi| / 20`. When every value is 0, the axis has one tick, 0, at the middle of the plot, and the line runs along it.
3. The step is the first of 1, 2, 2.5, 5 and 10, times a power of 10, that is at least `(hi − lo) / 4`.
4. The lowest tick is `lo` rounded down to a whole step, the highest `hi` rounded up to a whole step, and there is a tick at each step between them. That gives three to six ticks.
5. Each tick has a grid line across the plot. The lowest tick, and 0 on a chart that includes 0, has the axis line instead.

The labels:

- **Money.** The label has no currency code: the header or the section names the currency. When the largest tick, as an absolute value, is 1,000,000 or more, the label is in millions with "M"; when it is 10,000 or more, in thousands with "K"; below that, the amount grouped by thousands. Each label has as many decimals as the step needs in that unit, so that no two labels read the same (a step of 500,000 in millions is 0.5: one decimal). A negative label has a minus sign, as `formatAmount` writes it.
- **A return or a share**, in percent: the value with as many decimals as the step needs, "%", and "+" before a value above 0. 0 has no sign.

Worked cases. The portal and the builder each have a test that gives these labels:

| Values | Includes 0 | Step | Labels |
| --- | --- | --- | --- |
| 462,127.52 to 528,935.85 | No | 20,000 | 460K, 480K, 500K, 520K, 540K |
| 34,750.72 to 56,067.91 | No | 10,000 | 30K, 40K, 50K, 60K |
| 1,180,500 to 2,463,000 | No | 500,000 | 1.0M, 1.5M, 2.0M, 2.5M |
| 812.40 to 1,033.90 | No | 100 | 800, 900, 1,000, 1,100 |
| 500,000 every day | No | 20,000 | 460K, 480K, 500K, 520K, 540K |
| 0 every day | No | — | 0 |
| −1,200 to 3,400 | Yes, the values cross 0 | 2,000 | -2,000, 0, 2,000, 4,000 |
| −3.4% to +4.9% | Yes | 2.5 | -5.0%, -2.5%, 0.0%, +2.5%, +5.0% |
| +0.21% to +0.87% | Yes | 0.25 | 0.00%, +0.25%, +0.50%, +0.75%, +1.00% |
| −0.8% to +2.6% | Yes | 1 | -1%, 0%, +1%, +2%, +3% |

### The time axis

A day is placed by its date: each UTC day is the same distance along the axis. A day missing from the series leaves no gap; the line joins the days on either side of it.

The ticks depend on the span from the first day to the last:

| Span | A tick on | Example label |
| --- | --- | --- |
| 45 days or fewer | Each Monday | "6 Oct" |
| 46 to 200 days | The 1st of each month | "1 Oct" |
| More than 200 days | 1 January, 1 April, 1 July and 1 October | "1 Apr" |

- A label is the day and the short month name in English ("1 Oct"), not the ISO date (point 2). The first tick of the axis, and a tick on 1 January, also carry the year ("1 Oct 2026"), so that the year can always be read.
- A tick has a mark 4 px long under the axis line. It has no grid line: the grid is horizontal only.
- A tick whose label would cross the left or the right edge of the SVG is not drawn.
- The ISO date stays everywhere else: in the tooltip, in the change line, in the figures table and in the sentences of D107 and D109.

---

## Marks

| Mark | Rule |
| --- | --- |
| Line | 2 px, round joins and ends, in `chart-1`. No area under it: an area on an axis that does not start at 0 would show a size that is not there (point 1) |
| A day | No marker (F2). The line is the mark |
| Incomplete day | A hollow marker: a circle of radius 4 px, a 2 px ring of the series colour, filled with `card` |
| Last day | A filled marker of radius 4 px in the series colour, with a 2 px ring of `card`. When the last day is incomplete, its marker is hollow, as any incomplete day |
| One day only | The marker of that day at the middle of the plot, and no line |
| Reference line | 1.5 px in `chart-ref`. A series the reader compares with, not a figure of its own, such as the opening value plus the net contributions. A reference series of amounts that change on a few days only (a contribution) is drawn as steps |
| Second series | 2 px in `chart-3`. A chart has at most two series and one reference line |
| Bar | At most 24 px wide, and 60% of its slot when that is less. From 0 to its value, with a radius of 4 px at the end away from 0 and square at 0. In `chart-1` above 0 and below it: the side of the axis gives the sign. Its value is written at its end, outside the bar, in the text colour |
| Grid line | 1 px in `border` |
| Axis line | 1 px in `chart-axis` |

No mark has an outline, and text never has the colour of a series: a label, a value and the legend are in `foreground` or `muted-foreground`, and the mark beside a word gives the series.

---

## The header

Above the plot, in the card. A chart has one of three headers, set by its row:

| Header | Content | Charts |
| --- | --- | --- |
| Key figure and change line | `KeyFigure` with the label "Value on <last date>", the value of the last day written by `formatMoney`, and under it the change line | The account chart (D109) |
| Change line only | The change line | The Dashboard chart (D107), point 5 |
| None | — | A chart in a report PDF: the report shows its key figures in its own header |

**The change line** is the value of the last day less the value of the first day of the chart, written by `formatMoney` with a sign, then "since <first date>": "+47,700.32 NZD since 2026-09-05". A change above 0 is preceded by "▲", one below 0 by "▼"; the triangle is hidden from a screen reader, as the sign says it. A change of 0 reads "No change since <first date>". The amount is in `foreground`, weight 600; the rest in `muted-foreground`; 13 px, tabular figures. It is not coloured green or red: the status colours are kept for statuses.

The change is not a return. It holds every deposit, withdrawal and transfer of the period, and the line says nothing more than the two values say (point 4).

---

## Reading a day

The whole plot is the target (F5). A reader does not aim at a mark.

- **Pointer.** Moving the pointer over the plot chooses the day nearest to it along the time axis. A vertical guide line of 1 px in `muted-foreground` at half strength is drawn on that day across the plot, and a marker of radius 5 px, filled in the series colour with a 2 px ring of `card`, on the line at that day. A tooltip shows the day. Leaving the plot hides all three.
- **Touch.** A tap on the plot chooses the nearest day, as the pointer does. A tap outside hides it.
- **Keyboard.** The plot is one tab stop (`tabIndex` 0), with the name of the chart. When it gets focus it chooses the last day. Left and Right move one day, Home and End to the first and the last. Escape and leaving the plot hide the day. The focus ring is the portal's ring.
- **Tooltip.** A box with the `popover` ground, a 1 px `border`, a radius of 6 px and the shadow of a menu, 8 px by 10 px inside. Its lines: the value, written by `formatMoney`, 14 px and weight 600; the date as ISO, 12 px in `muted-foreground`; the change since the first day, as the change line writes it, 12 px in `muted-foreground`; and on an incomplete day the hollow marker and the reason of the row (D107 or D109), 12 px in `muted-foreground`. With a second series or a reference line, a line per series follows the first, each with a short line in its colour, its name and its value. The tooltip sits to the right of the guide line, 12 px from it, or to its left when it would cross the right edge of the plot, and stays inside the plot from top to bottom. It is hidden from a screen reader.
- **Screen reader.** The text of the chosen day is in a region with `role="status"` beside the plot, visually hidden: "<date>: <value>", and for an incomplete day ". <reason>". It is the text the readout under the chart has today, so a reader hears what they heard before.
- The SVG keeps `role="img"` and the name of the chart. The marks inside it are hidden from a screen reader: the figures table is the text form of the chart.

---

## The footer

- **Legend**, at the left, in 12 px and `muted-foreground`. A chart of one series has no swatch for it: the title names it. A chart with an incomplete day shows the hollow marker and the words of its row ("Some holdings were not valued on this day" on the account chart, "Incomplete day" on the Dashboard chart, whose reason differs from day to day and is in the tooltip). A chart with no incomplete day shows no legend. A chart with a second series or a reference line shows a short line in each colour with its name, always.
- **"Show figures"**, at the right: a `Button`, variant `outline`, size `sm`, with a chevron, and `aria-expanded`. Pressed, it shows the figures table under the footer and reads "Hide figures" (F7). The table is as today: Date, Total and Note, oldest day first, each date a link on the account chart (VD14).

---

## Colours

Feature code names a token, never a colour (visual language, "No colour in feature code"). Three tokens get a value in this cut, in both sets; `--chart-4` and `--chart-5` stay as they are.

| Token | Light | Dark | Use |
| --- | --- | --- | --- |
| `--chart-1` | `#0B5F7A` | `#5CC0DE` | Unchanged: the line, the marker and the bar of the first series |
| `--chart-3` | `#C2691B` | `#CC8434` | The line of a second series |
| `--chart-ref` | `#7B8594` | `#7C879A` | A reference line |
| `--chart-axis` | `#C9CED5` | `#3A465A` | The axis line, and 0 on a chart that includes 0 |

How they were chosen, with a palette validator (colour distance in OKLab, ×100), on `card`:

- `chart-3` against `chart-1`: a distance of 18.0 in the light set and 20.5 in the dark set under the worst simulated colour blindness, and 27.4 and 24.1 with normal sight. The floor is 8. Each has a contrast of at least 3:1 on `card` in its set.
- `chart-ref` has a contrast of 3.73:1 on `card` in the light set and 4.69:1 in the dark set. It is a grey on purpose: a reference line is quieter than a series.
- `--chart-2` (`#B8C4CC`, `#56657A`) is not used for a line: its contrast on `card` is 1.78:1 in the light set. It stays the second part of a parts bar.
- `chart-1` is outside the validator's range for a series in both sets: in the light set it reads as nearly grey (chroma 0.084, below a floor of 0.1), and in the dark set it is lighter than the band (L 0.76, above 0.70). It is the primary colour of the portal and stays as it is; `chart-3` beside it is told apart by hue and lightness, by the distances above.

---

## The two charts of the portal

### The account chart (D109)

On the tab Overview of `/accounts/:id` (PS11), under the section title of D109, which does not change ("Value over the last 90 days", or "Value over the 90 days to <valuedThrough>" for an External account, with its sentence above the card).

- Header: the key figure "Value on <valuedThrough>" with the value of the last day, and the change line since the first day of the chart.
- The reason of an incomplete day: "Some holdings were not valued on this day.", as today.
- The figures table links each date to `/accounts/:id/valuation?date=<date>` (VD14), as today.
- "Not valued yet. …" and "Loading…" are as today, with no card.

### The Dashboard chart (D107)

In the first row of `/dashboard`, as work first placed it (WF5).

- The range choice (30 days, 90 days, 1 year) stays where it is, at the right of the section title, as three buttons with `aria-pressed`.
- The sentence "In <reportingCurrency>, at each day's exchange rate. Up to <to>; a day is added once its prices are final." stays above the card.
- Header: the change line only, since the first day the line starts on. There is no key figure: the net worth card beside the chart shows funds under management of now at today's rates, and a second, different figure of funds under management beside it would ask which is right (roadmap Q11; point 5).
- The reason of an incomplete day is as D107 has it today ("Incomplete: …").
- "No funds under management in this period." and "Loading…" are as today, with no card.

---

## Charts in a report PDF

A report draws its charts on the server, inside its generator, with QuestPDF (reports §9.3). It follows the rules above, with these differences. The first report to draw a chart builds what this section describes; no code is written for it in this cut.

- **The builder.** One class of `src/Application/Reports/Charts`, `ReportChart`, takes the series, the kind of value axis (money or percent), whether it includes 0, and a width in points, and returns an SVG document as a string. The generator places it with QuestPDF's `Svg`. It reads no clock, no store and no font file. Every report that draws a chart calls it; a generator draws no chart of its own.
- **SVG, not a picture.** A chart is a vector in the PDF: it stays sharp when printed or zoomed, and it is smaller than a picture of it (point 10).
- **One set of colours.** The light set of "Colours", and `#FFFFFF` for the ground. A PDF has no dark set.
- **Points, not pixels.** The chart is as wide as the content of the page, or half of it with a gap of 16 pt for two charts side by side. A plot is 160 pt high, or 120 pt for a half-width chart. The line is 1.5 pt, a reference line 1 pt, a grid line 0.5 pt, the axis line 0.75 pt, a marker of radius 3 pt, a bar at most 18 pt wide. The tick text is 7 pt in `#5B6472`, in the text font of the report.
- **No reading a day.** A PDF has no pointer. So every series has an end label: at the right of the plot, beside its last value, the value in the axis format in `#111827` and weight 600, and under it the name of the series. The plot leaves 64 pt at its right for them. When two end labels would overlap, neither is drawn, and the legend names the series.
- **Legend.** Under the plot, always for two series or more, and for the hollow marker when a day is incomplete, in 7 pt.
- **Figures.** Every figure of a chart is in a table of the report. Each report's spec says where.
- **Same ticks.** The rules of "Ticks" hold, with the same worked cases as a unit test of the builder, so that the portal and the PDF label one series alike.

Which charts the performance report draws is its spec's choice. The mockup of 2026-12-05 drew three, as an example of this look: the value with the opening value plus the net contributions as a reference line; the cumulative time-weighted return, with 0 included; and the return of each month as bars.

---

## Worked example

An account in NZD, valued through 2026-12-03. Its chart shows the 90 days from 2026-09-05. The lowest value is 462,127.52 NZD on 2026-09-24, the highest 528,935.85 NZD on 2026-11-27. The value of 2026-09-05 is 479,508.14 NZD and that of 2026-12-03 527,208.46 NZD. Days 2026-10-23, 2026-10-24 and 2026-11-21 are incomplete.

| Part | Shows |
| --- | --- |
| Key figure | "Value on 2026-12-03", "527,208.46 NZD" |
| Change line | "▲ +47,700.32 NZD since 2026-09-05" |
| Value axis | 460K, 480K, 500K, 520K, 540K, with a grid line at each and the axis line at 460K |
| Time axis | "1 Oct 2026", "1 Nov", "1 Dec". The span is 89 days, so a tick is on the 1st of each month; the first carries the year |
| Marks | The line; hollow markers on the three incomplete days; a filled marker on 2026-12-03 |
| Legend | The hollow marker and "Some holdings were not valued on this day" |
| Pointer on 2026-10-27 | The guide line and the marker on that day; the tooltip "515,284.29 NZD", "2026-10-27", "+35,776.15 NZD since 2026-09-05" |
| Focus, then Left twice | The status region reads "2026-12-01: 525,305.33 NZD" |

---

## Acceptance (CH)

| ID | Behaviour |
| --- | --- |
| CH1 | The SVG of a chart is drawn at the measured width of its card's content, one unit to one pixel, 240 px high (200 px below 768 px), and at 640 px wide when no width is known. Its text is 12 px at every width. |
| CH2 | The value axis follows "The value axis": the ticks and labels of each worked case, from the lowest to the highest value widened to whole steps, not from 0 for a chart of money above 0. One tick, 0, when every value is 0. |
| CH3 | Each tick of the value axis has a grid line in `border` across the plot; the lowest tick has the axis line in `chart-axis`. |
| CH4 | The time axis follows "The time axis": each Monday for a span of 45 days or fewer, the 1st of each month up to 200 days, the first day of each quarter above that; labels "1 Oct", with the year on the first tick and on 1 January; no tick whose label would cross an edge. A day is placed by its date. |
| CH5 | The line is 2 px in `chart-1`, with no area under it. A complete day has no marker. An incomplete day has a hollow marker of radius 4 px. The last day has a filled marker, or a hollow one when it is incomplete. One day only is a marker and no line. |
| CH6 | With the pointer over the plot the nearest day is chosen: the guide line and the marker are drawn on it and the tooltip shows its value, its date, the change since the first day and, on an incomplete day, the reason. Leaving the plot hides them. A tap does what the pointer does. |
| CH7 | The plot is one tab stop. Focus chooses the last day; Left, Right, Home and End move the chosen day; Escape hides it. The text of the chosen day, "<date>: <value>" and ". <reason>" on an incomplete day, is in a visually hidden region with `role="status"`. No mark of the SVG is focusable, and none is read by a screen reader. |
| CH8 | The account chart has the key figure "Value on <last date>" with the value of the last day, written by `formatMoney`, and the change line under it. |
| CH9 | The change line is the last value less the first, written by `formatMoney` with its sign, then "since <first date>", after "▲" above 0 or "▼" below it, the triangle hidden from a screen reader. A change of 0 reads "No change since <first date>". It has no percentage and no status colour. The Dashboard chart has the change line and no key figure. |
| CH10 | `index.css` gives `--chart-3`, `--chart-ref` and `--chart-axis` the values of "Colours" in `:root` and in `.dark`, and names each in `@theme`. `--chart-1` and `--chart-2` are unchanged. No file of "No colour in feature code" names a colour for a chart. |
| CH11 | A chart is in a card, under its section title. The sentences of D107 and D109 above it, and "Not valued yet. …", "No funds under management in this period." and "Loading…" in its place, are as today. |
| CH12 | A chart with an incomplete day shows a legend with the hollow marker and the words of its row; a chart with none shows no legend. |
| CH13 | "Show figures" is an outline button with `aria-expanded`. Pressed, it shows the figures table, as today, and reads "Hide figures". On the account chart each date of the table is a link to "Value on a day" (VD14). |
| CH14 | The range choice of the Dashboard chart, its calls, its first day with an account, and the reasons of an incomplete day are as D107 has them. The calls of the account chart are as D109 has them. No route, call or BFF prefix changes. |

---

## Tests

The portal tests of `src/AdviserPortal` will be the executable form of these rules:

| Rows | Where |
| --- | --- |
| CH2, CH4 | `src/shared/chart/ticks.test.ts` (new): the worked cases of "The value axis", and a case for each span of "The time axis", with the year and the edge rule |
| CH1, CH3, CH5–CH7, CH12, CH13 | `src/shared/components/ValueChart.test.tsx` (new): the width, the grid, the markers by day, one day, the pointer and the keyboard, the status text, the legend, the button |
| CH8, CH9, CH11, CH13 | "AccountDetailPage" tests of D109, with the worked example as the fixture |
| CH9, CH11, CH14 | "DashboardPage" tests of D107. Today's test finds each day as a `button` named by its text and focuses it; it finds the plot, presses End and Left, and reads the status region instead. The text it asserts does not change |
| CH10 | `src/theme.test.ts` reads the values of the three tokens; `src/noColour.test.ts` as it is |

The worked cases of "The value axis" are also the first unit test of `ReportChart`, in `tests/Application.UnitTests/Reports/Charts`, when the first report that draws a chart builds it.

Not asserted by a test: the measured width, the place of the tooltip and a colour value as it is seen. The test environment has no layout. The two charts are looked at in a browser before the cut lands, at a wide, a middle and a narrow window, in both themes, with a series of 30 days, 90 days and 1 year, with an incomplete day first, last and in the middle, and with one day only.

### Suggested commits

Each a red commit, then a green commit.

1. The ticks of the value axis and of the time axis (CH2, CH4), as functions in `src/shared/chart/ticks.ts`.
2. The three tokens (CH10).
3. The plot: width, axes, grid and marks (CH1, CH3, CH5).
4. Reading a day: pointer, touch, keyboard and the status region (CH6, CH7).
5. The header, the footer and the card (CH8, CH9, CH11–CH13), with the account chart.
6. The Dashboard chart (CH9, CH14).

---

## Where this differs from the mockup

The mockup of 2026-12-05 was a page of plain HTML with the portal's tokens and a series of fixtures, not the portal.

| Mockup | This file |
| --- | --- |
| The change line with a percentage, "(+9.95%)", and "over 90 days" | No percentage: the change holds deposits and withdrawals and is not a return (point 4). "since <first date>" |
| The first tick of the time axis without the year | The first tick carries the year |
| The legend of the hollow marker always shown | Only when the chart has an incomplete day |
| The chart of the Dashboard not drawn | The change line only, no key figure (point 5) |
| A report page with returns of 4.49% and 4.09% | The figures were made up for the look. The performance report's spec sets its figures |

---

## Points to confirm

Each point states the choice, written into the sections above, and the alternative that was not taken. Points 1, 2, 3 and the file of its own were agreed on 2026-12-05.

1. **The value axis is fitted to the data, and has no area under the line.** Recommended: an account that moves by 10% must look as if it moved; an axis from 0 shows a flat line at the top (F1). An area on such an axis would show a size that is not there, so there is none. A return chart and a bar chart include 0, where 0 means something. Alternative: an axis from 0 with an area, which shows the size of the account and hides its movement.
2. **The time axis has short dates, "1 Oct", with the year on the first tick.** Recommended: an ISO date is 10 characters, and only two fit at a narrow window; the ticks are only for finding a place, and the exact date is in the tooltip and the table. Alternative: ISO dates, at the first and last day only, as today.
3. **The Dashboard chart changes in the same cut; the Customer Portal does not.** Recommended: both portal charts are one component, and two looks of it would mean two components. The Customer Portal's look was accepted on 2026-12-05 with the chart "keeping its form"; its owner decides. Alternative: the account chart only, with a second component.
4. **The header shows the change as an amount, not a percentage.** Recommended: the value of an account moves with deposits, withdrawals and transfers as well as with the market. A percentage of it reads as a return, and the performance report will show a time-weighted return that differs from it. Alternative: the amount and the percentage, as the mockup drew.
5. **The Dashboard chart has no key figure.** Recommended: the net worth card beside it shows funds under management of now at today's rates; the chart's last day is the last final day at that day's rate. Two different figures of one thing side by side ask which is right, and the roadmap decided that the card repeats no figure of the chart (Q11). Alternative: "Funds under management on <date>" as a key figure on the chart too.
6. **A day is read through the whole plot, with one tab stop and the arrow keys.** Recommended: a mark 6 px wide is hard to hit, and 90 tab stops are 90 key presses to leave the chart. The status region keeps the text a screen reader hears today. Alternative: keep a focusable marker per day, drawn only on focus.
7. **The chart is in a card, and "Show figures" is a button.** Recommended: every other part of the Overview tab is in a card, and the disclosure triangle is the one control of its kind in the portal. Alternative: the chart on the page ground, as today.
8. **The SVG is drawn at its measured width.** Recommended: it is the only way for the text to be 12 px at every width (F4). Alternative: a fixed `viewBox` with text sizes set per breakpoint.
9. **Three tokens: `--chart-3`, `--chart-ref` and `--chart-axis`, in this cut.** Recommended: the portal draws none of `chart-3` and `chart-ref` yet, but the report builder needs their light values from its first chart, and one table of values is the truth for both. The axis needs a line a step stronger than `border`. Alternatives: the values in this file only, added to `index.css` by the first portal chart that draws them; or `--chart-2` for a second series, which has too little contrast for a line.
10. **A report draws its chart as SVG with one builder in the generator; there is no chart service and no picture.** Recommended: QuestPDF places an SVG as a vector, sharp when printed and small; a builder in `Application` adds no host, no call and no way for a report job to fail. A service that returns a PNG would lose, in the portal, the hover, the keyboard, the dark set and the sharpness on a fine screen, and in the PDF, the sharpness when printed. The worked cases keep the TypeScript and the C# in step. A PNG can be made from the SVG later, if a report is ever sent where SVG is not read. Alternative: one chart service that returns a picture to both.
11. **The acceptance ids are `CH`, in this file; D107 and D109 point here.** Recommended: as the other cuts of the roadmap. Alternative: new `D` rows in the Dashboard contract.

---

## Still open

- The charts of the Customer Portal (C45, C47). Its owner may adopt this file in place of "The chart keeps its form" of [customer-portal-look](../customer-portal/customer-portal-look.md).
- Which charts the performance report draws, and where its tables of figures go.
- `--chart-4` and `--chart-5`, when a chart has a third series. "Marks" allows two series and a reference line.
- A refetch of the Dashboard chart on a new range shows "Loading…" in place of the chart. Keeping the last chart at half strength until the new one comes is not set here.

---

## Changes to other docs

To be made when this file is accepted. Each doc is changed in place.

| Doc | Change |
| --- | --- |
| [adviser-portal-dashboard.md](adviser-portal-dashboard.md) | "Valuation history": the charts are drawn as [adviser-portal-chart-look](adviser-portal-chart-look.md) sets; "Hovering or focusing a point" becomes reading a day by the pointer or the arrow keys. D107: the change line, no key figure (CH9, CH14). D109: the key figure and the change line (CH8, CH9). History row |
| [adviser-portal-visual-language.md](adviser-portal-visual-language.md) | "Tokens": `--chart-3`, `--chart-ref` and `--chart-axis` with their values; the use of `--primary` and `--chart-1` names this file. VL1: `--chart-4` and `--chart-5` are as before. "Still open": `--chart-4` and `--chart-5` only. History row |
| [valuation-history.md](../features/valuation-history.md) | §9: the Adviser Portal draws its charts as this file sets; the Customer Portal as before. D107 and D109 as above |
| [reports.md](../features/reports.md) | §9.3: a report that draws a chart uses `ReportChart` and the rules of this file |
| [README.md](README.md) | The row of this file: accepted |
| [adviser-portal-interface-roadmap.md](../roadmaps/adviser-portal-interface-roadmap.md) | UI12 and §8 step 12: accepted |
| [docs/README.md](../README.md) | The roadmap row: UI12 accepted |
| [glossary.md](../glossary.md) | "Chart look": the contract is accepted |
| [customer-portal-look.md](../customer-portal/customer-portal-look.md) | None |
