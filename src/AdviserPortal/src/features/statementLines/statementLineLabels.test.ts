import { describe, expect, it } from "vitest";
import { statementLineStatusTone } from "@/features/statementLines/statementLineLabels";

describe("statementLineStatusTone (adviser-portal-page-pass PP2)", () => {
  it.each([
    ["Unmatched", "attention"],
    ["Matched", "done"],
    ["Ignored", "neutral"],
    ["ReturnRequested", "progress"],
    ["ReturnSent", "progress"],
    ["Returned", "neutral"],
    ["SomethingNew", "neutral"],
  ])("gives %s the tone %s", (status, tone) => {
    expect(statementLineStatusTone(status)).toBe(tone);
  });
});
