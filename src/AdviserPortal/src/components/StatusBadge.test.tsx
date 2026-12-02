import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { StatusBadge, type StatusTone } from "@/components/portal";

// adviser-portal-visual-language VL5: a status shows its word and the tone that says what it asks of the reader.

describe("StatusBadge", () => {
  it.each<StatusTone>(["neutral", "progress", "attention", "done", "failed"])("takes the tone %s", (tone) => {
    render(<StatusBadge status="At the broker" tone={tone} />);
    expect(screen.getByText("At the broker")).toHaveAttribute("data-tone", tone);
  });

  it.each([
    ["Open", "done"],
    ["open", "done"],
    ["Active", "done"],
    ["Failed", "failed"],
    ["Closed", "neutral"],
    ["Disabled", "neutral"],
    ["Requested", "neutral"],
  ])("gives %s the tone %s when the page passes none", (status, tone) => {
    render(<StatusBadge status={status} />);
    expect(screen.getByText(status)).toHaveAttribute("data-tone", tone);
  });

  it("lets a tone passed by the page win over the word", () => {
    render(<StatusBadge status="Open" tone="attention" />);
    expect(screen.getByText("Open")).toHaveAttribute("data-tone", "attention");
  });
});
