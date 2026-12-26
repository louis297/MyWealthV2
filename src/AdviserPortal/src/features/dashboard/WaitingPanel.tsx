import { Link } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { Muted } from "@/components/portal";
import { Badge } from "@/components/ui/badge";
import { Card, CardContent } from "@/components/ui/card";
import { navCountVisible, useNavCounts } from "@/layouts/navCounts";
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
  adjustments: "waiting for approval",
};

/** A line that does not take the label and the route of its nav item (adviser-portal-due-diligence DD24). */
const lineOf: Partial<Record<NavCount, { label: string; to: string }>> = {
  dueDiligence: { label: "Due diligence", to: "/customers?dueDiligence=Submitted" },
  unitPricesHeld: { label: "Unit prices held", to: "/managed-funds" },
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
 * the firm. They are the counts of the nav, read from the same requests.
 */
export function WaitingPanel({ className }: { className?: string }) {
  const me = useAppSelector((state) => state.session.currentUser);
  const role = me?.role;
  const counts = useNavCounts(role, me?.compliancePermissions);
  // adviser-portal-managed-funds FU2: a firm with no held price, and most firms have no fund, sees no line for it.
  const lines = waitingLines(role, me?.compliancePermissions).filter(
    (line) => line.count !== "unitPricesHeld" || counts.unitPricesHeld.failed || (counts.unitPricesHeld.count ?? 0) > 0,
  );
  if (lines.length === 0) {
    return null;
  }

  const states = lines.map((line) => counts[line.count]);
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
            const { count, failed } = counts[line.count];
            const said = failed ? "not loaded" : count === undefined ? words[line.count] : `${count} ${words[line.count]}`;
            return (
              <li key={line.to} className="border-t first:border-t-0">
                <Link
                  to={line.to}
                  aria-label={`${line.label}, ${said}`}
                  className="flex items-center gap-2 py-2 text-sm hover:underline"
                >
                  <span className="flex min-w-0 flex-wrap gap-x-2">
                    <span className="font-medium">{line.label}</span>
                    <span className="text-muted-foreground">{words[line.count]}</span>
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
