import { describe, expect, it } from "vitest";
import {
  parametersSummary,
  reportExecutionStatusTone,
  reportScheduleStatus,
  scheduleParametersSummary,
} from "@/features/reports/reportLabels";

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

describe("scheduleParametersSummary of a schedule period (D119)", () => {
  it.each([
    ["customer-transactions", "LastMonth", "Last month"],
    ["customer-performance", "LastQuarter", "Last quarter"],
    ["customer-performance", "LastHalfYear", "Last half year"],
    ["customer-transactions", "LastYear", "Last year"],
    ["adviser-balances", "LastMonth", "At the end of last month"],
    ["adviser-balances", "LastQuarter", "At the end of last quarter"],
    ["adviser-balances", "LastHalfYear", "At the end of last half year"],
    ["adviser-balances", "LastYear", "At the end of last year"],
  ])("reads a schedule of %s with %s as %s", (code, period, summary) => {
    expect(scheduleParametersSummary(code, { customerId: "c", period })).toBe(summary);
  });

  it("reads a schedule with no period as a run is read", () => {
    expect(scheduleParametersSummary("customer-transactions", { customerId: "c", from: "2026-01-01", to: "2026-03-31" })).toBe(
      "2026-01-01 to 2026-03-31",
    );
    expect(scheduleParametersSummary("adviser-balances", { adviserId: "a", includeClosedAccounts: false })).toBeNull();
    expect(scheduleParametersSummary(undefined, { customerId: "c", period: "LastWeek" })).toBeNull();
  });
});

describe("parametersSummary of the Pricing Error Report (adviser-portal-fund-pricing-errors PE37)", () => {
  it("cannot say which error, since no read gives one by its id alone", () => {
    expect(parametersSummary({ pricingErrorId: "e-1" })).toBe("A pricing error");
  });
});
