import { screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { PeriodClosePage } from "@/features/periodClose/PeriodClosePage";
import { feeUser, json, renderFees, stubBrowser, type Handler } from "@/test/fees";

const tenantPath = "/api/tenants/by-code/north-advisory";
const failedRead =
  "The stored days of External accounts could not be read. A date that is too early is still refused when you confirm.";

function tenant(closedThrough: string | null) {
  return {
    id: "22222222-2222-2222-2222-222222222222",
    name: "North Advisory",
    code: "north-advisory",
    reportingCurrency: "NZD",
    allowedCustodyModes: ["External", "Custodial"],
    clientMoneyCurrencies: [],
    isActive: true,
    rowVersion: "AAAA",
    created: "2026-09-14T00:00:00+00:00",
    closedThrough,
  };
}

/** An External account item of the list, with the last day stored. */
function external(index: number, valuedThrough: string | null) {
  return {
    id: `aaaaaaaa-aaaa-aaaa-aaaa-${String(index).padStart(12, "0")}`,
    name: `External ${index}`,
    custodyMode: "External",
    currency: "USD",
    status: "Open",
    valuedThrough,
  };
}

type Firm = {
  closedThrough: string | null;
  /** The `valuedThrough` of each External account of the firm, in the order of the list. */
  accounts: (string | null)[];
  failAccounts?: boolean;
};

/** The Tenant item, the list of External accounts 100 to a page, a POST that moves the close date, no changes. */
function server(firm: Firm): Handler {
  return async (request) => {
    const url = new URL(request.url);
    if (url.pathname === tenantPath && request.method === "GET") {
      return json(tenant(firm.closedThrough));
    }
    if (url.pathname === "/api/accounts" && request.method === "GET") {
      if (firm.failAccounts) {
        return new Response("", { status: 500 });
      }
      const page = Number(url.searchParams.get("page"));
      const pageSize = Number(url.searchParams.get("pageSize"));
      const items = firm.accounts
        .map((valuedThrough, index) => external(index + 1, valuedThrough))
        .slice((page - 1) * pageSize, page * pageSize);
      return json({ items, page, pageSize, totalCount: firm.accounts.length });
    }
    if (url.pathname === "/api/period-close/changes" && request.method === "GET") {
      return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
    }
    return undefined;
  };
}

function renderPage(firm: Firm) {
  return renderFees(feeUser(), [{ path: "/period-close", element: <PeriodClosePage /> }], "/period-close", server(firm));
}

function accountReads(requests: Request[]) {
  return requests
    .map((request) => new URL(request.url))
    .filter((url) => url.pathname === "/api/accounts")
    .map((url) => url.search);
}

/** 250 External accounts: `at` is the index of the first one stored through `day`, the others through 2026-02-28. */
function twoHundredFifty(day: string, at: number | null): (string | null)[] {
  return Array.from({ length: 250 }, (_, index) => (index === at ? day : index % 2 === 0 ? "2026-02-28" : null));
}

describe("PeriodClosePage, the stored days of External accounts (stored days SD9, SD15, SD16)", () => {
  beforeEach(() => {
    stubBrowser("/period-close");
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date("2026-04-10T10:00:00Z"));
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it("reads the first page of the External accounts when it opens (SD9)", async () => {
    const { requests } = renderPage({ closedThrough: "2026-03-31", accounts: ["2026-03-31"] });

    await waitFor(() => expect(accountReads(requests)).toEqual(["?custodyMode=External&page=1&pageSize=100"]));
  });

  it("reads one page only with no close date (SD9)", async () => {
    const { requests } = renderPage({ closedThrough: null, accounts: twoHundredFifty("2026-03-31", 220) });

    await screen.findByText("No period is closed.");
    await waitFor(() => expect(accountReads(requests)).toHaveLength(1));
    await new Promise((resolve) => setTimeout(resolve, 50));
    expect(accountReads(requests)).toEqual(["?custodyMode=External&page=1&pageSize=100"]);
  });

  it("stops at the page with an account stored through the close date: two requests for one on page 2 (SD9)", async () => {
    const { requests } = renderPage({ closedThrough: "2026-03-31", accounts: twoHundredFifty("2026-03-31", 150) });

    await waitFor(() => expect(accountReads(requests)).toHaveLength(2));
    await new Promise((resolve) => setTimeout(resolve, 50));
    expect(accountReads(requests)).toEqual([
      "?custodyMode=External&page=1&pageSize=100",
      "?custodyMode=External&page=2&pageSize=100",
    ]);
  });

  it("reads every page when no account is stored through the close date: three requests (SD9)", async () => {
    const { requests } = renderPage({ closedThrough: "2026-03-31", accounts: twoHundredFifty("2026-03-31", null) });

    await waitFor(() => expect(accountReads(requests)).toHaveLength(3));
    await new Promise((resolve) => setTimeout(resolve, 50));
    expect(accountReads(requests)).toEqual([
      "?custodyMode=External&page=1&pageSize=100",
      "?custodyMode=External&page=2&pageSize=100",
      "?custodyMode=External&page=3&pageSize=100",
    ]);
  });

  it("says when the read fails, and the form still works (SD15)", async () => {
    renderPage({ closedThrough: "2026-03-31", accounts: [], failAccounts: true });

    expect(await screen.findByText(failedRead)).toBeInTheDocument();
    expect(screen.getByLabelText("Close through")).not.toHaveAttribute("min");
    expect(screen.getByRole("button", { name: "Remove the close date" })).toBeInTheDocument();
  });

  it("goes through the BFF /api prefix and reads no valuation run and no stored valuation (SD16)", async () => {
    const { requests } = renderPage({ closedThrough: "2026-03-31", accounts: ["2026-03-31"] });

    await waitFor(() => expect(accountReads(requests)).toHaveLength(1));
    expect(requests.every((request) => new URL(request.url).pathname.startsWith("/api/"))).toBe(true);
    expect(requests.some((request) => /valuation/.test(new URL(request.url).pathname))).toBe(false);
  });
});
