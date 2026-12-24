import { configureStore } from "@reduxjs/toolkit";
import { fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { Provider } from "react-redux";
import { createMemoryRouter, RouterProvider } from "react-router";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { PortfolioDetailPage } from "@/features/portfolios/PortfolioDetailPage";
import { PortfolioPurposePage } from "@/features/portfolios/PortfolioPurposePage";
import { sessionSlice, setCurrentUser } from "@/features/session/sessionSlice";
import { api } from "@/shared/api/api";
import { formatInstant } from "@/shared/time/instant";
import { formActions, notStandard } from "@/test/fieldWidths";

const portfolioId = "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb";
const tenantId = "22222222-2222-2222-2222-222222222222";
const statedAt = "2026-12-23T02:10:00Z";

/** The worked example of portfolio-purpose §1.1, with a name that has left the firm's list. */
const stated = {
  id: portfolioId,
  tenantId,
  name: "Balanced model",
  baseCurrency: "NZD",
  isActive: true,
  driftAbsolute: 1,
  driftRelative: 5,
  minimumTrade: 100,
  cashResidualPercent: 1,
  rowVersion: "AAAA",
  description: "A mix of shares and bonds.",
  objective: "Moderate growth over ten years or more.",
  suitedProfiles: [
    { name: "Balanced", onList: true },
    { name: "Growth", onList: true },
    { name: "Steady", onList: false },
  ],
  purposeStatedAt: statedAt,
  purposeStatedBy: { id: "eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee", name: "Alex Adviser" },
  assetMix: {
    categories: [
      { category: "CashAndCashEquivalents", share: 1.5 },
      { category: "NewZealandFixedInterest", share: 33.3333 },
      { category: "AustralasianEquities", share: 22.505 },
      { category: "InternationalEquities", share: 35.5 },
      { category: "ListedProperty", share: 1.5 },
      { category: "Other", share: 6 },
    ],
    notCategorised: 0,
    growthShare: 59.505,
  },
  lines: [
    {
      instrumentId: "cccccccc-cccc-cccc-cccc-cccccccccccc", symbol: "AIA", name: "Airport", targetWeight: 15, sortOrder: 0,
      assetCategories: [{ category: "AustralasianEquities", percent: 100 }],
    },
    {
      instrumentId: "dddddddd-dddd-dddd-dddd-dddddddddddd", symbol: "BAL", name: "Balanced Fund", targetWeight: 85, sortOrder: 1,
      assetCategories: [{ category: "InternationalEquities", percent: 60 }, { category: "Other", percent: 40 }],
    },
  ],
};

const nothing = {
  ...stated,
  description: null,
  objective: null,
  suitedProfiles: [],
  purposeStatedAt: null,
  purposeStatedBy: null,
  assetMix: { categories: [{ category: "AustralasianEquities", share: 15 }], notCategorised: 85, growthShare: null },
  lines: [stated.lines[0], { ...stated.lines[1], assetCategories: [] }],
};

const questionnaire = {
  profiles: [
    { name: "Conservative", description: "Small falls in value matter more than growth.", scoreFrom: 0 },
    { name: "Balanced", description: null, scoreFrom: 10 },
    { name: "Growth", description: "Growth matters more than falls in value.", scoreFrom: 20 },
  ],
};

function json(body: unknown, status = 200) {
  return new Response(JSON.stringify(body), { status, headers: { "Content-Type": "application/json" } });
}

function renderAt(path: string, options?: { portfolio?: unknown; put?: () => Response; questionnaire?: () => Response }) {
  const store = configureStore({
    reducer: { session: sessionSlice.reducer, [api.reducerPath]: api.reducer },
    middleware: (getDefault) => getDefault().concat(api.middleware),
  });
  store.dispatch(
    setCurrentUser({
      id: "11111111-1111-1111-1111-111111111111", name: "Ann Adviser", email: "ann@north.example", role: "adviser",
      status: "active", tenantId, tenantCode: "north-advisory", adviserId: null, rowVersion: "AAAA",
    }),
  );
  const fetchMock = vi.mocked(fetch);
  fetchMock.mockImplementation(async (input) => {
    const request = input as Request;
    const { pathname } = new URL(request.url);
    if (pathname === `/api/portfolios/${portfolioId}/purpose` && request.method === "PUT") {
      return options?.put?.() ?? new Response(null, { status: 204 });
    }
    if (pathname === `/api/portfolios/${portfolioId}`) {
      return json(options?.portfolio ?? stated);
    }
    if (pathname === `/api/tenants/${tenantId}/risk-questionnaire`) {
      return options?.questionnaire?.() ?? json(questionnaire);
    }
    if (pathname === "/api/accounts") {
      return json({ items: [], page: 1, pageSize: 100, totalCount: 0 });
    }
    return new Response("", { status: 404 });
  });
  const router = createMemoryRouter(
    [
      { path: "/portfolios/:id", element: <PortfolioDetailPage /> },
      { path: "/portfolios/:id/purpose", element: <PortfolioPurposePage /> },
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

const pagePath = `/portfolios/${portfolioId}`;
const formPath = `${pagePath}/purpose`;

function requests(fetchMock: ReturnType<typeof vi.mocked<typeof fetch>>, method: string, path: string) {
  return fetchMock.mock.calls
    .map(([input]) => input as Request)
    .filter((request) => request.method === method && new URL(request.url).pathname === path);
}

/** The value beside a label of the block "What it is for". */
function statement(label: string) {
  return screen.getByText(label, { selector: "dt" }).nextElementSibling?.textContent;
}

function cells(table: HTMLElement) {
  return within(table).getAllByRole("row").slice(1)
    .map((row) => within(row).getAllByRole("cell").map((cell) => cell.textContent));
}

beforeEach(() => {
  sessionStorage.clear();
  vi.stubGlobal("fetch", vi.fn());
  vi.stubGlobal("confirm", vi.fn(() => true));
});

describe("what a portfolio is for on its page (adviser-portal-portfolios P21)", () => {
  it("shows the three statements above the target lines, a name off the list as such, and when and by whom it was stated", async () => {
    renderAt(pagePath);

    const heading = await screen.findByRole("heading", { name: "What it is for" });
    expect(statement("Description")).toBe("A mix of shares and bonds.");
    expect(statement("Investment objective")).toBe("Moderate growth over ten years or more.");
    expect(statement("Suits risk profiles")).toBe("Balanced, Growth, Steady (no longer on the firm's list)");
    expect(screen.getByText(`Stated ${formatInstant(statedAt)} by Alex Adviser`)).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Edit what it is for" })).toHaveAttribute("href", formPath);
    const lines = screen.getByRole("heading", { name: "Target lines" });
    expect(heading.compareDocumentPosition(lines) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it.each([
    ["the name of a SystemAdmin, who has no id", { id: null, name: "Sam System" }, " by Sam System"],
    ["the time alone for a purpose that names nobody", null, ""],
  ])("shows %s", async (_, purposeStatedBy, by) => {
    renderAt(pagePath, { portfolio: { ...stated, purposeStatedBy } });

    expect(await screen.findByText(`Stated ${formatInstant(statedAt)}${by}`)).toBeInTheDocument();
  });

  it("says Not stated for each part, and no time, while nothing was stated", async () => {
    renderAt(pagePath, { portfolio: nothing });

    await screen.findByRole("heading", { name: "What it is for" });
    expect(["Description", "Investment objective", "Suits risk profiles"].map(statement)).toEqual(["Not stated", "Not stated", "Not stated"]);
    expect(screen.queryByText(/^Stated /)).not.toBeInTheDocument();
  });
});

describe("the asset mix of a portfolio on its page (P22)", () => {
  it("shows each share with up to 2 decimals, the growth assets and the category of each line", async () => {
    renderAt(pagePath);

    expect(cells(await screen.findByRole("table", { name: "Asset mix" }))).toEqual([
      ["Cash and cash equivalents", "1.5"],
      ["New Zealand fixed interest", "33.33"],
      ["Australasian equities", "22.51"],
      ["International equities", "35.5"],
      ["Listed property", "1.5"],
      ["Other", "6"],
    ]);
    expect(screen.getByText("Growth assets: 59.51%")).toBeInTheDocument();
    expect(
      screen.getByText("Growth assets are equities and property. The shares are of the target weights, not of what an account holds."),
    ).toBeInTheDocument();
    expect(cells(screen.getByRole("table", { name: "Target lines" }))).toEqual([
      ["AIA", "15", "Australasian equities"],
      ["BAL", "85", "Several (2)"],
    ]);
  });

  it("shows what is not categorised, and says that the growth assets are not known", async () => {
    renderAt(pagePath, { portfolio: nothing });

    expect(cells(await screen.findByRole("table", { name: "Asset mix" }))).toEqual([
      ["Australasian equities", "15"],
      ["Not categorised", "85"],
    ]);
    expect(screen.getByText("Growth assets: not known. Some instruments have no asset category.")).toBeInTheDocument();
    expect(cells(screen.getByRole("table", { name: "Target lines" }))[1]).toEqual(["BAL", "85", "Not categorised"]);
  });
});

describe("the form of what a portfolio is for (P23, P24)", () => {
  it("offers the firm's profiles in its order with their descriptions, and names one that left the list", async () => {
    renderAt(formPath);

    expect(await screen.findByLabelText("Description")).toHaveValue("A mix of shares and bonds.");
    expect(screen.getByLabelText("Investment objective")).toHaveValue("Moderate growth over ten years or more.");
    const boxes = screen.getAllByRole("checkbox") as HTMLInputElement[];
    expect(boxes.map((box) => [box.labels?.[0].textContent, box.checked])).toEqual([
      ["Conservative", false],
      ["Balanced", true],
      ["Growth", true],
    ]);
    expect(boxes[0]).toHaveAccessibleDescription("Small falls in value matter more than growth.");
    expect(screen.getByText("Steady").textContent).toBe("Steady (no longer on the firm's list; it is removed when you save)");
    expect(
      screen.getByText("This is your firm's statement about the portfolio. It changes no account and proposes no rebalance."),
    ).toBeInTheDocument();
    // A firm wrote these for its own people until customer-portal-advice.
    expect(screen.getByText("A customer reads the description and the objective when this portfolio is recommended to them.")).toBeInTheDocument();
    const form = screen.getByRole("button", { name: "Save" }).closest("form") as HTMLElement;
    expect(notStandard(form)).toEqual({ Description: "full", "Investment objective": "full" });
    expect(formActions(form)).toEqual([["Save"]]);
  });

  it("sends the three with the rowVersion and no name off the list, asks nothing, and returns to the page", async () => {
    const { fetchMock, router } = renderAt(formPath);

    fireEvent.change(await screen.findByLabelText("Description"), { target: { value: "  " } });
    fireEvent.change(screen.getByLabelText("Investment objective"), { target: { value: " High growth. " } });
    fireEvent.click(screen.getByLabelText("Growth"));
    fireEvent.click(screen.getByLabelText("Conservative"));
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    await waitFor(() => expect(router.state.location.pathname).toBe(pagePath));
    const [request] = requests(fetchMock, "PUT", `/api${formPath}`);
    expect(JSON.parse(await request.clone().text())).toEqual({
      description: null,
      objective: "High growth.",
      suitedProfiles: ["Conservative", "Balanced"],
      rowVersion: "AAAA",
    });
    expect(window.confirm).not.toHaveBeenCalled();
  });

  it("shows the conflict notice, reads the portfolio again and keeps what was typed for a stale rowVersion", async () => {
    const { fetchMock, router } = renderAt(formPath, {
      put: () => json({ title: "Conflict", status: 409, code: "stale_row_version" }, 409),
    });

    fireEvent.change(await screen.findByLabelText("Description"), { target: { value: "Typed." } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    expect(await screen.findByText("This row changed. Reload and try again.")).toBeInTheDocument();
    await waitFor(() => expect(requests(fetchMock, "GET", `/api${pagePath}`)).toHaveLength(2));
    expect(screen.getByLabelText("Description")).toHaveValue("Typed.");
    expect(router.state.location.pathname).toBe(formPath);
  });

  it("shows the detail of a shared portfolio and keeps what was typed", async () => {
    const detail = "This portfolio is assigned to accounts outside your book. Ask a TenantAdmin to change or disable it.";
    const { fetchMock } = renderAt(formPath, {
      put: () => json({ title: "Portfolio is shared", status: 409, detail, code: "portfolio_shared" }, 409),
    });

    fireEvent.change(await screen.findByLabelText("Description"), { target: { value: "Typed." } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    expect(await screen.findByText(detail)).toBeInTheDocument();
    expect(screen.queryByText("This row changed. Reload and try again.")).not.toBeInTheDocument();
    expect(screen.getByLabelText("Description")).toHaveValue("Typed.");
    expect(requests(fetchMock, "GET", `/api${pagePath}`)).toHaveLength(1);
  });

  it("shows a 400 at its field", async () => {
    const message = "SuitedProfiles must name risk profiles of the firm's current risk questionnaire, each once.";
    renderAt(formPath, { put: () => json({ status: 400, errors: { SuitedProfiles: [message] } }, 400) });

    fireEvent.click(await screen.findByRole("button", { name: "Save" }));

    const shown = await screen.findByText(message);
    expect(shown.closest("fieldset")).toBe(screen.getByLabelText("Balanced").closest("fieldset"));
  });

  it("has no form while the firm's profiles cannot be read, because a save would take them all away", async () => {
    renderAt(formPath, { questionnaire: () => new Response("", { status: 500 }) });

    expect(await screen.findByText("The risk profiles of your firm could not be loaded.")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Save" })).not.toBeInTheDocument();
  });
});
