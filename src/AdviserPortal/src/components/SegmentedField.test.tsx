import { fireEvent, render, screen } from "@testing-library/react";
import { useState } from "react";
import { describe, expect, it } from "vitest";
import { SegmentedField } from "@/components/portal";

// adviser-portal-place-order "Side": a choice of a few options, both seen, as segments of one control.

function Side({ onChange }: { onChange?: (value: string) => void }) {
  const [value, setValue] = useState("Buy");
  return (
    <SegmentedField
      id="side"
      label="Side"
      value={value}
      options={[{ value: "Buy", label: "Buy" }, { value: "Sell", label: "Sell" }]}
      onChange={(next) => {
        setValue(next);
        onChange?.(next);
      }}
    />
  );
}

describe("SegmentedField", () => {
  it("is a radiogroup with its label and one radio per option, the value checked", () => {
    render(<Side />);

    const group = screen.getByRole("radiogroup", { name: "Side" });
    const radios = Array.from(group.querySelectorAll("[role=radio]"));
    expect(radios.map((radio) => radio.textContent)).toEqual(["Buy", "Sell"]);
    expect(screen.getByRole("radio", { name: "Buy" })).toHaveAttribute("aria-checked", "true");
    expect(screen.getByRole("radio", { name: "Sell" })).toHaveAttribute("aria-checked", "false");
  });

  it("marks the chosen segment with the primary tint and weight 600", () => {
    render(<Side />);

    expect(screen.getByRole("radio", { name: "Buy" })).toHaveClass("bg-primary-subtle", "text-primary-subtle-foreground", "font-semibold");
    expect(screen.getByRole("radio", { name: "Sell" })).not.toHaveClass("bg-primary-subtle");
  });

  it("chooses an option on a press", () => {
    const chosen: string[] = [];
    render(<Side onChange={(value) => chosen.push(value)} />);

    fireEvent.click(screen.getByRole("radio", { name: "Sell" }));

    expect(chosen).toEqual(["Sell"]);
    expect(screen.getByRole("radio", { name: "Sell" })).toHaveAttribute("aria-checked", "true");
    expect(screen.getByRole("radio", { name: "Buy" })).toHaveAttribute("aria-checked", "false");
  });

  it("moves the choice and the focus with the arrow keys, the checked radio alone in the tab order", () => {
    render(<Side />);
    const buy = screen.getByRole("radio", { name: "Buy" });
    const sell = screen.getByRole("radio", { name: "Sell" });
    expect(buy).toHaveAttribute("tabindex", "0");
    expect(sell).toHaveAttribute("tabindex", "-1");

    fireEvent.keyDown(buy, { key: "ArrowRight" });
    expect(sell).toHaveAttribute("aria-checked", "true");
    expect(sell).toHaveFocus();
    expect(sell).toHaveAttribute("tabindex", "0");

    fireEvent.keyDown(sell, { key: "ArrowRight" });
    expect(buy).toHaveAttribute("aria-checked", "true");

    fireEvent.keyDown(buy, { key: "ArrowLeft" });
    expect(sell).toHaveAttribute("aria-checked", "true");
  });
});
