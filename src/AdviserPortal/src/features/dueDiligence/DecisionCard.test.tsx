import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import {
  admin,
  adviserMe,
  customerId,
  enhancedRecord,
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
