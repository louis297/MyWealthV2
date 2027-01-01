import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { chooseOption } from "@/test/chooseOption";
import { officer } from "@/test/complianceOfficer";
import { feeUser, json } from "@/test/fees";
import { filterBar } from "@/test/fieldWidths";
import { F, fund, pathOf, queriesTo, renderFund, tableRows, unit, unitPrice } from "@/test/managedFunds";
import { numericColumns, numericOnly } from "@/test/numeric";

const path = `${F}/unit-prices`;
const published = (date: string, price: number) => unitPrice({ date, price, workedOutPrice: price });
const ofChart = (request: Request) => new URL(request.url).searchParams.get("pageSize") === "100";
/** The table and the chart send the same path: the chart asks for 100. */
const prices = (table: unknown[], chart: unknown[] = [], total = table.length) => (request: Request) =>
  json(ofChart(request) ? { items: chart, page: 1, pageSize: 100, totalCount: chart.length } : { items: table, page: 1, pageSize: 20, totalCount: total });

describe("The tab Unit prices of a fund with no unit (adviser-portal-managed-funds FU15)", () => {
  it.each([
    ["a TenantAdmin of an Open fund", feeUser(), "Open", 1],
    ["a TenantAdmin of a Closed fund", feeUser(), "Closed", 0],
    ["a ComplianceOfficer", officer(), "Open", 0],
  ])("says so, and offers the form to %s when they may use it", async (_who, me, status, links) => {
    const { requests } = renderFund(path, { [F]: fund({ unit: null, status }) }, me);

    expect(await screen.findByText("This fund has no unit, so it has no price.")).toBeInTheDocument();
    const shown = screen.queryAllByRole("link", { name: "Set up the units" });
    expect(shown.map((link) => link.getAttribute("href"))).toEqual(links ? [`${F}/unit/new`] : []);
    expect(requests.map(pathOf)).not.toContain(path);
  });
});

describe("The chart of the unit price (adviser-portal-managed-funds FU17)", () => {
  it("draws the published prices of its one call, oldest to newest", async () => {
    const { requests } = renderFund(path, {
      [path]: prices([published("2026-12-24", 1.0432)], [published("2026-12-24", 1.0432), published("2026-12-23", 1.04), published("2026-12-22", 1.0385)]),
    });

    const slider = await screen.findByRole("slider", { name: /Unit price/ });
    expect(slider).toHaveAttribute("aria-valuetext", "2026-12-24: 1.0432 NZD");
    fireEvent.keyDown(slider, { key: "Home" });
    expect(slider).toHaveAttribute("aria-valuetext", "2026-12-22: 1.0385 NZD");
    expect(screen.getByText("The newest 100 published prices.")).toBeInTheDocument();
    expect(queriesTo(requests, path).filter((query) => query.pageSize === "100")).toEqual([{ status: "Published", pageSize: "100" }]);
  });

  it("is not drawn with fewer than two prices", async () => {
    renderFund(path, { [path]: prices([published("2026-12-24", 1.0432)], [published("2026-12-24", 1.0432)]) });

    await screen.findByRole("table", { name: "Unit prices" });
    expect(screen.queryByRole("slider")).not.toBeInTheDocument();
    expect(screen.queryByText("The newest 100 published prices.")).not.toBeInTheDocument();
  });
});

describe("The returns from the tab Unit prices (adviser-portal-fund-update UP33)", () => {
  it.each([["with a chart", [published("2026-12-24", 1.0432), published("2026-12-23", 1.04)]], ["with no chart", []]])("are a link over the table, %s", async (_case, chart) => {
    renderFund(path, { [path]: prices([published("2026-12-24", 1.0432)], chart) });

    const link = await screen.findByRole("link", { name: "Returns of the fund" });
    expect(link).toHaveAttribute("href", `${F}/fund-updates/returns`);
    expect(link.compareDocumentPosition(await screen.findByRole("table", { name: "Unit prices" }))).toBe(Node.DOCUMENT_POSITION_FOLLOWING);
    if (chart.length > 0) {
      expect((await screen.findByRole("slider", { name: /Unit price/ })).compareDocumentPosition(link)).toBe(Node.DOCUMENT_POSITION_FOLLOWING);
    }
  });
});

describe("The table of the unit prices (adviser-portal-managed-funds FU18)", () => {
  it("shows a price only on a Published row, and the words of every hold reason", async () => {
    renderFund(path, {
      [path]: prices([
        unitPrice({
          date: "2026-12-24", status: "Held", price: null, workedOutPrice: 1.1, movePercent: 5.77, holdReasons: ["PriceMove", "IncompleteValuation"],
        }),
        unitPrice({ date: "2026-12-23", basis: "StatedValue", price: 1.04, workedOutPrice: 1.05, movePercent: -0.12 }),
        unitPrice({ date: "2026-12-22", status: "NotPriced", price: null, workedOutPrice: null, movePercent: null, holdReasons: ["NoValue"] }),
        published("2026-12-21", 1.0385),
      ]),
    });

    const table = await screen.findByRole("table", { name: "Unit prices" });
    expect(tableRows(table)).toEqual([
      ["Pricing day", "Status", "Price", "Worked out", "Move", "Net asset value", "Units on issue", "Why it was held", "Pricing error"],
      ["2026-12-24", "Held", "", "1.1000", "+5.77%", "1,304,000.52", "1,250,000.5000", "The price moved more than the limit.The net asset value of this day leaves something out.", ""],
      ["2026-12-23", "Published", "1.0400", "1.0500", "-0.12%", "1,304,000.52", "1,250,000.5000", "", ""],
      ["2026-12-22", "No price for this day", "", "", "", "1,304,000.52", "1,250,000.5000", "No price above 0 was worked out.", ""],
      ["2026-12-21", "Published", "1.0385", "", "+0.31%", "1,304,000.52", "1,250,000.5000", "", ""],
    ]);
    expect(numericColumns(table)).toEqual(numericOnly(["Price", "Worked out", "Move", "Net asset value", "Units on issue"]));
    expect(within(table).getByRole("link", { name: "2026-12-24" })).toHaveAttribute("href", `${path}/2026-12-24`);
    expect(within(table).getByText("Held")).toHaveAttribute("data-tone", "attention");
    expect(within(table).queryAllByText("Published").filter((word) => word.hasAttribute("data-tone"))).toEqual([]);
  });

  it("filters by status and by the days, and turns the page", async () => {
    const { requests } = renderFund(path, { [path]: prices([published("2026-12-24", 1.0432)], [], 45) });
    const asked = () => queriesTo(requests, path).filter((query) => query.pageSize === "20");

    await screen.findByRole("table", { name: "Unit prices" });
    expect(filterBar(document.body).notStandard).toEqual({ From: "short", To: "short" });
    fireEvent.click(screen.getByRole("button", { name: "Next" }));
    await waitFor(() => expect(asked()).toHaveLength(2));
    await chooseOption("Status", "Held");
    fireEvent.change(screen.getByLabelText("From"), { target: { value: "2026-12-01" } });
    await waitFor(() => expect(asked().at(-1)).toEqual({ status: "Held", from: "2026-12-01", page: "1", pageSize: "20" }));
    expect(asked().slice(0, 2)).toEqual([{ page: "1", pageSize: "20" }, { page: "2", pageSize: "20" }]);
  });

  it("says that no day is priced yet, and that no day matches", async () => {
    const { router } = renderFund(path, { [path]: prices([]) });

    expect(await screen.findByText("No pricing day of this fund is priced yet.")).toBeInTheDocument();
    await router.navigate(`${path}?status=Held`);
    expect(await screen.findByText("No pricing day matches these filters.")).toBeInTheDocument();
  });
});

describe("The pricing errors on the tab Unit prices (adviser-portal-fund-pricing-errors PE2, PE25)", () => {
  const error = { id: "e-1", status: "Proposed", correctPrice: 1.1005, errorPercent: 0.49 };
  const mark = "Some of these prices are named in a pricing error. A published price is never changed; the correct price is on the pricing error.";

  it.each([
    [0, "Pricing errors"],
    [2, "Pricing errors2 open"],
  ])("links to the pricing errors, with the %s open ones, and to the check of past prices", async (openPricingErrors, words) => {
    renderFund(path, { [F]: fund({ unit: { ...unit, openPricingErrors } }), [path]: prices([published("2026-12-24", 1.0432)]) }, officer());

    const errors = await screen.findByRole("link", { name: "Pricing errors" });
    expect(errors).toHaveAttribute("href", `${F}/pricing-errors`);
    expect(errors.parentElement?.textContent).toBe(words);
    expect(screen.getByRole("link", { name: "Check past prices" })).toHaveAttribute("href", `${F}/price-checks`);
  });

  it("shows neither link for a fund with no unit", async () => {
    renderFund(path, { [F]: fund({ unit: null }) });

    await screen.findByText("This fund has no unit, so it has no price.");
    expect(screen.queryByRole("link", { name: "Pricing errors" })).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Check past prices" })).not.toBeInTheDocument();
  });

  it("shows the correct price, the difference and the status of a day of an error, as a link to it", async () => {
    renderFund(path, { [path]: prices([{ ...published("2026-12-24", 1.1059), pricingError: error }, published("2026-12-23", 1.04)]) });

    const table = await screen.findByRole("table", { name: "Unit prices" });
    const words = "Correct price 1.1005 (+0.49%)Proposed, waits for a second person";
    expect(tableRows(table).map((cells) => cells.at(-1))).toEqual(["Pricing error", words, ""]);
    expect(within(table).getByRole("link", { name: /^Correct price/ })).toHaveAttribute("href", `${F}/pricing-errors/e-1`);
  });

  it.each([
    ["one of its prices is named in an error", error, 1],
    ["none is", null, 0],
  ])("marks the chart when %s", async (_when, pricingError, marks) => {
    renderFund(path, { [path]: prices([], [published("2026-12-24", 1.0432), { ...published("2026-12-23", 1.04), pricingError }]) });

    await screen.findByRole("slider", { name: /Unit price/ });
    expect(screen.queryAllByText(mark)).toHaveLength(marks);
  });
});
