import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { problem } from "@/test/fees";
import { incomeCall, incomeSummary, lossSummary, renderTax, settingsCall, T, taxedFund, taxSettings } from "@/test/fundTax";
import { F, page, queriesTo, requestsOf, tableRows } from "@/test/managedFunds";
import { numericColumns, numericOnly } from "@/test/numeric";

const path = `${T}/income`;
const table = () => screen.findByRole("table", { name: "Income by the day" });
const first = { page: "1", pageSize: "20" };

describe("The tab Income of the tax of a fund (adviser-portal-fund-income FI18)", () => {
  it("shows each day with its totals to 8 decimals and its credits to 2, in the order of the read", async () => {
    const { requests } = renderTax(path, {
      [incomeCall]: page([incomeSummary({ date: "2027-10-07", complete: false, incompleteLines: 2 }), lossSummary(), incomeSummary()]),
    });

    const days = await table();
    expect(tableRows(days)).toEqual([
      ["Day", "Tax year", "Assessable income", "Deductions", "Taxable amount", "Not income", "Imputation credits", "Foreign tax credits", ""],
      ["2027-10-07", "2028", "4,215.63196721", "50.09786301", "4,165.53410420", "0.00000000", "1,050.00", "0.00", "Not complete (2)"],
      ["2027-10-06", "2028", "33.97868852", "50.06301370", "-16.08432518Tax loss of the day", "2,361.60000000", "0.00", "354.24", ""],
      ["2027-10-01", "2028", "4,215.63196721", "50.09786301", "4,165.53410420", "0.00000000", "1,050.00", "0.00", ""],
    ]);
    expect(numericColumns(days)).toEqual(
      numericOnly(["Assessable income", "Deductions", "Taxable amount", "Not income", "Imputation credits", "Foreign tax credits"]),
    );
    expect(within(days).getByRole("link", { name: "2027-10-06" })).toHaveAttribute("href", `${path}/2027-10-06`);
    expect(within(days).getByText("Not complete (2)")).toHaveClass("text-status-attention-foreground");
    expect(within(days).getByText("Tax loss of the day")).not.toHaveClass("text-status-attention-foreground");
    expect(screen.getByText(
      "What the fund earned on each day, as the platform works it out for tax. A day is worked out two days after it, stored once and never changed. Every amount is in NZD.",
    )).toBeInTheDocument();
    expect(queriesTo(requests, incomeCall)).toEqual([first]);
  });

  it("goes through its pages", async () => {
    const { requests } = renderTax(path, { [incomeCall]: page([incomeSummary()], 41) });

    await table();
    fireEvent.click(screen.getByRole("button", { name: "Next" }));
    await waitFor(() => expect(queriesTo(requests, incomeCall)).toEqual([first, { page: "2", pageSize: "20" }]));
  });

  it("says that the days could not be read", async () => {
    renderTax(path, { [incomeCall]: () => problem(500, {}) });

    expect(await screen.findByText("The income of the fund could not be read.")).toBeInTheDocument();
  });
});

describe("The filters of the tab Income (adviser-portal-fund-income FI19)", () => {
  it("are sent, kept in the address, and go back to the first page", async () => {
    const { requests, router } = renderTax(`${path}?page=3`, { [incomeCall]: page([incomeSummary()], 60) });

    await table();
    fireEvent.change(screen.getByLabelText("From"), { target: { value: "2027-10-01" } });
    fireEvent.change(screen.getByLabelText("To"), { target: { value: "2027-10-31" } });
    fireEvent.click(screen.getByRole("checkbox", { name: "Days that are not complete only" }));
    fireEvent.change(screen.getByLabelText("Tax year"), { target: { value: "2028" } });

    const all = { from: "2027-10-01", to: "2027-10-31", complete: "false", taxYear: "2028" };
    await waitFor(() => expect(queriesTo(requests, incomeCall).at(-1)).toEqual({ ...all, ...first }));
    expect(queriesTo(requests, incomeCall)[0]).toEqual({ page: "3", pageSize: "20" });
    expect(Object.fromEntries(new URLSearchParams(router.state.location.search))).toEqual(all);
  });

  it("start with what the address has", async () => {
    const { requests } = renderTax(`${path}?from=2027-10-01&taxYear=2028&complete=false`, { [incomeCall]: page([incomeSummary()]) });

    await table();
    expect(screen.getByLabelText("From")).toHaveValue("2027-10-01");
    expect(screen.getByLabelText("Tax year")).toHaveValue("2028");
    expect(screen.getByRole("checkbox", { name: "Days that are not complete only" })).toBeChecked();
    expect(queriesTo(requests, incomeCall)).toEqual([{ from: "2027-10-01", taxYear: "2028", complete: "false", ...first }]);
  });

  it("send a tax year once it is typed, and follow the address when it goes back", async () => {
    const { requests, router } = renderTax(path, { [incomeCall]: page([incomeSummary()]) });

    await table();
    for (const value of ["2", "20", "202", "2028"]) {
      fireEvent.change(screen.getByLabelText("Tax year"), { target: { value } });
    }
    await waitFor(() => expect(queriesTo(requests, incomeCall)).toHaveLength(2));
    expect(queriesTo(requests, incomeCall)[1]).toEqual({ taxYear: "2028", ...first });
    await router.navigate(-1);
    await waitFor(() => expect(screen.getByLabelText("Tax year")).toHaveValue(""));
    expect(router.state.location.search).toBe("");
  });

  it.each([
    ["From", "from=2027-13-01", { From: ["From must be a date in the format yyyy-MM-dd."] }],
    ["To", "to=2027-13-01", { To: ["To must be a date in the format yyyy-MM-dd."] }],
    ["Tax year", "taxYear=next", { TaxYear: ["TaxYear must be a whole number."] }],
  ])("show a 400 at the filter %s", async (label, search, errors) => {
    renderTax(`${path}?${search}`, { [incomeCall]: () => problem(400, { errors }) });

    const words = await screen.findByText(Object.values(errors)[0][0]);
    expect(words.closest("[data-slot=form-part]")).toContainElement(screen.getByLabelText(label));
    expect(screen.queryByRole("table")).not.toBeInTheDocument();
  });

  it("say that no day matches", async () => {
    renderTax(`${path}?complete=false`, { [incomeCall]: page([]) });

    expect(await screen.findByText("No day matches these filters.")).toBeInTheDocument();
  });
});

describe("The tab Income with no income (adviser-portal-fund-income FI20)", () => {
  it("says that a fund has no tax settings, with the link to Overview, and sends no list call", async () => {
    const { requests } = renderTax(path, { [F]: taxedFund({ multiRatePieFrom: null, incomeThrough: null }) });

    const words = await screen.findByText(/^This fund has no tax settings\./);
    expect(within(words.parentElement as HTMLElement).getByRole("link", { name: "Overview" })).toHaveAttribute("href", T);
    expect(requestsOf(requests, "GET", incomeCall)).toHaveLength(0);
    expect(screen.queryByLabelText("From")).not.toBeInTheDocument();
  });

  it.each([
    ["with the first day of settings that are pending", { multiRatePieFrom: "2027-11-01", state: "Pending" }, true],
    ["and nothing more for settings in effect", {}, false],
  ])("says that none is worked out yet, %s, and sends no list call", async (_case, overrides, says) => {
    const { requests } = renderTax(path, {
      [F]: taxedFund({ multiRatePieFrom: "2027-11-01", incomeThrough: null, valuedThrough: "2027-09-30" }),
      [settingsCall]: taxSettings({ incomeThrough: null, ...overrides }),
    });

    expect(await screen.findByText("No income is worked out yet.")).toBeInTheDocument();
    expect(screen.queryAllByText("The tax settings take effect on 2027-11-01.")).toHaveLength(says ? 1 : 0);
    expect(requestsOf(requests, "GET", incomeCall)).toHaveLength(0);
  });
});
