import { screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { chooseOption } from "@/test/chooseOption";
import { officer } from "@/test/complianceOfficer";
import { feeUser } from "@/test/fees";
import { bo, charges, expense, expenses, noCharges, proposed } from "@/test/fundCharges";
import { F, fund, page, queriesTo, renderFund, tableRows } from "@/test/managedFunds";
import { numericColumns, numericOnly } from "@/test/numeric";

const section = async () => (await screen.findByRole("heading", { level: 2, name: "Expenses" })).closest("section")!;

describe("The section Expenses of the tab Charges (adviser-portal-fund-charges FC1, FC5)", () => {
  it("stands between Management fee and Payments, with its sentence", async () => {
    renderFund(charges, noCharges);

    expect(await section()).toHaveTextContent(
      "An expense is a cost of running this fund, spread evenly over its days. One person enters it and another approves it. It is paid back to the firm when a person asks, up to what has accrued.",
    );
    expect(screen.getAllByRole("heading", { level: 2 }).map((title) => title.textContent)).toEqual(["Management fee", "Expenses", "Payments"]);
    expect(await screen.findByText("This fund has no expense.")).toBeInTheDocument();
  });

  it("shows each expense with its days, the amount of a day, its status and the three amounts as sent", async () => {
    const { requests } = renderFund(charges, {
      ...noCharges,
      [expenses]: page([
        proposed({ id: "e-3", name: "Example legal fee", lastDay: "2099-12-31" }),
        expense(),
        expense({
          id: "e-2", name: "Example printing", to: "2026-12-31", lastDay: "2026-11-15",
          stopped: { lastDay: "2026-11-15", reason: "Ended early", by: bo, at: "2026-11-15T00:00:00Z" },
        }),
      ]),
    });

    const table = await within(await section()).findByRole("table", { name: "Expenses" });
    expect(tableRows(table)).toEqual([
      ["Name", "Amount", "Days", "A day", "Status", "Accrued", "Paid", "To pay now"],
      ["Example legal fee", "5,000.00", "2099-10-01 to 2099-12-31", "54.34782609", "Proposed, waits for a second person", "0.00000000", "0.00", "0.00"],
      ["Example audit fee", "5,000.00", "2026-10-01 to 2099-12-31", "54.34782609", "Approved", "4,619.56521765", "1,000.00", "3,619.56"],
      ["Example printing", "5,000.00", "2026-10-01 to 2026-11-15, of 2026-12-31", "54.34782609", "Approved, stopped after 2026-11-15", "4,619.56521765", "1,000.00", "3,619.56"],
    ]);
    expect(numericColumns(table)).toEqual(numericOnly(["Amount", "A day", "Accrued", "Paid", "To pay now"]));
    expect(within(table).getByRole("link", { name: "Example audit fee" })).toHaveAttribute("href", `${charges}/expenses/e-1`);
    expect([...table.querySelectorAll("[data-tone]")].map((mark) => mark.textContent)).toEqual(["Proposed, waits for a second person"]);
    expect(queriesTo(requests, expenses)).toEqual([{ page: "1", pageSize: "20" }]);
  });

  it("filters by the status, and says that none has it", async () => {
    const { requests } = renderFund(charges, {
      ...noCharges, [expenses]: (request: Request) => (new URL(request.url).searchParams.has("status") ? page([]) : page([expense()])),
    });

    await screen.findByRole("table", { name: "Expenses" });
    await chooseOption("Status", "Proposed");

    expect(await screen.findByText("No expense has this status.")).toBeInTheDocument();
    await waitFor(() => expect(queriesTo(requests, expenses).at(-1)).toEqual({ status: "Proposed", page: "1", pageSize: "20" }));
  });

  it.each([
    ["a TenantAdmin of an Open fund", feeUser(), "Open", 1],
    ["a TenantAdmin of a Closed fund", feeUser(), "Closed", 0],
    ["a ComplianceOfficer", officer(), "Open", 0],
  ])("offers %s New expense: %#", async (_who, me, status, count) => {
    renderFund(charges, { ...noCharges, [F]: fund({ status }) }, me);

    const links = within(await section()).queryAllByRole("link", { name: "New expense" });
    expect(links.map((link) => link.getAttribute("href"))).toEqual(count === 1 ? [`${charges}/expenses/new`] : []);
  });
});
