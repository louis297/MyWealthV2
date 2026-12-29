import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { officer } from "@/test/complianceOfficer";
import { feeUser, json, problem } from "@/test/fees";
import { F, fund, pathOf, queriesTo, renderFund, tableRows } from "@/test/managedFunds";
import { numericColumns, numericOnly } from "@/test/numeric";
import { check, checksCall, checksPath, errorId, fundWithUnit, sameCheck } from "@/test/pricingErrors";

const range = `${checksPath}?from=2026-12-20&to=2026-12-24`;
const field = (label: string) => screen.findByLabelText(label);
const type = (input: HTMLElement, value: string) => fireEvent.change(input, { target: { value } });
const press = () => fireEvent.click(screen.getByRole("button", { name: "Check" }));
const table = () => screen.findByRole("table", { name: "Price check" });

const headers = [
  "Pricing day", "Basis", "Published price", "Checked price", "Difference", "Threshold", "Net asset value used", "Checked net asset value", "Result",
];

describe("The form of the price check (adviser-portal-fund-pricing-errors PE3)", () => {
  it("starts with the 31 days to the last priced day, and sends nothing until it is asked", async () => {
    const { requests } = renderFund(checksPath, { [F]: fundWithUnit() });

    expect(await field("From")).toHaveValue("2026-11-24");
    expect(await field("To")).toHaveValue("2026-12-24");
    expect(requests.map(pathOf)).not.toContain(checksCall);
  });

  it("starts empty for a fund that is not priced yet", async () => {
    renderFund(checksPath, { [F]: fundWithUnit({ pricedThrough: null }) });

    expect(await field("From")).toHaveValue("");
    expect(await field("To")).toHaveValue("");
  });

  it("puts the range in the address, and the page of that address sends the call", async () => {
    const { router, requests } = renderFund(checksPath, { [F]: fundWithUnit(), [checksCall]: { items: [check()] } });

    type(await field("From"), "2026-12-20");
    press();

    await table();
    expect(router.state.location.search).toBe("?from=2026-12-20&to=2026-12-24");
    expect(queriesTo(requests, checksCall)).toEqual([{ from: "2026-12-20", to: "2026-12-24" }]);
  });

  it("asks again when the same range is checked again", async () => {
    const { requests } = renderFund(range, { [F]: fundWithUnit(), [checksCall]: { items: [check()] } });

    await table();
    press();

    await waitFor(() => expect(queriesTo(requests, checksCall)).toHaveLength(2));
  });

  it.each([
    ["a From after the To", "2026-12-25", "2026-12-24", "From must not be after To."],
    ["more than 31 days", "2026-11-23", "2026-12-24", "A check covers at most 31 days."],
    ["no From", "", "2026-12-24", "From must be a date as yyyy-MM-dd."],
  ])("refuses %s before it sends", async (_what, from, to, words) => {
    const { requests } = renderFund(checksPath, { [F]: fundWithUnit() });

    type(await field("From"), from);
    type(await field("To"), to);
    press();

    expect(await screen.findByText(words)).toBeInTheDocument();
    expect(requests.map(pathOf)).not.toContain(checksCall);
  });

  it("shows a 400 at its field", async () => {
    renderFund(`${checksPath}?from=2026-01-01&to=2026-12-24`, {
      [F]: fundWithUnit(),
      [checksCall]: () => problem(400, { errors: { To: ["A check covers at most 31 days."] } }),
    });

    const message = await screen.findByText("A check covers at most 31 days.");
    expect(message.closest("[data-slot=form-part]")).toContainElement(await field("To"));
  });
});

describe("The table of the price check (adviser-portal-fund-pricing-errors PE4)", () => {
  it("shows each day with its two prices and what the check found", async () => {
    renderFund(range, {
      [F]: fundWithUnit(),
      [checksCall]: {
        items: [
          sameCheck({ date: "2026-12-20" }),
          check({ date: "2026-12-21", checkedPrice: null, differencePercent: null, reachesThreshold: null, complete: false }),
          check({ date: "2026-12-22" }),
          check({ date: "2026-12-23", basis: "StatedValue", checkedPrice: 1.106, differencePercent: -0.01, reachesThreshold: false, pricingErrorId: errorId }),
        ],
      },
    });

    const rows = tableRows(await table());
    expect(rows[0].filter((name) => name !== "")).toEqual(headers);
    const [, ...days] = rows.map((cells) => cells.slice(1));
    expect(days).toEqual([
      ["2026-12-20", "From the net asset value", "1.1059", "1.1059", "0.00%", "0.30%Below the threshold", "1,107,560.00", "1,107,560.00", "Same price"],
      ["2026-12-21", "From the net asset value", "1.1059", "", "", "0.30%", "1,107,560.00", "1,102,160.00", "Could not be checked in full"],
      ["2026-12-22", "From the net asset value", "1.1059", "1.1005", "+0.49%", "0.30%At or above the threshold", "1,107,560.00", "1,102,160.00", "Differs"],
      [
        "2026-12-23",
        "From a value stated by a personPriced from a value stated by a person. The check values the books and does not know that figure.",
        "1.1059", "1.1060", "-0.01%", "0.30%Below the threshold", "1,107,560.00", "1,102,160.00", "DiffersPricing error",
      ],
    ]);
    expect(numericColumns(await table())).toEqual(
      numericOnly(["Published price", "Checked price", "Difference", "Threshold", "Net asset value used", "Checked net asset value"]),
    );
    expect(screen.getByRole("link", { name: "2026-12-22" })).toHaveAttribute("href", `${checksPath}/2026-12-22`);
    expect(screen.getByRole("link", { name: "Pricing error" })).toHaveAttribute("href", `${F}/pricing-errors/${errorId}`);
  });

  it("gives the tone of something that waits only to a difference at or above the threshold with no pricing error", async () => {
    renderFund(range, {
      [F]: fundWithUnit(),
      [checksCall]: {
        items: [check({ date: "2026-12-21" }), check({ date: "2026-12-22", reachesThreshold: false }), check({ date: "2026-12-23", pricingErrorId: errorId })],
      },
    });

    const words = within(await table()).getAllByText("Differs");
    expect(words.map((word) => word.getAttribute("data-tone"))).toEqual(["attention", null, null]);
  });

  it("says what a check is and what it sees, and what a range with no check has", async () => {
    renderFund(range, { [F]: fundWithUnit(), [checksCall]: { items: [] } });

    expect(
      await screen.findByText(
        "No day of this range has a price that was worked out from a value: a day with no published price, or with the launch price, has no check.",
      ),
    ).toBeInTheDocument();
    expect(
      screen.getByText(
        "A price check works a past pricing day out again as the books stand now, and shows the result beside the published price. It writes nothing and changes no price.",
      ),
    ).toBeInTheDocument();
    expect(
      screen.getByText(
        "A check sees what changed the value of a past day after it was stored: a split, a consolidation or a bonus entered late, a price or an exchange rate that was missing, a dividend entered late. It does not see a mistake that the books still hold: a booking made late, a close of the data vendor that was wrong, a fund charge accrued on a wrong value. A check with no difference does not show that a price was right, and a pricing error can be recorded whatever a check says.",
      ),
    ).toBeInTheDocument();
    expect(screen.queryByRole("table")).not.toBeInTheDocument();
  });

  it("says that a fund with no unit has no price", async () => {
    renderFund(checksPath, { [F]: fund({ unit: null }) });

    expect(await screen.findByText("This fund has no unit, so it has no price.")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Check" })).not.toBeInTheDocument();
  });
});

describe("From a check to a pricing error (adviser-portal-fund-pricing-errors PE5)", () => {
  const items = [
    sameCheck({ date: "2026-12-18" }),
    check({ date: "2026-12-19", complete: false, checkedPrice: null, differencePercent: null, reachesThreshold: null }),
    check({ date: "2026-12-20", pricingErrorId: errorId }),
    check({ date: "2026-12-21" }),
    check({ date: "2026-12-22", reachesThreshold: false }),
    check({ date: "2026-12-23" }),
  ];
  const answers = (ofFund: Record<string, unknown> = {}) => ({
    [F]: fundWithUnit({ dealtThrough: "2026-12-22" }, ofFund),
    [checksCall]: () => json({ items }),
  });
  const boxes = () => screen.queryAllByRole("checkbox").map((box) => box.getAttribute("aria-label"));

  it("offers a TenantAdmin the days that differ, are checked in full, are in no error and are dealt", async () => {
    const { router } = renderFund(range, answers());

    await table();
    expect(boxes()).toEqual(["Tick 2026-12-21", "Tick 2026-12-22"]);
    expect(screen.getByText("The dealing of 2026-12-23 is not done yet.")).toBeInTheDocument();
    const record = screen.getByRole("button", { name: "Record a pricing error for the ticked days" });
    expect(record).toBeDisabled();
    fireEvent.click(screen.getByLabelText("Tick 2026-12-22"));
    fireEvent.click(screen.getByLabelText("Tick 2026-12-21"));
    fireEvent.click(record);

    await waitFor(() => expect(router.state.location.pathname).toBe(`${F}/pricing-errors/new`));
    expect(new URLSearchParams(router.state.location.search).get("days")).toBe("2026-12-21,2026-12-22");
  });

  it.each([
    ["a ComplianceOfficer", officer(), {}],
    ["a TenantAdmin of a Closed fund", feeUser(), { status: "Closed", isActive: false }],
  ])("offers %s no checkbox and no button", async (_who, me, ofFund) => {
    renderFund(range, answers(ofFund), me);

    await table();
    expect(boxes()).toEqual([]);
    expect(screen.queryByRole("button", { name: /Record a pricing error/ })).not.toBeInTheDocument();
    expect(screen.queryByText(/is not done yet/)).not.toBeInTheDocument();
  });
});
