import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { officer } from "@/test/complianceOfficer";
import { feeUser } from "@/test/fees";
import { F, fund, fundName, page, queriesTo, renderFund, tableRows, unit } from "@/test/managedFunds";
import { numericColumns, numericOnly } from "@/test/numeric";

const list = "/managed-funds";
const other = (id: string, name: string, overrides: Record<string, unknown>) => ({ ...fund(), id, name, ...overrides });

describe("The managed funds of the firm (adviser-portal-managed-funds FU3)", () => {
  it("shows each fund with its columns, in the order of the read, and the name as a link", async () => {
    renderFund(list, {
      [list]: page([
        fund(),
        other("f2", "Example Growth Fund", { unit: { ...unit, lastPrice: null, unitsOnIssue: 0 }, valuedThrough: null }),
        other("f3", "Example Income Fund", { unit: null, baseCurrency: "USD" }),
      ]),
    });

    const table = await screen.findByRole("table", { name: "Funds" });
    expect(tableRows(table)).toEqual([
      ["Name", "Base currency", "Status", "Valued through", "Last unit price", "Units on issue"],
      [fundName, "NZD", "Open", "2026-12-24", "1.0432for 2026-12-24", "1,250,000.5000"],
      ["Example Growth Fund", "NZD", "Open", "Not valued yet", "Not priced yet", "0.0000"],
      ["Example Income Fund", "USD", "Open", "2026-12-24", "No unit", ""],
    ]);
    expect(within(table).getByRole("link", { name: fundName })).toHaveAttribute("href", F);
    expect(numericColumns(table)).toEqual(numericOnly(["Last unit price", "Units on issue"]));
  });

  it("says under the name of a fund that its unit price is held, in the tone of something that waits", async () => {
    renderFund(list, { [list]: page([fund({ unit: { ...unit, heldDate: "2026-12-23" } }), other("f2", "Example Growth Fund", {})]) });

    const words = await screen.findByText("The unit price of 2026-12-23 is held.");
    expect(words.closest("td")).toHaveTextContent(fundName);
    expect(words).toHaveClass("text-status-attention-foreground");
    expect(screen.getAllByText(/is held\.$/)).toHaveLength(1);
  });

  // adviser-portal-fund-pricing-errors PE26.
  it("says under the name of a fund that pricing errors are open, as a link to the open ones", async () => {
    renderFund(list, { [list]: page([fund({ unit: { ...unit, openPricingErrors: 2 } }), other("f2", "Example Growth Fund", {}), other("f3", "No unit", { unit: null })]) });

    const words = await screen.findByRole("link", { name: "2 pricing error(s) are open." });
    expect(words).toHaveAttribute("href", `${F}/pricing-errors?open=true`);
    expect(words.closest("td")).toHaveTextContent(fundName);
    expect(screen.getAllByText(/pricing error\(s\) are open/)).toHaveLength(1);
  });

  it("asks for the Open funds, and for every fund when the box is ticked", async () => {
    const { requests } = renderFund(list, { [list]: page([fund()], 25) });

    await screen.findByRole("table", { name: "Funds" });
    const box = screen.getByRole("checkbox", { name: "Show closed funds" });
    expect(box).not.toBeChecked();
    fireEvent.click(screen.getByRole("button", { name: "Next" }));
    await waitFor(() => expect(queriesTo(requests, list)).toHaveLength(2));
    fireEvent.click(box);
    await waitFor(() => expect(queriesTo(requests, list)).toEqual([
      { enabledOnly: "true", page: "1", pageSize: "20" },
      { enabledOnly: "true", page: "2", pageSize: "20" },
      { page: "1", pageSize: "20" },
    ]));
  });

  it.each([
    ["a TenantAdmin", 1, feeUser()],
    ["a ComplianceOfficer", 0, officer()],
  ])("says that the firm has none, and offers %s %s form(s)", async (_who, forms, me) => {
    renderFund(list, { [list]: page([]) }, me);

    expect(await screen.findByText("Your firm has no managed fund.")).toBeInTheDocument();
    expect(screen.queryAllByRole("link", { name: "New fund" })).toHaveLength(forms);
  });
});
