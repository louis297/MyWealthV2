import { configureStore } from "@reduxjs/toolkit";
import { fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { Provider } from "react-redux";
import { createMemoryRouter, RouterProvider } from "react-router";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { DashboardPage } from "@/features/dashboard/DashboardPage";
import { sessionSlice } from "@/features/session/sessionSlice";
import { ShellLayout } from "@/layouts/ShellLayout";
import { api } from "@/shared/api/api";
import { adviser, feeUser, json, renderFees, requestsTo, type Handler } from "@/test/fees";

import { dayTexts, markerKind } from "@/test/chart";
import { fundsToAssess, fundsWithHeldPrices, fundsWithOpenErrors, fundsWithOpenQuarters } from "@/test/managedFunds";
const netWorth = {
  asOf: "2026-10-12T16:00:00.000Z",
  currencies: [
    {
      currency: "NZD",
      assets: { cash: 1000, holdings: 5000, total: 6000 },
      liabilities: { total: 0 },
      net: 6000,
    },
    {
      currency: "USD",
      assets: { cash: 20, holdings: 0, total: 20 },
      liabilities: { total: 5 },
      net: 15,
    },
  ],
  folded: {
    currency: "NZD",
    total: 6024,
    complete: true,
    currencies: [
      { currency: "NZD", total: 6000, status: "Folded", fx: null, value: 6000 },
      { currency: "USD", total: 15, status: "Folded", fx: { rate: 1.6, date: "2026-10-12", source: "Frankfurter" }, value: 24 },
    ],
  },
  breakdowns: {
    byCustomer: [],
    byAccountType: [],
    byCustodyMode: [],
    topHoldings: [],
  },
};

const customerId = "cccccccccccccccc-cccc-cccc-cccc-cccccccccccc";

/** valuation-history §1.1 at 10:00: A1 opened before the range, nothing before Monday 9 in this cut. */
const series = {
  reportingCurrency: "NZD",
  from: "2026-03-07",
  to: "2026-03-11",
  days: [
    { date: "2026-03-07", currencies: [], total: 0, complete: true, accounts: 0, incompleteAccounts: 0, missingAccounts: 0 },
    { date: "2026-03-08", currencies: [], total: 0, complete: true, accounts: 0, incompleteAccounts: 0, missingAccounts: 0 },
    {
      date: "2026-03-09",
      currencies: [{ currency: "NZD", total: 56067.91, status: "Folded", fx: null, value: 56067.91 }],
      total: 56067.91,
      complete: true,
      accounts: 2,
      incompleteAccounts: 0,
      missingAccounts: 0,
    },
    {
      date: "2026-03-10",
      currencies: [{ currency: "NZD", total: 55890.52, status: "Folded", fx: null, value: 55890.52 }],
      total: 55890.52,
      complete: true,
      accounts: 2,
      incompleteAccounts: 0,
      missingAccounts: 0,
    },
    {
      date: "2026-03-11",
      currencies: [
        { currency: "NZD", total: 34750.72, status: "Folded", fx: null, value: 34750.72 },
        { currency: "USD", total: 10, status: "NoRate", fx: null, value: null },
      ],
      total: 34750.72,
      complete: false,
      accounts: 2,
      incompleteAccounts: 1,
      missingAccounts: 1,
    },
  ],
};

const currencyCatalog = [
  { code: "GBP", name: "Pound Sterling", decimalPlaces: 2, isActive: true },
  { code: "JPY", name: "Japanese Yen", decimalPlaces: 0, isActive: true },
  { code: "NZD", name: "New Zealand Dollar", decimalPlaces: 2, isActive: true },
  { code: "USD", name: "US Dollar", decimalPlaces: 2, isActive: true },
];

/** The fold of Amy Able's NZD and JPY, the JPY at 0.0105. */
const amyFolded = {
  currency: "NZD",
  total: 7260,
  complete: true,
  currencies: [
    { currency: "JPY", total: 120000, status: "Folded", fx: { rate: 0.0105, date: "2026-10-12", source: "Frankfurter" }, value: 1260 },
    { currency: "NZD", total: 6000, status: "Folded", fx: null, value: 6000 },
  ],
};

const withBreakdowns = {
  ...netWorth,
  breakdowns: {
    byCustomer: [
      {
        customerId,
        name: "Amy Able",
        currencies: [
          {
            currency: "NZD",
            assets: { cash: 1000, holdings: 5000, total: 6000 },
            liabilities: { total: 0 },
            net: 6000,
          },
          {
            currency: "JPY",
            assets: { cash: 20000, holdings: 100000, total: 120000 },
            liabilities: { total: 0 },
            net: 120000,
          },
        ],
        folded: amyFolded,
      },
    ],
    byAccountType: [
      {
        type: "Brokerage",
        currencies: [
          {
            currency: "NZD",
            assets: { cash: 1000, holdings: 5000, total: 6000 },
            liabilities: { total: 0 },
            net: 6000,
          },
          {
            currency: "JPY",
            assets: { cash: 20000, holdings: 100000, total: 120000 },
            liabilities: { total: 0 },
            net: 120000,
          },
        ],
        folded: amyFolded,
      },
    ],
    byCustodyMode: [],
    topHoldings: [
      {
        instrumentId: "dddddddd-dddd-dddd-dddd-dddddddddddd",
        symbol: "DEMO",
        quantity: 1250.5,
        marketValue: 5000,
        currency: "NZD",
        folded: { status: "Folded", fx: null, value: 5000 },
      },
      {
        instrumentId: "eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee",
        symbol: "SMALL",
        quantity: 2,
        marketValue: 40,
        currency: "USD",
        folded: { status: "Folded", fx: { rate: 1.6, date: "2026-10-12", source: "Frankfurter" }, value: 64 },
      },
    ],
  },
};

function requestedUrls(fetchMock: ReturnType<typeof vi.mocked<typeof fetch>>) {
  return fetchMock.mock.calls.map(([input]) => {
    if (typeof input === "string") {
      return input;
    }
    if (input instanceof Request) {
      return input.url;
    }
    return String(input);
  });
}

function renderDashboard(body: unknown, options: { series?: unknown } = {}) {
  const store = configureStore({
    reducer: {
      session: sessionSlice.reducer,
      [api.reducerPath]: api.reducer,
    },
    middleware: (getDefault) => getDefault().concat(api.middleware),
  });

  const fetchMock = vi.mocked(fetch);
  fetchMock.mockImplementation(async (input) => {
    const url = typeof input === "string" ? input : input instanceof Request ? input.url : String(input);
    if (url.includes("/net-worth/funds-under-management") && options.series) {
      return new Response(JSON.stringify(options.series), {
        status: 200,
        headers: { "Content-Type": "application/json" },
      });
    }
    if (url.includes("/currencies")) {
      return new Response(JSON.stringify(currencyCatalog), {
        status: 200,
        headers: { "Content-Type": "application/json" },
      });
    }
    if (url.endsWith("/net-worth")) {
      return new Response(JSON.stringify(body), {
        status: 200,
        headers: { "Content-Type": "application/json" },
      });
    }
    return new Response("", { status: 404 });
  });

  const router = createMemoryRouter(
    [
      { path: "/dashboard", element: <DashboardPage /> },
      { path: "/customers/:id", element: <p>customer detail</p> },
    ],
    { initialEntries: ["/dashboard"] },
  );

  render(
    <Provider store={store}>
      <RouterProvider router={router} />
    </Provider>,
  );

  return { fetchMock, router };
}

function currency(code: string, cash: number, holdings: number) {
  return {
    currency: code,
    assets: { cash, holdings, total: cash + holdings },
    liabilities: { total: 0 },
    net: cash + holdings,
  };
}

const noBreakdowns = { byCustomer: [], byAccountType: [], byCustodyMode: [], topHoldings: [] };

/**
 * The worked example of adviser-portal-dashboard-work-first "By currency": four currencies in NZD, GBP with no rate.
 * JPY has the longest number and the smallest value.
 */
const worked = {
  asOf: "2026-12-03T01:00:00.000Z",
  currencies: [currency("GBP", 50, 0), currency("JPY", 20000, 100000), currency("NZD", 1000, 5000), currency("USD", 300, 500)],
  folded: {
    currency: "NZD",
    total: 8645.6,
    complete: false,
    currencies: [
      { currency: "GBP", total: 50, status: "NoRate", fx: null, value: null },
      { currency: "JPY", total: 120000, status: "Folded", fx: { rate: 0.0105, date: "2026-12-03", source: "Frankfurter" }, value: 1260 },
      { currency: "NZD", total: 6000, status: "Folded", fx: null, value: 6000 },
      { currency: "USD", total: 800, status: "Folded", fx: { rate: 1.732, date: "2026-12-03", source: "Frankfurter" }, value: 1385.6 },
    ],
  },
  breakdowns: noBreakdowns,
};

/** The worked example with every currency folded: GBP is not held. */
const workedComplete = {
  ...worked,
  currencies: worked.currencies.slice(1),
  folded: { ...worked.folded, complete: true, currencies: worked.folded.currencies.slice(1) },
};

/** One currency, the reporting currency: nothing is folded. */
const nzdOnly = {
  ...worked,
  currencies: [currency("NZD", 1000, 5000)],
  folded: {
    currency: "NZD",
    total: 6000,
    complete: true,
    currencies: [{ currency: "NZD", total: 6000, status: "Folded", fx: null, value: 6000 }],
  },
};

const noBalances = {
  ...worked,
  currencies: [],
  folded: { currency: "NZD", total: 0, complete: true, currencies: [] },
};

function stubDashboardBrowser() {
  sessionStorage.clear();
  vi.stubGlobal("fetch", vi.fn());
  vi.stubGlobal("location", {
    origin: "http://localhost:3000",
    pathname: "/dashboard",
    search: "",
    href: "http://localhost:3000/dashboard",
    assign: vi.fn(),
  });
}

/** The table By currency, once the read and the currencies have answered. */
async function byCurrency() {
  await screen.findByRole("heading", { name: "By customer" });
  await screen.findByText("Total net worth");
  const table = screen.queryByRole("table", { name: "By currency" });
  expect(table).toBeInTheDocument();
  return table!;
}

/** The text of each cell of each row of a table, the header row first. */
function cellTexts(table: HTMLElement) {
  return within(table)
    .getAllByRole("row")
    .map((row) => [...row.children].map((cell) => cell.textContent));
}

/** The rows of the currencies: every row but the header and the total row. */
function currencyRows(table: HTMLElement) {
  return cellTexts(table)
    .slice(1)
    .filter(([first]) => !first?.startsWith("Total"));
}

function rowOf(table: HTMLElement, code: string) {
  return cellTexts(table).find(([first]) => first === code);
}

/** The net worth card, once the read has answered. */
async function netWorthCard() {
  await screen.findByRole("heading", { name: "By customer" });
  const label = screen.queryByText("Total net worth");
  expect(label).toBeInTheDocument();
  return label!.closest<HTMLElement>('[data-slot="card"]')!;
}

const withCustodyModes = {
  ...netWorth,
  breakdowns: {
    ...netWorth.breakdowns,
    byCustodyMode: [
      {
        custodyMode: "Custodial",
        currencies: [currency("NZD", 1000, 5000)],
        folded: { currency: "NZD", total: 6000, complete: true, currencies: [{ currency: "NZD", total: 6000, status: "Folded", fx: null, value: 6000 }] },
      },
      {
        custodyMode: "External",
        currencies: [currency("NZD", 2500, 0), currency("USD", 0, 800)],
        folded: {
          currency: "NZD",
          total: 3780,
          complete: true,
          currencies: [
            { currency: "NZD", total: 2500, status: "Folded", fx: null, value: 2500 },
            { currency: "USD", total: 800, status: "Folded", fx: { rate: 1.6, date: "2026-10-12", source: "Frankfurter" }, value: 1280 },
          ],
        },
      },
    ],
  },
};

describe("DashboardPage", () => {
  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
    vi.stubGlobal("location", {
      origin: "http://localhost:3000",
      pathname: "/dashboard",
      search: "",
      href: "http://localhost:3000/dashboard",
      assign: vi.fn(),
    });
  });

  it("renders by customer, by account type, and top holdings in API order", async () => {
    const { fetchMock } = renderDashboard(withBreakdowns);

    expect(await screen.findByRole("heading", { name: "By customer" })).toBeInTheDocument();
    expect(screen.getByText("Amy Able")).toBeInTheDocument();

    expect(screen.getByRole("heading", { name: "By account type" })).toBeInTheDocument();
    expect(screen.getByText("Brokerage")).toBeInTheDocument();

    const holdings = screen.getByRole("table", { name: "Top holdings" });
    const symbols = within(holdings)
      .getAllByRole("row")
      .slice(1)
      .map((row) => within(row).getAllByRole("cell")[0]?.textContent);
    expect(symbols).toEqual(["DEMO", "SMALL"]);
    // work first WF14: a market value has the decimal places of its currency, a quantity is as sent, grouped.
    await waitFor(() => expect(within(holdings).queryByText("5,000.00 NZD")).toBeInTheDocument());
    // NP13: the code is in the Market value cell, with the value and the share beside it.
    expect(cellTexts(holdings)).toEqual([
      ["Symbol", "Quantity", "Market value", "In NZD", "Share"],
      ["DEMO", "1,250.5", "5,000.00 NZD", "5,000.00", "83.0%"],
      ["SMALL", "2", "40.00 USD", "64.00", "1.1%"],
    ]);
    const [header, first] = within(holdings).getAllByRole("row");
    for (const cell of [...header.children].slice(1).concat([...first.children].slice(1))) {
      expect(cell).toHaveClass("text-right", "tabular-nums");
    }
    expect(header.children[0]).toHaveClass("text-left");

    expect(requestedUrls(fetchMock).filter((url) => url.endsWith("/net-worth"))).toEqual(["http://localhost:3000/api/net-worth"]);
    const request = fetchMock.mock.calls[0][0] as Request;
    expect(request.headers.get("Authorization")).toBeNull();
    expect(request.credentials).toBe("include");
    expect(document.querySelector('input[type="password"]')).toBeNull();
  });

  it("shows the net of each account type in the reporting currency, with its amounts and its share (D3, NP12)", async () => {
    // The only account type holds the whole net worth.
    renderDashboard({ ...withBreakdowns, folded: { ...withBreakdowns.folded, total: 7260 } });

    const heading = await screen.findByRole("heading", { name: "By account type" });
    const section = heading.closest("section");
    expect(section).not.toBeNull();
    // work first WF14: an amount under the type is written by formatMoney, the amount and then the code.
    await waitFor(() => expect(within(section!).queryByText("7,260.00")).toBeInTheDocument());
    expect(cellTexts(within(section!).getByRole("table"))).toEqual([
      ["Type", "Net in NZD", "Share of net worth"],
      ["Brokerage120,000 JPY · 6,000.00 NZD", "7,260.00", "100.0%"],
    ]);
    expect(within(section!).getByText("7,260.00").closest("td")).toHaveClass("text-right");
  });

  it("links each customer to their detail and shows that customer's net in the reporting currency (D4, NP7)", async () => {
    const { router } = renderDashboard(withBreakdowns);

    const link = await screen.findByRole("link", { name: "Amy Able" });
    expect(link).toHaveAttribute("href", `/customers/${customerId}`);

    const row = screen.getByRole("row", { name: /Amy Able/ });
    await waitFor(() => expect(within(row).queryByText("7,260.00")).toBeInTheDocument());
    expect([...row.children].map((cell) => cell.textContent)).toEqual(["Amy Able120,000 JPY · 6,000.00 NZD", "7,260.00"]);
    expect(within(row).getByText("7,260.00").closest("td")).toHaveClass("text-right");

    fireEvent.click(link);
    expect(router.state.location.pathname).toBe(`/customers/${customerId}`);
    expect(screen.getByText("customer detail")).toBeInTheDocument();
    expect(document.querySelector('input[type="password"]')).toBeNull();
  });

  it("has no section Funds under management and no section External assets: the card holds them (D24, NP1)", async () => {
    renderDashboard(withCustodyModes);

    await screen.findByRole("heading", { name: "By customer" });
    await screen.findByText("Total net worth");
    expect(screen.queryByRole("heading", { name: "Funds under management" })).not.toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "External assets" })).not.toBeInTheDocument();
    expect(screen.queryByRole("table", { name: /Funds under management|External assets/ })).not.toBeInTheDocument();
    expect(screen.queryByText(/has not checked/)).not.toBeInTheDocument();
  });
});

describe("DashboardPage valuation history", () => {
  beforeEach(() => {
    sessionStorage.clear();
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date("2026-03-13T10:00:00Z"));
    vi.stubGlobal("fetch", vi.fn());
    vi.stubGlobal("location", {
      origin: "http://localhost:3000",
      pathname: "/dashboard",
      search: "",
      href: "http://localhost:3000/dashboard",
      assign: vi.fn(),
    });
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  function seriesUrls(fetchMock: ReturnType<typeof vi.mocked<typeof fetch>>) {
    return requestedUrls(fetchMock).filter((url) => url.includes("/net-worth/funds-under-management"));
  }

  it("asks for the last 90 days up to the last final day, and 30 days or 1 year when chosen (D107)", async () => {
    const { fetchMock } = renderDashboard(netWorth, { series });

    expect(await screen.findByRole("heading", { name: "Funds under management over time" })).toBeInTheDocument();
    expect(seriesUrls(fetchMock)).toEqual(["http://localhost:3000/api/net-worth/funds-under-management?from=2025-12-12"]);
    expect(screen.getByRole("button", { name: "90 days" })).toHaveAttribute("aria-pressed", "true");

    fireEvent.click(screen.getByRole("button", { name: "30 days" }));
    await waitFor(() =>
      expect(seriesUrls(fetchMock)).toContain("http://localhost:3000/api/net-worth/funds-under-management?from=2026-02-10"),
    );
    fireEvent.click(screen.getByRole("button", { name: "1 year" }));
    await waitFor(() =>
      expect(seriesUrls(fetchMock)).toContain("http://localhost:3000/api/net-worth/funds-under-management?from=2025-03-12"),
    );
    expect(seriesUrls(fetchMock).every((url) => !url.includes("to="))).toBe(true);
  });

  it("draws the daily total from the first day with an account, with a hollow marker and its reason on an incomplete day (D107)", async () => {
    renderDashboard(netWorth, { series });

    const chart = (await screen.findByRole("heading", { name: "Funds under management over time" })).closest("section")!;
    expect(
      await within(chart).findByText("In NZD, at each day's exchange rate. Up to 2026-03-11; a day is added once its prices are final."),
    ).toBeInTheDocument();
    const slider = within(chart).getByRole("slider", { name: "Funds under management over time" });
    expect(dayTexts(slider)).toEqual([
      "2026-03-09: 56,067.91 NZD",
      "2026-03-10: 55,890.52 NZD",
      "2026-03-11: 34,750.72 NZD. Incomplete: 1 accounts not fully valued, 1 accounts not valued yet, USD not converted (no exchange rate)",
    ]);
    expect(["2026-03-09", "2026-03-10", "2026-03-11"].map((date) => markerKind(chart, date))).toEqual([
      null,
      null,
      "incomplete",
    ]);

    fireEvent.keyDown(slider, { key: "End" });
    expect(slider).toHaveAttribute(
      "aria-valuetext",
      "2026-03-11: 34,750.72 NZD. Incomplete: 1 accounts not fully valued, 1 accounts not valued yet, USD not converted (no exchange rate)",
    );

    fireEvent.click(within(chart).getByText("Show figures"));
    const figures = within(chart).getByRole("table", { name: "Funds under management over time" });
    const rows = within(figures).getAllByRole("row").slice(1).map((row) => row.textContent);
    expect(rows).toEqual([
      "2026-03-0956,067.91 NZD",
      "2026-03-1055,890.52 NZD",
      "2026-03-1134,750.72 NZDIncomplete: 1 accounts not fully valued, 1 accounts not valued yet, USD not converted (no exchange rate)",
    ]);
    // adviser-portal-valuation-of-a-day VD14 links the dates of the account chart only.
    expect(within(figures).queryAllByRole("link")).toEqual([]);
  });

  it("shows the change since the first day the line starts on, and no key figure (D107, chart look CH9, CH14)", async () => {
    const complete = { ...series, days: series.days.map((day) => ({ ...day, complete: true, incompleteAccounts: 0, missingAccounts: 0, currencies: day.currencies.filter((line) => line.status === "Folded") })) };
    renderDashboard(netWorth, { series: complete });

    const chart = (await screen.findByRole("heading", { name: "Funds under management over time" })).closest("section")!;
    const card = (await within(chart).findByRole("slider")).closest("[data-slot=card]")!;
    expect(card).not.toBeNull();
    expect(card.querySelector("[data-slot=change-line]")).toHaveTextContent("▼ -21,317.19 NZD since 2026-03-09");
    expect(within(chart).queryByText(/^Value on /)).not.toBeInTheDocument();
    expect(card.querySelector("[data-slot=chart-legend]")).toBeNull();
  });

  it("shows no change when the last day is incomplete, with the legend Incomplete day (D107, chart look CH9, CH12)", async () => {
    renderDashboard(netWorth, { series });

    const chart = (await screen.findByRole("heading", { name: "Funds under management over time" })).closest("section")!;
    await within(chart).findByRole("slider");
    expect(chart.querySelector("[data-slot=change-line]")).toHaveTextContent("No change shown: 2026-03-11 is incomplete.");
    expect(chart.querySelector("[data-slot=chart-legend]")).toHaveTextContent(/^Incomplete day$/);
  });

  it("says so when the range has no funds under management (D107)", async () => {
    renderDashboard(netWorth, { series: { ...series, days: series.days.map((day) => ({ ...day, currencies: [], total: 0, accounts: 0, complete: true, incompleteAccounts: 0, missingAccounts: 0 })) } });

    expect(await screen.findByText("No funds under management in this period.")).toBeInTheDocument();
    expect(screen.queryByRole("slider", { name: "Funds under management over time" })).not.toBeInTheDocument();
  });

  it("names an old exchange rate on an incomplete day (D107)", async () => {
    const stale = {
      ...series,
      days: [
        {
          date: "2026-03-11",
          currencies: [{ currency: "AUD", total: 1000, status: "StaleRate", fx: { rate: 1.1, date: "2026-03-03", source: "Frankfurter" }, value: null }],
          total: 0,
          complete: false,
          accounts: 1,
          incompleteAccounts: 0,
          missingAccounts: 0,
        },
      ],
    };
    renderDashboard(netWorth, { series: stale });

    const slider = await screen.findByRole("slider", { name: "Funds under management over time" });
    expect(dayTexts(slider)).toEqual(["2026-03-11: 0.00 NZD. Incomplete: AUD not converted (exchange rate too old)"]);
  });
});

describe("DashboardPage By currency (work first WF9–WF13, D2)", () => {
  beforeEach(stubDashboardBrowser);

  it("shows Cash, Holdings, Net and the value in the reporting currency, with no Assets column (WF9)", async () => {
    const { fetchMock } = renderDashboard(workedComplete);

    const table = await byCurrency();
    expect(screen.getByRole("heading", { name: "By currency" })).toBeInTheDocument();
    await waitFor(() => expect(rowOf(table, "NZD")?.[1]).toBe("1,000.00"));
    expect(cellTexts(table)[0]).toEqual(["Currency", "Cash", "Holdings", "Net", "In NZD", "Share of net worth"]);
    // An amount has the decimal places of its currency: the row's for Cash, Holdings and Net, the reporting currency's for the value.
    expect(rowOf(table, "JPY")?.slice(0, 5)).toEqual(["JPY", "20,000", "100,000", "120,000", "1,260.00"]);
    expect(rowOf(table, "NZD")?.slice(0, 5)).toEqual(["NZD", "1,000.00", "5,000.00", "6,000.00", "6,000.00"]);
    expect(rowOf(table, "USD")?.slice(0, 5)).toEqual(["USD", "300.00", "500.00", "800.00", "1,385.60"]);
    expect(screen.queryByRole("row", { name: /account/i })).not.toBeInTheDocument();

    const urls = requestedUrls(fetchMock);
    expect(urls.filter((url) => url.endsWith("/net-worth"))).toEqual(["http://localhost:3000/api/net-worth"]);
    const request = fetchMock.mock.calls[0][0] as Request;
    expect(request.headers.get("Authorization")).toBeNull();
    expect(request.credentials).toBe("include");
    expect(document.querySelector('input[type="password"]')).toBeNull();
  });

  it("makes every column but Currency numeric, in its header and its cells (WF9)", async () => {
    renderDashboard(workedComplete);

    const table = await byCurrency();
    const [header, ...rows] = within(table).getAllByRole("row");
    const [currencyHead, ...numericHeads] = [...header.children];
    expect(currencyHead).toHaveClass("text-left");
    expect(numericHeads).toHaveLength(5);
    for (const head of numericHeads) {
      expect(head).toHaveClass("text-right", "tabular-nums");
    }
    const nzd = rows.find((row) => row.children[0].textContent === "NZD")!;
    expect(nzd.children[0]).toHaveClass("text-left");
    expect([...nzd.children].slice(1)).toHaveLength(5);
    for (const cell of [...nzd.children].slice(1)) {
      expect(cell).toHaveClass("text-right", "tabular-nums");
    }
  });

  it("shows a Liabilities column, before Net, only when a row has liabilities that are not 0 (WF13)", async () => {
    renderDashboard(netWorth);

    const table = await byCurrency();
    await waitFor(() => expect(rowOf(table, "NZD")?.[1]).toBe("1,000.00"));
    expect(cellTexts(table)[0]).toEqual(["Currency", "Cash", "Holdings", "Liabilities", "Net", "In NZD", "Share of net worth"]);
    expect(rowOf(table, "NZD")?.slice(0, 6)).toEqual(["NZD", "1,000.00", "5,000.00", "0.00", "6,000.00", "6,000.00"]);
    expect(rowOf(table, "USD")?.slice(0, 6)).toEqual(["USD", "20.00", "0.00", "5.00", "15.00", "24.00"]);
  });
});

describe("DashboardPage By currency order and share (work first WF10)", () => {
  beforeEach(stubDashboardBrowser);

  it("lists the folded currencies by their value, the largest first, each with its value and share (WF10)", async () => {
    renderDashboard(workedComplete);

    const table = await byCurrency();
    await waitFor(() => expect(rowOf(table, "NZD")?.[1]).toBe("1,000.00"));
    // JPY has the longest number and is third: the order is by the value in NZD, not by the amount.
    expect(currencyRows(table).map((row) => [row[0], row[3], row[4], row[5]])).toEqual([
      ["NZD", "6,000.00", "6,000.00", "69.4%"],
      ["USD", "800.00", "1,385.60", "16.0%"],
      ["JPY", "120,000", "1,260.00", "14.6%"],
    ]);
  });

  it("orders currencies of the same value by their code (WF10)", async () => {
    renderDashboard({
      ...worked,
      currencies: [currency("AUD", 0, 0), currency("NZD", 0, 100), currency("USD", 50, 0), currency("EUR", 0, 0)].sort(
        (a, b) => a.currency.localeCompare(b.currency),
      ),
      folded: {
        currency: "NZD",
        total: 200,
        complete: true,
        currencies: [
          { currency: "AUD", total: 0, status: "Folded", fx: { rate: 1.1, date: "2026-12-03", source: "Frankfurter" }, value: 0 },
          { currency: "EUR", total: 0, status: "Folded", fx: { rate: 1.9, date: "2026-12-03", source: "Frankfurter" }, value: 0 },
          { currency: "NZD", total: 100, status: "Folded", fx: null, value: 100 },
          { currency: "USD", total: 50, status: "Folded", fx: { rate: 2, date: "2026-12-03", source: "Frankfurter" }, value: 100 },
        ],
      },
    });

    const table = await byCurrency();
    expect(currencyRows(table).map((row) => [row[0], row[5]])).toEqual([
      ["NZD", "50.0%"],
      ["USD", "50.0%"],
      ["AUD", "0.0%"],
      ["EUR", "0.0%"],
    ]);
  });

  it("draws a share bar beside each percentage, hidden from a screen reader, and <0.1% for a share that rounds to 0.0 (WF10)", async () => {
    renderDashboard({
      ...worked,
      currencies: [currency("NZD", 1000, 9000), currency("USD", 2, 0)],
      folded: {
        currency: "NZD",
        total: 10004,
        complete: true,
        currencies: [
          { currency: "NZD", total: 10000, status: "Folded", fx: null, value: 10000 },
          { currency: "USD", total: 2, status: "Folded", fx: { rate: 2, date: "2026-12-03", source: "Frankfurter" }, value: 4 },
        ],
      },
    });

    const table = await byCurrency();
    expect(currencyRows(table).map((row) => [row[0], row[5]])).toEqual([
      ["NZD", "100.0%"],
      ["USD", "<0.1%"],
    ]);
    const bars = [...table.querySelectorAll<HTMLElement>('[data-slot="share-bar"]')];
    expect(bars).toHaveLength(2);
    for (const bar of bars) {
      expect(bar).toHaveAttribute("aria-hidden", "true");
    }
    expect(bars[1].querySelector('[data-slot="share-bar-fill"]')).not.toBeNull();
  });

  it("shows no share when the total is 0 (WF10)", async () => {
    renderDashboard({
      ...worked,
      currencies: [currency("NZD", 0, 0), currency("USD", 0, 0)],
      folded: {
        currency: "NZD",
        total: 0,
        complete: true,
        currencies: [
          { currency: "NZD", total: 0, status: "Folded", fx: null, value: 0 },
          { currency: "USD", total: 0, status: "Folded", fx: { rate: 2, date: "2026-12-03", source: "Frankfurter" }, value: 0 },
        ],
      },
    });

    const table = await byCurrency();
    await waitFor(() => expect(rowOf(table, "NZD")?.[4]).toBe("0.00"));
    expect(currencyRows(table).map((row) => [row[0], row[5]])).toEqual([
      ["NZD", ""],
      ["USD", ""],
    ]);
    expect(table.querySelectorAll('[data-slot="share-bar"]')).toHaveLength(0);
  });
});

describe("DashboardPage By currency, not converted and total (work first WF11–WF13, D108)", () => {
  beforeEach(stubDashboardBrowser);

  it("lists a currency that is not folded last, as not converted, with no value and no share (WF11)", async () => {
    renderDashboard(worked);

    const table = await byCurrency();
    await waitFor(() => expect(rowOf(table, "NZD")?.[1]).toBe("1,000.00"));
    expect(currencyRows(table).map((row) => row[0])).toEqual(["NZD", "USD", "JPY", "GBP"]);
    expect(rowOf(table, "GBP")).toEqual(["GBP", "50.00", "0.00", "50.00", "Not converted (no exchange rate)"]);
    const note = within(table).getByText("Not converted (no exchange rate)");
    expect(note).toHaveClass("text-status-attention-foreground");
    expect(note).toHaveAttribute("colspan", "2");
    expect(table.querySelectorAll('[data-slot="share-bar"]')).toHaveLength(3);
  });

  it("orders the currencies that are not folded by code, each with its reason (WF11)", async () => {
    renderDashboard({
      ...worked,
      currencies: [currency("GBP", 50, 0), currency("NZD", 2500, 6000), currency("USD", 800, 0)],
      folded: folded(false),
    });

    const table = await byCurrency();
    await waitFor(() => expect(rowOf(table, "NZD")?.[1]).toBe("2,500.00"));
    expect(currencyRows(table).map((row) => [row[0], row[4]])).toEqual([
      ["NZD", "8,500.00"],
      ["GBP", "Not converted (no exchange rate)"],
      ["USD", "Not converted (exchange rate too old)"],
    ]);
  });

  it("ends with the total at today's rates, under the value column and with no other figure (WF12)", async () => {
    renderDashboard(workedComplete);

    const table = await byCurrency();
    await waitFor(() => expect(rowOf(table, "NZD")?.[1]).toBe("1,000.00"));
    expect(cellTexts(table).at(-1)).toEqual(["Total at today's rates", "8,645.60", ""]);
    const [label, value] = [...within(table).getAllByRole("row").at(-1)!.children];
    expect(label).toHaveAttribute("colspan", "4");
    expect(value).toHaveClass("text-right", "tabular-nums");
  });

  it("names in the total row the currencies it does not count, by code (WF12)", async () => {
    renderDashboard(worked);

    const table = await byCurrency();
    await waitFor(() => expect(rowOf(table, "NZD")?.[1]).toBe("1,000.00"));
    expect(cellTexts(table).at(-1)).toEqual(["Total at today's rates, not counting GBP", "8,645.60", ""]);
  });

  it("names every currency the total row does not count (WF12)", async () => {
    renderDashboard({
      ...worked,
      currencies: [currency("GBP", 50, 0), currency("NZD", 2500, 6000), currency("USD", 800, 0)],
      folded: folded(false),
    });

    const table = await byCurrency();
    await waitFor(() => expect(rowOf(table, "NZD")?.[1]).toBe("2,500.00"));
    expect(cellTexts(table).at(-1)).toEqual(["Total at today's rates, not counting GBP, USD", "8,500.00", ""]);
  });

  it("spans the label of the total row over the Liabilities column when there is one (WF12, WF13)", async () => {
    renderDashboard(netWorth);

    const table = await byCurrency();
    await waitFor(() => expect(rowOf(table, "NZD")?.[1]).toBe("1,000.00"));
    expect(cellTexts(table).at(-1)).toEqual(["Total at today's rates", "6,024.00", ""]);
    expect(within(table).getAllByRole("row").at(-1)!.children[0]).toHaveAttribute("colspan", "5");
  });

  it("has no value column, no share column and no total row when the only currency is the reporting currency (WF13)", async () => {
    renderDashboard(nzdOnly);

    const table = await byCurrency();
    await waitFor(() => expect(rowOf(table, "NZD")?.[1]).toBe("1,000.00"));
    expect(cellTexts(table)).toEqual([
      ["Currency", "Cash", "Holdings", "Net"],
      ["NZD", "1,000.00", "5,000.00", "6,000.00"],
    ]);
    expect(screen.queryByText(/Total at today's rates/)).not.toBeInTheDocument();
    expect(table.querySelectorAll('[data-slot="share-bar"]')).toHaveLength(0);
    // The card still shows the total.
    expect(within(await netWorthCard()).getByText("6,000.00 NZD")).toBeInTheDocument();
  });

  it("keeps the value column for one currency that is not the reporting currency (WF13)", async () => {
    renderDashboard({
      ...worked,
      currencies: [currency("USD", 300, 500)],
      folded: { currency: "NZD", total: 1385.6, complete: true, currencies: [worked.folded.currencies[3]] },
    });

    const table = await byCurrency();
    await waitFor(() => expect(rowOf(table, "USD")?.[1]).toBe("300.00"));
    expect(cellTexts(table)).toEqual([
      ["Currency", "Cash", "Holdings", "Net", "In NZD", "Share of net worth"],
      ["USD", "300.00", "500.00", "800.00", "1,385.60", "100.0%"],
      ["Total at today's rates", "1,385.60", ""],
    ]);
  });
});

describe("DashboardPage layout (work first WF1, WF5, WF15)", () => {
  beforeEach(() => {
    stubDashboardBrowser();
    localStorage.clear();
  });

  const alone = [{ path: "/dashboard", element: <DashboardPage /> }];
  const lists = ["/in-kind-transfers", "/custody-movements", "/adjustment-requests", "/review-reasons", "/advice-review-reasons"];

  const serve: Handler = (request) => {
    const path = new URL(request.url).pathname.replace(/^\/api/, "");
    if (path === "/net-worth") {
      return json({ ...worked, breakdowns: { ...withBreakdowns.breakdowns, byCustodyMode: withCustodyModes.breakdowns.byCustodyMode } });
    }
    if (path === "/net-worth/funds-under-management") {
      return json(series);
    }
    return lists.includes(path) ? json({ items: [], page: 1, pageSize: 1, totalCount: 1 }) : undefined;
  };

  /** The parts of the page, by a text each has, in the order they are in the document. */
  async function partsInOrder() {
    await screen.findByRole("heading", { name: "By customer" });
    await screen.findByRole("heading", { name: "Funds under management over time" });
    const parts: [string, Element | null][] = [
      ["Dashboard", screen.queryByRole("heading", { name: "Dashboard" })],
      ["Waiting for someone", screen.queryByRole("heading", { name: "Waiting for someone" })],
      ["Total net worth", screen.queryByText("Total net worth")],
      ["Funds under management over time", screen.queryByRole("heading", { name: "Funds under management over time" })],
      ["By currency", screen.queryByRole("heading", { name: "By currency" })],
      ["Funds under management", screen.queryByRole("heading", { name: "Funds under management" })],
      ["External assets", screen.queryByRole("heading", { name: "External assets" })],
      ["By customer", screen.queryByRole("heading", { name: "By customer" })],
      ["By account type", screen.queryByRole("heading", { name: "By account type" })],
      ["Top holdings", screen.queryByRole("heading", { name: "Top holdings" })],
    ];
    return parts
      .filter((part): part is [string, Element] => part[1] !== null)
      .sort(([, a], [, b]) => (a.compareDocumentPosition(b) & Node.DOCUMENT_POSITION_FOLLOWING ? -1 : 1))
      .map(([name]) => name);
  }

  const card = (element: Element | null) => element?.closest('[data-slot="card"]') ?? null;

  it("shows a TenantAdmin the parts of the page in the order of the spec, with no recent activity (WF1, WF5, NP1)", async () => {
    renderFees(feeUser(), alone, "/dashboard", serve);

    expect(await partsInOrder()).toEqual([
      "Dashboard",
      "Waiting for someone",
      "Total net worth",
      "Funds under management over time",
      "By currency",
      "By customer",
      "Top holdings",
      "By account type",
    ]);
    expect(screen.queryByText(/recent activity/i)).not.toBeInTheDocument();
  });

  it("holds By customer and Top holdings in one row, and By account type after it (NP1)", async () => {
    renderFees(feeUser(), alone, "/dashboard", serve);
    await partsInOrder();

    const section = (title: string) => screen.getByRole("heading", { name: title }).closest("section")!;
    const row = section("By customer").parentElement!;
    expect([...row.children]).toEqual([section("By customer"), section("Top holdings")]);
    expect(row.contains(section("By account type"))).toBe(false);
    expect(row.contains(screen.getByRole("heading", { name: "By currency" }))).toBe(false);
  });

  it("holds the panel, the net worth card and the chart in one row, each a card (WF1, WF5)", async () => {
    renderFees(feeUser(), alone, "/dashboard", serve);
    await partsInOrder();

    const panel = card(screen.getByRole("heading", { name: "Waiting for someone" }));
    const netWorthCard = card(screen.getByText("Total net worth"));
    const chart = card(screen.getByRole("heading", { name: "Funds under management over time" }));
    expect(chart).not.toBeNull();
    expect(panel).not.toBe(chart);
    expect(netWorthCard).not.toBe(chart);
    const row = chart!.parentElement!;
    expect([...row.children]).toEqual([panel, netWorthCard, chart]);
    // By currency is under the row, not in it.
    expect(row.contains(screen.getByRole("heading", { name: "By currency" }))).toBe(false);
  });

  it("holds the panel, the net worth card and the chart in the first row of an Adviser too (WF8; review RV2)", async () => {
    renderFees(adviser(), alone, "/dashboard", serve);

    expect(await partsInOrder()).toEqual([
      "Dashboard",
      "Waiting for someone",
      "Total net worth",
      "Funds under management over time",
      "By currency",
      "By customer",
      "Top holdings",
      "By account type",
    ]);
    const chart = card(screen.getByRole("heading", { name: "Funds under management over time" }));
    expect(chart).not.toBeNull();
    expect([...chart!.parentElement!.children]).toEqual([
      card(screen.getByRole("heading", { name: "Waiting for someone" })),
      card(screen.getByText("Total net worth")),
      chart,
    ]);
  });

  it.each([
    [
      "a TenantAdmin",
      feeUser(),
      [
        "/adjustment-requests",
        "/advice-review-reasons",
        "/currencies",
        "/custody-movements",
        "/in-kind-transfers",
        "/managed-funds",
        "/monitoring-alerts",
        "/net-worth",
        "/net-worth/funds-under-management",
        "/review-reasons",
        "/screening-hits",
        "/users/customers",
      ],
    ],
    ["an Adviser", adviser(), ["/advice-review-reasons", "/currencies", "/net-worth", "/net-worth/funds-under-management", "/review-reasons"]],
  ])("reads net worth, the series, the currencies and the counts of %s, and nothing else (WF15, NP16)", async (_who, me, expected) => {
    const { requests } = renderFees(me, alone, "/dashboard", serve);
    await partsInOrder();
    await screen.findByText("8,645.60 NZD");

    const paths = requests.map((request) => new URL(request.url).pathname.replace(/^\/api/, ""));
    expect([...new Set(paths)].sort()).toEqual(expected);
    expect(paths).toHaveLength(expected.length);
    expect(requests.every((request) => request.method === "GET")).toBe(true);
  });
});

describe("DashboardPage Waiting for someone (work first WF6–WF8)", () => {
  beforeEach(() => {
    stubDashboardBrowser();
    localStorage.clear();
  });

  const inShell = [
    {
      element: <ShellLayout />,
      children: [
        { path: "/dashboard", element: <DashboardPage /> },
        { path: "*", element: <p>another page</p> },
      ],
    },
  ];
  const alone = [{ path: "/dashboard", element: <DashboardPage /> }];
  const lists = ["/users/customers", "/screening-hits", "/review-reasons", "/monitoring-alerts", "/advice-review-reasons", "/in-kind-transfers", "/custody-movements", "/adjustment-requests"];
  const othersThanReview = lists.filter((list) => list !== "/review-reasons" && list !== "/advice-review-reasons");

  /** Answers the reads of the page, and the eight list calls with a total count each, a failure or no answer. */
  function serve(counts: Record<string, number | "fails" | "never">): Handler {
    return (request) => {
      const url = new URL(request.url);
      const path = url.pathname.replace(/^\/api/, "");
      if (path === "/net-worth") {
        return json(worked);
      }
      if (path === "/net-worth/funds-under-management") {
        return json(series);
      }
      // managed funds FU2: the count is of the funds with a held price, so 0 is not a total of 0.
      if (path === "/managed-funds" && typeof (counts[path] ?? 0) === "number") {
        return json(fundsWithHeldPrices((counts[path] as number | undefined) ?? 0));
      }
      if (path in counts) {
        const count = counts[path];
        if (count === "never") {
          return new Promise<Response>(() => {});
        }
        return count === "fails"
          ? json({ status: 500, title: "Server error" }, 500)
          : json({ items: [], page: 1, pageSize: 1, totalCount: count });
      }
      return undefined;
    };
  }

  const waiting = {
    "/users/customers": 1,
    "/screening-hits": 5,
    "/review-reasons": 6,
    "/monitoring-alerts": 7,
    "/advice-review-reasons": 8,
    "/in-kind-transfers": 2,
    "/custody-movements": 3,
    "/adjustment-requests": 4,
  };
  const dueDiligence = (said: string) => [`Due diligence, ${said}`, "/customers?dueDiligence=Submitted"];
  const screeningHits = (said: string) => [`Screening hits, ${said}`, "/screening-hits"];
  const reviewReasons = (said: string) => [`Review reasons, ${said}`, "/review-reasons"];
  const alerts = (said: string) => [`Alerts, ${said}`, "/monitoring-alerts"];
  const adviceReviews = (said: string) => [`Advice reviews, ${said}`, "/advice-reviews"];

  /** The panel, once the net-worth read has answered; null when the page has none. */
  async function panel() {
    await screen.findByRole("heading", { name: "By customer" });
    const title = screen.queryByRole("heading", { name: "Waiting for someone" });
    return title ? title.closest<HTMLElement>('[data-slot="card"]') : null;
  }

  function lines(card: HTMLElement) {
    return within(card)
      .getAllByRole("link")
      .map((link) => [link.getAttribute("aria-label"), link.getAttribute("href")]);
  }

  it("shows a TenantAdmin the eight queues in the order of the spec, each a link with its words and its count (WF6; advice records AR32; due diligence DD24; screening SC2; review RV2; account monitoring AM2)", async () => {
    renderFees(feeUser(), inShell, "/dashboard", serve(waiting));

    const card = await panel();
    expect(card).toBeInTheDocument();
    await waitFor(() =>
      expect(lines(card!)).toEqual([
        dueDiligence("1 waiting for a decision"),
        screeningHits("5 to decide"),
        reviewReasons("6 open"),
        alerts("7 open"),
        adviceReviews("8 open"),
        ["Custody movements, 3 in suspense", "/custody-movements"],
        ["Transfers, 2 waiting for approval", "/transfers"],
        ["Adjustments, 4 waiting for approval", "/adjustments"],
      ]),
    );
    expect(within(card!).getAllByRole("link").map((link) => link.textContent)).toEqual([
      "Due diligencewaiting for a decision1",
      "Screening hitsto decide5",
      "Review reasonsopen6",
      "Alertsopen7",
      "Advice reviewsopen8",
      "Custody movementsin suspense3",
      "Transferswaiting for approval2",
      "Adjustmentswaiting for approval4",
    ]);
    expect(within(card!).getByText("in suspense")).toHaveClass("text-muted-foreground");
    for (const count of ["1", "5", "6", "7", "8", "3", "2", "4"]) {
      expect(within(card!).getByText(count)).toHaveClass("bg-count", "text-count-foreground");
    }
    // The title has the sum of the eight counts.
    const title = within(card!).getByRole("heading", { name: "Waiting for someone" });
    expect(within(title.parentElement!).getByText("36")).toHaveClass("bg-count", "text-count-foreground");
    expect(within(card!).queryByText("Nothing is waiting.")).not.toBeInTheDocument();
  });

  it("shows a TenantAdmin the line Unit prices held between Transfers and Adjustments, and counts it in the title (managed funds FU2)", async () => {
    const { requests } = renderFees(feeUser(), inShell, "/dashboard", serve({ ...waiting, "/managed-funds": 2 }));

    const card = await panel();
    await waitFor(() => expect(within(card!).getByText("38")).toBeInTheDocument());
    expect(lines(card!).slice(-3)).toEqual([
      ["Transfers, 2 waiting for approval", "/transfers"],
      ["Unit prices held, 2 to settle", "/managed-funds"],
      ["Adjustments, 4 waiting for approval", "/adjustments"],
    ]);
    expect(requestsTo(requests, "GET", "/managed-funds")).toHaveLength(1);
  });

  it("says on the line Unit prices held that its call failed, and has no such line with no held price (managed funds FU2)", async () => {
    renderFees(feeUser(), inShell, "/dashboard", serve({ ...waiting, "/managed-funds": "fails" }));

    const card = await panel();
    await waitFor(() => expect(lines(card!)).toContainEqual(["Unit prices held, not loaded", "/managed-funds"]));
  });

  // adviser-portal-fund-pricing-errors PE27.
  const withFunds = (funds: unknown): Handler => (request) =>
    new URL(request.url).pathname === "/api/managed-funds" ? json(funds) : serve(waiting)(request);

  it("shows a TenantAdmin the open pricing errors of the funds, counts them in the title, and sends no call for them (pricing errors PE27)", async () => {
    const { requests } = renderFees(feeUser(), inShell, "/dashboard", withFunds(fundsWithOpenErrors(1, 0, 3)));

    const card = await panel();
    await waitFor(() => expect(within(card!).getByText("40")).toBeInTheDocument());
    expect(lines(card!).slice(-3)).toEqual([
      ["Transfers, 2 waiting for approval", "/transfers"],
      ["Pricing errors, 4 open", "/managed-funds"],
      ["Adjustments, 4 waiting for approval", "/adjustments"],
    ]);
    expect(requestsTo(requests, "GET", "/managed-funds")).toHaveLength(1);
  });

  it("puts Pricing errors after Unit prices held, and leaves it out with none (pricing errors PE27)", async () => {
    const held = fundsWithHeldPrices(1);
    renderFees(feeUser(), inShell, "/dashboard", withFunds({ ...held, items: [...held.items, ...fundsWithOpenErrors(2).items] }));

    const card = await panel();
    await waitFor(() => expect(within(card!).getByText("39")).toBeInTheDocument());
    expect(lines(card!).slice(-3, -1)).toEqual([["Unit prices held, 1 to settle", "/managed-funds"], ["Pricing errors, 2 open", "/managed-funds"]]);
  });

  it("says that the open pricing errors are not loaded when the call of the funds failed (pricing errors PE27)", async () => {
    renderFees(feeUser(), inShell, "/dashboard", serve({ ...waiting, "/managed-funds": "fails" }));

    const card = await panel();
    await waitFor(() => expect(lines(card!)).toContainEqual(["Pricing errors, not loaded", "/managed-funds"]));
  });

  it("shows a TenantAdmin the line Fund tax quarters after Unit prices held and Pricing errors, and counts it in the title (fund tax FT25)", async () => {
    const { requests } = renderFees(feeUser(), inShell, "/dashboard", withFunds(fundsWithOpenQuarters(2, 0, 3)));

    const card = await panel();
    await waitFor(() => expect(within(card!).getByText("45")).toBeInTheDocument());
    expect(lines(card!).slice(-5)).toEqual([
      ["Transfers, 2 waiting for approval", "/transfers"],
      ["Unit prices held, 1 to settle", "/managed-funds"],
      ["Pricing errors, 3 open", "/managed-funds"],
      ["Fund tax quarters, 5 open", "/fund-tax"],
      ["Adjustments, 4 waiting for approval", "/adjustments"],
    ]);
    expect(requestsTo(requests, "GET", "/managed-funds")).toHaveLength(1);
  });

  it("has no line Fund tax quarters with none open (fund tax FT25)", async () => {
    renderFees(feeUser(), inShell, "/dashboard", withFunds(fundsWithOpenQuarters(0, 0)));

    const card = await panel();
    await waitFor(() => expect(within(card!).getByText("40")).toBeInTheDocument());
    expect(lines(card!).filter(([name]) => name!.startsWith("Fund tax"))).toEqual([]);
  });

  it("says that the open fund tax quarters are not loaded when the call of the funds failed (fund tax FT25)", async () => {
    renderFees(feeUser(), inShell, "/dashboard", serve({ ...waiting, "/managed-funds": "fails" }));

    const card = await panel();
    await waitFor(() => expect(lines(card!)).toContainEqual(["Fund tax quarters, not loaded", "/fund-tax"]));
  });

  it("shows a TenantAdmin the line Limit breaches after Fund tax quarters and before Adjustments, and counts it in the title (fund limits FL2)", async () => {
    const withQuarters = fundsWithOpenQuarters(2);
    const { requests } = renderFees(feeUser(), inShell, "/dashboard", withFunds({ ...withQuarters, items: [...withQuarters.items, ...fundsToAssess(2, 0, 5).items] }));

    const card = await panel();
    await waitFor(() => expect(lines(card!).slice(-3)).toEqual([
      ["Fund tax quarters, 2 open", "/fund-tax"],
      ["Limit breaches, 7 to assess", "/fund-limits"],
      ["Adjustments, 4 waiting for approval", "/adjustments"],
    ]));
    const title = within(card!).getByRole("heading", { name: "Waiting for someone" });
    const shown = lines(card!).map(([name]) => Number(/, (\d+) /.exec(name!)?.[1] ?? 0)).reduce((sum, count) => sum + count, 0);
    expect(within(title.parentElement!).getByText(String(shown))).toBeInTheDocument();
    expect(requestsTo(requests, "GET", "/managed-funds")).toHaveLength(1);
  });

  it("has no line Limit breaches with every one assessed, and says that it is not loaded when the call of the funds failed (fund limits FL2)", async () => {
    const { unmount } = renderFees(feeUser(), inShell, "/dashboard", withFunds(fundsToAssess(0, 0)));
    let card = await panel();
    await waitFor(() => expect(within(card!).getByText("36")).toBeInTheDocument());
    expect(lines(card!).filter(([name]) => name!.startsWith("Limit breaches"))).toEqual([]);
    unmount();

    renderFees(feeUser(), inShell, "/dashboard", serve({ ...waiting, "/managed-funds": "fails" }));
    card = await panel();
    await waitFor(() => expect(lines(card!)).toContainEqual(["Limit breaches, not loaded", "/fund-limits"]));
  });

  it("puts the panel first in the first row, before the net worth card (WF6)", async () => {
    renderFees(feeUser(), inShell, "/dashboard", serve(waiting));

    const card = await panel();
    expect(card).toBeInTheDocument();
    const netWorthLabel = screen.getByText("Total net worth");
    expect(card!.compareDocumentPosition(netWorthLabel) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it("reads the counts of the nav: with the shell and the page drawn, each list call is sent once (WF7)", async () => {
    const { requests } = renderFees(feeUser(), inShell, "/dashboard", serve(waiting));

    const card = await panel();
    expect(card).toBeInTheDocument();
    await waitFor(() => expect(within(card!).getByText("36")).toBeInTheDocument());
    // The nav shows the same number beside its item.
    const navItem = document.querySelector<HTMLElement>('[data-slot="sidebar-group"] a[href="/transfers"]');
    await waitFor(() => expect(navItem).toHaveTextContent("Transfers2"));
    for (const list of lists) {
      expect(requestsTo(requests, "GET", list)).toHaveLength(1);
    }
    const sent = (list: string) => {
      const params = new URL(requestsTo(requests, "GET", list)[0].url).searchParams;
      return [params.get("status"), params.get("pageSize")];
    };
    expect(sent("/in-kind-transfers")).toEqual(["Requested", "1"]);
    expect(sent("/custody-movements")).toEqual(["Unmatched", "1"]);
    expect(sent("/adjustment-requests")).toEqual(["Requested", "1"]);
    const customers = new URL(requestsTo(requests, "GET", "/users/customers")[0].url).searchParams;
    expect([customers.get("dueDiligenceSubmissionStatus"), customers.get("pageSize")]).toEqual(["Submitted", "1"]);
    expect(sent("/screening-hits")).toEqual(["Open,NotAMatchProposed", "1"]);
    expect(sent("/review-reasons")).toEqual(["Open", "1"]);
    expect(sent("/monitoring-alerts")).toEqual(["Open", "1"]);
    expect(sent("/advice-review-reasons")).toEqual(["Open", "1"]);
  });

  it("says Nothing is waiting. and lists the eight lines with 0 when every count is 0 (WF7)", async () => {
    const none = Object.fromEntries(lists.map((list) => [list, 0]));
    renderFees(feeUser(), inShell, "/dashboard", serve(none));

    const card = await panel();
    expect(card).toBeInTheDocument();
    expect(await within(card!).findByText("Nothing is waiting.")).toBeInTheDocument();
    expect(lines(card!)).toEqual([
      dueDiligence("0 waiting for a decision"),
      screeningHits("0 to decide"),
      reviewReasons("0 open"),
      alerts("0 open"),
      adviceReviews("0 open"),
      ["Custody movements, 0 in suspense", "/custody-movements"],
      ["Transfers, 0 waiting for approval", "/transfers"],
      ["Adjustments, 0 waiting for approval", "/adjustments"],
    ]);
    const zeros = within(card!).getAllByText("0");
    expect(zeros).toHaveLength(8);
    for (const zero of zeros) {
      expect(zero).toHaveClass("text-muted-foreground");
      expect(zero).not.toHaveClass("bg-count");
    }
    // The title has no sum.
    expect(card!.querySelectorAll('[data-slot="badge"]')).toHaveLength(0);
    const message = within(card!).getByText("Nothing is waiting.");
    expect(message.compareDocumentPosition(within(card!).getAllByRole("link")[0]) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it("shows Not loaded on a line whose call failed, and no sum in the title (WF7)", async () => {
    renderFees(feeUser(), inShell, "/dashboard", serve({ ...waiting, "/custody-movements": "fails" }));

    const card = await panel();
    expect(card).toBeInTheDocument();
    expect(await within(card!).findByText("Not loaded")).toBeInTheDocument();
    await waitFor(() =>
      expect(lines(card!)).toEqual([
        dueDiligence("1 waiting for a decision"),
        screeningHits("5 to decide"),
        reviewReasons("6 open"),
        alerts("7 open"),
        adviceReviews("8 open"),
        ["Custody movements, not loaded", "/custody-movements"],
        ["Transfers, 2 waiting for approval", "/transfers"],
        ["Adjustments, 4 waiting for approval", "/adjustments"],
      ]),
    );
    expect([...card!.querySelectorAll('[data-slot="badge"]')].map((badge) => badge.textContent)).toEqual(["1", "5", "6", "7", "8", "2", "4"]);
    expect(within(card!).queryByText("Nothing is waiting.")).not.toBeInTheDocument();
  });

  it("shows no count on a line and no sum until its call has answered (WF7)", async () => {
    renderFees(feeUser(), inShell, "/dashboard", serve({ ...waiting, "/in-kind-transfers": "never" }));

    const card = await panel();
    expect(card).toBeInTheDocument();
    await waitFor(() => expect(within(card!).getByText("4")).toBeInTheDocument());
    await waitFor(() => expect(within(card!).getByText("6")).toBeInTheDocument());
    expect(lines(card!)).toEqual([
      dueDiligence("1 waiting for a decision"),
      screeningHits("5 to decide"),
      reviewReasons("6 open"),
      alerts("7 open"),
      adviceReviews("8 open"),
      ["Custody movements, 3 in suspense", "/custody-movements"],
      ["Transfers, waiting for approval", "/transfers"],
      ["Adjustments, 4 waiting for approval", "/adjustments"],
    ]);
    expect([...card!.querySelectorAll('[data-slot="badge"]')].map((badge) => badge.textContent)).toEqual(["1", "5", "6", "7", "8", "3", "4"]);
    expect(within(card!).queryByText("Not loaded")).not.toBeInTheDocument();
    expect(within(card!).queryByText("Nothing is waiting.")).not.toBeInTheDocument();
  });

  it("shows the panel and sends each list call once when the page is drawn alone (WF7, WF15)", async () => {
    const { requests } = renderFees(feeUser(), alone, "/dashboard", serve(waiting));

    const card = await panel();
    expect(card).toBeInTheDocument();
    await waitFor(() => expect(within(card!).getByText("36")).toBeInTheDocument());
    for (const list of lists) {
      expect(requestsTo(requests, "GET", list)).toHaveLength(1);
    }
  });

  it("shows a TenantAdmin of a Tenant that reserves compliance no line Due diligence, Screening hits or Alerts, and sends none of their calls (WF6; screening SC2; account monitoring AM2)", async () => {
    const { requests } = renderFees(feeUser({ compliancePermissions: false }), inShell, "/dashboard", serve(waiting));

    const card = await panel();
    await waitFor(() => expect(within(card!).getByText("23")).toBeInTheDocument());
    expect(lines(card!).map(([label]) => label)).toEqual([
      "Review reasons, 6 open",
      "Advice reviews, 8 open",
      "Custody movements, 3 in suspense",
      "Transfers, 2 waiting for approval",
      "Adjustments, 4 waiting for approval",
    ]);
    expect(requestsTo(requests, "GET", "/screening-hits")).toHaveLength(0);
    expect(requestsTo(requests, "GET", "/users/customers")).toHaveLength(0);
    expect(requestsTo(requests, "GET", "/monitoring-alerts")).toHaveLength(0);
  });

  it.each([
    ["in the shell", inShell],
    ["alone", alone],
  ])("shows an Adviser the panel with the two lines Review reasons and Advice reviews, and sends those two list calls and none of the other six, %s (WF8; review RV2; advice records AR32)", async (_case, routes) => {
    const { requests } = renderFees(adviser(), routes, "/dashboard", serve(waiting));

    const card = await panel();
    expect(card).toBeInTheDocument();
    await waitFor(() => expect(lines(card!)).toEqual([reviewReasons("6 open"), adviceReviews("8 open")]));
    expect(screen.getByText("Total net worth")).toBeInTheDocument();
    expect(requestsTo(requests, "GET", "/review-reasons")).toHaveLength(1);
    expect(requestsTo(requests, "GET", "/advice-review-reasons")).toHaveLength(1);
    for (const list of [...othersThanReview, "/managed-funds"]) {
      expect(requestsTo(requests, "GET", list)).toHaveLength(0);
    }
  });
});

describe("DashboardPage net worth card (work first WF2–WF4, D108)", () => {
  beforeEach(stubDashboardBrowser);

  it("shows the total in the reporting currency as a key figure, with the number of currencies (WF2)", async () => {
    renderDashboard(workedComplete);

    const card = await netWorthCard();
    expect(await within(card).findByText("8,645.60 NZD")).toBeInTheDocument();
    expect(within(card).getByText("In NZD at today's exchange rates · 3 currencies")).toBeInTheDocument();
    expect(within(card).queryByText(/Not counted/)).not.toBeInTheDocument();
    expect(screen.queryByText(/Total in NZD/)).not.toBeInTheDocument();
  });

  it("writes the key figure with the measures of the visual language (WF2)", async () => {
    renderDashboard(workedComplete);

    const card = await netWorthCard();
    expect(within(card).getByText("Total net worth")).toHaveClass("text-xs", "font-semibold", "text-muted-foreground");
    expect(await within(card).findByText("8,645.60 NZD")).toHaveClass(
      "text-2xl",
      "font-semibold",
      "tabular-nums",
      "whitespace-nowrap",
    );
    expect(within(card).getByText(/at today's exchange rates/)).toHaveClass("text-xs", "text-muted-foreground");
  });

  it("says 1 currency for one currency that is not the reporting currency (WF2)", async () => {
    renderDashboard({
      ...worked,
      currencies: [currency("USD", 300, 500)],
      folded: { currency: "NZD", total: 1385.6, complete: true, currencies: [worked.folded.currencies[3]] },
    });

    const card = await netWorthCard();
    expect(await within(card).findByText("1,385.60 NZD")).toBeInTheDocument();
    expect(within(card).getByText("In NZD at today's exchange rates · 1 currency")).toBeInTheDocument();
  });

  it("says the currency only when the only currency is the reporting currency (WF2)", async () => {
    renderDashboard(nzdOnly);

    const card = await netWorthCard();
    expect(await within(card).findByText("6,000.00 NZD")).toBeInTheDocument();
    expect(within(card).getByText("NZD only")).toBeInTheDocument();
    expect(within(card).queryByText(/at today's exchange rates/)).not.toBeInTheDocument();
  });

  it("names each currency the total leaves out, by code, in the attention colour (WF3)", async () => {
    renderDashboard({ ...worked, folded: folded(false) });

    const card = await netWorthCard();
    expect(await within(card).findByText("8,500.00 NZD")).toBeInTheDocument();
    const left = within(card).getByText("Not counted: GBP (no exchange rate), USD (exchange rate too old)");
    expect(left).toHaveClass("text-xs", "text-status-attention-foreground");
    expect(within(card).getByText("In NZD at today's exchange rates · 4 currencies")).toBeInTheDocument();
  });

  it("shows the worked example: 8,645.60 NZD, four currencies, GBP not counted (WF2, WF3)", async () => {
    renderDashboard(worked);

    const card = await netWorthCard();
    expect(await within(card).findByText("8,645.60 NZD")).toBeInTheDocument();
    expect(within(card).getByText("In NZD at today's exchange rates · 4 currencies")).toBeInTheDocument();
    expect(within(card).getByText("Not counted: GBP (no exchange rate)")).toBeInTheDocument();
  });

  it("shows 0 and No balances. when the read has no currency (WF4)", async () => {
    renderDashboard(noBalances);

    const card = await netWorthCard();
    expect(await within(card).findByText("0.00 NZD")).toBeInTheDocument();
    expect(within(card).getByText("No balances.")).toBeInTheDocument();
    expect(screen.getAllByText("No balances.")).toHaveLength(2);
    expect(screen.queryByRole("row", { name: /NZD|USD/ })).not.toBeInTheDocument();
  });
});

function folded(complete: boolean) {
  return complete
    ? {
        currency: "NZD",
        total: 9885.6,
        complete: true,
        currencies: [
          { currency: "NZD", total: 8500, status: "Folded", fx: null, value: 8500 },
          { currency: "USD", total: 800, status: "Folded", fx: { rate: 1.732, date: "2026-03-13", source: "Frankfurter" }, value: 1385.6 },
        ],
      }
    : {
        currency: "NZD",
        total: 8500,
        complete: false,
        currencies: [
          { currency: "GBP", total: 50, status: "NoRate", fx: null, value: null },
          { currency: "NZD", total: 8500, status: "Folded", fx: null, value: 8500 },
          { currency: "USD", total: 800, status: "StaleRate", fx: { rate: 1.7, date: "2026-03-01", source: "Frankfurter" }, value: null },
        ],
      };
}

/* adviser-portal-dashboard-net-worth-parts (UI5). The fixture is example 1 of net-worth-breakdown-fold §1.1: NZD is
 * the reporting currency, USD is folded at 1.732 and the JPY rate is too old, so JPY is folded nowhere in the read. */

const usdRate = { rate: 1.732, date: "2026-12-03", source: "Frankfurter" };
const jpyRate = { rate: 0.0105, date: "2026-11-20", source: "Frankfurter" };

type Line = {
  currency: string;
  total: number;
  status: string;
  fx: { rate: number; date: string; source: string } | null;
  value: number | null;
};

function foldNzd(total: number): Line {
  return { currency: "NZD", total, status: "Folded", fx: null, value: total };
}

function foldUsd(total: number): Line {
  return { currency: "USD", total, status: "Folded", fx: usdRate, value: Math.round(total * 1.732 * 100) / 100 };
}

function foldJpy(total: number): Line {
  return { currency: "JPY", total, status: "StaleRate", fx: jpyRate, value: null };
}

/** The folded of an entry: its lines by code, the total of the folded ones, complete when every one is folded. */
function foldOf(...lines: Line[]) {
  const sorted = [...lines].sort((a, b) => a.currency.localeCompare(b.currency));
  return {
    currency: "NZD",
    total: Math.round(sorted.reduce((sum, line) => sum + (line.value ?? 0), 0) * 100) / 100,
    complete: sorted.every((line) => line.status === "Folded"),
    currencies: sorted,
  };
}

const customerA = "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa";
const customerB = "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb";

const parts = {
  asOf: "2026-12-03T01:00:00.000Z",
  currencies: [currency("JPY", 0, 1200000), currency("NZD", 3500, 1200), currency("USD", 200, 800)],
  folded: foldOf(foldJpy(1200000), foldNzd(4700), foldUsd(1000)),
  breakdowns: {
    byCustomer: [
      { customerId: customerA, name: "Customer A", currencies: [], folded: foldOf(foldNzd(2200), foldUsd(1000)) },
      { customerId: customerB, name: "Customer B", currencies: [], folded: foldOf(foldJpy(1200000), foldNzd(2500)) },
    ],
    byAccountType: [
      { type: "Bank", currencies: [], folded: foldOf(foldNzd(2500)) },
      { type: "Brokerage", currencies: [], folded: foldOf(foldJpy(1200000), foldNzd(2200), foldUsd(1000)) },
    ],
    byCustodyMode: [
      { custodyMode: "Custodial", currencies: [currency("NZD", 1000, 1200)], folded: foldOf(foldNzd(2200)) },
      {
        custodyMode: "External",
        currencies: [currency("JPY", 0, 1200000), currency("NZD", 2500, 0), currency("USD", 200, 800)],
        folded: foldOf(foldJpy(1200000), foldNzd(2500), foldUsd(1000)),
      },
    ],
    topHoldings: [
      { instrumentId: "u", symbol: "UUU", quantity: 20, marketValue: 800, currency: "USD", folded: { status: "Folded", fx: usdRate, value: 1385.6 } },
      { instrumentId: "a", symbol: "AAA", quantity: 100, marketValue: 1200, currency: "NZD", folded: { status: "Folded", fx: null, value: 1200 } },
      { instrumentId: "n", symbol: "NNN", quantity: 10, marketValue: 0, currency: "USD", folded: { status: "Folded", fx: usdRate, value: 0 } },
      { instrumentId: "j", symbol: "JJJ", quantity: 1000, marketValue: 1200000, currency: "JPY", folded: { status: "StaleRate", fx: jpyRate, value: null } },
    ],
  },
};

/** A line of amounts: each amount is a part of its own, so the matcher reads the whole line. */
function amountsLine(text: string) {
  return (_content: string, element: Element | null) => element?.tagName === "P" && element.textContent === text;
}

/** A section of the page by its title, once the currencies have answered, so that amounts are formatted. */
async function sectionOf(title: string) {
  const heading = await screen.findByRole("heading", { name: title });
  const section = heading.closest("section")!;
  await waitFor(() => expect(within(section).queryAllByText(/\.00/).length).toBeGreaterThan(0));
  return section;
}

describe("DashboardPage By customer (net worth parts NP7–NP9)", () => {
  beforeEach(stubDashboardBrowser);

  it("has the columns Customer and Net in the reporting currency, the value numeric with no code (NP7)", async () => {
    renderDashboard(parts);

    const table = within(await sectionOf("By customer")).getByRole("table");
    expect(cellTexts(table)).toEqual([
      ["Customer", "Net in NZD"],
      ["Customer A2,200.00 NZD · 1,000.00 USD", "3,932.00"],
      ["Customer B1,200,000 JPY · 2,500.00 NZD", "2,500.00Not counting JPY"],
    ]);
    const [header, first] = within(table).getAllByRole("row");
    expect(header.children[1]).toHaveClass("text-right", "tabular-nums");
    expect(first.children[1]).toHaveClass("text-right", "tabular-nums");
    expect(within(table).getByRole("link", { name: "Customer A" })).toHaveAttribute("href", `/customers/${customerA}`);
  });

  it("writes the amounts under the name, by code, and none for an entry in the reporting currency only (NP8)", async () => {
    renderDashboard({
      ...parts,
      breakdowns: {
        ...parts.breakdowns,
        byCustomer: [
          { customerId: customerA, name: "Customer A", currencies: [], folded: foldOf(foldUsd(1000), foldNzd(2200)) },
          { customerId: customerB, name: "Customer B", currencies: [], folded: foldOf(foldNzd(2500)) },
        ],
      },
    });

    const section = await sectionOf("By customer");
    const amounts = within(section).getByText(amountsLine("2,200.00 NZD · 1,000.00 USD"));
    expect(amounts).toHaveClass("text-xs", "text-muted-foreground");
    const rowB = within(section).getByRole("row", { name: /Customer B/ });
    expect([...rowB.children].map((cell) => cell.textContent)).toEqual(["Customer B", "2,500.00"]);
  });

  it("names the currencies an entry leaves out, and shows Not converted for an entry with nothing folded (NP9)", async () => {
    renderDashboard({
      ...parts,
      breakdowns: {
        ...parts.breakdowns,
        byCustomer: [
          ...parts.breakdowns.byCustomer,
          { customerId: "cccccccc-cccc-cccc-cccc-cccccccccccc", name: "Customer C", currencies: [], folded: foldOf(foldJpy(5000)) },
        ],
      },
    });

    const section = await sectionOf("By customer");
    const left = within(section).getByText("Not counting JPY");
    expect(left).toHaveClass("text-xs", "text-status-attention-foreground");
    const rowC = within(section).getByRole("row", { name: /Customer C/ });
    expect([...rowC.children].map((cell) => cell.textContent)).toEqual(["Customer C5,000 JPY", "Not converted"]);
    expect(within(rowC).getByText("Not converted")).toHaveClass("text-status-attention-foreground");
  });
});

function customerEntry(name: string, id: string, ...lines: Line[]) {
  return { customerId: id, name, currencies: [], folded: foldOf(...lines) };
}

function withCustomers(byCustomer: ReturnType<typeof customerEntry>[]) {
  return { ...parts, breakdowns: { ...parts.breakdowns, byCustomer } };
}

/** The names of the rows of By customer, in the order of the page. */
function customerNames(section: HTMLElement) {
  return within(within(section).getByRole("table"))
    .getAllByRole("row")
    .slice(1)
    .map((row) => within(row).getByRole("link").textContent);
}

describe("DashboardPage By customer order and the first 10 (net worth parts NP10, NP11)", () => {
  beforeEach(stubDashboardBrowser);

  it("ranks the customers by value, then by name and id, and those with nothing folded last by name (NP10)", async () => {
    renderDashboard(
      withCustomers([
        customerEntry("Ada", "id-ada", foldJpy(100)),
        customerEntry("Bea", "id-bea", foldNzd(100)),
        customerEntry("Cal", "id-cal", foldJpy(9000)),
        customerEntry("Dee", "id-dee-2", foldNzd(100)),
        customerEntry("Dee", "id-dee-1", foldNzd(100)),
        customerEntry("Eve", "id-eve", foldNzd(500)),
        customerEntry("Fay", "id-fay", foldNzd(50), foldJpy(1000000)),
      ]),
    );

    const section = await sectionOf("By customer");
    expect(customerNames(section)).toEqual(["Eve", "Bea", "Dee", "Dee", "Fay", "Ada", "Cal"]);
    const dees = within(section).getAllByRole("link", { name: "Dee" });
    expect(dees.map((link) => link.getAttribute("href"))).toEqual(["/customers/id-dee-1", "/customers/id-dee-2"]);
  });

  it("puts Customer A before Customer B in the worked example (NP10)", async () => {
    renderDashboard(withCustomers([...parts.breakdowns.byCustomer].reverse()));

    expect(customerNames(await sectionOf("By customer"))).toEqual(["Customer A", "Customer B"]);
  });

  it("shows the first 10 rows and a button that shows every row and then the first 10 again, with no call (NP11)", async () => {
    const eleven = Array.from({ length: 11 }, (_, index) =>
      customerEntry(`Customer ${String(index + 1).padStart(2, "0")}`, `id-${index}`, foldNzd(1000 - index)),
    );
    const { fetchMock } = renderDashboard(withCustomers(eleven));

    const section = await sectionOf("By customer");
    expect(customerNames(section)).toHaveLength(10);
    expect(customerNames(section).at(-1)).toBe("Customer 10");
    const calls = fetchMock.mock.calls.length;

    fireEvent.click(within(section).getByRole("button", { name: "Show all 11" }));
    expect(customerNames(section)).toHaveLength(11);
    expect(customerNames(section).at(-1)).toBe("Customer 11");

    fireEvent.click(within(section).getByRole("button", { name: "Show the first 10" }));
    expect(customerNames(section)).toHaveLength(10);
    expect(within(section).getByRole("button", { name: "Show all 11" })).toBeInTheDocument();
    expect(fetchMock.mock.calls.length).toBe(calls);
  });

  it("has no button with 10 customers or fewer (NP11)", async () => {
    const ten = Array.from({ length: 10 }, (_, index) => customerEntry(`Customer ${index}`, `id-${index}`, foldNzd(100 + index)));
    renderDashboard(withCustomers(ten));

    const section = await sectionOf("By customer");
    expect(customerNames(section)).toHaveLength(10);
    expect(within(section).queryByRole("button")).not.toBeInTheDocument();
  });
});

describe("DashboardPage By account type (net worth parts NP12)", () => {
  beforeEach(stubDashboardBrowser);

  it("has Type, the net in the reporting currency and the share, the largest first (NP12)", async () => {
    renderDashboard(parts);

    const section = await sectionOf("By account type");
    const table = within(section).getByRole("table");
    expect(cellTexts(table)).toEqual([
      ["Type", "Net in NZD", "Share of net worth"],
      ["Brokerage1,200,000 JPY · 2,200.00 NZD · 1,000.00 USD", "3,932.00Not counting JPY", "61.1%"],
      ["Bank", "2,500.00", "38.9%"],
    ]);
    const [header, first] = within(table).getAllByRole("row");
    for (const cell of [header.children[1], header.children[2], first.children[1], first.children[2]]) {
      expect(cell).toHaveClass("text-right", "tabular-nums");
    }
    const bar = first.children[2].querySelector('[data-slot="share-bar"]');
    expect(bar).toHaveAttribute("aria-hidden", "true");
    expect(within(first).getByText("Not counting JPY")).toHaveClass("text-status-attention-foreground");
  });

  it("breaks a tie by the type, and shows Not converted across the last two columns for nothing folded (NP12)", async () => {
    renderDashboard({
      ...parts,
      breakdowns: {
        ...parts.breakdowns,
        byAccountType: [
          { type: "Bank", currencies: [], folded: foldOf(foldNzd(2500)) },
          { type: "Brokerage", currencies: [], folded: foldOf(foldNzd(2500)) },
          { type: "Cash", currencies: [], folded: foldOf(foldJpy(5000)) },
        ],
      },
    });

    const table = within(await sectionOf("By account type")).getByRole("table");
    const rows = cellTexts(table).slice(1);
    expect(rows.map(([type]) => type)).toEqual(["Bank", "Brokerage", "Cash5,000 JPY"]);
    expect(rows[2]).toEqual(["Cash5,000 JPY", "Not converted"]);
    const cash = within(table).getAllByRole("row")[3];
    expect(cash.children[1]).toHaveAttribute("colspan", "2");
    expect(within(cash).getByText("Not converted")).toHaveClass("text-status-attention-foreground");
  });

  it("draws no share column when the total is 0 or below (NP12)", async () => {
    renderDashboard({
      ...parts,
      folded: { ...parts.folded, total: 0 },
    });

    const table = within(await sectionOf("By account type")).getByRole("table");
    expect(cellTexts(table)[0]).toEqual(["Type", "Net in NZD"]);
  });
});

describe("DashboardPage Top holdings (net worth parts NP13, NP14)", () => {
  beforeEach(stubDashboardBrowser);

  it("has the value in the reporting currency and the share, in the order sent, every column but Symbol numeric (NP13, NP14)", async () => {
    renderDashboard(parts);

    const table = within(await sectionOf("Top holdings")).getByRole("table", { name: "Top holdings" });
    expect(cellTexts(table)).toEqual([
      ["Symbol", "Quantity", "Market value", "In NZD", "Share"],
      ["UUU", "20", "800.00 USD", "1,385.60", "21.5%"],
      ["AAA", "100", "1,200.00 NZD", "1,200.00", "18.7%"],
      ["NNN", "10", "0.00 USD", "0.00", "0.0%"],
      ["JJJ", "1,000", "1,200,000 JPY", "Not converted (exchange rate too old)"],
    ]);
    const rows = within(table).getAllByRole("row");
    for (const row of rows.slice(0, 2)) {
      expect(row.children[0]).toHaveClass("text-left");
      for (const cell of [...row.children].slice(1)) {
        expect(cell).toHaveClass("text-right", "tabular-nums");
      }
    }
    expect(table.querySelector('[data-slot="share-bar"]')).toBeNull();
    const jjj = rows[4].children[3];
    expect(jjj).toHaveAttribute("colspan", "2");
    expect(jjj).toHaveClass("text-status-attention-foreground");
  });

  it("says no exchange rate for a holding whose currency has none, and has no share column for a total of 0 (NP14)", async () => {
    renderDashboard({
      ...parts,
      folded: { ...parts.folded, total: 0 },
      breakdowns: {
        ...parts.breakdowns,
        topHoldings: [
          { ...parts.breakdowns.topHoldings[1], folded: { status: "Folded", fx: null, value: 0 } },
          { ...parts.breakdowns.topHoldings[3], folded: { status: "NoRate", fx: null, value: null } },
        ],
      },
    });

    const table = within(await sectionOf("Top holdings")).getByRole("table", { name: "Top holdings" });
    expect(cellTexts(table)).toEqual([
      ["Symbol", "Quantity", "Market value", "In NZD"],
      ["AAA", "100", "1,200.00 NZD", "0.00"],
      ["JJJ", "1,000", "1,200,000 JPY", "Not converted (no exchange rate)"],
    ]);
    expect(within(table).getAllByRole("row")[2].children[3]).toHaveAttribute("colspan", "1");
  });
});

describe("DashboardPage with the reporting currency only (net worth parts NP15)", () => {
  beforeEach(stubDashboardBrowser);

  const nzdParts = {
    ...parts,
    currencies: [currency("NZD", 4800, 1200)],
    folded: foldOf(foldNzd(6000)),
    breakdowns: {
      byCustomer: [
        customerEntry("Customer A", customerA, foldNzd(3500)),
        customerEntry("Customer B", customerB, foldNzd(2500)),
      ],
      byAccountType: [{ type: "Bank", currencies: [], folded: foldOf(foldNzd(6000)) }],
      byCustodyMode: [{ custodyMode: "External", currencies: [currency("NZD", 4800, 1200)], folded: foldOf(foldNzd(6000)) }],
      topHoldings: [parts.breakdowns.topHoldings[1]],
    },
  };

  it("has no In NZD column in Top holdings, and keeps the share (NP15)", async () => {
    renderDashboard(nzdParts);

    const table = within(await sectionOf("Top holdings")).getByRole("table", { name: "Top holdings" });
    expect(cellTexts(table)).toEqual([
      ["Symbol", "Quantity", "Market value", "Share"],
      ["AAA", "100", "1,200.00 NZD", "20.0%"],
    ]);
  });

  it("shows no amounts under the name of any entry (NP15)", async () => {
    renderDashboard(nzdParts);

    const customers = within(await sectionOf("By customer")).getByRole("table");
    expect(cellTexts(customers).slice(1)).toEqual([
      ["Customer A", "3,500.00"],
      ["Customer B", "2,500.00"],
    ]);
    const types = within(await sectionOf("By account type")).getByRole("table");
    expect(cellTexts(types).slice(1)).toEqual([["Bank", "6,000.00", "100.0%"]]);
  });
});

/** The two lines of the net worth card, each by its whole text, once the amounts are formatted. */
async function cardLines() {
  const card = await netWorthCard();
  await waitFor(() => expect(within(card).queryAllByText(/\.00 NZD/).length).toBeGreaterThan(1));
  return { card, lines: [...card.querySelectorAll<HTMLElement>('[data-slot="net-worth-part"]')] };
}

function withCustodyEntries(byCustodyMode: { custodyMode: string; currencies: never[]; folded: ReturnType<typeof foldOf> }[]) {
  return { ...parts, breakdowns: { ...parts.breakdowns, byCustodyMode } };
}

describe("DashboardPage net worth card in two parts (net worth parts NP2–NP6)", () => {
  beforeEach(stubDashboardBrowser);

  it("shows funds under management and External assets under the total, each with its value and share (NP2, NP3)", async () => {
    renderDashboard(parts);

    const { card, lines } = await cardLines();
    expect(lines.map((line) => line.textContent)).toEqual([
      "Funds under managementCustodial accounts2,200.00 NZD34.2%",
      "External assetsExternal accounts · 1,200,000 JPY · 2,500.00 NZD · 1,000.00 USD4,232.00 NZD65.8%Not counting JPY",
    ]);
    expect(within(lines[1]).getByText("Not counting JPY")).toHaveClass("text-xs", "text-status-attention-foreground");
    expect(within(lines[0]).getByText("2,200.00 NZD")).toHaveClass("tabular-nums");
    const marks = lines.map((line) => line.querySelector('[data-slot="net-worth-part-mark"]'));
    expect(marks[0]).toHaveClass("bg-primary");
    expect(marks[1]).toHaveClass("bg-chart-2");
    expect(marks.every((mark) => mark?.getAttribute("aria-hidden") === "true")).toBe(true);
    // The total above them is the work first key figure.
    expect(within(card).getByText("6,432.00 NZD")).toBeInTheDocument();
    expect(within(card).getByText("Not counted: JPY (exchange rate too old)")).toBeInTheDocument();
  });

  it("draws the parts bar above the two lines, each part as wide as its share (NP5)", async () => {
    renderDashboard(parts);

    const { card, lines } = await cardLines();
    const bar = card.querySelector<HTMLElement>('[data-slot="parts-bar"]');
    expect(bar).not.toBeNull();
    expect(bar!.compareDocumentPosition(lines[0]) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    const widths = [...bar!.querySelectorAll<HTMLElement>('[data-slot="parts-bar-part"]')].map((part) => part.style.width);
    expect(widths).toEqual(["34.2%", "65.8%"]);
  });

  it("shows Not converted and no share for an entry with nothing folded, and no part of the bar for it (NP3, NP5)", async () => {
    renderDashboard(
      withCustodyEntries([
        { custodyMode: "Custodial", currencies: [], folded: foldOf(foldNzd(2200)) },
        { custodyMode: "External", currencies: [], folded: foldOf(foldJpy(1200000)) },
      ]),
    );

    const { card, lines } = await cardLines();
    expect(lines[1].textContent).toBe("External assetsExternal accounts · 1,200,000 JPY" + "Not converted");
    expect(within(lines[1]).getByText("Not converted")).toHaveClass("text-status-attention-foreground");
    expect(card.querySelectorAll('[data-slot="parts-bar-part"]')).toHaveLength(1);
  });

  it("keeps the line of a custody mode with no entry, with None and no share (NP4)", async () => {
    renderDashboard(withCustodyEntries([{ custodyMode: "External", currencies: [], folded: foldOf(foldNzd(2500), foldUsd(1000)) }]));

    const { lines } = await cardLines();
    expect(lines.map((line) => line.textContent)).toEqual([
      "Funds under managementCustodial accountsNone",
      "External assetsExternal accounts · 2,500.00 NZD · 1,000.00 USD4,232.00 NZD65.8%",
    ]);
    expect(within(lines[0]).getByText("None")).toHaveClass("text-muted-foreground");
  });

  it("has no bar and no line with no entry at all, and reads as WF4 with no balances (NP4)", async () => {
    renderDashboard(noBalances);

    const card = await netWorthCard();
    expect(await within(card).findByText("0.00 NZD")).toBeInTheDocument();
    expect(within(card).getByText("No balances.")).toBeInTheDocument();
    expect(card.querySelector('[data-slot="net-worth-part"]')).toBeNull();
    expect(card.querySelector('[data-slot="parts-bar"]')).toBeNull();
  });

  it("shows no share and no bar when the total is 0 or below (NP4)", async () => {
    renderDashboard({ ...parts, folded: { ...parts.folded, total: 0 } });

    const { card, lines } = await cardLines();
    expect(lines.map((line) => line.textContent)).toEqual([
      "Funds under managementCustodial accounts2,200.00 NZD",
      "External assetsExternal accounts · 1,200,000 JPY · 2,500.00 NZD · 1,000.00 USD4,232.00 NZDNot counting JPY",
    ]);
    expect(card.querySelector('[data-slot="parts-bar"]')).toBeNull();
  });

  it("shows the total the server sent, not the sum of the two parts (NP6)", async () => {
    renderDashboard({ ...parts, folded: { ...parts.folded, total: 6432.01 } });

    const { card, lines } = await cardLines();
    expect(within(card).getByText("6,432.01 NZD")).toBeInTheDocument();
    expect(lines.map((line) => within(line).getByText(/NZD$/, { selector: ".tabular-nums" }).textContent)).toEqual([
      "2,200.00 NZD",
      "4,232.00 NZD",
    ]);
  });
});
