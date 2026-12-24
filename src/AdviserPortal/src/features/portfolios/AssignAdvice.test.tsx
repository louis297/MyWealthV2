import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";
import type { AssignmentAdvice, AssignmentLine } from "@/features/portfolios/portfoliosApi";
import { formatInstant } from "@/shared/time/instant";
import type { Tenant } from "@/shared/types/tenant";
import { accountPageRoute } from "@/test/accountPage";
import { admin, adviser, customerId, sentBody } from "@/test/advice";
import {
  accepted,
  advicePortfolio,
  balancedId,
  givenId,
  givenRecord,
  growthId,
  incomeId,
  openRecord,
  recommendation,
  recommendationId,
  recordReads,
  recordRoute,
  recordsPath,
  recordWorld,
  reviewId,
  savingsAccountId,
  secondRecommendationId,
  travelAccountId,
  withdrawnRecord,
} from "@/test/adviceRecords";
import { chooseOption, openSelect } from "@/test/chooseOption";
import { renderPortal, tenant } from "@/test/dueDiligence";
import { json, problem, requestsTo, stubBrowser, type Handler } from "@/test/fees";

// adviser-portal-advice-records AR17 to AR20: the section Portfolio of the tab Settings of a Custodial account.

const portfolioPath = `/accounts/${savingsAccountId}/portfolio`;
const settingsPath = `/accounts/${savingsAccountId}/settings`;
const alex = { id: "aaaaaaaa-0000-4000-8000-000000000001", name: "Alex Adviser" };
const rebalanceId = "12121212-0000-0000-0000-000000000001";

const account = {
  id: savingsAccountId,
  tenantId: tenant.id,
  customerId,
  customerName: "Mia Robinson",
  name: "Savings",
  type: "Brokerage",
  custodyMode: "Custodial",
  currency: "NZD",
  depositReference: "K7M3Q9PXB",
  cashBalance: 300,
  reservedCash: 0,
  availableCash: 300,
  withdrawableCash: 300,
  status: "Open",
  isActive: true,
  rowVersion: "AAAA",
  closure: null,
  valuedThrough: null,
};

/** The accepted plan, for a new account and for another account. */
const plan = givenRecord({
  decision: accepted,
  recommendations: [
    recommendation(),
    recommendation({ id: reviewId, account: { id: travelAccountId, name: "Travel", currency: "NZD" }, action: "Remove", portfolio: null }),
  ],
});
const lessRiskId = "3c5e7a90-1b2d-4f6a-8c0e-2d4f6a8b0c1e";
const otherNewAccountId = "4d6f8b01-2c3e-4a7b-9d1f-3e5a7b9c1d2f";
/** A second record in force: for this account, and for a new one, which this account does not name (advice-assignments R6). */
const lessRisk = givenRecord({
  id: lessRiskId,
  title: "Less risk for your savings",
  recommendations: [
    recommendation({
      id: secondRecommendationId,
      account: { id: savingsAccountId, name: "Savings", currency: "NZD" },
      action: "Change",
      portfolio: advicePortfolio({ id: balancedId, name: "Balanced model" }),
    }),
    recommendation({ id: otherNewAccountId, portfolio: advicePortfolio({ id: incomeId, name: "Income model" }) }),
  ],
});
/** The two records in force, a record that a later one replaced, one in preparation and one withdrawn. */
const records = [
  plan,
  lessRisk,
  { ...givenRecord({ title: "Replaced plan", replacedBy: { id: givenId, title: plan.title, givenOn: "2026-12-29" } }), id: reviewId },
  openRecord(),
  withdrawnRecord(),
];
const forNew = "Investing your savings for retirement of 2026-12-29: Assign Growth 80/20";
const forThis = "Less risk for your savings of 2026-12-29: Change to Balanced model";

function advice(overrides: Partial<AssignmentAdvice> = {}): AssignmentAdvice {
  return {
    status: "Follows",
    recommendation: { id: recommendationId, action: "Assign", portfolio: { id: growthId, name: "Growth 80/20" } },
    adviceRecord: { id: givenId, title: plan.title, givenOn: "2026-12-29", status: "Given", replaced: false, decision: "Accepted" },
    note: null,
    linkedBy: alex,
    linkedAt: "2026-12-31T02:00:00Z",
    ...overrides,
  };
}

const none: AssignmentAdvice = { status: "NoAdvice", recommendation: null, adviceRecord: null, note: null, linkedBy: null, linkedAt: null };

function withSetting(assignmentNeedsAdvice: boolean): Tenant {
  return { ...tenant, advice: { assignmentNeedsAdvice, adviceMonths: 12 } };
}

/** The tab Settings of the account: with no portfolio, or with `assigned` as the advice link of its assignment. */
function renderSettings({
  assigned = null,
  handler = () => undefined,
  me = admin(),
  firm = withSetting(false),
}: { assigned?: AssignmentAdvice | null; handler?: Handler; me?: ReturnType<typeof admin>; firm?: Tenant } = {}) {
  const reads = recordReads(recordWorld(records));
  return renderPortal(
    me,
    [accountPageRoute, { path: "/rebalances/:id", element: <p>rebalance page</p> }],
    settingsPath,
    async (request) => {
      const answer = await handler(request);
      if (answer || request.method !== "GET") {
        return answer;
      }
      const path = new URL(request.url).pathname.replace(/^\/api/, "");
      if (path === `/accounts/${savingsAccountId}`) {
        return json(account);
      }
      if (path === portfolioPath) {
        return assigned
          ? json({ accountId: savingsAccountId, portfolioId: growthId, status: "Active", rebalance: null, advice: assigned })
          : json({ status: 404 }, 404);
      }
      return reads(request);
    },
    firm,
  );
}

const onAssign = (answer: () => Response): Handler => (request) =>
  request.method === "POST" && request.url.endsWith(portfolioPath) ? answer() : undefined;
const proposed = () => json({ status: "Proposed", rebalanceId });

/** The names and the values of the options of the open select. */
async function openAdvice(scope?: Parameters<typeof openSelect>[1]) {
  await openSelect("Advice it follows", scope);
  await screen.findByRole("option", { name: forNew });
  return screen.getAllByRole("option").map((option) => option.textContent);
}

function pick(name: string) {
  const option = screen.getByRole("option", { name });
  fireEvent.pointerDown(option, { pointerType: "mouse", button: 0 });
  fireEvent.click(option);
}

describe("the choice of advice in the Assign control (adviser-portal-advice-records AR17)", () => {
  beforeEach(() => stubBrowser(settingsPath));

  it("sends the portfolio alone when nothing was chosen, and reads no advice", async () => {
    const { requests } = renderSettings({ handler: onAssign(proposed) });

    await chooseOption("Portfolio", "Growth 80/20");
    fireEvent.click(screen.getByRole("button", { name: "Assign" }));

    expect(await screen.findByText("rebalance page")).toBeInTheDocument();
    expect(await sentBody(requests, "POST", portfolioPath)).toEqual({ portfolioId: growthId });
    expect(requestsTo(requests, "GET", recordsPath)).toHaveLength(0);
  });

  it("offers the recommendations in force for the account and for a new account, and No advice, and sends the one chosen", async () => {
    const { requests } = renderSettings({ handler: onAssign(proposed) });

    await chooseOption("Portfolio", "Growth 80/20");
    expect(await openAdvice()).toEqual([forNew, forThis, "No advice"]);
    pick(forNew);
    expect(screen.queryByText(/This advice recommended/)).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Assign" }));

    expect(await screen.findByText("rebalance page")).toBeInTheDocument();
    expect(await sentBody(requests, "POST", portfolioPath)).toEqual({ portfolioId: growthId, recommendationId });
    // The records that are replaced, withdrawn or in preparation are not read.
    expect(requestsTo(requests, "GET", `${recordsPath}/${givenId}`)).toHaveLength(1);
    expect(requestsTo(requests, "GET", `${recordsPath}/${reviewId}`)).toHaveLength(0);
  });

  it("does not offer the recommendation for a new account of a record that has a recommendation for this account", async () => {
    renderSettings();

    await chooseOption("Portfolio", "Growth 80/20");
    const offered = await openAdvice();

    expect(offered).toContain(forThis);
    expect(offered).not.toContain("Less risk for your savings of 2026-12-29: Assign Income model");
  });

  it("says that the assignment will differ before it sends, and still sends", async () => {
    const { requests } = renderSettings({ handler: onAssign(proposed) });

    await chooseOption("Portfolio", "Growth 80/20");
    await openAdvice();
    pick(forThis);
    expect(
      await screen.findByText("This advice recommended Balanced model. The assignment will read as differing from it."),
    ).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Assign" }));

    expect(await screen.findByText("rebalance page")).toBeInTheDocument();
    expect(await sentBody(requests, "POST", portfolioPath)).toEqual({ portfolioId: growthId, recommendationId: secondRecommendationId });
  });

  it("asks with No advice for a text that may stay empty, and sends it when it is written", async () => {
    const { requests } = renderSettings({ handler: onAssign(() => json({ status: "NothingToTrade", rebalanceId: null })) });

    await chooseOption("Portfolio", "Growth 80/20");
    expect(screen.queryByLabelText("Why it follows no advice")).not.toBeInTheDocument();
    await openAdvice();
    pick("No advice");
    fireEvent.change(await screen.findByLabelText("Why it follows no advice"), { target: { value: " The customer asked for it. " } });
    fireEvent.click(screen.getByRole("button", { name: "Assign" }));

    await waitFor(() => expect(requestsTo(requests, "POST", portfolioPath)).toHaveLength(1));
    expect(await sentBody(requests, "POST", portfolioPath)).toEqual({ portfolioId: growthId, adviceNote: "The customer asked for it." });
  });

  it("shows the server's sentence about the recommendation and reads the choice again", async () => {
    const refusal = "The recommendation is not in force for this account.";
    const { requests } = renderSettings({
      handler: onAssign(() => problem(400, { title: "Validation", errors: { RecommendationId: [refusal] } })),
    });

    await chooseOption("Portfolio", "Growth 80/20");
    await openAdvice();
    pick(forNew);
    fireEvent.click(screen.getByRole("button", { name: "Assign" }));

    expect(await screen.findByText(refusal)).toBeInTheDocument();
    await waitFor(() => expect(requestsTo(requests, "GET", recordsPath)).toHaveLength(2));
    expect(screen.getByLabelText("Advice it follows")).not.toHaveTextContent(forNew);
  });
});

describe("the Assign control of a firm that asks for advice (adviser-portal-advice-records AR18)", () => {
  beforeEach(() => stubBrowser(settingsPath));

  const sentence = "Your firm assigns a portfolio only on advice that the customer accepted in the last 12 months.";

  it("says so, offers no No advice, and waits for a recommendation", async () => {
    renderSettings({ firm: withSetting(true), me: adviser() });

    expect(await screen.findByText(sentence)).toBeInTheDocument();
    await chooseOption("Portfolio", "Growth 80/20");
    expect(screen.getByRole("button", { name: "Assign" })).toBeDisabled();
    expect(await openAdvice()).toEqual([forNew, forThis]);
    pick(forNew);
    await waitFor(() => expect(screen.getByRole("button", { name: "Assign" })).toBeEnabled());
  });

  it("says nothing of it with the setting off", async () => {
    renderSettings();

    await chooseOption("Portfolio", "Growth 80/20");
    expect(screen.getByRole("button", { name: "Assign" })).toBeEnabled();
    expect(screen.queryByText(sentence)).not.toBeInTheDocument();
  });

  it("shows the detail of a refusal advice_required", async () => {
    const detail = "This firm assigns a portfolio only on advice that the customer accepted in the last 12 months.";
    renderSettings({ handler: onAssign(() => problem(400, { title: "Bad Request", code: "advice_required", detail })) });

    await chooseOption("Portfolio", "Growth 80/20");
    fireEvent.click(screen.getByRole("button", { name: "Assign" }));

    expect(await screen.findByText(detail)).toBeInTheDocument();
  });
});

describe("the advice link of an assignment (adviser-portal-advice-records AR19)", () => {
  beforeEach(() => stubBrowser(settingsPath));

  it("shows the status in words, the record as a link, the decision, the note and who named it", async () => {
    renderSettings({ assigned: advice({ note: "Named after the call." }) });

    expect(await screen.findByText("Follows the advice named.")).toBeInTheDocument();
    const link = screen.getByRole("link", { name: "Investing your savings for retirement of 2026-12-29" });
    expect(link).toHaveAttribute("href", recordRoute(givenId));
    expect(link.parentElement).toHaveTextContent(/The customer's decision: Accepted$/);
    expect(screen.getByText("Named after the call.")).toBeInTheDocument();
    expect(screen.getByText(`Named ${formatInstant("2026-12-31T02:00:00Z")} by Alex Adviser`)).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Growth 80/20" })).toHaveAttribute("href", `/portfolios/${growthId}`);
  });

  it.each([
    ["Differs", "Differs from the advice named."],
    ["NotInForce", "The advice named is no longer in force."],
  ])("says %s in words, in no tone, and that no decision was recorded", async (status, words) => {
    const link = advice({ status });
    renderSettings({ assigned: { ...link, adviceRecord: { ...link.adviceRecord!, decision: null } } });

    const line = await screen.findByText(words);
    expect(line.className).not.toMatch(/status-/);
    expect(screen.getByText(/No decision recorded\.$/)).toBeInTheDocument();
  });

  it("says that no advice was named", async () => {
    renderSettings({ assigned: none });

    expect(await screen.findByText("No advice named.")).toBeInTheDocument();
    expect(screen.queryByText(/^Named /)).not.toBeInTheDocument();
  });

  it("links advice from a dialog and reads the portfolio of the account again", async () => {
    const { requests } = renderSettings({
      assigned: none,
      handler: (request) =>
        request.method === "POST" && request.url.endsWith(`${portfolioPath}/advice`) ? new Response(null, { status: 204 }) : undefined,
    });

    fireEvent.click(await screen.findByRole("button", { name: "Link advice" }));
    const dialog = within(await screen.findByRole("dialog"));
    expect(dialog.getByText("This names the advice the assignment follows. It trades nothing and changes no assignment.")).toBeInTheDocument();
    expect(dialog.getByRole("button", { name: "Link" })).toBeDisabled();
    const before = requestsTo(requests, "GET", portfolioPath).length;
    expect(await openAdvice(dialog)).toEqual([forNew, forThis, "No advice"]);
    pick(forNew);
    fireEvent.change(dialog.getByLabelText("Note"), { target: { value: "Forgotten at the assign." } });
    fireEvent.click(dialog.getByRole("button", { name: "Link" }));

    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    expect(await sentBody(requests, "POST", `${portfolioPath}/advice`)).toEqual({
      recommendationId,
      adviceNote: "Forgotten at the assign.",
    });
    await waitFor(() => expect(requestsTo(requests, "GET", portfolioPath).length).toBeGreaterThan(before));
  });

  it("shows a refusal in the dialog and keeps the note", async () => {
    renderSettings({
      assigned: none,
      handler: (request) =>
        request.method === "POST"
          ? problem(400, { title: "Validation", errors: { RecommendationId: ["Not in force."], AdviceNote: ["AdviceNote is too long."] } })
          : undefined,
    });

    fireEvent.click(await screen.findByRole("button", { name: "Link advice" }));
    const dialog = within(await screen.findByRole("dialog"));
    fireEvent.change(dialog.getByLabelText("Note"), { target: { value: "Kept." } });
    fireEvent.click(dialog.getByRole("button", { name: "Link" }));

    expect(await dialog.findByText("Not in force.")).toBeInTheDocument();
    expect(dialog.getByText("AdviceNote is too long.")).toBeInTheDocument();
    expect(dialog.getByLabelText("Note")).toHaveValue("Kept.");
  });

  it("offers no Link advice for an account that follows no portfolio", async () => {
    renderSettings();

    await screen.findByRole("button", { name: "Assign" });
    expect(screen.queryByRole("button", { name: "Link advice" })).not.toBeInTheDocument();
  });
});

describe("the earlier assignments (adviser-portal-advice-records AR20)", () => {
  beforeEach(() => stubBrowser(settingsPath));

  const historyPath = `${portfolioPath}/assignments`;
  const line = (overrides: Partial<AssignmentLine>): AssignmentLine => ({
    id: reviewId,
    portfolio: { id: balancedId, name: "Balanced model" },
    status: "Removed",
    assignedAt: "2026-11-01T01:00:00Z",
    assignedBy: alex,
    removed: { at: "2026-12-01T01:00:00Z", by: alex, kind: "Unassigned" },
    advice: none,
    ...overrides,
  });
  const lines = [
    line({ id: givenId, portfolio: { id: growthId, name: "Growth 80/20" }, status: "Active", assignedAt: "2026-12-31T02:00:00Z", removed: null, advice: advice() }),
    line({ removed: { at: "2026-12-31T02:00:00Z", by: alex, kind: "Replaced" }, advice: { ...none, note: "Asked for by the customer.", linkedAt: "2026-11-01T01:00:00Z", linkedBy: alex } }),
    line({ id: recommendationId, removed: { at: "2026-10-31T01:00:00Z", by: null, kind: "PortfolioDisabled" } }),
    line({ id: secondRecommendationId }),
    line({ id: travelAccountId, assignedBy: null, removed: null }),
  ];
  const history: Handler = (request) => (request.method === "GET" && request.url.endsWith(historyPath) ? json(lines) : undefined);

  it("sends its call only when opened, and lists every assignment with how it ended", async () => {
    const { requests } = renderSettings({ assigned: advice(), handler: history });

    const button = await screen.findByRole("button", { name: "Earlier assignments" });
    expect(button).toHaveAttribute("aria-expanded", "false");
    expect(requestsTo(requests, "GET", historyPath)).toHaveLength(0);
    fireEvent.click(button);

    const table = await screen.findByRole("table", { name: "Assignments" });
    const at = formatInstant;
    expect(
      within(table)
        .getAllByRole("row")
        .map((row) => [...row.querySelectorAll("th,td")].map((cell) => cell.textContent)),
    ).toEqual([
      ["Portfolio", "Assigned", "Ended", "Advice"],
      ["Growth 80/20", `${at("2026-12-31T02:00:00Z")} by Alex Adviser`, "—", "Follows the advice namedInvesting your savings for retirement of 2026-12-29"],
      ["Balanced model", `${at("2026-11-01T01:00:00Z")} by Alex Adviser`, `${at("2026-12-31T02:00:00Z")} by Alex Adviser. Replaced by another portfolio`, "No advice namedAsked for by the customer."],
      ["Balanced model", `${at("2026-11-01T01:00:00Z")} by Alex Adviser`, `${at("2026-10-31T01:00:00Z")}. The portfolio was disabled`, "No advice named"],
      ["Balanced model", `${at("2026-11-01T01:00:00Z")} by Alex Adviser`, `${at("2026-12-01T01:00:00Z")} by Alex Adviser. Taken off`, "No advice named"],
      ["Balanced model", at("2026-11-01T01:00:00Z"), "Not recorded", "No advice named"],
    ]);
    expect(requestsTo(requests, "GET", historyPath)).toHaveLength(1);
    expect(within(table).getByRole("link", { name: "Growth 80/20" })).toHaveAttribute("href", `/portfolios/${growthId}`);
  });

  it("says so for an account that never followed a portfolio", async () => {
    renderSettings({ handler: (request) => (request.url.endsWith(historyPath) ? json([]) : undefined) });

    fireEvent.click(await screen.findByRole("button", { name: "Earlier assignments" }));
    expect(await screen.findByText("This account follows no portfolio.")).toBeInTheDocument();
  });
});
