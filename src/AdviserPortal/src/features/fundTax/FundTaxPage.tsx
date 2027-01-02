import { Link, Outlet, useOutletContext, useParams } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { Muted, Page, PageHeading, PageTabs, recordLinkClass, StatusBadge } from "@/components/portal";
import { isNotFound } from "@/features/dueDiligence/problems";
import { type FundIncomeWait, type FundTaxSettings, type UncountedDividend, useGetFundTaxSettingsQuery } from "@/features/fundTax/fundTaxApi";
import { isIncomeBehind } from "@/features/fundTax/fundTaxText";
import { fundStatusTone, waitsClass } from "@/features/managedFunds/fundText";
import { type ManagedFundDetail, useGetManagedFundQuery } from "@/features/managedFunds/managedFundsApi";
import { canManageManagedFunds } from "@/features/session/roles";
import { formatMoney } from "@/shared/format/money";
import { cn } from "cn";

type FundTaxPageContext = {
  fund: ManagedFundDetail;
  /** Null for a fund with no tax settings. */
  settings: FundTaxSettings | null;
  /** The base of the routes of the tax of the fund. */
  base: string;
  /** A TenantAdmin. A ComplianceOfficer reads. */
  mayWrite: boolean;
  /** A form or an action on an Open fund. */
  mayChange: boolean;
  /** Reads the fund and its tax settings again, after a write that was refused. */
  readAgain: () => void;
};

/** The fund and its tax settings, which the header has read, for the tab under it. */
export const useFundTaxPage = () => useOutletContext<FundTaxPageContext>();

/** FI9: an income that waits for a person to classify an Instrument. */
function WaitingNotice({ waiting }: { waiting: FundIncomeWait }) {
  return (
    <div data-slot="income-notice" className="flex flex-col gap-2 text-sm">
      <p className={waitsClass}>
        {`The income of this fund waits at ${waiting.date}. Nobody has classified these Instruments for the tax year of that day:`}
      </p>
      <ul className={cn("flex list-disc flex-col gap-1 pl-5", waitsClass)}>
        {waiting.instruments.map((instrument) => (
          <li key={instrument.instrumentId}>{`${instrument.symbol} ${instrument.name}`}</li>
        ))}
      </ul>
      <p>
        Until each has a FIF treatment, no income is worked out for that day or for a later one. The fund is valued, priced and dealt
        in as usual.
      </p>
      <p>
        The platform team classifies an Instrument, on its page in the Back Office. Ask them to record the FIF treatment of each. This
        portal has no page of an Instrument. The next valuation run then works out the days that waited; it runs every day at 13:00 UTC.
      </p>
      <Muted>
        An exemption of an Instrument stands for one tax year. From 1 April the income waits until a person has confirmed it for the new
        tax year.
      </Muted>
    </div>
  );
}

/** FI10: an income that is behind and waits for no classification: a run failed for it, or has not come to it yet. */
function BehindNotice({ fund }: { fund: ManagedFundDetail }) {
  const start = fund.incomeThrough === null
    ? "No income of this fund is worked out yet"
    : `The income of this fund is worked out through ${fund.incomeThrough}`;
  return (
    <p data-slot="income-notice" className={cn("text-sm", waitsClass)}>
      {`${start}, and the fund is valued through ${fund.valuedThrough}. It waits for no classification. The next valuation run takes it up; it runs every day at 13:00 UTC. If it stays behind, tell the platform team.`}
    </p>
  );
}

/** FI33: dividends that became known after the income of the last day was worked out, so that no day counts them. */
function UncountedNotice({ dividends, through }: { dividends: UncountedDividend[]; through: string }) {
  // Only a TenantAdmin has the page of a corporate action.
  const mayOpen = canManageManagedFunds(useAppSelector((state) => state.session.currentUser?.role));
  return (
    <div data-slot="income-notice" className="flex flex-col gap-2 text-sm">
      <p className={waitsClass}>
        {`These dividends went ex on or before the last day of income, ${through}, and became known after the income of that day was worked out. No income and no tax of this fund counts them:`}
      </p>
      <ul className={cn("flex list-disc flex-col gap-1 pl-5", waitsClass)}>
        {dividends.map((dividend) => (
          <li key={`${dividend.corporateActionId} ${dividend.accountId}`}>
            {mayOpen ? (
              <Link to={`/corporate-actions/${dividend.corporateActionId}`} className={recordLinkClass}>{dividend.symbol}</Link>
            ) : dividend.symbol}
            {` ${dividend.name}, ex ${dividend.exDay}: ${formatMoney(dividend.grossAmount, dividend.currency, 2)}`}
            {dividend.imputationCredit === 0 ? null : `, imputation credit ${formatMoney(dividend.imputationCredit, dividend.currency, 2)}`}
            {dividend.foreignTax === 0 ? null : `, foreign tax ${formatMoney(dividend.foreignTax, dividend.currency, 2)}`}
          </li>
        ))}
      </ul>
      <Muted>The platform changes no stored day and no tax quarter. Take them to the tax adviser of the fund.</Muted>
    </div>
  );
}

/**
 * adviser-portal-fund-income "The tax of a fund" (FI6 to FI10, FI33): the header, the notice of an income that waits and the page tabs, on
 * every page of the tax of a fund. A last PIE day has its line under the header (adviser-portal-fund-limits FL31). It is a page of its own, not under the tabs of the page of the fund
 * (adviser-portal-page-structure PS38). The tabs Attribution, Quarters and Unit holders are of adviser-portal-fund-tax (FT1), and Tax
 * years is of adviser-portal-fund-tax-statements (TS1).
 */
export function FundTaxPage() {
  const { id = "" } = useParams();
  const role = useAppSelector((state) => state.session.currentUser?.role);
  const { data: fund, error, refetch } = useGetManagedFundQuery(id, { refetchOnMountOrArgChange: true });
  const hasSettings = fund ? fund.multiRatePieFrom !== null : false;
  const read = useGetFundTaxSettingsQuery(id, { skip: !hasSettings, refetchOnMountOrArgChange: true });

  if (isNotFound(error)) {
    return <Muted>Not found</Muted>;
  }
  if (!fund) {
    return <Muted>{error ? "The fund could not be read." : "Loading…"}</Muted>;
  }

  // Settings that another person removed answer 404, and the last answer is still held then. Undefined while they are not read.
  const settings = !hasSettings || isNotFound(read.error) ? null : read.data;
  const base = `/managed-funds/${id}/tax`;
  const mayWrite = canManageManagedFunds(role);

  function readAgain() {
    void refetch();
    if (hasSettings) {
      void read.refetch();
    }
  }

  return (
    <Page>
      <div data-slot="fund-tax-header" className="flex flex-col gap-2">
        <PageHeading title={`Tax of ${fund.name}`} />
        <div className="flex flex-wrap items-center gap-x-4 gap-y-1 text-sm text-muted-foreground">
          <span>{`Base currency ${fund.baseCurrency}`}</span>
          <StatusBadge status={fund.status} tone={fundStatusTone(fund.status)} />
          <Link to={`/managed-funds/${id}`} className={recordLinkClass}>The fund</Link>
        </div>
        <p className="text-xs text-muted-foreground">Every date on this page is a UTC date.</p>
      </div>
      {fund.multiRatePieTo === null ? null : (
        <p className="text-sm">
          {`Your firm states this fund as a multi-rate PIE through ${fund.multiRatePieTo}. No income is worked out for a later day.`}
        </p>
      )}
      {settings?.waitingFor ? <WaitingNotice waiting={settings.waitingFor} /> : settings && isIncomeBehind(fund) ? <BehindNotice fund={fund} /> : null}
      {settings?.multiRatePieTo && settings.uncountedDividends.length > 0 ? (
        <UncountedNotice dividends={settings.uncountedDividends} through={settings.multiRatePieTo} />
      ) : null}
      <PageTabs label="Fund tax pages" tabs={[
          { to: base, label: "Overview", end: true, also: [`${base}/settings`] },
          { to: `${base}/income`, label: "Income" },
          { to: `${base}/attributions`, label: "Attribution" },
          { to: `${base}/quarters`, label: "Quarters" },
          { to: `${base}/unit-holders`, label: "Unit holders" },
          { to: `${base}/years`, label: "Tax years" },
        ]} />
      {settings === undefined ? (
        <Muted>{read.isError ? "The tax settings could not be read." : "Loading…"}</Muted>
      ) : (
        <Outlet context={{ fund, settings, base, mayWrite, mayChange: mayWrite && fund.status === "Open", readAgain } satisfies FundTaxPageContext} />
      )}
    </Page>
  );
}
