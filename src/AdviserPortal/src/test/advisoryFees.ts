import type { AdvisoryFeeSchedule } from "@/features/advisoryFees/advisoryFeesApi";

/** A pending NZD advisory fee schedule: 1% to 500,000, 0.75% above, from 8 Feb 2027. */
export function advisorySchedule(overrides: Partial<AdvisoryFeeSchedule> = {}): AdvisoryFeeSchedule {
  return {
    id: "a0000000-0000-0000-0000-000000000001",
    currency: "NZD",
    effectiveFrom: "2027-02-08",
    bands: [
      { from: 0, ratePercent: 1 },
      { from: 500000, ratePercent: 0.75 },
    ],
    inEffect: false,
    rowVersion: "AAAA",
    ...overrides,
  };
}

export const accountA = "acc-a0000000-0000-0000-0000-000000000001";

/** advisory-fee-collection §1.1 A on Monday 3 May: the cash did not cover the charge of April. */
export function custodialAccount(overrides: Record<string, unknown> = {}) {
  return {
    id: accountA,
    tenantId: "22222222-2222-2222-2222-222222222222",
    customerId: "cccccccc-cccc-cccc-cccc-cccccccccccc",
    name: "A Growth",
    type: "Brokerage",
    custodyMode: "Custodial",
    currency: "NZD",
    status: "Open",
    isActive: true,
    cashBalance: 0,
    reservedCash: 0,
    availableCash: -195.89,
    unsettledCash: 0,
    withdrawableCash: 0,
    unpaidAdvisoryFee: 195.89,
    accruedAdvisoryFee: 0,
    advisoryFeeAccruedThrough: "2027-05-01",
    closure: null,
    rowVersion: "AAAA",
    ...overrides,
  };
}

export const accountSchedule = {
  currency: "NZD",
  current: {
    id: "sch-current",
    effectiveFrom: "2027-01-18",
    bands: [
      { from: 0, ratePercent: 1 },
      { from: 500000, ratePercent: 0.75 },
    ],
  },
  upcoming: [
    {
      id: "sch-later",
      effectiveFrom: "2027-02-08",
      bands: [
        { from: 0, ratePercent: 0.9 },
        { from: 500000, ratePercent: 0.7 },
        { from: 1000000, ratePercent: 0.5 },
      ],
    },
  ],
};

/** advisory-fee-collection §1.1 A1 on Wednesday 5 May: April, part paid. */
export function chargeA1(overrides: Record<string, unknown> = {}) {
  return {
    id: "chg-a1",
    accountId: accountA,
    currency: "NZD",
    periodFrom: "2027-04-01",
    periodTo: "2027-04-30",
    days: 30,
    averageValue: 800000,
    accruedAmount: 595.890411,
    amount: 595.89,
    collectedAmount: 400,
    waivedAmount: 0,
    unpaidAmount: 195.89,
    chargedAt: "2027-05-02T13:30:02Z",
    runId: "run-may-2",
    waiver: null,
    rowVersion: "c1",
    ...overrides,
  };
}

export function accrual(overrides: Record<string, unknown> = {}) {
  return {
    date: "2027-04-30",
    value: 800000,
    complete: true,
    ratePercent: 0.9063,
    scheduleId: "sch-current",
    amount: 19.8630137,
    chargeId: "chg-a1",
    billable: true,
    ...overrides,
  };
}

export function page<T>(items: T[], total = items.length) {
  return { items, page: 1, pageSize: 20, totalCount: total };
}
