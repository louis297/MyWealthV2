import { render } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { ShareBar } from "@/shared/components/ShareBar";

function bar(fraction: number) {
  const { container } = render(<ShareBar fraction={fraction} />);
  const track = container.querySelector<HTMLElement>('[data-slot="share-bar"]');
  return { track, fill: container.querySelector<HTMLElement>('[data-slot="share-bar-fill"]') };
}

describe("ShareBar (work first, the share bar)", () => {
  it("is a track 64 px wide and 6 px high on the quiet fill, hidden from a screen reader", () => {
    const { track } = bar(0.5);

    expect(track).toHaveAttribute("aria-hidden", "true");
    expect(track).toHaveClass("w-16", "h-1.5", "bg-muted");
  });

  it("fills the share of the track in the primary colour, at least 2 px wide", () => {
    const { fill } = bar(0.694);

    expect(fill).toHaveClass("bg-primary", "min-w-0.5");
    expect(fill?.style.width).toBe("69.4%");
    expect(bar(0.005).fill?.style.width).toBe("0.5%");
  });

  it("has no fill for a share of 0, and a full one for the whole", () => {
    expect(bar(0).fill).toBeNull();
    expect(bar(-0.2).fill).toBeNull();
    expect(bar(1).fill?.style.width).toBe("100%");
    expect(bar(1.4).fill?.style.width).toBe("100%");
  });
});
