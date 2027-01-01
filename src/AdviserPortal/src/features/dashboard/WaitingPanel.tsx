import { Link } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { Muted } from "@/components/portal";
import { Badge } from "@/components/ui/badge";
import { Card, CardContent } from "@/components/ui/card";
import { navCountVisible, type NavCountState, useNavCounts, useOpenPricingErrors } from "@/layouts/navCounts";
import { type NavCount, type NavItem, visibleNavGroups } from "@/layouts/navGroups";

/** What waits in each queue, in a few words. */
const words: Record<NavCount, string> = {
  dueDiligence: "waiting for a decision",
  screeningHits: "to decide",
  reviewReasons: "open",
  monitoringAlerts: "open",
  adviceReviews: "open",
  custodyMovements: "in suspense",
  transfers: "waiting for approval",
  unitPricesHeld: "to settle",
  fundTaxQuarters: "open",
  limitBreaches: "to assess",
  adjustments: "waiting for approval",
};

/** A line that does not take the label and the route of its nav item (adviser-portal-due-diligence DD24). */
const lineOf: Partial<Record<NavCount, { label: string; to: string }>> = {
  dueDiligence: { label: "Due diligence", to: "/customers?dueDiligence=Submitted" },
  unitPricesHeld: { label: "Unit prices held", to: "/managed-funds" },
  fundTaxQuarters: { label: "Fund tax quarters", to: "/fund-tax" },
  limitBreaches: { label: "Limit breaches", to: "/fund-limits" },
};

/**
 * adviser-portal-dashboard-work-first WF6: the nav items whose count the user sees, in the order of the nav, but Advice
 * reviews, which stands after the lines of the group Compliance (advice-review R43). A user with none sees no panel.
 */
export function waitingLines(role: string | null | undefined, compliancePermissions?: boolean) {
  const isLater = (item: NavItem) => item.count === "adviceReviews";
  const groups = visibleNavGroups(role, compliancePermissions);
  const later = groups.flatMap((group) => group.items.filter(isLater));
  return groups
    .flatMap((group) => [...group.items.filter((item) => !isLater(item)), ...(group.id === "compliance" ? later : [])])
    .flatMap((item) =>
      item.count && navCountVisible[item.count](role, compliancePermissions) ? [{ ...item, ...lineOf[item.count], count: item.count }] : [],
    );
}

/**
 * adviser-portal-dashboard-work-first "Waiting for someone" (WF6–WF8): the counts of work that waits for a person of
 * the firm. They are the counts of the nav, and the open pricing errors of the funds, read from the same requests.
 */
type Line = { label: string; to: string; words: string; state: NavCountState };

/** Whether something waits, or may: the call of the count failed. */
const mayWait = ({ count, failed }: NavCountState) => failed || (count ?? 0) > 0;

export function WaitingPanel({ className }: { className?: string }) {
  const me = useAppSelector((state) => state.session.currentUser);
  const role = me?.role;
  const counts = useNavCounts(role, me?.compliancePermissions);
  const pricingErrors = useOpenPricingErrors(role);
  // adviser-portal-managed-funds FU2, adviser-portal-fund-pricing-errors PE27, adviser-portal-fund-tax FT25, adviser-portal-fund-limits FL2: a
  // firm with nothing open on its funds, and most firms have no fund, sees no line of them. The pricing errors are the count of no nav item, and stand after the
  // held prices.
  const lines = waitingLines(role, me?.compliancePermissions).flatMap(({ label, to, count }): Line[] => {
    const line = { label, to, words: words[count], state: counts[count] };
    const ofFunds = count === "unitPricesHeld"
      ? [line, { label: "Pricing errors", to: "/managed-funds", words: "open", state: pricingErrors }]
      : count === "fundTaxQuarters" || count === "limitBreaches" ? [line] : null;
    return ofFunds ? ofFunds.filter(({ state }) => mayWait(state)) : [line];
  });
  if (lines.length === 0) {
    return null;
  }

  const states = lines.map((line) => line.state);
  const answered = states.every((state) => state.count !== undefined);
  const sum = states.reduce((total, state) => total + (state.count ?? 0), 0);

  return (
    <Card className={className}>
      <CardContent className="flex flex-col gap-3">
        <div className="flex items-center justify-between gap-2">
          <h2 className="text-sm font-semibold">Waiting for someone</h2>
          {answered && sum > 0 ? <Badge variant="count">{sum}</Badge> : null}
        </div>
        {answered && sum === 0 ? <Muted>Nothing is waiting.</Muted> : null}
        <ul className="flex flex-col">
          {lines.map((line) => {
            const { count, failed } = line.state;
            const said = failed ? "not loaded" : count === undefined ? line.words : `${count} ${line.words}`;
            return (
              <li key={line.label} className="border-t first:border-t-0">
                <Link
                  to={line.to}
                  aria-label={`${line.label}, ${said}`}
                  className="flex items-center gap-2 py-2 text-sm hover:underline"
                >
                  <span className="flex min-w-0 flex-wrap gap-x-2">
                    <span className="font-medium">{line.label}</span>
                    <span className="text-muted-foreground">{line.words}</span>
                  </span>
                  <span className="ml-auto shrink-0 whitespace-nowrap">
                    {failed ? (
                      <span className="text-xs text-muted-foreground">Not loaded</span>
                    ) : count === undefined ? null : count > 0 ? (
                      <Badge variant="count">{count}</Badge>
                    ) : (
                      <span className="text-muted-foreground tabular-nums">{count}</span>
                    )}
                  </span>
                </Link>
              </li>
            );
          })}
        </ul>
      </CardContent>
    </Card>
  );
}
