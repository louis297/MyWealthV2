import { screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import type { RelianceArrangement } from "@/features/reliance/relianceApi";
import { RelianceArrangementPage } from "@/features/reliance/RelianceArrangementPage";
import { RelianceArrangementsPage } from "@/features/reliance/RelianceArrangementsPage";
import type { CurrentUser } from "@/features/session/sessionSlice";
import { admin, adviserMe, renderPortal } from "@/test/dueDiligence";
import { chooseOption } from "@/test/chooseOption";
import { json, stubBrowser } from "@/test/fees";
import { page } from "@/test/monitoring";
import { endedOnboarding, harbour, harbourId, kauri, kauriId, onboardingId } from "@/test/reliance";

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return { ...actual, startLogin: vi.fn() };
});

// adviser-portal-due-diligence-reliance "The arrangements of the firm" and "One arrangement" (RL2, RL3).

const routes = [
  { path: "/reliance-arrangements", element: <RelianceArrangementsPage /> },
  { path: "/reliance-arrangements/:id", element: <RelianceArrangementPage /> },
];

const overList =
  "An arrangement is your firm's record of its arrangement with one other firm. It is not the written agreement, which your firm keeps. The platform checks nothing about the other firm.";

type Answers = { arrangements?: RelianceArrangement[]; arrangement?: RelianceArrangement | null };

function renderAt(path: string, answers: Answers = {}, me: CurrentUser = admin()) {
  stubBrowser(path.split("?")[0]);
  return renderPortal(me, routes, path, (request) => {
    const url = new URL(request.url);
    if (url.pathname === "/api/reliance-arrangements") {
      return json(page(answers.arrangements ?? []));
    }
    if (url.pathname.startsWith("/api/reliance-arrangements/")) {
      return answers.arrangement === null ? new Response("", { status: 404 }) : json(answers.arrangement ?? kauri());
    }
    return undefined;
  });
}

function calls(requests: Request[]) {
  return requests.filter((request) => new URL(request.url).pathname === "/api/reliance-arrangements").map((request) => new URL(request.url));
}

function writes(requests: Request[]) {
  return requests.filter((request) => request.method !== "GET");
}

describe("the arrangements of the firm (adviser-portal-due-diligence-reliance RL2)", () => {
  it("lists the arrangements with their columns and the sentence, opens on In force, and offers a new arrangement to a holder", async () => {
    const { requests } = renderAt("/reliance-arrangements", { arrangements: [harbour(), kauri(), endedOnboarding()] });

    expect(await screen.findByRole("heading", { level: 1, name: "Reliance arrangements" })).toBeInTheDocument();
    expect(screen.getByText(overList)).toBeInTheDocument();
    await screen.findByRole("link", { name: "Kauri Wealth Limited" });
    const table = screen.getByRole("table");
    expect(within(table).getAllByRole("columnheader").map((cell) => cell.textContent)).toEqual([
      "Firm",
      "Direction",
      "Basis",
      "Agreed on",
      "Status",
      "In use",
    ]);
    const rows = within(table).getAllByRole("row").slice(1);
    expect(within(rows[0]).getByRole("link", { name: "Harbour Trustees Limited" })).toHaveAttribute("href", `/reliance-arrangements/${harbourId}`);
    expect(within(rows[0]).getByText("New Zealand")).toBeInTheDocument();
    expect(within(rows[0]).getByText("It relies on your firm")).toBeInTheDocument();
    expect(within(rows[0]).getByText("Member of the same business group")).toBeInTheDocument();
    expect(within(rows[0]).getByText("2027-04-01")).toBeInTheDocument();
    expect(within(rows[0]).getByText("In force")).toHaveAttribute("data-tone", "neutral");
    expect(within(rows[0]).getByText("1 file made")).toBeInTheDocument();
    expect(within(rows[1]).getByRole("link", { name: "Kauri Wealth Limited" })).toHaveAttribute("href", `/reliance-arrangements/${kauriId}`);
    expect(within(rows[1]).getByText("Your firm relies on it")).toBeInTheDocument();
    expect(within(rows[1]).getByText("Reporting entity")).toBeInTheDocument();
    expect(within(rows[1]).getByText("40 verifications in force")).toBeInTheDocument();
    expect(within(rows[1]).getByText("2 with records awaited")).toBeInTheDocument();
    expect(within(rows[2]).getByText("Ended")).toHaveAttribute("data-tone", "neutral");
    expect(within(rows[2]).getByText("on 2027-09-30")).toBeInTheDocument();
    expect(within(rows[2]).getByText("Agent")).toBeInTheDocument();
    expect(within(rows[2]).getByText("3 verifications in force")).toBeInTheDocument();
    expect(within(rows[2]).queryByText(/with records awaited/)).not.toBeInTheDocument();
    expect(screen.getByRole("link", { name: "New arrangement" })).toHaveAttribute("href", "/reliance-arrangements/new");
    const first = calls(requests)[0];
    expect(first.searchParams.get("status")).toBe("InForce");
    expect(first.searchParams.get("pageSize")).toBe("20");
    expect(first.searchParams.get("direction")).toBeNull();
    expect(first.searchParams.get("basis")).toBeNull();
    expect(first.searchParams.get("search")).toBeNull();
  });

  it("shows an Adviser the list and no New arrangement", async () => {
    renderAt("/reliance-arrangements", { arrangements: [kauri()] }, adviserMe());

    expect(await screen.findByRole("link", { name: "Kauri Wealth Limited" })).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "New arrangement" })).not.toBeInTheDocument();
  });

  it("keeps the four filters in the address and sends them as written, All of Status sending none", async () => {
    const { requests, router } = renderAt("/reliance-arrangements?search=Kauri&direction=Inward&basis=Agent", { arrangements: [kauri()] });

    await screen.findByRole("link", { name: "Kauri Wealth Limited" });
    const first = calls(requests)[0];
    expect(first.searchParams.get("search")).toBe("Kauri");
    expect(first.searchParams.get("direction")).toBe("Inward");
    expect(first.searchParams.get("basis")).toBe("Agent");
    expect(first.searchParams.get("status")).toBe("InForce");
    expect(screen.getByLabelText("Search")).toHaveValue("Kauri");

    await chooseOption("Status", "All");
    await waitFor(() => expect(router.state.location.search).toContain("status=All"));
    await waitFor(() => expect(calls(requests).at(-1)?.searchParams.get("status")).toBeNull());

    await chooseOption("Status", "Ended");
    await waitFor(() => expect(calls(requests).at(-1)?.searchParams.get("status")).toBe("Ended"));

    await chooseOption("Direction", "It relies on your firm");
    await waitFor(() => expect(router.state.location.search).toContain("direction=Outward"));
    await waitFor(() => expect(calls(requests).at(-1)?.searchParams.get("direction")).toBe("Outward"));

    await chooseOption("Basis", "Overseas equivalent");
    await waitFor(() => expect(calls(requests).at(-1)?.searchParams.get("basis")).toBe("OverseasEquivalent"));
  });

  it("says when the firm has no arrangement, and when none matches the filters, with Clear filters", async () => {
    renderAt("/reliance-arrangements");
    expect(await screen.findByText("No reliance arrangement.")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Clear filters" })).not.toBeInTheDocument();
  });

  it("says when no arrangement matches the filters, and Clear filters opens the list on In force", async () => {
    const { router } = renderAt("/reliance-arrangements?direction=Outward&status=Ended");
    expect(await screen.findByText("No arrangement matches these filters.")).toBeInTheDocument();

    screen.getByRole("button", { name: "Clear filters" }).click();
    await waitFor(() => expect(router.state.location.search).toBe(""));
  });
});

describe("one arrangement (adviser-portal-due-diligence-reliance RL3)", () => {
  it("shows the fields, what it is in use for, and Edit and End the arrangement to a holder while it is in force", async () => {
    renderAt(`/reliance-arrangements/${kauriId}`, { arrangement: kauri() });

    expect(await screen.findByRole("heading", { level: 1, name: "Kauri Wealth Limited" })).toBeInTheDocument();
    expect(screen.getByText("In force")).toHaveAttribute("data-tone", "neutral");
    expect(screen.getByText("New Zealand")).toBeInTheDocument();
    expect(screen.getByText("FSP000000")).toBeInTheDocument();
    expect(screen.getByText("Your firm relies on it")).toBeInTheDocument();
    expect(screen.getByText("Reporting entity")).toBeInTheDocument();
    expect(screen.getByText("2027-03-01")).toBeInTheDocument();
    expect(screen.getByText("Read their programme and their last audit report.")).toBeInTheDocument();
    expect(screen.getByText("Recorded by Taylor Admin on 2027-03-02 11:10")).toBeInTheDocument();
    expect(screen.getByText("40 verifications in force")).toBeInTheDocument();
    expect(screen.getByText("2 with records awaited")).toBeInTheDocument();
    expect(screen.getByText("It names no customer. The Due Diligence Register marks the records that rest on another firm.")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Edit" })).toHaveAttribute("href", `/reliance-arrangements/${kauriId}/edit`);
    expect(screen.getByRole("button", { name: "End the arrangement" })).toBeInTheDocument();
  });

  it("shows the end of an ended arrangement, and neither action", async () => {
    renderAt(`/reliance-arrangements/${onboardingId}`, { arrangement: endedOnboarding() });

    expect(await screen.findByRole("heading", { level: 1, name: "Example Onboarding Services Limited" })).toBeInTheDocument();
    expect(screen.getByText("Ended")).toHaveAttribute("data-tone", "neutral");
    expect(screen.getByText("Ended on 2027-09-30")).toBeInTheDocument();
    expect(screen.getByText("by Taylor Admin on 2027-10-01 14:02")).toBeInTheDocument();
    expect(screen.getByText("The service agreement ended.")).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Edit" })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "End the arrangement" })).not.toBeInTheDocument();
  });

  it("shows the files made of an outward arrangement", async () => {
    renderAt(`/reliance-arrangements/${harbourId}`, { arrangement: harbour() });

    expect(await screen.findByText("1 file made")).toBeInTheDocument();
    expect(screen.getByText("It relies on your firm")).toBeInTheDocument();
    expect(screen.queryByText(/verifications in force/)).not.toBeInTheDocument();
  });

  it.each([
    ["an Adviser", adviserMe()],
    ["a TenantAdmin of a Tenant that reserves compliance", admin({ compliancePermissions: false })],
  ])("shows %s the arrangement with neither action, and sends no write", async (_who, me) => {
    const { requests } = renderAt(`/reliance-arrangements/${kauriId}`, { arrangement: kauri() }, me);

    expect(await screen.findByRole("heading", { level: 1, name: "Kauri Wealth Limited" })).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Edit" })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "End the arrangement" })).not.toBeInTheDocument();
    expect(writes(requests)).toEqual([]);
  });

  it("shows Not found for an id the firm does not have", async () => {
    renderAt(`/reliance-arrangements/${kauriId}`, { arrangement: null });

    expect(await screen.findByText("Not found")).toBeInTheDocument();
  });
});
