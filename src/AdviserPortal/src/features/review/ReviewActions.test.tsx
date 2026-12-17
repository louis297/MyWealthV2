import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { dueDiligenceApi } from "@/features/dueDiligence/dueDiligenceApi";
import { reviewApi } from "@/features/review/reviewApi";
import { admin, adviserMe, approved, customerId, renderDueDiligence, reviewRead, world } from "@/test/dueDiligence";
import { feeUser, problem, stubBrowser } from "@/test/fees";

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return { ...actual, startLogin: vi.fn() };
});

// adviser-portal-due-diligence-review "The summary" ("Check now") and "Raise a reason" (RV7, RV9).

const pagePath = `/customers/${customerId}/due-diligence/review`;
const dd = `/api/users/customers/${customerId}/due-diligence`;
const customerPath = `/api/users/customers/${customerId}`;

const officer = () => feeUser({ id: "44444444-4444-4444-4444-444444444444", name: "Morgan Reid", role: "complianceOfficer" });

function posts(requests: Request[]) {
  return requests.filter((request) => request.method === "POST");
}

function gets(requests: Request[], path: string) {
  return requests.filter((request) => request.method === "GET" && new URL(request.url).pathname === path).length;
}

const approvedWorld = () => world({ record: approved(), review: reviewRead() });

/** Renders the page, and holds the record and the count of the nav, as the tab and the shell would. */
function renderHeld(me = admin(), handler: Parameters<typeof renderDueDiligence>[3] = () => undefined) {
  const rendered = renderDueDiligence(me, pagePath, approvedWorld(), handler);
  rendered.store.dispatch(dueDiligenceApi.endpoints.getDueDiligence.initiate(customerId));
  rendered.store.dispatch(reviewApi.endpoints.getReviewReasons.initiate({ status: "Open", pageSize: 1 }));
  return rendered;
}

/** How many times each read the spec names was sent. */
function reads(requests: Request[]) {
  return {
    review: gets(requests, `${dd}/review`),
    record: gets(requests, dd),
    customer: gets(requests, customerPath),
    count: gets(requests, "/api/review-reasons"),
  };
}

describe("the actions of the review (adviser-portal-due-diligence-review RV7, RV9)", () => {
  beforeEach(() => {
    stubBrowser(pagePath);
  });

  describe("Check now (RV7)", () => {
    it("sends an empty POST …/review/check with no confirmation, then reads the review, the record and the count again", async () => {
      const confirm = vi.spyOn(window, "confirm");
      const { requests } = renderHeld(admin(), (request) =>
        request.method === "POST" ? new Response(null, { status: 204 }) : undefined,
      );

      const button = await screen.findByRole("button", { name: "Check now" });
      await waitFor(() => expect(reads(requests).count).toBe(1));
      await waitFor(() => expect(reads(requests).record).toBe(1));
      const before = reads(requests);
      fireEvent.click(button);

      await waitFor(() => expect(posts(requests)).toHaveLength(1));
      const post = posts(requests)[0];
      expect(new URL(post.url).pathname).toBe(`${dd}/review/check`);
      expect(await post.text()).toBe("");
      expect(confirm).not.toHaveBeenCalled();
      await waitFor(() => expect(reads(requests).review).toBe(before.review + 1));
      await waitFor(() => expect(reads(requests).record).toBe(before.record + 1));
      await waitFor(() => expect(reads(requests).count).toBe(before.count + 1));
    });

    it("is in the summary for an Adviser and for a ComplianceOfficer too", async () => {
      for (const me of [adviserMe(), officer()]) {
        const { unmount } = renderDueDiligence(me, pagePath, approvedWorld());
        const summary = (await screen.findByRole("heading", { name: "Summary" })).closest("section") as HTMLElement;
        expect(within(summary).getByRole("button", { name: "Check now" })).toBeInTheDocument();
        unmount();
      }
    });

    it("shows the server's sentence of a refusal", async () => {
      renderDueDiligence(admin(), pagePath, approvedWorld(), (request) =>
        request.method === "POST"
          ? problem(400, { title: "Bad Request", errors: { Status: ["The customer has no approved due diligence record."] } })
          : undefined,
      );

      fireEvent.click(await screen.findByRole("button", { name: "Check now" }));
      expect(await screen.findByText("The customer has no approved due diligence record.")).toBeInTheDocument();
    });
  });

  describe("Raise a reason (RV9)", () => {
    it("opens a dialog with a required note and its two sentences, sends { note }, and reads the review, the record, the Customer and the count again", async () => {
      const { requests } = renderHeld(adviserMe(), (request) =>
        request.method === "POST" ? new Response(JSON.stringify({ id: "new" }), { status: 201, headers: { "Content-Type": "application/json" } }) : undefined,
      );

      fireEvent.click(await screen.findByRole("button", { name: "Raise a reason" }));
      const dialog = await screen.findByRole("dialog");
      expect(dialog).toHaveTextContent("Say what you learned and why the record should be looked at again.");
      expect(dialog).toHaveTextContent("Everyone who reads this record reads the note. Do not write a suspicion here.");
      expect(within(dialog).getByRole("textbox")).toHaveAttribute("maxlength", "1000");

      fireEvent.click(within(dialog).getByRole("button", { name: "Raise a reason" }));
      expect(within(dialog).getByText("Enter a note.")).toBeInTheDocument();
      expect(posts(requests)).toHaveLength(0);

      await waitFor(() => expect(reads(requests).count).toBe(1));
      await waitFor(() => expect(reads(requests).record).toBe(1));
      const before = reads(requests);
      fireEvent.change(within(dialog).getByRole("textbox"), { target: { value: "  The customer told me they moved to Sydney.  " } });
      fireEvent.click(within(dialog).getByRole("button", { name: "Raise a reason" }));

      await waitFor(() => expect(posts(requests)).toHaveLength(1));
      const post = posts(requests)[0];
      expect(new URL(post.url).pathname).toBe(`${dd}/review/reasons`);
      expect(await post.json()).toEqual({ note: "The customer told me they moved to Sydney." });
      await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
      await waitFor(() => expect(reads(requests).review).toBe(before.review + 1));
      await waitFor(() => expect(reads(requests).record).toBe(before.record + 1));
      await waitFor(() => expect(reads(requests).customer).toBe(before.customer + 1));
      await waitFor(() => expect(reads(requests).count).toBe(before.count + 1));
    });

    it("is over the table of open reasons for a ComplianceOfficer too", async () => {
      renderDueDiligence(officer(), pagePath, approvedWorld());

      const open = (await screen.findByRole("heading", { name: "Open reasons" })).closest("section") as HTMLElement;
      expect(within(open).getByRole("button", { name: "Raise a reason" })).toBeInTheDocument();
    });

    it("shows a note the server refuses in the dialog", async () => {
      renderDueDiligence(admin(), pagePath, approvedWorld(), (request) =>
        request.method === "POST"
          ? problem(400, { title: "Bad Request", errors: { Note: ["Note must be 1 to 1000 characters."] } })
          : undefined,
      );

      fireEvent.click(await screen.findByRole("button", { name: "Raise a reason" }));
      const dialog = await screen.findByRole("dialog");
      fireEvent.change(within(dialog).getByRole("textbox"), { target: { value: "x" } });
      fireEvent.click(within(dialog).getByRole("button", { name: "Raise a reason" }));
      expect(await within(dialog).findByText("Note must be 1 to 1000 characters.")).toBeInTheDocument();
    });

    it("closes the dialog and shows the server's sentence of errors.Status", async () => {
      renderDueDiligence(admin(), pagePath, approvedWorld(), (request) =>
        request.method === "POST"
          ? problem(400, { title: "Bad Request", errors: { Status: ["The customer has no approved due diligence record."] } })
          : undefined,
      );

      fireEvent.click(await screen.findByRole("button", { name: "Raise a reason" }));
      const dialog = await screen.findByRole("dialog");
      fireEvent.change(within(dialog).getByRole("textbox"), { target: { value: "x" } });
      fireEvent.click(within(dialog).getByRole("button", { name: "Raise a reason" }));
      expect(await screen.findByText("The customer has no approved due diligence record.")).toBeInTheDocument();
      await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    });
  });
});
