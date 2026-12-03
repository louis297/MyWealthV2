import { describe, expect, it } from "vitest";
import { reportExecutionStatusTone, reportScheduleStatus } from "@/features/reports/reportLabels";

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

describe("reportScheduleStatus (adviser-portal-page-structure PS21)", () => {
  it.each([
    [true, "Active", "done"],
    [false, "Inactive", "neutral"],
  ])("reads an active schedule %s as %s with the tone %s", (isActive, status, tone) => {
    expect(reportScheduleStatus(isActive)).toEqual({ status, tone });
  });
});
