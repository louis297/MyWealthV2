import { Link } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { recordLinkClass, StatusBadge } from "@/components/portal";
import { buttonVariants } from "@/components/ui/button";
import type { IdentityCheck, Verification } from "@/features/dueDiligence/dueDiligenceApi";
import { localDay, mechanismLabel, openLinkStopsNothing } from "@/features/dueDiligence/dueDiligenceLabels";
import { canAccessTransactions } from "@/features/session/roles";
import { formatInstant } from "@/shared/time/instant";
import { cn } from "cn";

/**
 * adviser-portal-due-diligence-identity-checks "The verifications table": under the row of a verification, the checks
 * it rests on and its link, open with "Complete the link" (`completeHref`, when the page offers it and the verification
 * is not withdrawn), or complete with the receipt of a first payment. A verification with neither draws nothing.
 */
export function VerificationLinkLines({
  verification,
  checks,
  completeHref,
}: {
  verification: Verification;
  checks: IdentityCheck[];
  completeHref?: string;
}) {
  const role = useAppSelector((state) => state.session.currentUser?.role);
  const restsOn = (verification.identityChecks ?? [])
    .map((checkId) => checks.find((check) => check.id === checkId))
    .filter((check) => check !== undefined);
  const link = verification.link ?? null;
  const count = verification.identityChecks?.length ?? 0;
  if (count === 0 && !link) {
    return null;
  }
  const receipt = link?.completed?.receipt ?? null;
  const receiptText = receipt
    ? `Deposit of ${receipt.valueDate} from ${receipt.payerName ?? "no payer name"}, account ${receipt.payerAccount ?? "not given"}`
    : null;
  return (
    <div className="flex flex-col gap-1 text-sm">
      {count > 0 ? (
        <p>
          {`Rests on ${count} identity ${count === 1 ? "check" : "checks"}`}
          {restsOn.length > 0 ? `, asked ${restsOn.map((check) => localDay(check.requestedAt)).join(", ")}` : ""}
          {"."}
        </p>
      ) : null}
      {link ? (
        <div className="flex flex-col gap-1">
          <p>{mechanismLabel(link.mechanism)}</p>
          {link.open ? (
            <div className="flex flex-wrap items-center gap-2">
              <StatusBadge status="Open" tone="attention" />
              <span>{openLinkStopsNothing}</span>
              {completeHref && !verification.withdrawn ? (
                <Link to={completeHref} className={cn(buttonVariants({ variant: "outline", size: "sm" }))}>
                  Complete the link
                </Link>
              ) : null}
            </div>
          ) : link.completed ? (
            <p>{`Complete: done on ${link.completed.on}, recorded by ${link.completed.by.name} on ${formatInstant(link.completed.at)}`}</p>
          ) : null}
          {link.note ? <p className="text-xs text-muted-foreground">{link.note}</p> : null}
          {link.completed?.note ? <p className="text-xs text-muted-foreground">{link.completed.note}</p> : null}
          {receipt && receiptText ? (
            <div className="flex flex-col">
              {canAccessTransactions(role) ? (
                <Link to={`/transactions/${receipt.transaction}`} className={recordLinkClass}>
                  {receiptText}
                </Link>
              ) : (
                <span>{receiptText}</span>
              )}
              <span className="text-xs text-muted-foreground">As the bank gave it on the day the link was completed.</span>
            </div>
          ) : null}
        </div>
      ) : null}
    </div>
  );
}
