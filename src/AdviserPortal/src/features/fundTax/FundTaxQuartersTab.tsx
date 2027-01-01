import { Link } from "react-router";
import { CheckField, FilterBar, Muted, recordLinkClass, SelectField } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { SelectItem } from "@/components/ui/select";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { FieldMessages, isRefusal, noProblems, problemsOf } from "@/features/dueDiligence/problems";
import { Filter, TaxYearField } from "@/features/fundTax/filters";
import { type FundTaxQuarterSummary, useGetFundTaxQuartersQuery } from "@/features/fundTax/fundTaxApi";
import { useFundTaxPage } from "@/features/fundTax/FundTaxPage";
import {
  amountsIn,
  centsText,
  dayNotComplete,
  daysOf,
  incomeText,
  paymentOf,
  quarterName,
  quarterStatusWords,
  twoDaysSentence,
} from "@/features/fundTax/fundTaxText";
import { NoTaxSettings } from "@/features/fundTax/NoTaxSettings";
import { waitsClass } from "@/features/managedFunds/fundText";
import { useListParams } from "@/features/managedFunds/useListParams";
import { Pager } from "@/shared/components/Pager";
import { cn } from "cn";

function QuarterRow({ quarter }: { quarter: FundTaxQuarterSummary }) {
  const { base } = useFundTaxPage();
  const payment = paymentOf(quarter);
  return (
    <TableRow>
      <TableCell>
        <Link to={`${base}/quarters/${quarter.id}`} className={recordLinkClass}>{quarterName(quarter)}</Link>
        <span className="block text-xs text-muted-foreground">{daysOf(quarter)}</span>
      </TableCell>
      <TableCell>
        <span className={quarter.status === "Held" ? waitsClass : undefined}>{quarterStatusWords[quarter.status] ?? quarter.status}</span>
        {quarter.complete ? null : <span className={cn("block text-xs", waitsClass)}>{dayNotComplete}</span>}
      </TableCell>
      <TableCell numeric>{quarter.lineCount}</TableCell>
      <TableCell numeric>{incomeText(quarter.attributedAmount)}</TableCell>
      <TableCell numeric>{quarter.taxPayable === null ? null : centsText(quarter.taxPayable)}</TableCell>
      <TableCell>{quarter.appliedDay}</TableCell>
      <TableCell className="whitespace-normal">
        <span className={payment.waits ? waitsClass : undefined}>{payment.words}</span>
      </TableCell>
      <TableCell>{quarter.paymentDueOn}</TableCell>
      <TableCell>{quarter.adjustmentDueOn}</TableCell>
    </TableRow>
  );
}

function Quarters() {
  const { fund } = useFundTaxPage();
  const { page, value, change, goTo } = useListParams();
  const [status, taxYear, open] = [value("status"), value("taxYear"), value("open") === "true"];
  const { data, error } = useGetFundTaxQuartersQuery({ fundId: fund.id, status, taxYear, open, page, pageSize: 20 });
  const { fields, general } = isRefusal(error) ? problemsOf(error, ["Status", "TaxYear"]) : noProblems;
  const none = fund.unit ? "No quarter of this fund is worked out yet." : "A fund with no unit has no tax quarter.";

  return (
    <div className="flex flex-col gap-4">
      <div className="flex flex-col gap-1">
        <Muted>
          The tax of a quarter is worked out when every day of it is attributed. The valuation run applies it when it next deals a pricing
          day of the fund, at the unit price of that day.
        </Muted>
        <Muted>{amountsIn(fund.baseCurrency)}</Muted>
      </div>
      <FilterBar>
        <Filter messages={fields.Status}>
          <SelectField id="quarters-status" label="Status" value={status} onChange={(event) => change({ status: event.target.value })}>
            <SelectItem value="">All</SelectItem>
            {Object.entries(quarterStatusWords).map(([name, words]) => <SelectItem key={name} value={name}>{words}</SelectItem>)}
          </SelectField>
        </Filter>
        <Filter messages={fields.TaxYear}>
          <TaxYearField id="quarters-tax-year" value={taxYear} onChange={(year) => change({ taxYear: year })} />
        </Filter>
        <CheckField checked={open} onChange={(event) => change({ open: event.target.checked ? "true" : "" })}>Open quarters only</CheckField>
      </FilterBar>
      {error ? (
        isRefusal(error) ? <FieldMessages messages={general} /> : <Muted>The quarters of the fund could not be read.</Muted>
      ) : !data ? (
        <Muted>Loading…</Muted>
      ) : data.items.length === 0 ? (
        <Muted>{status || taxYear || open ? "No quarter matches these filters." : none}</Muted>
      ) : (
        <>
          <Card className="gap-0 py-0">
            <CardContent className="px-0">
              <Table aria-label="Quarters">
                <TableHeader>
                  <TableRow>
                    <TableHead>Quarter</TableHead>
                    <TableHead>Status</TableHead>
                    <TableHead numeric>Lines</TableHead>
                    <TableHead numeric>Attributed</TableHead>
                    <TableHead numeric className="whitespace-normal">For Inland Revenue</TableHead>
                    <TableHead>Applied on</TableHead>
                    <TableHead>Payment</TableHead>
                    <TableHead className="whitespace-normal">One month after</TableHead>
                    <TableHead className="whitespace-normal">Two months after</TableHead>
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {data.items.map((quarter) => <QuarterRow key={quarter.id} quarter={quarter} />)}
                </TableBody>
              </Table>
            </CardContent>
          </Card>
          <Muted>{twoDaysSentence}</Muted>
        </>
      )}
      {error ? null : <Pager page={page} pageSize={20} totalCount={data?.totalCount ?? 0} onPage={goTo} />}
    </div>
  );
}

/** adviser-portal-fund-tax "The tab Quarters" (FT6): the fund tax quarters, the latest first. */
export function FundTaxQuartersTab() {
  const { settings } = useFundTaxPage();
  return settings ? <Quarters /> : <NoTaxSettings />;
}
