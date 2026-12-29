import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { formatInstant } from "@/shared/time/instant";
import { chooseOption } from "@/test/chooseOption";
import { officer } from "@/test/complianceOfficer";
import { feeUser } from "@/test/fees";
import { F, fund, page, pathOf, queriesTo, renderFund, tableRows } from "@/test/managedFunds";
import { numericColumns, numericOnly } from "@/test/numeric";
import { checksPath, errorPath, errorsPath, errorSummary, fundWithUnit } from "@/test/pricingErrors";

const table = () => screen.findByRole("table", { name: "Pricing errors" });
const entered = formatInstant("2026-12-28T09:30:05Z");

describe("The pricing errors of a fund (adviser-portal-fund-pricing-errors PE7)", () => {
  it("shows the days, the size, the deals and what the firm pays of each error", async () => {
    renderFund(errorsPath, {
      [F]: fundWithUnit(),
      [errorsPath]: page([
        errorSummary(),
        errorSummary({
          id: "one-day", firstDay: "2026-12-15", lastDay: "2026-12-15", dayCount: 1, largestErrorPercent: -0.02, reachesThreshold: false, dealCount: 0,
          firmPaymentAmount: 0,
        }),
      ]),
    });

    const shown = await table();
    expect(tableRows(shown)).toEqual([
      ["Days", "Status", "Largest difference", "Deals", "The firm pays", "Found on", "Entered"],
      ["2026-12-21 to 2026-12-222 days", "Draft", "+0.49%At or above the threshold", "5", "239.30 NZD", "2026-12-28", entered],
      ["2026-12-15", "Draft", "-0.02%Below the threshold", "0", "0.00 NZD", "2026-12-28", entered],
    ]);
    expect(numericColumns(shown)).toEqual(numericOnly(["Largest difference", "Deals", "The firm pays"]));
    expect(within(shown).getByRole("link", { name: "2026-12-21 to 2026-12-22" })).toHaveAttribute("href", errorPath);
    expect(
      screen.getByText(
        "A pricing error is your firm's record that the published price of one or more days was wrong, with the net asset value each day should have had. A published price is never changed. The platform measures the difference and lists who dealt at the price; two people of your firm say whether the error is material.",
      ),
    ).toBeInTheDocument();
  });

  it.each([
    ["Draft", false, "Draft", null],
    ["Proposed", false, "Proposed, waits for a second person", "attention"],
    ["Approved", false, "Approved, waits for the valuation run", "progress"],
    ["Applied", false, "Applied, not settled", "attention"],
    ["Applied", true, "Applied, settled", null],
    ["NotMaterial", true, "Not material", null],
  ])("says of a %s error, settled %s: %s", async (status, settled, words, tone) => {
    renderFund(errorsPath, { [F]: fundWithUnit(), [errorsPath]: page([errorSummary({ status, settled })]) });

    expect(within(await table()).getByText(words).getAttribute("data-tone")).toBe(tone);
  });

  it("keeps the two filters in the address, and goes back to the first page", async () => {
    const { router, requests } = renderFund(`${errorsPath}?page=2`, { [F]: fundWithUnit(), [errorsPath]: page([errorSummary()], 45) });

    await table();
    expect(screen.getByText("2 / 3")).toBeInTheDocument();
    expect(screen.getByRole("checkbox", { name: "Open only" })).not.toBeChecked();
    fireEvent.click(screen.getByRole("checkbox", { name: "Open only" }));
    await waitFor(() => expect(router.state.location.search).toBe("?open=true"));
    await chooseOption("Status", "Applied");
    await waitFor(() => expect(router.state.location.search).toBe("?open=true&status=Applied"));

    await table();
    expect(queriesTo(requests, errorsPath)).toEqual([
      { page: "2", pageSize: "20" },
      { open: "true", page: "1", pageSize: "20" },
      { status: "Applied", open: "true", page: "1", pageSize: "20" },
    ]);
  });

  it.each([
    [errorsPath, "This fund has no pricing error."],
    [`${errorsPath}?open=true`, "No pricing error matches these filters."],
    [`${errorsPath}?status=Draft`, "No pricing error matches these filters."],
  ])("says that there is none at %s", async (path, words) => {
    renderFund(path, { [F]: fundWithUnit(), [errorsPath]: page([]) });

    expect(await screen.findByText(words)).toBeInTheDocument();
  });

  it.each([
    ["a TenantAdmin of an Open fund", feeUser(), {}, true],
    ["a TenantAdmin of a Closed fund", feeUser(), { status: "Closed", isActive: false }, false],
    ["a ComplianceOfficer", officer(), {}, false],
  ])("lets %s record one when they may, and everybody check past prices", async (_who, me, ofFund, offered) => {
    renderFund(errorsPath, { [F]: fundWithUnit({}, ofFund), [errorsPath]: page([errorSummary()]) }, me);

    await table();
    const record = screen.queryByRole("link", { name: "Record a pricing error" });
    expect(record?.getAttribute("href") ?? null).toBe(offered ? `${errorsPath}/new` : null);
    expect(screen.getByRole("link", { name: "Check past prices" })).toHaveAttribute("href", checksPath);
  });

  it("says that a fund with no unit has no price, and sends no call", async () => {
    const { requests } = renderFund(errorsPath, { [F]: fund({ unit: null }) });

    expect(await screen.findByText("This fund has no unit, so it has no price.")).toBeInTheDocument();
    expect(requests.map(pathOf)).not.toContain(errorsPath);
  });
});
