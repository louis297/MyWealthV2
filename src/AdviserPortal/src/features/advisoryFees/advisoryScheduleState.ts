import type { AdvisoryFeeSchedule } from "@/features/advisoryFees/advisoryFeesApi";

export type AdvisoryScheduleState = "Applies today" | "Earlier" | "Scheduled";

/** adviser-portal-advisory-fees State table (FA3). Stub. */
export function advisoryScheduleStates(_items: AdvisoryFeeSchedule[], _today: string): Map<string, AdvisoryScheduleState> {
  return new Map();
}
