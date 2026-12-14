import { screen, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import {
  admin,
  adviserMe,
  approvalForAdviser,
  approvedWithChange,
  customerId,
  evidence,
  passport,
  renderDueDiligence,
  submissionItem,
  verification,
  verificationId,
  world,
} from "@/test/dueDiligence";
import { stubBrowser } from "@/test/fees";

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return { ...actual, startLogin: vi.fn() };
});

const path = (number: number) => `/customers/${customerId}/due-diligence/submissions/${number}`;

describe("one submission (adviser-portal-due-diligence DD21, DD8, DD1)", () => {
  beforeEach(() => {
    stubBrowser(path(1));
  });

  it("shows the submission as it was, under the header with the tab Due diligence current", async () => {
    renderDueDiligence(admin(), path(1), world({ record: approvedWithChange("InPreparation"), items: [submissionItem()] }));

    expect(await screen.findByRole("heading", { name: "Submission 1" })).toBeInTheDocument();
    expect(screen.getByRole("heading", { level: 1, name: "Jordan Lee" })).toBeInTheDocument();
    const nav = screen.getByRole("navigation", { name: "Customer pages" });
    expect(within(nav).getByRole("link", { name: "Due diligence" })).toHaveAttribute("aria-current", "page");

    expect(screen.getAllByText("Approved")[0]).toHaveAttribute("data-tone", "done");
    expect(screen.getByText("Submitted by Alex Adviser on 2026-12-16 16:00")).toBeInTheDocument();
    expect(screen.getByText("Approved by Taylor Admin on 2026-12-17 14:20")).toBeInTheDocument();
    expect(screen.getByText("Risk rating: Low")).toBeInTheDocument();
    const particulars = screen.getByRole("heading", { name: "Particulars" }).closest("section") as HTMLElement;
    expect(within(particulars).getByText("Jordan Mere Lee")).toBeInTheDocument();
    expect(within(particulars).queryByText(/verified by/)).not.toBeInTheDocument();
    expect(within(particulars).queryByText("Not verified")).not.toBeInTheDocument();
    expect(screen.getByText("Savings for retirement in a managed portfolio.")).toBeInTheDocument();
    // No action: the buttons are those of the header of the customer page.
    expect(screen.getAllByRole("button").map((button) => button.getAttribute("aria-label") ?? button.textContent)).toEqual([
      "Disable",
      "Copy id",
    ]);
  });

  it("shows the verifications it rests on in their state of today", async () => {
    renderDueDiligence(
      admin(),
      path(1),
      world({
        items: [submissionItem()],
        evidence: evidence(
          [passport()],
          [
            verification({ withdrawn: { by: { id: "x", name: "Taylor Admin" }, at: "2026-12-18T00:00:00Z", reason: "Wrong Customer." } }),
            verification({ id: "7e700000-0000-0000-0000-000000000009", verifiedOn: "2026-12-19" }),
          ],
        ),
      }),
    );

    const restsOn = (await screen.findByRole("heading", { name: "It rests on" })).closest("section") as HTMLElement;
    expect(within(restsOn).getByText("Withdrawn by Taylor Admin on 2026-12-18 13:00: Wrong Customer.")).toBeInTheDocument();
    expect(within(restsOn).queryByText("2026-12-19")).not.toBeInTheDocument();
    expect(verificationId).toBe(submissionItem().restsOn[0]);
  });

  it("leaves the rating, its reason and the note out for an Adviser", async () => {
    renderDueDiligence(adviserMe(), path(1), world({ items: [submissionItem({ decision: approvalForAdviser })] }));

    await screen.findByRole("heading", { name: "Submission 1" });
    expect(screen.getByText("Approved by Taylor Admin on 2026-12-17 14:20")).toBeInTheDocument();
    expect(screen.queryByText(/Risk rating/)).not.toBeInTheDocument();
    expect(screen.queryByText(/Reason for the rating/)).not.toBeInTheDocument();
  });

  it("says a discarded submission was discarded and shows no block", async () => {
    renderDueDiligence(
      admin(),
      path(2),
      world({
        items: [
          submissionItem({
            number: 2,
            status: "Discarded",
            submittedBy: null,
            submittedAt: null,
            decision: null,
            discarded: { by: { id: "x", name: "Alex Adviser" }, at: "2026-12-19T00:00:00Z" },
          }),
        ],
      }),
    );

    expect(await screen.findByText("This submission was discarded. What it held was not kept.")).toBeInTheDocument();
    expect(screen.getByText("Discarded by Alex Adviser on 2026-12-19 13:00")).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Particulars" })).not.toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "It rests on" })).not.toBeInTheDocument();
  });

  it("shows Not found under the header for a number the record does not have", async () => {
    renderDueDiligence(admin(), path(7), world({ items: [submissionItem()] }));

    expect(await screen.findByText("Not found")).toBeInTheDocument();
    expect(screen.getByRole("heading", { level: 1, name: "Jordan Lee" })).toBeInTheDocument();
  });
});
