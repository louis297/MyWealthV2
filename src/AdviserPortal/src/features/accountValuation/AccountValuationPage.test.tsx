import { screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { AccountValuationPage } from "@/features/accountValuation/AccountValuationPage";
import type { AccountValuation, ValuationHolding } from "@/features/accounts/accountsApi";
import { adviser, feeUser, json, renderFees, requestsTo, stubBrowser, type Handler } from "@/test/fees";
import type { CurrentUser } from "@/features/session/sessionSlice";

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
    it("shows the heading and the account as a link, with its custody mode and currency", async () => {
      renderPage(pagePath, server({ account: account(), live: () => json(valuation({ date: "2026-11-30" })) }));

      expect(await screen.findByRole("heading", { name: "Value on a day" })).toBeInTheDocument();
      expect(await screen.findByRole("link", { name: "Everyday spending" })).toHaveAttribute("href", `/accounts/${accountId}`);
      expect(screen.getByText("External · USD")).toBeInTheDocument();
    });

    it("opens for an Adviser", async () => {
      renderPage(pagePath, server({ account: account(), live: () => json(valuation({ date: "2026-11-30" })) }), adviser());

      expect(await screen.findByRole("link", { name: "Everyday spending" })).toBeInTheDocument();
    });

    it("shows Not found for an account the caller cannot read, and asks no valuation", async () => {
      const { requests } = renderPage(pagePath, server({}));

      expect(await screen.findByText("Not found")).toBeInTheDocument();
      expect(requestsTo(requests, "GET", `/accounts/${accountId}/valuation`)).toEqual([]);
    });
  });
});
