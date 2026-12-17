import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { ScreeningHitsPage } from "@/features/screening/ScreeningHitsPage";
import type { ScreeningHit } from "@/features/screening/screeningApi";
import { admin, customerId, hit, renderPortal, sanctionsHitId } from "@/test/dueDiligence";
import { chooseOption } from "@/test/chooseOption";
import { json, stubBrowser } from "@/test/fees";

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return { ...actual, startLogin: vi.fn() };
});

// adviser-portal-due-diligence-screening "The hits of the firm" (SC3), with the list item of due-diligence-screening §8.1.

const routes = [
  { path: "/screening-hits", element: <ScreeningHitsPage /> },
  { path: "/customers/:id/due-diligence/screening", element: <p>the screening page</p> },
];

function firmHit(overrides: Partial<ScreeningHit> = {}): ScreeningHit {
  const { actions: _actions, ...item } = hit({ customer: { id: customerId, name: "Jordan Lee" }, ...overrides });
  return item;
}

function serve(items: ScreeningHit[], totalCount = items.length) {
  return (request: Request) =>
    request.method === "GET" && new URL(request.url).pathname === "/api/screening-hits"
      ? json({ items, page: 1, pageSize: 20, totalCount })
      : undefined;
}

function hitCalls(requests: Request[]) {
  return requests.filter((request) => new URL(request.url).pathname === "/api/screening-hits").map((request) => new URL(request.url));
}

describe("the hits of the firm (adviser-portal-due-diligence-screening SC3)", () => {
  beforeEach(() => {
    stubBrowser("/screening-hits");
  });

  it("lists the hits with their columns, opens on To decide and sends what it counts", async () => {
    const { requests } = renderPortal(
      admin(),
      routes,
      "/screening-hits",
      serve([
        firmHit(),
        firmHit({ id: sanctionsHitId, kind: "Sanctions", status: "NotAMatchProposed", listName: "Sample sanctions list", inLatestAnswer: false, dateOfBirth: null }),
      ]),
    );

    expect(await screen.findByRole("heading", { level: 1, name: "Screening hits" })).toBeInTheDocument();
    await screen.findAllByRole("link", { name: "Jordan Lee" });
    const table = screen.getByRole("table");
    expect(within(table).getAllByRole("columnheader").map((cell) => cell.textContent)).toEqual([
      "Customer",
      "List entry",
      "Kind",
      "List",
      "Status",
      "First seen",
      "Last seen",
    ]);
    const rows = within(table).getAllByRole("row").slice(1);
    expect(within(rows[0]).getByRole("link", { name: "Jordan Lee" })).toHaveAttribute("href", `/customers/${customerId}/due-diligence/screening`);
    expect(rows[0]).toHaveTextContent("born 1961-05-02");
    expect(rows[0]).toHaveTextContent("Politically exposed person");
    expect(rows[0]).toHaveTextContent("Sample list of prominent public functions");
    expect(within(rows[0]).getByText("To decide")).toBeInTheDocument();
    expect(rows[0]).toHaveTextContent("2026-12-16 16:00");
    expect(rows[0]).not.toHaveTextContent("no longer returned");
    expect(within(rows[1]).getByText("Not a match, to confirm")).toBeInTheDocument();
    expect(rows[1]).toHaveTextContent("Sanctions");
    expect(rows[1]).toHaveTextContent("no longer returned");
    expect(within(table).queryAllByRole("button")).toHaveLength(0);

    const sent = hitCalls(requests)[0];
    expect(sent.searchParams.get("status")).toBe("Open,NotAMatchProposed");
    expect(sent.searchParams.get("kind")).toBeNull();
    expect(sent.searchParams.get("pageSize")).toBe("20");
    expect(screen.getByLabelText("Status")).toHaveTextContent("To decide");
  });

  it("keeps the filters in the address, sends them as written and opens page 1 on a change", async () => {
    const { requests, router } = renderPortal(admin(), routes, "/screening-hits?page=2", serve([firmHit()], 30));

    await screen.findByRole("link", { name: "Jordan Lee" });
    await chooseOption("Status", "Marked as a match");
    await waitFor(() => expect(router.state.location.search).toContain("status=Match"));
    expect(new URLSearchParams(router.state.location.search).get("page")).toBe("1");
    await waitFor(() => expect(hitCalls(requests).at(-1)!.searchParams.get("status")).toBe("Match"));

    await chooseOption("Kind", "Sanctions");
    await waitFor(() => expect(router.state.location.search).toContain("kind=Sanctions"));
    await waitFor(() => expect(hitCalls(requests).at(-1)!.searchParams.get("kind")).toBe("Sanctions"));
    expect(hitCalls(requests).at(-1)!.searchParams.get("status")).toBe("Match");

    await chooseOption("Status", "All");
    await waitFor(() => expect(new URLSearchParams(router.state.location.search).get("status")).toBe("All"));
    await waitFor(() => expect(hitCalls(requests).at(-1)!.searchParams.get("status")).toBeNull());
  });

  it.each([
    ["no status", "/screening-hits"],
    ["a status the select does not have", "/screening-hits?status=Bogus"],
  ])("shows To decide for an address with %s", async (_case, path) => {
    const { requests } = renderPortal(admin(), routes, path, serve([]));

    expect(await screen.findByText("No hit waits for a decision.")).toBeInTheDocument();
    expect(hitCalls(requests)[0].searchParams.get("status")).toBe("Open,NotAMatchProposed");
    expect(screen.queryByRole("button", { name: "Clear filters" })).not.toBeInTheDocument();
  });

  it("says No hit matches these filters under another filter, and Clear filters returns to To decide", async () => {
    const { requests, router } = renderPortal(admin(), routes, "/screening-hits?status=Match&kind=Sanctions", serve([]));

    expect(await screen.findByText("No hit matches these filters.")).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Clear filters" }));

    await waitFor(() => expect(router.state.location.search).not.toContain("kind"));
    expect(new URLSearchParams(router.state.location.search).get("status")).toBeNull();
    await waitFor(() => expect(hitCalls(requests).at(-1)!.searchParams.get("status")).toBe("Open,NotAMatchProposed"));
    expect(hitCalls(requests).at(-1)!.searchParams.get("kind")).toBeNull();
  });

  it("pages 20 to a page", async () => {
    const { requests } = renderPortal(admin(), routes, "/screening-hits", serve([firmHit()], 45));

    // The table is drawn before the list answers; Next is enabled once it has.
    await screen.findByRole("link", { name: "Jordan Lee" });
    fireEvent.click(screen.getByRole("button", { name: "Next" }));
    await waitFor(() => expect(hitCalls(requests).at(-1)!.searchParams.get("page")).toBe("2"));
  });
});
