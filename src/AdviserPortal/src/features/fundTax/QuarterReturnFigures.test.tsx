import { screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { officer } from "@/test/complianceOfficer";
import { feeUser, problem } from "@/test/fees";
import { attributedReads, heldQuarter, quarter, quarterCall, quarterId, readyQuarter, renderTax, returnCall, returnFigures, T } from "@/test/fundTax";
import { page, requestsOf, tableRows } from "@/test/managedFunds";
import { numericColumns, numericOnly } from "@/test/numeric";

const path = `${T}/quarters/${quarterId}`;
const waits = "text-status-attention-foreground";
const render = (figures: unknown = returnFigures(), item: unknown = quarter(), me = feeUser()) =>
  renderTax(path, { ...attributedReads, [quarterCall]: item, [`${quarterCall}/lines`]: page([]), [returnCall]: figures }, me);
const section = async () => (await screen.findByRole("heading", { level: 2, name: "Return figures" })).closest("section") as HTMLElement;
const table = () => screen.findByRole("table", { name: "Return figures" });

describe("The return figures of a quarter (adviser-portal-fund-tax-statements TS15)", () => {
  it.each([["a TenantAdmin", feeUser()], ["a ComplianceOfficer", officer()]])("show %s each position with its name and its field", async (_who, me) => {
    // Each figure is another one, so that a field at the wrong position is seen.
    render(returnFigures({
      netIncome: 4500.09, combinedIncome: 4500.11, taxableIncome: 4500.16, taxableLoss: 17, incomeNotAttributed: -0.18, totalIncomeToAttribute: 4500.21,
      totalLossToAttribute: 22, attributed: { zero: { income: 23, loss: 24 }, low: { income: 25, loss: 26 }, mid: { income: 27, loss: 28 }, top: { income: 29, loss: 30 } },
      taxLiability: 120.31, exitedInvestorsTaxPayment: 0.32, netTaxLiability: 120.33,
    }), quarter(), me);

    const figures = await table();
    expect(tableRows(figures)).toEqual([
      ["Position", "Element", "Figure"],
      ["5", "Period end date", "2027-12-31"],
      ["6", "Total investment asset value", "833,741.18"],
      ["7", "Gross income", "5,410.03"],
      ["8", "Deductible expenses", "910.03"],
      ["9", "Net income/loss", "4,500.09"],
      ["11", "Combined income/loss", "4,500.11"],
      ["16", "Taxable income", "4,500.16"],
      ["17", "Taxable loss", "17.00"],
      ["18", "Income/loss not attributed taxed at top PIR", "-0.18"],
      ["19", "Income/loss of exited zero-rate investors", "840.00"],
      ["21", "Total income to attribute", "4,500.21"],
      ["22", "Total loss to attribute", "22.00"],
      ["23", "Income attributed to 0% PIR", "23.00"],
      ["24", "Loss attributed to 0% PIR", "24.00"],
      ["25", "Income attributed to low PIR", "25.00"],
      ["26", "Loss attributed to low PIR", "26.00"],
      ["27", "Income attributed to mid PIR", "27.00"],
      ["28", "Loss attributed to mid PIR", "28.00"],
      ["29", "Income attributed to top PIR", "29.00"],
      ["30", "Loss attributed to top PIR", "30.00"],
      ["31", "Tax liability/credit", "120.31"],
      ["32", "Zero-rated exited investor's tax payment for exit period", "0.32"],
      ["33", "Net tax liability/credit", "120.33"],
      ["34", "Foreign tax credit", "357.65"],
      ["36", "Imputation credit", "252.00"],
      ["Positions 10, 12 to 15, 20, 35 and 37 are 0.00 in every file: the platform holds none of them for a fund."],
    ]);
    expect(numericColumns(figures)).toEqual(numericOnly(["Figure"]));
    expect(screen.getByText(
      "What this quarter comes to under the names and the positions of Inland Revenue's periodic return. Each figure is a sum of the rows the platform stored. The platform does not say that a figure is the one a return asks for.",
    )).toBeInTheDocument();
  });

  it.each([["held", heldQuarter], ["ready", readyQuarter]])("are not asked for while the quarter is %s", async (_status, item) => {
    const { requests } = render(returnFigures(), item());

    expect(within(await section()).getByText("A quarter has return figures once its tax is applied.")).toBeInTheDocument();
    expect(requestsOf(requests, "GET", returnCall)).toEqual([]);
  });

  it("say that they could not be read", async () => {
    render(() => problem(500, {}));

    expect(await screen.findByText("The return figures could not be read.")).toBeInTheDocument();
  });
});

describe("What stands under the return figures (adviser-portal-fund-tax-statements TS16, TS17)", () => {
  it("is the tax payable, the day, the number of the fund, what was attributed to nobody, and two sentences", async () => {
    render(returnFigures({ taxPayable: -42.5 }));

    await table();
    const block = await section();
    for (const words of [
      "Tax payable of the quarter: -42.50",
      "One month after the quarter: 2028-01-31",
      "The platform works the day out from the last day of the quarter. It sends no reminder and stops nothing on it.",
      "IRD number of the fund: 049091850",
      "Attributed to nobody, with 8 decimals: 0.00000000",
      "A unit holder who left is counted at 0% here, with the income and the credits as their own. The totals of the quarter above sum the lines as they were worked out, so their tax and their credits can be larger.",
      "Position 11 is rounded from the income of the fund, and positions 16 to 18 from its unit holders line by line, so the two can differ by a few cents.",
    ]) {
      expect(within(block).getByText(words)).toBeInTheDocument();
    }
    expect(block).not.toHaveTextContent("Position 18 is not 0.00");
    expect(block).not.toHaveTextContent("This quarter was held and released.");
    expect(block.querySelector(`.${waits}`)).toBeNull();
  });

  it("says Not set for a fund with no IRD number", async () => {
    render(returnFigures({ fundIrdNumber: null }));

    await table();
    expect(within(await section()).getByText("Not set")).toHaveClass(waits);
  });

  it("says what was attributed to nobody when position 18 is not 0.00", async () => {
    render(returnFigures({ incomeNotAttributed: 0.01, unattributedAmount: 0.00512345 }));

    await table();
    expect(screen.getByText(
      "Position 18 is not 0.00: 0.00512345 of the income of this quarter was attributed to nobody. The platform worked out no tax on it.",
    )).toHaveClass(waits);
  });

  it("does not say so of an amount that position 18 rounds to 0.00", async () => {
    render(returnFigures({ unattributedAmount: 0.00012345 }));

    await table();
    expect(screen.getByText("Attributed to nobody, with 8 decimals: 0.00012345")).toBeInTheDocument();
    expect(screen.queryByText(/^Position 18 is not 0\.00/)).not.toBeInTheDocument();
  });

  it("names the days that were not complete when the quarter was held and released", async () => {
    render(returnFigures({ complete: false, incompleteDays: ["2027-12-29", "2027-12-30"] }));

    await table();
    expect(await section()).toHaveTextContent("This quarter was held and released. These days were not complete: 2027-12-29, 2027-12-30.");
  });
});

describe("The periodic return file on the page of a quarter (adviser-portal-fund-tax-statements TS18)", () => {
  const make = { name: "Make the periodic return file" };
  const madeOfQuarter = `${T}/years?kind=PeriodicReturn&taxYear=2028`;

  it("can be made by a TenantAdmin when the fund has an IRD number", async () => {
    render();

    await table();
    expect(screen.getByRole("button", make)).toBeInTheDocument();
    expect(screen.queryByText(/^Set the IRD number of the fund first\./)).not.toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Files made" })).toHaveAttribute("href", madeOfQuarter);
  });

  it("waits for the IRD number of the fund, with the way to the Overview", async () => {
    render(returnFigures({ fundIrdNumber: null }));

    await table();
    expect(screen.queryByRole("button", make)).not.toBeInTheDocument();
    const words = screen.getByText(/^Set the IRD number of the fund first\./);
    expect(within(words).getByRole("link", { name: "Overview" })).toHaveAttribute("href", T);
  });

  it.each([["a number", "049091850"], ["no number", null]])("is made by no ComplianceOfficer, for a fund with %s, who reads the files made", async (_case, fundIrdNumber) => {
    render(returnFigures({ fundIrdNumber }), quarter(), officer());

    await table();
    expect(screen.queryByRole("button", make)).not.toBeInTheDocument();
    expect(screen.queryByText(/^Set the IRD number of the fund first\./)).not.toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Files made" })).toHaveAttribute("href", madeOfQuarter);
  });
});
