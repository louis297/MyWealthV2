import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { screeningApi } from "@/features/screening/screeningApi";
import {
  admin,
  customer,
  customerId,
  hit,
  hitId,
  morgan,
  renderDueDiligence,
  sanctionsHitId,
  screeningParty,
  screeningRead,
  taylor,
  world,
  type World,
} from "@/test/dueDiligence";
import { json, problem, stubBrowser } from "@/test/fees";
import type { ScreeningHit } from "@/features/screening/screeningApi";

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return { ...actual, startLogin: vi.fn() };
});

// adviser-portal-due-diligence-screening "The actions on a hit" (SC11 to SC13).

const pagePath = `/customers/${customerId}/due-diligence/screening`;
const dd = `/api/users/customers/${customerId}/due-diligence`;

function withHits(...hits: ScreeningHit[]): World {
  return world({ screening: screeningRead({ screened: false, parties: [screeningParty({ screened: false, hits })] }) });
}

/** The card of the hit whose list entry is `name`. */
async function hitCard(name = "Jordan Lee") {
  return (await screen.findByText(`List entry: ${name}`)).closest("[data-hit]") as HTMLElement;
}

function buttonsOf(card: HTMLElement) {
  return within(card)
    .queryAllByRole("button")
    .map((button) => button.textContent);
}

function posts(requests: Request[]) {
  return requests.filter((request) => request.method === "POST");
}

function gets(requests: Request[], path: string) {
  return requests.filter((request) => request.method === "GET" && new URL(request.url).pathname === path).length;
}

/** Answers each POST of an action with 204. */
const accept = (request: Request) => (request.method === "POST" && request.url.includes("/hits/") ? new Response(null, { status: 204 }) : undefined);

describe("the actions on a hit (adviser-portal-due-diligence-screening SC11 to SC13)", () => {
  beforeEach(() => {
    stubBrowser(pagePath);
  });

  describe("the buttons of each status (SC11)", () => {
    it.each([
      ["Open", ["This is a match", "Not a match"]],
      ["NotAMatchProposed", ["Confirm: not a match", "This is a match", "Reopen"]],
      ["NotAMatch", ["Reopen"]],
      ["Match", ["Reopen"]],
    ])("shows %s the buttons %j", async (status, buttons) => {
      const actions =
        status === "NotAMatchProposed" || status === "NotAMatch"
          ? [{ action: "Dismissed", by: morgan, at: "2026-12-17T01:05:00Z", note: "Born 1961." }]
          : [];
      renderDueDiligence(admin(), pagePath, withHits(hit({ status, actions })));

      expect(buttonsOf(await hitCard())).toEqual(buttons);
    });
  });

  describe("the dialogs (SC11)", () => {
    it("marks a match with a required note and the sentence of a politically exposed person, with the row version of the hit", async () => {
      const { requests } = renderDueDiligence(admin(), pagePath, withHits(hit()), accept);

      fireEvent.click(within(await hitCard()).getByRole("button", { name: "This is a match" }));
      const dialog = await screen.findByRole("dialog");
      expect(dialog).toHaveTextContent(
        "You are stating that this list entry is Jordan Mere Lee. The record is then approved only at the enhanced level, with the circumstance of a politically exposed person.",
      );
      expect(within(dialog).getByText("What you found.")).toBeInTheDocument();

      fireEvent.click(within(dialog).getByRole("button", { name: "This is a match" }));
      expect(within(dialog).getByText("Enter a note.")).toBeInTheDocument();
      expect(posts(requests)).toHaveLength(0);

      fireEvent.change(within(dialog).getByRole("textbox"), { target: { value: "  The entry names our customer's employer.  " } });
      fireEvent.click(within(dialog).getByRole("button", { name: "This is a match" }));

      await waitFor(() => expect(posts(requests)).toHaveLength(1));
      const post = posts(requests)[0];
      expect(new URL(post.url).pathname).toBe(`${dd}/hits/${hitId}/match`);
      expect(await post.json()).toEqual({ note: "The entry names our customer's employer.", rowVersion: "AAAAAAAAC1E=" });
      await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    });

    it("says what a match on a sanctions list does", async () => {
      renderDueDiligence(admin(), pagePath, withHits(hit({ kind: "Sanctions" })));

      fireEvent.click(within(await hitCard()).getByRole("button", { name: "This is a match" }));
      expect(await screen.findByRole("dialog")).toHaveTextContent(
        "You are stating that this list entry is Jordan Mere Lee. The customer is restricted at once: no new Custodial account, receipt, buy order, rebalance or transfer in. The platform freezes nothing and reports nothing. What must be frozen and what must be reported is your firm's duty.",
      );
    });

    it("proposes not a match with a required note, and says that a second person confirms it", async () => {
      const { requests } = renderDueDiligence(admin(), pagePath, withHits(hit()), accept);

      fireEvent.click(within(await hitCard()).getByRole("button", { name: "Not a match" }));
      const dialog = await screen.findByRole("dialog");
      expect(within(dialog).getByText("Why the entry is not this person.")).toBeInTheDocument();
      expect(dialog).toHaveTextContent("A second person confirms it. Until then the hit holds an approval.");
      fireEvent.change(within(dialog).getByRole("textbox"), { target: { value: "Born 1961, our customer 1984." } });
      fireEvent.click(within(dialog).getByRole("button", { name: "Not a match" }));

      await waitFor(() => expect(posts(requests)).toHaveLength(1));
      expect(new URL(posts(requests)[0].url).pathname).toBe(`${dd}/hits/${hitId}/dismiss`);
      expect(await posts(requests)[0].json()).toEqual({ note: "Born 1961, our customer 1984.", rowVersion: "AAAAAAAAC1E=" });
    });

    it("confirms not a match with no note, and sends none", async () => {
      const proposed = hit({ status: "NotAMatchProposed", actions: [{ action: "Dismissed", by: morgan, at: "2026-12-17T01:05:00Z", note: "Born 1961." }] });
      const { requests } = renderDueDiligence(admin(), pagePath, withHits(proposed), accept);

      fireEvent.click(within(await hitCard()).getByRole("button", { name: "Confirm: not a match" }));
      const dialog = await screen.findByRole("dialog");
      fireEvent.click(within(dialog).getByRole("button", { name: "Confirm: not a match" }));

      await waitFor(() => expect(posts(requests)).toHaveLength(1));
      expect(new URL(posts(requests)[0].url).pathname).toBe(`${dd}/hits/${hitId}/confirm`);
      expect(await posts(requests)[0].json()).toEqual({ rowVersion: "AAAAAAAAC1E=" });
    });

    it("confirms not a match with a note when one is typed", async () => {
      const proposed = hit({ status: "NotAMatchProposed", actions: [{ action: "Dismissed", by: morgan, at: "2026-12-17T01:05:00Z", note: "Born 1961." }] });
      const { requests } = renderDueDiligence(admin(), pagePath, withHits(proposed), accept);

      fireEvent.click(within(await hitCard()).getByRole("button", { name: "Confirm: not a match" }));
      const dialog = await screen.findByRole("dialog");
      fireEvent.change(within(dialog).getByRole("textbox"), { target: { value: "Checked the passport." } });
      fireEvent.click(within(dialog).getByRole("button", { name: "Confirm: not a match" }));

      await waitFor(() => expect(posts(requests)).toHaveLength(1));
      expect(await posts(requests)[0].json()).toEqual({ note: "Checked the passport.", rowVersion: "AAAAAAAAC1E=" });
    });

    it("reopens with a required note, and says of a sanctions match that a reopening lifts no restriction", async () => {
      const match = hit({ kind: "Sanctions", status: "Match", restriction: "5e500000-0000-0000-0000-000000000001" });
      const { requests } = renderDueDiligence(admin(), pagePath, withHits(match), accept);

      fireEvent.click(within(await hitCard()).getByRole("button", { name: "Reopen" }));
      const dialog = await screen.findByRole("dialog");
      expect(dialog).toHaveTextContent("The hit is to decide again and holds an approval again.");
      expect(dialog).toHaveTextContent("Reopening lifts no restriction.");
      fireEvent.click(within(dialog).getByRole("button", { name: "Reopen" }));
      expect(within(dialog).getByText("Enter a note.")).toBeInTheDocument();
      fireEvent.change(within(dialog).getByRole("textbox"), { target: { value: "The match was of another person." } });
      fireEvent.click(within(dialog).getByRole("button", { name: "Reopen" }));

      await waitFor(() => expect(posts(requests)).toHaveLength(1));
      expect(new URL(posts(requests)[0].url).pathname).toBe(`${dd}/hits/${hitId}/reopen`);
    });

    it("says nothing of a restriction when it reopens a match as a politically exposed person", async () => {
      renderDueDiligence(admin(), pagePath, withHits(hit({ status: "Match" })));

      fireEvent.click(within(await hitCard()).getByRole("button", { name: "Reopen" }));
      expect(await screen.findByRole("dialog")).not.toHaveTextContent("restriction");
    });
  });

  describe("the second person (SC12)", () => {
    it("shows the person of the latest Dismissed action no Confirm, and the sentence in its place", async () => {
      const proposed = hit({
        status: "NotAMatchProposed",
        actions: [
          { action: "Dismissed", by: morgan, at: "2026-12-16T01:05:00Z", note: "First." },
          { action: "Reopened", by: morgan, at: "2026-12-16T02:05:00Z", note: "Again." },
          { action: "Dismissed", by: taylor, at: "2026-12-17T01:05:00Z", note: "Born 1961." },
        ],
      });
      renderDueDiligence(admin(), pagePath, withHits(proposed));

      const card = await hitCard();
      expect(buttonsOf(card)).toEqual(["This is a match", "Reopen"]);
      expect(within(card).getByText("You proposed this. Another person confirms it.")).toBeInTheDocument();
    });
  });

  describe("after an action (SC13)", () => {
    it("reads the screening, the record and the count of the nav again", async () => {
      const { requests, store } = renderDueDiligence(admin(), pagePath, withHits(hit()), accept);
      store.dispatch(screeningApi.endpoints.getScreeningHits.initiate({ status: "Open,NotAMatchProposed", pageSize: 1 }));

      fireEvent.click(within(await hitCard()).getByRole("button", { name: "Not a match" }));
      const dialog = await screen.findByRole("dialog");
      fireEvent.change(within(dialog).getByRole("textbox"), { target: { value: "Born 1961." } });
      await waitFor(() => expect(gets(requests, "/api/screening-hits")).toBe(1));
      const before = { screening: gets(requests, `${dd}/screening`), record: gets(requests, dd), customer: gets(requests, `/api/users/customers/${customerId}`) };
      fireEvent.click(within(dialog).getByRole("button", { name: "Not a match" }));

      await waitFor(() => expect(gets(requests, `${dd}/screening`)).toBe(before.screening + 1));
      await waitFor(() => expect(gets(requests, dd)).toBe(before.record + 1));
      await waitFor(() => expect(gets(requests, "/api/screening-hits")).toBe(2));
      expect(gets(requests, `/api/users/customers/${customerId}`)).toBe(before.customer);
    });

    it("reads the Customer again after a match on a sanctions list, and the header shows Restricted", async () => {
      let restricted = false;
      const { requests } = renderDueDiligence(admin(), pagePath, withHits(hit({ kind: "Sanctions" })), (request) => {
        const path = new URL(request.url).pathname;
        if (request.method === "POST" && path.endsWith("/match")) {
          restricted = true;
          return new Response(null, { status: 204 });
        }
        if (request.method === "GET" && path === `/api/users/customers/${customerId}`) {
          return json({ ...customer, restricted });
        }
        return undefined;
      });

      fireEvent.click(within(await hitCard()).getByRole("button", { name: "This is a match" }));
      const dialog = await screen.findByRole("dialog");
      fireEvent.change(within(dialog).getByRole("textbox"), { target: { value: "The passport number is on the entry." } });
      const before = gets(requests, `/api/users/customers/${customerId}`);
      fireEvent.click(within(dialog).getByRole("button", { name: "This is a match" }));

      await waitFor(() => expect(gets(requests, `/api/users/customers/${customerId}`)).toBeGreaterThan(before));
      expect(await screen.findByText("Restricted")).toBeInTheDocument();
    });

    it("shows the conflict notice on a stale row version, reads the screening again and sends nothing again", async () => {
      const { requests } = renderDueDiligence(admin(), pagePath, withHits(hit()), (request) =>
        request.method === "POST" ? problem(409, { title: "Conflict", code: "stale_row_version" }) : undefined,
      );

      fireEvent.click(within(await hitCard()).getByRole("button", { name: "Not a match" }));
      const dialog = await screen.findByRole("dialog");
      fireEvent.change(within(dialog).getByRole("textbox"), { target: { value: "Born 1961." } });
      const before = gets(requests, `${dd}/screening`);
      fireEvent.click(within(dialog).getByRole("button", { name: "Not a match" }));

      expect(await screen.findByText("This row changed. Reload and try again.")).toBeInTheDocument();
      await waitFor(() => expect(gets(requests, `${dd}/screening`)).toBe(before + 1));
      await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
      expect(posts(requests)).toHaveLength(1);
    });

    it("shows a note the server refuses in the dialog", async () => {
      renderDueDiligence(admin(), pagePath, withHits(hit()), (request) =>
        request.method === "POST" ? problem(400, { title: "Bad Request", errors: { Note: ["The note is at most 1,000 characters."] } }) : undefined,
      );

      fireEvent.click(within(await hitCard()).getByRole("button", { name: "This is a match" }));
      const dialog = await screen.findByRole("dialog");
      fireEvent.change(within(dialog).getByRole("textbox"), { target: { value: "Found." } });
      fireEvent.click(within(dialog).getByRole("button", { name: "This is a match" }));

      expect(await within(dialog).findByText("The note is at most 1,000 characters.")).toBeInTheDocument();
    });

    it("shows the server's sentence of a status that changed, and reads the screening again", async () => {
      const { requests } = renderDueDiligence(admin(), pagePath, withHits(hit({ id: sanctionsHitId })), (request) =>
        request.method === "POST"
          ? problem(400, { title: "Bad Request", errors: { Status: ["The hit is NotAMatchProposed and cannot be dismissed."] } })
          : undefined,
      );

      fireEvent.click(within(await hitCard()).getByRole("button", { name: "Not a match" }));
      const dialog = await screen.findByRole("dialog");
      fireEvent.change(within(dialog).getByRole("textbox"), { target: { value: "Born 1961." } });
      const before = gets(requests, `${dd}/screening`);
      fireEvent.click(within(dialog).getByRole("button", { name: "Not a match" }));

      expect(await screen.findByText("The hit is NotAMatchProposed and cannot be dismissed.")).toBeInTheDocument();
      await waitFor(() => expect(gets(requests, `${dd}/screening`)).toBe(before + 1));
    });
  });
});
