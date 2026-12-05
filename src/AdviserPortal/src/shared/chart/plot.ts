import {
  dayNumber,
  labelCharWidth,
  moneyTickLabels,
  percentTickLabels,
  timeTicks,
  type TimeTick,
  valueAxis,
} from "@/shared/chart/ticks";

// adviser-portal-chart-look "The parts of a chart" and "Marks": where each part of the plot of a line chart is drawn.
// Pure, so that it needs no layout and a test can give it a width.

/** A day of a line chart, whether it is incomplete, and the value of its reference line. */
export type PlotDay = {
  date: string;
  value: number;
  incomplete: boolean;
  reference?: number | null;
  flows?: { in: boolean; out: boolean };
  /** On a chart of a return: the stretch to this day crosses days with no return, and is dashed. */
  bridgedBefore?: boolean;
};

/** adviser-portal-performance RT5: a flow mark, a triangle in the flow row under the axis line. */
export type FlowMark = { date: string; direction: "in" | "out"; points: string };

/** A stretch of the line between two days, dashed when it starts or ends on an incomplete day. */
export type Stretch = {
  from: string;
  to: string;
  dashed: boolean;
  path: string;
};

/** A marker: hollow on an incomplete day, filled on a complete last day. */
export type Marker = {
  date: string;
  kind: "incomplete" | "last";
  cx: number;
  cy: number;
};

export type Plot = {
  width: number;
  height: number;
  /** The left and the right edge of the marks, and the top and the bottom of the value axis. */
  left: number;
  right: number;
  top: number;
  bottom: number;
  valueLabels: { label: string; y: number }[];
  /** The y of each grid line, and of each axis line: the lowest tick, and 0 when the chart includes it. */
  gridLines: number[];
  axisLines: number[];
  timeTicks: TimeTick[];
  stretches: Stretch[];
  /** The flow marks, in the order of their days, money in first on a day with both. */
  flowMarks: FlowMark[];
  /** The path of the reference line as steps, or null when a day has no reference value or the chart has one day. */
  reference: string | null;
  markers: Marker[];
  x: (date: string) => number;
  /** The y of a value, kept inside the plot: a value outside the axis is on that edge. */
  y: (value: number) => number;
};

export const defaultPlotWidth = 640;
const top = 8;
const rightRoom = 12;
const timeAxisHeight = 24;
/** The time axis of a chart with a flow row: the row is 10 px high, from 4 px under the axis line. */
const timeAxisWithFlowRow = 34;
const flowRowGap = 4;
const flowMarkWidth = 8;
const flowMarkHeight = 6;
const flowRowHeight = 10;
const labelGap = 8;

/**
 * `labelWidth` is the width of the longest label of the value axis as the browser draws it; without it the width is
 * reckoned at 7 px a character.
 */
export function layoutPlot(
  days: PlotDay[],
  width: number,
  height: number,
  labelWidth?: number,
  kind: "money" | "return" = "money",
): Plot {
  // adviser-portal-performance RT4: a reference line is drawn when every day has a value of it, and counts for the axis.
  const references =
    days.length > 1 && days.every((day) => day.reference !== undefined && day.reference !== null)
      ? days.map((day) => day.reference as number)
      : null;
  const values = [...days.map((day) => day.value), ...(references ?? [])];
  // A chart of a return includes 0; a chart of money only when its values are on both sides of it.
  const includesZero = kind === "return" || (Math.min(...values) < 0 && Math.max(...values) > 0);
  // With fewer than two complete days every day counts (chart look "Incomplete days"), and the reference line with them.
  const counted = days.filter((day) => !day.incomplete).length >= 2 ? days : days.map((day) => ({ value: day.value }));
  const axis = valueAxis([...counted, ...(references ?? []).map((value) => ({ value }))], includesZero);
  const labels = kind === "return" ? percentTickLabels(axis) : moneyTickLabels(axis);
  const left = (labelWidth ?? Math.max(...labels.map((label) => label.length)) * labelCharWidth) + labelGap;
  const right = width - rightRoom;
  const hasFlowRow = days.some((day) => day.flows?.in || day.flows?.out);
  const bottom = height - (hasFlowRow ? timeAxisWithFlowRow : timeAxisHeight);
  const low = axis.ticks[0];
  const high = axis.ticks[axis.ticks.length - 1];

  const raw = (value: number) =>
    axis.ticks.length === 1 ? (top + bottom) / 2 : top + ((high - value) * (bottom - top)) / (high - low);
  const y = (value: number) => Math.min(bottom, Math.max(top, raw(value)));
  const first = dayNumber(days[0].date);
  const span = dayNumber(days[days.length - 1].date) - first;
  const x = (date: string) =>
    span === 0 ? (left + right) / 2 : left + ((dayNumber(date) - first) / span) * (right - left);

  const isAxis = (tick: number, index: number) => index === 0 || (includesZero && tick === 0);
  const gridLines = axis.ticks.filter((tick, index) => !isAxis(tick, index)).map(raw);
  const axisLines = axis.ticks.filter(isAxis).map(raw);

  const stretches: Stretch[] = [];
  for (let index = 0; index + 1 < days.length; index++) {
    const dashed = days[index].incomplete || days[index + 1].incomplete || Boolean(days[index + 1].bridgedBefore);
    const previous = stretches[stretches.length - 1];
    const point = `${x(days[index + 1].date).toFixed(2)},${raw(days[index + 1].value).toFixed(2)}`;
    if (previous && previous.dashed === dashed) {
      previous.to = days[index + 1].date;
      previous.path += ` L${point}`;
    } else {
      stretches.push({
        from: days[index].date,
        to: days[index + 1].date,
        dashed,
        path: `M${x(days[index].date).toFixed(2)},${raw(days[index].value).toFixed(2)} L${point}`,
      });
    }
  }

  // A reference series of amounts that change on a few days is drawn as steps: it changes on the day itself.
  const reference = references
    ? references.reduce(
        (path, value, index) =>
          index === 0
            ? `M${x(days[0].date).toFixed(2)},${raw(value).toFixed(2)}`
            : `${path} H${x(days[index].date).toFixed(2)} V${raw(value).toFixed(2)}`,
        "",
      )
    : null;

  const rowTop = bottom + flowRowGap + (flowRowHeight - flowMarkHeight) / 2;
  const rowBottom = rowTop + flowMarkHeight;
  const triangle = (cx: number, direction: FlowMark["direction"]) => {
    const [apex, base] = direction === "in" ? [rowTop, rowBottom] : [rowBottom, rowTop];
    const half = flowMarkWidth / 2;
    return `${cx.toFixed(2)},${apex} ${(cx - half).toFixed(2)},${base} ${(cx + half).toFixed(2)},${base}`;
  };
  const flowMarks: FlowMark[] = days.flatMap((day) => {
    const directions = (["in", "out"] as const).filter((direction) => day.flows?.[direction]);
    // Two marks of one day side by side, 1 px apart, money in first.
    const offset = directions.length === 2 ? (flowMarkWidth + 1) / 2 : 0;
    return directions.map((direction, index) => ({
      date: day.date,
      direction,
      points: triangle(x(day.date) + (index === 0 ? -offset : offset), direction),
    }));
  });

  const marker = (day: PlotDay, kind: Marker["kind"]): Marker => ({
    date: day.date,
    kind,
    cx: x(day.date),
    cy: y(day.value),
  });
  const markers: Marker[] = [];
  const last = days.length - 1;
  for (let start = 0; start < last;) {
    if (!days[start].incomplete) {
      start++;
      continue;
    }
    let end = start;
    while (end + 1 < days.length && days[end + 1].incomplete) {
      end++;
    }
    const marked =
      end - start + 1 >= 3 ? [start, end] : Array.from({ length: end - start + 1 }, (_, offset) => start + offset);
    markers.push(...marked.filter((index) => index !== last).map((index) => marker(days[index], "incomplete")));
    start = end + 1;
  }
  markers.push(marker(days[last], days[last].incomplete ? "incomplete" : "last"));

  return {
    width,
    height,
    left,
    right,
    top: axis.ticks.length === 1 ? top : raw(high),
    bottom,
    valueLabels: axis.ticks.map((tick, index) => ({
      label: labels[index],
      y: raw(tick),
    })),
    gridLines,
    axisLines,
    timeTicks: timeTicks(days[0].date, days[last].date, x, width),
    stretches,
    flowMarks,
    reference,
    markers,
    x,
    y,
  };
}
