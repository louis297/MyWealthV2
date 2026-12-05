import { act, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { RecordId } from "@/components/portal";

// frontend-conventions "Session": a shown id is followed by a button that copies it.

const id = "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb";

function stubClipboard(writeText: (text: string) => Promise<void>) {
  Object.defineProperty(navigator, "clipboard", { value: { writeText }, configurable: true });
}

describe("RecordId", () => {
  beforeEach(() => vi.useFakeTimers());
  afterEach(() => {
    vi.useRealTimers();
    Reflect.deleteProperty(navigator, "clipboard");
  });

  it("writes the id, then a button Copy id that adds no text to the line", () => {
    stubClipboard(vi.fn().mockResolvedValue(undefined));
    render(
      <p>
        {"Id "}
        <RecordId id={id} />
      </p>,
    );

    const button = screen.getByRole("button", { name: "Copy id" });
    expect(button).toHaveAttribute("type", "button");
    expect(button.closest("p")?.textContent).toBe(`Id ${id}`);
    expect(screen.getByText(`Id ${id}`)).toBeInTheDocument();
  });

  it("copies the id and reads Id copied for two seconds", async () => {
    const writeText = vi.fn().mockResolvedValue(undefined);
    stubClipboard(writeText);
    render(<RecordId id={id} />);

    await act(async () => {
      fireEvent.click(screen.getByRole("button", { name: "Copy id" }));
    });

    expect(writeText).toHaveBeenCalledWith(id);
    expect(screen.getByRole("button", { name: "Id copied" })).toBeInTheDocument();
    act(() => vi.advanceTimersByTime(1999));
    expect(screen.getByRole("button", { name: "Id copied" })).toBeInTheDocument();
    act(() => vi.advanceTimersByTime(1));
    expect(screen.getByRole("button", { name: "Copy id" })).toBeInTheDocument();
  });

  it("keeps Copy id when the copy fails", async () => {
    stubClipboard(vi.fn().mockRejectedValue(new Error("denied")));
    render(<RecordId id={id} />);

    await act(async () => {
      fireEvent.click(screen.getByRole("button", { name: "Copy id" }));
    });

    expect(screen.getByRole("button", { name: "Copy id" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Id copied" })).not.toBeInTheDocument();
  });
});
