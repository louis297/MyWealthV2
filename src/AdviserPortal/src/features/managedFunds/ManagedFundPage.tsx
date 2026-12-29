import { useState } from "react";
import { Link, Outlet, useOutletContext, useParams } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { Messages, Muted, Page, PageHeading, PageTabs, RecordId, recordLinkClass, StatusBadge } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { isNotFound, problemsOf } from "@/features/dueDiligence/problems";
import { FundDialog } from "@/features/managedFunds/FundDialog";
import { fundStatusTone, waitsClass } from "@/features/managedFunds/fundText";
import {
  type ManagedFundDetail,
  useCloseManagedFundMutation,
  useGetManagedFundQuery,
  useReopenManagedFundMutation,
} from "@/features/managedFunds/managedFundsApi";
import { canManageManagedFunds } from "@/features/session/roles";
import { cn } from "cn";

type FundPageContext = {
  fund: ManagedFundDetail;
  /** The base of the routes of the fund. */
  base: string;
  /** A TenantAdmin, who has the forms and the actions. A ComplianceOfficer reads. */
  mayWrite: boolean;
  /** A form or an action on an Open fund. */
  mayChange: boolean;
  /** Reads the fund again. */
  readAgain: () => void;
};

/** The fund that the header has read, for the page under it. */
export const useFundPage = () => useOutletContext<FundPageContext>();

function HeldNotice({ fund, base }: { fund: ManagedFundDetail; base: string }) {
  const day = fund.unit?.heldDate;
  return day ? (
    <div className="flex flex-col gap-1 text-sm">
      <p className={waitsClass}>
        {`The unit price of ${day} is held. The fund is not valued, priced or dealt after that day until a person settles it, and the accounts that hold its units are not valued either.`}
      </p>
      <p>
        <Link to={`${base}/unit-prices/${day}`} className={recordLinkClass}>{`Open the price of ${day}`}</Link>
      </p>
    </div>
  ) : null;
}

/**
 * adviser-portal-managed-funds "The page of a fund": the header, the notice of a held price and the tabs, on every page of the
 * fund (FU5, FU6; adviser-portal-page-structure PS37). The page under it is a child route and takes the fund from here.
 */
export function ManagedFundPage() {
  const { id = "" } = useParams();
  const role = useAppSelector((state) => state.session.currentUser?.role);
  const { data: fund, error, refetch } = useGetManagedFundQuery(id, { refetchOnMountOrArgChange: true });
  const [close] = useCloseManagedFundMutation();
  const [reopen, reopening] = useReopenManagedFundMutation();
  const [closing, setClosing] = useState(false);
  const [messages, setMessages] = useState<string[]>([]);

  if (isNotFound(error)) {
    return <Muted>Not found</Muted>;
  }
  if (!fund) {
    return <Muted>{error ? "The fund could not be read." : "Loading…"}</Muted>;
  }

  const base = `/managed-funds/${id}`;
  const mayWrite = canManageManagedFunds(role);
  const open = fund.status === "Open";

  async function onReopen(rowVersion: string) {
    setMessages([]);
    try {
      await reopen({ id, rowVersion }).unwrap();
    } catch (caught: unknown) {
      setMessages(problemsOf(caught).general);
      void refetch();
    }
  }

  return (
    <Page>
      <div data-slot="fund-header" className="flex flex-col gap-2">
        <PageHeading
          title={fund.name}
          actions={mayWrite ? (
            <div className="flex gap-2">
              <Link to={`${base}/edit`} className={cn(buttonVariants({ size: "sm", variant: "outline" }))}>
                Edit
              </Link>
              {open ? (
                <Button type="button" size="sm" variant="outline" onClick={() => setClosing(true)}>
                  Close
                </Button>
              ) : (
                <Button type="button" size="sm" variant="outline" disabled={reopening.isLoading} onClick={() => void onReopen(fund.rowVersion)}>
                  Reopen
                </Button>
              )}
            </div>
          ) : null}
        />
        <div className="flex flex-wrap items-center gap-x-4 gap-y-1 text-sm text-muted-foreground">
          <span>{`Base currency ${fund.baseCurrency}`}</span>
          <StatusBadge status={fund.status} tone={fundStatusTone(fund.status)} />
          <span>{`Start day ${fund.startDate}`}</span>
        </div>
        <p className="text-xs text-muted-foreground">
          {"Id "}
          <RecordId id={fund.id} />
        </p>
        <p className="text-xs text-muted-foreground">Every date on this page is a UTC date.</p>
      </div>
      <HeldNotice fund={fund} base={base} />
      <Messages messages={messages} />
      <PageTabs label="Fund pages" tabs={[
          { to: base, label: "Overview", end: true },
          { to: `${base}/valuations`, label: "Valuation" },
          // adviser-portal-fund-pricing-errors PE1.
          { to: `${base}/unit-prices`, label: "Unit prices", also: [`${base}/pricing-errors`, `${base}/price-checks`] },
          { to: `${base}/register`, label: "Register" },
          { to: `${base}/dealing`, label: "Dealing" },
          { to: `${base}/charges`, label: "Charges" },
          { to: `${base}/settings`, label: "Settings" },
        ]} />
      <Outlet context={{ fund, base, mayWrite, mayChange: mayWrite && open, readAgain: () => void refetch() } satisfies FundPageContext} />
      {closing ? (
        <FundDialog
          title="Close this fund?"
          sentences={["Its accounts, its records and its history stay."]}
          action="Close the fund"
          send={() => close({ id, rowVersion: fund.rowVersion }).unwrap()}
          onConflict={() => {
            setMessages(["Another person changed this fund. Check it and try again."]);
            void refetch();
          }}
          onClose={() => setClosing(false)}
        />
      ) : null}
    </Page>
  );
}
