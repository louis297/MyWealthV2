import { render } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { PartsBar } from "@/shared/components/PartsBar";

function bar(first: number | null, second: number | null) {
  const { container } = render(<PartsBar first={first} second={second} />);
  const track = container.querySelector<HTMLElement>('[data-slot="parts-bar"]');
  const parts = [...container.querySelectorAll<HTMLElement>('[data-slot="parts-bar-part"]')];
  return { track, parts };
}

describe("PartsBar (net worth parts NP5)", () => {
  it("is a bar 8 px high and as wide as its card, with a gap of 2 px, hidden from a screen reader", () => {
    const { track } = bar(0.342, 0.658);

    expect(track).toHaveAttribute("aria-hidden", "true");
    expect(track).toHaveClass("h-2", "w-full", "gap-0.5", "rounded-[4px]");
  });

  it("draws funds under management in primary and External assets in chart-2, each as wide as its share", () => {
    const { parts } = bar(0.342, 0.658);

    expect(parts).toHaveLength(2);
    expect(parts[0]).toHaveClass("bg-primary", "min-w-0.5");
    expect(parts[0].style.width).toBe("34.2%");
    expect(parts[1]).toHaveClass("bg-chart-2", "min-w-0.5");
    expect(parts[1].style.width).toBe("65.8%");
    expect(bar(0.004, 0.996).parts[0].style.width).toBe("0.4%");
  });

  it("does not draw a part with no share or a share of 0 or below", () => {
    const external = bar(null, 1).parts;
    expect(external).toHaveLength(1);
    expect(external[0]).toHaveClass("bg-chart-2");
    expect(external[0].style.width).toBe("100%");

    const managed = bar(1, 0).parts;
    expect(managed).toHaveLength(1);
    expect(managed[0]).toHaveClass("bg-primary");
    expect(bar(0.5, -0.1).parts).toHaveLength(1);
  });

  it("is not drawn when no part is", () => {
    expect(bar(null, null).track).toBeNull();
    expect(bar(0, 0).track).toBeNull();
  });
});
