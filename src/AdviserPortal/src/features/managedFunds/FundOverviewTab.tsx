import { type FormEvent, type ReactNode, useState } from "react";
import { Link } from "react-router";
import { DetailGrid, DetailItem, FieldRow, Messages, Muted, recordLinkClass, Section, SelectField, StatusBadge, TextField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { SelectItem } from "@/components/ui/select";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { accountStatusTone } from "@/features/accounts/accountStatus";
import { FieldMessages, noProblems, problemsOf, type Problems } from "@/features/dueDiligence/problems";
import { useGetFundExpensesQuery } from "@/features/fundCharges/fundChargesApi";
import { rateText } from "@/features/fundCharges/fundChargeText";
import { isIncomeBehind } from "@/features/fundTax/fundTaxText";
import { formatUnitPrice, openErrorsOf, useMoney, waitsClass } from "@/features/managedFunds/fundText";
import { useFundPage } from "@/features/managedFunds/ManagedFundPage";
import {
  type ManagedFundDetail,
  useGetFundValuationsQuery,
  useOpenFundAccountMutation,
} from "@/features/managedFunds/managedFundsApi";
import { formatUnits } from "@/features/managedFunds/units";

/** The day of a figure, under it. */
function ForDay({ day, to }: { day: string; to?: string }) {
  return (
    <span className="block text-xs text-muted-foreground">
      {"for "}
      {to ? <Link to={to} className={recordLinkClass}>{day}</Link> : day}
    </span>
  );
}

/** The net asset value of the newest stored day. */
function NetAssetValue({ fund, base }: { fund: ManagedFundDetail; base: string }) {
  const { money } = useMoney();
  const newest = useGetFundValuationsQuery({ fundId: fund.id, pageSize: 1 }, { skip: fund.valuedThrough === null });
  const day = newest.data?.items[0];
  if (fund.valuedThrough === null) {
    return <>Not valued yet</>;
  }
  if (!day) {
    return <>{newest.isError ? "The net asset value could not be read." : "Loading…"}</>;
  }
  return (
    <>
      {money(day.netAssetValue, fund.baseCurrency)}
      {day.complete ? null : <span className={`ml-2 text-xs ${waitsClass}`}>Incomplete</span>}
      <ForDay day={day.date} to={`${base}/valuations/${day.date}`} />
    </>
  );
}

/** adviser-portal-fund-charges FC15: the charges that wait for a person, each only when there is one. */
function ChargesThatWait({ fund, base }: { fund: ManagedFundDetail; base: string }) {
  const proposed = useGetFundExpensesQuery({ fundId: fund.id, status: "Proposed", pageSize: 1 }).data?.totalCount ?? 0;
  const sentences = [
    fund.openFundChargePayments > 0 ? `${fund.openFundChargePayments} payment(s) of fund charges are not paid.` : null,
    proposed > 0 ? `${proposed} expense(s) wait for a second person.` : null,
  ].filter((sentence) => sentence !== null);
  return sentences.map((sentence) => (
    <p key={sentence} className={`text-sm ${waitsClass}`}>
      <Link to={`${base}/charges`} className={recordLinkClass}>{sentence}</Link>
    </p>
  ));
}

/** adviser-portal-fund-pricing-errors PE26. */
function OpenPricingErrors({ fund }: { fund: ManagedFundDetail }) {
  const open = openErrorsOf(fund);
  return open ? (
    <p className={`text-sm ${waitsClass}`}>
      <Link to={open.to} className={recordLinkClass}>{open.sentence}</Link>
    </p>
  ) : null;
}

function TheFund() {
  const { fund, base } = useFundPage();
  const { unit } = fund;
  const price = (value: number) => `${formatUnitPrice(value)} ${fund.baseCurrency}`;
  return (
    <Section title="The fund">
      <Card>
        <CardContent>
          <DetailGrid>
            <DetailItem label="Supervisor">{fund.supervisorName ?? "—"}</DetailItem>
            <DetailItem label="Custodian">{fund.custodianName ?? "—"}</DetailItem>
            <DetailItem label="Valued through">{fund.valuedThrough ?? "Not valued yet"}</DetailItem>
            <DetailItem label="Net asset value">
              <NetAssetValue fund={fund} base={base} />
            </DetailItem>
            <DetailItem label="Management fee">{fund.managementFee ? rateText(fund.managementFee.ratePercent) : "None"}</DetailItem>
            {unit ? (
              <>
                <DetailItem label="Unit">{unit.symbol}</DetailItem>
                <DetailItem label="Launch price">{price(unit.launchPrice)}</DetailItem>
                <DetailItem label="Last unit price">
                  {unit.lastPrice ? (
                    <>
                      {price(unit.lastPrice.price)}
                      <ForDay day={unit.lastPrice.date} />
                    </>
                  ) : (
                    "Not priced yet"
                  )}
                </DetailItem>
                <DetailItem label="Units on issue">{formatUnits(unit.unitsOnIssue)}</DetailItem>
                <DetailItem label="Priced through">{unit.pricedThrough ?? "Not priced yet"}</DetailItem>
                <DetailItem label="Dealt through">{unit.dealtThrough ?? "Not dealt yet"}</DetailItem>
              </>
            ) : null}
          </DetailGrid>
        </CardContent>
      </Card>
      <Muted>The value and the price of a day are worked out two days after it, when its prices and exchange rates no longer change.</Muted>
      <OpenPricingErrors fund={fund} />
      <ChargesThatWait fund={fund} base={base} />
    </Section>
  );
}

/** FU8: what an Open fund lacks, in the order in which a TenantAdmin can add it. */
function WhatComesNext() {
  const { fund, base, mayChange } = useFundPage();
  const bank = fund.bankAccounts.some((item) => item.isActive);
  const steps = [
    !bank
      ? "No bank account of this fund is recorded yet. The platform team records the bank accounts and the accounts at the custodian of a fund. Until then no account of the fund can be opened."
      : fund.accounts.length === 0
        ? "Open an account of the fund in each currency it holds."
        : null,
    fund.unit ? null : (
      <>
        {"Set up the units of the fund, so that it has a price. "}
        <Link to={`${base}/unit/new`} className={recordLinkClass}>Set up the units</Link>
      </>
    ),
  ].filter((step) => step !== null);
  return mayChange && steps.length > 0 ? (
    <Section title="What comes next">
      <ul className="flex list-disc flex-col gap-1 pl-5 text-sm">
        {steps.map((step, index) => <li key={index}>{step}</li>)}
      </ul>
    </Section>
  ) : null;
}

/** A subject of the fund that has a page of its own: its state in one line or two, what of it waits for a person, and the link to the page. */
function SubjectRow({ subject, state, more, waits, link }: {
  subject: string;
  state: ReactNode;
  more?: string | null;
  waits?: string | null;
  link: ReactNode;
}) {
  return (
    <DetailItem label={subject}>
      {/* A value of a grid breaks anywhere, as an id does. These are sentences. */}
      <span className="block break-normal">{state}</span>
      {more ? <span className="block break-normal">{more}</span> : null}
      {waits ? <span className={`block break-normal ${waitsClass}`}>{waits}</span> : null}
      {link}
    </DetailItem>
  );
}

/** adviser-portal-fund-limits FL30: how far the limits of the fund are checked, and its breaches. Only an assessment waits for a person. */
function LimitsChecked({ fund }: { fund: ManagedFundDetail }) {
  if (fund.limitsCheckedThrough === null) {
    return <>{fund.unit === null ? "Not checked: this fund has no unit." : "Not checked yet."}</>;
  }
  return (
    <>
      {`Checked through ${fund.limitsCheckedThrough}. ${fund.openLimitBreaches} breach(es) open, `}
      <span className={fund.unassessedLimitBreaches > 0 ? waitsClass : undefined}>{`${fund.unassessedLimitBreaches} not assessed.`}</span>
    </>
  );
}

/**
 * adviser-portal-fund-income "Pages that exist" (FI30): a row for each subject of the fund that is not one of its tabs. The fund updates
 * come after Tax (adviser-portal-fund-update UP33), and the limits after them (adviser-portal-fund-limits FL30).
 */
function TaxUpdateAndLimits() {
  const { fund, base } = useFundPage();
  const worked = fund.incomeThrough === null ? "No income is worked out yet." : `Income worked out through ${fund.incomeThrough}.`;
  // adviser-portal-fund-tax: the quarters that wait for a person or for the run.
  const open = fund.openFundTaxQuarters > 0 ? ` ${fund.openFundTaxQuarters} quarter(s) open.` : "";
  return (
    <Section title="Tax, fund update and limits">
      <Card>
        <CardContent>
          <dl className="flex flex-col gap-4">
            <SubjectRow
              subject="Tax"
              state={fund.multiRatePieFrom === null ? "No tax settings." : `Tax settings from ${fund.multiRatePieFrom}. ${worked}${open}`}
              waits={isIncomeBehind(fund) ? "The income is behind the valuation of the fund." : null}
              link={<Link to={`${base}/tax`} className={recordLinkClass}>Tax of the fund</Link>}
            />
            <SubjectRow
              subject="Fund updates"
              state={fund.latestFundUpdate === null ? "No fund update is released." : `Latest released fund update: ${fund.latestFundUpdate}.`}
              more={fund.targetInvestmentMix === null ? "No target investment mix is stated." : null}
              link={<Link to={`${base}/fund-updates`} className={recordLinkClass}>Fund updates of the fund</Link>}
            />
            <SubjectRow subject="Limits" state={<LimitsChecked fund={fund} />} link={<Link to={`${base}/limits`} className={recordLinkClass}>Limits</Link>} />
          </dl>
        </CardContent>
      </Card>
    </Section>
  );
}

/** FU9: an account in a currency that has an active bank account of the fund and no account yet. */
function OpenAnAccount({ fund, currencies }: { fund: ManagedFundDetail; currencies: string[] }) {
  const [open, { isLoading }] = useOpenFundAccountMutation();
  const [currency, setCurrency] = useState("");
  const [name, setName] = useState("");
  const [problems, setProblems] = useState<Problems>(noProblems);

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    setProblems(noProblems);
    try {
      await open({ fundId: fund.id, currency, ...(name.trim() ? { name: name.trim() } : {}) }).unwrap();
      setCurrency("");
      setName("");
    } catch (error: unknown) {
      setProblems(problemsOf(error, ["Currency", "Name"]));
    }
  }

  return (
    <form className="flex flex-col gap-2" onSubmit={(event) => void onSubmit(event)}>
      <Messages messages={problems.general} />
      <FieldRow>
        <SelectField id="fund-account-currency" width="short" label="Currency" value={currency} onChange={(event) => setCurrency(event.target.value)}>
          {currencies.map((code) => <SelectItem key={code} value={code}>{code}</SelectItem>)}
        </SelectField>
        <TextField id="fund-account-name" width="long" label="Name (optional)" maxLength={200} value={name} onChange={(event) => setName(event.target.value)} />
        <Button type="submit" variant="outline" disabled={isLoading || currency === ""}>Open an account</Button>
      </FieldRow>
      <FieldMessages messages={[...(problems.fields.Currency ?? []), ...(problems.fields.Name ?? [])]} />
    </form>
  );
}

function Accounts() {
  const { fund, mayChange } = useFundPage();
  const currencies = fund.bankAccounts
    .filter((bank) => bank.isActive && !fund.accounts.some((account) => account.currency === bank.currency))
    .map((bank) => bank.currency);
  return (
    <Section title="Accounts">
      {fund.accounts.length === 0 ? (
        <Muted>This fund has no account.</Muted>
      ) : (
        <Card className="gap-0 py-0">
          <CardContent className="px-0">
            <Table aria-label="Accounts">
              <TableHeader>
                <TableRow>
                  <TableHead>Currency</TableHead>
                  <TableHead>Name</TableHead>
                  <TableHead>Status</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {fund.accounts.map((account) => (
                  <TableRow key={account.id}>
                    <TableCell>{account.currency}</TableCell>
                    <TableCell>
                      <Link to={`/accounts/${account.id}`} className={recordLinkClass}>{account.name}</Link>
                    </TableCell>
                    <TableCell>
                      <StatusBadge status={account.status} tone={accountStatusTone(account.status)} />
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </CardContent>
        </Card>
      )}
      {mayChange && currencies.length > 0 ? <OpenAnAccount fund={fund} currencies={currencies} /> : null}
    </Section>
  );
}

type Held = { id: string; currency: string; at: string; accountName: string; accountNumber: string; isActive: boolean };

function HeldTable({ name, where, rows }: { name: string; where: string; rows: Held[] }) {
  return rows.length === 0 ? null : (
    <Card className="gap-0 py-0">
      <CardContent className="px-0">
        <Table aria-label={name}>
          <TableHeader>
            <TableRow>
              <TableHead>Currency</TableHead>
              <TableHead>{where}</TableHead>
              <TableHead>Account name</TableHead>
              <TableHead>Account number</TableHead>
              <TableHead>Active</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {rows.map((row) => (
              <TableRow key={row.id}>
                <TableCell>{row.currency}</TableCell>
                <TableCell>{row.at}</TableCell>
                <TableCell>{row.accountName}</TableCell>
                <TableCell>{row.accountNumber}</TableCell>
                <TableCell>{row.isActive ? "Yes" : "No"}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </CardContent>
    </Card>
  );
}

/** FU10: read only for every role. A SystemAdmin records them in the Back Office. */
function WhereTheAssetsAreHeld() {
  const { fund } = useFundPage();
  const banks = fund.bankAccounts.map((item) => ({ ...item, at: item.bankName }));
  const custody = fund.safekeepingAccounts.map((item) => ({ ...item, at: item.custodianName }));
  return (
    <Section title="Where the assets are held">
      <Muted>The platform team records these. They are not your firm's client money account or its safekeeping account.</Muted>
      {banks.length + custody.length === 0 ? <Muted>None recorded.</Muted> : null}
      <HeldTable name="Bank accounts" where="Bank" rows={banks} />
      <HeldTable name="Accounts at the custodian" where="Custodian" rows={custody} />
    </Section>
  );
}

/** adviser-portal-managed-funds "Overview" (FU8 to FU10). */
export function FundOverviewTab() {
  return (
    <div className="flex flex-col gap-6">
      <TheFund />
      <WhatComesNext />
      <TaxUpdateAndLimits />
      <Accounts />
      <WhereTheAssetsAreHeld />
    </div>
  );
}
