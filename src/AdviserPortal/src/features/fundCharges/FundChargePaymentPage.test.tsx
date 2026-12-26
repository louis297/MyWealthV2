import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { formatInstant } from "@/shared/time/instant";
import { officer } from "@/test/complianceOfficer";
import { feeUser, json, problem } from "@/test/fees";
import { bo, charges, expensePayment, payment, paymentRecord, payments } from "@/test/fundCharges";
import { noContent, queriesTo, renderFund, sentTo, tableRows } from "@/test/managedFunds";

const path = `${charges}/payments/p-1`;
const call = `${payments}/p-1`;
const show = (record: Record<string, unknown>, more: Record<string, unknown> = {}, me = feeUser()) => renderFund(path, { [call]: record, ...more }, me);
const heading = () => screen.findByRole("heading", { level: 2, name: /^Fund charge payment/ });
const grid = () => Object.fromEntries([...document.querySelectorAll("dt")].map((label) => [label.textContent, label.nextElementSibling?.textContent]));
const inDialog = () => within(screen.getByRole("dialog"));
const cashSentence = "The fund's account cannot pay this yet. Redemptions that are owed come first.";
const noBank =
  "The fund needs an open account and an active bank account in NZD, and the firm an active bank account in NZD. The platform team records the bank accounts.";

describe("The page of a fund charge payment (adviser-portal-fund-charges FC12)", () => {
  it("shows a paid management fee with the average assets, its accounts, its Transaction and its payments", async () => {
    show(paymentRecord(payment({ status: "Paid", paidAt: "2026-12-03T14:00:00Z" }), {
      transactionId: "t-1", payments: [{ status: "Accepted", attempts: 1, lastFailure: null, createdAt: "2026-12-03T13:05:00Z" }],
    }));

    expect(await heading()).toHaveTextContent("Paid");
    expect(grid()).toEqual({
      Charge: "Management fee",
      Period: "2026-11-01 to 2026-11-30 (30 days)",
      "Accrued in the period": "1,068.49315068 NZD",
      Amount: "1,068.49 NZD",
      "Average assets of the period": "1,300,000.25 NZD",
      Reference: "FC-000001",
      From: "Example Balanced Fund ****1234Fund bank account",
      To: "Example Firm Limited ****9876Firm bank account",
      Paid: formatInstant("2026-12-03T14:00:00Z"),
      Transaction: "Transaction",
    });
    expect(screen.getByRole("link", { name: "Transaction" })).toHaveAttribute("href", "/transactions/t-1");
    expect(screen.getByText("The platform stored this payment after the month ended. Nobody asked for it.")).toBeInTheDocument();
    expect(tableRows(screen.getByRole("table", { name: "Payments" }))).toEqual([
      ["Created", "Status", "Attempts", "Last failure"], [formatInstant("2026-12-03T13:05:00Z"), "Sent to the bank", "1", "—"],
    ]);
    expect(screen.queryByRole("button", { name: /^Pay/ })).not.toBeInTheDocument();
    expect(screen.getByRole("link", { name: "All charges" })).toHaveAttribute("href", charges);
  });

  it("shows who asked for the payment of an expense, and an account that was missing", async () => {
    show(paymentRecord(expensePayment({ id: "p-1", status: "AwaitingPayment" }), { requestedBy: bo, payee: null }));

    expect(await heading()).toHaveTextContent("Payment sent to the bank");
    expect(grid()).toEqual({
      Charge: "Example audit fee",
      Period: "2026-10-01 to 2026-12-24 (85 days)",
      "Accrued in the period": "4,657.53424655 NZD",
      Amount: "4,657.53 NZD",
      Reference: "FC-000002",
      From: "Example Balanced Fund ****1234Fund bank account",
      To: "—",
      "Asked for by": "Bo Second",
      Paid: "Not paid yet",
    });
    expect(screen.getByRole("link", { name: "Example audit fee" })).toHaveAttribute("href", `${charges}/expenses/e-1`);
    expect(screen.queryByText(/Nobody asked for it/)).not.toBeInTheDocument();
    expect(screen.getByText("No payment.")).toBeInTheDocument();
  });

  it("says that a payment does not exist", async () => {
    renderFund(path);

    expect(await screen.findByText("This fund has no such payment.")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "All charges" })).toBeInTheDocument();
  });
});

describe("Pay and Pay again (adviser-portal-fund-charges FC13)", () => {
  it.each([
    ["AwaitingCash", null, "Pay", [cashSentence]],
    ["PaymentFailed", "PaymentReturned", "Pay again", ["The payment came back"]],
    ["PaymentFailed", "NoBankAccount", "Pay again", ["A bank account is missing", noBank]],
  ])("a payment that is %s (%s) offers %s, which asks once and sends the rowVersion", async (status, failure, name, sentences) => {
    let paid = false;
    const { requests } = show(payment(), {
      [call]: () => json(paymentRecord(payment(paid ? { status: "AwaitingPayment" } : { status, failure }))),
      [`POST ${call}/pay`]: () => {
        paid = true;
        return noContent();
      },
    });

    await heading();
    for (const sentence of sentences) {
      expect(screen.getByText(sentence)).toBeInTheDocument();
    }
    fireEvent.click(screen.getByRole("button", { name }));
    expect(screen.getByRole("dialog", { name: "Pay 1,068.49 NZD to the firm?" })).toBeInTheDocument();
    expect(requests.some((request) => request.method === "POST")).toBe(false);
    fireEvent.click(inDialog().getByRole("button", { name }));

    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    expect(await sentTo(requests, "POST", `${call}/pay`)).toEqual({ rowVersion: "AAAP" });
    await waitFor(() => expect(screen.queryByRole("button", { name })).not.toBeInTheDocument());
    expect(queriesTo(requests, call)).toHaveLength(2);
  });

  it("shows a 400 in the dialog", async () => {
    const refusal = "The fund account can pay 12.00 NZD and this payment is 1,068.49 NZD.";
    show(paymentRecord(payment()), { [`POST ${call}/pay`]: () => problem(400, { errors: { Status: [refusal] } }) });

    fireEvent.click(await screen.findByRole("button", { name: "Pay" }));
    fireEvent.click(inDialog().getByRole("button", { name: "Pay" }));

    expect(await inDialog().findByText(refusal)).toBeInTheDocument();
  });

  it("reads the payment again after a 409 and says that another person changed it", async () => {
    const { requests } = show(paymentRecord(payment()), { [`POST ${call}/pay`]: () => problem(409, { code: "stale_row_version" }) });

    fireEvent.click(await screen.findByRole("button", { name: "Pay" }));
    fireEvent.click(inDialog().getByRole("button", { name: "Pay" }));

    expect(await screen.findByText("Another person changed this payment. It is shown as it is now.")).toBeInTheDocument();
    await waitFor(() => expect(queriesTo(requests, call)).toHaveLength(2));
  });

  it("offers a ComplianceOfficer no payment", async () => {
    show(paymentRecord(payment()), {}, officer());

    expect(await screen.findByText(cashSentence)).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Pay" })).not.toBeInTheDocument();
  });
});
