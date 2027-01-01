import { screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import type { FundTaxLine } from "@/features/fundTax/fundTaxApi";
import { FundTaxLineWorking } from "@/features/fundTax/FundTaxLineWorking";
import type { CurrentUser } from "@/features/session/sessionSlice";
import { officer } from "@/test/complianceOfficer";
import { adviser, feeUser, renderFees, stubBrowser } from "@/test/fees";
import { cancelledLine, exitedLine, holderC, lastUnitsLine, lineNotApplied, nothingLine, taxLine, zeroRatedLine } from "@/test/fundTax";
import { formatInstant } from "@/shared/time/instant";

function render(line: unknown, me: CurrentUser = feeUser()) {
  stubBrowser("/");
  return renderFees(me, [{ path: "/", element: <FundTaxLineWorking line={line as FundTaxLine} /> }], "/");
}
const rows = () => [...document.querySelectorAll("dt")].map((label) => [label.textContent, label.nextElementSibling?.textContent]);
const applied = `${formatInstant("2028-01-05T13:01:16Z")}`;
const credits =
  "Foreign tax credits are used up to the tax. What is left is carried to the later quarters of the tax year and is lost at its end. Imputation credits are used in full.";
const undecided = "Not applied yet. The units and the outcome are decided when the quarter is applied, on what the account then holds.";

describe("The working of a tax line (adviser-portal-fund-tax FT12)", () => {
  it("shows every row from the item, in order, and sends no call", () => {
    const { requests } = render(taxLine());

    expect(rows()).toEqual([
      ["Income attributed in the quarter", "549.00000000"],
      ["Rate", "10.5 % (the rate the customer notified)"],
      ["Tax before credits", "57.65"],
      ["Foreign tax credits", "Attributed 60.00, brought forward 0.00, used 57.65, carried forward 2.35, lost 0.00"],
      ["Imputation credits", "Attributed 42.00, used 42.00"],
      ["Net tax", "-42.00To give to the unit holder"],
      ["Outcome", "Units issued for a tax credit"],
      ["Rate applied", "10.5 %"],
      ["Unit price", "1.0420Units held before: 120,000.0000"],
      ["Units", "40.3071 issued"],
      ["For Inland Revenue", "-42.00"],
      ["Applied", `${applied}Transaction`],
    ]);
    expect(screen.getByRole("link", { name: "Transaction" })).toHaveAttribute("href", "/transactions/t-c");
    expect(screen.getByText(credits)).toBeInTheDocument();
    expect(screen.queryByText(undecided)).not.toBeInTheDocument();
    expect(requests).toHaveLength(0);
  });

  it("says what is taken, and names a loss", () => {
    render(cancelledLine({ attributedAmount: -12.5 }));

    const shown = Object.fromEntries(rows());
    expect(shown["Income attributed in the quarter"]).toBe("-12.50000000A loss");
    expect(shown["Net tax"]).toBe("172.41To take from the unit holder");
    expect(shown.Units).toBe("165.4511 cancelled");
    expect(shown.Rate).toBe("28 % (no IRD number held)");
  });

  it("ends before the outcome while the quarter is not applied", () => {
    render(taxLine(lineNotApplied));

    expect(rows().map(([label]) => label)).toEqual([
      "Income attributed in the quarter", "Rate", "Tax before credits", "Foreign tax credits", "Imputation credits", "Net tax",
    ]);
    expect(screen.getByText(undecided)).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Transaction" })).not.toBeInTheDocument();
  });

  it.each([
    ["ZeroRated", zeroRatedLine, "At 0 % the fund works out no tax. The income and the credits of this line are not taxed by the fund."],
    ["Exited with units", lastUnitsLine,
      "When the tax was applied the holding was worth no more than the tax before credits. All 20.5000 units were cancelled, and their value, 21.36, is what the fund owes Inland Revenue for this line. No credit was used."],
    ["Exited with no unit", exitedLine,
      "The account held no unit when the tax was applied. Nothing was cancelled, and the fund worked out no tax for the quarter. The income and the credits of this line are not taxed by the fund."],
  ])("explains the outcome %s, and no other", (_case, item, sentence) => {
    render(item());

    expect(screen.getByText(sentence)).toBeInTheDocument();
    expect(screen.queryAllByText(/^(?:At 0 % the fund|When the tax was applied|The account held no unit)/)).toHaveLength(1);
  });

  it.each([["UnitsIssued", taxLine], ["UnitsCancelled", cancelledLine], ["NothingToAdjust", nothingLine]])("has no such sentence for %s", (_case, item) => {
    render(item());

    expect(screen.queryByText(/^(?:At 0 % the fund|When the tax was applied|The account held no unit)/)).not.toBeInTheDocument();
  });

  it("has no row Units, and no link, for a line with none", () => {
    render(nothingLine());

    expect(rows().map(([label]) => label)).not.toContain("Units");
    expect(Object.fromEntries(rows())["Net tax"]).toBe("0.00");
    expect(screen.queryByRole("link", { name: "Transaction" })).not.toBeInTheDocument();
  });

  it.each([["a TenantAdmin", feeUser, 1], ["an Adviser", adviser, 1], ["a ComplianceOfficer", officer, 0]])(
    "links for %s to the notices of the customer, when the rate was notified", (_who, me, links) => {
      render(taxLine(), me());

      const found = screen.queryAllByRole("link", { name: "Notices of the customer" });
      expect(found.map((link) => link.getAttribute("href"))).toEqual(Array(links).fill(`/customers/${holderC.customerId}/tax`));
    });

  it("has no link to notices for another basis", () => {
    render(exitedLine());

    expect(screen.queryByRole("link", { name: "Notices of the customer" })).not.toBeInTheDocument();
  });

  it("shows a basis and an outcome it has no words for as the server sent them", () => {
    render(taxLine({ rateBasis: "Later", outcome: "Other" }));

    expect(Object.fromEntries(rows())).toMatchObject({ Rate: "10.5 % (Later)", Outcome: "Other" });
  });
});
