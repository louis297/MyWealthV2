import { fireEvent, screen, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import {
  admin,
  adviserMe,
  approved,
  bankAccountId,
  customerId,
  decisionId,
  handReason,
  hitId,
  morgan,
  noUpdateDecision,
  notApprovedReview,
  passportId,
  renderDueDiligence,
  reviewRead,
  reviewReason,
  sent,
  taylor,
  verificationId,
  world,
} from "@/test/dueDiligence";
import { feeUser, stubBrowser } from "@/test/fees";

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return { ...actual, startLogin: vi.fn() };
});

// adviser-portal-due-diligence-review "The Review page" (RV6, RV8, RV11, RV12), with the review read of
// due-diligence-review §8.1: a record that is not approved, one that is not due, one with a reason of each kind, and
// one that is due for a reason the caller may not read.

const tabPath = `/customers/${customerId}/due-diligence`;
const pagePath = `${tabPath}/review`;
const dd = `/users/customers/${customerId}/due-diligence`;

const officer = () => feeUser({ id: "44444444-4444-4444-4444-444444444444", name: "Morgan Reid", role: "complianceOfficer" });

function section(title: string) {
  return screen.getByRole("heading", { name: title }).closest("section") as HTMLElement;
}

/** The row of the open reasons table that holds `text`. */
function reasonRow(text: string | RegExp) {
  return within(section("Open reasons")).getByText(text).closest("tr") as HTMLElement;
}

const approvedWorld = (overrides: Parameters<typeof world>[0] = {}) => world({ record: approved(), ...overrides });

describe("the Review page (adviser-portal-due-diligence-review)", () => {
  beforeEach(() => {
    stubBrowser(pagePath);
  });

  describe("route and reads (RV6)", () => {
    it("shows the header of the Customer and the tabs with Due diligence current, and reads the review only", async () => {
      const { requests } = renderDueDiligence(admin(), pagePath, approvedWorld());

      expect(await screen.findByRole("heading", { name: "Summary" })).toBeInTheDocument();
      expect(screen.getByRole("heading", { level: 1, name: "Jordan Lee" })).toBeInTheDocument();
      const nav = screen.getByRole("navigation", { name: "Customer pages" });
      expect(within(nav).getByRole("link", { name: "Due diligence" })).toHaveAttribute("aria-current", "page");
      expect(sent(requests)).toContain(`GET ${dd}/review`);
      expect(sent(requests).filter((call) => call.includes("/review/"))).toEqual([]);
    });

    it.each([
      ["an Adviser", adviserMe()],
      ["a ComplianceOfficer", officer()],
    ])("opens for %s", async (_who, me) => {
      renderDueDiligence(me, pagePath, approvedWorld());

      expect(await screen.findByRole("heading", { name: "Summary" })).toBeInTheDocument();
    });

    it("shows one sentence and nothing else for a record that is not approved", async () => {
      renderDueDiligence(admin(), pagePath, world({ review: notApprovedReview }));

      expect(
        await screen.findByText("This customer has no approved due diligence record. A review is of an approved record."),
      ).toBeInTheDocument();
      expect(screen.queryByRole("heading", { name: "Summary" })).not.toBeInTheDocument();
      expect(screen.queryByRole("heading", { name: "Open reasons" })).not.toBeInTheDocument();
      expect(screen.queryByRole("button", { name: /Check now|Raise a reason|No update needed|Show/ })).not.toBeInTheDocument();
    });
  });

  describe("the summary", () => {
    it("shows a record that is due: since when, the approved submission, the last and the next review and the last check", async () => {
      renderDueDiligence(admin(), pagePath, approvedWorld({ review: reviewRead({ nextReviewOn: "2028-02-03" }) }));

      await screen.findByRole("heading", { name: "Summary" });
      const summary = section("Summary");
      expect(within(summary).getByText("Due for review")).toHaveAttribute("data-tone", "attention");
      expect(within(summary).getByText("since 2027-05-04 04:00")).toBeInTheDocument();
      expect(within(summary).getByText(/The approved record is/).textContent).toBe("The approved record is submission 1.");
      expect(within(summary).getByRole("link", { name: "submission 1" })).toHaveAttribute("href", `${tabPath}/submissions/1`);
      expect(within(summary).getByText("Last reviewed 2027-02-03 15:15")).toBeInTheDocument();
      expect(within(summary).getByText("Next review on 2028-02-03")).toBeInTheDocument();
      expect(within(summary).getByText("The platform last checked this record 2027-05-04 04:00.")).toBeInTheDocument();
      expect(
        within(summary).getByText(
          "The platform checks every approved record once a day. A reason says that a fact changed or that a day came. It does not say that anything is wrong, and it stops nothing.",
        ),
      ).toBeInTheDocument();
    });

    it("says that a record is not due and was never checked, and draws no next review for a read without it", async () => {
      const { nextReviewOn: _left, ...forAdviser } = reviewRead({ due: false, dueSince: null, reasons: [], checkedAt: null });
      renderDueDiligence(adviserMe(), pagePath, approvedWorld({ review: forAdviser }));

      await screen.findByRole("heading", { name: "Summary" });
      const summary = section("Summary");
      expect(within(summary).getByText("Not due for review")).toBeInTheDocument();
      expect(within(summary).queryByText("Due for review")).not.toBeInTheDocument();
      expect(within(summary).getByText("The platform has not checked this record yet.")).toBeInTheDocument();
      expect(within(summary).queryByText(/Next review|No review date/)).not.toBeInTheDocument();
    });

    it("says that the rating has no interval for a null next review", async () => {
      renderDueDiligence(admin(), pagePath, approvedWorld({ review: reviewRead({ nextReviewOn: null }) }));

      await screen.findByRole("heading", { name: "Summary" });
      expect(within(section("Summary")).getByText("No review date: the rating has no interval.")).toBeInTheDocument();
    });
  });

  describe("open reasons (RV8)", () => {
    const ofEachKind = [
      reviewReason({ id: "r1", kind: "ScheduledReview", detail: { dueOn: "2028-12-17" } }),
      reviewReason({ id: "r2" }),
      reviewReason({ id: "r3", kind: "TaxResidencyChanged", detail: { from: "Overseas", to: "NewZealand" } }),
      reviewReason({ id: "r4", kind: "BankAccountName", detail: { nominatedBankAccount: bankAccountId } }),
      reviewReason({ id: "r5", kind: "ScreeningMatch", detail: { hit: hitId, hitKind: "PoliticallyExposedPerson" } }),
      reviewReason({ id: "r6", kind: "EvidenceWithdrawn", detail: { verification: verificationId } }),
      reviewReason({ id: "r7", kind: "RiskRatingNotOnList", detail: { riskRating: "Elevated" } }),
      handReason({ id: "r8" }),
      reviewReason({ id: "r9", kind: "MonitoringAlert", detail: { alert: "a1", rule: "DepositsAboveExpected" } }),
      reviewReason({ id: "r10", kind: "RelianceEnded", detail: { verification: verificationId, arrangement: "x1" } }),
      reviewReason({ id: "r11", kind: "SomethingNew", detail: null }),
    ];

    it("puts each reason in its words, in the order of the read, with the columns of the table", async () => {
      renderDueDiligence(admin(), pagePath, approvedWorld({ review: reviewRead({ reasons: ofEachKind }) }));

      await screen.findByRole("heading", { name: "Open reasons" });
      const table = within(section("Open reasons")).getByRole("table");
      const headers = within(table).getAllByRole("columnheader").map((cell) => cell.textContent);
      expect(headers.filter((header) => header !== "")).toEqual(["Reason", "Raised", "For", "Answered"]);
      const words = [
        "The review date your firm set has come: 2028-12-17.",
        "The tax residency changed from New Zealand to overseas.",
        "The tax residency changed from overseas to New Zealand.",
        "A nominated bank account is in a name that does not hold the name on the record.",
        "A screening hit (Politically exposed person) was marked as a match after the approval.",
        "A verification the approval rests on was withdrawn.",
        'The risk rating "Elevated" is no longer on your firm\'s list.',
        "Sample data: an invented reason.",
        // A rule the page does not know is printed by its name (adviser-portal-account-monitoring "Words and tones").
        "An alert of account monitoring (DepositsAboveExpected) was closed as not explained.",
        "A reliance arrangement has ended, and the other firm's verification records never came.",
        "SomethingNew",
      ];
      const rows = within(table).getAllByRole("row").slice(1);
      expect(rows).toHaveLength(words.length);
      words.forEach((text, index) => expect(within(rows[index]).getByText(text)).toBeInTheDocument());
    });

    it("says when a reason was raised and who raised it, and the submission it was raised against", async () => {
      renderDueDiligence(admin(), pagePath, approvedWorld({ review: reviewRead({ reasons: [reviewReason(), handReason()] }) }));

      await screen.findByRole("heading", { name: "Open reasons" });
      const checked = reasonRow("The tax residency changed from New Zealand to overseas.");
      expect(within(checked).getByText("2027-05-04 04:00 by the platform's check")).toBeInTheDocument();
      expect(within(checked).getByRole("link", { name: "submission 1" })).toHaveAttribute("href", `${tabPath}/submissions/1`);
      const byHand = reasonRow("Sample data: an invented reason.");
      expect(within(byHand).getByText("2027-05-04 13:00 by Alex Adviser")).toBeInTheDocument();
    });

    it("says which submission answers a reason, with a link, and nothing for one that none answers", async () => {
      renderDueDiligence(admin(), pagePath, approvedWorld({ review: reviewRead({ reasons: [reviewReason({ answeredBy: 2 }), handReason()] }) }));

      await screen.findByRole("heading", { name: "Open reasons" });
      const answered = reasonRow("The tax residency changed from New Zealand to overseas.");
      expect(within(answered).getByText(/answers it and waits for a decision/).textContent).toBe(
        "Submission 2 answers it and waits for a decision.",
      );
      expect(within(answered).getByRole("link", { name: "Submission 2" })).toHaveAttribute("href", `${tabPath}/submissions/2`);
      expect(within(reasonRow("Sample data: an invented reason.")).queryByText(/answers it/)).not.toBeInTheDocument();
    });

    it("links a screening match to the Screening page for a holder, with the sentence that one person does not close it", async () => {
      const match = reviewReason({ kind: "ScreeningMatch", detail: { hit: hitId, hitKind: "Sanctions" } });
      renderDueDiligence(admin(), pagePath, approvedWorld({ review: reviewRead({ reasons: [match] }) }));

      await screen.findByRole("heading", { name: "Open reasons" });
      const row = reasonRow("A screening hit (Sanctions) was marked as a match after the approval.");
      expect(within(row).getByRole("link", { name: "Screening" })).toHaveAttribute("href", `${tabPath}/screening`);
      expect(within(row).getByText("One person does not close this while the hit is a match.")).toBeInTheDocument();
    });

    it("gives no link to the Screening page to a caller without the compliance permissions", async () => {
      const match = reviewReason({ kind: "ScreeningMatch", detail: { hit: hitId, hitKind: "Sanctions" } });
      renderDueDiligence(admin({ compliancePermissions: false }), pagePath, approvedWorld({ review: reviewRead({ reasons: [match] }) }));

      await screen.findByRole("heading", { name: "Open reasons" });
      expect(within(section("Open reasons")).queryByRole("link", { name: "Screening" })).not.toBeInTheDocument();
    });

    it("links a bank account name to the tab Bank accounts, and an evidence withdrawn to the tab Due diligence", async () => {
      const reasons = [
        reviewReason({ id: "r4", kind: "BankAccountName", detail: { nominatedBankAccount: bankAccountId } }),
        reviewReason({ id: "r6", kind: "EvidenceWithdrawn", detail: { verification: verificationId } }),
      ];
      renderDueDiligence(adviserMe(), pagePath, approvedWorld({ review: reviewRead({ reasons }) }));

      await screen.findByRole("heading", { name: "Open reasons" });
      const bank = reasonRow("A nominated bank account is in a name that does not hold the name on the record.");
      expect(within(bank).getByRole("link", { name: "Bank accounts" })).toHaveAttribute("href", `/customers/${customerId}/bank-accounts`);
      const withdrawn = reasonRow("A verification the approval rests on was withdrawn.");
      expect(within(withdrawn).getByRole("link", { name: "Evidence" })).toHaveAttribute("href", tabPath);
    });

    it("gives a ComplianceOfficer no link to the tab Bank accounts, which the role does not see", async () => {
      const bank = reviewReason({ kind: "BankAccountName", detail: { nominatedBankAccount: bankAccountId } });
      renderDueDiligence(officer(), pagePath, approvedWorld({ review: reviewRead({ reasons: [bank] }) }));

      await screen.findByRole("heading", { name: "Open reasons" });
      expect(within(section("Open reasons")).queryByRole("link", { name: "Bank accounts" })).not.toBeInTheDocument();
    });

    it("says No open reason. for a record that is not due, and says how a person answers a reason", async () => {
      renderDueDiligence(admin(), pagePath, approvedWorld({ review: reviewRead({ due: false, dueSince: null, reasons: [] }) }));

      await screen.findByRole("heading", { name: "Open reasons" });
      const open = section("Open reasons");
      expect(within(open).getByText("No open reason.")).toBeInTheDocument();
      expect(within(open).queryByRole("table")).not.toBeInTheDocument();
      expect(
        within(open).getByText(
          'To update the record, choose "Change the record" on the Due diligence tab. A submission answers the reasons that are open when it is submitted, and its approval closes them. When nothing needs to change, a person who decides says so with "No update needed".',
        ),
      ).toBeInTheDocument();
    });

    it("says that the people who decide read the reason of a record that is due with no reason in the read", async () => {
      renderDueDiligence(adviserMe(), pagePath, approvedWorld({ review: reviewRead({ reasons: [] }) }));

      await screen.findByRole("heading", { name: "Open reasons" });
      const open = section("Open reasons");
      expect(within(open).getByText("This record is due for a reason that the people of your firm who decide read.")).toBeInTheDocument();
      expect(within(open).queryByText("No open reason.")).not.toBeInTheDocument();
    });
  });

  describe("expired documents (RV11)", () => {
    it("lists each document with a link to its page and the day it expired, under the sentence", async () => {
      const expired = [{ id: passportId, party: "p1", type: "Passport", expiryDate: "2030-02-28" }];
      renderDueDiligence(admin(), pagePath, approvedWorld({ review: reviewRead({ expiredDocuments: expired }) }));

      await screen.findByRole("heading", { name: "Expired documents" });
      const block = section("Expired documents");
      expect(
        within(block).getByText(
          "These documents have expired since they were used to verify. This is information: an expired document makes no record due.",
        ),
      ).toBeInTheDocument();
      expect(within(block).getByRole("link", { name: "Passport" })).toHaveAttribute("href", `${tabPath}/documents/${passportId}`);
      expect(within(block).getByText("expired 2030-02-28")).toBeInTheDocument();
    });

    it("is not shown with no expired document", async () => {
      renderDueDiligence(admin(), pagePath, approvedWorld());

      await screen.findByRole("heading", { name: "Summary" });
      expect(screen.queryByRole("heading", { name: "Expired documents" })).not.toBeInTheDocument();
    });
  });

  describe("past reviews (RV12)", () => {
    const closedByApproval = reviewReason({
      id: "c1",
      status: "Closed",
      closed: { how: "Approval", by: taylor, at: "2027-06-01T00:00:00Z", submission: 2, decision: null },
    });
    const closedByDecision = handReason({
      id: "c2",
      status: "Closed",
      closed: { how: "NoUpdate", by: morgan, at: "2028-12-18T01:10:00Z", submission: null, decision: decisionId },
    });

    it("sends the call of each list only when it is opened", async () => {
      const { requests } = renderDueDiligence(admin(), pagePath, approvedWorld({ decisions: [noUpdateDecision()], reasons: [closedByApproval] }));

      await screen.findByRole("heading", { name: "No-update decisions" });
      expect(sent(requests).filter((call) => call.includes("/review/"))).toEqual([]);

      fireEvent.click(screen.getByRole("button", { name: "Show no-update decisions" }));
      await within(section("No-update decisions")).findByRole("table");
      expect(sent(requests)).toContain(`GET ${dd}/review/decisions`);
      expect(sent(requests).filter((call) => call.includes("/review/reasons"))).toEqual([]);

      fireEvent.click(screen.getByRole("button", { name: "Show closed reasons" }));
      await within(section("Closed reasons")).findByRole("table");
      const closedCall = requests.find((request) => new URL(request.url).pathname.endsWith("/review/reasons"))!;
      expect(new URL(closedCall.url).searchParams.get("status")).toBe("Closed");
      expect(new URL(closedCall.url).searchParams.get("pageSize")).toBe("20");
    });

    it("lists a no-update decision with when, who, the submission, the number of reasons and the note for a holder", async () => {
      renderDueDiligence(admin(), pagePath, approvedWorld({ decisions: [noUpdateDecision({ reasons: ["a", "b"] })] }));

      fireEvent.click(await screen.findByRole("button", { name: "Show no-update decisions" }));
      const table = await within(section("No-update decisions")).findByRole("table");
      const headers = within(table).getAllByRole("columnheader").map((cell) => cell.textContent);
      expect(headers).toEqual(["When", "By", "For", "Reasons closed", "Note"]);
      const row = within(table).getAllByRole("row")[1];
      expect(within(row).getByText("2028-12-18 14:10")).toBeInTheDocument();
      expect(within(row).getByText("Taylor Admin")).toBeInTheDocument();
      expect(within(row).getByText("submission 1")).toBeInTheDocument();
      expect(within(row).getByText("2")).toBeInTheDocument();
      expect(within(row).getByText(/Particulars confirmed with the customer/)).toBeInTheDocument();
    });

    it("draws no note and no column for it when the read leaves the note out", async () => {
      const { note: _left, ...forAdviser } = noUpdateDecision();
      renderDueDiligence(adviserMe(), pagePath, approvedWorld({ decisions: [forAdviser] }));

      fireEvent.click(await screen.findByRole("button", { name: "Show no-update decisions" }));
      const table = await within(section("No-update decisions")).findByRole("table");
      expect(within(table).getAllByRole("columnheader").map((cell) => cell.textContent)).toEqual(["When", "By", "For", "Reasons closed"]);
    });

    it("lists the closed reasons with the reason, when it was raised and how it was closed", async () => {
      renderDueDiligence(admin(), pagePath, approvedWorld({ reasons: [closedByApproval, closedByDecision, handReason({ id: "o1" })] }));

      fireEvent.click(await screen.findByRole("button", { name: "Show closed reasons" }));
      const table = await within(section("Closed reasons")).findByRole("table");
      expect(within(table).getAllByRole("columnheader").map((cell) => cell.textContent)).toEqual(["Reason", "Raised", "Closed"]);
      const rows = within(table).getAllByRole("row").slice(1);
      expect(rows).toHaveLength(2);
      expect(within(rows[0]).getByText("The tax residency changed from New Zealand to overseas.")).toBeInTheDocument();
      expect(within(rows[0]).getByText("by the approval of submission 2, by Taylor Admin on 2027-06-01 12:00")).toBeInTheDocument();
      expect(within(rows[1]).getByText("2027-05-04 13:00 by Alex Adviser")).toBeInTheDocument();
      expect(within(rows[1]).getByText("by a no-update decision of Morgan Admin on 2028-12-18 14:10")).toBeInTheDocument();
    });

    it("says that a list is empty, and hides a list again", async () => {
      renderDueDiligence(admin(), pagePath, approvedWorld());

      fireEvent.click(await screen.findByRole("button", { name: "Show no-update decisions" }));
      expect(await within(section("No-update decisions")).findByText("No no-update decision.")).toBeInTheDocument();
      fireEvent.click(screen.getByRole("button", { name: "Show closed reasons" }));
      expect(await within(section("Closed reasons")).findByText("No closed reason.")).toBeInTheDocument();
      fireEvent.click(screen.getByRole("button", { name: "Hide closed reasons" }));
      expect(within(section("Closed reasons")).queryByText("No closed reason.")).not.toBeInTheDocument();
    });
  });
});

describe("a review reason of an alert (adviser-portal-account-monitoring AM13)", () => {
  it("names the rule of the alert and links to it on the Review page", async () => {
    stubBrowser(pagePath);
    const alertId = "a1e70000-0000-0000-0000-000000000005";
    const reason = reviewReason({ kind: "MonitoringAlert", detail: { alert: alertId, rule: "InAndOut" } });
    renderDueDiligence(admin(), pagePath, approvedWorld({ review: reviewRead({ reasons: [reason] }) }));

    expect(await screen.findByText("An alert of account monitoring (In and out) was closed as not explained.")).toBeInTheDocument();
    expect(within(reasonRow("An alert of account monitoring (In and out) was closed as not explained.")).getByRole("link", { name: "Alert" })).toHaveAttribute(
      "href",
      `/monitoring-alerts/${alertId}`,
    );
  });
});

describe("a review reason of an ended arrangement (adviser-portal-due-diligence-reliance RL13)", () => {
  it("links to the arrangement and to the evidence on the Review page", async () => {
    stubBrowser(pagePath);
    const arrangementId = "5e7a0000-0000-0000-0000-000000000001";
    const reason = reviewReason({ kind: "RelianceEnded", detail: { verification: verificationId, arrangement: arrangementId } });
    renderDueDiligence(admin(), pagePath, approvedWorld({ review: reviewRead({ reasons: [reason] }) }));

    const words = "A reliance arrangement has ended, and the other firm's verification records never came.";
    expect(await screen.findByText(words)).toBeInTheDocument();
    const row = within(reasonRow(words));
    expect(row.getByRole("link", { name: "Arrangement" })).toHaveAttribute("href", `/reliance-arrangements/${arrangementId}`);
    expect(row.getByRole("link", { name: "Evidence" })).toHaveAttribute("href", `/customers/${customerId}/due-diligence`);
  });
});
