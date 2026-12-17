import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import {
  admin,
  adviserMe,
  customerId,
  hit,
  hitId,
  pendingScreening,
  renderDueDiligence,
  sanctionsHitId,
  screeningItem,
  screeningParty,
  screeningRead,
  sent,
  submitted,
  taylor,
  morgan,
  world,
} from "@/test/dueDiligence";
import { feeUser, stubBrowser } from "@/test/fees";

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return { ...actual, startLogin: vi.fn() };
});

// adviser-portal-due-diligence-screening "The Screening page" (SC5 to SC8, SC10, SC14), with the screening read of
// due-diligence-screening §8.1.

const tabPath = `/customers/${customerId}/due-diligence`;
const pagePath = `${tabPath}/screening`;
const dd = `/users/customers/${customerId}/due-diligence`;

const officer = () => feeUser({ id: "44444444-4444-4444-4444-444444444444", name: "Morgan Reid", role: "complianceOfficer" });

function section(title: string) {
  return screen.getByRole("heading", { name: title }).closest("section") as HTMLElement;
}

/** The card of the hit whose list entry is `name`. */
function hitCard(name: string) {
  return screen.getByText(`List entry: ${name}`).closest("[data-hit]") as HTMLElement;
}

describe("the Screening page (adviser-portal-due-diligence-screening)", () => {
  beforeEach(() => {
    stubBrowser(pagePath);
  });

  describe("route and reads (SC5, SC6)", () => {
    it("shows the header of the Customer and the tabs with Due diligence current, and reads the record and the screening", async () => {
      const { requests } = renderDueDiligence(admin(), pagePath);

      expect(await screen.findByRole("heading", { name: "Provider" })).toBeInTheDocument();
      expect(screen.getByRole("heading", { level: 1, name: "Jordan Lee" })).toBeInTheDocument();
      const nav = screen.getByRole("navigation", { name: "Customer pages" });
      expect(within(nav).getByRole("link", { name: "Due diligence" })).toHaveAttribute("aria-current", "page");
      expect(sent(requests)).toContain(`GET ${dd}`);
      expect(sent(requests)).toContain(`GET ${dd}/screening`);
      expect(sent(requests)).not.toContain(`GET ${dd}/screenings`);
    });

    it("opens for a ComplianceOfficer", async () => {
      renderDueDiligence(officer(), pagePath);

      expect(await screen.findByRole("heading", { name: "Provider" })).toBeInTheDocument();
    });

    it.each([
      ["an Adviser", adviserMe()],
      ["a TenantAdmin of a Tenant that reserves compliance", admin({ compliancePermissions: false })],
    ])("shows %s the tab Due diligence, and sends no screening call", async (_who, me) => {
      const { requests, router } = renderDueDiligence(me, pagePath);

      expect(await screen.findByRole("heading", { name: "Particulars" })).toBeInTheDocument();
      expect(router.state.location.pathname).toBe(tabPath);
      expect(requests.filter((request) => new URL(request.url).pathname.includes("/screening"))).toHaveLength(0);
    });

    it.each([
      ["a TenantAdmin", admin()],
      ["an Adviser", adviserMe()],
    ])("is not read by the tab Due diligence, for %s", async (_who, me) => {
      stubBrowser(tabPath);
      const { requests } = renderDueDiligence(me, tabPath, world({ record: submitted() }));

      await screen.findByRole("heading", { name: "Particulars" });
      expect(requests.filter((request) => new URL(request.url).pathname.includes("/screening"))).toHaveLength(0);
    });
  });

  describe("the provider (SC7)", () => {
    it("shows the provider with its country, what an approval waits for, the repeat and what is sent", async () => {
      renderDueDiligence(admin(), pagePath);

      const provider = (await screen.findByRole("heading", { name: "Provider" })).closest("section") as HTMLElement;
      expect(within(provider).getByText("Provider: simulator. It holds what it is sent in New Zealand.")).toBeInTheDocument();
      expect(within(provider).getByText("An approval waits for a screening answer.")).toBeInTheDocument();
      expect(within(provider).getByText("An approved record is screened again every 30 days.")).toBeInTheDocument();
      expect(within(provider).getByText("What is sent: the name and the date of birth of each party. Nothing else.")).toBeInTheDocument();
      expect(within(provider).getByText("A SystemAdmin writes these settings for your firm.")).toBeInTheDocument();
    });

    it("says that the firm has no provider, that an approval may come first and that nothing is repeated", async () => {
      renderDueDiligence(admin(), pagePath, world({ screening: screeningRead({ provider: null, approvalWaits: false, repeatDays: null }) }));

      const provider = (await screen.findByRole("heading", { name: "Provider" })).closest("section") as HTMLElement;
      expect(within(provider).getByText("Your firm has no screening provider. Record your own search for each party.")).toBeInTheDocument();
      expect(within(provider).getByText("An approval may come before the screening answer.")).toBeInTheDocument();
      expect(within(provider).getByText("An approved record is not screened again by itself.")).toBeInTheDocument();
    });
  });

  describe("a party (SC8)", () => {
    it("is a block with its legal name, Screened, and the provider screening that covers it", async () => {
      renderDueDiligence(admin(), pagePath);

      await screen.findByRole("heading", { name: "Provider" });
      const party = section("Jordan Mere Lee");
      expect(within(party).getByText("Screened")).toBeInTheDocument();
      expect(party).toHaveTextContent("Screened as Jordan Mere Lee, born 1984-03-17.");
      expect(party).toHaveTextContent("When the record was submitted, answered 2026-12-16 16:00, reference 5f0c-SC14");
      expect(within(party).getByText("No hit.")).toBeInTheDocument();
      expect(within(party).queryByText(/Not under due diligence/)).not.toBeInTheDocument();
    });

    it("shows an own search with who searched, the day and what was searched", async () => {
      const own = screeningItem({
        kind: "OwnSearch",
        trigger: null,
        connection: null,
        attempts: 0,
        lastAttemptAt: null,
        reference: null,
        searched: "The consolidated list of the United Nations Security Council.",
        searchedOn: "2026-12-17",
        searchedBy: taylor,
      });
      renderDueDiligence(admin(), pagePath, world({ screening: screeningRead({ parties: [screeningParty({ covering: own })] }) }));

      await screen.findByRole("heading", { name: "Provider" });
      const party = section("Jordan Mere Lee");
      expect(party).toHaveTextContent("Own search by Taylor Admin on 2026-12-17");
      expect(within(party).getByText("The consolidated list of the United Nations Security Council.")).toBeInTheDocument();
    });

    it("says that the provider had more hits than it returned", async () => {
      renderDueDiligence(
        admin(),
        pagePath,
        world({ screening: screeningRead({ parties: [screeningParty({ covering: screeningItem({ moreHits: true }) })] }) }),
      );

      await screen.findByRole("heading", { name: "Provider" });
      expect(within(section("Jordan Mere Lee")).getByText("The provider had more hits than the 50 it returned.")).toBeInTheDocument();
    });

    it("shows the screening that waits, with the words of its failure", async () => {
      renderDueDiligence(
        admin(),
        pagePath,
        world({
          screening: screeningRead({ screened: false, parties: [screeningParty({ screened: false, covering: null, pending: pendingScreening() })] }),
        }),
      );

      await screen.findByRole("heading", { name: "Provider" });
      const party = section("Jordan Mere Lee");
      expect(within(party).getByText("Waiting for an answer")).toBeInTheDocument();
      expect(party).toHaveTextContent("Asked for 2026-12-17 14:00.");
      expect(party).toHaveTextContent(
        "Tried 3 times, last on 2026-12-17 14:20: the provider could not be reached. The platform tries again by itself.",
      );
    });

    it.each([
      ["Unauthorized", "the provider refused the platform's key"],
      ["InvalidAnswer", "the provider's answer could not be read"],
    ])("says the failure %s in its words, and no text of a provider", async (failure, words) => {
      renderDueDiligence(
        admin(),
        pagePath,
        world({
          screening: screeningRead({
            parties: [screeningParty({ screened: false, covering: null, pending: pendingScreening({ lastFailure: failure }) })],
          }),
        }),
      );

      await screen.findByRole("heading", { name: "Provider" });
      expect(section("Jordan Mere Lee")).toHaveTextContent(`: ${words}. The platform tries again by itself.`);
    });

    it("says the hits to decide before the screening that waits, and what covers nothing", async () => {
      const { unmount } = renderDueDiligence(
        admin(),
        pagePath,
        world({
          screening: screeningRead({
            parties: [
              screeningParty({
                screened: false,
                pending: pendingScreening({ attempts: 0, lastFailure: null, lastAttemptAt: null }),
                hits: [hit(), hit({ id: sanctionsHitId, status: "NotAMatchProposed" }), hit({ id: "41700000-0000-0000-0000-000000000003", status: "Match" })],
              }),
            ],
          }),
        }),
      );

      await screen.findByRole("heading", { name: "Provider" });
      expect(within(section("Jordan Mere Lee")).getByText("2 hits to decide")).toBeInTheDocument();
      expect(section("Jordan Mere Lee")).not.toHaveTextContent("Tried");
      unmount();

      renderDueDiligence(admin(), pagePath, world({ screening: screeningRead({ parties: [screeningParty({ screened: false, covering: null })] }) }));
      await screen.findByRole("heading", { name: "Provider" });
      expect(
        within(section("Jordan Mere Lee")).getByText("No screening covers the name and the date of birth on the record."),
      ).toBeInTheDocument();
    });

    it("says that a party is not under due diligence", async () => {
      renderDueDiligence(admin(), pagePath, world({ screening: screeningRead({ parties: [screeningParty({ underDueDiligence: false })] }) }));

      await screen.findByRole("heading", { name: "Provider" });
      expect(
        within(section("Jordan Mere Lee")).getByText("Not under due diligence. The platform screens this party only when a person asks."),
      ).toBeInTheDocument();
    });
  });

  describe("a hit (SC10)", () => {
    it("shows the kind, the status, the list entry, the record beside it, the score as given, where it came from and when it was seen", async () => {
      renderDueDiligence(
        admin(),
        pagePath,
        world({ screening: screeningRead({ screened: false, parties: [screeningParty({ screened: false, hits: [hit()] })] }) }),
      );

      await screen.findByRole("heading", { name: "Provider" });
      const card = hitCard("Jordan Lee");
      expect(within(card).getByText("Politically exposed person")).toBeInTheDocument();
      expect(within(card).getByText("To decide")).toBeInTheDocument();
      expect(card).toHaveTextContent("born 1961-05-02");
      expect(card).toHaveTextContent("New Zealand");
      expect(within(card).getByText("On the record: Jordan Mere Lee, born 1984-03-17.")).toBeInTheDocument();
      expect(within(card).getByText("List: Sample list of prominent public functions")).toBeInTheDocument();
      expect(within(card).getByText("Sample entry: a former deputy minister.")).toBeInTheDocument();
      expect(within(card).getByText("Score 40 of 100, as the provider gave it.")).toBeInTheDocument();
      expect(within(card).getByText("From the provider")).toBeInTheDocument();
      expect(within(card).getByText("First seen 2026-12-16 16:00. Last seen 2026-12-16 16:00.")).toBeInTheDocument();
      expect(within(card).queryByText(/no longer returns/)).not.toBeInTheDocument();
    });

    it("shows a hit of an own search with no score, an entry that is gone, and the restriction a match set", async () => {
      renderDueDiligence(
        admin(),
        pagePath,
        world({
          screening: screeningRead({
            parties: [
              screeningParty({
                hits: [
                  hit({ source: "OwnSearch", score: null, inLatestAnswer: null, name: "J. Lee" }),
                  hit({
                    id: sanctionsHitId,
                    kind: "Sanctions",
                    status: "Match",
                    name: "Jordan M. Lee",
                    listName: "Sample sanctions list",
                    inLatestAnswer: false,
                    restriction: "5e500000-0000-0000-0000-000000000001",
                    actions: [{ action: "Matched", by: taylor, at: "2026-12-17T01:05:00Z", note: "The passport number is on the entry." }],
                  }),
                ],
              }),
            ],
          }),
        }),
      );

      await screen.findByRole("heading", { name: "Provider" });
      const own = hitCard("J. Lee");
      expect(within(own).getByText("From an own search")).toBeInTheDocument();
      expect(within(own).queryByText(/^Score/)).not.toBeInTheDocument();

      const match = hitCard("Jordan M. Lee");
      expect(within(match).getByText("Sanctions")).toBeInTheDocument();
      expect(within(match).getByText("Marked as a match")).toBeInTheDocument();
      expect(within(match).getByText("The provider's latest answer no longer returns this entry.")).toBeInTheDocument();
      expect(within(match).getByText("This match set the restriction on the customer.")).toBeInTheDocument();
      expect(within(match).getByRole("link", { name: "Restriction" })).toHaveAttribute("href", `${tabPath}#restriction`);
    });

    it("lists the actions oldest first with the word, who, when and the note, and an action of the platform", async () => {
      renderDueDiligence(
        admin(),
        pagePath,
        world({
          screening: screeningRead({
            parties: [
              screeningParty({
                hits: [
                  hit({
                    status: "Open",
                    actions: [
                      { action: "Dismissed", by: taylor, at: "2026-12-17T01:05:00Z", note: "Born 1961, our customer 1984." },
                      { action: "Confirmed", by: morgan, at: "2026-12-17T02:00:00Z", note: null },
                      { action: "Reopened", by: null, at: "2026-12-18T03:00:00Z", note: "The list entry changed." },
                    ],
                  }),
                ],
              }),
            ],
          }),
        }),
      );

      await screen.findByRole("heading", { name: "Provider" });
      const items = within(hitCard("Jordan Lee")).getAllByRole("listitem").map((item) => item.textContent);
      expect(items).toEqual([
        "Proposed as not a match by Taylor Admin on 2026-12-17 14:05: Born 1961, our customer 1984.",
        "Confirmed as not a match by Morgan Admin on 2026-12-17 15:00",
        "Reopened by the platform on 2026-12-18 16:00: The list entry changed.",
      ]);
    });

    it("keeps the order of the read", async () => {
      renderDueDiligence(
        admin(),
        pagePath,
        world({
          screening: screeningRead({
            parties: [
              screeningParty({
                hits: [hit({ name: "First Entry" }), hit({ id: sanctionsHitId, name: "Second Entry", status: "NotAMatch" })],
              }),
            ],
          }),
        }),
      );

      await screen.findByRole("heading", { name: "Provider" });
      expect(screen.getAllByText(/^List entry:/).map((line) => line.textContent)).toEqual(["List entry: First Entry", "List entry: Second Entry"]);
    });
  });

  describe("All screenings (SC5, SC14)", () => {
    it("is closed until it is opened, then lists every screening newest first with the results of each", async () => {
      const own = screeningItem({
        id: "5c500000-0000-0000-0000-000000000003",
        kind: "OwnSearch",
        trigger: null,
        requestedAt: "2026-12-18T00:00:00Z",
        searchedOn: "2026-12-17",
        searchedBy: taylor,
        searched: "A web search.",
        reference: null,
        coversParticulars: false,
        screened: { firstName: "Jordan", middleNames: null, familyName: "Lee", dateOfBirth: "1984-03-17" },
        results: [],
      });
      const provider = screeningItem({
        hits: undefined,
        results: [
          {
            hit: hitId,
            kind: "PoliticallyExposedPerson",
            name: "Jordan Lee",
            dateOfBirth: "1961-05-02",
            country: "NZ",
            listName: "Sample list of prominent public functions",
            detail: "Sample entry: a former deputy minister.",
            score: 40,
          },
        ],
      });
      const { requests } = renderDueDiligence(admin(), pagePath, world({ screenings: [own, provider] }));

      await screen.findByRole("heading", { name: "Provider" });
      const all = section("All screenings");
      expect(within(all).queryByRole("table")).not.toBeInTheDocument();
      expect(sent(requests)).not.toContain(`GET ${dd}/screenings`);

      fireEvent.click(within(all).getByRole("button", { name: "Show all screenings" }));

      const table = await within(all).findByRole("table");
      expect(sent(requests)).toContain(`GET ${dd}/screenings`);
      expect(new URL(requests.find((request) => request.url.includes("/screenings"))!.url).searchParams.get("page")).toBe("1");
      expect(within(table).getAllByRole("columnheader").map((cell) => cell.textContent)).toEqual([
        "Asked for",
        "Party",
        "Kind and trigger",
        "Screened as",
        "Status",
        "Reference",
        "Results",
      ]);
      const rows = within(table).getAllByRole("row").slice(1) as HTMLTableRowElement[];
      expect(rows[0]).toHaveTextContent("2026-12-17");
      expect(rows[0]).toHaveTextContent("Jordan Mere Lee");
      expect(rows[0]).toHaveTextContent("Own search");
      expect(rows[0]).toHaveTextContent("Jordan Lee, born 1984-03-17, for a name or a date of birth that was changed since");
      expect(rows[0]).toHaveTextContent("No hit");
      const providerRow = rows.find((row) => row.textContent!.includes("5f0c-SC14"))!;
      expect(providerRow).toHaveTextContent("2026-12-16 16:00");
      expect(providerRow).toHaveTextContent("Provider, when the record was submitted");
      expect(providerRow).toHaveTextContent("Answered 2026-12-16 16:00");
      expect(table).toHaveTextContent(
        "Politically exposed person, Jordan Lee, born 1961-05-02, NZ, Sample list of prominent public functions, Sample entry: a former deputy minister., score 40",
      );
    });

    it("shows Waiting for a screening that waits", async () => {
      renderDueDiligence(admin(), pagePath, world({ screenings: [pendingScreening({ hits: undefined, results: [] })] }));

      await screen.findByRole("heading", { name: "Provider" });
      fireEvent.click(within(section("All screenings")).getByRole("button", { name: "Show all screenings" }));
      const table = await within(section("All screenings")).findByRole("table");
      await waitFor(() => expect(table).toHaveTextContent("Waiting"));
      expect(table).toHaveTextContent("Provider, asked for by Taylor Admin");
    });
  });
});
