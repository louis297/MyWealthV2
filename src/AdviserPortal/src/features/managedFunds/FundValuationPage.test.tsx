import { screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { formatInstant } from "@/shared/time/instant";
import { problem } from "@/test/fees";
import { F, fund, fundAccountId, fundName, otherFundAccountId, renderFund, tableRows, valuation } from "@/test/managedFunds";
import { numericColumns, numericOnly } from "@/test/numeric";

const day = "2026-12-23";
const path = `${F}/valuations/${day}`;
const base = { corporateActionId: undefined, side: "Asset", status: "Counted", fx: null };
const nzd = {
  ...base, kind: "Account", accountId: fundAccountId, accountName: "Example NZD", currency: "NZD", amount: 1250.5, value: 1250.5, cash: 250.5,
  holdingsValue: 1000, valuationComplete: true, unvaluedCount: 0,
};
const usd = {
  ...nzd, accountId: otherFundAccountId, accountName: "Example USD", currency: "USD", amount: 600, value: 1000, cash: 0, holdingsValue: 600,
  valuationComplete: false, unvaluedCount: 1, fx: { rate: 1.666667, date: "2026-12-22", source: "Simulator" },
};
const dividend = {
  ...base, kind: "DividendReceivable", accountId: otherFundAccountId, accountName: "Example USD", corporateActionId: "ca-1", symbol: "AAPL",
  name: "Apple Inc.", exDay: "2026-12-20", currency: "USD", grossAmount: 100, foreignTax: 15, amount: 85, value: null, status: "NoRate",
};
const expense = {
  ...base, side: "Liability", kind: "ExpensePayable", accountId: null, accountName: null, currency: "NZD", amount: 42.5, value: 42.5,
};
const stored = (overrides: Record<string, unknown> = {}) => ({
  ...valuation({ date: day }), managedFundId: "x", lines: [nzd, usd, dividend, expense], valuedAt: "2026-12-25T13:02:00Z", ...overrides,
});

describe("The fund valuation of a day (adviser-portal-managed-funds FU12 to FU14)", () => {
  it("shows the totals, and the two tables in the order of the read, with the rate of a line", async () => {
    renderFund(path, { [path]: stored() });

    expect(await screen.findByRole("heading", { level: 2, name: `Fund valuation of ${day}` })).toBeInTheDocument();
    expect(screen.getByRole("heading", { level: 1, name: fundName })).toBeInTheDocument();
    for (const figure of ["1,310,250.52 NZD", "6,250.00 NZD", "1,304,000.52 NZD"]) {
      expect(screen.getByText(figure)).toBeInTheDocument();
    }
    expect(screen.getByText(`Stored ${formatInstant("2026-12-25T13:02:00Z")}`)).toBeInTheDocument();
    const assets = screen.getByRole("table", { name: "Assets" });
    expect(tableRows(assets)).toEqual([
      ["What", "Currency", "Amount", "Exchange rate", "Value in NZD", "Status"],
      ["Example NZDCash 250.50, holdings 1,000.00", "NZD", "1,250.50", "", "1,250.50", ""],
      ["Example USDCash 0.00, holdings 600.001 holding(s) could not be valued", "USD", "600.00", "1.6666672026-12-22, Simulator", "1,000.00", ""],
      ["Dividend not yet paidAAPL Apple Inc., ex day 2026-12-20Gross 100.00, foreign tax 15.00Corporate action", "USD", "85.00", "", "—", "No exchange rate"],
    ]);
    expect(numericColumns(assets)).toEqual(numericOnly(["Amount", "Exchange rate", "Value in NZD"]));
    expect(within(assets).getByRole("link", { name: "Example USD" })).toHaveAttribute("href", `/accounts/${otherFundAccountId}/valuation?date=${day}`);
    expect(within(assets).getByRole("link", { name: "Corporate action" })).toHaveAttribute("href", "/corporate-actions/ca-1");
    expect(screen.getByText("Interest that the fund's bank has not paid yet is in no line.")).toBeInTheDocument();
    expect(screen.queryByText(/^This day is incomplete/)).not.toBeInTheDocument();
  });

  it.each([
    ["ApplicationsReceivable", "Asset", "Applications not yet paid in"],
    ["RedemptionsPayable", "Liability", "Redemptions not yet paid"],
    ["ManagementFeePayable", "Liability", "Management fee not yet paid"],
    ["ExpensePayable", "Liability", "Expense not yet paid"],
  ])("shows a line of the kind %s with the words of its kind, its amount and its value", async (kind, side, words) => {
    renderFund(path, { [path]: stored({ lines: [{ ...expense, kind, side }] }) });

    const table = await screen.findByRole("table", { name: side === "Asset" ? "Assets" : "Liabilities" });
    const [, cells] = tableRows(table);
    expect(cells[0]).toContain(words);
    expect(cells.slice(1)).toEqual(["NZD", "42.50", "", "42.50", ""]);
  });

  it("shows what the two lines of a charge owe, with a link to the expense and no account (adviser-portal-fund-charges FC17)", async () => {
    const fee = { ...expense, kind: "ManagementFeePayable", amount: 861.53, value: 861.53, accrued: 1930.02345678, paid: 1068.49 };
    const cost = { ...expense, accrued: 4619.56521765, paid: 1000, fundExpenseId: "e-1", fundExpenseName: "Example audit fee" };
    renderFund(path, { [path]: stored({ lines: [fee, cost] }) });

    const rows = within(await screen.findByRole("table", { name: "Liabilities" }));
    const [first, second] = rows.getAllByRole("row").slice(1).map((row) => within(row).getAllByRole("cell")[0]);
    expect(first).toHaveTextContent("Management fee not yet paidAccrued 1,930.02345678, paid 1,068.49");
    expect(second).toHaveTextContent("Expense not yet paid: Example audit feeAccrued 4,619.56521765, paid 1,000.00");
    expect(rows.getAllByRole("link").map((link) => [link.textContent, link.getAttribute("href")])).toEqual([
      ["Expense not yet paid: Example audit fee", `${F}/charges/expenses/e-1`],
    ]);
  });

  it("says that a rate was too old, and that nothing is owed", async () => {
    renderFund(path, { [path]: stored({ lines: [{ ...usd, status: "StaleRate" }] }) });

    expect(await screen.findByText("The exchange rate is too old")).toBeInTheDocument();
    expect(screen.getByText("Nothing owed on this day.")).toBeInTheDocument();
    expect(screen.queryByRole("table", { name: "Liabilities" })).not.toBeInTheDocument();
  });

  it("says what an incomplete day leaves out", async () => {
    renderFund(path, { [path]: stored({ complete: false, incompleteLines: 2 }) });

    expect(await screen.findByText(
      "This day is incomplete: 2 line(s) could not be counted in full. The totals leave out what could not be counted, so they are not the net asset value of the fund. The day is not worked out again.",
    )).toBeInTheDocument();
  });

  it.each([
    [day, "2026-12-22", "2026-12-24"],
    ["2026-12-24", "2026-12-23", null],
    ["2026-09-01", null, "2026-09-02"],
  ])("opens the days beside %s", async (date, before, after) => {
    const at = `${F}/valuations/${date}`;
    renderFund(at, { [F]: fund(), [at]: stored({ date }) });

    await screen.findByRole("heading", { level: 2, name: `Fund valuation of ${date}` });
    expect(screen.queryByRole("link", { name: "Day before" })?.getAttribute("href") ?? null).toBe(before && `${F}/valuations/${before}`);
    expect(screen.queryByRole("link", { name: "Day after" })?.getAttribute("href") ?? null).toBe(after && `${F}/valuations/${after}`);
  });

  it("says that a day has no fund valuation, with the way back to the tab", async () => {
    renderFund(path, { [path]: () => problem(404, {}) });

    expect(await screen.findByText("This day is not valued.")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "All fund valuations" })).toHaveAttribute("href", `${F}/valuations`);
  });
});

describe("The income of the day of a fund valuation (adviser-portal-fund-income FI30)", () => {
  it.each([
    ["the first day of the tax settings", { multiRatePieFrom: day, incomeThrough: "2026-12-24" }, true],
    ["the last day with an income", { multiRatePieFrom: "2026-11-01", incomeThrough: day }, true],
    ["a day before the tax settings", { multiRatePieFrom: "2026-12-24", incomeThrough: "2026-12-24" }, false],
    ["a day after the last income", { multiRatePieFrom: "2026-11-01", incomeThrough: "2026-12-22" }, false],
    ["a fund with no income yet", { multiRatePieFrom: "2026-11-01", incomeThrough: null }, false],
    ["a fund with no tax settings", {}, false],
  ])("is linked beside all fund valuations, or not, for %s", async (_case, overrides, isLinked) => {
    renderFund(path, { [F]: fund(overrides), [path]: stored() });

    const all = await screen.findByRole("link", { name: "All fund valuations" });
    const links = within(all.parentElement as HTMLElement).queryAllByRole("link", { name: "Fund income of this day" });
    expect(links.map((link) => link.getAttribute("href"))).toEqual(isLinked ? [`${F}/tax/income/${day}`] : []);
  });
});

describe("The lines of the money that moves with a deal (adviser-portal-fund-dealing UD27)", () => {
  it.each([
    ["ApplicationsReceivable", "Asset", "Applications not yet paid in", "Assets"],
    ["RedemptionsPayable", "Liability", "Redemptions not yet paid", "Liabilities"],
  ])("shows the pricing day of %s and links to its settlement", async (kind, side, words, name) => {
    const settlement = "5e5e5e5e-0000-0000-0000-000000000001";
    renderFund(path, {
      [path]: stored({ lines: [{ ...expense, kind, side, dealingSettlementId: settlement, pricingDay: "2026-12-22", direction: "Applications" }] }),
    });

    const table = await screen.findByRole("table", { name });
    expect(tableRows(table)[1][0]).toBe(`${words}Pricing day 2026-12-22Dealing settlement`);
    expect(within(table).getByRole("link", { name: "Dealing settlement" })).toHaveAttribute("href", `${F}/dealing/settlements/${settlement}`);
  });
});

describe("The lines of a compensation (adviser-portal-fund-pricing-errors PE34)", () => {
  it("links what the firm owes the fund to its pricing error", async () => {
    renderFund(path, {
      [path]: stored({ lines: [{ ...nzd, kind: "CompensationReceivable", amount: 239.3, value: 239.3, pricingErrorId: "e-1" }] }),
    });

    const table = await screen.findByRole("table", { name: "Assets" });
    expect(tableRows(table)[1]).toEqual(["Compensation not yet paid by the firmPricing error", "NZD", "239.30", "", "239.30", ""]);
    expect(within(table).getByRole("link", { name: "Pricing error" })).toHaveAttribute("href", `${F}/pricing-errors/e-1`);
  });

  it("shows the day of what the fund owes former unit holders, and links to its settlement", async () => {
    renderFund(path, {
      [path]: stored({
        lines: [{ ...expense, kind: "CompensationPayable", dealingSettlementId: "s-1", pricingDay: "2026-12-22", direction: "Compensation" }],
      }),
    });

    const table = await screen.findByRole("table", { name: "Liabilities" });
    expect(tableRows(table)[1][0]).toBe("Compensation not yet paid to former unit holdersApplied on 2026-12-22Dealing settlement");
    expect(within(table).getByRole("link", { name: "Dealing settlement" })).toHaveAttribute("href", `${F}/dealing/settlements/s-1`);
  });
});

describe("The lines of the tax of a quarter (adviser-portal-fund-tax FT36)", () => {
  it.each([
    ["TaxPayable", "Liability", "Liabilities", "Tax not yet paid to Inland Revenue"],
    ["TaxReceivable", "Asset", "Assets", "Tax refund not yet received from Inland Revenue"],
  ])("a line %s has its words and its quarter as a link, and names no account", async (kind, side, tableName, words) => {
    renderFund(path, {
      [path]: stored({ lines: [{ ...expense, kind, side, amount: 120.53, value: 120.53, fundTaxQuarterId: "q-3", taxYear: 2028, quarter: 3 }] }),
    });

    const table = await screen.findByRole("table", { name: tableName });
    expect(tableRows(table)[1]).toEqual([`${words}Quarter 3 of tax year 2028`, "NZD", "120.53", "", "120.53", ""]);
    const links = within(table).getAllByRole("link");
    expect(links.map((link) => [link.textContent, link.getAttribute("href")])).toEqual([["Quarter 3 of tax year 2028", `${F}/tax/quarters/q-3`]]);
  });
});
