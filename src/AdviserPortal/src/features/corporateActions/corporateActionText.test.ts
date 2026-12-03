import { describe, expect, it } from "vitest";
import { corporateActionStatusTone } from "@/features/corporateActions/corporateActionText";

describe("corporateActionStatusTone (adviser-portal-page-pass PP2)", () => {
  it.each([
    ["Announced", "progress"],
    ["Effective", "progress"],
    ["Applied", "done"],
    ["Cancelled", "neutral"],
    ["SomethingNew", "neutral"],
  ])("gives %s the tone %s", (status, tone) => {
    expect(corporateActionStatusTone(status)).toBe(tone);
  });
});
