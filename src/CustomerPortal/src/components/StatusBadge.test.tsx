import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { StatusBadge, type StatusTone } from "@/components/portal";

// customer-portal-look C72: a status shows its word and the tone that says what it asks of the Customer.

describe("StatusBadge", () => {
  it.each<StatusTone>(["neutral", "progress", "attention", "done", "failed"])("takes the tone %s", (tone) => {
    render(<StatusBadge status="With the broker" tone={tone} />);
    expect(screen.getByText("With the broker")).toHaveAttribute("data-tone", tone);
  });

  it.each([
    ["Open", "done"],
    ["open", "done"],
    ["Active", "done"],
    ["Failed", "failed"],
    ["Closed", "neutral"],
    ["Being checked", "neutral"],
  ])("gives %s the tone %s when the page passes none", (status, tone) => {
    render(<StatusBadge status={status} />);
    expect(screen.getByText(status)).toHaveAttribute("data-tone", tone);
  });

  it("lets a tone passed by the page win over the word", () => {
    render(<StatusBadge status="Open" tone="progress" />);
    expect(screen.getByText("Open")).toHaveAttribute("data-tone", "progress");
  });
});
