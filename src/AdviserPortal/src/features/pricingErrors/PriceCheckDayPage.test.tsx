import { fireEvent, screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { formatInstant } from "@/shared/time/instant";
import { officer } from "@/test/complianceOfficer";
import { feeUser, problem } from "@/test/fees";
import { F, fundAccountId, renderFund, tableRows } from "@/test/managedFunds";
import { numericColumns, numericOnly } from "@/test/numeric";
import { checkDay, checkLine, checksPath, dayCall, dayCheck, dayPath, errorId, fundWithUnit } from "@/test/pricingErrors";

const heading = () => screen.findByRole("heading", { level: 2, name: `Price check of ${checkDay}` });
const item = (label: string) => screen.getByText(label, { selector: "dt" }).parentElement?.querySelector("dd")?.textContent;
const recordLink = () => screen.queryByRole("link", { name: "Record a pricing error for this day" });

describe("The check of a day (adviser-portal-fund-pricing-errors PE6)", () => {
  it("shows the prices, the values and the units of the day", async () => {
    renderFund(dayPath, { [F]: fundWithUnit(), [dayCall]: dayCheck({ pricingErrorId: errorId }) });

    await heading();
    const shown = [
      "Published price", "Checked price", "Difference", "Threshold", "Basis", "Units on issue at the end of the day before", "Net asset value used",
      "Net asset value as stored", "Checked net asset value", "Checked", "Pricing error",
    ].map((label) => [label, item(label)]);
    expect(shown).toEqual([
      ["Published price", "1.10590 NZD"],
      ["Checked price", "1.10050 NZD"],
      ["Difference", "+0.49%"],
      ["Threshold", "0.30%At or above the threshold"],
      ["Basis", "From the net asset value"],
      ["Units on issue at the end of the day before", "1,001,508.1781"],
      ["Net asset value used", "1,107,560.00 NZD"],
      ["Net asset value as stored", "1,107,561.00 NZD"],
      ["Checked net asset value", "1,102,160.00 NZD"],
      ["Checked", formatInstant("2026-12-29T09:00:31Z")],
      ["Pricing error", "Open the pricing error"],
    ]);
    expect(screen.getByRole("link", { name: "Open the pricing error" })).toHaveAttribute("href", `${F}/pricing-errors/${errorId}`);
  });

  it("shows the lines in the order of the read, and hides those that do not differ when asked", async () => {
    renderFund(dayPath, {
      [F]: fundWithUnit(),
      [dayCall]: dayCheck({
        lines: [
          checkLine(),
          checkLine({
            kind: "DividendReceivable", currency: "USD", storedAmount: 0, checkedAmount: 85, storedValue: 0, checkedValue: null, difference: 0,
          }),
          checkLine({
            kind: "ManagementFeePayable", side: "Liability", accountId: null, accountName: null, storedAmount: 6250, checkedAmount: 6250,
            storedValue: 6250, checkedValue: 6250, difference: 0,
          }),
          checkLine({ kind: "SomethingNew", storedAmount: 0, checkedAmount: 10, storedValue: 0, checkedValue: 10, difference: 10 }),
        ],
      }),
    });

    await heading();
    const table = screen.getByRole("table", { name: "Lines" });
    expect(tableRows(table)).toEqual([
      ["What", "Side", "Currency", "Stored amount", "Checked amount", "Stored value", "Checked value", "Difference"],
      ["AccountExample Balanced Fund NZD", "Asset", "NZD", "724,310.20", "718,910.20", "724,310.20", "718,910.20", "-5,400.00"],
      ["Dividend not yet paid", "Asset", "USD", "0.00", "85.00", "0.00", "Not counted", "0.00"],
      ["Management fee not yet paid", "Liability", "NZD", "6,250.00", "6,250.00", "6,250.00", "6,250.00", "0.00"],
      ["SomethingNew", "Asset", "NZD", "0.00", "10.00", "0.00", "10.00", "10.00"],
    ]);
    expect(numericColumns(table)).toEqual(numericOnly(["Stored amount", "Checked amount", "Stored value", "Checked value", "Difference"]));
    expect(within(table).getByRole("link", { name: "Example Balanced Fund NZD" })).toHaveAttribute("href", `/accounts/${fundAccountId}`);
    expect(screen.getByText("A line that was entered after the day was stored has 0 as its stored amount.")).toBeInTheDocument();
    const box = screen.getByRole("checkbox", { name: "Only lines that differ" });
    expect(box).not.toBeChecked();
    fireEvent.click(box);
    expect(tableRows(table).slice(1).map(([what]) => what)).toEqual(["AccountExample Balanced Fund NZD", "SomethingNew"]);
  });

  it("links to the unit price and the fund valuation of the day, and to all the checks", async () => {
    renderFund(dayPath, { [F]: fundWithUnit(), [dayCall]: dayCheck() });

    await heading();
    const links = ["The unit price of this day", "The fund valuation of this day", "All checks"];
    expect(links.map((name) => screen.getByRole("link", { name }).getAttribute("href"))).toEqual([
      `${F}/unit-prices/${checkDay}`, `${F}/valuations/${checkDay}`, checksPath,
    ]);
    expect(screen.queryByText("Pricing error", { selector: "dt" })).not.toBeInTheDocument();
  });

  it("says that a day that is not complete has no checked price", async () => {
    renderFund(dayPath, {
      [F]: fundWithUnit(),
      [dayCall]: dayCheck({ complete: false, checkedPrice: null, differencePercent: null, reachesThreshold: null }),
    });

    expect(
      await screen.findByText("The valuation of this day as it stands now leaves something out, so no price was worked out again."),
    ).toBeInTheDocument();
    expect([item("Checked price"), item("Difference"), item("Threshold")]).toEqual(["None", "None", "0.30%"]);
    expect(recordLink()).not.toBeInTheDocument();
  });

  it("says that a day with no check has none", async () => {
    renderFund(dayPath, { [F]: fundWithUnit(), [dayCall]: () => problem(404, {}) });

    expect(await screen.findByText("This day has no check: it has no published price, or its price was the launch price.")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "All checks" })).toBeInTheDocument();
  });

  it.each([
    ["a TenantAdmin, on a dealt day that differs", feeUser(), {}, {}, true],
    ["a TenantAdmin, on a day whose price is the same", feeUser(), {}, { checkedPrice: 1.1059 }, false],
    ["a TenantAdmin, on a day that is in a pricing error", feeUser(), {}, { pricingErrorId: errorId }, false],
    ["a TenantAdmin, on a day that is not dealt yet", feeUser(), { dealtThrough: "2026-12-21" }, {}, false],
    ["a ComplianceOfficer", officer(), {}, {}, false],
  ])("offers the record of an error only where the day could be ticked: %s", async (_who, me, ofUnit, ofCheck, offered) => {
    renderFund(dayPath, { [F]: fundWithUnit(ofUnit), [dayCall]: dayCheck(ofCheck) }, me);

    await heading();
    expect(recordLink()?.getAttribute("href") ?? null).toBe(offered ? `${F}/pricing-errors/new?days=${checkDay}` : null);
  });

  it("offers no record on a Closed fund", async () => {
    renderFund(dayPath, { [F]: fundWithUnit({}, { status: "Closed", isActive: false }), [dayCall]: dayCheck() });

    await heading();
    expect(recordLink()).not.toBeInTheDocument();
  });
});
