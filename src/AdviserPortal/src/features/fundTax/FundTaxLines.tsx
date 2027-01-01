import { Link } from "react-router";
import { FilterBar, Muted, recordLinkClass, Section, SelectField } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { SelectItem } from "@/components/ui/select";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { FieldMessages, isRefusal, noProblems, problemsOf } from "@/features/dueDiligence/problems";
import { ExitNoticesOfQuarter } from "@/features/fundTax/ExitNotice";
import { Filter } from "@/features/fundTax/filters";
import { type FundTaxLine, type FundTaxQuarter, useGetFundTaxLinesQuery } from "@/features/fundTax/fundTaxApi";
import { TaxLineRows } from "@/features/fundTax/FundTaxLineWorking";
import { useFundTaxPage } from "@/features/fundTax/FundTaxPage";
import { basisOptions, outcomeWords } from "@/features/fundTax/fundTaxText";
import { OneAccount, useOneAccount } from "@/features/fundTax/OneAccount";
import { useListParams } from "@/features/managedFunds/useListParams";
import { Pager } from "@/shared/components/Pager";

function LinesTable({ quarter, lines }: { quarter: FundTaxQuarter; lines: FundTaxLine[] }) {
  const { base } = useFundTaxPage();
  const { accountId } = useOneAccount();
  return (
    <Card className="gap-0 py-0">
      <CardContent className="@container px-0">
        <Table aria-label="Lines">
          <TableHeader>
            <TableRow>
              <TableHead>Customer</TableHead>
              <TableHead>Account</TableHead>
              <TableHead numeric>Attributed</TableHead>
              <TableHead>Rate</TableHead>
              <TableHead numeric>Tax</TableHead>
              <TableHead numeric>Net tax</TableHead>
              <TableHead>Outcome</TableHead>
              <TableHead numeric className="whitespace-normal">For Inland Revenue</TableHead>
              <TableHead />
            </TableRow>
          </TableHeader>
          <TableBody>
            {lines.map((line) => (
              // The address of one line opens its working; "All lines" draws it shut again.
              <TaxLineRows
                key={`${line.id} ${accountId}`}
                line={line}
                withAmount
                startsOpen={accountId !== ""}
                lead={
                  <>
                    <TableCell className="min-w-32 whitespace-normal">
                      <Link to={`/customers/${line.customerId}`} className={recordLinkClass}>{line.customerName}</Link>
                    </TableCell>
                    <TableCell className="whitespace-normal">
                      <Link to={`/accounts/${line.accountId}`} className={recordLinkClass}>{line.accountName}</Link>
                    </TableCell>
                  </>
                }
              >
                <Link to={`${base}/attributions?from=${quarter.from}&to=${quarter.to}&accountId=${line.accountId}`} className={recordLinkClass}>
                  Days of this quarter
                </Link>
              </TaxLineRows>
            ))}
          </TableBody>
        </Table>
      </CardContent>
    </Card>
  );
}

/** adviser-portal-fund-tax "The page of a quarter", Lines (FT11, FT13): the tax of each account, or of the one the address names. */
export function FundTaxLines({ quarter }: { quarter: FundTaxQuarter }) {
  const { fund } = useFundTaxPage();
  const { page, value, change, goTo } = useListParams();
  const { accountId } = useOneAccount();
  const [outcome, basis] = [value("outcome"), value("basis")];
  const { data, error } = useGetFundTaxLinesQuery({ fundId: fund.id, quarterId: quarter.id, accountId, outcome, basis, page, pageSize: 20 });
  const { fields, general } = isRefusal(error) ? problemsOf(error, ["Outcome", "Basis"]) : noProblems;
  const none = outcome || basis
    ? "No line matches these filters."
    : accountId ? "This account has no line in this quarter." : "No account was attributed income in this quarter.";

  return (
    <Section title="Lines">
      {(quarter.totals.exited ?? 0) > 0 ? <ExitNoticesOfQuarter quarter={quarter} /> : null}
      <FilterBar>
        <Filter messages={fields.Outcome}>
          <SelectField id="tax-lines-outcome" label="Outcome" value={outcome} onChange={(event) => change({ outcome: event.target.value })}>
            <SelectItem value="">All</SelectItem>
            {Object.entries(outcomeWords).map(([name, words]) => <SelectItem key={name} value={name}>{words}</SelectItem>)}
          </SelectField>
        </Filter>
        <Filter messages={fields.Basis}>
          <SelectField id="tax-lines-basis" label="Basis of the rate" value={basis} onChange={(event) => change({ basis: event.target.value })}>
            <SelectItem value="">All</SelectItem>
            {basisOptions.map(({ name, words }) => <SelectItem key={name} value={name}>{words}</SelectItem>)}
          </SelectField>
        </Filter>
      </FilterBar>
      <OneAccount words="Only one account." all="All lines" />
      {error ? (
        isRefusal(error) ? <FieldMessages messages={general} /> : <Muted>The lines of the quarter could not be read.</Muted>
      ) : !data ? (
        <Muted>Loading…</Muted>
      ) : data.items.length === 0 ? (
        <Muted>{none}</Muted>
      ) : (
        <LinesTable quarter={quarter} lines={data.items} />
      )}
      {error ? null : <Pager page={page} pageSize={20} totalCount={data?.totalCount ?? 0} onPage={goTo} />}
    </Section>
  );
}
