import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import {
  admin,
  adviserMe,
  approved,
  approvedWithChange,
  customerId,
  declined,
  noEvidence,
  noRecord,
  record,
  renderDueDiligence,
  submissionLine,
  submitted,
  world,
  type World,
} from "@/test/dueDiligence";
import { json, problem, requestsTo, stubBrowser } from "@/test/fees";

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return { ...actual, startLogin: vi.fn() };
});

const tabPath = `/customers/${customerId}/due-diligence`;
const dd = `/users/customers/${customerId}/due-diligence`;

function statusCard() {
  return screen.getByRole("heading", { name: "Status" }).closest("section") as HTMLElement;
}

/** Renders the tab with `w`; a POST under the record answers `answer` (204 by default). */
function renderTab(w: World, answer: (request: Request) => Response = () => new Response(null, { status: 204 }), me = admin()) {
  return renderDueDiligence(me, tabPath, w, (request) =>
    request.method === "POST" && new URL(request.url).pathname.startsWith(`/api${dd}`) ? answer(request) : undefined,
  );
}

async function bodyOf(request: Request) {
  return JSON.parse(await request.clone().text());
}

describe("the actions of the tab Due diligence (adviser-portal-due-diligence DD4, DD5, DD9)", () => {
  let confirm: ReturnType<typeof vi.spyOn>;

  beforeEach(() => {
    stubBrowser(tabPath);
    confirm = vi.spyOn(window, "confirm").mockReturnValue(true);
  });

  describe("what is still to do (DD4)", () => {
    it("lists the four missing items of a Customer with no record, and offers Edit only", async () => {
      renderTab(world({ record: noRecord, evidence: noEvidence }));

      await screen.findByRole("heading", { name: "Status" });
      const card = statusCard();
      expect(within(card).getByText("Before this record can be submitted:")).toBeInTheDocument();
      expect(within(card).getAllByRole("listitem").map((item) => item.textContent)).toEqual([
        "Family name is missing.",
        "Date of birth is missing.",
        "Address is missing.",
        "Purpose of the relationship is missing.",
      ]);
      expect(within(card).getByRole("link", { name: "Edit" })).toHaveAttribute("href", `${tabPath}/edit`);
      expect(within(card).queryByRole("button", { name: "Submit for a decision" })).not.toBeInTheDocument();
    });

    it("lists what is missing and what is not verified, and disables Submit while the record is not ready", async () => {
      const base = record();
      renderTab(
        world({
          record: record({ missing: ["DateOfBirth"], ready: false, parties: [{ ...base.parties[0], unverified: ["Name"] }] }),
        }),
      );

      await screen.findByRole("heading", { name: "Status" });
      const card = statusCard();
      expect(within(card).getAllByRole("listitem").map((item) => item.textContent)).toEqual([
        "Date of birth is missing.",
        "Name is not verified.",
      ]);
      expect(within(card).getByRole("button", { name: "Submit for a decision" })).toBeDisabled();
    });

    it("submits a ready record after a confirmation, with its row version, and reads the tab again", async () => {
      const { requests } = renderTab(world());

      const submit = await screen.findByRole("button", { name: "Submit for a decision" });
      expect(within(statusCard()).queryByText("Before this record can be submitted:")).not.toBeInTheDocument();
      const readsBefore = requestsTo(requests, "GET", dd).length;
      fireEvent.click(submit);

      await waitFor(() => expect(requestsTo(requests, "POST", `${dd}/submit`)).toHaveLength(1));
      expect(confirm).toHaveBeenCalledWith("Submit this record for a decision? It cannot be changed while it waits.");
      expect(await bodyOf(requestsTo(requests, "POST", `${dd}/submit`)[0])).toEqual({ rowVersion: "AAAAAAAAB9E=" });
      await waitFor(() => expect(requestsTo(requests, "GET", dd).length).toBeGreaterThan(readsBefore));
      await waitFor(() => expect(requestsTo(requests, "GET", `${dd}/evidence`).length).toBeGreaterThan(1));
      await waitFor(() => expect(requestsTo(requests, "GET", `${dd}/submissions`).length).toBeGreaterThan(1));
    });

    it("sends nothing when the confirmation is refused", async () => {
      confirm.mockReturnValue(false);
      const { requests } = renderTab(world());

      fireEvent.click(await screen.findByRole("button", { name: "Submit for a decision" }));
      expect(requestsTo(requests, "POST", `${dd}/submit`)).toHaveLength(0);
    });
  });

  describe("the actions of each status (DD5)", () => {
    it("offers Edit and Submit in preparation, and no Discard without an earlier decided submission", async () => {
      renderTab(world({ submissions: [submissionLine({ status: "InPreparation", decision: null, submittedBy: null })] }));

      await screen.findByRole("button", { name: "Submit for a decision" });
      const card = statusCard();
      expect(within(card).getByRole("link", { name: "Edit" })).toHaveAttribute("href", `${tabPath}/edit`);
      expect(within(card).queryByRole("button", { name: "Discard this change" })).not.toBeInTheDocument();
      expect(within(card).queryByRole("button", { name: "Change the record" })).not.toBeInTheDocument();
    });

    it("offers Discard this change beside an earlier approval, and sends it after a confirmation", async () => {
      const { requests } = renderTab(
        world({
          record: approvedWithChange("InPreparation"),
          submissions: [submissionLine({ number: 2, status: "InPreparation", decision: null, submittedBy: null }), submissionLine()],
        }),
      );

      fireEvent.click(await screen.findByRole("button", { name: "Discard this change" }));

      await waitFor(() => expect(requestsTo(requests, "POST", `${dd}/discard`)).toHaveLength(1));
      expect(confirm).toHaveBeenCalledWith("What was entered in this change is not kept.");
      expect(await bodyOf(requestsTo(requests, "POST", `${dd}/discard`)[0])).toEqual({ rowVersion: "AAAAAAAAB9E=" });
    });

    it("returns a submitted record with a required note, to both roles", async () => {
      const { requests } = renderTab(world({ record: submitted() }), undefined, adviserMe());

      await screen.findByRole("button", { name: "Return to preparation" });
      const card = statusCard();
      expect(within(card).queryByRole("link", { name: "Edit" })).not.toBeInTheDocument();
      expect(within(card).queryByRole("button", { name: "Submit for a decision" })).not.toBeInTheDocument();
      fireEvent.click(within(card).getByRole("button", { name: "Return to preparation" }));
      const dialog = await screen.findByRole("dialog");
      fireEvent.click(within(dialog).getByRole("button", { name: "Return to preparation" }));
      expect(await within(dialog).findByText("Enter a note.")).toBeInTheDocument();
      expect(requestsTo(requests, "POST", `${dd}/return`)).toHaveLength(0);

      fireEvent.change(within(dialog).getByLabelText("Note"), { target: { value: "Please check the address." } });
      fireEvent.click(within(dialog).getByRole("button", { name: "Return to preparation" }));

      await waitFor(() => expect(requestsTo(requests, "POST", `${dd}/return`)).toHaveLength(1));
      expect(await bodyOf(requestsTo(requests, "POST", `${dd}/return`)[0])).toEqual({
        note: "Please check the address.",
        rowVersion: "AAAAAAAAB9E=",
      });
    });

    it.each([
      ["approved", approved(), "This starts a new submission with a copy of this one. The approved record stands until the change is approved."],
      ["declined", declined(), "This starts a new submission with a copy of this one."],
    ])("starts a change of a record that is %s and opens the form", async (_state, current, sentence) => {
      const { requests, router } = renderTab(world({ record: current }), (request) =>
        new URL(request.url).pathname.endsWith("/submissions") ? json({ number: 2 }, 201) : new Response(null, { status: 204 }),
      );

      fireEvent.click(await screen.findByRole("button", { name: "Change the record" }));

      await waitFor(() => expect(requestsTo(requests, "POST", `${dd}/submissions`)).toHaveLength(1));
      expect(confirm).toHaveBeenCalledWith(sentence);
      expect(await bodyOf(requestsTo(requests, "POST", `${dd}/submissions`)[0])).toEqual({ rowVersion: "AAAAAAAAB9E=" });
      await waitFor(() => expect(router.state.location.pathname).toBe(`${tabPath}/edit`));
    });
  });

  describe("refusals (DD9)", () => {
    it("shows the conflict notice on a stale row version, reads the record again and sends nothing again", async () => {
      const { requests } = renderTab(world(), () => problem(409, { title: "Conflict", code: "stale_row_version" }));

      fireEvent.click(await screen.findByRole("button", { name: "Submit for a decision" }));

      expect(await screen.findByText("This row changed. Reload and try again.")).toBeInTheDocument();
      await waitFor(() => expect(requestsTo(requests, "GET", dd).length).toBeGreaterThan(1));
      expect(requestsTo(requests, "POST", `${dd}/submit`)).toHaveLength(1);
    });

    it("reads the record again on due_diligence_not_ready", async () => {
      const { requests } = renderTab(world(), () =>
        problem(400, { title: "Bad Request", code: "due_diligence_not_ready", detail: "The record is not ready." }),
      );

      fireEvent.click(await screen.findByRole("button", { name: "Submit for a decision" }));

      await waitFor(() => expect(requestsTo(requests, "GET", dd).length).toBeGreaterThan(1));
      expect(requestsTo(requests, "POST", `${dd}/submit`)).toHaveLength(1);
    });

    it("shows the server's sentence of another 400", async () => {
      renderTab(world({ record: submitted() }), () =>
        problem(400, { title: "Bad Request", errors: { Status: ["The record is not submitted."] } }),
      );

      fireEvent.click(await screen.findByRole("button", { name: "Return to preparation" }));
      const dialog = await screen.findByRole("dialog");
      fireEvent.change(within(dialog).getByLabelText("Note"), { target: { value: "Check." } });
      fireEvent.click(within(dialog).getByRole("button", { name: "Return to preparation" }));

      expect(await screen.findByText("The record is not submitted.")).toBeInTheDocument();
    });
  });
});
