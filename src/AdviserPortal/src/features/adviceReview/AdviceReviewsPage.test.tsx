import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { AdviceReviewsPage } from "@/features/adviceReview/AdviceReviewsPage";
import type { AdviceReviewReason } from "@/features/adviceReview/adviceReviewApi";
import { admin, adviser, customerId, officer } from "@/test/advice";
import { givenId, savingsAccountId } from "@/test/adviceRecords";
import { accountReason, adviceDecisionId, adviceHandReason, adviceReason, alex, jordan, suitedReason } from "@/test/adviceReview";
import { chooseOption, openSelect } from "@/test/chooseOption";
import { renderPortal } from "@/test/dueDiligence";
import { json, stubBrowser } from "@/test/fees";

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return { ...actual, startLogin: vi.fn() };
});

// adviser-portal-advice-records "The review of advice": the list (AR33), with the list item of advice-review §8.1.

const routes = [
  { path: "/advice-reviews", element: <AdviceReviewsPage /> },
  { path: "/customers/:id/advice/review", element: <p>the review page</p> },
];

function serve(items: AdviceReviewReason[], totalCount = items.length) {
  return (request: Request) =>
    request.method === "GET" && new URL(request.url).pathname === "/api/advice-review-reasons"
      ? json({ items: items.map((item) => ({ customer: jordan, ...item })), page: 1, pageSize: 20, totalCount })
      : undefined;
}

function calls(requests: Request[]) {
  return requests.map((request) => new URL(request.url)).filter((url) => url.pathname === "/api/advice-review-reasons");
}

async function rowsOf() {
  await screen.findAllByRole("link", { name: "Jordan Lee" });
  return within(screen.getByRole("table")).getAllByRole("row").slice(1);
}

describe("the advice review reasons of the firm (adviser-portal-advice-records AR33)", () => {
  beforeEach(() => {
    stubBrowser("/advice-reviews");
  });

  it("lists the reasons with their columns, opens on Open and has no action", async () => {
    const { requests } = renderPortal(admin(), routes, "/advice-reviews", serve([adviceReason(), adviceHandReason(), suitedReason()]));

    expect(await screen.findByRole("heading", { level: 1, name: "Advice reviews" })).toBeInTheDocument();
    const rows = await rowsOf();
    const table = screen.getByRole("table");
    expect(within(table).getAllByRole("columnheader").map((cell) => cell.textContent)).toEqual([
      "Customer",
      "Reason",
      "About",
      "Raised",
      "Status",
    ]);
    expect(within(rows[0]).getByRole("link", { name: "Jordan Lee" })).toHaveAttribute("href", `/customers/${customerId}/advice/review`);
    expect(rows[0]).toHaveTextContent(
      "The fact find was changed after this advice: the advice rests on version 1, and the fact find is at version 2.",
    );
    expect(within(rows[0]).getByRole("link", { name: "Investing your savings for retirement" })).toHaveAttribute(
      "href",
      `/customers/${customerId}/advice/records/${givenId}`,
    );
    expect(within(rows[0]).getByText("2027-05-04 04:00 by the platform's check")).toBeInTheDocument();
    expect(within(rows[0]).getByText("Open")).toHaveAttribute("data-tone", "attention");

    expect(rows[1]).toHaveTextContent("Sample data: an invented reason.");
    expect(within(rows[1]).getAllByRole("cell")[2]).toHaveTextContent(/^—$/);
    expect(within(rows[1]).getByText("2027-05-04 13:00 by Alex Adviser")).toBeInTheDocument();

    // A reason about a record and an assignment names both.
    expect(within(rows[2]).getAllByRole("cell")[2]).toHaveTextContent("Investing your savings for retirement");
    expect(within(rows[2]).getByRole("link", { name: "Savings" })).toHaveAttribute("href", `/accounts/${savingsAccountId}/settings`);

    expect(within(table).queryAllByRole("button")).toHaveLength(0);
    expect(within(table).queryAllByRole("checkbox")).toHaveLength(0);
    const sent = calls(requests)[0].searchParams;
    expect([sent.get("status"), sent.get("kind"), sent.get("pageSize")]).toEqual(["Open", null, "20"]);
    expect(screen.getByLabelText("Status")).toHaveTextContent("Open");
  });

  it("opens the account of a reason for a ComplianceOfficer on the tab they read", async () => {
    renderPortal(officer(), routes, "/advice-reviews", serve([accountReason()]));

    const [row] = await rowsOf();
    expect(within(row).getByRole("link", { name: "Savings" })).toHaveAttribute("href", `/accounts/${savingsAccountId}`);
  });

  const at = "2027-05-18T01:10:00Z";
  const closedReason = (kind: string, closed: Partial<NonNullable<AdviceReviewReason["closed"]>>) =>
    adviceReason({ kind, status: "Closed", closed: { how: "Ended", by: alex, at, adviceRecord: null, decision: null, ...closed } });

  it.each([
    [
      "new advice",
      closedReason("FactFindChanged", { how: "NewAdvice", adviceRecord: { id: "r2", title: "Review of your savings plan" } }),
      "Closed by new advice: Review of your savings plan, given by Alex Adviser",
    ],
    ["a named advice", closedReason("AssignedWithoutAdvice", { how: "AdviceLinked" }), "Closed when Alex Adviser named the advice of the account"],
    ["a withdrawal", closedReason("ScheduledReview", {}), "Closed when the advice was withdrawn"],
    ["the end of an assignment", closedReason("AdviceNotInForce", {}), "Closed when the portfolio was taken off the account"],
    [
      "an end that may be either",
      closedReason("PortfolioWeightsChanged", {}),
      "Closed when the advice was withdrawn or the portfolio was taken off the account",
    ],
    ["a decision", closedReason("RaisedByPerson", { how: "Decision", decision: adviceDecisionId }), "Closed by Alex Adviser: no new advice"],
  ])("says how a reason was closed: %s", async (_case, reason, words) => {
    renderPortal(admin(), routes, "/advice-reviews?status=Closed", serve([reason]));

    const [row] = await rowsOf();
    expect(within(row).getByText("Closed")).toHaveAttribute("data-tone", "done");
    expect(within(row).getByText(words, { exact: false })).toHaveTextContent(`${words} 2027-05-18 13:10`);
  });

  it("links a reason that a decision closed to the decision on the Review page", async () => {
    renderPortal(
      admin(),
      routes,
      "/advice-reviews?status=Closed",
      serve([closedReason("RaisedByPerson", { how: "Decision", decision: adviceDecisionId })]),
    );

    const [row] = await rowsOf();
    expect(within(row).getByRole("link", { name: "Closed by Alex Adviser: no new advice" })).toHaveAttribute(
      "href",
      `/customers/${customerId}/advice/review?decisions=open`,
    );
  });

  it("offers Open, Closed and All, and All then the ten kinds", async () => {
    renderPortal(adviser(), routes, "/advice-reviews", serve([]));

    await screen.findByText("No advice is due for review.");
    await openSelect("Status");
    expect(screen.getAllByRole("option").map((option) => option.textContent)).toEqual(["Open", "Closed", "All"]);
    fireEvent.keyDown(document.activeElement ?? document.body, { key: "Escape" });
    await openSelect("Reason");
    expect(screen.getAllByRole("option").map((option) => option.textContent)).toEqual([
      "All",
      "Review date",
      "Fact find changed",
      "Risk profile changed",
      "Age of the risk profile",
      "Assessment withdrawn",
      "Suited profiles changed",
      "Target weights changed",
      "No advice named",
      "Advice not in force",
      "Raised by a person",
    ]);
  });

  it("keeps the filters in the address, sends them as written and opens page 1 on a change", async () => {
    const { requests, router } = renderPortal(admin(), routes, "/advice-reviews?page=2", serve([adviceReason()], 30));

    await rowsOf();
    expect(calls(requests)[0].searchParams.get("page")).toBe("2");
    await chooseOption("Status", "Closed");
    await waitFor(() => expect(router.state.location.search).toContain("status=Closed"));
    expect(new URLSearchParams(router.state.location.search).get("page")).toBe("1");
    await chooseOption("Reason", "Fact find changed");
    await waitFor(() => expect(router.state.location.search).toContain("kind=FactFindChanged"));
    await waitFor(() => expect(calls(requests).at(-1)!.searchParams.get("kind")).toBe("FactFindChanged"));
    expect(calls(requests).at(-1)!.searchParams.get("status")).toBe("Closed");

    await chooseOption("Status", "All");
    await waitFor(() => expect(new URLSearchParams(router.state.location.search).get("status")).toBe("All"));
    await waitFor(() => expect(calls(requests).at(-1)!.searchParams.get("status")).toBeNull());
  });

  it("shows Open and every kind for an address the selects do not have", async () => {
    const { requests } = renderPortal(admin(), routes, "/advice-reviews?status=Bogus&kind=Bogus", serve([]));

    expect(await screen.findByText("No advice is due for review.")).toBeInTheDocument();
    expect(calls(requests)[0].searchParams.get("status")).toBe("Open");
    expect(calls(requests)[0].searchParams.get("kind")).toBeNull();
    expect(screen.queryByRole("button", { name: "Clear filters" })).not.toBeInTheDocument();
  });

  it("says No reason matches these filters. under another filter, and Clear filters returns to Open", async () => {
    const { requests } = renderPortal(admin(), routes, "/advice-reviews?status=Closed&kind=RaisedByPerson", serve([]));

    expect(await screen.findByText("No reason matches these filters.")).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Clear filters" }));
    expect(await screen.findByText("No advice is due for review.")).toBeInTheDocument();
    expect(calls(requests).at(-1)!.searchParams.get("status")).toBe("Open");
    expect(calls(requests).at(-1)!.searchParams.get("kind")).toBeNull();
  });

  it("pages 20 to a page", async () => {
    const { requests } = renderPortal(admin(), routes, "/advice-reviews", serve([adviceReason()], 45));

    await rowsOf();
    fireEvent.click(screen.getByRole("button", { name: "Next" }));
    await waitFor(() => expect(calls(requests).at(-1)!.searchParams.get("page")).toBe("2"));
  });

  it("says that the reasons could not be read", async () => {
    renderPortal(admin(), routes, "/advice-reviews", (request) =>
      new URL(request.url).pathname === "/api/advice-review-reasons" ? json({ status: 500, title: "Server error" }, 500) : undefined,
    );

    expect(await screen.findByText("The advice review reasons could not be read.")).toBeInTheDocument();
  });
});

describe("a reason of the review of advice in words (advice-review §9)", () => {
  beforeEach(() => {
    stubBrowser("/advice-reviews");
  });

  const portfolio = { id: "p1", name: "Balanced" };

  it.each<[string, Partial<AdviceReviewReason>, string]>([
    ["ScheduledReview", { detail: { dueOn: "2027-12-29" } }, "The review date your firm set has come: 2027-12-29."],
    [
      "FactFindChanged",
      { detail: { fromVersion: null, toVersion: 1 } },
      "The advice rests on no fact find, and the customer has one now.",
    ],
    [
      "RiskProfileChanged",
      { detail: { from: "Balanced", to: "Growth", assessment: "a1" } },
      "The customer's risk profile is Growth. This advice rests on Balanced.",
    ],
    [
      "RiskProfileChanged",
      { detail: { from: null, to: "Growth", assessment: "a1" } },
      "The customer's risk profile is Growth. This advice rests on no risk profile.",
    ],
    [
      "RiskProfileAge",
      { detail: { assessment: "a1", statedOn: "2024-01-31", dueOn: "2027-01-31" } },
      "The customer's answers to the risk questionnaire are from 2024-01-31. Your firm asks again after 36 months.",
    ],
    [
      "RiskProfileAge",
      { detail: { assessment: "a1", statedOn: "2027-01-31", dueOn: "2027-02-28" } },
      "The customer's answers to the risk questionnaire are from 2027-01-31. Your firm asks again after 1 month.",
    ],
    ["AssessmentWithdrawn", { detail: { assessment: "a1" } }, "The risk profile assessment that this advice rests on was withdrawn."],
    [
      "SuitedProfilesChanged",
      { detail: { portfolio, from: [], to: ["Growth", "Aggressive"] } },
      "Your firm now states Balanced for Growth, Aggressive. When this advice was given it stated it for no risk profile.",
    ],
    [
      "PortfolioWeightsChanged",
      { detail: { portfolio } },
      "The target weights of Balanced are no longer those of the advice that this account follows.",
    ],
    ["AssignedWithoutAdvice", { detail: { portfolio } }, "This account follows Balanced, and nothing says which advice that follows."],
    ["AdviceNotInForce", { detail: { portfolio } }, "This account follows Balanced on advice that was replaced or withdrawn."],
    ["SomethingNew", { detail: null }, "SomethingNew"],
  ])("writes %s", async (kind, overrides, words) => {
    renderPortal(admin(), routes, "/advice-reviews", serve([adviceReason({ kind, ...overrides })]));

    const [row] = await rowsOf();
    expect(within(row).getAllByRole("cell")[1].textContent).toBe(words);
  });
});
