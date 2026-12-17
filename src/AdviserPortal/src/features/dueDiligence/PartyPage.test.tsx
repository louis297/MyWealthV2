import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { bodyFromRead } from "@/features/dueDiligence/recordWrite";
import {
  admin,
  adviserMe,
  approved,
  customerId,
  formerPartyId,
  jamieId,
  passport,
  renderDueDiligence,
  robinId,
  robinPassportId,
  trusteeCompanyId,
  trustEvidence,
  trustPartyId,
  trustRecord,
  verification,
  world,
  type World,
} from "@/test/dueDiligence";
import { requestsTo, stubBrowser } from "@/test/fees";

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return { ...actual, startLogin: vi.fn() };
});

const tabPath = `/customers/${customerId}/due-diligence`;
const pagePath = (id: string) => `${tabPath}/parties/${id}`;
const dd = `/users/customers/${customerId}/due-diligence`;

const trustWorld = (overrides: Partial<World> = {}) => world({ record: trustRecord(), evidence: trustEvidence(), ...overrides });

function renderPage(path: string, w: World = trustWorld(), me = admin()) {
  return renderDueDiligence(me, path, w, (request) =>
    request.method === "PUT" && new URL(request.url).pathname === `/api${dd}` ? new Response(null, { status: 204 }) : undefined,
  );
}

function section(title: string) {
  return screen.getByRole("heading", { name: title }).closest("section") as HTMLElement;
}

describe("the page of a party (adviser-portal-due-diligence-entities EN12)", () => {
  beforeEach(() => {
    stubBrowser(pagePath(robinId));
    vi.spyOn(window, "confirm").mockReturnValue(true);
  });

  it("shows the party under the header with what it is, its particulars, what it lacks and its evidence", async () => {
    renderPage(pagePath(robinId));

    expect(await screen.findByRole("heading", { name: "Robin Harper" })).toBeInTheDocument();
    expect(screen.getByRole("heading", { level: 1, name: "Jordan Lee" })).toBeInTheDocument();
    const nav = screen.getByRole("navigation", { name: "Customer pages" });
    expect(within(nav).getByRole("link", { name: "Due diligence" })).toHaveAttribute("aria-current", "page");
    expect(screen.getByText("Person · Under due diligence")).toBeInTheDocument();

    const what = section("What it is to the customer");
    for (const line of ["Trustee", "Settlor", "Beneficial owner, by effective control", "Acts on behalf of the customer", "Holds the customer's login"]) {
      expect(within(what).getByText(line)).toBeInTheDocument();
    }
    expect(within(what).getByText("On what authority").parentElement).toHaveTextContent(
      "Trustee under the deed. Gives instructions for the trust with one other trustee.Not verified",
    );

    const particulars = section("Particulars");
    expect(within(particulars).queryByText("Kind of holder")).not.toBeInTheDocument();
    expect(within(particulars).getByText("Legal name").parentElement).toHaveTextContent("Robin HarperNot verified");
    expect(within(particulars).getByText("Date of birth").parentElement).toHaveTextContent("1971-09-04Not verified");

    expect(within(section("Still to do")).getAllByRole("listitem").map((item) => item.textContent)).toEqual([
      "Name is not verified.",
      "Date of birth is not verified.",
      "Authority to act is not verified.",
    ]);

    const identity = section("Identity documents");
    expect(within(identity).getByRole("link", { name: "Record an identity document" })).toHaveAttribute(
      "href",
      `${tabPath}/documents/new?group=identity&party=${robinId}`,
    );
    expect(within(identity).getByRole("link", { name: "Passport" })).toHaveAttribute("href", `${tabPath}/documents/${robinPassportId}`);
    expect(within(section("Verifications")).getByRole("link", { name: "Record a verification" })).toHaveAttribute(
      "href",
      `${tabPath}/verifications/new?party=${robinId}`,
    );
    expect(within(section("Robin Harper")).getByRole("link", { name: "Edit" })).toHaveAttribute("href", `${pagePath(robinId)}/edit`);
    expect(screen.getByRole("button", { name: "Take out of the record" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Screening" })).toHaveAttribute("href", `${tabPath}/screening`);
  });

  it("shows an entity that is named only, with nothing missing", async () => {
    renderPage(pagePath(trusteeCompanyId));

    expect(await screen.findByRole("heading", { name: "Example Trustees (2015) Limited" })).toBeInTheDocument();
    expect(screen.getByText("Entity · Named only")).toBeInTheDocument();
    expect(within(section("Particulars")).getByText("Registered office or address").parentElement).toHaveTextContent("Not provided");
    expect(within(section("Still to do")).getByText("Nothing is missing for this party.")).toBeInTheDocument();
    expect(within(section("What it is to the customer")).getByText("Note").parentElement).toHaveTextContent(
      "Independent trustee, a company of the trust's lawyers. Acts on the direction of the other two.",
    );
    expect(screen.queryByRole("link", { name: "Screening" })).not.toBeInTheDocument();
  });

  it("gives no link to the Screening page to a caller who may not open it", async () => {
    renderPage(pagePath(robinId), trustWorld(), adviserMe());

    await screen.findByRole("heading", { name: "Robin Harper" });
    expect(screen.queryByRole("link", { name: "Screening" })).not.toBeInTheDocument();
  });

  it("opens the tab for the Customer party, and says Not found for a party the record does not have", async () => {
    const { router, unmount } = renderPage(pagePath(trustPartyId));
    await waitFor(() => expect(router.state.location.pathname).toBe(tabPath));
    unmount();

    renderPage(pagePath("99999999-0000-4000-8000-000000000000"));
    expect(await screen.findByText("Not found")).toBeInTheDocument();
  });

  it("has no action and no button of evidence while the submission is not in preparation", async () => {
    renderPage(pagePath(robinId), trustWorld({ record: { ...trustRecord(), submission: approved().submission, status: "Approved" } }));

    await screen.findByRole("heading", { name: "Robin Harper" });
    expect(within(section("Robin Harper")).queryByRole("link", { name: "Edit" })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Take out of the record" })).not.toBeInTheDocument();
  });
});

describe("Take out of the record (adviser-portal-due-diligence-entities EN8)", () => {
  beforeEach(() => {
    stubBrowser(pagePath(jamieId));
  });

  it("asks for confirmation and sends the whole document without the entry, then returns to the tab", async () => {
    const confirm = vi.spyOn(window, "confirm").mockReturnValue(true);
    const { requests, router } = renderPage(pagePath(jamieId));

    fireEvent.click(await screen.findByRole("button", { name: "Take out of the record" }));

    expect(confirm).toHaveBeenCalledWith(
      "Jamie Harper leaves this record. Its documents, verifications, screenings and identity checks stay, under Former parties. A party with none of them is removed.",
    );
    await waitFor(() => expect(requestsTo(requests, "PUT", dd)).toHaveLength(1));
    const body = JSON.parse(await requestsTo(requests, "PUT", dd)[0].clone().text());
    const read = bodyFromRead(trustRecord());
    expect(body).toEqual({ ...read, parties: read.parties.filter((party) => party.id !== jamieId) });
    await waitFor(() => expect(router.state.location.pathname).toBe(tabPath));
  });

  it("sends nothing when the confirmation is cancelled", async () => {
    vi.spyOn(window, "confirm").mockReturnValue(false);
    const { requests } = renderPage(pagePath(jamieId));

    fireEvent.click(await screen.findByRole("button", { name: "Take out of the record" }));
    expect(requestsTo(requests, "PUT", dd)).toHaveLength(0);
  });
});

describe("the page of a former party (adviser-portal-due-diligence-entities EN16)", () => {
  beforeEach(() => {
    stubBrowser(pagePath(formerPartyId));
  });

  it("shows the name of the evidence read, its documents and verifications, no particulars and no action", async () => {
    renderPage(
      pagePath(formerPartyId),
      trustWorld({
        evidence: trustEvidence({}, [
          { id: formerPartyId, kind: "Person", role: "Related", former: true, name: "Sam Harper", unverified: [], documents: [passport()], verifications: [verification()] },
        ]),
      }),
    );

    expect(await screen.findByRole("heading", { name: "Sam Harper" })).toBeInTheDocument();
    expect(screen.getByText("Person · Former party")).toBeInTheDocument();
    expect(within(section("Identity documents")).getByRole("link", { name: "Passport" })).toBeInTheDocument();
    expect(within(section("Verifications")).getAllByRole("row")).toHaveLength(2);
    expect(screen.queryByRole("heading", { name: "Particulars" })).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Record a verification" })).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Record an identity document" })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Withdraw" })).not.toBeInTheDocument();
    expect(within(section("Sam Harper")).queryByRole("link", { name: "Edit" })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Take out of the record" })).not.toBeInTheDocument();
  });

  it("calls a former party with no name Former party", async () => {
    renderPage(
      pagePath(formerPartyId),
      trustWorld({
        evidence: trustEvidence({}, [{ id: formerPartyId, kind: "Entity", role: "Related", former: true, unverified: [], documents: [], verifications: [] }]),
      }),
    );

    expect(await screen.findByRole("heading", { name: "Former party" })).toBeInTheDocument();
    expect(screen.getByText("Entity · Former party")).toBeInTheDocument();
  });
});
