import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { appRoutes } from "@/app/router";
import type { AdviceReviewRead } from "@/features/adviceReview/adviceReviewApi";
import { formatInstant } from "@/shared/time/instant";
import { accountPageRoute } from "@/test/accountPage";
import { admin, advicePath, adviceReviewPath, adviser, customerId, nothingToReview, officer } from "@/test/advice";
import {
  givenId,
  givenRecord,
  growthId,
  openId,
  openRecord,
  recordReads,
  recordRoute,
  recordWorld,
  renderRecords,
  savingsAccountId,
  withdrawnRecord,
  withdrawnRecordId,
} from "@/test/adviceRecords";
import { accountReason, adviceHandReason, adviceNotDue, adviceReason, adviceReviewRead, suitedReason } from "@/test/adviceReview";
import * as officerWorld from "@/test/complianceOfficer";
import { chooseOption } from "@/test/chooseOption";
import { renderPortal } from "@/test/dueDiligence";
import { json, requestsTo, stubBrowser } from "@/test/fees";

// adviser-portal-advice-records "The review of advice": what the other pages say of it (AR34, AR39, AR40).

const reviewPage = `${advicePath}/review`;
const earlier = { id: givenId, title: "Investing your savings for retirement", givenOn: "2026-12-29" };

describe("the line of the review on the tab Advice (AR34)", () => {
  beforeEach(() => stubBrowser(advicePath));

  const renderTab = (review: AdviceReviewRead, me = admin()) => renderRecords(me, advicePath, recordWorld([givenRecord()], { review }));

  it("says above the sections that the customer is due, in the tone attention, with a link", async () => {
    renderTab(adviceReviewRead());

    const line = await screen.findByText(`Due for advice review since ${formatInstant("2027-05-03T16:00:00Z")}: 4 open reasons.`);
    expect(line).toHaveAttribute("data-tone", "attention");
    expect(screen.getByRole("link", { name: "Review" })).toHaveAttribute("href", reviewPage);
    const first = await screen.findByRole("heading", { name: "Fact find" });
    expect(line.compareDocumentPosition(first) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it("counts one reason as one", async () => {
    renderTab(adviceReviewRead({ reasons: [adviceReason()] }));

    expect(await screen.findByText(/: 1 open reason\.$/)).toBeInTheDocument();
  });

  it("says to a ComplianceOfficer too that the customer is not due, with the link and no tone", async () => {
    renderTab(adviceNotDue(), officer());

    const line = await screen.findByText("Not due for advice review.");
    expect(line).not.toHaveAttribute("data-tone", "attention");
    expect(screen.getByRole("link", { name: "Review" })).toHaveAttribute("href", reviewPage);
  });
});

describe("the review on the page of an advice record (AR39)", () => {
  beforeEach(() => stubBrowser(recordRoute(givenId)));

  const renderRecord = (review: AdviceReviewRead, record = givenRecord()) =>
    renderRecords(admin(), recordRoute(record.id), recordWorld([record], { review }));

  it("says when the record was last looked at and its next day, with the open reasons about it and no other", async () => {
    renderRecord(adviceReviewRead());

    const part = within((await screen.findByRole("heading", { name: "Review" })).parentElement!);
    expect(part.getByText("Last looked at 2026-12-29. Next review on 2027-12-29.")).toBeInTheDocument();
    expect(part.getAllByRole("listitem").map((item) => item.textContent)).toEqual([
      "The fact find was changed after this advice: the advice rests on version 1, and the fact find is at version 2.",
      "Your firm now states Balanced for Growth, Aggressive. When this advice was given it stated it for Balanced.",
    ]);
    expect(part.getByRole("link", { name: "Review of the advice" })).toHaveAttribute("href", reviewPage);
  });

  it("leaves the second sentence out while there is no day, and the list with no reason", async () => {
    renderRecord(adviceNotDue({ records: [{ ...earlier, lastReviewedOn: "2027-01-10", nextReviewOn: null }] }));

    const part = within((await screen.findByRole("heading", { name: "Review" })).parentElement!);
    expect(part.getByText("Last looked at 2027-01-10.")).toBeInTheDocument();
    expect(part.queryByRole("list")).not.toBeInTheDocument();
  });

  it("shows nothing of a review for a record that is not looked at, and asks for none for a withdrawn one", async () => {
    const { requests, router } = renderRecords(
      admin(),
      recordRoute(givenId),
      recordWorld([givenRecord(), withdrawnRecord()], { review: nothingToReview }),
    );

    await waitFor(() => expect(requestsTo(requests, "GET", adviceReviewPath)).toHaveLength(1));
    await screen.findByRole("heading", { name: earlier.title });
    expect(screen.queryByRole("heading", { name: "Review" })).not.toBeInTheDocument();
    await router.navigate(recordRoute(withdrawnRecordId));
    await screen.findByText(/^Withdrawn .* by /);
    expect(screen.queryByRole("heading", { name: "Review" })).not.toBeInTheDocument();
    expect(requestsTo(requests, "GET", adviceReviewPath)).toHaveLength(1);
  });
});

describe("what a give closes (AR39)", () => {
  beforeEach(() => stubBrowser(advicePath));

  const closes = (count: string) => `Giving this record closes ${count}.`;

  async function giveDialog(review: AdviceReviewRead, record = openRecord({ replaces: earlier })) {
    const rendered = renderRecords(adviser(), recordRoute(openId), recordWorld([record], { review }));
    fireEvent.click(await screen.findByRole("button", { name: "Give" }));
    return { ...rendered, dialog: within(await screen.findByRole("dialog")) };
  }

  it("says in the dialog Give how many reasons go: those about the earlier record and about the customer", async () => {
    const { dialog } = await giveDialog(adviceReviewRead());

    // The fact find and the suited profiles are about the earlier record, the note is about the customer; the account stays.
    expect(await dialog.findByText(closes("3 open review reasons"))).toBeInTheDocument();
    expect(dialog.getByRole("link", { name: "Review of the advice" })).toHaveAttribute("href", reviewPage);
  });

  it("counts for a record that replaces nothing the reasons about the customer alone", async () => {
    const { dialog } = await giveDialog(adviceReviewRead(), openRecord({ replaces: null }));

    expect(await dialog.findByText(closes("1 open review reason"))).toBeInTheDocument();
  });

  it("does not count an account whose advice is no longer in force, which only names the record", async () => {
    const notInForce = accountReason({ kind: "AdviceNotInForce", adviceRecord: earlier });
    const { dialog, requests } = await giveDialog(adviceReviewRead({ reasons: [notInForce] }));

    await waitFor(() => expect(requestsTo(requests, "GET", adviceReviewPath).length).toBeGreaterThan(0));
    await dialog.findByLabelText("Given to the customer on");
    expect(dialog.queryByText(/^Giving this record closes/)).not.toBeInTheDocument();
  });

  it("says it in the form of a record, by the record it replaces as it is chosen", async () => {
    renderRecords(adviser(), `${advicePath}/records/new?replaces=${givenId}`, recordWorld([givenRecord()], { review: adviceReviewRead() }));

    expect(await screen.findByText(closes("3 open review reasons"), {}, { timeout: 5000 })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Review of the advice" })).toHaveAttribute("href", reviewPage);
    await chooseOption("Replaces", "Nothing");
    expect(await screen.findByText(closes("1 open review reason"))).toBeInTheDocument();
  });

  it("says nothing in the form when a give closes nothing", async () => {
    const { requests } = renderRecords(
      adviser(),
      `${advicePath}/records/new`,
      recordWorld([givenRecord()], { review: adviceReviewRead({ reasons: [accountReason()] }) }),
    );

    await screen.findByLabelText("Title", {}, { timeout: 5000 });
    await waitFor(() => expect(requestsTo(requests, "GET", adviceReviewPath)).toHaveLength(1));
    expect(screen.queryByText(/^Giving this record closes/)).not.toBeInTheDocument();
  });
});

describe("the reasons about the assignment of an account (AR40)", () => {
  const elsewhere = accountReason({ id: "x1", account: { id: "other", name: "Travel" } });
  const words = [
    "This account follows Balanced, and nothing says which advice that follows.",
    "Your firm now states Balanced for Growth, Aggressive. When this advice was given it stated it for Balanced.",
  ];

  const itemsUnder = (label: string) =>
    within(screen.getByRole("list", { name: label }))
      .getAllByRole("listitem")
      .map((item) => item.textContent);

  it("shows each open reason about it under the advice link of the section Portfolio, and no other", async () => {
    stubBrowser(`/accounts/${savingsAccountId}/settings`);
    const review = adviceReviewRead({ reasons: [adviceReason(), adviceHandReason(), accountReason(), suitedReason(), elsewhere] });
    const reads = recordReads(recordWorld([givenRecord()], { review }));
    const account = {
      id: savingsAccountId,
      customerId,
      customerName: "Jordan Lee",
      name: "Savings",
      type: "Brokerage",
      custodyMode: "Custodial",
      currency: "NZD",
      status: "Open",
      isActive: true,
      cashBalance: 0,
      reservedCash: 0,
      availableCash: 0,
      withdrawableCash: 0,
      rowVersion: "AAAA",
      closure: null,
      depositReference: null,
      valuedThrough: null,
    };
    const none = { status: "NoAdvice", recommendation: null, adviceRecord: null, note: null, linkedBy: null, linkedAt: null };
    renderPortal(admin(), [accountPageRoute], `/accounts/${savingsAccountId}/settings`, (request) => {
      const path = new URL(request.url).pathname.replace(/^\/api/, "");
      if (path === `/accounts/${savingsAccountId}`) {
        return json(account);
      }
      return path === `/accounts/${savingsAccountId}/portfolio`
        ? json({ accountId: savingsAccountId, portfolioId: growthId, status: "Active", rebalance: null, advice: none })
        : reads(request);
    });

    const link = await screen.findByText("No advice named.");
    const list = await screen.findByRole("list", { name: "Open review reasons" });
    expect(itemsUnder("Open review reasons")).toEqual(words);
    expect(link.compareDocumentPosition(list) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(screen.getByRole("link", { name: "Review of the advice" })).toHaveAttribute("href", reviewPage);
  });

  it("asks for no review of an account that follows no portfolio", async () => {
    stubBrowser(`/accounts/${savingsAccountId}/settings`);
    const reads = officerWorld.signedIn(officerWorld.officer());
    const { requests } = renderPortal(admin(), [accountPageRoute], `/accounts/${officerWorld.custodialId}/settings`, (request) =>
      request.url.endsWith("/portfolio") ? json({ status: 404 }, 404) : reads(request),
    );

    await screen.findByRole("heading", { name: "Portfolio" });
    expect(requestsTo(requests, "GET", adviceReviewPath)).toHaveLength(0);
  });

  it("shows them to a ComplianceOfficer in the block Portfolio and advice", async () => {
    sessionStorage.clear();
    localStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
    const me = officerWorld.officer();
    const reads = officerWorld.signedIn(me);
    const account = { id: officerWorld.custodialId, name: "Savings" };
    renderPortal(me, appRoutes, `/accounts/${officerWorld.custodialId}/holdings`, (request) =>
      new URL(request.url).pathname === `/api/users/customers/${officerWorld.customerId}/advice-review`
        ? json(adviceReviewRead({ reasons: [accountReason({ account }), suitedReason({ account }), elsewhere] }))
        : reads(request),
    );

    await screen.findByRole("list", { name: "Open review reasons" }, { timeout: 5000 });
    expect(itemsUnder("Open review reasons")).toEqual(words);
  });
});
