import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { officer } from "@/test/complianceOfficer";
import { feeUser, json, problem } from "@/test/fees";
import { F, fund, noContent, page, queriesTo, renderFund, requestsOf, settingsRow, tableRows } from "@/test/managedFunds";

const path = `${F}/settings`;
const rows = `${F}/unit-pricing-settings`;
const pending = settingsRow({
  id: "s-2", effectiveFrom: "2027-02-01", state: "Pending", pricingWeekdays: ["Monday", "Wednesday"], cutOffTime: "03:00", minimumApplicationAmount: 1000,
  minimumHoldingUnits: 500, pricingErrorThresholdPercent: 0.25, minimumCompensationAmount: 5,
});
const header = [
  "From", "State", "Pricing days", "Price decimals", "Unit decimals", "Price move limit", "Cut-off", "Least application", "Least holding",
  // adviser-portal-fund-pricing-errors PE28.
  "Materiality threshold", "Least compensation",
];

describe("The tab Settings of a fund (adviser-portal-managed-funds FU28)", () => {
  it("shows the details and each row of pricing settings with its state", async () => {
    const { requests } = renderFund(path, { [rows]: page([settingsRow(), pending]) });

    const table = await screen.findByRole("table", { name: "Pricing and dealing settings" });
    expect(tableRows(table)).toEqual([
      [...header, ""],
      ["The fund's first day", "In effect", "Mon to Fri", "4", "4", "5%", "02:00 UTC", "0.00 NZD", "0.0000", "0.30%", "None", ""],
      ["2027-02-01", "Not yet in effect", "Mon, Wed", "4", "4", "5%", "03:00 UTC", "1,000.00 NZD", "500.0000", "0.25%", "5.00 NZD", "EditRemove"],
    ]);
    const details = screen.getByRole("heading", { level: 2, name: "Details" }).closest("section")!;
    for (const words of ["Example Balanced Fund", "2026-09-01", "Example Supervisors Limited", "Example Custody Nominees Limited"]) {
      expect(details).toHaveTextContent(words);
    }
    expect(within(details).getByRole("link", { name: "Edit" })).toHaveAttribute("href", `${F}/edit`);
    expect(within(table).getByRole("link", { name: "Edit" })).toHaveAttribute("href", `${path}/pricing/s-2/edit`);
    expect(screen.getByRole("link", { name: "New settings from a day" })).toHaveAttribute("href", `${path}/pricing/new`);
    expect(queriesTo(requests, rows)).toEqual([{ pageSize: "100" }]);
  });

  it.each([
    ["a ComplianceOfficer", officer(), "Open", 0],
    ["a TenantAdmin of a Closed fund", feeUser(), "Closed", 1],
  ])("offers %s no change of the settings", async (_who, me, status, edits) => {
    renderFund(path, { [F]: fund({ status }), [rows]: page([settingsRow(), pending]) }, me);

    const table = await screen.findByRole("table", { name: "Pricing and dealing settings" });
    expect(tableRows(table)[0]).toEqual(header);
    expect(within(table).queryAllByRole("button")).toEqual([]);
    expect(within(table).queryAllByRole("link")).toEqual([]);
    expect(screen.queryByRole("link", { name: "New settings from a day" })).not.toBeInTheDocument();
    const details = screen.getByRole("heading", { level: 2, name: "Details" }).closest("section")!;
    expect(within(details).queryAllByRole("link", { name: "Edit" })).toHaveLength(edits);
  });

  it("shows only the details for a fund with no unit", async () => {
    const { requests } = renderFund(path, { [F]: fund({ unit: null }) });

    await screen.findByRole("heading", { level: 2, name: "Details" });
    expect(screen.queryByRole("heading", { level: 2, name: "Pricing and dealing settings" })).not.toBeInTheDocument();
    expect(queriesTo(requests, rows)).toEqual([]);
  });

  it("asks once before a row is removed, and reads the rows again", async () => {
    let removed = false;
    const { requests } = renderFund(path, {
      [rows]: () => json({ items: removed ? [settingsRow()] : [settingsRow(), pending], page: 1, pageSize: 100, totalCount: 2 }),
      [`DELETE ${rows}/s-2`]: () => {
        removed = true;
        return noContent();
      },
    });

    fireEvent.click(await screen.findByRole("button", { name: "Remove" }));
    const dialog = screen.getByRole("dialog", { name: "Remove the settings from 2027-02-01?" });
    expect(requestsOf(requests, "DELETE", `${rows}/s-2`)).toHaveLength(0);
    fireEvent.click(within(dialog).getByRole("button", { name: "Remove" }));

    await waitFor(() => expect(screen.queryByText("2027-02-01")).not.toBeInTheDocument());
    expect(requestsOf(requests, "DELETE", `${rows}/s-2`)).toHaveLength(1);
  });

  it("says that a row took effect in the meantime, and reads the rows again", async () => {
    const detail = "The pricing settings row has reached its first day, so it cannot be changed or deleted. Add a new row from a later date instead.";
    const { requests } = renderFund(path, {
      [rows]: page([settingsRow(), pending]),
      [`DELETE ${rows}/s-2`]: () => problem(409, { code: "unit_pricing_settings_in_effect", detail }),
    });

    fireEvent.click(await screen.findByRole("button", { name: "Remove" }));
    fireEvent.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Remove" }));

    expect(await screen.findByText(detail)).toBeInTheDocument();
    await waitFor(() => expect(queriesTo(requests, rows)).toHaveLength(2));
  });
});
