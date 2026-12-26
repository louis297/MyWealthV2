import { screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { officer } from "@/test/complianceOfficer";
import { adviser, feeUser } from "@/test/fees";
import { fundAccount, page, pathOf, queriesTo, tableRows } from "@/test/managedFunds";
import { A, accountId, dealingAccount, instruction, instructionId, redemption, renderDealing } from "@/test/unitDealing";

const list = "/dealing-instructions";
const lists = Object.fromEntries(["/orders", "/in-kind-transfers", "/withdrawals", "/adjustment-requests"].map((path) => [path, page([])]));

describe("the instructions that wait on the tab Overview of an account (adviser-portal-fund-dealing UD19)", () => {
  it.each([
    ["a TenantAdmin", feeUser()],
    ["an Adviser", adviser()],
    ["a ComplianceOfficer", officer()],
  ])("are in the section In progress for %s", async (_who, me) => {
    const { requests } = renderDealing(A, {
      ...lists, [list]: page([instruction(), redemption({ id: "d-2", form: "All" })]), [A]: dealingAccount({ reservedCash: 1000 }),
    }, me);

    const table = await screen.findByRole("table", { name: "Applications and redemptions" });
    expect(tableRows(table)).toEqual([
      ["Kind", "Fund", "Asked for", "Pricing day"],
      ["Application", "Example Balanced Fund (EXBF)", "1,000.00 NZD", "2026-12-24"],
      ["Redemption", "Example Balanced Fund (EXBF)", "All the units", "2026-12-24"],
    ]);
    expect(within(table).getByRole("link", { name: "Application" })).toHaveAttribute("href", `${list}/${instructionId}`);
    expect(screen.queryByText("Nothing in progress.")).not.toBeInTheDocument();
    expect(queriesTo(requests, list)).toEqual([{ accountId, status: "Waiting", pageSize: "100" }]);
    expect(screen.getByText("For open withdrawals, orders and applications.")).toBeInTheDocument();
  });

  it("have no table when none waits", async () => {
    renderDealing(A, lists);

    expect(await screen.findByText("Nothing in progress.")).toBeInTheDocument();
    expect(screen.queryByRole("table", { name: "Applications and redemptions" })).not.toBeInTheDocument();
  });

  it.each([
    ["an account of a fund", fundAccount({ id: accountId })],
    ["an External account", dealingAccount({ custodyMode: "External" })],
  ])("are not read for %s", async (_case, account) => {
    const { requests } = renderDealing(A, { ...lists, [A]: account });

    await screen.findByRole("navigation", { name: "Account pages" });
    await waitFor(() => expect(requests.map(pathOf)).toContain("/currencies"));
    expect(requests.map(pathOf)).not.toContain(list);
  });
});
