import {
  type KeyboardEvent,
  type ReactNode,
  type PointerEvent,
  type RefObject,
  useEffect,
  useId,
  useLayoutEffect,
  useRef,
  useState,
} from "react";
import { ChevronDownIcon } from "lucide-react";
import { Link } from "react-router";
import { KeyFigure, KeyFigureNote } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { useIsMobile } from "@/hooks/use-mobile";
import { type ChangeParts, changeParts } from "@/shared/chart/change";
import { defaultPlotWidth, layoutPlot, type Plot } from "@/shared/chart/plot";
import { formatMoney } from "@/shared/format/money";
import { formatReturn } from "@/shared/format/percent";

/** One day of a chart: its total and, for an incomplete day, the reason. */
export type ChartPoint = {
  date: string;
  value: number;
  incomplete?: string | null;
  /** adviser-portal-performance RT4: the value of the reference line on the day; drawn when every day has one. */
  reference?: number | null;
  /** adviser-portal-performance RT8: the lines of the tooltip after the value, the date and the reference line. */
  lines?: string[];
  /** The text of the day for a screen reader, in place of "<date>: <value>" and the reason. */
  valueText?: string;
  /** adviser-portal-performance RT7: on a chart of a return, the stretch to this day crosses days with no return. */
  bridgedBefore?: boolean;
  /** adviser-portal-performance RT5: a flow mark of money in, of money out, or both, on the day. */
  flows?: { in: boolean; out: boolean };
};

/** adviser-portal-chart-look "The header": a key figure only, with a note under it and an item at its right. */
export type KeyFigureHeader = { label: string; value: string; note?: string; action?: ReactNode };

/**
 * A line of daily totals as plain SVG, in the chart look (adviser-portal-chart-look): a card with its header, a plot
 * read one day at a time through a slider, a legend of an incomplete day, and every figure in a table under it.
 */
export function ValueChart({
  title,
  currency,
  decimalPlaces,
  points,
  header,
  legend = "Incomplete day",
  kind = "money",
  reference,
  series = "Value",
  dateHref,
  figures,
}: {
  title: string;
  currency: string;
  decimalPlaces?: number;
  points: ChartPoint[];
  /** The key figure and the change line (D109), or the change line only (D107). */
  header?: "keyFigure" | "change" | KeyFigureHeader;
  /** A chart of money, or of a return in percent whose axis includes 0 (adviser-portal-performance RT7). */
  kind?: "money" | "return";
  /** The name of the reference line (RT4), in the legend and in the tooltip. */
  reference?: string;
  /** The name of the series in the legend, beside a reference line. */
  series?: string;
  /** The words of the legend of an incomplete day. */
  legend?: string;
  /** adviser-portal-valuation-of-a-day VD14: the dates of the figures table as links, on the account chart. */
  dateHref?: (date: string) => string;
  /** A figures table of the caller's in place of Date, Total and Note (adviser-portal-performance RT9). */
  figures?: ReactNode;
}) {
  const money = (value: number) => formatMoney(value, currency, decimalPlaces);
  const format = (value: number) => (kind === "return" ? formatReturn(value) : money(value));
  const label = (point: ChartPoint) =>
    point.valueText ?? `${point.date}: ${format(point.value)}${point.incomplete ? `. ${point.incomplete}` : ""}`;
  // A key figure only has no change line, above the plot or in the tooltip (adviser-portal-performance RT3).
  const keyFigureOnly = typeof header === "object";
  const plotRef = useRef<HTMLDivElement>(null);
  const tooltipRef = useRef<HTMLDivElement>(null);
  const [choice, setChoice] = useState<number | null>(null);
  const [shown, setShown] = useState(false);
  const [open, setOpen] = useState(false);
  // Focus that follows a pointer going down keeps the day it chose; focus from the keyboard chooses the last day.
  const pointing = useRef(false);
  const last = points.length - 1;
  const chosen = Math.min(choice ?? last, last);
  const width = useMeasuredWidth(plotRef);
  const height = useIsMobile() ? 200 : 240;
  const clipId = useId();
  const svgRef = useRef<SVGSVGElement>(null);
  const labelWidth = useLabelWidth(svgRef);
  const plot = layoutPlot(
    points.map((point) => ({
      date: point.date,
      value: point.value,
      incomplete: Boolean(point.incomplete),
      reference: point.reference,
      flows: point.flows,
      bridgedBefore: point.bridgedBefore,
    })),
    width,
    height,
    labelWidth,
    kind,
  );

  const day = points[chosen];
  const first = points[0];

  function choose(index: number) {
    setChoice(Math.max(0, Math.min(last, index)));
    setShown(true);
  }

  function nearest(event: PointerEvent<HTMLDivElement>) {
    const offset = event.clientX - event.currentTarget.getBoundingClientRect().left;
    let best = 0;
    points.forEach((point, index) => {
      if (Math.abs(plot.x(point.date) - offset) < Math.abs(plot.x(points[best].date) - offset)) {
        best = index;
      }
    });
    return best;
  }

  function onKeyDown(event: KeyboardEvent<HTMLDivElement>) {
    if (event.key === "Escape") {
      setShown(false);
      return;
    }
    const moves: Record<string, number> = { ArrowLeft: chosen - 1, ArrowRight: chosen + 1, Home: 0, End: last };
    if (event.key in moves) {
      event.preventDefault();
      choose(moves[event.key]);
    }
  }

  // A tap outside the plot hides the chosen day (CH6).
  useEffect(() => {
    if (!shown) {
      return;
    }
    const hide = (event: globalThis.PointerEvent) => {
      if (!plotRef.current?.contains(event.target as Node)) {
        setShown(false);
      }
    };
    document.addEventListener("pointerdown", hide);
    return () => document.removeEventListener("pointerdown", hide);
  }, [shown]);

  useLayoutEffect(() => {
    if (shown && tooltipRef.current) {
      placeTooltip(tooltipRef.current, plot, plot.x(day.date), plot.y(day.value));
    }
  });

  return (
    <Card>
      {keyFigureOnly ? (
        <CardContent className="flex flex-wrap items-start justify-between gap-3">
          <KeyFigure label={header.label} value={header.value}>
            {header.note ? <KeyFigureNote>{header.note}</KeyFigureNote> : null}
          </KeyFigure>
          {header.action}
        </CardContent>
      ) : header === "keyFigure" ? (
        <CardContent>
          <KeyFigure
            label={`Value on ${points[last].date}`}
            value={formatMoney(points[last].value, currency, decimalPlaces)}
          >
            <ChangeLine points={points} currency={currency} decimalPlaces={decimalPlaces} />
          </KeyFigure>
        </CardContent>
      ) : header === "change" && points.length > 1 ? (
        <CardContent>
          <ChangeLine points={points} currency={currency} decimalPlaces={decimalPlaces} />
        </CardContent>
      ) : null}
      <CardContent>
        <div
          ref={plotRef}
          role="slider"
          tabIndex={0}
          aria-label={title}
          aria-valuemin={0}
          aria-valuemax={last}
          aria-valuenow={chosen}
          aria-valuetext={label(day)}
          // The SVG is out of the flow, so that its drawn width never sets the least width of the page.
          style={{ height }}
          className="relative w-full touch-pan-y rounded-sm outline-none focus-visible:ring-2 focus-visible:ring-ring/50"
          onFocus={() => {
            if (!pointing.current) {
              choose(last);
            }
            pointing.current = false;
          }}
          onBlur={() => setShown(false)}
          onKeyDown={onKeyDown}
          onPointerDown={(event) => {
            pointing.current = true;
            choose(nearest(event));
          }}
          onPointerUp={() => {
            pointing.current = false;
          }}
          onPointerMove={(event) => choose(nearest(event))}
          onPointerLeave={(event) => {
            if (event.pointerType === "mouse") {
              setShown(false);
            }
          }}
        >
          <svg
            ref={svgRef}
            aria-hidden="true"
            width={width}
            height={height}
            viewBox={`0 0 ${width} ${height}`}
            className="absolute inset-0"
          >
            <g data-slot="plot-text" fontSize={12} className="fill-muted-foreground tabular-nums">
              {plot.valueLabels.map((tick) => (
                <text key={tick.label} data-slot="value-label" x={plot.left - 8} y={tick.y + 4} textAnchor="end">
                  {tick.label}
                </text>
              ))}
              {plot.timeTicks.map((tick) => (
                <text key={tick.date} data-slot="time-label" x={tick.x} y={height - 6} textAnchor={tick.anchor}>
                  {tick.label}
                </text>
              ))}
            </g>
            {plot.gridLines.map((y) => (
              <line
                key={y}
                data-slot="grid-line"
                x1={plot.left}
                x2={plot.right}
                y1={y}
                y2={y}
                className="stroke-border"
                shapeRendering="crispEdges"
              />
            ))}
            {plot.axisLines.map((y) => (
              <line
                key={y}
                data-slot="axis-line"
                x1={plot.left}
                x2={plot.right}
                y1={y}
                y2={y}
                className="stroke-chart-axis"
                shapeRendering="crispEdges"
              />
            ))}
            {plot.timeTicks.map((tick) => (
              <line
                key={tick.date}
                data-slot="time-mark"
                x1={tick.x}
                x2={tick.x}
                y1={plot.bottom}
                y2={plot.bottom + 4}
                className="stroke-chart-axis"
                shapeRendering="crispEdges"
              />
            ))}
            {plot.flowMarks.map((mark) => (
              <polygon
                key={`${mark.date}-${mark.direction}`}
                data-slot="flow-mark"
                data-date={mark.date}
                data-direction={mark.direction}
                points={mark.points}
                className="fill-chart-ref"
              />
            ))}
            <clipPath id={clipId}>
              <rect x={0} y={plot.top} width={width} height={plot.bottom - plot.top} />
            </clipPath>
            <g clipPath={`url(#${clipId})`}>
              {plot.stretches.map((stretch) => (
                <path
                  key={stretch.from}
                  data-slot="stretch"
                  data-from={stretch.from}
                  data-to={stretch.to}
                  data-dashed={stretch.dashed ? "true" : "false"}
                  d={stretch.path}
                  fill="none"
                  className="stroke-chart-1"
                  strokeWidth={2}
                  strokeLinejoin="round"
                  strokeLinecap={stretch.dashed ? "butt" : "round"}
                  strokeDasharray={stretch.dashed ? "4 3" : undefined}
                />
              ))}
              {plot.reference ? (
                <path
                  data-slot="reference"
                  d={plot.reference}
                  fill="none"
                  className="stroke-chart-ref"
                  strokeWidth={1.5}
                  strokeLinejoin="round"
                />
              ) : null}
            </g>
            {plot.markers.map((marker) => (
              <circle
                key={marker.date}
                data-slot="marker"
                data-date={marker.date}
                data-kind={marker.kind}
                cx={marker.cx}
                cy={marker.cy}
                r={4}
                strokeWidth={2}
                className={marker.kind === "incomplete" ? "fill-card stroke-chart-1" : "fill-chart-1 stroke-card"}
              />
            ))}
            {shown ? (
              <>
                <line
                  data-slot="guide"
                  x1={plot.x(day.date)}
                  x2={plot.x(day.date)}
                  y1={plot.top}
                  y2={plot.bottom}
                  className="stroke-muted-foreground"
                  strokeOpacity={0.5}
                  shapeRendering="crispEdges"
                />
                <circle
                  data-slot="chosen"
                  data-kind={day.incomplete ? "incomplete" : "complete"}
                  cx={plot.x(day.date)}
                  cy={plot.y(day.value)}
                  r={5}
                  strokeWidth={2}
                  className={day.incomplete ? "fill-card stroke-chart-1" : "fill-chart-1 stroke-card"}
                />
              </>
            ) : null}
          </svg>
          {shown ? (
            <div
              ref={tooltipRef}
              data-slot="tooltip"
              aria-hidden="true"
              className="pointer-events-none absolute top-0 left-0 z-10 max-w-[260px] rounded-[6px] border border-border bg-popover px-2.5 py-2 text-popover-foreground shadow-md"
            >
              <div className="text-sm font-semibold tabular-nums">{format(day.value)}</div>
              <div className="text-xs text-muted-foreground">{day.date}</div>
              {plot.reference && reference && day.reference !== undefined && day.reference !== null ? (
                <div className="flex items-center gap-1.5 text-xs text-muted-foreground tabular-nums">
                  <LineSwatch className="stroke-chart-ref" />
                  <span>{`${reference} ${money(day.reference)}`}</span>
                </div>
              ) : null}
              {(day.lines ?? []).map((line) => (
                <div key={line} className="text-xs text-muted-foreground tabular-nums">
                  {line}
                </div>
              ))}
              {day.incomplete ? (
                <div className="flex items-start gap-1.5 text-xs text-muted-foreground">
                  <HollowMarker className="mt-[3px] shrink-0" />
                  <span>{day.incomplete}</span>
                </div>
              ) : first.incomplete || keyFigureOnly ? null : (
                <TooltipChange parts={changeParts(day.value, first.value, first.date, currency, decimalPlaces)} />
              )}
            </div>
          ) : null}
        </div>
      </CardContent>
      <CardContent className="flex flex-wrap items-center justify-between gap-3">
        <Legend
          items={[
            ...(plot.reference && reference
              ? [
                  { key: "series", swatch: <LineSwatch className="stroke-chart-1" width={2} />, text: series },
                  { key: "reference", swatch: <LineSwatch className="stroke-chart-ref" />, text: reference },
                ]
              : []),
            ...(["in", "out"] as const)
              .filter((direction) => points.some((point) => point.flows?.[direction]))
              .map((direction) => ({
                key: direction,
                swatch: <FlowSwatch direction={direction} />,
                text: direction === "in" ? "Money in" : "Money out",
              })),
            ...(points.some((point) => point.bridgedBefore)
              ? [
                  {
                    key: "bridged",
                    swatch: (
                      <svg aria-hidden="true" width={22} height={10} className="shrink-0">
                        <line x1={1} x2={21} y1={5} y2={5} strokeWidth={2} strokeDasharray="4 3" className="stroke-chart-1" />
                      </svg>
                    ),
                    text: "Across days that could not be used",
                  },
                ]
              : []),
            ...(points.some((point) => point.incomplete)
              ? [
                  {
                    key: "incomplete",
                    swatch: (
                      <svg aria-hidden="true" width={22} height={10} className="shrink-0">
                        <line x1={1} x2={21} y1={5} y2={5} strokeWidth={2} strokeDasharray="4 3" className="stroke-chart-1" />
                        <circle cx={11} cy={5} r={3.5} strokeWidth={2} className="fill-card stroke-chart-1" />
                      </svg>
                    ),
                    text: legend,
                  },
                ]
              : []),
          ]}
        />
        <Button type="button" variant="outline" size="sm" aria-expanded={open} onClick={() => setOpen(!open)}>
          {open ? "Hide figures" : "Show figures"}
          <ChevronDownIcon data-icon="inline-end" aria-hidden="true" className={open ? "rotate-180" : undefined} />
        </Button>
      </CardContent>
      {open && figures ? <CardContent>{figures}</CardContent> : null}
      {open && !figures ? (
        <CardContent>
          <Table aria-label={title}>
            <TableHeader>
              <TableRow>
                <TableHead>Date</TableHead>
                <TableHead>Total</TableHead>
                <TableHead>Note</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {points.map((point) => (
                <TableRow key={point.date}>
                  <TableCell>
                    {dateHref ? (
                      <Link to={dateHref(point.date)} className="underline underline-offset-4">
                        {point.date}
                      </Link>
                    ) : (
                      point.date
                    )}
                  </TableCell>
                  <TableCell>{formatMoney(point.value, currency, decimalPlaces)}</TableCell>
                  <TableCell>{point.incomplete ?? ""}</TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </CardContent>
      ) : null}
    </Card>
  );
}

/** The width of an element's content as it is laid out, or 640 px when it is not known (CH1). */
function useMeasuredWidth(ref: RefObject<HTMLElement | null>): number {
  const [width, setWidth] = useState<number | null>(null);
  useLayoutEffect(() => {
    const element = ref.current;
    if (!element || typeof ResizeObserver === "undefined") {
      return;
    }
    const observer = new ResizeObserver((entries) => {
      const measured = Math.round(entries[0]?.contentRect.width ?? 0);
      if (measured > 0) {
        setWidth(measured);
      }
    });
    observer.observe(element);
    return () => observer.disconnect();
  }, [ref]);
  return width ?? defaultPlotWidth;
}

/** The legend of a chart (chart look "The footer"): a swatch and words for each item; none when it has no item. */
function Legend({ items }: { items: { key: string; swatch: ReactNode; text: string }[] }) {
  if (items.length === 0) {
    return <span />;
  }
  return (
    <span data-slot="chart-legend" className="flex flex-wrap items-center gap-x-4 gap-y-1 text-xs text-muted-foreground">
      {items.map((item) => (
        <span key={item.key} data-slot="legend-item" className="flex items-center gap-1.5">
          {item.swatch}
          {item.text}
        </span>
      ))}
    </span>
  );
}

/** The triangle of a flow mark, beside its words in the legend. */
function FlowSwatch({ direction }: { direction: "in" | "out" }) {
  return (
    <svg aria-hidden="true" width={10} height={10} className="shrink-0 fill-chart-ref">
      <polygon points={direction === "in" ? "5,2 1,8 9,8" : "5,8 1,2 9,2"} />
    </svg>
  );
}

/** A short line in the colour of a series or of a reference line. */
function LineSwatch({ className, width = 1.5 }: { className: string; width?: number }) {
  return (
    <svg aria-hidden="true" data-slot="swatch" width={16} height={10} className={`shrink-0 ${className}`}>
      <line x1={1} x2={15} y1={5} y2={5} strokeWidth={width} strokeLinecap="round" />
    </svg>
  );
}

/** The hollow marker of an incomplete day, beside its words. */
function HollowMarker({ className }: { className?: string }) {
  return (
    <svg aria-hidden="true" width={10} height={10} className={className}>
      <circle cx={5} cy={5} r={3.5} strokeWidth={2} className="fill-card stroke-chart-1" />
    </svg>
  );
}

/**
 * adviser-portal-chart-look "The place of the tooltip": inside the area of the marks; across, to the right of the
 * guide line, else to its left, else against the side with more room; top to bottom, in the half of the plot that the
 * marker is not in.
 */
function placeTooltip(tooltip: HTMLElement, plot: Plot, x: number, y: number) {
  const width = tooltip.offsetWidth;
  const height = tooltip.offsetHeight;
  const gap = 12;
  const left =
    x + gap + width <= plot.right
      ? x + gap
      : x - gap - width >= plot.left
        ? x - gap - width
        : x - plot.left > plot.right - x
          ? plot.left
          : plot.right - width;
  const top = y > (plot.top + plot.bottom) / 2 ? plot.top : plot.bottom - height;
  tooltip.style.left = `${Math.max(plot.left, left)}px`;
  tooltip.style.top = `${top}px`;
}

/**
 * adviser-portal-chart-look "The header": the last value less the first, after its triangle, or why no change is
 * shown. A chart of one day has none.
 */
function ChangeLine({
  points,
  currency,
  decimalPlaces,
}: {
  points: ChartPoint[];
  currency: string;
  decimalPlaces?: number;
}) {
  if (points.length < 2) {
    return null;
  }
  const first = points[0];
  const last = points[points.length - 1];
  const incomplete = [first, last].filter((point) => point.incomplete).map((point) => point.date);
  if (incomplete.length > 0) {
    return (
      <p data-slot="change-line" className="text-[13px] text-muted-foreground tabular-nums">
        {incomplete.length === 2
          ? `No change shown: ${incomplete[0]} and ${incomplete[1]} are incomplete.`
          : `No change shown: ${incomplete[0]} is incomplete.`}
      </p>
    );
  }
  const parts: ChangeParts = changeParts(last.value, first.value, first.date, currency, decimalPlaces);
  return (
    <p data-slot="change-line" className="text-[13px] text-muted-foreground tabular-nums">
      {parts.triangle ? <span aria-hidden="true">{parts.triangle} </span> : null}
      {parts.amount ? <span className="font-semibold text-foreground">{parts.amount}</span> : null}
      {parts.amount ? " " : null}
      {parts.since}
    </p>
  );
}

/**
 * The width of the longest label of the value axis as the browser draws it, measured after each render and again once
 * the fonts are loaded; undefined where text is not laid out (CH1, "The parts of a chart").
 */
function useLabelWidth(ref: RefObject<SVGSVGElement | null>): number | undefined {
  const [width, setWidth] = useState<number | undefined>(undefined);
  const [, setFontsLoaded] = useState(false);
  useEffect(() => {
    let live = true;
    void document.fonts?.ready.then(() => {
      if (live) {
        setFontsLoaded(true);
      }
    });
    return () => {
      live = false;
    };
  }, []);
  // No dependencies: the labels change with the data, and a measure equal to the last one sets nothing.
  useLayoutEffect(() => {
    const labels = [...(ref.current?.querySelectorAll<SVGTextElement>("[data-slot=value-label]") ?? [])];
    if (labels.length === 0 || typeof labels[0].getComputedTextLength !== "function") {
      return;
    }
    const measured = Math.ceil(Math.max(...labels.map((label) => label.getComputedTextLength())));
    if (measured > 0 && measured !== width) {
      setWidth(measured);
    }
  });
  return width;
}

/** The change in the tooltip, as the change line writes it, wrapped only between the amount and the date (CH6). */
function TooltipChange({ parts }: { parts: ChangeParts }) {
  const amount = [parts.triangle, parts.amount].filter(Boolean).join(" ");
  return (
    <div className="text-xs text-muted-foreground tabular-nums">
      {amount ? <span className="whitespace-nowrap">{amount}</span> : null}
      {amount ? " " : null}
      <span className="whitespace-nowrap">{parts.since}</span>
    </div>
  );
}
