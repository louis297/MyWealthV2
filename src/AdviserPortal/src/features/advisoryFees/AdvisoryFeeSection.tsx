import { Link } from "react-router";
import { DetailGrid, DetailItem, Muted, recordLinkClass, Section } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import type { Account } from "@/features/accounts/accountsApi";
import { isCustodial } from "@/features/accounts/custodyRules";
import {
  type AccountAdvisoryFeeSchedule,
  useGetAccountAdvisoryFeeScheduleQuery,
} from "@/features/advisoryFees/advisoryFeesApi";
import { accruedAdvisoryFeeNote, unpaidAdvisoryFeeSentence } from "@/features/advisoryFees/advisoryFeeText";
import { bandsText } from "@/features/fees/feeText";
import { formatMoney } from "@/shared/format/money";

type Kind = "external" | "open" | "closing" | "closed";

function kindOf(account: Account): Kind {
  if (!isCustodial(account)) {
    return "external";
  }
  if (account.closure?.status === "InProgress") {
    return "closing";
  }
  return account.status === "Open" ? "open" : "closed";
}

/** FA19: the schedule read is sent only for an Open Custodial account that is not closing. */
export function useAdvisoryFeeRates(account: Account) {
  return useGetAccountAdvisoryFeeScheduleQuery(account.id, { skip: kindOf(account) !== "open" });
}

/** FA19: the section is not shown when there is nothing to say. */
function hasSomethingToSay(account: Account, kind: Kind, rates: AccountAdvisoryFeeSchedule | undefined) {
  if (kind === "external") {
    return false;
  }
  if (kind !== "open") {
    return Boolean(account.advisoryFeeAccruedThrough);
  }
  return Boolean(
    rates?.current ||
      (rates?.upcoming.length ?? 0) > 0 ||
      (account.accruedAdvisoryFee ?? 0) > 0 ||
      (account.unpaidAdvisoryFee ?? 0) > 0 ||
      account.advisoryFeeAccruedThrough,
  );
}

/**
 * FA19, FA20: the rates that apply, the amount accrued and not billed yet, and the unpaid fee of an account, as the
 * "Advisory fee" section and the head of `/accounts/:id/advisory-fee` show them.
 */
export function AdvisoryFeeSummary({
  account,
  rates,
  followsPortfolio,
  decimalPlaces,
}: {
  account: Account;
  rates: AccountAdvisoryFeeSchedule | undefined;
  followsPortfolio: boolean;
  decimalPlaces: number | undefined;
}) {
  const kind = kindOf(account);
  const accrued = account.accruedAdvisoryFee ?? 0;
  const unpaid = account.unpaidAdvisoryFee ?? 0;
  return (
    <div className="flex flex-col gap-3">
      {kind === "closing" ? <Muted>Not charged while the account is being closed.</Muted> : null}
      {kind === "closed" ? <Muted>A closed account is not charged.</Muted> : null}
      {kind === "open" && rates ? (
        <div className="flex flex-col gap-1 text-sm">
          {rates.current ? (
            <Link to={`/fees/advisory/${rates.current.id}`} className={recordLinkClass}>
              {`${bandsText(rates.current.bands, decimalPlaces, "value")}, a year, since ${rates.current.effectiveFrom}`}
            </Link>
          ) : (
            <p>{`No advisory fee schedule in ${rates.currency}. This account is not charged.`}</p>
          )}
          {rates.upcoming.map((row) => (
            <Link key={row.id} to={`/fees/advisory/${row.id}`} className={recordLinkClass}>
              {`From ${row.effectiveFrom}: ${bandsText(row.bands, decimalPlaces, "value")}`}
            </Link>
          ))}
        </div>
      ) : null}
      {accrued > 0 || unpaid > 0 ? (
        <DetailGrid>
          {accrued > 0 ? (
            <DetailItem label="Accrued, not billed yet">
              {`${accrued.toFixed(4)} ${account.currency}${account.advisoryFeeAccruedThrough ? ` up to ${account.advisoryFeeAccruedThrough}` : ""}`}
              <span className="text-muted-foreground mt-1 block text-xs">{accruedAdvisoryFeeNote}</span>
            </DetailItem>
          ) : null}
          {unpaid > 0 ? (
            <DetailItem label="Unpaid">
              <span className="text-destructive font-medium">{formatMoney(unpaid, account.currency, decimalPlaces)}</span>
              <span className="text-muted-foreground mt-1 block text-xs">{unpaidAdvisoryFeeSentence(followsPortfolio)}</span>
            </DetailItem>
          ) : null}
        </DetailGrid>
      ) : null}
    </div>
  );
}

/** FA19, FA20: the "Advisory fee" section of `/accounts/:id`. */
export function AdvisoryFeeSection({
  account,
  followsPortfolio,
  decimalPlaces,
}: {
  account: Account;
  followsPortfolio: boolean;
  decimalPlaces: number | undefined;
}) {
  const rates = useAdvisoryFeeRates(account);
  const kind = kindOf(account);
  if (kind === "open" && rates.isLoading) {
    return null;
  }
  if (!hasSomethingToSay(account, kind, rates.data)) {
    return null;
  }
  return (
    <Section title="Advisory fee">
      <Card>
        <CardContent className="flex flex-col gap-3">
          <AdvisoryFeeSummary
            account={account}
            rates={rates.data}
            followsPortfolio={followsPortfolio}
            decimalPlaces={decimalPlaces}
          />
          <Link to={`/accounts/${account.id}/advisory-fee`} className={recordLinkClass}>
            Charges and daily amounts
          </Link>
        </CardContent>
      </Card>
    </Section>
  );
}
