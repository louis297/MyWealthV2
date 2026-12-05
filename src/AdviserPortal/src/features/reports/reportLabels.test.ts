import { describe, expect, it } from "vitest";
import { parametersSummary, reportExecutionStatusTone, reportScheduleStatus } from "@/features/reports/reportLabels";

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

describe("parametersSummary of the Performance Report (D116)", () => {
  it.each([
    [{ customerId: "c", from: "2026-01-01", to: "2026-03-31" }, "2026-01-01 to 2026-03-31"],
    [{ customerId: "c", from: "2025-12-05" }, "From 2025-12-05"],
    [{ customerId: "c" }, "Since the first day"],
  ])("reads %o as %s", (parameters, summary) => {
    expect(parametersSummary(parameters)).toBe(summary);
  });

  it("keeps the summaries of the other reports", () => {
    expect(parametersSummary({ customerId: "c", taxYear: 2026 })).toBe("Tax year 2026");
    expect(parametersSummary({ customerId: "c", from: "2026-01-01", to: "2026-03-31", includeClosedAccounts: false })).toBe(
      "2026-01-01 to 2026-03-31",
    );
    expect(parametersSummary({ adviserId: "a" })).toBeNull();
  });
});
