import { Link } from "react-router";
import { CheckField, FilterBar, Muted, recordLinkClass, SelectField } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { SelectItem } from "@/components/ui/select";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { FieldMessages, isRefusal, noProblems, problemsOf } from "@/features/dueDiligence/problems";
import { Filter } from "@/features/fundTax/filters";
import { type UnitHolderTax, useGetUnitHolderTaxQuery } from "@/features/fundTax/fundTaxApi";
import { useFundTaxPage } from "@/features/fundTax/FundTaxPage";
import { basisOptions, basisWords } from "@/features/fundTax/fundTaxText";
import { NoTaxSettings } from "@/features/fundTax/NoTaxSettings";
import { residencyLabel } from "@/features/interest/interestText";
import { waitsClass } from "@/features/managedFunds/fundText";
import { formatUnits } from "@/features/managedFunds/units";
import { useListParams } from "@/features/managedFunds/useListParams";
import { Pager } from "@/shared/components/Pager";

/** A day that no narrow cell breaks at its hyphens. */
function Day({ children }: { children: string }) {
  return <span className="whitespace-nowrap">{children}</span>;
}

/** Whether the IRD number is held, and when the six weeks of a unit holder in New Zealand end. */
function IrdNumber({ holder }: { holder: UnitHolderTax }) {
  if (holder.irdNumberHeld) {
    return "Held";
  }
  if (holder.irdNumberOverdue) {
    return <span className={waitsClass}>Not held. Six weeks ended on <Day>{`${holder.irdNumberDueBy}.`}</Day></span>;
  }
  return holder.taxResidency === "NewZealand" ? <span>Not held. Six weeks end on <Day>{`${holder.irdNumberDueBy}.`}</Day></span> : "Not held";
}

function HoldersTable({ holders }: { holders: UnitHolderTax[] }) {
  // FT21: a notice is recorded on the tab Tax details, which a ComplianceOfficer does not have.
  const { mayWrite } = useFundTaxPage();
  return (
    <Card className="gap-0 py-0">
      <CardContent className="px-0">
        {/* Twelve columns: closer cells keep the last one in view on a laptop. */}
        <Table aria-label="Unit holders" className="[&_td]:px-1.5 [&_th]:px-1.5">
          <TableHeader>
            <TableRow>
              <TableHead>Customer</TableHead>
              <TableHead>Account</TableHead>
              <TableHead className="whitespace-normal">Kind of holder</TableHead>
              <TableHead numeric>Units</TableHead>
              <TableHead className="whitespace-normal">Tax residency</TableHead>
              <TableHead className="whitespace-normal">IRD number</TableHead>
              <TableHead className="whitespace-normal">IRD number stored</TableHead>
              <TableHead className="whitespace-normal">Unit holder since</TableHead>
              <TableHead className="whitespace-normal">Rate notified</TableHead>
              <TableHead className="whitespace-normal">Rate notified this tax year</TableHead>
              <TableHead className="whitespace-normal">Rate of a quarter</TableHead>
              {mayWrite ? <TableHead /> : null}
            </TableRow>
          </TableHeader>
          <TableBody>
            {holders.map((holder) => (
              <TableRow key={holder.accountId}>
                <TableCell className="whitespace-normal">
                  <Link to={`/customers/${holder.customerId}`} className={recordLinkClass}>{holder.customerName}</Link>
                </TableCell>
                <TableCell className="whitespace-normal">
                  <Link to={`/accounts/${holder.accountId}`} className={recordLinkClass}>{holder.accountName}</Link>
                </TableCell>
                <TableCell className="whitespace-normal">{holder.kindOfHolder ?? "No due diligence record"}</TableCell>
                <TableCell numeric>{formatUnits(holder.units)}</TableCell>
                <TableCell className="whitespace-normal">{residencyLabel(holder.taxResidency)}</TableCell>
                <TableCell className="min-w-24 whitespace-normal"><IrdNumber holder={holder} /></TableCell>
                <TableCell className="whitespace-normal">{holder.irdNumberStored ? "Stored" : "Not stored"}</TableCell>
                <TableCell>{holder.becameUnitHolderOn}</TableCell>
                <TableCell className="whitespace-normal">{holder.investorRate ? <>{`${holder.investorRate.ratePercent} % on `}<Day>{holder.investorRate.notifiedOn}</Day></> : "None"}</TableCell>
                <TableCell className="whitespace-normal">
                  {holder.rateNotifiedInTaxYear ? "Yes" : "No"}
                  <span className="block text-xs text-muted-foreground">{holder.rateLastNotifiedOn === null ? "Never" : <>last on <Day>{holder.rateLastNotifiedOn}</Day></>}</span>
                </TableCell>
                <TableCell className="min-w-20 whitespace-normal">
                  {`${holder.fundTaxRate.ratePercent} %`}
                  <span className="block text-xs text-muted-foreground">{basisWords[holder.fundTaxRate.basis] ?? holder.fundTaxRate.basis}</span>
                </TableCell>
                {mayWrite ? (
                  <TableCell className="whitespace-normal">
                    <Link to={`/customers/${holder.customerId}/tax`} className={recordLinkClass}>Tax details</Link>
                  </TableCell>
                ) : null}
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </CardContent>
    </Card>
  );
}

/** adviser-portal-fund-tax-statements TS24: the filters of fund-tax-statements R45. Each is `true`, `false` or not sent. */
const yesNoFilters = [
  { name: "rateNotifiedInTaxYear", label: "Rate notified this tax year" },
  { name: "irdNumberHeld", label: "IRD number held" },
  { name: "irdNumberStored", label: "IRD number stored" },
] as const;

function Holders() {
  const { fund } = useFundTaxPage();
  const { page, value, change, goTo } = useListParams();
  const [basis, sixWeeksEnded] = [value("basis"), value("irdNumberOverdue") === "true"];
  const [rateNotifiedInTaxYear, irdNumberHeld, irdNumberStored] = yesNoFilters.map(({ name }) => value(name));
  const { data, error } = useGetUnitHolderTaxQuery({
    fundId: fund.id, basis, irdNumberOverdue: sixWeeksEnded, rateNotifiedInTaxYear, irdNumberHeld, irdNumberStored, page, pageSize: 20,
  });
  const { fields, general } = isRefusal(error) ? problemsOf(error, ["Basis"]) : noProblems;
  const none = fund.unit ? "Nobody holds a unit of this fund." : "This fund has no unit, so nobody holds one.";

  return (
    <div className="flex flex-col gap-4">
      <Muted>
        The rate shown is what a quarter that ended today would use. A quarter that is worked out keeps the rate it was worked out with.
      </Muted>
      <FilterBar>
        <Filter messages={fields.Basis}>
          <SelectField id="holders-basis" label="Basis of the rate" value={basis} onChange={(event) => change({ basis: event.target.value })}>
            <SelectItem value="">All</SelectItem>
            {basisOptions.map(({ name, words }) => <SelectItem key={name} value={name}>{words}</SelectItem>)}
          </SelectField>
        </Filter>
        {yesNoFilters.map(({ name, label }) => (
          <Filter key={name}>
            <SelectField id={`holders-${name}`} width="short" label={label} value={value(name)} onChange={(event) => change({ [name]: event.target.value })}>
              <SelectItem value="">All</SelectItem>
              <SelectItem value="true">Yes</SelectItem>
              <SelectItem value="false">No</SelectItem>
            </SelectField>
          </Filter>
        ))}
        <CheckField checked={sixWeeksEnded} onChange={(event) => change({ irdNumberOverdue: event.target.checked ? "true" : "" })}>
          Only where six weeks have ended
        </CheckField>
      </FilterBar>
      <Muted>
        With &quot;Rate notified this tax year: No&quot; the list is the unit holders the firm has no rate from in this tax year, and with
        &quot;IRD number held: No&quot; those it holds no number of. The platform records no ask and sends none: the Fund Tax Statement prints
        the ask for the rate and the IRD number.
      </Muted>
      {error ? (
        isRefusal(error) ? <FieldMessages messages={general} /> : <Muted>The unit holders could not be read.</Muted>
      ) : !data ? (
        <Muted>Loading…</Muted>
      ) : data.items.length === 0 ? (
        <Muted>{basis || sixWeeksEnded || rateNotifiedInTaxYear || irdNumberHeld || irdNumberStored ? "No unit holder matches these filters." : none}</Muted>
      ) : (
        <>
          <HoldersTable holders={data.items} />
          <Muted>
            An account is a unit holder by itself: a customer with two accounts in the fund has two rows. The platform marks a unit holder in
            New Zealand whose IRD number is not held 42 days after the day they last became one. It closes no holding and refuses no
            application.
          </Muted>
        </>
      )}
      {error ? null : <Pager page={page} pageSize={20} totalCount={data?.totalCount ?? 0} onPage={goTo} />}
    </div>
  );
}

/** adviser-portal-fund-tax "The tab Unit holders" (FT20, FT21), with adviser-portal-fund-tax-statements TS24: who is taxed at which rate. */
export function UnitHolderTaxTab() {
  const { settings } = useFundTaxPage();
  return settings ? <Holders /> : <NoTaxSettings />;
}
