import { describe, expect, it } from "vitest";
import { personStatusTone } from "@/shared/status/personStatus";

describe("personStatusTone (adviser-portal-page-pass PP2)", () => {
  it.each([
    ["active", "done"],
    ["Active", "done"],
    ["pendingActivation", "progress"],
    ["PendingActivation", "progress"],
    ["disabled", "neutral"],
    ["somethingNew", "neutral"],
  ])("gives %s the tone %s", (status, tone) => {
    expect(personStatusTone(status)).toBe(tone);
  });
});
