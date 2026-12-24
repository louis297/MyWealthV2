import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import {
  admin,
  adviceWorld,
  advicePath,
  assessment,
  assessmentId,
  customerId,
  factFindPath,
  renderAdvice,
  riskProfilePath,
} from "@/test/advice";
import { accountPageRoute } from "@/test/accountPage";
import { adviceReviewRead } from "@/test/adviceReview";
import { accepted, givenId, givenRecord, openId, openRecord, recordReads, recordRoute, recordWorld, savingsAccountId } from "@/test/adviceRecords";
import { chooseOption } from "@/test/chooseOption";
import { customerRoutes, renderPortal } from "@/test/dueDiligence";
import { json, problem, requestsTo, stubBrowser } from "@/test/fees";

const savedByAnother = /^Someone saved this while you were writing/;

/** adviser-portal-due-diligence "What stays in the browser", for a fact find and an assessment (AV16). */
describe("what stays in the browser of the tab Advice (adviser-portal-advice AV16)", () => {
  const consoleCalls: unknown[][] = [];

  beforeEach(() => {
    stubBrowser(advicePath);
    localStorage.clear();
    consoleCalls.length = 0;
    for (const method of ["log", "info", "warn", "error", "debug"] as const) {
      vi.spyOn(console, method).mockImplementation((...args: unknown[]) => {
        consoleCalls.push(args);
      });
    }
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  /** Everything the browser holds after a page: the storages, the cookies, the address and the console. */
  function keptBy(router: { state: { location: { pathname: string; search: string; hash: string } } }) {
    return [
      ...Object.keys(localStorage).map((key) => `${key}=${localStorage.getItem(key)}`),
      ...Object.keys(sessionStorage).map((key) => `${key}=${sessionStorage.getItem(key)}`),
      document.cookie,
      `${router.state.location.pathname}${router.state.location.search}${router.state.location.hash}`,
      JSON.stringify(consoleCalls),
    ].join("\n");
  }

  it("keeps no fact, answer, reason or note in storage, the address, a cookie, the console or the title", async () => {
    const title = document.title;
    const typedFact = "Sold a bach in Taupō last winter.";
    const typedNote = "Answered with her sister beside her.";
    const typedReason = "Asked for less movement than that.";
    const typedWithdrawal = "Recorded for her brother by mistake.";
    const { router } = renderAdvice(admin(), advicePath, adviceWorld(), (request) => {
      const path = new URL(request.url).pathname;
      if (request.method === "PUT") {
        return problem(409, { title: "Conflict", code: "stale_row_version" });
      }
      if (path.endsWith("/preview")) {
        return json({ version: 3, score: 3, scoreProfile: "Growth", ceiling: null, ceilingFrom: [], workedOutProfile: "Defensive" });
      }
      return request.method === "POST" ? problem(400, { title: "Validation", errors: { Status: ["Refused."] } }) : undefined;
    });

    await screen.findByText("Every part holds something.");
    await router.navigate(`${advicePath}/fact-find/edit`);
    const situation = await screen.findByLabelText("Anything else about their situation", {}, { timeout: 5000 });
    fireEvent.change(situation, { target: { value: typedFact } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));
    await screen.findByText(savedByAnother);

    await router.navigate(`${advicePath}/risk-profile/new`);
    fireEvent.click(await screen.findByRole("radio", { name: "That its value does not go down" }));
    fireEvent.click(screen.getByRole("radio", { name: "In 10 years or more" }));
    fireEvent.change(screen.getByLabelText("Anything else that was said"), { target: { value: typedNote } });
    fireEvent.click(screen.getByRole("button", { name: "Work out" }));
    await chooseOption("The profile you set", "Growth");
    fireEvent.change(await screen.findByLabelText("Why you set another profile"), { target: { value: typedReason } });
    fireEvent.click(screen.getByRole("button", { name: "Record" }));
    await screen.findByText("Refused.");

    await router.navigate(`${advicePath}/risk-profile/assessments/${assessmentId}`);
    fireEvent.click(await screen.findByRole("button", { name: "Withdraw" }));
    fireEvent.change(await screen.findByLabelText("Note"), { target: { value: typedWithdrawal } });
    fireEvent.click(screen.getAllByRole("button", { name: "Withdraw" }).at(-1)!);
    await screen.findByText("Refused.");

    const kept = keptBy(router);
    const read = assessment();
    for (const value of [typedFact, typedNote, typedReason, typedWithdrawal, "Salary", "95000", read.reason!, read.note!, "In 3 to 5 years"]) {
      expect(kept).not.toContain(value);
    }
    expect(document.title).toBe(title);
  });

  it("keeps nothing that was chosen when the form of an assessment is left", async () => {
    const { router } = renderAdvice(admin(), `${advicePath}/risk-profile/new`);

    fireEvent.click(await screen.findByRole("radio", { name: "That its value does not go down" }));
    fireEvent.click(screen.getByRole("button", { name: "Cancel" }));
    await waitFor(() => expect(router.state.location.pathname).toBe(advicePath));
    await router.navigate(`${advicePath}/risk-profile/new`);

    expect(await screen.findByRole("radio", { name: "That its value does not go down" })).not.toBeChecked();
  });

  it("reads the tab again when it is opened again (DB5)", async () => {
    const { router, requests } = renderAdvice(admin());

    await screen.findByText("Every part holds something.");
    await router.navigate(`/customers/${customerId}`);
    await screen.findByRole("heading", { name: "Accounts" });
    await router.navigate(advicePath);

    await waitFor(() => expect(requestsTo(requests, "GET", factFindPath)).toHaveLength(2));
    await waitFor(() => expect(requestsTo(requests, "GET", riskProfilePath)).toHaveLength(2));
  });

  it("keeps no text of an advice record, a decision, a withdrawal or an advice note (adviser-portal-advice-records AR23)", async () => {
    const title = document.title;
    const typed = {
      reasons: "Money for a boat in Nelson.",
      understanding: "She drew the fall on paper.",
      withdrawal: "Given to her cousin by mistake.",
      note: "Agreed over lunch on Tuesday.",
      reviewReason: "Their brother wants a share of it.",
      noNewAdvice: "Went through it at their kitchen table.",
    };
    const account = { id: savingsAccountId, customerId, customerName: "Tan Wei", name: "Savings", type: "Brokerage", custodyMode: "Custodial", currency: "NZD", status: "Open", isActive: true, cashBalance: 0, reservedCash: 0, availableCash: 0, withdrawableCash: 0, rowVersion: "AAAA", closure: null, depositReference: null };
    const reads = recordReads(
      recordWorld([openRecord(), givenRecord({ decision: accepted, decisions: [accepted] })], { review: adviceReviewRead() }),
    );
    const { router } = renderPortal(admin(), [...customerRoutes, accountPageRoute], recordRoute(openId, "/edit"), (request) => {
      const path = new URL(request.url).pathname.replace(/^\/api/, "");
      if (request.method === "PUT") {
        return problem(409, { title: "Conflict", code: "stale_row_version" });
      }
      if (request.method === "POST") {
        return problem(400, { title: "Validation", errors: { Other: ["Refused."] } });
      }
      if (path === `/accounts/${savingsAccountId}`) {
        return json(account);
      }
      if (path === `/accounts/${savingsAccountId}/portfolio`) {
        return json({ accountId: savingsAccountId, portfolioId: "x", status: "Active", rebalance: null });
      }
      return reads(request);
    });

    fireEvent.change(await screen.findByLabelText("Why"), { target: { value: typed.reasons } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));
    await screen.findByText(savedByAnother);

    await router.navigate(recordRoute(givenId));
    fireEvent.click(await screen.findByRole("button", { name: "Record the customer's decision" }));
    const decision = within(await screen.findByRole("dialog"));
    fireEvent.change(decision.getByLabelText("What you did to check that they understood"), { target: { value: typed.understanding } });
    fireEvent.click(decision.getByRole("button", { name: "Record" }));
    await decision.findByText("Refused.");
    fireEvent.click(decision.getByRole("button", { name: "Cancel" }));
    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    // What was typed in a dialog is gone with it.
    fireEvent.click(screen.getByRole("button", { name: "Record the customer's decision" }));
    expect(within(await screen.findByRole("dialog")).getByLabelText("What you did to check that they understood")).toHaveValue("");
    fireEvent.click(screen.getByRole("button", { name: "Cancel" }));
    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    fireEvent.click(screen.getByRole("button", { name: "Withdraw" }));
    const withdrawal = within(await screen.findByRole("dialog"));
    fireEvent.change(withdrawal.getByLabelText("Note"), { target: { value: typed.withdrawal } });
    fireEvent.click(withdrawal.getByRole("button", { name: "Withdraw" }));
    await screen.findByText("Refused.");

    await router.navigate(`/accounts/${savingsAccountId}/settings`);
    fireEvent.click(await screen.findByRole("button", { name: "Link advice" }));
    const link = within(await screen.findByRole("dialog"));
    fireEvent.change(link.getByLabelText("Note"), { target: { value: typed.note } });
    fireEvent.click(link.getByRole("button", { name: "Link" }));
    await link.findByText("Refused.");

    // The two notes of the review of advice (advice-review R51).
    await router.navigate(`${advicePath}/review`);
    fireEvent.click(await screen.findByRole("button", { name: "Raise a reason" }));
    const raise = within(await screen.findByRole("dialog"));
    fireEvent.change(raise.getByLabelText("Note"), { target: { value: typed.reviewReason } });
    fireEvent.click(raise.getByRole("button", { name: "Raise a reason" }));
    await screen.findByText("Refused.");
    fireEvent.change(screen.getByLabelText("Note"), { target: { value: typed.noNewAdvice } });
    fireEvent.click(screen.getByRole("button", { name: "Record no new advice" }));
    await waitFor(() => expect(screen.getAllByText("Refused.")).toHaveLength(2));

    const kept = keptBy(router);
    const read = givenRecord();
    for (const value of [...Object.values(typed), read.title, read.scope!.text!, read.recommendations[0].reasons!, read.conduct!.conflicts!, accepted.understanding!]) {
      expect(kept).not.toContain(value);
    }
    expect(document.title).toBe(title);
  });
});
