import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { officer } from "@/test/complianceOfficer";
import { adviser, feeUser, problem } from "@/test/fees";
import { accountTaxLine, exitedLine } from "@/test/fundTax";
import { fundId, fundName, ofFund, page, queriesTo, requestsOf, tableRows } from "@/test/managedFunds";
import { numericColumns, numericOnly } from "@/test/numeric";
import { A, customerId, dealingAccount, renderDealing } from "@/test/unitDealing";

const tab = `${A}/holdings`;
const path = `${A}/fund-tax`;
const call = `${A}/fund-tax-lines`;
const older = { id: "l-old", quarter: 2, from: "2027-07-01", to: "2027-09-30" };
const table = () => screen.findByRole("table", { name: "Tax lines" });
const others: [string, Record<string, unknown>][] = [
  ["an External account", { custodyMode: "External" }],
  ["an account of a managed fund", { ...ofFund, customerId: null, customerName: null }],
];

describe("The tax of managed funds on the tab Holdings (adviser-portal-fund-tax FT30)", () => {
  it("names the latest quarter and links to the tax lines, from one call", async () => {
    const { requests } = renderDealing(tab, { [call]: page([accountTaxLine()], 2) });

    const block = (await screen.findByRole("heading", { level: 2, name: "Tax of managed funds" })).closest("section") as HTMLElement;
    expect(within(block).getByText(`Latest: Quarter 3 of tax year 2028 of ${fundName}: Units issued for a tax credit.`)).toBeInTheDocument();
    expect(within(block).getByRole("link", { name: "Tax of managed funds (2)" })).toHaveAttribute("href", path);
    expect(queriesTo(requests, call)).toEqual([{ pageSize: "1" }]);
    // Under the table of holdings.
    const holdings = screen.getByRole("table", { name: "Holdings" });
    expect(holdings.compareDocumentPosition(block) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it.each([["has none", page([])], ["could not be read", () => problem(500, {})]])("is not there when the account %s", async (_case, answer) => {
    const { requests } = renderDealing(tab, { [call]: answer });

    await screen.findByRole("table", { name: "Holdings" });
    await waitFor(() => expect(requestsOf(requests, "GET", call)).toHaveLength(1));
    expect(screen.queryByRole("heading", { name: "Tax of managed funds" })).not.toBeInTheDocument();
  });

  it.each(others)("is not there for %s, which sends no such call", async (_case, overrides) => {
    const { requests } = renderDealing(tab, { [A]: dealingAccount(overrides), [call]: page([accountTaxLine()]) });

    await screen.findByRole("table", { name: "Holdings" });
    expect(requestsOf(requests, "GET", call)).toHaveLength(0);
    expect(screen.queryByRole("heading", { name: "Tax of managed funds" })).not.toBeInTheDocument();
  });
});

describe("The tax lines of an Account (adviser-portal-fund-tax FT31)", () => {
  const lines = page([accountTaxLine(), { ...accountTaxLine(older), ...exitedLine(), ...older }], 41);

  it("stand under the header and the tabs of the account, with Holdings current", async () => {
    renderDealing(path, { [call]: lines });

    await table();
    expect(screen.getByRole("heading", { level: 1, name: "Mia units" })).toBeInTheDocument();
    expect(screen.getByRole("heading", { level: 2, name: "Tax of managed funds" })).toBeInTheDocument();
    const nav = screen.getByRole("navigation", { name: "Account pages" });
    expect(within(nav).getAllByRole("link").filter((link) => link.getAttribute("aria-current") === "page").map((link) => link.textContent)).toEqual(["Holdings"]);
    expect(within(nav).getAllByRole("link").map((link) => link.textContent)).not.toContain("Tax of managed funds");
    for (const words of [
      "For each quarter in which this account was attributed income of a managed fund, the fund worked out tax at the investor rate of the customer. It took the tax by cancelling units, or gave a credit by issuing units. A quarter is listed once it is applied.",
      "The rate is the one the fund used when the quarter was worked out. A notice recorded later does not change it.",
      "Every amount is in NZD.",
    ]) {
      expect(screen.getByText(words)).toBeInTheDocument();
    }
  });

  it("show each quarter with its fund, its rate, its tax and what was done, in the order of the read", async () => {
    const { requests } = renderDealing(path, { [call]: lines });

    const shown = await table();
    expect(tableRows(shown)).toEqual([
      ["Quarter", "Fund", "Attributed", "Rate", "Tax", "Net tax", "Outcome", ""],
      ["Quarter 3 of tax year 20282027-12-29 to 2027-12-31", `${fundName}EXBF`, "549.00000000", "10.5 %the rate the customer notified", "57.65", "-42.00",
        "Units issued for a tax credit40.3071 issued", "Working"],
      ["Quarter 2 of tax year 20282027-07-01 to 2027-09-30", `${fundName}EXBF`, "840.00000000", "28 %no rate notified", "235.20", "165.20",
        "Left the fund: no tax for the quarter", "Working"],
    ]);
    expect(numericColumns(shown)).toEqual(numericOnly(["Attributed", "Tax", "Net tax"]));
    fireEvent.click(screen.getByRole("button", { name: "Next" }));
    await waitFor(() => expect(queriesTo(requests, call)).toEqual([{ page: "1", pageSize: "20" }, { page: "2", pageSize: "20" }]));
  });

  it("open the working of a line, with no call", async () => {
    const { requests } = renderDealing(path, { [call]: lines });

    const shown = await table();
    const sent = requests.length;
    fireEvent.click(within(shown).getAllByRole("button", { name: "Working" })[0]);
    expect(within(shown).getByText("Attributed 42.00, used 42.00")).toBeInTheDocument();
    expect(within(shown).getByRole("link", { name: "Transaction" })).toHaveAttribute("href", "/transactions/t-c");
    expect(within(shown).queryByRole("link", { name: "Days of this quarter" })).not.toBeInTheDocument();
    expect(requests).toHaveLength(sent);
  });

  it.each([["a TenantAdmin", feeUser(), true], ["a ComplianceOfficer", officer(), true], ["an Adviser", adviser(), false]])(
    "link for %s to the quarters of the fund in that tax year, where the role opens them", async (_who, me, opens) => {
      const { requests } = renderDealing(path, { [call]: page([accountTaxLine()]) }, me);

      const shown = await table();
      expect(within(shown).getByText(fundName)).toBeInTheDocument();
      expect(within(shown).queryByRole("link", { name: fundName })?.getAttribute("href") ?? null).toBe(
        opens ? `/managed-funds/${fundId}/tax/quarters?taxYear=2028` : null,
      );
      expect(requests.filter((request) => request.url.includes("/managed-funds"))).toEqual([]);
    });

  it("say that there is none", async () => {
    renderDealing(path, { [call]: page([]) });

    expect(await screen.findByText("No managed fund has worked out tax for this account.")).toBeInTheDocument();
  });

  it("say that they could not be read", async () => {
    renderDealing(path, { [call]: () => problem(500, {}) });

    expect(await screen.findByText("The tax lines could not be read.")).toBeInTheDocument();
  });

  it.each(others)("are for the account of a customer, and not for %s", async (_case, overrides) => {
    const { requests } = renderDealing(path, { [A]: dealingAccount(overrides), [call]: lines });

    expect(await screen.findByText("This page is for the account of a customer.")).toBeInTheDocument();
    expect(requestsOf(requests, "GET", call)).toHaveLength(0);
  });

  it("link to the notices of the customer", async () => {
    renderDealing(path, { [call]: page([accountTaxLine({ customerId })]) }, adviser());

    fireEvent.click(within(await table()).getByRole("button", { name: "Working" }));
    expect(screen.getByRole("link", { name: "Notices of the customer" })).toHaveAttribute("href", `/customers/${customerId}/tax`);
  });
});
