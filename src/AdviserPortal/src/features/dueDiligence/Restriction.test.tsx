import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { admin, adviserMe, customer, customerId, renderDueDiligence, restriction, world } from "@/test/dueDiligence";
import { json, requestsTo, stubBrowser } from "@/test/fees";

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return { ...actual, startLogin: vi.fn() };
});

const tabPath = `/customers/${customerId}/due-diligence`;
const restrictionsPath = `/users/customers/${customerId}/restrictions`;
const notice =
  "This customer is restricted. No new Custodial account, receipt, buy order, rebalance or transfer in is taken. Withdrawals, sell orders, transfers out and an account closure go on.";
const restricted = { ...customer, restricted: true };
const lifted = restriction({
  id: "5e500000-0000-0000-0000-000000000000",
  reason: "A deposit from an unknown payer.",
  setAt: "2026-12-10T00:00:00Z",
  lifted: { by: { id: "x", name: "Morgan Admin" }, at: "2026-12-11T00:00:00Z", note: "The payer was the Customer's employer." },
});

function section() {
  return screen.getByRole("heading", { name: "Restriction" }).closest("section") as HTMLElement;
}

describe("the restriction (adviser-portal-due-diligence DD22, DD2)", () => {
  beforeEach(() => {
    stubBrowser(tabPath);
  });

  it.each([
    ["the tab Due diligence", tabPath],
    ["the tab Accounts", `/customers/${customerId}`],
  ])("marks a restricted Customer with the badge Restricted in the header on %s", async (_tab, path) => {
    stubBrowser(path);
    renderDueDiligence(adviserMe(), path, world({ customer: restricted }));

    const heading = await screen.findByRole("heading", { level: 1, name: "Jordan Lee" });
    const header = heading.parentElement!.parentElement as HTMLElement;
    expect(within(header).getByText("Restricted")).toHaveAttribute("data-tone", "attention");
  });

  it("shows an Adviser the notice and who can lift it, and no reason, name or history", async () => {
    const { requests } = renderDueDiligence(adviserMe(), tabPath, world({ customer: restricted }));

    expect(await screen.findByText(notice)).toBeInTheDocument();
    expect(screen.getByText("A firm administrator can lift the restriction.")).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Restriction" })).not.toBeInTheDocument();
    expect(screen.queryByText(restriction().reason)).not.toBeInTheDocument();
    expect(requests.filter((request) => request.url.includes("/restrictions"))).toHaveLength(0);
  });

  it("shows no notice for a Customer who is not restricted", async () => {
    renderDueDiligence(adviserMe(), tabPath, world());

    await screen.findByRole("heading", { name: "Status" });
    expect(screen.queryByText(notice)).not.toBeInTheDocument();
  });

  it("shows a TenantAdmin the restriction in force and the earlier ones from the first page", async () => {
    const { requests } = renderDueDiligence(admin(), tabPath, world({ customer: restricted, restrictions: [restriction(), lifted] }));

    expect(await screen.findByText(notice)).toBeInTheDocument();
    const card = (await screen.findByRole("heading", { name: "Restriction" })).closest("section") as HTMLElement;
    expect(await within(card).findByText(restriction().reason)).toBeInTheDocument();
    expect(within(card).getByText("Set by Taylor Admin on 2026-12-18 13:30")).toBeInTheDocument();
    expect(within(card).getByRole("button", { name: "Lift" })).toBeInTheDocument();
    expect(within(card).getByText("A deposit from an unknown payer.")).toBeInTheDocument();
    expect(within(card).getByText("Set by Taylor Admin on 2026-12-10 13:00")).toBeInTheDocument();
    expect(within(card).getByText("Lifted by Morgan Admin on 2026-12-11 13:00")).toBeInTheDocument();
    expect(within(card).getByText("The payer was the Customer's employer.")).toBeInTheDocument();
    expect(within(card).queryByRole("button", { name: "Restrict this customer" })).not.toBeInTheDocument();
    const read = requestsTo(requests, "GET", restrictionsPath)[0];
    expect(new URL(read.url).searchParams.get("page")).toBe("1");
    expect(new URL(read.url).searchParams.get("pageSize")).toBe("20");
  });

  it("restricts with a required reason and reads the Customer and the restrictions again", async () => {
    const { requests } = renderDueDiligence(admin(), tabPath, world({ restrictions: [lifted] }), (request) =>
      request.method === "POST" ? json({ id: "5e500000-0000-0000-0000-0000000000aa" }, 201) : undefined,
    );

    await screen.findByRole("heading", { name: "Restriction" });
    const restrict = await within(section()).findByRole("button", { name: "Restrict this customer" });
    const customerReads = requestsTo(requests, "GET", `/users/customers/${customerId}`).length;
    fireEvent.click(restrict);
    const dialog = await screen.findByRole("dialog");
    expect(
      within(dialog).getByText(
        "It stops what comes in for this customer and never the way out. It cancels nothing that is under way: cancel live orders and open transfers yourself.",
      ),
    ).toBeInTheDocument();
    fireEvent.click(within(dialog).getByRole("button", { name: "Restrict" }));
    expect(await within(dialog).findByText("Enter a reason.")).toBeInTheDocument();
    fireEvent.change(within(dialog).getByLabelText("Reason"), { target: { value: "A deposit we are looking at." } });
    fireEvent.click(within(dialog).getByRole("button", { name: "Restrict" }));

    await waitFor(() => expect(requestsTo(requests, "POST", restrictionsPath)).toHaveLength(1));
    expect(JSON.parse(await requestsTo(requests, "POST", restrictionsPath)[0].clone().text())).toEqual({
      reason: "A deposit we are looking at.",
    });
    await waitFor(() => expect(requestsTo(requests, "GET", `/users/customers/${customerId}`).length).toBeGreaterThan(customerReads));
    await waitFor(() => expect(requestsTo(requests, "GET", restrictionsPath).length).toBeGreaterThan(1));
  });

  it("lifts with a required note", async () => {
    const { requests } = renderDueDiligence(admin(), tabPath, world({ customer: restricted, restrictions: [restriction()] }), (request) =>
      request.method === "POST" ? new Response(null, { status: 204 }) : undefined,
    );

    fireEvent.click(await screen.findByRole("button", { name: "Lift" }));
    const dialog = await screen.findByRole("dialog");
    expect(within(dialog).getByText("A receipt that went to suspense is not matched again by itself.")).toBeInTheDocument();
    fireEvent.change(within(dialog).getByLabelText("Note"), { target: { value: "Looked at; no concern." } });
    fireEvent.click(within(dialog).getByRole("button", { name: "Lift" }));

    const path = `${restrictionsPath}/${restriction().id}/lift`;
    await waitFor(() => expect(requestsTo(requests, "POST", path)).toHaveLength(1));
    expect(JSON.parse(await requestsTo(requests, "POST", path)[0].clone().text())).toEqual({ note: "Looked at; no concern." });
  });
});
