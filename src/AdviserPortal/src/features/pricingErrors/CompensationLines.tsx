import { useState } from "react";
import { Link } from "react-router";
import { CheckField, FilterBar, Messages, Muted, recordLinkClass, Section, SelectField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { SelectItem } from "@/components/ui/select";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { FundDialog } from "@/features/managedFunds/FundDialog";
import { useMoney, waitsClass } from "@/features/managedFunds/fundText";
import { useFundPage } from "@/features/managedFunds/ManagedFundPage";
import { formatUnits } from "@/features/managedFunds/units";
import { PricingErrorNotice } from "@/features/pricingErrors/PricingErrorNotice";
import {
  type CompensationLine,
  type PricingError,
  useGetCompensationLinesQuery,
  useRecordCompensationPaymentMutation,
} from "@/features/pricingErrors/pricingErrorsApi";
import { expectedRemedyWords, positionWords, remedyWords } from "@/features/pricingErrors/pricingErrorText";
import { Pager } from "@/shared/components/Pager";
import { formatInstant } from "@/shared/time/instant";

const recordName = "Record a payment made outside the platform";

/** What was done for a line, or what is expected (PE20 to PE22). */
function WhatWasDone({ line, onRecord }: { line: CompensationLine; onRecord: () => void }) {
  const { base, mayWrite } = useFundPage();
  const small = (words: string) => <span className="block text-xs text-muted-foreground">{words}</span>;
  const appliedAt = line.appliedAt ? small(formatInstant(line.appliedAt)) : null;
  const transaction = line.transactionId ? <Link to={`/transactions/${line.transactionId}`} className={recordLinkClass}>Transaction</Link> : null;

  if (line.belowMinimum) {
    return <>Below the least compensation: nothing is issued or paid</>;
  }
  if (line.remedy === null) {
    return line.expectedRemedy ? (
      <>
        {expectedRemedyWords[line.expectedRemedy] ?? line.expectedRemedy}
        {small("Decided when the error is applied.")}
      </>
    ) : null;
  }
  if (line.remedy === "OutsidePlatform") {
    return line.paidOutside ? (
      <>
        {`Paid outside the platform on ${line.paidOutside.paidOn}: ${line.paidOutside.note}`}
        {small(`${line.paidOutside.by.name}, ${formatInstant(line.paidOutside.at)}`)}
      </>
    ) : (
      <div className="flex flex-col items-start gap-2">
        <span className={waitsClass}>Your firm pays this person directly. No payment is recorded yet.</span>
        {mayWrite ? <Button type="button" size="sm" variant="outline" onClick={onRecord}>{recordName}</Button> : null}
      </div>
    );
  }
  return (
    <>
      {remedyWords[line.remedy] ?? line.remedy}
      {appliedAt}
      {line.remedy === "Payment" && line.settled !== null ? small(line.settled ? "The money has arrived" : "The fund has not paid it yet") : null}
      <span className="flex flex-wrap gap-x-3">
        {transaction}
        {line.dealingSettlementId ? (
          <Link to={`${base}/dealing/settlements/${line.dealingSettlementId}`} className={recordLinkClass}>Dealing settlement</Link>
        ) : null}
      </span>
    </>
  );
}

function LineTable({ lines, currency, onRecord }: { lines: CompensationLine[]; currency: string; onRecord: (line: CompensationLine) => void }) {
  const { money } = useMoney();
  return (
    <Card className="gap-0 py-0">
      <CardContent className="px-0">
        <Table aria-label="Compensation lines">
          <TableHeader>
            <TableRow>
              <TableHead>Customer</TableHead>
              <TableHead>Account</TableHead>
              <TableHead>Position</TableHead>
              <TableHead numeric>Difference</TableHead>
              <TableHead numeric>Units short</TableHead>
              <TableHead numeric>Amount</TableHead>
              <TableHead>What was done</TableHead>
              <TableHead>Notice</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {lines.map((line) => (
              <TableRow key={line.id}>
                <TableCell><Link to={`/customers/${line.customerId}`} className={recordLinkClass}>{line.customerName}</Link></TableCell>
                <TableCell><Link to={`/accounts/${line.accountId}`} className={recordLinkClass}>{line.accountName}</Link></TableCell>
                <TableCell>{positionWords[line.position] ?? line.position}</TableCell>
                <TableCell numeric>{money(line.loss, currency)}</TableCell>
                <TableCell numeric>{line.units === null ? null : formatUnits(line.units)}</TableCell>
                <TableCell numeric>{line.amount === null ? null : money(line.amount, currency)}</TableCell>
                <TableCell className="min-w-64 whitespace-normal"><WhatWasDone line={line} onRecord={() => onRecord(line)} /></TableCell>
                <TableCell><PricingErrorNotice document={line.documents.notice} /></TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </CardContent>
    </Card>
  );
}

const noFilters = { position: "", remedy: "", belowMinimum: false };

/** adviser-portal-fund-pricing-errors "Compensation lines" (PE20 to PE23). Its filters and its page are its own, since the page of an
 * error has two lists, so they are not in the address. */
export function CompensationLines({ error }: { error: PricingError }) {
  const { fund } = useFundPage();
  const { money } = useMoney();
  const [filters, setFilters] = useState(noFilters);
  const [page, setPage] = useState(1);
  const [recording, setRecording] = useState<CompensationLine | null>(null);
  const [messages, setMessages] = useState<string[]>([]);
  const ids = { fundId: fund.id, errorId: error.id };
  const { data, isError, refetch } = useGetCompensationLinesQuery({ ...ids, ...filters, page, pageSize: 20 });
  const [record] = useRecordCompensationPaymentMutation();
  const isFiltered = filters.position !== "" || filters.remedy !== "" || filters.belowMinimum;

  function change(changes: Partial<typeof noFilters>) {
    setFilters({ ...filters, ...changes });
    setPage(1);
  }

  return (
    <Section title="Compensation lines">
      <Muted>
        One line for each account that dealt at a price of this error, netted over its deals. An account that holds units when the
        error is applied is issued the units it is short of. One that holds none is paid the money into its account. One that takes
        no posting is paid by your firm outside the platform.
      </Muted>
      <FilterBar>
        <SelectField id="lines-position" label="Position" value={filters.position} onChange={(event) => change({ position: event.target.value })}>
          <SelectItem value="">All</SelectItem>
          {Object.entries(positionWords).map(([name, words]) => <SelectItem key={name} value={name}>{words}</SelectItem>)}
        </SelectField>
        <SelectField id="lines-remedy" label="Remedy" value={filters.remedy} onChange={(event) => change({ remedy: event.target.value })}>
          <SelectItem value="">All</SelectItem>
          {Object.entries(remedyWords).map(([name, words]) => <SelectItem key={name} value={name}>{words}</SelectItem>)}
        </SelectField>
        <CheckField checked={filters.belowMinimum} onChange={(event) => change({ belowMinimum: event.target.checked })}>
          Below the least compensation only
        </CheckField>
      </FilterBar>
      <Messages messages={messages} />
      {!data ? (
        <Muted>{isError ? "The compensation lines could not be read." : "Loading…"}</Muted>
      ) : data.items.length === 0 ? (
        <Muted>{isFiltered ? "No line matches these filters." : "Nobody dealt at a price of this error."}</Muted>
      ) : (
        <LineTable
          lines={data.items} currency={error.currency}
          onRecord={(line) => {
            setMessages([]);
            setRecording(line);
          }}
        />
      )}
      <Pager page={page} pageSize={20} totalCount={data?.totalCount ?? 0} onPage={setPage} />
      <Muted>The platform stores a notice and sends it to nobody. Giving it to the person is your firm's to do.</Muted>
      {recording && recording.amount !== null ? (
        <FundDialog
          title={recordName}
          sentences={[
            `${money(recording.amount, error.currency)} is owed to ${recording.customerName}. The platform moves no money for this line and checks nothing about the payment. A recorded payment cannot be changed.`,
          ]}
          fields={[
            { name: "PaidOn", label: "Paid on", kind: "date", missing: "Enter the day it was paid." },
            { name: "Note", label: "Note", kind: "text", missing: "Enter a note.", maxLength: 500 },
          ]}
          action="Record the payment"
          send={({ PaidOn, Note }) =>
            record({ ...ids, lineId: recording.id, body: { paidOn: PaidOn, note: Note, rowVersion: recording.rowVersion } }).unwrap()}
          onConflict={() => {
            setMessages(["Another person changed this line. The lines are shown as they are now."]);
            void refetch();
          }}
          onClose={() => setRecording(null)}
        />
      ) : null}
    </Section>
  );
}
