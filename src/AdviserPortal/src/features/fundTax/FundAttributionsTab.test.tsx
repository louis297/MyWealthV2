import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { problem } from "@/test/fees";
import { attributedFund, attributedReads, attributionsCall, attributionSummary, holderC, holdersCall, quartersCall, renderTax, T } from "@/test/fundTax";
import { F, page, queriesTo, requestsOf, tableRows } from "@/test/managedFunds";
import { numericColumns, numericOnly } from "@/test/numeric";

const path = `${T}/attributions`;
const table = () => screen.findByRole("table", { name: "Attribution by the day" });
const first = { page: "1", pageSize: "20" };
const render = (at: string, list: unknown, reads: Record<string, unknown> = {}) => renderTax(at, { ...attributedReads, [attributionsCall]: list, ...reads });

describe("The tab Attribution of the tax of a fund (adviser-portal-fund-tax FT2)", () => {
  it("shows each day with its amounts to 8 decimals and its credits to 2, in the order of the read", async () => {
    const { requests } = render(path, page([
      attributionSummary(),
      attributionSummary({ date: "2027-12-30", taxableAmount: -5, attributedAmount: -4.99999999, unattributedAmount: -0.00000001, lineCount: 3, complete: false }),
    ]));

    const days = await table();
    expect(tableRows(days)).toEqual([
      ["Day", "Tax year", "Units on issue", "Taxable amount", "Attributed", "Not attributed", "Imputation credits", "Foreign tax credits", "Lines", ""],
      ["2027-12-31", "2028", "800,000.0000", "300.00000000", "300.00000000", "0.00000000", "0.00", "400.00", "4", ""],
      ["2027-12-30", "2028", "800,000.0000", "-5.00000000", "-4.99999999", "-0.00000001", "0.00", "400.00", "3", "Not complete"],
    ]);
    expect(numericColumns(days)).toEqual(
      numericOnly(["Units on issue", "Taxable amount", "Attributed", "Not attributed", "Imputation credits", "Foreign tax credits", "Lines"]),
    );
    expect(within(days).getByRole("link", { name: "2027-12-30" })).toHaveAttribute("href", `${path}/2027-12-30`);
    expect(within(days).getByText("Not complete")).toHaveClass("text-status-attention-foreground");
    expect(screen.getByText("Attributed through 2027-12-31.")).toBeInTheDocument();
    expect(screen.getByText("Every amount is in NZD.")).toBeInTheDocument();
    expect(screen.getByText(
      "The income of a day is shared among the accounts on the unit register by the units each held at the end of the day before. An attribution is stored once and is never changed.",
    )).toBeInTheDocument();
    expect(queriesTo(requests, attributionsCall)).toEqual([first]);
  });

  it("says that no day is attributed yet", async () => {
    render(path, page([]), { [F]: attributedFund({ attributedThrough: null }) });

    expect(await screen.findByText("No day is attributed yet.")).toBeInTheDocument();
    expect(await screen.findByText("No day of this fund is attributed yet.")).toBeInTheDocument();
  });

  it("sends its four filters, keeps them in the address, and goes back to the first page", async () => {
    const { requests, router } = render(`${path}?page=3`, page([attributionSummary()], 60));

    await table();
    fireEvent.change(screen.getByLabelText("From"), { target: { value: "2027-12-29" } });
    fireEvent.change(screen.getByLabelText("To"), { target: { value: "2027-12-31" } });
    fireEvent.click(screen.getByRole("checkbox", { name: "Incomplete days only" }));
    fireEvent.change(screen.getByLabelText("Tax year"), { target: { value: "2028" } });

    const all = { from: "2027-12-29", to: "2027-12-31", complete: "false", taxYear: "2028" };
    await waitFor(() => expect(queriesTo(requests, attributionsCall).at(-1)).toEqual({ ...all, ...first }));
    expect(queriesTo(requests, attributionsCall)[0]).toEqual({ page: "3", pageSize: "20" });
    expect(Object.fromEntries(new URLSearchParams(router.state.location.search))).toEqual(all);
  });

  it("goes through its pages", async () => {
    const { requests } = render(path, page([attributionSummary()], 41));

    await table();
    fireEvent.click(screen.getByRole("button", { name: "Next" }));
    await waitFor(() => expect(queriesTo(requests, attributionsCall)).toEqual([first, { page: "2", pageSize: "20" }]));
  });

  it.each([
    ["From", "from=2027-13-01", { From: ["From must be a date in the format yyyy-MM-dd."] }],
    ["To", "to=2027-13-01", { To: ["To must be a date in the format yyyy-MM-dd."] }],
    ["Tax year", "taxYear=next", { TaxYear: ["TaxYear must be a whole number."] }],
  ])("shows a 400 at the filter %s", async (label, search, errors) => {
    render(`${path}?${search}`, () => problem(400, { errors }));

    const words = await screen.findByText(Object.values(errors)[0][0]);
    expect(words.closest("[data-slot=form-part]")).toContainElement(screen.getByLabelText(label));
    expect(screen.queryByRole("table")).not.toBeInTheDocument();
  });

  it("says that no day matches its filters", async () => {
    render(`${path}?complete=false`, page([]));

    expect(await screen.findByText("No day matches these filters.")).toBeInTheDocument();
  });

  it("says that the days could not be read", async () => {
    render(path, () => problem(500, {}));

    expect(await screen.findByText("The attribution of the fund could not be read.")).toBeInTheDocument();
  });
});

describe("The three tabs for a fund with no tax settings (adviser-portal-fund-tax FT2)", () => {
  it.each([[path, attributionsCall], [`${T}/quarters`, quartersCall], [`${T}/unit-holders`, holdersCall]])(
    "say so on %s with the link to Overview, and send no read of their own", async (at, call) => {
      const { requests } = renderTax(at, { [F]: attributedFund({ multiRatePieFrom: null, incomeThrough: null, attributedThrough: null }) });

      const words = await screen.findByText(/^This fund has no tax settings\./);
      expect(within(words).getByRole("link", { name: "Overview" })).toHaveAttribute("href", T);
      expect(requestsOf(requests, "GET", call)).toHaveLength(0);
    });
});

describe("The tab Attribution opened for one account (adviser-portal-fund-tax FT5)", () => {
  it("keeps the account in the link of each day, and All accounts drops it", async () => {
    const { requests, router } = render(`${path}?from=2027-12-29&accountId=${holderC.accountId}`, page([attributionSummary()]));

    const link = within(await table()).getByRole("link", { name: "2027-12-31" });
    expect(link).toHaveAttribute("href", `${path}/2027-12-31?accountId=${holderC.accountId}`);
    expect(screen.getByText(/^Each day opens on the line of one account\./)).toBeInTheDocument();
    // The list itself is of every account.
    expect(queriesTo(requests, attributionsCall)).toEqual([{ from: "2027-12-29", ...first }]);

    fireEvent.click(screen.getByRole("link", { name: "All accounts" }));
    await waitFor(() => expect(router.state.location.search).toBe("?from=2027-12-29"));
    expect(screen.queryByText(/^Each day opens on the line of one account\./)).not.toBeInTheDocument();
    expect(within(await table()).getByRole("link", { name: "2027-12-31" })).toHaveAttribute("href", `${path}/2027-12-31`);
  });
});
