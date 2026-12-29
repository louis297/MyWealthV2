import { configureStore } from "@reduxjs/toolkit";
import { act, cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { Provider } from "react-redux";
import { createMemoryRouter, RouterProvider } from "react-router";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { ReportBatchPage, ReportsBatchesTab } from "@/features/reports/ReportBatches";
import { ReportsHistoryTab, ReportsPage, ReportsRunTab, ReportsSchedulesTab } from "@/features/reports/ReportsPage";
import { sessionSlice, setCurrentUser, type CurrentUser } from "@/features/session/sessionSlice";
import { api } from "@/shared/api/api";
import { chooseOption, openSelect, pickOption } from "@/test/chooseOption";
import { formActions, notStandard } from "@/test/fieldWidths";
import { F, fund, fundName } from "@/test/managedFunds";
import { errorSummary } from "@/test/pricingErrors";
import { newSchedule, reportRows, runReport } from "@/test/reports";

const customerTransactions = {
  id: "8c4e1a20-7b3d-4f6a-9e15-2d0c6b8a4f11",
  code: "customer-transactions",
  name: "Customer Transactions",
  function: "Lists cash and security activity for one customer.",
  scope: "Customer",
  allowedTriggers: ["manual", "scheduled"],
};

const adviserBalances = {
  id: "5a9d3c70-2e84-4b1f-8c36-7f1e0a9d5b22",
  code: "adviser-balances",
  name: "Adviser Balances",
  function: "Cash and holdings for an adviser's book.",
  scope: "Book",
  allowedTriggers: ["manual", "scheduled"],
};

function json(body: unknown, status = 200) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { "Content-Type": "application/json" },
  });
}

function user(overrides: Partial<CurrentUser> = {}): CurrentUser {
  return {
    id: "11111111-1111-1111-1111-111111111111",
    name: "Pat Admin",
    email: "pat@north.example",
    role: "tenantAdmin",
    status: "active",
    tenantId: "22222222-2222-2222-2222-222222222222",
    tenantCode: "north-advisory",
    adviserId: null,
    rowVersion: "AAAA",
    ...overrides,
  };
}

function generateForm() {
  return screen.getByRole("button", { name: "Generate now" }).closest("form") as HTMLElement;
}

/** Follows the page tab of that name (adviser-portal-page-structure PS19). */
function openTab(name: "Reports" | "Schedules" | "History" | "Batches") {
  const tabs = screen.getByRole("navigation", { name: "Reports pages" });
  fireEvent.click(within(tabs).getByRole("link", { name }));
}

function renderReports(
  me: CurrentUser,
  fetchImpl: (url: string, method: string) => Response | Promise<Response>,
  path = "/reports",
) {
  const store = configureStore({
    reducer: {
      session: sessionSlice.reducer,
      [api.reducerPath]: api.reducer,
    },
    middleware: (getDefault) => getDefault().concat(api.middleware),
  });
  store.dispatch(setCurrentUser(me));

  const fetchMock = vi.mocked(fetch);
  fetchMock.mockImplementation(async (input, init) => {
    const url = typeof input === "string" ? input : input instanceof Request ? input.url : String(input);
    const method = init?.method ?? (input instanceof Request ? input.method : "GET");
    return fetchImpl(url, method);
  });

  const router = createMemoryRouter(
    [
      {
        path: "/reports",
        element: <ReportsPage />,
        children: [
          { index: true, element: <ReportsRunTab /> },
          { path: "schedules", element: <ReportsSchedulesTab /> },
          { path: "history", element: <ReportsHistoryTab /> },
          { path: "batches", element: <ReportsBatchesTab /> },
        ],
      },
      { path: "/reports/batches/:id", element: <ReportBatchPage /> },
      { path: "/customers/:id/reports", element: <p>customer reports</p> },
    ],
    { initialEntries: [path] },
  );

  render(
    <Provider store={store}>
      <RouterProvider router={router} />
    </Provider>,
  );

  return { fetchMock, router };
}

describe("ReportsPage", () => {
  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
  });

  it("lists book-scoped reports, and of the customer scope only the reports that take a batch (D121)", async () => {
    const { fetchMock } = renderReports(user(), (url, method) => {
      if (url.includes("/api/reports") && method === "GET") {
        const scope = new URL(url).searchParams.get("scope");
        return json(scope === "Book" ? [adviserBalances] : [customerTransactions]);
      }
      return new Response("", { status: 404 });
    });

    expect(await screen.findByRole("heading", { name: "Reports" })).toBeInTheDocument();
    expect(screen.getByText("These run for an adviser's book.")).toBeInTheDocument();
    expect(await reportRows()).toEqual([["Adviser Balances", adviserBalances.function, "Run"]]);
    expect(screen.queryByLabelText("Include closed accounts")).not.toBeInTheDocument();
    await runReport("Adviser Balances");
    expect(within(generateForm()).getByLabelText("Include closed accounts")).toBeInTheDocument();
    expect(within(generateForm()).queryByLabelText("From")).not.toBeInTheDocument();

    const request = fetchMock.mock.calls
      .map(([input]) => input)
      .find((input): input is Request => {
        if (!(input instanceof Request)) {
          return false;
        }
        return new URL(input.url).pathname === "/api/reports";
      });
    expect(request).toBeDefined();
    const url = new URL(request!.url);
    expect(url.pathname).toBe("/api/reports");
    expect(url.searchParams.get("scope")).toBe("Book");
    expect(request!.headers.get("Authorization")).toBeNull();
    expect(request!.credentials).toBe("include");
    // D121: a TenantAdmin reads the customer scope for the reports that take a batch; Customer Transactions takes none.
    const scopes = fetchMock.mock.calls.map(([input]) => {
      const raw = input instanceof Request ? input.url : String(input);
      return new URL(raw, "http://localhost:3000").searchParams.get("scope");
    });
    expect(scopes).toContain("Customer");
    expect(screen.queryByText(customerTransactions.function)).not.toBeInTheDocument();
  });

  it("shows an empty book report list", async () => {
    renderReports(user({ role: "adviser", name: "Sam Reed", adviserId: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa" }), (url) => {
      if (url.includes("/api/reports")) {
        return json([]);
      }
      return new Response("", { status: 404 });
    });

    expect(await screen.findByText("No reports available.")).toBeInTheDocument();
    expect(screen.queryByText("No reports available for this customer.")).not.toBeInTheDocument();
  });

  it("shows a loading line while the book report list is in flight", async () => {
    let release: () => void = () => {};
    const pending = new Promise<void>((resolve) => {
      release = resolve;
    });
    renderReports(user(), async (url) => {
      if (new URL(url).pathname === "/api/reports") {
        await pending;
        return json([]);
      }
      if (url.includes("/reports/executions")) {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.includes("/reports/schedules")) {
        return json([]);
      }
      return new Response("", { status: 404 });
    });

    expect(await screen.findByText("Loading reports…")).toBeInTheDocument();
    release();
    expect(await screen.findByText("No reports available.")).toBeInTheDocument();
  });

  it("retries a failed book report list", async () => {
    let reportGets = 0;
    renderReports(user(), (url) => {
      if (new URL(url).pathname === "/api/reports") {
        reportGets += 1;
        if (reportGets === 1) {
          return new Response("", { status: 500 });
        }
        return json([adviserBalances]);
      }
      if (url.includes("/reports/executions")) {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.includes("/reports/schedules")) {
        return json([]);
      }
      return new Response("", { status: 404 });
    });

    expect(await screen.findByText("Reports could not be loaded.")).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Retry" }));
    expect(await reportRows()).toEqual([["Adviser Balances", adviserBalances.function, "Run"]]);
    expect(reportGets).toBeGreaterThan(1);
  });

  it("disables generate when the selected report has no parameter form", async () => {
    const futureReport = {
      id: "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
      code: "future-report",
      name: "Future Report",
      function: "Not in this version.",
      scope: "Book",
      allowedTriggers: ["manual"],
    };
    renderReports(user(), (url, method) => {
      if (url.includes("/api/reports") && method === "GET") {
        return json([futureReport]);
      }
      return new Response("", { status: 404 });
    });

    await runReport("Future Report");
    expect(screen.getByText("parameters not available in this version")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Generate now" })).toBeDisabled();
  });

  it("queues adviser balances without an adviser id", async () => {
    const { fetchMock } = renderReports(
      user({
        role: "adviser",
        name: "Sam Reed",
        adviserId: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa",
      }),
      (url, method) => {
        if (url.includes("/api/reports") && method === "GET") {
          return json([adviserBalances]);
        }
        if (url.includes("/reports/request") && method === "POST") {
          return json({ id: "eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee" }, 202);
        }
        return new Response("", { status: 404 });
      },
    );

    expect(await screen.findByRole("table", { name: "Reports" })).toBeInTheDocument();
    expect(screen.queryByLabelText("Adviser")).not.toBeInTheDocument();
    expect(screen.queryByLabelText("Include closed accounts")).not.toBeInTheDocument();
    await runReport("Adviser Balances");
    expect(screen.queryByLabelText("Adviser")).not.toBeInTheDocument();
    expect(within(generateForm()).getByLabelText("Include closed accounts")).not.toBeChecked();
    fireEvent.click(screen.getByRole("button", { name: "Generate now" }));

    expect(await screen.findByRole("region", { name: "Run queued" })).toBeInTheDocument();
    const request = fetchMock.mock.calls
      .map(([input]) => input)
      .find((input): input is Request => input instanceof Request && input.url.includes("/reports/request"));
    expect(request).toBeDefined();
    expect(request!.method).toBe("POST");
    expect(request!.headers.get("Authorization")).toBeNull();
    expect(request!.headers.get("X-MyWealth-Request")).toBe("1");
    expect(request!.credentials).toBe("include");
    const body = JSON.parse(await request!.clone().text()) as {
      reportId: string;
      parameters: Record<string, unknown>;
    };
    expect(body).toEqual({
      reportId: adviserBalances.id,
      parameters: { includeClosedAccounts: false },
    });
    expect(body).not.toHaveProperty("tenantId");
    expect(body.parameters).not.toHaveProperty("adviserId");
    expect(body.parameters).not.toHaveProperty("asOf");
    const urls = fetchMock.mock.calls.map(([input]) =>
      input instanceof Request ? input.url : String(input),
    );
    expect(urls.some((url) => url.includes("/users/advisers"))).toBe(false);
  });

  it("requires a tenant admin to pick an adviser before queueing balances", async () => {
    const samId = "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa";
    const { fetchMock } = renderReports(user(), (url, method) => {
      if (url.includes("/api/reports") && method === "GET") {
        return json([adviserBalances]);
      }
      if (url.includes("/users/advisers") && method === "GET") {
        return json({
          items: [
            {
              id: samId,
              tenantId: "22222222-2222-2222-2222-222222222222",
              name: "Sam Reed",
              email: "sam@north.example",
              status: "active",
              rowVersion: "AAAA",
              created: "2026-09-14T00:00:00+00:00",
            },
          ],
          page: 1,
          pageSize: 100,
          totalCount: 1,
        });
      }
      if (url.includes("/reports/request") && method === "POST") {
        return json({ id: "eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee" }, 202);
      }
      return new Response("", { status: 404 });
    });

    await runReport("Adviser Balances");
    expect(within(generateForm()).getByLabelText("Adviser")).toBeInTheDocument();
    expect(within(generateForm()).getByRole("button", { name: "Generate now" })).toBeDisabled();
    await chooseOption("Adviser", "Sam Reed", within(generateForm()));
    fireEvent.click(screen.getByRole("button", { name: "Generate now" }));

    expect(await screen.findByRole("region", { name: "Run queued" })).toBeInTheDocument();
    const request = fetchMock.mock.calls
      .map(([input]) => input)
      .find((input): input is Request => input instanceof Request && input.url.includes("/reports/request"));
    const body = JSON.parse(await request!.clone().text()) as {
      parameters: Record<string, unknown>;
    };
    expect(body).toEqual({
      reportId: adviserBalances.id,
      parameters: {
        adviserId: samId,
        includeClosedAccounts: false,
      },
    });
    expect(body.parameters).not.toHaveProperty("asOf");
    expect(body).not.toHaveProperty("tenantId");

    const advisersCall = fetchMock.mock.calls
      .map(([input]) => input)
      .find((input): input is Request => input instanceof Request && input.url.includes("/users/advisers"));
    expect(advisersCall).toBeDefined();
    const advisersUrl = new URL(advisersCall!.url);
    expect(advisersUrl.pathname).toBe("/api/users/advisers");
    expect(advisersUrl.searchParams.get("enabledOnly")).toBe("true");
    expect(advisersUrl.searchParams.get("pageSize")).toBe("100");
    expect(advisersUrl.searchParams.has("tenantId")).toBe(false);
  });

  it("shows a balances parameter error and does not queue the report", async () => {
    renderReports(user({ role: "adviser", name: "Sam Reed" }), (url, method) => {
      if (method === "GET" && new URL(url).pathname === "/api/reports") {
        return json([adviserBalances]);
      }
      if (url.includes("/reports/schedules") && method === "GET") {
        return json([]);
      }
      if (url.includes("/reports/executions") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.includes("/reports/request") && method === "POST") {
        return json({ errors: { Adviser: ["Adviser is required."] } }, 400);
      }
      return new Response("", { status: 404 });
    });

    await runReport("Adviser Balances");
    fireEvent.click(within(generateForm()).getByRole("button", { name: "Generate now" }));
    expect(await screen.findByText("Adviser is required.")).toBeInTheDocument();
    expect(screen.queryByRole("region", { name: "Run queued" })).not.toBeInTheDocument();
  });

  it("shows that a missing balances report is not available", async () => {
    renderReports(user({ role: "adviser", name: "Sam Reed" }), (url, method) => {
      if (method === "GET" && new URL(url).pathname === "/api/reports") {
        return json([adviserBalances]);
      }
      if (url.includes("/reports/schedules") && method === "GET") {
        return json([]);
      }
      if (url.includes("/reports/executions") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (url.includes("/reports/request") && method === "POST") {
        return new Response("", { status: 404 });
      }
      return new Response("", { status: 404 });
    });

    await runReport("Adviser Balances");
    fireEvent.click(within(generateForm()).getByRole("button", { name: "Generate now" }));
    expect(await screen.findByText("Report is not available.")).toBeInTheDocument();
    expect(screen.queryByRole("region", { name: "Run queued" })).not.toBeInTheDocument();
  });

  it("creates an adviser balances schedule without an adviser id", async () => {
    const { fetchMock } = renderReports(
      user({
        role: "adviser",
        name: "Sam Reed",
        adviserId: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa",
      }),
      (url, method) => {
        if (url.includes("/api/reports") && method === "GET" && !url.includes("/schedules")) {
          return json([adviserBalances]);
        }
        if (url.includes("/reports/schedules") && method === "GET") {
          return json([]);
        }
        if (url.includes("/reports/schedules") && method === "POST") {
          return json({ id: "ssssssss-ssss-ssss-ssss-ssssssssssss" }, 201);
        }
        return new Response("", { status: 404 });
      },
    );

    openTab("Schedules");
    await newSchedule();
    expect(await screen.findByRole("heading", { name: "Schedules" })).toBeInTheDocument();
    expect(screen.queryByLabelText("Adviser")).not.toBeInTheDocument();
    expect(document.querySelector('input[name="cron"]')).toBeNull();
    fireEvent.change(screen.getByLabelText("Time"), { target: { value: "09:00" } });
    fireEvent.click(screen.getByRole("button", { name: "Create schedule" }));

    expect(await screen.findByText("Schedule saved")).toBeInTheDocument();
    const request = fetchMock.mock.calls
      .map(([input]) => input)
      .find((input): input is Request => input instanceof Request && input.method === "POST");
    const body = JSON.parse(await request!.clone().text()) as { parameters: Record<string, unknown> };
    expect(body).toEqual({
      reportId: adviserBalances.id,
      parameters: { includeClosedAccounts: false },
      cron: "0 9 * * *",
      isActive: true,
    });
    expect(body.parameters).not.toHaveProperty("adviserId");
    expect(body.parameters).not.toHaveProperty("asOf");
    expect(body).not.toHaveProperty("tenantId");
  });

  it("requires a tenant admin to pick an adviser before creating a balances schedule", async () => {
    const samId = "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa";
    const { fetchMock } = renderReports(user(), (url, method) => {
      if (url.includes("/api/reports") && method === "GET" && !url.includes("/schedules")) {
        return json([adviserBalances]);
      }
      if (url.includes("/users/advisers") && method === "GET") {
        return json({
          items: [
            {
              id: samId,
              tenantId: "22222222-2222-2222-2222-222222222222",
              name: "Sam Reed",
              email: "sam@north.example",
              status: "active",
              rowVersion: "AAAA",
              created: "2026-09-14T00:00:00+00:00",
            },
          ],
          page: 1,
          pageSize: 100,
          totalCount: 1,
        });
      }
      if (url.includes("/reports/schedules") && method === "GET") {
        return json([]);
      }
      if (url.includes("/reports/schedules") && method === "POST") {
        return json({ id: "ssssssss-ssss-ssss-ssss-ssssssssssss" }, 201);
      }
      return new Response("", { status: 404 });
    });

    openTab("Schedules");
    await newSchedule();
    const schedule = (await screen.findByText("Times are sent as chosen. The server interprets the schedule in UTC.")).closest("form");
    expect(schedule).not.toBeNull();
    expect(within(schedule as HTMLElement).getByRole("button", { name: "Create schedule" })).toBeDisabled();
    await chooseOption("Adviser", "Sam Reed", within(schedule as HTMLElement));
    fireEvent.change(screen.getByLabelText("Time"), { target: { value: "09:00" } });
    fireEvent.click(screen.getByRole("button", { name: "Create schedule" }));

    expect(await screen.findByText("Schedule saved")).toBeInTheDocument();
    const request = fetchMock.mock.calls
      .map(([input]) => input)
      .find((input): input is Request => input instanceof Request && input.method === "POST" && input.url.includes("/schedules"));
    expect(JSON.parse(await request!.clone().text())).toEqual({
      reportId: adviserBalances.id,
      parameters: { adviserId: samId, includeClosedAccounts: false },
      cron: "0 9 * * *",
      isActive: true,
    });
  });

  it("hides schedule create and edit when the report is manual only", async () => {
    const manualOnly = { ...adviserBalances, allowedTriggers: ["manual"] };
    renderReports(user({ role: "adviser", name: "Sam Reed" }), (url, method) => {
      if (url.includes("/reports/schedules") && method === "GET") {
        return json([
          {
            id: "ssssssss-ssss-ssss-ssss-ssssssssssss",
            reportId: manualOnly.id,
            reportName: manualOnly.name,
            parameters: { includeClosedAccounts: false },
            cron: "0 9 * * *",
            isActive: true,
            rowVersion: "AAAA",
          },
        ]);
      }
      if (url.includes("/api/reports") && method === "GET" && !url.includes("/executions")) {
        return json([manualOnly]);
      }
      return new Response("", { status: 404 });
    });

    openTab("Schedules");
    expect(await screen.findByRole("heading", { name: "Schedules" })).toBeInTheDocument();
    expect(await screen.findByText("every day at 09:00")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "New schedule" })).not.toBeInTheDocument();
    await chooseOption("Report", "Adviser Balances");
    expect(screen.getAllByText("Adviser Balances").length).toBeGreaterThan(0);
    expect(screen.queryByRole("button", { name: "Create schedule" })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Edit" })).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Disable schedule" })).toBeInTheDocument();
  });

  it("reloads history after generate now queues a run", async () => {
    const executionId = "eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee";
    let listGets = 0;
    renderReports(user({ role: "adviser", name: "Sam Reed" }), (url, method) => {
      if (method === "GET" && new URL(url).pathname === "/api/reports") {
        return json([adviserBalances]);
      }
      if (url.includes("/reports/schedules") && method === "GET") {
        return json([]);
      }
      if (url.includes("/reports/executions") && method === "GET" && !url.endsWith(executionId)) {
        listGets += 1;
        if (listGets === 1) {
          return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
        }
        return json({
          items: [
            {
              id: executionId,
              reportId: adviserBalances.id,
              reportName: adviserBalances.name,
              status: "Queued",
              triggerKind: "Manual",
              created: "2026-10-16T08:30:00+00:00",
              parameters: { includeClosedAccounts: false },
            },
          ],
          page: 1,
          pageSize: 20,
          totalCount: 1,
        });
      }
      if (url.includes("/reports/request") && method === "POST") {
        return json({ id: executionId }, 202);
      }
      return new Response("", { status: 404 });
    });

    await runReport("Adviser Balances");
    openTab("History");
    expect(await screen.findByText("No runs yet.")).toBeInTheDocument();
    openTab("Reports");
    await runReport("Adviser Balances");
    fireEvent.click(within(generateForm()).getByRole("button", { name: "Generate now" }));
    expect(await screen.findByRole("region", { name: "Run queued" })).toBeInTheDocument();
    openTab("History");
    expect(await screen.findByText("Queued")).toBeInTheDocument();
    expect(listGets).toBeGreaterThan(1);
  });

  it("loads book execution history", async () => {
    const { fetchMock } = renderReports(user({ role: "adviser", name: "Sam Reed" }), (url, method) => {
      if (url.includes("/api/reports") && method === "GET" && !url.includes("/executions") && !url.includes("/schedules")) {
        return json([adviserBalances]);
      }
      if (url.includes("/reports/executions") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      return new Response("", { status: 404 });
    });

    openTab("History");
    expect(await screen.findByRole("heading", { name: "History" })).toBeInTheDocument();
    expect(await screen.findByText("No runs yet.")).toBeInTheDocument();
    const request = fetchMock.mock.calls
      .map(([input]) => input)
      .find((input): input is Request => input instanceof Request && input.url.includes("/reports/executions"));
    expect(request).toBeDefined();
    const url = new URL(request!.url);
    expect(url.pathname).toBe("/api/reports/executions");
    expect(url.searchParams.get("scope")).toBe("Book");
    expect(url.searchParams.get("page")).toBe("1");
    expect(url.searchParams.get("pageSize")).toBe("20");
    expect(url.searchParams.has("reportId")).toBe(false);
    expect(request!.headers.get("Authorization")).toBeNull();
    expect(request!.credentials).toBe("include");
  });

  it("lists every book run and adds reportId when history is filtered", async () => {
    const futureBook = {
      id: "99999999-9999-9999-9999-999999999999",
      code: "future-book",
      name: "Future Book",
      function: "Later.",
      scope: "Book",
      allowedTriggers: ["manual"],
    };
    const balancesRun = {
      id: "e1e1e1e1-e1e1-e1e1-e1e1-e1e1e1e1e1e1",
      reportId: adviserBalances.id,
      reportName: adviserBalances.name,
      status: "Succeeded",
      triggerKind: "Manual",
      created: "2026-10-16T08:30:00+00:00",
      parameters: { includeClosedAccounts: false },
    };
    const futureRun = {
      id: "e2e2e2e2-e2e2-e2e2-e2e2-e2e2e2e2e2e2",
      reportId: futureBook.id,
      reportName: futureBook.name,
      status: "Failed",
      triggerKind: "Scheduled",
      created: "2026-10-15T08:30:00+00:00",
      parameters: {},
    };
    const { fetchMock } = renderReports(user(), (url, method) => {
      if (url.includes("/reports/executions") && method === "GET") {
        const parsed = new URL(url);
        const reportId = parsed.searchParams.get("reportId");
        const items = reportId === adviserBalances.id ? [balancesRun] : [balancesRun, futureRun];
        return json({ items, page: 1, pageSize: 20, totalCount: reportId ? 1 : 21 });
      }
      if (url.includes("/api/reports") && method === "GET") {
        return json([adviserBalances, futureBook]);
      }
      return new Response("", { status: 404 });
    });

    openTab("History");
    expect(await screen.findByText("Failed")).toBeInTheDocument();
    expect(screen.getAllByText("Future Book").length).toBeGreaterThan(0);
    expect(screen.getAllByText("Adviser Balances").length).toBeGreaterThan(0);
    expect(screen.getByRole("button", { name: "Next" })).toBeInTheDocument();
    expect(screen.getAllByRole("button", { name: "Download" })).toHaveLength(1);

    await chooseOption("Report", "Adviser Balances");
    await waitFor(() => {
      expect(screen.queryByText("Failed")).not.toBeInTheDocument();
    });
    const filtered = fetchMock.mock.calls
      .map(([input]) => input)
      .filter((input): input is Request => input instanceof Request && input.url.includes("/reports/executions"))
      .map((input) => new URL(input.url));
    expect(filtered.some((url) => url.searchParams.get("reportId") === adviserBalances.id && url.searchParams.get("page") === "1")).toBe(true);
  });

  it("shows reports, schedules, and history on separate tabs", async () => {
    renderReports(user({ role: "adviser", name: "Sam Reed" }), (url, method) => {
      if (url.includes("/api/reports") && method === "GET" && !url.includes("/executions") && !url.includes("/schedules")) {
        return json([adviserBalances]);
      }
      if (url.includes("/reports/schedules") && method === "GET") {
        return json([]);
      }
      if (url.includes("/reports/executions") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      return new Response("", { status: 404 });
    });

    expect(await screen.findByRole("heading", { name: "Reports" })).toBeInTheDocument();
    const tabs = screen.getByRole("navigation", { name: "Reports pages" });
    const reportsTab = within(tabs).getByRole("link", { name: "Reports" });
    const schedulesTab = within(tabs).getByRole("link", { name: "Schedules" });
    const historyTab = within(tabs).getByRole("link", { name: "History" });
    expect(reportsTab).toHaveAttribute("aria-current", "page");
    expect(schedulesTab).not.toHaveAttribute("aria-current");
    expect(historyTab).not.toHaveAttribute("aria-current");
    expect(await screen.findByRole("table", { name: "Reports" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Schedules" })).not.toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "History" })).not.toBeInTheDocument();

    fireEvent.click(schedulesTab);
    expect(await screen.findByRole("heading", { name: "Schedules" })).toBeInTheDocument();
    expect(screen.queryByRole("table", { name: "Reports" })).not.toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "History" })).not.toBeInTheDocument();
    expect(await screen.findByText("No schedules.")).toBeInTheDocument();

    fireEvent.click(historyTab);
    expect(await screen.findByRole("heading", { name: "History" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Schedules" })).not.toBeInTheDocument();
    expect(screen.queryByRole("table", { name: "Reports" })).not.toBeInTheDocument();
    expect(await screen.findByText("No runs yet.")).toBeInTheDocument();
  });

  it("lists each report as a row with its name, what it shows and Run, and no select (PS20)", async () => {
    const futureReport = {
      id: "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
      code: "future-report",
      name: "Future Report",
      function: "Not in this version.",
      scope: "Book",
      allowedTriggers: ["manual"],
    };
    renderReports(user({ role: "adviser", name: "Sam Reed" }), (url, method) => {
      if (method === "GET" && new URL(url).pathname === "/api/reports") {
        return json([adviserBalances, futureReport]);
      }
      return new Response("", { status: 404 });
    });

    expect(await reportRows()).toEqual([
      ["Adviser Balances", adviserBalances.function, "Run"],
      ["Future Report", futureReport.function, "Run"],
    ]);
    const table = screen.getByRole("table", { name: "Reports" });
    expect(within(table).getAllByRole("columnheader").map((cell) => cell.textContent)).toEqual(["Report", "What it shows", ""]);
    expect(screen.queryByRole("combobox", { name: "Report" })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Generate now" })).not.toBeInTheDocument();
  });

  it("shows the form of the report run under the list, with the report named above it (PS20)", async () => {
    renderReports(user({ role: "adviser", name: "Sam Reed" }), (url, method) => {
      if (method === "GET" && new URL(url).pathname === "/api/reports") {
        return json([adviserBalances]);
      }
      return new Response("", { status: 404 });
    });

    await runReport("Adviser Balances");
    const form = generateForm();
    const heading = screen.getByRole("heading", { level: 2, name: "Adviser Balances" });
    const table = screen.getByRole("table", { name: "Reports" });
    expect(table.compareDocumentPosition(heading) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(heading.compareDocumentPosition(form) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(within(form).getByLabelText("Include closed accounts")).toBeInTheDocument();
  });

  it("is a page with the title Reports and the page tabs Reports, Schedules and History, each a route (PS19, PS26)", async () => {
    renderReports(user({ role: "adviser", name: "Sam Reed" }), (url, method) => {
      if (method === "GET" && new URL(url).pathname === "/api/reports") {
        return json([adviserBalances]);
      }
      return new Response("", { status: 404 });
    });

    expect(await screen.findByRole("heading", { level: 1, name: "Reports" })).toBeInTheDocument();
    const tabs = screen.getByRole("navigation", { name: "Reports pages" });
    expect(within(tabs).getAllByRole("link").map((link) => [link.textContent, link.getAttribute("href")])).toEqual([
      ["Reports", "/reports"],
      ["Schedules", "/reports/schedules"],
      ["History", "/reports/history"],
    ]);
    expect(within(tabs).getByRole("link", { name: "Reports" })).toHaveAttribute("aria-current", "page");
    expect(screen.queryByRole("tab")).not.toBeInTheDocument();
  });

  it.each([
    ["/reports/schedules", "Schedules", "No schedules."],
    ["/reports/history", "History", "No runs yet."],
  ])("opens %s on its tab, as a reload does (PS1, PS19)", async (path, tab, empty) => {
    renderReports(
      user({ role: "adviser", name: "Sam Reed" }),
      (url, method) => {
        if (url.includes("/reports/schedules") && method === "GET") {
          return json([]);
        }
        if (url.includes("/reports/executions") && method === "GET") {
          return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
        }
        if (method === "GET" && new URL(url).pathname === "/api/reports") {
          return json([adviserBalances]);
        }
        return new Response("", { status: 404 });
      },
      path,
    );

    expect(await screen.findByText(empty)).toBeInTheDocument();
    const tabs = screen.getByRole("navigation", { name: "Reports pages" });
    expect(within(tabs).getByRole("link", { name: tab })).toHaveAttribute("aria-current", "page");
    expect(within(tabs).getByRole("link", { name: "Reports" })).not.toHaveAttribute("aria-current");
  });

  it("keeps the report chosen when the user leaves the Reports tab and comes back (PS26)", async () => {
    renderReports(user({ role: "adviser", name: "Sam Reed" }), (url, method) => {
      if (url.includes("/reports/schedules") && method === "GET") {
        return json([]);
      }
      if (url.includes("/reports/executions") && method === "GET") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (method === "GET" && new URL(url).pathname === "/api/reports") {
        return json([adviserBalances]);
      }
      return new Response("", { status: 404 });
    });

    await runReport("Adviser Balances");
    expect(within(generateForm()).getByLabelText("Include closed accounts")).toBeInTheDocument();
    const tabs = screen.getByRole("navigation", { name: "Reports pages" });
    fireEvent.click(within(tabs).getByRole("link", { name: "History" }));
    expect(await screen.findByText("No runs yet.")).toBeInTheDocument();
    fireEvent.click(within(tabs).getByRole("link", { name: "Reports" }));
    expect(await screen.findByText(adviserBalances.function)).toBeInTheDocument();
    expect(within(generateForm()).getByLabelText("Include closed accounts")).toBeInTheDocument();
  });
});

describe("ReportsPage schedules as a table (adviser-portal-page-structure PS21)", () => {
  const manualReport = {
    id: "99999999-9999-9999-9999-999999999999",
    code: "future-book",
    name: "Future Book",
    function: "Later.",
    scope: "Book",
    allowedTriggers: ["manual"],
  };
  const daily = {
    id: "51515151-5151-5151-5151-515151515151",
    reportId: adviserBalances.id,
    reportName: adviserBalances.name,
    parameters: { includeClosedAccounts: false },
    cron: "0 9 * * *",
    isActive: true,
    rowVersion: "AAAA",
  };
  const monthly = {
    id: "52525252-5252-5252-5252-525252525252",
    reportId: adviserBalances.id,
    reportName: adviserBalances.name,
    parameters: { includeClosedAccounts: true },
    cron: "30 6 1 * *",
    isActive: false,
    rowVersion: "AAAB",
  };
  const manualSchedule = {
    id: "53535353-5353-5353-5353-535353535353",
    reportId: manualReport.id,
    reportName: manualReport.name,
    parameters: { from: "2026-01-01", to: "2026-03-31" },
    cron: "0 9 * * 1",
    isActive: true,
    rowVersion: "AAAC",
  };
  const adviser = user({ role: "adviser", name: "Sam Reed", adviserId: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa" });

  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  function serve(catalog: unknown[], schedules: unknown[]) {
    return (url: string, method: string) => {
      const path = new URL(url).pathname;
      if (method === "GET" && path === "/api/reports/schedules") {
        return json(schedules);
      }
      if (method === "POST" && path === "/api/reports/schedules") {
        return json({ id: "ssssssss-ssss-ssss-ssss-ssssssssssss" }, 201);
      }
      if (method === "GET" && path === "/api/reports") {
        return json(catalog);
      }
      return new Response("", { status: 404 });
    };
  }

  function rowsOf(table: HTMLElement) {
    return within(table)
      .getAllByRole("row")
      .slice(1)
      .map((row) => within(row).getAllByRole("cell").map((cell) => cell.textContent));
  }

  it("lists the schedules as a table: Report, Frequency, Parameters, Status, and Edit and Disable schedule", async () => {
    renderReports(adviser, serve([adviserBalances, manualReport], [daily, monthly, manualSchedule]), "/reports/schedules");

    const table = await screen.findByRole("table", { name: "Schedules" });
    expect(within(table).getAllByRole("columnheader").map((cell) => cell.textContent)).toEqual([
      "Report",
      "Frequency",
      "Parameters",
      "Status",
      "",
    ]);
    expect(rowsOf(table)).toEqual([
      ["Adviser Balances", "every day at 09:00", "", "Active", "EditDisable schedule"],
      ["Adviser Balances", "1st of the month at 06:30", "", "Inactive", ""],
      ["Future Book", "every Monday at 09:00", "2026-01-01 to 2026-03-31", "Active", "Disable schedule"],
    ]);
    expect(within(table).getAllByText("Active")[0]).toHaveAttribute("data-tone", "done");
    expect(within(table).getByText("Inactive")).toHaveAttribute("data-tone", "neutral");
  });

  it("filters the table by Report and opens no form", async () => {
    renderReports(adviser, serve([adviserBalances, manualReport], [daily, manualSchedule]), "/reports/schedules");

    const table = await screen.findByRole("table", { name: "Schedules" });
    await chooseOption("Report", "Future Book");
    await waitFor(() => expect(rowsOf(table).map((row) => row[0])).toEqual(["Future Book"]));
    expect(screen.queryByRole("button", { name: "Create schedule" })).not.toBeInTheDocument();
    await chooseOption("Report", "Adviser Balances");
    await waitFor(() => expect(rowsOf(table).map((row) => row[0])).toEqual(["Adviser Balances"]));
    expect(screen.queryByRole("button", { name: "Create schedule" })).not.toBeInTheDocument();
  });

  it("opens the form with New schedule, the report chosen there from those that can be scheduled", async () => {
    const { fetchMock } = renderReports(adviser, serve([adviserBalances, manualReport], []), "/reports/schedules");

    expect(await screen.findByText("No schedules.")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Create schedule" })).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "New schedule" }));
    const form = (await screen.findByRole("button", { name: "Create schedule" })).closest("form") as HTMLElement;
    fireEvent.click(within(form).getByLabelText("Report"));
    expect((await screen.findAllByRole("option")).map((option) => option.textContent)).toEqual([
      "Select a report",
      "Adviser Balances",
    ]);
    await pickOption("Adviser Balances");
    fireEvent.change(within(form).getByLabelText("Time"), { target: { value: "09:00" } });
    fireEvent.click(within(form).getByRole("button", { name: "Create schedule" }));

    expect(await screen.findByText("Schedule saved")).toBeInTheDocument();
    const request = fetchMock.mock.calls
      .map(([input]) => input)
      .find((input): input is Request => input instanceof Request && input.method === "POST");
    expect(JSON.parse(await request!.clone().text())).toEqual({
      reportId: adviserBalances.id,
      parameters: { includeClosedAccounts: false },
      cron: "0 9 * * *",
      isActive: true,
    });
  });

  it("shows no New schedule when no report can be scheduled", async () => {
    renderReports(adviser, serve([manualReport], [manualSchedule]), "/reports/schedules");

    expect(await screen.findByRole("table", { name: "Schedules" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "New schedule" })).not.toBeInTheDocument();
  });

  it("opens the same form for a row with Edit, with its frequency and time", async () => {
    renderReports(adviser, serve([adviserBalances], [{ ...daily, cron: "15 7 * * 1" }]), "/reports/schedules");

    const table = await screen.findByRole("table", { name: "Schedules" });
    fireEvent.click(within(table).getByRole("button", { name: "Edit" }));
    const form = (await screen.findByRole("button", { name: "Save schedule" })).closest("form") as HTMLElement;
    expect(within(form).getByText("Adviser Balances")).toBeInTheDocument();
    expect(within(form).getByLabelText("Time")).toHaveValue("07:15");
    expect(within(form).getByRole("combobox", { name: "Frequency" })).toHaveTextContent("Weekly");
  });
});

describe("ReportsPage history as a table (adviser-portal-page-structure PS22)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  const succeeded = {
    id: "e1e1e1e1-e1e1-e1e1-e1e1-e1e1e1e1e1e1",
    reportId: adviserBalances.id,
    reportName: adviserBalances.name,
    status: "Succeeded",
    triggerKind: "Scheduled",
    created: "2026-10-16T08:30:00+00:00",
    asOf: "2026-10-16T08:30:00+00:00",
    parameters: { includeClosedAccounts: false, date: "2026-10-14" },
  };
  const failed = {
    id: "e2e2e2e2-e2e2-e2e2-e2e2-e2e2e2e2e2e2",
    reportId: adviserBalances.id,
    reportName: adviserBalances.name,
    status: "Failed",
    triggerKind: "Manual",
    created: "2026-10-15T08:30:00+00:00",
    parameters: { includeClosedAccounts: false },
  };

  function serve(url: string, method: string) {
    if (url.includes("/reports/executions") && method === "GET") {
      return json({ items: [succeeded, failed], page: 1, pageSize: 20, totalCount: 2 });
    }
    if (method === "GET" && new URL(url).pathname === "/api/reports") {
      return json([adviserBalances]);
    }
    return new Response("", { status: 404 });
  }

  it("lists the runs as a table: Report, Status, Trigger, Created, Parameters, As of, and Download for a run that succeeded", async () => {
    renderReports(user({ role: "adviser", name: "Sam Reed" }), serve, "/reports/history");

    const table = await screen.findByRole("table", { name: "History" });
    expect(within(table).getAllByRole("columnheader").map((cell) => cell.textContent)).toEqual([
      "Report",
      "Status",
      "Trigger",
      "Created",
      "Parameters",
      "As of",
      "",
    ]);
    const rows = within(table)
      .getAllByRole("row")
      .slice(1)
      .map((row) => within(row).getAllByRole("cell").map((cell) => cell.textContent));
    expect(rows).toEqual([
      ["Adviser Balances", "Succeeded", "Scheduled", "2026-10-16", "At the end of 2026-10-14", "2026-10-16 21:30", "Download"],
      ["Adviser Balances", "Failed", "Manual", "2026-10-15", "", "", ""],
    ]);
  });

  it("names the report of a run from the run, also a report the catalog no longer lists (names-not-ids B7)", async () => {
    const retired = {
      ...failed,
      id: "e3e3e3e3-e3e3-e3e3-e3e3-e3e3e3e3e3e3",
      reportId: "f0f0f0f0-f0f0-f0f0-f0f0-f0f0f0f0f0f0",
      reportName: "Retired Report",
    };
    renderReports(
      user({ role: "adviser", name: "Sam Reed" }),
      (url, method) =>
        url.includes("/reports/executions") && method === "GET"
          ? json({ items: [retired], page: 1, pageSize: 20, totalCount: 1 })
          : serve(url, method),
      "/reports/history",
    );

    const table = await screen.findByRole("table", { name: "History" });
    const row = within(within(table).getAllByRole("row")[1]);
    expect(row.getAllByRole("cell")[0]).toHaveTextContent("Retired Report");
    expect(within(table).queryByText(retired.reportId)).not.toBeInTheDocument();
  });

  it("filters the runs by a select Report in a filter bar", async () => {
    renderReports(user({ role: "adviser", name: "Sam Reed" }), serve, "/reports/history");

    await screen.findByRole("table", { name: "History" });
    const filter = screen.getByRole("combobox", { name: "Report" });
    expect(filter.closest("[data-slot=field]")?.parentElement).toHaveAttribute("data-slot", "filter-bar");
  });
});

describe("ReportsPage the run under the form (adviser-portal-page-structure PS23)", () => {
  const executionId = "eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee";
  const adviser = user({ role: "adviser", name: "Sam Reed", adviserId: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa" });

  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
  });

  afterEach(() => {
    vi.useRealTimers();
    vi.unstubAllGlobals();
  });

  function serve(statusOfPoll: (poll: number) => string) {
    let polls = 0;
    const served = (url: string, method: string) => {
      const path = new URL(url, "http://localhost").pathname;
      if (method === "GET" && path === "/api/reports") {
        return json([adviserBalances]);
      }
      if (method === "POST" && path === "/api/reports/request") {
        return json({ id: executionId }, 202);
      }
      if (method === "GET" && path === `/api/reports/executions/${executionId}`) {
        polls += 1;
        return json({
          id: executionId,
          reportId: adviserBalances.id,
          reportName: adviserBalances.name,
          status: statusOfPoll(polls),
          triggerKind: "Manual",
          created: "2026-10-16T08:30:00+00:00",
          parameters: { includeClosedAccounts: false },
        });
      }
      return new Response("", { status: 404 });
    };
    return { served, polls: () => polls };
  }

  async function queue() {
    await runReport("Adviser Balances");
    vi.useFakeTimers();
    fireEvent.click(within(generateForm()).getByRole("button", { name: "Generate now" }));
    await act(async () => {
      await vi.advanceTimersByTimeAsync(0);
    });
  }

  it("shows the run queued under the form: the report, its status and a link to History, in place of Report queued", async () => {
    const { served } = serve(() => "Queued");
    renderReports(adviser, served);

    await queue();
    const run = screen.getByRole("region", { name: "Run queued" });
    expect(within(run).getByText("Adviser Balances")).toBeInTheDocument();
    expect(within(run).getByText("Queued")).toHaveAttribute("data-tone", "progress");
    expect(within(run).getByRole("link", { name: "History" })).toHaveAttribute("href", "/reports/history");
    expect(within(run).queryByRole("button", { name: "Download" })).not.toBeInTheDocument();
    expect(screen.queryByText("Report queued")).not.toBeInTheDocument();
    const form = generateForm();
    expect(form.compareDocumentPosition(run) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it("reads the status of the run every 2 seconds until it has succeeded, then offers Download", async () => {
    const { served, polls } = serve((poll) => (poll < 3 ? "Running" : "Succeeded"));
    renderReports(adviser, served);

    await queue();
    expect(polls()).toBe(0);
    await act(async () => {
      await vi.advanceTimersByTimeAsync(2000);
    });
    expect(polls()).toBe(1);
    const run = screen.getByRole("region", { name: "Run queued" });
    expect(within(run).getByText("Running")).toBeInTheDocument();
    await act(async () => {
      await vi.advanceTimersByTimeAsync(4000);
    });
    expect(polls()).toBe(3);
    expect(within(run).getByText("Succeeded")).toHaveAttribute("data-tone", "done");
    expect(within(run).getByRole("button", { name: "Download" })).toBeInTheDocument();
    await act(async () => {
      await vi.advanceTimersByTimeAsync(10000);
    });
    expect(polls()).toBe(3);
  });

  it("stops reading a run that failed, and offers no Download", async () => {
    const { served, polls } = serve(() => "Failed");
    renderReports(adviser, served);

    await queue();
    await act(async () => {
      await vi.advanceTimersByTimeAsync(10000);
    });
    expect(polls()).toBe(1);
    const run = screen.getByRole("region", { name: "Run queued" });
    expect(within(run).getByText("Failed")).toHaveAttribute("data-tone", "failed");
    expect(within(run).queryByRole("button", { name: "Download" })).not.toBeInTheDocument();
  });
});

describe("ReportsPage Adviser Balances for a past date (D110)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date("2026-03-13T10:00:00Z"));
    vi.stubGlobal("fetch", vi.fn());
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  const adviser = user({ role: "adviser", name: "Sam Reed", adviserId: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa" });

  function serve(request: () => Response = () => json({ id: "eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee" }, 202), executions: unknown[] = []) {
    return (url: string, method: string) => {
      if (method === "GET" && new URL(url).pathname === "/api/reports") {
        return json([adviserBalances]);
      }
      if (url.includes("/reports/schedules") && method === "GET") {
        return json([]);
      }
      if (url.includes("/reports/executions") && method === "GET") {
        return json({ items: executions, page: 1, pageSize: 20, totalCount: executions.length });
      }
      if (url.includes("/reports/request") && method === "POST") {
        return request();
      }
      return new Response("", { status: 404 });
    };
  }

  async function requestBody(fetchMock: ReturnType<typeof vi.mocked<typeof fetch>>) {
    const request = fetchMock.mock.calls
      .map(([input]) => input)
      .find((input): input is Request => input instanceof Request && input.url.includes("/reports/request"));
    expect(request).toBeDefined();
    return JSON.parse(await request!.clone().text()) as { reportId: string; parameters: Record<string, unknown> };
  }

  it("offers an empty date up to the last final day and sends it when set, with closed accounts off", async () => {
    const { fetchMock } = renderReports(adviser, serve());

    await runReport("Adviser Balances");
    const form = generateForm();
    const date = within(form).getByLabelText("Balances at the end of");
    expect(date).toHaveAttribute("type", "date");
    expect(date).toHaveValue("");
    expect(date).toHaveAttribute("max", "2026-03-11");
    const closed = within(form).getByLabelText("Include closed accounts");
    fireEvent.click(closed);
    expect(closed).toBeChecked();

    fireEvent.change(date, { target: { value: "2026-03-11" } });
    expect(closed).not.toBeChecked();
    expect(closed).toBeDisabled();
    expect(
      within(form).getByText("A report for a past date includes every account that held cash or holdings that day."),
    ).toBeInTheDocument();
    fireEvent.click(within(form).getByRole("button", { name: "Generate now" }));

    expect(await screen.findByRole("region", { name: "Run queued" })).toBeInTheDocument();
    expect(await requestBody(fetchMock)).toEqual({
      reportId: adviserBalances.id,
      parameters: { includeClosedAccounts: false, date: "2026-03-11" },
    });
  });

  it("shows a 400 on date at the input", async () => {
    renderReports(
      adviser,
      serve(() => json({ errors: { date: ["A report for a past date can be made up to the day before yesterday (UTC)."] } }, 400)),
    );

    await runReport("Adviser Balances");
    const form = generateForm();
    const date = within(form).getByLabelText("Balances at the end of");
    fireEvent.change(date, { target: { value: "2026-03-11" } });
    fireEvent.click(within(form).getByRole("button", { name: "Generate now" }));

    const message = await within(form).findByText("A report for a past date can be made up to the day before yesterday (UTC).");
    expect(date).toHaveAttribute("aria-invalid", "true");
    expect(date.getAttribute("aria-describedby")).toBe(message.id);
    expect(screen.queryByRole("region", { name: "Run queued" })).not.toBeInTheDocument();
  });

  it("has no date on the schedule form", async () => {
    renderReports(adviser, serve());

    openTab("Schedules");
    await newSchedule();
    expect(await screen.findByRole("heading", { name: "Schedules" })).toBeInTheDocument();
    expect(screen.queryByLabelText("Balances at the end of")).not.toBeInTheDocument();
  });

  it("shows the date of a past-date run in the history", async () => {
    renderReports(
      adviser,
      serve(undefined, [
        {
          id: "e1e1e1e1-e1e1-e1e1-e1e1-e1e1e1e1e1e1",
          reportId: adviserBalances.id,
          reportName: adviserBalances.name,
          status: "Succeeded",
          triggerKind: "Manual",
          created: "2026-03-13T10:00:00+00:00",
          asOf: "2026-03-13T10:00:00+00:00",
          parameters: { adviserId: adviser.adviserId, includeClosedAccounts: false, date: "2026-03-11" },
        },
      ]),
    );

    openTab("History");
    expect(await screen.findByText("At the end of 2026-03-11")).toBeInTheDocument();
  });
});

describe("ReportsPage status of a run (adviser-portal-page-pass PP2, PP3)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it("shows the status of each run as a status badge with its tone", async () => {
    const run = (id: string, status: string) => ({
      id,
      reportId: adviserBalances.id,
      reportName: adviserBalances.name,
      status,
      triggerKind: "Manual",
      created: "2026-10-16T08:30:00+00:00",
      parameters: {},
    });
    renderReports(user(), (url, method) => {
      if (url.includes("/reports/executions") && method === "GET") {
        const items = [
          run("e1e1e1e1-e1e1-e1e1-e1e1-e1e1e1e1e1e1", "Queued"),
          run("e2e2e2e2-e2e2-e2e2-e2e2-e2e2e2e2e2e2", "Succeeded"),
          run("e3e3e3e3-e3e3-e3e3-e3e3-e3e3e3e3e3e3", "Failed"),
        ];
        return json({ items, page: 1, pageSize: 20, totalCount: 3 });
      }
      if (url.includes("/api/reports") && method === "GET") {
        return json([adviserBalances]);
      }
      return new Response("", { status: 404 });
    });

    openTab("History");
    expect(await screen.findByText("Queued")).toHaveAttribute("data-tone", "progress");
    expect(screen.getByText("Succeeded")).toHaveAttribute("data-tone", "done");
    expect(screen.getByText("Failed")).toHaveAttribute("data-tone", "failed");
  });
});

describe("ReportsPage control widths (adviser-portal-control-widths CW2, CW5)", () => {
  const sam = {
    id: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa",
    tenantId: "22222222-2222-2222-2222-222222222222",
    name: "Sam Reed",
    email: "sam@north.example",
    status: "active",
    rowVersion: "AAAA",
    created: "2026-09-14T00:00:00+00:00",
  };

  function serve(url: string, method: string) {
    if (url.includes("/reports/schedules") && method === "GET") {
      return json([]);
    }
    if (url.includes("/reports/executions") && method === "GET") {
      return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
    }
    if (url.includes("/api/reports") && method === "GET") {
      return json([adviserBalances]);
    }
    if (url.includes("/users/advisers") && method === "GET") {
      return json({ items: [sam], page: 1, pageSize: 100, totalCount: 1 });
    }
    return new Response("", { status: 404 });
  }

  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it("gives the generate form of Adviser Balances its widths, and its action a form-actions", async () => {
    renderReports(user(), serve);

    await runReport("Adviser Balances");
    await within(generateForm()).findByLabelText("Adviser");
    expect(notStandard(document.body)).toEqual({ Adviser: "long", "Balances at the end of": "short" });
    expect(formActions(generateForm())).toEqual([["Generate now"]]);
  });

  it("gives the schedule form its widths and its actions a form-actions, with the report filter standard", async () => {
    renderReports(user(), serve);

    openTab("Schedules");
    const form = await newSchedule();
    await within(form).findByLabelText("Adviser");
    expect(notStandard(form)).toEqual({ Report: "long", Adviser: "long", Time: "short" });
    expect(notStandard(screen.getByRole("heading", { name: "Schedules" }).closest("section") as HTMLElement)).toEqual({
      Report: "long",
      Adviser: "long",
      Time: "short",
    });
    expect(formActions(form)).toEqual([["Create schedule", "Cancel"]]);
  });

  it("keeps the report filter of the history standard", async () => {
    renderReports(user(), serve);

    openTab("History");
    expect(await screen.findByLabelText("Report")).toBeInTheDocument();
    expect(notStandard(document.body)).toEqual({});
  });
});

describe("ReportsPage the balances at the end of a schedule period (D119)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  const adviser = user({ role: "adviser", name: "Sam Reed", adviserId: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa" });

  function serve(schedules: unknown[] = []) {
    const posts: unknown[] = [];
    renderReports(adviser, async (url, method) => {
      if (method === "GET" && new URL(url).pathname === "/api/reports") {
        return json([adviserBalances]);
      }
      if (url.includes("/reports/schedules") && method === "GET") {
        return json(schedules);
      }
      if (url.includes("/reports/schedules") && method === "POST") {
        return json({ id: "ssssssss-ssss-ssss-ssss-ssssssssssss" }, 201);
      }
      return new Response("", { status: 404 });
    });
    const fetchMock = vi.mocked(fetch);
    return {
      posts,
      async sent() {
        const request = fetchMock.mock.calls
          .map(([input]) => input)
          .find((input): input is Request => input instanceof Request && input.method === "POST");
        return JSON.parse(await request!.clone().text()) as unknown;
      },
    };
  }

  it("keeps the form of today for the balances at the time it runs", async () => {
    const { sent } = serve();

    openTab("Schedules");
    const form = within(await newSchedule());
    expect(form.getByLabelText("Balances")).toHaveTextContent("At the time it runs");
    expect(form.getByLabelText("Frequency")).toBeInTheDocument();
    expect(form.queryByLabelText("Run on day")).not.toBeInTheDocument();
    expect(form.getByLabelText("Include closed accounts")).toBeEnabled();
    fireEvent.click(form.getByRole("button", { name: "Create schedule" }));

    expect(await screen.findByText("Schedule saved")).toBeInTheDocument();
    expect(await sent()).toEqual({
      reportId: adviserBalances.id,
      parameters: { includeClosedAccounts: false },
      cron: "0 9 * * *",
      isActive: true,
    });
  });

  it.each([
    ["At the end of last month", "LastMonth", "0 9 4 * *"],
    ["At the end of last quarter", "LastQuarter", "0 9 4 1,4,7,10 *"],
    ["At the end of last half year", "LastHalfYear", "0 9 4 1,7 *"],
    ["At the end of last year", "LastYear", "0 9 4 1 *"],
  ])("sends %s as %s, runs on a day of the month, and unchecks closed accounts", async (label, period, cron) => {
    const { sent } = serve();

    openTab("Schedules");
    const form = within(await newSchedule());
    fireEvent.click(form.getByLabelText("Include closed accounts"));
    await chooseOption("Balances", label, form);
    expect(form.queryByLabelText("Frequency")).not.toBeInTheDocument();
    expect(form.getByLabelText("Run on day")).toHaveTextContent("3");
    expect(form.getByLabelText("Include closed accounts")).not.toBeChecked();
    expect(form.getByLabelText("Include closed accounts")).toBeDisabled();
    expect(form.getByText("A report for a past date includes every account that held cash or holdings that day.")).toBeInTheDocument();
    await chooseOption("Run on day", "4", form);
    fireEvent.click(form.getByRole("button", { name: "Create schedule" }));

    expect(await screen.findByText("Schedule saved")).toBeInTheDocument();
    expect(await sent()).toEqual({
      reportId: adviserBalances.id,
      parameters: { includeClosedAccounts: false, period },
      cron,
      isActive: true,
    });
  });

  it("reads the balances of a schedule with a period, and opens it with its values", async () => {
    serve([
      {
        id: "ssssssss-ssss-ssss-ssss-ssssssssssss",
        reportId: adviserBalances.id,
        reportName: adviserBalances.name,
        parameters: { adviserId: adviser.adviserId, includeClosedAccounts: false, period: "LastHalfYear" },
        cron: "0 9 3 1,7 *",
        isActive: true,
        rowVersion: "AAAA",
      },
    ]);

    openTab("Schedules");
    const rows = await reportRows("Schedules");
    expect(rows[0].slice(0, 3)).toEqual(["Adviser Balances", "day 3 of each half year at 09:00", "At the end of last half year"]);
    fireEvent.click(screen.getByRole("button", { name: "Edit" }));
    const form = within((await screen.findByRole("button", { name: "Save schedule" })).closest("form") as HTMLElement);
    expect(form.getByLabelText("Balances")).toHaveTextContent("At the end of last half year");
    expect(form.getByLabelText("Run on day")).toHaveTextContent("3");
    expect(form.getByLabelText("Include closed accounts")).toBeDisabled();
  });
});

describe("ReportsPage the reports that take a batch, and the batch form (D121)", () => {
  const batchId = "b0b0b0b0-0000-4000-8000-000000000001";
  const statement = {
    id: "9a3d7e15-5c2b-4f80-b6e4-3d1f8a0c2e77",
    code: "customer-statement",
    name: "Customer Statement",
    function: "What the firm held for one customer on the platform at the end of a period.",
    scope: "Customer",
    allowedTriggers: ["manual", "scheduled"],
    everyCustomer: true,
  };
  const performance = {
    id: "2c8f5a36-9e1d-4b74-8a63-1f5d9c2e7b66",
    code: "customer-performance",
    name: "Performance Report",
    function: "The returns of one customer over a period of days.",
    scope: "Customer",
    allowedTriggers: ["manual", "scheduled"],
    everyCustomer: true,
  };

  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
  });

  afterEach(() => {
    vi.useRealTimers();
    vi.unstubAllGlobals();
  });

  function batch(status: string, counts: [number, number, number, number, number]) {
    const [customers, queued, running, succeeded, failed] = counts;
    return {
      id: batchId,
      reportId: statement.id,
      reportName: statement.name,
      parameters: { from: "2026-07-01", to: "2026-09-30" },
      triggerKind: "Manual",
      triggeredBy: { id: "11111111-1111-1111-1111-111111111111", name: "Pat Admin" },
      scheduleId: null,
      created: "2026-12-06T10:00:00Z",
      startedAt: status === "Queued" ? null : "2026-12-06T10:00:01Z",
      status,
      customers,
      queued,
      running,
      succeeded,
      failed,
    };
  }

  function serve(batchOfPoll: (poll: number) => unknown = () => batch("Queued", [0, 0, 0, 0, 0]), post?: () => Response) {
    let polls = 0;
    const served = (url: string, method: string) => {
      const parsed = new URL(url, "http://localhost");
      if (method === "GET" && parsed.pathname === "/api/reports") {
        const scope = parsed.searchParams.get("scope");
        return json(scope === "Book" ? [adviserBalances] : scope === "Customer" ? [customerTransactions, statement, performance] : []);
      }
      if (method === "POST" && parsed.pathname === "/api/reports/batches") {
        return post ? post() : json({ id: batchId }, 202);
      }
      if (method === "GET" && parsed.pathname === `/api/reports/batches/${batchId}`) {
        polls += 1;
        return json(batchOfPoll(polls));
      }
      return new Response("", { status: 404 });
    };
    return { served, polls: () => polls };
  }

  // Sunday 6 December 2026 in UTC: the last final day is Friday 4 December.
  function atSixDecember() {
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date("2026-12-06T10:00:00Z"));
  }

  /** Moves the clock on by `ms`, then lets the read that fired reach the page. */
  async function settle(ms: number) {
    await act(async () => {
      await vi.advanceTimersByTimeAsync(ms);
    });
    for (let tick = 0; tick < 5; tick += 1) {
      await act(async () => {
        await vi.advanceTimersByTimeAsync(0);
      });
    }
  }

  async function sentBody(fetchMock: ReturnType<typeof vi.fn>) {
    const request = fetchMock.mock.calls
      .map(([input]) => input)
      .find((input): input is Request => input instanceof Request && input.url.includes("/reports/batches") && input.method === "POST");
    return JSON.parse(await request!.clone().text());
  }

  it("lists the reports that take a batch for a TenantAdmin, after the others, for the customers who have it on", async () => {
    renderReports(user(), serve().served);

    expect(await reportRows()).toEqual([
      ["Adviser Balances", adviserBalances.function, "An adviser's book", "Run"],
      ["Customer Statement", statement.function, "Customers who have it on", "Run"],
      ["Performance Report", performance.function, "Customers who have it on", "Run"],
    ]);
  });

  it("does not list them for an Adviser, nor read the reports of a customer", async () => {
    const { fetchMock } = renderReports(user({ role: "adviser", adviserId: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa" }), serve().served);

    expect(await reportRows()).toEqual([["Adviser Balances", adviserBalances.function, "Run"]]);
    const urls = fetchMock.mock.calls.map(([input]) => (input instanceof Request ? input.url : String(input)));
    expect(urls.some((url) => url.includes("scope=Customer"))).toBe(false);
  });

  it.each([["Customer Statement"], ["Performance Report"]])(
    "%s: selects Last quarter, says who gets one, and sends the two days to /reports/batches",
    async (name) => {
      atSixDecember();
      const { fetchMock } = renderReports(user(), serve().served);

      await runReport(name);
      expect(await screen.findByLabelText("Period")).toHaveTextContent("Last quarter");
      const form = generateForm();
      expect(within(form).getByText("2026-07-01 to 2026-09-30")).toBeInTheDocument();
      expect(
        within(form).getByText(
          `One ${name} is made for each customer who has it turned on under Automatic reports and had an account held on the platform in this period. Each customer finds theirs on their Reports page.`,
        ),
      ).toBeInTheDocument();
      fireEvent.click(within(form).getByRole("button", { name: "Generate now" }));

      expect(await screen.findByRole("region", { name: "Batch" })).toBeInTheDocument();
      expect(await sentBody(fetchMock)).toEqual({
        reportId: name === "Customer Statement" ? statement.id : performance.id,
        parameters: { from: "2026-07-01", to: "2026-09-30" },
      });
    },
  );

  it("sends the dates chosen", async () => {
    atSixDecember();
    const { fetchMock } = renderReports(user(), serve().served);

    await runReport("Customer Statement");
    await chooseOption("Period", "Choose dates");
    fireEvent.change(screen.getByLabelText("From"), { target: { value: "2026-10-01" } });
    fireEvent.change(screen.getByLabelText("To"), { target: { value: "2026-11-30" } });
    fireEvent.click(within(generateForm()).getByRole("button", { name: "Generate now" }));

    expect(await screen.findByRole("region", { name: "Batch" })).toBeInTheDocument();
    expect((await sentBody(fetchMock)).parameters).toEqual({ from: "2026-10-01", to: "2026-11-30" });
  });

  it("shows the batch under the form and reads it every 5 seconds while it waits or runs", async () => {
    const { served, polls } = serve((poll) =>
      poll === 1
        ? batch("Queued", [0, 0, 0, 0, 0])
        : poll === 2
          ? batch("Running", [4, 3, 1, 0, 0])
          : batch("CompletedWithFailures", [4, 0, 0, 3, 1]),
    );
    renderReports(user(), served);

    await runReport("Customer Statement");
    vi.useFakeTimers();
    fireEvent.click(within(generateForm()).getByRole("button", { name: "Generate now" }));
    // The request, then the first read of the batch.
    await settle(0);

    const region = screen.getByRole("region", { name: "Batch" });
    expect(within(region).getByText("Customer Statement")).toBeInTheDocument();
    expect(within(region).getByText("Waiting")).toBeInTheDocument();
    expect(within(region).getByText("0 of 0 made")).toBeInTheDocument();
    expect(within(region).getByRole("link", { name: "Open batch" })).toHaveAttribute("href", `/reports/batches/${batchId}`);
    expect(generateForm().compareDocumentPosition(region) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();

    await settle(5000);
    expect(polls()).toBe(2);
    expect(within(region).getByText("Running")).toBeInTheDocument();
    expect(within(region).getByText("0 of 4 made")).toBeInTheDocument();

    await settle(5000);
    expect(within(region).getByText("Completed with failures")).toBeInTheDocument();
    expect(within(region).getByText("3 of 4 made, 1 failed")).toBeInTheDocument();
    await settle(20000);
    expect(polls()).toBe(3);
  });

  it("shows a 400 at the form with the server's message", async () => {
    renderReports(
      user(),
      serve(undefined, () => json({ errors: { to: ["The accounts of the firm are not valued through 2026-09-30 yet."] } }, 400)).served,
    );

    await runReport("Customer Statement");
    fireEvent.click(within(generateForm()).getByRole("button", { name: "Generate now" }));

    expect(await screen.findByText("The accounts of the firm are not valued through 2026-09-30 yet.")).toBeInTheDocument();
    expect(screen.queryByRole("region", { name: "Batch" })).not.toBeInTheDocument();
  });
});

describe("ReportsPage the schedules for every customer (D122)", () => {
  const statement = {
    id: "9a3d7e15-5c2b-4f80-b6e4-3d1f8a0c2e77",
    code: "customer-statement",
    name: "Customer Statement",
    function: "What the firm held for one customer on the platform at the end of a period.",
    scope: "Customer",
    allowedTriggers: ["manual", "scheduled"],
    everyCustomer: true,
  };
  const performance = {
    id: "2c8f5a36-9e1d-4b74-8a63-1f5d9c2e7b66",
    code: "customer-performance",
    name: "Performance Report",
    function: "The returns of one customer over a period of days.",
    scope: "Customer",
    allowedTriggers: ["manual", "scheduled"],
    everyCustomer: true,
  };
  const everySchedule = {
    id: "5c5c5c5c-0000-4000-8000-000000000001",
    reportId: statement.id,
    reportName: statement.name,
    parameters: { period: "LastQuarter" },
    cron: "0 9 3 1,4,7,10 *",
    isActive: true,
    rowVersion: "AAAAAAAAB9E=",
    everyCustomer: true,
  };

  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  function serve(me: CurrentUser) {
    return renderReports(
      me,
      (url, method) => {
        const parsed = new URL(url, "http://localhost");
        if (method === "GET" && parsed.pathname === "/api/reports") {
          const scope = parsed.searchParams.get("scope");
          return json(scope === "Book" ? [adviserBalances] : scope === "Customer" ? [customerTransactions, statement, performance] : []);
        }
        if (method === "GET" && parsed.pathname === "/api/reports/schedules") {
          return json(parsed.searchParams.get("everyCustomer") === "true" ? [everySchedule] : []);
        }
        if (parsed.pathname.startsWith("/api/reports/schedules") && (method === "POST" || method === "PUT")) {
          return method === "POST" ? json({ id: "ssssssss-ssss-ssss-ssss-ssssssssssss" }, 201) : new Response(null, { status: 204 });
        }
        return new Response("", { status: 404 });
      },
      "/reports/schedules",
    );
  }

  async function sent(fetchMock: ReturnType<typeof vi.fn>, method: string) {
    const request = fetchMock.mock.calls
      .map(([input]) => input)
      .find((input): input is Request => input instanceof Request && input.method === method);
    return JSON.parse(await request!.clone().text()) as unknown;
  }

  it("lists the schedules for every customer to a TenantAdmin, for the customers who have it on", async () => {
    const { fetchMock } = serve(user());

    const table = await screen.findByRole("table", { name: "Schedules" });
    const row = within(table).getByRole("row", { name: /Customer Statement/ });
    expect(within(row).getByText("Customers who have it on")).toBeInTheDocument();
    expect(within(row).getByText("Last quarter")).toBeInTheDocument();
    const urls = fetchMock.mock.calls.map(([input]) => (input instanceof Request ? input.url : String(input)));
    expect(urls.some((url) => url.includes("/reports/schedules?scope=Customer&everyCustomer=true"))).toBe(true);
  });

  it("does not read them for an Adviser", async () => {
    const { fetchMock } = serve(user({ role: "adviser", adviserId: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa" }));

    expect(await screen.findByText("No schedules.")).toBeInTheDocument();
    const urls = fetchMock.mock.calls.map(([input]) => (input instanceof Request ? input.url : String(input)));
    expect(urls.some((url) => url.includes("everyCustomer"))).toBe(false);
  });

  it.each([
    ["Customer Statement", statement.id, "Last quarter", "LastQuarter", "0 9 3 1,4,7,10 *"],
    ["Performance Report", performance.id, "Last month", "LastMonth", "0 9 3 * *"],
  ])("offers %s for the customers who have it on, and sends everyCustomer and the period", async (name, reportId, label, period, cron) => {
    const { fetchMock } = serve(user());

    const form = within(await newSchedule(`${name}, for the customers who have it on`));
    expect(form.getByLabelText("Period")).toHaveTextContent(label);
    expect(form.getByLabelText("Run on day")).toHaveTextContent("3");
    expect(form.queryByLabelText("Include closed accounts")).not.toBeInTheDocument();
    expect(form.queryByLabelText("Customer")).not.toBeInTheDocument();
    fireEvent.click(form.getByRole("button", { name: "Create schedule" }));

    expect(await screen.findByText("Schedule saved")).toBeInTheDocument();
    expect(await sent(fetchMock, "POST")).toEqual({ reportId, everyCustomer: true, parameters: { period }, cron, isActive: true });
  });

  it("edits one as any schedule, and sends no everyCustomer", async () => {
    const { fetchMock } = serve(user());

    const table = await screen.findByRole("table", { name: "Schedules" });
    fireEvent.click(within(within(table).getByRole("row", { name: /Customer Statement/ })).getByRole("button", { name: "Edit" }));
    const form = within((await screen.findByRole("button", { name: "Save schedule" })).closest("form") as HTMLElement);
    await chooseOption("Period", "Last half year", form);
    fireEvent.click(form.getByRole("button", { name: "Save schedule" }));

    expect(await screen.findByText("Schedule saved")).toBeInTheDocument();
    expect(await sent(fetchMock, "PUT")).toEqual({
      reportId: statement.id,
      parameters: { period: "LastHalfYear" },
      cron: "0 9 3 1,7 *",
      isActive: true,
      rowVersion: everySchedule.rowVersion,
    });
  });
});

describe("ReportsPage the tab Batches and the page of a batch (D123, D124)", () => {
  const statementId = "9a3d7e15-5c2b-4f80-b6e4-3d1f8a0c2e77";
  const batchId = "b0b0b0b0-0000-4000-8000-000000000001";
  const scheduledId = "b0b0b0b0-0000-4000-8000-000000000002";
  const brokenId = "b0b0b0b0-0000-4000-8000-000000000003";
  const ava = "c0c0c0c0-0000-4000-8000-00000000000a";
  const ned = "c0c0c0c0-0000-4000-8000-00000000000b";
  const lee = "c0c0c0c0-0000-4000-8000-00000000000c";

  function batch(id: string, status: string, counts: [number, number, number, number, number], scheduled = false) {
    const [customers, queued, running, succeeded, failed] = counts;
    return {
      id,
      reportId: statementId,
      reportName: "Customer Statement",
      parameters: { from: "2026-07-01", to: "2026-09-30" },
      triggerKind: scheduled ? "Scheduled" : "Manual",
      triggeredBy: scheduled ? null : { id: "11111111-1111-1111-1111-111111111111", name: "Pat Admin" },
      scheduleId: scheduled ? "5c5c5c5c-0000-4000-8000-000000000001" : null,
      created: "2026-12-06T10:00:00Z",
      startedAt: status === "Queued" || status === "Failed" ? null : "2026-12-06T10:00:01Z",
      status,
      customers,
      queued,
      running,
      succeeded,
      failed,
    };
  }

  const items = [
    { customerId: ava, customerName: "Ava Early", executionId: "e0e0e0e0-0000-4000-8000-00000000000a", status: "Failed",
      failureKind: "Refused", failureReason: "A return can be read only up to the last day the Customer is valued for." },
    { customerId: lee, customerName: "Lee Late", executionId: "e0e0e0e0-0000-4000-8000-00000000000c", status: "Failed",
      failureKind: "Faulted", failureReason: null },
    { customerId: ned, customerName: "Ned North", executionId: "e0e0e0e0-0000-4000-8000-00000000000b", status: "Succeeded",
      failureKind: null, failureReason: null },
  ];

  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
  });

  afterEach(() => {
    vi.useRealTimers();
    vi.unstubAllGlobals();
  });

  function serve({
    list = [batch(batchId, "CompletedWithFailures", [3, 0, 0, 1, 2]), batch(scheduledId, "Queued", [0, 0, 0, 0, 0], true),
      batch(brokenId, "Failed", [0, 0, 0, 0, 0])],
    one = (id: string, _poll: number): unknown => list.find((item) => (item as { id: string }).id === id),
    retry = () => new Response(null, { status: 202 }) as Response,
  }: { list?: unknown[]; one?: (id: string, poll: number) => unknown; retry?: () => Response } = {}) {
    let polls = 0;
    const served = (url: string, method: string) => {
      const parsed = new URL(url, "http://localhost");
      const p = parsed.pathname;
      if (method === "GET" && p === "/api/reports") {
        const scope = parsed.searchParams.get("scope");
        return json(scope === "Customer"
          ? [{ id: statementId, code: "customer-statement", name: "Customer Statement", function: "", scope: "Customer",
            allowedTriggers: ["manual", "scheduled"], everyCustomer: true }]
          : []);
      }
      if (method === "GET" && p === "/api/reports/batches") {
        return json({ items: list, page: 1, pageSize: 20, totalCount: list.length });
      }
      const itemsMatch = /^\/api\/reports\/batches\/([^/]+)\/items$/.exec(p);
      if (method === "GET" && itemsMatch) {
        const status = parsed.searchParams.get("status");
        const shown = status ? items.filter((item) => item.status === status) : items;
        return json({ items: shown, page: 1, pageSize: 20, totalCount: shown.length });
      }
      const oneMatch = /^\/api\/reports\/batches\/([^/]+)$/.exec(p);
      if (method === "GET" && oneMatch) {
        polls += 1;
        const found = one(oneMatch[1], polls);
        return found ? json(found) : new Response("", { status: 404 });
      }
      if (method === "POST" && /\/retry$/.test(p)) {
        return retry();
      }
      return new Response("", { status: 404 });
    };
    return { served, polls: () => polls };
  }

  function requested(fetchMock: ReturnType<typeof vi.fn>, method: string, path: string) {
    return fetchMock.mock.calls
      .map(([input]) => input)
      .filter((input): input is Request => input instanceof Request && input.method === method && new URL(input.url).pathname.startsWith(path));
  }

  /** Moves the clock on, then far enough for the reads that fired to reach the page. */
  async function settle(ms: number) {
    await act(async () => {
      await vi.advanceTimersByTimeAsync(ms);
    });
    for (let tick = 0; tick < 5; tick += 1) {
      await act(async () => {
        await vi.advanceTimersByTimeAsync(50);
      });
    }
  }

  it("shows the tab Batches to a TenantAdmin only", async () => {
    renderReports(user(), serve().served);
    const tabs = await screen.findByRole("navigation", { name: "Reports pages" });
    expect(within(tabs).getAllByRole("link").map((link) => link.textContent)).toEqual(["Reports", "Schedules", "History", "Batches"]);
  });

  it("does not show it to an Adviser", async () => {
    renderReports(user({ role: "adviser", adviserId: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa" }), serve().served);
    const tabs = await screen.findByRole("navigation", { name: "Reports pages" });
    expect(within(tabs).getAllByRole("link").map((link) => link.textContent)).toEqual(["Reports", "Schedules", "History"]);
  });

  it("lists the batches with their period, trigger, counts and status", async () => {
    renderReports(user(), serve().served, "/reports/batches");

    expect(await reportRows("Batches")).toEqual([
      ["Customer Statement", "2026-07-01 to 2026-09-30", "Manual", "2026-12-06", "3", "1", "2", "Completed with failures"],
      ["Customer Statement", "2026-07-01 to 2026-09-30", "Scheduled", "2026-12-06", "0", "0", "0", "Waiting"],
      ["Customer Statement", "2026-07-01 to 2026-09-30", "Manual", "2026-12-06", "0", "0", "0", "Could not start"],
    ]);
    const table = screen.getByRole("table", { name: "Batches" });
    expect(within(table).getAllByRole("columnheader").map((cell) => cell.textContent)).toEqual([
      "Report", "Period", "Trigger", "Created", "Customers", "Made", "Failed", "Status",
    ]);
  });

  it("filters by report and opens the page of a batch from its row", async () => {
    const { fetchMock, router } = renderReports(user(), serve().served, "/reports/batches");

    await reportRows("Batches");
    await chooseOption("Report", "Customer Statement");
    await waitFor(() =>
      expect(requested(fetchMock, "GET", "/api/reports/batches").some((request) => new URL(request.url).searchParams.get("reportId") === statementId)).toBe(true),
    );
    const table = screen.getByRole("table", { name: "Batches" });
    fireEvent.click(within(table).getAllByRole("row")[1]);

    await waitFor(() => expect(router.state.location.pathname).toBe(`/reports/batches/${batchId}`));
  });

  it("says when there is no batch yet", async () => {
    renderReports(user(), serve({ list: [] }).served, "/reports/batches");

    expect(await screen.findByText("No batches yet.")).toBeInTheDocument();
  });

  it("shows the header of a batch, its counts, and its items with the reason and Download", async () => {
    renderReports(user(), serve().served, `/reports/batches/${batchId}`);

    expect(await screen.findByRole("heading", { name: "Customer Statement" })).toBeInTheDocument();
    expect(screen.getByText("2026-07-01 to 2026-09-30")).toBeInTheDocument();
    expect(screen.getByText("Pat Admin")).toBeInTheDocument();
    expect(screen.getByText("Completed with failures")).toBeInTheDocument();
    const counts = screen.getByRole("list", { name: "Counts" });
    expect(within(counts).getAllByRole("listitem").map((item) => item.textContent)).toEqual([
      "Customers3", "Waiting0", "Running0", "Made1", "Failed2",
    ]);
    expect(screen.getByRole("button", { name: "Retry failed (2)" })).toBeInTheDocument();

    const rows = await reportRows("Items");
    expect(rows).toEqual([
      ["Ava Early", "Failed", "A return can be read only up to the last day the Customer is valued for.", ""],
      ["Lee Late", "Failed", "The report could not be made.", ""],
      ["Ned North", "Succeeded", "", "Download"],
    ]);
    expect(screen.getByRole("link", { name: "Ava Early" })).toHaveAttribute("href", `/customers/${ava}/reports`);
  });

  it("says By a schedule for a batch of a schedule, and offers no retry while it waits", async () => {
    renderReports(user(), serve().served, `/reports/batches/${scheduledId}`);

    expect(await screen.findByText("By a schedule")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /Retry failed/ })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Start again" })).not.toBeInTheDocument();
  });

  it("filters the items by status", async () => {
    const { fetchMock } = renderReports(user(), serve().served, `/reports/batches/${batchId}`);

    await reportRows("Items");
    await chooseOption("Status", "Made");

    await waitFor(async () => expect((await reportRows("Items")).map((row) => row[0])).toEqual(["Ned North"]));
    expect(requested(fetchMock, "GET", `/api/reports/batches/${batchId}/items`).some((request) => new URL(request.url).searchParams.get("status") === "Succeeded")).toBe(true);
  });

  it("retries the failed reports, and starts again a batch that could not start", async () => {
    const { fetchMock } = renderReports(user(), serve().served, `/reports/batches/${batchId}`);

    fireEvent.click(await screen.findByRole("button", { name: "Retry failed (2)" }));
    await waitFor(() => expect(requested(fetchMock, "POST", `/api/reports/batches/${batchId}/retry`)).toHaveLength(1));
  });

  it("starts again a batch that could not start", async () => {
    const { fetchMock } = renderReports(user(), serve().served, `/reports/batches/${brokenId}`);

    expect(await screen.findByText("Could not start")).toBeInTheDocument();
    fireEvent.click(await screen.findByRole("button", { name: "Start again" }));
    await waitFor(() => expect(requested(fetchMock, "POST", `/api/reports/batches/${brokenId}/retry`)).toHaveLength(1));
  });

  it("shows a 400 at the button with the server's message", async () => {
    renderReports(
      user(),
      serve({ retry: () => json({ errors: { Status: ["The report of this batch is no longer available."] } }, 400) }).served,
      `/reports/batches/${batchId}`,
    );

    fireEvent.click(await screen.findByRole("button", { name: "Retry failed (2)" }));

    expect(await screen.findByText("The report of this batch is no longer available.")).toBeInTheDocument();
  });

  it("reads the batch again every 5 seconds while it runs, and stops when it has ended", async () => {
    vi.useFakeTimers();
    const { served, polls } = serve({
      one: (_id, poll) => (poll < 3 ? batch(batchId, "Running", [3, 1, 1, 1, 0]) : batch(batchId, "Completed", [3, 0, 0, 3, 0])),
    });
    renderReports(user(), served, `/reports/batches/${batchId}`);

    await settle(0);
    expect(screen.getByText("Running", { selector: "[data-tone]" })).toBeInTheDocument();
    expect(polls()).toBe(1);
    await settle(5000);
    expect(polls()).toBe(2);
    await settle(5000);
    expect(polls()).toBe(3);
    expect(screen.getByText("Completed", { selector: "[data-tone]" })).toBeInTheDocument();
    await settle(20000);
    expect(polls()).toBe(3);
  });

  it("shows the portal's not-found for a batch it cannot read", async () => {
    renderReports(user(), serve().served, "/reports/batches/f0f0f0f0-0000-4000-8000-000000000000");

    expect(await screen.findByText("Not found")).toBeInTheDocument();
  });
});

describe("ReportsPage the Funds Under Management Report (D129)", () => {
  const funds = {
    id: "1f4c7a92-8d3e-4b65-9c07-6a2e5d8b3c99",
    code: "funds-under-management",
    name: "Funds Under Management Report",
    function: "How the funds under management of the firm moved over a period.",
    scope: "Tenant",
    allowedTriggers: ["manual", "scheduled"],
  };
  const fundsSchedule = {
    id: "5d5d5d5d-0000-4000-8000-000000000001",
    reportId: funds.id,
    reportName: funds.name,
    parameters: { period: "LastMonth" },
    cron: "0 9 3 * *",
    isActive: true,
    rowVersion: "AAAAAAAAC9E=",
  };

  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
  });

  afterEach(() => {
    vi.useRealTimers();
    vi.unstubAllGlobals();
  });

  // Sunday 6 December 2026 in UTC: the last final day is Friday 4 December.
  function atSixDecember() {
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date("2026-12-06T10:00:00Z"));
  }

  function serve(me: CurrentUser, path = "/reports", request: () => Response = () => json({ id: "eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee" }, 202)) {
    return renderReports(
      me,
      (url, method) => {
        const parsed = new URL(url, "http://localhost");
        const scope = parsed.searchParams.get("scope");
        if (method === "GET" && parsed.pathname === "/api/reports") {
          return json(scope === "Book" ? [adviserBalances] : scope === "Tenant" ? [funds] : []);
        }
        if (method === "GET" && parsed.pathname === "/api/reports/schedules") {
          return json(scope === "Tenant" ? [fundsSchedule] : []);
        }
        if (method === "GET" && parsed.pathname === "/api/reports/executions") {
          return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
        }
        if (method === "POST" && parsed.pathname === "/api/reports/request") {
          return request();
        }
        if (method === "POST" && parsed.pathname === "/api/reports/schedules") {
          return json({ id: "ssssssss-ssss-ssss-ssss-ssssssssssss" }, 201);
        }
        return new Response("", { status: 404 });
      },
      path,
    );
  }

  async function sent(fetchMock: ReturnType<typeof vi.fn>, method: string) {
    const request = fetchMock.mock.calls
      .map(([input]) => input)
      .find((input): input is Request => input instanceof Request && input.method === method);
    return JSON.parse(await request!.clone().text()) as unknown;
  }

  it("lists the report for a TenantAdmin, for the firm", async () => {
    serve(user());

    expect(await reportRows()).toEqual([
      ["Adviser Balances", adviserBalances.function, "An adviser's book", "Run"],
      ["Funds Under Management Report", funds.function, "The firm", "Run"],
    ]);
  });

  it("does not list it for an Adviser", async () => {
    serve(user({ role: "adviser", adviserId: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa" }));

    expect(await reportRows()).toEqual([["Adviser Balances", adviserBalances.function, "Run"]]);
  });

  it.each([
    ["Last month", "2026-11-01", "2026-11-30"],
    ["Last quarter", "2026-07-01", "2026-09-30"],
    ["Last half year", "2026-01-01", "2026-06-30"],
    ["Last year", "2025-01-01", "2025-12-31"],
  ])("sends the two days of %s, and Last month is selected", async (label, from, to) => {
    atSixDecember();
    const { fetchMock } = serve(user());

    await runReport("Funds Under Management Report");
    expect(await screen.findByLabelText("Period")).toHaveTextContent("Last month");
    const form = generateForm();
    expect(within(form).queryByLabelText("Customer")).not.toBeInTheDocument();
    expect(within(form).queryByLabelText("Adviser")).not.toBeInTheDocument();
    if (label !== "Last month") {
      await chooseOption("Period", label);
    }
    expect(within(form).getByText(`${from} to ${to}`)).toBeInTheDocument();
    fireEvent.click(within(form).getByRole("button", { name: "Generate now" }));

    expect(await screen.findByRole("region", { name: "Run queued" })).toBeInTheDocument();
    expect(await sent(fetchMock, "POST")).toEqual({ reportId: funds.id, parameters: { from, to } });
  });

  it("sends the dates chosen, with no date after the last final day offered", async () => {
    atSixDecember();
    const { fetchMock } = serve(user());

    await runReport("Funds Under Management Report");
    await chooseOption("Period", "Choose dates");
    expect(screen.getByLabelText("From")).toHaveAttribute("max", "2026-12-04");
    expect(screen.getByLabelText("To")).toHaveAttribute("max", "2026-12-04");
    expect(screen.getByLabelText("From")).toBeRequired();
    fireEvent.change(screen.getByLabelText("From"), { target: { value: "2026-10-01" } });
    fireEvent.change(screen.getByLabelText("To"), { target: { value: "2026-11-15" } });
    fireEvent.click(within(generateForm()).getByRole("button", { name: "Generate now" }));

    expect(await screen.findByRole("region", { name: "Run queued" })).toBeInTheDocument();
    expect(await sent(fetchMock, "POST")).toEqual({ reportId: funds.id, parameters: { from: "2026-10-01", to: "2026-11-15" } });
  });

  it("shows a 400 at the form with the server's message", async () => {
    serve(user(), "/reports", () => json({ errors: { to: ["The accounts of the firm are not valued through 2026-11-30 yet."] } }, 400));

    await runReport("Funds Under Management Report");
    fireEvent.click(within(generateForm()).getByRole("button", { name: "Generate now" }));

    expect(await screen.findByText("The accounts of the firm are not valued through 2026-11-30 yet.")).toBeInTheDocument();
    expect(screen.queryByRole("region", { name: "Run queued" })).not.toBeInTheDocument();
  });

  it("lists its schedule for the firm, with its day and its period", async () => {
    serve(user(), "/reports/schedules");

    const table = await screen.findByRole("table", { name: "Schedules" });
    const row = within(table).getByRole("row", { name: /Funds Under Management Report/ });
    const cells = within(row).getAllByRole("cell").slice(0, 4).map((cell) => cell.textContent);
    expect(cells).toEqual(["Funds Under Management Report", "The firm", "day 3 of each month at 09:00", "Last month"]);
  });

  it.each([
    ["Last month", "LastMonth", "0 9 3 * *"],
    ["Last quarter", "LastQuarter", "0 9 3 1,4,7,10 *"],
  ])("schedules it with %s and the cron of its day, and sends only the period", async (label, period, cron) => {
    const { fetchMock } = serve(user(), "/reports/schedules");

    const form = within(await newSchedule("Funds Under Management Report"));
    expect(form.getByLabelText("Period")).toHaveTextContent("Last month");
    expect(form.getByLabelText("Run on day")).toHaveTextContent("3");
    expect(form.queryByLabelText("Frequency")).not.toBeInTheDocument();
    expect(form.queryByLabelText("Customer")).not.toBeInTheDocument();
    expect(form.queryByLabelText("Include closed accounts")).not.toBeInTheDocument();
    if (label !== "Last month") {
      await chooseOption("Period", label, form);
    }
    fireEvent.click(form.getByRole("button", { name: "Create schedule" }));

    expect(await screen.findByText("Schedule saved")).toBeInTheDocument();
    expect(await sent(fetchMock, "POST")).toEqual({ reportId: funds.id, parameters: { period }, cron, isActive: true });
  });
});

describe("ReportsPage the Fee Income Report (D130)", () => {
  const funds = {
    id: "5d8a2f60-3c1e-4a97-b2d4-9e6f1c7a3baa",
    code: "fee-income",
    name: "Fee Income Report",
    function: "The fees of the firm over a period.",
    scope: "Tenant",
    allowedTriggers: ["manual", "scheduled"],
  };
  const fundsSchedule = {
    id: "5d5d5d5d-0000-4000-8000-000000000002",
    reportId: funds.id,
    reportName: funds.name,
    parameters: { period: "LastMonth" },
    cron: "0 14 3 * *",
    isActive: true,
    rowVersion: "AAAAAAAAC9E=",
  };

  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
  });

  afterEach(() => {
    vi.useRealTimers();
    vi.unstubAllGlobals();
  });

  // Sunday 6 December 2026 in UTC: the last final day is Friday 4 December.
  function atSixDecember() {
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date("2026-12-06T10:00:00Z"));
  }

  function serve(me: CurrentUser, path = "/reports", request: () => Response = () => json({ id: "eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee" }, 202)) {
    return renderReports(
      me,
      (url, method) => {
        const parsed = new URL(url, "http://localhost");
        const scope = parsed.searchParams.get("scope");
        if (method === "GET" && parsed.pathname === "/api/reports") {
          return json(scope === "Book" ? [adviserBalances] : scope === "Tenant" ? [funds] : []);
        }
        if (method === "GET" && parsed.pathname === "/api/reports/schedules") {
          return json(scope === "Tenant" ? [fundsSchedule] : []);
        }
        if (method === "GET" && parsed.pathname === "/api/reports/executions") {
          return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
        }
        if (method === "POST" && parsed.pathname === "/api/reports/request") {
          return request();
        }
        if (method === "POST" && parsed.pathname === "/api/reports/schedules") {
          return json({ id: "ssssssss-ssss-ssss-ssss-ssssssssssss" }, 201);
        }
        return new Response("", { status: 404 });
      },
      path,
    );
  }

  async function sent(fetchMock: ReturnType<typeof vi.fn>, method: string) {
    const request = fetchMock.mock.calls
      .map(([input]) => input)
      .find((input): input is Request => input instanceof Request && input.method === method);
    return JSON.parse(await request!.clone().text()) as unknown;
  }

  it("lists the report for a TenantAdmin, for the firm", async () => {
    serve(user());

    expect(await reportRows()).toEqual([
      ["Adviser Balances", adviserBalances.function, "An adviser's book", "Run"],
      ["Fee Income Report", funds.function, "The firm", "Run"],
    ]);
  });

  it("does not list it for an Adviser", async () => {
    serve(user({ role: "adviser", adviserId: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa" }));

    expect(await reportRows()).toEqual([["Adviser Balances", adviserBalances.function, "Run"]]);
  });

  it.each([
    ["Last month", "2026-11-01", "2026-11-30"],
    ["Last quarter", "2026-07-01", "2026-09-30"],
    ["Last half year", "2026-01-01", "2026-06-30"],
    ["Last year", "2025-01-01", "2025-12-31"],
  ])("sends the two days of %s, and Last month is selected", async (label, from, to) => {
    atSixDecember();
    const { fetchMock } = serve(user());

    await runReport("Fee Income Report");
    expect(await screen.findByLabelText("Period")).toHaveTextContent("Last month");
    const form = generateForm();
    expect(within(form).queryByLabelText("Customer")).not.toBeInTheDocument();
    expect(within(form).queryByLabelText("Adviser")).not.toBeInTheDocument();
    if (label !== "Last month") {
      await chooseOption("Period", label);
    }
    expect(within(form).getByText(`${from} to ${to}`)).toBeInTheDocument();
    fireEvent.click(within(form).getByRole("button", { name: "Generate now" }));

    expect(await screen.findByRole("region", { name: "Run queued" })).toBeInTheDocument();
    expect(await sent(fetchMock, "POST")).toEqual({ reportId: funds.id, parameters: { from, to } });
  });

  it("sends the dates chosen, with no date after the last final day offered", async () => {
    atSixDecember();
    const { fetchMock } = serve(user());

    await runReport("Fee Income Report");
    await chooseOption("Period", "Choose dates");
    expect(screen.getByLabelText("From")).toHaveAttribute("max", "2026-12-04");
    expect(screen.getByLabelText("To")).toHaveAttribute("max", "2026-12-04");
    expect(screen.getByLabelText("From")).toBeRequired();
    fireEvent.change(screen.getByLabelText("From"), { target: { value: "2026-10-01" } });
    fireEvent.change(screen.getByLabelText("To"), { target: { value: "2026-11-15" } });
    fireEvent.click(within(generateForm()).getByRole("button", { name: "Generate now" }));

    expect(await screen.findByRole("region", { name: "Run queued" })).toBeInTheDocument();
    expect(await sent(fetchMock, "POST")).toEqual({ reportId: funds.id, parameters: { from: "2026-10-01", to: "2026-11-15" } });
  });

  it("shows a 400 at the form with the server's message", async () => {
    serve(user(), "/reports", () => json({ errors: { to: ["The advisory fee of the firm is not accrued through 2026-11-30 yet."] } }, 400));

    await runReport("Fee Income Report");
    fireEvent.click(within(generateForm()).getByRole("button", { name: "Generate now" }));

    expect(await screen.findByText("The advisory fee of the firm is not accrued through 2026-11-30 yet.")).toBeInTheDocument();
    expect(screen.queryByRole("region", { name: "Run queued" })).not.toBeInTheDocument();
  });

  it("lists its schedule for the firm, with its day and its period", async () => {
    serve(user(), "/reports/schedules");

    const table = await screen.findByRole("table", { name: "Schedules" });
    const row = within(table).getByRole("row", { name: /Fee Income Report/ });
    const cells = within(row).getAllByRole("cell").slice(0, 4).map((cell) => cell.textContent);
    expect(cells).toEqual(["Fee Income Report", "The firm", "day 3 of each month at 14:00", "Last month"]);
  });

  it.each([
    ["Last month", "LastMonth", "0 9 3 * *"],
    ["Last quarter", "LastQuarter", "0 9 3 1,4,7,10 *"],
  ])("schedules it with %s and the cron of its day, and sends only the period", async (label, period, cron) => {
    const { fetchMock } = serve(user(), "/reports/schedules");

    const form = within(await newSchedule("Fee Income Report"));
    expect(form.getByLabelText("Period")).toHaveTextContent("Last month");
    expect(form.getByLabelText("Run on day")).toHaveTextContent("3");
    expect(form.queryByLabelText("Frequency")).not.toBeInTheDocument();
    expect(form.queryByLabelText("Customer")).not.toBeInTheDocument();
    expect(form.queryByLabelText("Include closed accounts")).not.toBeInTheDocument();
    if (label !== "Last month") {
      await chooseOption("Period", label, form);
    }
    fireEvent.click(form.getByRole("button", { name: "Create schedule" }));

    expect(await screen.findByText("Schedule saved")).toBeInTheDocument();
    expect(await sent(fetchMock, "POST")).toEqual({ reportId: funds.id, parameters: { period }, cron, isActive: true });
  });
});

describe("ReportsPage the Custodian Reconciliation Report (D131)", () => {
  const custodian = {
    id: "8b2e6d47-4f9a-4c13-a8e5-7d0c2f6a1ebb",
    code: "custodian-reconciliation",
    name: "Custodian Reconciliation Report",
    function: "One stored custodian reconciliation of a safekeeping account.",
    scope: "Tenant",
    allowedTriggers: ["manual", "scheduled"],
  };
  function account(id: string, currency: string, accountNumber: string, isActive = true) {
    return { id, currency, custodianName: "Simulator Custody", accountName: "Nominees", accountNumber, isActive };
  }
  const usd = account("a1a1a1a1-0000-4000-8000-000000000001", "USD", "SK-USD");
  const nzd = account("a1a1a1a1-0000-4000-8000-000000000002", "NZD", "SK-NZD");
  const eur = account("a1a1a1a1-0000-4000-8000-000000000003", "EUR", "SK-EUR", false);
  function run(id: string, ranAt: string, status: string, breakCount: number, safekeepingAccount = usd) {
    return {
      id,
      safekeepingAccount,
      trigger: "Scheduled",
      ranAt,
      ranBy: null,
      status,
      positionsAt: ranAt,
      breakCount,
      timingCount: 0,
      agreedCount: 1,
      transfersInFlight: 0,
      fillsNotDelivered: 0,
    };
  }
  const newest = run("r1r1r1r1-0000-4000-8000-000000000001", "2026-11-24T02:00:00Z", "Agreed", 0);
  const older = run("r1r1r1r1-0000-4000-8000-000000000002", "2026-11-23T02:00:00Z", "Breaks", 1);
  const overview = [
    { safekeepingAccount: usd, custodianFeed: null, latest: newest },
    { safekeepingAccount: nzd, custodianFeed: null, latest: null },
    { safekeepingAccount: eur, custodianFeed: null, latest: run("r1r1r1r1-0000-4000-8000-000000000003", "2026-10-01T02:00:00Z", "Agreed", 0, eur) },
  ];
  const custodianSchedule = {
    id: "5d5d5d5d-0000-4000-8000-000000000003",
    reportId: custodian.id,
    reportName: custodian.name,
    parameters: { safekeepingAccountId: eur.id },
    cron: "30 17 * * *",
    isActive: true,
    rowVersion: "AAAAAAAAC9E=",
  };
  function execution(id: string, parameters: Record<string, unknown>) {
    return {
      id,
      reportId: custodian.id,
      reportName: custodian.name,
      status: "Succeeded",
      triggerKind: "Manual",
      created: "2026-11-24T02:05:00+00:00",
      parameters,
    };
  }

  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  function serve(
    me: CurrentUser,
    path = "/reports",
    request: () => Response = () => json({ id: "eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee" }, 202),
    entries: unknown[] = overview,
  ) {
    return renderReports(
      me,
      (url, method) => {
        const parsed = new URL(url, "http://localhost");
        const scope = parsed.searchParams.get("scope");
        if (method === "GET" && parsed.pathname === "/api/reports") {
          return json(scope === "Book" ? [adviserBalances] : scope === "Tenant" ? [custodian] : []);
        }
        if (method === "GET" && parsed.pathname === "/api/reports/schedules") {
          return json(scope === "Tenant" ? [custodianSchedule] : []);
        }
        if (method === "GET" && parsed.pathname === "/api/reports/executions") {
          const items =
            scope === "Tenant"
              ? [
                  execution("e3e3e3e3-0000-4000-8000-000000000001", { safekeepingAccountId: usd.id }),
                  execution("e3e3e3e3-0000-4000-8000-000000000002", { safekeepingAccountId: usd.id, reconciliationId: older.id }),
                  execution("e3e3e3e3-0000-4000-8000-000000000003", { safekeepingAccountId: "a1a1a1a1-0000-4000-8000-0000000000ff" }),
                ]
              : [];
          return json({ items, page: 1, pageSize: 20, totalCount: items.length });
        }
        if (method === "GET" && parsed.pathname === "/api/custodian-reconciliations/overview") {
          return json({ items: entries, page: 1, pageSize: Math.max(entries.length, 1), totalCount: entries.length });
        }
        if (method === "GET" && parsed.pathname === "/api/custodian-reconciliations") {
          const runs = parsed.searchParams.get("safekeepingAccountId") === usd.id ? [newest, older] : [];
          return json({ items: runs, page: 1, pageSize: 20, totalCount: runs.length });
        }
        if (method === "POST" && parsed.pathname === "/api/reports/request") {
          return request();
        }
        if (method === "POST" && parsed.pathname === "/api/reports/schedules") {
          return json({ id: "ssssssss-ssss-ssss-ssss-ssssssssssss" }, 201);
        }
        return new Response("", { status: 404 });
      },
      path,
    );
  }

  async function sent(fetchMock: ReturnType<typeof vi.fn>, method: string) {
    const request = fetchMock.mock.calls
      .map(([input]) => input)
      .find((input): input is Request => input instanceof Request && input.method === method);
    return JSON.parse(await request!.clone().text()) as unknown;
  }

  function requested(fetchMock: ReturnType<typeof vi.fn>, pathname: string) {
    return fetchMock.mock.calls
      .map(([input]) => new URL(input instanceof Request ? input.url : String(input), "http://localhost"))
      .filter((url) => url.pathname === pathname);
  }

  async function options(label: string, scope: { getByLabelText: typeof screen.getByLabelText } = screen) {
    await openSelect(label, scope);
    const names = screen.getAllByRole("option").map((option) => option.textContent);
    fireEvent.keyDown(screen.getByRole("listbox"), { key: "Escape" });
    return names;
  }

  it("lists the report for a TenantAdmin, for the firm, and not for an Adviser", async () => {
    serve(user());

    expect(await reportRows()).toEqual([
      ["Adviser Balances", adviserBalances.function, "An adviser's book", "Run"],
      ["Custodian Reconciliation Report", custodian.function, "The firm", "Run"],
    ]);
  });

  it("does not list it for an Adviser", async () => {
    serve(user({ role: "adviser", adviserId: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa" }));

    expect(await reportRows()).toEqual([["Adviser Balances", adviserBalances.function, "Run"]]);
  });

  it("offers every account of the overview, and sends the account only for the newest run", async () => {
    const { fetchMock } = serve(user());

    await runReport("Custodian Reconciliation Report");
    const form = within(generateForm());
    await waitFor(async () =>
      expect(await options("Safekeeping account", form)).toEqual([
        "Select a safekeeping account",
        "USD · Simulator Custody · SK-USD",
        "NZD · Simulator Custody · SK-NZD",
        "EUR · Simulator Custody · SK-EUR (inactive)",
      ]),
    );
    await chooseOption("Safekeeping account", "USD · Simulator Custody · SK-USD", form);
    expect(await form.findByLabelText("Run")).toHaveTextContent("The newest run");
    fireEvent.click(form.getByRole("button", { name: "Generate now" }));

    expect(await screen.findByRole("region", { name: "Run queued" })).toBeInTheDocument();
    expect(await sent(fetchMock, "POST")).toEqual({ reportId: custodian.id, parameters: { safekeepingAccountId: usd.id } });
  });

  it("offers the 20 newest runs of the account, and sends the run chosen", async () => {
    const { fetchMock } = serve(user());

    await runReport("Custodian Reconciliation Report");
    const form = within(generateForm());
    await chooseOption("Safekeeping account", "USD · Simulator Custody · SK-USD", form);
    await waitFor(() => expect(requested(fetchMock, "/api/custodian-reconciliations").length).toBeGreaterThan(0));
    const query = requested(fetchMock, "/api/custodian-reconciliations")[0].searchParams;
    expect([query.get("safekeepingAccountId"), query.get("pageSize")]).toEqual([usd.id, "20"]);
    await waitFor(async () =>
      expect(await options("Run", form)).toEqual(["The newest run", "2026-11-24 15:00 · Agreed", "2026-11-23 15:00 · 1 break"]),
    );
    await chooseOption("Run", "2026-11-23 15:00 · 1 break", form);
    fireEvent.click(form.getByRole("button", { name: "Generate now" }));

    expect(await screen.findByRole("region", { name: "Run queued" })).toBeInTheDocument();
    expect(await sent(fetchMock, "POST")).toEqual({
      reportId: custodian.id,
      parameters: { safekeepingAccountId: usd.id, reconciliationId: older.id },
    });
  });

  it("says that an account has no run yet, and Generate is disabled", async () => {
    serve(user());

    await runReport("Custodian Reconciliation Report");
    const form = within(generateForm());
    await chooseOption("Safekeeping account", "NZD · Simulator Custody · SK-NZD", form);

    expect(await form.findByText("No reconciliation has been run for this account yet.")).toBeInTheDocument();
    expect(form.queryByLabelText("Run")).not.toBeInTheDocument();
    expect(form.getByRole("button", { name: "Generate now" })).toBeDisabled();
  });

  it("says that a firm has no safekeeping account, with no select", async () => {
    serve(user(), "/reports", undefined, []);

    await runReport("Custodian Reconciliation Report");

    const form = within(generateForm());
    expect(
      await form.findByText("Your firm has no safekeeping account. Holdings are not checked against a custodian."),
    ).toBeInTheDocument();
    expect(form.queryByLabelText("Safekeeping account")).not.toBeInTheDocument();
    expect(form.getByRole("button", { name: "Generate now" })).toBeDisabled();
  });

  it("shows a 400 at the form with the server's message", async () => {
    serve(user(), "/reports", () =>
      json({ errors: { safekeepingAccountId: ["No custodian reconciliation has been run for this account."] } }, 400),
    );

    await runReport("Custodian Reconciliation Report");
    const form = within(generateForm());
    await chooseOption("Safekeeping account", "USD · Simulator Custody · SK-USD", form);
    fireEvent.click(form.getByRole("button", { name: "Generate now" }));

    expect(await screen.findByText("No custodian reconciliation has been run for this account.")).toBeInTheDocument();
    expect(screen.queryByRole("region", { name: "Run queued" })).not.toBeInTheDocument();
  });

  it("schedules it daily at 17:30 for an active account, and sends no run", async () => {
    const { fetchMock } = serve(user(), "/reports/schedules");

    const form = within(await newSchedule("Custodian Reconciliation Report"));
    await waitFor(async () =>
      expect(await options("Safekeeping account", form)).toEqual([
        "Select a safekeeping account",
        "USD · Simulator Custody · SK-USD",
        "NZD · Simulator Custody · SK-NZD",
      ]),
    );
    expect(form.getByLabelText("Frequency")).toHaveTextContent("Daily");
    expect(form.getByLabelText("Time")).toHaveValue("17:30");
    expect(form.getByText("The daily reconciliation runs at 17:10 UTC. A later time prints the run of the same day.")).toBeInTheDocument();
    expect(form.queryByLabelText("Run")).not.toBeInTheDocument();
    expect(form.queryByLabelText("Include closed accounts")).not.toBeInTheDocument();
    expect(form.getByRole("button", { name: "Create schedule" })).toBeDisabled();
    await chooseOption("Safekeeping account", "USD · Simulator Custody · SK-USD", form);
    fireEvent.click(form.getByRole("button", { name: "Create schedule" }));

    expect(await screen.findByText("Schedule saved")).toBeInTheDocument();
    expect(await sent(fetchMock, "POST")).toEqual({
      reportId: custodian.id,
      parameters: { safekeepingAccountId: usd.id },
      cron: "30 17 * * *",
      isActive: true,
    });
  });

  it("keeps the inactive account a schedule was stored with when it is edited", async () => {
    serve(user(), "/reports/schedules");

    const table = await screen.findByRole("table", { name: "Schedules" });
    fireEvent.click(within(within(table).getByRole("row", { name: /Custodian Reconciliation Report/ })).getByRole("button", { name: "Edit" }));

    await waitFor(() =>
      expect(screen.getByLabelText("Safekeeping account")).toHaveTextContent("EUR · Simulator Custody · SK-EUR (inactive)"),
    );
    expect(screen.getByLabelText("Time")).toHaveValue("17:30");
  });

  it("names the account of a schedule in its row, for the firm", async () => {
    serve(user(), "/reports/schedules");

    const table = await screen.findByRole("table", { name: "Schedules" });
    const row = within(table).getByRole("row", { name: /Custodian Reconciliation Report/ });
    await waitFor(() =>
      expect(within(row).getAllByRole("cell").slice(0, 4).map((cell) => cell.textContent)).toEqual([
        "Custodian Reconciliation Report",
        "The firm",
        "every day at 17:30",
        "EUR · SK-EUR",
      ]),
    );
  });

  it("names the account of a run in History, and a chosen run", async () => {
    serve(user(), "/reports/history");

    await chooseOption("For", "The firm");
    const table = await screen.findByRole("table", { name: "History" });
    await waitFor(() =>
      expect(
        within(table)
          .getAllByRole("row")
          .slice(1)
          .map((row) => within(row).getAllByRole("cell")[4].textContent),
      ).toEqual(["USD · SK-USD", "USD · SK-USD, a chosen run", ""]),
    );
  });
});

describe("ReportsPage the Due Diligence Register (D132)", () => {
  const register = {
    id: "4c9e7b15-2a6d-4f83-b1c7-8e3f0d5a2acc",
    code: "due-diligence-register",
    name: "Due Diligence Register",
    function: "Every customer of the firm with the state of the due diligence record.",
    scope: "Tenant",
    allowedTriggers: ["manual", "scheduled"],
  };
  const registerSchedule = {
    id: "7d7d7d7d-0000-4000-8000-000000000001",
    reportId: register.id,
    reportName: register.name,
    parameters: {},
    cron: "0 2 1 7 *",
    isActive: true,
    rowVersion: "AAAAAAAAC9F=",
  };
  const runs = [
    {
      id: "8e8e8e8e-0000-4000-8000-000000000001",
      reportId: register.id,
      reportName: register.name,
      status: "Succeeded",
      triggerKind: "Manual",
      created: "2026-12-17T01:00:00Z",
      parameters: { to: "2026-06-30" },
    },
    {
      id: "8e8e8e8e-0000-4000-8000-000000000002",
      reportId: register.id,
      reportName: register.name,
      status: "Succeeded",
      triggerKind: "Scheduled",
      created: "2026-07-01T02:00:00Z",
      parameters: {},
    },
  ];

  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
  });

  afterEach(() => {
    vi.useRealTimers();
    vi.unstubAllGlobals();
  });

  function at(instant: string) {
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date(instant));
  }

  function serve(me: CurrentUser, path = "/reports", request: () => Response = () => json({ id: "eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee" }, 202)) {
    return renderReports(
      me,
      (url, method) => {
        const parsed = new URL(url, "http://localhost");
        const scope = parsed.searchParams.get("scope");
        if (method === "GET" && parsed.pathname === "/api/reports") {
          return json(scope === "Book" ? [adviserBalances] : scope === "Tenant" ? [register] : []);
        }
        if (method === "GET" && parsed.pathname === "/api/reports/schedules") {
          return json(scope === "Tenant" ? [registerSchedule] : []);
        }
        if (method === "GET" && parsed.pathname === "/api/reports/executions") {
          return json(scope === "Tenant" ? { items: runs, page: 1, pageSize: 20, totalCount: 2 } : { items: [], page: 1, pageSize: 20, totalCount: 0 });
        }
        if (method === "POST" && parsed.pathname === "/api/reports/request") {
          return request();
        }
        if (method === "POST" && parsed.pathname === "/api/reports/schedules") {
          return json({ id: "ssssssss-ssss-ssss-ssss-ssssssssssss" }, 201);
        }
        return new Response("", { status: 404 });
      },
      path,
    );
  }

  async function sent(fetchMock: ReturnType<typeof vi.fn>, method: string) {
    const request = fetchMock.mock.calls
      .map(([input]) => input)
      .find((input): input is Request => input instanceof Request && input.method === method);
    return JSON.parse(await request!.clone().text()) as unknown;
  }

  it("lists the report for a TenantAdmin, for the firm", async () => {
    serve(user());

    expect(await reportRows()).toEqual([
      ["Adviser Balances", adviserBalances.function, "An adviser's book", "Run"],
      ["Due Diligence Register", register.function, "The firm", "Run"],
    ]);
  });

  it("does not list it for an Adviser", async () => {
    serve(user({ role: "adviser", adviserId: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa" }));

    expect(await reportRows()).toEqual([["Adviser Balances", adviserBalances.function, "Run"]]);
  });

  it.each([
    ["2026-12-17T10:00:00Z", "2026-06-30", "2025-07-01", "2026-12-17"],
    ["2027-06-30T10:00:00Z", "2027-06-30", "2026-07-01", "2027-06-30"],
    ["2027-06-29T23:00:00Z", "2026-06-30", "2025-07-01", "2027-06-29"],
  ])("on %s opens at %s, says the year, offers no later day and sends to", async (now, to, from, today) => {
    at(now);
    const { fetchMock } = serve(user());

    await runReport("Due Diligence Register");
    const form = generateForm();
    const date = within(form).getByLabelText("Count the year that ends on");
    expect(date).toHaveValue(to);
    expect(date).toHaveAttribute("max", today);
    expect(within(form).getByText(`${from} to ${to}`)).toBeInTheDocument();
    expect(within(form).queryByLabelText("Customer")).not.toBeInTheDocument();
    expect(within(form).queryByLabelText("Adviser")).not.toBeInTheDocument();
    fireEvent.click(within(form).getByRole("button", { name: "Generate now" }));

    expect(await screen.findByRole("region", { name: "Run queued" })).toBeInTheDocument();
    expect(await sent(fetchMock, "POST")).toEqual({ reportId: register.id, parameters: { to } });
  });

  it("sends the day chosen, and says its year", async () => {
    at("2026-12-17T10:00:00Z");
    const { fetchMock } = serve(user());

    await runReport("Due Diligence Register");
    const form = generateForm();
    fireEvent.change(within(form).getByLabelText("Count the year that ends on"), { target: { value: "2026-03-31" } });
    expect(within(form).getByText("2025-04-01 to 2026-03-31")).toBeInTheDocument();
    fireEvent.click(within(form).getByRole("button", { name: "Generate now" }));

    expect(await screen.findByRole("region", { name: "Run queued" })).toBeInTheDocument();
    expect(await sent(fetchMock, "POST")).toEqual({ reportId: register.id, parameters: { to: "2026-03-31" } });
  });

  it("shows a 400 at the form with the server's message", async () => {
    serve(user(), "/reports", () => json({ errors: { to: ["to must be a day from 2000-01-01 to the current day."] } }, 400));

    await runReport("Due Diligence Register");
    fireEvent.click(within(generateForm()).getByRole("button", { name: "Generate now" }));

    expect(await screen.findByText("to must be a day from 2000-01-01 to the current day.")).toBeInTheDocument();
    expect(screen.queryByRole("region", { name: "Run queued" })).not.toBeInTheDocument();
  });

  it("schedules it yearly on 1 July at 02:00, with no parameter", async () => {
    const { fetchMock } = serve(user(), "/reports/schedules");

    const form = within(await newSchedule("Due Diligence Register"));
    expect(form.getByLabelText("Frequency")).toHaveTextContent("Yearly, on 1 July");
    expect(form.getByLabelText("Time")).toHaveValue("02:00");
    expect(form.getByText("Each run counts the year that ends on the day before it.")).toBeInTheDocument();
    expect(form.queryByLabelText("Include closed accounts")).not.toBeInTheDocument();
    expect(form.queryByLabelText("Period")).not.toBeInTheDocument();
    expect(form.queryByLabelText("Count the year that ends on")).not.toBeInTheDocument();
    fireEvent.click(form.getByRole("button", { name: "Create schedule" }));

    expect(await screen.findByText("Schedule saved")).toBeInTheDocument();
    expect(await sent(fetchMock, "POST")).toEqual({ reportId: register.id, parameters: {}, cron: "0 2 1 7 *", isActive: true });
  });

  it("offers the yearly frequency for this report only", async () => {
    serve(user(), "/reports/schedules");

    const form = within(await newSchedule("Adviser Balances"));
    await openSelect("Frequency", form);
    expect(screen.queryByRole("option", { name: "Yearly, on 1 July" })).not.toBeInTheDocument();
  });

  it("says the year of its schedule in its row, for the firm", async () => {
    serve(user(), "/reports/schedules");

    const table = await screen.findByRole("table", { name: "Schedules" });
    const row = within(table).getByRole("row", { name: /Due Diligence Register/ });
    await waitFor(() =>
      expect(within(row).getAllByRole("cell").slice(0, 4).map((cell) => cell.textContent)).toEqual([
        "Due Diligence Register",
        "The firm",
        "1 July at 02:00",
        "Year to the day before the run",
      ]),
    );
  });

  it("says the year of each run in History", async () => {
    serve(user(), "/reports/history");

    await chooseOption("For", "The firm");
    const table = await screen.findByRole("table", { name: "History" });
    await waitFor(() =>
      expect(
        within(table)
          .getAllByRole("row")
          .slice(1)
          .map((row) => within(row).getAllByRole("cell")[4].textContent),
      ).toEqual(["Year to 2026-06-30", "Year to the day before the run"]),
    );
  });
});

describe("ReportsPage the Pricing Error Report (adviser-portal-fund-pricing-errors PE37)", () => {
  const report = {
    id: "259619e7-bf90-40ae-be83-931f0a9a27fb",
    code: "pricing-error-report",
    name: "Pricing Error Report",
    function: "One pricing error of a managed fund.",
    scope: "Tenant",
    allowedTriggers: ["manual"],
  };
  const balanced = fund();
  const growth = fund({ id: "f0f0f0f0-0000-0000-0000-000000000002", name: "Example Growth Fund", status: "Closed", isActive: false });
  const errors = [
    errorSummary({ id: "e-1", status: "Proposed" }),
    errorSummary({ id: "e-2", status: "Applied", settled: true, firstDay: "2026-12-15", lastDay: "2026-12-15", dayCount: 1 }),
  ];
  const paged = (items: unknown[]) => json({ items, page: 1, pageSize: 100, totalCount: items.length });

  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  function serve({
    me = user(),
    path = "/reports",
    funds = [balanced, growth] as unknown[],
    of = errors as unknown[],
    request = () => json({ id: "eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee" }, 202),
  } = {}) {
    return renderReports(
      me,
      (url, method) => {
        const parsed = new URL(url, "http://localhost");
        const scope = parsed.searchParams.get("scope");
        const at = parsed.pathname.replace(/^\/api/, "");
        if (method === "POST") {
          return at === "/reports/request" ? request() : new Response("", { status: 404 });
        }
        if (at === "/reports") {
          return json(scope === "Tenant" ? [report] : scope === "Book" ? [adviserBalances] : []);
        }
        if (at === "/reports/executions") {
          const run = {
            id: "e3e3e3e3-0000-4000-8000-000000000001", reportId: report.id, reportName: report.name, status: "Succeeded", triggerKind: "Manual",
            created: "2026-12-29T02:05:00+00:00", parameters: { pricingErrorId: "e-1" },
          };
          return paged(scope === "Tenant" ? [run] : []);
        }
        if (at === "/managed-funds") {
          return paged(funds);
        }
        return /^\/managed-funds\/[^/]+\/pricing-errors$/.test(at) ? paged(of) : new Response("", { status: 404 });
      },
      path,
    );
  }

  const calls = (fetchMock: ReturnType<typeof vi.fn>, method: string) =>
    fetchMock.mock.calls.map(([input]) => input).filter((input): input is Request => input instanceof Request && input.method === method);
  const gets = (fetchMock: ReturnType<typeof vi.fn>, path: string) =>
    calls(fetchMock, "GET").map((request) => new URL(request.url)).filter((url) => url.pathname === `/api${path}`).map((url) => Object.fromEntries(url.searchParams));
  const names = async (label: string) => {
    await openSelect(label, within(generateForm()));
    const options = screen.getAllByRole("option").map((option) => option.textContent);
    fireEvent.keyDown(screen.getByRole("listbox"), { key: "Escape" });
    return options;
  };
  const generate = () => within(generateForm()).getByRole("button", { name: "Generate now" });

  it("is asked for with a fund, closed ones too, and one of its errors that is no draft", async () => {
    const { fetchMock } = serve();

    await runReport(report.name);
    await waitFor(async () => expect(await names("Fund")).toEqual(["Select a fund", fundName, "Example Growth Fund (closed)"]));
    expect(generate()).toBeDisabled();
    await chooseOption("Fund", fundName, within(generateForm()));
    await waitFor(async () =>
      expect(await names("Pricing error")).toEqual([
        "Select a pricing error", "2026-12-21 to 2026-12-22 · Proposed, waits for a second person", "2026-12-15 · Applied, settled",
      ]),
    );
    expect(gets(fetchMock, "/managed-funds")).toEqual([{ pageSize: "100" }]);
    expect(gets(fetchMock, `${F}/pricing-errors`)).toEqual([{ status: "Proposed,Approved,Applied,NotMaterial", pageSize: "100" }]);
    expect(generate()).toBeDisabled();
    expect(within(generateForm()).getByText("Each run prints the error as it is at that time. Ask again when more is known.")).toBeInTheDocument();
    await chooseOption("Pricing error", "2026-12-15 · Applied, settled", within(generateForm()));
    fireEvent.click(generate());

    expect(await screen.findByRole("region", { name: "Run queued" })).toBeInTheDocument();
    expect(JSON.parse(await calls(fetchMock, "POST")[0].clone().text())).toEqual({ reportId: report.id, parameters: { pricingErrorId: "e-2" } });
  });

  it("has the only fund of the firm chosen", async () => {
    serve({ funds: [balanced] });

    await runReport(report.name);
    expect(await within(generateForm()).findByLabelText("Pricing error")).toBeInTheDocument();
    expect(within(generateForm()).getByLabelText("Fund")).toHaveTextContent(fundName);
  });

  it("forgets the error when another fund is chosen", async () => {
    serve();

    await runReport(report.name);
    await within(generateForm()).findByLabelText("Fund");
    await chooseOption("Fund", fundName, within(generateForm()));
    await within(generateForm()).findByLabelText("Pricing error");
    await chooseOption("Pricing error", "2026-12-15 · Applied, settled", within(generateForm()));
    expect(generate()).toBeEnabled();
    await chooseOption("Fund", "Example Growth Fund (closed)", within(generateForm()));

    await waitFor(() => expect(generate()).toBeDisabled());
  });

  it("says that the firm has no fund, or that the fund has no error to report", async () => {
    serve({ funds: [] });
    await runReport(report.name);
    expect(await within(generateForm()).findByText("Your firm has no managed fund.")).toBeInTheDocument();
    expect(within(generateForm()).queryByLabelText("Fund")).not.toBeInTheDocument();
    cleanup();

    serve({ funds: [balanced], of: [] });
    await runReport(report.name);
    expect(await within(generateForm()).findByText("This fund has no pricing error to report. A draft has no report.")).toBeInTheDocument();
    expect(within(generateForm()).queryByLabelText("Pricing error")).not.toBeInTheDocument();
    expect(generate()).toBeDisabled();
  });

  it("shows a 400 at the form with the message of the server", async () => {
    serve({ funds: [balanced], request: () => json({ errors: { pricingErrorId: ["A draft has no report."] } }, 400) });

    await runReport(report.name);
    await within(generateForm()).findByLabelText("Pricing error");
    await chooseOption("Pricing error", "2026-12-15 · Applied, settled", within(generateForm()));
    fireEvent.click(generate());

    expect(await within(generateForm()).findByText("A draft has no report.")).toBeInTheDocument();
  });

  it("is not in the list of an Adviser", async () => {
    const { fetchMock } = serve({ me: user({ role: "adviser", adviserId: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa" }) });

    expect(await reportRows()).toEqual([["Adviser Balances", adviserBalances.function, "Run"]]);
    expect(gets(fetchMock, "/managed-funds")).toEqual([]);
  });

  it("is A pricing error in History", async () => {
    serve({ path: "/reports/history" });

    await chooseOption("For", "The firm");
    const table = await screen.findByRole("table", { name: "History" });
    expect(await within(table).findByText("A pricing error")).toBeInTheDocument();
  });
});
