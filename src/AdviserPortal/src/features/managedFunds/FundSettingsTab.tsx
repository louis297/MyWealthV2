import { useState } from "react";
import { Link } from "react-router";
import { DetailGrid, DetailItem, Muted, recordLinkClass, Section } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { FundDialog } from "@/features/managedFunds/FundDialog";
import { useMoney } from "@/features/managedFunds/fundText";
import { useFundPage } from "@/features/managedFunds/ManagedFundPage";
import { type PricingSettings, useGetPricingSettingsQuery, useRemovePricingSettingsMutation } from "@/features/managedFunds/managedFundsApi";
import { weekdays } from "@/features/managedFunds/PricingTermsFields";
import { formatUnits } from "@/features/managedFunds/units";
import { thresholdText } from "@/features/pricingErrors/pricingErrorText";
import { cn } from "cn";

const stateWords: Record<string, string> = { InEffect: "In effect", Pending: "Not yet in effect" };

/** "Mon to Fri" for the five, else each day: "Mon, Wed". */
function daysText(days: string[]) {
  const short = weekdays.filter((day) => days.includes(day)).map((day) => day.slice(0, 3));
  return short.join() === "Mon,Tue,Wed,Thu,Fri" ? "Mon to Fri" : short.join(", ");
}

function Details() {
  const { fund, base, mayWrite } = useFundPage();
  return (
    <Section
      title="Details"
      actions={mayWrite ? <Link to={`${base}/edit`} className={cn(buttonVariants({ size: "sm", variant: "outline" }))}>Edit</Link> : null}
    >
      <Card>
        <CardContent>
          <DetailGrid>
            <DetailItem label="Name">{fund.name}</DetailItem>
            <DetailItem label="Start day">{fund.startDate}</DetailItem>
            <DetailItem label="Supervisor">{fund.supervisorName ?? "—"}</DetailItem>
            <DetailItem label="Custodian">{fund.custodianName ?? "—"}</DetailItem>
          </DetailGrid>
        </CardContent>
      </Card>
    </Section>
  );
}

function SettingsTable({ rows, onRemove }: { rows: PricingSettings[]; onRemove: (row: PricingSettings) => void }) {
  const { fund, base, mayChange } = useFundPage();
  const { money } = useMoney();
  return (
    <Card className="gap-0 py-0">
      <CardContent className="px-0">
        <Table aria-label="Pricing and dealing settings">
          <TableHeader>
            <TableRow>
              <TableHead>From</TableHead>
              <TableHead>State</TableHead>
              <TableHead>Pricing days</TableHead>
              <TableHead numeric className="whitespace-normal">Price decimals</TableHead>
              <TableHead numeric className="whitespace-normal">Unit decimals</TableHead>
              <TableHead numeric className="whitespace-normal">Price move limit</TableHead>
              <TableHead>Cut-off</TableHead>
              <TableHead numeric className="whitespace-normal">Least application</TableHead>
              <TableHead numeric className="whitespace-normal">Least holding</TableHead>
              <TableHead numeric className="whitespace-normal">Materiality threshold</TableHead>
              <TableHead numeric className="whitespace-normal">Least compensation</TableHead>
              {mayChange ? <TableHead /> : null}
            </TableRow>
          </TableHeader>
          <TableBody>
            {rows.map((row) => (
              <TableRow key={row.id}>
                <TableCell>{row.effectiveFrom ?? "The fund's first day"}</TableCell>
                <TableCell className="min-w-24 whitespace-normal">{stateWords[row.state] ?? row.state}</TableCell>
                <TableCell>{daysText(row.pricingWeekdays)}</TableCell>
                <TableCell numeric>{row.priceDecimals}</TableCell>
                <TableCell numeric>{row.unitDecimals}</TableCell>
                <TableCell numeric>{`${row.priceMoveLimitPercent}%`}</TableCell>
                <TableCell>{`${row.cutOffTime} UTC`}</TableCell>
                <TableCell numeric>{money(row.minimumApplicationAmount, fund.baseCurrency)}</TableCell>
                <TableCell numeric>{formatUnits(row.minimumHoldingUnits)}</TableCell>
                <TableCell numeric>{thresholdText(row.pricingErrorThresholdPercent)}</TableCell>
                <TableCell numeric>
                  {row.minimumCompensationAmount === 0 ? "None" : money(row.minimumCompensationAmount, fund.baseCurrency)}
                </TableCell>
                {mayChange ? (
                  <TableCell>
                    {row.state === "Pending" ? (
                      <div className="flex items-center gap-3">
                        <Link to={`${base}/settings/pricing/${row.id}/edit`} className={recordLinkClass}>Edit</Link>
                        <Button type="button" size="sm" variant="outline" onClick={() => onRemove(row)}>Remove</Button>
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

function PricingAndDealing() {
  const { fund, base, mayChange } = useFundPage();
  const { data, isError, refetch } = useGetPricingSettingsQuery(fund.id);
  const [remove] = useRemovePricingSettingsMutation();
  const [removing, setRemoving] = useState<PricingSettings | null>(null);

  async function onRemove(settingsId: string) {
    try {
      await remove({ fundId: fund.id, settingsId }).unwrap();
    } catch (error: unknown) {
      // The row may have taken effect or be gone since it was read.
      void refetch();
      throw error;
    }
  }

  return (
    <Section
      title="Pricing and dealing settings"
      actions={mayChange ? (
        <Link to={`${base}/settings/pricing/new`} className={cn(buttonVariants({ size: "sm", variant: "outline" }))}>
          New settings from a day
        </Link>
      ) : null}
    >
      {data ? <SettingsTable rows={data.items} onRemove={setRemoving} /> : <Muted>{isError ? "The settings could not be read." : "Loading…"}</Muted>}
      {removing ? (
        <FundDialog
          title={`Remove the settings from ${removing.effectiveFrom}?`}
          sentences={["The settings before them stay in effect."]}
          action="Remove"
          send={() => onRemove(removing.id)}
          onClose={() => setRemoving(null)}
        />
      ) : null}
    </Section>
  );
}

/** adviser-portal-managed-funds "Settings" (FU28, FU29). */
export function FundSettingsTab() {
  const { fund } = useFundPage();
  return (
    <div className="flex flex-col gap-6">
      <Details />
      {fund.unit ? <PricingAndDealing /> : null}
    </div>
  );
}
