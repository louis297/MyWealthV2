import { type ReactNode, useEffect, useState } from "react";
import { Link } from "react-router";
import { CheckField, FilterBar, Muted, recordLinkClass, TextField } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { FieldMessages, isRefusal, noProblems, problemsOf } from "@/features/dueDiligence/problems";
import { type FundIncomeSummary, useGetFundIncomesQuery } from "@/features/fundTax/fundTaxApi";
import { useFundTaxPage } from "@/features/fundTax/FundTaxPage";
import { centsText, incomeText, taxLossOfTheDay } from "@/features/fundTax/fundTaxText";
import { NoTaxSettings } from "@/features/fundTax/NoTaxSettings";
import { waitsClass } from "@/features/managedFunds/fundText";
import { useListParams } from "@/features/managedFunds/useListParams";
import { Pager } from "@/shared/components/Pager";
import { useDebouncedValue } from "@/shared/hooks/useDebouncedValue";

function Days({ days }: { days: FundIncomeSummary[] }) {
  const { base } = useFundTaxPage();
  return (
    <Card className="gap-0 py-0">
      <CardContent className="px-0">
        <Table aria-label="Income by the day">
          <TableHeader>
            <TableRow>
              <TableHead>Day</TableHead>
              <TableHead className="whitespace-normal">Tax year</TableHead>
              <TableHead numeric className="whitespace-normal">Assessable income</TableHead>
              <TableHead numeric>Deductions</TableHead>
              <TableHead numeric className="whitespace-normal">Taxable amount</TableHead>
              <TableHead numeric className="whitespace-normal">Not income</TableHead>
              <TableHead numeric className="whitespace-normal">Imputation credits</TableHead>
              <TableHead numeric className="whitespace-normal">Foreign tax credits</TableHead>
              <TableHead />
            </TableRow>
          </TableHeader>
          <TableBody>
            {days.map((day) => (
              <TableRow key={day.date}>
                <TableCell>
                  <Link to={`${base}/income/${day.date}`} className={recordLinkClass}>{day.date}</Link>
                </TableCell>
                <TableCell>{day.taxYear}</TableCell>
                <TableCell numeric>{incomeText(day.assessableIncome)}</TableCell>
                <TableCell numeric>{incomeText(day.deductions)}</TableCell>
                <TableCell numeric>
                  {incomeText(day.taxableAmount)}
                  {day.taxableAmount < 0 ? <span className="block text-xs text-muted-foreground">{taxLossOfTheDay}</span> : null}
                </TableCell>
                <TableCell numeric>{incomeText(day.notIncomeAmount)}</TableCell>
                <TableCell numeric>{centsText(day.imputationCredits)}</TableCell>
                <TableCell numeric>{centsText(day.foreignTaxCredits)}</TableCell>
                <TableCell className={waitsClass}>{day.complete ? null : `Not complete (${day.incompleteLines})`}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </CardContent>
    </Card>
  );
}

/**
 * A filter with the messages of its 400 under it (FI19). It is as wide as the page below 640 px, as a field of the filter bar is, and
 * keeps its place on the line of the others when it has a message.
 */
function Filter({ messages, children }: { messages?: string[]; children: ReactNode }) {
  return (
    <div data-slot="form-part" className="flex w-full flex-col gap-1 self-start sm:w-auto">
      {children}
      <FieldMessages messages={messages} />
    </div>
  );
}

/** The tax year is typed, so it is sent once the typing stops. It follows the address when that changes from elsewhere. */
function TaxYearField({ value, onChange }: { value: string; onChange: (value: string) => void }) {
  const [text, setText] = useState(value);
  const [followed, setFollowed] = useState(value);
  const typed = useDebouncedValue(text, 300);
  if (value !== followed) {
    setFollowed(value);
    setText(value);
  }
  useEffect(() => {
    if (typed === text && typed.trim() !== value) {
      onChange(typed.trim());
    }
    // Only the end of the typing sends it: an address that changed from elsewhere is not written over.
  }, [typed]);
  return <TextField id="fund-income-tax-year" width="short" inputMode="numeric" label="Tax year" value={text} onChange={(event) => setText(event.target.value)} />;
}

function IncomeByTheDay() {
  const { fund } = useFundTaxPage();
  const { page, value, change, goTo } = useListParams();
  const [from, to, taxYear, complete] = [value("from"), value("to"), value("taxYear"), value("complete") === "false" ? "false" : ""];
  const { data, error } = useGetFundIncomesQuery({ fundId: fund.id, from, to, taxYear, complete, page, pageSize: 20 });
  const { fields, general } = isRefusal(error) ? problemsOf(error, ["From", "To", "TaxYear"]) : noProblems;

  return (
    <div className="flex flex-col gap-4">
      <Muted>
        What the fund earned on each day, as the platform works it out for tax. A day is worked out two days after it, stored once and
        never changed. Every amount is in NZD.
      </Muted>
      <FilterBar>
        <Filter messages={fields.From}>
          <TextField id="fund-income-from" width="short" type="date" label="From" value={from} onChange={(event) => change({ from: event.target.value })} />
        </Filter>
        <Filter messages={fields.To}>
          <TextField id="fund-income-to" width="short" type="date" label="To" value={to} onChange={(event) => change({ to: event.target.value })} />
        </Filter>
        <Filter messages={fields.TaxYear}>
          <TaxYearField value={taxYear} onChange={(year) => change({ taxYear: year })} />
        </Filter>
        <CheckField checked={complete === "false"} onChange={(event) => change({ complete: event.target.checked ? "false" : "" })}>
          Days that are not complete only
        </CheckField>
      </FilterBar>
      {error ? (
        isRefusal(error) ? <FieldMessages messages={general} /> : <Muted>The income of the fund could not be read.</Muted>
      ) : !data ? (
        <Muted>Loading…</Muted>
      ) : data.items.length === 0 ? (
        <Muted>{[from, to, taxYear, complete].some(Boolean) ? "No day matches these filters." : "No income is worked out yet."}</Muted>
      ) : (
        <Days days={data.items} />
      )}
      {error ? null : <Pager page={page} pageSize={20} totalCount={data?.totalCount ?? 0} onPage={goTo} />}
    </div>
  );
}

/** adviser-portal-fund-income "The tab Income" (FI18 to FI20): the fund incomes by the day, newest first. */
export function FundIncomeTab() {
  const { fund, settings } = useFundTaxPage();
  if (!settings) {
    return <NoTaxSettings />;
  }
  if (fund.incomeThrough === null) {
    return (
      <div className="flex flex-col gap-1">
        <Muted>No income is worked out yet.</Muted>
        {settings.state === "Pending" ? <Muted>{`The tax settings take effect on ${settings.multiRatePieFrom}.`}</Muted> : null}
      </div>
    );
  }
  return <IncomeByTheDay />;
}
