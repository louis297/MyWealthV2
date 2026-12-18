import { screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { appRoutes } from "@/app/router";
import { customer, customerId, noRecord, notApprovedReview, renderPortal, sent, tenant, evidence } from "@/test/dueDiligence";
import { feeUser, json } from "@/test/fees";

/** compliance-role R23: the routes of the Adviser Portal for a ComplianceOfficer. */
const officer = () =>
  feeUser({ id: "44444444-4444-4444-4444-444444444444", name: "Morgan Reid", role: "complianceOfficer" });

const register = {
  id: "4c9e7b15-2a6d-4f83-b1c7-8e3f0d5a2acc",
  code: "due-diligence-register",
  name: "Due Diligence Register",
  function: "A register of the due diligence of every customer of the firm.",
  scope: "Tenant",
  allowedTriggers: ["manual", "scheduled"],
  everyCustomer: false,
};

function page<T>(items: T[]) {
  return json({ items, page: 1, pageSize: 20, totalCount: items.length });
}

function handler(request: Request) {
  if (request.method !== "GET") {
    return undefined;
  }
  const url = new URL(request.url);
  const path = url.pathname;
  if (path === "/api/users/me") {
    return json(officer());
  }
  if (path.startsWith("/api/tenants/by-code/")) {
    return json(tenant);
  }
  if (path === "/api/users/customers") {
    return page([customer]);
  }
  if (path === `/api/users/customers/${customerId}`) {
    return json(customer);
  }
  if (path === `/api/users/customers/${customerId}/due-diligence`) {
    return json(noRecord);
  }
  if (path === `/api/users/customers/${customerId}/due-diligence/evidence`) {
    return json(evidence());
  }
  if (path === `/api/users/customers/${customerId}/due-diligence/submissions`) {
    return page([]);
  }
  if (path === "/api/reports") {
    return json(url.searchParams.get("scope") === "Tenant" ? [register] : []);
  }
  if (path === "/api/reports/schedules") {
    return json([]);
  }
  if (path === "/api/reports/executions") {
    return page([]);
  }
  if (path === "/api/screening-hits" || path === "/api/review-reasons" || path === "/api/monitoring-alerts" || path === "/api/suspicion-records" || path === "/api/reliance-arrangements") {
    return page([]);
  }
  if (path === `/api/users/customers/${customerId}/due-diligence/review`) {
    return json(notApprovedReview);
  }
  return undefined;
}

describe("a ComplianceOfficer in the Adviser Portal (compliance-role R23)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    localStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
  });

  it("lands on /customers after sign-in", async () => {
    const { router } = renderPortal(officer(), appRoutes, "/", handler);

    await waitFor(() => expect(router.state.location.pathname).toBe("/customers"), { timeout: 3000 });
  });

  it.each([
    "/dashboard",
    "/accounts",
    "/advisers",
    "/transactions",
    "/withdrawals",
    "/customers/new",
    `/customers/${customerId}/edit`,
    `/customers/${customerId}/performance`,
    `/customers/${customerId}/tax`,
    `/customers/${customerId}/reports`,
    `/customers/${customerId}/accounts/new`,
    "/reports/batches",
  ])("shows /forbidden on %s", async (path) => {
    renderPortal(officer(), appRoutes, path, handler);

    expect(await screen.findByRole("heading", { name: "Forbidden" }, { timeout: 3000 })).toBeInTheDocument();
  });

  it("lists the customers of the whole firm, without the filter by Adviser and without New customer", async () => {
    const { requests } = renderPortal(officer(), appRoutes, "/customers", handler);

    expect(await screen.findByRole("link", { name: customer.name })).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "New customer" })).not.toBeInTheDocument();
    expect(screen.queryByLabelText("Adviser")).not.toBeInTheDocument();
    expect(sent(requests)).not.toContain("GET /users/advisers");
  });

  it("opens /customers/:id on the tab Due diligence, first of three, with no Edit and no Disable (adviser-portal-compliance-officer-accounts CO1)", async () => {
    const { router } = renderPortal(officer(), appRoutes, `/customers/${customerId}`, handler);

    const tabs = await screen.findByRole("navigation", { name: "Customer pages" }, { timeout: 3000 });
    expect(within(tabs).getAllByRole("link").map((link) => link.textContent)).toEqual(["Due diligence", "Accounts", "Bank accounts"]);
    await waitFor(() => expect(router.state.location.pathname).toBe(`/customers/${customerId}/due-diligence`));
    expect(screen.queryByRole("link", { name: "Edit" })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Disable" })).not.toBeInTheDocument();
  });

  it("opens /reports with the tabs Reports, Schedules and History and lists the register", async () => {
    const { requests } = renderPortal(officer(), appRoutes, "/reports", handler);

    const tabs = await screen.findByRole("navigation", { name: /report/i }, { timeout: 3000 });
    expect(within(tabs).getAllByRole("link").map((link) => link.textContent)).toEqual(["Reports", "Schedules", "History"]);
    expect(await screen.findByText("Due Diligence Register")).toBeInTheDocument();
    // The role holds no reports.book.*: no call of the Book scope, which would answer 403.
    expect(requests.map((request) => request.url).filter((url) => url.includes("scope=Book"))).toEqual([]);
  });

  it("opens /screening-hits, the item Screening hits of the group Compliance (adviser-portal-due-diligence-screening SC1)", async () => {
    renderPortal(officer(), appRoutes, "/screening-hits", handler);

    expect(await screen.findByRole("heading", { level: 1, name: "Screening hits" }, { timeout: 3000 })).toBeInTheDocument();
    const group = screen.getByRole("group", { name: "Compliance" });
    expect(within(group).getByRole("link", { name: /^Screening hits/ })).toHaveAttribute("aria-current", "page");
  });

  it("opens /review-reasons, the item Review reasons of the group Compliance (adviser-portal-due-diligence-review RV1)", async () => {
    renderPortal(officer(), appRoutes, "/review-reasons", handler);

    expect(await screen.findByRole("heading", { level: 1, name: "Review reasons" }, { timeout: 3000 })).toBeInTheDocument();
    const group = screen.getByRole("group", { name: "Compliance" });
    expect(within(group).getByRole("link", { name: /^Review reasons/ })).toHaveAttribute("aria-current", "page");
  });

  it.each([
    ["/monitoring-alerts", "Alerts"],
    ["/suspicion-records", "Suspicion records"],
    ["/reliance-arrangements", "Reliance arrangements"],
  ])("opens %s, an item of the group Compliance (adviser-portal-account-monitoring AM1; reliance RL1)", async (path, name) => {
    renderPortal(officer(), appRoutes, path, handler);

    expect(await screen.findByRole("heading", { level: 1, name }, { timeout: 3000 })).toBeInTheDocument();
    const group = screen.getByRole("group", { name: "Compliance" });
    expect(within(group).getByRole("link", { name: new RegExp(`^${name}`) })).toHaveAttribute("aria-current", "page");
  });

  it("opens the Review page of a Customer under the tab Due diligence (adviser-portal-due-diligence-review, Session)", async () => {
    renderPortal(officer(), appRoutes, `/customers/${customerId}/due-diligence/review`, handler);

    expect(
      await screen.findByText("This customer has no approved due diligence record. A review is of an approved record.", {}, { timeout: 3000 }),
    ).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
  });

  it("opens the form of a new party under the tab Due diligence (adviser-portal-due-diligence-entities Routes)", async () => {
    renderPortal(officer(), appRoutes, `/customers/${customerId}/due-diligence/parties/new?kind=person`, handler);

    expect(await screen.findByRole("heading", { name: "Add a person" }, { timeout: 3000 })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
  });

  it("opens the form of a link under the tab Due diligence (adviser-portal-due-diligence-identity-checks Routes)", async () => {
    renderPortal(officer(), appRoutes, `/customers/${customerId}/due-diligence/verifications/7e700000-0000-0000-0000-000000000020/link`, handler);

    expect(await screen.findByText("This verification has no open link.", {}, { timeout: 3000 })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
  });

  it("opens the form of an identity check under the tab Due diligence (adviser-portal-due-diligence-identity-checks Routes)", async () => {
    renderPortal(officer(), appRoutes, `/customers/${customerId}/due-diligence/identity-checks/new`, handler);

    expect(await screen.findByText("Record the particulars first. Evidence belongs to a record.", {}, { timeout: 3000 })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
  });
});
