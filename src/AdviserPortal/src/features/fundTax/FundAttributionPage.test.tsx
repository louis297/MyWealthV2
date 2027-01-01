import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { problem } from "@/test/fees";
import { attributedFund, attributedReads, attribution, attributionLine, attributionsCall, holderC, holderE, renderTax, T } from "@/test/fundTax";
import { F, page, queriesTo, requestsOf, tableRows } from "@/test/managedFunds";
import { numericColumns, numericOnly } from "@/test/numeric";
import { formatInstant } from "@/shared/time/instant";

const day = "2027-12-31";
const path = `${T}/attributions/${day}`;
const call = `${attributionsCall}/${day}`;
const linesCall = `${call}/lines`;
const render = (at: string, answers: Record<string, unknown> = {}) =>
  renderTax(at, { ...attributedReads, [call]: attribution(), [linesCall]: page([attributionLine()]), ...answers });
const heading = (date = day) => screen.findByRole("heading", { level: 2, name: `Attribution of ${date}` });
const figure = (label: string) => screen.getByText(label, { selector: "dt,p" }).parentElement;
const notComplete =
  "This day is not complete: the fund income of the day leaves out what the platform could not work out. The attribution shares the figures as they are stored. A quarter with such a day is held until a person releases it.";
const noUnit = "No unit was on issue at the end of the day before, so the day has no line and the whole amount is not attributed.";

describe("The attribution of a day (adviser-portal-fund-tax FT3)", () => {
  it("shows its figures, its tax year, when it was stored and the fund income of the day", async () => {
    render(path);

    await heading();
    for (const [label, value] of [
      ["Units on issue at the end of the day before", "800,000.0000"], ["Taxable amount", "300.00000000"], ["Attributed", "300.00000000"],
      ["Not attributed", "0.00000000"], ["Imputation credits", "0.00"], ["Foreign tax credits", "400.00"], ["Lines", "4"],
      ["Stored", formatInstant("2028-01-02T13:00:52Z")],
    ]) {
      expect(figure(label)).toHaveTextContent(`${label}${value}`);
    }
    expect(screen.getByText("Tax year 2028")).toBeInTheDocument();
    expect(screen.getByText("Every amount is in NZD.")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "The fund income of this day" })).toHaveAttribute("href", `${T}/income/2027-12-31`);
  });

  it.each([
    ["2027-12-29", null, "2027-12-30"],
    ["2027-12-30", "2027-12-29", "2027-12-31"],
    ["2027-12-31", "2027-12-30", null],
  ])("links on %s to the day before, %s, and the day after, %s", async (date, before, after) => {
    render(`${T}/attributions/${date}`, { [`${attributionsCall}/${date}`]: attribution({ date }), [`${attributionsCall}/${date}/lines`]: page([]) });

    await heading(date);
    const href = (name: string) => screen.queryByRole("link", { name })?.getAttribute("href") ?? null;
    expect(href("Day before")).toBe(before && `${T}/attributions/${before}`);
    expect(href("Day after")).toBe(after && `${T}/attributions/${after}`);
  });

  it("shows none of its three sentences for a complete day that is shared in full", async () => {
    render(path);

    await heading();
    expect(screen.queryByText(notComplete)).not.toBeInTheDocument();
    expect(screen.queryByText(noUnit)).not.toBeInTheDocument();
    expect(screen.queryByText(/^Not attributed: /)).not.toBeInTheDocument();
  });

  it("says that a day is not complete", async () => {
    render(path, { [call]: attribution({ complete: false }) });

    expect(await screen.findByText(notComplete)).toHaveClass("text-status-attention-foreground");
  });

  it("says that no unit was on issue, and what was not attributed", async () => {
    render(path, {
      [call]: attribution({ unitsOnIssue: 0, attributedAmount: 0, unattributedAmount: 300, lineCount: 0 }), [linesCall]: page([]),
    });

    expect(await screen.findByText(noUnit)).toBeInTheDocument();
    expect(screen.getByText(
      "Not attributed: 300.00000000. It is what the rounding of the shares left, or the amount of a day with no unit on issue. The platform works out no tax on it.",
    )).toBeInTheDocument();
  });

  it.each([-0.00000001, 0.00000002])("says what the rounding left, %d", async (unattributedAmount) => {
    render(path, { [call]: attribution({ unattributedAmount }) });

    expect(await screen.findByText(/^Not attributed: -?0\.0000000[12]\. /)).toBeInTheDocument();
  });
});

describe("The lines of the attribution of a day (adviser-portal-fund-tax FT4)", () => {
  it("show each account with its share to 8 decimals, in the order of the read", async () => {
    const { requests } = render(path, {
      [linesCall]: page([attributionLine(), attributionLine({ ...holderE, units: 200000.5, amount: -75.00000001, imputationCredit: 1.5, foreignTaxCredit: 100 })], 41),
    });

    const lines = await screen.findByRole("table", { name: "Lines" });
    expect(tableRows(lines)).toEqual([
      ["Customer", "Account", "Units", "Amount", "Imputation credit", "Foreign tax credit"],
      ["Customer C", "C NZD", "120,000.0000", "45.00000000", "0.00000000", "60.00000000"],
      ["Customer E", "E NZD", "200,000.5000", "-75.00000001", "1.50000000", "100.00000000"],
    ]);
    expect(numericColumns(lines)).toEqual(numericOnly(["Units", "Amount", "Imputation credit", "Foreign tax credit"]));
    expect(within(lines).getByRole("link", { name: "Customer C" })).toHaveAttribute("href", `/customers/${holderC.customerId}`);
    expect(within(lines).getByRole("link", { name: "C NZD" })).toHaveAttribute("href", `/accounts/${holderC.accountId}`);
    expect(screen.getByText(
      "A share is the figure of the day, times the units of the account, divided by the units on issue, to 8 decimals.",
    )).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Next" }));
    await waitFor(() => expect(queriesTo(requests, linesCall)).toEqual([{ page: "1", pageSize: "20" }, { page: "2", pageSize: "20" }]));
  });

  it("are the line of one account with accountId in the address, which the days beside keep and All lines drops", async () => {
    const { requests, router } = render(`${path}?accountId=${holderC.accountId}`);

    await screen.findByRole("table", { name: "Lines" });
    expect(queriesTo(requests, linesCall)).toEqual([{ accountId: holderC.accountId, page: "1", pageSize: "20" }]);
    expect(screen.getByText(/^Only one account/)).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Day before" })).toHaveAttribute("href", `${T}/attributions/2027-12-30?accountId=${holderC.accountId}`);

    fireEvent.click(screen.getByRole("link", { name: "All lines" }));
    await waitFor(() => expect(queriesTo(requests, linesCall).at(-1)).toEqual({ page: "1", pageSize: "20" }));
    expect(router.state.location.search).toBe("");
    expect(screen.queryByText(/^Only one account/)).not.toBeInTheDocument();
  });

  it("say that the account has none on this day", async () => {
    render(`${path}?accountId=${holderC.accountId}`, { [linesCall]: page([]) });

    expect(await screen.findByText("This account has no line on this day: it held no unit at the end of the day before.")).toBeInTheDocument();
  });

  it.each([["a day with no attribution", 404], ["an address that is no date", 400]])("are not read for %s", async (_case, status) => {
    const { requests } = render(path, { [call]: () => problem(status, {}) });

    expect(await screen.findByText("This day is not attributed.")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "All days" })).toHaveAttribute("href", `${T}/attributions`);
    expect(requestsOf(requests, "GET", linesCall)).toHaveLength(0);
  });

  it("are not read for a fund with no tax settings", async () => {
    const { requests } = render(path, { [F]: attributedFund({ multiRatePieFrom: null, incomeThrough: null, attributedThrough: null }) });

    expect(await screen.findByText(/^This fund has no tax settings\./)).toBeInTheDocument();
    expect(requestsOf(requests, "GET", call)).toHaveLength(0);
  });
});
