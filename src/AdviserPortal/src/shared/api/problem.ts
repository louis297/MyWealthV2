/**
 * Problem code of a failed RTK Query call (api-design §4.2). Pages branch on this, not on the status alone,
 * once a route can return more than one 409.
 */
export function problemCode(error: unknown): string | undefined {
  if (typeof error !== "object" || error === null || !("data" in error)) {
    return undefined;
  }
  const data = (error as { data?: unknown }).data;
  if (typeof data !== "object" || data === null || !("code" in data)) {
    return undefined;
  }
  const code = (data as { code?: unknown }).code;
  return typeof code === "string" ? code : undefined;
}

/** api-design §4.2: the request's rowVersion is not the stored one. The page reloads the row. */
export const staleRowVersion = "stale_row_version";

/** trade-fees §8.2: the schedule row may already apply to a posted trade. The page offers no change. */
export const feeScheduleInEffect = "fee_schedule_in_effect";

/** advisory-fee-accrual §8.2: the advisory fee schedule row has reached its first day. The page offers no change. */
export const advisoryFeeScheduleInEffect = "advisory_fee_schedule_in_effect";

/** advice-disclosure R32: the firm gives advice only after its disclosure, and it was not all given by the day of the advice. */
export const disclosureRequired = "disclosure_required";

/** The two sentences of a problem that has no `errors`: what it is, and what of it holds here. */
export function titleAndDetail(error: unknown): string[] {
  const data = typeof error === "object" && error !== null && "data" in error ? error.data : undefined;
  if (typeof data !== "object" || data === null) {
    return [];
  }
  const { title, detail } = data as { title?: unknown; detail?: unknown };
  return [title, detail].filter((sentence) => typeof sentence === "string");
}
