import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { rangeText } from "@/features/fundUpdates/fundUpdateText";
import type { TargetMixRow } from "@/features/managedFunds/managedFundsApi";
import { assetCategoryLabel } from "@/features/portfolios/assetCategories";

/** The rows of a target investment mix, in the order of the read, each with its range (fund-limits R5). */
export function MixRowsTable({ label, rows }: { label: string; rows: TargetMixRow[] }) {
  return (
    <Card className="gap-0 py-0">
      <CardContent className="px-0">
        <Table aria-label={label}>
          <TableHeader>
            <TableRow>
              <TableHead>Asset category</TableHead>
              <TableHead numeric>Target</TableHead>
              <TableHead numeric>Range</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {rows.map((row) => (
              <TableRow key={row.category}>
                <TableCell className="whitespace-normal">{assetCategoryLabel(row.category)}</TableCell>
                <TableCell numeric>{`${row.percent}%`}</TableCell>
                <TableCell numeric>{rangeText(row)}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </CardContent>
    </Card>
  );
}
