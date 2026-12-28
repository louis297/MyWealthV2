---
title: Adviser Portal — Chart look
status: accepted
language: en
created: 2026-12-05
updated: 2026-12-29
related:
  - README.md
  - adviser-portal-visual-language.md
  - adviser-portal-dashboard.md
  - adviser-portal-dashboard-work-first.md
  - adviser-portal-page-structure.md
  - adviser-portal-closed-day-valuations.md
  - adviser-portal-valuation-of-a-day.md
  - adviser-portal-performance.md
  - ../roadmaps/adviser-portal-interface-roadmap.md
  - ../features/valuation-history.md
  - ../features/reports.md
  - ../features/performance-report.md
  - ../customer-portal/customer-portal-look.md
  - ../glossary.md
  - ../features/fund-update.md
---

# Adviser Portal — Chart look

Portal cut for how a chart looks and how it is read. It is item **UI12** of [adviser-portal-interface-roadmap.md](../roadmaps/adviser-portal-interface-roadmap.md), added on 2026-12-05. It owns the rows `CH` below, the parts of a chart, the rules for its ticks, its marks and its colours, and how a reader reads one day of it. It owns no page: the two charts of the portal stay rows of [adviser-portal-dashboard.md](adviser-portal-dashboard.md), D107 and D109, which are changed in place and point here.

It also owns the look of a chart in a report PDF ("Charts in a report PDF"). The performance report ([performance-report.md](../features/performance-report.md), step 5 of [future-plans.md](../future-plans.md) §1) is the first report that draws a chart. It follows this file, so that a chart reads the same on a page of the portal and on a page of a report, and it sets the measures this file left to it.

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

**Status is `accepted`** (2026-12-05), with every point as recommended but point 9, which is its alternative. It is the build contract of UI12, and landed on 2026-12-05 ("Tests", "Landed"). The direction was agreed with the owner on 2026-12-05 from a mockup in a browser: the axis fitted to the data, short dates on the time axis, the Dashboard chart in the same change, the Customer Portal left as it is, and a file of its own. A review of the file on the same day found what the mockup did not show: an incomplete day, a value that hardly moves, a chart of a few days, and a report section that set measures for code not written yet. Its changes are written in, and every point of "Points confirmed" was decided by the owner that day. The mockup was then drawn again from this file, with the worked example, the edge cases of "Tests", a window 390 px wide and a report page. It showed the rules as written, and one gap: a tooltip that fits on neither side of the guide line, at a narrow window or with a long reason of D107, crossed the edge of the card (point 18). That is written in too ("The mockups").

---

## Current slice

**In**

- The parts of a chart and their measures: the header, the plot, the axes, the grid, the footer with the legend and "Show figures".
- The rules for the ticks of the value axis and of the time axis, with worked cases that both the portal and the report builder must give.
- The marks: the line, the marker of an incomplete day and the dashed line through it, the end marker, a reference line, a bar.
- Reading one day: a vertical guide line that follows the pointer to the nearest day, a tooltip, the arrow keys, and the text a screen reader hears.
- One token, `--chart-axis`, with its value in both sets, and the values of two more, `--chart-3` and `--chart-ref`, for the first chart that draws a second series or a reference line.
- The account chart (D109) and the Dashboard chart (D107) in this look.
- The rules for a chart in a report PDF, for the first report that draws one.

**Out**

- The charts of the Customer Portal. They keep the form [customer-portal-look](../customer-portal/customer-portal-look.md) gave them ("The chart keeps its form", no grid). Its owner may adopt this file later ("Still open").
- A chart library. The charts stay plain SVG (valuation-history §11 point 9; roadmap §6).
- A new chart on any page, and a new range choice on either chart. D107 keeps 30 days, 90 days and 1 year; D109 keeps 90 days.
- A return on a page of the portal. The change shown in the header is an amount, not a return (point 4). The pages that show a return are [adviser-portal-performance.md](adviser-portal-performance.md), whose chart has no change line.
- The performance report itself, its figures and its pages. Only the look of its charts is set here, as rules and not as measures (point 13).
- The deposits and withdrawals of the period, marked on a chart of the portal. The reads of the two charts of this cut do not send them. The chart of a performance read marks them ("Marks", flow mark; [adviser-portal-performance.md](adviser-portal-performance.md) RT5).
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
| Plot | The grid and the value axis at the left, the marks, the time axis under them | CH1–CH7, CH15 |
| Footer | At the left the legend, when the chart has one; at the right the button "Show figures" | CH12, CH13 |
| Figures | The table of every figure, under the footer, shown by the button | CH13 |

Measures of the plot:

- **It is as wide as the card's content.** The component measures that width and draws the SVG at it, one SVG unit to one CSS pixel. It is never stretched. With no width known (a test with no layout) it draws at 640 px. The SVG is out of the flow, in a box of the height of the plot, so that its drawn width never sets the least width of the page.
- **It is 240 px high**, 200 px below the `md` breakpoint (768 px).
- Its text is 12 px, in `muted-foreground`, with tabular figures, at every width (F4).
- The value axis is at the left. It is as wide as its longest label as the browser draws it, plus 8 px; where no text is laid out (a test), a label is reckoned at 7 px a character. The time axis is under the plot, 24 px high. On a chart with a flow row ("Marks") it is 34 px high: the row is 10 px high, starts 4 px under the axis line, under the tick marks, and the labels are under it. The plot leaves 8 px above its highest grid line and 12 px at its right, so that a marker on the last day is not cut.

---

## Ticks

### The value axis

The axis is **fitted to the data**: it spans from the lowest to the highest value of the chart, widened to whole steps (F1, point 1). Three kinds of chart include 0: a chart of returns, a bar chart, and a chart whose values are not all on one side of 0. A chart of money whose values are all above 0 does not.

The rule, the same in the portal and in the report builder:

1. `lo` is the lowest value and `hi` the highest: of the complete days when the chart has two or more of them, and of every day when it has fewer ("Incomplete days", point 12). A chart that includes 0 takes `lo = min(lo, 0)` and `hi = max(hi, 0)`.
2. **Least span** (point 16). `m` is the larger of `|lo|` and `|hi|`. When `hi − lo` is less than `m / 50`, the axis is widened to that span around its middle: from the `lo` and `hi` of rule 1, `lo` becomes `(lo + hi) / 2 − m / 100` and `hi` becomes `(lo + hi) / 2 + m / 100`. So a movement of less than 2% of the value does not fill the plot, and a value that never moves has an axis. When every value is 0, the axis has one tick, 0, at the middle of the plot, and the line runs along it.
3. The step is the first of 1, 2, 2.5, 5 and 10, times a power of 10, that is at least `(hi − lo) / 4`.
4. The lowest tick is `lo` rounded down to a whole step, the highest `hi` rounded up to a whole step, and there is a tick at each step between them. That gives four to six ticks.
5. Each tick has a grid line across the plot. The lowest tick, and 0 on a chart that includes 0, has the axis line instead.

The labels:

- **Money.** The label has no currency code: the header or the section names the currency. When the largest tick, as an absolute value, is 1,000,000 or more, the label is in millions with "M"; when it is 10,000 or more, in thousands with "K"; below that, the amount grouped by thousands. Each label has as many decimals as the step needs in that unit, so that no two labels read the same (a step of 500,000 in millions is 0.5: one decimal). A unit is used only when the step needs two decimals or fewer in it. Otherwise the label takes the next smaller unit: thousands, grouped, in place of millions ("1,025K"), and the grouped amount in place of thousands. A negative label has a minus sign, as `formatAmount` writes it.
- **A return or a share**, in percent: the value with as many decimals as the step needs, "%", and "+" before a value above 0. 0 has no sign.

Worked cases. The portal and the builder each have a test that gives these labels:

| Values | Includes 0 | Step | Labels |
| --- | --- | --- | --- |
| 462,127.52 to 528,935.85 | No | 20,000 | 460K, 480K, 500K, 520K, 540K |
| 462,127.52 to 528,935.85 on the complete days, and 371,902.10 on an incomplete day | No | 20,000 | 460K, 480K, 500K, 520K, 540K: the incomplete day is not counted (rule 1). Counted, it would give 350K to 550K in steps of 50K |
| 34,750.72 to 56,067.91 | No | 10,000 | 30K, 40K, 50K, 60K |
| 1,180,500 to 2,463,000 | No | 500,000 | 1.0M, 1.5M, 2.0M, 2.5M |
| 39,300,000 to 40,200,000 | No | 250,000 | 39.25M, 39.50M, 39.75M, 40.00M, 40.25M |
| 1,000,000 to 1,090,000 | No | 25,000 | 1,000K, 1,025K, 1,050K, 1,075K, 1,100K: the step needs three decimals in millions |
| 812.40 to 1,033.90 | No | 100 | 800, 900, 1,000, 1,100 |
| 500,000 every day | No | 2,500 | 495.0K, 497.5K, 500.0K, 502.5K, 505.0K: widened to 495,000 and 505,000 (rule 2) |
| 99,800 to 100,300 | No | 1,000 | 99K, 100K, 101K, 102K: widened to 99,047 and 101,053 (rule 2) |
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
| 45 days or fewer | Each Monday | "5 Oct" |
| 46 to 200 days | The 1st of each month | "1 Oct" |
| More than 200 days | 1 January, 1 April, 1 July and 1 October | "1 Apr" |

Then, in this order (point 17):

1. **Edges.** A tick whose label would cross the left or the right edge of the SVG is not drawn.
2. **Room.** When the labels of two ticks next to each other would be less than 8 px apart, every second tick is dropped, the second, the fourth and so on, and the rule is applied again to the ticks that are left.
3. **Never fewer than two.** When fewer than two ticks are left, the ticks are the first day and the last day of the chart instead. The label of the first day starts at its tick and the label of the last day ends at its tick, so that both stay inside the plot. A chart of one day has one tick, that day, with its label centred.

- A label is the day and the short month name in English ("1 Oct"), not the ISO date (point 2). The first tick that is drawn, and a tick on 1 January, also carry the year ("1 Oct 2026"), so that the year can always be read.
- The width of a label is reckoned as 7 px a character, the year counted. The rules above then need no layout, and a test can give them a width.
- A tick has a mark 4 px long under the axis line. It has no grid line: the grid is horizontal only.
- The ISO date stays everywhere else: in the tooltip, in the change line, in the figures table and in the sentences of D107 and D109.

Worked cases, for a plot that is the given width from its first day to its last, with 36 px at its left and 12 px at its right:

| First day to last day | Plot width | Labels |
| --- | --- | --- |
| 2026-09-05 to 2026-12-03, 89 days | 1,000 px | "1 Oct 2026", "1 Nov", "1 Dec" |
| 2025-12-04 to 2026-12-03, 364 days | 1,000 px | "1 Jan 2026", "1 Apr", "1 Jul", "1 Oct" |
| 2026-11-04 to 2026-12-03, 29 days | 1,000 px | "9 Nov 2026", "16 Nov", "23 Nov", "30 Nov" |
| 2026-10-20 to 2026-12-03, 44 days | 240 px | "26 Oct 2026", "9 Nov", "23 Nov": six Mondays, 38 px apart, and every second one is dropped (rule 2) |
| 2026-10-15 to 2026-11-30, 46 days | 1,000 px | "15 Oct 2026" and "30 Nov", at the two ends: the span holds one 1st of a month (rule 3) |
| 2026-12-01 to 2026-12-03, 2 days | 1,000 px | "1 Dec 2026" and "3 Dec", at the two ends: the span holds no Monday (rule 3) |
| 2026-12-03 only | 1,000 px | "3 Dec 2026" |

---

## Marks

| Mark | Rule |
| --- | --- |
| Line | 2 px, round joins and ends, in `chart-1`, through every day of the series. No area under it: an area on an axis that does not start at 0 would show a size that is not there (point 1) |
| A day | No marker (F2). The line is the mark |
| Incomplete day | A hollow marker: a circle of radius 4 px, a 2 px ring of the series colour, filled with `card`. The line to it and from it is dashed ("Incomplete days") |
| Last day | A filled marker of radius 4 px in the series colour, with a 2 px ring of `card`. When the last day is incomplete, its marker is hollow, as any incomplete day |
| One day only | The marker of that day at the middle of the plot, and no line |
| Reference line | 1.5 px in `chart-ref`. A series the reader compares with, not a figure of its own, such as the opening value plus the net contributions. A reference series of amounts that change on a few days only (a contribution) is drawn as steps |
| Second series | 2 px in `chart-3`. A chart has at most two series and one reference line |
| Flow mark | On a chart that has the money in and out of its days: a triangle 8 px wide and 6 px high in `chart-ref`, with no outline, its point up for money in and down for money out; a day with both has the two side by side, 1 px apart, the one for money in first. It is in the **flow row** under the plot, between the axis line and the labels of the time axis, centred on its day, so that it covers no line, marker or label. A chart with no flow mark has no flow row. A mark is not a target and has no focus. Which days have one: [adviser-portal-performance.md](adviser-portal-performance.md) RT5 |
| Bar | At most 24 px wide, and 60% of its slot when that is less. From 0 to its value, with a radius of 4 px at the end away from 0 and square at 0. In `chart-1` above 0 and below it: the side of the axis gives the sign. Its value is written at its end, outside the bar, in the text colour |
| Grid line | 1 px in `border` |
| Axis line | 1 px in `chart-axis` |

No mark has an outline, and text never has the colour of a series: a label, a value and the legend are in `foreground` or `muted-foreground`, and the mark beside a word gives the series.

### Incomplete days

The total of an incomplete day leaves out the parts that were not valued ([valuation-history](../features/valuation-history.md) R7). So it is lower than the day was worth: a holding of a fifth of the account with no price for one day draws a fall of a fifth that did not happen, and on the Dashboard an account not valued yet takes its whole value out of the day. The first mockup did not show this. Its incomplete days were made up, on the line. An incomplete day is therefore drawn as a figure that is not whole, and it sets neither the axis nor the change (point 12):

- **Dashed line.** A stretch of the line that starts or ends on an incomplete day is dashed: 4 px drawn and 3 px not, with flat ends. The line still passes through the stored total of the day. That total is a figure of the day, it is in the tooltip and in the figures table, and over a long run of incomplete days it still shows how the valued holdings moved.
- **Marker.** An incomplete day has the hollow marker. In a run of three or more incomplete days one after another, only the first and the last day of the run have it, and the dashed line shows the days between them. A chart whose every day is incomplete (the Development seed from 2026-04-05, valuation-history §9) is then a dashed line with a marker at each end, not a row of beads (F2).
- **Axis.** The value axis is fitted to the complete days when the chart has two or more ("The value axis", rule 1), so one incomplete day does not press the other 89 into a part of the plot. The line is cut at the lowest and at the highest tick. An incomplete day whose value is outside them has its marker on that edge of the plot, and its value is read in the tooltip and in the table.
- **Header.** The change line compares complete days only ("The header").

---

## The header

Above the plot, in the card. A chart has one of four headers, set by its row:

| Header | Content | Charts |
| --- | --- | --- |
| Key figure and change line | `KeyFigure` with the label "Value on <last date>", the value of the last day written by `formatMoney`, and under it the change line | The account chart of an External account (D109) |
| Key figure only | The key figure of the view that is shown, and no change line: a card beside the chart lists the money in, the money out and the gain that the change is made of. When the last day is incomplete, a note under the key figure says so | The chart of a performance read: a Custodial account (D109) and a Customer ([adviser-portal-performance.md](adviser-portal-performance.md) RT3, RT7) |
| Change line only | The change line | The Dashboard chart (D107), point 5 |
| None | — | A chart in a report PDF: the report shows its key figures in its own header |

**The change line** is the value of the last day less the value of the first day of the chart, written by `formatMoney` with a sign, then "since <first date>": "+47,700.32 NZD since 2026-09-05". A change above 0 is preceded by "▲", one below 0 by "▼"; the triangle is hidden from a screen reader, as the sign says it. A change of 0 reads "No change since <first date>". The amount is in `foreground`, weight 600; the rest in `muted-foreground`; 13 px, tabular figures. It is not coloured green or red: the status colours are kept for statuses.

The change is not a return. It holds every deposit, withdrawal and transfer of the period, and the line says nothing more than the two values say (point 4).

**An incomplete first or last day.** A difference from or to an incomplete day is not a change of the value: one of its two figures leaves a part out. When the first or the last day of the chart is incomplete, the change line has no amount and no triangle. It reads "No change shown: <date> is incomplete.", with the date of the day that is incomplete, or "No change shown: <first date> and <last date> are incomplete." when both are, in `muted-foreground`. The key figure still shows the stored value of the last day, and this line under it says that the day is incomplete (point 12).

A chart of one day has no change line.

---

## Reading a day

The whole plot is the target (F5). A reader does not aim at a mark.

- **Pointer.** Moving the pointer over the plot chooses the day nearest to it along the time axis. A vertical guide line of 1 px in `muted-foreground` at half strength is drawn on that day across the plot, and a marker of radius 5 px, filled in the series colour with a 2 px ring of `card`, on the line at that day. On an incomplete day that marker is hollow, and it is on the edge of the plot when the value is outside the axis ("Incomplete days"). A tooltip shows the day. Leaving the plot hides all three, and so does Escape.
- **Touch.** A tap on the plot chooses the nearest day, as the pointer does, and a drag along the plot moves the chosen day with the finger. The plot has `touch-action: pan-y`, so a drag up or down still scrolls the page. A tap outside hides the day.
- **Keyboard.** The plot is one tab stop. The element that holds the SVG has `role="slider"`, `tabIndex` 0 and the name of the chart, with `aria-valuemin` 0, `aria-valuemax` the number of days less one, `aria-valuenow` the place of the chosen day in the series and `aria-valuetext` the text of that day (below). When it gets focus it chooses the last day. Left and Right move one day, Home and End to the first and the last. Escape and leaving the plot hide the guide line, the marker and the tooltip; the chosen day stays the value of the slider. The focus ring is the portal's ring.
- **Why a slider** (point 14). A screen reader in its browse mode keeps the arrow keys for itself, and passes them to the page only on an element whose role takes them. A focusable element with no such role would look right and could not be moved by the reader it was made for. A slider takes Left, Right, Home and End, says its `aria-valuetext` each time the value changes, and on a touch screen reader is moved by a swipe up or down.
- **Tooltip.** A box with the `popover` ground, a 1 px `border`, a radius of 6 px and the shadow of a menu, 8 px by 10 px inside, at most 260 px wide. A line that is longer wraps: a reason of D107 can name three causes. The change wraps only between its amount and its date, never inside either. Its lines: the value, written by `formatMoney`, 14 px and weight 600; the date as ISO, 12 px in `muted-foreground`; the change since the first day, as the change line writes it, with its triangle, 12 px in `muted-foreground` (point 19); and on an incomplete day the hollow marker and the reason of the row (D107 or D109), 12 px in `muted-foreground`. The change is left out on an incomplete day, and on every day when the first day is incomplete. With a second series or a reference line, a line per series follows the first, each with a short line in its colour, its name and its value. The tooltip is hidden from a screen reader.
- **The place of the tooltip** (points 15 and 18). The tooltip stays inside the area of the marks: right of the value axis, left of the right edge of the plot. It never covers a label of either axis and never crosses the edge of the card.
  - Across, it sits to the right of the guide line, 12 px from it. When it would cross the right edge of the plot there, it sits to the left of the guide line, 12 px from it. When it would cross the value axis there too, it is against the side of the plot that has more room beside the guide line, and it may cover the guide line. It then still does not cover the marker, which is in the other half.
  - Top to bottom it is in the half of the plot that the marker of the chosen day is not in: against the top of the plot when the marker is in the lower half, and against the bottom when it is in the upper half. The line beside a day is mostly near that day's marker, so the tooltip does not cover the days next to the one it reads. An incomplete day on the edge of the plot is the exception: its neighbours are far from its marker, and the tooltip may cover them.
- **A chart of a performance read** has other lines in its tooltip: the value and the date, then the reference line with its name and value, the money in, the money out and the advisory fee of the day when each is not 0, and the reason of an incomplete day. It has no line with the change, as its header has none. On a chart of a return the tooltip has the return to date after advisory fees, the date and the return before advisory fees, and the slider has only the days that have a return ([adviser-portal-performance.md](adviser-portal-performance.md), "Reading a day", RT8).
- **Screen reader.** The text of the chosen day is the `aria-valuetext` of the slider: "<date>: <value>", and for an incomplete day ". <reason>". It is the text the readout under the chart has today, so a reader hears what they heard before. It is said when the keys move the day. It is not said when the pointer moves over the plot while the focus is elsewhere. There is no region with `role="status"`: it would say the text a second time, and once for every move of the pointer.
- The SVG is inside the slider and is hidden from a screen reader, marks and all (`aria-hidden`). The slider has the name of the chart, and the figures table is the text form of the chart.

---

## The footer

- **Legend**, at the left, in 12 px and `muted-foreground`. A chart of one series has no swatch for it: the title names it. A chart with an incomplete day shows a short dashed line with the hollow marker on it, and the words of its row ("Some holdings were not valued on this day" on the account chart, "Incomplete day" on the Dashboard chart, whose reason differs from day to day and is in the tooltip). A chart with no incomplete day shows no legend. A chart with a second series or a reference line shows a short line in each colour with its name, always. A chart with flow marks shows the triangle of each kind it has, with "Money in" or "Money out". A chart of a return with a dashed stretch shows a short dashed line and "Across days that could not be used" (performance pages RT9).
- **"Show figures"**, at the right: a `Button`, variant `outline`, size `sm`, with a chevron, and `aria-expanded`. Pressed, it shows the figures table under the footer and reads "Hide figures" (F7). The table is as today: Date, Total and Note, oldest day first, each date a link on the account chart (VD14).

---

## Colours

Feature code names a token, never a colour (visual language, "No colour in feature code"). One token is added to `index.css` in this cut, in both sets: `--chart-axis`. Two more have their values chosen here: `--chart-3` and `--chart-ref`. The first portal chart that draws a second series or a reference line adds its token with the value below, and a report chart takes the light value from this table (point 9). `--chart-ref` is added by the chart of a performance read, which draws a reference line and flow marks in it ([adviser-portal-performance.md](adviser-portal-performance.md) RT19). No chart of the portal draws a second series, so `--chart-3` to `--chart-5` stay in `index.css` as they are.

| Token | Light | Dark | Use | In `index.css` |
| --- | --- | --- | --- | --- |
| `--chart-1` | `#0B5F7A` | `#5CC0DE` | The line, the marker and the bar of the first series | Unchanged |
| `--chart-axis` | `#A9B1BC` | `#4A5870` | The axis line, and 0 on a chart that includes 0 | Added in this cut |
| `--chart-3` | `#C2691B` | `#CC8434` | The line of a second series | With the first portal chart that draws one |
| `--chart-ref` | `#7B8594` | `#7C879A` | A reference line, and a flow mark | Added with the performance pages (RT19) |

How they were chosen, with a palette validator (colour distance in OKLab, ×100), on `card`:

- `chart-axis` has a contrast of 2.16:1 on `card` in the light set and 2.37:1 in the dark set. `border`, the colour of a grid line, has 1.25:1 and 1.28:1. The first mockup drew the axis line in `#C9CED5` (1.58:1) and `#3A465A` (1.79:1), and it could not be told from a grid line in either set. The two values here were reckoned from their contrast, then looked at in the second mockup in both sets: the axis line is told apart from a grid line in each. They are looked at once more in the portal before the cut lands, with the rest of the chart.
- `chart-3` against `chart-1`: a distance of 18.0 in the light set and 20.5 in the dark set under the worst simulated colour blindness, and 27.4 and 24.1 with normal sight. The floor is 8. Each has a contrast of at least 3:1 on `card` in its set.
- `chart-ref` has a contrast of 3.73:1 on `card` in the light set and 4.69:1 in the dark set. It is a grey on purpose: a reference line is quieter than a series, and stronger than the axis line.
- `--chart-2` (`#B8C4CC`, `#56657A`) is not used for a line: its contrast on `card` is 1.78:1 in the light set. It stays the second part of a parts bar.
- `chart-1` is outside the validator's range for a series in both sets: in the light set it reads as nearly grey (chroma 0.084, below a floor of 0.1), and in the dark set it is lighter than the band (L 0.76, above 0.70). It is the primary colour of the portal and stays as it is; `chart-3` beside it is told apart by hue and lightness, by the distances above.

---

## The two charts of the portal

The two charts this cut redrew, and a third that came after it.

### The chart of a performance read

The section "Value and return" of [adviser-portal-performance.md](adviser-portal-performance.md): on the tab Overview of a Custodial account, in place of the account chart below, and on the tab Performance of a Customer. It has two views of one plot, the value and the return to date; on the view of the value a reference line, the contributed value, and flow marks; a header with a key figure only; and a figures table with the money in and out of each day. Its bindings and its rows (RT1–RT20) are that file's. The rules of this file hold for it.

### The account chart (D109)

Since the performance pages this is the chart of an External account that has a stored day. A Custodial account has the chart of a performance read.

On the tab Overview of `/accounts/:id` (PS11), under the section title of D109 ("Value over the 90 days to <valuedThrough>", with its sentence above the card).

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

A report draws its charts on the server, inside its generator, with QuestPDF (reports §9.3). This section says what such a chart keeps of the rules above and where it must differ. It sets no measure (point 13). The widths and heights, the line weights and the text sizes in points, the room for the end labels, and the place of the builder and what it is given are set by the spec of the first report that draws a chart, where they were looked at on a page: [performance-report.md](../features/performance-report.md) R29–R36. A later report uses those measures. No code was written for it in this cut.

- **One builder.** One class, `ReportChart` (`src/Application/Reports/Charts`), draws every chart of every report and returns an SVG document as a string. The generator places it with QuestPDF's `Svg`. The builder reads no clock, no store and no font file. A generator draws no chart of its own.
- **SVG, not a picture.** A chart is a vector in the PDF: it stays sharp when printed or zoomed, and it is smaller than a picture of it (point 10).
- **One set of colours.** The light values of "Colours", and `#FFFFFF` for the ground. A PDF has no dark set.
- **Same ticks.** The rules of "Ticks" hold, with the same worked cases as a unit test of the builder, so that the portal and the PDF label one series alike. The builder's tick functions take the width of a character and the least gap between two labels as arguments; called with the 7 and the 8 of this file they give the worked cases, and a report calls them with its own measures in points (performance-report R30). A reference line counts for the lowest and the highest value of the axis with the series (performance-report R32).
- **Same marks.** The line, the dashed line and the hollow marker of an incomplete day, the reference line and the bar are as "Marks" has them, at the weights of the report's spec.
- **End labels in place of reading a day.** A PDF has no pointer. So a series has an end label at the right of the plot, beside its last value: the value, and under it the name of the series, the same name the legend would give it. An amount of money is written in full, as the tables of the report write it, and not in the format of the axis, which would round it; a return has a sign and two decimals (performance-report R36). A chart of one series has the value only: its title names the series. When two end labels would overlap, they are moved apart, up and down, each as little as is needed and in the order of their values. Neither is left out: the last values are the figures that a reader of a page cannot get from the chart in another way, and a value that ends near its reference line is the common case.
- **Legend.** Under the plot, for what no end label names: the hollow marker when a day is incomplete, and a series that has no end label. A series named by its end label is not named again.
- **Bars.** The value written at the end of a bar stays inside the plot. When it would cross the labels of the time axis or the top of the plot, the value axis takes one more step on that side. A value stands on a box of the ground colour, drawn over the grid lines and under the text, so that no grid line runs through a figure. The values are written only when every one of them fits its slot (performance-report R34).
- **Pie.** Clockwise from the top, one slice per part above 0, in the order of the table, with a gap of 1 point in the ground colour between two slices. The slices take `chart-1` and `chart-ref` in turn, and the last of an odd number of three or more `chart-3`, so that no two neighbours share a fill. A slice is told from another by its label and not by its colour: outside it, on a short line, its name and its percentage with two decimals. One part alone is a full circle in `chart-1` ([fund-update.md](../features/fund-update.md) R39; accepted 2026-12-29, landed 2026-12-29).
- **Risk scale.** Seven boxes in a row, numbered 1 to 7. The box of the category is filled with the text colour and its number is in the ground colour; the others have a border and no fill. No colour tells one category from another ([fund-update.md](../features/fund-update.md) R39; accepted 2026-12-29, landed 2026-12-29).
- **Figures.** Every figure of a chart is in a table of the report. Each report's spec says where.

Which charts a report draws is its spec's choice. The performance report draws the three that the first mockup of 2026-12-05 drew as an example of this look (performance-report R32–R34): the value with the opening value plus the net contributions as a reference line; the cumulative time-weighted return, with 0 included; and the return of each month as bars.

---

## Worked example

An account in NZD, valued through 2026-12-03. Its chart shows the 90 days from 2026-09-05, in a plot 1,000 px wide. The lowest value of a complete day is 462,127.52 NZD on 2026-09-24, the highest 528,935.85 NZD on 2026-11-27. The value of 2026-09-05 is 479,508.14 NZD and that of 2026-12-03 527,208.46 NZD; both days are complete. Three days are incomplete: 2026-10-23 and 2026-10-24, with stored totals of 521,480.11 and 519,950.37 NZD, and 2026-11-21, with 371,902.10 NZD, when a large holding had no price.

| Part | Shows |
| --- | --- |
| Key figure | "Value on 2026-12-03", "527,208.46 NZD" |
| Change line | "▲ +47,700.32 NZD since 2026-09-05" |
| Value axis | 460K, 480K, 500K, 520K, 540K, with a grid line at each and the axis line at 460K. 2026-11-21 is not counted |
| Time axis | "1 Oct 2026", "1 Nov", "1 Dec". The span is 89 days, so a tick is on the 1st of each month; the first carries the year |
| Marks | The line, dashed from 2026-10-22 to 2026-10-25 and from 2026-11-20 to 2026-11-22, and cut at 460K between those two days. Hollow markers on 2026-10-23 and 2026-10-24 at their totals, and one for 2026-11-21 on the axis line. A filled marker on 2026-12-03 |
| Legend | A dashed line with the hollow marker and "Some holdings were not valued on this day" |
| Pointer on 2026-10-27 | The guide line and the marker on that day; the tooltip "515,284.29 NZD", "2026-10-27", "▲ +35,776.15 NZD since 2026-09-05", against the bottom of the plot, to the right of the guide line: the marker is in the upper half |
| Pointer on 2026-11-21 | The guide line, and the hollow marker on the axis line; the tooltip "371,902.10 NZD", "2026-11-21", the hollow marker and "Some holdings were not valued on this day.", with no change, against the top of the plot and to the left of the guide line: it would cross the right edge of the plot |
| Focus, then Left twice | The `aria-valuetext` of the slider is "2026-12-01: 525,305.33 NZD" |
| The same chart on a day when 2026-12-03 is incomplete | The key figure as stored; under it "No change shown: 2026-12-03 is incomplete."; a hollow marker on the last day, and the line dashed to it |

---

## Acceptance (CH)

| ID | Behaviour |
| --- | --- |
| CH1 | The SVG of a chart is drawn at the measured width of its card's content, one unit to one pixel, 240 px high (200 px below 768 px), and at 640 px wide when no width is known. Its text is 12 px at every width. |
| CH2 | The value axis follows "The value axis": the ticks and labels of each worked case, from the lowest to the highest value widened to whole steps, not from 0 for a chart of money above 0. The lowest and the highest value are those of the complete days when the chart has two or more. A span of less than a fiftieth of the value is widened to it. A label is in millions or thousands only when the step needs two decimals or fewer in that unit. One tick, 0, when every value is 0. |
| CH3 | Each tick of the value axis has a grid line in `border` across the plot; the lowest tick has the axis line in `chart-axis`. |
| CH4 | The time axis follows "The time axis" and gives the labels of each worked case: each Monday for a span of 45 days or fewer, the 1st of each month up to 200 days, the first day of each quarter above that; labels "1 Oct", with the year on the first tick drawn and on 1 January; no tick whose label would cross an edge; every second tick dropped while two labels are less than 8 px apart; the first and the last day as the ticks when fewer than two are left. A day is placed by its date. |
| CH5 | The line is 2 px in `chart-1`, with no area under it. A complete day has no marker. The last day has a filled marker, or a hollow one when it is incomplete. One day only is a marker and no line. |
| CH6 | With the pointer over the plot the nearest day is chosen: the guide line and the marker are drawn on it and the tooltip shows its value, its date, the change since the first day and, on an incomplete day, the reason in place of the change. The tooltip shows no change when the first day is incomplete. It is at most 260 px wide, its lines wrap, and it stays inside the area of the marks. Leaving the plot or Escape hides them. A tap does what the pointer does, a drag along the plot moves the chosen day, and the plot has `touch-action: pan-y`. |
| CH7 | The plot is one tab stop with `role="slider"` and the name of the chart. Focus chooses the last day; Left, Right, Home and End move the chosen day; Escape hides the guide line and the tooltip. `aria-valuetext` is the text of the chosen day, "<date>: <value>" and ". <reason>" on an incomplete day, and `aria-valuenow` its place in the series. There is no region with `role="status"`. The SVG is hidden from a screen reader, and no mark of it is focusable. |
| CH8 | The account chart has the key figure "Value on <last date>" with the value of the last day, written by `formatMoney`, and the change line under it. Since the performance pages this is the chart of an External account; the chart of a Custodial account has the key figure and no change line (performance pages RT3). |
| CH9 | The change line is the last value less the first, written by `formatMoney` with its sign, then "since <first date>", after "▲" above 0 or "▼" below it, the triangle hidden from a screen reader. A change of 0 reads "No change since <first date>". When the first or the last day is incomplete it has no amount and reads "No change shown: <date> is incomplete.", or "<first date> and <last date> are incomplete." when both are. A chart of one day has no change line. It has no percentage and no status colour. The Dashboard chart has the change line and no key figure. |
| CH10 | `index.css` gives `--chart-axis` the values of "Colours" in `:root` and in `.dark`, and names it in `@theme`. `--chart-1` to `--chart-5` are unchanged. No file of "No colour in feature code" names a colour for a chart. |
| CH11 | A chart is in a card, under its section title. The sentences of D107 and D109 above it, and "Not valued yet. …", "No funds under management in this period." and "Loading…" in its place, are as today. |
| CH12 | A chart with an incomplete day shows a legend with a dashed line, the hollow marker and the words of its row; a chart with none shows no legend. |
| CH13 | "Show figures" is an outline button with `aria-expanded`. Pressed, it shows the figures table, as today, and reads "Hide figures". On the account chart each date of the table is a link to "Value on a day" (VD14). |
| CH14 | The range choice of the Dashboard chart, its calls, its first day with an account, and the reasons of an incomplete day are as D107 has them. The calls of the account chart are as D109 has them. No route, call or BFF prefix changes. |
| CH15 | A stretch of the line that starts or ends on an incomplete day is dashed. An incomplete day has a hollow marker of radius 4 px; in a run of three or more incomplete days only the first and the last have one. The line is cut at the lowest and at the highest tick, and the marker of an incomplete day whose value is outside them is on that edge of the plot. |

---

## Tests

The portal tests of `src/AdviserPortal` will be the executable form of these rules:

| Rows | Where |
| --- | --- |
| CH2, CH4 | `src/shared/chart/ticks.test.ts` (new): the worked cases of "The value axis" and of "The time axis" |
| CH1, CH3, CH5–CH7, CH12, CH13, CH15 | `src/shared/components/ValueChart.test.tsx` (new): the width, the grid, the markers by day, one day, the dashed stretches and the runs of incomplete days, a marker on the edge, the pointer and the keyboard, the slider and its text, the legend, the button |
| CH8, CH9, CH11, CH13 | "AccountDetailPage" tests of D109, with the worked example as the fixture, and its last row for an incomplete last day |
| CH9, CH11, CH14 | "DashboardPage" tests of D107. The test that found each day as a `button` named by its text now reads each day through the slider (`dayTexts`: focus, Home, then Right) from its `aria-valuetext`. The text it asserts did not change |
| CH10 | `src/theme.test.ts` reads the values of the token, and still finds `--chart-3` to `--chart-5` as they were; `src/noColour.test.ts` as it is |

The worked cases of "Ticks" are also the unit test of the builder's tick rules, `ReportChartTicks`, called with a character width of 7 and a gap of 8 (performance-report R30, §10).

Not asserted by a test: the measured width, the place and the width of the tooltip and a colour value as it is seen. The test environment has no layout. The two charts are looked at in a browser before the cut lands, at a wide, a middle and a narrow window, in both themes, with a series of 30 days, 90 days and 1 year, of three days and of one day only; with an incomplete day first, last and in the middle, one far below the other days, and every day incomplete; and with a value that does not move; and with the pointer on a day near each edge of the plot at the narrow window, with the longest reason of D107. The axis line is looked at beside a grid line in both themes ("Colours").

### Landed

Landed on 2026-12-05 in six behaviours, each a red and a green commit, as this file suggested: the ticks (CH2, CH4); the token `--chart-axis` (CH10); the plot (CH1, CH3, CH5, CH15); reading a day (CH6, CH7); the header, the footer and the card, with the account chart (CH8, CH9, CH11–CH13); the Dashboard chart (CH9, CH14). Three faults found in a browser were each fixed after a failing test ("Found while building").

Where the code is: the tick rules in `src/shared/chart/ticks.ts`, the place of each part of the plot in `src/shared/chart/plot.ts`, the change in `src/shared/chart/change.ts`, the chart in `src/shared/components/ValueChart.tsx`. The page tests read the days of a chart through the slider with `dayTexts` and `markerKind` of `src/test/chart.ts`.

The two charts were looked at in a browser at 1,440, 900 and 390 px in both themes, with the calls answered from fixtures and not by the backend: the worked example with the pointer on 2026-10-27 and 2026-11-21, the Dashboard chart of 30 days and of a year, a last day, a first day and every day incomplete, a value that does not move, three days and one day, the pointer near each edge at 390 px with the longest reason of D107, and the focus ring. The axis line was told apart from a grid line in both themes.

---

## The mockups

Both mockups of 2026-12-05 were pages of plain HTML with the portal's tokens and a series of fixtures, not the portal.

**The second mockup** was drawn from this file after its review, with the tick rules written as functions; they gave every worked case of "Ticks". It drew the worked example in both sets at a wide and a middle window, the Dashboard chart at a middle window, both charts at a window 390 px wide, the edge cases of "Tests" (an incomplete first day, last day and run of five, every day incomplete, a value that does not move, three days, one day, a year) and a report page. It agreed with this file, apart from three points written in since:

- At the middle window a tooltip on the left of the guide line covered the labels of the value axis, and at 390 px it fitted on neither side and crossed the edge of the card. A reason of D107 that names three causes was one line some 550 px long. The tooltip now stays inside the area of the marks, is at most 260 px wide, and its lines wrap (point 18).
- The worked example gave the change in the tooltip without its triangle, while the rule says "as the change line writes it". It has the triangle now (point 19).
- On the chart of a year, a run of six incomplete days is some 8 px wide, and its two markers nearly touch. That is left as it is: the two markers still show where the run starts and ends, and the dashed line between them is the run.

**The first mockup** was drawn before the review. Its pictures show the left column below.

| First mockup | This file |
| --- | --- |
| The change line with a percentage, "(+9.95%)", and "over 90 days" | No percentage: the change holds deposits and withdrawals and is not a return (point 4). "since <first date>" |
| The first tick of the time axis without the year | The first tick carries the year |
| The legend of the hollow marker always shown | Only when the chart has an incomplete day |
| The chart of the Dashboard not drawn | The change line only, no key figure (point 5) |
| The incomplete days on a solid line, with totals made up to sit on it | A stored total that leaves parts out, a dashed stretch, the axis fitted to the complete days and a marker on the edge when the total is outside it (point 12) |
| The tooltip beside the guide line at the height of the marker, over the days that follow | In the half of the plot the marker is not in (point 15) |
| The axis line in `#C9CED5` and `#3A465A`, not told from a grid line | `#A9B1BC` and `#4A5870` ("Colours") |
| A report page with returns of 4.49% and 4.09% | The figures were made up for the look. The performance report's spec sets its figures |
| The report's reference line named "Contributed" at its end and "Opening value plus net contributions" in the legend | One name in both places |
| The report's legend naming the two series that have end labels | The legend names only what no end label names |
| The report's chart of half the width with no end label | The value of the last day as its end label |
| The value of a bar below 0 close to the labels of the time axis | The axis takes one more step when the value would cross them |

---

## Found while building

Looked at in a browser on 2026-12-05, before the cut landed. Each was fixed after a failing test, and the rules above say it now.

1. **The labels of the value axis were cut at the left edge.** Inter at 12 px draws a digit wider than 7 px, so an axis reckoned from the count of characters was too narrow, and "540K" lost part of its first digit. The axis is now as wide as its longest label as drawn ("The parts of a chart").
2. **The change in the tooltip broke inside its date** ("2026-11-" and "04" on two lines) at 390 px. The amount and the date are each kept whole ("Reading a day").
3. **At 900 px beside the nav the page scrolled sideways.** The SVG of 640 px, drawn before the width was measured, set the least width of the page, and the chart was then measured at 640 px and never narrower. The SVG is now out of the flow ("The parts of a chart").
4. A tap on the plot focuses it after the pointer goes down. Focus from the keyboard chooses the last day; focus that follows a tap keeps the day tapped. A test of CH6 holds it.

---

## Points confirmed

Confirmed by the owner on 2026-12-05. Points 1 to 8, 10 and 11 are as they were recommended. Point 9 is its alternative. Points 12 to 17 came from the review of the file on that day and are confirmed as recommended. Points 18 and 19 came from the second mockup the same day and are confirmed as recommended. The alternative of each is kept so that it is not proposed again.

1. **The value axis is fitted to the data, and has no area under the line.** An account that moves by 10% must look as if it moved; an axis from 0 shows a flat line at the top (F1). An area on such an axis would show a size that is not there, so there is none. A return chart and a bar chart include 0, where 0 means something. Alternative: an axis from 0 with an area, which shows the size of the account and hides its movement.
2. **The time axis has short dates, "1 Oct", with the year on the first tick.** An ISO date is 10 characters, and only two fit at a narrow window; the ticks are only for finding a place, and the exact date is in the tooltip and the table. Alternative: ISO dates, at the first and last day only, as today.
3. **The Dashboard chart changes in the same cut; the Customer Portal does not.** Both portal charts are one component, and two looks of it would mean two components. The Customer Portal's look was accepted on 2026-12-05 with the chart "keeping its form"; its owner decides. Alternative: the account chart only, with a second component.
4. **The header shows the change as an amount, not a percentage.** The value of an account moves with deposits, withdrawals and transfers as well as with the market. A percentage of it reads as a return, and the performance report will show a time-weighted return that differs from it. Alternative: the amount and the percentage, as the first mockup drew.
5. **The Dashboard chart has no key figure.** The net worth card beside it shows funds under management of now at today's rates; the chart's last day is the last final day at that day's rate. Two different figures of one thing side by side ask which is right, and the roadmap decided that the card repeats no figure of the chart (Q11). Alternative: "Funds under management on <date>" as a key figure on the chart too.
6. **A day is read through the whole plot, with one tab stop and the arrow keys.** A mark 6 px wide is hard to hit, and 90 tab stops are 90 key presses to leave the chart. The text a screen reader hears stays the text of today (point 14). Alternative: keep a focusable marker per day, drawn only on focus.
7. **The chart is in a card, and "Show figures" is a button.** Every other part of the Overview tab is in a card, and the disclosure triangle is the one control of its kind in the portal. Alternative: the chart on the page ground, as today.
8. **The SVG is drawn at its measured width.** It is the only way for the text to be 12 px at every width (F4). Alternative: a fixed `viewBox` with text sizes set per breakpoint.
9. **One token in this cut, `--chart-axis`; the values of `--chart-3` and `--chart-ref` are set here and added to `index.css` by the first portal chart that draws them.** The portal draws neither yet, and a token that nothing uses is a value the theme test pins for no reader. The report builder is C# and cannot read `index.css`: for it the table of "Colours" is the truth either way. The axis needs a line a step stronger than `border`. Not taken: all three tokens in `index.css` in this cut, which the first text of this file recommended; and `--chart-2` for a second series, which has too little contrast for a line.
10. **A report draws its chart as SVG with one builder in the generator; there is no chart service and no picture.** QuestPDF places an SVG as a vector, sharp when printed and small; a builder in `Application` adds no host, no call and no way for a report job to fail. A service that returns a PNG would lose, in the portal, the hover, the keyboard, the dark set and the sharpness on a fine screen, and in the PDF, the sharpness when printed. The worked cases keep the TypeScript and the C# in step. A PNG can be made from the SVG later, if a report is ever sent where SVG is not read. Alternative: one chart service that returns a picture to both.
11. **The acceptance ids are `CH`, in this file; D107 and D109 point here.** As the other cuts of the roadmap. Alternative: new `D` rows in the Dashboard contract.
12. **An incomplete day is drawn as a figure that is not whole: a dashed line through it, the axis fitted to the complete days, and no change from it or to it.** Its total leaves out what was not valued (valuation-history R7), so it draws a fall that did not happen, stretches a fitted axis until the real movement is flat again (F1), and makes the change line and the key figure wrong when it is the first or the last day. Alternatives: the first mockup's way, a solid line through the stored total with the axis fitted to every day; and a line that joins the complete days only, which hides how the valued holdings moved over a long run and leaves the Development seed, where every day is incomplete, with no line at all.
13. **The report section sets rules and no measures.** No report draws a chart in this cut. Measures in points, the room for the end labels and the folder of the builder would become a build contract for code that is not written, on the strength of one mockup page, and the first mockup already differed from them. They belong to the spec of the performance report. The rules stay here, so that the two looks agree: one builder, SVG, the light set, the same ticks and marks, end labels that are moved apart and never dropped, and a legend that repeats no end label. Alternative: the measures here, as the first text of this file had them.
14. **To a screen reader the plot is a slider.** It is the role that receives the arrow keys in a screen reader's browse mode, it says its text when the value changes, and it needs no live region. Alternatives: a focusable element around an SVG with `role="img"` and a region with `role="status"`, as the first text had it, whose arrow keys a screen reader does not pass on and whose region speaks on every move of the pointer; and `role="application"`, which takes every key from the reader and says nothing of its own.
15. **The tooltip stays, in the half of the plot away from the chosen marker.** The owner agreed a tooltip from the first mockup, and it is where a reader of a chart looks for the figure. At the height of the marker it covered some 20 days of the line beside the day being read. Alternatives: the first mockup's place; and no tooltip, with the key figure of the header showing the chosen day, which covers nothing but changes the header under the reader and has no place on the Dashboard chart, which has no key figure (point 5).
16. **The value axis spans at least a fiftieth of the value.** With no least span, 10 NZD of interest on 500,000 NZD fills the plot and the labels read "500.0025K", while a value that does not move at all got an axis of a tenth of the value: two charts of nearly the same account that look nothing alike. One rule now covers both. Alternatives: no least span; and a tenth for every chart, which would flatten a real movement of 1%.
17. **The time axis drops ticks that do not fit, and never has fewer than two for a chart of two days or more.** A chart of three days with no Monday had no tick, a span of 46 days had one, and six Mondays at a narrow window ran into each other. Alternative: the table of spans alone, with the edge rule.
18. **The tooltip stays inside the area of the marks, at most 260 px wide, with its lines wrapped.** In the second mockup a tooltip that fitted on neither side of the guide line crossed the edge of the card at 390 px, and on the left it covered the labels of the value axis; a reason of D107 made it some 550 px wide. Kept to the area of the marks and in the half away from the marker, it may cover the guide line but never the marker. Alternatives: the tooltip under the plot at a narrow window, which moves the footer each time a day is chosen; and the tooltip with no reason, which leaves an incomplete day unexplained until the table is opened.
19. **The change in the tooltip has its triangle, as the change line.** The rule said "as the change line writes it" and the worked example left the triangle out. One way of writing the change is one function. Alternative: the tooltip without the triangle, with a second way of writing the same change.

---

## Still open

- The charts of the Customer Portal (C45, C47). Its owner may adopt this file in place of "The chart keeps its form" of [customer-portal-look](../customer-portal/customer-portal-look.md).
- Which charts the performance report draws, where its tables of figures go, and the measures of its charts (point 13): closed by [performance-report.md](../features/performance-report.md) (accepted 2026-12-06), R27 and R29–R36.
- `--chart-3`, when a portal chart draws a second series, and `--chart-4` and `--chart-5`, when a chart has a third. "Marks" allows two series and a reference line.
- A refetch of the Dashboard chart on a new range shows "Loading…" in place of the chart. Keeping the last chart at half strength until the new one comes is not set here.
- The deposits, withdrawals and transfers of the period on the account chart: closed by [adviser-portal-performance.md](adviser-portal-performance.md) (accepted 2026-12-06). The chart of a Custodial account is drawn from `GET /accounts/{id}/performance`, with a flow mark on each such day and the contributed value as a reference line.

---

## Changes to other docs

Made when this file was accepted (2026-12-05). Each doc is changed in place.

| Doc | Change |
| --- | --- |
| [adviser-portal-dashboard.md](adviser-portal-dashboard.md) | "Valuation history": the charts are drawn as [adviser-portal-chart-look](adviser-portal-chart-look.md) sets; "Hovering or focusing a point" becomes reading a day by the pointer or the arrow keys, and an incomplete day is a hollow marker on a dashed line. D107: the change line, no key figure (CH9, CH14). D109: the key figure and the change line (CH8, CH9). History row |
| [adviser-portal-visual-language.md](adviser-portal-visual-language.md) | "Tokens": `--chart-axis` with its values; the use of `--primary` and `--chart-1` names this file. VL1: `--chart-3` to `--chart-5` are as before, as it says today. "Still open": the values of `--chart-3` and `--chart-ref` are chosen in this file and are added by the first chart that draws them. History row |
| [valuation-history.md](../features/valuation-history.md) | §9: the Adviser Portal draws its charts as this file sets, with the line dashed through an incomplete day and a day read by the pointer or the arrow keys; the Customer Portal as before. D107 and D109 as above |
| [reports.md](../features/reports.md) | §9.3: a report that draws a chart uses one builder, `ReportChart`, and the rules of this file; its own spec sets the measures |
| [README.md](README.md) | The row of this file: accepted, then landed |
| [adviser-portal-interface-roadmap.md](../roadmaps/adviser-portal-interface-roadmap.md) | UI12 and §8 step 12: accepted, then landed |
| [docs/README.md](../README.md) | The roadmap row: UI12 accepted |
| [glossary.md](../glossary.md) | "Chart look": the contract is accepted |
| [customer-portal-look.md](../customer-portal/customer-portal-look.md) | None |

---

## History

What changed in this file after it was accepted. The text of each change is in git (`git log -p -- docs/adviser-portal/adviser-portal-chart-look.md`).

| Date | With | Change here |
| --- | --- | --- |
| 2026-12-05 | [account-performance.md](../features/account-performance.md) | "Still open": the flows of a period are sent by `GET /accounts/{id}/performance`; marking them on the chart is performance roadmap PF4 |
| 2026-12-06 | [performance-report.md](../features/performance-report.md) | Intro and "Charts in a report PDF": the performance report is the first report that draws a chart, and its spec sets the measures, the builder's place and its three charts; the tick functions take the character width and the gap; a reference line counts for the value axis; an end label of money writes the amount in full; the value of a bar stands on a box of the ground colour and is written only when all fit. "Tests": the worked cases are the test of `ReportChartTicks`. "Still open": the row of the performance report is closed |
| 2026-12-06 | [adviser-portal-performance.md](adviser-portal-performance.md) | "Out": the pages that show a return, and the flows marked on a chart. "The parts of a chart": the time axis with a flow row. "Marks": the flow mark. "The header": a fourth header, key figure only. "Reading a day": the lines of a chart of a performance read. "The footer": the legend of a flow mark and of a dashed stretch of a return. "Colours": `--chart-ref` is added. "The two charts of the portal": the chart of a performance read; the account chart is that of an External account. CH8. "Still open": the flows on the account chart are closed |
| 2026-12-29 | [fund-update.md](../features/fund-update.md) | "Charts in a report PDF": the rules of a pie and of a risk scale, which the portal does not draw. Accepted 2026-12-29, landed 2026-12-29 |
