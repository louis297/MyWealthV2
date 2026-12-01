import { fireEvent, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { PeriodClosePage } from "@/features/periodClose/PeriodClosePage";
import { feeUser, json, problem, renderFees, stubBrowser, type Handler } from "@/test/fees";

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
  /** Answers a POST of a change in place of the server, or moves the close date when it answers nothing. */
  answerPost?: (firm: Firm) => Response | undefined;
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
    if (url.pathname === "/api/period-close/changes" && request.method === "POST") {
      const answer = firm.answerPost?.(firm);
      if (answer) {
        return answer;
      }
      firm.closedThrough = ((await request.json()) as { closedThrough: string | null }).closedThrough;
      return json({ id: "99999999-9999-9999-9999-999999999999" }, 201);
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

const noneStored =
  "No day of an External account is stored yet. The close date can still be moved back to any date, or removed. The valuation run stores the closed days of External accounts once a day at 13:00 UTC, next at 2026-04-11 01:00. After that the close date cannot be moved back before a stored day.";
const storedBefore =
  "External accounts are stored through 2026-03-31 UTC. The close date can be moved back to 2026-03-31 and no further, and it cannot be removed. The valuation run stores the later closed days once a day at 13:00 UTC, next at 2026-05-09 01:00.";
const storedToClose =
  "External accounts are stored through 2026-04-30 UTC, the close date. The close date cannot be moved back, and it cannot be removed. Correct a mistake in the closed period with a new transaction in the open period.";

describe("PeriodClosePage, the line of the stored days (stored days SD10)", () => {
  beforeEach(() => {
    stubBrowser("/period-close");
    vi.useFakeTimers({ toFake: ["Date"] });
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  function at(instant: string) {
    vi.setSystemTime(new Date(instant));
  }

  it("says no day is stored yet, with the next run in local time (closed-day-valuations example 1, before the run)", async () => {
    at("2026-04-10T10:00:00Z");
    renderPage({ closedThrough: "2026-03-31", accounts: [null] });

    expect(await screen.findByText(noneStored)).toBeInTheDocument();
    expect(screen.queryByText(/^External accounts are stored through/)).not.toBeInTheDocument();
  });

  it("names the same instant at 13:00 UTC exactly", async () => {
    at("2026-04-10T13:00:00Z");
    renderPage({ closedThrough: "2026-03-31", accounts: [null] });

    expect(await screen.findByText(noneStored)).toBeInTheDocument();
  });

  it("says the accounts are stored through the close date after the run", async () => {
    at("2026-04-11T03:00:00Z");
    renderPage({ closedThrough: "2026-03-31", accounts: ["2026-03-31"] });

    expect(
      await screen.findByText(
        "External accounts are stored through 2026-03-31 UTC, the close date. The close date cannot be moved back, and it cannot be removed. Correct a mistake in the closed period with a new transaction in the open period.",
      ),
    ).toBeInTheDocument();
  });

  it("names a stored-through date before the close date with the next run (example 2, before the run)", async () => {
    at("2026-05-08T10:30:00Z");
    renderPage({ closedThrough: "2026-04-30", accounts: [null, "2026-03-31", "2026-02-28"] });

    expect(await screen.findByText(storedBefore)).toBeInTheDocument();
    expect(screen.queryByText(noneStored)).not.toBeInTheDocument();
  });

  it("says the close date cannot move back once it is stored (example 2, after the run)", async () => {
    at("2026-05-09T03:00:00Z");
    renderPage({ closedThrough: "2026-04-30", accounts: ["2026-04-30", "2026-03-31"] });

    expect(await screen.findByText(storedToClose)).toBeInTheDocument();
  });

  it("shows no line with no close date, and none for a firm with no External account", async () => {
    at("2026-04-10T10:00:00Z");
    const { requests } = renderPage({ closedThrough: null, accounts: [null] });
    await screen.findByText("No period is closed.");
    await waitFor(() => expect(accountReads(requests)).toHaveLength(1));
    expect(screen.queryByText(/External accounts? (are|is) stored/)).not.toBeInTheDocument();
    expect(screen.queryByText(noneStored)).not.toBeInTheDocument();
  });

  it("shows no line for a firm with no External account and a close date", async () => {
    at("2026-04-10T10:00:00Z");
    const { requests } = renderPage({ closedThrough: "2026-03-31", accounts: [] });
    await screen.findByText("Closed through 2026-03-31 UTC.");
    await waitFor(() => expect(accountReads(requests)).toHaveLength(1));
    await new Promise((resolve) => setTimeout(resolve, 50));
    expect(screen.queryByText(noneStored)).not.toBeInTheDocument();
    expect(screen.queryByText(/stored through/)).not.toBeInTheDocument();
  });
});

const runSentence =
  "The valuation run then stores the closed days of External accounts, next at 2026-04-11 01:00. After that the close date cannot be moved back before those days.";
const undoSentence = "A close can be undone until the valuation run has stored its days, which it does once a day at 13:00 UTC.";

function typeDate(value: string) {
  fireEvent.change(screen.getByLabelText("Close through"), { target: { value } });
}

describe("PeriodClosePage, the change form and the stored days (stored days SD11-SD14)", () => {
  beforeEach(() => {
    stubBrowser("/period-close");
    vi.useFakeTimers({ toFake: ["Date"] });
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  function at(instant: string) {
    vi.setSystemTime(new Date(instant));
  }

  it("bounds Close through by the stored-through date and stops an earlier date before Review (SD11)", async () => {
    at("2026-05-08T10:30:00Z");
    renderPage({ closedThrough: "2026-04-30", accounts: [null, "2026-03-31"] });
    await screen.findByText(/^External accounts are stored through 2026-03-31 UTC\./);

    expect(screen.getByLabelText("Close through")).toHaveAttribute("min", "2026-03-31");
    typeDate("2026-03-30");
    fireEvent.change(screen.getByLabelText("Why (required)"), { target: { value: "Wrong price" } });
    fireEvent.click(screen.getByRole("button", { name: "Review" }));

    expect(
      screen.getByText(
        "Choose 2026-03-31 or later. External accounts are stored through 2026-03-31 UTC, and the close date cannot be moved back before a stored day.",
      ),
    ).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Confirm" })).not.toBeInTheDocument();

    typeDate("2026-03-31");
    fireEvent.click(screen.getByRole("button", { name: "Review" }));

    expect(
      screen.getByText(/^Move the close date back from 2026-04-30 UTC to 2026-03-31 UTC\./),
    ).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Confirm" })).toBeInTheDocument();
  });

  it("has no min with no stored-through date (SD11)", async () => {
    at("2026-04-10T10:00:00Z");
    renderPage({ closedThrough: "2026-03-31", accounts: [null] });
    await screen.findByText(/^No day of an External account is stored yet\./);

    expect(screen.getByLabelText("Close through")).not.toHaveAttribute("min");
  });

  it("offers Remove the close date only while no day is stored (SD12)", async () => {
    at("2026-04-10T10:00:00Z");
    renderPage({ closedThrough: "2026-03-31", accounts: [null] });
    await screen.findByText(/^No day of an External account is stored yet\./);
    expect(screen.getByRole("button", { name: "Remove the close date" })).toBeInTheDocument();
  });

  it("does not offer Remove the close date with a stored-through date (SD12)", async () => {
    at("2026-04-11T03:00:00Z");
    renderPage({ closedThrough: "2026-03-31", accounts: ["2026-03-31"] });
    await screen.findByText(/^External accounts are stored through 2026-03-31 UTC, the close date\./);

    expect(screen.queryByRole("button", { name: "Remove the close date" })).not.toBeInTheDocument();
  });

  it("ends the Review of a close with the valuation run and starts the help with undoing a close, for a firm with an External account (SD13)", async () => {
    at("2026-04-10T10:00:00Z");
    renderPage({ closedThrough: null, accounts: [null] });
    await waitFor(() =>
      expect(screen.getByText(/^Closing does not check the ledger\./).parentElement).toHaveTextContent(undoSentence),
    );
    const help = screen.getByText(/^Closing does not check the ledger\./).parentElement!;
    expect(help.textContent!.startsWith(`${undoSentence} Closing does not check the ledger.`)).toBe(true);

    typeDate("2026-03-31");
    fireEvent.click(screen.getByRole("button", { name: "Review" }));

    expect(screen.getByText(/^Close through 2026-03-31 UTC\./)).toBeInTheDocument();
    expect(screen.getByText(runSentence)).toBeInTheDocument();
  });

  it("adds neither sentence for a firm with no External account (SD13)", async () => {
    at("2026-04-10T10:00:00Z");
    const { requests } = renderPage({ closedThrough: null, accounts: [] });
    await waitFor(() => expect(accountReads(requests)).toHaveLength(1));
    await new Promise((resolve) => setTimeout(resolve, 50));

    expect(screen.queryByText(undoSentence, { exact: false })).not.toBeInTheDocument();
    typeDate("2026-03-31");
    fireEvent.click(screen.getByRole("button", { name: "Review" }));
    expect(screen.getByText(/^Close through 2026-03-31 UTC\./)).toBeInTheDocument();
    expect(screen.queryByText(runSentence)).not.toBeInTheDocument();
  });

  it("keeps the Review of a reopening as before (SD13)", async () => {
    at("2026-04-10T10:00:00Z");
    renderPage({ closedThrough: "2026-03-31", accounts: [null] });
    await screen.findByText(/^No day of an External account is stored yet\./);
    typeDate("2026-02-28");
    fireEvent.change(screen.getByLabelText("Why (required)"), { target: { value: "Wrong price" } });
    fireEvent.click(screen.getByRole("button", { name: "Review" }));

    expect(screen.getByText(/^Move the close date back from 2026-03-31 UTC to 2026-02-28 UTC\./)).toBeInTheDocument();
    expect(screen.queryByText(runSentence)).not.toBeInTheDocument();
  });

  it("reads the External accounts again from the first page after a close is accepted (SD14)", async () => {
    at("2026-04-10T10:00:00Z");
    const { requests } = renderPage({ closedThrough: "2026-02-28", accounts: [null] });
    await screen.findByText(/^No day of an External account is stored yet\./);
    const before = accountReads(requests).length;

    typeDate("2026-03-31");
    fireEvent.click(screen.getByRole("button", { name: "Review" }));
    fireEvent.click(screen.getByRole("button", { name: "Confirm" }));

    expect(await screen.findByText("Closed through 2026-03-31 UTC.", { selector: "p.font-medium" })).toBeInTheDocument();
    await waitFor(() => expect(accountReads(requests).length).toBeGreaterThan(before));
    expect(accountReads(requests).slice(before)[0]).toBe("?custodyMode=External&page=1&pageSize=100");
  });

  it("reads again after a 400 on ClosedThrough and follows what it reads: the line, the min and Remove (SD14)", async () => {
    at("2026-04-10T14:00:00Z");
    const refusal =
      "The close date cannot be moved back before 2026-03-31: External accounts are stored through that day.";
    const firm: Firm = {
      closedThrough: "2026-03-31",
      accounts: [null],
      // A run stored the days while the page was open.
      answerPost: (current) => {
        current.accounts = ["2026-03-31"];
        return problem(400, { title: "One or more validation errors occurred.", errors: { ClosedThrough: [refusal] } });
      },
    };
    const { requests } = renderPage(firm);
    await screen.findByText(/^No day of an External account is stored yet\./);
    expect(screen.getByRole("button", { name: "Remove the close date" })).toBeInTheDocument();
    const before = accountReads(requests).length;

    typeDate("2026-02-28");
    fireEvent.change(screen.getByLabelText("Why (required)"), { target: { value: "Wrong price" } });
    fireEvent.click(screen.getByRole("button", { name: "Review" }));
    fireEvent.click(screen.getByRole("button", { name: "Confirm" }));

    expect(await screen.findByText(refusal)).toBeInTheDocument();
    await waitFor(() => expect(accountReads(requests).length).toBeGreaterThan(before));
    expect(accountReads(requests).slice(before)[0]).toBe("?custodyMode=External&page=1&pageSize=100");
    expect(
      await screen.findByText(/^External accounts are stored through 2026-03-31 UTC, the close date\./),
    ).toBeInTheDocument();
    expect(screen.getByLabelText("Close through")).toHaveAttribute("min", "2026-03-31");
    expect(screen.queryByRole("button", { name: "Remove the close date" })).not.toBeInTheDocument();
  });
});
