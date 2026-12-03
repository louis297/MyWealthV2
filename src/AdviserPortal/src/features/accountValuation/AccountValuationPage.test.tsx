import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { AccountValuationPage } from "@/features/accountValuation/AccountValuationPage";
import type { AccountValuation, StoredValuationOfDay, ValuationHolding } from "@/features/accounts/accountsApi";
import { adviser, feeUser, json, problem, renderFees, requestsTo, stubBrowser, type Handler } from "@/test/fees";
import type { CurrentUser } from "@/features/session/sessionSlice";
import { numericColumns, numericOnly } from "@/test/numeric";
import { fieldRows, notStandard } from "@/test/fieldWidths";

const accountId = "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb";
const pagePath = `/accounts/${accountId}/valuation`;

function account(overrides: Record<string, unknown> = {}) {
  return {
    id: accountId,
    tenantId: "22222222-2222-2222-2222-222222222222",
    customerId: "cccccccc-cccc-cccc-cccc-cccccccccccc",
    name: "Everyday spending",
    type: "Brokerage",
    custodyMode: "External",
    currency: "USD",
    status: "Open",
    isActive: true,
    cashBalance: 0,
    rowVersion: "AAAA",
    valuedThrough: null,
    ...overrides,
  };
}

/** A Custodial account in NZD, stored through 2026-08-06 (M1 of cost-on-a-past-day §1.1). */
const custodial = (overrides: Record<string, unknown> = {}) =>
  account({ name: "Managed growth", custodyMode: "Custodial", currency: "NZD", valuedThrough: "2026-08-06", ...overrides });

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
    valuedAt: "2026-08-07T12:00:00Z",
    ...overrides,
  };
}

const notFound = () => new Response("", { status: 404 });

function readsOf(requests: Request[]) {
  return requests
    .map((request) => new URL(request.url))
    .filter((url) => url.pathname.startsWith(`/api/accounts/${accountId}/valuation`))
    .map((url) => `${url.pathname.replace(`/api/accounts/${accountId}`, "")}${url.search}`);
}

type Answers = {
  account?: unknown;
  live?: (date: string) => Response | undefined;
  stored?: (date: string) => Response | undefined;
};

/** The account item, the valuation read and the stored read of each day. Anything else is a 404. */
function server(answers: Answers): Handler {
  return (request) => {
    const url = new URL(request.url);
    if (request.method !== "GET") {
      return undefined;
    }
    if (url.pathname === `/api/accounts/${accountId}`) {
      return answers.account === undefined ? undefined : json(answers.account);
    }
    if (url.pathname === `/api/accounts/${accountId}/valuation`) {
      return answers.live?.(url.searchParams.get("date") ?? "");
    }
    const storedDay = url.pathname.match(new RegExp(`^/api/accounts/${accountId}/valuations/(.+)$`));
    if (storedDay) {
      return answers.stored?.(storedDay[1]);
    }
    return undefined;
  };
}

function renderPage(path: string, handler: Handler, me: CurrentUser = feeUser()) {
  return renderFees(
    me,
    [
      { path: "/accounts/:id/valuation", element: <AccountValuationPage /> },
      { path: "/accounts/:id", element: <p>account page</p> },
    ],
    path,
    handler,
  );
}

describe("AccountValuationPage", () => {
  beforeEach(() => {
    stubBrowser(pagePath);
    // Today (UTC) is 2026-11-30, 16:00 in New Zealand; the last final day is 2026-11-28.
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date("2026-11-30T03:00:00Z"));
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  describe("the page (VD1)", () => {
    it("shows the heading Value on a day, and no account line of its own: the header of the account names it (VD2; page structure PS14)", async () => {
      renderPage(pagePath, server({ account: account(), live: () => json(valuation({ date: "2026-11-30" })) }));

      expect(await screen.findByRole("heading", { level: 2, name: "Value on a day" })).toBeInTheDocument();
      expect(screen.queryByRole("heading", { level: 1 })).not.toBeInTheDocument();
      expect(screen.queryByRole("link", { name: "Everyday spending" })).not.toBeInTheDocument();
      expect(screen.queryByText("External · USD")).not.toBeInTheDocument();
    });

    it("puts the day, a short field, in a row with Show (adviser-portal-control-widths CW2, CW4)", async () => {
      renderPage(pagePath, server({ account: account(), live: () => json(valuation({ date: "2026-11-30" })) }));

      const form = (await screen.findByRole("button", { name: "Show" })).closest("form") as HTMLElement;
      expect(notStandard(form)).toEqual({ "Day (UTC)": "short" });
      expect(fieldRows(form).map((row) => row.slice(0, 3))).toEqual([["Day (UTC)", "Show", "Previous day"]]);
    });
    it("opens for an Adviser", async () => {
      renderPage(pagePath, server({ account: account(), live: () => json(valuation({ date: "2026-11-30" })) }), adviser());

      expect(await screen.findByRole("heading", { name: "Value on a day" })).toBeInTheDocument();
      expect(await screen.findByLabelText("Day (UTC)")).toBeInTheDocument();
    });

    it("shows Not found for an account the caller cannot read, and asks no valuation", async () => {
      const { requests } = renderPage(pagePath, server({}));

      expect(await screen.findByText("Not found")).toBeInTheDocument();
      expect(requestsTo(requests, "GET", `/accounts/${accountId}/valuation`)).toEqual([]);
    });
  });

  describe("which read (VD4, VD5, VD15)", () => {
    const answers = (item: unknown): Answers => ({
      account: item,
      live: (date) => json(valuation({ date, currency: "NZD" })),
      stored: (date) => json(stored({ date })),
    });

    it("reads a stored day of a Custodial account from the stored valuation", async () => {
      const { requests } = renderPage(`${pagePath}?date=2026-08-05`, server(answers(custodial())));

      await waitFor(() => expect(readsOf(requests)).toEqual(["/valuations/2026-08-05"]));
    });

    it("reads a day after the valued-through date with the valuation read", async () => {
      const { requests } = renderPage(`${pagePath}?date=2026-08-07`, server(answers(custodial())));

      await waitFor(() => expect(readsOf(requests)).toEqual(["/valuation?date=2026-08-07"]));
    });

    it("reads every day with the valuation read when nothing is stored yet", async () => {
      const { requests } = renderPage(`${pagePath}?date=2026-08-05`, server(answers(custodial({ valuedThrough: null }))));

      await waitFor(() => expect(readsOf(requests)).toEqual(["/valuation?date=2026-08-05"]));
    });

    it("reads a stored day with the valuation read for read=ledger", async () => {
      const { requests } = renderPage(`${pagePath}?date=2026-08-05&read=ledger`, server(answers(custodial())));

      await waitFor(() => expect(readsOf(requests)).toEqual(["/valuation?date=2026-08-05"]));
    });

    it("reads a stored day of an External account from the stored valuation (stored days SD4)", async () => {
      const { requests } = renderPage(
        `${pagePath}?date=2026-03-20`,
        server(answers(account({ valuedThrough: "2026-03-31" }))),
      );

      await waitFor(() => expect(readsOf(requests)).toEqual(["/valuations/2026-03-20"]));
    });

    it("reads a day of an External account after its valued-through date with the valuation read (stored days SD4)", async () => {
      const { requests } = renderPage(
        `${pagePath}?date=2026-04-01`,
        server(answers(account({ valuedThrough: "2026-03-31" }))),
      );

      await waitFor(() => expect(readsOf(requests)).toEqual(["/valuation?date=2026-04-01"]));
    });

    it("reads every day of an External account with no stored day with the valuation read (stored days SD4)", async () => {
      const { requests } = renderPage(`${pagePath}?date=2026-03-20`, server(answers(account({ valuedThrough: null }))));

      await waitFor(() => expect(readsOf(requests)).toEqual(["/valuation?date=2026-03-20"]));
    });

    it("asks the valuation read of an External account when its stored read answers 404 (stored days SD8)", async () => {
      const { requests } = renderPage(
        `${pagePath}?date=2026-01-10`,
        server({ ...answers(account({ valuedThrough: "2026-03-31" })), stored: notFound }),
      );

      await waitFor(() =>
        expect(readsOf(requests)).toEqual(["/valuations/2026-01-10", "/valuation?date=2026-01-10"]),
      );
    });

    it("asks the valuation read of the same day when the stored read answers 404", async () => {
      const { requests } = renderPage(
        `${pagePath}?date=2026-01-10`,
        server({ ...answers(custodial()), stored: notFound }),
      );

      await waitFor(() =>
        expect(readsOf(requests)).toEqual(["/valuations/2026-01-10", "/valuation?date=2026-01-10"]),
      );
    });

    it("asks the valuation read again when the day changes and comes back", async () => {
      const { requests } = renderPage(`${pagePath}?date=2026-03-25`, server(answers(account())));
      await waitFor(() => expect(readsOf(requests)).toEqual(["/valuation?date=2026-03-25"]));

      fireEvent.click(screen.getByRole("link", { name: "Previous day" }));
      await waitFor(() => expect(readsOf(requests)).toHaveLength(2));
      fireEvent.click(screen.getByRole("link", { name: "Next day" }));

      await waitFor(() =>
        expect(readsOf(requests)).toEqual([
          "/valuation?date=2026-03-25",
          "/valuation?date=2026-03-24",
          "/valuation?date=2026-03-25",
        ]),
      );
    });

    it("says when the valuation could not be loaded", async () => {
      renderPage(
        `${pagePath}?date=2026-03-25`,
        server({ account: account(), live: () => new Response("", { status: 500 }) }),
      );

      expect(await screen.findByText("The valuation could not be loaded.")).toBeInTheDocument();
    });

    it("goes through the BFF /api prefix", async () => {
      const { requests } = renderPage(`${pagePath}?date=2026-08-05`, server(answers(custodial())));

      await waitFor(() => expect(readsOf(requests)).toHaveLength(1));
      expect(requests.every((request) => new URL(request.url).pathname.startsWith("/api/"))).toBe(true);
    });
  });

  describe("the read line (VD6, VD7)", () => {
    const worked = "Worked out now from the ledger.";
    const notStored = "There is no stored valuation of this day.";
    const external = "A transaction entered later with an earlier booked time changes this day.";
    const todaySoFar = "Today so far: the day ends at 2026-12-01 13:00.";
    const notFinal = "Prices and exchange rates of this day are not final yet.";
    const storedLine = "Stored valuation, stored 2026-08-08 01:00. It is what the platform keeps for this day, and it does not change.";
    const answers = (item: unknown): Answers => ({
      account: item,
      live: (date) => json(valuation({ date, currency: "NZD" })),
      // 01:00 on 8 August 2026 in New Zealand.
      stored: (date) => json(stored({ date, valuedAt: "2026-08-07T13:00:00Z" })),
    });

    function expectOnly(present: string[], absent: string[]) {
      for (const text of present) {
        expect(screen.getByText(text)).toBeInTheDocument();
      }
      for (const text of absent) {
        expect(screen.queryByText(text)).not.toBeInTheDocument();
      }
    }

    it("says a stored day is the stored valuation, with valuedAt in local time and a link to the ledger", async () => {
      renderPage(`${pagePath}?date=2026-08-05`, server(answers(custodial())));

      expect(await screen.findByText(storedLine)).toBeInTheDocument();
      expect(screen.getByRole("link", { name: "Work this day out from the ledger now" })).toHaveAttribute(
        "href",
        `${pagePath}?date=2026-08-05&read=ledger`,
      );
      expectOnly([], [worked, notStored]);
    });

    it("works a stored day out from the ledger and goes back to the stored valuation", async () => {
      const { router, requests } = renderPage(`${pagePath}?date=2026-08-05`, server(answers(custodial())));

      fireEvent.click(await screen.findByRole("link", { name: "Work this day out from the ledger now" }));

      expect(await screen.findByText(worked)).toBeInTheDocument();
      expect(screen.getByText("It is not the stored valuation of this day.")).toBeInTheDocument();
      expect(router.state.location.search).toBe("?date=2026-08-05&read=ledger");
      expect(readsOf(requests)).toContain("/valuation?date=2026-08-05");
      expectOnly([], [storedLine, notStored]);

      fireEvent.click(screen.getByRole("link", { name: "Show the stored valuation" }));

      expect(await screen.findByText(storedLine)).toBeInTheDocument();
      expect(router.state.location.search).toBe("?date=2026-08-05");
    });

    it("says a past day of an External account can change", async () => {
      renderPage(`${pagePath}?date=2026-03-25`, server(answers(account())));

      expect(await screen.findByText(worked)).toBeInTheDocument();
      expectOnly([external], [notStored, todaySoFar, notFinal, storedLine]);
    });

    it("says today is so far, with the end of the day in local time, and not final", async () => {
      renderPage(pagePath, server(answers(account())));

      expect(await screen.findByText(worked)).toBeInTheDocument();
      expectOnly([external, todaySoFar, notFinal], [notStored]);
    });

    it("says a day after the last final day is not final on a Custodial account", async () => {
      renderPage(`${pagePath}?date=2026-11-29`, server(answers(custodial())));

      expect(await screen.findByText(worked)).toBeInTheDocument();
      expectOnly([notFinal], [notStored, external, todaySoFar]);
    });

    it("says a Custodial day on or before the last final day has no stored valuation", async () => {
      renderPage(`${pagePath}?date=2026-08-20`, server(answers(custodial())));

      expect(await screen.findByText(worked)).toBeInTheDocument();
      expectOnly([notStored], [notFinal, external, todaySoFar]);
    });

    it("says there is no stored valuation when the stored read answers 404 (VD5)", async () => {
      renderPage(`${pagePath}?date=2026-01-10`, server({ ...answers(custodial()), stored: notFound }));

      expect(await screen.findByText(worked)).toBeInTheDocument();
      expectOnly([notStored], [storedLine, "It is not the stored valuation of this day."]);
    });
  });

  describe("the stored days of an External account (stored days SD5-SD8)", () => {
    const worked = "Worked out now from the ledger.";
    const notStored = "There is no stored valuation of this day.";
    const enteredLater = "A transaction entered later with an earlier booked time changes this day.";
    const notTheStored = "It is not the stored valuation of this day.";
    const closedDay = "The day is in the closed period of the firm: no transaction can be entered into it or reversed.";
    const storedThrough = "This account is stored through 2026-03-31 UTC. A later day is stored once the firm has closed it.";
    // 01:00 on 11 April 2026 in New Zealand: the run of Friday 10 April at 13:00 UTC.
    const storedLine =
      "Stored valuation, stored 2026-04-11 01:00. It is what the platform keeps for this day, and it does not change.";
    /** E1 of closed-day-valuations §1.1: USD, 60 TTT, stored through 31 March 2026. */
    const e1 = (overrides: Record<string, unknown> = {}) => account({ valuedThrough: "2026-03-31", ...overrides });
    const ttt = line({
      instrumentId: "ffffffff-ffff-ffff-ffff-ffffffffffff",
      symbol: "TTT",
      name: "TTT Corp",
      quantity: 60,
      ledgerQuantity: 60,
      price: { amount: 15.1, currency: "USD", date: "2026-03-20", source: "EODHD" },
      marketValue: 906,
      value: 906,
      cost: 600,
      averageCost: 10,
      unrealisedGain: 306,
    });
    const e1Day = (date: string) =>
      valuation({ date, cash: 4600, holdings: [ttt], holdingsValue: 906, total: 5506 });
    const answers = (item: unknown): Answers => ({
      account: item,
      live: (date) => json(e1Day(date)),
      stored: (date) =>
        json({ ...e1Day(date), runId: "99999999-9999-9999-9999-999999999999", valuedAt: "2026-04-10T13:00:00Z" }),
    });

    function expectOnly(present: string[], absent: string[]) {
      for (const text of present) {
        expect(screen.getByText(text)).toBeInTheDocument();
      }
      for (const text of absent) {
        expect(screen.queryByText(text)).not.toBeInTheDocument();
      }
    }

    function total(label: string) {
      return screen.getByText(label, { selector: "dt" }).parentElement!.querySelector("dd")!.textContent;
    }

    it("shows the stored day of 20 March of E1 with its figures, the stored line, the closed period and the link to the ledger (SD5)", async () => {
      renderPage(`${pagePath}?date=2026-03-20`, server(answers(e1())));

      expect(await screen.findByText(storedLine)).toBeInTheDocument();
      expectOnly([closedDay], [worked, notStored, enteredLater, storedThrough]);
      expect(screen.getByRole("link", { name: "Work this day out from the ledger now" })).toHaveAttribute(
        "href",
        `${pagePath}?date=2026-03-20&read=ledger`,
      );
      await waitFor(() => expect(total("Total")).toBe("5,506.00 USD"));
      expect(total("Cash")).toBe("4,600.00 USD");
      expect(total("Holdings")).toBe("906.00 USD");
      const row = within(screen.getByRole("table", { name: "Holdings" })).getAllByRole("row")[1];
      expect(within(row).getAllByRole("cell").map((cell) => cell.textContent)).toEqual([
        "TTTTTT Corp",
        "60",
        "15.10 USD",
        "906.00 USD",
        "600.00 USD",
        "10.00 USD",
        "306.00 USD",
      ]);
    });

    it("has numeric cells in the columns of figures of the holdings (adviser-portal-page-pass PP4)", async () => {
      renderPage(`${pagePath}?date=2026-03-20`, server(answers(e1())));

      await waitFor(() => expect(total("Total")).toBe("5,506.00 USD"));
      expect(numericColumns(screen.getByRole("table", { name: "Holdings" }))).toEqual(
        numericOnly(["Quantity", "Price", "Value (USD)", "Cost", "Average cost", "Unrealised gain"]),
      );
    });

    it("works a stored day out from the ledger with no sentence about a transaction entered later, and goes back (SD6)", async () => {
      const { router, requests } = renderPage(`${pagePath}?date=2026-03-20`, server(answers(e1())));

      fireEvent.click(await screen.findByRole("link", { name: "Work this day out from the ledger now" }));

      expect(await screen.findByText(worked)).toBeInTheDocument();
      expectOnly([notTheStored], [storedLine, closedDay, enteredLater, notStored, storedThrough]);
      expect(router.state.location.search).toBe("?date=2026-03-20&read=ledger");
      expect(readsOf(requests)).toContain("/valuation?date=2026-03-20");
      expect(screen.getByRole("link", { name: "Previous day" })).toHaveAttribute("href", `${pagePath}?date=2026-03-19`);

      fireEvent.click(screen.getByRole("link", { name: "Show the stored valuation" }));

      expect(await screen.findByText(storedLine)).toBeInTheDocument();
      expect(router.state.location.search).toBe("?date=2026-03-20");
    });

    it("names valuedThrough for a day after it, with the sentence about a transaction entered later (SD7)", async () => {
      renderPage(`${pagePath}?date=2026-04-01`, server(answers(e1())));

      expect(await screen.findByText(worked)).toBeInTheDocument();
      expectOnly([enteredLater, storedThrough], [notStored, notTheStored, storedLine, closedDay]);
    });

    it("does not name a stored-through date when nothing is stored (SD7)", async () => {
      renderPage(`${pagePath}?date=2026-04-01`, server(answers(e1({ valuedThrough: null }))));

      expect(await screen.findByText(worked)).toBeInTheDocument();
      expectOnly([enteredLater], [storedThrough, notStored, closedDay]);
    });

    it("says there is no stored valuation after a stored 404, without the sentence about a transaction entered later (SD8)", async () => {
      renderPage(`${pagePath}?date=2026-01-10`, server({ ...answers(e1()), stored: notFound }));

      expect(await screen.findByText(worked)).toBeInTheDocument();
      expectOnly([notStored], [enteredLater, storedThrough, storedLine, notTheStored, closedDay]);
    });
  });

  describe("the totals (VD8)", () => {
    function total(label: string) {
      return screen.getByText(label, { selector: "dt" }).parentElement!.querySelector("dd")!.textContent;
    }

    it("shows Cash, Holdings and Total in the Account's currency", async () => {
      renderPage(`${pagePath}?date=2026-03-25`, server({ account: account(), live: (date) => json(valuation({ date })) }));

      await screen.findByText("Total", { selector: "dt" });
      await waitFor(() => expect(total("Cash")).toBe("500.00 USD"));
      expect(total("Holdings")).toBe("2,080.00 USD");
      expect(total("Total")).toBe("2,580.00 USD");
    });

    it("shows the stored totals of a stored day in the Account's currency", async () => {
      renderPage(
        `${pagePath}?date=2026-08-05`,
        server({
          account: custodial(),
          stored: (date) => json(stored({ date, cash: 1000, holdingsValue: 5610, total: 6610 })),
        }),
      );

      await screen.findByText("Total", { selector: "dt" });
      await waitFor(() => expect(total("Total")).toBe("6,610.00 NZD"));
      expect(total("Holdings")).toBe("5,610.00 NZD");
      expect(total("Cash")).toBe("1,000.00 NZD");
    });

    it.each([
      [1, "1 holding is not valued. Holdings and Total leave it out."],
      [3, "3 holdings are not valued. Holdings and Total leave them out."],
    ])("says how many holdings are not valued (%i)", async (count, sentence) => {
      renderPage(
        `${pagePath}?date=2026-03-25`,
        server({ account: account(), live: (date) => json(valuation({ date, complete: false, unvaluedCount: count })) }),
      );

      expect(await screen.findByText(sentence)).toBeInTheDocument();
    });

    it("says there are no holdings, and still shows the cash and the total", async () => {
      renderPage(
        `${pagePath}?date=2026-03-25`,
        server({
          account: account(),
          live: (date) => json(valuation({ date, holdings: [], holdingsValue: 0, total: 500 })),
        }),
      );

      expect(await screen.findByText("No holdings on this day.")).toBeInTheDocument();
      await waitFor(() => expect(total("Cash")).toBe("500.00 USD"));
      expect(total("Total")).toBe("500.00 USD");
      expect(screen.queryByText(/not valued/)).not.toBeInTheDocument();
    });
  });

  describe("the lines (VD9, VD10, VD11)", () => {
    function rows() {
      return within(screen.getByRole("table", { name: "Holdings" })).getAllByRole("row").slice(1);
    }

    function cells(row: HTMLElement) {
      return within(row).getAllByRole("cell").map((cell) => cell.textContent);
    }

    async function renderLines(holdings: ValuationHolding[], item: unknown = account(), date = "2026-03-25") {
      renderPage(
        `${pagePath}?date=${date}`,
        server({ account: item, live: (day) => json(valuation({ date: day, currency: (item as { currency: string }).currency, holdings })) }),
      );
      await screen.findByRole("table", { name: "Holdings" });
      await waitFor(() => expect(screen.getAllByText(/\.00 /).length).toBeGreaterThan(0));
    }

    it("has the seven columns, the value in the Account's currency", async () => {
      await renderLines([line()]);

      const headers = within(screen.getByRole("table", { name: "Holdings" }))
        .getAllByRole("columnheader")
        .map((header) => header.textContent);
      expect(headers).toEqual(["Instrument", "Quantity", "Price", "Value (USD)", "Cost", "Average cost", "Unrealised gain"]);
    });

    it("shows the line of L1 on 2026-03-25", async () => {
      await renderLines([line()]);

      expect(cells(rows()[0])).toEqual(["PPPPPP Holdings", "260", "8.00 USD", "2,080.00 USD", "1,768.00 USD", "6.80 USD", "312.00 USD"]);
    });

    it("shows the stored line of M1 on 2026-08-05, with the market value and the rate under the value", async () => {
      renderPage(
        `${pagePath}?date=2026-08-05`,
        server({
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
                    price: { amount: 22, currency: "USD", date: "2026-08-05", source: "Simulator" },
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
        }),
      );
      await screen.findByRole("table", { name: "Holdings" });

      await waitFor(() =>
        expect(cells(rows()[0])).toEqual([
          "RRR.SIMRRR Simulated",
          "150",
          "22.00 USD",
          "5,610.00 NZD3,300.00 USD1 USD = 1.7 NZD (as of 2026-08-05)",
          "2,250.00 USD",
          "15.00 USD",
          "1,050.00 USD",
        ]),
      );
      expect(screen.queryByText("Simulator")).not.toBeInTheDocument();
      expect(screen.queryByText(/Frankfurter/)).not.toBeInTheDocument();
    });

    it("shows the date of a price that is not of the day", async () => {
      await renderLines([line({ price: { amount: 8, currency: "USD", date: "2026-03-06", source: "EODHD" } })]);

      expect(within(rows()[0]).getByText("as of 2026-03-06")).toBeInTheDocument();
    });

    it("shows the lines in the order the server gives", async () => {
      await renderLines([line({ symbol: "ZZZ", name: "Zed" }), line({ instrumentId: "ffffffff-ffff-ffff-ffff-ffffffffffff", symbol: "AAA", name: "Ay" })]);

      expect(rows().map((row) => cells(row)[0])).toEqual(["ZZZZed", "AAAAy"]);
    });

    it("groups a quantity and shows up to 8 decimal places, and a loss with a minus sign", async () => {
      await renderLines([
        line({ quantity: 1500, ledgerQuantity: 1500, unrealisedGain: -120 }),
        line({ instrumentId: "ffffffff-ffff-ffff-ffff-ffffffffffff", quantity: 0.33333333, ledgerQuantity: 0.33333333, averageCost: 333.33333333 }),
      ]);

      expect(cells(rows()[0])[1]).toBe("1,500");
      expect(cells(rows()[0])[6]).toBe("-120.00 USD");
      expect(cells(rows()[1])[1]).toBe("0.33333333");
      expect(cells(rows()[1])[5]).toBe("333.33333333 USD");
    });

    const priced = { amount: 8, currency: "USD", date: "2026-03-06", source: "EODHD" };

    it.each([
      ["NoPrice", { price: null, marketValue: null }, "No price on or before this day.", "—", []],
      ["StalePrice", { price: priced, marketValue: null }, "The latest price is more than 4 days old.", "8.00 USDas of 2026-03-06", []],
      [
        "PriceBeforeCorporateAction",
        { price: priced, marketValue: null },
        "The latest price is from before a share split or bonus issue that the quantity already follows.",
        "8.00 USDas of 2026-03-06",
        [],
      ],
      ["NegativeQuantity", { quantity: -5, ledgerQuantity: -5, price: null, marketValue: null }, "The quantity is below 0 on this day.", "—", []],
      [
        "NoRate",
        { price: { ...priced, date: "2026-03-25" }, marketValue: 2080 },
        "No USD to NZD exchange rate on or before this day.",
        "8.00 USD",
        ["2,080.00 USD"],
      ],
      [
        "StaleRate",
        { price: { ...priced, date: "2026-03-25" }, marketValue: 2080, fx: { rate: 1.7, date: "2026-03-18", source: "Frankfurter" } },
        "The latest exchange rate is more than 4 days old.",
        "8.00 USD",
        ["2,080.00 USD", "1 USD = 1.7 NZD (as of 2026-03-18)"],
      ],
      ["Halted", { price: null, marketValue: null }, "Halted", "—", []],
    ] as const)("shows a %s line as not valued with its reason", async (status, overrides, reason, price, also) => {
      await renderLines(
        [line({ status, value: null, fx: null, unrealisedGain: null, ...overrides })],
        custodial({ valuedThrough: null }),
      );

      const row = rows()[0];
      const value = within(row).getAllByRole("cell")[3];
      expect(within(value).getByText("Not valued")).toBeInTheDocument();
      expect(within(value).getByText(reason)).toBeInTheDocument();
      expect(cells(row)[2]).toBe(price);
      for (const text of also) {
        expect(within(value).getByText(text)).toBeInTheDocument();
      }
      expect(within(value).queryByText("5,610.00 NZD")).not.toBeInTheDocument();
    });

    it("shows the ledger quantity of a restated line with the sentence under it", async () => {
      await renderLines([line({ quantity: 100, ledgerQuantity: 50 })]);

      const quantity = within(rows()[0]).getAllByRole("cell")[1];
      expect(within(quantity).getByText("100")).toBeInTheDocument();
      expect(
        within(quantity).getByText("50 in the ledger. Restated for a share split or bonus issue that the price already follows."),
      ).toBeInTheDocument();
    });

    it("shows one figure when the two quantities are equal", async () => {
      await renderLines([line()]);

      expect(cells(rows()[0])[1]).toBe("260");
      expect(screen.queryByText(/in the ledger/)).not.toBeInTheDocument();
    });
  });

  describe("the cost (VD12, VD13)", () => {
    const sss = (overrides: Partial<ValuationHolding> = {}) =>
      line({
        instrumentId: "eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee",
        symbol: "SSS",
        name: "SSS Group",
        quantity: 30,
        ledgerQuantity: 30,
        price: { amount: 11, currency: "USD", date: "2026-06-12", source: "EODHD" },
        marketValue: 330,
        value: 330,
        costStatus: "WalkFault",
        cost: null,
        averageCost: null,
        unrealisedGain: null,
        ...overrides,
      });
    const quoted =
      "Cost, average cost and unrealised gain are in the currency each instrument is quoted in. They are not converted into USD, and they have no total.";

    function rows() {
      return within(screen.getByRole("table", { name: "Holdings" })).getAllByRole("row").slice(1);
    }

    function cells(row: HTMLElement) {
      return within(row).getAllByRole("cell").map((cell) => cell.textContent);
    }

    async function renderDay(date: string, holdings: ValuationHolding[], overrides: Partial<AccountValuation> = {}) {
      renderPage(`${pagePath}?date=${date}`, server({ account: account(), live: (day) => json(valuation({ date: day, holdings, ...overrides })) }));
      await screen.findByRole("table", { name: "Holdings" });
      await waitFor(() => expect(screen.getAllByText(/\.00 USD/).length).toBeGreaterThan(0));
    }

    it("shows the line of L3 on 2026-06-12 with Not known and the note that names it", async () => {
      await renderDay("2026-06-12", [sss()]);

      expect(cells(rows()[0])).toEqual(["SSSSSS Group", "30", "11.00 USD", "330.00 USD", "Not known", "—", "—"]);
      expect(
        screen.getByText(
          "The cost of SSS is not known: the history of the holding cannot be followed in date order. Ask the platform team to run the ledger check.",
        ),
      ).toBeInTheDocument();
    });

    it("names every symbol whose cost is not known", async () => {
      await renderDay("2026-06-12", [sss(), sss({ instrumentId: "ffffffff-ffff-ffff-ffff-ffffffffffff", symbol: "TTT" })]);

      expect(screen.getByText(/^The cost of SSS, TTT is not known:/)).toBeInTheDocument();
    });

    it("keeps the cost and the average cost of a line that is not valued, with no gain", async () => {
      await renderDay("2026-03-25", [
        line({
          status: "StalePrice",
          price: { amount: 8, currency: "USD", date: "2026-03-06", source: "EODHD" },
          marketValue: null,
          value: null,
          unrealisedGain: null,
        }),
      ]);

      expect(cells(rows()[0]).slice(4)).toEqual(["1,768.00 USD", "6.80 USD", "—"]);
    });

    it("shows Not stored for a stored line with no cost, with the note and its link", async () => {
      renderPage(
        `${pagePath}?date=2026-08-05`,
        server({
          account: custodial(),
          stored: (date) =>
            json(stored({ date, holdings: [line({ costStatus: "NotRecorded", cost: null, costCurrency: null, averageCost: null, unrealisedGain: null })] })),
        }),
      );
      await screen.findByRole("table", { name: "Holdings" });

      await waitFor(() => expect(cells(rows()[0]).slice(4)).toEqual(["Not stored", "—", "—"]));
      const note = screen.getByText("The cost was not stored with this day: the day was stored before the platform kept cost.").parentElement!;
      expect(within(note).getByRole("link", { name: "Work this day out from the ledger now" })).toHaveAttribute(
        "href",
        `${pagePath}?date=2026-08-05&read=ledger`,
      );
    });

    it("leaves the totals and the sentence of the holdings not valued as they are", async () => {
      await renderDay("2026-06-12", [sss()], { holdingsValue: 330, total: 830 });

      expect(screen.queryByText(/not valued/)).not.toBeInTheDocument();
      expect(screen.getByText("830.00 USD")).toBeInTheDocument();
    });

    it("says under the table that cost and gain are in the quote currency, not converted and not added up", async () => {
      await renderDay("2026-03-25", [line(), line({ instrumentId: "ffffffff-ffff-ffff-ffff-ffffffffffff", symbol: "QQQ" })]);

      expect(screen.getByText(quoted)).toBeInTheDocument();
      expect(rows()).toHaveLength(2);
      expect(screen.queryByText(/^Total (cost|gain)/)).not.toBeInTheDocument();
    });

    it("has no note under a day with no line", async () => {
      renderPage(
        `${pagePath}?date=2026-03-25`,
        server({ account: account(), live: (date) => json(valuation({ date, holdings: [], holdingsValue: 0, total: 500 })) }),
      );

      expect(await screen.findByText("No holdings on this day.")).toBeInTheDocument();
      expect(screen.queryByText(quoted)).not.toBeInTheDocument();
    });
  });

  describe("the day picker (VD2, VD3)", () => {
    const external = () => server({ account: account(), live: (date) => json(valuation({ date })) });
    const dayInput = () => screen.getByLabelText("Day (UTC)");
    const liveDays = (requests: Request[]) =>
      requestsTo(requests, "GET", `/accounts/${accountId}/valuation`).map((request) => new URL(request.url).searchParams.get("date"));

    it("shows today (UTC) with no date, and offers no day after it", async () => {
      renderPage(pagePath, external());

      expect(await screen.findByLabelText("Day (UTC)")).toHaveValue("2026-11-30");
      expect(dayInput()).toHaveAttribute("max", "2026-11-30");
      expect(screen.queryByRole("link", { name: "Next day" })).not.toBeInTheDocument();
      expect(screen.getByRole("link", { name: "Previous day" })).toBeInTheDocument();
    });

    it("shows the day of the address", async () => {
      renderPage(`${pagePath}?date=2026-03-25`, external());

      expect(await screen.findByLabelText("Day (UTC)")).toHaveValue("2026-03-25");
    });

    it("shows today (UTC) for a date that is not a date", async () => {
      renderPage(`${pagePath}?date=2026-02-30`, external());

      expect(await screen.findByLabelText("Day (UTC)")).toHaveValue("2026-11-30");
    });

    it("shows the day in UTC and the end of the day in local time", async () => {
      renderPage(`${pagePath}?date=2026-03-25`, external());

      expect(
        await screen.findByText("2026-03-25 UTC. It counts every transaction with a booked time before 2026-03-26 13:00."),
      ).toBeInTheDocument();
    });

    it("puts the chosen day in the address and drops read", async () => {
      const { router, requests } = renderPage(`${pagePath}?date=2026-03-25&read=ledger`, external());

      fireEvent.change(await screen.findByLabelText("Day (UTC)"), { target: { value: "2026-03-20" } });
      fireEvent.click(screen.getByRole("button", { name: "Show" }));

      await waitFor(() => expect(router.state.location.search).toBe("?date=2026-03-20"));
      expect(await screen.findByLabelText("Day (UTC)")).toHaveValue("2026-03-20");
      await waitFor(() => expect(liveDays(requests)).toContain("2026-03-20"));
    });

    it("moves to the day before and the day after, and drops read", async () => {
      const { router } = renderPage(`${pagePath}?date=2026-03-25&read=ledger`, external());

      fireEvent.click(await screen.findByRole("link", { name: "Previous day" }));
      await waitFor(() => expect(router.state.location.search).toBe("?date=2026-03-24"));

      fireEvent.click(screen.getByRole("link", { name: "Next day" }));
      await waitFor(() => expect(router.state.location.search).toBe("?date=2026-03-25"));
    });

    it("asks for a day and sends no request", async () => {
      const { router, requests } = renderPage(`${pagePath}?date=2026-03-25`, external());
      await waitFor(() => expect(liveDays(requests)).toEqual(["2026-03-25"]));

      fireEvent.change(dayInput(), { target: { value: "" } });
      fireEvent.click(screen.getByRole("button", { name: "Show" }));

      expect(await screen.findByText("Choose a day.")).toBeInTheDocument();
      expect(dayInput()).toHaveAccessibleDescription(expect.stringContaining("Choose a day."));
      expect(router.state.location.search).toBe("?date=2026-03-25");
      expect(liveDays(requests)).toEqual(["2026-03-25"]);
    });

    it("refuses a day after today (UTC) at the input and sends no request", async () => {
      const { router, requests } = renderPage(`${pagePath}?date=2026-03-25`, external());
      await waitFor(() => expect(liveDays(requests)).toEqual(["2026-03-25"]));

      fireEvent.change(dayInput(), { target: { value: "2026-12-01" } });
      fireEvent.click(screen.getByRole("button", { name: "Show" }));

      const message = "Choose 2026-11-30 or earlier. Days are UTC days, and it is 2026-11-30 in UTC now.";
      expect(await screen.findByText(message)).toBeInTheDocument();
      expect(dayInput()).toHaveAccessibleDescription(expect.stringContaining(message));
      expect(router.state.location.search).toBe("?date=2026-03-25");
      expect(liveDays(requests)).toEqual(["2026-03-25"]);
    });

    it("refuses a day after today (UTC) in the address and sends no request", async () => {
      const { requests } = renderPage(`${pagePath}?date=2026-12-01`, external());

      expect(
        await screen.findByText("Choose 2026-11-30 or earlier. Days are UTC days, and it is 2026-11-30 in UTC now."),
      ).toBeInTheDocument();
      expect(liveDays(requests)).toEqual([]);
    });

    it("shows a 400 on Date under the input", async () => {
      const message = "A valuation can be read only for today or a past day.";
      renderPage(
        `${pagePath}?date=2026-11-30`,
        server({ account: account(), live: () => problem(400, { errors: { Date: [message] } }) }),
      );

      expect(await screen.findByText(message)).toBeInTheDocument();
      expect(dayInput()).toHaveAccessibleDescription(expect.stringContaining(message));
    });
  });
});
