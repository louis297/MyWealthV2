import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import {
  admin,
  adviserMe,
  approvedWithChange,
  customerId,
  handReason,
  reviewRead,
  reviewReason,
  enhancedRecord,
  holderScreening,
  morgan,
  record,
  renderDueDiligence,
  submitted,
  submittedAt,
  world,
} from "@/test/dueDiligence";
import { chooseOption, openSelect } from "@/test/chooseOption";
import { problem, requestsTo, stubBrowser } from "@/test/fees";
import type { CurrentUser } from "@/features/session/sessionSlice";

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return { ...actual, startLogin: vi.fn() };
});

const tabPath = `/customers/${customerId}/due-diligence`;
const dd = `/users/customers/${customerId}/due-diligence`;

function renderCard(me: CurrentUser, w = world({ record: submitted() }), answer: () => Response = () => new Response(null, { status: 204 })) {
  return renderDueDiligence(me, tabPath, w, (request) => (request.method === "POST" ? answer() : undefined));
}

function decisionCard() {
  return screen.getByRole("heading", { name: "Decision" }).closest("section") as HTMLElement;
}

async function bodyOf(request: Request) {
  return JSON.parse(await request.clone().text());
}

describe("the decision card (adviser-portal-due-diligence DD6, DD7)", () => {
  beforeEach(() => {
    stubBrowser(tabPath);
  });

  it("offers a TenantAdmin who did not submit the level, the risk ratings of the firm, the reason and the note", async () => {
    renderCard(admin());

    await screen.findByRole("heading", { name: "Decision" });
    const card = decisionCard();
    expect(within(card).getByText("Level: Standard due diligence")).toBeInTheDocument();
    expect(within(card).getByLabelText("Risk rating")).toHaveTextContent("");
    await openSelect("Risk rating", within(card));
    expect(screen.getAllByRole("option").map((option) => option.textContent)).toEqual([
      "Low",
      "Medium",
      "Family trust (High) — needs enhanced due diligence",
    ]);
    fireEvent.keyDown(document.activeElement ?? document.body, { key: "Escape" });
    expect(within(card).getByLabelText("Reason for the rating")).toHaveAttribute("maxLength", "1000");
    expect(within(card).getByLabelText("Note")).toHaveAttribute("maxLength", "1000");
    expect(within(card).getByRole("button", { name: "Approve" })).toBeInTheDocument();
    expect(within(card).getByRole("button", { name: "Decline" })).toBeInTheDocument();
  });

  it("approves with the level, the rating by name, the reason, a null note and the row version", async () => {
    const { requests } = renderCard(admin());

    await screen.findByRole("heading", { name: "Decision" });
    const card = decisionCard();
    await chooseOption("Risk rating", "Medium", within(card));
    fireEvent.change(within(card).getByLabelText("Reason for the rating"), { target: { value: "Deposits from a salary abroad." } });
    fireEvent.click(within(card).getByRole("button", { name: "Approve" }));

    await waitFor(() => expect(requestsTo(requests, "POST", `${dd}/approve`)).toHaveLength(1));
    expect(await bodyOf(requestsTo(requests, "POST", `${dd}/approve`)[0])).toEqual({
      level: "Standard",
      riskRating: "Medium",
      riskRatingReason: "Deposits from a salary abroad.",
      note: null,
      rowVersion: "AAAAAAAAB9E=",
    });
  });

  it("declines with a required note and no rating", async () => {
    const { requests } = renderCard(admin());

    await screen.findByRole("heading", { name: "Decision" });
    fireEvent.click(within(decisionCard()).getByRole("button", { name: "Decline" }));
    const dialog = await screen.findByRole("dialog");
    fireEvent.click(within(dialog).getByRole("button", { name: "Decline" }));
    expect(await within(dialog).findByText("Enter a note.")).toBeInTheDocument();
    fireEvent.change(within(dialog).getByLabelText("Note"), { target: { value: "The source of funds is not shown." } });
    fireEvent.click(within(dialog).getByRole("button", { name: "Decline" }));

    await waitFor(() => expect(requestsTo(requests, "POST", `${dd}/decline`)).toHaveLength(1));
    expect(await bodyOf(requestsTo(requests, "POST", `${dd}/decline`)[0])).toEqual({
      note: "The source of funds is not shown.",
      rowVersion: "AAAAAAAAB9E=",
    });
  });

  it("shows a 400 at its field, and errors.Status over the card", async () => {
    renderCard(admin(), undefined, () =>
      problem(400, {
        title: "Bad Request",
        errors: { RiskRatingReason: ["Enter a reason for the rating."], Status: ["The record is not submitted."] },
      }),
    );

    await screen.findByRole("heading", { name: "Decision" });
    fireEvent.click(within(decisionCard()).getByRole("button", { name: "Approve" }));

    expect(await within(decisionCard()).findByText("Enter a reason for the rating.")).toBeInTheDocument();
    expect(within(decisionCard()).getByText("The record is not submitted.")).toBeInTheDocument();
  });

  it("tells a holder of the set who submitted that another person decides, with no control", async () => {
    renderCard(
      admin({ id: morgan.id, name: morgan.name }),
      world({
        record: submitted({
          submission: { number: 1, status: "Submitted", submittedBy: morgan, submittedAt, returned: null, decision: null },
        }),
      }),
    );

    await screen.findByRole("heading", { name: "Decision" });
    const card = decisionCard();
    expect(within(card).getByText("You submitted this record. Another person decides.")).toBeInTheDocument();
    expect(within(card).queryByRole("button")).not.toBeInTheDocument();
    expect(within(card).queryByLabelText("Risk rating")).not.toBeInTheDocument();
  });

  it("tells an Adviser that the record waits for a decision, with no card", async () => {
    renderCard(adviserMe());

    expect(await screen.findByText("This record waits for a decision.")).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Decision" })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Approve" })).not.toBeInTheDocument();
  });

  it("is not shown while the record is not submitted", async () => {
    renderCard(admin(), world({ record: record() }));

    await screen.findByRole("heading", { name: "Status" });
    expect(screen.queryByRole("heading", { name: "Decision" })).not.toBeInTheDocument();
  });
});

describe("the level on the decision card (adviser-portal-due-diligence-enhanced ED13, ED14)", () => {
  beforeEach(() => {
    stubBrowser(tabPath);
  });

  const enhancedSubmitted = () =>
    world({
      record: enhancedRecord({
        status: "Submitted",
        ready: false,
        submission: { number: 1, status: "Submitted", submittedBy: { id: "x", name: "Alex Adviser" }, submittedAt, returned: null, decision: null },
      }),
    });
  const needs = "This rating needs enhanced due diligence. Return the record so that it is prepared at that level, or choose another rating.";
  const prepared = "The record was prepared at this level. To decide at another level, return it to preparation.";

  it("shows the level of the record and approves at it: Enhanced (ED13)", async () => {
    const { requests } = renderCard(admin(), enhancedSubmitted());

    await screen.findByRole("heading", { name: "Decision" });
    const card = decisionCard();
    expect(within(card).getByText("Level: Enhanced due diligence")).toBeInTheDocument();
    expect(within(card).getByText(prepared)).toBeInTheDocument();
    expect(within(card).queryByRole("radio")).not.toBeInTheDocument();
    await chooseOption("Risk rating", "Family trust (High) — needs enhanced due diligence", within(card));
    expect(within(card).queryByText(needs)).not.toBeInTheDocument();
    fireEvent.click(within(card).getByRole("button", { name: "Approve" }));

    await waitFor(() => expect(requestsTo(requests, "POST", `${dd}/approve`)).toHaveLength(1));
    expect((await bodyOf(requestsTo(requests, "POST", `${dd}/approve`)[0])).level).toBe("Enhanced");
  });

  it("does not show the sentence of the enhanced level at the standard level (ED13)", async () => {
    renderCard(admin());

    await screen.findByRole("heading", { name: "Decision" });
    expect(within(decisionCard()).queryByText(prepared)).not.toBeInTheDocument();
  });

  it("at the standard level, says a rating needs the enhanced level and disables Approve while it is chosen (ED14)", async () => {
    const { requests } = renderCard(admin());

    await screen.findByRole("heading", { name: "Decision" });
    const card = decisionCard();
    await chooseOption("Risk rating", "Family trust (High) — needs enhanced due diligence", within(card));
    expect(within(card).getByText(needs)).toBeInTheDocument();
    expect(within(card).getByRole("button", { name: "Approve" })).toBeDisabled();
    expect(within(card).getByRole("button", { name: "Decline" })).not.toBeDisabled();

    await chooseOption("Risk rating", "Low", within(card));
    expect(within(card).queryByText(needs)).not.toBeInTheDocument();
    expect(within(card).getByRole("button", { name: "Approve" })).not.toBeDisabled();
    expect(requestsTo(requests, "POST", `${dd}/approve`)).toHaveLength(0);
  });

  it("shows a 400 errors.Level under the level", async () => {
    renderCard(admin(), enhancedSubmitted(), () =>
      problem(400, { title: "Bad Request", errors: { Level: ["Level must be Standard, the level the record was prepared at."] } }),
    );

    await screen.findByRole("heading", { name: "Decision" });
    fireEvent.click(within(decisionCard()).getByRole("button", { name: "Approve" }));

    const message = await within(decisionCard()).findByText("Level must be Standard, the level the record was prepared at.");
    const level = within(decisionCard()).getByText("Level: Enhanced due diligence");
    expect(level.compareDocumentPosition(message) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });
});

describe("the screening on the decision card (adviser-portal-due-diligence-screening SC16)", () => {
  beforeEach(() => {
    stubBrowser(tabPath);
  });

  const screeningPage = `${tabPath}/screening`;
  const hitsSentence = "2 hits are not decided. Decide them on the Screening page.";
  const waitSentence = "No screening answer covers every party yet. Wait for the answer, or record your own search on the Screening page.";
  const mayGoOnSentence =
    "No screening answer covers every party yet. Your firm's setting lets you approve before it; the decision keeps that no answer was there.";
  const pepSentence =
    "A hit as a politically exposed person is marked as a match. The record is approved only at the enhanced level with that circumstance. Return it so that it is prepared so.";
  const sanctionsSentence = "A hit on a sanctions list is marked as a match, and the customer is restricted. An approval lifts no restriction.";

  async function shownCard(screening: ReturnType<typeof holderScreening>, current = submitted({ screening })) {
    const view = renderCard(admin(), world({ record: { ...current, screening } }));
    await screen.findByRole("heading", { name: "Decision" });
    return { ...view, card: decisionCard() };
  }

  it("says that hits are not decided, links the Screening page and disables Approve, and never Decline", async () => {
    const { card } = await shownCard(holderScreening({ screened: false, hitsToDecide: 2 }));

    expect(card).toHaveTextContent(hitsSentence);
    expect(within(card).getByRole("link", { name: "Screening page" })).toHaveAttribute("href", screeningPage);
    expect(within(card).getByRole("button", { name: "Approve" })).toBeDisabled();
    expect(within(card).getByRole("button", { name: "Decline" })).toBeEnabled();
  });

  it("says 1 hit is not decided", async () => {
    const { card } = await shownCard(holderScreening({ screened: false, hitsToDecide: 1 }));

    expect(card).toHaveTextContent("1 hit is not decided. Decide it on the Screening page.");
  });

  it("says that no answer covers every party and disables Approve when an approval waits", async () => {
    const { card } = await shownCard(holderScreening({ state: "Waiting", screened: false, approvalWaits: true }));

    expect(card).toHaveTextContent(waitSentence);
    expect(within(card).getByRole("link", { name: "Screening page" })).toHaveAttribute("href", screeningPage);
    expect(within(card).getByRole("button", { name: "Approve" })).toBeDisabled();
    expect(within(card).getByRole("button", { name: "Decline" })).toBeEnabled();
  });

  it("says that the firm's setting lets an approval come first, and leaves Approve enabled", async () => {
    const { card } = await shownCard(holderScreening({ state: "Waiting", screened: false, approvalWaits: false }));

    expect(card).toHaveTextContent(mayGoOnSentence);
    expect(within(card).getByRole("button", { name: "Approve" })).toBeEnabled();
  });

  it("shows only the first of the three cases that applies", async () => {
    const { card } = await shownCard(holderScreening({ state: "Waiting", screened: false, hitsToDecide: 2, approvalWaits: true }));

    expect(card).toHaveTextContent(hitsSentence);
    expect(card).not.toHaveTextContent("No screening answer covers every party yet.");
  });

  it("says nothing of the screening for a screened record", async () => {
    const { card } = await shownCard(holderScreening());

    expect(card).not.toHaveTextContent(/not decided|No screening answer|marked as a match/);
    expect(within(card).queryByRole("link", { name: "Screening page" })).not.toBeInTheDocument();
    expect(within(card).getByRole("button", { name: "Approve" })).toBeEnabled();
  });

  it("says that a match as a politically exposed person needs the enhanced level, and disables Approve at the standard level", async () => {
    const { card } = await shownCard(holderScreening({ matches: ["PoliticallyExposedPerson"] }));

    expect(card).toHaveTextContent(pepSentence);
    expect(within(card).getByRole("button", { name: "Approve" })).toBeDisabled();
    expect(within(card).getByRole("button", { name: "Decline" })).toBeEnabled();
  });

  it("disables Approve at the enhanced level without the circumstance, and not with it", async () => {
    const screening = holderScreening({ matches: ["PoliticallyExposedPerson"] });
    const without = enhancedRecord({ status: "Submitted", submission: submitted().submission, ready: true });
    const first = renderCard(admin(), world({ record: { ...without, screening } }));
    await screen.findByRole("heading", { name: "Decision" });
    expect(decisionCard()).toHaveTextContent(pepSentence);
    expect(within(decisionCard()).getByRole("button", { name: "Approve" })).toBeDisabled();
    first.unmount();

    const withCircumstance = {
      ...without,
      enhanced: { ...without.enhanced!, circumstances: ["PoliticallyExposedPerson", "AssessedRisk"] },
      screening,
    };
    renderCard(admin(), world({ record: withCircumstance }));
    await screen.findByRole("heading", { name: "Decision" });
    expect(decisionCard()).not.toHaveTextContent(pepSentence);
    expect(within(decisionCard()).getByRole("button", { name: "Approve" })).toBeEnabled();
  });

  it("says that a match on a sanctions list restricts the customer, beside another case, and leaves Approve enabled", async () => {
    const { card, unmount } = await shownCard(holderScreening({ matches: ["Sanctions"] }));

    expect(card).toHaveTextContent(sanctionsSentence);
    expect(within(card).getByRole("button", { name: "Approve" })).toBeEnabled();
    unmount();

    const both = await shownCard(holderScreening({ screened: false, hitsToDecide: 2, matches: ["PoliticallyExposedPerson", "Sanctions"] }));
    expect(both.card).toHaveTextContent(hitsSentence);
    expect(both.card).toHaveTextContent(pepSentence);
    expect(both.card).toHaveTextContent(sanctionsSentence);
  });

  it("shows the detail of due_diligence_not_screened over the card and reads the record again", async () => {
    const { requests } = renderCard(admin(), world({ record: submitted({ screening: holderScreening() }) }), () =>
      problem(400, {
        title: "Due diligence is not screened",
        code: "due_diligence_not_screened",
        detail: "The record waits for its screening: an answer is missing or a hit is not decided.",
      }),
    );

    await screen.findByRole("heading", { name: "Decision" });
    const card = decisionCard();
    await chooseOption("Risk rating", "Low", within(card));
    fireEvent.change(within(card).getByLabelText("Reason for the rating"), { target: { value: "Salary." } });
    const before = requestsTo(requests, "GET", dd).length;
    fireEvent.click(within(card).getByRole("button", { name: "Approve" }));

    expect(await screen.findByText("The record waits for its screening: an answer is missing or a hit is not decided.")).toBeInTheDocument();
    await waitFor(() => expect(requestsTo(requests, "GET", dd).length).toBeGreaterThan(before));
  });
});

describe("what an approval closes, on the decision card (adviser-portal-due-diligence-review RV13)", () => {
  beforeEach(() => {
    stubBrowser(tabPath);
  });

  function reviewCalls(requests: Request[]) {
    return requestsTo(requests, "GET", `${dd}/review`);
  }

  it("says how many reasons the approval closes with their short names, and how many were raised after the submission", async () => {
    const reasons = [
      reviewReason({ id: "a1", answeredBy: 2 }),
      handReason({ id: "a2", answeredBy: 2 }),
      handReason({ id: "n1", answeredBy: null }),
    ];
    const { requests } = renderCard(admin(), world({ record: approvedWithChange("Submitted"), review: reviewRead({ reasons }) }));

    await screen.findByRole("heading", { name: "Decision" });
    const card = decisionCard();
    expect(await within(card).findByText("Approving this submission closes 2 review reasons: Tax residency, Raised by a person.")).toBeInTheDocument();
    expect(within(card).getByText("1 was raised after it was submitted. The approval does not close it.")).toBeInTheDocument();
    expect(reviewCalls(requests)).toHaveLength(1);
  });

  it("says it in the singular and the plural, and names a kind once", async () => {
    const reasons = [
      reviewReason({ id: "a1", answeredBy: 2 }),
      handReason({ id: "n1", answeredBy: null }),
      handReason({ id: "n2", answeredBy: null }),
    ];
    const first = renderCard(admin(), world({ record: approvedWithChange("Submitted"), review: reviewRead({ reasons }) }));

    await screen.findByRole("heading", { name: "Decision" });
    const card = decisionCard();
    expect(await within(card).findByText("Approving this submission closes 1 review reason: Tax residency.")).toBeInTheDocument();
    expect(within(card).getByText("2 were raised after it was submitted. The approval does not close them.")).toBeInTheDocument();
    first.unmount();

    const twoOfAKind = [handReason({ id: "a1", answeredBy: 2 }), handReason({ id: "a2", answeredBy: 2 })];
    renderCard(admin(), world({ record: approvedWithChange("Submitted"), review: reviewRead({ reasons: twoOfAKind }) }));
    expect(await screen.findByText("Approving this submission closes 2 review reasons: Raised by a person.")).toBeInTheDocument();
  });

  it("says nothing with no open reason", async () => {
    const { requests } = renderCard(admin(), world({ record: approvedWithChange("Submitted"), review: reviewRead({ reasons: [] }) }));

    await screen.findByRole("heading", { name: "Decision" });
    await waitFor(() => expect(reviewCalls(requests)).toHaveLength(1));
    expect(within(decisionCard()).queryByText(/review reason|was raised after|were raised after/)).not.toBeInTheDocument();
  });

  it.each([
    ["a first submission, with no approval", () => submitted()],
    ["an approved record with a change in preparation", () => approvedWithChange("InPreparation")],
  ])("does not read the review for %s", async (_what, make) => {
    const { requests } = renderCard(admin(), world({ record: make() }));

    await screen.findByRole("heading", { name: "Status" });
    await screen.findByRole("heading", { name: "Evidence of identity" });
    expect(reviewCalls(requests)).toHaveLength(0);
  });

  it("does not read the review for a caller who sees no decision card", async () => {
    const { requests } = renderCard(adviserMe(), world({ record: approvedWithChange("Submitted") }));

    await screen.findByText("This record waits for a decision.");
    expect(reviewCalls(requests)).toHaveLength(0);
  });
});
