import { describe, expect, it } from "vitest";
import { movementStatusTone } from "@/features/custodyMovements/custodyMovementLabels";

describe("movementStatusTone (adviser-portal-page-pass PP2)", () => {
  it.each([
    ["Unmatched", "attention"],
    ["Received", "progress"],
    ["Matched", "done"],
    ["Ignored", "neutral"],
    ["SomethingNew", "neutral"],
  ])("gives %s the tone %s", (status, tone) => {
    expect(movementStatusTone(status)).toBe(tone);
  });
});
