import { useState } from "react";
import { Link, useParams } from "react-router";
import { DetailGrid, DetailItem, Muted, recordLinkClass, Section } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { isNotFound, isRefusal } from "@/features/dueDiligence/problems";
import { type FundTaxYear, useGetFundTaxYearQuery } from "@/features/fundTax/fundTaxApi";
import { useFundTaxPage } from "@/features/fundTax/FundTaxPage";
import { amountsIn, daysOf, notSet, quarterStatusWords } from "@/features/fundTax/fundTaxText";
import { FundTaxYearUnitHolders } from "@/features/fundTax/FundTaxYearUnitHolders";
import { InlandRevenueFilesList } from "@/features/fundTax/InlandRevenueFilesList";
import { yearPositions, yearPositionsOfNothing } from "@/features/fundTax/inlandRevenuePositions";
import { type FileToMake, MakeInlandRevenueFile, SetIrdNumberFirst } from "@/features/fundTax/MakeInlandRevenueFile";
import { NoTaxSettings } from "@/features/fundTax/NoTaxSettings";
import { PositionsTable } from "@/features/fundTax/PositionsTable";
import { YearState } from "@/features/fundTax/YearState";
import { waitsClass } from "@/features/managedFunds/fundText";

/** TS4: the year, how far it has come, and the two days that the platform works out and does nothing on (point 7). */
function Head({ year }: { year: FundTaxYear }) {
  const { base } = useFundTaxPage();
  return (
    <Section title={`Tax year ${year.taxYear}`}>
      <div className="flex flex-col gap-3">
        <p className="flex flex-wrap gap-x-4 gap-y-1 text-sm">
          <span>{daysOf(year)}</span>
          <YearState year={year} />
          <Link to={`${base}/years`} className={recordLinkClass}>All tax years</Link>
        </p>
        {year.final ? null : (
          <p className="text-sm">The year is not final. The figures are of the quarters applied so far, and no file of the year can be made.</p>
        )}
        {year.complete ? null : (
          <p className="text-sm">
            A quarter of this year was held and released: a day of its income was not complete. The figures are what the platform did.
          </p>
        )}
        <Card>
          <CardContent>
            <DetailGrid>
              <DetailItem label="IRD number of the fund">
                {year.fundIrdNumber ?? (
                  <>
                    <span className={waitsClass}>{notSet}</span>
                    {" · "}
                    <Link to={base} className={recordLinkClass}>Overview</Link>
                  </>
                )}
              </DetailItem>
              <DetailItem label="Currency">{year.currency}</DetailItem>
              <DetailItem label="15 May after the tax year">{year.informationDueOn}</DetailItem>
              <DetailItem label="31 May after the tax year">{year.statementsDueOn}</DetailItem>
            </DetailGrid>
          </CardContent>
        </Card>
        <Muted>
          The platform works these two days out from the tax year: the first for the yearly information for Inland Revenue, the second for the
          statements to unit holders. It sends no reminder and stops nothing on either day.
        </Muted>
        <Muted>{amountsIn(year.currency)}</Muted>
      </div>
    </Section>
  );
}

function Quarters({ year }: { year: FundTaxYear }) {
  const { base } = useFundTaxPage();
  return (
    <Section title="Quarters">
      <Card className="gap-0 py-0">
        <CardContent className="px-0">
          <Table aria-label="Quarters">
            <TableHeader>
              <TableRow>
                <TableHead>Quarter</TableHead>
                <TableHead>Days</TableHead>
                <TableHead>Status</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {year.quarters.map((quarter) => (
                <TableRow key={quarter.id}>
                  <TableCell>
                    <Link to={`${base}/quarters/${quarter.id}`} className={recordLinkClass}>{`Quarter ${quarter.quarter}`}</Link>
                  </TableCell>
                  <TableCell>{daysOf(quarter)}</TableCell>
                  <TableCell>
                    <span className={quarter.status === "Held" ? waitsClass : undefined}>{quarterStatusWords[quarter.status] ?? quarter.status}</span>
                  </TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </CardContent>
      </Card>
    </Section>
  );
}

/** TS5. Nothing of it is added up here: the two tables that the server says are equal show both figures as they came. */
function Figures({ year }: { year: FundTaxYear }) {
  return (
    <Section title="The year">
      <Muted>
        The sums of the tax summaries of this fund&apos;s unit holders, under the names and the positions of Inland Revenue&apos;s annual
        reconciliation. The platform does not say that a figure is the one a return asks for.
      </Muted>
      <PositionsTable label="The year" rows={yearPositions(year)} nothing={yearPositionsOfNothing} />
      <Muted>Position 13 holds every line that the fund did not tax: of a unit holder who left, and of one who notified 0%.</Muted>
    </Section>
  );
}

/** TS10: the two files of the year, or what it waits for. The server decides; this says what to do before it is asked. */
function MakeFiles({ year, onMake }: { year: FundTaxYear; onMake: (file: FileToMake) => void }) {
  if (year.fundIrdNumber === null) {
    return <SetIrdNumberFirst />;
  }
  if (!year.final) {
    return <p className="text-sm">The files of a tax year can be made when the year is final.</p>;
  }
  if (year.certificateCount === 0) {
    return <p className="text-sm">No unit holder has a certificate for this tax year.</p>;
  }
  const { taxYear, periodEnd, fundIrdNumber, certificateCount, holdersWithoutIrdNumber } = year;
  return (
    <div className="flex flex-wrap gap-2">
      <Button
        type="button" size="sm"
        onClick={() => onMake({ body: { kind: "InvestorCertificates", taxYear }, periodEnd, fundIrdNumber, certificateCount, holdersWithoutIrdNumber })}
      >
        Make the certificates file
      </Button>
      <Button type="button" size="sm" onClick={() => onMake({ body: { kind: "AnnualReconciliation", taxYear }, periodEnd, fundIrdNumber })}>
        Make the annual reconciliation file
      </Button>
    </div>
  );
}

/** The files of the year. Their page is not in the address, which has the filter and the page of the unit holders. */
function Files({ year }: { year: FundTaxYear }) {
  const { mayWrite } = useFundTaxPage();
  const [page, setPage] = useState(1);
  const [file, setFile] = useState<FileToMake | null>(null);
  return (
    <Section title="Files of this tax year">
      {mayWrite ? <MakeFiles year={year} onMake={setFile} /> : null}
      <InlandRevenueFilesList taxYear={String(year.taxYear)} page={page} onPage={setPage} none="No file was made." />
      {mayWrite ? (
        <Muted>
          {"The Fund Tax Statement of every unit holder of a tax year is made by one batch, and the Fund Tax Return Report prints these figures for the firm's records. Both are asked for on the "}
          <Link to="/reports" className={recordLinkClass}>Reports page</Link>
          .
        </Muted>
      ) : null}
      {/* Beside the buttons: a refusal stays in view when the year, read again, has them no more. */}
      {file ? <MakeInlandRevenueFile file={file} onClose={() => setFile(null)} /> : null}
    </Section>
  );
}

function YearOfFund({ taxYear }: { taxYear: string }) {
  const { fund } = useFundTaxPage();
  const { data, error } = useGetFundTaxYearQuery({ fundId: fund.id, taxYear });
  // What the server refuses is no year, and what it does not find has no quarter of the fund in it.
  if (isNotFound(error) || isRefusal(error)) {
    return <Muted>Not found</Muted>;
  }
  if (!data) {
    return <Muted>{error ? "The tax year could not be read." : "Loading…"}</Muted>;
  }
  return (
    <div className="flex flex-col gap-6">
      <Head year={data} />
      <Quarters year={data} />
      <Figures year={data} />
      <FundTaxYearUnitHolders year={data} />
      <Files year={data} />
    </div>
  );
}

/** adviser-portal-fund-tax-statements "The page of a tax year" (TS4 to TS9), under the tab Tax years. */
export function FundTaxYearPage() {
  const { taxYear = "" } = useParams();
  const { settings } = useFundTaxPage();
  return settings ? <YearOfFund taxYear={taxYear} /> : <NoTaxSettings />;
}
