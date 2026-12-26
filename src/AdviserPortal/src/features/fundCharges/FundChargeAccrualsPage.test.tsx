import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { chooseOption } from "@/test/chooseOption";
import { accrual, accruals, charges, expense, expenses, noCharges } from "@/test/fundCharges";
import { F, page, queriesTo, renderFund, tableRows } from "@/test/managedFunds";
import { numericColumns, numericOnly } from "@/test/numeric";

const path = `${charges}/accruals`;
const ofExpense = accrual({
  date: "2026-12-23", kind: "Expense", fundExpenseId: "e-1", fundExpenseName: "Example audit fee", base: null, ratePercent: null, managementFeeRateId: null,
  amount: 54.34782609,
});

describe("The accruals by the day (adviser-portal-fund-charges FC14)", () => {
  it("shows each accrual with its assets, its rate, its 8 decimals and the mark of something left out", async () => {
    const { requests } = renderFund(path, {
      ...noCharges, [accruals]: page([accrual({ complete: false }), ofExpense, accrual({ date: "2026-12-22", amount: 35.9 })]),
    });

    await screen.findByRole("heading", { level: 2, name: "Accruals by the day" });
    const table = await screen.findByRole("table", { name: "Accruals by the day" });
    expect(tableRows(table)).toEqual([
      ["Day", "Charge", "Assets of the day", "Rate", "Amount", ""],
      ["2026-12-24", "Management fee", "1,310,250.52", "1% a year", "35.89727452", "On a value with something left out"],
      ["2026-12-23", "Example audit fee", "", "", "54.34782609", ""],
      ["2026-12-22", "Management fee", "1,310,250.52", "1% a year", "35.90000000", ""],
    ]);
    expect(numericColumns(table)).toEqual(numericOnly(["Assets of the day", "Rate", "Amount"]));
    expect(within(table).getByRole("link", { name: "2026-12-24" })).toHaveAttribute("href", `${F}/valuations/2026-12-24`);
    expect(screen.getByText(
      "An accrual is written once and never changed. A day accrued on a value with something left out is not worked out again.",
    )).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "All charges" })).toHaveAttribute("href", charges);
    expect(queriesTo(requests, accruals)).toEqual([{ page: "1", pageSize: "20" }]);
  });

  it("filters by the charge, the days and what was left out, in the address", async () => {
    const { requests, router } = renderFund(path, { ...noCharges, [expenses]: page([expense()]), [accruals]: page([accrual()], 45) });
    const last = () => queriesTo(requests, accruals).at(-1);

    await screen.findByRole("table");
    fireEvent.click(screen.getByRole("button", { name: "Next" }));
    await waitFor(() => expect(last()).toEqual({ page: "2", pageSize: "20" }));
    await waitFor(() => expect(queriesTo(requests, expenses)).toEqual([{ pageSize: "100" }]));
    await chooseOption("Charge", "Example audit fee");
    await waitFor(() => expect(last()).toEqual({ fundExpenseId: "e-1", page: "1", pageSize: "20" }));
    await chooseOption("Charge", "Management fee");
    await waitFor(() => expect(last()).toEqual({ kind: "ManagementFee", page: "1", pageSize: "20" }));
    fireEvent.change(screen.getByLabelText("From"), { target: { value: "2026-12-01" } });
    fireEvent.change(screen.getByLabelText("To"), { target: { value: "2026-12-24" } });
    fireEvent.click(screen.getByRole("checkbox", { name: "Only days with something left out" }));
    await waitFor(() => expect(last()).toEqual({
      kind: "ManagementFee", complete: "false", from: "2026-12-01", to: "2026-12-24", page: "1", pageSize: "20",
    }));
    expect(router.state.location.search).toContain("complete=false");
  });

  it("opens on the charge of the address", async () => {
    const { requests } = renderFund(`${path}?fundExpenseId=e-1`, { ...noCharges, [expenses]: page([expense()]), [accruals]: page([ofExpense]) });

    await waitFor(() => expect(screen.getByLabelText("Charge")).toHaveTextContent("Example audit fee"));
    expect(queriesTo(requests, accruals)).toEqual([{ fundExpenseId: "e-1", page: "1", pageSize: "20" }]);
  });

  it.each([
    ["", "Nothing is accrued yet."],
    ["?complete=false", "No accrual is in this filter."],
  ])("says that there is none: '%s'", async (search, sentence) => {
    renderFund(`${path}${search}`, noCharges);

    expect(await screen.findByText(sentence)).toBeInTheDocument();
  });
});
