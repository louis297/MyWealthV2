import { type FormEvent, useState } from "react";
import { FormActions, Messages, Muted, Section, SelectField, TextField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { SelectItem } from "@/components/ui/select";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { noProblems, problemsOf, type Problems } from "@/features/dueDiligence/problems";
import { basisWords } from "@/features/fundTax/fundTaxText";
import {
  type TaxProfile,
  useGetCustomerTaxProfileQuery,
  useGetInvestorRateNoticesQuery,
  useRecordInvestorRateNoticeMutation,
} from "@/features/interest/interestApi";
import { FormPart } from "@/features/managedFunds/formParts";
import { Pager } from "@/shared/components/Pager";
import { utcDate } from "@/shared/time/days";
import { formatInstant } from "@/shared/time/instant";

const noneNotified = "No rate has been notified.";

/** FT28: why this profile takes no notice, or null when it does. The server still decides. */
function whyNoNotice({ taxResidency, irdNumberHeld }: TaxProfile): string | null {
  if (taxResidency === "Overseas") {
    return "A rate is notified by a customer in New Zealand. A quarter uses 28 % for an overseas customer.";
  }
  return irdNumberHeld ? null : "A rate can be notified only when the IRD number is held.";
}

/** FT27: the two fields of a notice. */
function NoticeForm({ customerId, rates, onDone }: { customerId: string; rates: number[]; onDone: () => void }) {
  const [rate, setRate] = useState("");
  const [notifiedOn, setNotifiedOn] = useState(() => utcDate());
  const [problems, setProblems] = useState<Problems>(noProblems);
  const [record, { isLoading }] = useRecordInvestorRateNoticeMutation();

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    setProblems(noProblems);
    try {
      await record({ customerId, body: { ratePercent: rate === "" ? null : Number(rate), notifiedOn: notifiedOn || null } }).unwrap();
      onDone();
    } catch (error: unknown) {
      setProblems(problemsOf(error, ["RatePercent", "NotifiedOn"]));
    }
  }

  return (
    <form className="flex flex-col gap-4" onSubmit={(event) => void onSubmit(event)}>
      <FormPart messages={problems.fields.RatePercent}>
        <SelectField id="investor-rate" width="short" label="Rate" value={rate} onChange={(event) => setRate(event.target.value)}>
          {rates.map((value) => <SelectItem key={value} value={String(value)}>{`${value} %`}</SelectItem>)}
        </SelectField>
      </FormPart>
      <FormPart messages={problems.fields.NotifiedOn} hints={["The day the customer told your firm."]}>
        <TextField
          id="investor-rate-notified-on" width="short" type="date" label="Notified on" value={notifiedOn}
          onChange={(event) => setNotifiedOn(event.target.value)}
        />
      </FormPart>
      <Muted>
        A notice is kept as it is recorded. It cannot be changed or removed: to correct one, record another. The rate holds for the whole
        quarter in which the customer notified it. A quarter that is already worked out does not change.
      </Muted>
      <Messages messages={problems.general} />
      <FormActions>
        <Button type="submit" disabled={isLoading}>Save</Button>
        <Button type="button" variant="outline" onClick={onDone}>Cancel</Button>
      </FormActions>
    </form>
  );
}

/** FT29: every notice of the Customer, in the order of the read. */
function Notices({ customerId }: { customerId: string }) {
  const [page, setPage] = useState(1);
  const { data, isError } = useGetInvestorRateNoticesQuery({ customerId, page, pageSize: 20 });
  if (!data) {
    return <Muted>{isError ? "The notices could not be read." : "Loading…"}</Muted>;
  }
  if (data.totalCount === 0) {
    return <Muted>{noneNotified}</Muted>;
  }
  return (
    <>
      <Muted>The first row is the one that counts today.</Muted>
      <Card className="gap-0 py-0">
        <CardContent className="px-0">
          <Table aria-label="Notices">
            <TableHeader>
              <TableRow>
                <TableHead>Notified on</TableHead>
                <TableHead>Rate</TableHead>
                <TableHead>Recorded by</TableHead>
                <TableHead>Recorded</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {data.items.map((notice) => (
                <TableRow key={notice.id}>
                  <TableCell>{notice.notifiedOn}</TableCell>
                  <TableCell>{`${notice.ratePercent} %`}</TableCell>
                  <TableCell>{notice.recordedBy.name}</TableCell>
                  <TableCell>{formatInstant(notice.recordedAt)}</TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </CardContent>
      </Card>
      <Pager page={page} pageSize={20} totalCount={data.totalCount} onPage={setPage} />
    </>
  );
}

/**
 * adviser-portal-fund-tax "The investor rate of a Customer" (FT26 to FT29), under the tax details on the customer page: the rate a
 * managed fund uses for the tax of a quarter, the form that records a notice, and the notices.
 */
export function InvestorRateSection({ customerId }: { customerId: string }) {
  const { data: profile } = useGetCustomerTaxProfileQuery(customerId);
  const [isRecording, setIsRecording] = useState(false);
  if (!profile) {
    return null;
  }
  const { fundTaxRate, investorRate, investorRates } = profile;
  const refusal = whyNoNotice(profile);

  return (
    <Section
      title="Investor rate for managed funds"
      actions={refusal || isRecording ? null : <Button type="button" size="sm" variant="outline" onClick={() => setIsRecording(true)}>Record a notice</Button>}
    >
      <Card>
        <CardContent className="flex flex-col gap-3">
          <div className="flex flex-col gap-1 text-sm">
            <p>{`Rate for the income of a managed fund: ${fundTaxRate.ratePercent} % (${basisWords[fundTaxRate.basis] ?? fundTaxRate.basis})`}</p>
            <p>{investorRate ? `Last notified: ${investorRate.ratePercent} % on ${investorRate.notifiedOn}` : noneNotified}</p>
          </div>
          <Muted>
            This is the rate a managed fund of your firm uses for the tax of a quarter. It is not the RWT rate above, which is for interest
            and dividends paid to the customer. The platform checks no rate against the customer&apos;s income.
          </Muted>
          {refusal ? (
            <p className="text-sm">{refusal}</p>
          ) : isRecording ? (
            <NoticeForm customerId={customerId} rates={investorRates} onDone={() => setIsRecording(false)} />
          ) : null}
        </CardContent>
      </Card>
      <Notices customerId={customerId} />
    </Section>
  );
}
