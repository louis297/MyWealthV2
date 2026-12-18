import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import type { RelianceArrangement } from "@/features/reliance/relianceApi";
import { RelianceArrangementForm } from "@/features/reliance/RelianceArrangementForm";
import { RelianceArrangementPage } from "@/features/reliance/RelianceArrangementPage";
import { RelianceArrangementsPage } from "@/features/reliance/RelianceArrangementsPage";
import type { CurrentUser } from "@/features/session/sessionSlice";
import { admin, adviserMe, countries, renderPortal } from "@/test/dueDiligence";
import { chooseOption, openSelect } from "@/test/chooseOption";
import { json, problem, stubBrowser } from "@/test/fees";
import { page } from "@/test/monitoring";
import { endedOnboarding, harbour, harbourId, kauri, kauriId, onboardingId } from "@/test/reliance";

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return { ...actual, startLogin: vi.fn() };
});

// adviser-portal-due-diligence-reliance "The arrangements of the firm" and "One arrangement" (RL2, RL3).

const routes = [
  { path: "/reliance-arrangements", element: <RelianceArrangementsPage /> },
  { path: "/reliance-arrangements/new", element: <RelianceArrangementForm /> },
  { path: "/reliance-arrangements/:id", element: <RelianceArrangementPage /> },
  { path: "/reliance-arrangements/:id/edit", element: <RelianceArrangementForm /> },
];

const overList =
  "An arrangement is your firm's record of its arrangement with one other firm. It is not the written agreement, which your firm keeps. The platform checks nothing about the other firm.";

type Answers = { arrangements?: RelianceArrangement[]; arrangement?: RelianceArrangement | null; write?: () => Response };

function renderAt(path: string, answers: Answers = {}, me: CurrentUser = admin()) {
  stubBrowser(path.split("?")[0]);
  return renderPortal(me, routes, path, (request) => {
    const url = new URL(request.url);
    if (request.method !== "GET") {
      return answers.write?.() ?? (request.method === "POST" && url.pathname === "/api/reliance-arrangements" ? json({ id: harbourId }, 201) : new Response(null, { status: 204 }));
    }
    if (url.pathname === "/api/countries") {
      return json(countries);
    }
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

const underForm =
  "The platform keeps what you state here and checks none of it: not that the other firm is supervised, not that it consents, not that it can give its records. The firm that relies stays responsible for its own due diligence.";

function type(label: string, value: string) {
  fireEvent.change(screen.getByLabelText(label), { target: { value } });
}

function optionNames() {
  return screen.getAllByRole("option").map((option) => option.textContent);
}

describe("the form of an arrangement (adviser-portal-due-diligence-reliance RL5)", () => {
  it("records an inward arrangement with the seven fields, the note required, and opens its page", async () => {
    const { requests, router } = renderAt("/reliance-arrangements/new");

    expect(await screen.findByRole("heading", { level: 1, name: "New arrangement" })).toBeInTheDocument();
    expect(screen.getByText(underForm)).toBeInTheDocument();
    expect(screen.getByLabelText("Agreed on")).toHaveValue("");
    fireEvent.click(screen.getByLabelText("Your firm relies on this firm"));
    expect(await screen.findByText("Note (required)")).toBeInTheDocument();
    expect(screen.getByText("What your firm did to satisfy itself that it may rely on this firm.")).toBeInTheDocument();
    await chooseOption("Basis", "Agent");
    expect(screen.getByText("It acts as an agent that the relying firm authorised.")).toBeInTheDocument();
    type("Firm name", "Example Onboarding Services Limited");
    await chooseOption("Country", "New Zealand");
    type("Registration", "FSP000001");
    type("Agreed on", "2027-02-01");
    type("Note (required)", "Service agreement of 1 February 2027.");
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    await waitFor(() => expect(router.state.location.pathname).toBe(`/reliance-arrangements/${harbourId}`));
    const posted = requests.find((request) => request.method === "POST")!;
    expect(new URL(posted.url).pathname).toBe("/api/reliance-arrangements");
    expect(await posted.json()).toEqual({
      direction: "Inward",
      basis: "Agent",
      firmName: "Example Onboarding Services Limited",
      country: "NZ",
      registration: "FSP000001",
      agreedOn: "2027-02-01",
      note: "Service agreement of 1 February 2027.",
    });
  });

  it("offers Overseas equivalent only for an inward arrangement, and then no New Zealand", async () => {
    renderAt("/reliance-arrangements/new");

    fireEvent.click(await screen.findByLabelText("This firm relies on your firm"));
    await openSelect("Basis");
    expect(optionNames()).toEqual(["Reporting entity", "Member of the same business group", "Agent"]);
    fireEvent.keyDown(screen.getByRole("listbox"), { key: "Escape" });
    expect(screen.getByText("Note")).toBeInTheDocument();
    expect(screen.queryByText("Note (required)")).not.toBeInTheDocument();

    fireEvent.click(screen.getByLabelText("Your firm relies on this firm"));
    await chooseOption("Basis", "Overseas equivalent");
    expect(screen.getByText("It is resident in another country and is supervised or regulated there for AML/CFT purposes.")).toBeInTheDocument();
    await openSelect("Country");
    expect(optionNames()).toEqual(["Australia"]);
  });

  it("sends an outward arrangement with no registration and no note as null", async () => {
    const { requests } = renderAt("/reliance-arrangements/new");

    fireEvent.click(await screen.findByLabelText("This firm relies on your firm"));
    await chooseOption("Basis", "Member of the same business group");
    type("Firm name", "Harbour Trustees Limited");
    await chooseOption("Country", "New Zealand");
    type("Agreed on", "2027-04-01");
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    await waitFor(() => expect(requests.some((request) => request.method === "POST")).toBe(true));
    expect(await requests.find((request) => request.method === "POST")!.json()).toEqual({
      direction: "Outward",
      basis: "BusinessGroupMember",
      firmName: "Harbour Trustees Limited",
      country: "NZ",
      registration: null,
      agreedOn: "2027-04-01",
      note: null,
    });
  });

  it("shows a 400 at its field, and the sentence of errors.Arrangements over the form", async () => {
    renderAt("/reliance-arrangements/new", {
      write: () =>
        problem(400, {
          errors: {
            FirmName: ["Enter the name of the other firm."],
            Note: ["Say what your firm did to satisfy itself."],
            Arrangements: ["The firm holds 500 arrangements."],
          },
        }),
    });

    fireEvent.click(await screen.findByLabelText("Your firm relies on this firm"));
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    expect(await screen.findByText("Enter the name of the other firm.")).toBeInTheDocument();
    expect(screen.getByText("Say what your firm did to satisfy itself.")).toBeInTheDocument();
    expect(screen.getByText("The firm holds 500 arrangements.")).toBeInTheDocument();
  });

  it("shows the direction and the basis of a change as text, and sends the five fields with the rowVersion", async () => {
    const { requests, router } = renderAt(`/reliance-arrangements/${kauriId}/edit`, { arrangement: kauri() });

    expect(await screen.findByText("A verification and a file that named this arrangement before keep the firm name they were written with.")).toBeInTheDocument();
    expect(screen.getByText("Your firm relies on this firm")).toBeInTheDocument();
    expect(screen.queryByRole("radio")).not.toBeInTheDocument();
    expect(screen.getByText("Reporting entity")).toBeInTheDocument();
    expect(screen.queryByLabelText("Basis")).not.toBeInTheDocument();
    expect(screen.getByLabelText("Firm name")).toHaveValue("Kauri Wealth Limited");
    expect(screen.getByLabelText("Agreed on")).toHaveValue("2027-03-01");
    type("Firm name", "Kauri Wealth Management Limited");
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    await waitFor(() => expect(router.state.location.pathname).toBe(`/reliance-arrangements/${kauriId}`));
    const put = requests.find((request) => request.method === "PUT")!;
    expect(new URL(put.url).pathname).toBe(`/api/reliance-arrangements/${kauriId}`);
    expect(await put.json()).toEqual({
      firmName: "Kauri Wealth Management Limited",
      country: "NZ",
      registration: "FSP000000",
      agreedOn: "2027-03-01",
      note: "Read their programme and their last audit report.",
      rowVersion: "AAAAAAAAB9E=",
    });
  });

  it("shows the conflict notice on a 409 and keeps what was typed", async () => {
    renderAt(`/reliance-arrangements/${kauriId}/edit`, {
      arrangement: kauri(),
      write: () => problem(409, { title: "Conflict" }),
    });

    await screen.findByDisplayValue("Kauri Wealth Limited");
    type("Firm name", "Kauri Wealth Management Limited");
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    expect(await screen.findByText("This row changed. Reload and try again.")).toBeInTheDocument();
    expect(screen.getByLabelText("Firm name")).toHaveValue("Kauri Wealth Management Limited");
  });

  it.each([
    ["/reliance-arrangements/new", "Reliance arrangements"],
    [`/reliance-arrangements/${kauriId}/edit`, "Kauri Wealth Limited"],
  ])("shows an Adviser on %s the list or the page of the arrangement, and sends no write", async (path, heading) => {
    const { requests } = renderAt(path, { arrangement: kauri() }, adviserMe());

    expect(await screen.findByRole("heading", { level: 1, name: heading })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Save" })).not.toBeInTheDocument();
    expect(writes(requests)).toEqual([]);
  });
});

const endSentence = "An end is not undone. No new verification names this arrangement and no file is made for it. What was recorded before stays as it is.";
const reviewSentence = "An approved record that rests on it, and whose verification records never came, becomes due for review at the next check.";

describe("End the arrangement (adviser-portal-due-diligence-reliance RL4)", () => {
  it("asks for a day and a note, says the sentences of an inward one, and sends the end with the rowVersion", async () => {
    const { requests } = renderAt(`/reliance-arrangements/${kauriId}`, { arrangement: kauri() });

    fireEvent.click(await screen.findByRole("button", { name: "End the arrangement" }));
    const dialog = await screen.findByRole("dialog");
    expect(within(dialog).getByText(endSentence)).toBeInTheDocument();
    expect(within(dialog).getByText(reviewSentence)).toBeInTheDocument();
    expect(within(dialog).getByText("Why the arrangement ended.")).toBeInTheDocument();
    fireEvent.change(within(dialog).getByLabelText("Ended on"), { target: { value: "2027-09-30" } });
    fireEvent.change(within(dialog).getByLabelText("Note"), { target: { value: "Kauri Wealth Limited was removed from the register." } });
    fireEvent.click(within(dialog).getByRole("button", { name: "End the arrangement" }));

    await waitFor(() => expect(writes(requests)).toHaveLength(1));
    const posted = writes(requests)[0];
    expect(new URL(posted.url).pathname).toBe(`/api/reliance-arrangements/${kauriId}/end`);
    expect(await posted.json()).toEqual({ endedOn: "2027-09-30", note: "Kauri Wealth Limited was removed from the register.", rowVersion: "AAAAAAAAB9E=" });
    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
  });

  it("says no sentence of the review for an outward one", async () => {
    renderAt(`/reliance-arrangements/${harbourId}`, { arrangement: harbour() });

    fireEvent.click(await screen.findByRole("button", { name: "End the arrangement" }));
    const dialog = await screen.findByRole("dialog");
    expect(within(dialog).getByText(endSentence)).toBeInTheDocument();
    expect(within(dialog).queryByText(reviewSentence)).not.toBeInTheDocument();
  });

  it("shows a 400 at its field and the sentence of errors.Status", async () => {
    renderAt(`/reliance-arrangements/${kauriId}`, {
      arrangement: kauri(),
      write: () => problem(400, { errors: { EndedOn: ["Enter the day it ended."], Status: ["The arrangement has ended."] } }),
    });

    fireEvent.click(await screen.findByRole("button", { name: "End the arrangement" }));
    const dialog = await screen.findByRole("dialog");
    fireEvent.click(within(dialog).getByRole("button", { name: "End the arrangement" }));

    expect(await within(dialog).findByText("Enter the day it ended.")).toBeInTheDocument();
    expect(within(dialog).getByText("The arrangement has ended.")).toBeInTheDocument();
  });

  it("shows the conflict notice on a 409, reads the arrangement again, and sends nothing again", async () => {
    const { requests } = renderAt(`/reliance-arrangements/${kauriId}`, {
      arrangement: kauri(),
      write: () => problem(409, { title: "Conflict" }),
    });

    fireEvent.click(await screen.findByRole("button", { name: "End the arrangement" }));
    const dialog = await screen.findByRole("dialog");
    fireEvent.change(within(dialog).getByLabelText("Ended on"), { target: { value: "2027-09-30" } });
    fireEvent.change(within(dialog).getByLabelText("Note"), { target: { value: "Removed from the register." } });
    const reads = () => requests.filter((request) => request.method === "GET" && new URL(request.url).pathname === `/api/reliance-arrangements/${kauriId}`).length;
    const before = reads();
    fireEvent.click(within(dialog).getByRole("button", { name: "End the arrangement" }));

    expect(await screen.findByText("This row changed. Reload and try again.")).toBeInTheDocument();
    await waitFor(() => expect(reads()).toBeGreaterThan(before));
    expect(writes(requests)).toHaveLength(1);
  });
});
