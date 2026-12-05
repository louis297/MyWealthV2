import { fireEvent } from "@testing-library/react";

/**
 * adviser-portal-chart-look CH7: the text of each day of a chart, oldest first, read as a screen reader reads it:
 * the slider is focused, moved to the first day, then one day at a time to the last.
 */
export function dayTexts(slider: HTMLElement): string[] {
  fireEvent.focus(slider);
  fireEvent.keyDown(slider, { key: "Home" });
  const count = Number(slider.getAttribute("aria-valuemax")) + 1;
  const texts: string[] = [];
  for (let index = 0; index < count; index++) {
    texts.push(slider.getAttribute("aria-valuetext") ?? "");
    fireEvent.keyDown(slider, { key: "ArrowRight" });
  }
  return texts;
}

/** The kind of the marker of a day: "incomplete", "last", or null when the day has none. */
export function markerKind(container: HTMLElement, date: string): string | null {
  return container.querySelector(`[data-slot=marker][data-date="${date}"]`)?.getAttribute("data-kind") ?? null;
}
