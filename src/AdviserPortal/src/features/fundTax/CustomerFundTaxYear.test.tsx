import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";
import { CustomerTaxTab } from "@/features/customers/CustomerDetailPage";
import { chooseOption, optionsOf } from "@/test/chooseOption";
import { adviser, feeUser, json, problem, renderFees, stubBrowser } from "@/test/fees";
import { holderC, investorProfile, taxSummary, untaxedSummary } from "@/test/fundTax";
import { fundId, fundName, fundReads, page, requestsOf, tableRows } from "@/test/managedFunds";
import { numericColumns, numericOnly } from "@/test/numeric";
import { reportableTaxYears, taxYearLabel } from "@/shared/time/taxYears";

const { customerId } = holderC;
const at = `/customers/${customerId}/tax`;
const profileCall = `/users/customers/${customerId}/tax-profile`;
const [latest, before] = reportableTaxYears();
const yearCall = (year: number) => `/users/customers/${customerId}/tax-years/${year}`;
const ofYear = (managedFundTax: unknown) => ({ taxYear: latest, closed: false, closedThrough: null, events: ["EVENT-OF-THE-LEDGER"], managedFundTax });
const otherFund = { managedFundId: "f-2", managedFundName: "Example Growth Fund", symbol: "EXGF", accountId: "a-9", accountName: "C USD" };
const waits = "text-status-attention-foreground";
const route = { path: "/customers/:id/tax", element: <CustomerTaxTab /> };
const render = (answers: Record<string, unknown>, me = feeUser()) =>
  renderFees(me, [route], at, fundReads({ [profileCall]: investorProfile(), [`${profileCall}/investor-rate-notices`]: page([]), ...answers }));
const section = async () => (await screen.findByRole("heading", { level: 2, name: "Managed funds in a tax year" })).closest("section") as HTMLElement;
const show = async () => fireEvent.click(within(await section()).getByRole("button", { name: "Show" }));
const table = () => screen.findByRole("table", { name: "Managed funds in a tax year" });

beforeEach(() => stubBrowser(at));

describe("The managed funds of a Customer in a tax year (adviser-portal-fund-tax-statements TS30)", () => {
  it.each([["a TenantAdmin", feeUser()], ["an Adviser", adviser()]])("offers %s every tax year that can be read, and reads none until Show", async (_who, me) => {
    const { requests } = render({ [yearCall(latest)]: ofYear({ summaries: [], notices: [] }) }, me);

    const block = await section();
    await screen.findByRole("heading", { level: 2, name: "Investor rate for managed funds" });
    expect(await optionsOf("Tax year")).toEqual(reportableTaxYears().map(taxYearLabel));
    fireEvent.keyDown(screen.getByRole("listbox"), { key: "Escape" });
    for (const words of [
      "The Tax Year Income Summary of the same tax year lists these rows in its section 8, in no total of its other sections. The Fund Tax Statement shows each quarter, the rate and the credits. Both are run on the tab Reports.",
      "The tax year of a managed fund is cut by UTC date. The rest of a customer's tax year is cut by New Zealand time.",
    ]) {
      expect(within(block).getByText(words)).toBeInTheDocument();
    }
    expect(requests.filter((request) => request.url.includes("/tax-years"))).toEqual([]);
    expect(requests.filter((request) => request.url.includes("/period-close"))).toEqual([]);
  });

  it("shows the summaries of the year, in the order of the read, and a line for each notice", async () => {
    const { requests, store } = render({
      [yearCall(latest)]: ofYear({
        summaries: [taxSummary(), taxSummary({ ...otherFund, netTax: -42, final: false, through: "2027-12-31", certificateReference: "J8N3R5TWE-2028" }), untaxedSummary()],
        notices: [{ notice: "FundTaxYearNotFinal", managedFundId: "f-2" }],
      }),
    });

    await show();
    const funds = await table();
    expect(tableRows(funds)).toEqual([
      ["Fund", "Account", "Reference", "Taxable income or loss", "Of which not taxed by the fund", "Tax paid by the fund", "Tax credits the fund used",
        "Rate at the end of the year", "State"],
      [`${fundName} (EXBF)`, "B NZD", "J8N3R5TWD-2028", "2,915.38", "0.00", "150.16paid for the unit holder", "570.08", "28 %", "Final"],
      ["Example Growth Fund (EXGF)", "C USD", "J8N3R5TWE-2028", "2,915.38", "0.00", "-42.00credited to the unit holder", "570.08", "28 %",
        "Not final: applied through 2027-12-31"],
      [`${fundName} (EXBF)`, "D NZD", "M2Q9XTB4K-2028", "1,166.12", "1,166.12", "0.00", "0.00", "0 %", "Final"],
    ]);
    expect(numericColumns(funds)).toEqual(numericOnly(["Taxable income or loss", "Of which not taxed by the fund", "Tax paid by the fund", "Tax credits the fund used"]));
    expect(within(funds).getByRole("link", { name: "C USD" })).toHaveAttribute("href", "/accounts/a-9");
    expect(within(funds).getByText("Not final: applied through 2027-12-31")).toHaveClass(waits);
    expect(screen.getByText(
      `Example Growth Fund: the tax of this fund for tax year ${latest} is not final. The row shows the quarters applied so far.`,
    )).toHaveClass(waits);
    expect(requestsOf(requests, "GET", yearCall(latest))).toHaveLength(1);
    // The section holds nothing else of the read.
    expect(JSON.stringify(store.getState())).not.toContain("EVENT-OF-THE-LEDGER");
  });

  it("reads the year that is chosen, and shows nothing of another one under it", async () => {
    const { requests } = render({
      [yearCall(latest)]: ofYear({ summaries: [taxSummary()], notices: [] }),
      [yearCall(before)]: ofYear({ summaries: [], notices: [] }),
    });

    await show();
    await table();
    await chooseOption("Tax year", taxYearLabel(before));
    expect(screen.queryByRole("table", { name: "Managed funds in a tax year" })).not.toBeInTheDocument();
    expect(requestsOf(requests, "GET", yearCall(before))).toEqual([]);
    await show();
    expect(await screen.findByText(`No income of a managed fund was attributed to this customer in tax year ${before}.`)).toBeInTheDocument();
    expect(requestsOf(requests, "GET", yearCall(before))).toHaveLength(1);
  });

  it("reads the year again at each press", async () => {
    let summaries: unknown[] = [];
    const { requests } = render({ [yearCall(latest)]: () => json(ofYear({ summaries, notices: [] })) });

    await show();
    await screen.findByText(/^No income of a managed fund was attributed/);
    summaries = [taxSummary({ managedFundId: fundId })];
    await show();
    expect(await table()).toBeInTheDocument();
    expect(requestsOf(requests, "GET", yearCall(latest))).toHaveLength(2);
  });

  it.each([
    ["the message of a 400", 400, { errors: { taxYear: ["Tax year must be 2009 or later."] } }, "Tax year must be 2009 or later."],
    ["a sentence for another failure", 500, {}, "The tax year could not be read."],
  ])("shows %s at the section", async (_case, status, body, words) => {
    render({ [yearCall(latest)]: () => problem(status, body) });

    await show();
    await waitFor(async () => expect(within(await section()).getByText(words)).toBeInTheDocument());
    expect(screen.queryByRole("table", { name: "Managed funds in a tax year" })).not.toBeInTheDocument();
  });
});
