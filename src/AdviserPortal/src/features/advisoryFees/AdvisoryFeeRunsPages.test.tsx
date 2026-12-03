import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { AdvisoryFeeRun } from "@/features/advisoryFees/advisoryFeesApi";
import { AdvisoryFeeRunPage } from "@/features/advisoryFees/AdvisoryFeeRunPage";
import { AdvisoryFeeRunsPage } from "@/features/advisoryFees/AdvisoryFeeRunsPage";
import { FeesAdvisoryPage } from "@/features/advisoryFees/FeesAdvisoryPage";
import { adviser, feeUser, json, problem, renderFees, requestsTo, stubBrowser, type Handler } from "@/test/fees";
import { numericColumns, numericOnly } from "@/test/numeric";

const routes = [
  { path: "/fees/advisory", element: <FeesAdvisoryPage /> },
  { path: "/fees/advisory-runs", element: <AdvisoryFeeRunsPage /> },
  { path: "/fees/advisory-runs/:id", element: <AdvisoryFeeRunPage /> },
  { path: "/accounts/:id", element: <p>account page</p> },
];

const runsNote =
  "The daily run works out each day two days later, when the value of that day is stored. The run of the 2nd bills the month before. Every run collects what is unpaid from cash that is not reserved.";
const forbidden = "Only a firm administrator can see advisory fee runs.";

function run(overrides: Partial<AdvisoryFeeRun> = {}): AdvisoryFeeRun {
  return {
    id: "r0000000-0000-0000-0000-000000000001",
    throughDate: "2027-04-30",
    billingDate: "2027-04-30",
    trigger: "Scheduled",
    ranBy: null,
    accountId: null,
    startedAt: "2027-05-02T13:30:00Z",
    completedAt: "2027-05-02T13:30:04Z",
    accountsProcessed: 6,
    accountsFailed: 0,
    daysAccrued: 6,
    daysIncomplete: 0,
    chargesCreated: 3,
    collectionsPosted: 2,
    totals: [
      { currency: "NZD", daysAccrued: 6, amount: 119.17808220, chargedAmount: 842.46, collectedAmount: 500 },
    ],
    ...overrides,
  };
}

const daily = run();
const failed = run({
  id: "r0000000-0000-0000-0000-000000000002",
  throughDate: "2027-04-29",
  trigger: "Manual",
  ranBy: { id: "p1", name: "Ola Platform" },
  accountsFailed: 1,
  daysIncomplete: 2,
});
const closure = run({
  id: "r0000000-0000-0000-0000-000000000003",
  throughDate: "2027-05-18",
  billingDate: "2027-05-18",
  trigger: "AccountClosure",
  ranBy: { id: "p2", name: "Tina Admin" },
  accountId: "acc-g",
  accountsProcessed: 1,
  chargesCreated: 1,
  collectionsPosted: 1,
  completedAt: null,
  totals: [{ currency: "NZD", daysAccrued: 1, amount: 5.47945205, chargedAmount: 98.55, collectedAmount: 98.55 }],
});

function serve(): Handler {
  return (request) => {
    const url = new URL(request.url);
    if (url.pathname === "/api/fees/advisory-schedules") {
      return json({ items: [], page: 1, pageSize: 100, totalCount: 0 });
    }
    if (url.pathname === "/api/fees/advisory-runs") {
      const trigger = url.searchParams.get("trigger");
      const items = trigger === "AccountClosure" ? [closure] : trigger === null ? [closure, daily, failed] : [daily, failed];
      return json({ items, page: 1, pageSize: 20, totalCount: items.length });
    }
    const one = [daily, failed, closure].find((item) => url.pathname === `/api/fees/advisory-runs/${item.id}`);
    return one ? json(one) : undefined;
  };
}

const forbid: Handler = (request) =>
  new URL(request.url).pathname.startsWith("/api/fees/advisory-runs") ? problem(403, { title: "Forbidden" }) : undefined;

function runRequests(requests: Request[]) {
  return requestsTo(requests, "GET", "/fees/advisory-runs").map((request) => new URL(request.url).searchParams);
}

describe("advisory fee runs (adviser-portal-advisory-fees FA15–FA17)", () => {
  beforeEach(() => {
    stubBrowser("/fees/advisory-runs");
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("gives a TenantAdmin Advisory fee runs as the third tab of Fees, and no button for it on the Advisory fees tab (FA15, PS27)", async () => {
    renderFees(feeUser(), routes, "/fees/advisory", serve());
    const tabs = await screen.findByRole("navigation", { name: "Fee kinds" });
    expect(within(tabs).getAllByRole("link").map((link) => link.textContent)).toEqual([
      "Trade fees",
      "Advisory fees",
      "Advisory fee runs",
    ]);
    expect(within(tabs).getByRole("link", { name: "Advisory fee runs" })).toHaveAttribute("href", "/fees/advisory-runs");
    expect(screen.getAllByRole("link", { name: "Advisory fee runs" })).toHaveLength(1);
  });

  it("shows the runs under the title Fees and the tab row, with Advisory fee runs current (PS27)", async () => {
    renderFees(feeUser(), routes, "/fees/advisory-runs", serve());
    await screen.findByRole("table", { name: "Advisory fee runs" });
    expect(screen.getByRole("heading", { level: 1, name: "Fees" })).toBeInTheDocument();
    const tabs = screen.getByRole("navigation", { name: "Fee kinds" });
    const current = within(tabs)
      .getAllByRole("link")
      .filter((link) => link.getAttribute("aria-current") === "page");
    expect(current.map((link) => link.textContent)).toEqual(["Advisory fee runs"]);
  });

  it("does not give an Adviser the tab (FA17, PS6)", async () => {
    renderFees(adviser(), routes, "/fees/advisory", serve());
    await screen.findByText("No advisory fee schedules yet. No account is charged until a schedule starts.");
    const tabs = screen.getByRole("navigation", { name: "Fee kinds" });
    expect(within(tabs).getAllByRole("link").map((link) => link.textContent)).toEqual(["Trade fees", "Advisory fees"]);
    expect(screen.queryByRole("link", { name: "Advisory fee runs" })).not.toBeInTheDocument();
  });

  it("lists the daily runs first with the columns and the note, and no start button (FA15, FA16)", async () => {
    const { requests } = renderFees(feeUser(), routes, "/fees/advisory-runs", serve());

    const table = await screen.findByRole("table", { name: "Advisory fee runs" });
    await within(table).findByRole("link", { name: "2027-04-30" });
    expect(within(table).getAllByRole("columnheader").map((cell) => cell.textContent)).toEqual([
      "Through",
      "Trigger",
      "Accounts",
      "Failed",
      "Days accrued",
      "Charged",
      "Collected",
    ]);
    expect(runRequests(requests)[0].get("trigger")).toBe("Scheduled,Manual");
    expect(runRequests(requests)[0].get("pageSize")).toBe("20");
    const first = within(within(table).getByRole("link", { name: "2027-04-30" }).closest("tr") as HTMLElement);
    expect(within(table).getByRole("link", { name: "2027-04-30" })).toHaveAttribute("href", `/fees/advisory-runs/${daily.id}`);
    expect(first.getByText("Daily run")).toBeInTheDocument();
    expect(first.getByText("842.46 NZD")).toBeInTheDocument();
    expect(first.getByText("500.00 NZD")).toBeInTheDocument();
    const second = within(within(table).getByRole("link", { name: "2027-04-29" }).closest("tr") as HTMLElement);
    expect(second.getByText("Run by the platform team")).toBeInTheDocument();
    expect(second.getByText("1")).toHaveClass("text-destructive");
    expect(second.getByText("2 incomplete")).toBeInTheDocument();
    expect(screen.getByText(runsNote)).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /^(start|run)/i })).not.toBeInTheDocument();
  });

  it("has numeric cells in the counts and the totals of the runs (adviser-portal-page-pass PP4)", async () => {
    renderFees(feeUser(), routes, "/fees/advisory-runs", serve());

    const table = await screen.findByRole("table", { name: "Advisory fee runs" });
    await waitFor(() => expect(within(table).getAllByRole("row").length).toBeGreaterThan(1));
    expect(numericColumns(table)).toEqual(numericOnly(["Accounts", "Failed", "Days accrued", "Charged", "Collected"]));
  });

  it("has numeric cells in the totals per currency of a run (adviser-portal-page-pass PP4)", async () => {
    renderFees(feeUser(), routes, `/fees/advisory-runs/${closure.id}`, serve());

    const table = await screen.findByRole("table", { name: "Totals per currency" });
    expect(numericColumns(table)).toEqual(numericOnly(["Days accrued", "Accrued", "Charged", "Collected"]));
  });

  it("sends the trigger of the filter option, and links a closure run to its account (FA15)", async () => {
    const { requests } = renderFees(feeUser(), routes, "/fees/advisory-runs", serve());
    await screen.findByRole("table", { name: "Advisory fee runs" });

    fireEvent.click(screen.getByRole("button", { name: "Account closures" }));
    await waitFor(() => expect(runRequests(requests).at(-1)?.get("trigger")).toBe("AccountClosure"));
    const table = screen.getByRole("table", { name: "Advisory fee runs" });
    const row = within(await within(table).findByRole("link", { name: "2027-05-18" }).then((link) => link.closest("tr") as HTMLElement));
    expect(row.getByText("Account closure")).toBeInTheDocument();
    expect(row.getByRole("link", { name: "View the account" })).toHaveAttribute("href", "/accounts/acc-g");

    fireEvent.click(screen.getByRole("button", { name: "All" }));
    await waitFor(() => expect(runRequests(requests).at(-1)?.has("trigger")).toBe(false));
  });

  it("shows one run with who ran it, Billed up to and the totals per currency (FA16)", async () => {
    renderFees(feeUser(), routes, `/fees/advisory-runs/${closure.id}`, serve());

    expect(await screen.findByText("Not finished")).toBeInTheDocument();
    expect(screen.getByText("Tina Admin")).toBeInTheDocument();
    expect(screen.getByText("Billed up to")).toBeInTheDocument();
    expect(screen.getAllByText("2027-05-18").length).toBeGreaterThan(0);
    expect(screen.getByText(runsNote)).toBeInTheDocument();
    const totals = within(screen.getByRole("table", { name: "Totals per currency" }));
    const nzd = within(totals.getByText("NZD").closest("tr") as HTMLElement);
    expect(nzd.getByText("5.47945205 NZD")).toBeInTheDocument();
    expect(nzd.getAllByText("98.55 NZD")).toHaveLength(2);
    expect(screen.queryByRole("button", { name: /^(start|run)/i })).not.toBeInTheDocument();
  });

  it("says The platform for a daily run (FA16)", async () => {
    renderFees(feeUser(), routes, `/fees/advisory-runs/${daily.id}`, serve());

    expect(await screen.findByText("The platform")).toBeInTheDocument();
  });

  it.each(["/fees/advisory-runs", "/fees/advisory-runs/r0000000-0000-0000-0000-000000000001"])(
    "shows the sentence of a 403 on %s (FA17)",
    async (path) => {
      renderFees(adviser(), routes, path, forbid);

      expect(await screen.findByText(forbidden)).toBeInTheDocument();
    },
  );

  it("shows Not found for an unknown or other-tenant run (FA14)", async () => {
    renderFees(feeUser(), routes, "/fees/advisory-runs/r0000000-0000-0000-0000-000000000099", serve());

    expect(await screen.findByText("Not found")).toBeInTheDocument();
  });
});
