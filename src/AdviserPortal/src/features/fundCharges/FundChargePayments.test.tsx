import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { formatInstant } from "@/shared/time/instant";
import { charges, expensePayment, noCharges, payment, payments } from "@/test/fundCharges";
import { page, queriesTo, renderFund, tableRows } from "@/test/managedFunds";
import { numericColumns, numericOnly } from "@/test/numeric";

const section = async () => (await screen.findByRole("heading", { level: 2, name: "Payments" })).closest("section")!;

describe("The section Payments of the tab Charges (adviser-portal-fund-charges FC11)", () => {
  it("shows the payments that are not paid, each with its charge, its period and its status", async () => {
    const { requests } = renderFund(charges, {
      ...noCharges,
      [payments]: page([payment(), expensePayment({ status: "PaymentFailed", failure: "PaymentRejected" }), payment({ id: "p-3", status: "AwaitingPayment" })]),
    });

    const table = await within(await section()).findByRole("table", { name: "Fund charge payments" });
    expect(tableRows(table)).toEqual([
      ["Charge", "Period", "Days", "Amount", "Reference", "Status", "Paid"],
      ["Management fee", "2026-11-01 to 2026-11-30", "30", "1,068.49", "FC-000001", "Waiting for cash in the fund", ""],
      ["Example audit fee", "2026-10-01 to 2026-12-24", "85", "4,657.53", "FC-000002", "Payment failedThe bank rejected the payment", ""],
      ["Management fee", "2026-11-01 to 2026-11-30", "30", "1,068.49", "FC-000001", "Payment sent to the bank", ""],
    ]);
    expect(numericColumns(table)).toEqual(numericOnly(["Days", "Amount"]));
    expect(within(table).getByRole("link", { name: "Example audit fee" })).toHaveAttribute("href", `${charges}/payments/p-2`);
    // Only what waits for a person has a tone.
    expect([...table.querySelectorAll("[data-tone]")].map((mark) => [mark.textContent, mark.getAttribute("data-tone")])).toEqual([
      ["Waiting for cash in the fund", "attention"], ["Payment failed", "attention"],
    ]);
    expect(queriesTo(requests, payments)).toEqual([{ open: "true", page: "1", pageSize: "20" }]);
  });

  it("shows the paid ones too with Show paid, and turns the page", async () => {
    const { requests } = renderFund(charges, {
      ...noCharges, [payments]: page([payment({ status: "Paid", paidAt: "2026-12-03T14:00:00Z" })], 45),
    });

    const root = await section();
    await within(root).findByRole("table");
    fireEvent.click(within(root).getByRole("button", { name: "Next" }));
    await waitFor(() => expect(queriesTo(requests, payments)).toHaveLength(2));
    fireEvent.click(within(root).getByRole("checkbox", { name: "Show paid" }));

    await waitFor(() => expect(queriesTo(requests, payments).slice(1)).toEqual([{ open: "true", page: "2", pageSize: "20" }, { page: "1", pageSize: "20" }]));
    expect((await within(root).findByText("Paid", { selector: "td" })).closest("tr")).toHaveTextContent(formatInstant("2026-12-03T14:00:00Z"));
  });

  it("says that no payment is open, and that there is none at all", async () => {
    renderFund(charges, noCharges);

    const root = await section();
    expect(await within(root).findByText("No payment is open.")).toBeInTheDocument();
    fireEvent.click(within(root).getByRole("checkbox", { name: "Show paid" }));
    expect(await within(root).findByText("No payment.")).toBeInTheDocument();
  });
});
