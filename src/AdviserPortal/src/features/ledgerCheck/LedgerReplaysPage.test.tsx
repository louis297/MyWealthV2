import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";
import { LedgerReplaysPage } from "@/features/ledgerCheck/LedgerReplaysPage";
import { bbb, e2, replay } from "@/features/ledgerCheck/ledgerFixtures";
import type { LedgerReplay } from "@/features/ledgerCheck/ledgerApi";
import { feeUser, json, problem, renderFees, requestsTo, stubBrowser, type Handler } from "@/test/fees";
import { numericColumns, numericOnly } from "@/test/numeric";

function page(items: LedgerReplay[], totalCount = items.length, pageNumber = 1) {
  return { items, page: pageNumber, pageSize: 20, totalCount };
}

function server(answer: (url: URL) => Response): Handler {
  return (request) => {
    const url = new URL(request.url);
    return request.method === "GET" && url.pathname === "/api/ledger-replays" ? answer(url) : undefined;
  };
}

function renderPage(handler: Handler, address = "/ledger-replays") {
  return renderFees(feeUser(), [{ path: "/ledger-replays", element: <LedgerReplaysPage /> }], address, handler);
}

const entry = replay({
  id: "r2222222-2222-2222-2222-222222222222",
  cause: "Entry",
  causeTransactionId: "t5000005-0000-0000-0000-000000000005",
  replayedAt: "2026-11-30T03:00:00Z",
  ranBy: { id: "p1", name: "Pat Admin" },
});
const flow = replay({
  id: "r3333333-3333-3333-3333-333333333333",
  cause: "Reversal",
  causeTransactionId: "t6000006-0000-0000-0000-000000000006",
  replayedAt: "2026-11-28T03:00:00Z",
  ranBy: null,
});

describe("LedgerReplaysPage", () => {
  beforeEach(() => {
    stubBrowser("/ledger-replays");
  });

  it("lists the records of the firm, newest first as the server gives them, with no tenantId (LC13)", async () => {
    const { requests } = renderPage(server(() => json(page([entry, replay(), flow]))));

    const table = await screen.findByRole("table", { name: "Ledger replay records" });
    const sent = new URL(requestsTo(requests, "GET", "/ledger-replays")[0].url);
    expect(sent.searchParams.get("page")).toBe("1");
    expect(sent.searchParams.get("pageSize")).toBe("20");
    expect(sent.searchParams.has("tenantId")).toBe(false);
    // adviser-portal-page-structure PS29: the records are the tab Replay records of the page Ledger check.
    expect(screen.getByRole("heading", { level: 1, name: "Ledger check" })).toBeInTheDocument();
    const tabs = screen.getByRole("navigation", { name: "Ledger check pages" });
    expect(within(tabs).getByRole("link", { name: "Replay records" })).toHaveAttribute("aria-current", "page");
    expect(within(tabs).getByRole("link", { name: "Check" })).toHaveAttribute("href", "/ledger-check");
    expect(
      screen.getByText(
        "A ledger replay works the cost of one holding out again in date order and restates the cost of the sales and transfers out that differ. Each row is one replay. No quantity and no cash is changed by it.",
      ),
    ).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Ledger check" })).not.toBeInTheDocument();
    expect(within(table).getAllByRole("columnheader").map((cell) => cell.textContent)).toEqual([
      "Replayed",
      "Cause",
      "By",
      "Account",
      "Instrument",
      "Quantity",
      "Cost before",
      "Cost after",
      "Restated legs",
      "",
    ]);
    const rows = within(table).getAllByRole("row").slice(1);
    expect(within(rows[0]).getAllByRole("cell").map((cell) => cell.textContent)).toEqual([
      "2026-11-30 16:00",
      "Entry",
      "Pat Admin",
      "E2External",
      "BBB",
      "230",
      "1,581.25 USD",
      "1,495.00 USD",
      "2",
      "Open",
    ]);
    expect(within(rows[0]).getByRole("link", { name: "Entry" })).toHaveAttribute(
      "href",
      "/transactions/t5000005-0000-0000-0000-000000000005",
    );
    expect(within(rows[0]).getByRole("link", { name: "Open" })).toHaveAttribute("href", `/ledger-replays/${entry.id}`);
    expect(within(rows[0]).getByRole("link", { name: "E2" })).toHaveAttribute("href", `/accounts/${e2.id}`);
    const repairCells = within(rows[1]).getAllByRole("cell").map((cell) => cell.textContent);
    expect(repairCells.slice(1, 3)).toEqual(["Ledger repair", "The platform team"]);
    expect(within(rows[1]).queryByRole("link", { name: "Ledger repair" })).not.toBeInTheDocument();
    const flowCells = within(rows[2]).getAllByRole("cell").map((cell) => cell.textContent);
    expect(flowCells.slice(1, 3)).toEqual(["Reversal", "The platform"]);
  });

  it("has numeric cells in the quantity, the costs and the count of restated legs (adviser-portal-page-pass PP4)", async () => {
    renderPage(server(() => json(page([entry]))));

    const table = await screen.findByRole("table", { name: "Ledger replay records" });
    expect(numericColumns(table)).toEqual(numericOnly(["Quantity", "Cost before", "Cost after", "Restated legs"]));
  });

  it("shows The platform team for a repair whatever ranBy holds (LC13)", async () => {
    renderPage(server(() => json(page([replay({ ranBy: null })]))));

    const table = await screen.findByRole("table", { name: "Ledger replay records" });
    expect(within(table).getByText("The platform team")).toBeInTheDocument();
  });

  it("says when the firm has no record (LC13)", async () => {
    renderPage(server(() => json(page([]))));

    expect(await screen.findByText("No ledger replay has changed the ledger of your firm.")).toBeInTheDocument();
    expect(screen.queryByRole("table")).not.toBeInTheDocument();
  });

  it("sends the filters of the page address, says which records it shows, and links to all records (LC14)", async () => {
    const { requests } = renderPage(
      server(() => json(page([replay()]))),
      `/ledger-replays?accountId=${e2.id}&instrumentId=${bbb.id}`,
    );

    expect(await screen.findByText("Records of BBB in E2")).toBeInTheDocument();
    const sent = new URL(requestsTo(requests, "GET", "/ledger-replays")[0].url);
    expect(sent.searchParams.get("accountId")).toBe(e2.id);
    expect(sent.searchParams.get("instrumentId")).toBe(bbb.id);
    expect(screen.getByRole("link", { name: "All records" })).toHaveAttribute("href", "/ledger-replays");
  });

  it("names the Account alone for an accountId filter (LC14)", async () => {
    const { requests } = renderPage(server(() => json(page([replay()]))), `/ledger-replays?accountId=${e2.id}`);

    expect(await screen.findByText("Records of E2")).toBeInTheDocument();
    const sent = new URL(requestsTo(requests, "GET", "/ledger-replays")[0].url);
    expect(sent.searchParams.has("instrumentId")).toBe(false);
  });

  it("says when a filter has no record (LC14)", async () => {
    renderPage(server(() => json(page([]))), `/ledger-replays?instrumentId=${bbb.id}`);

    expect(await screen.findByText("No ledger replay for this filter.")).toBeInTheDocument();
  });

  it("leaves out a value it cannot read (LC14)", async () => {
    const { requests } = renderPage(server(() => json(page([]))), "/ledger-replays?accountId=nope&instrumentId=x&page=abc");

    await screen.findByText("No ledger replay has changed the ledger of your firm.");
    const sent = new URL(requestsTo(requests, "GET", "/ledger-replays")[0].url);
    expect(sent.searchParams.has("accountId")).toBe(false);
    expect(sent.searchParams.has("instrumentId")).toBe(false);
    expect(sent.searchParams.get("page")).toBe("1");
  });

  it("pages when there are more than 20 records and keeps the filter (LC14)", async () => {
    const { requests } = renderPage(
      server((url) => json(page([replay()], 21, Number(url.searchParams.get("page"))))),
      `/ledger-replays?accountId=${e2.id}`,
    );

    await screen.findByRole("table", { name: "Ledger replay records" });
    fireEvent.click(screen.getByRole("button", { name: "Next" }));

    await waitFor(() => expect(requestsTo(requests, "GET", "/ledger-replays")).toHaveLength(2));
    const second = new URL(requestsTo(requests, "GET", "/ledger-replays")[1].url);
    expect(second.searchParams.get("page")).toBe("2");
    expect(second.searchParams.get("accountId")).toBe(e2.id);
  });

  it("shows no pager for 20 records or fewer (LC14)", async () => {
    renderPage(server(() => json(page([replay()], 20))));

    await screen.findByRole("table", { name: "Ledger replay records" });
    expect(screen.queryByRole("button", { name: "Next" })).not.toBeInTheDocument();
  });

  it("shows the sentences of a 404 and a 403 (LC14, LC13)", async () => {
    renderPage(server(() => problem(404, {})), `/ledger-replays?accountId=${e2.id}`);
    expect(await screen.findByText("The account or the instrument was not found.")).toBeInTheDocument();
  });

  it("shows the sentence of a 403 (LC13)", async () => {
    renderPage(server(() => problem(403, {})));
    expect(await screen.findByText("Only a firm administrator can see ledger replay records.")).toBeInTheDocument();
  });
});
