import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { problem } from "@/test/fees";
import { checkRow, checksCall, L, limitedFund, renderLimits } from "@/test/fundLimits";
import { mixRow } from "@/test/fundUpdates";
import { F, page, pathOf, queriesTo, tableRows } from "@/test/managedFunds";

const path = `${L}/checks`;
const table = () => screen.findByRole("table", { name: "Checks" });
const targetInvestmentMix = [mixRow("CashAndCashEquivalents", 10, 5, 20), mixRow("AustralasianEquities", 80, 35, 90), mixRow("ListedProperty", 10)];

describe("The ranges of today (adviser-portal-fund-limits FL17)", () => {
  it("shows each row of the target mix of today with its range, and links to the form that owns them", async () => {
    renderLimits(path, { [F]: limitedFund({ targetInvestmentMix }), [checksCall]: page([checkRow()]) });

    expect(tableRows(await screen.findByRole("table", { name: "The ranges of today" }))).toEqual([
      ["Asset category", "Target", "Range"],
      ["Cash and cash equivalents", "10%", "5% to 20%"],
      ["Australasian equities", "80%", "35% to 90%"],
      ["Listed property", "10%", "No range"],
    ]);
    expect(screen.getByRole("link", { name: "Target mix" })).toHaveAttribute("href", `${F}/fund-updates/target-mix`);
    expect(screen.getByText("A range is stated on a row of the target investment mix, for a day to come. Only a row with a range is checked.")).toBeInTheDocument();
    // The form of a mix is of the fund updates: nothing is typed here but the filters of the list.
    expect(screen.queryByRole("button", { name: "Save" })).not.toBeInTheDocument();
  });

  it("says of a fund with no target mix that no range is checked", async () => {
    renderLimits(path, { [checksCall]: page([checkRow()]) });

    expect(await screen.findByText("This fund has no target investment mix, so no range is checked.")).toBeInTheDocument();
    expect(screen.queryByRole("table", { name: "The ranges of today" })).not.toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Target mix" })).toBeInTheDocument();
  });
});

describe("The checks of a fund (adviser-portal-fund-limits FL18)", () => {
  it("shows a check with its counts and figures, and one with no limit, in the order of the read, and reads no breach", async () => {
    const { requests } = renderLimits(path, {
      [checksCall]: page([
        checkRow(),
        checkRow({ date: "2028-05-07", complete: false, outsideCount: 2, notCheckedCount: 6, unknownPercent: null }),
        checkRow({ date: "2028-05-06", lineCount: 0, outsideCount: 0, unitsOnIssue: 0, investorCount: 0, largestInvestorPercent: null, unknownPercent: null }),
        checkRow({ date: "2028-05-05", lineCount: 6, outsideCount: 0, unknownPercent: 4.5, unitsOnIssue: 1250000.123456 }),
      ]),
    });

    const checks = await table();
    expect(tableRows(checks)).toEqual([
      ["Day", "Limits", "Outside", "Not checked", "Units on issue", "Investors", "Largest investor", "In no category"],
      ["2028-05-08", "8", "3", "0", "812,400.0000", "9", "49.2206%", "0.00%"],
      ["2028-05-07A limit could not be checked", "8", "2", "6", "812,400.0000", "9", "49.2206%", ""],
      ["2028-05-06", "No limit", "0", "0", "0.0000", "0", "", ""],
      ["2028-05-05", "6", "0", "0", "1,250,000.123456", "9", "49.2206%", "4.50%"],
    ]);
    expect(within(checks).getByRole("link", { name: "2028-05-08" })).toHaveAttribute("href", `${path}/2028-05-08`);
    const [, first, , third] = within(checks).getAllByRole("row");
    expect(within(first).getByText("3")).toHaveAttribute("data-tone", "attention");
    expect(third.querySelector("[data-tone]")).toBeNull();
    expect(screen.getByText(
      "A check is stored once and is never worked out again. A late booking, a new asset category of an Instrument and a change of the target mix or of the tax settings do not reach a stored check.",
    )).toBeInTheDocument();
    expect(requests.map(pathOf)).toEqual([F, checksCall]);
  });

  it("sends From, To and the box, keeps them in the address, and pages", async () => {
    const { requests, router } = renderLimits(path, { [checksCall]: page([checkRow()], 45) });
    await table();

    fireEvent.click(screen.getByRole("button", { name: "Next" }));
    await waitFor(() => expect(queriesTo(requests, checksCall).at(-1)).toEqual({ page: "2", pageSize: "20" }));
    fireEvent.change(screen.getByLabelText("From"), { target: { value: "2028-05-01" } });
    fireEvent.change(screen.getByLabelText("To"), { target: { value: "2028-05-31" } });
    fireEvent.click(screen.getByRole("checkbox", { name: "Only days with a limit outside" }));
    await waitFor(() => expect(queriesTo(requests, checksCall).at(-1)).toEqual({
      from: "2028-05-01", to: "2028-05-31", outsideOnly: "true", page: "1", pageSize: "20",
    }));
    expect(Object.fromEntries(new URLSearchParams(router.state.location.search))).toEqual({ from: "2028-05-01", to: "2028-05-31", outsideOnly: "true" });
  });

  it("says that no day is checked yet, and that none is in a filter", async () => {
    const { unmount } = renderLimits(path, { [F]: limitedFund({ limitsCheckedThrough: null }), [checksCall]: page([]) });
    expect(await screen.findByText("No day is checked yet. A day is checked when it is dealt, two days after it at the earliest.")).toBeInTheDocument();
    unmount();

    renderLimits(`${path}?outsideOnly=true`, { [checksCall]: page([]) });
    expect(await screen.findByText("No day is in this filter.")).toBeInTheDocument();
  });

  it("says of a fund with no unit that its limits are not checked, and reads no check", async () => {
    const { requests } = renderLimits(path, { [F]: limitedFund({ unit: null, limitsCheckedThrough: null }) });

    expect(await screen.findByText("This fund has no unit, so its limits are not checked. A breach can still be recorded.")).toBeInTheDocument();
    expect(screen.queryByRole("table")).not.toBeInTheDocument();
    expect(requests.map(pathOf)).toEqual([F]);
  });

  it("shows the message of a refused day at its field, and a read that failed in a sentence", async () => {
    const { unmount } = renderLimits(`${path}?from=2028-06-30&to=2028-04-01`, { [checksCall]: () => problem(400, { errors: { From: ["From must not be after To."] } }) });
    expect((await screen.findByText("From must not be after To.")).closest("[data-slot=form-part]")).toContainElement(screen.getByLabelText("From"));
    unmount();

    renderLimits(path, { [checksCall]: () => new Response("", { status: 500 }) });
    expect(await screen.findByText("The checks could not be read.")).toBeInTheDocument();
  });
});
