import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { officer } from "@/test/complianceOfficer";
import { adviser, feeUser, problem } from "@/test/fees";
import { accountTaxLine, accountTaxSummary, exitedLine, untaxedSummary, withNotice, zeroRatedLine } from "@/test/fundTax";
import { F, fundName, ofFund, page, queriesTo, requestsOf, tableRows } from "@/test/managedFunds";
import { numericColumns, numericOnly } from "@/test/numeric";
import { A, dealingAccount, renderDealing } from "@/test/unitDealing";

const path = `${A}/fund-tax`;
const linesCall = `${A}/fund-tax-lines`;
const call = `${A}/fund-tax-summaries`;
const waits = "text-status-attention-foreground";
const title = `${fundName} (EXBF), tax year 2028`;
const render = (summaries: unknown[], answers: Record<string, unknown> = {}, me = feeUser()) =>
  renderDealing(path, { [linesCall]: page([accountTaxLine()]), [call]: page(summaries), ...answers }, me);
const lines = () => screen.findByRole("table", { name: "Tax lines" });
const block = async () => (await screen.findByRole("heading", { level: 2, name: "By tax year" })).closest("section") as HTMLElement;
const card = async (name = title) => (await screen.findByRole("heading", { level: 3, name })).closest("[data-slot=card]") as HTMLElement;
const pairs = (root: HTMLElement, list: string) =>
  [...within(root).getByLabelText(list).querySelectorAll("dt")].map((term) => [term.textContent, term.nextElementSibling?.textContent]);

describe("The tax summaries of an Account (adviser-portal-fund-tax-statements TS31)", () => {
  it.each([["a TenantAdmin", feeUser()], ["an Adviser", adviser()], ["a ComplianceOfficer", officer()]])("show %s the figures of a year over its tax lines", async (_who, me) => {
    const { requests } = render([accountTaxSummary()], {}, me);

    const year = await card();
    expect(within(year).getByText("Final")).not.toHaveClass(waits);
    expect(within(year).getByText("Reference: J8N3R5TWD-2028")).toBeInTheDocument();
    expect(pairs(year, title)).toEqual([
      ["Taxable income or loss", "2,915.38"],
      ["Tax before credits", "720.24"],
      ["Foreign tax credits used", "350.05"],
      ["Imputation credits used", "220.03"],
      ["Credits used", "570.08"],
      ["Net tax", "150.16paid for the unit holder"],
      ["Rate at the end of the year", "28 %The rate changed in the year."],
      ["Units cancelled", "152.4096"],
      ["Units issued", "9.4721"],
    ]);
    expect(within(year).getByText("Quarters: 2027-12-29 to 2028-03-31")).toBeInTheDocument();
    expect((await block()).compareDocumentPosition(await lines()) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(queriesTo(requests, call)).toEqual([{ page: "1", pageSize: "20" }]);
    expect(year).not.toHaveTextContent("Foreign tax credits the fund could not use");
    expect(year).not.toHaveTextContent("Not taxed by the fund");
    expect(year).not.toHaveTextContent("Paid to Inland Revenue when the unit holder left");
  });

  it("show each rate of a year with two, and no such table for one", async () => {
    const one = accountTaxSummary({ taxYear: 2027, rateChanged: false, byRate: accountTaxSummary().byRate.slice(1) });
    render([accountTaxSummary(), one]);

    const rates = within(await card()).getByRole("table", { name: "At each rate" });
    expect(tableRows(rates)).toEqual([
      ["Rate", "Income", "Tax before credits", "Credits used", "Net tax"],
      ["17.5 %", "915.00", "160.13", "170.00", "-9.87"],
      ["28 %", "2,000.38", "560.11", "400.08", "160.03"],
    ]);
    expect(numericColumns(rates)).toEqual(numericOnly(["Income", "Tax before credits", "Credits used", "Net tax"]));
    const other = await card(`${fundName} (EXBF), tax year 2027`);
    expect(within(other).queryByRole("table")).not.toBeInTheDocument();
    expect(other).not.toHaveTextContent("The rate changed in the year.");
  });

  it("say that a year is not final, what was credited, and the credits that the fund could not use", async () => {
    render([accountTaxSummary({ final: false, through: "2027-12-31", netTax: -42, foreignTaxCreditsNotUsed: 2.35 })]);

    const year = await card();
    expect(within(year).getByText("Not final: applied through 2027-12-31")).toHaveClass(waits);
    expect(year).toHaveTextContent("-42.00credited to the unit holder");
    expect(within(year).getByText("Foreign tax credits the fund could not use: 2.35.")).toBeInTheDocument();
  });

  it.each([
    ["at 0%", zeroRatedLine(), false],
    ["of a unit holder who left", exitedLine(), true],
  ])("show what the fund did not tax for a line %s", async (_case, line, left) => {
    render([accountTaxSummary({ ...untaxedSummary(), exitPayment: 21.36, lines: [{ ...accountTaxLine(), ...line }] })]);

    const year = await card();
    expect(pairs(year, "Not taxed by the fund")).toEqual([
      ["Income or loss", "1,166.12"], ["Foreign tax credits", "140.01"], ["Imputation credits", "88.01"],
    ]);
    expect(within(year).queryAllByText("Paid to Inland Revenue when the unit holder left: 21.36")).toHaveLength(left ? 1 : 0);
  });

  it("go through their pages, and leave the lines where they are", async () => {
    const { requests } = render([], { [call]: page([accountTaxSummary()], 21) });

    fireEvent.click(within(await block()).getByRole("button", { name: "Next" }));
    await waitFor(() => expect(queriesTo(requests, call)).toEqual([{ page: "1", pageSize: "20" }, { page: "2", pageSize: "20" }]));
    expect(queriesTo(requests, linesCall)).toEqual([{ page: "1", pageSize: "20" }]);
  });

  it("are not shown while there is none", async () => {
    const { requests } = render([]);

    await lines();
    await waitFor(() => expect(requestsOf(requests, "GET", call)).toHaveLength(1));
    expect(screen.queryByText("By tax year")).not.toBeInTheDocument();
  });

  it("say that they could not be read", async () => {
    render([], { [call]: () => problem(500, {}) });

    expect(await screen.findByText("The tax years of this account could not be read.")).toBeInTheDocument();
    expect(await lines()).toBeInTheDocument();
  });

  it.each([["an External account", { custodyMode: "External" }], ["an account of a managed fund", { ...ofFund, customerId: null, customerName: null }]])(
    "are not asked for on %s", async (_case, overrides) => {
      const { requests } = render([accountTaxSummary()], { [A]: dealingAccount(overrides) });

      expect(await screen.findByText("This page is for the account of a customer.")).toBeInTheDocument();
      expect(requestsOf(requests, "GET", call)).toEqual([]);
    });
});

describe("What a tax summary of an Account links to (adviser-portal-fund-tax-statements TS32)", () => {
  it.each([["a TenantAdmin", feeUser(), true, true], ["an Adviser", adviser(), false, true], ["a ComplianceOfficer", officer(), true, false]])(
    "for %s", async (_who, me, opensFund, runsReports) => {
      render([accountTaxSummary()], {}, me);

      const year = await card();
      const links = within(year).queryAllByRole("link").map((link) => [link.textContent, link.getAttribute("href")]);
      expect(links).toEqual(opensFund ? [[fundName, `${F}/tax`]] : []);
      // It lists no line: they are under it.
      expect(within(year).queryByRole("button", { name: "Working" })).not.toBeInTheDocument();
      const statement = within(await block()).queryByText(/^The Fund Tax Statement of a tax year prints these figures\./);
      expect(statement !== null).toBe(runsReports);
      if (statement) {
        expect(statement).toHaveTextContent("The Fund Tax Statement of a tax year prints these figures. It is run on the tab Reports of the customer.");
        expect(within(statement).getByRole("link", { name: "Reports" })).toHaveAttribute("href", `/customers/${dealingAccount().customerId}/reports`);
      }
    });

  it.each([
    ["a TenantAdmin", feeUser(), ["Exit notice", "Make again"]], ["an Adviser", adviser(), ["Exit notice"]], ["a ComplianceOfficer", officer(), []],
  ])("and the exit notice of a tax line, for %s", async (_who, me, actions) => {
    const line = (id: string, status: string) => ({ ...accountTaxLine(), ...exitedLine({ id, ...withNotice(status) }) });
    render([], { [linesCall]: page([line("l-1", "Succeeded"), line("l-2", "Failed"), line("l-3", "Running")]) }, me);

    const shown = await lines();
    const buttons = within(shown).queryAllByRole("button").map((button) => button.textContent);
    expect(buttons.filter((name) => name !== "Working")).toEqual(actions);
    expect(within(shown).getByText("The exit notice could not be made.")).toBeInTheDocument();
    expect(within(shown).getByText("The exit notice is being made.")).toBeInTheDocument();
    expect(within(shown).queryAllByText("Exit notice made")).toHaveLength(me.role === "complianceOfficer" ? 1 : 0);
  });
});
