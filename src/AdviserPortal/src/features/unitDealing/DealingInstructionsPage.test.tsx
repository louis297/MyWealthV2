import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { formatInstant } from "@/shared/time/instant";
import { chooseOption } from "@/test/chooseOption";
import { officer } from "@/test/complianceOfficer";
import { adviser, feeUser } from "@/test/fees";
import { filterBar } from "@/test/fieldWidths";
import { fundId, fundName, page, queriesTo, tableRows } from "@/test/managedFunds";
import { A, customerId, instruction, instructionId, redemption, renderDealing } from "@/test/unitDealing";

const path = "/dealing-instructions";
const table = () => screen.findByRole("table", { name: "Applications and redemptions" });
const entered = formatInstant("2026-12-23T20:15:00Z");

describe("The list of the instructions (adviser-portal-fund-dealing UD13)", () => {
  it("shows what was asked for, the pricing day, the status and the deal of each", async () => {
    renderDealing(path, {
      [path]: page([
        instruction(),
        redemption({ form: "Units", requestedUnits: 250.25, status: "Cancelled" }),
        redemption({ form: "Amount", requestedAmount: 500, status: "Rejected", rejectedReason: "NoUnits" }),
        redemption({ form: "All", status: "Dealt", units: 1000, price: 1.0432, amount: 1043.2, settled: false }),
        instruction({ status: "Dealt", units: 958.5889, price: 1.0432, amount: 1000, settled: true }),
      ]),
    });

    const [fund, who] = [`${fundName} (EXBF)`, ["Mia Robinson", "Mia units"]];
    expect(tableRows(await table())).toEqual([
      ["Entered", "Kind", "Fund", "Customer", "Account", "Asked for", "Pricing day", "Status", "Deal"],
      [entered, "Application", fund, ...who, "1,000.00 NZD", "2026-12-24", "Waiting for its price", ""],
      [entered, "Redemption", fund, ...who, "250.2500 units", "2026-12-24", "Cancelled", ""],
      [entered, "Redemption", fund, ...who, "500.00 NZD", "2026-12-24", "Rejected", ""],
      [entered, "Redemption", fund, ...who, "All the units", "2026-12-24", "Dealt, the money has not arrived", "1,000.0000 units at 1.0432, 1,043.20 NZD"],
      [entered, "Application", fund, ...who, "1,000.00 NZD", "2026-12-24", "Dealt", "958.5889 units at 1.0432, 1,000.00 NZD"],
    ]);
    const row = within((await table()).querySelectorAll("tbody tr")[0] as HTMLElement);
    expect(row.getByRole("link", { name: entered })).toHaveAttribute("href", `${path}/${instructionId}`);
    expect(row.getByRole("link", { name: "Mia Robinson" })).toHaveAttribute("href", `/customers/${customerId}`);
    expect(row.getByRole("link", { name: "Mia units" })).toHaveAttribute("href", A);
    expect(screen.queryByRole("link", { name: /^New/ })).not.toBeInTheDocument();
  });

  it.each([
    ["a TenantAdmin", feeUser(), 1],
    ["a ComplianceOfficer", officer(), 1],
    ["an Adviser", adviser(), 0],
  ])("names the fund, as a link for %s only when they may open it", async (_who, me, links) => {
    renderDealing(path, { [path]: page([instruction()]) }, me);

    expect(within(await table()).queryAllByRole("link", { name: fundName }).map((link) => link.getAttribute("href"))).toEqual(
      links ? [`/managed-funds/${fundId}`] : [],
    );
  });

  it("filters by kind, status, fund and days, and turns the page", async () => {
    const { requests } = renderDealing(path, { [path]: page([instruction()], 45) });

    await table();
    expect(filterBar(document.body).notStandard).toEqual({ "Pricing day": "short", "Entered from": "short", "Entered to": "short" });
    fireEvent.click(screen.getByRole("button", { name: "Next" }));
    await waitFor(() => expect(queriesTo(requests, path)).toHaveLength(2));
    await chooseOption("Kind", "Redemption");
    await chooseOption("Status", "Waiting for its price");
    await chooseOption("Fund", fundName);
    for (const [label, value] of [["Pricing day", "2026-12-24"], ["Entered from", "2026-12-01"], ["Entered to", "2026-12-31"]]) {
      fireEvent.change(screen.getByLabelText(label), { target: { value } });
    }
    await waitFor(() => expect(queriesTo(requests, path).at(-1)).toEqual({
      kind: "Redemption", status: "Waiting", managedFundId: fundId, pricingDay: "2026-12-24", from: "2026-12-01", to: "2026-12-31", page: "1", pageSize: "20",
    }));
    expect(queriesTo(requests, path).slice(0, 2)).toEqual([{ page: "1", pageSize: "20" }, { page: "2", pageSize: "20" }]);
  });

  it("says that there is none", async () => {
    renderDealing(path);

    expect(await screen.findByText("No application or redemption.")).toBeInTheDocument();
  });
});
