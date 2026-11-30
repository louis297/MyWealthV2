import { describe, expect, it } from "vitest";
import type { Activity } from "@/features/accounts/accountsApi";
import { bookedOnOutsideDate } from "@/features/accounts/outsideDate";

const lastInstant = "2026-12-07T23:59:59.9999999Z";
const secondEarlier = "2026-12-07T23:59:58.9999999Z";

const bankReceipt = { valueDate: "2026-12-07", reference: null, payerName: null, payerAccount: null };
const payment = { valueDate: "2026-12-07", reference: null, payeeName: null, payeeAccount: null };
const execution = {
  orderId: "o",
  price: 10,
  tradeDate: "2026-12-07",
  settlementDate: "2026-12-09",
  brokerReference: null,
  settledAt: null,
};
const inKindTransfer = { transferId: "t", direction: "In", counterpartyName: "Old Broker", settlementDate: "2026-12-07" };

type Row = Parameters<typeof bookedOnOutsideDate>[0];

function row(overrides: Partial<Activity>): Row {
  return { type: "TransferIn", bookedAt: lastInstant, ...overrides } as Row;
}

describe("bookedOnOutsideDate (customer-portal C57)", () => {
  it.each([
    ["a deposit", row({ type: "TransferIn", bankReceipt })],
    ["a payout", row({ type: "TransferOut", payment })],
    ["a buy fill", row({ type: "Buy", execution })],
    ["a sell fill", row({ type: "Sell", execution })],
    ["a share transfer in", row({ type: "StockIn", inKindTransfer })],
    ["a share transfer out", row({ type: "StockOut", inKindTransfer })],
  ])("gives the outside date of %s booked at its last instant", (_name, item) => {
    expect(bookedOnOutsideDate(item)).toBe("2026-12-07");
  });

  it.each([
    ["a deposit", row({ type: "TransferIn", bankReceipt, bookedAt: secondEarlier })],
    ["a payout", row({ type: "TransferOut", payment, bookedAt: secondEarlier })],
    ["a fill", row({ type: "Buy", execution, bookedAt: secondEarlier })],
    ["a share transfer", row({ type: "StockOut", inKindTransfer, bookedAt: secondEarlier })],
  ])("gives nothing for %s booked 1 second earlier", (_name, item) => {
    expect(bookedOnOutsideDate(item)).toBeNull();
  });

  it("gives nothing for a Reversal or a row with none of the four details", () => {
    expect(bookedOnOutsideDate(row({ type: "Reversal", bankReceipt }))).toBeNull();
    expect(bookedOnOutsideDate(row({ type: "TransferIn" }))).toBeNull();
    expect(bookedOnOutsideDate(row({ type: "Interest" }))).toBeNull();
  });
});
