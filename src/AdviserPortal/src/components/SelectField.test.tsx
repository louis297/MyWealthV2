import { fireEvent, render, screen, within } from "@testing-library/react";
import { useState } from "react";
import { describe, expect, it } from "vitest";
import { SelectField } from "@/components/portal";
import { SelectGroup, SelectItem, SelectLabel } from "@/components/ui/select";
import { pickOption } from "@/test/chooseOption";

function FruitField() {
  const [value, setValue] = useState("");
  return (
    <>
      <SelectField id="fruit" label="Fruit" value={value} onChange={(event) => setValue(event.target.value)}>
        <SelectItem value="">Select a fruit</SelectItem>
        <SelectItem value="apple">Apple</SelectItem>
        <SelectItem value="pear">Pear</SelectItem>
      </SelectField>
      <output>{value}</output>
    </>
  );
}

describe("SelectField", () => {
  it("chooses from a shadcn list instead of a native select", async () => {
    render(<FruitField />);

    expect(document.querySelector("select")).toBeNull();
    expect(document.querySelector("option")).toBeNull();

    fireEvent.click(screen.getByLabelText("Fruit"));
    const options = await screen.findAllByRole("option");
    expect(options.map((option) => option.textContent?.trim())).toEqual(["Select a fruit", "Apple", "Pear"]);

    await pickOption("Apple");

    expect(screen.getByText("apple", { selector: "output" })).toBeInTheDocument();
    expect(screen.getByRole("combobox", { name: "Fruit" })).toHaveTextContent("Apple");
    expect(screen.getByRole("combobox", { name: "Fruit" }).textContent).not.toContain("▼");
    expect(document.querySelector("select")).toBeNull();
  });
});

function TypeField() {
  const [value, setValue] = useState("StockIn");
  return (
    <>
      <SelectField id="type" label="Type" value={value} onChange={(event) => setValue(event.target.value)}>
        <SelectGroup>
          <SelectLabel>Trade</SelectLabel>
          <SelectItem value="Buy">Buy</SelectItem>
          <SelectItem value="Sell">Sell</SelectItem>
        </SelectGroup>
        <SelectGroup>
          <SelectLabel>Securities in or out</SelectLabel>
          <SelectItem value="StockIn">Stock in</SelectItem>
          <SelectItem value="StockOut">Stock out</SelectItem>
        </SelectGroup>
      </SelectField>
      <output>{value}</output>
    </>
  );
}

describe("SelectField with groups (adviser-portal-page-structure PS32)", () => {
  it("shows the label of an item inside a group, and lists the items under their group", async () => {
    render(<TypeField />);

    expect(screen.getByRole("combobox", { name: "Type" })).toHaveTextContent("Stock in");
    fireEvent.click(screen.getByLabelText("Type"));
    const trade = await screen.findByRole("group", { name: "Trade" });
    expect(within(trade).getAllByRole("option").map((option) => option.textContent?.trim())).toEqual(["Buy", "Sell"]);
    const securities = screen.getByRole("group", { name: "Securities in or out" });
    expect(within(securities).getAllByRole("option").map((option) => option.textContent?.trim())).toEqual(["Stock in", "Stock out"]);

    await pickOption("Stock out");

    expect(screen.getByText("StockOut", { selector: "output" })).toBeInTheDocument();
    expect(screen.getByRole("combobox", { name: "Type" })).toHaveTextContent("Stock out");
  });
});
