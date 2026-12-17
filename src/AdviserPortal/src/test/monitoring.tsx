import type { AccountActivity, MonitoringAlert, SuspicionRecord } from "@/features/monitoring/monitoringApi";
import { alex, customerId, taylor } from "@/test/dueDiligence";

// adviser-portal-account-monitoring "Tests": the bodies of account-monitoring §8.1, for Jordan Lee.

export const jordan = { id: customerId, name: "Jordan Lee" };
export const riley = { id: "dddddddd-dddd-dddd-dddd-dddddddddddd", name: "Riley Shaw" };

export const alertId = "a1e70000-0000-0000-0000-000000000001";
export const newPayeeAlertId = "a1e70000-0000-0000-0000-000000000002";
export const handAlertId = "a1e70000-0000-0000-0000-000000000003";
export const expectedAlertId = "a1e70000-0000-0000-0000-000000000004";
export const inAndOutAlertId = "a1e70000-0000-0000-0000-000000000005";
export const ownerAlertId = "a1e70000-0000-0000-0000-000000000006";
export const recordId = "5e5e0000-0000-0000-0000-000000000001";
export const accountId = "acc00000-0000-0000-0000-000000000001";
export const depositId = "7a000000-0000-0000-0000-000000000031";
export const withdrawalId = "3d000000-0000-0000-0000-000000000001";
export const transferId = "1f000000-0000-0000-0000-000000000001";

/** The PayerName alert of §8.1, open. */
export function payerAlert(overrides: Partial<MonitoringAlert> = {}): MonitoringAlert {
  return {
    id: alertId,
    customer: jordan,
    accountId,
    rule: "PayerName",
    status: "Open",
    raisedAt: "2027-01-11T02:15:03Z",
    raisedBy: null,
    note: null,
    subject: { kind: "Transaction", id: depositId },
    band: "Low",
    detail: {
      payerName: "RIVERS S",
      payerAccount: "****4410",
      amount: 5000,
      currency: "NZD",
      valueDate: "2027-01-11",
      earlierDeposits: 0,
      firstPaymentLinkOpen: false,
    },
    closed: null,
    reviewReason: null,
    suspicionRecords: [],
    ...overrides,
  };
}

/** The same alert after its closing as explained (§8.1). */
export const explained = {
  outcome: "Explained",
  by: taylor,
  at: "2027-01-12T01:40:00Z",
  note: "Payer is the customer's partner, Sam Rivers. Confirmed by the adviser with the customer on 12 January.",
};

export function newPayeeAlert(overrides: Partial<MonitoringAlert> = {}): MonitoringAlert {
  return payerAlert({
    id: newPayeeAlertId,
    rule: "NewPayee",
    raisedAt: "2027-03-04T02:15:00Z",
    subject: { kind: "Withdrawal", id: withdrawalId },
    detail: { nominatedBankAccount: "ba000000-0000-0000-0000-000000000001", verifiedOn: "2027-03-03", requestedOn: "2027-03-04", days: 7 },
    ...overrides,
  });
}

export function expectedAlert(overrides: Partial<MonitoringAlert> = {}): MonitoringAlert {
  return payerAlert({
    id: expectedAlertId,
    rule: "ExpectedDeposits",
    raisedAt: "2027-03-02T02:15:00Z",
    detail: {
      expected: { amount: 60000, currency: "NZD" },
      submission: 1,
      percent: 200,
      received: 175000,
      deposits: 3,
      from: "2026-03-03",
      to: "2027-03-02",
      complete: false,
    },
    ...overrides,
  });
}

export function inAndOutAlert(overrides: Partial<MonitoringAlert> = {}): MonitoringAlert {
  return payerAlert({
    id: inAndOutAlertId,
    rule: "InAndOut",
    raisedAt: "2027-03-04T02:16:00Z",
    subject: { kind: "Withdrawal", id: withdrawalId },
    detail: {
      amount: 140000,
      currency: "NZD",
      paidIn: 150000,
      paidOut: 140000,
      deposits: 1,
      withdrawals: 1,
      days: 7,
      percent: 50,
      from: "2027-02-25",
      to: "2027-03-04",
      complete: true,
    },
    ...overrides,
  });
}

export function ownerAlert(overrides: Partial<MonitoringAlert> = {}): MonitoringAlert {
  return payerAlert({
    id: ownerAlertId,
    rule: "OwnerChange",
    raisedAt: "2027-03-05T02:15:00Z",
    subject: { kind: "InKindTransfer", id: transferId },
    detail: { direction: "In" },
    ...overrides,
  });
}

/** An alert Alex raised by hand, with no account. */
export function handAlert(overrides: Partial<MonitoringAlert> = {}): MonitoringAlert {
  return payerAlert({
    id: handAlertId,
    rule: "RaisedByPerson",
    raisedAt: "2027-03-06T01:00:00Z",
    raisedBy: alex,
    note: "Asked on the phone how to pay in cash through a friend's account.",
    subject: null,
    accountId: null,
    band: null,
    detail: null,
    ...overrides,
  });
}

/** The suspicion record of §8.1, open. */
export function suspicionRecord(overrides: Partial<SuspicionRecord> = {}): SuspicionRecord {
  return {
    id: recordId,
    customer: jordan,
    formedOn: "2027-03-05",
    grounds: "Sample data: a deposit of 150,000 NZD on 2 March, asked out again on 4 March to a bank account verified the day before.",
    alerts: [inAndOutAlertId, newPayeeAlertId],
    openedBy: taylor,
    openedAt: "2027-03-05T03:20:00Z",
    status: "Open",
    decision: null,
    rowVersion: "AAAAAAAAD1E=",
    ...overrides,
  };
}

/** The account activity of §8.1, as a holder of the compliance permissions reads it. */
export function accountActivity(overrides: Partial<AccountActivity> = {}): AccountActivity {
  return {
    from: "2026-03-06",
    to: "2027-03-05",
    expectedDeposits: { amount: 60000, currency: "NZD" },
    submission: 1,
    deposits: { count: 3, byCurrency: [{ currency: "NZD", amount: 175000 }], folded: { currency: "NZD", amount: 175000, complete: true } },
    payouts: { count: 0, byCurrency: [] },
    inKindTransfers: { in: 0, out: 0, changingOwner: 0 },
    payers: [
      { name: "LEE J M", account: "****7788", deposits: 2, lastOn: "2027-03-02" },
      { name: "RIVERS S", account: "****4410", deposits: 1, lastOn: "2027-01-11" },
    ],
    checkedThrough: "2027-03-05T03:15:00Z",
    alerts: { open: 0, closed: 4 },
    ...overrides,
  };
}

export function page<T>(items: T[], totalCount = items.length) {
  return { items, page: 1, pageSize: 20, totalCount };
}
