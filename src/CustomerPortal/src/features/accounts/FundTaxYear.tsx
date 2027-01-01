import type { ReactNode } from "react";
import { Link } from "react-router";
import { Muted, recordLinkClass, StatusBadge } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import type { FundTaxSummary } from "@/features/accounts/accountsApi";
import { FundTaxQuarters } from "@/features/accounts/FundTaxQuarters";
import { incomeLabel, inNzd, isTaxed, takenByUnits, unsigned } from "@/features/accounts/fundTaxWords";

const quarters = "Each quarter";

/** customer-portal-fund-tax C165 to C170: one tax year of an account in one fund. Every figure is a field of the read. */
export function FundTaxYear({ summary }: { summary: FundTaxSummary }) {
  const { final, attributedIncome, netTax, lines } = summary;
  return (
    <Card>
      <CardContent className="flex flex-col gap-5">
        <div className="flex flex-col gap-2">
          <div className="flex flex-wrap items-center gap-x-3 gap-y-1">
            <h3 className="text-base font-medium">{`${summary.managedFundName} (${summary.symbol})`}</h3>
            <StatusBadge status={final ? "Final" : "Year so far"} tone={final ? "done" : "progress"} />
          </div>
          {final ? null : (
            <Muted>
              {`Through ${summary.through}. These figures can still change until the fund has applied the tax of the last quarter of the tax year.`}
            </Muted>
          )}
        </div>
        <Part title={final ? "Total for the year" : "Total so far"}>
          <Figures
            rows={[
              [incomeLabel(attributedIncome), unsigned(attributedIncome)],
              ["Tax before credits", inNzd(summary.grossTax)],
              ["Foreign tax credits used", inNzd(summary.foreignTaxCreditsUsed)],
              ["Imputation credits used", inNzd(summary.imputationCreditsUsed)],
              [netTax < 0 ? "Net tax credited to you" : "Net tax paid for you", unsigned(netTax)],
              ["How the tax was taken", takenByUnits(summary)],
              [
                final ? "Rate at the end of the year" : "Rate of the latest quarter",
                `${summary.rateAtYearEnd} %`,
                summary.rateChanged ? "Your rate changed in the year." : undefined,
              ],
              ["Reference", summary.certificateReference, "The same reference is on your Fund Tax Statement."],
            ]}
          />
        </Part>
        {summary.byRate.length > 1 ? <RatesPart byRate={summary.byRate} /> : null}
        {final && summary.foreignTaxCreditsNotUsed > 0 ? (
          <p className="text-sm">
            {`Foreign tax credits the fund did not use: ${inNzd(summary.foreignTaxCreditsNotUsed)}. The fund pays none of them out and carries none past the end of the tax year.`}
          </p>
        ) : null}
        {lines.every(isTaxed) ? null : <NotTaxedPart summary={summary} />}
        <Part title={quarters}>
          <PartTable>
            <FundTaxQuarters title={quarters} lines={lines} />
          </PartTable>
          <Muted>
            A quarter is listed once the fund has applied its tax, which is after the quarter ends. Units cancelled for tax count as
            money out in "Value and return" on this page, and units issued for a tax credit as money in.
          </Muted>
        </Part>
        {final ? (
          <Muted>
            The Fund Tax Statement of this tax year can be made on the{" "}
            <Link to="/reports" className={recordLinkClass}>Reports</Link> page. It covers all your accounts.
          </Muted>
        ) : null}
      </CardContent>
    </Card>
  );
}

/** C167: what was taxed at each rate, the lowest first as the server sends it. */
function RatesPart({ byRate }: Pick<FundTaxSummary, "byRate">) {
  const title = "At each rate";
  return (
    <Part title={title}>
      <PartTable>
        <Table aria-label={title}>
          <TableHeader>
            <TableRow>
              <TableHead>Rate</TableHead>
              <TableHead numeric>Taxable income</TableHead>
              <TableHead numeric>Tax before credits</TableHead>
              <TableHead numeric>Credits used</TableHead>
              <TableHead numeric>Net tax</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {byRate.map((rate) => (
              <TableRow key={rate.ratePercent}>
                <TableCell>{`${rate.ratePercent} %`}</TableCell>
                <TableCell numeric>{inNzd(rate.attributedIncome)}</TableCell>
                <TableCell numeric>{inNzd(rate.grossTax)}</TableCell>
                <TableCell numeric>{inNzd(rate.creditsUsed)}</TableCell>
                <TableCell numeric>{inNzd(rate.netTax)}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </PartTable>
    </Part>
  );
}

/** C168: the income of a year that the fund paid no tax on, with its credits. */
function NotTaxedPart({ summary }: { summary: FundTaxSummary }) {
  const left = summary.lines.some((line) => line.outcome === "Exited");
  return (
    <Part title="Not taxed by the fund">
      <Figures
        rows={[
          [incomeLabel(summary.zeroRatedIncome), unsigned(summary.zeroRatedIncome)],
          ["Foreign tax credits", inNzd(summary.zeroRatedForeignTaxCredits)],
          ["Imputation credits", inNzd(summary.zeroRatedImputationCredits)],
          ...(left ? [["Paid to Inland Revenue as tax when you left", inNzd(summary.exitPayment)] as [string, string]] : []),
        ]}
      />
      <Muted>
        The fund paid no tax on this income and used none of these credits. The Fund Tax Statement of the tax year shows them for
        your own tax return.
      </Muted>
    </Part>
  );
}

function Part({ title, children }: { title: string; children: ReactNode }) {
  return (
    <div className="flex flex-col gap-2">
      <h4 className="text-sm font-medium">{title}</h4>
      {children}
    </div>
  );
}

/** A table in a card with text around it: its first words stand under the heading, and its columns are closer than in a card of its own. */
function PartTable({ children }: { children: ReactNode }) {
  return <div className="-mx-3 [&_td]:px-3 [&_th]:px-3">{children}</div>;
}

/** Labels with their values, each on a line of its own in a wide window, and a note under a value. */
function Figures({ rows }: { rows: [label: string, value: string, note?: string][] }) {
  return (
    <dl className="flex flex-col gap-1.5 text-sm">
      {rows.map(([label, value, note]) => (
        <div key={label} className="grid gap-x-4 sm:grid-cols-[14rem_1fr]">
          <dt className="text-muted-foreground">{label}</dt>
          <dd className="tabular-nums">
            {value}
            {note ? <span className="block text-xs text-muted-foreground">{note}</span> : null}
          </dd>
        </div>
      ))}
    </dl>
  );
}
