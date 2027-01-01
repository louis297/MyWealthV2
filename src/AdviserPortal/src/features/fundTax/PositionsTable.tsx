import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import type { PositionRow } from "@/features/fundTax/inlandRevenuePositions";

/**
 * Figures under the positions and the names of Inland Revenue's layout (adviser-portal-fund-tax-statements, point 5). `nothing` is the
 * last row: the positions that are 0.00 in every file.
 */
export function PositionsTable({ label, rows, nothing }: { label: string; rows: PositionRow[]; nothing: string }) {
  return (
    <Card className="gap-0 py-0">
      <CardContent className="px-0">
        <Table aria-label={label}>
          <TableHeader>
            <TableRow>
              <TableHead>Position</TableHead>
              <TableHead>Element</TableHead>
              <TableHead numeric>Figure</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {rows.map(({ position, element, figure }) => (
              <TableRow key={position}>
                <TableCell>{position}</TableCell>
                <TableCell className="whitespace-normal">{element}</TableCell>
                <TableCell numeric>{figure}</TableCell>
              </TableRow>
            ))}
            <TableRow>
              <TableCell colSpan={3} className="whitespace-normal text-muted-foreground">{nothing}</TableCell>
            </TableRow>
          </TableBody>
        </Table>
      </CardContent>
    </Card>
  );
}
