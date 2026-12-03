import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { FieldRow, FilterBar, FormActions, TextField } from "@/components/portal";
import { Button } from "@/components/ui/button";

// adviser-portal-control-widths "Shared components": a row of fields, the row of actions of a form and the filter bar
// are marked by their slot, which the tests of a page read (CW3, CW4, CW5).

describe("FieldRow", () => {
  it("holds its fields and its button in one field-row", () => {
    render(
      <FieldRow>
        <TextField id="from" label="From" />
        <TextField id="rate" label="Rate" width="short" />
        <Button type="button">Remove</Button>
      </FieldRow>,
    );
    const row = screen.getByLabelText("From").closest("[data-slot=field-row]");
    expect(row).not.toBeNull();
    expect(screen.getByLabelText("Rate").closest("[data-slot=field-row]")).toBe(row);
    expect(screen.getByRole("button", { name: "Remove" }).closest("[data-slot=field-row]")).toBe(row);
  });
});

describe("FormActions", () => {
  it("holds the actions of a form in one form-actions, in their order", () => {
    render(
      <FormActions>
        <Button type="button">Cancel</Button>
        <Button type="submit">Save</Button>
      </FormActions>,
    );
    const actions = screen.getByRole("button", { name: "Cancel" }).closest("[data-slot=form-actions]");
    expect(actions).not.toBeNull();
    expect(screen.getByRole("button", { name: "Save" }).closest("[data-slot=form-actions]")).toBe(actions);
    expect(Array.from(actions!.querySelectorAll("button")).map((button) => button.textContent)).toEqual(["Cancel", "Save"]);
  });
});

describe("FilterBar", () => {
  it("is a filter-bar with its fields as direct children", () => {
    render(
      <FilterBar>
        <TextField id="search" label="Search" />
      </FilterBar>,
    );
    const field = screen.getByLabelText("Search").closest("[data-slot=field]");
    expect(field?.parentElement).toHaveAttribute("data-slot", "filter-bar");
  });
});
