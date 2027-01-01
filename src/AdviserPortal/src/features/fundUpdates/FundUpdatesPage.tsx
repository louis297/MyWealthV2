import { Link, Outlet, useLocation, useOutletContext, useParams } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { Muted, Page, PageHeading, PageTabs, recordLinkClass, StatusBadge } from "@/components/portal";
import { isNotFound } from "@/features/dueDiligence/problems";
import { fundStatusTone } from "@/features/managedFunds/fundText";
import { type ManagedFundDetail, useGetManagedFundQuery } from "@/features/managedFunds/managedFundsApi";
import { canManageManagedFunds } from "@/features/session/roles";

type FundUpdatesPageContext = {
  fund: ManagedFundDetail;
  /** The base of the routes of the fund updates of the fund. */
  base: string;
  /** A TenantAdmin. A ComplianceOfficer reads. */
  mayWrite: boolean;
  /** A form of an Open fund. A document is made and released for a Closed one too. */
  mayChange: boolean;
};

/** The fund, which the header has read, for the tab under it. */
export const useFundUpdatesPage = () => useOutletContext<FundUpdatesPageContext>();

/** The tabs beside Quarter ends. Any other path under the page is a quarter end, which stands under that tab. */
const otherTabs = ["returns", "texts", "target-mix"];

/**
 * adviser-portal-fund-update "The fund updates of a fund" (UP8): the header and the page tabs, on every page of the fund updates of a
 * fund. It is a page of its own, not under the tabs of the page of the fund (adviser-portal-page-structure PS39).
 */
export function FundUpdatesPage() {
  const { id = "" } = useParams();
  const { pathname } = useLocation();
  const role = useAppSelector((state) => state.session.currentUser?.role);
  const { data: fund, error } = useGetManagedFundQuery(id, { refetchOnMountOrArgChange: true });

  if (isNotFound(error)) {
    return <Muted>Not found</Muted>;
  }
  if (!fund) {
    return <Muted>{error ? "The fund could not be read." : "Loading…"}</Muted>;
  }

  const base = `/managed-funds/${id}/fund-updates`;
  const under = pathname.slice(base.length + 1).split("/")[0];
  const mayWrite = canManageManagedFunds(role);
  return (
    <Page>
      <div data-slot="fund-updates-header" className="flex flex-col gap-2">
        <PageHeading title={`Fund updates of ${fund.name}`} />
        <div className="flex flex-wrap items-center gap-x-4 gap-y-1 text-sm text-muted-foreground">
          <span>{`Base currency ${fund.baseCurrency}`}</span>
          <StatusBadge status={fund.status} tone={fundStatusTone(fund.status)} />
          <span>{fund.unit ? `Unit ${fund.unit.symbol}` : "No unit"}</span>
          <Link to={`/managed-funds/${id}`} className={recordLinkClass}>The fund</Link>
        </div>
        <p className="text-xs text-muted-foreground">Every date on this page is a UTC date.</p>
      </div>
      <PageTabs label="Fund update pages" tabs={[
          { to: base, label: "Quarter ends", end: true, also: under && !otherTabs.includes(under) ? [`${base}/${under}`] : [] },
          { to: `${base}/returns`, label: "Returns" },
          { to: `${base}/texts`, label: "Texts" },
          { to: `${base}/target-mix`, label: "Target mix" },
        ]} />
      <Outlet context={{ fund, base, mayWrite, mayChange: mayWrite && fund.status === "Open" } satisfies FundUpdatesPageContext} />
    </Page>
  );
}
