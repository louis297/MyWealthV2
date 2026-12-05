import { type RefObject, useId, useLayoutEffect, useRef, useState } from "react";
import { Link } from "react-router";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { useIsMobile } from "@/hooks/use-mobile";
import { defaultPlotWidth, layoutPlot } from "@/shared/chart/plot";
import { formatMoney } from "@/shared/format/money";

/** One day of a chart: its total and, for an incomplete day, the reason. */
export type ChartPoint = {
  date: string;
  value: number;
  incomplete?: string | null;
};

/**
 * A line of daily totals as plain SVG (valuation-history §9): a vertical axis in the currency's major units, the dates
 * on the horizontal axis, a hollow marker on an incomplete day, the date and total of a point on hover or focus, and
 * every figure in a table under the chart.
 */
export function ValueChart({
  title,
  currency,
  decimalPlaces,
  points,
  dateHref,
}: {
  title: string;
  currency: string;
  decimalPlaces?: number;
  points: ChartPoint[];
  /** adviser-portal-valuation-of-a-day VD14: the dates of the figures table as links, on the account chart. */
  dateHref?: (date: string) => string;
}) {
  const [active, setActive] = useState<string | null>(null);
  const label = (point: ChartPoint) =>
    `${point.date}: ${formatMoney(point.value, currency, decimalPlaces)}${point.incomplete ? `. ${point.incomplete}` : ""}`;
  const plotRef = useRef<HTMLDivElement>(null);
  const width = useMeasuredWidth(plotRef);
  const height = useIsMobile() ? 200 : 240;
  const clipId = useId();
  const plot = layoutPlot(
    points.map((point) => ({
      date: point.date,
      value: point.value,
      incomplete: Boolean(point.incomplete),
    })),
    width,
    height,
  );

  return (
    <figure className="flex flex-col gap-2">
      <div ref={plotRef} role="slider" tabIndex={0} aria-label={title} className="relative w-full">
        <svg
          role="img"
          aria-label={title}
          width={width}
          height={height}
          viewBox={`0 0 ${width} ${height}`}
          className="block"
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
          {points.map((point) => (
            <circle
              key={point.date}
              role="button"
              tabIndex={0}
              aria-label={label(point)}
              data-incomplete={point.incomplete ? "true" : "false"}
              cx={plot.x(point.date)}
              cy={plot.y(point.value)}
              r={4}
              fill={point.incomplete ? "none" : "currentColor"}
              opacity={0}
              onMouseEnter={() => setActive(label(point))}
              onMouseLeave={() => setActive(null)}
              onFocus={() => setActive(label(point))}
              onBlur={() => setActive(null)}
            />
          ))}
        </svg>
      </div>
      <p role="status" className="min-h-5 text-sm text-muted-foreground">
        {active}
      </p>
      <details>
        <summary className="cursor-pointer text-sm">Show figures</summary>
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
      </details>
    </figure>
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
