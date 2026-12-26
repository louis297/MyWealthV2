import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { filterBar } from "@/test/fieldWidths";
import { F, fund, page, queriesTo, renderFund, tableRows, valuation } from "@/test/managedFunds";
import { numericColumns, numericOnly } from "@/test/numeric";

const path = `${F}/valuations`;

describe("The tab Valuation of a fund (adviser-portal-managed-funds FU11)", () => {
  it("shows each day with its figures, and marks an incomplete day with the number of its lines", async () => {
    renderFund(path, {
      [path]: page([valuation(), valuation({ date: "2026-12-23", assets: 1290000, liabilities: 0, netAssetValue: 1290000, complete: false, incompleteLines: 2 })]),
    });

    const table = await screen.findByRole("table", { name: "Fund valuations" });
    expect(tableRows(table)).toEqual([
      ["Day", "Assets", "Liabilities", "Net asset value", ""],
      ["2026-12-24", "1,310,250.52", "6,250.00", "1,304,000.52", ""],
      ["2026-12-23", "1,290,000.00", "0.00", "1,290,000.00", "Incomplete (2)"],
    ]);
    expect(numericColumns(table)).toEqual(numericOnly(["Assets", "Liabilities", "Net asset value"]));
    expect(within(table).getByRole("link", { name: "2026-12-24" })).toHaveAttribute("href", `${path}/2026-12-24`);
    expect(screen.getByRole("link", { name: "Valuation" })).toHaveAttribute("aria-current", "page");
  });

  it("filters by the days and by incomplete days, and turns the page", async () => {
    const { requests } = renderFund(path, { [path]: page([valuation()], 45) });

    await screen.findByRole("table", { name: "Fund valuations" });
    expect(filterBar(document.body).notStandard).toEqual({ From: "short", To: "short" });
    fireEvent.click(screen.getByRole("button", { name: "Next" }));
    await waitFor(() => expect(queriesTo(requests, path)).toHaveLength(2));
    fireEvent.change(screen.getByLabelText("From"), { target: { value: "2026-12-01" } });
    fireEvent.change(screen.getByLabelText("To"), { target: { value: "2026-12-20" } });
    fireEvent.click(screen.getByRole("checkbox", { name: "Incomplete days only" }));

    await waitFor(() => expect(queriesTo(requests, path).at(-1)).toEqual({
      from: "2026-12-01", to: "2026-12-20", complete: "false", page: "1", pageSize: "20",
    }));
    expect(queriesTo(requests, path).slice(0, 2)).toEqual([{ page: "1", pageSize: "20" }, { page: "2", pageSize: "20" }]);
  });

  it.each([
    ["whose first day has come", "2026-09-01", "This fund is not valued yet."],
    ["whose first day is ahead", "2999-01-01", "This fund is not valued yet. Its first day is 2999-01-01."],
  ])("says that a fund %s is not valued yet", async (_fund, startDate, sentence) => {
    renderFund(path, { [F]: fund({ startDate, valuedThrough: null }), [path]: page([]) });

    expect(await screen.findByText(sentence)).toBeInTheDocument();
    expect(screen.queryByRole("table")).not.toBeInTheDocument();
  });

  it("says that no day matches the filters", async () => {
    renderFund(`${path}?complete=false`, { [path]: page([]) });

    expect(await screen.findByText("No day matches these filters.")).toBeInTheDocument();
    expect(screen.queryByText(/not valued yet/)).not.toBeInTheDocument();
  });
});
