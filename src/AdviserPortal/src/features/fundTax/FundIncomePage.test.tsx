import { screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { problem } from "@/test/fees";
import { firstDay, incomeCall, lossDay, renderTax, settingsCall, T, taxedFund, taxSettings } from "@/test/fundTax";
import { F, requestsOf } from "@/test/managedFunds";

const path = (date: string) => `${T}/income/${date}`;
const call = (date: string) => `${incomeCall}/${date}`;
const head = async (date: string) =>
  (await screen.findByRole("heading", { level: 2, name: `Fund income of ${date}` })).closest("section") as HTMLElement;

/** Each label of the head with the figure and the note under it. */
function figures(root: HTMLElement) {
  const labels = ["Assessable income", "Deductions", "Taxable amount", "Not income", "Imputation credits", "Foreign tax credits"];
  return Object.fromEntries(
    labels.map((label) => [label, [...(within(root).getByText(label).parentElement as HTMLElement).children].slice(1).map((part) => part.textContent)]),
  );
}

describe("The head of the income of a day (adviser-portal-fund-income FI21)", () => {
  it("shows the six figures, the tax year with its days, when it was worked out and its links", async () => {
    const { requests } = renderTax(path("2027-10-01"), { [call("2027-10-01")]: firstDay() });

    const root = await head("2027-10-01");
    expect(figures(root)).toEqual({
      "Assessable income": ["4,215.63196721"],
      Deductions: ["50.09786301"],
      "Taxable amount": ["4,165.53410420"],
      "Not income": ["0.00000000"],
      "Imputation credits": ["1,050.00"],
      "Foreign tax credits": ["0.00"],
    });
    expect(root).toHaveTextContent("Tax year 2028, of 366 days.");
    expect(root).toHaveTextContent("Worked out 2027-10-04 02:00.");
    expect(within(root).getByRole("link", { name: "Fund valuation of this day" })).toHaveAttribute("href", `${F}/valuations/2027-10-01`);
    expect(within(root).getByRole("link", { name: "All days" })).toHaveAttribute("href", `${T}/income`);
    expect(root).not.toHaveTextContent("Tax loss of the day");
    expect(root).not.toHaveTextContent("This day is not complete");
    expect(requestsOf(requests, "GET", call("2027-10-01"))).toHaveLength(1);
    expect(requestsOf(requests, "GET", incomeCall)).toHaveLength(0);
  });

  it("says under a taxable amount below 0 that the day has a tax loss", async () => {
    renderTax(path("2027-10-06"), { [call("2027-10-06")]: lossDay() });

    const root = await head("2027-10-06");
    expect(figures(root)).toMatchObject({
      "Taxable amount": ["-16.08432518", "Tax loss of the day"],
      "Not income": ["2,361.60000000"],
      "Foreign tax credits": ["354.24"],
    });
  });

  it.each([
    ["2027-10-01", null, "2027-10-02"],
    ["2027-10-06", "2027-10-05", "2027-10-07"],
    ["2027-10-07", "2027-10-06", null],
  ])("opens the neighbouring days of %s that have an income", async (date, before, after) => {
    renderTax(path(date), { [call(date)]: firstDay({ date }) });

    const root = await head(date);
    const to = (name: string) => within(root).queryByRole("link", { name })?.getAttribute("href") ?? null;
    expect([to("Day before"), to("Day after")]).toEqual([before && path(before), after && path(after)]);
  });
});

describe("A day that is not complete or has no income (adviser-portal-fund-income FI20, FI22)", () => {
  it("says how many lines could not be worked out, in the tone of something that waits", async () => {
    renderTax(path("2027-10-01"), { [call("2027-10-01")]: firstDay({ complete: false, incompleteLines: 2 }) });

    expect(within(await head("2027-10-01")).getByText(
      "This day is not complete: 2 line(s) could not be worked out. The totals leave out those lines and their credits, so they are not the income of the fund. The day is not worked out again.",
    )).toHaveClass("text-status-attention-foreground");
  });

  it.each([["2027-10-09", 404], ["yesterday", 400]])("says of %s, which answers %i, that no income is worked out", async (date, status) => {
    renderTax(path(date), { [call(date)]: () => problem(status, { errors: { Date: ["Date must be a date in the format yyyy-MM-dd."] } }) });

    const root = await head(date);
    expect(root).toHaveTextContent("No income is worked out for this day.");
    expect(within(root).getByRole("link", { name: "All days" })).toHaveAttribute("href", `${T}/income`);
    expect(root).not.toHaveTextContent("Date must be");
  });

  it("says that the income could not be read", async () => {
    renderTax(path("2027-10-01"), { [call("2027-10-01")]: () => problem(500, {}) });

    expect(await screen.findByText("The fund income could not be read.")).toBeInTheDocument();
  });

  it("sends no read for a fund with no tax settings", async () => {
    const { requests } = renderTax(path("2027-10-01"), {
      [F]: taxedFund({ multiRatePieFrom: null, incomeThrough: null }), [settingsCall]: taxSettings(), [call("2027-10-01")]: firstDay(),
    });

    expect(within(await screen.findByText(/^This fund has no tax settings\./)).getByRole("link", { name: "Overview" })).toHaveAttribute("href", T);
    await waitFor(() => expect(requestsOf(requests, "GET", F)).toHaveLength(1));
    expect(requestsOf(requests, "GET", call("2027-10-01"))).toHaveLength(0);
  });
});
