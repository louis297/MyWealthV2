import type { AdvisoryFeeSchedule } from "@/features/advisoryFees/advisoryFeesApi";

export type AdvisoryScheduleState = "Applies today" | "Earlier" | "Scheduled";

/**
 * adviser-portal-advisory-fees State table (FA3). `today` is today's UTC date (`yyyy-MM-dd`). A schedule is in
 * effect from its first day whatever has been accrued (advisory-fee-accrual R5), so there is no "Scheduled, locked".
 */
export function advisoryScheduleStates(items: AdvisoryFeeSchedule[], today: string): Map<string, AdvisoryScheduleState> {
  const applying = new Map<string, AdvisoryFeeSchedule>();
  for (const item of items) {
    if (item.effectiveFrom > today) {
      continue;
    }
    const current = applying.get(item.currency);
    if (!current || item.effectiveFrom > current.effectiveFrom) {
      applying.set(item.currency, item);
    }
  }

  const states = new Map<string, AdvisoryScheduleState>();
  for (const item of items) {
    if (item.effectiveFrom > today) {
      states.set(item.id, "Scheduled");
    } else {
      states.set(item.id, applying.get(item.currency)?.id === item.id ? "Applies today" : "Earlier");
    }
  }
  return states;
}
