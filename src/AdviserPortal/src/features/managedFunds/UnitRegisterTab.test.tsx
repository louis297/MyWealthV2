import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { json } from "@/test/fees";
import { F, fund, page, queriesTo, renderFund, tableRows } from "@/test/managedFunds";
import { numericColumns, numericOnly } from "@/test/numeric";

const path = `${F}/register`;
const register = `${F}/unit-register`;
const lines = `${register}/lines`;
const holder = (overrides: Record<string, unknown> = {}) => ({
  accountId: "a-1", accountName: "Mia units", customerId: "c-1", customerName: "Mia Robinson",
  address: { lines: ["1 George Street", "Auckland 1010"], country: "NZ", countryName: "New Zealand" }, units: 750000.5, firstIssuedOn: "2026-09-01",
  lastChangedOn: "2026-12-01", ...overrides,
});
const line = (overrides: Record<string, unknown> = {}) => ({
  id: "l-1", accountId: "a-1", accountName: "Mia units", customerId: "c-1", customerName: "Mia Robinson", date: "2026-12-01", kind: "Issue", units: 1000,
  recordedAt: "2026-12-03T13:00:00Z", reason: "Application", dealingInstructionId: "d-1", transactionId: "t-1", ...overrides,
});
const answer = (items: unknown[], totalCount = items.length, date: string | null = null) => () =>
  json({ managedFundId: "x", date, unitsOnIssue: 1250000.5, items, page: 1, pageSize: 20, totalCount });

describe("The unit register of a fund (adviser-portal-managed-funds FU26)", () => {
  it("shows the units on issue, the number of unit holders and each of them with the address", async () => {
    const { requests } = renderFund(path, {
      [register]: answer([holder(), holder({ accountId: "a-2", accountName: "Ned units", customerId: "c-2", customerName: "Ned North", address: null, units: 500000 })], 27),
    });

    const table = await screen.findByRole("table", { name: "Unit holders" });
    expect(tableRows(table)).toEqual([
      ["Customer", "Account", "Address", "Units", "First issued", "Last changed"],
      ["Mia Robinson", "Mia units", "1 George Street, Auckland 1010, New Zealand", "750,000.5000", "2026-09-01", "2026-12-01"],
      ["Ned North", "Ned units", "No address recorded", "500,000.0000", "2026-09-01", "2026-12-01"],
    ]);
    expect(numericColumns(table)).toEqual(numericOnly(["Units"]));
    expect(within(table).getByRole("link", { name: "Mia Robinson" })).toHaveAttribute("href", "/customers/c-1");
    expect(within(table).getByRole("link", { name: "Mia units" })).toHaveAttribute("href", "/accounts/a-1");
    expect(screen.getByText("Units on issue: 1,250,000.5000")).toBeInTheDocument();
    expect(screen.getByText("27 unit holder(s)")).toBeInTheDocument();
    expect(screen.getByText(
      "The register dates an issue or a cancellation on its pricing day. The ledger books it when it is dealt, two days later or more, so the holdings of an account can differ from this list for the days between.",
    )).toBeInTheDocument();
    expect(queriesTo(requests, register)).toEqual([{ page: "1", pageSize: "20" }]);
  });

  it("reads the register at the end of a day, and turns its page", async () => {
    const { requests } = renderFund(path, { [register]: answer([holder()], 45) });

    await screen.findByRole("table", { name: "Unit holders" });
    fireEvent.click(screen.getByRole("button", { name: "Next" }));
    await waitFor(() => expect(queriesTo(requests, register)).toHaveLength(2));
    fireEvent.change(screen.getByLabelText("As at"), { target: { value: "2026-10-31" } });

    await waitFor(() => expect(queriesTo(requests, register).slice(1)).toEqual([
      { page: "2", pageSize: "20" }, { date: "2026-10-31", page: "1", pageSize: "20" },
    ]));
  });

  it("says that nobody holds a unit, and that a fund has none", async () => {
    renderFund(path, { [register]: answer([]) });

    expect(await screen.findByText("Nobody holds a unit of this fund.")).toBeInTheDocument();
  });

  it("reads no register for a fund with no unit", async () => {
    const { requests } = renderFund(path, { [F]: fund({ unit: null }) });

    expect(await screen.findByText("This fund has no unit, so it has no price.")).toBeInTheDocument();
    expect(queriesTo(requests, register)).toEqual([]);
  });
});

describe("The lines of the register (adviser-portal-managed-funds FU27)", () => {
  it("are read when they are opened, each with its kind, its reason and its links", async () => {
    const { requests } = renderFund(path, {
      [register]: answer([holder()]),
      [lines]: page([line(), line({ id: "l-2", kind: "Cancellation", reason: "Redemption", units: 250.25, dealingInstructionId: null, transactionId: "t-2" })]),
    });

    await screen.findByRole("table", { name: "Unit holders" });
    expect(queriesTo(requests, lines)).toEqual([]);
    fireEvent.click(screen.getByRole("button", { name: "Lines" }));

    const table = await screen.findByRole("table", { name: "Lines of the register" });
    expect(tableRows(table)).toEqual([
      ["Day", "Kind", "Reason", "Units", "Customer", "Account", ""],
      ["2026-12-01", "Issued", "Application", "1,000.0000", "Mia Robinson", "Mia units", "InstructionTransaction"],
      ["2026-12-01", "Cancelled", "Redemption", "250.2500", "Mia Robinson", "Mia units", "Transaction"],
    ]);
    expect(within(table).getByRole("link", { name: "Instruction" })).toHaveAttribute("href", "/dealing-instructions/d-1");
    expect(within(table).getAllByRole("link", { name: "Transaction" })[0]).toHaveAttribute("href", "/transactions/t-1");
    expect(queriesTo(requests, lines)).toEqual([{ page: "1", pageSize: "20" }]);
  });

  it("link a line of a compensation to its pricing error, in the place of an instruction (adviser-portal-fund-pricing-errors PE35)", async () => {
    renderFund(path, {
      [register]: answer([holder()]),
      [lines]: page([line({ reason: "PricingErrorCompensation", dealingInstructionId: null, pricingErrorId: "e-1" })]),
    });

    fireEvent.click(await screen.findByRole("button", { name: "Lines" }));

    const table = await screen.findByRole("table", { name: "Lines of the register" });
    const [, cells] = tableRows(table);
    expect([cells[2], cells[6]]).toEqual(["Pricing error compensation", "Pricing errorTransaction"]);
    expect(within(table).getByRole("link", { name: "Pricing error" })).toHaveAttribute("href", `${F}/pricing-errors/e-1`);
  });

  it.each([["Tax", "Cancellation", "Tax of a quarter"], ["TaxCredit", "Issue", "Tax credit of a quarter"]])(
    "name the reason %s, with the Transaction and no instruction (adviser-portal-fund-tax FT37)", async (reason, kind, words) => {
      renderFund(path, { [register]: answer([holder()]), [lines]: page([line({ reason, kind, dealingInstructionId: null })]) });

      fireEvent.click(await screen.findByRole("button", { name: "Lines" }));

      const table = await screen.findByRole("table", { name: "Lines of the register" });
      const [, cells] = tableRows(table);
      expect([cells[2], cells[6]]).toEqual([words, "Transaction"]);
      expect(within(table).getByRole("link", { name: "Transaction" })).toHaveAttribute("href", "/transactions/t-1");
    });

  it("have filters and a pager of their own", async () => {
    const { requests } = renderFund(path, { [register]: answer([holder()], 45), [lines]: page([line()], 45) });

    await screen.findByRole("table", { name: "Unit holders" });
    fireEvent.click(screen.getByRole("button", { name: "Lines" }));
    const section = (await screen.findByRole("table", { name: "Lines of the register" })).closest("section")!;
    fireEvent.click(within(section).getByRole("button", { name: "Next" }));
    await waitFor(() => expect(queriesTo(requests, lines)).toHaveLength(2));
    fireEvent.change(within(section).getByLabelText("From"), { target: { value: "2026-11-01" } });
    fireEvent.change(within(section).getByLabelText("To"), { target: { value: "2026-12-01" } });

    await waitFor(() => expect(queriesTo(requests, lines).at(-1)).toEqual({ from: "2026-11-01", to: "2026-12-01", page: "1", pageSize: "20" }));
    expect(queriesTo(requests, register)).toEqual([{ page: "1", pageSize: "20" }]);
  });

  it("say that none matches", async () => {
    renderFund(path, { [register]: answer([]), [lines]: page([]) });

    fireEvent.click(await screen.findByRole("button", { name: "Lines" }));
    expect(await screen.findByText("No line of the register.")).toBeInTheDocument();
  });
});
