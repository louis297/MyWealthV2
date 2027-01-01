import type { ReactNode } from "react";
import { Link } from "react-router";
import { Muted, recordLinkClass, StatusBadge } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import type { FundTaxSummary } from "@/features/accounts/accountsApi";
import { incomeLabel, inNzd, takenByUnits, unsigned } from "@/features/accounts/fundTaxWords";

/** customer-portal-fund-tax C165 to C170: one tax year of an account in one fund. Every figure is a field of the read. */
export function FundTaxYear({ summary }: { summary: FundTaxSummary }) {
  const { final, attributedIncome, netTax } = summary;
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

function Part({ title, children }: { title: string; children: ReactNode }) {
  return (
    <div className="flex flex-col gap-2">
      <h4 className="text-sm font-medium">{title}</h4>
      {children}
    </div>
  );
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
