import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import {
  admin,
  adviserMe,
  customerId,
  partyId,
  pendingScreening,
  person,
  record,
  renderDueDiligence,
  screeningParty,
  screeningRead,
  world,
} from "@/test/dueDiligence";
import { chooseOption } from "@/test/chooseOption";
import { json, problem, stubBrowser } from "@/test/fees";

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return { ...actual, startLogin: vi.fn() };
});

// adviser-portal-due-diligence-screening "Ask again" (SC9) and "The form of an own search" (SC15).

const tabPath = `/customers/${customerId}/due-diligence`;
const pagePath = `${tabPath}/screening`;
const formPath = `${tabPath}/parties/${partyId}/screenings/new`;
const dd = `/api/users/customers/${customerId}/due-diligence`;

function today() {
  const now = new Date();
  return `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, "0")}-${String(now.getDate()).padStart(2, "0")}`;
}

function posts(requests: Request[]) {
  return requests.filter((request) => request.method === "POST");
}

function gets(requests: Request[], path: string) {
  return requests.filter((request) => request.method === "GET" && new URL(request.url).pathname === path).length;
}

async function partyBlock() {
  return (await screen.findByRole("heading", { name: "Jordan Mere Lee" })).closest("section") as HTMLElement;
}

describe("Ask again and Record your own search on the Screening page (SC9)", () => {
  beforeEach(() => {
    stubBrowser(pagePath);
  });

  it("asks again after a confirmation, with the row version of the record", async () => {
    const confirm = vi.spyOn(window, "confirm").mockReturnValue(true);
    const { requests } = renderDueDiligence(admin(), pagePath, world(), (request) =>
      request.method === "POST" ? json({ id: "5c500000-0000-0000-0000-000000000009" }, 201) : undefined,
    );

    const block = await partyBlock();
    expect(within(block).getByRole("link", { name: "Record your own search" })).toHaveAttribute("href", formPath);
    fireEvent.click(within(block).getByRole("button", { name: "Ask again" }));

    expect(confirm).toHaveBeenCalledWith("A new screening of Jordan Mere Lee, born 1984-03-17, is sent to the provider.");
    await waitFor(() => expect(posts(requests)).toHaveLength(1));
    expect(new URL(posts(requests)[0].url).pathname).toBe(`${dd}/parties/${partyId}/screenings/request`);
    expect(await posts(requests)[0].json()).toEqual({ rowVersion: "AAAAAAAAB9E=" });
  });

  it("sends nothing when the confirmation is refused", async () => {
    vi.spyOn(window, "confirm").mockReturnValue(false);
    const { requests } = renderDueDiligence(admin(), pagePath);

    fireEvent.click(within(await partyBlock()).getByRole("button", { name: "Ask again" }));
    expect(posts(requests)).toHaveLength(0);
  });

  it("has no Ask again while a screening waits or with no provider, and Record your own search with either", async () => {
    const { unmount } = renderDueDiligence(
      admin(),
      pagePath,
      world({ screening: screeningRead({ parties: [screeningParty({ pending: pendingScreening() })] }) }),
    );

    let block = await partyBlock();
    expect(within(block).queryByRole("button", { name: "Ask again" })).not.toBeInTheDocument();
    expect(within(block).getByRole("link", { name: "Record your own search" })).toBeInTheDocument();
    unmount();

    renderDueDiligence(admin(), pagePath, world({ screening: screeningRead({ provider: null }) }));
    block = await partyBlock();
    expect(within(block).queryByRole("button", { name: "Ask again" })).not.toBeInTheDocument();
    expect(within(block).getByRole("link", { name: "Record your own search" })).toBeInTheDocument();
  });

  it("has neither action for a party with no date of birth, and the sentence", async () => {
    renderDueDiligence(
      admin(),
      pagePath,
      world({ record: record({ parties: [{ id: partyId, kind: "Person", role: "Customer", person: { ...person, dateOfBirth: null }, unverified: [] }] }) }),
    );

    const block = await partyBlock();
    expect(within(block).queryByRole("button", { name: "Ask again" })).not.toBeInTheDocument();
    expect(within(block).queryByRole("link", { name: "Record your own search" })).not.toBeInTheDocument();
    expect(within(block).getByText("Add the name and the date of birth to the record first.")).toBeInTheDocument();
  });

  it("shows the server's sentence of errors.Screening", async () => {
    vi.spyOn(window, "confirm").mockReturnValue(true);
    renderDueDiligence(admin(), pagePath, world(), (request) =>
      request.method === "POST"
        ? problem(400, { title: "Bad Request", errors: { Screening: ["A screening of this party is already waiting for its answer."] } })
        : undefined,
    );

    fireEvent.click(within(await partyBlock()).getByRole("button", { name: "Ask again" }));
    expect(await screen.findByText("A screening of this party is already waiting for its answer.")).toBeInTheDocument();
  });

  it("shows the conflict notice on a stale row version and reads the record and the screening again", async () => {
    vi.spyOn(window, "confirm").mockReturnValue(true);
    const { requests } = renderDueDiligence(admin(), pagePath, world(), (request) =>
      request.method === "POST" ? problem(409, { title: "Conflict", code: "stale_row_version" }) : undefined,
    );

    fireEvent.click(within(await partyBlock()).getByRole("button", { name: "Ask again" }));
    const before = { record: gets(requests, dd), screening: gets(requests, `${dd}/screening`) };
    expect(await screen.findByText("This row changed. Reload and try again.")).toBeInTheDocument();
    await waitFor(() => expect(gets(requests, dd)).toBeGreaterThan(before.record));
    await waitFor(() => expect(gets(requests, `${dd}/screening`)).toBeGreaterThan(before.screening));
    expect(posts(requests)).toHaveLength(1);
  });
});

describe("the form of an own search (SC15)", () => {
  beforeEach(() => {
    stubBrowser(formPath);
  });

  it("shows the header and the tab Due diligence, and the fields, with today's date", async () => {
    renderDueDiligence(admin(), formPath);

    expect(await screen.findByRole("heading", { name: "Record an own search" })).toBeInTheDocument();
    const nav = screen.getByRole("navigation", { name: "Customer pages" });
    expect(within(nav).getByRole("link", { name: "Due diligence" })).toHaveAttribute("aria-current", "page");
    expect(screen.getByLabelText("What you searched")).toBeInTheDocument();
    expect(screen.getByText("The sources and the terms.")).toBeInTheDocument();
    expect(screen.getByLabelText("Searched on")).toHaveValue(today());
    expect(screen.getByRole("link", { name: "Cancel" })).toHaveAttribute("href", pagePath);
  });

  it("states what is kept, and saves a search that found nothing with the row version of the record", async () => {
    const { requests, router } = renderDueDiligence(admin(), formPath, world(), (request) =>
      request.method === "POST" ? json({ id: "5c500000-0000-0000-0000-000000000009" }, 201) : undefined,
    );

    fireEvent.change(await screen.findByLabelText("What you searched"), { target: { value: " A web search of the full name. " } });
    fireEvent.change(screen.getByLabelText("Searched on"), { target: { value: "2026-12-17" } });
    expect(
      screen.getByText("You are stating that you searched for Jordan Mere Lee, born 1984-03-17, on 2026-12-17, and found nothing."),
    ).toBeInTheDocument();
    expect(
      screen.getByText("The platform records your statement. It does not check that a search was made. Each entry becomes a hit to decide."),
    ).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    await waitFor(() => expect(posts(requests)).toHaveLength(1));
    expect(new URL(posts(requests)[0].url).pathname).toBe(`${dd}/parties/${partyId}/screenings`);
    expect(await posts(requests)[0].json()).toEqual({
      searched: "A web search of the full name.",
      searchedOn: "2026-12-17",
      hits: [],
      rowVersion: "AAAAAAAAB9E=",
    });
    await waitFor(() => expect(router.state.location.pathname).toBe(pagePath));
  });

  it("adds, fills and removes entries, and sends them", async () => {
    const { requests } = renderDueDiligence(admin(), formPath, world(), (request) =>
      request.method === "POST" ? json({ id: "5c500000-0000-0000-0000-000000000009" }, 201) : undefined,
    );

    fireEvent.change(await screen.findByLabelText("What you searched"), { target: { value: "Two lists." } });
    fireEvent.change(screen.getByLabelText("Searched on"), { target: { value: "2026-12-17" } });
    fireEvent.click(screen.getByRole("button", { name: "Add an entry" }));
    fireEvent.click(screen.getByRole("button", { name: "Add an entry" }));
    fireEvent.click(screen.getByRole("button", { name: "Add an entry" }));
    expect(screen.getByText(/and found 3 entries\.$/)).toBeInTheDocument();

    const first = screen.getByRole("group", { name: "Entry 1" });
    fireEvent.click(within(first).getByLabelText("Sanctions"));
    fireEvent.change(within(first).getByLabelText("Name"), { target: { value: "Jordan Lee" } });
    expect(within(first).getByText("As the list or the source gives it.")).toBeInTheDocument();
    fireEvent.change(within(first).getByLabelText("List or source"), { target: { value: "Sample sanctions list" } });
    fireEvent.change(within(first).getByLabelText("What it says"), { target: { value: "Sample entry." } });
    fireEvent.change(within(first).getByLabelText("Date of birth"), { target: { value: "1961-05-02" } });
    await chooseOption("Country", "Australia", within(first));

    fireEvent.click(within(screen.getByRole("group", { name: "Entry 2" })).getByRole("button", { name: "Remove" }));
    expect(screen.getByText(/and found 2 entries\.$/)).toBeInTheDocument();

    const second = screen.getByRole("group", { name: "Entry 2" });
    fireEvent.click(within(second).getByLabelText("Politically exposed person"));
    fireEvent.change(within(second).getByLabelText("Name"), { target: { value: "J. Lee" } });
    fireEvent.change(within(second).getByLabelText("List or source"), { target: { value: "A news article" } });
    fireEvent.change(within(second).getByLabelText("What it says"), { target: { value: "A former mayor." } });

    fireEvent.click(screen.getByRole("button", { name: "Save" }));
    await waitFor(() => expect(posts(requests)).toHaveLength(1));
    expect((await posts(requests)[0].json()).hits).toEqual([
      { kind: "Sanctions", name: "Jordan Lee", listName: "Sample sanctions list", detail: "Sample entry.", dateOfBirth: "1961-05-02", country: "AU" },
      { kind: "PoliticallyExposedPerson", name: "J. Lee", listName: "A news article", detail: "A former mayor.", dateOfBirth: null, country: null },
    ]);
  });

  it("says found 1 entry, and offers no more than 20", async () => {
    renderDueDiligence(admin(), formPath);

    const add = await screen.findByRole("button", { name: "Add an entry" });
    fireEvent.click(add);
    expect(screen.getByText(/and found 1 entry\.$/)).toBeInTheDocument();
    for (let i = 1; i < 20; i++) {
      fireEvent.click(screen.getByRole("button", { name: "Add an entry" }));
    }
    expect(screen.getAllByRole("group", { name: /^Entry \d+$/ })).toHaveLength(20);
    expect(screen.queryByRole("button", { name: "Add an entry" })).not.toBeInTheDocument();
    // Twenty entries, each with a select, take jsdom longer than the default five seconds to draw.
  }, 30000);

  it("shows a 400 at its field", async () => {
    renderDueDiligence(admin(), formPath, world(), (request) =>
      request.method === "POST"
        ? problem(400, {
            title: "Bad Request",
            errors: {
              Searched: ["Say what was searched."],
              SearchedOn: ["The day is not a day of the calendar."],
              Hits: ["An entry needs a name, a list and what it says."],
              Party: ["The party has no name and date of birth to screen."],
            },
          })
        : undefined,
    );

    fireEvent.click(await screen.findByRole("button", { name: "Save" }));

    expect(await screen.findByText("Say what was searched.")).toBeInTheDocument();
    expect(screen.getByText("The day is not a day of the calendar.")).toBeInTheDocument();
    expect(screen.getByText("An entry needs a name, a list and what it says.")).toBeInTheDocument();
    expect(screen.getByText("The party has no name and date of birth to screen.")).toBeInTheDocument();
  });

  it("reads the record again on a 409, keeps what was typed and sends nothing by itself", async () => {
    const { requests } = renderDueDiligence(admin(), formPath, world(), (request) =>
      request.method === "POST" ? problem(409, { title: "Conflict", code: "stale_row_version" }) : undefined,
    );

    fireEvent.change(await screen.findByLabelText("What you searched"), { target: { value: "A web search." } });
    fireEvent.click(screen.getByRole("button", { name: "Add an entry" }));
    fireEvent.change(within(screen.getByRole("group", { name: "Entry 1" })).getByLabelText("Name"), { target: { value: "J. Lee" } });
    const before = gets(requests, dd);
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    expect(await screen.findByText("The record changed. Check the name and the date of birth below, then save again.")).toBeInTheDocument();
    await waitFor(() => expect(gets(requests, dd)).toBeGreaterThan(before));
    expect(screen.getByLabelText("What you searched")).toHaveValue("A web search.");
    expect(within(screen.getByRole("group", { name: "Entry 1" })).getByLabelText("Name")).toHaveValue("J. Lee");
    expect(posts(requests)).toHaveLength(1);
  });

  it("shows Not found under the header for a party the record does not have", async () => {
    stubBrowser(`${tabPath}/parties/00000000-0000-0000-0000-000000000000/screenings/new`);
    renderDueDiligence(admin(), `${tabPath}/parties/00000000-0000-0000-0000-000000000000/screenings/new`);

    expect(await screen.findByText("Not found")).toBeInTheDocument();
    expect(screen.getByRole("heading", { level: 1, name: "Jordan Lee" })).toBeInTheDocument();
  });

  it("shows an Adviser the tab Due diligence, and sends no screening call", async () => {
    const { requests, router } = renderDueDiligence(adviserMe(), formPath);

    expect(await screen.findByRole("heading", { name: "Particulars" })).toBeInTheDocument();
    expect(router.state.location.pathname).toBe(tabPath);
    expect(requests.filter((request) => new URL(request.url).pathname.includes("/screening"))).toHaveLength(0);
  });
});
