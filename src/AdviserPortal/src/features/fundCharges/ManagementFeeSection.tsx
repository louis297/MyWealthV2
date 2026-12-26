import { useState } from "react";
import { Link } from "react-router";
import { Muted, recordLinkClass, Section } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import {
  type ManagementFeeRate,
  useGetFundChargeAccrualsQuery,
  useGetManagementFeeRatesQuery,
  useRemoveManagementFeeRateMutation,
} from "@/features/fundCharges/fundChargesApi";
import { rateStateWords, rateText } from "@/features/fundCharges/fundChargeText";
import { FundDialog } from "@/features/managedFunds/FundDialog";
import { useFundPage } from "@/features/managedFunds/ManagedFundPage";
import { cn } from "cn";

/** The rate of today and, beside it, the newest day accrued. */
function Now() {
  const { fund } = useFundPage();
  const { data, isError } = useGetFundChargeAccrualsQuery({ fundId: fund.id, kind: "ManagementFee", pageSize: 1 });
  const newest = data?.items[0];
  const fee = fund.managementFee;
  return (
    <div className="flex flex-wrap gap-x-6 gap-y-1 text-sm">
      <p>
        {fee
          ? `Rate today: ${rateText(fee.ratePercent)}, from ${fee.effectiveFrom}`
          : "No rate: the fund is charged no management fee."}
      </p>
      {data ? <p>{newest ? `Accrued through ${newest.date}` : "Nothing accrued yet."}</p> : null}
      {isError ? <Muted>What is accrued could not be read.</Muted> : null}
    </div>
  );
}

function RateTable({ rates, onRemove }: { rates: ManagementFeeRate[]; onRemove: (rate: ManagementFeeRate) => void }) {
  const { base, mayChange } = useFundPage();
  return (
    <Card className="gap-0 py-0">
      <CardContent className="px-0">
        <Table aria-label="Management fee rates">
          <TableHeader>
            <TableRow>
              <TableHead>From</TableHead>
              <TableHead numeric>Rate</TableHead>
              <TableHead>State</TableHead>
              {mayChange ? <TableHead /> : null}
            </TableRow>
          </TableHeader>
          <TableBody>
            {rates.map((rate) => (
              <TableRow key={rate.id}>
                <TableCell>{rate.effectiveFrom}</TableCell>
                <TableCell numeric>{rateText(rate.ratePercent)}</TableCell>
                <TableCell>{rateStateWords[rate.state] ?? rate.state}</TableCell>
                {mayChange ? (
                  <TableCell>
                    {rate.state === "Pending" ? (
                      <div className="flex items-center gap-3">
                        <Link to={`${base}/charges/rates/${rate.id}/edit`} className={recordLinkClass}>Edit</Link>
                        <Button type="button" size="sm" variant="outline" onClick={() => onRemove(rate)}>Remove</Button>
                      </div>
                    ) : null}
                  </TableCell>
                ) : null}
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </CardContent>
    </Card>
  );
}

/** adviser-portal-fund-charges "Management fee" (FC2, FC3). */
export function ManagementFeeSection() {
  const { fund, base, mayChange } = useFundPage();
  const { data, isError, refetch } = useGetManagementFeeRatesQuery(fund.id);
  const [remove] = useRemoveManagementFeeRateMutation();
  const [removing, setRemoving] = useState<ManagementFeeRate | null>(null);

  async function onRemove(rateId: string) {
    try {
      await remove({ fundId: fund.id, rateId }).unwrap();
    } catch (error: unknown) {
      // The rate may have taken effect or be gone since it was read.
      void refetch();
      throw error;
    }
  }

  return (
    <Section
      title="Management fee"
      actions={mayChange ? (
        <Link to={`${base}/charges/rates/new`} className={cn(buttonVariants({ size: "sm", variant: "outline" }))}>
          New rate from a day
        </Link>
      ) : null}
    >
      <Now />
      <Muted>
        The fee of a day is the rate, times the assets of the fund's valuation of that day, divided by 365. It is paid to the firm
        after each calendar month, by the platform.
      </Muted>
      {!data ? <Muted>{isError ? "The rates could not be read." : "Loading…"}</Muted> : null}
      {data && data.items.length > 0 ? <RateTable rates={data.items} onRemove={setRemoving} /> : null}
      <p className="text-sm">
        <Link to={`${base}/charges/accruals?kind=ManagementFee`} className={recordLinkClass}>Accruals by the day</Link>
      </p>
      {removing ? (
        <FundDialog
          title={`Remove the rate from ${removing.effectiveFrom}?`}
          sentences={["The rate before it, if there is one, stays in effect."]}
          action="Remove"
          send={() => onRemove(removing.id)}
          onClose={() => setRemoving(null)}
        />
      ) : null}
    </Section>
  );
}
