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
