import { useState } from "react";
import { Link } from "react-router";
import { CheckField, Muted, recordLinkClass, Section } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { FieldMessages, isRefusal, problemsOf } from "@/features/dueDiligence/problems";
import { CertificateDialog } from "@/features/fundTax/CertificateDialog";
import { type FundTaxYear, type FundTaxYearUnitHolder, useGetFundTaxYearUnitHoldersQuery } from "@/features/fundTax/fundTaxApi";
import { useFundTaxPage } from "@/features/fundTax/FundTaxPage";
import { centsText, missingWords, rateChangedSentence } from "@/features/fundTax/fundTaxText";
import { OneAccount, useOneAccount } from "@/features/fundTax/OneAccount";
import { waitsClass } from "@/features/managedFunds/fundText";
import { useListParams } from "@/features/managedFunds/useListParams";
import { Pager } from "@/shared/components/Pager";

function HolderRow({ item, onOpen }: { item: FundTaxYearUnitHolder; onOpen: () => void }) {
  // TS8: the number is stored on the tab Tax details, which a ComplianceOfficer does not have.
  const { mayWrite } = useFundTaxPage();
  const { holder } = item;
  const under = "block text-xs text-muted-foreground";
  return (
    <TableRow>
      <TableCell className="whitespace-normal">
        <Link to={`/customers/${item.customerId}`} className={recordLinkClass}>{item.customerName}</Link>
      </TableCell>
      <TableCell className="whitespace-normal">
        <Link to={`/accounts/${item.accountId}`} className={recordLinkClass}>{item.accountName}</Link>
      </TableCell>
      <TableCell className="min-w-28 whitespace-normal">
        <button type="button" className={`${recordLinkClass} text-left`} onClick={onOpen}>{holder.name}</button>
      </TableCell>
      <TableCell>{holder.irdNumber ?? "None stored"}</TableCell>
      <TableCell>{item.certificateReference}</TableCell>
      <TableCell className="whitespace-normal">
        {`${item.rateAtYearEnd} %`}
        {item.rateChanged ? <span className={under}>{rateChangedSentence}</span> : null}
      </TableCell>
      <TableCell numeric>{centsText(item.attributedIncome)}</TableCell>
      <TableCell numeric>{centsText(item.creditsUsed)}</TableCell>
      <TableCell numeric>{centsText(item.netTax)}</TableCell>
      <TableCell numeric>{centsText(item.zeroRatedIncome)}</TableCell>
      <TableCell className="whitespace-normal">
        {holder.missing.length > 0 ? (
          <span className={waitsClass}>{holder.missing.map((name) => missingWords[name] ?? name).join(", ")}</span>
        ) : null}
        {mayWrite && holder.missing.includes("IrdNumber") ? (
          <Link to={`/customers/${item.customerId}/tax`} className={`${recordLinkClass} block text-xs`}>Tax details</Link>
        ) : null}
      </TableCell>
    </TableRow>
  );
}

function HoldersTable({ holders }: { holders: FundTaxYearUnitHolder[] }) {
  const [opened, setOpened] = useState<FundTaxYearUnitHolder | null>(null);
  return (
    <>
      <Card className="gap-0 py-0">
        <CardContent className="px-0">
          {/* Eleven columns: closer cells keep the last one in view on a laptop. */}
          <Table aria-label="Unit holders" className="[&_td]:px-2 [&_th]:px-2">
            <TableHeader>
              <TableRow>
                <TableHead>Customer</TableHead>
                <TableHead>Account</TableHead>
                <TableHead className="whitespace-normal">Name on the certificate</TableHead>
                <TableHead className="whitespace-normal">IRD number</TableHead>
                <TableHead>Reference</TableHead>
                <TableHead className="whitespace-normal">Rate at the end of the year</TableHead>
                <TableHead numeric className="whitespace-normal">Total income or loss</TableHead>
                <TableHead numeric className="whitespace-normal">Credits used</TableHead>
                <TableHead numeric className="whitespace-normal">Tax paid or credited</TableHead>
                <TableHead numeric className="whitespace-normal">Not taxed by the fund</TableHead>
                <TableHead>Missing</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {holders.map((item) => <HolderRow key={item.accountId} item={item} onOpen={() => setOpened(item)} />)}
            </TableBody>
          </Table>
        </CardContent>
      </Card>
      {opened ? <CertificateDialog item={opened} onClose={() => setOpened(null)} /> : null}
    </>
  );
}

/** TS7: three boxes. The server keeps a holder who lacks one of the names that are sent, or more. */
function MissingFilter({ value, onChange }: { value: string; onChange: (value: string) => void }) {
  const ticked = value.split(",");
  const names = Object.keys(missingWords);
  return (
    <fieldset className="flex flex-wrap items-center gap-x-4 gap-y-1">
      <legend className="mb-1 text-xs font-medium">Missing</legend>
      {names.map((name) => (
        <CheckField
          key={name}
          checked={ticked.includes(name)}
          onChange={(event) => onChange(names.filter((other) => (other === name ? event.target.checked : ticked.includes(other))).join(","))}
        >
          {missingWords[name]}
        </CheckField>
      ))}
    </fieldset>
  );
}

/** adviser-portal-fund-tax-statements "Unit holders" (TS7, TS8): one row for each certificate of the year. */
export function FundTaxYearUnitHolders({ year }: { year: FundTaxYear }) {
  const { fund } = useFundTaxPage();
  const { page, value, change, goTo } = useListParams();
  const { accountId } = useOneAccount();
  const missing = value("missing");
  const { data, error } = useGetFundTaxYearUnitHoldersQuery({ fundId: fund.id, taxYear: year.taxYear, accountId, missing, page, pageSize: 20 });
  return (
    <Section title="Unit holders">
      <Muted>
        One row is one certificate: one Account in this fund. A name, an address and a date of birth are those of the approved due diligence
        record, read now. A file reads them again when it is made. A unit holder with something missing is still written to the file, with
        the value Inland Revenue&apos;s layout gives for it.
      </Muted>
      <MissingFilter value={missing} onChange={(names) => change({ missing: names })} />
      <OneAccount words="One account only." all="Show all" />
      {error ? (
        isRefusal(error) ? <FieldMessages messages={problemsOf(error).general} /> : <Muted>The unit holders could not be read.</Muted>
      ) : !data ? (
        <Muted>Loading…</Muted>
      ) : data.items.length === 0 ? (
        <Muted>
          {missing || accountId ? "No unit holder matches these filters." : "No unit holder has a tax line in an applied quarter of this tax year."}
        </Muted>
      ) : (
        <HoldersTable holders={data.items} />
      )}
      {error ? null : <Pager page={page} pageSize={20} totalCount={data?.totalCount ?? 0} onPage={goTo} />}
    </Section>
  );
}
