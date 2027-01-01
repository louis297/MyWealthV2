import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { officer } from "@/test/complianceOfficer";
import { adviser, feeUser } from "@/test/fees";
import { L, limitedFund, renderLimits } from "@/test/fundLimits";
import { fundName, page, pathOf, queriesTo, tableRows } from "@/test/managedFunds";

const path = "/fund-limits";
const list = "/managed-funds";

describe("The page Fund limits (adviser-portal-fund-limits FL1, FL3)", () => {
  it.each([["a TenantAdmin", feeUser()], ["a ComplianceOfficer", officer()]])("shows %s each fund with the state of its limits, from the one list call, and no action", async (_who, me) => {
    const { requests } = renderLimits(path, {
      [list]: page([
        limitedFund(),
        limitedFund({ id: "f2", name: "Example Growth Fund", multiRatePieTo: "2029-03-31", openLimitBreaches: 0, unassessedLimitBreaches: 0 }),
        limitedFund({ id: "f3", name: "Example New Fund", limitsCheckedThrough: null, multiRatePieFrom: null, openLimitBreaches: 0, unassessedLimitBreaches: 0 }),
        limitedFund({ id: "f4", name: "Example Closed Fund", unit: null, limitsCheckedThrough: null, status: "Closed", isActive: false, multiRatePieFrom: null, openLimitBreaches: 1, unassessedLimitBreaches: 1 }),
      ]),
    }, me);

    const table = await screen.findByRole("table", { name: "Funds" });
    expect(tableRows(table)).toEqual([
      ["Fund", "Status", "Checked through", "Open breaches", "Not assessed", "Stated as a multi-rate PIE"],
      [fundName, "Open", "2028-05-14", "3", "2", "From 2027-12-29"],
      ["Example Growth Fund", "Open", "2028-05-14", "0", "0", "From 2027-12-29 through 2029-03-31"],
      ["Example New Fund", "Open", "Not checked yet", "0", "0", "No tax settings"],
      ["Example Closed Fund", "Closed", "No unit", "1", "1", "No tax settings"],
    ]);
    expect(within(table).getByRole("link", { name: fundName })).toHaveAttribute("href", L);
    expect(screen.getByRole("heading", { level: 1, name: "Fund limits" })).toBeInTheDocument();
    expect(screen.getAllByText("Every date on this page is a UTC date.")).toHaveLength(1);
    expect(screen.getByText("The platform checks the limits of a fund for each day, two days after it at the earliest. A breach stops nothing.")).toBeInTheDocument();
    expect(screen.getAllByRole("button").map((button) => button.textContent)).toEqual(["Previous", "Next"]);
    expect(requests.map(pathOf)).toEqual([list]);
  });

  it("links a number of breaches that nobody assessed to those breaches, in the tone of something that waits, and a 0 to nothing", async () => {
    renderLimits(path, { [list]: page([limitedFund(), limitedFund({ id: "f2", name: "Example Growth Fund", unassessedLimitBreaches: 0 })]) });

    const table = await screen.findByRole("table", { name: "Funds" });
    const waits = within(table).getByRole("link", { name: "2" });
    expect(waits).toHaveAttribute("href", `${L}?assessed=false`);
    expect(waits).toHaveClass("text-status-attention-foreground");
    expect(within(table).getAllByRole("link")).toHaveLength(3);
  });

  it("asks for the Open funds, and for every fund when the box is ticked, from the first page, and stays on the page with one fund", async () => {
    const { requests } = renderLimits(path, { [list]: page([limitedFund()], 25) });

    await screen.findByRole("table", { name: "Funds" });
    const box = screen.getByRole("checkbox", { name: "Show closed funds" });
    expect(box).not.toBeChecked();
    fireEvent.click(screen.getByRole("button", { name: "Next" }));
    await waitFor(() => expect(queriesTo(requests, list)).toHaveLength(2));
    fireEvent.click(box);
    await waitFor(() => expect(queriesTo(requests, list)).toEqual([
      { enabledOnly: "true", page: "1", pageSize: "20" },
      { enabledOnly: "true", page: "2", pageSize: "20" },
      { page: "1", pageSize: "20" },
    ]));
  });

  it("says that the firm has no managed fund", async () => {
    renderLimits(path, { [list]: page([]) });

    expect(await screen.findByText("Your firm has no managed fund.")).toBeInTheDocument();
    expect(screen.queryByRole("table")).not.toBeInTheDocument();
  });

  it("says that the funds could not be read", async () => {
    renderLimits(path, { [list]: () => new Response("", { status: 500 }) });

    expect(await screen.findByText("The funds could not be read.")).toBeInTheDocument();
  });

  it("sends an Adviser to /forbidden, with no call (FL1)", async () => {
    const { requests } = renderLimits(path, {}, adviser());

    expect(await screen.findByText("Forbidden page")).toBeInTheDocument();
    expect(requests).toEqual([]);
  });
});
