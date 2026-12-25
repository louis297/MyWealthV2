import { configureStore } from "@reduxjs/toolkit";
import { fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { Provider } from "react-redux";
import { createMemoryRouter, RouterProvider } from "react-router";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { AccountValuationPage } from "@/features/accounts/AccountValuationPage";
import type { AccountValuation, StoredValuationOfDay, ValuationHolding } from "@/features/accounts/accountsApi";
import { externalNote } from "@/features/accounts/custodyLabel";
import { sessionSlice, setCurrentUser } from "@/features/session/sessionSlice";
import { api } from "@/shared/api/api";

const accountId = "account-1";
const pagePath = `/accounts/${accountId}/valuation`;

const me = {
  id: "cccccccc-cccc-cccc-cccc-cccccccccccc",
  name: "Cee Customer",
  email: "cee@firm.example",
  role: "customer",
  status: "Active",
  tenantId: "tttttttt-tttt-tttt-tttt-tttttttttttt",
  tenantCode: "firm",
  adviserId: null,
  rowVersion: "AAAA",
};

function account(overrides: Record<string, unknown> = {}) {
  return {
    id: accountId,
    name: "Everyday",
    type: "Brokerage",
    custodyMode: "External",
    currency: "USD",
    cashBalance: 0,
    status: "Open",
    valuedThrough: null,
    ...overrides,
  };
}

/** A Custodial account in NZD, stored through 2026-08-06. */
const custodial = (overrides: Record<string, unknown> = {}) =>
  account({ name: "Managed", custodyMode: "Custodial", currency: "NZD", valuedThrough: "2026-08-06", ...overrides });

function line(overrides: Partial<ValuationHolding> = {}): ValuationHolding {
  return {
    instrumentId: "dddddddd-dddd-dddd-dddd-dddddddddddd",
    symbol: "PPP",
    name: "PPP Holdings",
    quantity: 260,
    ledgerQuantity: 260,
    status: "Valued",
    price: { amount: 8, currency: "USD", date: "2026-03-25", source: "EODHD" },
    marketValue: 2080,
    fx: null,
    value: 2080,
    costStatus: "Known",
    cost: 1768,
    costCurrency: "USD",
    averageCost: 6.8,
    unrealisedGain: 312,
    ...overrides,
  };
}

function valuation(overrides: Partial<AccountValuation> = {}): AccountValuation {
  return {
    accountId,
    date: "2026-03-25",
    currency: "USD",
    cash: 500,
    holdings: [line()],
    holdingsValue: 2080,
    total: 2580,
    complete: true,
    unvaluedCount: 0,
    ...overrides,
  };
}

function stored(overrides: Partial<StoredValuationOfDay> = {}): StoredValuationOfDay {
  return {
    ...valuation({ currency: "NZD" }),
    runId: "99999999-9999-9999-9999-999999999999",
    valuedAt: "2026-08-07T13:00:00Z",
    ...overrides,
  };
}

function json(body: unknown, status = 200) {
  return new Response(JSON.stringify(body), { status, headers: { "Content-Type": "application/json" } });
}

const notFound = () => new Response("", { status: 404 });

type Answers = {
  account?: unknown;
  live?: (date: string) => Response;
  stored?: (date: string) => Response;
};

/** Renders the page at `path`, answering the account item and the two reads; anything else is a 404. */
function renderPage(path: string, answers: Answers) {
  const store = configureStore({
    reducer: { session: sessionSlice.reducer, [api.reducerPath]: api.reducer },
    middleware: (getDefault) => getDefault().concat(api.middleware),
  });
  store.dispatch(setCurrentUser(me));

  const requests: string[] = [];
  vi.mocked(fetch).mockImplementation(async (input, init) => {
    const request = input instanceof Request ? input : new Request(String(input), init);
    const url = new URL(request.url);
    requests.push(`${url.pathname}${url.search}`);
    if (url.pathname === `/api/accounts/${accountId}` && answers.account !== undefined) {
      return json(answers.account);
    }
    if (url.pathname === `/api/accounts/${accountId}/valuation` && answers.live) {
      return answers.live(url.searchParams.get("date") ?? "");
    }
    const storedDay = url.pathname.match(/^\/api\/accounts\/account-1\/valuations\/(.+)$/);
    if (storedDay && answers.stored) {
      return answers.stored(storedDay[1]);
    }
    return notFound();
  });

  const router = createMemoryRouter(
    [
      { path: "/accounts/:id/valuation", element: <AccountValuationPage /> },
      { path: "/accounts/:id", element: <p>account page</p> },
    ],
    { initialEntries: [path] },
  );
  render(
    <Provider store={store}>
      <RouterProvider router={router} />
    </Provider>,
  );
  const reads = () =>
    requests
      .filter((request) => request.startsWith(`/api/accounts/${accountId}/valuation`))
      .map((request) => request.replace(`/api/accounts/${accountId}`, ""));
  return { router, reads };
}

describe("Customer Portal Value on a day", () => {
  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
    vi.stubGlobal("location", {
      origin: "http://localhost:3000",
      pathname: pagePath,
      search: "",
      href: `http://localhost:3000${pagePath}`,
      assign: vi.fn(),
    });
    // Today (UTC) is 2026-11-30, 16:00 in New Zealand; the last final day is 2026-11-28.
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date("2026-11-30T03:00:00Z"));
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  describe("the day picker (C54)", () => {
    const external = (): Answers => ({ account: account(), live: (date) => json(valuation({ date })) });
    const dayInput = () => screen.getByLabelText("Day (UTC)");

    it("shows today (UTC) with no date, with no day after it offered", async () => {
      renderPage(pagePath, external());

      expect(await screen.findByLabelText("Day (UTC)")).toHaveValue("2026-11-30");
      expect(dayInput()).toHaveAttribute("max", "2026-11-30");
      expect(screen.queryByRole("link", { name: "Next day" })).not.toBeInTheDocument();
    });

    it("shows the day of the address, or today (UTC) for a value that is not a date", async () => {
      renderPage(`${pagePath}?date=2026-02-30`, external());

      expect(await screen.findByLabelText("Day (UTC)")).toHaveValue("2026-11-30");
    });

    it("shows the day in UTC and the end of the day in local time", async () => {
      renderPage(`${pagePath}?date=2026-03-25`, external());

      expect(await screen.findByLabelText("Day (UTC)")).toHaveValue("2026-03-25");
      expect(
        screen.getByText("2026-03-25 UTC. It counts every transaction with a booked time before 2026-03-26 13:00."),
      ).toBeInTheDocument();
    });

    it("puts the chosen day in the address, and moves a day back and forward", async () => {
      const { router, reads } = renderPage(`${pagePath}?date=2026-03-25`, external());
      // The first read goes out once the account item has answered; a day chosen before that would skip it.
      await waitFor(() => expect(reads()).toEqual(["/valuation?date=2026-03-25"]));

      fireEvent.change(screen.getByLabelText("Day (UTC)"), { target: { value: "2026-03-20" } });
      fireEvent.click(screen.getByRole("button", { name: "Show" }));
      await waitFor(() => expect(router.state.location.search).toBe("?date=2026-03-20"));
      // A day whose read still runs is not read again when the page comes back to it.
      await screen.findByText("Totals");

      fireEvent.click(screen.getByRole("link", { name: "Previous day" }));
      await waitFor(() => expect(router.state.location.search).toBe("?date=2026-03-19"));
      fireEvent.click(screen.getByRole("link", { name: "Next day" }));
      await waitFor(() => expect(router.state.location.search).toBe("?date=2026-03-20"));

      await waitFor(() =>
        expect(reads()).toEqual([
          "/valuation?date=2026-03-25",
          "/valuation?date=2026-03-20",
          "/valuation?date=2026-03-19",
          "/valuation?date=2026-03-20",
        ]),
      );
    });

    it("asks for a day, refuses a day after today (UTC), and sends no request", async () => {
      const { reads } = renderPage(`${pagePath}?date=2026-03-25`, external());
      await waitFor(() => expect(reads()).toEqual(["/valuation?date=2026-03-25"]));

      fireEvent.change(dayInput(), { target: { value: "" } });
      fireEvent.click(screen.getByRole("button", { name: "Show" }));
      expect(await screen.findByText("Choose a day.")).toBeInTheDocument();
      expect(dayInput()).toHaveAccessibleDescription(expect.stringContaining("Choose a day."));

      fireEvent.change(dayInput(), { target: { value: "2026-12-01" } });
      fireEvent.click(screen.getByRole("button", { name: "Show" }));
      expect(
        await screen.findByText("Choose 2026-11-30 or earlier. Days are UTC days, and it is 2026-11-30 in UTC now."),
      ).toBeInTheDocument();
      expect(reads()).toEqual(["/valuation?date=2026-03-25"]);
    });

    it("refuses a day after today (UTC) in the address and sends no request", async () => {
      const { reads } = renderPage(`${pagePath}?date=2026-12-01`, external());

      expect(
        await screen.findByText("Choose 2026-11-30 or earlier. Days are UTC days, and it is 2026-11-30 in UTC now."),
      ).toBeInTheDocument();
      expect(reads()).toEqual([]);
    });

    it("shows a 400 on Date under the input", async () => {
      const message = "A valuation can be read only for today or a past day.";
      renderPage(pagePath, {
        account: account(),
        live: () => json({ status: 400, errors: { Date: [message] } }, 400),
      });

      expect(await screen.findByText(message)).toBeInTheDocument();
      expect(dayInput()).toHaveAccessibleDescription(expect.stringContaining(message));
    });
  });

  describe("the figures (C55, C56)", () => {
    function total(label: string) {
      return screen.getByText(label, { selector: "dt" }).parentElement!.querySelector("dd")!.textContent;
    }

    function rows() {
      return within(screen.getByRole("table", { name: "Holdings" })).getAllByRole("row").slice(1);
    }

    function cells(row: HTMLElement) {
      return within(row).getAllByRole("cell").map((cell) => cell.textContent);
    }

    async function renderDay(holdings: ValuationHolding[], overrides: Partial<AccountValuation> = {}) {
      renderPage(`${pagePath}?date=2026-03-25`, {
        account: account(),
        live: (date) => json(valuation({ date, holdings, ...overrides })),
      });
      await screen.findByText("Cash", { selector: "dt" });
    }

    const unavailable = "The cost of some holdings is not available for this day. Contact your adviser.";
    const priced =
      "Cost and gain or loss are in the currency each holding is priced in. A gain or loss is the value less the cost on this day; nothing has been sold.";

    it("shows Cash, Holdings and Total in the account's currency, with its minor unit (C86)", async () => {
      await renderDay([line()]);

      expect(total("Cash")).toBe("500.00 USD");
      expect(total("Holdings")).toBe("2,080.00 USD");
      expect(total("Total")).toBe("2,580.00 USD");
    });

    it("has the seven columns in the Customer's words, and the line of L1", async () => {
      await renderDay([line()]);

      const headers = within(screen.getByRole("table", { name: "Holdings" }))
        .getAllByRole("columnheader")
        .map((header) => header.textContent);
      expect(headers).toEqual(["Holding", "Quantity", "Price", "Value (USD)", "Cost", "Average cost", "Gain or loss"]);
      // C85: every column but Holding is numeric, in its header and in its cells.
      const numeric = (cells: HTMLElement[]) => cells.map((cell) => cell.classList.contains("text-right"));
      const table = screen.getByRole("table", { name: "Holdings" });
      expect(numeric(within(table).getAllByRole("columnheader"))).toEqual([false, true, true, true, true, true, true]);
      expect(numeric(within(rows()[0]).getAllByRole("cell"))).toEqual([false, true, true, true, true, true, true]);
      expect(cells(rows()[0])).toEqual(["PPPPPP Holdings", "260", "8 USD", "2,080.00 USD", "1,768.00 USD", "6.8 USD", "312.00 USD"]);
    });

    it("shows the market value and the rate under a converted value, and the date of an older price", async () => {
      renderPage(`${pagePath}?date=2026-08-05`, {
        account: custodial(),
        stored: (date) =>
          json(
            stored({
              date,
              holdings: [
                line({
                  symbol: "RRR.SIM",
                  name: "RRR Simulated",
                  quantity: 150,
                  ledgerQuantity: 150,
                  price: { amount: 22, currency: "USD", date: "2026-08-04", source: "Simulator" },
                  marketValue: 3300,
                  fx: { rate: 1.7, date: "2026-08-05", source: "Frankfurter" },
                  value: 5610,
                  cost: 2250,
                  averageCost: 15,
                  unrealisedGain: 1050,
                }),
              ],
            }),
          ),
      });
      await screen.findByRole("table", { name: "Holdings" });

      expect(cells(rows()[0]).slice(2, 4)).toEqual([
        "22 USDas of 2026-08-04",
        "5,610.00 NZD3,300.00 USD1 USD = 1.7 NZD (as of 2026-08-05)",
      ]);
    });

    it("shows the quantity alone, without the ledger quantity", async () => {
      await renderDay([line({ quantity: 100, ledgerQuantity: 50 })]);

      expect(cells(rows()[0])[1]).toBe("100");
      expect(screen.queryByText(/in the ledger/)).not.toBeInTheDocument();
    });

    it.each(["NoPrice", "StalePrice", "NoRate", "NegativeQuantity", "Halted"])(
      "shows a %s line as could not be valued, with no reason",
      async (status) => {
        await renderDay([line({ status, value: null, unrealisedGain: null })], { complete: false, unvaluedCount: 1 });

        const value = within(rows()[0]).getAllByRole("cell")[3];
        expect(value.textContent).toBe("Could not be valued on this day.");
        expect(screen.getByText("Some holdings could not be valued on this day. The total leaves them out.")).toBeInTheDocument();
      },
    );

    it("shows a loss with a minus sign", async () => {
      await renderDay([line({ unrealisedGain: -120 })]);

      expect(cells(rows()[0])[6]).toBe("-120.00 USD");
    });

    it("says there are no holdings, with no table and no note", async () => {
      await renderDay([], { holdingsValue: 0, total: 500 });

      expect(screen.getByText("No holdings on this day.")).toBeInTheDocument();
      expect(screen.queryByRole("table", { name: "Holdings" })).not.toBeInTheDocument();
      expect(screen.queryByText(priced)).not.toBeInTheDocument();
    });

    it("shows Not available for a cost that is not known or not stored, and says so once", async () => {
      await renderDay([
        line({ costStatus: "WalkFault", cost: null, averageCost: null, unrealisedGain: null }),
        line({
          instrumentId: "ffffffff-ffff-ffff-ffff-ffffffffffff",
          symbol: "QQQ",
          costStatus: "NotRecorded",
          cost: null,
          costCurrency: null,
          averageCost: null,
          unrealisedGain: null,
        }),
      ]);

      expect(cells(rows()[0]).slice(4)).toEqual(["Not available", "—", "—"]);
      expect(cells(rows()[1]).slice(4)).toEqual(["Not available", "—", "—"]);
      expect(screen.getAllByText(unavailable)).toHaveLength(1);
    });

    it("says nothing about the cost when every cost is known, and explains cost and gain under the table", async () => {
      await renderDay([line()]);

      expect(screen.queryByText(unavailable)).not.toBeInTheDocument();
      expect(screen.getByText(priced)).toBeInTheDocument();
    });
  });

  describe("the read (C54)", () => {
    const answers = (item: unknown): Answers => ({
      account: item,
      live: (date) => json(valuation({ date, currency: "NZD" })),
      stored: (date) => json(stored({ date })),
    });

    it("reads a stored day of a Custodial account from the stored valuation, with no read line and no link", async () => {
      const { reads } = renderPage(`${pagePath}?date=2026-08-05`, answers(custodial()));

      await waitFor(() => expect(reads()).toEqual(["/valuations/2026-08-05"]));
      expect(await screen.findByText("Cash", { selector: "dt" })).toBeInTheDocument();
      expect(screen.queryByText(/Stored valuation/)).not.toBeInTheDocument();
      expect(screen.queryByText(/from the ledger/)).not.toBeInTheDocument();
      expect(screen.queryByRole("link", { name: /ledger|stored valuation/i })).not.toBeInTheDocument();
    });

    it("keeps the stored valuation of a stored day whatever read the address asks", async () => {
      const { reads } = renderPage(`${pagePath}?date=2026-08-05&read=ledger`, answers(custodial()));

      await waitFor(() => expect(reads()).toEqual(["/valuations/2026-08-05"]));
    });

    it("reads every other day with the valuation read", async () => {
      const { reads } = renderPage(`${pagePath}?date=2026-08-07`, answers(custodial()));

      await waitFor(() => expect(reads()).toEqual(["/valuation?date=2026-08-07"]));
      expect(await screen.findByText("Cash", { selector: "dt" })).toBeInTheDocument();
      expect(screen.queryByText(/from the ledger/)).not.toBeInTheDocument();
    });

    it("reads a stored day of an External account from the stored valuation, under the Held elsewhere note (stored days SD4)", async () => {
      const { reads } = renderPage(`${pagePath}?date=2026-03-20`, answers(account({ valuedThrough: "2026-03-31" })));

      await waitFor(() => expect(reads()).toEqual(["/valuations/2026-03-20"]));
      expect(await screen.findByText(externalNote)).toBeInTheDocument();
      expect(await screen.findByText("Cash", { selector: "dt" })).toBeInTheDocument();
      expect(screen.queryByText(/Stored valuation/)).not.toBeInTheDocument();
      expect(screen.queryByText(/closed period/)).not.toBeInTheDocument();
    });

    it("reads a day of an External account after its valued-through date, and every day with none, with the valuation read", async () => {
      const { reads } = renderPage(`${pagePath}?date=2026-04-01`, answers(account({ valuedThrough: "2026-03-31" })));

      await waitFor(() => expect(reads()).toEqual(["/valuation?date=2026-04-01"]));
      expect(await screen.findByText(externalNote)).toBeInTheDocument();
    });

    it("reads every day of an External account with no stored day with the valuation read", async () => {
      const { reads } = renderPage(`${pagePath}?date=2026-03-20`, answers(account({ valuedThrough: null })));

      await waitFor(() => expect(reads()).toEqual(["/valuation?date=2026-03-20"]));
    });

    it("has no Held elsewhere note on a Custodial account", async () => {
      renderPage(`${pagePath}?date=2026-08-05`, answers(custodial()));

      expect(await screen.findByText("Cash", { selector: "dt" })).toBeInTheDocument();
      expect(screen.queryByText(externalNote)).not.toBeInTheDocument();
    });

    it("asks the valuation read of the same day after a stored 404", async () => {
      const { reads } = renderPage(`${pagePath}?date=2026-01-10`, { ...answers(custodial()), stored: notFound });

      await waitFor(() => expect(reads()).toEqual(["/valuations/2026-01-10", "/valuation?date=2026-01-10"]));
      expect(await screen.findByText("Cash", { selector: "dt" })).toBeInTheDocument();
    });

    it("says the prices of a day after the last final day can still change", async () => {
      renderPage(`${pagePath}?date=2026-11-29`, answers(custodial()));

      expect(await screen.findByText("The prices of the last two days can still change.")).toBeInTheDocument();
    });

    it("says nothing about the prices of a day on or before the last final day", async () => {
      renderPage(`${pagePath}?date=2026-11-28`, answers(custodial()));

      expect(await screen.findByText("Cash", { selector: "dt" })).toBeInTheDocument();
      expect(screen.queryByText("The prices of the last two days can still change.")).not.toBeInTheDocument();
    });

    it("says when the valuation could not be loaded", async () => {
      renderPage(`${pagePath}?date=2026-03-25`, { account: account(), live: () => new Response("", { status: 500 }) });

      expect(await screen.findByText("The valuation could not be loaded.")).toBeInTheDocument();
    });
  });
});
