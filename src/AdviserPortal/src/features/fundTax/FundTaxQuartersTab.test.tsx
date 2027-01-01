import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { chooseOption, optionsOf } from "@/test/chooseOption";
import { problem } from "@/test/fees";
import { attributedFund, attributedReads, notApplied, quartersCall, quarterSummary, renderTax, T } from "@/test/fundTax";
import { F, page, queriesTo, tableRows } from "@/test/managedFunds";
import { numericColumns, numericOnly } from "@/test/numeric";

const path = `${T}/quarters`;
const table = () => screen.findByRole("table", { name: "Quarters" });
const first = { page: "1", pageSize: "20" };
const render = (at: string, list: unknown, answers: Record<string, unknown> = {}) => renderTax(at, { ...attributedReads, [quartersCall]: list, ...answers });
const waits = "text-status-attention-foreground";

describe("The tab Quarters of the tax of a fund (adviser-portal-fund-tax FT6)", () => {
  it("shows each quarter with its status, its payment and its two days, in the order of the read", async () => {
    const ofYear = (quarter: number) => ({ id: `q-${quarter}`, quarter });
    const { requests } = render(path, page([
      quarterSummary({ ...ofYear(4), ...notApplied, status: "Held", complete: false }),
      quarterSummary({ ...ofYear(3), ...notApplied, status: "Ready", complete: true }),
      quarterSummary({ ...ofYear(2), paymentStatus: "Due" }),
      quarterSummary({ ...ofYear(1), paymentStatus: "Due", taxPayable: -42 }),
      quarterSummary({ id: "q-0", taxYear: 2027, quarter: 4, paymentStatus: "None", taxPayable: 0 }),
      quarterSummary({ id: "q-00", taxYear: 2027, quarter: 3 }),
    ]));

    const quarters = await table();
    const days = "2027-12-29 to 2027-12-31";
    const two = ["2028-01-31", "2028-02-29"];
    const figures = ["5", "4,500.00000000"];
    expect(tableRows(quarters)).toEqual([
      ["Quarter", "Status", "Lines", "Attributed", "For Inland Revenue", "Applied on", "Payment", "One month after", "Two months after"],
      [`Quarter 4 of tax year 2028${days}`, "HeldA day is not complete", ...figures, "", "", "", ...two],
      [`Quarter 3 of tax year 2028${days}`, "Ready to apply", ...figures, "", "", "", ...two],
      [`Quarter 2 of tax year 2028${days}`, "Applied", ...figures, "120.53", "2028-01-03", "To pay, not recorded", ...two],
      [`Quarter 1 of tax year 2028${days}`, "Applied", ...figures, "-42.00", "2028-01-03", "A refund, not recorded", ...two],
      [`Quarter 4 of tax year 2027${days}`, "Applied", ...figures, "0.00", "2028-01-03", "Nothing to pay", ...two],
      [`Quarter 3 of tax year 2027${days}`, "Applied", ...figures, "120.53", "2028-01-03", "Recorded", ...two],
    ]);
    expect(numericColumns(quarters)).toEqual(numericOnly(["Lines", "Attributed", "For Inland Revenue"]));
    expect(within(quarters).getByRole("link", { name: "Quarter 2 of tax year 2028" })).toHaveAttribute("href", `${path}/q-2`);
    for (const words of ["Held", "A day is not complete", "To pay, not recorded", "A refund, not recorded"]) {
      expect(within(quarters).getByText(words)).toHaveClass(waits);
    }
    for (const words of ["Ready to apply", "Nothing to pay", "Recorded"]) {
      expect(within(quarters).getByText(words)).not.toHaveClass(waits);
    }
    expect(screen.getByText("Every amount is in NZD.")).toBeInTheDocument();
    expect(queriesTo(requests, quartersCall)).toEqual([first]);
  });

  it("says when a quarter is worked out and applied, and what the two days are", async () => {
    render(path, page([quarterSummary()]));

    await table();
    expect(screen.getByText(
      "The tax of a quarter is worked out when every day of it is attributed. The valuation run applies it when it next deals a pricing day of the fund, at the unit price of that day.",
    )).toBeInTheDocument();
    expect(screen.getByText(
      "The platform works out the two days from the last day of the quarter: the last day of the month after it, and of the second month after it. It sends no reminder and stops nothing on either day.",
    )).toBeInTheDocument();
  });

  it("sends its three filters, keeps them in the address, and goes back to the first page", async () => {
    const { requests, router } = render(`${path}?page=2`, page([quarterSummary()], 60));

    await table();
    expect(await optionsOf("Status")).toEqual(["All", "Held", "Ready to apply", "Applied"]);
    fireEvent.keyDown(screen.getByRole("listbox"), { key: "Escape" });
    await chooseOption("Status", "Applied");
    fireEvent.click(screen.getByRole("checkbox", { name: "Open quarters only" }));
    fireEvent.change(screen.getByLabelText("Tax year"), { target: { value: "2028" } });

    const all = { status: "Applied", open: "true", taxYear: "2028" };
    await waitFor(() => expect(queriesTo(requests, quartersCall).at(-1)).toEqual({ ...all, ...first }));
    expect(queriesTo(requests, quartersCall)[0]).toEqual({ page: "2", pageSize: "20" });
    expect(Object.fromEntries(new URLSearchParams(router.state.location.search))).toEqual(all);
  });

  it("starts with what the address has, and goes through its pages", async () => {
    const { requests } = render(`${path}?open=true&taxYear=2028`, page([quarterSummary()], 41));

    await table();
    expect(screen.getByRole("checkbox", { name: "Open quarters only" })).toBeChecked();
    fireEvent.click(screen.getByRole("button", { name: "Next" }));
    const asked = { open: "true", taxYear: "2028", pageSize: "20" };
    await waitFor(() => expect(queriesTo(requests, quartersCall)).toEqual([{ ...asked, page: "1" }, { ...asked, page: "2" }]));
  });

  it("starts with every quarter", async () => {
    render(path, page([quarterSummary()]));

    await table();
    expect(screen.getByRole("checkbox", { name: "Open quarters only" })).not.toBeChecked();
  });

  it.each([
    ["Status", "status=Late", { Status: ["Status must be one or more of Held, Ready, Applied, comma-separated."] }],
    ["Tax year", "taxYear=next", { TaxYear: ["TaxYear must be a whole number."] }],
  ])("shows a 400 at the filter %s", async (label, search, errors) => {
    render(`${path}?${search}`, () => problem(400, { errors }));

    const words = await screen.findByText(Object.values(errors)[0][0]);
    expect(words.closest("[data-slot=form-part]")).toContainElement(screen.getByLabelText(label));
  });

  it.each([
    ["no quarter", {}, "", "No quarter of this fund is worked out yet."],
    ["no unit", { [F]: attributedFund({ unit: null }) }, "", "A fund with no unit has no tax quarter."],
    ["no quarter for its filter", {}, "?open=true", "No quarter matches these filters."],
  ])("says so for a fund with %s", async (_case, answers, search, words) => {
    render(`${path}${search}`, page([]), answers);

    expect(await screen.findByText(words)).toBeInTheDocument();
  });

  it("says that the quarters could not be read", async () => {
    render(path, () => problem(500, {}));

    expect(await screen.findByText("The quarters of the fund could not be read.")).toBeInTheDocument();
  });
});
