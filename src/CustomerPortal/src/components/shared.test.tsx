import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { KeyFigure, KeyFigureNote, Page, PageHeading, Section } from "@/components/portal";
import { Card, CardHeader, CardTitle } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { PartsBar } from "@/shared/components/PartsBar";

// customer-portal-look C70, C71: the shared components. A size in pixels is checked in review, not here.

function table(numeric?: boolean) {
  render(
    <Table>
      <TableHeader>
        <TableRow>
          <TableHead numeric={numeric}>Amount</TableHead>
        </TableRow>
      </TableHeader>
      <TableBody>
        <TableRow>
          <TableCell numeric={numeric}>1,250.00</TableCell>
        </TableRow>
      </TableBody>
    </Table>,
  );
  return { head: screen.getByRole("columnheader", { name: "Amount" }), cell: screen.getByRole("cell", { name: "1,250.00" }) };
}

describe("the numeric cell (C71)", () => {
  it("aligns a numeric header and cell right, with tabular figures, not wrapped", () => {
    const { head, cell } = table(true);
    for (const element of [head, cell]) {
      expect(element).toHaveClass("text-right", "tabular-nums", "whitespace-nowrap");
      expect(element).not.toHaveClass("text-left");
      expect(element).not.toHaveAttribute("numeric");
    }
  });

  it("aligns a cell without numeric left", () => {
    const { head, cell } = table();
    for (const element of [head, cell]) {
      expect(element).toHaveClass("text-left");
      expect(element).not.toHaveClass("text-right");
    }
  });

  it("draws no table header in the heading face (C70)", () => {
    const { head, cell } = table(true);
    expect(head).not.toHaveClass("font-heading");
    expect(cell).not.toHaveClass("font-heading");
  });
});

describe("the key figure (C71)", () => {
  it("shows its label, and its value in the heading face with lining tabular figures, never wrapped", () => {
    render(
      <KeyFigure label="Your net worth" value="10,000.00 NZD">
        <KeyFigureNote>In NZD, at today's exchange rates.</KeyFigureNote>
        <KeyFigureNote warning>Not counted: JPY (no exchange rate)</KeyFigureNote>
      </KeyFigure>,
    );
    expect(screen.getByText("Your net worth")).not.toHaveClass("font-heading");
    expect(screen.getByText("10,000.00 NZD")).toHaveClass(
      "font-heading",
      "lining-nums",
      "tabular-nums",
      "whitespace-nowrap",
      "text-primary",
    );
    expect(screen.getByText("In NZD, at today's exchange rates.")).toHaveClass("text-muted-foreground");
    expect(screen.getByText("Not counted: JPY (no exchange rate)")).toHaveClass("text-status-attention-foreground");
  });
});

describe("the parts bar (C71)", () => {
  it("draws two parts as wide as their shares, the first in primary and the second in chart-2, hidden from a screen reader", () => {
    const { container } = render(<PartsBar first={0.76} second={0.24} />);
    const bar = container.querySelector("[data-slot=parts-bar]")!;
    expect(bar).toHaveAttribute("aria-hidden", "true");
    const parts = [...bar.querySelectorAll("[data-slot=parts-bar-part]")] as HTMLElement[];
    expect(parts.map((part) => part.style.width)).toEqual(["76%", "24%"]);
    expect(parts[0]).toHaveClass("bg-primary");
    expect(parts[1]).toHaveClass("bg-chart-2");
  });

  it("draws nothing without a share", () => {
    const { container } = render(<PartsBar first={null} second={null} />);
    expect(container.querySelector("[data-slot=parts-bar]")).toBeNull();
  });
});

describe("the heading face (C70)", () => {
  it("names font-heading on the page title, a section title and a card title, in primary for the first two", () => {
    render(
      <Page>
        <PageHeading title="Dashboard" description="Your accounts" />
        <Section title="By currency">
          <Card>
            <CardHeader>
              <CardTitle>Held on platform over time</CardTitle>
            </CardHeader>
          </Card>
        </Section>
      </Page>,
    );
    expect(screen.getByRole("heading", { level: 1, name: "Dashboard" })).toHaveClass("font-heading", "text-primary");
    expect(screen.getByText("Your accounts")).not.toHaveClass("font-heading");
    expect(screen.getByRole("heading", { level: 2, name: "By currency" })).toHaveClass("font-heading", "text-primary");
    expect(screen.getByText("Held on platform over time")).toHaveClass("font-heading");
  });
});

describe("the page (C71)", () => {
  it("starts at the left edge, also with a narrower cap", () => {
    const { container } = render(<Page className="max-w-2xl">x</Page>);
    expect(container.firstElementChild).not.toHaveClass("mx-auto");
    expect(container.firstElementChild).toHaveClass("max-w-2xl");
  });
});
