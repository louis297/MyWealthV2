import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";
import { adviceApi } from "@/features/advice/adviceApi";
import { type AdviceReviewRead, adviceReviewApi } from "@/features/adviceReview/adviceReviewApi";
import { formatInstant } from "@/shared/time/instant";
import { admin, advicePath, adviceReviewPath, adviser, assessmentId, customerId, factFindPath, nothingToReview, officer, sentBody } from "@/test/advice";
import { givenId, givenRecord, recordWorld, renderRecords, savingsAccountId } from "@/test/adviceRecords";
import {
  accountReason,
  adviceDecisionId,
  adviceHandReason,
  adviceNotDue,
  adviceReason,
  adviceReviewRead,
  alex,
  noNewAdvice,
  suitedReason,
} from "@/test/adviceReview";
import { type Handler, json, problem, requestsTo, stubBrowser } from "@/test/fees";

// adviser-portal-advice-records "The review of advice": the Review page (AR35 to AR38), with the words of advice-review §9.

const pagePath = `${advicePath}/review`;
const statement =
  "You are stating that you looked at this customer's advice again and gave them no new advice. The platform keeps the fact find and the risk profile as they are now. If you told the customer to keep, change or leave a portfolio, that is advice: write an advice record instead.";
const noteLabel = "Note";

const page = (items: unknown[], totalCount = items.length) => json({ items, page: 1, pageSize: 20, totalCount });

function renderReview(review: AdviceReviewRead = adviceReviewRead(), handler: Handler = () => undefined, me = admin(), path = pagePath) {
  const rendered = renderRecords(me, path, recordWorld([givenRecord()], { review }), (request) => {
    const answer = handler(request);
    return answer ?? (new URL(request.url).pathname === "/api/advice-review-reasons" ? page([], review.reasons.length) : undefined);
  });
  // The count of the nav, as the shell holds it.
  rendered.store.dispatch(adviceReviewApi.endpoints.getAdviceReviewReasons.initiate({ status: "Open", pageSize: 1 }));
  return rendered;
}

const reviewReads = (requests: Request[]) => requestsTo(requests, "GET", adviceReviewPath).length;
const countReads = (requests: Request[]) => requestsTo(requests, "GET", "/advice-review-reasons").length;

async function section(name: string) {
  const heading = await screen.findByRole("heading", { name });
  return within(heading.closest("section") as HTMLElement);
}

const cells = (row: HTMLElement) => within(row).getAllByRole("cell").map((cell) => cell.textContent);

const answers =
  (step: string, answer: () => Response): Handler =>
  (request) =>
    request.method === "POST" && request.url.endsWith(`${adviceReviewPath}/${step}`) ? answer() : undefined;
const created = () => json({ id: "new" }, 201);

/** Waits until the page and the count of the nav were read once more than `before`. */
async function readAgain(requests: Request[], before: { review: number; count: number }) {
  await waitFor(() => expect(reviewReads(requests)).toBe(before.review + 1));
  await waitFor(() => expect(countReads(requests)).toBe(before.count + 1));
}

async function readOnce(requests: Request[]) {
  await waitFor(() => expect([reviewReads(requests), countReads(requests)]).toEqual([1, 1]));
  return { review: 1, count: 1 };
}

describe("the Review page (adviser-portal-advice-records AR35)", () => {
  beforeEach(() => stubBrowser(pagePath));

  it("says that the customer is due, since when, and when the platform last looked, on the tab Advice", async () => {
    renderReview(adviceReviewRead({ lastDecisionAt: "2027-01-10T01:00:00Z" }));

    const summary = await section("Summary");
    expect(summary.getByText("Due for advice review")).toHaveAttribute("data-tone", "attention");
    expect(summary.getByText(`since ${formatInstant("2027-05-03T16:00:00Z")}`)).toBeInTheDocument();
    expect(
      summary.getByText(`The platform last looked at this customer's advice ${formatInstant("2027-05-05T16:00:00Z")}.`),
    ).toBeInTheDocument();
    expect(summary.getByText(`Last decision of no new advice ${formatInstant("2027-01-10T01:00:00Z")}.`)).toBeInTheDocument();
    expect(
      screen.getByText(
        "The platform looks at the advice of every customer once a day. A reason says that something changed or that a day came. It does not say that the advice is wrong, and it stops nothing.",
      ),
    ).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Advice" })).toHaveAttribute("aria-current", "page");
  });

  it("says so for a customer who is not due and whom the platform has not looked at", async () => {
    renderReview(nothingToReview);

    const summary = await section("Summary");
    expect(summary.getByText("Not due for advice review")).toBeInTheDocument();
    expect(summary.getByText("The platform has not looked at this customer's advice yet.")).toBeInTheDocument();
    expect((await section("Advice that is looked at")).getByText("No advice record of this customer is looked at.")).toBeInTheDocument();
    expect((await section("Risk profile")).getByText("No risk profile.")).toBeInTheDocument();
    expect((await section("Open reasons")).getByText("No open reason.")).toBeInTheDocument();
    expect(screen.queryByText(/^If you give the customer new advice/)).not.toBeInTheDocument();
  });

  it("lists the records that are looked at with their days, and the risk profile with its day", async () => {
    renderReview(
      adviceReviewRead({
        records: [
          { id: givenId, title: "Investing your savings for retirement", givenOn: "2026-12-29", lastReviewedOn: "2027-01-10", nextReviewOn: "2028-01-10" },
          { id: "r2", title: "A holiday fund", givenOn: "2026-11-02", lastReviewedOn: "2026-11-02", nextReviewOn: null },
        ],
      }),
    );

    const looked = await section("Advice that is looked at");
    const [head, first, second] = looked.getAllByRole("row");
    expect(within(head).getAllByRole("columnheader").map((cell) => cell.textContent)).toEqual([
      "Advice record",
      "Given on",
      "Last looked at",
      "Next review",
    ]);
    expect(cells(first)).toEqual(["Investing your savings for retirement", "2026-12-29", "2027-01-10", "2028-01-10"]);
    expect(within(first).getByRole("link")).toHaveAttribute("href", `${advicePath}/records/${givenId}`);
    expect(cells(second)).toEqual(["A holiday fund", "2026-11-02", "2026-11-02", "No day set"]);

    const risk = await section("Risk profile");
    expect(risk.getByRole("link", { name: "Growth, from the answers of 2026-12-23" })).toHaveAttribute(
      "href",
      `${advicePath}/risk-profile/assessments/${assessmentId}`,
    );
    expect(risk.getByText("To be asked again by 2029-12-23.")).toBeInTheDocument();
  });

  it("names no day for the risk profile of a firm that sets none", async () => {
    renderReview(adviceReviewRead({ riskProfile: { assessmentId, profile: "Growth", statedOn: "2026-12-23", reviewOn: null } }));

    expect((await section("Risk profile")).queryByText(/To be asked again/)).not.toBeInTheDocument();
  });

  it("shows each open reason in words with a link to what it is about, and Replace beside a reason about a record", async () => {
    const notInForce = accountReason({ id: "n1", kind: "AdviceNotInForce", adviceRecord: adviceReason().adviceRecord });
    renderReview(adviceReviewRead({ reasons: [adviceReason(), adviceHandReason(), accountReason(), suitedReason(), notInForce] }));

    const open = await section("Open reasons");
    const [, changed, byHand, withoutAdvice, suited, replaced] = open.getAllByRole("row");
    const replace = { name: "Replace with new advice" };
    expect(changed).toHaveTextContent("The fact find was changed after this advice");
    expect(within(changed).getByRole("link", { name: "Investing your savings for retirement" })).toHaveAttribute(
      "href",
      `${advicePath}/records/${givenId}`,
    );
    expect(within(changed).getByRole("link", replace)).toHaveAttribute("href", `${advicePath}/records/new?replaces=${givenId}`);
    expect(changed).toHaveTextContent(`${formatInstant("2027-05-03T16:00:00Z")} by the platform's check`);

    expect(byHand).toHaveTextContent("Sample data: an invented reason.");
    expect(byHand).toHaveTextContent("by Alex Adviser");
    expect(within(byHand).queryByRole("link")).not.toBeInTheDocument();

    expect(withoutAdvice).toHaveTextContent("This account follows Balanced, and nothing says which advice that follows.");
    expect(within(withoutAdvice).getByRole("link", { name: "Savings" })).toHaveAttribute("href", `/accounts/${savingsAccountId}/settings`);
    expect(within(withoutAdvice).queryByRole("link", replace)).not.toBeInTheDocument();

    expect(within(suited).getByRole("link", replace)).toBeInTheDocument();
    expect(within(suited).getByRole("link", { name: "Savings" })).toBeInTheDocument();
    // The record this one names is not in force, so nothing replaces it.
    expect(within(replaced).queryByRole("link", replace)).not.toBeInTheDocument();
    expect(
      open.getByText(
        "If you give the customer new advice, also advice to keep what they have, write an advice record that replaces the earlier one: giving it closes the reasons about the earlier advice. If an account should name other advice, link it on the account. If you looked and told the customer nothing new, record that below.",
      ),
    ).toBeInTheDocument();
  });

  it("sends Check now with no body and no question, and reads the page and the count again", async () => {
    const { requests } = renderReview(adviceReviewRead(), answers("check", () => new Response(null, { status: 204 })));

    const button = await screen.findByRole("button", { name: "Check now" });
    const before = await readOnce(requests);
    fireEvent.click(button);

    await waitFor(() => expect(requestsTo(requests, "POST", `${adviceReviewPath}/check`)).toHaveLength(1));
    expect(await requestsTo(requests, "POST", `${adviceReviewPath}/check`)[0].text()).toBe("");
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    await readAgain(requests, before);
  });

  it("shows the server's sentence when the check is refused", async () => {
    renderReview(adviceReviewRead(), answers("check", () => problem(403, { title: "Forbidden", detail: "Not yours to check." })));

    fireEvent.click(await screen.findByRole("button", { name: "Check now" }));
    expect(await screen.findByText("Not yours to check.")).toBeInTheDocument();
  });

  it("says that the review could not be read", async () => {
    renderReview(adviceReviewRead(), (request) => (request.url.endsWith(adviceReviewPath) ? json({ status: 500 }, 500) : undefined));

    expect(await screen.findByText("The review of the advice could not be read.")).toBeInTheDocument();
  });
});

describe("Raise a reason (adviser-portal-advice-records AR36)", () => {
  beforeEach(() => stubBrowser(pagePath));

  async function dialog() {
    fireEvent.click(await screen.findByRole("button", { name: "Raise a reason" }));
    return within(await screen.findByRole("dialog"));
  }

  it("asks for a note, sends it, and reads the page and the count again", async () => {
    const { requests } = renderReview(adviceReviewRead(), answers("reasons", created), adviser());

    const raise = await dialog();
    expect(raise.getByText("Say what you learned and why the advice should be looked at again.")).toBeInTheDocument();
    expect(raise.getByLabelText(noteLabel)).toHaveAttribute("maxlength", "1000");
    fireEvent.click(raise.getByRole("button", { name: "Raise a reason" }));
    expect(raise.getByText("Enter a note.")).toBeInTheDocument();
    const before = await readOnce(requests);
    fireEvent.change(raise.getByLabelText(noteLabel), { target: { value: "  Sample data: they sold the house.  " } });
    fireEvent.click(raise.getByRole("button", { name: "Raise a reason" }));

    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    expect(await sentBody(requests, "POST", `${adviceReviewPath}/reasons`)).toEqual({ note: "Sample data: they sold the house." });
    await readAgain(requests, before);
  });

  it("shows a 400 in the dialog and keeps the note", async () => {
    renderReview(
      adviceReviewRead(),
      answers("reasons", () => problem(400, { title: "Validation", errors: { Note: ["Write a note of at most 1,000 characters."] } })),
    );

    const raise = await dialog();
    fireEvent.change(raise.getByLabelText(noteLabel), { target: { value: "Sample data." } });
    fireEvent.click(raise.getByRole("button", { name: "Raise a reason" }));

    expect(await raise.findByText("Write a note of at most 1,000 characters.")).toBeInTheDocument();
    expect(raise.getByLabelText(noteLabel)).toHaveValue("Sample data.");
  });
});

describe("the form No new advice (adviser-portal-advice-records AR37)", () => {
  beforeEach(() => stubBrowser(pagePath));

  const record = { name: "Record no new advice" };

  it("lists the open reasons, all ticked, with the statement, and sends the ticked ones with the note", async () => {
    const { requests, store } = renderReview(adviceReviewRead(), answers("decisions", created));
    store.dispatch(adviceApi.endpoints.getFactFind.initiate(customerId));

    const form = await section("No new advice");
    const boxes = form.getAllByRole("checkbox");
    expect(boxes).toHaveLength(4);
    for (const box of boxes) {
      expect(box).toBeChecked();
    }
    expect(form.getByRole("checkbox", { name: "Sample data: an invented reason. Raised by Alex Adviser" })).toBeInTheDocument();
    expect(form.getByText(statement)).toBeInTheDocument();
    expect(form.getByText("What you looked at, and why no new advice follows.")).toBeInTheDocument();
    expect(form.getByLabelText(noteLabel)).toHaveAttribute("maxlength", "2000");

    const before = await readOnce(requests);
    await waitFor(() => expect(requestsTo(requests, "GET", factFindPath)).toHaveLength(1));
    fireEvent.click(form.getByRole("checkbox", { name: /^This account follows Balanced, and nothing says/ }));
    fireEvent.change(form.getByLabelText(noteLabel), { target: { value: " Sample data: nothing to change. " } });
    fireEvent.click(form.getByRole("button", record));

    await waitFor(() => expect(requestsTo(requests, "POST", `${adviceReviewPath}/decisions`)).toHaveLength(1));
    expect(await sentBody(requests, "POST", `${adviceReviewPath}/decisions`)).toEqual({
      reasons: [adviceReason().id, adviceHandReason().id, suitedReason().id],
      note: "Sample data: nothing to change.",
    });
    await readAgain(requests, before);
    await waitFor(() => expect(form.getByLabelText(noteLabel)).toHaveValue(""));
    // The decision keeps the working version of the fact find (R31), which its reads say.
    await waitFor(() => expect(requestsTo(requests, "GET", factFindPath)).toHaveLength(2));
  });

  it("does not tick an account on advice no longer in force, and says where that one is settled", async () => {
    const notInForce = accountReason({ id: "n1", kind: "AdviceNotInForce", adviceRecord: adviceReason().adviceRecord });
    const { requests } = renderReview(
      adviceReviewRead({ reasons: [adviceReason(), notInForce] }),
      answers("decisions", () =>
        problem(400, { title: "Validation", errors: { Reasons: ["An account that follows advice no longer in force."] } }),
      ),
    );

    const form = await section("No new advice");
    const [review, account] = form.getAllByRole("checkbox");
    expect(review).toBeChecked();
    expect(account).not.toBeChecked();
    expect(
      form.getByText(
        "An account that follows advice no longer in force is settled on the account: link it to advice in force, or say there why it follows none.",
      ),
    ).toBeInTheDocument();

    // A person may tick it: the link may read something else by now, and the server says when it does not.
    fireEvent.click(account);
    expect(account).toBeChecked();
    fireEvent.change(form.getByLabelText(noteLabel), { target: { value: "Sample data: nothing to change." } });
    fireEvent.click(form.getByRole("button", record));
    expect(await form.findByText("An account that follows advice no longer in force.")).toBeInTheDocument();
    expect(await sentBody(requests, "POST", `${adviceReviewPath}/decisions`)).toEqual({
      reasons: [adviceReason().id, "n1"],
      note: "Sample data: nothing to change.",
    });
  });

  it("says nothing about accounts while no such reason is open", async () => {
    renderReview();

    expect((await section("No new advice")).queryByText(/is settled on the account/)).not.toBeInTheDocument();
  });

  it("asks for the note before it sends", async () => {
    const { requests } = renderReview();

    const form = await section("No new advice");
    fireEvent.click(form.getByRole("button", record));

    expect(form.getByText("Enter a note.")).toBeInTheDocument();
    expect(requests.filter((request) => request.method === "POST")).toEqual([]);
  });

  it("has no list with no open reason, and says what recording a review does", async () => {
    const { requests } = renderReview(adviceNotDue(), answers("decisions", created));

    const form = await section("No new advice");
    expect(
      form.getByText(
        "No reason is open. You can still record that you looked at this customer's advice; the next review then counts from today.",
      ),
    ).toBeInTheDocument();
    expect(form.queryByRole("checkbox")).not.toBeInTheDocument();
    fireEvent.change(form.getByLabelText(noteLabel), { target: { value: "Sample data: a yearly meeting." } });
    fireEvent.click(form.getByRole("button", record));

    await waitFor(() => expect(requestsTo(requests, "POST", `${adviceReviewPath}/decisions`)).toHaveLength(1));
    expect(await sentBody(requests, "POST", `${adviceReviewPath}/decisions`)).toEqual({
      reasons: [],
      note: "Sample data: a yearly meeting.",
    });
  });

  it("is not shown for a customer with no reason and no advice that is looked at", async () => {
    renderReview(nothingToReview);

    await section("Summary");
    expect(screen.queryByRole("heading", { name: "No new advice" })).not.toBeInTheDocument();
  });

  it("names at most 50 reasons", async () => {
    const reasons = Array.from({ length: 52 }, (_, index) => adviceHandReason({ id: `r${index}`, note: `Sample ${index}.` }));
    renderReview(adviceReviewRead({ reasons }));

    const boxes = (await section("No new advice")).getAllByRole("checkbox");
    expect(boxes.filter((box) => (box as HTMLInputElement).checked)).toHaveLength(50);
    expect(boxes[51]).toBeDisabled();
  });

  it("shows a 400 at the field it is about", async () => {
    renderReview(
      adviceReviewRead(),
      answers("decisions", () =>
        problem(400, {
          title: "Validation",
          errors: { Reasons: ["Reasons must name open advice review reasons of this customer."], Note: ["A note of the server."] },
        }),
      ),
    );

    const form = await section("No new advice");
    fireEvent.change(form.getByLabelText(noteLabel), { target: { value: "Sample data." } });
    fireEvent.click(form.getByRole("button", record));

    expect(await form.findByText("Reasons must name open advice review reasons of this customer.")).toBeInTheDocument();
    expect(form.getByText("A note of the server.")).toBeInTheDocument();
    expect(form.getByLabelText(noteLabel)).toHaveValue("Sample data.");
  });

  it("says after a 409 that the fact find was changed, keeps the note and reads the page again", async () => {
    const { requests } = renderReview(
      adviceReviewRead(),
      answers("decisions", () => problem(409, { title: "Conflict", code: "stale_row_version" })),
    );

    const form = await section("No new advice");
    const before = await readOnce(requests);
    fireEvent.change(form.getByLabelText(noteLabel), { target: { value: "Sample data." } });
    fireEvent.click(form.getByRole("button", record));

    expect(await form.findByText("The fact find was changed a moment ago. Read it and try again.")).toBeInTheDocument();
    expect(form.getByLabelText(noteLabel)).toHaveValue("Sample data.");
    await readAgain(requests, before);
  });
});

describe("what stays on the Review page, and who may act (adviser-portal-advice-records AR38)", () => {
  beforeEach(() => stubBrowser(pagePath));

  const lists: Handler = (request) => {
    const path = new URL(request.url).pathname;
    if (path === `/api${adviceReviewPath}/decisions`) {
      return page([noNewAdvice(), noNewAdvice({ id: "d2", reasons: [], factFindVersion: null, assessment: null })], 30);
    }
    if (path === `/api${adviceReviewPath}/reasons`) {
      return page(
        [
          adviceReason({
            status: "Closed",
            closed: { how: "NewAdvice", by: alex, at: "2027-05-18T01:10:00Z", adviceRecord: { id: "r2", title: "A new plan" }, decision: null },
          }),
        ],
        30,
      );
    }
    return undefined;
  };

  it("shows a ComplianceOfficer the page and none of the three actions", async () => {
    const { requests } = renderReview(adviceReviewRead(), lists, officer());

    expect((await section("Open reasons")).getAllByRole("row")).toHaveLength(5);
    for (const name of ["Check now", "Raise a reason", "Record no new advice"]) {
      expect(screen.queryByRole("button", { name })).not.toBeInTheDocument();
    }
    expect(screen.queryByRole("heading", { name: "No new advice" })).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Replace with new advice" })).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Show past decisions" }));
    expect(await screen.findAllByText("Sample data: an invented review.")).toHaveLength(2);
    expect(requests.filter((request) => request.method !== "GET")).toEqual([]);
  });

  it("opens the past decisions on demand, with what each kept, and pages them", async () => {
    const { requests } = renderReview(adviceReviewRead(), lists);

    const past = await section("Past decisions");
    expect(requestsTo(requests, "GET", `${adviceReviewPath}/decisions`)).toHaveLength(0);
    fireEvent.click(past.getByRole("button", { name: "Show past decisions" }));

    await past.findByRole("table");
    const [head, first, second] = past.getAllByRole("row");
    expect(within(head).getAllByRole("columnheader").map((cell) => cell.textContent)).toEqual([
      "When",
      "By",
      "Note",
      "Reasons closed",
      "What it kept",
    ]);
    expect(cells(first).slice(0, 4)).toEqual([formatInstant("2027-05-18T01:10:00Z"), "Alex Adviser", "Sample data: an invented review.", "2"]);
    expect(within(first).getByRole("link", { name: "Fact find: version 2" })).toHaveAttribute("href", `${advicePath}/fact-find/versions/2`);
    expect(within(first).getByRole("link", { name: "Risk profile" })).toHaveAttribute(
      "href",
      `${advicePath}/risk-profile/assessments/${assessmentId}`,
    );
    expect(cells(second).slice(3)).toEqual(["0", "No fact find. No risk profile."]);

    fireEvent.click(past.getByRole("button", { name: "Next" }));
    await waitFor(() => {
      const last = requestsTo(requests, "GET", `${adviceReviewPath}/decisions`).at(-1)!;
      expect(new URL(last.url).search).toBe("?page=2&pageSize=20");
    });
  });

  it("opens the closed reasons on demand, with how each was closed, and pages them", async () => {
    const { requests } = renderReview(adviceReviewRead(), lists);

    const closed = await section("Closed reasons");
    expect(requestsTo(requests, "GET", `${adviceReviewPath}/reasons`)).toHaveLength(0);
    fireEvent.click(closed.getByRole("button", { name: "Show closed reasons" }));

    await closed.findByRole("table");
    const [, row] = closed.getAllByRole("row");
    expect(row).toHaveTextContent("Closed by new advice: A new plan, given by Alex Adviser");
    expect(new URL(requestsTo(requests, "GET", `${adviceReviewPath}/reasons`)[0].url).search).toBe("?status=Closed&page=1&pageSize=20");

    fireEvent.click(closed.getByRole("button", { name: "Next" }));
    await waitFor(() => {
      const last = requestsTo(requests, "GET", `${adviceReviewPath}/reasons`).at(-1)!;
      expect(new URL(last.url).search).toBe("?status=Closed&page=2&pageSize=20");
    });
  });

  it("opens with the past decisions for a link of a reason that a decision closed", async () => {
    renderReview(adviceNotDue(), lists, admin(), `${pagePath}?decisions=open`);

    expect(await screen.findAllByText("Sample data: an invented review.")).toHaveLength(2);
  });

  it("says so when nothing was decided or closed", async () => {
    renderReview(adviceNotDue(), (request) =>
      /\/advice-review\/(decisions|reasons)$/.test(new URL(request.url).pathname) ? page([]) : undefined,
    );

    fireEvent.click(await screen.findByRole("button", { name: "Show past decisions" }));
    fireEvent.click(screen.getByRole("button", { name: "Show closed reasons" }));
    expect(await screen.findByText("No decision yet.")).toBeInTheDocument();
    expect(await screen.findByText("No closed reason.")).toBeInTheDocument();
  });

  it("links a reason that a decision closed to the past decisions, and opens them on the page itself", async () => {
    renderReview(adviceNotDue(), (request) => {
      const path = new URL(request.url).pathname;
      if (path === `/api${adviceReviewPath}/reasons`) {
        return page([
          adviceHandReason({
            status: "Closed",
            closed: { how: "Decision", by: alex, at: "2027-05-18T01:10:00Z", adviceRecord: null, decision: adviceDecisionId },
          }),
        ]);
      }
      return lists(request);
    });

    fireEvent.click(await screen.findByRole("button", { name: "Show closed reasons" }));
    fireEvent.click(await screen.findByRole("link", { name: "Closed by Alex Adviser: no new advice" }));
    expect(await screen.findAllByText("Sample data: an invented review.")).toHaveLength(2);
  });
});
