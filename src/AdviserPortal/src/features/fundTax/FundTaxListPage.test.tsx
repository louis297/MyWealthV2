import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { officer } from "@/test/complianceOfficer";
import { feeUser, json } from "@/test/fees";
import { renderTax, taxedFund } from "@/test/fundTax";
import { F, fund, fundName, page, queriesTo, tableRows } from "@/test/managedFunds";
import { numericColumns, numericOnly } from "@/test/numeric";

const path = "/fund-tax";
const list = "/managed-funds";
const behind = "The income of this fund is behind its valuation.";
const named = (id: string, name: string, overrides: Record<string, unknown> = {}) => taxedFund({ id, name, ...overrides });

describe("The page Fund tax (adviser-portal-fund-income FI4; adviser-portal-fund-tax FT23)", () => {
  it("shows each fund with the state of its tax, in the order of the read, from the one list call", async () => {
    const { requests } = renderTax(path, {
      [list]: page([
        taxedFund({ incomeThrough: "2027-10-05", valuedThrough: "2027-10-07", attributedThrough: "2027-10-04", openFundTaxQuarters: 2 }),
        named("f2", "Example Growth Fund", { incomeThrough: null, valuedThrough: null, multiRatePieFrom: "2027-11-01" }),
        named("f3", "Example Income Fund", { multiRatePieFrom: null, incomeThrough: null, baseCurrency: "USD", status: "Closed", isActive: false }),
      ]),
    });

    const table = await screen.findByRole("table", { name: "Funds" });
    expect(tableRows(table)).toEqual([
      ["Fund", "Base currency", "Status", "Tax settings from", "Income worked out through", "Valued through", "Attributed through", "Open quarters"],
      [`${fundName}${behind}`, "NZD", "Open", "2027-10-01", "2027-10-05", "2027-10-07", "2027-10-04", "2"],
      ["Example Growth Fund", "NZD", "Open", "2027-11-01", "Not worked out yet", "Not valued yet", "Not yet", "0"],
      ["Example Income Fund", "USD", "Closed", "No tax settings", "", "2027-10-07", "", ""],
    ]);
    expect(numericColumns(table)).toEqual(numericOnly(["Open quarters"]));
    expect(within(table).getByRole("link", { name: fundName })).toHaveAttribute("href", `${F}/tax`);
    const [some, none] = ["2", "0"].map((count) => within(table).getByRole("link", { name: count }));
    expect(some).toHaveAttribute("href", `${F}/tax/quarters?open=true`);
    expect(some).toHaveClass("text-status-attention-foreground");
    expect(none).not.toHaveClass("text-status-attention-foreground");
    expect(screen.getByRole("heading", { level: 1, name: "Fund tax" })).toBeInTheDocument();
    expect(screen.getAllByText("Every date on this page is a UTC date.")).toHaveLength(1);
    expect(requests.filter((request) => request.url.includes(list)).map((request) => new URL(request.url).pathname)).toEqual([`/api${list}`]);
  });

  it("asks for the Open funds, and for every fund when the box is ticked, from the first page", async () => {
    const { requests } = renderTax(path, { [list]: page([taxedFund()], 25) });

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
    renderTax(path, { [list]: page([]) });

    expect(await screen.findByText("Your firm has no managed fund.")).toBeInTheDocument();
    expect(screen.queryByRole("table")).not.toBeInTheDocument();
  });

  it("says that the funds could not be read", async () => {
    renderTax(path, { [list]: () => json({}, 500) });

    expect(await screen.findByText("The funds could not be read.")).toBeInTheDocument();
  });

  it.each([["a TenantAdmin", feeUser()], ["a ComplianceOfficer", officer()]])("has no action for %s, and does not redirect with one fund", async (_who, me) => {
    const { router } = renderTax(path, { [list]: page([taxedFund()]) }, me);

    await screen.findByRole("table", { name: "Funds" });
    expect(screen.getAllByRole("button").map((button) => button.textContent)).toEqual(["Previous", "Next"]);
    expect(screen.getAllByRole("link").map((link) => link.textContent)).toEqual([fundName, "0"]);
    expect(router.state.location.pathname).toBe(path);
  });
});

describe("A fund whose income is behind (adviser-portal-fund-income FI5)", () => {
  it.each([
    ["the income stops before the day it is valued through", { incomeThrough: "2027-10-05" }],
    ["no income is worked out, and the fund is valued on the first day of its settings", { incomeThrough: null, valuedThrough: "2027-10-01" }],
  ])("has its sentence under its name when %s, in the tone of something that waits", async (_case, overrides) => {
    renderTax(path, { [list]: page([taxedFund(overrides)]) });

    const words = await screen.findByText(behind);
    expect(words.closest("td")).toHaveTextContent(fundName);
    expect(words).toHaveClass("text-status-attention-foreground");
  });

  it.each([
    ["it has no tax settings", { multiRatePieFrom: null, incomeThrough: null }],
    ["its first day is after the day it is valued through", { multiRatePieFrom: "2027-10-08", incomeThrough: null }],
    ["its income is worked out through that day", {}],
    ["it is not valued yet", { valuedThrough: null, incomeThrough: null }],
    // adviser-portal-fund-limits FL31: no income is worked out after the last PIE day.
    ["its income is worked out through its last PIE day, before the day it is valued through", { incomeThrough: "2027-10-05", multiRatePieTo: "2027-10-05" }],
  ])("has none when %s", async (_case, overrides) => {
    renderTax(path, { [list]: page([taxedFund(overrides), fund({ id: "f2", name: "Example Growth Fund" })]) });

    await screen.findByRole("table", { name: "Funds" });
    expect(screen.queryByText(behind)).not.toBeInTheDocument();
  });
});

describe("A fund with a last PIE day (adviser-portal-fund-limits FL31)", () => {
  it("has the day under its name, and no other fund has one", async () => {
    renderTax(path, { [list]: page([taxedFund({ multiRatePieTo: "2028-03-31" }), named("f2", "Example Growth Fund")]) });

    const table = await screen.findByRole("table", { name: "Funds" });
    expect(tableRows(table).slice(1).map(([name]) => name)).toEqual([`${fundName}Last PIE day 2028-03-31.`, "Example Growth Fund"]);
  });

  it.each([
    ["before its last PIE day, which has passed", { incomeThrough: "2027-10-04", multiRatePieTo: "2027-10-05" }],
    ["before the day it is valued through, with a last PIE day to come", { incomeThrough: "2027-10-05", multiRatePieTo: "2028-03-31" }],
    ["nowhere yet", { incomeThrough: null, multiRatePieTo: "2027-10-05" }],
  ])("is still behind when its income is worked out %s", async (_case, overrides) => {
    renderTax(path, { [list]: page([taxedFund(overrides)]) });

    expect(await screen.findByText(behind)).toHaveClass("text-status-attention-foreground");
  });
});
