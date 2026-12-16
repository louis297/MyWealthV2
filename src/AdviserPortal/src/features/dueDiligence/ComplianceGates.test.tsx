import { screen, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import {
  admin,
  approvedWithChange,
  customer,
  customerId,
  passportId,
  record,
  renderDueDiligence,
  restriction,
  submissionLine,
  submitted,
  world,
} from "@/test/dueDiligence";
import { feeUser, json, requestsTo, stubBrowser } from "@/test/fees";

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return { ...actual, startLogin: vi.fn() };
});

/** compliance-role R24: the gates of the tab Due diligence ask compliancePermissions, not the role. */
const tabPath = `/customers/${customerId}/due-diligence`;
const dd = `/users/customers/${customerId}/due-diligence`;

const officer = () => feeUser({ id: "44444444-4444-4444-4444-444444444444", name: "Morgan Reid", role: "complianceOfficer" });
const reservedAdmin = () => admin({ compliancePermissions: false });
const restricted = { ...customer, restricted: true };

describe("the gates of the tab Due diligence (adviser-portal-due-diligence DD2, DD6 to DD8, DD19, DD21, DD22)", () => {
  beforeEach(() => {
    stubBrowser(tabPath);
  });

  it("shows the decision card to a ComplianceOfficer who did not submit", async () => {
    renderDueDiligence(officer(), tabPath, world({ record: submitted() }));

    const card = (await screen.findByRole("heading", { name: "Decision" })).closest("section") as HTMLElement;
    expect(within(card).getByRole("button", { name: "Approve" })).toBeInTheDocument();
  });

  it("shows a TenantAdmin of a Tenant that reserves compliance the sentence, and no card", async () => {
    renderDueDiligence(reservedAdmin(), tabPath, world({ record: submitted() }));

    expect(await screen.findByText("This record waits for a decision.")).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Decision" })).not.toBeInTheDocument();
  });

  it("shows the restriction section to a ComplianceOfficer and reads the restrictions", async () => {
    const { requests } = renderDueDiligence(officer(), tabPath, world({ customer: restricted, restrictions: [restriction()] }));

    const card = (await screen.findByRole("heading", { name: "Restriction" })).closest("section") as HTMLElement;
    expect(await within(card).findByText(restriction().reason)).toBeInTheDocument();
    expect(requestsTo(requests, "GET", `/users/customers/${customerId}/restrictions`)).toHaveLength(1);
  });

  it("shows a TenantAdmin of a reserving Tenant what an Adviser sees, and sends no restrictions call", async () => {
    const { requests } = renderDueDiligence(reservedAdmin(), tabPath, world({ customer: restricted, restrictions: [restriction()] }));

    expect(await screen.findByText("A firm administrator can lift the restriction.")).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Restriction" })).not.toBeInTheDocument();
    expect(requests.filter((request) => request.url.includes("/restrictions"))).toHaveLength(0);
  });

  it("has the column Risk rating for a ComplianceOfficer and not for a TenantAdmin without the set", async () => {
    const lines = [submissionLine()];
    const first = renderDueDiligence(officer(), tabPath, world({ record: approvedWithChange("InPreparation"), submissions: lines }));
    let table = (await screen.findByRole("heading", { name: "Submissions" })).closest("section")!.querySelector("table")!;
    expect(within(table).getAllByRole("columnheader").map((cell) => cell.textContent)).toContain("Risk rating");
    first.unmount();

    renderDueDiligence(reservedAdmin(), tabPath, world({ record: approvedWithChange("InPreparation"), submissions: lines }));
    table = (await screen.findByRole("heading", { name: "Submissions" })).closest("section")!.querySelector("table")!;
    expect(within(table).getAllByRole("columnheader").map((cell) => cell.textContent)).not.toContain("Risk rating");
  });

  it("shows Who read this to a ComplianceOfficer, who reads the whole firm", async () => {
    stubBrowser(`${tabPath}/documents/${passportId}`);
    const { requests } = renderDueDiligence(officer(), `${tabPath}/documents/${passportId}`, world({ record: record() }), (request) =>
      request.method === "GET" && new URL(request.url).pathname.endsWith("/reads")
        ? json({ items: [], page: 1, pageSize: 20, totalCount: 0 })
        : undefined,
    );

    expect(await screen.findByRole("heading", { name: "Who read this" })).toBeInTheDocument();
    expect(requestsTo(requests, "GET", `${dd}/documents/${passportId}/reads`)).toHaveLength(1);
  });
});
