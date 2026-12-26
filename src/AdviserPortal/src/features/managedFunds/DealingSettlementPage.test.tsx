import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { formatInstant } from "@/shared/time/instant";
import { officer } from "@/test/complianceOfficer";
import { feeUser, problem } from "@/test/fees";
import { F, noContent, renderFund, requestsOf, sentTo, tableRows } from "@/test/managedFunds";
import { instructionId, settlementDetail, settlementId } from "@/test/unitDealing";

const path = `${F}/dealing/settlements/${settlementId}`;
const read = `${F}/dealing-settlements/${settlementId}`;
const grid = () => {
  const card = screen.getByText("Reference").closest("dl") as HTMLElement;
  return Object.fromEntries([...card.querySelectorAll("dt")].map((label) => [label.textContent, label.nextElementSibling?.textContent]));
};
const title = (words: RegExp) => screen.findByRole("heading", { level: 2, name: words });
const awaitingCash = {
  direction: "Redemptions", status: "AwaitingCash", paidAt: null, payments: [],
};

describe("The page of a dealing settlement (adviser-portal-fund-dealing UD22, UD23)", () => {
  it("shows the amount, the two accounts with a masked number and their kind, its instructions and its payments", async () => {
    renderFund(path, { [read]: settlementDetail() });

    expect(await title(/^2026-12-22, applications: the client money account pays the fund/i)).toHaveTextContent("Paid, not yet received");
    expect(grid()).toEqual({
      Amount: "1,500.00 NZD",
      Reference: "DS-0A1B2C3D4E5F",
      From: "Example Trust Account••••1234Client money account",
      To: "Example Balanced Fund NZD••••9876Fund bank account",
      Paid: formatInstant("2026-12-24T01:10:00Z"),
      Received: "—",
    });
    const instructions = screen.getByRole("table", { name: "Instructions" });
    expect(tableRows(instructions)).toEqual([["Customer", "Account", "Amount"], ["Mia Robinson", "Mia units", "1,000.00 NZD"], ["Noa Clark", "Noa units", "500.00 NZD"]]);
    expect(within(instructions).getAllByRole("link")[0]).toHaveAttribute("href", `/dealing-instructions/${instructionId}`);
    expect(tableRows(screen.getByRole("table", { name: "Payments" }))[1].slice(2)).toEqual(["1", "—"]);
    expect(screen.queryByRole("button", { name: /^Pay/ })).not.toBeInTheDocument();
  });

  it("pays one that waits for cash, after one question, and shows a refusal in the dialog", async () => {
    const answers = [
      () => problem(400, { errors: { "": ["The fund account can pay 800.00 NZD and this settlement is 1,500.00 NZD."] } }),
      () => noContent(),
    ];
    const { requests } = renderFund(path, { [read]: settlementDetail(awaitingCash), [`POST ${read}/pay`]: () => answers.shift()!() });

    expect(await screen.findByText(
      "The fund's account cannot pay this yet. The redemptions are dealt and the customers have their money as unsettled cash. Sell holdings of the fund, then have it paid.",
    )).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Pay" }));
    expect(requestsOf(requests, "POST", `${read}/pay`)).toHaveLength(0);
    const confirm = () => fireEvent.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Pay" }));
    confirm();
    expect(await within(screen.getByRole("dialog")).findByText("The fund account can pay 800.00 NZD and this settlement is 1,500.00 NZD.")).toBeInTheDocument();
    confirm();

    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    const sent = requestsOf(requests, "POST", `${read}/pay`);
    expect(await sent[1].clone().json()).toEqual({ rowVersion: "AAAS" });
    await waitFor(() => expect(requestsOf(requests, "GET", read).length).toBeGreaterThan(1));
  });

  it.each([
    ["NoBankAccount", "A bank account is missing"],
    ["PaymentRejected", "The bank rejected the payment"],
    ["PaymentReturned", "The payment came back"],
  ])("says why a payment failed (%s), and pays it again", async (failure, words) => {
    const { requests } = renderFund(path, {
      [read]: settlementDetail({ status: "PaymentFailed", failure, payingAccount: failure === "NoBankAccount" ? null : settlementDetail().payingAccount }),
      [`POST ${read}/pay`]: () => problem(409, { code: "stale_row_version" }),
    });

    expect(await screen.findByText(words)).toBeInTheDocument();
    expect(grid().From).toBe(failure === "NoBankAccount" ? "No active bank account" : "Example Trust Account••••1234Client money account");
    fireEvent.click(screen.getByRole("button", { name: "Pay again" }));
    fireEvent.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Pay again" }));

    expect(await screen.findByText("This settlement changed in the meantime. It is shown as it is now.")).toBeInTheDocument();
    expect(await sentTo(requests, "POST", `${read}/pay`)).toEqual({ rowVersion: "AAAS" });
  });

  it.each([
    ["AwaitingCash", { status: "AwaitingCash" }],
    ["PaymentFailed", { status: "PaymentFailed", failure: "PaymentRejected" }],
  ])("offers a ComplianceOfficer no pay on %s (UD26)", async (_status, overrides) => {
    renderFund(path, { [read]: settlementDetail(overrides) }, officer());

    await title(/^2026-12-22/);
    expect(screen.queryByRole("button", { name: /^Pay/ })).not.toBeInTheDocument();
  });

  it("says that a settlement was not found", async () => {
    renderFund(path, { [read]: () => problem(404, {}) }, feeUser());

    expect(await screen.findByText("Not found")).toBeInTheDocument();
  });
});
