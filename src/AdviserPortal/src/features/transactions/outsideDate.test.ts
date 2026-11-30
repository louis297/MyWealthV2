import { describe, expect, it } from "vitest";
import { outsideDateOf, outsideDayEndText, type OutsideDateItem } from "@/features/transactions/outsideDate";

const lastInstant = "2026-12-07T23:59:59.9999999Z";
const secondEarlier = "2026-12-07T23:59:58.9999999Z";

const bankReceipt = { valueDate: "2026-12-07", reference: null, payerName: null, payerAccount: null };
const payment = { valueDate: "2026-12-07", reference: null, payeeName: null, payeeAccount: null };
const execution = {
  orderId: "o",
  fillId: "f",
  price: 10,
  tradeDate: "2026-12-07",
  settlementDate: "2026-12-09",
  brokerReference: null,
  settledAt: null,
};
const inKindTransfer = {
  transferId: "t",
  direction: "In",
  counterpartyName: "Old Broker",
  counterpartyAccount: "****1234",
  changesBeneficialOwner: false,
  acquiredOn: null,
  settlementDate: "2026-12-07",
  custodianReference: null,
};

function item(overrides: Partial<OutsideDateItem>): OutsideDateItem {
  return { type: "TransferIn", bookedAt: lastInstant, ...overrides } as OutsideDateItem;
}

describe("outsideDateOf (adviser-portal-outside-date, Booked on its outside date)", () => {
  it.each([
    ["a deposit", item({ type: "TransferIn", bankReceipt }), "value date", "the bank's line"],
    ["a payout", item({ type: "TransferOut", payment }), "value date", "the bank's line"],
    ["a buy fill", item({ type: "Buy", execution }), "trade date", "the broker's fill"],
    ["a sell fill", item({ type: "Sell", execution }), "trade date", "the broker's fill"],
    ["a transfer in", item({ type: "StockIn", inKindTransfer }), "settlement date", "the custodian's movement"],
    ["a transfer out", item({ type: "StockOut", inKindTransfer }), "settlement date", "the custodian's movement"],
  ])("finds %s booked at the last instant of its outside date", (_name, transaction, dateName, record) => {
    expect(outsideDateOf(transaction)).toEqual({ date: "2026-12-07", dateName, record });
  });

  it.each([
    ["a deposit", item({ type: "TransferIn", bankReceipt, bookedAt: secondEarlier })],
    ["a payout", item({ type: "TransferOut", payment, bookedAt: secondEarlier })],
    ["a fill", item({ type: "Sell", execution, bookedAt: secondEarlier })],
    ["a transfer", item({ type: "StockIn", inKindTransfer, bookedAt: secondEarlier })],
  ])("does not count %s booked 1 second before the last instant", (_name, transaction) => {
    expect(outsideDateOf(transaction)).toBeNull();
  });

  it("does not count a deposit booked at the last instant of another date", () => {
    expect(outsideDateOf(item({ bankReceipt, bookedAt: "2026-12-08T23:59:59.9999999Z" }))).toBeNull();
  });

  it("does not count a Reversal, which carries the detail of its original", () => {
    expect(outsideDateOf(item({ type: "Reversal", bankReceipt }))).toBeNull();
    expect(outsideDateOf(item({ type: "Reversal", execution }))).toBeNull();
  });

  it("does not count a Transaction with none of the four details, whatever its time", () => {
    expect(outsideDateOf(item({ type: "TransferIn" }))).toBeNull();
    expect(outsideDateOf(item({ type: "Buy" }))).toBeNull();
    expect(outsideDateOf(item({ type: "Interest" }))).toBeNull();
  });

  it("does not count a detail on a type that is not its row", () => {
    expect(outsideDateOf(item({ type: "TransferOut", bankReceipt }))).toBeNull();
    expect(outsideDateOf(item({ type: "StockIn", execution }))).toBeNull();
  });
});

describe("outsideDayEndText (adviser-portal-outside-date, Dates and times)", () => {
  it("shows 00:00 UTC of the next date in local time", () => {
    expect(outsideDayEndText("2026-12-07")).toBe("2026-12-08 13:00");
  });
});
