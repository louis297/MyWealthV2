import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { dueDiligenceApi } from "@/features/dueDiligence/dueDiligenceApi";
import { reviewApi } from "@/features/review/reviewApi";
import {
  admin,
  adviserMe,
  approved,
  customerId,
  handReason,
  handReasonId,
  reasonId,
  renderDueDiligence,
  reviewRead,
  reviewReason,
  world,
} from "@/test/dueDiligence";
import { feeUser, problem, stubBrowser } from "@/test/fees";

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return { ...actual, startLogin: vi.fn() };
});

// adviser-portal-due-diligence-review "The summary" ("Check now"), "Raise a reason" and "No update needed" (RV7, RV9, RV10).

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

describe("No update needed (adviser-portal-due-diligence-review RV10)", () => {
  const taxWords = "The tax residency changed from New Zealand to overseas.";
  const handWords = "Sample data: an invented reason.";
  const statement =
    "You are stating that you reviewed what the firm holds about this customer and that nothing needs to be updated. This sets no rating and verifies nothing. If something must change, change the record instead.";
  const twoReasons = () => world({ record: approved(), review: reviewRead({ reasons: [reviewReason(), handReason()] }) });
  const created = (request: Request) =>
    request.method === "POST" ? new Response(JSON.stringify({ id: "d1" }), { status: 201, headers: { "Content-Type": "application/json" } }) : undefined;

  beforeEach(() => {
    stubBrowser(pagePath);
  });

  it("gives a holder a checkbox on each open reason and the button, disabled until one is ticked", async () => {
    renderDueDiligence(admin(), pagePath, twoReasons());

    const button = await screen.findByRole("button", { name: "No update needed" });
    expect(button).toBeDisabled();
    expect(screen.getAllByRole("checkbox")).toHaveLength(2);
    fireEvent.click(screen.getByRole("checkbox", { name: handWords }));
    expect(button).toBeEnabled();
    fireEvent.click(screen.getByRole("checkbox", { name: handWords }));
    expect(button).toBeDisabled();
  });

  it("lists the ticked reasons in the dialog with the statement, asks for a note, and sends { reasons, note }", async () => {
    const { requests } = renderDueDiligence(officer(), pagePath, twoReasons(), created);

    fireEvent.click(await screen.findByRole("checkbox", { name: taxWords }));
    fireEvent.click(screen.getByRole("checkbox", { name: handWords }));
    fireEvent.click(screen.getByRole("button", { name: "No update needed" }));
    const dialog = await screen.findByRole("dialog");
    const listed = within(dialog).getAllByRole("listitem").map((item) => item.textContent);
    expect(listed).toEqual([taxWords, handWords]);
    expect(dialog).toHaveTextContent(statement);
    expect(within(dialog).getByText("What you looked at and why nothing changes.")).toBeInTheDocument();
    expect(dialog).not.toHaveTextContent(/second person|another person/i);

    fireEvent.click(within(dialog).getByRole("button", { name: "No update needed" }));
    expect(within(dialog).getByText("Enter a note.")).toBeInTheDocument();
    expect(posts(requests)).toHaveLength(0);

    fireEvent.change(within(dialog).getByRole("textbox"), { target: { value: " Spoke to the customer; nothing changed. " } });
    fireEvent.click(within(dialog).getByRole("button", { name: "No update needed" }));
    await waitFor(() => expect(posts(requests)).toHaveLength(1));
    const post = posts(requests)[0];
    expect(new URL(post.url).pathname).toBe(`${dd}/review/no-update`);
    expect(await post.json()).toEqual({ reasons: [reasonId, handReasonId], note: "Spoke to the customer; nothing changed." });
    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
  });

  it("reads the review, the record, the Customer item and the count again after a 201", async () => {
    const rendered = renderDueDiligence(admin(), pagePath, twoReasons(), created);
    rendered.store.dispatch(dueDiligenceApi.endpoints.getDueDiligence.initiate(customerId));
    rendered.store.dispatch(reviewApi.endpoints.getReviewReasons.initiate({ status: "Open", pageSize: 1 }));
    const { requests } = rendered;

    fireEvent.click(await screen.findByRole("checkbox", { name: taxWords }));
    await waitFor(() => expect(reads(requests).count).toBe(1));
    await waitFor(() => expect(reads(requests).record).toBe(1));
    const before = reads(requests);
    fireEvent.click(screen.getByRole("button", { name: "No update needed" }));
    const dialog = await screen.findByRole("dialog");
    fireEvent.change(within(dialog).getByRole("textbox"), { target: { value: "Nothing changed." } });
    fireEvent.click(within(dialog).getByRole("button", { name: "No update needed" }));

    await waitFor(() => expect(reads(requests).review).toBe(before.review + 1));
    await waitFor(() => expect(reads(requests).record).toBe(before.record + 1));
    await waitFor(() => expect(reads(requests).customer).toBe(before.customer + 1));
    await waitFor(() => expect(reads(requests).count).toBe(before.count + 1));
  });

  it("shows the server's sentence of errors.Reasons in the dialog, which is how a match that stands is refused", async () => {
    const sentence = "A screening match is closed by the approval of a new submission, or by a no-update decision once the hit is no longer a match.";
    renderDueDiligence(admin(), pagePath, twoReasons(), (request) =>
      request.method === "POST" ? problem(400, { title: "Bad Request", errors: { Reasons: [sentence] } }) : undefined,
    );

    fireEvent.click(await screen.findByRole("checkbox", { name: taxWords }));
    fireEvent.click(screen.getByRole("button", { name: "No update needed" }));
    const dialog = await screen.findByRole("dialog");
    fireEvent.change(within(dialog).getByRole("textbox"), { target: { value: "Nothing changed." } });
    fireEvent.click(within(dialog).getByRole("button", { name: "No update needed" }));
    expect(await within(dialog).findByText(sentence)).toBeInTheDocument();
  });

  it("shows a refusal of the note at the note", async () => {
    renderDueDiligence(admin(), pagePath, twoReasons(), (request) =>
      request.method === "POST" ? problem(400, { title: "Bad Request", errors: { Note: ["Note must be 1 to 1000 characters."] } }) : undefined,
    );

    fireEvent.click(await screen.findByRole("checkbox", { name: taxWords }));
    fireEvent.click(screen.getByRole("button", { name: "No update needed" }));
    const dialog = await screen.findByRole("dialog");
    fireEvent.change(within(dialog).getByRole("textbox"), { target: { value: "x" } });
    fireEvent.click(within(dialog).getByRole("button", { name: "No update needed" }));
    expect(await within(dialog).findByText("Note must be 1 to 1000 characters.")).toBeInTheDocument();
  });

  it("lets a holder tick at most 50 reasons", async () => {
    const many = Array.from({ length: 51 }, (_, index) => reviewReason({ id: `r${index}`, kind: "RaisedByPerson", note: `Reason ${index}.`, detail: null }));
    renderDueDiligence(admin(), pagePath, world({ record: approved(), review: reviewRead({ reasons: many }) }));

    await screen.findByRole("button", { name: "No update needed" });
    const boxes = screen.getAllByRole("checkbox");
    boxes.slice(0, 50).forEach((box) => fireEvent.click(box));
    expect(boxes[50]).toBeDisabled();
    fireEvent.click(boxes[0]);
    expect(boxes[50]).toBeEnabled();
  });

  it.each([
    ["an Adviser", adviserMe()],
    ["a TenantAdmin of a Tenant that reserves compliance", admin({ compliancePermissions: false })],
  ])("gives %s no checkbox and no button, the sentence in their place, and no such call", async (_who, me) => {
    const { requests } = renderDueDiligence(me, pagePath, twoReasons());

    const open = (await screen.findByRole("heading", { name: "Open reasons" })).closest("section") as HTMLElement;
    expect(within(open).getByText("A person of your firm who decides can say that no update is needed.")).toBeInTheDocument();
    expect(within(open).queryByRole("checkbox")).not.toBeInTheDocument();
    expect(within(open).queryByRole("button", { name: "No update needed" })).not.toBeInTheDocument();
    expect(requests.filter((request) => request.url.includes("/no-update"))).toHaveLength(0);
  });
});
