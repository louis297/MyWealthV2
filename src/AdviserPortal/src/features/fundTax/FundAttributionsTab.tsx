import { Link } from "react-router";
import { CheckField, FilterBar, Muted, recordLinkClass, TextField } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { FieldMessages, isRefusal, noProblems, problemsOf } from "@/features/dueDiligence/problems";
import { Filter, TaxYearField } from "@/features/fundTax/filters";
import { type FundAttributionSummary, useGetFundAttributionsQuery } from "@/features/fundTax/fundTaxApi";
import { useFundTaxPage } from "@/features/fundTax/FundTaxPage";
import { amountsIn, centsText, incomeText } from "@/features/fundTax/fundTaxText";
import { NoTaxSettings } from "@/features/fundTax/NoTaxSettings";
import { OneAccount, useOneAccount } from "@/features/fundTax/OneAccount";
import { waitsClass } from "@/features/managedFunds/fundText";
import { formatUnits } from "@/features/managedFunds/units";
import { useListParams } from "@/features/managedFunds/useListParams";
import { Pager } from "@/shared/components/Pager";

function Days({ days }: { days: FundAttributionSummary[] }) {
  const { base } = useFundTaxPage();
  const { accountId } = useOneAccount();
  const ofAccount = accountId ? `?accountId=${accountId}` : "";
  return (
    <Card className="gap-0 py-0">
      <CardContent className="px-0">
        <Table aria-label="Attribution by the day">
          <TableHeader>
            <TableRow>
              <TableHead>Day</TableHead>
              <TableHead className="whitespace-normal">Tax year</TableHead>
              <TableHead numeric className="whitespace-normal">Units on issue</TableHead>
              <TableHead numeric className="whitespace-normal">Taxable amount</TableHead>
              <TableHead numeric>Attributed</TableHead>
              <TableHead numeric className="whitespace-normal">Not attributed</TableHead>
              <TableHead numeric className="whitespace-normal">Imputation credits</TableHead>
              <TableHead numeric className="whitespace-normal">Foreign tax credits</TableHead>
              <TableHead numeric>Lines</TableHead>
              <TableHead />
            </TableRow>
          </TableHeader>
          <TableBody>
            {days.map((day) => (
              <TableRow key={day.date}>
                <TableCell>
                  <Link to={`${base}/attributions/${day.date}${ofAccount}`} className={recordLinkClass}>{day.date}</Link>
                </TableCell>
                <TableCell>{day.taxYear}</TableCell>
                <TableCell numeric>{formatUnits(day.unitsOnIssue)}</TableCell>
                <TableCell numeric>{incomeText(day.taxableAmount)}</TableCell>
                <TableCell numeric>{incomeText(day.attributedAmount)}</TableCell>
                <TableCell numeric>{incomeText(day.unattributedAmount)}</TableCell>
                <TableCell numeric>{centsText(day.imputationCredits)}</TableCell>
                <TableCell numeric>{centsText(day.foreignTaxCredits)}</TableCell>
                <TableCell numeric>{day.lineCount}</TableCell>
                <TableCell className={waitsClass}>{day.complete ? null : "Not complete"}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </CardContent>
    </Card>
  );
}

function AttributionByTheDay() {
  const { fund } = useFundTaxPage();
  const { page, value, change, goTo } = useListParams();
  const [from, to, taxYear, complete] = [value("from"), value("to"), value("taxYear"), value("complete") === "false" ? "false" : ""];
  const { data, error } = useGetFundAttributionsQuery({ fundId: fund.id, from, to, taxYear, complete, page, pageSize: 20 });
  const { fields, general } = isRefusal(error) ? problemsOf(error, ["From", "To", "TaxYear"]) : noProblems;

  return (
    <div className="flex flex-col gap-4">
      <div className="flex flex-col gap-1">
        <p className="text-sm">{fund.attributedThrough === null ? "No day is attributed yet." : `Attributed through ${fund.attributedThrough}.`}</p>
        <Muted>
          The income of a day is shared among the accounts on the unit register by the units each held at the end of the day before. An
          attribution is stored once and is never changed.
        </Muted>
        <Muted>{amountsIn(fund.baseCurrency)}</Muted>
      </div>
      <FilterBar>
        <Filter messages={fields.From}>
          <TextField id="attribution-from" width="short" type="date" label="From" value={from} onChange={(event) => change({ from: event.target.value })} />
        </Filter>
        <Filter messages={fields.To}>
          <TextField id="attribution-to" width="short" type="date" label="To" value={to} onChange={(event) => change({ to: event.target.value })} />
        </Filter>
        <Filter messages={fields.TaxYear}>
          <TaxYearField id="attribution-tax-year" value={taxYear} onChange={(year) => change({ taxYear: year })} />
        </Filter>
        <CheckField checked={complete === "false"} onChange={(event) => change({ complete: event.target.checked ? "false" : "" })}>
          Incomplete days only
        </CheckField>
      </FilterBar>
      <OneAccount words="Each day opens on the line of one account." all="All accounts" />
      {error ? (
        isRefusal(error) ? <FieldMessages messages={general} /> : <Muted>The attribution of the fund could not be read.</Muted>
      ) : !data ? (
        <Muted>Loading…</Muted>
      ) : data.items.length === 0 ? (
        <Muted>{[from, to, taxYear, complete].some(Boolean) ? "No day matches these filters." : "No day of this fund is attributed yet."}</Muted>
      ) : (
        <Days days={data.items} />
      )}
      {error ? null : <Pager page={page} pageSize={20} totalCount={data?.totalCount ?? 0} onPage={goTo} />}
    </div>
  );
}

/** adviser-portal-fund-tax "The tab Attribution" (FT2, FT5): the fund attributions by the day, newest first. */
export function FundAttributionsTab() {
  const { settings } = useFundTaxPage();
  return settings ? <AttributionByTheDay /> : <NoTaxSettings />;
}
