import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { ReviewReasonsPage } from "@/features/review/ReviewReasonsPage";
import type { ReviewReason } from "@/features/review/reviewApi";
import { admin, adviserMe, customerId, decisionId, handReason, renderPortal, reviewReason, taylor } from "@/test/dueDiligence";
import { chooseOption, openSelect } from "@/test/chooseOption";
import { json, stubBrowser } from "@/test/fees";

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return { ...actual, startLogin: vi.fn() };
});

// adviser-portal-due-diligence-review "The reasons of the firm" (RV3), with the list item of due-diligence-review §8.1.

const routes = [
  { path: "/review-reasons", element: <ReviewReasonsPage /> },
  { path: "/customers/:id/due-diligence/review", element: <p>the review page</p> },
];

const jordan = { id: customerId, name: "Jordan Lee" };

function firmReason(overrides: Partial<ReviewReason> = {}): ReviewReason {
  return reviewReason({ customer: jordan, ...overrides });
}

function serve(items: ReviewReason[], totalCount = items.length) {
  return (request: Request) =>
    request.method === "GET" && new URL(request.url).pathname === "/api/review-reasons"
      ? json({ items, page: 1, pageSize: 20, totalCount })
      : undefined;
}

function reasonCalls(requests: Request[]) {
  return requests.filter((request) => new URL(request.url).pathname === "/api/review-reasons").map((request) => new URL(request.url));
}

describe("the reasons of the firm (adviser-portal-due-diligence-review RV3)", () => {
  beforeEach(() => {
    stubBrowser("/review-reasons");
  });

  it("lists the reasons with their columns, each in its words, opens on Open and sends what it counts", async () => {
    const closed = handReason({
      id: "c1",
      customer: { id: "dddddddd-dddd-dddd-dddd-dddddddddddd", name: "Riley Shaw" },
      status: "Closed",
      closed: { how: "NoUpdate", by: taylor, at: "2028-12-18T01:10:00Z", submission: null, decision: decisionId },
    });
    const { requests } = renderPortal(admin(), routes, "/review-reasons", serve([firmReason({ answeredBy: 2 }), closed]));

    expect(await screen.findByRole("heading", { level: 1, name: "Review reasons" })).toBeInTheDocument();
    await screen.findByRole("link", { name: "Jordan Lee" });
    const table = screen.getByRole("table");
    expect(within(table).getAllByRole("columnheader").map((cell) => cell.textContent)).toEqual([
      "Customer",
      "Reason",
      "Raised",
      "Status",
      "Answered",
    ]);
    const rows = within(table).getAllByRole("row").slice(1);
    expect(within(rows[0]).getByRole("link", { name: "Jordan Lee" })).toHaveAttribute("href", `/customers/${customerId}/due-diligence/review`);
    expect(rows[0]).toHaveTextContent("The tax residency changed from New Zealand to overseas.");
    expect(within(rows[0]).getByText("2027-05-04 04:00 by the platform's check")).toBeInTheDocument();
    expect(within(rows[0]).getByText("Open")).toHaveAttribute("data-tone", "attention");
    expect(within(rows[0]).getByText("Submission 2 waits for a decision")).toBeInTheDocument();
    expect(within(rows[1]).getByRole("link", { name: "Riley Shaw" })).toBeInTheDocument();
    expect(rows[1]).toHaveTextContent("Sample data: an invented reason.");
    expect(within(rows[1]).getByText("2027-05-04 13:00 by Alex Adviser")).toBeInTheDocument();
    expect(within(rows[1]).getByText("Closed")).toHaveAttribute("data-tone", "done");
    expect(within(rows[1]).getByText("by a no-update decision of Taylor Admin on 2028-12-18 14:10")).toBeInTheDocument();
    expect(rows[1]).not.toHaveTextContent("waits for a decision");
    expect(within(table).queryAllByRole("button")).toHaveLength(0);
    expect(within(table).queryAllByRole("checkbox")).toHaveLength(0);

    const sent = reasonCalls(requests)[0];
    expect(sent.searchParams.get("status")).toBe("Open");
    expect(sent.searchParams.get("kind")).toBeNull();
    expect(sent.searchParams.get("pageSize")).toBe("20");
    expect(screen.getByLabelText("Status")).toHaveTextContent("Open");
  });

  it("prints a kind it does not know by its name", async () => {
    renderPortal(adviserMe(), routes, "/review-reasons", serve([firmReason({ kind: "SomethingNew", detail: null })]));

    await screen.findByRole("link", { name: "Jordan Lee" });
    expect(within(screen.getByRole("table")).getByText("SomethingNew")).toBeInTheDocument();
  });

  it("offers Open, Closed and All, and All then the nine short names, to every caller", async () => {
    renderPortal(adviserMe(), routes, "/review-reasons", serve([]));

    await screen.findByText("No record is due for review.");
    await openSelect("Status");
    expect(screen.getAllByRole("option").map((option) => option.textContent)).toEqual(["Open", "Closed", "All"]);
    fireEvent.keyDown(document.activeElement ?? document.body, { key: "Escape" });
    await openSelect("Reason");
    expect(screen.getAllByRole("option").map((option) => option.textContent)).toEqual([
      "All",
      "Review date",
      "Tax residency",
      "Bank account name",
      "Screening match",
      "Evidence withdrawn",
      "Risk rating",
      "Raised by a person",
      "Monitoring alert",
      "Reliance ended",
    ]);
  });

  it("keeps the filters in the address, sends them as written and opens page 1 on a change", async () => {
    const { requests, router } = renderPortal(admin(), routes, "/review-reasons?page=2", serve([firmReason()], 30));

    await screen.findByRole("link", { name: "Jordan Lee" });
    await chooseOption("Status", "Closed");
    await waitFor(() => expect(router.state.location.search).toContain("status=Closed"));
    expect(new URLSearchParams(router.state.location.search).get("page")).toBe("1");
    await waitFor(() => expect(reasonCalls(requests).at(-1)!.searchParams.get("status")).toBe("Closed"));

    await chooseOption("Reason", "Tax residency");
    await waitFor(() => expect(router.state.location.search).toContain("kind=TaxResidencyChanged"));
    await waitFor(() => expect(reasonCalls(requests).at(-1)!.searchParams.get("kind")).toBe("TaxResidencyChanged"));
    expect(reasonCalls(requests).at(-1)!.searchParams.get("status")).toBe("Closed");

    await chooseOption("Status", "All");
    await waitFor(() => expect(new URLSearchParams(router.state.location.search).get("status")).toBe("All"));
    await waitFor(() => expect(reasonCalls(requests).at(-1)!.searchParams.get("status")).toBeNull());
  });

  it("reads the filters from the address", async () => {
    const { requests } = renderPortal(admin(), routes, "/review-reasons?status=Closed&kind=ScreeningMatch", serve([firmReason()]));

    await screen.findByRole("link", { name: "Jordan Lee" });
    const sent = reasonCalls(requests)[0];
    expect(sent.searchParams.get("status")).toBe("Closed");
    expect(sent.searchParams.get("kind")).toBe("ScreeningMatch");
    expect(screen.getByLabelText("Status")).toHaveTextContent("Closed");
    expect(screen.getByLabelText("Reason")).toHaveTextContent("Screening match");
  });

  it.each([
    ["no status", "/review-reasons"],
    ["a status the select does not have", "/review-reasons?status=Bogus&kind=Bogus"],
  ])("shows Open for an address with %s, and says No record is due for review.", async (_case, path) => {
    const { requests } = renderPortal(admin(), routes, path, serve([]));

    expect(await screen.findByText("No record is due for review.")).toBeInTheDocument();
    expect(reasonCalls(requests)[0].searchParams.get("status")).toBe("Open");
    expect(reasonCalls(requests)[0].searchParams.get("kind")).toBeNull();
    expect(screen.queryByRole("button", { name: "Clear filters" })).not.toBeInTheDocument();
  });

  it("says No reason matches these filters. under another filter, and Clear filters returns to Open", async () => {
    const { requests, router } = renderPortal(admin(), routes, "/review-reasons?status=Closed&kind=RaisedByPerson", serve([]));

    expect(await screen.findByText("No reason matches these filters.")).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Clear filters" }));

    await waitFor(() => expect(router.state.location.search).not.toContain("kind"));
    expect(new URLSearchParams(router.state.location.search).get("status")).toBeNull();
    await waitFor(() => expect(reasonCalls(requests).at(-1)!.searchParams.get("status")).toBe("Open"));
    expect(reasonCalls(requests).at(-1)!.searchParams.get("kind")).toBeNull();
  });

  it("pages 20 to a page", async () => {
    const { requests } = renderPortal(admin(), routes, "/review-reasons", serve([firmReason()], 45));

    await screen.findByRole("link", { name: "Jordan Lee" });
    fireEvent.click(screen.getByRole("button", { name: "Next" }));
    await waitFor(() => expect(reasonCalls(requests).at(-1)!.searchParams.get("page")).toBe("2"));
  });
});

describe("a review reason of an alert in the list of the firm (adviser-portal-account-monitoring AM13)", () => {
  it("names the rule of the alert and links to it", async () => {
    stubBrowser("/review-reasons");
    const alertId = "a1e70000-0000-0000-0000-000000000005";
    renderPortal(admin(), routes, "/review-reasons", serve([firmReason({ kind: "MonitoringAlert", detail: { alert: alertId, rule: "NewPayee" } })]));

    const words = await screen.findByText("An alert of account monitoring (New payee) was closed as not explained.");
    expect(within(words.closest("tr") as HTMLElement).getByRole("link", { name: "Alert" })).toHaveAttribute("href", `/monitoring-alerts/${alertId}`);
  });
});

describe("a review reason of an ended arrangement in the list of the firm (adviser-portal-due-diligence-reliance RL13)", () => {
  it("links to the arrangement and to the evidence of the Customer", async () => {
    stubBrowser("/review-reasons");
    const arrangementId = "5e7a0000-0000-0000-0000-000000000001";
    renderPortal(
      admin(),
      routes,
      "/review-reasons",
      serve([firmReason({ kind: "RelianceEnded", detail: { verification: "7e700000-0000-0000-0000-000000000040", arrangement: arrangementId } })]),
    );

    const words = await screen.findByText("A reliance arrangement has ended, and the other firm's verification records never came.");
    const row = within(words.closest("tr") as HTMLElement);
    expect(row.getByRole("link", { name: "Arrangement" })).toHaveAttribute("href", `/reliance-arrangements/${arrangementId}`);
    expect(row.getByRole("link", { name: "Evidence" })).toHaveAttribute("href", `/customers/${customerId}/due-diligence`);
  });
});
