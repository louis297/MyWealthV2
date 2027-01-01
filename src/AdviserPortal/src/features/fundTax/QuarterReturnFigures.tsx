import { useState } from "react";
import { Link } from "react-router";
import { Muted, recordLinkClass, Section } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { type FundTaxQuarter, type QuarterReturn, useGetQuarterReturnQuery } from "@/features/fundTax/fundTaxApi";
import { useFundTaxPage } from "@/features/fundTax/FundTaxPage";
import { centsText, incomeText, notSet } from "@/features/fundTax/fundTaxText";
import { returnPositions, returnPositionsOfNothing } from "@/features/fundTax/inlandRevenuePositions";
import { type FileToMake, MakeInlandRevenueFile, SetIrdNumberFirst } from "@/features/fundTax/MakeInlandRevenueFile";
import { PositionsTable } from "@/features/fundTax/PositionsTable";
import { waitsClass } from "@/features/managedFunds/fundText";

/** TS16, TS17: what stands under the table. The day is that of the payment, named as the part Payment names it. */
function UnderTheTable({ figures }: { figures: QuarterReturn }) {
  return (
    <div className="flex flex-col gap-2 text-sm">
      <p>{`Tax payable of the quarter: ${centsText(figures.taxPayable)}`}</p>
      <p>{`One month after the quarter: ${figures.returnDueOn}`}</p>
      <Muted>The platform works the day out from the last day of the quarter. It sends no reminder and stops nothing on it.</Muted>
      {figures.fundIrdNumber === null ? (
        <p>
          {"IRD number of the fund: "}
          <span className={waitsClass}>{notSet}</span>
        </p>
      ) : (
        <p>{`IRD number of the fund: ${figures.fundIrdNumber}`}</p>
      )}
      <p>{`Attributed to nobody, with 8 decimals: ${incomeText(figures.unattributedAmount)}`}</p>
      {figures.incomeNotAttributed === 0 ? null : (
        <p className={waitsClass}>
          {`Position 18 is not 0.00: ${incomeText(figures.unattributedAmount)} of the income of this quarter was attributed to nobody. The platform worked out no tax on it.`}
        </p>
      )}
      {figures.complete ? null : (
        <p>{`This quarter was held and released. These days were not complete: ${figures.incompleteDays.join(", ")}.`}</p>
      )}
      <Muted>
        A unit holder who left is counted at 0% here, with the income and the credits as their own. The totals of the quarter above sum the
        lines as they were worked out, so their tax and their credits can be larger.
      </Muted>
      <Muted>
        Position 11 is rounded from the income of the fund, and positions 16 to 18 from its unit holders line by line, so the two can differ
        by a few cents.
      </Muted>
    </div>
  );
}

/** TS18: the file of these figures, and the files that were made of the quarters of the year. */
function PeriodicReturnFile({ figures }: { figures: QuarterReturn }) {
  const { base, mayWrite } = useFundTaxPage();
  const [file, setFile] = useState<FileToMake | null>(null);
  const { fundIrdNumber, fundTaxQuarterId, periodEnd, taxYear } = figures;
  return (
    <div className="flex flex-wrap items-center gap-x-4 gap-y-2 text-sm">
      {!mayWrite ? null : fundIrdNumber === null ? (
        <SetIrdNumberFirst />
      ) : (
        <Button type="button" size="sm" onClick={() => setFile({ body: { kind: "PeriodicReturn", fundTaxQuarterId }, periodEnd, fundIrdNumber })}>
          Make the periodic return file
        </Button>
      )}
      <Link to={`${base}/years?kind=PeriodicReturn&taxYear=${taxYear}`} className={recordLinkClass}>Files made</Link>
      {file ? <MakeInlandRevenueFile file={file} onClose={() => setFile(null)} /> : null}
    </div>
  );
}

function Figures({ quarter }: { quarter: FundTaxQuarter }) {
  const { fund } = useFundTaxPage();
  const { data, isError } = useGetQuarterReturnQuery({ fundId: fund.id, quarterId: quarter.id });
  return (
    <>
      <Muted>
        What this quarter comes to under the names and the positions of Inland Revenue&apos;s periodic return. Each figure is a sum of the
        rows the platform stored. The platform does not say that a figure is the one a return asks for.
      </Muted>
      {data ? (
        <>
          <PositionsTable label="Return figures" rows={returnPositions(data)} nothing={returnPositionsOfNothing} />
          <UnderTheTable figures={data} />
          <PeriodicReturnFile figures={data} />
        </>
      ) : (
        <Muted>{isError ? "The return figures could not be read." : "Loading…"}</Muted>
      )}
    </>
  );
}

/** adviser-portal-fund-tax-statements "Return figures" (TS15 to TS17), on the page of a quarter. */
export function QuarterReturnFigures({ quarter }: { quarter: FundTaxQuarter }) {
  return (
    <Section title="Return figures">
      {quarter.status === "Applied" ? <Figures quarter={quarter} /> : <Muted>A quarter has return figures once its tax is applied.</Muted>}
    </Section>
  );
}
