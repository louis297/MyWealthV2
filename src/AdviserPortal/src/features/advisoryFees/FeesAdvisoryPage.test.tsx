import { screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { FeesAdvisoryPage } from "@/features/advisoryFees/FeesAdvisoryPage";
import type { AdvisoryFeeSchedule } from "@/features/advisoryFees/advisoryFeesApi";
import { advisoryScheduleStates } from "@/features/advisoryFees/advisoryScheduleState";
import { FeesTradePage } from "@/features/fees/FeesTradePage";
import { adviser, feeUser, json, renderFees, requestsTo, stubBrowser } from "@/test/fees";

const routes = [
  { path: "/fees/trade", element: <FeesTradePage /> },
  { path: "/fees/advisory", element: <FeesAdvisoryPage /> },
  { path: "/fees/advisory/new", element: <p>new advisory schedule</p> },
  { path: "/fees/advisory/:id", element: <p>advisory schedule detail</p> },
  { path: "/fees/advisory-runs", element: <p>advisory fee runs</p> },
];

function advisory(overrides: Partial<AdvisoryFeeSchedule> = {}): AdvisoryFeeSchedule {
  return {
    id: "a0000000-0000-0000-0000-000000000001",
    currency: "NZD",
    effectiveFrom: "2027-01-18",
    bands: [
      { from: 0, ratePercent: 1 },
      { from: 500000, ratePercent: 0.75 },
    ],
    inEffect: true,
    rowVersion: "AAAA",
    ...overrides,
  };
}

const rows: AdvisoryFeeSchedule[] = [
  advisory({ id: "nzd-earlier", effectiveFrom: "2026-01-01", bands: [{ from: 0, ratePercent: 1 }] }),
  advisory({ id: "nzd-today", effectiveFrom: "2027-01-18" }),
  advisory({
    id: "nzd-scheduled",
    effectiveFrom: "2027-02-08",
    inEffect: false,
    bands: [
      { from: 0, ratePercent: 0.9 },
      { from: 500000, ratePercent: 0.7 },
      { from: 1000000, ratePercent: 0.5 },
    ],
  }),
  // Tomorrow in UTC but today in Auckland: the state uses the UTC date.
  advisory({ id: "usd-tomorrow", currency: "USD", effectiveFrom: "2027-01-21", inEffect: false }),
];

function listHandler(items: AdvisoryFeeSchedule[], pageSize = items.length) {
  return (request: Request) => {
    const url = new URL(request.url);
    if (url.pathname === "/api/fees/trade-schedules" && request.method === "GET") {
      return json({ items: [], page: 1, pageSize: 100, totalCount: 0 });
    }
    if (url.pathname !== "/api/fees/advisory-schedules" || request.method !== "GET") {
      return undefined;
    }
    const page = Number(url.searchParams.get("page") ?? "1");
    const slice = items.slice((page - 1) * pageSize, page * pageSize);
    return json({ items: slice, page, pageSize, totalCount: items.length });
  };
}

function rowFor(table: HTMLElement, effectiveFrom: string) {
  return within(table).getByRole("link", { name: `${effectiveFrom} UTC` }).closest("tr") as HTMLElement;
}

const advisoryLine =
  "Rates are per year, on the value of each Custodial account, cash included. Each day is charged at the schedule in effect on that day. External accounts are not charged.";

describe("Fees page tabs and the Advisory fees tab (adviser-portal-advisory-fees FA1–FA3)", () => {
  beforeEach(() => {
    stubBrowser("/fees/advisory");
    // 20:00 UTC on 20 Jan 2027 is 09:00 on 21 Jan in Auckland.
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date("2027-01-20T20:00:00Z"));
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it("shows the two tabs as links on both routes, the tab of the route selected (FA1)", async () => {
    renderFees(feeUser(), routes, "/fees/advisory", listHandler(rows));

    const advisoryTab = await screen.findByRole("link", { name: "Advisory fees" });
    expect(advisoryTab).toHaveAttribute("href", "/fees/advisory");
    expect(advisoryTab).toHaveAttribute("aria-current", "page");
    const tradeTab = screen.getByRole("link", { name: "Trade fees" });
    expect(tradeTab).toHaveAttribute("href", "/fees/trade");
    expect(tradeTab).not.toHaveAttribute("aria-current");
  });

  it("shows the tab row on the Trade fees tab too, with Trade fees selected (FA1)", async () => {
    renderFees(feeUser(), routes, "/fees/trade", listHandler(rows));

    const tradeTab = await screen.findByRole("link", { name: "Trade fees" });
    expect(tradeTab).toHaveAttribute("aria-current", "page");
    expect(screen.getByRole("link", { name: "Advisory fees" })).toHaveAttribute("href", "/fees/advisory");
    expect(screen.getByRole("link", { name: "New schedule" })).toHaveAttribute("href", "/fees/trade/new");
  });

  it("follows the tab with the line under the title and the New schedule button (FA1, FA4)", async () => {
    renderFees(feeUser(), routes, "/fees/advisory", listHandler(rows));

    expect(await screen.findByText(advisoryLine)).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "New schedule" })).toHaveAttribute("href", "/fees/advisory/new");
  });

  it("groups the schedules by currency in code order, newest first, with the rates a year (FA2)", async () => {
    renderFees(feeUser(), routes, "/fees/advisory", listHandler(rows));

    const tables = await screen.findAllByRole("table");
    expect(tables.map((table) => table.getAttribute("aria-label"))).toEqual([
      "NZD advisory fee schedules",
      "USD advisory fee schedules",
    ]);
    const nzd = screen.getByRole("table", { name: "NZD advisory fee schedules" });
    expect(within(nzd).getAllByRole("columnheader").map((cell) => cell.textContent)).toEqual([
      "Effective from",
      "Rates a year",
      "State",
    ]);
    expect(within(nzd).getAllByRole("link").map((link) => link.textContent)).toEqual([
      "2027-02-08 UTC",
      "2027-01-18 UTC",
      "2026-01-01 UTC",
    ]);
    expect(within(nzd).getByRole("link", { name: "2027-01-18 UTC" })).toHaveAttribute("href", "/fees/advisory/nzd-today");
    expect(within(rowFor(nzd, "2027-01-18")).getByText("1% to 500,000.00 · 0.75% above")).toBeInTheDocument();
    expect(
      within(rowFor(nzd, "2027-02-08")).getByText("0.9% to 500,000.00 · 0.7% to 1,000,000.00 · 0.5% above"),
    ).toBeInTheDocument();
    expect(within(rowFor(nzd, "2026-01-01")).getByText("1% on any value")).toBeInTheDocument();
  });

  it("shows three states from today's UTC date, and no Scheduled, locked (FA3)", async () => {
    renderFees(feeUser(), routes, "/fees/advisory", listHandler(rows));

    const nzd = await screen.findByRole("table", { name: "NZD advisory fee schedules" });
    expect(within(rowFor(nzd, "2027-02-08")).getByText("Scheduled")).toBeInTheDocument();
    expect(within(rowFor(nzd, "2027-01-18")).getByText("Applies today")).toBeInTheDocument();
    expect(within(rowFor(nzd, "2026-01-01")).getByText("Earlier")).toBeInTheDocument();
    const usd = screen.getByRole("table", { name: "USD advisory fee schedules" });
    expect(within(rowFor(usd, "2027-01-21")).getByText("Scheduled")).toBeInTheDocument();
  });

  it("shows the state of each row as a status badge with its tone (adviser-portal-page-pass PP2)", async () => {
    renderFees(feeUser(), routes, "/fees/advisory", listHandler(rows));

    const nzd = await screen.findByRole("table", { name: "NZD advisory fee schedules" });
    expect(within(rowFor(nzd, "2027-02-08")).getByText("Scheduled")).toHaveAttribute("data-tone", "progress");
    expect(within(rowFor(nzd, "2027-01-18")).getByText("Applies today")).toHaveAttribute("data-tone", "done");
    expect(within(rowFor(nzd, "2026-01-01")).getByText("Earlier")).toHaveAttribute("data-tone", "neutral");
  });

  it("labels a row after today Scheduled whatever inEffect says (FA3)", () => {
    const states = advisoryScheduleStates(
      [
        advisory({ id: "a", effectiveFrom: "2027-01-01" }),
        advisory({ id: "b", effectiveFrom: "2027-03-01", inEffect: true }),
        advisory({ id: "c", effectiveFrom: "2027-01-10" }),
        advisory({ id: "d", currency: "USD", effectiveFrom: "2026-06-01" }),
      ],
      "2027-01-20",
    );
    expect(Object.fromEntries(states)).toEqual({ a: "Earlier", b: "Scheduled", c: "Applies today", d: "Applies today" });
  });

  it("pages through the list 100 rows at a time until every row is loaded (FA2)", async () => {
    const { requests } = renderFees(feeUser(), routes, "/fees/advisory", listHandler(rows.slice(0, 2), 1));

    const nzd = await screen.findByRole("table", { name: "NZD advisory fee schedules" });
    await waitFor(() => expect(within(nzd).getAllByRole("link")).toHaveLength(2));
    const pages = requestsTo(requests, "GET", "/fees/advisory-schedules").map((request) => new URL(request.url).searchParams);
    expect(pages.map((params) => [params.get("page"), params.get("pageSize")])).toEqual([
      ["1", "100"],
      ["2", "100"],
    ]);
  });

  it("shows the empty message when there are no schedules (FA2)", async () => {
    renderFees(feeUser(), routes, "/fees/advisory", listHandler([]));

    expect(
      await screen.findByText("No advisory fee schedules yet. No account is charged until a schedule starts."),
    ).toBeInTheDocument();
    expect(screen.queryByRole("table")).not.toBeInTheDocument();
  });

  it("does not offer New schedule to an Adviser (FA4)", async () => {
    renderFees(adviser(), routes, "/fees/advisory", listHandler(rows));

    await screen.findByRole("table", { name: "NZD advisory fee schedules" });
    expect(screen.queryByRole("link", { name: "New schedule" })).not.toBeInTheDocument();
  });
});
