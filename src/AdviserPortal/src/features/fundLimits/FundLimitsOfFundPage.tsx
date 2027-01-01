import { Link, Outlet, useOutletContext, useParams } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { Muted, Page, PageHeading, PageTabs, recordLinkClass, StatusBadge } from "@/components/portal";
import { isNotFound } from "@/features/dueDiligence/problems";
import { isFailureThatCounts, notCheckedYet, openBreaches, requirementStateWords, toAssess } from "@/features/fundLimits/fundLimitText";
import { fundStatusTone, waitsClass } from "@/features/managedFunds/fundText";
import { type ManagedFundDetail, useGetManagedFundQuery } from "@/features/managedFunds/managedFundsApi";
import { canManageManagedFunds } from "@/features/session/roles";
import { cn } from "cn";

type FundLimitsPageContext = {
  fund: ManagedFundDetail;
  /** The base of the routes of the limits of the fund. */
  base: string;
  /** A TenantAdmin, on an Open and on a Closed fund: a record of a breach is about the past. A ComplianceOfficer reads. */
  mayWrite: boolean;
};

/** The fund, which the header has read, for the tab under it. */
export const useFundLimitsPage = () => useOutletContext<FundLimitsPageContext>();

/** How far the limits are checked. */
function checkedWords({ unit, limitsCheckedThrough }: ManagedFundDetail): string {
  if (unit === null) {
    return "Not checked: this fund has no unit.";
  }
  return limitsCheckedThrough === null ? notCheckedYet : `Checked through ${limitsCheckedThrough}`;
}

/** FL4: how many breaches are open, the latest quarter end of a PIE and the last PIE day, each from the fund itself. */
function StateOfLimits({ fund, base }: { fund: ManagedFundDetail; base: string }) {
  const { openLimitBreaches, unassessedLimitBreaches, pieRequirements, multiRatePieTo } = fund;
  return (
    <div className="flex flex-wrap gap-x-4 gap-y-1 text-sm">
      <p>
        {openBreaches(openLimitBreaches)}{" "}
        {unassessedLimitBreaches > 0 ? (
          <Link to={`${base}?assessed=false`} className={cn(recordLinkClass, waitsClass)}>{toAssess(unassessedLimitBreaches)}</Link>
        ) : (
          toAssess(unassessedLimitBreaches)
        )}
      </p>
      {pieRequirements ? (
        <Link
          to={`${base}/pie-requirements`}
          className={cn(recordLinkClass, isFailureThatCounts(pieRequirements.state) ? waitsClass : null)}
        >
          {`PIE requirements on ${pieRequirements.quarterEnd}: ${requirementStateWords[pieRequirements.state] ?? pieRequirements.state}`}
        </Link>
      ) : null}
      {multiRatePieTo === null ? null : (
        <Link to={`/managed-funds/${fund.id}/tax`} className={recordLinkClass}>{`Last PIE day ${multiRatePieTo}`}</Link>
      )}
    </div>
  );
}

/**
 * adviser-portal-fund-limits "The limits of a fund" (FL4, FL5): the header and the page tabs, on every page of the limits of a fund. It is
 * a page of its own, not under the tabs of the page of the fund (adviser-portal-page-structure PS40).
 */
export function FundLimitsOfFundPage() {
  const { id = "" } = useParams();
  const role = useAppSelector((state) => state.session.currentUser?.role);
  const { data: fund, error } = useGetManagedFundQuery(id, { refetchOnMountOrArgChange: true });

  if (isNotFound(error)) {
    return <Muted>Not found</Muted>;
  }
  if (!fund) {
    return <Muted>{error ? "The fund could not be read." : "Loading…"}</Muted>;
  }

  const base = `/managed-funds/${id}/limits`;
  return (
    <Page>
      <div data-slot="fund-limits-header" className="flex flex-col gap-2">
        <PageHeading title={`Limits of ${fund.name}`} />
        <div className="flex flex-wrap items-center gap-x-4 gap-y-1 text-sm text-muted-foreground">
          <span>{`Base currency ${fund.baseCurrency}`}</span>
          <StatusBadge status={fund.status} tone={fundStatusTone(fund.status)} />
          <span>{checkedWords(fund)}</span>
          <Link to={`/managed-funds/${id}`} className={recordLinkClass}>The fund</Link>
        </div>
        <StateOfLimits fund={fund} base={base} />
        <p className="text-xs text-muted-foreground">Every date on this page is a UTC date.</p>
      </div>
      <PageTabs label="Limit pages" tabs={[
          { to: base, label: "Breaches", end: true, also: [`${base}/breaches`] },
          { to: `${base}/checks`, label: "Checks" },
          { to: `${base}/pie-requirements`, label: "PIE requirements" },
        ]} />
      <Outlet context={{ fund, base, mayWrite: canManageManagedFunds(role) } satisfies FundLimitsPageContext} />
    </Page>
  );
}
