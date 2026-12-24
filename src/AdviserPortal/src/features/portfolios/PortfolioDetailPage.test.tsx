import { configureStore } from "@reduxjs/toolkit";
import { fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { Provider } from "react-redux";
import { createMemoryRouter, RouterProvider } from "react-router";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { PortfolioDetailPage } from "@/features/portfolios/PortfolioDetailPage";
import { PortfolioEditPage } from "@/features/portfolios/PortfolioEditPage";
import { sessionSlice, setCurrentUser, type CurrentUser } from "@/features/session/sessionSlice";
import { api } from "@/shared/api/api";
import { pickOption } from "@/test/chooseOption";
import { fieldRows, formActions, notStandard } from "@/test/fieldWidths";

const portfolioId = "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb";
const accountId = "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa";
const vti = "cccccccc-cccc-cccc-cccc-cccccccccccc";
const fph = "dddddddd-dddd-dddd-dddd-dddddddddddd";
const spy = "eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee";

const portfolio = {
  id: portfolioId,
  tenantId: "22222222-2222-2222-2222-222222222222",
  name: "Balanced Growth",
  baseCurrency: "NZD",
  isActive: true,
  driftAbsolute: 1,
  driftRelative: 5,
  minimumTrade: 100,
  cashResidualPercent: 1,
  rowVersion: "AAAA",
  lines: [
    { instrumentId: vti, symbol: "VTI", name: "Vanguard", targetWeight: 60, sortOrder: 0, assetCategories: [{ category: "InternationalEquities", percent: 100 }] },
    { instrumentId: fph, symbol: "FPH", name: "Fisher", targetWeight: 40, sortOrder: 1, assetCategories: [] },
  ],
  description: null,
  objective: null,
  suitedProfiles: [],
  purposeStatedAt: null,
  purposeStatedBy: null,
  assetMix: { categories: [{ category: "InternationalEquities", share: 60 }], notCategorised: 40, growthShare: null },
};

const instruments = {
  items: [
    { id: vti, tenantId: portfolio.tenantId, symbol: "VTI", name: "Vanguard", quoteCurrency: "USD", isActive: true, rowVersion: "AAAA" },
    { id: fph, tenantId: portfolio.tenantId, symbol: "FPH", name: "Fisher", quoteCurrency: "NZD", isActive: true, rowVersion: "AAAA" },
    { id: spy, tenantId: portfolio.tenantId, symbol: "SPY", name: "S&P 500", quoteCurrency: "USD", isActive: true, rowVersion: "AAAA" },
  ],
  page: 1,
  pageSize: 100,
  totalCount: 3,
};

const brokerageAccount = {
  id: accountId,
  tenantId: portfolio.tenantId,
  customerId: "eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee",
  name: "Growth account",
  type: "Brokerage",
  currency: "NZD",
  cashBalance: 1000,
  status: "Open",
  isActive: true,
  rowVersion: "BBBB",
};

function user(): CurrentUser {
  return {
    id: "11111111-1111-1111-1111-111111111111",
    name: "Pat Admin",
    email: "pat@north.example",
    role: "tenantAdmin",
    status: "active",
    tenantId: portfolio.tenantId,
    tenantCode: "north-advisory",
    adviserId: null,
    rowVersion: "AAAA",
  };
}

function renderDetail(options?: {
  assigned?: boolean;
  putStatus?: number;
  putBody?: unknown;
  disableStatus?: number;
  disableBody?: unknown;
  inactive?: boolean;
  missing?: boolean;
  /** The address opened: the page of the portfolio, or its edit form (page structure PS31). */
  path?: string;
  /** The lines of the portfolio, in place of VTI and FPH. */
  lines?: unknown[];
}) {
  const store = configureStore({
    reducer: {
      session: sessionSlice.reducer,
      [api.reducerPath]: api.reducer,
    },
    middleware: (getDefault) => getDefault().concat(api.middleware),
  });
  store.dispatch(setCurrentUser(user()));

  const fetchMock = vi.mocked(fetch);
  let disabled = false;
  fetchMock.mockImplementation(async (input) => {
    const url = typeof input === "string" ? input : input instanceof Request ? input.url : String(input);
    const method = input instanceof Request ? input.method : "GET";
    const path = new URL(url, "http://localhost:3000").pathname;
    if (path === `/api/portfolios/${portfolioId}` && method === "GET") {
      if (options?.missing) {
        return new Response("", { status: 404 });
      }
      return new Response(JSON.stringify({ ...portfolio, lines: options?.lines ?? portfolio.lines, isActive: options?.inactive ? false : !disabled }), {
        status: 200,
        headers: { "Content-Type": "application/json" },
      });
    }
    if (path === `/api/portfolios/${portfolioId}/rebalance` && method === "POST") {
      return new Response(
        JSON.stringify({ jobId: "job-1", accounts: [{ accountId, handle: "handle-1" }] }),
        { status: 202, headers: { "Content-Type": "application/json" } },
      );
    }
    if (path === `/api/portfolios/${portfolioId}/disable` && method === "POST") {
      if (options?.disableStatus) {
        return new Response(JSON.stringify(options.disableBody ?? {}), {
          status: options.disableStatus,
          headers: { "Content-Type": "application/json" },
        });
      }
      disabled = true;
      return new Response(null, { status: 204 });
    }
    if (path === "/api/instruments" && method === "GET") {
      return new Response(JSON.stringify(instruments), { status: 200, headers: { "Content-Type": "application/json" } });
    }
    if (path === "/api/accounts" && method === "GET") {
      const type = new URL(url, "http://localhost:3000").searchParams.get("type");
      const items = options?.assigned && type === "Brokerage" ? [brokerageAccount] : [];
      return new Response(JSON.stringify({ items, page: 1, pageSize: 100, totalCount: items.length }), {
        status: 200,
        headers: { "Content-Type": "application/json" },
      });
    }
    if (path === `/api/accounts/${accountId}/portfolio` && method === "GET") {
      return new Response(
        JSON.stringify({
          accountId,
          portfolioId,
          status: "Active",
          rebalance: {
            id: "12121212-0000-0000-0000-000000000001",
            status: "Proposed",
            failure: null,
            proposedAt: "2026-11-23T02:10:00Z",
            endedAt: null,
          },
        }),
        { status: 200, headers: { "Content-Type": "application/json" } },
      );
    }
    if (path === `/api/portfolios/${portfolioId}` && method === "PUT") {
      return new Response(options?.putBody ? JSON.stringify(options.putBody) : null, {
        status: options?.putStatus ?? 204,
        headers: options?.putBody ? { "Content-Type": "application/json" } : undefined,
      });
    }
    return new Response("", { status: 404 });
  });

  const router = createMemoryRouter(
    [
      { path: "/portfolios/:id", element: <PortfolioDetailPage /> },
      { path: "/portfolios/:id/edit", element: <PortfolioEditPage /> },
    ],
    { initialEntries: [options?.path ?? `/portfolios/${portfolioId}`] },
  );
  render(
    <Provider store={store}>
      <RouterProvider router={router} />
    </Provider>,
  );
  return { fetchMock, router };
}

const editPath = `/portfolios/${portfolioId}/edit`;

const sharedProblem = {
  type: "https://tools.ietf.org/html/rfc9110#section-15.5.10",
  title: "Portfolio is shared",
  status: 409,
  detail: "This portfolio is assigned to accounts outside your book. Ask a TenantAdmin to change or disable it.",
  code: "portfolio_shared",
};

const staleProblem = {
  type: "https://tools.ietf.org/html/rfc9110#section-15.5.10",
  title: "Conflict",
  status: 409,
  code: "stale_row_version",
};

function portfolioGets(fetchMock: ReturnType<typeof vi.mocked<typeof fetch>>) {
  return fetchMock.mock.calls.filter(([input]) => {
    const request = input instanceof Request ? input : null;
    return request?.method === "GET" && new URL(request.url).pathname === `/api/portfolios/${portfolioId}`;
  }).length;
}

function putRequest(fetchMock: ReturnType<typeof vi.mocked<typeof fetch>>) {
  const call = fetchMock.mock.calls.find(([input]) => input instanceof Request && input.method === "PUT");
  return call?.[0] as Request | undefined;
}

describe("the page of a portfolio is read, with its form at /edit (adviser-portal-page-structure PS31)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
    vi.stubGlobal("confirm", vi.fn(() => true));
  });

  it("shows the base currency, the status and the target lines as a table, with Edit and Disable and no field", async () => {
    renderDetail();

    expect(await screen.findByRole("heading", { level: 1, name: "Balanced Growth" })).toBeInTheDocument();
    const lines = await screen.findByRole("table", { name: "Target lines" });
    expect(within(lines).getAllByRole("columnheader").map((cell) => cell.textContent)).toEqual(["Instrument", "Weight", "Asset category"]);
    await waitFor(() =>
      expect(
        within(lines)
          .getAllByRole("row")
          .slice(1)
          .map((row) => within(row).getAllByRole("cell").map((cell) => cell.textContent)),
      ).toEqual([
        ["VTI", "60", "International equities"],
        ["FPH", "40", "Not categorised"],
      ]),
    );
    expect(screen.getByRole("link", { name: "Edit" })).toHaveAttribute("href", editPath);
    expect(screen.getByRole("button", { name: "Disable" })).toBeInTheDocument();
    expect(screen.queryByRole("textbox")).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Save" })).not.toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Assigned accounts" })).toBeInTheDocument();
  });

  it("opens the form of the name and the target lines at /edit, and returns to the page after Save", async () => {
    const { router } = renderDetail({ path: editPath });

    expect(await screen.findByRole("heading", { level: 1, name: "Edit portfolio" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Back to the portfolio" })).toHaveAttribute("href", `/portfolios/${portfolioId}`);
    expect(await screen.findByLabelText("Name")).toHaveValue("Balanced Growth");
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    await waitFor(() => expect(router.state.location.pathname).toBe(`/portfolios/${portfolioId}`));
    expect(await screen.findByRole("table", { name: "Target lines" })).toBeInTheDocument();
  });

  it("says on the page that proposals are queued when a saved change of weights queues them", async () => {
    renderDetail({ path: editPath, assigned: true, putStatus: 202, putBody: { jobId: "job-1", accounts: [] } });

    const weight = (await screen.findAllByLabelText("Weight"))[0];
    fireEvent.change(weight, { target: { value: "50" } });
    fireEvent.change(screen.getAllByLabelText("Weight")[1], { target: { value: "50" } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    expect(await screen.findByText("Proposals queued.")).toBeInTheDocument();
    expect(screen.getByRole("table", { name: "Target lines" })).toBeInTheDocument();
  });
});

describe("PortfolioDetailPage edit", () => {
  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
    vi.stubGlobal("confirm", vi.fn(() => true));
    vi.stubGlobal("location", {
      origin: "http://localhost:3000",
      pathname: `/portfolios/${portfolioId}`,
      search: "",
      href: `http://localhost:3000/portfolios/${portfolioId}`,
      assign: vi.fn(),
    });
  });

  it("gives the name and the instrument long fields and the weight a short one, a line its row and the form its action (adviser-portal-control-widths CW2, CW4, CW5)", async () => {
    renderDetail({ path: editPath });

    const form = (await screen.findByRole("button", { name: "Save" })).closest("form") as HTMLElement;
    expect(notStandard(form)).toEqual({ Name: "long", Instrument: "long", Weight: "short" });
    expect(fieldRows(form).every((row) => row[0] === "Instrument" && row[1] === "Weight")).toBe(true);
    expect(fieldRows(form).length).toBeGreaterThan(0);
    expect(formActions(form)).toEqual([["Save"]]);
  });
  it("saves unchanged weights without a confirm and without base currency", async () => {
    const { fetchMock } = renderDetail({ path: editPath });

    expect(await screen.findByRole("heading", { name: "Edit portfolio" })).toBeInTheDocument();
    expect(screen.queryByLabelText("Base currency")).not.toBeInTheDocument();
    fireEvent.click(await screen.findByRole("button", { name: "Save" }));

    const request = await vi.waitFor(() => {
      const found = putRequest(fetchMock);
      expect(found).toBeDefined();
      return found!;
    });
    expect(window.confirm).not.toHaveBeenCalled();
    expect(new URL(request.url).pathname).toBe(`/api/portfolios/${portfolioId}`);
    expect(request.headers.get("X-MyWealth-Request")).toBe("1");
    expect(request.headers.get("Authorization")).toBeNull();
    expect(JSON.parse(await request.clone().text())).toEqual({
      rowVersion: "AAAA",
      name: "Balanced Growth",
      lines: [
        { instrumentId: vti, targetWeight: 60 },
        { instrumentId: fph, targetWeight: 40 },
      ],
    });
    expect(screen.queryByText("Rebalance queued.")).not.toBeInTheDocument();
  });

  it("adds a line and posts the new instrument and weight", async () => {
    const { fetchMock } = renderDetail({ path: editPath });

    expect(await screen.findByRole("heading", { name: "Edit portfolio" })).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Add line" }));
    const instrumentFields = screen.getAllByLabelText("Instrument");
    const weights = screen.getAllByLabelText("Weight");
    expect(instrumentFields).toHaveLength(3);
    fireEvent.change(weights[0], { target: { value: "50" } });
    fireEvent.change(weights[1], { target: { value: "30" } });
    fireEvent.click(instrumentFields[2]);
    await pickOption("SPY");
    fireEvent.change(weights[2], { target: { value: "20" } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    const request = await vi.waitFor(() => {
      const found = putRequest(fetchMock);
      expect(found).toBeDefined();
      return found!;
    });
    expect(JSON.parse(await request.clone().text())).toMatchObject({
      lines: [
        { instrumentId: vti, targetWeight: 50 },
        { instrumentId: fph, targetWeight: 30 },
        { instrumentId: spy, targetWeight: 20 },
      ],
    });
  });

  it("removes a line and posts the remaining weight", async () => {
    const { fetchMock } = renderDetail({ path: editPath });

    expect(await screen.findByRole("heading", { name: "Edit portfolio" })).toBeInTheDocument();
    const removeButtons = screen.getAllByRole("button", { name: "Remove line" });
    fireEvent.click(removeButtons[1]);
    const weights = screen.getAllByLabelText("Weight");
    expect(weights).toHaveLength(1);
    fireEvent.change(weights[0], { target: { value: "100" } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    const request = await vi.waitFor(() => {
      const found = putRequest(fetchMock);
      expect(found).toBeDefined();
      return found!;
    });
    expect(JSON.parse(await request.clone().text())).toMatchObject({
      lines: [{ instrumentId: vti, targetWeight: 100 }],
    });
    expect(screen.queryByRole("button", { name: "Remove line" })).not.toBeInTheDocument();
  });

  it("confirms a weight change when an account is assigned and shows the queued proposals (P20)", async () => {
    const { fetchMock } = renderDetail({ path: editPath,
      assigned: true,
      putStatus: 202,
      putBody: {
        jobId: "job-1",
        accounts: [{ accountId, handle: "handle-1" }],
      },
    });

    expect(await screen.findByRole("heading", { name: "Edit portfolio" })).toBeInTheDocument();
    const weights = await screen.findAllByLabelText("Weight");
    fireEvent.change(weights[0], { target: { value: "70" } });
    fireEvent.change(weights[1], { target: { value: "30" } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    expect(window.confirm).toHaveBeenCalledWith(
      "This will propose a rebalance for every account assigned to this portfolio. Nothing is traded until each proposal is confirmed. Continue?",
    );
    const request = await vi.waitFor(() => {
      const found = putRequest(fetchMock);
      expect(found).toBeDefined();
      return found!;
    });
    expect(JSON.parse(await request.clone().text())).toMatchObject({
      lines: [
        { instrumentId: vti, targetWeight: 70 },
        { instrumentId: fph, targetWeight: 30 },
      ],
    });
    expect(await screen.findByText("Proposals queued.")).toBeInTheDocument();
  });

  it("does not save when the weight-change confirm is cancelled", async () => {
    vi.stubGlobal("confirm", vi.fn(() => false));
    const { fetchMock } = renderDetail({ path: editPath, assigned: true });

    expect(await screen.findByRole("heading", { name: "Edit portfolio" })).toBeInTheDocument();
    const weights = await screen.findAllByLabelText("Weight");
    fireEvent.change(weights[0], { target: { value: "70" } });
    fireEvent.change(weights[1], { target: { value: "30" } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    expect(window.confirm).toHaveBeenCalled();
    expect(putRequest(fetchMock)).toBeUndefined();
  });

  it("disables the portfolio with the row version only", async () => {
    const { fetchMock } = renderDetail();

    fireEvent.click(await screen.findByRole("button", { name: "Disable" }));

    const request = await vi.waitFor(() => {
      const found = fetchMock.mock.calls
        .map(([input]) => input)
        .find((input): input is Request => input instanceof Request && input.method === "POST");
      expect(found).toBeDefined();
      return found!;
    });
    expect(new URL(request.url).pathname).toBe(`/api/portfolios/${portfolioId}/disable`);
    expect(request.headers.get("X-MyWealth-Request")).toBe("1");
    expect(request.headers.get("Authorization")).toBeNull();
    expect(JSON.parse(await request.clone().text())).toEqual({ rowVersion: "AAAA" });
    expect(await screen.findByText("Inactive")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Disable" })).not.toBeInTheDocument();
  });

  it("does not offer Disable on an inactive portfolio", async () => {
    renderDetail({ inactive: true });

    expect(await screen.findByRole("heading", { name: "Balanced Growth" })).toBeInTheDocument();
    expect(screen.getByText("Inactive")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Disable" })).not.toBeInTheDocument();
  });

  it("shows the status as a status badge with its tone (adviser-portal-page-pass PP2, PP3)", async () => {
    renderDetail();
    expect(await screen.findByText("Active")).toHaveAttribute("data-tone", "done");
  });

  it("shows Inactive as a status badge of tone neutral (adviser-portal-page-pass PP2, PP3)", async () => {
    renderDetail({ inactive: true });
    expect(await screen.findByText("Inactive")).toHaveAttribute("data-tone", "neutral");
  });

  it("says when no accounts are assigned", async () => {
    renderDetail();

    expect(await screen.findByText("No accounts are assigned to this portfolio.")).toBeInTheDocument();
  });

  it("lists an assigned account with its rebalance and queues proposals (P20)", async () => {
    const { fetchMock } = renderDetail({ assigned: true });

    expect(await screen.findByRole("link", { name: "Growth account" })).toHaveAttribute("href", `/accounts/${accountId}`);
    // P20: the account's newest rebalance, linked to its page.
    expect(screen.getByRole("link", { name: "Waiting for confirmation" })).toHaveAttribute(
      "href", "/rebalances/12121212-0000-0000-0000-000000000001");
    fireEvent.click(screen.getByRole("button", { name: "Rebalance accounts" }));

    const request = await vi.waitFor(() => {
      const found = fetchMock.mock.calls
        .map(([input]) => input)
        .find((input): input is Request => input instanceof Request && input.method === "POST" && input.url.includes("/rebalance"));
      expect(found).toBeDefined();
      return found!;
    });
    expect(new URL(request.url).pathname).toBe(`/api/portfolios/${portfolioId}/rebalance`);
    expect(request.headers.get("X-MyWealth-Request")).toBe("1");
    expect(await screen.findByText("Proposals queued.")).toBeInTheDocument();
  });

  it("shows the server detail when an update is refused as portfolio_shared and keeps the edits", async () => {
    const { fetchMock } = renderDetail({ path: editPath, putStatus: 409, putBody: sharedProblem });

    const nameInput = await screen.findByLabelText("Name");
    fireEvent.change(nameInput, { target: { value: "Renamed" } });
    const getsBefore = portfolioGets(fetchMock);
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    expect(await screen.findByText(sharedProblem.detail)).toBeInTheDocument();
    expect(screen.queryByText("This row changed. Reload and try again.")).not.toBeInTheDocument();
    expect(screen.getByLabelText("Name")).toHaveValue("Renamed");
    expect(portfolioGets(fetchMock)).toBe(getsBefore);
  });

  it("shows the server detail when a disable is refused as portfolio_shared", async () => {
    const { fetchMock } = renderDetail({ disableStatus: 409, disableBody: sharedProblem });

    fireEvent.click(await screen.findByRole("button", { name: "Disable" }));
    const getsBefore = portfolioGets(fetchMock);

    expect(await screen.findByText(sharedProblem.detail)).toBeInTheDocument();
    expect(screen.queryByText("This row changed. Reload and try again.")).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Disable" })).toBeInTheDocument();
    expect(portfolioGets(fetchMock)).toBe(getsBefore);
  });

  it("shows the conflict notice and reloads on stale_row_version", async () => {
    const { fetchMock } = renderDetail({ path: editPath, putStatus: 409, putBody: staleProblem });

    expect(await screen.findByRole("heading", { name: "Edit portfolio" })).toBeInTheDocument();
    const getsBefore = portfolioGets(fetchMock);
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    expect(await screen.findByText("This row changed. Reload and try again.")).toBeInTheDocument();
    await vi.waitFor(() => expect(portfolioGets(fetchMock)).toBeGreaterThan(getsBefore));
  });

  it("shows the server detail for a 409 with a code the page does not know", async () => {
    renderDetail({ path: editPath, putStatus: 409, putBody: { ...sharedProblem, code: "some_future_code", detail: "Something else." } });

    expect(await screen.findByRole("heading", { name: "Edit portfolio" })).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    expect(await screen.findByText("Something else.")).toBeInTheDocument();
    expect(screen.queryByText("This row changed. Reload and try again.")).not.toBeInTheDocument();
  });

  it("shows Not found for an unknown portfolio", async () => {
    renderDetail({ missing: true });

    expect(await screen.findByText("Not found")).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
  });
});

describe("the lines of a portfolio name their instrument from the line (names-not-ids B7)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
  });

  it("shows the symbol of a line whose instrument the catalog read does not list, and reads no catalog", async () => {
    const retired = "abababab-abab-abab-abab-abababababab";
    const { fetchMock } = renderDetail({
      lines: [
        { instrumentId: vti, symbol: "VTI", name: "Vanguard", targetWeight: 60, sortOrder: 0, assetCategories: [] },
        { instrumentId: retired, symbol: "OLD", name: "Old Fund", targetWeight: 40, sortOrder: 1, assetCategories: [] },
      ],
    });

    const lines = await screen.findByRole("table", { name: "Target lines" });
    await waitFor(() =>
      expect(
        within(lines)
          .getAllByRole("row")
          .slice(1)
          .map((row) => within(row).getAllByRole("cell").map((cell) => cell.textContent)),
      ).toEqual([
        ["VTI", "60", "Not categorised"],
        ["OLD", "40", "Not categorised"],
      ]),
    );
    const paths = fetchMock.mock.calls.map(([input]) => new URL((input as Request).url).pathname);
    expect(paths).not.toContain("/api/instruments");
  });
});
