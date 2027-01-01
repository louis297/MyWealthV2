import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { officer } from "@/test/complianceOfficer";
import { feeUser, problem, requestsTo } from "@/test/fees";
import { firstMix, laterMixId, mixesCall, mixInEffect, pendingMix, renderUpdates, U, updatedFund } from "@/test/fundUpdates";
import { F, noContent, page, queriesTo, requestsOf, tableRows } from "@/test/managedFunds";

const path = `${U}/target-mix`;
const block = async (name: string) => (await screen.findByRole("heading", { name })).closest("section") as HTMLElement;
const older = firstMix();
const today = pendingMix({ id: "m-2", effectiveFrom: "2028-01-01", state: "InEffect" });
const world = { [mixesCall]: page([older, today, pendingMix()]) };

describe("The tab Target mix (adviser-portal-fund-update UP28)", () => {
  it("shows each mix with its state and its rows, and which is the mix of today", async () => {
    const { requests } = renderUpdates(path, world);

    const first = await block("From the fund's first day");
    expect(tableRows(within(first).getByRole("table"))).toEqual([
      ["Asset category", "Target", "Range"],
      ["Cash and cash equivalents", "10%", "0% to 20%"],
      ["International fixed interest", "5%", "No range"],
      ["Australasian equities", "45%", "35% to 55%"],
      ["International equities", "30%", "No range"],
      ["Listed property", "10%", "No range"],
      ["Commodities", "0%", "0% to 5%"],
    ]);
    expect(within(first).getByText("In effect")).toBeInTheDocument();
    expect(within(first).queryByText("The mix of today")).not.toBeInTheDocument();
    const now = await block("From 2028-01-01");
    expect(within(now).getByText("In effect")).toBeInTheDocument();
    expect(within(now).getByText("The mix of today")).toBeInTheDocument();
    const pending = await block("From 2028-07-01");
    expect(within(pending).getByText("Not yet in effect")).toBeInTheDocument();
    expect(within(pending).queryByText("The mix of today")).not.toBeInTheDocument();
    expect(screen.getByText(
      "The target investment mix is what your firm states that the fund aims at, by asset category. A range beside a target is a limit: the platform checks each day what the fund holds against each range, and against nothing else of a mix. A mix with no range is checked against nothing.",
    )).toBeInTheDocument();
    expect(screen.getByText("A mix in effect is never changed. A change is made by a new mix from a day to come.")).toBeInTheDocument();
    expect(queriesTo(requests, mixesCall)).toEqual([{ pageSize: "100" }]);
  });

  it("says that none is stated", async () => {
    renderUpdates(path, { [mixesCall]: page([]) });

    expect(await screen.findByText('No target investment mix is stated. A document prints "Not stated", and no range is checked.')).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "State the target mix" })).toHaveAttribute("href", `${path}/new`);
    expect(screen.queryByText("The mix of today")).not.toBeInTheDocument();
  });
});

describe("The actions of the tab Target mix (adviser-portal-fund-update UP29)", () => {
  it("offers a TenantAdmin of an Open fund a new mix, and a change and a removal of a pending one only", async () => {
    renderUpdates(path, world);

    const pending = await block("From 2028-07-01");
    expect(screen.getByRole("link", { name: "New target mix from a day" })).toHaveAttribute("href", `${path}/new`);
    expect(screen.getAllByRole("link", { name: "Edit" })).toEqual([within(pending).getByRole("link", { name: "Edit" })]);
    expect(within(pending).getByRole("link", { name: "Edit" })).toHaveAttribute("href", `${path}/${laterMixId}/edit`);
    expect(screen.getAllByRole("button", { name: "Remove" })).toEqual([within(pending).getByRole("button", { name: "Remove" })]);
  });

  it.each([
    ["a ComplianceOfficer", officer(), updatedFund()],
    ["a TenantAdmin of a Closed fund", feeUser(), updatedFund({ status: "Closed", isActive: false })],
  ])("offers %s nothing", async (_who, me, fund) => {
    renderUpdates(path, { ...world, [F]: fund }, me);

    await block("From 2028-07-01");
    expect(screen.queryByRole("link", { name: /^(Edit|New target mix from a day|State the target mix)$/ })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Remove" })).not.toBeInTheDocument();
  });

  it("asks once before it removes a pending mix, sends no body and reads the mixes again", async () => {
    const { requests } = renderUpdates(path, { ...world, [`DELETE ${mixesCall}/${laterMixId}`]: noContent });

    fireEvent.click(await screen.findByRole("button", { name: "Remove" }));
    const dialog = screen.getByRole("dialog", { name: "Remove the target mix from 2028-07-01?" });
    expect(requestsOf(requests, "DELETE", `${mixesCall}/${laterMixId}`)).toHaveLength(0);
    fireEvent.click(within(dialog).getByRole("button", { name: "Remove" }));
    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    const [sent] = requestsOf(requests, "DELETE", `${mixesCall}/${laterMixId}`);
    expect(await sent.clone().text()).toBe("");
    await waitFor(() => expect(requestsTo(requests, "GET", mixesCall)).toHaveLength(2));
  });

  it("shows why a mix that has taken effect is not removed, and reads the mixes again", async () => {
    const { requests } = renderUpdates(path, {
      ...world, [`DELETE ${mixesCall}/${laterMixId}`]: () => problem(409, { code: "target_investment_mix_in_effect", detail: mixInEffect }),
    });

    fireEvent.click(await screen.findByRole("button", { name: "Remove" }));
    fireEvent.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Remove" }));
    expect(await screen.findByText(mixInEffect)).toBeInTheDocument();
    await waitFor(() => expect(requestsTo(requests, "GET", mixesCall)).toHaveLength(2));
  });
});
