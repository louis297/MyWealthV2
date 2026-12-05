import { fireEvent, render, screen, within } from "@testing-library/react";
import { MemoryRouter } from "react-router";
import { describe, expect, it } from "vitest";
import { type ChartPoint, ValueChart } from "@/shared/components/ValueChart";

// customer-portal-performance C90: the chart keeps its form; the text of a day and the figures table name its money in
// and out.

const reason = "Some holdings could not be valued on this day.";

const points: ChartPoint[] = [
  { date: "2026-04-09", value: 101050, moneyIn: 0, moneyOut: 5000 },
  { date: "2026-04-10", value: 126550, moneyIn: 25500, moneyOut: 0 },
  { date: "2026-04-11", value: 126550, moneyIn: 0, moneyOut: 0 },
  { date: "2026-04-20", value: 92250, moneyIn: 0, moneyOut: 10000, incomplete: reason },
  { date: "2026-04-21", value: 117478, moneyIn: null, moneyOut: 0 },
];

function chart(flows: boolean, items = points) {
  render(
    <MemoryRouter>
      <ValueChart title="Value and return" currency="NZD" points={items} flows={flows} />
    </MemoryRouter>,
  );
}

describe("ValueChart, the money in and out of a day (C90)", () => {
  it("names the money in and the money out of a day in its text when they are not 0, before the words of an incomplete day", () => {
    chart(true);

    expect(screen.getAllByRole("button", { name: /^2026-/ }).map((point) => point.getAttribute("aria-label"))).toEqual([
      "2026-04-09: 101,050.00 NZD. Money out 5,000.00 NZD",
      "2026-04-10: 126,550.00 NZD. Money in 25,500.00 NZD",
      "2026-04-11: 126,550.00 NZD",
      `2026-04-20: 92,250.00 NZD. Money out 10,000.00 NZD. ${reason}`,
      "2026-04-21: 117,478.00 NZD. Money in or out: not available",
    ]);
  });

  it("shows the text of a day on focus", () => {
    chart(true);

    fireEvent.focus(screen.getAllByRole("button", { name: /^2026-/ })[1]);
    expect(screen.getByRole("status")).toHaveTextContent("2026-04-10: 126,550.00 NZD. Money in 25,500.00 NZD");
  });

  it("has the columns Money in and Money out in the figures table, numeric, empty when 0, the amounts with no code", () => {
    chart(true);

    const table = screen.getByRole("table", { name: "Value and return" });
    const rows = within(table).getAllByRole("row");
    expect([...rows[0].children].map((cell) => cell.textContent)).toEqual(["Date", "Total", "Money in", "Money out", "Note"]);
    expect([...rows[0].children].map((cell) => cell.classList.contains("text-right"))).toEqual([false, true, true, true, false]);
    expect(rows.slice(1).map((row) => [...row.children].map((cell) => cell.textContent))).toEqual([
      ["2026-04-09", "101,050.00", "", "5,000.00", ""],
      ["2026-04-10", "126,550.00", "25,500.00", "", ""],
      ["2026-04-11", "126,550.00", "", "", ""],
      ["2026-04-20", "92,250.00", "", "10,000.00", reason],
      ["2026-04-21", "117,478.00", "Not available", "", ""],
    ]);
  });

  it("keeps Date, Total and Note on a chart with no money in or out", () => {
    chart(false, points.map(({ date, value, incomplete }) => ({ date, value, incomplete })));

    const table = screen.getByRole("table", { name: "Value and return" });
    const rows = within(table).getAllByRole("row");
    expect([...rows[0].children].map((cell) => cell.textContent)).toEqual(["Date", "Total", "Note"]);
    expect(rows[1].children[1].textContent).toBe("101,050.00 NZD");
    expect(screen.getAllByRole("button", { name: /^2026-/ })[0]).toHaveAttribute("aria-label", "2026-04-09: 101,050.00 NZD");
  });
});
