import { type ReactNode, useEffect, useState } from "react";
import { Muted } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { FieldMessages, isRefusal, noProblems, type Problems, problemsOf } from "@/features/dueDiligence/problems";
import { type InlandRevenueFile, useGetInlandRevenueFilesQuery } from "@/features/fundTax/fundTaxApi";
import { useFundTaxPage } from "@/features/fundTax/FundTaxPage";
import { fileKindWords } from "@/features/fundTax/fundTaxText";
import { Pager } from "@/shared/components/Pager";
import { formatInstant } from "@/shared/time/instant";

/** Point 8: the 12 digits that the Fund Tax Return Report prints, and a button that copies all 64. */
function Hash({ sha256 }: { sha256: string }) {
  const [isCopied, setIsCopied] = useState(false);

  useEffect(() => {
    if (!isCopied) {
      return;
    }
    const timer = setTimeout(() => setIsCopied(false), 2000);
    return () => clearTimeout(timer);
  }, [isCopied]);

  async function copy() {
    try {
      await navigator.clipboard.writeText(sha256);
      setIsCopied(true);
    } catch {
      // No clipboard, or the browser refused: the button stays "Copy".
    }
  }

  return (
    <span className="inline-flex items-center gap-2">
      <code className="text-xs">{sha256.slice(0, 12)}</code>
      <Button type="button" size="xs" variant="outline" onClick={() => void copy()}>{isCopied ? "Copied" : "Copy"}</Button>
    </span>
  );
}

function FilesTable({ files }: { files: InlandRevenueFile[] }) {
  return (
    <Card className="gap-0 py-0">
      <CardContent className="px-0">
        <Table aria-label="Inland Revenue files">
          <TableHeader>
            <TableRow>
              <TableHead>Made</TableHead>
              <TableHead>Kind</TableHead>
              <TableHead>Tax year</TableHead>
              <TableHead>Quarter</TableHead>
              <TableHead>Period end</TableHead>
              <TableHead numeric>Lines</TableHead>
              <TableHead numeric className="whitespace-normal">Without an IRD number</TableHead>
              <TableHead>Hash</TableHead>
              <TableHead>Made by</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {files.map((file) => (
              <TableRow key={file.id}>
                <TableCell>{formatInstant(file.madeAt)}</TableCell>
                <TableCell className="min-w-40 whitespace-normal">{fileKindWords[file.kind] ?? file.kind}</TableCell>
                <TableCell>{file.taxYear}</TableCell>
                <TableCell>{file.quarter === null ? null : `Quarter ${file.quarter}`}</TableCell>
                <TableCell>{file.periodEnd}</TableCell>
                <TableCell numeric>{file.lines}</TableCell>
                <TableCell numeric>{file.kind === "InvestorCertificates" ? file.investorNumbersMissing : null}</TableCell>
                <TableCell><Hash sha256={file.sha256} /></TableCell>
                <TableCell>{file.madeBy.name}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </CardContent>
    </Card>
  );
}

/**
 * adviser-portal-fund-tax-statements "Inland Revenue files" (TS3): the records of the files that were made, the newest first, on the tab
 * Tax years and on the page of a tax year. `filters` draws the filters of the place, with the messages of a 400 at each.
 */
export function InlandRevenueFilesList({
  kind,
  taxYear,
  page,
  onPage,
  none,
  filters,
}: {
  kind?: string;
  taxYear?: string;
  page: number;
  onPage: (page: number) => void;
  none: string;
  filters?: (messages: Problems["fields"]) => ReactNode;
}) {
  const { fund } = useFundTaxPage();
  const { data, error } = useGetInlandRevenueFilesQuery({ fundId: fund.id, kind, taxYear, page, pageSize: 20 });
  const { fields, general } = isRefusal(error) ? problemsOf(error, ["Kind", "TaxYear"]) : noProblems;
  return (
    <>
      <Muted>
        Each row says that a person made a file, and what it held. It does not say that the file was filed. The platform keeps no file: one
        is made again from the same rows, and its hash differs when a name, an address or an IRD number changed since.
      </Muted>
      {filters?.(fields)}
      {error ? (
        isRefusal(error) ? <FieldMessages messages={general} /> : <Muted>The files that were made could not be read.</Muted>
      ) : !data ? (
        <Muted>Loading…</Muted>
      ) : data.items.length === 0 ? (
        <Muted>{none}</Muted>
      ) : (
        <FilesTable files={data.items} />
      )}
      {error ? null : <Pager page={page} pageSize={20} totalCount={data?.totalCount ?? 0} onPage={onPage} />}
    </>
  );
}
