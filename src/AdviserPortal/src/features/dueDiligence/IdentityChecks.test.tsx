import { cleanup, fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import {
  admin,
  cancelledCheck,
  checksEvidence,
  customerId,
  emptyCheckId,
  formerPartyId,
  identityCheck,
  identityCheckProvider as identityCheckProviderFixture,
  partyId,
  pendingCheck,
  pendingCheckId,
  person,
  record,
  submitted,
  renderDueDiligence,
  robinId,
  staleCheckId,
  trustEvidence,
  trustRecord,
  world,
  type World,
} from "@/test/dueDiligence";
import { problem, requestsTo, stubBrowser } from "@/test/fees";

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return { ...actual, startLogin: vi.fn() };
});

const tabPath = `/customers/${customerId}/due-diligence`;
const dd = `/users/customers/${customerId}/due-diligence`;

function section(title: string) {
  return screen.getByRole("heading", { name: title }).closest("section") as HTMLElement;
}

async function checksSection(path = tabPath, w: World = world({ evidence: checksEvidence([identityCheck()]) })) {
  renderDueDiligence(admin(), path, w);
  await screen.findByRole("heading", { name: "Identity checks" });
  return section("Identity checks");
}

function rowsOf(table: HTMLElement) {
  return within(table)
    .getAllByRole("row")
    .slice(1)
    .map((row) => row.textContent);
}

describe("the identity checks of a person (adviser-portal-due-diligence-identity-checks IC1)", () => {
  beforeEach(() => stubBrowser(tabPath));

  it("draws a table of the checks of the Customer party after Verifications, oldest first, with its four columns", async () => {
    const checks = await checksSection(
      tabPath,
      world({ evidence: checksEvidence([cancelledCheck(), identityCheck(), pendingCheck()]) }),
    );

    const headings = screen.getAllByRole("heading", { level: 2 }).map((heading) => heading.textContent);
    expect(headings.indexOf("Identity checks")).toBe(headings.indexOf("Verifications") + 1);

    const table = within(checks).getByRole("table");
    expect(within(table).getAllByRole("columnheader").map((cell) => cell.textContent)).toEqual([
      "Asked",
      "Checked",
      "Sent to",
      "Status",
      "Actions",
    ]);
    const cells = (row: number) =>
      within(within(table).getAllByRole("row")[row]).getAllByRole("cell").map((cell) => cell.textContent);
    // The cancelled check was asked first, then the answered one, then the one that waits.
    expect(cells(1).slice(0, 4)).toEqual([
      "2026-12-15 14:00Taylor Admin",
      "Jordan Mere Lee, born 1984-03-17no document",
      "simulator, which holds it in New Zealand",
      "Cancelled by Taylor Admin on 2026-12-15 16:00",
    ]);
    expect(rowsOf(table).some((text) => text?.startsWith("2026-12-16 15:10Alex AdviserJordan Mere Lee, born 1984-03-17Passport, New Zealand"))).toBe(true);
    expect(within(table).getByText("Answered 2026-12-16 15:10, reference 5f0c-IC7")).toBeInTheDocument();
    expect(within(table).getByText("Waiting for an answer")).toBeInTheDocument();
  });

  it("names a removed document by its type", async () => {
    const checks = await checksSection(
      tabPath,
      world({
        evidence: checksEvidence([identityCheck({ document: { id: "d0c00000-0000-0000-0000-0000000000ff", type: "DriverLicence", issuingCountry: "NZ", removed: true } })]),
      }),
    );
    expect(within(checks).getByText("Driver licence (removed)")).toBeInTheDocument();
  });

  it("says that a result is not a verification, and has a line for a person with no check", async () => {
    const checks = await checksSection(tabPath, world({ evidence: checksEvidence([]) }));
    expect(
      within(checks).getByText(
        "A result says whether a source holds what it was sent. It is not a verification: a person of your firm reads the results and records what they verified.",
      ),
    ).toBeInTheDocument();
    expect(within(checks).getByText("No identity check.")).toBeInTheDocument();
  });

  it("is drawn on the page of a related person, and not for an entity", async () => {
    const trust = world({ record: trustRecord(), evidence: trustEvidence() });
    renderDueDiligence(admin(), tabPath, trust);
    await screen.findByRole("heading", { name: "Related parties" });
    expect(screen.queryByRole("heading", { name: "Identity checks" })).not.toBeInTheDocument();
  });

  it("is drawn on the page of a related person", async () => {
    const evidence = trustEvidence();
    evidence.parties[1] = { ...evidence.parties[1], identityChecks: [identityCheck({ checked: { firstName: "Robin", middleNames: null, familyName: "Harper", dateOfBirth: "1971-09-04" }, document: null })] };
    const checks = await checksSection(`${tabPath}/parties/${robinId}`, world({ record: trustRecord(), evidence }));
    expect(within(checks).getByText("Robin Harper, born 1971-09-04")).toBeInTheDocument();
  });
});

describe("what each source said (adviser-portal-due-diligence-identity-checks IC2)", () => {
  beforeEach(() => stubBrowser(tabPath));

  it("lists one line for each result with the three words, and the detail", async () => {
    const checks = await checksSection();
    expect(within(checks).getByText("Sample credit file: name Matched, date of birth Matched, document Not checked")).toBeInTheDocument();
    expect(within(checks).getByText("Sample passport register: name Matched, date of birth Not matched, document Matched")).toBeInTheDocument();
    expect(within(checks).getByText("Sample data: a date of another year.")).toBeInTheDocument();
  });

  it("gives the words of a result no colour, no icon and no badge", async () => {
    const checks = await checksSection();
    const line = within(checks).getByText("Sample passport register: name Matched, date of birth Not matched, document Matched");
    const results = line.parentElement as HTMLElement;
    expect(results.querySelector("[data-tone]")).toBeNull();
    expect(results.querySelector("svg")).toBeNull();
    expect(line.className).not.toMatch(/status|destructive|attention|text-red|text-green/);
  });

  it("says that no source had anything to say for an answered check with no result", async () => {
    const checks = await checksSection(tabPath, world({ evidence: checksEvidence([identityCheck({ id: emptyCheckId, results: [], inEvidence: false })]) }));
    expect(within(checks).getByText("No source had anything to say.")).toBeInTheDocument();
  });
});

describe("the lines under a check (adviser-portal-due-diligence-identity-checks IC3)", () => {
  beforeEach(() => stubBrowser(tabPath));

  it("shows the failure of a check that waits, with its attempts", async () => {
    const checks = await checksSection(tabPath, world({ evidence: checksEvidence([pendingCheck()]) }));
    expect(
      within(checks).getByText(
        "Tried 3 times, last on 2026-12-17 14:20: the provider could not be reached. The platform tries again by itself.",
      ),
    ).toBeInTheDocument();
  });

  it("says that a cancelled check that was tried may be held by the provider", async () => {
    const checks = await checksSection(tabPath, world({ evidence: checksEvidence([cancelledCheck()]) }));
    expect(within(checks).getByText("It was tried 2 times before it was cancelled. The provider may hold the details.")).toBeInTheDocument();
  });

  it("says that a check of changed particulars cannot be rested on, that a verification rests on one, and the consent", async () => {
    const checks = await checksSection(
      tabPath,
      world({ evidence: checksEvidence([identityCheck(), identityCheck({ id: staleCheckId, matchesParticulars: false, inEvidence: false })]) }),
    );
    expect(
      within(checks).getByText("For a name or a date of birth that was changed since. A verification cannot rest on it."),
    ).toBeInTheDocument();
    expect(within(checks).getAllByText("A verification rests on this check.")).toHaveLength(1);
    expect(within(checks).getAllByText("Consent: Signed application form, section 4., given on 2026-12-16.")).toHaveLength(2);
  });
});

describe("Ask for a check (adviser-portal-due-diligence-identity-checks IC4)", () => {
  beforeEach(() => stubBrowser(tabPath));

  it("opens the form for the Customer party with a provider, a name and a date of birth, and fewer than 20 checks", async () => {
    const checks = await checksSection();
    expect(within(checks).getByRole("link", { name: "Ask for a check" })).toHaveAttribute("href", `${tabPath}/identity-checks/new`);
  });

  it("opens the form for a related person with its party in the address", async () => {
    const evidence = trustEvidence();
    evidence.identityCheckProvider = identityCheckProviderFixture;
    const checks = await checksSection(`${tabPath}/parties/${robinId}`, world({ record: trustRecord(), evidence }));
    expect(within(checks).getByRole("link", { name: "Ask for a check" })).toHaveAttribute(
      "href",
      `${tabPath}/identity-checks/new?party=${robinId}`,
    );
  });

  it("shows the sentence of the first case that applies in the place of the button", async () => {
    const noProvider = await checksSection(tabPath, world({ evidence: checksEvidence([], {}, null) }));
    expect(
      within(noProvider).getByText(
        "Your firm has no identity check provider. Record a check you made elsewhere as a verification by electronic check, with its source.",
      ),
    ).toBeInTheDocument();
    expect(within(noProvider).queryByRole("link", { name: "Ask for a check" })).not.toBeInTheDocument();
  });

  it("asks for the name and the date of birth first", async () => {
    const noBirth = record({ parties: [{ id: partyId, kind: "Person", role: "Customer", person: { ...person, dateOfBirth: null }, unverified: [] }] });
    const checks = await checksSection(tabPath, world({ record: noBirth, evidence: checksEvidence([]) }));
    expect(within(checks).getByText("Add the name and the date of birth to the record first.")).toBeInTheDocument();
    expect(within(checks).queryByRole("link", { name: "Ask for a check" })).not.toBeInTheDocument();
  });

  it("says that a party holds at most 20 checks, not counting the cancelled ones", async () => {
    const twenty = Array.from({ length: 20 }, (_, index) => identityCheck({ id: `c41a0000-0000-0000-0000-0000000001${String(index).padStart(2, "0")}`, inEvidence: false }));
    const full = await checksSection(tabPath, world({ evidence: checksEvidence(twenty) }));
    expect(within(full).getByText("A party holds at most 20 identity checks.")).toBeInTheDocument();
    cleanup();

    const withCancelled = [...twenty.slice(1), cancelledCheck()];
    const open = await checksSection(tabPath, world({ evidence: checksEvidence(withCancelled) }));
    expect(within(open).getByRole("link", { name: "Ask for a check" })).toBeInTheDocument();
  });

  it("is shown while the record is submitted", async () => {
    const checks = await checksSection(tabPath, world({ record: submitted(), evidence: checksEvidence([]) }));
    expect(within(checks).getByRole("link", { name: "Ask for a check" })).toBeInTheDocument();
  });

  it("is not shown for a former party, whose checks are listed", async () => {
    const evidence = trustEvidence({}, [
      { id: formerPartyId, kind: "Person", role: "Related", former: true, name: "Sam Harper", unverified: [], documents: [], verifications: [], identityChecks: [identityCheck({ inEvidence: false })] },
    ]);
    evidence.identityCheckProvider = identityCheckProviderFixture;
    const checks = await checksSection(`${tabPath}/parties/${formerPartyId}`, world({ record: trustRecord(), evidence }));
    expect(within(checks).getByText("Answered 2026-12-16 15:10, reference 5f0c-IC7")).toBeInTheDocument();
    expect(within(checks).queryByRole("link", { name: "Ask for a check" })).not.toBeInTheDocument();
  });
});

describe("Cancel (adviser-portal-due-diligence-identity-checks IC5)", () => {
  beforeEach(() => stubBrowser(tabPath));

  it("is shown for a check that waits, asks for confirmation, sends {} and reads the evidence again", async () => {
    const confirm = vi.spyOn(window, "confirm").mockReturnValue(true);
    const { requests } = renderDueDiligence(admin(), tabPath, world({ evidence: checksEvidence([identityCheck(), pendingCheck()]) }), (request) =>
      request.method === "POST" ? new Response(null, { status: 204 }) : undefined,
    );
    await screen.findByRole("heading", { name: "Identity checks" });
    const checks = section("Identity checks");
    expect(within(checks).getAllByRole("button", { name: "Cancel" })).toHaveLength(1);

    fireEvent.click(within(checks).getByRole("button", { name: "Cancel" }));

    expect(confirm).toHaveBeenCalledWith("The check is sent no more. If it was already tried, the provider may hold the details.");
    await waitFor(() => expect(requestsTo(requests, "POST", `${dd}/identity-checks/${pendingCheckId}/cancel`)).toHaveLength(1));
    expect(await requestsTo(requests, "POST", `${dd}/identity-checks/${pendingCheckId}/cancel`)[0].json()).toEqual({});
    await waitFor(() => expect(requestsTo(requests, "GET", `${dd}/evidence`).length).toBeGreaterThan(1));
  });

  it("sends nothing when the confirmation is refused", async () => {
    vi.spyOn(window, "confirm").mockReturnValue(false);
    const { requests } = renderDueDiligence(admin(), tabPath, world({ evidence: checksEvidence([pendingCheck()]) }));
    fireEvent.click(await screen.findByRole("button", { name: "Cancel" }));
    expect(requests.filter((request) => request.method === "POST")).toHaveLength(0);
  });

  it("shows the server's sentence when the check was answered in between, and reads the evidence again", async () => {
    vi.spyOn(window, "confirm").mockReturnValue(true);
    const { requests } = renderDueDiligence(admin(), tabPath, world({ evidence: checksEvidence([pendingCheck()]) }), (request) =>
      request.method === "POST" ? problem(400, { title: "Bad Request", errors: { Status: ["The check is no longer waiting."] } }) : undefined,
    );
    fireEvent.click(await screen.findByRole("button", { name: "Cancel" }));
    expect(await screen.findByText("The check is no longer waiting.")).toBeInTheDocument();
    await waitFor(() => expect(requestsTo(requests, "GET", `${dd}/evidence`).length).toBeGreaterThan(1));
  });
});
