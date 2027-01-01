import { fireEvent, screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { officer } from "@/test/complianceOfficer";
import { feeUser } from "@/test/fees";
import { attributedReads, filesCall, fundTaxYear, holderOfNothing, renderTax, T, taxYearCall, taxYearHoldersCall, untaxedHolder, yearHolder } from "@/test/fundTax";
import { page } from "@/test/managedFunds";

const render = (holder: unknown, me = feeUser()) =>
  renderTax(`${T}/years/2028`, { ...attributedReads, [taxYearCall]: fundTaxYear(), [taxYearHoldersCall]: page([holder]), [filesCall]: page([]) }, me);
const open = async (name: string) => {
  fireEvent.click(await screen.findByRole("button", { name }));
  return screen.findByRole("dialog");
};
/** The name and the value of each row of a list of the dialog. */
const rows = (dialog: HTMLElement, list: string) =>
  [...within(dialog).getByLabelText(list).querySelectorAll("dt")].map((term) => [term.textContent, term.nextElementSibling?.textContent]);

describe("The dialog of a certificate (adviser-portal-fund-tax-statements TS9)", () => {
  it.each([["a TenantAdmin", feeUser()], ["a ComplianceOfficer", officer()]])("shows %s what a certificate line would hold, with no action and no call", async (_who, me) => {
    const { requests } = render(yearHolder(), me);

    await screen.findByRole("button", { name: "Bo Example" });
    const sent = requests.length;
    const dialog = await open("Bo Example");
    expect(within(dialog).getByText("What a certificate line of J8N3R5TWD-2028 would hold, read now.")).toBeInTheDocument();
    expect(rows(dialog, "The holder")).toEqual([
      ["Name", "Bo Example"], ["IRD number", "****8576"], ["Date of birth", "1987-07-22"], ["Address", "12 Sample RoadTauranga 3110"], ["Country", "NZ"],
      ["Email", "bo@example.test"],
    ]);
    expect(rows(dialog, "The figures")).toEqual([
      ["Rate at the end of the year", "28 %"],
      ["Rate changed in the year", "Yes"],
      ["Total income/loss", "2,915.38"],
      ["Total tax credits used", "570.08"],
      ["PIE tax paid / credited", "150.16"],
      ["Taxable income/loss taxed at low and/or mid rate(s)", "915.00"],
      ["PIE tax paid / credited at low and/or mid rate(s)", "-9.87"],
      ["Total tax credits on income at low and/or mid rate(s)", "170.00"],
      ["Zero-rated and exited investor taxable income/loss", "0.00"],
      ["Total zero-rated attributed foreign tax credits", "0.00"],
      ["Total zero-rated attributed IC tax credits", "0.00"],
      ["Zero-rated exited investor's tax payment for exit period", "0.00"],
    ]);
    // What closes it is all it has.
    expect(within(dialog).getAllByRole("button").map((button) => button.textContent)).toEqual(["Close"]);
    expect(within(dialog).queryAllByRole("link")).toEqual([]);
    expect(requests).toHaveLength(sent);
  });

  it("says what a file writes in the place of what is missing, and None for the lower rates of one rate", async () => {
    render(untaxedHolder({ holder: holderOfNothing }));

    const dialog = await open("Customer D");
    expect(rows(dialog, "The holder")).toEqual([
      ["Name", "Customer D"], ["IRD number", "None stored: written as 000000000"], ["Date of birth", "None"], ["Address", "None: written as Not held"],
      ["Country", "None"], ["Email", "accounts@delta.example.test"],
    ]);
    const figures = new Map(rows(dialog, "The figures").map(([name, value]) => [name, value]));
    expect(figures.get("Rate changed in the year")).toBe("No");
    for (const name of [
      "Taxable income/loss taxed at low and/or mid rate(s)", "PIE tax paid / credited at low and/or mid rate(s)", "Total tax credits on income at low and/or mid rate(s)",
    ]) {
      expect(figures.get(name)).toBe("None: taxed at one rate, or not at all");
    }
    expect(figures.get("Zero-rated and exited investor taxable income/loss")).toBe("1,166.12");
  });

  it("closes", async () => {
    render(yearHolder());

    const dialog = await open("Bo Example");
    fireEvent.click(within(dialog).getAllByRole("button", { name: "Close" })[0]);
    expect(screen.queryByText(/^What a certificate line of/)).not.toBeInTheDocument();
  });
});
