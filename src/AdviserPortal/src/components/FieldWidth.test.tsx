import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { SelectField, TextField } from "@/components/portal";
import { Field, FieldLabel, type ControlWidth } from "@/components/ui/field";
import { Input } from "@/components/ui/input";
import { SelectItem } from "@/components/ui/select";

// adviser-portal-control-widths CW1: a field writes its control width as data-width; with none it is standard.

const widths: ControlWidth[] = ["short", "standard", "long", "full"];

function fieldOf(label: string) {
  return screen.getByText(label).closest("[data-slot=field]");
}

describe("the width of a field (CW1)", () => {
  it("is standard when a TextField passes no width", () => {
    render(<TextField id="name" label="Name" />);
    expect(fieldOf("Name")).toHaveAttribute("data-width", "standard");
  });

  it("is standard when a SelectField passes no width", () => {
    render(
      <SelectField id="kind" label="Kind">
        <SelectItem value="">Select a kind</SelectItem>
      </SelectField>,
    );
    expect(fieldOf("Kind")).toHaveAttribute("data-width", "standard");
  });

  it("is standard when a Field passes no width", () => {
    render(
      <Field>
        <FieldLabel htmlFor="from">From</FieldLabel>
        <Input id="from" />
      </Field>,
    );
    expect(fieldOf("From")).toHaveAttribute("data-width", "standard");
  });

  it.each(widths)("is %s when a TextField, a SelectField or a Field passes it", (width) => {
    render(
      <>
        <TextField id="text" label="Text" width={width} />
        <SelectField id="select" label="Select" width={width}>
          <SelectItem value="">Select one</SelectItem>
        </SelectField>
        <Field width={width}>
          <FieldLabel htmlFor="own">Own</FieldLabel>
          <Input id="own" />
        </Field>
      </>,
    );
    expect(fieldOf("Text")).toHaveAttribute("data-width", width);
    expect(fieldOf("Select")).toHaveAttribute("data-width", width);
    expect(fieldOf("Own")).toHaveAttribute("data-width", width);
  });
});
