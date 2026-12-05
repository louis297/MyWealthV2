// adviser-portal-chart-look "Ticks": the rules of the value axis and of the time axis. A report builder gives the
// same labels for the same worked cases.

/** A value of a chart, and whether its day is incomplete. */
export type AxisPoint = { value: number; incomplete?: boolean };

/** The ticks of the value axis and the step between them. A step of 0 is the one tick of a chart of zeros. */
export type ValueAxis = { step: number; ticks: number[] };

/** A tick of the time axis: its day, its place, its label and where the label sits against the tick. */
export type TimeTick = { date: string; x: number; label: string; anchor: "start" | "middle" | "end" };

/** The width of a character of an axis label, reckoned so that the rules need no layout. */
export const labelCharWidth = 7;

const msPerDay = 86_400_000;
const months = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];

/** The UTC day number of an ISO date. */
export function dayNumber(date: string): number {
  return Date.parse(`${date}T00:00:00Z`) / msPerDay;
}

function isoDate(day: number): string {
  return new Date(day * msPerDay).toISOString().slice(0, 10);
}

/** Drops the float noise of a sum or a product of steps. */
function clean(value: number): number {
  return Number(value.toPrecision(12));
}

/** The decimals a value needs: 2.5 needs 1, 0.025 needs 3. */
function decimalsOf(value: number): number {
  const text = String(clean(value));
  if (text.includes("e-")) {
    return Number(text.split("e-")[1]);
  }
  return text.includes(".") ? text.split(".")[1].length : 0;
}

/** Rule 3: the first of 1, 2, 2.5, 5 and 10, times a power of 10, that is at least the given size. */
function niceStep(least: number): number {
  let power = 10 ** Math.floor(Math.log10(least));
  for (;;) {
    for (const factor of [1, 2, 2.5, 5, 10]) {
      if (clean(factor * power) >= clean(least)) {
        return clean(factor * power);
      }
    }
    power *= 10;
  }
}

/**
 * "The value axis", rules 1 to 4: from the lowest to the highest value, of the complete days when there are two or
 * more, with 0 when the chart includes it, widened to a fiftieth of the value and then to whole steps.
 */
export function valueAxis(points: AxisPoint[], includesZero: boolean): ValueAxis {
  const complete = points.filter((point) => !point.incomplete);
  const counted = (complete.length >= 2 ? complete : points).map((point) => point.value);
  let low = Math.min(...counted);
  let high = Math.max(...counted);
  if (includesZero) {
    low = Math.min(low, 0);
    high = Math.max(high, 0);
  }
  if (low === 0 && high === 0) {
    return { step: 0, ticks: [0] };
  }
  const largest = Math.max(Math.abs(low), Math.abs(high));
  if (high - low < largest / 50) {
    const middle = (low + high) / 2;
    low = middle - largest / 100;
    high = middle + largest / 100;
  }
  const step = niceStep((high - low) / 4);
  const first = Math.floor(clean(low / step));
  const last = Math.ceil(clean(high / step));
  const ticks: number[] = [];
  for (let index = first; index <= last; index++) {
    ticks.push(clean(index * step));
  }
  return { step, ticks };
}

function grouped(value: number, decimals: number): string {
  return new Intl.NumberFormat("en-US", { minimumFractionDigits: decimals, maximumFractionDigits: decimals }).format(
    value,
  );
}

const units = [
  { size: 1_000_000, suffix: "M" },
  { size: 1_000, suffix: "K" },
  { size: 1, suffix: "" },
];

/**
 * The labels of a chart of money: in millions from 1,000,000, in thousands from 10,000, else grouped; each with the
 * decimals the step needs, and in the next smaller unit when the step needs more than two.
 */
export function moneyTickLabels(axis: ValueAxis): string[] {
  if (axis.step === 0) {
    return axis.ticks.map(() => "0");
  }
  const largest = Math.max(...axis.ticks.map(Math.abs));
  let unit = largest >= 1_000_000 ? 0 : largest >= 10_000 ? 1 : 2;
  while (unit < 2 && decimalsOf(axis.step / units[unit].size) > 2) {
    unit++;
  }
  const { size, suffix } = units[unit];
  const decimals = decimalsOf(axis.step / size);
  return axis.ticks.map((tick) => `${grouped(tick / size, decimals)}${suffix}`);
}

/** The labels of a return or a share: the decimals the step needs, "%", and "+" above 0. */
export function percentTickLabels(axis: ValueAxis): string[] {
  const decimals = decimalsOf(axis.step);
  return axis.ticks.map((tick) => `${tick > 0 ? "+" : ""}${grouped(tick, decimals)}%`);
}

function dayLabel(day: number, withYear: boolean): string {
  const date = new Date(day * msPerDay);
  const label = `${date.getUTCDate()} ${months[date.getUTCMonth()]}`;
  return withYear ? `${label} ${date.getUTCFullYear()}` : label;
}

function isFirstOfYear(day: number): boolean {
  return isoDate(day).endsWith("-01-01");
}

/** Whether a day is a tick for a span: each Monday, the 1st of each month, or the first day of each quarter. */
function isTickDay(day: number, span: number): boolean {
  const date = new Date(day * msPerDay);
  if (span <= 45) {
    return date.getUTCDay() === 1;
  }
  if (span <= 200) {
    return date.getUTCDate() === 1;
  }
  return date.getUTCDate() === 1 && date.getUTCMonth() % 3 === 0;
}

/**
 * "The time axis": the ticks of the span, then rules 1 to 3. A label is centred on its tick; the first tick drawn,
 * and a tick on 1 January, carry the year.
 */
export function timeTicks(first: string, last: string, x: (date: string) => number, svgWidth: number): TimeTick[] {
  const start = dayNumber(first);
  const end = dayNumber(last);
  const span = end - start;
  const tick = (day: number, withYear: boolean, anchor: TimeTick["anchor"] = "middle"): TimeTick => ({
    date: isoDate(day),
    x: x(isoDate(day)),
    label: dayLabel(day, withYear),
    anchor,
  });
  if (span === 0) {
    return [tick(start, true)];
  }

  const label = (days: number[]) => days.map((day, index) => tick(day, index === 0 || isFirstOfYear(day)));
  const half = (item: TimeTick) => (item.label.length * labelCharWidth) / 2;
  let days: number[] = [];
  for (let day = start; day <= end; day++) {
    if (isTickDay(day, span)) {
      days.push(day);
    }
  }

  // 1. Edges: a tick whose label would cross an edge of the SVG is not drawn. The year moves with the first tick.
  for (;;) {
    const crossing = label(days).findIndex((item) => item.x - half(item) < 0 || item.x + half(item) > svgWidth);
    if (crossing < 0) {
      break;
    }
    days.splice(crossing, 1);
  }

  // 2. Room: while two labels next to each other are less than 8 px apart, every second tick is dropped.
  for (;;) {
    const ticks = label(days);
    const tight = ticks.some(
      (item, index) => index > 0 && item.x - half(item) - (ticks[index - 1].x + half(ticks[index - 1])) < 8,
    );
    if (!tight || days.length < 2) {
      break;
    }
    days = days.filter((_, index) => index % 2 === 0);
  }

  // 3. Never fewer than two: the first and the last day, each label kept inside the plot.
  if (days.length < 2) {
    return [tick(start, true, "start"), tick(end, isFirstOfYear(end), "end")];
  }
  return label(days);
}
