import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { officer } from "@/test/complianceOfficer";
import { feeUser, problem } from "@/test/fees";
import { accrual, accruals, charges, inTurn, noCharges, pendingRate, rate, rates } from "@/test/fundCharges";
import { F, fund, noContent, page, queriesTo, renderFund, requestsOf, tableRows } from "@/test/managedFunds";

const inEffect = "The management fee rate has reached its first day, so it cannot be changed or deleted. Add a new rate from a later date instead.";
const section = async (name: string) => (await screen.findByRole("heading", { level: 2, name })).closest("section")!;

describe("The tab Charges of a fund (adviser-portal-fund-charges FC1)", () => {
  it.each([
    ["a TenantAdmin", feeUser()],
    ["a ComplianceOfficer", officer()],
  ])("stands between Register and Settings for %s, with its sentence", async (_who, me) => {
    renderFund(charges, noCharges, me);

    expect(await screen.findByText(
      "The charges of a fund are accrued for every day the fund is valued, two days after the day, and are inside the unit price of that day. No unit holder has an entry for them.",
    )).toBeInTheDocument();
    const tabs = within(screen.getByRole("navigation", { name: "Fund pages" }));
    const labels = tabs.getAllByRole("link").map((link) => link.textContent);
    expect(labels.indexOf("Charges")).toBe(labels.indexOf("Settings") - 1);
    expect(labels.indexOf("Charges")).toBeGreaterThan(labels.indexOf("Register"));
    expect(tabs.getByRole("link", { name: "Charges" })).toHaveAttribute("aria-current", "page");
  });
});

describe("The section Management fee (adviser-portal-fund-charges FC2, FC3)", () => {
  it("shows the rate of today, the newest day accrued, the formula and the rows with their state", async () => {
    const { requests } = renderFund(charges, {
      ...noCharges, [rates]: page([rate(), pendingRate()]), [accruals]: page([accrual()], 115),
    });

    const root = await section("Management fee");
    expect(await within(root).findByText("Rate today: 1% a year, from 2026-09-01")).toBeInTheDocument();
    expect(await within(root).findByText("Accrued through 2026-12-24")).toBeInTheDocument();
    expect(root).toHaveTextContent(
      "The fee of a day is the rate, times the assets of the fund's valuation of that day, divided by 365. It is paid to the firm after each calendar month, by the platform.",
    );
    const table = await within(root).findByRole("table", { name: "Management fee rates" });
    expect(tableRows(table)).toEqual([
      ["From", "Rate", "State", ""],
      ["2026-09-01", "1% a year", "In effect", ""],
      ["2027-02-01", "0.95% a year", "Not yet in effect", "EditRemove"],
    ]);
    expect(within(table).getByRole("link", { name: "Edit" })).toHaveAttribute("href", `${charges}/rates/r-2/edit`);
    expect(within(root).getByRole("link", { name: "New rate from a day" })).toHaveAttribute("href", `${charges}/rates/new`);
    expect(within(root).getByRole("link", { name: "Accruals by the day" })).toHaveAttribute("href", `${charges}/accruals?kind=ManagementFee`);
    expect(queriesTo(requests, rates)).toEqual([{ pageSize: "100" }]);
    expect(queriesTo(requests, accruals)).toEqual([{ kind: "ManagementFee", pageSize: "1" }]);
  });

  it("says that a fund has no rate and that nothing is accrued", async () => {
    renderFund(charges, { ...noCharges, [F]: fund({ managementFee: null }) });

    const root = await section("Management fee");
    expect(await within(root).findByText("No rate: the fund is charged no management fee.")).toBeInTheDocument();
    expect(await within(root).findByText("Nothing accrued yet.")).toBeInTheDocument();
    expect(within(root).queryByRole("table")).not.toBeInTheDocument();
  });

  it.each([
    ["a ComplianceOfficer", officer(), "Open"],
    ["a TenantAdmin of a Closed fund", feeUser(), "Closed"],
  ])("offers %s no change of a rate", async (_who, me, status) => {
    renderFund(charges, { ...noCharges, [F]: fund({ status }), [rates]: page([rate(), pendingRate()]) }, me);

    const table = await screen.findByRole("table", { name: "Management fee rates" });
    expect(tableRows(table)[0]).toEqual(["From", "Rate", "State"]);
    expect(within(table).queryAllByRole("button")).toEqual([]);
    expect(within(table).queryAllByRole("link")).toEqual([]);
    expect(screen.queryByRole("link", { name: "New rate from a day" })).not.toBeInTheDocument();
  });

  it("asks once before a rate is removed, and reads the rates again", async () => {
    const { requests } = renderFund(charges, {
      ...noCharges, [rates]: inTurn([rate(), pendingRate()], [rate()]), [`DELETE ${rates}/r-2`]: noContent,
    });

    fireEvent.click(await screen.findByRole("button", { name: "Remove" }));
    const dialog = screen.getByRole("dialog", { name: "Remove the rate from 2027-02-01?" });
    expect(requestsOf(requests, "DELETE", `${rates}/r-2`)).toHaveLength(0);
    fireEvent.click(within(dialog).getByRole("button", { name: "Remove" }));

    await waitFor(() => expect(screen.queryByText("2027-02-01")).not.toBeInTheDocument());
    expect(requestsOf(requests, "DELETE", `${rates}/r-2`)).toHaveLength(1);
  });

  it("says that a rate took effect in the meantime, and reads the rates again", async () => {
    const { requests } = renderFund(charges, {
      ...noCharges, [rates]: page([rate(), pendingRate()]),
      [`DELETE ${rates}/r-2`]: () => problem(409, { code: "management_fee_rate_in_effect", detail: inEffect }),
    });

    fireEvent.click(await screen.findByRole("button", { name: "Remove" }));
    fireEvent.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Remove" }));

    expect(await screen.findByText(inEffect)).toBeInTheDocument();
    await waitFor(() => expect(queriesTo(requests, rates)).toHaveLength(2));
  });
});
