import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";

// adviser-portal-visual-language VL3: the numeric cell and the measures of a table.

function renderTable() {
  render(
    <Table aria-label="Holdings">
      <TableHeader>
        <TableRow>
          <TableHead>Symbol</TableHead>
          <TableHead numeric>Quantity</TableHead>
        </TableRow>
      </TableHeader>
      <TableBody>
        <TableRow>
          <TableCell>MSFT</TableCell>
          <TableCell numeric>1,250</TableCell>
        </TableRow>
      </TableBody>
    </Table>,
  );
}

describe("Table", () => {
  it("writes its text at the data size", () => {
    renderTable();
    expect(screen.getByRole("table", { name: "Holdings" })).toHaveClass("text-data");
  });

  it("aligns a numeric header and cell right, with tabular figures, not wrapped", () => {
    renderTable();
    for (const cell of [screen.getByRole("columnheader", { name: "Quantity" }), screen.getByRole("cell", { name: "1,250" })]) {
      expect(cell).toHaveClass("text-right", "tabular-nums", "whitespace-nowrap");
      expect(cell).not.toHaveClass("text-left");
    }
  });

  it("aligns a plain header and cell left", () => {
    renderTable();
    for (const cell of [screen.getByRole("columnheader", { name: "Symbol" }), screen.getByRole("cell", { name: "MSFT" })]) {
      expect(cell).toHaveClass("text-left");
      expect(cell).not.toHaveClass("text-right", "tabular-nums");
    }
  });

  it("gives the header 11 px upper case in the secondary text colour on the half-strength quiet fill", () => {
    renderTable();
    expect(screen.getByRole("columnheader", { name: "Symbol" })).toHaveClass(
      "h-8",
      "px-3",
      "text-[0.6875rem]",
      "font-semibold",
      "uppercase",
      "tracking-[0.04em]",
      "text-muted-foreground",
      "bg-muted/50",
    );
  });

  it("pads a cell 7 px above and below and 12 px left and right", () => {
    renderTable();
    expect(screen.getByRole("cell", { name: "MSFT" })).toHaveClass("px-3", "py-[7px]");
  });
});
