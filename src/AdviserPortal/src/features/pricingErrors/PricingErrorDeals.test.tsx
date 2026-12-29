import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { json } from "@/test/fees";
import { F, page, pathOf, queriesTo, renderFund, tableRows } from "@/test/managedFunds";
import { numericColumns, numericOnly } from "@/test/numeric";
import { appliedError, deal, dealsCall, errorPath, fundWithUnit, linesCall } from "@/test/pricingErrors";

const open = (deals: unknown) =>
  renderFund(errorPath, { [F]: fundWithUnit(), [errorPath]: appliedError(), [linesCall]: page([]), [dealsCall]: deals });
const unfold = async () => fireEvent.click(await screen.findByRole("button", { name: "Deals" }));
const table = () => screen.findByRole("table", { name: "Deals" });

describe("The deals of a pricing error (adviser-portal-fund-pricing-errors PE24)", () => {
  it("are read only when the section is opened", async () => {
    const { requests } = open(page([deal()]));

    await screen.findByRole("button", { name: "Deals" });
    expect(requests.map(pathOf)).not.toContain(dealsCall);
    await unfold();
    await table();
    expect(queriesTo(requests, dealsCall)).toEqual([{ page: "1", pageSize: "20" }]);
  });

  it("show each deal as dealt and at the correct price, with the words of its kind", async () => {
    open(
      page([
        deal(),
        deal({
          kind: "Redemption", form: "All", units: 1000, amount: 1105.9, correctUnits: 1000, correctAmount: 1100.5, unitsShort: 0, cashShort: -5.4, loss: -5.4,
        }),
        deal({ kind: "TaxCancellation", dealingInstructionId: null, fundTaxLineId: "ftl-1" }),
        deal({ kind: "TaxIssue", dealingInstructionId: null, fundTaxLineId: "ftl-2" }),
      ]),
    );

    await unfold();
    const shown = await table();
    const [headers, application, redemption, cancelled, issued] = tableRows(shown);
    expect(headers).toEqual([
      "Pricing day", "Kind", "Customer", "Account", "Published price", "Correct price", "As dealt", "At the correct price", "Units short", "Money short",
      "Difference", "",
    ]);
    expect(application).toEqual([
      "2026-12-21", "Application", "Sam Patel", "Sam custodial NZD", "1.1059", "1.1005", "18,084.8177 units, 20,000.00 NZD", "18,173.5574 units, 20,000.00 NZD",
      "88.7397", "0.00 NZD", "97.66 NZD", "Instruction",
    ]);
    expect(redemption.slice(1, 2).concat(redemption.slice(8))).toEqual(["RedemptionAll the units", "0.0000", "-5.40 NZD", "-5.40 NZD", "Instruction"]);
    expect([cancelled[1], cancelled[11], issued[1], issued[11]]).toEqual(["Units cancelled for tax", "", "Units issued for a tax credit", ""]);
    expect(numericColumns(shown)).toEqual(
      numericOnly(["Published price", "Correct price", "As dealt", "At the correct price", "Units short", "Money short", "Difference"]),
    );
    expect(within(shown).getAllByRole("link", { name: "Instruction" })[0]).toHaveAttribute("href", "/dealing-instructions/i-1");
    expect(within(shown).getAllByRole("link", { name: "Sam Patel" })[0]).toHaveAttribute("href", "/customers/c-2");
    expect(within(shown).getAllByRole("link", { name: "Sam custodial NZD" })[0]).toHaveAttribute("href", "/accounts/a-2");
    expect(
      screen.getByText(
        "A figure below 0 is what the account got more than at the correct price. The difference of a deal is in money, at the correct price of its day. No interest is added.",
      ),
    ).toBeInTheDocument();
  });

  it("have a pager of their own", async () => {
    const { requests } = open(() => json({ items: [deal()], page: 1, pageSize: 20, totalCount: 30 }));

    await unfold();
    await table();
    const section = within(screen.getByRole("button", { name: "Deals" }).closest("section")!);
    fireEvent.click(section.getByRole("button", { name: "Next" }));

    await waitFor(() => expect(queriesTo(requests, dealsCall)).toEqual([{ page: "1", pageSize: "20" }, { page: "2", pageSize: "20" }]));
  });

  it("say so when there is none", async () => {
    open(page([]));

    await unfold();
    expect(await screen.findByText("Nobody dealt at a price of this error.", { selector: "[data-slot=deals] *" })).toBeInTheDocument();
  });
});
