/** A value of a chart, and whether its day is incomplete. */
export type AxisPoint = { value: number; incomplete?: boolean };

/** The ticks of the value axis and the step between them. */
export type ValueAxis = { step: number; ticks: number[] };

/** A tick of the time axis: its day, its place, its label and where the label sits against the tick. */
export type TimeTick = { date: string; x: number; label: string; anchor: "start" | "middle" | "end" };

/** The width of a character of an axis label, reckoned so that the rules need no layout. */
export const labelCharWidth = 7;

/** The UTC day number of an ISO date. */
export function dayNumber(date: string): number {
  return Date.parse(`${date}T00:00:00Z`) / 86_400_000;
}

export function valueAxis(points: AxisPoint[], includesZero: boolean): ValueAxis {
  void points;
  void includesZero;
  return { step: 0, ticks: [] };
}

export function moneyTickLabels(axis: ValueAxis): string[] {
  void axis;
  return [];
}

export function percentTickLabels(axis: ValueAxis): string[] {
  void axis;
  return [];
}

export function timeTicks(first: string, last: string, x: (date: string) => number, svgWidth: number): TimeTick[] {
  void first;
  void last;
  void x;
  void svgWidth;
  return [];
}
