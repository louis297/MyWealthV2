/**
 * adviser-portal-outside-date "Dates and times": the records of outside-date-booking §1.1 as Transaction items,
 * in the order of `bookedAt`. Tests run in Pacific/Auckland (UTC+13 in December).
 */

export const outsideAccountId = "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb";
export const outsideCustomerId = "cccccccccccccccc-cccc-cccc-cccc-cccccccccccc";
const instrumentId = "eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee";

function base(id: string, type: string, bookedAt: string, source: string, sourceId: string | null) {
  return {
    id,
    tenantId: "22222222-2222-2222-2222-222222222222",
    type,
    source: { kind: source, id: sourceId },
    cash: [] as unknown[],
    security: [] as unknown[],
    bookedAt,
    memo: null,
    reference: null,
    originalTransactionId: null,
    reversedByTransactionId: null,
    rowVersion: "AAAA",
  };
}

function cash(amount: number) {
  return [{ accountId: outsideAccountId, customerId: outsideCustomerId, amount, currency: "NZD", role: "Principal" }];
}

function security(quantity: number, cost: number) {
  return [{ accountId: outsideAccountId, customerId: outsideCustomerId, instrumentId, quantity, cost, costCurrency: "NZD" }];
}

function bankReceipt(valueDate: string) {
  return { valueDate, reference: "DEP", payerName: "J Smith", payerAccount: "****8900" };
}

function execution(tradeDate: string, settlementDate: string) {
  return {
    orderId: "0a0a0a0a-0000-0000-0000-000000000001",
    fillId: "0f0f0f0f-0000-0000-0000-000000000001",
    price: 10,
    tradeDate,
    settlementDate,
    brokerReference: "CN-1",
    settledAt: null,
  };
}

function inKindTransfer(settlementDate: string) {
  return {
    transferId: "7a7a7a7a-0000-0000-0000-000000000001",
    direction: "In",
    counterpartyName: "Old Broker",
    counterpartyAccount: "****1234",
    changesBeneficialOwner: false,
    acquiredOn: null,
    settlementDate,
    custodianReference: "CUST-1",
  };
}

/** K1: a deposit with value date 7 Dec processed on Mon 7 Dec 21:00 UTC, on its value date. */
export const depositOnTime = {
  ...base("10000000-0000-0000-0000-000000000001", "TransferIn", "2026-12-07T21:00:00Z", "BankFeed", "51000000-0000-0000-0000-000000000001"),
  cash: cash(100),
  bankReceipt: bankReceipt("2026-12-07"),
};

/** K1: a deposit with value date 7 Dec processed on Tue 8 Dec 02:00 UTC, booked on its value date. */
export const depositOnOutsideDate = {
  ...base("10000000-0000-0000-0000-000000000002", "TransferIn", "2026-12-07T23:59:59.9999999Z", "BankFeed", "51000000-0000-0000-0000-000000000002"),
  cash: cash(200),
  bankReceipt: bankReceipt("2026-12-07"),
};

/** K1: a deposit with value date 7 Dec processed on Wed 9 Dec 02:00 UTC, two days late: booked at the platform time. */
export const depositTwoDaysLate = {
  ...base("10000000-0000-0000-0000-000000000003", "TransferIn", "2026-12-09T02:00:00Z", "BankFeed", "51000000-0000-0000-0000-000000000003"),
  cash: cash(300),
  bankReceipt: bankReceipt("2026-12-07"),
};

/** K5: the buy fill G1, trade date 7 Dec, booked on time. */
export const buyFillOnTime = {
  ...base("10000000-0000-0000-0000-000000000004", "Buy", "2026-12-07T23:50:00Z", "Order", "0a0a0a0a-0000-0000-0000-000000000001"),
  cash: cash(-1000),
  security: security(100, 1000),
  execution: execution("2026-12-07", "2026-12-09"),
};

/** K5: the sell fill of 40, trade date 7 Dec, processed Tue 8 Dec 00:15 UTC, booked on its trade date. */
export const sellFillOnOutsideDate = {
  ...base("10000000-0000-0000-0000-000000000005", "Sell", "2026-12-07T23:59:59.9999999Z", "Order", "0a0a0a0a-0000-0000-0000-000000000002"),
  cash: cash(480),
  security: security(-40, -400),
  execution: execution("2026-12-07", "2026-12-09"),
};

/** K5: the transfer in T2, settlement date 8 Dec, booked on time. */
export const transferInOnTime = {
  ...base("10000000-0000-0000-0000-000000000006", "StockIn", "2026-12-08T00:05:00Z", "InKindTransfer", "7a7a7a7a-0000-0000-0000-000000000002"),
  security: security(50, 500),
  inKindTransfer: inKindTransfer("2026-12-08"),
};

/** K4: the transfer in T1, settlement date 7 Dec, processed Tue 8 Dec 00:30 UTC, booked on its settlement date. */
export const transferInOnOutsideDate = {
  ...base("10000000-0000-0000-0000-000000000007", "StockIn", "2026-12-07T23:59:59.9999999Z", "InKindTransfer", "7a7a7a7a-0000-0000-0000-000000000001"),
  security: security(100, 1000),
  inKindTransfer: inKindTransfer("2026-12-07"),
};

/** A payout with value date 7 Dec, booked on its value date. */
export const payoutOnOutsideDate = {
  ...base("10000000-0000-0000-0000-000000000008", "TransferOut", "2026-12-07T23:59:59.9999999Z", "Payment", "52000000-0000-0000-0000-000000000001"),
  cash: cash(-50),
  payment: { valueDate: "2026-12-07", reference: "PAY", payeeName: "J Smith", payeeAccount: "****8900" },
};

/** The Reversal of the deposit that was booked on its value date: booked at the platform time with its original's detail. */
export const reversalOfDepositOnOutsideDate = {
  ...base("10000000-0000-0000-0000-000000000009", "Reversal", "2026-12-07T23:59:59.9999999Z", "Manual", null),
  cash: cash(-200),
  bankReceipt: bankReceipt("2026-12-07"),
  originalTransactionId: depositOnOutsideDate.id,
};

/** A Transaction with none of the four details, at the last instant of a UTC day. */
export const handEntryAtDayEnd = {
  ...base("10000000-0000-0000-0000-000000000010", "TransferIn", "2026-12-07T23:59:59.9999999Z", "Manual", null),
  cash: cash(25),
};

/** The rows of the "Booked at" examples, in the order of `bookedAt`. */
export const bookedAtExamples = [
  depositOnTime,
  buyFillOnTime,
  depositOnOutsideDate,
  sellFillOnOutsideDate,
  transferInOnOutsideDate,
  transferInOnTime,
  depositTwoDaysLate,
];
