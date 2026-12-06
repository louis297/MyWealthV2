import { fireEvent, render, screen, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { type ChartPoint, ValueChart } from "@/shared/components/ValueChart";
import { dayNumber } from "@/shared/chart/ticks";
import { formatReturn, returnToDate } from "@/shared/format/percent";
import { exampleDays } from "@/test/performance";

// adviser-portal-chart-look: the plot of a chart (CH1, CH3, CH5, CH15).

const reason = "Some holdings were not valued on this day.";

function isoDay(day: number) {
  return new Date(day * 86_400_000).toISOString().slice(0, 10);
}

/** Days from a first date, one a day, each value given; the days named in `incomplete` have the reason. */
function series(first: string, values: number[], incomplete: string[] = []): ChartPoint[] {
  const start = dayNumber(first);
  return values.map((value, index) => {
    const date = isoDay(start + index);
    return { date, value, incomplete: incomplete.includes(date) ? reason : null };
  });
}

/**
 * The worked example of the spec: 90 days from 2026-09-05, lowest complete 462,127.52 on 2026-09-24, highest
 * 528,935.85 on 2026-11-27, incomplete 2026-10-23, 2026-10-24 and 2026-11-21 (371,902.10).
 */
function workedExample(): ChartPoint[] {
  const values = Array.from({ length: 90 }, (_, index) => 480000 + index * 400);
  values[0] = 479508.14;
  values[19] = 462127.52;
  values[48] = 521480.11;
  values[49] = 519950.37;
  values[52] = 515284.29;
  values[77] = 371902.1;
  values[83] = 528935.85;
  values[87] = 525305.33;
  values[89] = 527208.46;
  for (const index of [84, 85, 86, 88]) {
    values[index] = 526000;
  }
  return series("2026-09-05", values, ["2026-10-23", "2026-10-24", "2026-11-21"]);
}

/** A ResizeObserver that reports the given width for every element it observes. */
function measureAt(width: number) {
  vi.stubGlobal(
    "ResizeObserver",
    class {
      private readonly callback: ResizeObserverCallback;
      constructor(callback: ResizeObserverCallback) {
        this.callback = callback;
      }
      observe(target: Element) {
        this.callback([{ target, contentRect: { width } } as unknown as ResizeObserverEntry], this as unknown as ResizeObserver);
      }
      unobserve() {}
      disconnect() {}
    },
  );
}

function chart(points: ChartPoint[]) {
  const { container } = render(<ValueChart title="Value over the last 90 days" currency="NZD" decimalPlaces={2} points={points} />);
  const svg = container.querySelector("svg")!;
  const all = (slot: string) => [...svg.querySelectorAll(`[data-slot="${slot}"]`)];
  return { svg, all };
}

afterEach(() => {
  vi.unstubAllGlobals();
});

describe("ValueChart, the measures of the plot (CH1)", () => {
  it("draws at 640 by 240 px when no width is known, one unit to one pixel, with text of 12 px", () => {
    const { svg } = chart(workedExample());

    expect(svg).toHaveAttribute("width", "640");
    expect(svg).toHaveAttribute("height", "240");
    expect(svg).toHaveAttribute("viewBox", "0 0 640 240");
    expect(svg.querySelector("[data-slot=plot-text]")).toHaveAttribute("font-size", "12");
  });

  it("gives its box the height of the plot and takes the SVG out of the flow, so that the drawn width never widens the page", () => {
    const { container } = render(
      <ValueChart title="Value over the last 90 days" currency="NZD" decimalPlaces={2} points={workedExample()} />,
    );
    const box = container.querySelector<HTMLElement>("[role=slider]")!;

    expect(box.style.height).toBe("240px");
    expect(container.querySelector("svg")).toHaveClass("absolute", "inset-0");
  });

  it("draws at the measured width of its card's content", () => {
    measureAt(1048);
    const { svg } = chart(workedExample());

    expect(svg).toHaveAttribute("width", "1048");
    expect(svg).toHaveAttribute("viewBox", "0 0 1048 240");
  });

  it("is 200 px high below 768 px", () => {
    vi.stubGlobal("innerWidth", 500);
    vi.stubGlobal("matchMedia", () => ({ matches: true, addEventListener() {}, removeEventListener() {} }));
    const { svg } = chart(workedExample());

    expect(svg).toHaveAttribute("height", "200");
  });
});

describe("ValueChart, the axes and the grid (CH2–CH4)", () => {
  it("makes the value axis as wide as its longest label as drawn, plus 8 px", () => {
    // jsdom lays out no text: each label is given the width a browser gave "540K" in Inter at 12 px.
    Object.defineProperty(window.SVGElement.prototype, "getComputedTextLength", {
      configurable: true,
      value: function (this: SVGTextElement) {
        return this.textContent === "540K" ? 31.4 : 29;
      },
    });
    try {
      const { all } = chart(workedExample());
      expect(all("axis-line")[0]).toHaveAttribute("x1", "40");
    } finally {
      delete (window.SVGElement.prototype as unknown as Record<string, unknown>).getComputedTextLength;
    }
  });

  it("labels the value axis fitted to the complete days, with a grid line at each tick and the axis line at the lowest", () => {
    measureAt(1048);
    const { svg, all } = chart(workedExample());

    const labels = [...svg.querySelectorAll("[data-slot=value-label]")].map((label) => label.textContent);
    expect(labels).toEqual(["460K", "480K", "500K", "520K", "540K"]);
    const grid = all("grid-line");
    expect(grid).toHaveLength(4);
    for (const line of grid) {
      expect(line).toHaveClass("stroke-border");
    }
    const axis = all("axis-line");
    expect(axis).toHaveLength(1);
    expect(axis[0]).toHaveClass("stroke-chart-axis");
    expect(Number(axis[0].getAttribute("y1"))).toBeGreaterThan(Math.max(...grid.map((line) => Number(line.getAttribute("y1")))));
  });

  it("labels the time axis with short dates, the year on the first tick", () => {
    measureAt(1048);
    const { svg } = chart(workedExample());

    const labels = [...svg.querySelectorAll("[data-slot=time-label]")].map((label) => label.textContent);
    expect(labels).toEqual(["1 Oct 2026", "1 Nov", "1 Dec"]);
  });
});

describe("ValueChart, the marks (CH5, CH15)", () => {
  function markers(all: (slot: string) => Element[]) {
    return all("marker").map((marker) => [marker.getAttribute("data-date"), marker.getAttribute("data-kind")]);
  }

  it("draws the line in chart-1 with no marker on a complete day and a filled marker on the last day", () => {
    const { all } = chart(series("2026-11-30", [100, 110, 105, 120]));

    const stretches = all("stretch");
    expect(stretches).toHaveLength(1);
    expect(stretches[0]).toHaveClass("stroke-chart-1");
    expect(stretches[0]).toHaveAttribute("stroke-width", "2");
    expect(stretches[0]).toHaveAttribute("data-dashed", "false");
    expect(markers(all)).toEqual([["2026-12-03", "last"]]);
    expect(all("marker")[0]).toHaveClass("fill-chart-1");
  });

  it("draws one day as its marker at the middle of the plot, and no line", () => {
    const { all } = chart(series("2026-12-03", [25000]));

    expect(all("stretch")).toEqual([]);
    expect(markers(all)).toEqual([["2026-12-03", "last"]]);
    expect(all("axis-line")).toHaveLength(1);
    const axis = all("axis-line")[0];
    const middle = (Number(axis.getAttribute("x1")) + Number(axis.getAttribute("x2"))) / 2;
    expect(Number(all("marker")[0].getAttribute("cx"))).toBeCloseTo(middle);
  });

  it("dashes each stretch that starts or ends on an incomplete day, with a hollow marker on the day", () => {
    measureAt(1048);
    const { all } = chart(workedExample());

    const dashed = all("stretch")
      .filter((stretch) => stretch.getAttribute("data-dashed") === "true")
      .map((stretch) => [stretch.getAttribute("data-from"), stretch.getAttribute("data-to")]);
    expect(dashed).toEqual([
      ["2026-10-22", "2026-10-25"],
      ["2026-11-20", "2026-11-22"],
    ]);
    for (const stretch of all("stretch").filter((item) => item.getAttribute("data-dashed") === "true")) {
      expect(stretch).toHaveAttribute("stroke-dasharray", "4 3");
    }
    expect(markers(all)).toEqual([
      ["2026-10-23", "incomplete"],
      ["2026-10-24", "incomplete"],
      ["2026-11-21", "incomplete"],
      ["2026-12-03", "last"],
    ]);
    expect(all("marker")[0]).toHaveClass("fill-card", "stroke-chart-1");
  });

  it("cuts the line at the lowest and the highest tick, and puts a marker outside them on that edge", () => {
    measureAt(1048);
    const { svg, all } = chart(workedExample());

    expect(all("axis-line")).toHaveLength(1);
    const axisY = Number(all("axis-line")[0].getAttribute("y1"));
    const below = all("marker").find((marker) => marker.getAttribute("data-date") === "2026-11-21");
    expect(below).toBeDefined();
    expect(Number(below!.getAttribute("cy"))).toBeCloseTo(axisY, 0);
    const clip = svg.querySelector("clipPath rect")!;
    const top = Number(clip.getAttribute("y"));
    expect(top + Number(clip.getAttribute("height"))).toBeCloseTo(axisY, 0);
    expect(top).toBeCloseTo(8, 0);
    for (const stretch of all("stretch")) {
      expect(stretch.closest("[clip-path]")).not.toBeNull();
    }
  });

  it("marks only the first and the last day of a run of three or more incomplete days", () => {
    const days = ["2026-11-02", "2026-11-03", "2026-11-04", "2026-11-05"];
    const { all } = chart(series("2026-11-01", [100, 101, 102, 103, 104, 105, 106], days));

    expect(markers(all)).toEqual([
      ["2026-11-02", "incomplete"],
      ["2026-11-05", "incomplete"],
      ["2026-11-07", "last"],
    ]);
  });

  it("gives an incomplete last day a hollow marker and dashes the line to it", () => {
    const { all } = chart(series("2026-11-30", [100, 110, 105, 120], ["2026-12-03"]));

    expect(markers(all)).toEqual([["2026-12-03", "incomplete"]]);
    expect(all("stretch").map((stretch) => stretch.getAttribute("data-dashed"))).toEqual(["false", "true"]);
  });

  it("dashes a chart whose every day is incomplete, with a marker at each end, and fits the axis to every day", () => {
    const dates = ["2026-11-30", "2026-12-01", "2026-12-02", "2026-12-03"];
    const { svg, all } = chart(series("2026-11-30", [84000, 85000, 86000, 88000], dates));

    expect(all("stretch").map((stretch) => stretch.getAttribute("data-dashed"))).toEqual(["true"]);
    expect(markers(all)).toEqual([
      ["2026-11-30", "incomplete"],
      ["2026-12-03", "incomplete"],
    ]);
    const labels = [...svg.querySelectorAll("[data-slot=value-label]")].map((label) => label.textContent);
    expect(labels).toEqual(["84K", "85K", "86K", "87K", "88K"]);
  });
});

describe("ValueChart, reading a day (CH6, CH7)", () => {
  function readable(points: ChartPoint[]) {
    const { container } = render(
      <ValueChart title="Value over the last 90 days" currency="NZD" decimalPlaces={2} points={points} />,
    );
    const slider = screen.getByRole("slider", { name: "Value over the last 90 days" });
    const part = (slot: string) => container.querySelector<HTMLElement>(`[data-slot="${slot}"]`);
    return { container, slider, part };
  }

  it("is one tab stop, a slider named by the chart, over an SVG hidden from a screen reader", () => {
    const { container, slider } = readable(workedExample());

    expect(slider).toHaveAttribute("tabindex", "0");
    expect(slider).toHaveAttribute("aria-valuemin", "0");
    expect(slider).toHaveAttribute("aria-valuemax", "89");
    expect(slider).toHaveClass("touch-pan-y");
    expect(container.querySelector("svg")).toHaveAttribute("aria-hidden", "true");
    expect(container.querySelectorAll("svg [tabindex], svg [role]")).toHaveLength(0);
    expect(screen.queryByRole("status")).not.toBeInTheDocument();
    expect(screen.queryAllByRole("button", { name: /^2026-/ })).toEqual([]);
  });

  it("chooses the last day on focus, with the guide line, the marker and the tooltip of that day", () => {
    const { slider, part } = readable(workedExample());

    fireEvent.focus(slider);

    expect(slider).toHaveAttribute("aria-valuenow", "89");
    expect(slider).toHaveAttribute("aria-valuetext", "2026-12-03: 527,208.46 NZD");
    expect(part("guide")).toBeInTheDocument();
    expect(part("chosen")).toHaveAttribute("data-kind", "complete");
    const tooltip = part("tooltip")!;
    expect(tooltip).toHaveAttribute("aria-hidden", "true");
    expect([...tooltip.children].map((line) => line.textContent)).toEqual([
      "527,208.46 NZD",
      "2026-12-03",
      "▲ +47,700.32 NZD since 2026-09-05",
    ]);
  });

  it("wraps the change in the tooltip only between its amount and its date, never inside either", () => {
    const { slider, part } = readable(workedExample());

    fireEvent.focus(slider);

    const change = part("tooltip")!.children[2];
    const pieces = [...change.children].map((piece) => [piece.textContent, piece.classList.contains("whitespace-nowrap")]);
    expect(pieces).toEqual([
      ["▲ +47,700.32 NZD", true],
      ["since 2026-09-05", true],
    ]);
  });

  it("moves the chosen day with Left, Right, Home and End", () => {
    const { slider } = readable(workedExample());

    fireEvent.focus(slider);
    fireEvent.keyDown(slider, { key: "ArrowLeft" });
    fireEvent.keyDown(slider, { key: "ArrowLeft" });
    expect(slider).toHaveAttribute("aria-valuetext", "2026-12-01: 525,305.33 NZD");
    expect(slider).toHaveAttribute("aria-valuenow", "87");

    fireEvent.keyDown(slider, { key: "Home" });
    expect(slider).toHaveAttribute("aria-valuetext", "2026-09-05: 479,508.14 NZD");
    fireEvent.keyDown(slider, { key: "ArrowLeft" });
    expect(slider).toHaveAttribute("aria-valuenow", "0");
    fireEvent.keyDown(slider, { key: "ArrowRight" });
    expect(slider).toHaveAttribute("aria-valuenow", "1");
    fireEvent.keyDown(slider, { key: "End" });
    expect(slider).toHaveAttribute("aria-valuenow", "89");
  });

  it("gives an incomplete day its reason in place of the change, with a hollow marker on the edge of the plot", () => {
    measureAt(1048);
    const { container, slider, part } = readable(workedExample());

    fireEvent.focus(slider);
    for (let day = 89; day > 77; day--) {
      fireEvent.keyDown(slider, { key: "ArrowLeft" });
    }

    expect(slider).toHaveAttribute("aria-valuetext", "2026-11-21: 371,902.10 NZD. Some holdings were not valued on this day.");
    expect([...part("tooltip")!.children].map((line) => line.textContent)).toEqual([
      "371,902.10 NZD",
      "2026-11-21",
      "Some holdings were not valued on this day.",
    ]);
    const chosen = part("chosen")!;
    expect(chosen).toHaveAttribute("data-kind", "incomplete");
    const axisY = Number(container.querySelector("[data-slot=axis-line]")!.getAttribute("y1"));
    expect(Number(chosen.getAttribute("cy"))).toBeCloseTo(axisY, 0);
  });

  it("shows no change in the tooltip when the first day is incomplete", () => {
    const { slider, part } = readable(series("2026-11-30", [100, 110, 105, 120], ["2026-11-30"]));

    fireEvent.focus(slider);

    expect(part("tooltip")).not.toBeNull();
    expect([...part("tooltip")!.children].map((line) => line.textContent)).toEqual(["120.00 NZD", "2026-12-03"]);
  });

  it("hides the guide line, the marker and the tooltip on Escape and on leaving, and keeps the chosen day", () => {
    const { slider, part } = readable(workedExample());

    fireEvent.focus(slider);
    fireEvent.keyDown(slider, { key: "ArrowLeft" });
    fireEvent.keyDown(slider, { key: "Escape" });
    expect(part("guide")).toBeNull();
    expect(part("chosen")).toBeNull();
    expect(part("tooltip")).toBeNull();
    expect(slider).toHaveAttribute("aria-valuenow", "88");

    fireEvent.keyDown(slider, { key: "ArrowLeft" });
    expect(part("tooltip")).not.toBeNull();
    fireEvent.blur(slider);
    expect(part("tooltip")).toBeNull();
  });

  it("chooses the day nearest the pointer, a tap or a drag, and hides it when the pointer leaves", () => {
    measureAt(1048);
    const { slider, part } = readable(workedExample());

    // 2026-10-27 is day 52 of 89: 36 + 52 / 89 × 1,000 = 620.2 px.
    fireEvent.pointerMove(slider, { clientX: 623, pointerType: "mouse" });
    expect(slider).toHaveAttribute("aria-valuetext", "2026-10-27: 515,284.29 NZD");
    expect(part("tooltip")!.children[2].textContent).toBe("▲ +35,776.15 NZD since 2026-09-05");
    fireEvent.pointerLeave(slider, { pointerType: "mouse" });
    expect(part("tooltip")).toBeNull();

    // A tap focuses the plot after the pointer goes down: the day tapped stays chosen.
    fireEvent.pointerDown(slider, { clientX: 36, pointerType: "touch" });
    fireEvent.focus(slider);
    fireEvent.pointerUp(slider, { clientX: 36, pointerType: "touch" });
    expect(slider).toHaveAttribute("aria-valuenow", "0");
    fireEvent.pointerMove(slider, { clientX: 1036, pointerType: "touch" });
    expect(slider).toHaveAttribute("aria-valuenow", "89");
    expect(part("tooltip")).not.toBeNull();
  });
});

describe("ValueChart, the card, the header and the footer (CH8, CH9, CH11–CH13)", () => {
  function framed(points: ChartPoint[], header: "keyFigure" | "change" = "keyFigure", legend = "Some holdings were not valued on this day") {
    const { container } = render(
      <ValueChart
        title="Value over the last 90 days"
        currency="NZD"
        decimalPlaces={2}
        points={points}
        header={header}
        legend={legend}
      />,
    );
    const part = (slot: string) => container.querySelector<HTMLElement>(`[data-slot="${slot}"]`);
    return { container, part };
  }

  it("is in a card, with the key figure of the last day and the change since the first above the plot", () => {
    const { part } = framed(workedExample());

    const card = part("card")!;
    expect(card).not.toBeNull();
    expect(within(card).getByRole("slider")).toBeInTheDocument();
    expect(within(card).getByText("Value on 2026-12-03")).toBeInTheDocument();
    expect(within(card).getByText("527,208.46 NZD")).toBeInTheDocument();
    const change = part("change-line")!;
    expect(change).toHaveTextContent("▲ +47,700.32 NZD since 2026-09-05");
    expect(within(change).getByText("▲")).toHaveAttribute("aria-hidden", "true");
    expect(within(change).getByText("+47,700.32 NZD")).toHaveClass("font-semibold", "text-foreground");
    expect(change).not.toHaveTextContent("%");
  });

  it("has the change line and no key figure as the Dashboard chart", () => {
    const { part } = framed(workedExample(), "change");

    expect(part("change-line")).toHaveTextContent("▲ +47,700.32 NZD since 2026-09-05");
    expect(screen.queryByText(/^Value on /)).not.toBeInTheDocument();
  });

  it.each([
    [[120, 100], [], "▼ -20.00 NZD since 2026-12-02"],
    [[100, 100], [], "No change since 2026-12-02"],
    [[100, 80], ["2026-12-03"], "No change shown: 2026-12-03 is incomplete."],
    [[80, 100], ["2026-12-02"], "No change shown: 2026-12-02 is incomplete."],
    [[80, 70], ["2026-12-02", "2026-12-03"], "No change shown: 2026-12-02 and 2026-12-03 are incomplete."],
  ])("writes the change line of %j with %j incomplete as %s", (values, incomplete, text) => {
    const { part } = framed(series("2026-12-02", values, incomplete));

    expect(part("change-line")).toHaveTextContent(new RegExp(`^${text.replace(/[.+]/g, "\\$&")}$`));
  });

  it("has no change line for one day, and keeps its key figure", () => {
    const { part } = framed(series("2026-12-03", [25000]));

    expect(part("change-line")).toBeNull();
    expect(screen.getByText("Value on 2026-12-03")).toBeInTheDocument();
  });

  it("shows the legend of an incomplete day only when the chart has one", () => {
    const { part } = framed(workedExample());
    expect(part("chart-legend")).toHaveTextContent("Some holdings were not valued on this day");
  });

  it("shows no legend when every day is complete", () => {
    const { part } = framed(series("2026-12-01", [100, 110, 120]));
    expect(part("chart-legend")).toBeNull();
  });

  it("shows the figures table by an outline button that reads Hide figures while it is open", () => {
    framed(series("2026-12-01", [100, 110, 120]));

    const button = screen.getByRole("button", { name: "Show figures" });
    expect(button).toHaveAttribute("data-size", "sm");
    expect(button).toHaveClass("border-border");
    expect(button).not.toHaveClass("bg-primary");
    expect(button).toHaveAttribute("aria-expanded", "false");
    expect(screen.queryByRole("table")).not.toBeInTheDocument();

    fireEvent.click(button);
    expect(button).toHaveAttribute("aria-expanded", "true");
    expect(button).toHaveAccessibleName("Hide figures");
    const rows = within(screen.getByRole("table", { name: "Value over the last 90 days" })).getAllByRole("row");
    expect(rows.slice(1).map((row) => row.textContent)).toEqual([
      "2026-12-01100.00 NZD",
      "2026-12-02110.00 NZD",
      "2026-12-03120.00 NZD",
    ]);
  });
});

describe("ValueChart, a chart of a performance read (adviser-portal-performance RT3, RT4, RT8)", () => {
  const reference = "Start value plus net money in";

  /** The view Value of account-performance §1.1: the stored totals, the contributed value, the lines of a day. */
  function performancePoints(): ChartPoint[] {
    return exampleDays().map((day) => ({
      date: day.date,
      value: day.value!,
      incomplete: day.complete ? null : reason,
      reference: day.contributed,
      lines: day.date === "2026-04-20" ? ["Money out 10,000.00 NZD"] : [],
      valueText: day.date === "2026-04-20" ? `2026-04-20: 92,250.00 NZD. Money out 10,000.00 NZD. ${reason}` : undefined,
    }));
  }

  function performanceChart(points: ChartPoint[], note?: string) {
    const { container } = render(
      <ValueChart
        title="Value and return, value"
        currency="NZD"
        decimalPlaces={2}
        points={points}
        header={{ label: "Value on 2026-05-05", value: "120,369.80 NZD", note }}
        legend="Some holdings were not valued on this day"
        reference={reference}
      />,
    );
    const part = (slot: string) => container.querySelector<HTMLElement>(`[data-slot="${slot}"]`);
    const all = (slot: string) => [...container.querySelectorAll<HTMLElement>(`[data-slot="${slot}"]`)];
    const slider = screen.getByRole("slider", { name: "Value and return, value" });
    return { container, part, all, slider };
  }

  it("has a key figure only: the label and the value it is given, a note under it, and no change line (RT3)", () => {
    const { part } = performanceChart(performancePoints(), "The value of 2026-05-05 is incomplete.");

    const card = part("card")!;
    expect(within(card).getByText("Value on 2026-05-05")).toBeInTheDocument();
    expect(within(card).getByText("120,369.80 NZD")).toBeInTheDocument();
    expect(within(card).getByText("The value of 2026-05-05 is incomplete.")).toBeInTheDocument();
    expect(part("change-line")).toBeNull();
  });

  it("has no change line in the tooltip of a chart whose header has none (RT3)", () => {
    const { slider, part } = performanceChart(performancePoints());

    fireEvent.focus(slider);

    expect([...part("tooltip")!.children].map((line) => line.textContent)).toEqual([
      "120,369.80 NZD",
      "2026-05-05",
      `${reference} 115,368.00 NZD`,
    ]);
  });

  it("draws the contributed value as steps in chart-ref, 1.5 px, and counts it for the value axis (RT4)", () => {
    measureAt(1048);
    const { container, part } = performanceChart(performancePoints());

    const line = part("reference")!;
    expect(line).toHaveClass("stroke-chart-ref");
    expect(line).toHaveAttribute("stroke-width", "1.5");
    expect(line.getAttribute("d")).toMatch(/^M[\d.]+,[\d.]+( H[\d.]+ V[\d.]+)+$/);
    const labels = [...container.querySelectorAll("[data-slot=value-label]")].map((label) => label.textContent);
    expect(labels).toEqual(["100K", "110K", "120K", "130K"]);
  });

  it("widens the value axis to a reference line above every value (RT4)", () => {
    const points = series("2026-12-01", [100, 102, 104]).map((point, index) => ({ ...point, reference: [100, 100, 150][index] }));
    const { container } = performanceChart(points);

    const labels = [...container.querySelectorAll("[data-slot=value-label]")].map((label) => label.textContent);
    expect(labels).toEqual(["100", "120", "140", "160"]);
  });

  it("steps the reference line on the day it changes", () => {
    const points = series("2026-12-01", [100, 102, 104]).map((point, index) => ({ ...point, reference: [100, 100, 150][index] }));
    const { part, container } = performanceChart(points);

    const x = (date: string) => Number(container.querySelector(`[data-slot=marker][data-date="${date}"]`)?.getAttribute("cx"));
    expect(part("reference")).not.toBeNull();
    const commands = part("reference")!.getAttribute("d")!.split(" ");
    expect(commands).toHaveLength(5);
    expect(Number(commands[3].slice(1))).toBeCloseTo(x("2026-12-03"));
    expect(Number(commands[4].slice(1))).toBeLessThan(Number(commands[2].slice(1)));
  });

  it("draws no reference line when a day has no contributed value (RT4)", () => {
    const points = performancePoints().map((point, index) => (index === 3 ? { ...point, reference: null } : point));
    const { part, all } = performanceChart(points);

    expect(part("reference")).toBeNull();
    expect(all("legend-item").map((item) => item.textContent)).toEqual(["Some holdings were not valued on this day"]);
  });

  it("reads a day with the reference line, the lines the day is given and the reason, and its own text (RT8)", () => {
    const { slider, part } = performanceChart(performancePoints());

    fireEvent.focus(slider);
    fireEvent.keyDown(slider, { key: "Home" });
    for (let day = 0; day < 17; day++) {
      fireEvent.keyDown(slider, { key: "ArrowRight" });
    }

    expect(slider).toHaveAttribute("aria-valuetext", `2026-04-20: 92,250.00 NZD. Money out 10,000.00 NZD. ${reason}`);
    const tooltip = part("tooltip")!;
    expect([...tooltip.children].map((line) => line.textContent)).toEqual([
      "92,250.00 NZD",
      "2026-04-20",
      `${reference} 115,500.00 NZD`,
      "Money out 10,000.00 NZD",
      reason,
    ]);
    expect(tooltip.children[2].querySelector("[data-slot=swatch]")).toHaveClass("stroke-chart-ref");
  });

  it("names the value and the reference line in the legend, with the incomplete day (RT9)", () => {
    const { all } = performanceChart(performancePoints());

    expect(all("legend-item").map((item) => item.textContent)).toEqual([
      "Value",
      reference,
      "Some holdings were not valued on this day",
    ]);
  });
});

describe("ValueChart, flow marks (adviser-portal-performance RT5, RT9)", () => {
  /** Four days; money in on the first, both on the second, money out on the last. */
  function flowPoints(): ChartPoint[] {
    const flows = [{ in: true, out: false }, { in: true, out: true }, undefined, { in: false, out: true }];
    return series("2026-11-30", [100, 110, 105, 120]).map((point, index) => ({ ...point, flows: flows[index] }));
  }

  function flowChart(points: ChartPoint[]) {
    const { container } = render(
      <ValueChart title="Value and return, value" currency="NZD" decimalPlaces={2} points={points} />,
    );
    const all = (slot: string) => [...container.querySelectorAll<SVGElement | HTMLElement>(`[data-slot="${slot}"]`)];
    return { container, all };
  }

  const corners = (mark: Element) =>
    mark
      .getAttribute("points")!
      .split(" ")
      .map((pair) => pair.split(",").map(Number));

  it("puts a flow row under the axis line, so that the time axis is 34 px high", () => {
    const { all } = flowChart(flowPoints());

    expect(Number(all("axis-line")[0].getAttribute("y1"))).toBe(240 - 34);
  });

  it("has no flow row when no day has a flow mark", () => {
    const { all } = flowChart(series("2026-11-30", [100, 110, 105, 120]));

    expect(all("flow-mark")).toEqual([]);
    expect(Number(all("axis-line")[0].getAttribute("y1"))).toBe(240 - 24);
  });

  it("draws a triangle in chart-ref, 8 px wide and 6 px high, point up for money in and down for money out, in the row", () => {
    const { all } = flowChart(flowPoints());

    const marks = all("flow-mark").map((mark) => [mark.getAttribute("data-date"), mark.getAttribute("data-direction")]);
    expect(marks).toEqual([
      ["2026-11-30", "in"],
      ["2026-12-01", "in"],
      ["2026-12-01", "out"],
      ["2026-12-03", "out"],
    ]);
    const axisY = 240 - 34;
    for (const mark of all("flow-mark")) {
      expect(mark).toHaveClass("fill-chart-ref");
      expect(mark.getAttribute("stroke")).toBeNull();
      const points = corners(mark);
      const xs = points.map(([x]) => x);
      const ys = points.map(([, y]) => y);
      expect(Math.max(...xs) - Math.min(...xs)).toBeCloseTo(8);
      expect(Math.max(...ys) - Math.min(...ys)).toBeCloseTo(6);
      // The row is 10 px high from 4 px under the axis line; the mark is centred in its height.
      expect(Math.min(...ys)).toBeCloseTo(axisY + 4 + 2);
      expect(Math.max(...ys)).toBeCloseTo(axisY + 4 + 8);
    }
    const up = corners(all("flow-mark")[0]);
    expect(up[0][1]).toBeLessThan(up[1][1]);
    const down = corners(all("flow-mark")[3]);
    expect(down[0][1]).toBeGreaterThan(down[1][1]);
  });

  it("centres a mark on its day, and puts the two of a day side by side 1 px apart, money in first", () => {
    const { container, all } = flowChart(flowPoints());

    const centre = (mark: Element) => {
      const xs = corners(mark).map(([value]) => value);
      return (Math.max(...xs) + Math.min(...xs)) / 2;
    };
    expect(all("flow-mark")).toHaveLength(4);
    const [first, inOfBoth, outOfBoth, last] = all("flow-mark");
    expect(centre(first)).toBeCloseTo(Number(container.querySelector("[data-slot=axis-line]")!.getAttribute("x1")));
    expect(centre(outOfBoth) - centre(inOfBoth)).toBeCloseTo(9);
    expect(centre(last)).toBeCloseTo(Number(container.querySelector("[data-slot=axis-line]")!.getAttribute("x2")));
  });

  it("names each kind of flow mark the chart has in the legend", () => {
    const { all } = flowChart(flowPoints());
    expect(all("legend-item").map((item) => item.textContent)).toEqual(["Money in", "Money out"]);
  });

  it("names only money in when the chart has no mark of money out", () => {
    const points = series("2026-11-30", [100, 110]).map((point, index) => ({
      ...point,
      flows: index === 0 ? { in: true, out: false } : undefined,
    }));
    const { all } = flowChart(points);
    expect(all("legend-item").map((item) => item.textContent)).toEqual(["Money in"]);
  });
});

describe("ValueChart, a chart of a return (adviser-portal-performance RT7, RT9)", () => {
  /** The view Return of account-performance §1.1: each day that has an index; a day after days with none is bridged. */
  function returnPoints(): ChartPoint[] {
    const days = exampleDays();
    return days.flatMap((day, index) =>
      day.index === null
        ? []
        : [
            {
              date: day.date,
              value: returnToDate(day.index),
              bridgedBefore: index > 0 && days[index - 1].index === null,
              lines: [`Before advisory fees ${formatReturn(returnToDate(day.grossIndex!))}`],
              valueText: `${day.date}: ${formatReturn(returnToDate(day.index))} after advisory fees`,
            },
          ],
    );
  }

  function returnChart(points: ChartPoint[]) {
    const { container } = render(
      <ValueChart
        title="Value and return, return"
        currency="NZD"
        decimalPlaces={2}
        points={points}
        kind="return"
        header={{ label: "Return since 2026-04-03, after advisory fees", value: "+4.39%" }}
      />,
    );
    const all = (slot: string) => [...container.querySelectorAll<HTMLElement>(`[data-slot="${slot}"]`)];
    const slider = screen.getByRole("slider", { name: "Value and return, return" });
    return { container, all, slider };
  }

  it("has a value axis of a return that includes 0, labelled in percent with a sign", () => {
    const { all } = returnChart(returnPoints());

    expect(all("value-label").map((label) => label.textContent)).toEqual(["0%", "+2%", "+4%", "+6%"]);
    expect(all("axis-line")).toHaveLength(1);
  });

  it("includes 0 in the axis of a return that is above 0 on every day", () => {
    const points = series("2026-12-01", [1.2, 1.5, 1.9]);
    const { all } = returnChart(points);

    expect(all("value-label")[0].textContent).toBe("0.0%");
  });

  it("dashes the stretch across days with no index, with no hollow marker, and fills the marker of the last day", () => {
    const { all } = returnChart(returnPoints());

    const dashed = all("stretch")
      .filter((stretch) => stretch.getAttribute("data-dashed") === "true")
      .map((stretch) => [stretch.getAttribute("data-from"), stretch.getAttribute("data-to")]);
    expect(dashed).toEqual([["2026-04-17", "2026-04-21"]]);
    expect(all("marker").map((marker) => [marker.getAttribute("data-date"), marker.getAttribute("data-kind")])).toEqual([
      ["2026-05-05", "last"],
    ]);
  });

  it("reads only the days that have a return, each as a return with the line before advisory fees", () => {
    const { slider, all } = returnChart(returnPoints());

    expect(slider).toHaveAttribute("aria-valuemax", "29");
    fireEvent.focus(slider);
    for (let day = 0; day < 3; day++) {
      fireEvent.keyDown(slider, { key: "ArrowLeft" });
    }

    expect(slider).toHaveAttribute("aria-valuetext", "2026-05-02: +3.96% after advisory fees");
    expect([...all("tooltip")[0].children].map((line) => line.textContent)).toEqual([
      "+3.96%",
      "2026-05-02",
      "Before advisory fees +4.02%",
    ]);
  });

  it("names a dashed stretch in the legend, and only when the chart has one", () => {
    const { all } = returnChart(returnPoints());
    expect(all("legend-item").map((item) => item.textContent)).toEqual(["Across days that could not be used"]);
  });

  it("has no legend when no stretch is dashed", () => {
    const { all } = returnChart(series("2026-12-01", [0.5, 1.5, 1.2]));
    expect(all("legend-item")).toEqual([]);
  });
});
