import { Link } from "react-router";
import { recordLinkClass, Section } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { useMoney } from "@/features/managedFunds/fundText";
import { askedFor, kindWords } from "@/features/unitDealing/dealingText";
import { FundName } from "@/features/unitDealing/FundName";
import { type DealingInstructionListArgs, useGetDealingInstructionsQuery } from "@/features/unitDealing/unitDealingApi";

/** The instructions of an account that wait for their price. */
export const waitingOf = (accountId: string): DealingInstructionListArgs => ({ accountId, status: "Waiting", pageSize: 100 });

/** adviser-portal-fund-dealing UD19: the waiting instructions of an account, in its section In progress. */
export function AccountInstructionsSection({ accountId }: { accountId: string }) {
  const { data } = useGetDealingInstructionsQuery(waitingOf(accountId));
  const { money } = useMoney();
  if (!data || data.items.length === 0) {
    return null;
  }

  return (
    <Section title="Applications and redemptions">
      <Card className="gap-0 py-0">
        <CardContent className="px-0">
          <Table aria-label="Applications and redemptions">
            <TableHeader>
              <TableRow>
                <TableHead>Kind</TableHead>
                <TableHead>Fund</TableHead>
                <TableHead numeric>Asked for</TableHead>
                <TableHead>Pricing day</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {data.items.map((item) => (
                <TableRow key={item.id}>
                  <TableCell>
                    <Link to={`/dealing-instructions/${item.id}`} className={recordLinkClass}>{kindWords[item.kind] ?? item.kind}</Link>
                  </TableCell>
                  <TableCell>
                    <FundName item={item} />
                  </TableCell>
                  <TableCell numeric>{askedFor(item, money)}</TableCell>
                  <TableCell>{item.pricingDay}</TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </CardContent>
      </Card>
    </Section>
  );
}
