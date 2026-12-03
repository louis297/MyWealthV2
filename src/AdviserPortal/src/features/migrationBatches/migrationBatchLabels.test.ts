import { describe, expect, it } from "vitest";
import { migrationBatchStatusTone } from "@/features/migrationBatches/migrationBatchLabels";

describe("migrationBatchStatusTone (adviser-portal-page-pass PP2)", () => {
  it.each([
    ["Draft", "neutral"],
    ["Submitted", "attention"],
    ["Posted", "done"],
    ["Cancelled", "neutral"],
    ["SomethingNew", "neutral"],
  ])("gives %s the tone %s", (status, tone) => {
    expect(migrationBatchStatusTone(status)).toBe(tone);
  });
});
