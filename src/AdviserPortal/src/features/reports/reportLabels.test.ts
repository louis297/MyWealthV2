import { describe, expect, it } from "vitest";
import { reportExecutionStatusTone } from "@/features/reports/reportLabels";

describe("reportExecutionStatusTone (adviser-portal-page-pass PP2)", () => {
  it.each([
    ["Queued", "progress"],
    ["Succeeded", "done"],
    ["Failed", "failed"],
    ["Running", "progress"],
    ["SomethingNew", "progress"],
  ])("gives %s the tone %s", (status, tone) => {
    expect(reportExecutionStatusTone(status)).toBe(tone);
  });
});
